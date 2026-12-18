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
        _sounds.Volume = _host.Settings.SoundVolume;
        _window = new MainWindow(_host, _sounds);
        var hwnd = new WindowInteropHelper(_window).EnsureHandle();
        _hotkey = new HotkeyManager(hwnd);
        _hotkey.Pressed += () => _window.Toggle();
        _tray = new TrayIcon(_host.Settings.Hotkey, () => _window.ShowBox(), OpenSettings, OpenLearning, ExitApp);
        if (!_hotkey.Register(_host.Settings.Hotkey))
            _tray.Warn("Kısayol kullanılamadı", $"{_host.Settings.Hotkey} başka bir program tarafından kullanılıyor. Ayarlardan değiştir.");
        _host.Timers.Elapsed += label => Dispatcher.Invoke(() => _window.Notify($"⏰ {label} doldu!"));

        var demoIndex = Array.IndexOf(e.Args, "--demo-states");
        if (demoIndex >= 0) { await RunDemo(e.Args.ElementAtOrDefault(demoIndex + 1) ?? "docs/ekran"); return; }

        var sayIndex = Array.IndexOf(e.Args, "--say");
        if (sayIndex >= 0) { await RunSay(e.Args[sayIndex + 1], e.Args.ElementAtOrDefault(sayIndex + 2) ?? "say.png"); return; }

        _window.ShowBox();
        await _host.InitializeAsync();
        _window.RefreshReady();
        if (_host.StartupError is not null) _tray.Warn("S.E.V.I.L", _host.StartupError);
    }

    void OpenSettings()
    {
        if (_host is null || _hotkey is null || _tray is null) return;
        var w = new SettingsWindow(_host.Settings);
        if (w.ShowDialog() != true) return;
        _host.SaveSettings(w.Result);
        _sounds.Volume = w.Result.SoundVolume;
        if (!_hotkey.Register(w.Result.Hotkey))
            _tray.Warn("Kısayol kullanılamadı", $"{w.Result.Hotkey} atanamadı; başka bir tuş dene.");
        _tray.SetHotkey(w.Result.Hotkey);
        Autostart.Apply(w.Result.StartWithWindows);
    }

    void OpenLearning()
    {
        if (_host is null) return;
        if (!File.Exists(_host.Store.UnknownPath)) _host.Store.AddUnknown("(liste oluşturuldu)");
        Process.Start(new ProcessStartInfo(_host.Store.UnknownPath) { UseShellExecute = true });
    }

    void ExitApp()
    {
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

    /// <summary>--demo-states klasör: kutunun hallerini PNG olarak kaydeder ve kapanır (README görselleri).</summary>
    async Task RunDemo(string dir)
    {
        Directory.CreateDirectory(dir);
        var w = _window!;
        var shots = new (string File, string Input, string Response, HudState State, string[]? Buttons)[]
        {
            ("01_bos.png", "", "Dinliyorum. Ne yapayım?", HudState.Idle, null),
            ("02_basari.png", "spotfydan tarkan çal", "Spotify'da aranıyor: tarkan", HudState.Success, null),
            ("03_onay.png", "discordu kaldır", "Discord bilgisayardan kaldırılsın mı? Bu geri alınamaz.", HudState.Asking, ["Evet", "Hayır"]),
            ("04_secenek.png", "şu oyunu ateşle", "Emin olamadım: \"şu oyunu ateşle\" ile ne demek istedin?", HudState.Asking, ["Program aç", "Site aç", "Spotify'da çal", "Hiçbiri"]),
            ("05_cift.png", "vatsapı ac sonra sesi 30 yap", "WhatsApp açılıyor.  ·  Ses %30.", HudState.Success, null),
            ("06_bilinmiyor.png", "bana pizza söyle", "\"bana pizza söyle\" isteğini henüz bilmiyorum. Öğrenme listesine yazdım.", HudState.Error, null),
        };
        foreach (var s in shots)
        {
            w.ShowDemo(s.Input, s.Response, s.State, s.Buttons);
            await Task.Delay(900);
            Save(w, Path.Combine(dir, s.File));
        }
        ExitApp();
    }

    /// <summary>--say "metin" dosya.png: cümleyi gerçekten işler, sonucu (ve varsa soruyu) PNG kaydeder, kapanır. Sorular hep "vazgeç".</summary>
    async Task RunSay(string text, string file)
    {
        var w = _window!;
        w.ShowBox();
        var sw = Stopwatch.StartNew();
        await _host!.InitializeAsync();
        var init = sw.Elapsed.TotalSeconds;
        w.AutoDecline = _ => Save(w, Path.ChangeExtension(file, null) + "_soru.png");
        sw.Restart();
        await w.SubmitAsync(text);
        var took = sw.Elapsed.TotalMilliseconds;
        File.WriteAllText(Path.ChangeExtension(file, ".txt"), $"hazirlik {init:0.0} sn, istek {took:0} ms{Environment.NewLine}{w.ResponseText}");
        await Task.Delay(300);
        Save(w, file);
        ExitApp();
    }

    static void Save(Window w, string file)
    {
        var root = (FrameworkElement)w.Content;
        var dpi = VisualTreeHelper.GetDpi(w);
        var bmp = new RenderTargetBitmap((int)(root.ActualWidth * dpi.DpiScaleX * 1.0 + 32 * dpi.DpiScaleX), (int)(root.ActualHeight * dpi.DpiScaleY + 32 * dpi.DpiScaleY),
            dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        bmp.Render(w);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var f = File.Create(file);
        enc.Save(f);
    }
}
