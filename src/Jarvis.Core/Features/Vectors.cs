namespace Jarvis.Core.Features;

public static class Vectors
{
    public static void NormalizeInPlace(float[] v)
    {
        double sum = 0;
        foreach (var x in v) sum += x * x;
        if (sum == 0) return;
        var inv = (float)(1 / Math.Sqrt(sum));
        for (int i = 0; i < v.Length; i++) v[i] *= inv;
    }

    public static float Dot(float[] a, float[] b)
    {
        float d = 0;
        for (int i = 0; i < a.Length; i++) d += a[i] * b[i];
        return d;
    }
}
