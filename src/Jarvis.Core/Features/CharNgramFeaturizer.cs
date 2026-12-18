using Jarvis.Core.Text;

namespace Jarvis.Core.Features;

/// <summary>
/// Metni 2-4 harflik parçalara bölüp sabit boyutlu bir vektöre karıştırır (hashing).
/// Yazım hatalarında parçaların çoğu aynı kaldığı için benzer cümleler yakın düşer.
/// </summary>
public sealed class CharNgramFeaturizer(int dims = 2048)
{
    public int Dimension { get; } = dims;

    public float[] Featurize(string text)
    {
        var v = new float[Dimension];
        var key = TextNormalizer.Key(text);
        if (key.Length == 0) return v;
        foreach (var word in key.Split(' '))
        {
            var w = $"<{word}>";
            for (int n = 2; n <= 4; n++)
                for (int i = 0; i + n <= w.Length; i++)
                    v[Hash(w.AsSpan(i, n)) % (uint)Dimension] += 1f;
        }
        Vectors.NormalizeInPlace(v);
        return v;
    }

    static uint Hash(ReadOnlySpan<char> s)
    {
        uint h = 2166136261;
        foreach (var c in s) { h ^= c; h *= 16777619; }
        return h;
    }
}
