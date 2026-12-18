namespace Jarvis.Core.Features;

/// <summary>Metni sabit boyutlu, birim uzunlukta bir anlam vektörüne çevirir.</summary>
public interface IEmbedder
{
    int Dimension { get; }
    float[] Embed(string text);
}

public sealed class ModelMissingException(string path)
    : Exception($"Model bulunamadı: {path}. scripts/download-model.ps1 dosyasını çalıştırın.")
{
    public string ModelPath { get; } = path;
}
