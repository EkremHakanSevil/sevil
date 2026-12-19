using Sevil.Actions.Platform;
using Sevil.Core.Slots;
using Sevil.Core.Text;

namespace Sevil.Actions.Os;

/// <summary>Ayar komutlarının metin tarafı (test edilebilir, Windows'a dokunmaz).</summary>
public static class SettingsText
{
    /// <summary>"parlaklığı 70 yap" → 70, "artır" → +20, "biraz kıs" → -10, "en yüksek" → 100. Anlaşılmazsa null.</summary>
    public static int? BrightnessTarget(string text, int current)
    {
        var key = TextNormalizer.Key(text);
        if (key.Contains("en yukse") || key.Contains("full") || key.Contains("sonuna kadar") || key.Contains("maksimum")) return 100;
        if (key.Contains("en dusu") || key.Contains("minimum")) return 0;
        var little = key.Contains("biraz") || key.Contains("azicik") || key.Contains("hafif");
        var step = little ? 10 : 20;
        var words = key.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        bool Has(params string[] stems) => words.Any(w => stems.Any(w.StartsWith));
        var up = Has("artir", "arttir", "yukselt", "cogalt", "aydinlat") || words.Any(w => w is "ac" or "aci" or "acar");
        var down = Has("azalt", "dusur", "kis", "karart") || key.Contains("cok parlak") || key.Contains("gozum") || key.Contains("goz yor");   // "ekran çok parlak, gözüm yanıyor"
        up |= key.Contains("cok karanlik") || key.Contains("goremiyorum") || key.Contains("cok koyu");
        // "parlaklığı 70 yap": sayı varsa o, yoksa yön.
        if (NumberParser.TryParse(text, out var n) && !key.Contains("yarim")) return Math.Clamp(n, 0, 100);
        if (down) return Math.Clamp(current - step, 0, 100);
        if (up) return Math.Clamp(current + step, 0, 100);
        return null;
    }

    static readonly (string[] Say, string[] Device)[] OutputWords =
    [
        (["hoparlor", "hoporlor", "speaker"], ["hoparlor", "speaker", "realtek", "hoparlorler"]),
        (["kulaklik", "kulakl", "headset", "headphone", "airpods", "airpod", "buds"], ["kulaklik", "headphone", "headset", "airpods", "buds", "hands-free", "kablosuz"]),
        (["monitor", "ekran", "tv", "televizyon", "hdmi"], ["hdmi", "display", "monitor", "nvidia", "amd high definition", "intel(r) display", "tv"]),
    ];

    /// <summary>
    /// İstenen ses çıkışını seçer: "hoparlöre geç", "kulaklığa al", aygıt adının bir parçası ("airpods", "logitech").
    /// Hedef söylenmediyse ya da bulunamazsa sıradaki aygıt (varsayılanın ardından gelen).
    /// </summary>
    public static AudioOutput? PickOutput(IReadOnlyList<AudioOutput> outputs, string text)
    {
        if (outputs.Count == 0) return null;
        var key = TextNormalizer.Key(text);
        var others = outputs.Where(o => !o.IsDefault).ToList();
        if (others.Count == 0) return null;

        foreach (var (say, device) in OutputWords)
        {
            if (!say.Any(key.Contains)) continue;
            var hit = others.FirstOrDefault(o => device.Any(d => TextNormalizer.Key(o.Name).Contains(d)));
            if (hit is not null) return hit;
        }
        // Aygıt adından en az 4 harflik bir kelime söylendiyse ("logitech", "airpods").
        var words = key.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => w.Length >= 4).ToList();
        var byName = others.FirstOrDefault(o => TextNormalizer.Key(o.Name).Split(' ', '(', ')', '-').Any(n => n.Length >= 4 && words.Any(w => w.StartsWith(n) || n.StartsWith(w))));
        if (byName is not null) return byName;

        var current = outputs.ToList().FindIndex(o => o.IsDefault);
        return outputs[(current + 1) % outputs.Count] is { IsDefault: false } next ? next : others[0];
    }

    /// <summary>Çok uzun aygıt adlarını balona sığacak kadar kısaltır.</summary>
    public static string ShortName(string name) => name.Length <= 40 ? name : name[..40] + "…";

    public static readonly (string[] Words, string Uri, string Name)[] Pages =
    [
        (["bluetooth"], "ms-settings:bluetooth", "Bluetooth ayarları"),
        (["wifi", "wi fi", "kablosuz", "internet", "ag"], "ms-settings:network-wifi", "Wi-Fi ayarları"),
        (["ekran", "cozunurluk", "parlaklik", "monitor"], "ms-settings:display", "Ekran ayarları"),
        (["ses", "hoparlor", "mikrofon"], "ms-settings:sound", "Ses ayarları"),
        (["bildirim"], "ms-settings:notifications", "Bildirim ayarları"),
        (["guncelle", "update"], "ms-settings:windowsupdate", "Windows Update"),
        (["uygulama", "program"], "ms-settings:appsfeatures", "Uygulamalar"),
        (["pil", "batarya", "guc", "enerji"], "ms-settings:powersleep", "Güç ve pil ayarları"),
        (["tema", "renk", "kisisel", "arka plan", "duvar kagidi"], "ms-settings:personalization", "Kişiselleştirme"),
        (["fare", "mouse"], "ms-settings:mousetouchpad", "Fare ayarları"),
        (["klavye", "dil"], "ms-settings:regionlanguage", "Dil ayarları"),
        (["depolama", "disk", "alan"], "ms-settings:storagesense", "Depolama"),
        (["gizlilik", "kamera izni", "konum"], "ms-settings:privacy", "Gizlilik ayarları"),
        (["saat", "tarih"], "ms-settings:dateandtime", "Tarih ve saat"),
        (["yazici"], "ms-settings:printers", "Yazıcılar"),
        (["oyun", "game"], "ms-settings:gaming-gamebar", "Oyun ayarları"),
    ];

    /// <summary>"bluetooth ayarlarını aç" → ms-settings:bluetooth. Bulamazsa ana ayarlar.</summary>
    public static (string Uri, string Name) FindPage(string text)
    {
        var key = " " + TextNormalizer.Key(text) + " ";
        foreach (var (words, uri, name) in Pages)
            if (words.Any(w => key.Contains(" " + w))) return (uri, name);
        return ("ms-settings:", "Ayarlar");
    }
}

public sealed class WifiAction(bool on) : ISevilAction
{
    public string Intent => on ? "wifi.on" : "wifi.off";
    public bool NeedsConfirmation => false;

    public async Task<ActionResult> RunAsync(ActionRequest r, CancellationToken ct)
    {
        var state = await WifiRadio.IsOnAsync();
        if (state is null) return ActionResult.Fail("Bu bilgisayarda Wi-Fi bulamadım ya da Windows izin vermedi.");
        if (state == on) return ActionResult.Done(on ? "Wi-Fi zaten açık." : "Wi-Fi zaten kapalı.");
        return await WifiRadio.SetAsync(on)
            ? ActionResult.Done(on ? "Wi-Fi açıldı." : "Wi-Fi kapatıldı.")
            : ActionResult.Fail("Wi-Fi'yi değiştiremedim. Uçak modu açık olabilir.");
    }
}

public sealed class BrightnessAction : ISevilAction
{
    public string Intent => "brightness.set";
    public bool NeedsConfirmation => false;

    public Task<ActionResult> RunAsync(ActionRequest r, CancellationToken ct)
    {
        var current = ScreenBrightness.Get();
        if (current is null) return Task.FromResult(ActionResult.Fail("Bu ekranın parlaklığını ayarlayamıyorum (harici monitörlerde Windows izin vermiyor)."));
        var target = SettingsText.BrightnessTarget(r.Text, current.Value) ?? SettingsText.BrightnessTarget(r.Remainder, current.Value);
        if (target is null) return Task.FromResult(ActionResult.Fail($"Parlaklık şu an %{current}. Kaça ayarlayayım?"));
        return Task.FromResult(ScreenBrightness.Set(target.Value)
            ? ActionResult.Done($"Parlaklık %{target}.")
            : ActionResult.Fail("Parlaklığı değiştiremedim."));
    }
}

public sealed class AudioOutputAction : ISevilAction
{
    public string Intent => "audio.output";
    public bool NeedsConfirmation => false;

    public Task<ActionResult> RunAsync(ActionRequest r, CancellationToken ct)
    {
        var outputs = AudioOutputs.List();
        if (outputs.Count < 2)
            return Task.FromResult(ActionResult.Fail(outputs.Count == 0 ? "Ses çıkışı bulamadım." : $"Tek ses çıkışı var: {outputs[0].Name}."));
        var pick = SettingsText.PickOutput(outputs, r.Text);
        if (pick is null) return Task.FromResult(ActionResult.Fail("Hangi çıkışa geçeyim?"));
        AudioOutputs.SetDefault(pick.Id);
        return Task.FromResult(ActionResult.Done($"Ses artık buradan çıkıyor: {SettingsText.ShortName(pick.Name)}"));
    }
}

public sealed class ThemeAction(bool dark) : ISevilAction
{
    public string Intent => dark ? "theme.dark" : "theme.light";
    public bool NeedsConfirmation => false;

    public Task<ActionResult> RunAsync(ActionRequest r, CancellationToken ct)
    {
        if (WindowsTheme.IsDark() == dark) return Task.FromResult(ActionResult.Done(dark ? "Windows zaten koyu temada." : "Windows zaten açık temada."));
        WindowsTheme.Set(dark);
        return Task.FromResult(ActionResult.Done(dark ? "Windows koyu temaya geçti." : "Windows açık temaya geçti."));
    }
}

public sealed class SettingsOpenAction : ISevilAction
{
    public string Intent => "settings.open";
    public bool NeedsConfirmation => false;

    public Task<ActionResult> RunAsync(ActionRequest r, CancellationToken ct)
    {
        var (uri, name) = SettingsText.FindPage(r.Text);
        Shell.Open(uri);
        return Task.FromResult(ActionResult.Done($"{name} açılıyor."));
    }
}
