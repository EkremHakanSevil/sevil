using System.Text.Json;
using Sevil.Core.Features;
using Sevil.Core.Intent;

namespace Sevil.Tests;

/// <summary>Eğitimde hiç görülmemiş, Gemini'nin ayrıca yazdığı cümlelerle gerçek modelin doğruluğu.</summary>
public class AccuracyTests(ITestOutputHelper helper)
{
    readonly Report output = new(helper, Path.Combine(TestModel.RepoRoot, "tests", "accuracy-report.txt"));

    sealed class Report(ITestOutputHelper helper, string file)
    {
        bool _started;
        public void WriteLine(string line)
        {
            helper.WriteLine(line);
            if (!_started) { File.WriteAllText(file, ""); _started = true; }
            File.AppendAllText(file, line + Environment.NewLine);
        }
    }

    sealed record Sample(string Text, string Intent);

    [Fact]
    public void HeldOut_AtLeast90Percent()
    {
        var embedder = new EmbeddingCache(TestModel.EmbedderOrSkip(), Path.Combine(Path.GetTempPath(), "sevil-test-embeddings.bin"));
        var root = TestModel.RepoRoot;
        var intents = IntentData.LoadDirectory(Path.Combine(root, "data", "intents"));
        var model = new IntentModel(embedder, new CharNgramFeaturizer());
        var sw = System.Diagnostics.Stopwatch.StartNew();
        model.Train(TrainingSet.Build(intents));
        embedder.Save();
        output.WriteLine($"Eğitim: {sw.Elapsed.TotalSeconds:0.0} sn, {intents.Sum(i => i.Examples.Count)} örnek");

        var samples = JsonSerializer.Deserialize<List<Sample>>(
            File.ReadAllText(Path.Combine(root, "data", "test", "heldout.json")),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        int correct = 0;
        var all = new List<(bool Right, float Conf)>();
        foreach (var s in samples)
        {
            var p = model.Classify(s.Text);
            all.Add((p.Intent == s.Intent, p.Confidence));
            if (p.Intent == s.Intent) correct++;
            else output.WriteLine($"YANLIŞ  {s.Text,-45} beklenen {s.Intent,-15} tahmin {p.Intent} ({p.Confidence:0.00})");
        }
        foreach (var t in new[] { 0.3f, 0.4f, 0.5f, 0.6f, 0.7f, 0.75f })
        {
            var auto = all.Where(a => a.Conf >= t).ToList();
            output.WriteLine($"Eşik {t:0.00}: sormadan yapılan %{100.0 * auto.Count / all.Count:0.0}, bunların doğruluğu %{100.0 * auto.Count(a => a.Right) / Math.Max(1, auto.Count):0.0}, yanlış iş {auto.Count(a => !a.Right)}");
        }
        double acc = (double)correct / samples.Count;
        output.WriteLine($"Doğruluk: {correct}/{samples.Count} = %{acc * 100:0.0}");
        Assert.True(acc >= 0.90, $"Doğruluk %{acc * 100:0.0}");
    }
}
