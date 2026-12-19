namespace Sevil.Core;

/// <summary>Seçenek düğmelerinde gösterilen komut adları.</summary>
public static class IntentLabels
{
    static readonly Dictionary<string, string> Labels = new()
    {
        ["app.open"] = "Program aç", ["app.close"] = "Program kapat", ["app.uninstall"] = "Program kaldır",
        ["music.play"] = "Spotify'da çal", ["media.pause"] = "Oynat / duraklat", ["media.next"] = "Sonraki şarkı",
        ["media.previous"] = "Önceki şarkı", ["volume.up"] = "Sesi aç", ["volume.down"] = "Sesi kıs",
        ["volume.mute"] = "Sesi kapat", ["volume.set"] = "Sesi ayarla", ["web.search"] = "Google'da ara",
        ["youtube.search"] = "YouTube'da ara", ["site.open"] = "Site aç", ["folder.open"] = "Klasör aç",
        ["screenshot"] = "Ekran görüntüsü", ["pc.lock"] = "Kilitle", ["power.shutdown"] = "Bilgisayarı kapat",
        ["power.restart"] = "Yeniden başlat", ["power.sleep"] = "Uyku modu", ["time.now"] = "Saat / tarih",
        ["timer.set"] = "Zamanlayıcı", ["screen.explain"] = "Ekrandakini açıkla", ["reminder.set"] = "Hatırlatıcı kur", ["reminder.list"] = "Hatırlatıcıları göster", ["reminder.cancel"] = "Hatırlatıcı iptal", ["weather"] = "Hava durumu", ["news"] = "Haber araştır", ["bluetooth.connect"] = "Bluetooth bağla", ["wifi.on"] = "Wi-Fi aç", ["wifi.off"] = "Wi-Fi kapat", ["brightness.set"] = "Parlaklık", ["audio.output"] = "Ses çıkışını değiştir", ["theme.dark"] = "Koyu tema", ["theme.light"] = "Açık tema", ["settings.open"] = "Ayarları aç", ["bluetooth.disconnect"] = "Bluetooth ayır", ["answer"] = "Soru cevapla",
    };

    public static string For(string intent) => Labels.GetValueOrDefault(intent, intent);
}
