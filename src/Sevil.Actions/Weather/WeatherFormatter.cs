namespace Sevil.Actions.Weather;

public sealed record HourPoint(DateTime Time, double Temp, int PrecipProbability, int Code);
public sealed record DayPoint(DateOnly Date, double Max, double Min, int PrecipProbability, int Code);
public sealed record Forecast(DateTime Now, double CurrentTemp, int CurrentCode, IReadOnlyList<HourPoint> Hours, IReadOnlyList<DayPoint> Days);

/// <summary>Open-Meteo tahminini kısa Türkçe cümlelere çevirir ("18:00'den sonra yağmur bekleniyor").</summary>
public static class WeatherFormatter
{
    const int RainProbability = 50;

    public static string Describe(Forecast f, string place, bool tomorrow)
    {
        var date = DateOnly.FromDateTime(f.Now).AddDays(tomorrow ? 1 : 0);
        var day = f.Days.FirstOrDefault(d => d.Date == date);
        if (day is null) return $"{place} için tahmin alınamadı.";
        var hours = f.Hours.Where(h => DateOnly.FromDateTime(h.Time) == date && (tomorrow || h.Time.Hour >= f.Now.Hour)).ToList();
        var rain = Precipitation(hours, f.Now, tomorrow);
        return tomorrow
            ? $"Yarın {place}: {T(day.Min)} ile {T(day.Max)} arası, {Sky(day.Code)}. {rain}"
            : $"Bugün {place}: şu an {T(f.CurrentTemp)}, {Sky(f.CurrentCode)}. En yüksek {T(day.Max)}, en düşük {T(day.Min)}. {rain}";
    }

    static string Precipitation(List<HourPoint> hours, DateTime now, bool tomorrow)
    {
        var wet = hours.FirstOrDefault(h => h.PrecipProbability >= RainProbability || IsWet(h.Code));
        if (wet is null) return tomorrow ? "Yağış beklenmiyor." : "Bugün yağış beklenmiyor.";
        var kind = Kind(wet.Code);
        var pct = wet.PrecipProbability > 0 ? $" (%{wet.PrecipProbability})" : "";
        if (!tomorrow && wet.Time.Hour <= now.Hour) return $"Şu an {kind} var ya da başlamak üzere{pct}.";
        return $"{wet.Time:HH}:00'den sonra {kind} bekleniyor{pct}.";
    }

    static string T(double c) => $"{Math.Round(c):0}°";

    static bool IsWet(int code) => code is >= 51 and <= 67 or >= 71 and <= 86 or >= 95;

    static string Kind(int code) => code switch
    {
        >= 71 and <= 77 or 85 or 86 => "kar",
        >= 95 => "gök gürültülü sağanak",
        >= 80 and <= 82 => "sağanak",
        _ => "yağmur",
    };

    /// <summary>WMO hava kodları.</summary>
    public static string Sky(int code) => code switch
    {
        0 => "açık",
        1 => "çoğunlukla açık",
        2 => "parçalı bulutlu",
        3 => "kapalı",
        45 or 48 => "sisli",
        >= 51 and <= 55 => "çiseliyor",
        56 or 57 or 66 or 67 => "dondurucu yağmur",
        61 => "hafif yağmurlu",
        63 => "yağmurlu",
        65 => "kuvvetli yağmurlu",
        >= 71 and <= 77 => "karlı",
        >= 80 and <= 82 => "sağanak yağışlı",
        85 or 86 => "kar sağanaklı",
        >= 95 => "gök gürültülü fırtına",
        _ => "değişken",
    };
}
