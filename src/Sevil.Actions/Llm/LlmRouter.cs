using System.Text.Json;

namespace Sevil.Actions.Llm;

/// <summary>Dil modelinin seçtiği iş: komut kimliği ve gereken ayrıntı (şarkı adı, program adı, konu...).</summary>
public sealed record LlmRoute(string Intent, string Arg);

/// <summary>
/// Sınıflandırıcının anlayamadığı cümleyi dil modeline yorumlatır. Çıktı bir dil bilgisiyle (GBNF) JSON'a zorlanır;
/// model sadece listedeki komutlardan birini seçebilir, uydurma komut üretemez.
/// </summary>
public sealed class LlmRouter(LocalLlm llm)
{
    /// <summary>Dil modelinin seçebileceği işler. "answer": komut değil, bilgi ya da sohbet.</summary>
    public static readonly (string Id, string Help)[] Commands =
    [
        ("music.play", "Spotify'da şarkı/sanatçı çal (bir şarkıyı tarif etmek, 'feat', 'düet', 'ortak şarkısı vardı onu' demek de çal isteğidir). arg: Spotify'da aranacak metin (sanatçı ve şarkı adı, gereksiz kelimeler olmadan)"),
        ("app.open", "bilgisayardaki bir programı ya da oyunu aç. arg: programın bilinen adı (ör. discord, fifa, chrome)"),
        ("app.close", "açık bir programı kapat. arg: program adı"),
        ("app.uninstall", "programı bilgisayardan kaldır. arg: program adı"),
        ("media.pause", "müziği/videoyu durdur ya da devam ettir"),
        ("media.next", "sonraki şarkı"),
        ("media.previous", "önceki şarkı"),
        ("volume.up", "sesi aç/artır"),
        ("volume.down", "sesi kıs"),
        ("volume.mute", "bilgisayarın sesini tamamen kapat (sessize al)"),
        ("volume.set", "sesi belli bir seviyeye ayarla. arg: sayı"),
        ("web.search", "Google'da ara. arg: aranacak metin"),
        ("youtube.search", "YouTube'da video ara. arg: aranacak metin"),
        ("site.open", "bir web sitesini aç. arg: site adı"),
        ("folder.open", "klasör aç (indirilenler, masaüstü, belgeler...). arg: klasör adı"),
        ("bluetooth.connect", "eşleşmiş Bluetooth kulaklığı/hoparlörü (AirPods vb.) bilgisayara bağla. arg: aygıt adı ya da boş"),
        ("bluetooth.disconnect", "Bluetooth kulaklığın/hoparlörün bağlantısını kes. arg: aygıt adı ya da boş"),
        ("screenshot", "ekran görüntüsü al"),
        ("pc.lock", "bilgisayarı kilitle"),
        ("power.shutdown", "bilgisayarı kapat"),
        ("power.restart", "bilgisayarı yeniden başlat"),
        ("power.sleep", "uyku moduna al"),
        ("time.now", "SADECE şu anki saat ya da bugünün tarihi soruluyorsa (saat kaç, bugün ayın kaçı)"),
        ("timer.set", "sadece süre için zamanlayıcı/sayaç kur (5 dakika zamanlayıcı). arg: süre"),
        ("screen.explain", "ekranda/pencerede yazanı oku, açıkla, özetle ya da çevir (bu hata ne, şunu çevir). arg: boş"),
        ("wifi.on", "wi-fi/kablosuz interneti aç"),
        ("wifi.off", "wi-fi/kablosuz interneti kapat"),
        ("brightness.set", "ekran parlaklığını ayarla/artır/azalt. arg: sayı ya da boş"),
        ("audio.output", "sesi başka çıkışa ver (hoparlöre/kulaklığa geç). arg: aygıt adı ya da boş"),
        ("theme.dark", "windows'u koyu temaya/karanlık moda al"),
        ("theme.light", "windows'u açık temaya al"),
        ("settings.open", "windows ayarlarının bir sayfasını aç (bluetooth ayarları, ekran ayarları). arg: sayfa"),
        ("reminder.set", "belli bir zamanda bir şeyi hatırlat (yarın 9'da, akşam, 20 dakika sonra ... hatırlat). arg: boş"),
        ("reminder.list", "kurulu hatırlatıcıları göster. arg: boş"),
        ("reminder.cancel", "hatırlatıcı iptal et/sil. arg: hangi hatırlatıcı (ör. su, toplantı) ya da hepsi"),
        ("weather", "hava durumu. arg: sadece açıkça bir şehir/ilçe adı söylendiyse o ad, yoksa boş"),
        ("news", "kullanıcı açıkça haberleri, gündemi ya da son gelişmeleri görmek istiyorsa (haberleri araştır, ne olmuş, ne demiş, ne yazmışlar, gündemde ne var). arg: konu; genel gündem için boş"),
        ("answer", "bilgi sorusu (kim, ne, ne zaman, kaç, neden, nasıl; güncel olsa da: web'de araştırılıp cevaplanır), sohbet, öneri, hesap ya da yukarıdakilerin hiçbiri. arg: sorunun konusu (kişi, yer, eser, ürün, kavram); selamlaşma, sohbet, öneri, hesap için boş"),
    ];

    static readonly string System =
        "Kullanıcının Türkçe isteğini (yazım hataları olabilir) aşağıdaki işlerden tam olarak birine çevir. Sadece JSON ver. " +
        "İstek listedeki bir işe açıkça uymuyorsa answer seç; benzer kelime geçiyor diye başka işe zorlama. 'ara', 'bul', 'bak' gibi arama istekleri web.search, birinin son açıklamaları ya da güncel olaylar news.\n" +
        string.Join("\n", Commands.Select(c => $"- {c.Id}: {c.Help}")) +
        "\nÖrnekler:\n" +
        "dünyanın en yüksek dağı hangisi -> {\"intent\":\"answer\",\"arg\":\"Everest\"}\n" +
        "akşama ne yesem -> {\"intent\":\"answer\",\"arg\":\"\"}\n" +
        "kek tarifi bulur musun -> {\"intent\":\"web.search\",\"arg\":\"kek tarifi\"}\n" +
        "müslüm gürses açar mısın -> {\"intent\":\"music.play\",\"arg\":\"müslüm gürses\"}\n" +
        "weeknd ile daft punkın bir feati vardı onu -> {\"intent\":\"music.play\",\"arg\":\"weeknd daft punk feat\"}\n" +
        "şunu bi durdur -> {\"intent\":\"media.pause\",\"arg\":\"\"}\n" +
        "galatasaray başkanı ne demiş -> {\"intent\":\"news\",\"arg\":\"galatasaray başkanı\"}\n" +
        "arda güler hakkında ispanyada ne yazmışlar -> {\"intent\":\"news\",\"arg\":\"arda güler ispanya\"}\n" +
        "fenerbahçenin teknik direktörü kim -> {\"intent\":\"answer\",\"arg\":\"Fenerbahçe teknik direktörü\"}\n" +
        "playstation 6 ne zaman çıkacak -> {\"intent\":\"answer\",\"arg\":\"PlayStation 6\"}\n" +
        "kulaklığımı bilgisayara bağla -> {\"intent\":\"bluetooth.connect\",\"arg\":\"\"}\n" +
        "kulaklık önerir misin -> {\"intent\":\"answer\",\"arg\":\"\"}\n" +
        "tarkanın şu kuzu kuzu şarkısını aç -> {\"intent\":\"music.play\",\"arg\":\"tarkan kuzu kuzu\"}\n" +
        "saat kaç oldu -> {\"intent\":\"time.now\",\"arg\":\"\"}";

    static readonly string Gbnf =
        "root ::= \"{\\\"intent\\\":\\\"\" intent \"\\\",\\\"arg\\\":\\\"\" arg \"\\\"}\"\n" +
        "intent ::= " + string.Join(" | ", Commands.Select(c => $"\"{c.Id}\"")) + "\n" +
        "arg ::= [^\"\\\\\\n]{0,80}\n";

    public bool IsAvailable => llm.IsAvailable;

    public async Task<LlmRoute?> RouteAsync(string text, CancellationToken ct = default)
    {
        if (!llm.IsAvailable) return null;
        var json = await llm.ChatAsync(System, text, maxTokens: 64, gbnf: Gbnf, temperature: 0.1f, ct: ct);
        return Parse(json);
    }

    public static LlmRoute? Parse(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var intent = doc.RootElement.GetProperty("intent").GetString() ?? "";
            var arg = doc.RootElement.TryGetProperty("arg", out var a) ? a.GetString() ?? "" : "";
            if (!Commands.Any(c => c.Id == intent)) return null;
            arg = arg.Trim();
            // Model hava durumunda bazen yer adı yerine "dışarısı", "bugün" gibi sözleri arg yapıyor: bunlar konum değil.
            if (intent == "weather" && NotPlace.Contains(Sevil.Core.Text.TextNormalizer.Key(arg))) arg = "";
            return new LlmRoute(intent, arg);
        }
        catch (JsonException) { return null; }
    }

    static readonly HashSet<string> NotPlace = ["disarisi", "disari", "disarda", "disarida", "hava", "havalar", "bugun", "yarin", "burasi", "burada", "burda", "aksam", "sabah"];
}
