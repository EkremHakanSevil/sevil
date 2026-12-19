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

    /// <summary>Son cevapta dil modeline verilen kaynaklar (geliştirici kipi --say bunu da yazar).</summary>
    public static string? LastSources { get; private set; }
    public bool NeedsConfirmation => false;

    public async Task<ActionResult> RunAsync(ActionRequest r, CancellationToken ct)
    {
        var topic = r.Remainder.Trim();
        var question = ContentWords(r.Text);
        // Dil modeli bir konu verdiyse bilgi sorusudur: Vikipedi ve web aynı anda aranır. Sohbette ("nasılsın") konu boş gelir, aranmaz.
        var clock = System.Diagnostics.Stopwatch.StartNew();
        long wikiMs = 0, webMs = 0, pagesMs = 0;
        if (topic.Length > 0) r.Status?.Report("Araştırıyorum…");
        var wikiTask = topic.Length > 0 || question.Split(' ').Length >= 2
            ? FindWikiAsync(topic, question, ct).ContinueWith(t => { wikiMs = clock.ElapsedMilliseconds; return t.Result; }, ct, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default)
            : Task.FromResult<WikiSummary?>(null);
        // Web sonuçları gelir gelmez ilk iki sayfa okunmaya başlar; Vikipedi beklenmez.
        var webTask = topic.Length > 0 ? ResearchWebAsync() : Task.FromResult((new List<WebResult>(), new List<(WebResult First, string Second)>()));
        var wiki = await wikiTask;
        var (web, read) = await webTask;

        async Task<(List<WebResult>, List<(WebResult First, string Second)>)> ResearchWebAsync()
        {
            var found = await SearchWebAsync(r.Text, ct);
            webMs = clock.ElapsedMilliseconds;
            // Vikipedi dışındaki ilk iki sonucun sayfası okunur (en ilgili paragraflar); özetler tek başına çoğu zaman yetmez.
            var toRead = found.Where(w => !w.Site.Contains("wikipedia.org")).Take(2).ToList();
            if (toRead.Count > 0) r.Status?.Report($"{string.Join(" ve ", toRead.Select(w => w.Site))} okunuyor…");
            var pages = await Task.WhenAll(toRead.Select(w => WebSearch.ReadRelevantAsync(w.Url, r.Text, 900, ct)));
            pagesMs = clock.ElapsedMilliseconds;
            return (found, toRead.Zip(pages).Where(p => p.Second.Length > 0).Select(p => (p.First, p.Second)).ToList());
        }

        if (!llm.IsAvailable)
        {
            if (wiki is not null) return ActionResult.Done(FirstSentences(wiki.Extract, 3) + "\nKaynak: Vikipedi · tıkla, aç", wiki.Url);
            if (web.FirstOrDefault(w => w.Snippet.Length > 0) is { } top) return ActionResult.Done($"{top.Snippet}\nKaynak: {top.Site} · tıkla, aç", top.Url);
            return ActionResult.Fail("Bunu cevaplamak için bilgi modeli gerekli: scripts/download-llm.ps1 dosyasını çalıştır.");
        }

        var sources = Sources(wiki, web, read);
        LastSources = $"[süre] vikipedi {wikiMs} ms, web {webMs} ms, sayfalar {pagesMs} ms\n" + sources;
        if (sources.Length > 0) r.Status?.Report("Cevabı yazıyorum…");
        var system =
            "Kullanıcının bilgisayarındaki Türkçe konuşan, samimi ve yardımsever bir asistansın (adın S.E.V.I.L). " +
            "Kendini tanıtma; selamlaşmaya kısa ve doğal karşılık ver, soruya doğrudan cevap ver. En fazla 3 kısa cümle, düz metin. " +
            (sources.Length == 0
                ? "Emin olmadığın bilgiyi uydurma; bilmiyorsan açıkça söyle."
                : $"Bugünün tarihi: {DateTime.Now.ToString("d MMMM yyyy", Tr)}. Cevabı aşağıdaki kaynaklardan çıkar ve kaynaklarda olmayan ayrıntı ekleme. Kaynaklar çelişirse daha güncel görüneni " +
                  "(yakın tarihli haber) tercih et. Kaynaklarda cevap yoksa bulamadığını söyle, uydurma. Kaynak adlarını cevapta sayma.\n\n" + sources);
        var genStart = clock.ElapsedMilliseconds;
        long firstToken = 0;
        var answer = await llm.ChatAsync(system, r.Text, maxTokens: 220, temperature: sources.Length == 0 ? 0.5f : 0.2f, ct: ct,
            onText: t => { if (firstToken == 0) firstToken = clock.ElapsedMilliseconds - genStart; r.Progress?.Report(t); }, maxSentences: sources.Length == 0 ? 3 : 2);
        LastSources = $"[model] ilk kelime {firstToken} ms, toplam {clock.ElapsedMilliseconds - genStart} ms, kaynak {sources.Length} harf\n" + LastSources;   // fazlası çoğu zaman uydurma ayrıntı
        answer = DropSourceTalk(answer);
        if (answer.Length == 0) return ActionResult.Fail("Buna bir cevap bulamadım.");
        if (sources.Length == 0) return ActionResult.Done(answer);

        var names = (wiki is null ? [] : new[] { "Vikipedi" }).Concat(read.Select(p => p.First.Site)).Distinct().Take(3).ToList();
        if (names.Count == 0) names = web.Take(2).Select(w => w.Site).ToList();
        var link = read.Count > 0 || wiki is null ? WebSearch.PageUrl(r.Text) : wiki.Url;   // web kullanıldıysa tıklayınca arama sonuçları açılır
        return ActionResult.Done($"{answer}\nKaynak: {string.Join(", ", names)} · tıkla, aç", link);
    }

    /// <summary>"Bu bilgi çeşitli kaynaklarda doğrulanmıştır" gibi kaynak hakkında konuşan cümleleri atar (kaynaklar zaten altta yazıyor).</summary>
    public static string DropSourceTalk(string answer)
    {
        var sentences = System.Text.RegularExpressions.Regex.Split(answer, @"(?<=[.!?])\s+").Where(s => s.Length > 0).ToList();
        var kept = sentences.Where(s => !System.Text.RegularExpressions.Regex.IsMatch(TextNormalizer.Key(s), @"\bkaynak|\bvikipedi")).ToList();
        return kept.Count == 0 ? answer : string.Join(' ', kept);
    }

    /// <summary>Dil modeline verilen kaynak metni: Vikipedi özeti, arama özetleri ve okunan sayfalardan ilgili paragraflar.</summary>
    public static string Sources(WikiSummary? wiki, IReadOnlyList<WebResult> web, IReadOnlyList<(WebResult First, string Second)> read)
    {
        var sb = new System.Text.StringBuilder();
        if (wiki is not null) sb.Append("[Vikipedi: ").Append(wiki.Title).Append("] ").Append(wiki.Extract.Length > 1200 ? wiki.Extract[..1200] : wiki.Extract).Append("\n");
        foreach (var w in web.Where(w => w.Snippet.Length > 0).Take(5)) sb.Append('[').Append(w.Site).Append("] ").Append(w.Title).Append(": ").Append(w.Snippet).Append("\n");
        foreach (var (w, text) in read) sb.Append('[').Append(w.Site).Append(" sayfasından] ").Append(text).Append("\n");
        return sb.ToString().Trim();
    }

    static async Task<WikiSummary?> FindWikiAsync(string topic, string question, CancellationToken ct)
    {
        // Önce dil modelinin verdiği konu, uymazsa sorunun kendi kelimeleri. Sayfa soruyla ilgili değilse kullanılmaz.
        foreach (var q in new[] { topic, question }.Where(q => q.Length > 0).Distinct())
        {
            WikiSummary? wiki;
            try { wiki = await Wikipedia.FindAsync(q, ct); }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException) { wiki = null; }
            if (wiki is not null && (Related(topic, wiki.Title) || Related(question, wiki.Title + " " + wiki.Extract[..Math.Min(800, wiki.Extract.Length)]))) return wiki;
        }
        return null;
    }

    static async Task<List<WebResult>> SearchWebAsync(string query, CancellationToken ct)
    {
        try { return await WebSearch.SearchAsync(query, ct); }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { return []; }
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
