using System.Net;
using System.Text.RegularExpressions;
using Sevil.Actions.Weather;
using Sevil.Core.Text;

namespace Sevil.Actions.Web;

public sealed record WebResult(string Title, string Url, string Snippet)
{
    /// <summary>"www.ntv.com.tr" → "ntv.com.tr".</summary>
    public string Site => Uri.TryCreate(Url, UriKind.Absolute, out var u) ? Regex.Replace(u.Host, @"^www\.", "") : Url;
}

/// <summary>
/// Arka planda web araması (Bing'in, olmazsa DuckDuckGo'nun anahtarsız HTML sayfası) ve sonuç sayfalarından ilgili paragrafları okuma.
/// Tarayıcı açılmaz; dil modeli cevabı bu metinlerden çıkarır.
/// </summary>
public static partial class WebSearch
{
    [GeneratedRegex("""<a[^>]+class="result__a"[^>]+href="(?<url>[^"]+)"[^>]*>(?<title>.*?)</a>.*?(?:class="result__snippet"[^>]*>(?<snip>.*?)</a>|(?=<div class="result results))""", RegexOptions.Singleline)]
    private static partial Regex ResultRx();

    [GeneratedRegex(@"<(script|style|noscript|svg|header|footer|nav|aside)\b.*?</\1>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex JunkRx();

    [GeneratedRegex(@"<p\b[^>]*>(.*?)</p>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex ParagraphRx();

    [GeneratedRegex("""<h2[^>]*>\s*<a[^>]+href="(?<url>[^"]+)"[^>]*>(?<title>.*?)</a>""", RegexOptions.Singleline)]
    private static partial Regex BingTitleRx();

    [GeneratedRegex("""<p[^>]*class="[^"]*b_lineclamp[^"]*"[^>]*>(?<snip>.*?)</p>|<div class="b_caption[^"]*"[^>]*>.*?<p[^>]*>(?<snip>.*?)</p>""", RegexOptions.Singleline)]
    private static partial Regex BingSnippetRx();

    public static string PageUrl(string query) => "https://www.bing.com/search?setlang=tr&cc=TR&q=" + Uri.EscapeDataString(query);

    /// <summary>Önce Bing; sonuç gelmezse (engel, hata) DuckDuckGo. İkisi de olmazsa boş liste.</summary>
    public static async Task<List<WebResult>> SearchAsync(string query, CancellationToken ct)
    {
        var q = Uri.EscapeDataString(query);
        try
        {
            var bing = ParseBing(await WeatherClient.Http.GetStringAsync("https://www.bing.com/search?setlang=tr&cc=TR&q=" + q, ct));
            if (bing.Count > 0) return bing;
        }
        catch (HttpRequestException) { }
        return ParseDuckDuckGo(await WeatherClient.Http.GetStringAsync("https://html.duckduckgo.com/html/?kl=tr-tr&q=" + q, ct));
    }

    /// <summary>Bing sonuç sayfası: her "b_algo" bloğundan başlık, gerçek adres (yönlendirmenin içindeki base64) ve özet.</summary>
    public static List<WebResult> ParseBing(string html)
    {
        var list = new List<WebResult>();
        foreach (var block in html.Split("<li class=\"b_algo\"").Skip(1))
        {
            var t = BingTitleRx().Match(block);
            if (!t.Success) continue;
            var url = BingRealUrl(WebUtility.HtmlDecode(t.Groups["url"].Value));
            var title = Text(t.Groups["title"].Value);
            if (url is null || title.Length == 0 || list.Any(r => r.Url == url)) continue;
            var snip = BingSnippetRx().Match(block);
            list.Add(new WebResult(title, url, snip.Success ? Text(Regex.Replace(snip.Groups["snip"].Value, @"<a class=""b_algoReadMore"".*", "", RegexOptions.Singleline)) : ""));
        }
        return list;
    }

    /// <summary>"https://www.bing.com/ck/a?...&amp;u=a1aHR0cHM6Ly9..." → "https://...". Doğrudan adresler olduğu gibi.</summary>
    static string? BingRealUrl(string href)
    {
        var m = Regex.Match(href, @"[?&]u=a1([^&]+)");
        if (!m.Success) return href.StartsWith("http", StringComparison.OrdinalIgnoreCase) && !href.Contains("bing.com/") ? href : null;
        var b64 = m.Groups[1].Value.Replace('-', '+').Replace('_', '/');
        b64 = b64.PadRight(b64.Length + (4 - b64.Length % 4) % 4, '=');
        try { var url = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(b64)); return url.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? url : null; }
        catch (FormatException) { return null; }
    }

    /// <summary>DuckDuckGo HTML sonuç sayfasından başlık, gerçek adres ve özet. Reklamlar atılır.</summary>
    public static List<WebResult> ParseDuckDuckGo(string html)
    {
        var list = new List<WebResult>();
        foreach (Match m in ResultRx().Matches(html))
        {
            var url = RealUrl(WebUtility.HtmlDecode(m.Groups["url"].Value));
            if (url is null || url.Contains("duckduckgo.com/y.js") || url.Contains("ad_domain")) continue;
            var title = Text(m.Groups["title"].Value);
            if (title.Length == 0 || list.Any(r => r.Url == url)) continue;
            list.Add(new WebResult(title, url, Text(m.Groups["snip"].Value)));
        }
        return list;
    }

    /// <summary>"//duckduckgo.com/l/?uddg=https%3A..." yönlendirmesinden gerçek adres.</summary>
    static string? RealUrl(string href)
    {
        var m = Regex.Match(href, @"[?&]uddg=([^&]+)");
        var url = m.Success ? Uri.UnescapeDataString(m.Groups[1].Value) : href.StartsWith("//") ? "https:" + href : href;
        return url.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? url : null;
    }

    /// <summary>Sayfayı indirir, soruyla en ilgili paragrafları döndürür (en fazla maxChars). Okunamazsa boş.</summary>
    public static async Task<string> ReadRelevantAsync(string url, string question, int maxChars, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(3));
        try
        {
            using var resp = await WeatherClient.Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cts.Token);
            if (!resp.IsSuccessStatusCode || resp.Content.Headers.ContentType?.MediaType is not ("text/html" or "application/xhtml+xml")) return "";
            var html = await resp.Content.ReadAsStringAsync(cts.Token);
            return Relevant(html, question, maxChars);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or InvalidOperationException) { return ""; }
    }

    /// <summary>Paragrafları soru kelimelerinin geçme sayısına göre sıralar, en ilgili olanları sayfadaki sırasıyla birleştirir.</summary>
    public static string Relevant(string html, string question, int maxChars)
    {
        var words = TextNormalizer.Key(question).Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => w.Length >= 3).Select(w => w[..Math.Min(5, w.Length)]).Distinct().ToList();
        var paragraphs = ParagraphRx().Matches(JunkRx().Replace(html, " "))
            .Select((m, i) => (i, text: Text(m.Groups[1].Value)))
            .Where(p => p.text.Length >= 60)
            .Select(p => (p.i, p.text, score: words.Count(w => TextNormalizer.Key(p.text).Contains(w, StringComparison.Ordinal))))
            .Where(p => p.score > 0)
            .OrderByDescending(p => p.score).ThenBy(p => p.i)
            .ToList();
        var picked = new List<(int i, string text)>();
        var total = 0;
        foreach (var p in paragraphs)
        {
            if (total + p.text.Length > maxChars) { if (picked.Count == 0) picked.Add((p.i, p.text[..maxChars])); break; }
            picked.Add((p.i, p.text));
            total += p.text.Length;
        }
        return string.Join(" ", picked.OrderBy(p => p.i).Select(p => p.text));
    }

    static string Text(string html) =>
        Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(html, "<[^>]+>", " ")), @"\s+", " ").Trim();
}
