using Jarvis.Actions.Platform;
using Jarvis.Core.Slots;
using Jarvis.Core.Text;

namespace Jarvis.Actions.Web;

public sealed class SearchAction(string intent, string urlPrefix, string label) : IJarvisAction
{
    public string Intent => intent;
    public bool NeedsConfirmation => false;

    public Task<ActionResult> RunAsync(ActionRequest r, CancellationToken ct)
    {
        if (r.Remainder.Length == 0) return Task.FromResult(ActionResult.Fail("Ne arayayım?"));
        Shell.Open(urlPrefix + Uri.EscapeDataString(r.Remainder));
        return Task.FromResult(ActionResult.Done($"{label}: {r.Remainder}"));
    }

    public static IEnumerable<IJarvisAction> All() =>
    [
        new SearchAction("web.search", "https://www.google.com/search?q=", "Google'da aranıyor"),
        new SearchAction("youtube.search", "https://www.youtube.com/results?search_query=", "YouTube'da aranıyor"),
    ];
}

public sealed class OpenSiteAction : IJarvisAction
{
    public static readonly IReadOnlyDictionary<string, string> Sites = new Dictionary<string, string>
    {
        ["youtube"] = "https://www.youtube.com", ["github"] = "https://github.com", ["google"] = "https://www.google.com",
        ["gmail"] = "https://mail.google.com", ["instagram"] = "https://www.instagram.com", ["twitter"] = "https://x.com",
        ["x"] = "https://x.com", ["whatsapp web"] = "https://web.whatsapp.com", ["netflix"] = "https://www.netflix.com",
        ["chatgpt"] = "https://chatgpt.com", ["claude"] = "https://claude.ai", ["reddit"] = "https://www.reddit.com",
        ["linkedin"] = "https://www.linkedin.com", ["facebook"] = "https://www.facebook.com", ["twitch"] = "https://www.twitch.tv",
        ["trendyol"] = "https://www.trendyol.com", ["hepsiburada"] = "https://www.hepsiburada.com", ["amazon"] = "https://www.amazon.com.tr",
        ["spotify"] = "https://open.spotify.com", ["wikipedia"] = "https://tr.wikipedia.org", ["haritalar"] = "https://maps.google.com",
        ["google maps"] = "https://maps.google.com", ["drive"] = "https://drive.google.com", ["outlook"] = "https://outlook.live.com",
        ["eksi sozluk"] = "https://eksisozluk.com", ["discord"] = "https://discord.com/app", ["steam"] = "https://store.steampowered.com",
    };

    public string Intent => "site.open";
    public bool NeedsConfirmation => false;

    public Task<ActionResult> RunAsync(ActionRequest r, CancellationToken ct)
    {
        var q = r.Remainder.Trim();
        if (q.Length == 0) return Task.FromResult(ActionResult.Fail("Hangi siteyi açayım?"));
        var compact = q.Replace(" ", "");
        if (compact.Contains('.') && !compact.Contains('/') && Uri.TryCreate("https://" + compact, UriKind.Absolute, out var direct))
        {
            Shell.Open(direct.ToString());
            return Task.FromResult(ActionResult.Done($"{compact} açılıyor."));
        }
        var hit = FuzzyMatcher.Best(TextNormalizer.ToAscii(q), Sites.Keys, 0.7);
        if (hit is null) return Task.FromResult(ActionResult.Fail($"\"{q}\" sitesini tanımıyorum; adresini yazarsan açarım (ör. site.com)."));
        Shell.Open(Sites[hit.Value.Candidate]);
        return Task.FromResult(ActionResult.Done($"{hit.Value.Candidate} açılıyor."));
    }
}
