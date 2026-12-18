using System.Text.Json;

namespace Jarvis.Core.Intent;

/// <summary>Bir komutun tanımı: kimliği, ayrıntı çıkarırken atılacak komut kelimeleri ve eğitim örnekleri.</summary>
public sealed record IntentDef(string Id, IReadOnlyList<string> Keywords, IReadOnlyList<string> Examples);

public static class IntentData
{
    /// <summary>Modelin "bu bir komut değil" dediği sınıf.</summary>
    public const string None = "none";

    static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    sealed record FileShape(string Intent, List<string>? Keywords, List<string> Examples);

    public static IReadOnlyList<IntentDef> LoadDirectory(string dir) =>
        Directory.GetFiles(dir, "*.json")
            .Order(StringComparer.Ordinal)
            .Select(f =>
            {
                var s = JsonSerializer.Deserialize<FileShape>(File.ReadAllText(f), Options)
                        ?? throw new InvalidDataException($"Boş dosya: {f}");
                return new IntentDef(s.Intent, s.Keywords ?? [], s.Examples);
            })
            .ToList();
}
