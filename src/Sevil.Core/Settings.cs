using System.Text.Json;

namespace Sevil.Core;

public sealed record SevilSettings
{
    public string Hotkey { get; init; } = "Ctrl+Alt+J";
    /// <summary>Bu güvenin üstünde iş doğrudan yapılır.</summary>
    public float ExecuteThreshold { get; init; } = 0.60f;
    /// <summary>Bu ile ExecuteThreshold arasında seçenek sorulur; altında "bilmiyorum".</summary>
    public float AskThreshold { get; init; } = 0.30f;
    public double SoundVolume { get; init; } = 0.6;
    public bool SoundsEnabled { get; init; } = true;
    /// <summary>"system" (Windows'u izler), "light" ya da "dark".</summary>
    public string Theme { get; init; } = "system";
    /// <summary>Bilgisayarda çalışan dil modeli (genel sorular, haber özeti, anlaşılmayan cümleler).</summary>
    public bool LlmEnabled { get; init; } = true;
    public bool StartWithWindows { get; init; }
    /// <summary>Hava durumu için elle yazılan konum ("Gölbaşı, Ankara"); boşsa bilgisayarın konumu kullanılır.</summary>
    public string Location { get; init; } = "";
    /// <summary>Takma adlar: "wp" → "whatsapp".</summary>
    public Dictionary<string, string> Aliases { get; init; } = [];
}

public static class SettingsStore
{
    public const string FileName = "ayarlar.json";
    static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static SevilSettings Load(string dir)
    {
        var file = Path.Combine(dir, FileName);
        try
        {
            return File.Exists(file) ? JsonSerializer.Deserialize<SevilSettings>(File.ReadAllText(file)) ?? new() : new();
        }
        catch (JsonException)
        {
            return new();
        }
    }

    public static void Save(string dir, SevilSettings s)
    {
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, FileName), JsonSerializer.Serialize(s, Options));
    }
}
