using Jarvis.Core.Features;
using Jarvis.Core.Text;

namespace Jarvis.Core.Intent;

public sealed record IntentPrediction(string Intent, float Confidence, IReadOnlyList<(string Intent, float P)> Top3);

/// <summary>Anlam vektörü + harf parçası vektörünü birleştirip softmax sınıflandırıcıyla komutu tahmin eder.</summary>
public sealed class IntentModel(IEmbedder embedder, CharNgramFeaturizer ngram, float ngramWeight = 0.6f)
{
    public const int MaxChars = 500;
    public static readonly IntentPrediction Unknown = new(IntentData.None, 0f, []);

    readonly SoftmaxClassifier _clf = new();
    string[] _labels = [];
    float[] _mean = [], _invStd = [];

    public IReadOnlyList<string> Labels => _labels;
    public bool IsTrained => _labels.Length > 0;

    public float[] Features(string text)
    {
        var e = embedder.Embed(text);
        var n = ngram.Featurize(text);
        var f = new float[e.Length + n.Length];
        e.CopyTo(f, 0);
        for (int i = 0; i < n.Length; i++) f[e.Length + i] = n[i] * ngramWeight;
        return f;
    }

    public void Train(IEnumerable<(string Text, string Intent)> examples, int epochs = 30, float lr = 0.05f)
    {
        var list = examples.Select(e => (Text: Clip(TextNormalizer.Normalize(e.Text)), e.Intent))
                           .Where(e => e.Text.Length > 0).Distinct().ToList();
        var labels = list.Select(e => e.Intent).Distinct().Order(StringComparer.Ordinal).ToArray();
        var index = labels.Select((l, i) => (l, i)).ToDictionary(t => t.l, t => t.i);
        var x = list.AsParallel().AsOrdered().Select(e => Features(e.Text)).ToArray();
        FitScaler(x);
        foreach (var row in x) Scale(row);
        var y = list.Select(e => index[e.Intent]).ToArray();
        _clf.Train(x, y, labels.Length, epochs, lr);
        _labels = labels;
    }

    public IntentPrediction Classify(string text)
    {
        var t = Clip(TextNormalizer.Normalize(text ?? ""));
        if (t.Length == 0 || !IsTrained) return Unknown;
        var f = Features(t);
        Scale(f);
        var p = _clf.Predict(f);
        var ranked = p.Select((v, i) => (Intent: _labels[i], P: v)).OrderByDescending(r => r.P).ToList();
        return new IntentPrediction(ranked[0].Intent, ranked[0].P, ranked.Take(3).ToList());
    }

    /// <summary>Her özelliği eğitim verisindeki ortalama ve sapmaya göre ölçekler. e5 vektörleri hep birbirine çok benzediği için
    /// ortak kısmı çıkarmak ayrıştırmayı belirgin şekilde artırır.</summary>
    void FitScaler(float[][] x)
    {
        int d = x[0].Length;
        _mean = new float[d];
        _invStd = new float[d];
        foreach (var row in x) for (int j = 0; j < d; j++) _mean[j] += row[j];
        for (int j = 0; j < d; j++) _mean[j] /= x.Length;
        var variance = new double[d];
        foreach (var row in x) for (int j = 0; j < d; j++) { var c = row[j] - _mean[j]; variance[j] += c * c; }
        for (int j = 0; j < d; j++) _invStd[j] = (float)(1 / Math.Sqrt(variance[j] / x.Length + 1e-4));
    }

    void Scale(float[] f)
    {
        for (int j = 0; j < f.Length; j++) f[j] = (f[j] - _mean[j]) * _invStd[j];
    }

    static string Clip(string s) => s.Length <= MaxChars ? s : s[..MaxChars];
}
