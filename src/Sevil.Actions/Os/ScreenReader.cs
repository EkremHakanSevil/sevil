using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using Sevil.Actions.Llm;
using Sevil.Core.Text;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace Sevil.Actions.Os;

/// <summary>
/// Pencerenin görüntüsünü alır ve Windows'un kendi metin tanımasıyla (OCR) içindeki yazıyı okur. Hepsi bilgisayarda olur, dışarı bir şey gitmez.
/// </summary>
public static partial class ScreenReader
{
    /// <summary>Pencerenin görüntüsü; başka pencereler (S.E.V.I.L balonu dahil) üstünde olsa da pencerenin kendisi çizilir.</summary>
    public static Bitmap? CaptureWindow(nint hwnd)
    {
        if (hwnd == 0 || IsIconic(hwnd) || !GetWindowRect(hwnd, out var r)) return null;
        int w = r.Right - r.Left, h = r.Bottom - r.Top;
        if (w < 50 || h < 50) return null;
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            var dc = g.GetHdc();
            var ok = PrintWindow(hwnd, dc, 2 /* PW_RENDERFULLCONTENT: tarayıcı/Electron içeriği de */);
            g.ReleaseHdc(dc);
            if (!ok) g.CopyFromScreen(r.Left, r.Top, 0, 0, new Size(w, h));
        }
        return bmp;
    }

    /// <summary>Tüm ekranın görüntüsü (pencere alınamazsa).</summary>
    public static Bitmap CaptureScreen()
    {
        var b = System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position).Bounds;
        var bmp = new Bitmap(b.Width, b.Height, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.CopyFromScreen(b.Left, b.Top, 0, 0, b.Size);
        return bmp;
    }

    /// <summary>Görüntüdeki yazıyı satır satır okur. Tanıma dili yoksa null.</summary>
    public static async Task<string?> ReadTextAsync(Bitmap bmp)
    {
        var engine = OcrEngine.TryCreateFromUserProfileLanguages() ?? OcrEngine.TryCreateFromLanguage(new Windows.Globalization.Language("tr"));
        if (engine is null) return null;
        // Küçük yazılar büyütülünce daha iyi tanınır; tanıma motorunun sınırını da aşmasın.
        var scale = Math.Min(2.0, OcrEngine.MaxImageDimension / (double)Math.Max(bmp.Width, bmp.Height));
        using var scaled = scale > 1.05 ? new Bitmap(bmp, (int)(bmp.Width * scale), (int)(bmp.Height * scale)) : null;
        using var ms = new MemoryStream();
        (scaled ?? bmp).Save(ms, ImageFormat.Png);
        using var ras = new InMemoryRandomAccessStream();
        await ras.WriteAsync(ms.ToArray().AsBuffer());
        ras.Seek(0);
        var decoder = await BitmapDecoder.CreateAsync(ras);
        using var soft = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
        var result = await engine.RecognizeAsync(soft);
        var sb = new StringBuilder();
        foreach (var line in result.Lines) sb.AppendLine(line.Text);
        return sb.ToString().Trim();
    }

    /// <summary>Dil modeline sığacak kadar metin: çok kısa satırları (düğme, simge yazısı) atar, sınırı aşarsa keser.</summary>
    public static string Trim(string text, int maxChars)
    {
        var lines = text.Split('\n').Select(l => l.Trim()).Where(l => l.Length >= 3 || l.Any(char.IsDigit)).ToList();
        var joined = string.Join('\n', lines);
        return joined.Length <= maxChars ? joined : joined[..maxChars] + "…";
    }

    [StructLayout(LayoutKind.Sequential)] struct Rect { public int Left, Top, Right, Bottom; }
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool GetWindowRect(nint hwnd, out Rect r);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool PrintWindow(nint hwnd, nint hdc, uint flags);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool IsIconic(nint hwnd);
}

/// <summary>"ekrandaki hatayı açıkla", "bunu özetle", "ekrandakini türkçeye çevir": öndeki pencerenin yazısını okuyup dil modeliyle cevaplar.</summary>
public sealed class ScreenExplainAction(LocalLlm llm) : ISevilAction
{
    public string Intent => "screen.explain";
    public bool NeedsConfirmation => false;

    /// <summary>Geliştirici kipi: verilirse ekran yerine bu resim okunur.</summary>
    public static string? TestImage { get; set; }

    /// <summary>Son okunan ekran yazısı (geliştirici kipi için).</summary>
    public static string? LastText { get; private set; }

    public enum ScreenJob { Explain, Summarize, Translate, Read }

    /// <summary>İstekten ne yapılacağı: çevir, özetle, oku ("ne yazıyor") ya da açıkla.</summary>
    public static ScreenJob KindOf(string text)
    {
        var key = TextNormalizer.Key(text);
        if (key.Contains("cevir") || key.Contains("ingilizce") && key.Contains("turkce")) return ScreenJob.Translate;
        if (key.Contains("ozet")) return ScreenJob.Summarize;
        if (key.Contains("ne yaziyor") || key.Contains("oku")) return ScreenJob.Read;
        return ScreenJob.Explain;
    }

    public async Task<ActionResult> RunAsync(ActionRequest r, CancellationToken ct)
    {
        if (!llm.IsAvailable) return ActionResult.Fail("Bunun için bilgi modeli gerekiyor; kurulu değil.");
        r.Status?.Report("Ekrana bakıyorum…");
        await Task.Delay(150, ct);
        using var shot = TestImage is not null ? new Bitmap(TestImage) : ScreenReader.CaptureWindow(r.TargetWindow) ?? ScreenReader.CaptureScreen();
        var title = TestImage is not null ? "Hata" : r.TargetWindow != 0 ? Platform.Windows.Title(r.TargetWindow) : "";
        var raw = await ScreenReader.ReadTextAsync(shot);
        if (raw is null) return ActionResult.Fail("Windows'ta metin tanıma dili kurulu değil (Ayarlar → Dil → Türkçe → Seçenekler).");
        var text = ScreenReader.Trim(raw, 2800);
        LastText = $"[pencere] {title}\n{text}";
        if (text.Length < 10) return ActionResult.Fail("Ekranda okunabilir bir yazı bulamadım.");

        var kind = KindOf(r.Text);
        r.Status?.Report(kind == ScreenJob.Translate ? "Çeviriyorum…" : "Okuyorum…");
        var job = kind switch
        {
            ScreenJob.Translate => "Metnin ana kısmını akıcı Türkçeye çevir. Menü ve düğme yazılarını atla. Sadece çeviriyi yaz.",
            ScreenJob.Summarize => "Metnin ne anlattığını en fazla 3 cümleyle özetle.",
            ScreenJob.Read => "Ekranda ne yazdığını kısaca söyle: başlığı ve önemli kısmı. En fazla 3 cümle.",
            _ => "Kullanıcının sorusunu ekrandaki metne bakarak cevapla. Bir hata mesajı varsa ne demek olduğunu ve nasıl çözülebileceğini söyle; " +
                 "hata yoksa ekranda ne olduğunu kısaca anlat. En fazla 4 cümle.",
        };
        var system = "Sen S.E.V.I.L adlı Türkçe bir masaüstü asistanısın. Kullanıcının ekranındaki pencereden metin tanımayla okunan yazı aşağıda; " +
                     "menü ve düğme yazıları karışmış, bazı harfler bozuk olabilir: bunları sessizce kendin düzelt. " +
                     "Cevabında 'metin tanıma', 'okuma hatası', 'bozuk', 'yanlış okunmuş' gibi sözler ASLA geçmesin. " +
                     "Pencerenin asıl içeriğine (hata mesajı, yazı, makale) odaklan. " + job +
                     " Metinde olmayan bir şeyi uydurma.\n\n" +
                     (title.Length > 0 ? $"Pencere başlığı: {title}\n" : "") + "Ekrandaki yazı:\n" + text;
        var answer = await llm.ChatAsync(system, r.Text, maxTokens: kind == ScreenJob.Translate ? 360 : 220, temperature: 0.2f, ct: ct,
            onText: t => r.Progress?.Report(t), maxSentences: kind == ScreenJob.Translate ? 0 : 4);
        return answer.Length == 0 ? ActionResult.Fail("Ekrandakini anlayamadım.") : ActionResult.Done(answer);
    }
}
