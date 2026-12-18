using Jarvis.Core.Features;

namespace Jarvis.Tests;

public class EmbedderTests
{
    [Fact]
    public void E5Embedder_MissingModel_ThrowsModelMissingException() =>
        Assert.Throws<ModelMissingException>(() => new E5Embedder(Path.Combine(Path.GetTempPath(), "jarvis-yok-" + Guid.NewGuid())));

    [Fact]
    public void Embed_SimilarCommandsAreCloser()
    {
        var e = TestModel.EmbedderOrSkip();
        var a = e.Embed("whatsappı aç");
        Assert.True(Vectors.Dot(a, e.Embed("vatsapı ac")) > Vectors.Dot(a, e.Embed("sesi kıs")));
    }

    [Fact]
    public void Embed_IsUnitLength()
    {
        var v = TestModel.EmbedderOrSkip().Embed("discordu kaldır");
        Assert.Equal(384, v.Length);
        Assert.Equal(1.0, Math.Sqrt(Vectors.Dot(v, v)), 4);
    }

    [Fact]
    public void Cache_CallsInnerOnceAndSurvivesSaveLoad()
    {
        var file = Path.Combine(Path.GetTempPath(), "jarvis-cache-" + Guid.NewGuid() + ".bin");
        var fake = new CountingEmbedder();
        var cache = new EmbeddingCache(fake, file);
        var first = cache.Embed("saat kaç");
        cache.Embed("saat kaç");
        Assert.Equal(1, fake.Calls);
        cache.Save();
        var reloaded = new EmbeddingCache(new CountingEmbedder(), file);
        Assert.Equal(first, reloaded.Embed("saat kaç"));
        File.Delete(file);
    }

    [Fact]
    public void Cache_CorruptFileStartsEmpty()
    {
        var file = Path.Combine(Path.GetTempPath(), "jarvis-cache-" + Guid.NewGuid() + ".bin");
        File.WriteAllBytes(file, [1, 2, 3]);
        var fake = new CountingEmbedder();
        new EmbeddingCache(fake, file).Embed("x");
        Assert.Equal(1, fake.Calls);
        File.Delete(file);
    }

    sealed class CountingEmbedder : IEmbedder
    {
        public int Calls;
        public int Dimension => 3;
        public float[] Embed(string text) { Calls++; return [text.Length, 1, 0]; }
    }
}
