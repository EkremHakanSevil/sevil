using Jarvis.Core.Text;

namespace Jarvis.Core.Slots;

/// <summary>Metindeki ilk sayıyı bulur: rakamla (30, 80'e) ya da yazıyla (on beş, yüzde elli, yarım saat).</summary>
public static class NumberParser
{
    static readonly Dictionary<string, int> Ones = new()
    {
        ["sifir"] = 0, ["bir"] = 1, ["iki"] = 2, ["uc"] = 3, ["dort"] = 4, ["bes"] = 5,
        ["alti"] = 6, ["yedi"] = 7, ["sekiz"] = 8, ["dokuz"] = 9,
    };
    static readonly Dictionary<string, int> Tens = new()
    {
        ["on"] = 10, ["yirmi"] = 20, ["otuz"] = 30, ["kirk"] = 40, ["elli"] = 50,
        ["altmis"] = 60, ["yetmis"] = 70, ["seksen"] = 80, ["doksan"] = 90,
    };

    public static bool TryParse(string text, out int value)
    {
        value = 0;
        var words = TextNormalizer.Key(text).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < words.Length; i++)
        {
            var digits = new string(words[i].TakeWhile(char.IsDigit).ToArray());
            if (digits.Length > 0 && int.TryParse(digits, out value)) return true;
            if (words[i] == "yarim") { value = 30; return true; }   // "yarım saat" → 30 (dakika)
            if (words[i] == "yuzde") continue;                       // "yüzde elli": işaret kelimesi
            int total = 0, used = 0;
            for (int j = i; j < words.Length; j++)
            {
                var w = StripCase(words[j]);
                if (w == "yuz" && total < 100) { total = (total == 0 ? 1 : total) * 100; used++; continue; }
                if (Tens.TryGetValue(w, out var t) && total % 100 == 0) { total += t; used++; continue; }
                if (Ones.TryGetValue(w, out var o) && total % 10 == 0) { total += o; used++; continue; }
                break;
            }
            // "bir" tek başına genelde sayı değil ("bir şarkı çal"); sadece arkasından birim geliyorsa say.
            if (used > 0 && !(used == 1 && words[i] == "bir" && !IsUnit(words, i + 1)))
            {
                value = total;
                return true;
            }
        }
        return false;
    }

    static bool IsUnit(string[] words, int i) =>
        i < words.Length && (words[i].StartsWith("dakika") || words[i].StartsWith("saniye") || words[i].StartsWith("saat") || words[i] is "dk" or "sn");

    /// <summary>"elliye", "otuza" gibi yönelme eklerini atar.</summary>
    static string StripCase(string w)
    {
        if (Ones.ContainsKey(w) || Tens.ContainsKey(w) || w == "yuz") return w;
        foreach (var s in new[] { "ye", "ya", "e", "a" })
            if (w.EndsWith(s))
            {
                var stem = w[..^s.Length];
                if (Ones.ContainsKey(stem) || Tens.ContainsKey(stem) || stem == "yuz") return stem;
            }
        return w;
    }
}
