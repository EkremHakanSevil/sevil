using System.Text.Json;
using Sevil.Core.Reminders;
using Sevil.Core.Text;
using Timer = System.Threading.Timer;

namespace Sevil.Actions.Os;

public sealed record Reminder(Guid Id, DateTime When, string What);

/// <summary>
/// Kalıcı hatırlatıcılar: dosyada saklanır (S.E.V.I.L ya da bilgisayar yeniden başlasa da unutulmaz), 10 saniyede bir kontrol edilir.
/// Zamanı gelen hatırlatma <see cref="Due"/> ile bildirilir ve listeden düşer. Kapalıyken kaçırılanlar açılışta bildirilir.
/// </summary>
public sealed class ReminderService : IDisposable
{
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    readonly string _file;
    readonly Func<DateTime> _clock;
    readonly object _lock = new();
    List<Reminder> _items;
    Timer? _timer;

    /// <summary>Zamanı gelen hatırlatma; ikinci değer: S.E.V.I.L kapalıyken kaçırıldı mı.</summary>
    public event Action<Reminder, bool>? Due;

    public ReminderService(string file, Func<DateTime>? clock = null)
    {
        _file = file;
        _clock = clock ?? (() => DateTime.Now);
        _items = Load(file);
    }

    /// <summary>Kontrolü başlatır; geçmişte kalmış (kaçırılmış) olanları hemen bildirir.</summary>
    public void Start()
    {
        Check(missed: true);
        _timer = new Timer(_ => Check(missed: false), null, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(10));
    }

    public IReadOnlyList<Reminder> Upcoming() { lock (_lock) return _items.OrderBy(r => r.When).ToList(); }

    public Reminder Add(DateTime when, string what)
    {
        var r = new Reminder(Guid.NewGuid(), when, what);
        lock (_lock) { _items.Add(r); Save(); }
        return r;
    }

    /// <summary>Metne uyan hatırlatmaları siler ("su", "toplantı"); metin boşsa ya da "hepsi" ise hepsini. Silinenleri döner.</summary>
    public IReadOnlyList<Reminder> Remove(string match)
    {
        lock (_lock)
        {
            var key = TextNormalizer.Key(match);
            var all = key.Length == 0 || key.Split(' ').Any(w => w.StartsWith("hepsi") || w.StartsWith("tum") || w == "butun");
            var words = key.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => w.Length >= 2).Select(w => w[..Math.Min(4, w.Length)]).ToList();
            var gone = all ? _items.ToList() : _items.Where(r => words.Any(w => TextNormalizer.Key(r.What).Contains(w, StringComparison.Ordinal))).ToList();
            if (gone.Count == 0) return [];
            _items = _items.Except(gone).ToList();
            Save();
            return gone;
        }
    }

    void Check(bool missed)
    {
        List<Reminder> due;
        lock (_lock)
        {
            var now = _clock();
            due = _items.Where(r => r.When <= now).OrderBy(r => r.When).ToList();
            if (due.Count == 0) return;
            _items = _items.Except(due).ToList();
            Save();
        }
        foreach (var r in due) Due?.Invoke(r, missed && _clock() - r.When > TimeSpan.FromMinutes(1));
    }

    void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
        var tmp = _file + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(_items, Json));
        File.Move(tmp, _file, overwrite: true);
    }

    static List<Reminder> Load(string file)
    {
        try { return File.Exists(file) ? JsonSerializer.Deserialize<List<Reminder>>(File.ReadAllText(file)) ?? [] : []; }
        catch (JsonException) { return []; }   // bozuk dosya: baştan başla (eskisi üzerine yazılır)
    }

    public void Dispose() => _timer?.Dispose();
}

/// <summary>"yarın 9'da su içmeyi hatırlat", "20 dakika sonra çamaşırlar".</summary>
public sealed class ReminderAction(ReminderService reminders) : ISevilAction
{
    public string Intent => "reminder.set";
    public bool NeedsConfirmation => false;

    public Task<ActionResult> RunAsync(ActionRequest r, CancellationToken ct)
    {
        var now = DateTime.Now;
        var spec = ReminderParser.Parse(r.Text, now);
        if (spec is null) return Task.FromResult(ActionResult.Fail("Ne zaman hatırlatayım? Örneğin: \"yarın 9'da su içmeyi hatırlat\" ya da \"20 dakika sonra hatırlat\"."));
        reminders.Add(spec.When, spec.What);
        var what = spec.What == "Hatırlatma" ? "" : $": {spec.What}";
        return Task.FromResult(ActionResult.Done($"Tamam, {ReminderParser.Describe(spec.When, now)} hatırlatacağım{what}."));
    }
}

/// <summary>"hatırlatıcılarım neler".</summary>
public sealed class ReminderListAction(ReminderService reminders) : ISevilAction
{
    public string Intent => "reminder.list";
    public bool NeedsConfirmation => false;

    public Task<ActionResult> RunAsync(ActionRequest r, CancellationToken ct)
    {
        var now = DateTime.Now;
        var list = reminders.Upcoming();
        if (list.Count == 0) return Task.FromResult(ActionResult.Done("Kurulu hatırlatıcın yok."));
        var lines = list.Take(5).Select(x => $"• {ReminderParser.Describe(x.When, now)}: {x.What}");
        var more = list.Count > 5 ? $"\n… ve {list.Count - 5} tane daha" : "";
        return Task.FromResult(ActionResult.Done($"{list.Count} hatırlatıcın var\n{string.Join("\n", lines)}{more}"));
    }
}

/// <summary>"su hatırlatıcısını iptal et", "hatırlatıcıların hepsini sil".</summary>
public sealed class ReminderCancelAction(ReminderService reminders) : ISevilAction
{
    static readonly HashSet<string> Filler = ["hatirlatici", "hatirlaticiyi", "hatirlaticisini", "hatirlaticilari", "hatirlaticilarimi", "hatirlatmayi", "hatirlatma",
        "iptal", "et", "sil", "kaldir", "vazgec", "vazgectim", "kapat", "olan", "ile", "ilgili", "benim", "lutfen", "bu", "o", "edin", "misin"];   // "su" atılmaz: su içmek!

    public string Intent => "reminder.cancel";
    public bool NeedsConfirmation => false;

    public Task<ActionResult> RunAsync(ActionRequest r, CancellationToken ct)
    {
        var upcoming = reminders.Upcoming();
        if (upcoming.Count == 0) return Task.FromResult(ActionResult.Done("Kurulu hatırlatıcın yok."));
        var words = TextNormalizer.Key(r.Text).Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => !Filler.Contains(w)).ToList();
        var match = string.Join(' ', words);
        // Ne silineceği söylenmediyse ve tek hatırlatıcı varsa o silinir; birden çoksa sorulur.
        if (words.Count == 0 && upcoming.Count > 1)
            return Task.FromResult(ActionResult.Fail($"Hangisini iptal edeyim? {string.Join(", ", upcoming.Take(4).Select(x => x.What))}. Hepsi için \"hepsini sil\" de."));
        var gone = reminders.Remove(words.Count == 0 ? "hepsi" : match);
        return Task.FromResult(gone.Count switch
        {
            0 => ActionResult.Fail($"\"{match}\" ile ilgili bir hatırlatıcı bulamadım."),
            1 => ActionResult.Done($"İptal ettim: {gone[0].What}."),
            _ => ActionResult.Done($"{gone.Count} hatırlatıcıyı iptal ettim."),
        });
    }
}
