using System.Text.Json;
using Jarvis.Actions.Platform;
using Jarvis.Core.Slots;
using Microsoft.Win32;

namespace Jarvis.Actions.Apps;

/// <summary>Bilgisayardaki programlar: Başlat menüsünden açma kimliği (AppID), kayıt defterinden kaldırıcı.</summary>
public sealed record InstalledApp(string Name, string? AppId, string? UninstallString);

public sealed class AppCatalog(IReadOnlyList<InstalledApp> apps)
{
    public IReadOnlyList<InstalledApp> Apps { get; } = apps;

    public InstalledApp? Find(string name, Func<InstalledApp, bool>? filter = null)
    {
        var pool = filter is null ? Apps : Apps.Where(filter).ToList();
        var hit = FuzzyMatcher.Best(name, pool.Select(a => a.Name));
        return hit is null ? null : pool.First(a => a.Name == hit.Value.Candidate);
    }

    public static async Task<AppCatalog> LoadAsync(CancellationToken ct = default)
    {
        var start = await StartAppsAsync(ct);
        var reg = RegistryApps();
        var merged = new Dictionary<string, InstalledApp>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, id) in start) merged[name] = new InstalledApp(name, id, null);
        foreach (var (name, uninstall) in reg)
        {
            // Başlat menüsündeki ad kayıttakiyle birebir olmayabilir ("Discord" / "Discord Inc").
            var match = merged.Keys.FirstOrDefault(k => k.Equals(name, StringComparison.OrdinalIgnoreCase))
                        ?? merged.Keys.FirstOrDefault(k => FuzzyMatcher.Score(Jarvis.Core.Text.TextNormalizer.Key(k), Jarvis.Core.Text.TextNormalizer.Key(name)) >= 0.95);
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
