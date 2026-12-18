using System.Globalization;
using System.Text.Json;
using Sevil.Actions.Llm;
using Sevil.Actions.Weather;
using Sevil.Core.Text;

namespace Sevil.Actions.Web;

public sealed record WikiSummary(string Title, string Extract, string Url);

/// <summary>Türkçe Vikipedi: konuyu arar, ilk sonucun özetini getirir. Dil modelinin bilgi uydurmasını azaltır.</summary>
public static class Wikipedia
{
    public static async Task<WikiSummary?> FindAsync(string topic, CancellationToken ct)
    {
        if (topic.Length == 0) return null;
        var search = $"https://tr.wikipedia.org/w/api.php?action=query&list=search&srlimit=1&format=json&utf8=1&srsearch={Uri.EscapeDataString(topic)}";
        using var s = JsonDocument.Parse(await WeatherClient.Http.GetStringAsync(search, ct));
        var hits = s.RootElement.GetProperty("query").GetProperty("search");
        if (hits.GetArrayLength() == 0) return null;
        var title = hits[0].GetProperty("title").GetString()!;
        var url = $"https://tr.wikipedia.org/api/rest_v1/page/summary/{Uri.EscapeDataString(title.Replace(' ', '_'))}";
        using var d = JsonDocument.Parse(await WeatherClient.Http.GetStringAsync(url, ct));
        var extract = d.RootElement.TryGetProperty("extract", out var e) ? e.GetString() ?? "" : "";
        if (extract.Length == 0) return null;
        var page = d.RootElement.TryGetProperty("content_urls", out var cu) ? cu.GetProperty("desktop").GetProperty("page").GetString() ?? "" : "";
        return new WikiSummary(title, extract.Length > 1500 ? extract[..1500] : extract, page);
    }
}

/// <summary>Komut olmayan istekler: genel bilgi soruları, sohbet, öneri. Konu varsa Vikipedi'ye dayanır.</summary>
public sealed class AnswerAction(LocalLlm llm) : ISevilAction
{
    static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public string Intent => "answer";
    public bool NeedsConfirmation => false;

    public async Task<ActionResult> RunAsync(ActionRequest r, CancellationToken ct)
    {
        WikiSummary? wiki = null;
        var topic = r.Remainder.Trim();
        var question = ContentWords(r.Text);
        if (topic.Length > 0 || question.Split(' ').Length >= 2)
        {
            // Önce dil modelinin verdiği konu, uymazsa sorunun kendi kelimeleri. Sayfa soruyla ilgili değilse kullanılmaz.
            foreach (var q in new[] { topic, question }.Where(q => q.Length > 0).Distinct())
            {
                try { wiki = await Wikipedia.FindAsync(q, ct); }
                catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException) { wiki = null; }
                if (wiki is not null && (Related(topic, wiki.Title) || Related(question, wiki.Title + " " + wiki.Extract[..Math.Min(800, wiki.Extract.Length)]))) break;
                wiki = null;
            }
        }

        if (!llm.IsAvailable)
            return wiki is null
                ? ActionResult.Fail("Bunu cevaplamak için bilgi modeli gerekli: scripts/download-llm.ps1 dosyasını çalıştır.")
                : ActionResult.Done(FirstSentences(wiki.Extract, 3) + "\nKaynak: Vikipedi · tıkla, aç", wiki.Url);

        var system =
            "Kullanıcının bilgisayarındaki Türkçe konuşan, samimi ve yardımsever bir asistansın (adın S.E.V.I.L). " +
            "Kendini tanıtma; selamlaşmaya kısa ve doğal karşılık ver, soruya doğrudan cevap ver. En fazla 3 kısa cümle, düz metin. " +
            "Bilmediğin ya da emin olmadığın ayrıntıyı uydurma. " +
            (wiki is null
                ? "Emin olmadığın bilgiyi uydurma; bilmiyorsan açıkça söyle."
                : $"Cevabı aşağıdaki Vikipedi bilgisinden çıkar, onunla çelişme ve bilgide olmayan ayrıntı ekleme.\nVikipedi ({wiki.Title}): {wiki.Extract}");
        var answer = LocalLlm.FirstSentences(await llm.ChatAsync(system, r.Text, maxTokens: 200, temperature: wiki is null ? 0.5f : 0.2f, ct: ct), wiki is null ? 3 : 2);   // fazlası çoğu zaman uydurma ayrıntı
        if (answer.Length == 0) return ActionResult.Fail("Buna bir cevap bulamadım.");
        return wiki is null ? ActionResult.Done(answer) : ActionResult.Done(answer + "\nKaynak: Vikipedi · tıkla, aç", wiki.Url);
    }

    static readonly HashSet<string> QuestionWords = ["ne", "neden", "nedir", "nasıl", "nasil", "kim", "kimdir", "kimdi", "hangi", "hangisi", "hangisidir",
        "kaç", "kac", "kaçta", "yılında", "yilinda", "mı", "mi", "mu", "mü", "mıdır", "midir", "bir", "bu", "şu", "da", "de", "en", "ve", "ile",
        "söyle", "soyle", "anlat", "bana", "biliyor", "musun", "misin", "acaba", "peki", "eder", "olur", "oldu", "var", "yok", "nerede", "neresi", "nereye"];

    /// <summary>Sorudaki anlamlı kelimeler (soru ekleri ve dolgu kelimeleri atılır): Vikipedi aramasında kullanılır.</summary>
    public static string ContentWords(string text) =>
        string.Join(' ', TextNormalizer.Normalize(text).Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => !QuestionWords.Contains(w)));

    /// <summary>Vikipedi sayfası aranan konuyla ilgili mi: konudaki kelimelerin en az yarısı sayfanın başlığında ya da girişinde geçiyor mu.</summary>
    public static bool Related(string topic, string title)
    {
        var t = TextNormalizer.Normalize(title).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var words = TextNormalizer.Normalize(topic).Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => w.Length >= 3).ToList();
        if (words.Count == 0) return false;
        var hits = words.Count(w => t.Any(x => x.StartsWith(w[..Math.Min(w.Length, 5)], StringComparison.Ordinal) || w.StartsWith(x, StringComparison.Ordinal) && x.Length >= 3));
        return hits >= Math.Max(1, (words.Count + 1) / 2);   // kelimelerin en az yarısı sayfada geçmeli
    }

    static string FirstSentences(string text, int n)
    {
        var parts = text.Split(". ", StringSplitOptions.RemoveEmptyEntries);
        return string.Join(". ", parts.Take(n)).TrimEnd('.') + ".";
    }
}
