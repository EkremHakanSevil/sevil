using System.Globalization;
using System.Xml.Linq;
using Sevil.Actions.Weather;

namespace Sevil.Actions.Web;

public sealed record NewsItem(string Title, string Source, DateTimeOffset? Published, string Link);

/// <summary>Google Haberler RSS: bir konunun son bir haftadaki haberleri (Türkçe, Türkiye baskısı).</summary>
public static class NewsFeed
{
    public static string RssUrl(string topic) => topic.Length == 0
        ? "https://news.google.com/rss?hl=tr&gl=TR&ceid=TR:tr"
        : $"https://news.google.com/rss/search?q={Uri.EscapeDataString(topic + " when:7d")}&hl=tr&gl=TR&ceid=TR:tr";

    public static string PageUrl(string topic) => topic.Length == 0
        ? "https://news.google.com/home?hl=tr&gl=TR&ceid=TR:tr"
        : $"https://news.google.com/search?q={Uri.EscapeDataString(topic)}&hl=tr&gl=TR&ceid=TR:tr";

    public static async Task<IReadOnlyList<NewsItem>> SearchAsync(string topic, CancellationToken ct)
    {
        var xml = await WeatherClient.Http.GetStringAsync(RssUrl(topic), ct);
        return Parse(xml);
    }

    public static IReadOnlyList<NewsItem> Parse(string xml)
    {
        var doc = XDocument.Parse(xml);
        return doc.Descendants("item").Select(i =>
        {
            var source = i.Element("source")?.Value.Trim() ?? "";
            var title = i.Element("title")?.Value.Trim() ?? "";
            if (source.Length > 0 && title.EndsWith(" - " + source, StringComparison.Ordinal)) title = title[..^(source.Length + 3)];
            DateTimeOffset? date = DateTimeOffset.TryParse(i.Element("pubDate")?.Value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
            return new NewsItem(title, source, date, i.Element("link")?.Value ?? "");
        }).Where(n => n.Title.Length > 0).ToList();
    }
}

/// <summary>"X hakkında haberleri araştır": başlıkları toplar, dil modeliyle kısa bir özet çıkarır.</summary>
public sealed class NewsAction : ISevilAction
{
    static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public string Intent => "news";
    public bool NeedsConfirmation => false;

    public async Task<ActionResult> RunAsync(ActionRequest r, CancellationToken ct)
    {
        var topic = r.Remainder.Trim();
        IReadOnlyList<NewsItem> items;
        try { items = (await NewsFeed.SearchAsync(topic, ct)).Take(10).ToList(); }
        catch (HttpRequestException) { return ActionResult.Fail("Haberlere ulaşamadım; internet bağlantısını kontrol et."); }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested) { return ActionResult.Fail("Haber kaynakları cevap vermedi, birazdan tekrar dene."); }

        var heading = topic.Length == 0 ? "Bugünün gündemi" : $"{Tr.TextInfo.ToTitleCase(topic)}: son haberler";
        if (items.Count == 0) return ActionResult.Fail($"\"{topic}\" hakkında son bir haftada haber bulamadım.");

        var sources = string.Join(", ", items.Select(i => i.Source).Where(s => s.Length > 0).Distinct().Take(3));
        // Başlıklar olduğu gibi gösterilir: küçük model özet yazarken başlıkları birbirine karıştırıyordu (denendi).
        var headlines = string.Join("\n", items.Take(4).Select(i => $"• {Short(i.Title)}{(i.Source.Length > 0 ? $" ({i.Source})" : "")}"));
        return ActionResult.Done($"{heading}\n{headlines}\nTıkla, haberleri aç", NewsFeed.PageUrl(topic));
    }

    static string Short(string title) => title.Length <= 95 ? title : title[..92].TrimEnd() + "…";
}
