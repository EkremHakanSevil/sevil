using System.Text.Json;

namespace Sevil.Core.Learning;

/// <summary>
/// Kullanıcının öğrettiği cümleler (ogrenilenler.json) ve S.E.V.I.L'in bilmediği istekler (bilinmeyenler.md).
/// Bilinmeyenler listesi yeni yetenek yazılırken okunur.
/// </summary>
public sealed class LearningStore
{
    public const string LearnedFile = "ogrenilenler.json";
    public const string UnknownFile = "bilinmeyenler.md";

    sealed record Entry(string Text, string Intent);

    readonly string _dir;
    readonly Func<DateTime> _clock;
    readonly List<Entry> _learned;
    readonly Lock _gate = new();

    public LearningStore(string dir, Func<DateTime>? clock = null)
    {
        _dir = dir;
        _clock = clock ?? (() => DateTime.Now);
        Directory.CreateDirectory(dir);
        _learned = Load(Path.Combine(dir, LearnedFile));
    }

    public string UnknownPath => Path.Combine(_dir, UnknownFile);

    public IReadOnlyList<(string Text, string Intent)> Learned
    {
        get { lock (_gate) return _learned.Select(e => (e.Text, e.Intent)).ToList(); }
    }

    public void AddLearned(string text, string intent)
    {
        lock (_gate)
        {
            if (_learned.Any(e => e.Text == text && e.Intent == intent)) return;
            _learned.Add(new Entry(text, intent));
            File.WriteAllText(Path.Combine(_dir, LearnedFile), JsonSerializer.Serialize(_learned, new JsonSerializerOptions { WriteIndented = true }));
        }
    }

    public void AddUnknown(string text)
    {
        lock (_gate)
        {
            if (!File.Exists(UnknownPath))
                File.WriteAllText(UnknownPath, "# S.E.V.I.L'in henüz bilmediği istekler\n\nClaude'a \"listeye bak\" de; yeni yetenekleri buradan ekler.\n\n");
            File.AppendAllText(UnknownPath, $"- {_clock():yyyy-MM-dd HH:mm} · {text.ReplaceLineEndings(" ")}\n");
        }
    }

    static List<Entry> Load(string file)
    {
        try
        {
            return File.Exists(file) ? JsonSerializer.Deserialize<List<Entry>>(File.ReadAllText(file)) ?? [] : [];
        }
        catch (JsonException)
        {
            File.Move(file, file + ".bozuk", overwrite: true);   // kullanıcının verisi silinmesin, kenara alınsın
            return [];
        }
    }
}
