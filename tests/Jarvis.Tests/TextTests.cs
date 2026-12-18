using Jarvis.Core.Features;
using Jarvis.Core.Text;

namespace Jarvis.Tests;

public class TextTests
{
    [Theory]
    [InlineData("Spotify'dan  TARKAN çal!", "spotifydan tarkan çal")]
    [InlineData("İNDİRİLENLER", "indirilenler")]
    [InlineData("  sesi, 30 yap. ", "sesi 30 yap")]
    public void Normalize_LowersTurkishAndCleansPunctuation(string input, string expected) =>
        Assert.Equal(expected, TextNormalizer.Normalize(input));

    [Fact]
    public void ToAscii_ReplacesTurkishLetters() =>
        Assert.Equal("cgisou", TextNormalizer.ToAscii("çğışöü"));

    [Fact]
    public void Featurize_IgnoresTurkishCharactersAndCase()
    {
        var f = new CharNgramFeaturizer();
        Assert.Equal(1.0, Cos(f.Featurize("vatsapı aç"), f.Featurize("VATSAPI AC")), 4);
    }

    [Fact]
    public void Featurize_DifferentCommandsAreFarApart()
    {
        var f = new CharNgramFeaturizer();
        Assert.True(Cos(f.Featurize("discordu kaldır"), f.Featurize("spotify çal")) < 0.3);
    }

    [Fact]
    public void Featurize_EmptyIsZero() => Assert.All(new CharNgramFeaturizer().Featurize("  "), v => Assert.Equal(0f, v));

    internal static double Cos(float[] a, float[] b)
    {
        double d = 0, na = 0, nb = 0;
        for (int i = 0; i < a.Length; i++) { d += a[i] * b[i]; na += a[i] * a[i]; nb += b[i] * b[i]; }
        return na == 0 || nb == 0 ? 0 : d / Math.Sqrt(na * nb);
    }
}
