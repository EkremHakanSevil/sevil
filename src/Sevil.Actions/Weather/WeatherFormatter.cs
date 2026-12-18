namespace Sevil.Actions.Weather;

public sealed record HourPoint(DateTime Time, double Temp, int PrecipProbability, int Code);
public sealed record DayPoint(DateOnly Date, double Max, double Min, int PrecipProbability, int Code);
public sealed record Forecast(DateTime Now, double CurrentTemp, int CurrentCode, IReadOnlyList<HourPoint> Hours, IReadOnlyList<DayPoint> Days);

/// <summary>Open-Meteo tahminini kısa Türkçe cümlelere çevirir ("18:00'den sonra yağmur bekleniyor").</summary>
public static class WeatherFormatter
{
    const int RainProbability = 50;

    static readonly System.Globalization.CultureInfo Tr = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");

    // Uzun adlar önce: "cumartesi" "cuma" ile, "pazartesi" "pazar" ile başlıyor.
    static readonly (string Key, DayOfWeek Day)[] Weekdays =
    [
        ("pazartesi", DayOfWeek.Monday), ("cumartesi", DayOfWeek.Saturday), ("sali", DayOfWeek.Tuesday), ("carsamba", DayOfWeek.Wednesday),
        ("persembe", DayOfWeek.Thursday), ("cuma", DayOfWeek.Friday), ("pazar", DayOfWeek.Sunday),
    ];

    /// <summary>Metindeki gün: bugün 0, "yarın" 1, "öbür gün" 2, "3 gün sonra" 3, "cuma" gelecek cuma (bugün cumaysa 0).</summary>
    public static int DayOffset(string text, DateTime now)
    {
        var words = Sevil.Core.Text.TextNormalizer.Key(text).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < words.Length; i++)
        {
            var w = words[i];
            if (w.StartsWith("yarin")) return 1;
            if ((w is "obur" or "ertesi" or "obir") && i + 1 < words.Length && words[i + 1].StartsWith("gun")) return 2;
            if (int.TryParse(w, out var n) && i + 2 < words.Length && words[i + 1].StartsWith("gun") && words[i + 2].StartsWith("sonra")) return n;
            foreach (var (key, day) in Weekdays)
                if (w.StartsWith(key)) return ((int)day - (int)now.DayOfWeek + 7) % 7;
        }
        return 0;
    }

    /// <summary>Yer adından gün sözlerini atar: "cuma" şehir sanılmasın (Cumana!), "yarın izmir" → "izmir".</summary>
    public static string StripDayWords(string place)
    {
        var words = place.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        var keys = words.Select(w => Sevil.Core.Text.TextNormalizer.Key(w)).ToList();
        var keep = new List<string>();
        for (var i = 0; i < words.Count; i++)
        {
            var k = keys[i];
            var isDay = k.StartsWith("yarin") || k.StartsWith("bugun") || k is "obur" or "ertesi" or "obir" || k.StartsWith("gun") || k.StartsWith("sonra")
                || k.StartsWith("hafta") || int.TryParse(k, out _) || Weekdays.Any(d => k.StartsWith(d.Key));
            if (!isDay) keep.Add(words[i]);
        }
        return string.Join(' ', keep);
    }

    public static string Describe(Forecast f, string place, bool tomorrow) => Describe(f, place, tomorrow ? 1 : 0);

    public static string Describe(Forecast f, string place, int dayOffset)
    {
        var date = DateOnly.FromDateTime(f.Now).AddDays(dayOffset);
        var day = f.Days.FirstOrDefault(d => d.Date == date);
        if (day is null) return $"{place} için tahmin alınamadı.";
        var future = dayOffset > 0;
        var hours = f.Hours.Where(h => DateOnly.FromDateTime(h.Time) == date && (future || h.Time.Hour >= f.Now.Hour)).ToList();
        var rain = Precipitation(hours, f.Now, future);
        var label = dayOffset == 1 ? "Yarın" : date.ToString("dddd (d MMMM)", Tr) is var s ? char.ToUpper(s[0], Tr) + s[1..] : "";
        return future
            ? $"{label} {place}: {T(day.Min)} ile {T(day.Max)} arası, {Sky(day.Code)}. {rain}"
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
