using System.Text.Json;
using Sevil.Actions.Weather;
using Sevil.Core.Intent;
using Sevil.Core.Slots;

namespace Sevil.Tests;

public class WeatherTests
{
    static readonly DateTime Now = new(2026, 12, 18, 10, 0, 0);

    static Forecast Make(int rainHour = -1, int rainCode = 61, int tomorrowRainHour = -1)
    {
        var hours = new List<HourPoint>();
        for (int d = 0; d < 2; d++)
            for (int h = 0; h < 24; h++)
            {
                var wet = (d == 0 && h >= rainHour && rainHour >= 0) || (d == 1 && h >= tomorrowRainHour && tomorrowRainHour >= 0);
                hours.Add(new HourPoint(Now.Date.AddDays(d).AddHours(h), 10, wet ? 70 : 5, wet ? rainCode : 2));
            }
        var days = new List<DayPoint> { new(DateOnly.FromDateTime(Now), 15.4, 5.6, 70, 3), new(DateOnly.FromDateTime(Now).AddDays(1), 9, 1, 80, 71) };
        return new Forecast(Now, 13.2, 2, hours, days);
    }

    [Fact]
    public void Today_RainLater_SaysHour()
    {
        Assert.Equal("Bugün Gölbaşı, Ankara: şu an 13°, parçalı bulutlu. En yüksek 15°, en düşük 6°. 18:00'den sonra yağmur bekleniyor (%70).",
            WeatherFormatter.Describe(Make(rainHour: 18), "Gölbaşı, Ankara", tomorrow: false));
    }

    [Fact]
    public void Today_Dry_SaysNoRain()
    {
        Assert.EndsWith("Bugün yağış beklenmiyor.", WeatherFormatter.Describe(Make(), "İzmir", false));
    }

    [Fact]
    public void Today_RainEarlierThisMorning_IsIgnored()
    {
        // Saat 10:00; sabah 06:00'daki yağış artık geçmişte. Bugünün geri kalanı kuru sayılmalı.
        var f = Make();
        var hours = f.Hours.Select(h => h.Time.Hour == 6 && h.Time.Date == Now.Date ? h with { PrecipProbability = 90, Code = 63 } : h).ToList();
        Assert.EndsWith("Bugün yağış beklenmiyor.", WeatherFormatter.Describe(f with { Hours = hours }, "İzmir", false));
    }

    [Fact]
    public void Tomorrow_Snow()
    {
        Assert.Equal("Yarın Erzurum: 1° ile 9° arası, karlı. 07:00'den sonra kar bekleniyor (%70).",
            WeatherFormatter.Describe(Make(tomorrowRainHour: 7, rainCode: 73), "Erzurum", tomorrow: true));
    }

    [Fact]
    public void Parse_OpenMeteoShape()
    {
        var json = """
        {"current":{"time":"2026-12-18T10:00","temperature_2m":12.6,"weather_code":3},
         "hourly":{"time":["2026-12-18T10:00","2026-12-18T11:00"],"temperature_2m":[12.6,13],"precipitation_probability":[10,null],"weather_code":[3,61]},
         "daily":{"time":["2026-12-18"],"temperature_2m_max":[14],"temperature_2m_min":[4],"precipitation_probability_max":[60],"weather_code":[61]}}
        """;
        var f = WeatherClient.Parse(JsonDocument.Parse(json).RootElement);
        Assert.Equal(new DateTime(2026, 12, 18, 10, 0, 0), f.Now);
        Assert.Equal(2, f.Hours.Count);
        Assert.Equal(0, f.Hours[1].PrecipProbability);
        Assert.Equal(61, f.Hours[1].Code);
        Assert.Equal(14, f.Days[0].Max);
    }

    [Theory]
    [InlineData("izmirde hava kac derece", "izmir")]
    [InlineData("yarın hava nasıl olacak", "")]
    [InlineData("Ankara'da yarın kar yağar mı", "ankara")]
    [InlineData("hava durumu", "")]
    public void Remainder_IsCity(string text, string expected)
    {
        var def = IntentData.LoadDirectory(Path.Combine(TestModel.RepoRoot, "data", "intents")).Single(d => d.Id == "weather");
        Assert.Equal(expected, SlotExtractor.Remainder(text, def));
    }
}

public class LlmTextTests
{
    [Theory]
    [InlineData("{\"intent\":\"weather\",\"arg\":\"dışarısı\"}", "")]
    [InlineData("{\"intent\":\"weather\",\"arg\":\"İzmir\"}", "İzmir")]
    public void Router_Parse_DropsNonPlaceWeatherArg(string json, string arg) =>
        Assert.Equal(arg, Sevil.Actions.Llm.LlmRouter.Parse(json)?.Arg);

    [Theory]
    [InlineData("Bir. İki. Üç.", 2, "Bir. İki.")]
    [InlineData("Ben S.E.V.I.L. Sana yardım ederim. Başka?", 1, "Ben S.E.V.I.L.")]
    [InlineData("Ben S.E.V.I.L. Sana yardım ederim. Başka?", 2, "Ben S.E.V.I.L. Sana yardım ederim.")]
    [InlineData("Uzunluğu 1.355 km. Bitti.", 1, "Uzunluğu 1.355 km.")]
    [InlineData("Nokta yok", 2, "Nokta yok")]
    [InlineData("A. Einstein fizikçidir. Bitti.", 1, "A. Einstein fizikçidir.")]
    public void FirstSentences_KeepsAbbreviations(string text, int n, string expected) =>
        Assert.Equal(expected, Sevil.Actions.Llm.LocalLlm.FirstSentences(text, n));

    [Fact]
    public void Clean_StripsMarkdownAndThink() =>
        Assert.Equal("Einstein bir fizikçidir. Görelilik.",
            Sevil.Actions.Llm.LocalLlm.Clean("<think>\n\n</think>\n**Einstein** bir fizikçidir.\n- Görelilik.<|im_end|>"));

    [Theory]
    [InlineData("{\"intent\":\"music.play\",\"arg\":\"drake\"}", "music.play", "drake")]
    [InlineData("{\"intent\":\"uydurma\",\"arg\":\"\"}", null, null)]
    [InlineData("bozuk", null, null)]
    public void Router_Parse(string json, string? intent, string? arg)
    {
        var r = Sevil.Actions.Llm.LlmRouter.Parse(json);
        Assert.Equal(intent, r?.Intent);
        Assert.Equal(arg, r?.Arg);
    }

    [Theory]
    [InlineData("einstein", "Albert Einstein", true)]
    [InlineData("galatasaray", "Galatasaray SK", true)]
    [InlineData("türkiyenin en uzun nehri", "Kızılırmak Kızılırmak, Türkiye'nin en uzun nehridir.", true)]
    [InlineData("osmanlı devleti", "Mozart Avusturyalı besteci.", false)]
    [InlineData("türkiyenin uzun nehri", "Türkiye Türkiye, Anadolu ve Trakya'da bir ülkedir.", false)]
    public void Wiki_Related(string topic, string title, bool expected) =>
        Assert.Equal(expected, Sevil.Actions.Web.AnswerAction.Related(topic, title));
}

public class GameTests
{
    [Fact]
    public void ParseAcf_ReadsNameAndId()
    {
        var g = Sevil.Actions.Apps.GameLibraries.ParseAcf("\"AppState\"\n{\n\t\"appid\"\t\t\"4080220\"\n\t\"name\"\t\t\"EA SPORTS FC™ 27\"\n}");
        Assert.Equal("EA SPORTS FC™ 27", g?.Name);
        Assert.Equal("steam://rungameid/4080220", g?.AppId);
        Assert.Null(Sevil.Actions.Apps.GameLibraries.ParseAcf("\"appid\" \"228980\"\n\"name\" \"Steamworks Common Redistributables\""));
    }

    [Theory]
    [InlineData("fifa", "EA SPORTS FC™ 27")]
    [InlineData("fıfa", "EA SPORTS FC™ 27")]
    [InlineData("lol", "League of Legends")]
    [InlineData("discord", "Discord")]
    public void Find_KnowsGameNicknames(string query, string expected)
    {
        var catalog = new Sevil.Actions.Apps.AppCatalog([
            new("EA SPORTS FC™ 27", "steam://rungameid/4080220", null), new("League of Legends", "x", null),
            new("Discord", "y", null), new("EA", "z", null), new("Steam", "s", null)]);
        Assert.Equal(expected, catalog.Find(query)?.Name);
    }
}

public class BluetoothTests
{
    static readonly Sevil.Actions.Platform.BtAudioDevice Pods = new("Ali’s AirPods", "Kulaklıklar (Ali’s AirPods Stereo)", false);
    static readonly Sevil.Actions.Platform.BtAudioDevice Jbl = new("JBL Flip 6", "Hoparlör (JBL Flip 6)", true);

    [Theory]
    [InlineData("Kulaklıklar (Ali’s AirPods Stereo)", "Ali’s AirPods")]
    [InlineData("Kulaklık (Ali’s AirPods Hands-Free AG Audio)", "Ali’s AirPods")]
    [InlineData("Kulaklık (Ali’s AirPods - Find My Hands-Free AG Audio)", "Ali’s AirPods")]
    public void DeviceName_StripsProfile(string endpoint, string expected) =>
        Assert.Equal(expected, Sevil.Actions.Platform.BluetoothAudio.DeviceName(endpoint));

    [Theory]
    [InlineData("airpodsumu", "Ali’s AirPods")]
    [InlineData("jbl", "JBL Flip 6")]
    [InlineData("", "JBL Flip 6")]          // ad yoksa bağlı olan
    [InlineData("kulaklığımı", "JBL Flip 6")]
    [InlineData("sony", null)]
    public void Pick_ByName(string said, string? expected) =>
        Assert.Equal(expected, Sevil.Actions.Os.BluetoothAction.Pick([Pods, Jbl], said)?.Name);

    [Fact]
    public void Pick_SingleDevice_GenericWord() =>
        Assert.Equal("Ali’s AirPods", Sevil.Actions.Os.BluetoothAction.Pick([Pods], "kulaklığı")?.Name);
}

public class SongResolverTests
{
    static readonly Sevil.Actions.Media.Track[] Catalog =
    [
        new("Future", "Life Is Good (feat. Drake)"),
        new("Future", "WAIT FOR U (feat. Drake & Tems)"),
        new("Drake & Future", "Jumpman"),
        new("Rihanna", "Work (feat. Drake)"),
        new("Drake", "God's Plan"),
        new("Red Velvet", "Future"),
    ];

    [Theory]
    [InlineData("abi futurela drakenin bir feati vardı onu", true)]
    [InlineData("future drake ortak bi şarkısı vardı onu aç hele", true)]
    [InlineData("gods plan", false)]
    [InlineData("tarkan kuzu kuzu", false)]
    public void NeedsResolving(string query, bool expected) =>
        Assert.Equal(expected, Sevil.Actions.Media.SongResolver.NeedsResolving(query));

    [Fact]
    public void Pick_BothArtistsMustBeCredited_TitleInNameDoesNotCount()
    {
        var picked = Sevil.Actions.Media.SongResolver.Pick(Catalog, new(["Future", "Drake"], ""));
        Assert.Equal(["Life Is Good", "WAIT FOR U", "Jumpman"], picked.Select(t => t.BareName));
    }

    [Fact]
    public void Pick_GivenTitleComesFirst()
    {
        var picked = Sevil.Actions.Media.SongResolver.Pick(Catalog, new(["Drake"], "Jumpman"));
        Assert.Equal("Jumpman", picked[0].BareName);
    }

    [Fact]
    public void Parse_ReadsArtistsAndTitle()
    {
        var q = Sevil.Actions.Media.SongResolver.Parse("{\"artists\":[\"Future\",\"Drake\"],\"title\":\"\"}");
        Assert.Equal(["Future", "Drake"], q!.Artists);
        Assert.Null(Sevil.Actions.Media.SongResolver.Parse("{\"artists\":[],\"title\":\"\"}"));
    }

    [Fact]
    public void StripHints_DropsDescriptionWords() =>
        Assert.Equal("futurela drakenin", Sevil.Actions.Media.SongResolver.StripHints("abi futurela drakenin bir feati vardı onu"));
}

public class WebSearchTests
{
    const string Html = """
        <div class="result results_links results_links_deep web-result ">
          <h2 class="result__title"><a rel="nofollow" class="result__a" href="//duckduckgo.com/l/?uddg=https%3A%2F%2Fwww.ornek.com%2Fhaber%2F1&amp;rut=abc">Yeni <b>teknik direktör</b> belli oldu</a></h2>
          <div class="result__extras"><a class="result__url" href="x">ornek.com</a></div>
          <a class="result__snippet" href="//duckduckgo.com/l/?uddg=https%3A%2F%2Fwww.ornek.com%2Fhaber%2F1">Takım yeni <b>teknik direktörü</b> ile 2 yıllık sözleşme imzaladı &amp; açıkladı.</a>
        </div>
        <div class="result results_links results_links_deep web-result result--ad">
          <h2 class="result__title"><a rel="nofollow" class="result__a" href="https://duckduckgo.com/y.js?ad_domain=reklam.com">Reklam</a></h2>
          <a class="result__snippet" href="x">Satın al</a>
        </div>
        """;

    [Fact]
    public void Parse_ReadsRealUrlTitleSnippet_SkipsAds()
    {
        var r = Assert.Single(Sevil.Actions.Web.WebSearch.ParseDuckDuckGo(Html));
        Assert.Equal("https://www.ornek.com/haber/1", r.Url);
        Assert.Equal("ornek.com", r.Site);
        Assert.Equal("Yeni teknik direktör belli oldu", r.Title);
        Assert.Equal("Takım yeni teknik direktörü ile 2 yıllık sözleşme imzaladı & açıkladı.", r.Snippet);
    }

    [Fact]
    public void ParseBing_DecodesRedirectUrl()
    {
        const string bing = """<li class="b_algo" data-id><h2><a target="_blank" href="https://www.bing.com/ck/a?!&amp;&amp;p=1&amp;u=a1aHR0cHM6Ly93d3cub3JuZWsuY29tLnRyL2hhYmVyLzE&amp;ntb=1"><strong>Yeni</strong> teknik direkt&#246;r</a></h2><div class="b_caption"><p class="b_lineclamp2"><span class="news_dt">2 saat önce</span>&nbsp;&#0183; Kulüp açıkladı …<a class="b_algoReadMore" href="x">Devamını oku</a></p></div></li>""";
        var r = Assert.Single(Sevil.Actions.Web.WebSearch.ParseBing(bing));
        Assert.Equal("https://www.ornek.com.tr/haber/1", r.Url);
        Assert.Equal("Yeni teknik direktör", r.Title);
        Assert.Equal("2 saat önce · Kulüp açıkladı …", r.Snippet);
    }

    [Fact]
    public void Relevant_PicksMatchingParagraphs_SkipsScriptsAndMenus()
    {
        var page = "<nav><p>Ana sayfa menü bağlantıları teknik direktör spor haberleri listesi burada duruyor</p></nav>" +
                   "<p>Hava bugün güneşli olacak, meteoroloji uyardı ve hafta sonu yağmur beklendiğini açıkladı.</p>" +
                   "<p>Kulüp, yeni teknik direktörü Ahmet Yılmaz ile iki yıllık sözleşme imzaladığını duyurdu.</p>" +
                   "<script>var p = '<p>teknik direktör teknik direktör</p>';</script>";
        var text = Sevil.Actions.Web.WebSearch.Relevant(page, "takımın teknik direktörü kim", 500);
        Assert.Contains("Ahmet Yılmaz", text);
        Assert.DoesNotContain("meteoroloji", text);
        Assert.DoesNotContain("menü", text);
    }
}

public class ConversationTests
{
    [Theory]
    [InlineData("peki ya cuma?", true)]
    [InlineData("izmirde?", false)]   // işaret kelimesi yok: ShortAndUnclear karar verir
    [InlineData("ne zaman öldü", true)]
    [InlineData("daha kısa anlat", true)]
    [InlineData("spotifydan drake god's plan şarkısını çal lütfen hemen şimdi", false)]
    [InlineData("discordu bilgisayardan kaldır", false)]
    public void LooksLikeFollowUp(string text, bool expected) =>
        Assert.Equal(expected, Sevil.Actions.Llm.FollowUpRewriter.LooksLikeFollowUp(text));

    [Fact]
    public void Conversation_ForgetsAfterSilence_KeepsLastThree()
    {
        var c = new Sevil.Actions.Llm.Conversation(keep: 3, forget: TimeSpan.FromMinutes(5));
        var t0 = new DateTime(2026, 12, 18, 10, 0, 0);
        for (var i = 0; i < 4; i++) c.Add(new($"istek {i}", "answer", "cevap", t0.AddMinutes(i)));
        Assert.Equal(["istek 1", "istek 2", "istek 3"], c.Recent(t0.AddMinutes(4)).Select(t => t.User));
        Assert.Empty(c.Recent(t0.AddMinutes(9)));
    }

    [Theory]
    [InlineData("cuma hava nasıl", "cuma hava nasıl")]
    [InlineData("\"cuma hava nasıl\"", "cuma hava nasıl")]
    [InlineData("", "peki ya cuma?")]
    public void Accept_TrimsQuotes_FallsBackWhenEmpty(string rewritten, string expected) =>
        Assert.Equal(expected, Sevil.Actions.Llm.FollowUpRewriter.Accept("peki ya cuma?", rewritten));

    [Theory]
    [InlineData("hava nasıl", 0)]
    [InlineData("yarın hava nasıl", 1)]
    [InlineData("öbür gün yağmur var mı", 2)]
    [InlineData("3 gün sonra hava", 3)]
    [InlineData("cuma hava nasıl", 0)]          // 18 Aralık 2026 cuma
    [InlineData("cumartesi izmirde hava", 1)]
    [InlineData("pazartesi hava", 3)]
    public void Weather_DayOffset(string text, int expected) =>
        Assert.Equal(expected, Sevil.Actions.Weather.WeatherFormatter.DayOffset(text, new DateTime(2026, 12, 18, 12, 0, 0)));

    [Theory]
    [InlineData("cuma", "")]
    [InlineData("yarın izmir", "izmir")]
    [InlineData("cumartesi kadıköy", "kadıköy")]
    [InlineData("istanbul", "istanbul")]
    public void Weather_StripDayWords(string place, string expected) =>
        Assert.Equal(expected, Sevil.Actions.Weather.WeatherFormatter.StripDayWords(place));

    [Fact]
    public void Answer_DropsSentencesAboutSources() =>
        Assert.Equal("Einstein 1955'te öldü.",
            Sevil.Actions.Web.AnswerAction.DropSourceTalk("Einstein 1955'te öldü. Bu bilgi çeşitli kaynaklarda doğrulanmıştır."));
}
