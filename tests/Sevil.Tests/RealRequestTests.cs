using Sevil.Core.Features;
using Sevil.Core.Intent;

namespace Sevil.Tests;

/// <summary>Kullanıcının gerçekten yazıp sorun yaşadığı cümleler. Hiçbiri bir daha yanlış komuta gitmemeli.</summary>
public class RealRequestTests(ITestOutputHelper output)
{
    static readonly Lazy<IntentModel?> Model = new(() =>
    {
        if (TestModel.Dir is null) return null;
        var embedder = new EmbeddingCache(TestModel.EmbedderOrSkip(), Path.Combine(Path.GetTempPath(), "sevil-test-embeddings.bin"));
        var model = new IntentModel(embedder, new CharNgramFeaturizer());
        model.Train(TrainingSet.Build(IntentData.LoadDirectory(Path.Combine(TestModel.RepoRoot, "data", "intents"))));
        return model;
    });

    /// <summary>accepted: kabul edilen komutlar, "|" ile ayrılır. "none" = komut değil, dil modeline gider.</summary>
    [Theory]
    [InlineData("türkiyenin en uzun nehri hangisi", "none")]
    [InlineData("einstein kimdir", "none")]
    [InlineData("nasılsın", "none")]
    [InlineData("bugün gündemde ne var", "news")]
    [InlineData("elon musk hakkında haberleri araştır", "news")]
    [InlineData("my eyes şarkısı aç", "music.play")]
    [InlineData("spotifydan gods plan başlat", "music.play")]
    [InlineData("future drake ortak bi şarkısı vardı onu aç hele", "music.play|none")]
    [InlineData("fifayı aç", "app.open")]
    [InlineData("airpodsumu bağla", "bluetooth.connect")]
    public void GoesToAcceptedIntent(string text, string accepted)
    {
        var model = Model.Value;
        Assert.SkipWhen(model is null, "models/ yok");
        var p = model!.Classify(text);
        output.WriteLine($"{text} -> {p.Intent} ({p.Confidence:0.00}); ilk üç: {string.Join(", ", p.Top3.Select(t => $"{t.Intent} {t.P:0.00}"))}");
        var ok = accepted.Split("|").Contains(p.Intent) || (accepted.Contains("none") && p.Confidence < 0.60f);   // sormadan yapma eşiğinin altı = dil modeline gider
        Assert.True(ok, $"{p.Intent} ({p.Confidence:0.00})");
    }
}
