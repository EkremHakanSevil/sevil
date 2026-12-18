using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Sevil.Actions.Apps;

/// <summary>Başlat menüsünde kısayolu olmasa da Steam ve Epic kütüphanelerindeki oyunlar.</summary>
public static partial class GameLibraries
{
    [GeneratedRegex("\"path\"\\s+\"([^\"]+)\"")] private static partial Regex VdfPath();
    [GeneratedRegex("\"(appid|name)\"\\s+\"([^\"]+)\"")] private static partial Regex AcfField();

    static readonly string[] NotGames = ["Redistributable", "Steamworks", "Proton", "Steam Linux Runtime", "SDK", "Dedicated Server"];

    public static IEnumerable<InstalledApp> Find()
    {
        foreach (var g in Steam()) yield return g;
        foreach (var g in Epic()) yield return g;
    }

    static IEnumerable<InstalledApp> Steam()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
        if (key?.GetValue("SteamPath") is not string steam) yield break;
        var libraries = new List<string> { steam };
        var vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
        if (File.Exists(vdf))
            libraries.AddRange(VdfPath().Matches(File.ReadAllText(vdf)).Select(m => m.Groups[1].Value.Replace(@"\\", @"\")));
        foreach (var lib in libraries.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var apps = Path.Combine(lib, "steamapps");
            if (!Directory.Exists(apps)) continue;
            foreach (var acf in Directory.EnumerateFiles(apps, "appmanifest_*.acf"))
                if (ParseAcf(File.ReadAllText(acf)) is { } game) yield return game;
        }
    }

    /// <summary>Steam'in appmanifest dosyasından oyun adı ve açma bağlantısı.</summary>
    public static InstalledApp? ParseAcf(string text)
    {
        string? id = null, name = null;
        foreach (Match m in AcfField().Matches(text))
        {
            if (m.Groups[1].Value == "appid") id ??= m.Groups[2].Value;
            else name ??= m.Groups[2].Value;
        }
        if (id is null || name is null || NotGames.Any(n => name.Contains(n, StringComparison.OrdinalIgnoreCase))) return null;
        return new InstalledApp(name, "steam://rungameid/" + id, null);
    }

    static IEnumerable<InstalledApp> Epic()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Epic", "EpicGamesLauncher", "Data", "Manifests");
        if (!Directory.Exists(dir)) yield break;
        foreach (var item in Directory.EnumerateFiles(dir, "*.item"))
        {
            InstalledApp? game = null;
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(item));
                var name = doc.RootElement.GetProperty("DisplayName").GetString();
                var app = doc.RootElement.GetProperty("AppName").GetString();
                if (name is not null && app is not null)
                    game = new InstalledApp(name, $"com.epicgames.launcher://apps/{app}?action=launch&silent=true", null);
            }
            catch (Exception e) when (e is JsonException or KeyNotFoundException or IOException) { }
            if (game is not null) yield return game;
        }
    }
}
