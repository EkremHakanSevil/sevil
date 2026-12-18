using Jarvis.Core.Features;

namespace Jarvis.Tests;

/// <summary>Gerçek modeli gerektiren testler için ortak yardımcı. Model yoksa test atlanır.</summary>
public static class TestModel
{
    static readonly Lazy<E5Embedder?> Shared = new(() => Dir is null ? null : new E5Embedder(Dir));

    public static string RepoRoot
    {
        get
        {
            var d = new DirectoryInfo(AppContext.BaseDirectory);
            while (d is not null && !File.Exists(Path.Combine(d.FullName, "Jarvis.sln"))) d = d.Parent;
            return d?.FullName ?? throw new InvalidOperationException("Jarvis.sln bulunamadi");
        }
    }

    public static string? Dir
    {
        get
        {
            var dir = Path.Combine(RepoRoot, "models");
            return File.Exists(Path.Combine(dir, E5Embedder.ModelFile)) ? dir : null;
        }
    }

    public static E5Embedder EmbedderOrSkip()
    {
        Assert.SkipWhen(Shared.Value is null, "models/ yok: scripts/download-model.ps1 calistirin");
        return Shared.Value!;
    }
}
