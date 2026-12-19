using System.Net.Http;
using Sevil.Core.Text;

namespace Sevil.Actions.Weather;

/// <summary>"hava nasıl", "yarın izmirde yağmur var mı": tarayıcı açmadan internetten tahmini alıp kısaca söyler.</summary>
public sealed class WeatherAction(LocationService location) : ISevilAction
{
    public string Intent => "weather";
    public bool NeedsConfirmation => false;

    public async Task<ActionResult> RunAsync(ActionRequest r, CancellationToken ct)
    {
        var offset = WeatherFormatter.DayOffset(r.Text, DateTime.Now);
        if (offset > 6) return ActionResult.Fail("En fazla 7 gün sonrasının tahminini söyleyebilirim.");
        try
        {
            Place place;
            var where = WeatherFormatter.StripDayWords(r.Remainder);
            if (where.Length > 0)
            {
                var city = await WeatherClient.FindCityAsync(where, ct);
                if (city is null) return ActionResult.Fail($"\"{where}\" diye bir yer bulamadım.");
                place = city;
            }
            else
            {
                var here = await location.GetAsync(ct);
                if (here is null) return ActionResult.Fail("Konumunu bulamadım. Ayarlardan konum yazabilirsin.");
                place = here.Value.Place;
            }
            var forecast = await WeatherClient.ForecastAsync(place.Lat, place.Lon, ct);
            return ActionResult.Done(WeatherFormatter.Describe(forecast, place.Label, offset));
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            return ActionResult.Fail("Hava durumuna ulaşamadım; internet bağlantısını kontrol et.");
        }
    }
}
