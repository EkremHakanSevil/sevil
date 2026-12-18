using System.Text.Json;
using Sevil.Actions.Platform;
using Sevil.Core.Slots;
using Microsoft.Win32;

namespace Sevil.Actions.Apps;

/// <summary>Bilgisayardaki programlar: Başlat menüsünden açma kimliği (AppID), kayıt defterinden kaldırıcı.</summary>
public sealed record InstalledApp(string Name, string? AppId, string? UninstallString);

public sealed class AppCatalog(IReadOnlyList<InstalledApp> apps)
{
    public IReadOnlyList<InstalledApp> Apps { get; } = apps;

    /// <summary>Windows programlarının İngilizce ve Türkçe adları birbirine eşlenir ("notepad" → "Not Defteri").</summary>
    static readonly Dictionary<string, string[]> Synonyms = new()
    {
        ["notepad"] = ["not defteri"], ["not defteri"] = ["notepad"],
        ["calculator"] = ["hesap makinesi"], ["hesap makinasi"] = ["hesap makinesi"], ["hesap makinesi"] = ["calculator"],
        ["explorer"] = ["dosya gezgini"], ["file explorer"] = ["dosya gezgini"], ["dosya gezgini"] = ["file explorer"],
        ["settings"] = ["ayarlar"], ["ayarlar"] = ["settings"],
        ["task manager"] = ["gorev yoneticisi"], ["gorev yoneticisi"] = ["task manager"],
        ["cmd"] = ["komut istemi", "command prompt"], ["command prompt"] = ["komut istemi"], ["komut istemi"] = ["command prompt"],
        ["terminal"] = ["windows terminal", "windows powershell"], ["powershell"] = ["windows powershell"],
        ["sticky notes"] = ["yapiskan notlar"], ["yapiskan notlar"] = ["sticky notes"],
        ["vscode"] = ["visual studio code"], ["vs code"] = ["visual studio code"], ["code"] = ["visual studio code"],
        ["edge"] = ["microsoft edge"], ["word"] = ["microsoft word", "word"], ["excel"] = ["microsoft excel", "excel"],
        // Oyunlar: herkesin kullandığı kısa adlar ve eski adlar (FIFA artık "EA SPORTS FC").
        ["fifa"] = ["ea sports fc", "fc 27", "fc 26", "fc 25", "fc 24", "fifa 23"], ["fc"] = ["ea sports fc"],
        ["lol"] = ["league of legends"], ["league"] = ["league of legends"], ["valo"] = ["valorant"],
        ["cs"] = ["counter-strike 2"], ["cs2"] = ["counter-strike 2"], ["csgo"] = ["counter-strike 2"], ["counter"] = ["counter-strike 2"],
        ["gta"] = ["grand theft auto v", "grand theft auto v enhanced"], ["gta 5"] = ["grand theft auto v"], ["gta v"] = ["grand theft auto v"],
        ["pubg"] = ["pubg: battlegrounds"], ["rl"] = ["rocket league"], ["mc"] = ["minecraft launcher", "minecraft"],
        ["r6"] = ["tom clancy's rainbow six siege"], ["rainbow"] = ["tom clancy's rainbow six siege"], ["dota"] = ["dota 2"],
        ["apex"] = ["apex legends"], ["cod"] = ["call of duty"], ["pes"] = ["efootball"], ["ets"] = ["euro truck simulator 2"],
        ["ets2"] = ["euro truck simulator 2"], ["rdr2"] = ["red dead redemption 2"], ["ea"] = ["ea app", "ea"], ["riot"] = ["riot client"],
        ["takvim"] = ["calendar"], ["kamera"] = ["camera"], ["camera"] = ["kamera"], ["saat"] = ["alarms & clock", "alarmlar ve saat"],
    };

    public InstalledApp? Find(string name, Func<InstalledApp, bool>? filter = null)
    {
        var pool = filter is null ? Apps : Apps.Where(filter).ToList();
        var names = pool.Select(a => a.Name).ToList();
        var queries = QueriesFor(name);
        (string Candidate, double Score)? best = null;
        foreach (var q in queries)
            if (FuzzyMatcher.Best(q, names) is { } hit && (best is null || hit.Score > best.Value.Score)) best = hit;
        return best is null ? null : pool.First(a => a.Name == best.Value.Candidate);
    }

    /// <summary>Aranacak adlar: kullanıcının yazdığı + bilinen eş adlar.</summary>
    public static IReadOnlyList<string> QueriesFor(string name) =>
        Synonyms.TryGetValue(NameKey(name), out var extra) ? [name, ..extra] : [name];

    static string NameKey(string s) => Sevil.Core.Text.TextNormalizer.Key(s);

    public static async Task<AppCatalog> LoadAsync(CancellationToken ct = default)
    {
        var start = await StartAppsAsync(ct);
        var reg = RegistryApps();
        var merged = new Dictionary<string, InstalledApp>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, id) in start) merged[name] = new InstalledApp(name, id, null);
        try
        {
            foreach (var game in GameLibraries.Find())   // kısayolu olmayan Steam/Epic oyunları
                if (!merged.Keys.Any(k => NameKey(k) == NameKey(game.Name))) merged[game.Name] = game;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        foreach (var (name, uninstall) in reg)
        {
            // Başlat menüsündeki ad kayıttakiyle birebir olmayabilir ("Discord" / "Discord Inc").
            var match = merged.Keys.FirstOrDefault(k => k.Equals(name, StringComparison.OrdinalIgnoreCase))
                        ?? merged.Keys.FirstOrDefault(k => FuzzyMatcher.Score(Sevil.Core.Text.TextNormalizer.Key(k), Sevil.Core.Text.TextNormalizer.Key(name)) >= 0.95);
            if (match is not null) merged[match] = merged[match] with { UninstallString = uninstall };
            else merged[name] = new InstalledApp(name, null, uninstall);
        }
        return new AppCatalog(merged.Values.OrderBy(a => a.Name).ToList());
    }

    static async Task<List<(string Name, string Id)>> StartAppsAsync(CancellationToken ct)
    {
        var json = await Shell.CaptureAsync("powershell.exe",
            ["-NoProfile", "-NonInteractive", "-Command",
             "[Console]::OutputEncoding=[Text.Encoding]::UTF8; Get-StartApps | Select-Object Name,AppID | ConvertTo-Json -Compress"], ct);
        var list = new List<(string, string)>();
        if (string.IsNullOrWhiteSpace(json)) return list;
        using var doc = JsonDocument.Parse(json);
        var items = doc.RootElement.ValueKind == JsonValueKind.Array ? doc.RootElement.EnumerateArray().ToList() : [doc.RootElement];
        foreach (var e in items)
        {
            var name = e.GetProperty("Name").GetString();
            var id = e.GetProperty("AppID").GetString();
            if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(id)) list.Add((name, id));
        }
        return list;
    }

    static List<(string Name, string Uninstall)> RegistryApps()
    {
        var list = new List<(string, string)>();
        const string path = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
        foreach (var (hive, view) in new[] { (RegistryHive.LocalMachine, RegistryView.Registry64), (RegistryHive.LocalMachine, RegistryView.Registry32), (RegistryHive.CurrentUser, RegistryView.Default) })
        {
            using var root = RegistryKey.OpenBaseKey(hive, view).OpenSubKey(path);
            if (root is null) continue;
            foreach (var sub in root.GetSubKeyNames())
            {
                using var k = root.OpenSubKey(sub);
                if (k?.GetValue("DisplayName") is not string name || k.GetValue("UninstallString") is not string un) continue;
                if (k.GetValue("SystemComponent") is int sc && sc == 1) continue;
                if (k.GetValue("ParentKeyName") is string) continue;   // güncelleme/yama kayıtları
                list.Add((name.Trim(), un.Trim()));
            }
        }
        return list.DistinctBy(t => t.Item1, StringComparer.OrdinalIgnoreCase).ToList();
    }
}
