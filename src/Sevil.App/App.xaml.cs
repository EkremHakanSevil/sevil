using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Sevil.App;

public partial class App : Application
{
    Mutex? _single;
    SevilHost? _host;
    MainWindow? _window;
    HotkeyManager? _hotkey;
    TrayIcon? _tray;
    readonly Sounds _sounds = new();

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _single = new Mutex(true, "Sevil.SingleInstance", out var first);
        if (!first) { Shutdown(); return; }

        _host = new SevilHost();
        Theme.Apply(_host.Settings.Theme);
        ApplySounds(_host.Settings);
        _window = new MainWindow(_host, _sounds);
        MainWindow = null;   // baloncuk "ana pencere" sayılmasın: WPF UI ana pencerenin arka planını temayla boyuyor
        Theme.Apply(_host.Settings.Theme);
        var hwnd = new WindowInteropHelper(_window).EnsureHandle();
        _hotkey = new HotkeyManager(hwnd);
        _hotkey.Pressed += () => _window.Toggle();
        _tray = new TrayIcon(_host.Settings.Hotkey, () => _window.ShowBox(), OpenSettings, OpenLearning, ExitApp);
        if (!_hotkey.Register(_host.Settings.Hotkey))
            _tray.Warn("Kısayol kullanılamadı", $"{_host.Settings.Hotkey} başka bir program tarafından kullanılıyor. Ayarlardan değiştir.");

        // Geliştirici kipleri sessiz ve görünmez çalışır: ses yok, balon ekranın dışında, odak çalınmaz.
        if (e.Args.Any(a => a is "--say" or "--route" or "--demo-states" or "--demo-anim" or "--bt-list"))
        {
            _sounds.Volume = 0;
            _window.OffScreen = true;
        }

        var demoIndex = Array.IndexOf(e.Args, "--demo-states");
        if (demoIndex >= 0) { await RunDemo(e.Args.ElementAtOrDefault(demoIndex + 1) ?? "docs/ekran"); return; }

        var animIndex = Array.IndexOf(e.Args, "--demo-anim");
        if (animIndex >= 0) { await RunAnim(e.Args[animIndex + 1], e.Args.ElementAtOrDefault(animIndex + 2) ?? "dark"); return; }

        var btIndex = Array.IndexOf(e.Args, "--bt-list");   // geliştirici: Bluetooth ses aygıtlarını listeler (bağlamaz)
        if (btIndex >= 0)
        {
            var list = await Task.Run(Sevil.Actions.Platform.BluetoothAudio.List);
            File.WriteAllLines(e.Args[btIndex + 1], list.Select(d => $"{d.Name} | bagli={d.Connected} | {d.EndpointName}").DefaultIfEmpty("(yok)"));
            ExitApp();
            return;
        }
        var routeIndex = Array.IndexOf(e.Args, "--route");
        if (routeIndex >= 0) { await RunRoute(e.Args[routeIndex + 1], e.Args[routeIndex + 2]); return; }
        var sayIndex = Array.IndexOf(e.Args, "--say");
        if (sayIndex >= 0) { await RunSay(e.Args[sayIndex + 1], e.Args.ElementAtOrDefault(sayIndex + 2) ?? "say.png"); return; }

        if (_host.Settings.StartWithWindows) Autostart.Apply(true);   // program klasörü değiştiyse başlangıç kaydını güncelle
        // Hatırlatıcılar yalnızca normal çalışmada (geliştirici kiplerinde çalıp listeden düşmesinler).
        _host.Reminders.Due += (r, missed) => Dispatcher.Invoke(() =>
        {
            var text = missed ? $"Kaçırılan hatırlatma ({r.When:HH:mm}): {r.What}" : $"Hatırlatma: {r.What}";
            _tray!.Info("S.E.V.I.L", text);   // balon meşgulken de kaybolmasın
            _window!.Notify(text);
        });
        _host.Reminders.Start();
        await _host.InitializeAsync();
        _window.RefreshReady();
        if (_host.StartupError is null) _window.Toast($"S.E.V.I.L hazır. {_host.Settings.Hotkey} ile aç.");
        if (_host.StartupError is not null) _tray.Warn("S.E.V.I.L", _host.StartupError);
    }

    void OpenSettings()
    {
        if (_host is null || _hotkey is null || _tray is null) return;
        var w = new SettingsWindow(_host.Settings);
        if (w.ShowDialog() != true) return;
        _host.SaveSettings(w.Result);
        Theme.Apply(w.Result.Theme);
        ApplySounds(w.Result);
        if (!_hotkey.Register(w.Result.Hotkey))
            _tray.Warn("Kısayol kullanılamadı", $"{w.Result.Hotkey} atanamadı; başka bir tuş dene.");
        _tray.SetHotkey(w.Result.Hotkey);
        Autostart.Apply(w.Result.StartWithWindows);
    }

    void ApplySounds(Sevil.Core.SevilSettings s) => _sounds.Volume = s.SoundsEnabled ? s.SoundVolume : 0;

    void OpenLearning()
    {
        if (_host is null) return;
        if (!File.Exists(_host.Store.UnknownPath)) _host.Store.AddUnknown("(liste oluşturuldu)");
        Process.Start(new ProcessStartInfo(_host.Store.UnknownPath) { UseShellExecute = true });
    }

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        if (_window is not null) _window.AllowClose = true;   // Windows kapanırken pencere engel olmasın
        base.OnSessionEnding(e);
    }

    void ExitApp()
    {
        if (_window is not null) _window.AllowClose = true;
        _hotkey?.Dispose();
        _tray?.Dispose();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        _single?.Dispose();
        base.OnExit(e);
    }

    /// <summary>--demo-states klasör: baloncuğun hallerini açık ve koyu temada PNG olarak kaydeder ve kapanır (README görselleri).</summary>
    async Task RunDemo(string dir)
    {
        Directory.CreateDirectory(dir);
        var w = _window!;
        w.DemoMode = true;
        foreach (var theme in new[] { "light", "dark" })
        {
            Theme.Apply(theme);
            var steps = new (string File, Action Show)[]
            {
                ("1_yaz", () => w.DemoInput("spotifydan gods plan başlat")),
                ("2_dusun", () => w.DemoThinking()),
                ("3_spotify", () => w.DemoResult("Drake - God's Plan çalınıyor.", BubbleKind.Done, "music.play")),
                ("4_hava", () => w.DemoResult("Bugün Gölbaşı, Ankara: şu an 13°, parçalı bulutlu. En yüksek 15°, en düşük 6°. 18:00'den sonra yağmur bekleniyor (%70).", BubbleKind.Done, "weather")),
                ("5_onay", () => w.DemoResult("Discord bilgisayardan kaldırılsın mı? Bu geri alınamaz.", BubbleKind.Ask, buttons: ["Evet", "Hayır"])),
                ("6_secenek", () => w.DemoResult("Emin olamadım. \"şu oyunu ateşle\" ile ne demek istedin?", BubbleKind.Ask, buttons: ["Program aç", "Site aç", "Spotify'da çal", "Hiçbiri"])),
            };
            foreach (var (file, show) in steps)
            {
                show();
                await Task.Delay(700);
                Save(w, Path.Combine(dir, $"{file}_{(theme == "light" ? "acik" : "koyu")}.png"));
            }
            w.HideBox();
            await Task.Delay(300);
            var settings = new SettingsWindow(_host!.Settings);
            settings.Show();
            await Task.Delay(900);
            SaveWindow(settings, Path.Combine(dir, $"7_ayarlar_{(theme == "light" ? "acik" : "koyu")}.png"));
            settings.Close();
        }
        ExitApp();
    }

    /// <summary>--demo-anim klasör tema: aç → yaz → düşün → sonuç → kapan akışını ~30 kare/sn PNG kareleri olarak kaydeder (GIF için).</summary>
    async Task RunAnim(string dir, string theme)
    {
        Directory.CreateDirectory(dir);
        Theme.Apply(theme);
        var w = _window!;
        w.DemoMode = true;
        var frame = 0;
        async Task Record(int ms)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < ms)
            {
                Save(w, Path.Combine(dir, $"f{frame++:0000}.png"), fixedHeight: 150);
                await Task.Delay(30);
            }
        }
        w.DemoInput("");
        await Record(450);
        foreach (var ch in "spotifydan gods plan başlat") { w.DemoType(ch); await Record(45); }
        await Record(300);
        w.DemoThinking();
        await Record(1500);
        w.DemoResult("Drake - God's Plan çalınıyor.", BubbleKind.Done, "music.play");
        await Record(1300);
        w.HideBox();
        await Record(400);
        ExitApp();
    }

    /// <summary>--say "metin" dosya.png: cümleyi gerçekten işler, sonucu (ve varsa soruyu) PNG kaydeder, kapanır. Sorular hep "vazgeç".</summary>
    /// <summary>Geliştirici kipi: her satırdaki cümleyi dil modeline yorumlatır, sonucu ve süreyi dosyaya yazar.</summary>
    async Task RunRoute(string inputFile, string outFile)
    {
        await _host!.Llm.EnsureLoadedAsync();
        var lines = new List<string> { $"dil modeli: {(_host.Llm.OnGpu ? "ekran karti" : "islemci")} {_host.Llm.LastError}" };
        foreach (var text in File.ReadAllLines(inputFile).Where(l => l.Trim().Length > 0))
        {
            var sw = Stopwatch.StartNew();
            var r = await _host.LlmRouter.RouteAsync(text);
            lines.Add($"{sw.ElapsedMilliseconds,5} ms  {text,-50} -> {r?.Intent} \"{r?.Arg}\"");
        }
        File.WriteAllLines(outFile, lines);
        ExitApp();
    }

    async Task RunSay(string text, string file)
    {
        var w = _window!;
        w.ShowBox();
        // "--image <dosya.png>": ekran okuma, ekran yerine bu resme bakar (deneme sırasında ekranda pencere açılmasın)
        var imageArg = Environment.GetCommandLineArgs().SkipWhile(a => a != "--image").Skip(1).FirstOrDefault();
        if (imageArg is not null) Sevil.Actions.Os.ScreenExplainAction.TestImage = imageArg;
        var sw = Stopwatch.StartNew();
        await _host!.InitializeAsync();
        var init = sw.Elapsed.TotalSeconds;
        w.AutoDecline = _ => Save(w, Path.ChangeExtension(file, null) + "_soru.png");
        double? firstText = null;
        w.PartialShown = n =>
        {
            firstText ??= sw.Elapsed.TotalMilliseconds;
            if (n == 40) Save(w, Path.ChangeExtension(file, null) + "_ara.png");   // cevap yazılırken
        };
        // "a || b": konuşma sırayla gönderilir (devam sorularını denemek için); her adımın anlaşılan hali ve cevabı yazılır.
        var steps = text.Split(" || ");
        var log = new List<string>();
        foreach (var step in steps[..^1])
        {
            await w.SubmitAsync(step);
            log.Add($"> {step}  [anlaşılan: {w.LastUnderstood}]{Environment.NewLine}{w.ResponseText}");
            await Task.Delay(500);
        }
        sw.Restart();
        await w.SubmitAsync(steps[^1]);
        if (steps.Length > 1) log.Add($"> {steps[^1]}  [anlaşılan: {w.LastUnderstood}]");
        var took = sw.Elapsed.TotalMilliseconds;
        File.WriteAllText(Path.ChangeExtension(file, ".txt"), $"hazirlik {init:0.0} sn, istek {took:0} ms{(firstText is { } ft ? $", ilk yazi {ft:0} ms" : "")}, dil modeli: {(_host.Llm.OnGpu ? "ekran karti" : "islemci")}{Environment.NewLine}{string.Concat(log.Select(l => l + Environment.NewLine))}{w.ResponseText}" +
            (Sevil.Actions.Web.AnswerAction.LastSources is { Length: > 0 } src ? $"{Environment.NewLine}--- kaynaklar ---{Environment.NewLine}{src}" : "") +
            (Sevil.Actions.Os.ScreenExplainAction.LastText is { Length: > 0 } seen ? $"{Environment.NewLine}--- ekranda okunan ---{Environment.NewLine}{seen}" : ""));
        await Task.Delay(300);
        Save(w, file);
        ExitApp();
    }

    static void SaveWindow(Window w, string file)
    {
        var root = (FrameworkElement)w.Content;
        var dpi = VisualTreeHelper.GetDpi(w);
        var bmp = new RenderTargetBitmap((int)(root.ActualWidth * dpi.DpiScaleX), (int)(root.ActualHeight * dpi.DpiScaleY), dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Theme.IsDark ? new SolidColorBrush(Color.FromRgb(0x20, 0x20, 0x20)) : Brushes.WhiteSmoke, null, new Rect(0, 0, root.ActualWidth, root.ActualHeight));
            dc.DrawRectangle(new VisualBrush(root), null, new Rect(0, 0, root.ActualWidth, root.ActualHeight));
        }
        bmp.Render(visual);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var f = File.Create(file);
        enc.Save(f);
    }

    /// <summary>Baloncuğu kırpıp, temaya uygun düz bir masaüstü rengi üstünde PNG kaydeder.</summary>
    static void Save(MainWindow w, string file, double? fixedHeight = null)
    {
        var root = (FrameworkElement)w.Content;
        var dpi = VisualTreeHelper.GetDpi(w);
        var full = new RenderTargetBitmap((int)(root.ActualWidth * dpi.DpiScaleX), (int)(root.ActualHeight * dpi.DpiScaleY), dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        full.Render(w);
        var r = w.CardBounds();
        if (fixedHeight is { } fh) r.Height = fh;
        var crop = new Int32Rect((int)(r.X * dpi.DpiScaleX), (int)(r.Y * dpi.DpiScaleY),
            (int)Math.Min(r.Width * dpi.DpiScaleX, full.PixelWidth - r.X * dpi.DpiScaleX), (int)Math.Min(r.Height * dpi.DpiScaleY, full.PixelHeight - r.Y * dpi.DpiScaleY));
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            var size = new Rect(0, 0, crop.Width / dpi.DpiScaleX, crop.Height / dpi.DpiScaleY);
            dc.DrawRectangle(new SolidColorBrush(Theme.IsDark ? Color.FromRgb(0x1B, 0x1D, 0x22) : Color.FromRgb(0xE9, 0xEC, 0xF1)), null, size);
            dc.DrawImage(new CroppedBitmap(full, crop), size);
        }
        var bmp = new RenderTargetBitmap(crop.Width, crop.Height, dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        bmp.Render(visual);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var f = File.Create(file);
        enc.Save(f);
    }
}
