using System.Diagnostics;
using Sevil.Actions.Platform;
using Sevil.Core.Slots;
using Sevil.Core.Text;

namespace Sevil.Actions.Apps;

public sealed class OpenAppAction(Func<Task<AppCatalog>> catalog) : ISevilAction
{
    public string Intent => "app.open";
    public bool NeedsConfirmation => false;

    public async Task<ActionResult> RunAsync(ActionRequest r, CancellationToken ct)
    {
        if (r.Remainder.Length == 0) return ActionResult.Fail("Hangi programı açayım?");
        var app = (await catalog()).Find(r.Remainder, a => a.AppId is not null);
        if (app is null) return ActionResult.Fail($"\"{r.Remainder}\" adında bir program bulamadım.");
        if (app.AppId!.Contains("://")) Shell.Open(app.AppId);   // steam://, com.epicgames.launcher://, http://
        else Shell.Run("explorer.exe", @"shell:AppsFolder\" + app.AppId);
        return ActionResult.Done($"{app.Name} açılıyor.");
    }
}

public sealed class CloseAppAction : ISevilAction
{
    /// <summary>Asla kapatılmayan sistem pencereleri.</summary>
    static readonly HashSet<string> Protected = ["explorer", "ShellExperienceHost", "StartMenuExperienceHost", "SearchHost", "SearchApp", "TextInputHost", "Sevil"];

    public string Intent => "app.close";
    public bool NeedsConfirmation => false;

    public async Task<ActionResult> RunAsync(ActionRequest r, CancellationToken ct)
    {
        if (r.Remainder.Length == 0) return ActionResult.Fail("Hangi programı kapatayım?");
        var windows = Platform.Windows.List().Where(w => !Protected.Contains(w.ProcessName)).ToList();
        // Mağaza uygulamalarında süreç adı ortak (ApplicationFrameHost); orada sadece başlık anlamlı.
        var names = windows.Select(w => w.Title)
            .Concat(windows.Where(w => w.ProcessName != "ApplicationFrameHost").Select(w => w.ProcessName))
            .Distinct().ToList();
        var hit = AppCatalog.QueriesFor(r.Remainder)
            .Select(q => FuzzyMatcher.Best(q, names, 0.7))
            .Where(h => h is not null).MaxBy(h => h!.Value.Score);
        if (hit is null) return ActionResult.Fail($"Açık bir \"{r.Remainder}\" penceresi bulamadım.");
        var name = hit.Value.Candidate;
        var targets = windows.Where(w => w.Title == name || w.ProcessName == name).ToList();
        foreach (var w in targets) Platform.Windows.Close(w.Handle);
        var label = targets.Any(w => w.ProcessName == name) ? Pretty(name) : name;
        for (int i = 0; i < 15 && targets.Any(w => Platform.Windows.Exists(w.Handle)); i++) await Task.Delay(200, ct);
        return targets.Any(w => Platform.Windows.Exists(w.Handle))
            ? ActionResult.Fail($"{label} kapanmadı; kaydedilmemiş bir şey soruyor olabilir.")
            : ActionResult.Done($"{label} kapatıldı.");
    }

    static string Pretty(string processName) => processName.Length == 0 ? processName : char.ToUpper(processName[0]) + processName[1..];
}

public sealed class UninstallAppAction(Func<Task<AppCatalog>> catalog) : ISevilAction
{
    public string Intent => "app.uninstall";
    public bool NeedsConfirmation => true;

    public string ConfirmQuestion(ActionRequest r)
    {
        var app = catalog().GetAwaiter().GetResult().Find(r.Remainder, Removable);
        return app is null ? $"\"{r.Remainder}\" bulunamadı." : $"{app.Name} bilgisayardan kaldırılsın mı? Bu geri alınamaz.";
    }

    public async Task<ActionResult?> PrecheckAsync(ActionRequest r)
    {
        if (r.Remainder.Length == 0) return ActionResult.Fail("Hangi programı kaldırayım?");
        return (await catalog()).Find(r.Remainder, Removable) is null
            ? ActionResult.Fail($"\"{r.Remainder}\" adında kaldırılabilir bir program bulamadım.")
            : null;
    }

    public async Task<ActionResult> RunAsync(ActionRequest r, CancellationToken ct)
    {
        if (r.Remainder.Length == 0) return ActionResult.Fail("Hangi programı kaldırayım?");
        var app = (await catalog()).Find(r.Remainder, Removable);
        if (app is null) return ActionResult.Fail($"\"{r.Remainder}\" adında kaldırılabilir bir program bulamadım.");
        if (app.UninstallString is not null)
        {
            var (file, args) = UninstallStringParser.Parse(app.UninstallString);
            Shell.RunVisible(file, args);
            return ActionResult.Done($"{app.Name} için kaldırma penceresi açıldı.");
        }
        Shell.RunVisible("winget", ["uninstall", "--name", app.Name, "--exact"]);
        return ActionResult.Done($"{app.Name} kaldırılıyor (winget).");
    }

    static bool Removable(InstalledApp a) => a.UninstallString is not null || a.AppId?.Contains('!') == true;   // '!' = mağaza uygulaması
}
