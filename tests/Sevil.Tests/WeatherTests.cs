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
