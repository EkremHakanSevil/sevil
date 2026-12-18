using System.Diagnostics;
using Jarvis.Actions.Platform;
using Jarvis.Core.Slots;
using Jarvis.Core.Text;

namespace Jarvis.Actions.Apps;

public sealed class OpenAppAction(Func<Task<AppCatalog>> catalog) : IJarvisAction
{
    public string Intent => "app.open";
    public bool NeedsConfirmation => false;

    public async Task<ActionResult> RunAsync(ActionRequest r, CancellationToken ct)
    {
        if (r.Remainder.Length == 0) return ActionResult.Fail("Hangi programı açayım?");
        var app = (await catalog()).Find(r.Remainder, a => a.AppId is not null);
        if (app is null) return ActionResult.Fail($"\"{r.Remainder}\" adında bir program bulamadım.");
        Shell.Open(@"shell:AppsFolder\" + app.AppId);
        return ActionResult.Done($"{app.Name} açılıyor.");
    }
}

public sealed class CloseAppAction : IJarvisAction
{
    public string Intent => "app.close";
    public bool NeedsConfirmation => false;

    public async Task<ActionResult> RunAsync(ActionRequest r, CancellationToken ct)
    {
        if (r.Remainder.Length == 0) return ActionResult.Fail("Hangi programı kapatayım?");
        var windows = Process.GetProcesses().Where(p => p.MainWindowHandle != 0).ToList();
        var names = windows.Select(p => p.ProcessName).Concat(windows.Select(p => p.MainWindowTitle)).Where(n => n.Length > 0).Distinct();
        var hit = FuzzyMatcher.Best(r.Remainder, names, 0.7);
        if (hit is null) return ActionResult.Fail($"Açık bir \"{r.Remainder}\" penceresi bulamadım.");
        var targets = windows.Where(p => p.ProcessName == hit.Value.Candidate || p.MainWindowTitle == hit.Value.Candidate)
                             .Select(p => p.ProcessName).Distinct().ToList();
        foreach (var p in Process.GetProcesses().Where(p => targets.Contains(p.ProcessName) && p.MainWindowHandle != 0))
            p.CloseMainWindow();
        await Task.Delay(3000, ct);
        var label = Pretty(targets[0]);
        return Process.GetProcesses().Any(p => targets.Contains(p.ProcessName) && p.MainWindowHandle != 0)
            ? ActionResult.Fail($"{label} kapanmadı; kaydedilmemiş bir şey soruyor olabilir.")
            : ActionResult.Done($"{label} kapatıldı.");
    }

    static string Pretty(string processName) => processName.Length == 0 ? processName : char.ToUpper(processName[0]) + processName[1..];
}

public sealed class UninstallAppAction(Func<Task<AppCatalog>> catalog) : IJarvisAction
{
    public string Intent => "app.uninstall";
    public bool NeedsConfirmation => true;

    public string ConfirmQuestion(ActionRequest r)
    {
        var app = catalog().GetAwaiter().GetResult().Find(r.Remainder, Removable);
        return app is null ? $"\"{r.Remainder}\" bulunamadı." : $"{app.Name} bilgisayardan kaldırılsın mı? Bu geri alınamaz.";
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
