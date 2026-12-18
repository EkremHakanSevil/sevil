using Jarvis.Actions;
using Jarvis.Actions.Apps;
using Jarvis.Actions.Os;

namespace Jarvis.Tests;

public class ActionTests
{
    sealed class FakeAction(bool confirm) : IJarvisAction
    {
        public int Runs;
        public string Intent => "fake";
        public bool NeedsConfirmation => confirm;
        public Task<ActionResult> RunAsync(ActionRequest r, CancellationToken ct) { Runs++; return Task.FromResult(ActionResult.Done("ok")); }
    }

    static readonly ActionRequest Req = new("x", "fake", "");

    [Fact]
    public async Task Router_ConfirmRequired_NotRunWithoutConfirmation()
    {
        var a = new FakeAction(true);
        var r = await new ActionRouter([a]).RunAsync(Req, confirmed: false);
        Assert.False(r.Ok);
        Assert.Equal(0, a.Runs);
    }

    [Fact]
    public async Task Router_ConfirmRequired_RunsWhenConfirmed()
    {
        var a = new FakeAction(true);
        Assert.True((await new ActionRouter([a]).RunAsync(Req, confirmed: true)).Ok);
        Assert.Equal(1, a.Runs);
    }

    [Fact]
    public async Task Router_UnknownIntent_Fails() =>
        Assert.False((await new ActionRouter([]).RunAsync(Req with { Intent = "yok" }, true)).Ok);

    [Fact]
    public void Catalog_EveryTrainedIntentHasAnAction()
    {
        var intents = Jarvis.Core.Intent.IntentData.LoadDirectory(Path.Combine(TestModel.RepoRoot, "data", "intents"));
        var router = new ActionRouter(ActionCatalog.Create(() => Task.FromResult(new AppCatalog([])), new TimerService()));
        foreach (var i in intents.Where(i => i.Id != "none")) Assert.True(router.Knows(i.Id), i.Id);
    }

    [Fact]
    public void Catalog_DangerousActionsNeedConfirmation()
    {
        var router = new ActionRouter(ActionCatalog.Create(() => Task.FromResult(new AppCatalog([])), new TimerService()));
        foreach (var id in new[] { "app.uninstall", "power.shutdown", "power.restart", "power.sleep" })
            Assert.True(router.NeedsConfirmation(new ActionRequest("", id, "")), id);
    }

    [Theory]
    [InlineData("\"C:\\Program Files\\App X\\unins000.exe\" /SILENT", "C:\\Program Files\\App X\\unins000.exe", "/SILENT")]
    [InlineData("C:\\Program Files\\Foo\\uninstall.exe --remove", "C:\\Program Files\\Foo\\uninstall.exe", "--remove")]
    [InlineData("MsiExec.exe /I{12345678-1234-1234-1234-123456789ABC}", "MsiExec.exe", "/X{12345678-1234-1234-1234-123456789ABC}")]
    public void UninstallString_Parses(string s, string file, string arg)
    {
        var (f, args) = UninstallStringParser.Parse(s);
        Assert.Equal(file, f);
        Assert.Equal([arg], args);
    }

    [Fact]
    public void TimeFormatter_Turkish() =>
        Assert.Equal("Saat 14:05, 18 Aralık Cuma", TimeFormatter.Format(new DateTime(2026, 12, 18, 14, 5, 0)));

    [Theory]
    [InlineData("10 dakika sonra haber ver", 600)]
    [InlineData("30 saniye için zamanlayıcı", 30)]
    [InlineData("1 saatlik alarm kur", 3600)]
    [InlineData("yarım saat sonra haber ver", 1800)]
    [InlineData("20 dk sayaç başlat", 1200)]
    public void Timer_ParsesDuration(string text, int seconds) =>
        Assert.Equal(TimeSpan.FromSeconds(seconds), TimerService.ParseDuration(text));

    [Fact]
    public async Task AppCatalog_LoadsRealApps()
    {
        var c = await AppCatalog.LoadAsync();
        Assert.NotEmpty(c.Apps);
        Assert.Contains(c.Apps, a => a.AppId is not null);
    }
}
