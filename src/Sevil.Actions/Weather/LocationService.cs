using System.Net.Http;
using System.Text.Json;
using Windows.Devices.Geolocation;

namespace Sevil.Actions.Weather;

/// <summary>
/// Bilgisayarın konumu. Sıra: ayarlardaki elle yazılan konum → Windows konum hizmeti (açıksa, ilçe düzeyinde) →
/// internet adresinden şehir (yaklaşık). Sonuç bir saat saklanır.
/// </summary>
public sealed class LocationService(Func<string> manual)
{
    Place? _cached;
    string _cachedFor = "";
    DateTime _cachedAt;

    public async Task<(Place Place, string Source)?> GetAsync(CancellationToken ct)
    {
        var m = manual().Trim();
        if (_cached is not null && _cachedFor == m && DateTime.Now - _cachedAt < TimeSpan.FromHours(1)) return (_cached, "önbellek");
        (Place, string)? found = null;
        if (m.Length > 0 && await WeatherClient.FindCityAsync(m, ct) is { } p) found = (p with { Label = m }, "ayarlar");
        found ??= await FromWindowsAsync(ct) is { } w ? (w, "windows") : null;
        found ??= await FromIpAsync(ct) is { } i ? (i, "ip") : null;
        if (found is null) return null;
        (_cached, _cachedFor, _cachedAt) = (found.Value.Item1, m, DateTime.Now);
        return found;
    }

    static async Task<Place?> FromWindowsAsync(CancellationToken ct)
    {
        try
        {
            if (await Geolocator.RequestAccessAsync() != GeolocationAccessStatus.Allowed) return null;
            var pos = await new Geolocator { DesiredAccuracy = PositionAccuracy.Default }
                .GetGeopositionAsync(TimeSpan.FromMinutes(30), TimeSpan.FromSeconds(4)).AsTask(ct);
            var (lat, lon) = (pos.Coordinate.Point.Position.Latitude, pos.Coordinate.Point.Position.Longitude);
            return new Place(lat, lon, await ReverseAsync(lat, lon, ct) ?? "bulunduğun yer");
        }
        catch (Exception e) when (e is UnauthorizedAccessException or OperationCanceledException or System.Runtime.InteropServices.COMException) { return null; }
    }

    /// <summary>Koordinat → "Gölbaşı, Ankara" (OpenStreetMap Nominatim).</summary>
    static async Task<string?> ReverseAsync(double lat, double lon, CancellationToken ct)
    {
        try
        {
            var url = FormattableString.Invariant($"https://nominatim.openstreetmap.org/reverse?format=jsonv2&zoom=12&accept-language=tr&lat={lat:0.####}&lon={lon:0.####}");
            using var doc = JsonDocument.Parse(await WeatherClient.Http.GetStringAsync(url, ct));
            if (!doc.RootElement.TryGetProperty("address", out var a)) return null;
            string? Get(params string[] keys) => keys.Select(k => a.TryGetProperty(k, out var v) ? v.GetString() : null).FirstOrDefault(v => !string.IsNullOrEmpty(v));
            var district = Get("town", "suburb", "city_district", "county", "village");
            var province = Get("province", "state", "city");
            return district is null ? province : province is null || province == district ? district : $"{district}, {province}";
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException) { return null; }
    }

    static async Task<Place?> FromIpAsync(CancellationToken ct)
    {
        try
        {
            using var doc = JsonDocument.Parse(await WeatherClient.Http.GetStringAsync("https://ipwho.is/?fields=success,city,region,latitude,longitude", ct));
            var r = doc.RootElement;
            if (!r.TryGetProperty("success", out var ok) || !ok.GetBoolean()) return null;
            var city = r.GetProperty("city").GetString();
            var region = r.GetProperty("region").GetString();
            var label = string.IsNullOrEmpty(city) ? region : string.IsNullOrEmpty(region) || region == city ? city : $"{city}, {region}";
            return new Place(r.GetProperty("latitude").GetDouble(), r.GetProperty("longitude").GetDouble(), label ?? "bulunduğun yer");
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException) { return null; }
    }
}
