using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Automation;
using Sevil.Actions.Platform;
using Sevil.Core.Text;

namespace Sevil.Actions.Media;

/// <summary>
/// Spotify masaüstü uygulamasında arka planda arar ve ilk şarkıyı çalar. Spotify'ın erişilebilirlik ağacı (UI Automation)
/// üzerinden arama kutusuna yazar ve öneri listesindeki ilk "Çal" düğmesine basar: pencere öne gelmez, odak değişmez,
/// Spotify simge durumundayken de çalışır. API anahtarı gerekmez.
/// </summary>
public static partial class SpotifyPlayer
{
    [GeneratedRegex(@"^(Çal|Play):", RegexOptions.IgnoreCase)]
    private static partial Regex PlayButton();

    static readonly HashSet<string> IdleTitles = ["Spotify", "Spotify Premium", "Spotify Free"];

    /// <summary>Çalan şarkı ("Drake - God's Plan"); çalamadıysa null.</summary>
    public static Task<string?> SearchAndPlayAsync(string query, CancellationToken ct) => Task.Run(async () =>
    {
        var window = await EnsureRunningAsync(ct);
        if (window == 0) return null;
        var root = AutomationElement.FromHandle(window);

        // İlk sorguda Chromium erişilebilirlik ağacını yeni kurar; kutu görünene kadar bekle.
        var box = await Poll(() => root.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ComboBox)), 8000, ct);
        if (box is null || !box.TryGetCurrentPattern(ValuePattern.Pattern, out var vp)) return null;
        ((ValuePattern)vp).SetValue(query);

        var button = await Poll(() => FirstSuggestion(box, query), 8000, ct);
        if (button is null) return null;
        var fallback = button.Current.Name[(button.Current.Name.IndexOf(':') + 1)..].Trim();
        var before = Title(window);
        ((InvokePattern)button.GetCurrentPattern(InvokePattern.Pattern)).Invoke();

        // Çalmaya başlayınca pencere başlığı "Sanatçı - Şarkı" olur; önceki şarkının başlığını değil, yenisini bekle.
        var title = await Poll(() => { var t = Title(window); return t is null || IdleTitles.Contains(t) || t == before ? null : t; }, 3000, ct);
        if (title is null && Title(window) is { } now && !IdleTitles.Contains(now) && now.EndsWith(fallback)) title = now;   // aynı şarkı tekrar
        return title ?? fallback;
    }, ct);

    /// <summary>Spotify açık değilse başlatır, pencereyi küçültür ve odağı geri verir.</summary>
    static async Task<nint> EnsureRunningAsync(CancellationToken ct)
    {
        var window = Find();
        if (window != 0) return window;
        var before = Platform.Windows.Foreground();
        Shell.Open("spotify:");
        window = await Poll(() => Find() is var h && h != 0 ? (nint?)h : null, 15000, ct) ?? 0;
        if (window == 0) return 0;
        Platform.Windows.Minimize(window);
        Platform.Windows.Activate(before);
        return window;
    }

    static nint Find() => Process.GetProcessesByName("Spotify").FirstOrDefault(p => p.MainWindowHandle != 0)?.MainWindowHandle ?? 0;

    static string? Title(nint window) =>
        Process.GetProcessesByName("Spotify").FirstOrDefault(p => p.MainWindowHandle == window)?.MainWindowTitle;

    /// <summary>Arama kutusunun öneri listesindeki ilk çal düğmesi. Liste bu aramaya ait değilse (eski öneriler) null.</summary>
    static AutomationElement? FirstSuggestion(AutomationElement box, string query)
    {
        var walker = TreeWalker.ControlViewWalker;
        var list = walker.GetNextSibling(box);
        while (list is not null && list.Current.ControlType != ControlType.List) list = walker.GetNextSibling(list);
        if (list is null) return null;
        var grid = list.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.DataGrid));
        if (grid is null) return null;
        var items = grid.FindAll(TreeScope.Children, Condition.TrueCondition);
        if (items.Count == 0) return null;
        // Öneriler yazılan metinle başlar (Spotify düzeltir: "tarkan simarik" → "tarkan şımarık"); eski listeyi ayırt etmek için.
        var first = Plain(items[0].Current.Name);
        var q = Plain(query);
        if (!first.StartsWith(q.Split(' ')[0]) && FuzzyLike(first, q) == false) return null;
        foreach (AutomationElement b in grid.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button)))
            if (PlayButton().IsMatch(b.Current.Name)) return b;
        return null;
    }

    static string Plain(string s) => TextNormalizer.Key(s.Replace("'", "").Replace("’", ""));
    static bool FuzzyLike(string suggestion, string query) => Core.Slots.FuzzyMatcher.Score(query, suggestion) >= 0.6;

    static async Task<T?> Poll<T>(Func<T?> get, int timeoutMs, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < timeoutMs)
        {
            try { var v = get(); if (v is not null) return v; }
            catch (ElementNotAvailableException) { }
            catch (InvalidOperationException) { }
            catch (COMException) { }
            await Task.Delay(200, ct);
        }
        return default;
    }
}
