using Jarvis.Core.Text;

namespace Jarvis.Core.Intent;

/// <summary>Eğitim örneklerinden klavye hatalı varyantlar üretir; model gerçek yazım hatalarını görmüş olur.</summary>
public static class Augmenter
{
    public static IEnumerable<string> Variants(string text, int seed, int max = 3)
    {
        var rnd = new Random(seed);
        var original = TextNormalizer.Normalize(text);
        var seen = new HashSet<string> { original };
        var candidates = new List<string>
        {
            TextNormalizer.ToAscii(original),
            DropLetter(original, rnd),
            SwapLetters(original, rnd),
            DoubleLetter(original, rnd),
            TextNormalizer.ToAscii(DropLetter(original, rnd)),
        };
        int count = 0;
        foreach (var c in candidates)
        {
            if (count >= max) yield break;
            if (c.Length > 0 && seen.Add(c)) { count++; yield return c; }
        }
    }

    static List<int> LetterPositions(string s, int minWordLen = 4)
    {
        var list = new List<int>();
        int start = 0;
        for (int i = 0; i <= s.Length; i++)
        {
            if (i < s.Length && s[i] != ' ') continue;
            if (i - start >= minWordLen)
                for (int k = start + 1; k < i - 1; k++) list.Add(k);   // kelimenin ilk/son harfine dokunma
            start = i + 1;
        }
        return list;
    }

    static string DropLetter(string s, Random rnd)
    {
        var p = LetterPositions(s);
        return p.Count == 0 ? s : s.Remove(p[rnd.Next(p.Count)], 1);
    }

    static string SwapLetters(string s, Random rnd)
    {
        var p = LetterPositions(s).Where(i => i + 1 < s.Length && s[i + 1] != ' ').ToList();
        if (p.Count == 0) return s;
        var i = p[rnd.Next(p.Count)];
        var a = s.ToCharArray();
        (a[i], a[i + 1]) = (a[i + 1], a[i]);
        return new string(a);
    }

    static string DoubleLetter(string s, Random rnd)
    {
        var p = LetterPositions(s);
        if (p.Count == 0) return s;
        var i = p[rnd.Next(p.Count)];
        return s.Insert(i, s[i].ToString());
    }
}
