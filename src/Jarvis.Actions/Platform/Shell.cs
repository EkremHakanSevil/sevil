using System.Diagnostics;

namespace Jarvis.Actions.Platform;

/// <summary>Süreç başlatmanın tek yolu: sabit program + ayrı argümanlar ya da bir adres. Metin asla komut satırına yapıştırılmaz.</summary>
public static class Shell
{
    public static Process? Run(string file, params string[] args)
    {
        var psi = new ProcessStartInfo(file) { UseShellExecute = false, CreateNoWindow = true };
        foreach (var a in args) psi.ArgumentList.Add(a);
        return Process.Start(psi);
    }

    /// <summary>Kaldırıcı gibi kendi penceresi olan programlar (yönetici isteyebilir: Windows onay penceresi çıkar).</summary>
    public static void RunVisible(string file, IEnumerable<string> args)
    {
        var psi = new ProcessStartInfo(file) { UseShellExecute = true };
        psi.Arguments = string.Join(' ', args.Select(Quote));
        Process.Start(psi);
    }

    /// <summary>Adres ya da klasörü varsayılan uygulamayla açar (https:, spotify:, shell: ...).</summary>
    public static void Open(string target) => Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });

    public static async Task<string> CaptureAsync(string file, string[] args, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(file)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, StandardOutputEncoding = System.Text.Encoding.UTF8,
        };
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi) ?? throw new InvalidOperationException(file + " başlatılamadı");
        var output = await p.StandardOutput.ReadToEndAsync(ct);
        await p.WaitForExitAsync(ct);
        return output;
    }

    static string Quote(string a) => a.Length == 0 || a.Any(char.IsWhiteSpace) ? $"\"{a.Replace("\"", "\\\"")}\"" : a;
}
