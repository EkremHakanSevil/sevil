using System.Globalization;
using System.Net.Http;
using System.Text.Json;

namespace Sevil.Actions.Weather;

/// <summary>Open-Meteo (anahtarsız, ücretsiz) tahmin ve şehir arama.</summary>
public static class WeatherClient
{
    internal static readonly HttpClient Http = CreateHttp();

    static HttpClient CreateHttp()
    {
        var h = new HttpClient { Timeout = TimeSpan.FromSeconds(6) };
        h.DefaultRequestHeaders.UserAgent.ParseAdd("Sevil-desktop-assistant/1.0");
        return h;
    }

    static string N(double v) => v.ToString("0.####", CultureInfo.InvariantCulture);

    public static async Task<Forecast> ForecastAsync(double lat, double lon, CancellationToken ct)
    {
        var url = $"https://api.open-meteo.com/v1/forecast?latitude={N(lat)}&longitude={N(lon)}&timezone=auto&forecast_days=2" +
                  "&current=temperature_2m,weather_code&hourly=temperature_2m,precipitation_probability,weather_code" +
                  "&daily=temperature_2m_max,temperature_2m_min,precipitation_probability_max,weather_code";
        using var doc = JsonDocument.Parse(await Http.GetStringAsync(url, ct));
        return Parse(doc.RootElement);
    }

    public static Forecast Parse(JsonElement r)
    {
        var cur = r.GetProperty("current");
        var h = r.GetProperty("hourly");
        var d = r.GetProperty("daily");
        var hours = new List<HourPoint>();
        var ht = h.GetProperty("time");
        for (int i = 0; i < ht.GetArrayLength(); i++)
            hours.Add(new HourPoint(Time(ht[i]), Num(h, "temperature_2m", i), (int)Num(h, "precipitation_probability", i), (int)Num(h, "weather_code", i)));
        var days = new List<DayPoint>();
        var dt = d.GetProperty("time");
        for (int i = 0; i < dt.GetArrayLength(); i++)
            days.Add(new DayPoint(DateOnly.ParseExact(dt[i].GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture),
                Num(d, "temperature_2m_max", i), Num(d, "temperature_2m_min", i), (int)Num(d, "precipitation_probability_max", i), (int)Num(d, "weather_code", i)));
        return new Forecast(Time(cur.GetProperty("time")), cur.GetProperty("temperature_2m").GetDouble(), cur.GetProperty("weather_code").GetInt32(), hours, days);
    }

    static DateTime Time(JsonElement e) => DateTime.ParseExact(e.GetString()!, "yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture);

    static double Num(JsonElement parent, string name, int i)
    {
        var v = parent.GetProperty(name)[i];
        return v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0;
    }

    /// <summary>"izmir" → koordinat ve "İzmir" gibi görünen ad.</summary>
    public static async Task<Place?> FindCityAsync(string name, CancellationToken ct)
    {
        var url = $"https://geocoding-api.open-meteo.com/v1/search?count=1&language=tr&name={Uri.EscapeDataString(name)}";
        using var doc = JsonDocument.Parse(await Http.GetStringAsync(url, ct));
        if (!doc.RootElement.TryGetProperty("results", out var res) || res.GetArrayLength() == 0) return null;
        var p = res[0];
        var label = p.GetProperty("name").GetString()!;
        if (p.TryGetProperty("admin1", out var a) && a.GetString() is { } admin && admin != label) label += ", " + admin;
        return new Place(p.GetProperty("latitude").GetDouble(), p.GetProperty("longitude").GetDouble(), label);
    }
}

public sealed record Place(double Lat, double Lon, string Label);
