using Jarvis.Core;
using Jarvis.Core.Features;
using Jarvis.Core.Intent;
using Jarvis.Core.Learning;

namespace Jarvis.Tests;

public class AssistantTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "jarvis-test-" + Guid.NewGuid());

    static readonly IntentDef[] Intents =
    [
        new("app.open", ["aç", "başlat"], ["discordu aç", "steami aç", "chromeu başlat", "spotifyı aç", "whatsappı aç", "oyunu başlat"]),
        new("volume.down", [], ["sesi kıs", "sesi azalt", "sesi düşür", "sesi biraz kıs", "ses çok yüksek kıs"]),
        new("time.now", [], ["saat kaç", "saati söyle", "saat kaç oldu", "bugün tarih ne", "saati söyler misin"]),
        new("none", [], ["nasılsın", "bana fıkra anlat", "pizza sipariş et", "teşekkürler", "şiir yaz", "hava güzel"]),
    ];

    async Task<Assistant> Make(JarvisSettings? s = null)
    {
        var a = new Assistant(new ZeroEmbedder(), Intents, new LearningStore(_dir), s ?? new JarvisSettings());
        await a.TrainAsync();
        return a;
    }

    [Fact]
    public async Task Confident_Executes_WithRemainder()
    {
        var d = Assert.Single((await Make()).Decide("discordu aç"));
        var e = Assert.IsType<Execute>(d);
        Assert.Equal("app.open", e.Intent);
        Assert.Equal("discord", e.Remainder);
    }

    [Fact]
    public async Task MidConfidence_Chooses()
    {
        var a = await Make(new JarvisSettings { ExecuteThreshold = 1.01f, AskThreshold = 0f });
        var c = Assert.IsType<Choose>(Assert.Single(a.Decide("sesi kıs")));
        Assert.Equal("volume.down", c.Options[0].Intent);
        Assert.DoesNotContain(c.Options, o => o.Intent == "none");
    }

    [Fact]
    public async Task NotACommand_IsUnknown_AndLogged()
    {
        var a = await Make();
        Assert.IsType<Unknown>(Assert.Single(a.Decide("bana fıkra anlat")));
        Assert.Contains("bana fıkra anlat", File.ReadAllText(Path.Combine(_dir, LearningStore.UnknownFile)));
    }

    [Fact]
    public async Task TwoCommands_TwoDecisions()
    {
        var d = (await Make(new JarvisSettings { ExecuteThreshold = 0.3f })).Decide("spotifyı aç sonra sesi kıs");
        Assert.Equal(["app.open", "volume.down"], d.Cast<Execute>().Select(e => e.Intent));
    }

    [Fact]
    public async Task Teach_LearnsNewPhrase()
    {
        var a = await Make();
        var done = new TaskCompletionSource();
        a.Retrained += () => done.TrySetResult();
        a.Teach("ateşle şu steami", "app.open");
        await done.Task.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Contains(("ateşle şu steami", "app.open"), new LearningStore(_dir).Learned);
        Assert.Equal("app.open", Assert.IsType<Execute>(Assert.Single(a.Decide("ateşle şu steami"))).Intent);
    }

    [Fact]
    public async Task Alias_IsApplied()
    {
        var a = await Make(new JarvisSettings { Aliases = new() { ["dc"] = "discord" } });
        Assert.Equal("discord", Assert.IsType<Execute>(Assert.Single(a.Decide("dcyi aç"))).Remainder);
    }

    [Fact]
    public void Settings_RoundTrip_AndCorruptFallsBack()
    {
        var s = new JarvisSettings { Hotkey = "F13", ExecuteThreshold = 0.8f };
        SettingsStore.Save(_dir, s);
        Assert.Equal("F13", SettingsStore.Load(_dir).Hotkey);
        File.WriteAllText(Path.Combine(_dir, SettingsStore.FileName), "{bozuk");
        Assert.Equal("Ctrl+Alt+J", SettingsStore.Load(_dir).Hotkey);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    sealed class ZeroEmbedder : IEmbedder
    {
        public int Dimension => 4;
        public float[] Embed(string text) => new float[4];
    }
}
