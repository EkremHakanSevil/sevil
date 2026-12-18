using Sevil.Core.Text;

namespace Sevil.Actions.Llm;

/// <summary>Bir konuşma adımı: kullanıcının (tek başına anlaşılır hale getirilmiş) isteği ve S.E.V.I.L'in cevabı.</summary>
public sealed record Turn(string User, string? Intent, string Reply, DateTime At);

/// <summary>Son birkaç konuşma adımı. Belli bir süre konuşulmazsa unutulur: yarım saat sonraki "onu aç" eski konuya bağlanmasın.</summary>
public sealed class Conversation(int keep = 3, TimeSpan? forget = null)
{
    readonly List<Turn> _turns = [];
    readonly TimeSpan _forget = forget ?? TimeSpan.FromMinutes(5);

    public void Add(Turn turn)
    {
        _turns.Add(turn);
        if (_turns.Count > keep) _turns.RemoveAt(0);
    }

    /// <summary>Unutma süresi içindeki adımlar (en eskisi önce). Son adım eskiyse hepsi unutulur.</summary>
    public IReadOnlyList<Turn> Recent(DateTime now) =>
        _turns.Count == 0 || now - _turns[^1].At > _forget ? [] : _turns.ToList();

    public void Clear() => _turns.Clear();
}

/// <summary>
/// "peki ya cuma?", "o ne zaman öldü", "daha kısa anlat" gibi öncekine bağlı mesajları dil modeliyle tek başına anlaşılır
/// bir isteğe çevirir ("cuma hava nasıl"). Yeni cümle normal yoldan (sınıflandırıcı, komutlar) geçer.
/// </summary>
public sealed class FollowUpRewriter(LocalLlm llm)
{
    static readonly HashSet<string> Markers =
    [
        "peki", "ya", "onu", "bunu", "sunu", "onun", "bunun", "sunun", "ona", "buna", "o", "bu", "su", "orasi", "orada", "orda", "oranin",
        "daha", "biraz", "aynisini", "ayni", "tekrar", "yine", "oncekini", "onceki", "sonrakini", "baska", "digerini", "diger", "ilkini", "ikincisini",
        "kisa", "kisaca", "kisalt", "uzat", "detayli", "ayrintili", "neden", "niye", "nasil", "hangisi", "kac", "kim", "ne", "nerede", "devam",
        "mesela", "yani", "ozetle",
    ];

    public bool IsAvailable => llm.IsAvailable;

    /// <summary>Kısa ve öncekine gönderme yapan bir mesaj mı ("peki ya cuma?", "onu durdur")? Uzun, kendi başına bir istek ise yeniden yazmaya gerek yok.</summary>
    public static bool LooksLikeFollowUp(string text)
    {
        var words = TextNormalizer.Key(text).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return words.Length is > 0 and <= 7 && words.Any(Markers.Contains);
    }

    /// <summary>
    /// İşaret kelimesi olmayan çok kısa mesaj ("izmirde?"): sınıflandırıcı tek başına emin değilse devam sayılır.
    /// "hatırlatıcılarım neler" gibi kendi başına anlaşılan kısa istekler yeniden yazılmaz.
    /// </summary>
    public static bool ShortAndUnclear(string text, float confidence) =>
        TextNormalizer.Key(text).Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= 2 && confidence < 0.8f;

    public async Task<string> RewriteAsync(IReadOnlyList<Turn> history, string text, CancellationToken ct = default)
    {
        if (history.Count == 0 || !llm.IsAvailable) return text;
        var context = string.Join("\n", history.Select(t => $"Kullanıcı: {t.User}\nAsistan: {Short(t.Reply)}"));
        string rewritten;
        try { rewritten = await llm.ChatAsync(System, $"Önceki konuşma:\n{context}\n\nYeni mesaj: {text}", maxTokens: 48, gbnf: Gbnf, temperature: 0.1f, ct: ct); }
        catch (Exception e) when (e is not OperationCanceledException) { return text; }
        return Accept(text, rewritten);
    }

    /// <summary>Modelin cevabı makul mü: boşsa, çok uzunsa ya da açıklama yazdıysa özgün mesaj kalır.</summary>
    public static string Accept(string original, string rewritten)
    {
        var r = rewritten.Trim().Trim('"', '\'', '“', '”').Trim();
        if (r.Length == 0 || r.Length > 160 || r.Contains("Yeni mesaj", StringComparison.OrdinalIgnoreCase) || r.Contains("Kullanıcı:")) return original;
        return r;
    }

    static string Short(string s)
    {
        var line = s.Split('\n')[0];
        return line.Length > 220 ? line[..220] + "…" : line;
    }

    const string Gbnf = """root ::= [^\n]{1,160}""";

    const string System =
        "Bir masaüstü asistanının konuşma geçmişi ve kullanıcının yeni mesajı verilecek. Yeni mesaj öncekilere bağlıysa (zamir, 'peki ya', " +
        "'daha kısa', 'onu', eksik özne gibi) onu geçmişe bakarak tek başına anlaşılır, kısa bir Türkçe istek cümlesi olarak yeniden yaz. " +
        "Yeni mesaj öncekilere bağlı değilse AYNEN yaz. Sadece cümleyi yaz, açıklama ekleme.\n" +
        "Örnekler:\n" +
        "Kullanıcı: yarın hava nasıl / Asistan: Yarın Ankara: 2° ile 9° arası, kapalı. | Yeni mesaj: peki ya cuma? => cuma hava nasıl\n" +
        "Kullanıcı: yarın hava nasıl / Asistan: Yarın Ankara: 2° ile 9° arası. | Yeni mesaj: izmirde? => yarın izmirde hava nasıl\n" +
        "Kullanıcı: einstein kimdir / Asistan: Albert Einstein, Alman asıllı fizikçidir. | Yeni mesaj: ne zaman öldü => einstein ne zaman öldü\n" +
        "Kullanıcı: spotifydan tarkan çal / Asistan: Tarkan - Şımarık çalınıyor. | Yeni mesaj: onun başka şarkısını aç => spotifydan tarkanın başka bir şarkısını aç\n" +
        "Kullanıcı: osmanlı ne zaman kuruldu / Asistan: 1299'da Söğüt'te kuruldu. | Yeni mesaj: daha detaylı anlat => osmanlı devletinin kuruluşunu detaylı anlat\n" +
        "Kullanıcı: kahve neden uykuyu kaçırır / Asistan: Kafein adenozinin etkisini engeller... | Yeni mesaj: daha kısa anlat => kahve neden uykuyu kaçırır, tek cümleyle kısaca anlat\n" +
        "Kullanıcı: cuma hava nasıl / Asistan: Cuma Ankara: 1° ile 8° arası. | Yeni mesaj: istanbulda? => cuma istanbulda hava nasıl\n" +
        "Kullanıcı: saat kaç / Asistan: Saat 14:05. | Yeni mesaj: discordu aç => discordu aç";
}
