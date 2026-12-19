using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.Windows.Forms;
using Sevil.Actions.Platform;
using Sevil.Core.Slots;
using Sevil.Core.Text;

namespace Sevil.Actions.Os;

public sealed class OpenFolderAction : ISevilAction
{
    static readonly (string[] Names, Func<string?> Path, string Label)[] Folders =
    [
        (["indirilenler", "indirmeler", "downloads", "indirilen"], () => Native.KnownFolder(Native.Downloads), "İndirilenler"),
        (["belgeler", "belgelerim", "dokumanlar", "documents"], () => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Belgeler"),
        (["masaustu", "desktop"], () => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Masaüstü"),
        (["resimler", "fotograflar", "pictures"], () => Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Resimler"),
        (["muzik", "muzikler", "music"], () => Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), "Müzik"),
        (["videolar", "videos", "video"], () => Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Videolar"),
    ];

    public string Intent => "folder.open";
    public bool NeedsConfirmation => false;

    public Task<ActionResult> RunAsync(ActionRequest r, CancellationToken ct)
    {
        var all = Folders.SelectMany(f => f.Names.Select(n => (Name: n, Folder: f))).ToList();
        var words = TextNormalizer.Key(r.Remainder).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        foreach (var w in words.Prepend(TextNormalizer.Key(r.Remainder)))
        {
            var hit = FuzzyMatcher.Best(w, all.Select(a => a.Name), 0.7);
            if (hit is null) continue;
            var folder = all.First(a => a.Name == hit.Value.Candidate).Folder;
            var path = folder.Path();
            if (path is null || !Directory.Exists(path)) break;
            Shell.Run("explorer.exe", path);
            return Task.FromResult(ActionResult.Done($"{folder.Label} açılıyor."));
        }
        return Task.FromResult(ActionResult.Fail("Hangi klasörü açayım? (İndirilenler, Belgeler, Masaüstü, Resimler, Müzik, Videolar)"));
    }
}

public sealed class ScreenshotAction : ISevilAction
{
    public string Intent => "screenshot";
    public bool NeedsConfirmation => false;

    public async Task<ActionResult> RunAsync(ActionRequest r, CancellationToken ct)
    {
        await Task.Delay(400, ct);   // S.E.V.I.L kutusu görüntüye girmesin
        var bounds = SystemInformation.VirtualScreen;
        using var bmp = new Bitmap(bounds.Width, bounds.Height);
        using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bounds.Size);
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Ekran Görüntüleri");
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, $"Sevil_{DateTime.Now:yyyyMMdd_HHmmss}.png");
        bmp.Save(file, ImageFormat.Png);
        var copy = (Bitmap)bmp.Clone();
        var t = new Thread(() => { Clipboard.SetImage(copy); copy.Dispose(); });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        return ActionResult.Done("Ekran görüntüsü kaydedildi ve panoya kopyalandı.");
    }
}

public sealed class LockAction : ISevilAction
{
    public string Intent => "pc.lock";
    public bool NeedsConfirmation => false;
    public Task<ActionResult> RunAsync(ActionRequest r, CancellationToken ct) =>
        Task.FromResult(Native.LockWorkStation() ? ActionResult.Done("Kilitlendi.") : ActionResult.Fail("Kilitleyemedim."));
}

public sealed class PowerAction(string intent) : ISevilAction
{
    public string Intent => intent;
    public bool NeedsConfirmation => true;

    public string ConfirmQuestion(ActionRequest r) => intent switch
    {
        "power.shutdown" => "Bilgisayar kapatılsın mı? Açık işler kaybolabilir.",
        "power.restart" => "Bilgisayar yeniden başlatılsın mı? Açık işler kaybolabilir.",
        _ => "Bilgisayar uyku moduna alınsın mı?",
    };

    public Task<ActionResult> RunAsync(ActionRequest r, CancellationToken ct)
    {
        switch (intent)
        {
            case "power.shutdown": Shell.Run("shutdown.exe", "/s", "/t", "5"); return Done("5 saniye içinde kapanıyor.");
            case "power.restart": Shell.Run("shutdown.exe", "/r", "/t", "5"); return Done("5 saniye içinde yeniden başlıyor.");
            default:
                _ = Task.Run(async () => { await Task.Delay(1500); Native.SetSuspendState(false, false, false); });
                return Done("Uyku moduna geçiliyor.");
        }
    }

    static Task<ActionResult> Done(string m) => Task.FromResult(ActionResult.Done(m));

    public static IEnumerable<ISevilAction> All() =>
        new[] { "power.shutdown", "power.restart", "power.sleep" }.Select(i => (ISevilAction)new PowerAction(i));
}

public sealed class TimeAction(Func<DateTime>? clock = null) : ISevilAction
{
    public string Intent => "time.now";
    public bool NeedsConfirmation => false;
    public Task<ActionResult> RunAsync(ActionRequest r, CancellationToken ct) =>
        Task.FromResult(ActionResult.Done(TimeFormatter.Format((clock ?? (() => DateTime.Now))())));
}

public static class TimeFormatter
{
    static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
    public static string Format(DateTime t) => $"Saat {t:HH:mm}, {t.ToString("d MMMM dddd", Tr)}";
}

/// <summary>Kurulan zamanlayıcılar. Arayüz <see cref="Elapsed"/> olayını dinler.</summary>
/// <summary>Zamanlayıcı süresi ayrıştırma. Zamanlayıcının kendisi kalıcı hatırlatıcı olarak kurulur (<see cref="ReminderService"/>).</summary>
public static class TimerService
{
    /// <summary>"10 dakika", "30 saniye", "1 saat", "yarım saat" → süre. Birim yoksa dakika.</summary>
    public static TimeSpan? ParseDuration(string text)
    {
        if (!NumberParser.TryParse(text, out var n) || n <= 0) return null;
        var key = TextNormalizer.Key(text);
        if (key.Contains("yarim saat")) return TimeSpan.FromMinutes(30);
        if (key.Contains("saniye") || key.Split(' ').Contains("sn")) return TimeSpan.FromSeconds(n);
        if (key.Contains("saat") && !key.Contains("dakika") && !key.Contains("dk")) return TimeSpan.FromHours(n);
        return TimeSpan.FromMinutes(n);
    }

    public static string Describe(TimeSpan d) =>
        d.TotalHours >= 1 && d.Minutes == 0 ? $"{(int)d.TotalHours} saat"
        : d.TotalMinutes >= 1 && d.Seconds == 0 ? $"{(int)d.TotalMinutes} dakika"
        : $"{(int)d.TotalSeconds} saniye";
}

public sealed class TimerAction(ReminderService reminders) : ISevilAction
{
    public string Intent => "timer.set";
    public bool NeedsConfirmation => false;

    public Task<ActionResult> RunAsync(ActionRequest r, CancellationToken ct)
    {
        // "10 dakika sonra makarna için uyar": mesajı olan zamanlayıcı hatırlatıcı gibi kurulur, mesajı kaybolmaz.
        if (Sevil.Core.Reminders.ReminderParser.Parse(r.Text, DateTime.Now) is { What: not "Hatırlatma" } spec)
        {
            reminders.Add(spec.When, spec.What);
            return Task.FromResult(ActionResult.Done($"Tamam, {Sevil.Core.Reminders.ReminderParser.Describe(spec.When, DateTime.Now)} hatırlatacağım: {spec.What}."));
        }
        var d = TimerService.ParseDuration(r.Text);
        if (d is null) return Task.FromResult(ActionResult.Fail("Ne kadar süre sonra haber vereyim?"));
        var label = TimerService.Describe(d.Value);
        reminders.Add(DateTime.Now + d.Value, $"{label} doldu");   // kalıcı: S.E.V.I.L yeniden başlasa da çalar
        return Task.FromResult(ActionResult.Done($"{label} sonra haber vereceğim."));
    }
}
