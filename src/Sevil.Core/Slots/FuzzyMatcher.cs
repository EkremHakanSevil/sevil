using Sevil.Core.Text;

namespace Sevil.Core.Slots;

/// <summary>Yazım hatalı bir adı aday listesindeki en benzer adla eşleştirir.</summary>
public static class FuzzyMatcher
{
    public static (string Candidate, double Score)? Best(string query, IEnumerable<string> candidates, double minScore = 0.6)
    {
        var q = TextNormalizer.Key(query);
        if (q.Length == 0) return null;
        (string, double)? best = null;
        foreach (var c in candidates)
        {
            var s = Score(q, TextNormalizer.Key(c));
            if (s >= minScore && (best is null || s > best.Value.Item2)) best = (c, s);
        }
        return best;
    }

    /// <summary>0..1 benzerlik. Sorgu adın kelimelerinden biriyle ya da baş harfleriyle tam eşleşirse yüksek puan.</summary>
    public static double Score(string q, string name)
    {
        if (q.Length == 0 || name.Length == 0) return 0;
        if (q == name) return 1;
        // Sorgu adın içinde kelime sınırlarıyla geçiyorsa ("not defteri" → "adsiz - not defteri")
        if (q.Length >= 3 && $" {name} ".Contains($" {q} ")) return 0.9;
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var compact = name.Replace(" ", "");
        double best = Similarity(q.Replace(" ", ""), compact);
        foreach (var w in words) best = Math.Max(best, Similarity(q, w) * 0.97);
        if (words.Length > 1 && words.Contains(q)) best = Math.Max(best, 0.95);
        // "vs code" → "Visual Studio Code": baş harfler + son kelime
        var qWords = q.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (qWords.Length >= 2 && qWords[^1] == words[^1] && words.Length > qWords.Length) best = Math.Max(best, 0.85);
        var initials = string.Concat(words.Select(w => w[0]));
        if (q.Length >= 2 && q.Replace(" ", "") == initials) best = Math.Max(best, 0.8);
        return best;
    }

    static double Similarity(string a, string b)
    {
        int max = Math.Max(a.Length, b.Length);
        double lev = 1 - (double)Levenshtein(a, b) / max;
        return Math.Max(lev, Jaccard(a, b));
    }

    static double Jaccard(string a, string b)
    {
        static HashSet<string> Grams(string s)
        {
            var g = new HashSet<string>();
            var w = $"<{s}>";
            for (int i = 0; i + 2 <= w.Length; i++) g.Add(w.Substring(i, 2));
            return g;
        }
        var ga = Grams(a);
        var gb = Grams(b);
        int inter = ga.Count(gb.Contains);
        return (double)inter / (ga.Count + gb.Count - inter);
    }

    public static int Levenshtein(string a, string b)
    {
        var prev = new int[b.Length + 1];
        var cur = new int[b.Length + 1];
        for (int j = 0; j <= b.Length; j++) prev[j] = j;
        for (int i = 1; i <= a.Length; i++)
        {
            cur[0] = i;
            for (int j = 1; j <= b.Length; j++)
            {
                int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                cur[j] = Math.Min(Math.Min(cur[j - 1] + 1, prev[j] + 1), prev[j - 1] + cost);
                // komşu harf yer değiştirmesi tek hata sayılır
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1]) cur[j] = Math.Min(cur[j], prev[j - 1]);
            }
            (prev, cur) = (cur, prev);
        }
        return prev[b.Length];
    }
}
