using Sevil.Core.Intent;
using Sevil.Core.Slots;

namespace Sevil.Tests;

public class SlotTests
{
    static readonly string[] Apps = ["WhatsApp", "Steam", "Spotify", "Discord", "Google Chrome", "Visual Studio Code", "Notepad++"];

    static IntentDef Def(string id, params string[] keywords) => new(id, keywords, []);

    [Theory]
    [InlineData("vatsap", "WhatsApp")]
    [InlineData("discrod", "Discord")]
    [InlineData("chrome", "Google Chrome")]
    [InlineData("vs code", "Visual Studio Code")]
    [InlineData("spotfiy", "Spotify")]
    public void Best_FindsApp(string query, string expected) =>
        Assert.Equal(expected, FuzzyMatcher.Best(query, Apps)?.Candidate);

    [Fact]
    public void Best_NoCandidateAboveThreshold_ReturnsNull() => Assert.Null(FuzzyMatcher.Best("asdfgh", Apps));

    [Theory]
    [InlineData("spotifydan gods plan başlat", "gods plan")]
    [InlineData("spotifyda tarkan kuzu kuzu oynat", "tarkan kuzu kuzu")]
    [InlineData("spotifydan duman bu akşam aç", "duman bu akşam")]
    [InlineData("tarkan şımarık çalsana", "tarkan şımarık")]
    public void Remainder_MusicPlay_RealKeywords(string text, string expected)
    {
        var def = IntentData.LoadDirectory(Path.Combine(TestModel.RepoRoot, "data", "intents")).Single(d => d.Id == "music.play");
        Assert.Equal(expected, SlotExtractor.Remainder(text, def));
    }

    [Theory]
    [InlineData("whatsappı aç", "app.open", "whatsapp")]
    [InlineData("Steam'i açsana ya", "app.open", "steam")]
    [InlineData("lütfen discordu kaldırır mısın", "app.uninstall", "discord")]
    [InlineData("spotifyda tarkan şımarık çal", "music.play", "tarkan şımarık")]
    [InlineData("googleda hava durumu ara", "web.search", "hava durumu")]
    [InlineData("spotfydan tarkan çal", "music.play", "tarkan")]
    public void Remainder_StripsCommandWords(string text, string intent, string expected)
    {
        var keywords = intent switch
        {
            "app.open" => new[] { "aç", "açsana", "başlat" },
            "app.uninstall" => ["kaldır", "kaldırır", "sil"],
            "music.play" => ["çal", "spotifyda", "spotifydan", "spotify"],
            _ => ["ara", "googleda"],
        };
        Assert.Equal(expected, SlotExtractor.Remainder(text, Def(intent, keywords)));
    }

    [Theory]
    [InlineData("sesi yüzde elli yap", 50)]
    [InlineData("sesi 30 yap", 30)]
    [InlineData("sesi 80'e getir", 80)]
    [InlineData("on beş dakika sonra haber ver", 15)]
    [InlineData("yüz yap", 100)]
    [InlineData("yarım saat", 30)]
    public void Number_Parses(string text, int expected)
    {
        Assert.True(NumberParser.TryParse(text, out var v));
        Assert.Equal(expected, v);
    }

    [Fact]
    public void Number_NoNumber_ReturnsFalse() => Assert.False(NumberParser.TryParse("sesi aç", out _));

    static IntentPrediction Fake(string part) => part.Contains("sezen") || part.Contains("tarkan çal") && !part.Contains("spotify")
        ? new IntentPrediction("none", 0.3f, [])
        : new IntentPrediction("x", 0.9f, []);

    [Fact]
    public void Split_KeepsWholeWhenPartIsNotCommand() =>
        Assert.Single(CommandSplitter.Split("spotifyda sezen aksu ve tarkan çal", Fake));

    [Fact]
    public void Split_TwoCommands() =>
        Assert.Equal(["spotifyı aç", "sesi kıs"], CommandSplitter.Split("spotifyı aç sonra sesi kıs", Fake));

    [Fact]
    public void Split_AtMostThree() =>
        Assert.Equal(3, CommandSplitter.Split("a aç ve b aç ve c aç ve d aç", Fake).Count);
}
