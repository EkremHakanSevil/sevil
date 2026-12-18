using Sevil.Core.Intent;
using Sevil.Core.Text;

namespace Sevil.Core.Slots;

/// <summary>Komut kelimeleri ve dolgu kelimeleri atıldıktan sonra kalan "asıl" kısmı (program adı, şarkı, arama metni) bulur.</summary>
public static class SlotExtractor
{
    static readonly HashSet<string> Fillers = new[]
    {
        "lütfen", "bana", "benim", "bir", "bi", "şu", "şunu", "şuna", "bu", "bunu", "ya", "be", "hadi", "acaba", "mısın", "misin",
        "musun", "müsün", "mi", "mı", "mu", "mü", "bakalım", "uygulamasını", "uygulamayı", "uygulaması", "programını", "programı",
        "bilgisayarımdaki", "bilgisayardaki", "pcdeki", "biraz", "hemen", "şimdi", "artık", "tamamen",
    }.Select(TextNormalizer.Key).ToHashSet();

    /// <summary>Kalan metnin bir ad olduğu komutlar: son kelimedeki hâl eki atılır ("discordu" → "discord").</summary>
    static readonly HashSet<string> NameIntents = ["app.open", "app.close", "app.uninstall", "site.open", "folder.open", "weather", "bluetooth.connect", "bluetooth.disconnect"];

    /// <summary>Kalan metnin serbest arama olduğu komutlar: komut/dolgu kelimeleri sadece baştan ve sondan atılır,
    /// ortadakiler şarkı/arama adının parçasıdır ("duman bu akşam" → "bu" kalır).</summary>
    static readonly HashSet<string> SearchIntents = ["music.play", "web.search", "youtube.search", "news"];

    // Uzundan kısaya: önce "dan", sonra "a" denenir.
    static readonly string[] Suffixes =
        ["ndan", "nden", "dan", "den", "tan", "ten", "nda", "nde", "yla", "yle", "da", "de", "ta", "te",
         "yı", "yi", "yu", "yü", "nı", "ni", "nu", "nü", "ya", "ye", "ı", "i", "u", "ü", "a", "e"];

    public static string Remainder(string text, IntentDef intent)
    {
        var keywords = intent.Keywords.Select(TextNormalizer.Key).Where(k => k.Length > 0).ToHashSet();
        var words = new List<(string Word, bool HadApostrophe, bool Drop)>();
        foreach (var token in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var cut = token.IndexOfAny(['\'', '’']);
            var stem = TextNormalizer.Normalize(cut > 0 ? token[..cut] : token);   // "Steam'i" → "steam"
            foreach (var w in stem.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var key = TextNormalizer.Key(w);
                words.Add((w, cut > 0, Fillers.Contains(key) || keywords.Contains(key) || IsInflectionOf(key, keywords)));
            }
        }
        List<(string Word, bool HadApostrophe)> kept;
        if (SearchIntents.Contains(intent.Id))
        {
            int start = 0, end = words.Count;
            while (start < end && words[start].Drop) start++;
            while (end > start && words[end - 1].Drop) end--;
            kept = words.Skip(start).Take(end - start).Select(w => (w.Word, w.HadApostrophe)).ToList();
        }
        else kept = words.Where(w => !w.Drop).Select(w => (w.Word, w.HadApostrophe)).ToList();
        if (kept.Count == 0) return "";
        if (NameIntents.Contains(intent.Id) && !kept[^1].HadApostrophe)
            kept[^1] = (StripSuffix(kept[^1].Word), false);
        return string.Join(' ', kept.Select(k => k.Word));
    }

    /// <summary>"kaldırır", "açsana", "çalabilir" gibi komut kelimesinin çekimli halleri.</summary>
    static bool IsInflectionOf(string key, HashSet<string> keywords) =>
        keywords.Any(k => k.Length >= 3 && key.Length > k.Length && key.Length - k.Length <= 5 && key.StartsWith(k))
        || keywords.Any(k => k.Length >= 6 && Math.Abs(k.Length - key.Length) <= 1 && FuzzyMatcher.Levenshtein(k, key) <= 1);   // "spotfydan" → "spotifydan"

    public static string StripSuffix(string word)
    {
        foreach (var s in Suffixes)
            if (word.EndsWith(s) && word.Length - s.Length >= 4)
                return word[..^s.Length];
        return word;
    }
}
