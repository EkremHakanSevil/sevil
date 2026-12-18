using System.Numerics;

namespace Jarvis.Core.Intent;

/// <summary>
/// Çok sınıflı lojistik (softmax) regresyon. Mini-batch gradyan inişi, L2 düzenleme.
/// Birkaç bin örnekte işlemcide birkaç saniyede eğitilir.
/// </summary>
public sealed class SoftmaxClassifier
{
    float[][] _w = [];   // [sınıf][özellik]
    float[] _b = [];

    public int Classes => _b.Length;
    public int Features => _w.Length == 0 ? 0 : _w[0].Length;

    public void Train(float[][] x, int[] y, int classes, int epochs = 40, float lr = 0.5f, float l2 = 1e-4f, int seed = 7)
    {
        if (x.Length == 0) throw new ArgumentException("Eğitim verisi boş", nameof(x));
        int d = x[0].Length;
        _w = Enumerable.Range(0, classes).Select(_ => new float[d]).ToArray();
        _b = new float[classes];
        var order = Enumerable.Range(0, x.Length).ToArray();
        var rnd = new Random(seed);
        var probs = new float[classes];
        const int batch = 32;
        var gradW = Enumerable.Range(0, classes).Select(_ => new float[d]).ToArray();
        var gradB = new float[classes];

        for (int epoch = 0; epoch < epochs; epoch++)
        {
            rnd.Shuffle(order);
            float rate = lr / (1 + epoch * 0.1f);
            for (int start = 0; start < order.Length; start += batch)
            {
                int end = Math.Min(order.Length, start + batch);
                foreach (var g in gradW) Array.Clear(g);
                Array.Clear(gradB);
                for (int k = start; k < end; k++)
                {
                    var xi = x[order[k]];
                    Scores(xi, probs);
                    Softmax(probs);
                    probs[y[order[k]]] -= 1f;               // dL/dz = p - onehot
                    for (int c = 0; c < classes; c++)
                    {
                        var err = probs[c];
                        if (MathF.Abs(err) < 1e-5f) continue;
                        Axpy(err, xi, gradW[c]);
                        gradB[c] += err;
                    }
                }
                float scale = rate / (end - start);
                for (int c = 0; c < classes; c++)
                {
                    var w = _w[c];
                    var g = gradW[c];
                    float decay = 1 - rate * l2;
                    for (int j = 0; j < d; j++) w[j] = w[j] * decay - scale * g[j];
                    _b[c] -= scale * gradB[c];
                }
            }
        }
    }

    public float[] Predict(float[] x)
    {
        var p = new float[Classes];
        Scores(x, p);
        Softmax(p);
        return p;
    }

    void Scores(float[] x, float[] into)
    {
        for (int c = 0; c < _w.Length; c++) into[c] = Dot(_w[c], x) + _b[c];
    }

    static void Softmax(float[] z)
    {
        float max = z.Max(), sum = 0;
        for (int i = 0; i < z.Length; i++) { z[i] = MathF.Exp(z[i] - max); sum += z[i]; }
        for (int i = 0; i < z.Length; i++) z[i] /= sum;
    }

    static float Dot(float[] a, float[] b)
    {
        int n = Vector<float>.Count, i = 0;
        var acc = Vector<float>.Zero;
        for (; i <= a.Length - n; i += n) acc += new Vector<float>(a, i) * new Vector<float>(b, i);
        float s = Vector.Dot(acc, Vector<float>.One);
        for (; i < a.Length; i++) s += a[i] * b[i];
        return s;
    }

    static void Axpy(float alpha, float[] x, float[] y)
    {
        int n = Vector<float>.Count, i = 0;
        var va = new Vector<float>(alpha);
        for (; i <= x.Length - n; i += n) (new Vector<float>(y, i) + va * new Vector<float>(x, i)).CopyTo(y, i);
        for (; i < x.Length; i++) y[i] += alpha * x[i];
    }
}
