using Jarvis.Core.Features;
using Jarvis.Core.Intent;

namespace Jarvis.Tests;

public class IntentTests
{
    static IntentModel ToyModel()
    {
        var m = new IntentModel(new ZeroEmbedder(), new CharNgramFeaturizer());
        m.Train([
            ("discordu aç", "app.open"), ("steami aç", "app.open"), ("chrome başlat", "app.open"),
            ("sesi kıs", "volume.down"), ("sesi azalt", "volume.down"), ("sesi düşür", "volume.down"),
            ("saat kaç", "time.now"), ("saati söyle", "time.now"), ("saat kaç oldu", "time.now"),
        ]);
        return m;
    }

    [Fact]
    public void Train_SeparableToyData_LearnsAll()
    {
        var m = ToyModel();
        Assert.Equal("app.open", m.Classify("discordu aç").Intent);
        Assert.Equal("volume.down", m.Classify("sesi kıs").Intent);
        Assert.Equal("time.now", m.Classify("saat kac").Intent);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("?!.")]
    public void Classify_EmptyOrWhitespace_ReturnsUnknown(string text)
    {
        var p = ToyModel().Classify(text);
        Assert.Equal(IntentData.None, p.Intent);
        Assert.Equal(0f, p.Confidence);
    }

    [Fact]
    public void Classify_VeryLongText_DoesNotThrow() =>
        Assert.NotNull(ToyModel().Classify(string.Concat(Enumerable.Repeat("sesi kıs ", 300))));

    [Fact]
    public void Classify_ProbabilitiesSumToOne()
    {
        var clf = new SoftmaxClassifier();
        clf.Train([[1, 0], [0, 1], [1, 1]], [0, 1, 2], 3, epochs: 5);
        Assert.Equal(1.0, clf.Predict([0.3f, 0.7f]).Sum(), 4);
    }

    [Fact]
    public void Augmenter_IsDeterministicAndExcludesOriginal()
    {
        var a = Augmenter.Variants("spotifyda şarkı çal", 3).ToList();
        Assert.Equal(a, Augmenter.Variants("spotifyda şarkı çal", 3).ToList());
        Assert.DoesNotContain("spotifyda şarkı çal", a);
        Assert.Contains("spotifyda sarki cal", a);
        Assert.InRange(a.Count, 1, 3);
    }

    sealed class ZeroEmbedder : IEmbedder
    {
        public int Dimension => 4;
        public float[] Embed(string text) => new float[4];
    }
}
