using System.Text.Json;

namespace Jarvis.Core;

public sealed record JarvisSettings
{
    public string Hotkey { get; init; } = "Ctrl+Alt+J";
    /// <summary>Bu güvenin üstünde iş doğrudan yapılır.</summary>
    public float ExecuteThreshold { get; init; } = 0.75f;
    /// <summary>Bu ile ExecuteThreshold arasında seçenek sorulur; altında "bilmiyorum".</summary>
    public float AskThreshold { get; init; } = 0.40f;
    public double SoundVolume { get; init; } = 0.6;
    public bool StartWithWindows { get; init; }
    /// <summary>Takma adlar: "wp" → "whatsapp".</summary>
    public Dictionary<string, string> Aliases { get; init; } = [];
}

public static class SettingsStore
{
    public const string FileName = "ayarlar.json";
    static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static JarvisSettings Load(string dir)
    {
        var file = Path.Combine(dir, FileName);
        try
        {
            return File.Exists(file) ? JsonSerializer.Deserialize<JarvisSettings>(File.ReadAllText(file)) ?? new() : new();
        }
        catch (JsonException)
        {
            return new();
        }
    }

    public static void Save(string dir, JarvisSettings s)
    {
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, FileName), JsonSerializer.Serialize(s, Options));
    }
}
