using System.Text.Json;
using System.Text.RegularExpressions;
using Sevil.Actions.Llm;
using Sevil.Actions.Weather;
using Sevil.Core.Text;

namespace Sevil.Actions.Media;

/// <summary>Dil modelinin tariften çıkardığı: sanatçılar ve (biliniyorsa) şarkı adı.</summary>
public sealed record SongQuery(IReadOnlyList<string> Artists, string Title);

public sealed record Track(string Artist, string Name)
{
    /// <summary>"Life Is Good (feat. Drake)" → "Life Is Good".</summary>
    public string BareName => Regex.Replace(Name, @"\s*[\(\[].*?[\)\]]", "").Trim();
    public override string ToString() => $"{Artist} - {Name}";
}

/// <param name="SearchText">Spotify'da aranacak temiz metin.</param>
/// <param name="Track">Müzik kataloğunda bulunan şarkı (bulunamadıysa null).</param>
/// <param name="Others">Tarife uyan diğer şarkılar.</param>
public sealed record ResolvedSong(string SearchText, Track? Track, IReadOnlyList<Track> Others);

/// <summary>
/// "futurela drakenin bir feati vardı onu" gibi tarifleri gerçek bir şarkıya çevirir:
/// dil modeli sanatçı ve şarkı adını çıkarır, Apple'ın açık müzik kataloğu (iTunes Search) gerçekte var olan şarkıyı bulur.
/// Böylece cümle olduğu gibi Spotify'a yazılmaz, model de şarkı uyduramaz.
/// </summary>
public sealed class SongResolver(LocalLlm llm)
{
    static readonly HashSet<string> HintWords =
    [
        "abi", "bir", "biri", "birini", "onu", "o", "su", "sunu", "sey", "seyi", "hani", "vardi", "vardiya", "olan", "olani", "ile", "ve", "da", "de",
        "sarki", "sarkisi", "sarkisini", "sarkiyi", "sarkilarindan", "parca", "parcasi", "parcasini", "parcayi",
        "feat", "feati", "featini", "featli", "featleri", "ortak", "ortaklasa", "duet", "dueti", "duetini", "beraber", "birlikte",
        "yeni", "son", "ilk", "meshur", "unlu", "populer", "en", "cikan", "cikardigi", "soyledigi", "soyledikleri", "neydi", "adi", "hatirlamiyorum",
        "ac", "acar", "misin", "cal", "calar", "calsana", "acsana", "baslat", "hele", "lutfen", "bi",
    ];

    /// <summary>Metin temiz bir "sanatçı şarkı" araması değil de bir tarif mi?</summary>
    public static bool NeedsResolving(string query)
    {
        var words = TextNormalizer.Key(query).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return words.Length > 4 || words.Any(HintWords.Contains);
    }

    /// <summary>Tarif kelimelerini atar: dil modeli yokken en azından "ile/vardı/onu" Spotify'a gitmesin.</summary>
    public static string StripHints(string query) =>
        string.Join(' ', query.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => !HintWords.Contains(TextNormalizer.Key(w)))).Trim();

    public async Task<ResolvedSong?> ResolveAsync(string query, CancellationToken ct)
    {
        SongQuery? q = null;
        if (llm.IsAvailable)
        {
            try { q = Parse(await llm.ChatAsync(System, query, maxTokens: 80, gbnf: Gbnf, temperature: 0.1f, ct: ct)); }
            catch (Exception e) when (e is not OperationCanceledException) { q = null; }
        }
        var fallbackText = q is null ? StripHints(query) : string.Join(' ', q.Artists.Append(q.Title)).Trim();
        if (fallbackText.Length == 0) return null;

        List<Track> found = [];
        try { found = Pick(await SearchCatalogAsync(fallbackText, ct), q ?? new SongQuery([], "")); }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException) { }
        if (found.Count == 0) return new ResolvedSong(fallbackText, null, []);
        var best = found[0];
        return new ResolvedSong($"{best.Artist.Split(['&', ','])[0].Trim()} {best.BareName}", best, found.Skip(1).Take(2).ToList());
    }

    /// <summary>Apple'ın anahtarsız şarkı araması. Sonuçlar popülerliğe göre sıralı gelir.</summary>
    public static async Task<List<Track>> SearchCatalogAsync(string term, CancellationToken ct)
    {
        var url = "https://itunes.apple.com/search?media=music&entity=song&limit=25&country=TR&term=" + Uri.EscapeDataString(term);
        using var doc = JsonDocument.Parse(await WeatherClient.Http.GetStringAsync(url, ct));
        return doc.RootElement.GetProperty("results").EnumerateArray()
            .Select(r => new Track(r.TryGetProperty("artistName", out var a) ? a.GetString() ?? "" : "", r.TryGetProperty("trackName", out var t) ? t.GetString() ?? "" : ""))
            .Where(t => t.Artist.Length > 0 && t.Name.Length > 0)
            .ToList();
    }

    /// <summary>
    /// Tarife uyan şarkılar, en uygun önce. Her sanatçı şarkının sanatçısında ya da "feat." kısmında geçmeli
    /// (şarkı adında geçmesi yetmez: "Future" adlı başka şarkılar elenir). Şarkı adı verildiyse ona uyanlar öne alınır.
    /// </summary>
    public static List<Track> Pick(IEnumerable<Track> tracks, SongQuery q)
    {
        var artists = q.Artists.Select(TextNormalizer.Key).Where(a => a.Length > 0).ToList();
        var title = TextNormalizer.Key(q.Title);
        var matching = tracks
            .Where(t =>
            {
                var credits = TextNormalizer.Key(t.Artist + " " + string.Join(' ', Regex.Matches(t.Name, @"[\(\[](?:feat\.?|ft\.?|with)\s+(.*?)[\)\]]", RegexOptions.IgnoreCase).Select(m => m.Groups[1].Value)));
                return artists.All(a => (" " + credits + " ").Contains(" " + a, StringComparison.Ordinal));
            })
            .DistinctBy(t => TextNormalizer.Key(t.Artist.Split(['&', ','])[0] + " " + t.BareName))
            .ToList();
        if (title.Length == 0) return matching;
        var titled = matching.Where(t => TextNormalizer.Key(t.BareName).StartsWith(title, StringComparison.Ordinal) || TextNormalizer.Key(t.Name).Contains(title, StringComparison.Ordinal)).ToList();
        return titled.Count > 0 ? [.. titled, .. matching.Except(titled)] : matching;
    }

    public static SongQuery? Parse(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var artists = doc.RootElement.GetProperty("artists").EnumerateArray().Select(a => (a.GetString() ?? "").Trim()).Where(a => a.Length > 0).ToList();
            var title = (doc.RootElement.GetProperty("title").GetString() ?? "").Trim();
            return artists.Count == 0 && title.Length == 0 ? null : new SongQuery(artists, title);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException) { return null; }
    }

    const string Gbnf = """
        root ::= "{\"artists\":[" (str ("," str){0,3})? "],\"title\":" str "}"
        str ::= "\"" [^"\\\n]{0,60} "\""
        """;

    const string System =
        "Kullanıcı Spotify'da çalmak istediği bir şarkıyı Türkçe tarif ediyor. Sanatçı adlarını Türkçe eklerinden ayırıp doğru yazımıyla çıkar " +
        "(futurela → Future, drakenin → Drake, tarkanın → Tarkan, weeknd in → The Weeknd). Şarkı adını sadece kullanıcı söylediyse ya da tarif tek bir şarkıyı " +
        "açıkça gösteriyorsa ve eminsen title'a yaz; emin değilsen title boş kalsın, şarkıyı sonra müzik kataloğundan bulacağım. Sadece JSON yaz.\n" +
        "Örnekler:\n" +
        "tarkanın şu kuzu kuzu şarkısını aç -> {\"artists\":[\"Tarkan\"],\"title\":\"Kuzu Kuzu\"}\n" +
        "drake ile rihannanın ortak bir şarkısı vardı -> {\"artists\":[\"Drake\",\"Rihanna\"],\"title\":\"\"}\n" +
        "my eyes şarkısı aç -> {\"artists\":[],\"title\":\"My Eyes\"}\n" +
        "sezen aksunun bir şarkısını aç -> {\"artists\":[\"Sezen Aksu\"],\"title\":\"\"}";
}
