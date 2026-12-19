using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Sevil.Actions;
using Sevil.Core;
using Wpf.Ui.Controls;
using Button = System.Windows.Controls.Button;

namespace Sevil.App;

public enum BubbleKind { Done, Error, Ask, Info }

/// <summary>
/// Sağ üstteki baloncuk. Haller: yazma (hap) → düşünme (logolu top + üç nokta) → sonuç/soru (kart). Geçişler animasyonlu.
/// </summary>
public partial class MainWindow : Window
{
    const double FullWidth = 360, WideWidth = 430, PillHeight = 52, Ball = 52;
    string? _link;   // sonuç kartına tıklayınca açılacak adres (haber, Vikipedi)
    static readonly Duration Fast = TimeSpan.FromMilliseconds(160), Morph = TimeSpan.FromMilliseconds(280);
    static readonly IEasingFunction EaseOut = new CubicEase { EasingMode = EasingMode.EaseOut };
    static readonly IEasingFunction EaseInOut = new CubicEase { EasingMode = EasingMode.EaseInOut };

    enum Mode { Hidden, Input, Thinking, Result }

    readonly SevilHost _host;
    readonly Sounds _sounds;
    TaskCompletionSource<string?>? _pendingChoice;   // seçenek ya da onay bekleniyor
    CancellationTokenSource? _autoHide;
    int _hideMs;
    Mode _mode = Mode.Hidden;
    bool _busy;
    string? _intent;   // son yapılan işin türü (ikon için)

    public MainWindow(SevilHost host, Sounds sounds)
    {
        _host = host;
        _sounds = sounds;
        InitializeComponent();
        // WPF UI tema değişince "ana pencere"nin arka planını boyar; baloncuk penceresi her zaman şeffaf kalmalı.
        Theme.Changed += () => Background = null;
        Background = null;
        Input.TextChanged += (_, _) => Placeholder.Visibility = Input.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Deactivated += (_, _) => { if (_mode == Mode.Input && !_busy && !DemoMode) HideBox(); };
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { _pendingChoice?.TrySetResult(null); if (!_busy) HideBox(); } };
        Card.MouseEnter += (_, _) => _autoHide?.Cancel();   // okurken kapanmasın
        Card.MouseLeave += (_, _) => { if (_mode == Mode.Result && _pendingChoice is null && _hideMs > 0) ScheduleHide(2000); };
        Card.MouseLeftButtonUp += (_, _) =>
        {
            if (_mode != Mode.Result || _pendingChoice is not null) return;
            if (_link is { } link) { try { Sevil.Actions.Platform.Shell.Open(link); } catch { } }
            HideBox();
        };
    }

    /// <summary>Uygulamadan çıkılırken true: ancak o zaman pencere gerçekten kapanır.</summary>
    public bool AllowClose { get; set; }

    /// <summary>Baloncuk program boyunca yaşar. Alt+F4 ya da Windows'un kapatma isteği onu sadece gizler;
    /// kapanmış bir pencere tekrar gösterilemediği için (InvalidOperationException) kısayol ve tepsi bozulurdu.</summary>
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (!AllowClose)
        {
            e.Cancel = true;
            _pendingChoice?.TrySetResult(null);
            _busy = false;
            HideBox();
        }
        base.OnClosing(e);
    }

    public bool IsWaiting => _pendingChoice is not null;
    /// <summary>Son isteğin anlaşılan hali (devam sorusuysa yeniden yazılmış cümle); geliştirici kipi için.</summary>
    public string? LastUnderstood { get; private set; }

    nint _targetWindow;

    /// <summary>Geliştirici kipleri: balon ekranın dışında açılır, odak çalmaz (kullanıcının ekranında bir şey belirmez).</summary>
    public bool OffScreen { get; set; }

    /// <summary>Öndeki pencere, S.E.V.I.L'in kendisi değilse (geliştirici kipinde ShowBox çağrılmadan da çalışsın).</summary>
    nint OtherForeground()
    {
        var front = Sevil.Actions.Platform.Windows.Foreground();
        return front == new System.Windows.Interop.WindowInteropHelper(this).Handle ? 0 : front;
    }

    public string ResponseText => ResultDetail.Visibility == Visibility.Visible ? $"{ResultTitle.Text} {ResultDetail.Text}" : ResultTitle.Text;
    /// <summary>Test kipi: sorular otomatik "vazgeç" ile cevaplanır; soru anında bu eylem çağrılır (ekran görüntüsü için).</summary>
    public Action<string>? AutoDecline { get; set; }
    /// <summary>Ekran görüntüsü kipi: odak kaybolunca kutu kapanmaz.</summary>
    public bool DemoMode { get; set; }

    public void Toggle()
    {
        if (_mode == Mode.Input && IsActive) HideBox();
        else if (!_busy && _pendingChoice is null) ShowBox();
    }

    // ---------- Haller ----------

    /// <summary>Yazma hali: sağ üstte küçük bir top belirir ve hap şekline açılır.</summary>
    public void ShowBox()
    {
        _autoHide?.Cancel();
        _host.Llm.Warm();   // sen yazarken dil modeli belleğe yüklenir
        var front = Sevil.Actions.Platform.Windows.Foreground();
        if (front != 0 && front != new System.Windows.Interop.WindowInteropHelper(this).Handle) _targetWindow = front;   // "ekrandakini açıkla" bu pencereye bakar
        if (_mode != Mode.Input)
        {
            Input.Text = "";
            Input.IsReadOnly = false;
            Placeholder.Text = _host.Assistant is null ? "Hazırlanıyor…" : "Ne yapayım?";
            var appearing = _mode == Mode.Hidden;
            Layers(input: true);
            EnsureShown();
            Card.CornerRadius = new CornerRadius(PillHeight / 2);
            if (appearing)
            {
                Card.BeginAnimation(WidthProperty, null);
                Card.BeginAnimation(HeightProperty, null);
                Card.Width = Ball;
                Card.Height = PillHeight;
                Enter();
                _sounds.Play("open");
            }
            else Animate(Card, HeightProperty, PillHeight, Morph);
            Animate(Card, WidthProperty, FullWidth, Morph, EaseOut);
            _mode = Mode.Input;
        }
        if (!OffScreen) Activate();   // geliştirici kipinde odak çalınmaz
        Input.Focus();
        if (_host.StartupError is { } err) ShowResult(err, BubbleKind.Error);
    }

    /// <summary>Çıkış: hafifçe yukarı kayıp kaybolur.</summary>
    public void HideBox()
    {
        _autoHide?.Cancel();
        if (_busy || _mode == Mode.Hidden) return;
        _pendingChoice = null;
        _mode = Mode.Hidden;
        StopDots();
        var fade = new DoubleAnimation(0, Fast) { EasingFunction = EaseInOut };
        fade.Completed += (_, _) => { if (_mode == Mode.Hidden) Hide(); };
        Card.BeginAnimation(OpacityProperty, fade);
        CardShift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-10, Fast) { EasingFunction = EaseInOut });
        CardScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.94, Fast));
        CardScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.94, Fast));
    }

    /// <summary>Düşünme hali: hap küçülüp logolu bir topa dönüşür, sağ altında üç nokta oynar.</summary>
    void ShowThinking()
    {
        _autoHide?.Cancel();
        var appearing = _mode == Mode.Hidden;   // kutu kapanmışken de (ör. test kipi) top olarak belirir
        _mode = Mode.Thinking;
        if (appearing)
        {
            Card.BeginAnimation(WidthProperty, null);
            Card.BeginAnimation(HeightProperty, null);
            Card.Width = Ball;
            Card.Height = Ball;
            EnsureShown();
            Enter();
        }
        Fade(InputLayer, false);
        Fade(ResultLayer, false);
        Fade(BallLayer, true, delayMs: 120);
        BallLogo.Spin(true);
        Card.CornerRadius = new CornerRadius(Ball / 2);
        Animate(Card, WidthProperty, Ball, Morph, EaseInOut);
        Animate(Card, HeightProperty, Ball, Morph, EaseInOut);
        StartDots();
    }

    /// <summary>Sonuç hali: top sağ üstte kart olarak açılır. Soru yoksa bir süre sonra kendiliğinden kapanır.</summary>
    void ShowResult(string message, BubbleKind kind, SymbolRegular? icon = null, IReadOnlyList<(string Id, string Label)>? buttons = null, int focusIndex = 0, string? link = null)
    {
        _autoHide?.Cancel();
        _link = link;
        var width = message.Length > 120 ? WideWidth : FullWidth;   // uzun cevaplar (haber, bilgi) geniş kartta
        var appearing = _mode == Mode.Hidden;
        _mode = Mode.Result;
        StopDots();
        BallLogo.Spin(false);
        if (appearing) { Card.BeginAnimation(WidthProperty, null); Card.BeginAnimation(HeightProperty, null); Card.Width = Ball; Card.Height = Ball; }
        EnsureShown();
        if (appearing) Enter();
        var (title, detail) = Split(message);
        ResultTitle.Text = title;
        ResultDetail.Text = detail;
        ResultDetail.Visibility = detail.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        ResultIcon.Symbol = icon ?? kind switch
        {
            BubbleKind.Error => SymbolRegular.ErrorCircle24,
            BubbleKind.Ask => SymbolRegular.QuestionCircle24,
            BubbleKind.Info => SymbolRegular.Alert24,
            _ => SymbolRegular.CheckmarkCircle24,
        };
        ResultIcon.SetResourceReference(ForegroundProperty, kind switch { BubbleKind.Error => "Danger", BubbleKind.Ask => "Warn", _ => "Accent" });

        Buttons.Children.Clear();
        Buttons.Visibility = buttons is null ? Visibility.Collapsed : Visibility.Visible;
        var made = new List<Button>();
        foreach (var (id, label) in buttons ?? [])
        {
            var b = new Button { Content = label, Style = (Style)FindResource("BubbleButton") };
            b.Click += (_, _) => _pendingChoice?.TrySetResult(id);
            Buttons.Children.Add(b);
            made.Add(b);
        }

        ResultLayer.Visibility = Visibility.Visible;
        ResultLayer.Measure(new Size(width - 2, double.PositiveInfinity));
        var height = Math.Max(PillHeight, ResultLayer.DesiredSize.Height + 2);
        Card.CornerRadius = new CornerRadius(height > PillHeight + 4 ? 18 : PillHeight / 2);
        Fade(InputLayer, false);
        Fade(BallLayer, false);
        Fade(ResultLayer, true, delayMs: 90);
        Animate(Card, WidthProperty, width, Morph, EaseOut);
        Animate(Card, HeightProperty, height, Morph, EaseOut);

        if (made.Count > 0)
        {
            if (!OffScreen) Activate();
            made[Math.Min(focusIndex, made.Count - 1)].Focus();   // onayda odak "Hayır"da: Enter'a basmak bir şey kaldırmaz
            _hideMs = 0;
        }
        else
        {
            _hideMs = Math.Clamp(2800 + 50 * message.Length, 3500, 22000) + (kind == BubbleKind.Error ? 1500 : 0);   // okuma süresi
            ScheduleHide(_hideMs);
        }
    }

    /// <summary>
    /// Dil modeli cevabı üretirken metnin o ana kadarki hali: top karta açılır, metin geldikçe büyür.
    /// İş bitince ShowResult son hali (kaynak satırıyla) gösterir; o ana dek kendiliğinden kapanmaz.
    /// </summary>
    /// <summary>Geliştirici kipi: her ara metin gösterildiğinde kaçıncı olduğu (ilk kelimenin süresini ölçmek, ara görüntü almak için).</summary>
    public Action<int>? PartialShown { get; set; }
    int _partials;

    void ShowPartial(string text)
    {
        if (!_busy || _pendingChoice is not null || text.Length == 0) return;
        PartialShown?.Invoke(++_partials);
        ShowLive(text, SymbolRegular.Sparkle24);
    }

    /// <summary>İş sürerken karttaki canlı metin (aşama ya da yazılmakta olan cevap). Kendiliğinden kapanmaz.</summary>
    void ShowLive(string text, SymbolRegular icon)
    {
        if (!_busy || _pendingChoice is not null || text.Length == 0) return;
        if (_mode != Mode.Result)
        {
            ShowResult(text, BubbleKind.Done, icon);
            _autoHide?.Cancel();
            return;
        }
        ResultIcon.Symbol = icon;
        var width = text.Length > 120 ? WideWidth : FullWidth;
        var (title, detail) = Split(text);
        ResultTitle.Text = title;
        ResultDetail.Text = detail;
        ResultDetail.Visibility = detail.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        ResultLayer.Measure(new Size(width - 2, double.PositiveInfinity));
        var height = Math.Max(PillHeight, ResultLayer.DesiredSize.Height + 2);
        Card.CornerRadius = new CornerRadius(height > PillHeight + 4 ? 18 : PillHeight / 2);
        if (Math.Abs(Card.ActualWidth - width) > 1) Animate(Card, WidthProperty, width, Fast, EaseOut);
        if (Math.Abs(Card.ActualHeight - height) > 1) Animate(Card, HeightProperty, height, Fast, EaseOut);
    }

    /// <summary>Saat dolunca, S.E.V.I.L kapalıyken de kart olarak çıkar (odağı çalmaz).</summary>
    public void Notify(string message)
    {
        if (_busy || _pendingChoice is not null) return;
        ShowResult(message, BubbleKind.Info, SymbolRegular.Timer24);
        _sounds.Play("confirm");
    }

    /// <summary>Kısa bilgi kartı (açılışta "Hazırım" gibi).</summary>
    public void Toast(string message)
    {
        if (_mode != Mode.Hidden) return;
        ShowResult(message, BubbleKind.Done);
    }

    public void RefreshReady()
    {
        if (_mode == Mode.Input && !_busy) Placeholder.Text = "Ne yapayım?";
        if (_host.StartupError is { } err && _mode != Mode.Hidden) ShowResult(err, BubbleKind.Error);
    }

    // ---------- İstek ----------

    async void Input_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || _busy) return;
        await SubmitAsync(Input.Text.Trim());
    }

    public async Task SubmitAsync(string text)
    {
        if (text.Length == 0 || _busy) return;
        var assistant = _host.Assistant;
        if (assistant is null) { ShowResult("Hâlâ hazırlanıyorum, birkaç saniye sonra tekrar dene.", BubbleKind.Info); return; }

        _busy = true;
        _intent = null;
        _partials = 0;
        Input.IsReadOnly = true;
        ShowThinking();
        _sounds.Play("think");
        var results = new List<ActionResult>();
        try
        {
            // Öncekine bağlı kısa mesaj ("peki ya cuma?"): dil modeli tek başına anlaşılır bir isteğe çevirir.
            var history = _host.Conversation.Recent(DateTime.Now);
            var decisions = await Task.Run(() => assistant.Decide(text));
            var confidence = decisions is [Execute { } only] ? only.Confidence : 0f;
            if (history.Count > 0 && _host.FollowUps.IsAvailable && confidence < 0.9f &&
                (Sevil.Actions.Llm.FollowUpRewriter.LooksLikeFollowUp(text) || Sevil.Actions.Llm.FollowUpRewriter.ShortAndUnclear(text, confidence)))
            {
                var rewritten = await _host.FollowUps.RewriteAsync(history, text);
                if (rewritten != text) { text = rewritten; decisions = await Task.Run(() => assistant.Decide(text)); }
            }
            LastUnderstood = text;
            foreach (var d in decisions)
            {
                var r = await Handle(assistant, d);
                if (r is null) break;   // kullanıcı vazgeçti: sonraki parçalar yapılmaz
                results.Add(r);   // bir parça başarısız olsa da diğerleri denenir
            }
        }
        catch (Exception ex)
        {
            results.Add(ActionResult.Fail("Bir sorun çıktı: " + ex.Message));
        }
        finally
        {
            _busy = false;
        }

        if (results.Count == 0) { ShowResult("Tamam, yapmıyorum.", BubbleKind.Info); return; }
        var ok = results.All(r => r.Ok);
        var message = string.Join("\n", results.Select(r => r.Message));
        _host.Conversation.Add(new Sevil.Actions.Llm.Turn(text, _intent, message, DateTime.Now));
        ShowResult(message, ok ? BubbleKind.Done : BubbleKind.Error, ok ? IconFor(_intent, message) : null,
            link: results.Count == 1 ? results[0].Link : null);
        _sounds.Play(ok ? "success" : "error");
    }

    /// <summary>Bir kararı işler. null: kullanıcı vazgeçti.</summary>
    async Task<ActionResult?> Handle(Assistant assistant, Decision d)
    {
        switch (d)
        {
            case Execute e:
                return await Run(e);
            case Choose c:
                if (await ViaLlm(c.Text) is { } resolved) return resolved;   // dil modeli çözebildiyse soru sormadan yap
                var options = c.Options.Select(o => (o.Intent, IntentLabels.For(o.Intent))).Append(("", "Hiçbiri")).ToList();
                var picked = await Ask($"Emin olamadım. \"{c.Text}\" ile ne demek istedin?", options);
                if (picked is null) return null;
                if (picked.Length == 0)
                {
                    assistant.MarkUnknown(c.Text);
                    return ActionResult.Fail("Öğrenme listesine yazdım. Bunu sonra öğreteceğiz.");
                }
                ShowThinking();
                return await Run(assistant.Teach(c.Text, picked));   // cümle öğrenilir, model arka planda yeniden eğitilir
            case Unknown u:
                if (await ViaLlm(u.Text) is { } answered) return answered;
                return ActionResult.Fail($"Bunu henüz bilmiyorum. \"{u.Text}\" isteğini öğrenme listesine yazdım.");
            default:
                return ActionResult.Fail("Anlamadım.");
        }
    }

    /// <summary>Sınıflandırıcının çözemediği cümle: dil modeli komuta çevirir ya da soruyu cevaplar. Model yoksa null.</summary>
    async Task<ActionResult?> ViaLlm(string text)
    {
        if (!_host.LlmRouter.IsAvailable) return null;
        Sevil.Actions.Llm.LlmRoute? route;
        try { route = await _host.LlmRouter.RouteAsync(text); }
        catch { return null; }
        if (route is null) return null;
        // Şarkı tarifinin tamamı şarkı çözücüye gider ("bir feati vardı onu" bilgisi kaybolmasın; çözücü sanatçıları kendisi çıkarıp katalogda arar).
        var arg = route.Intent == "music.play" && route.Arg.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length > 1 ? text : route.Arg;
        return await Run(new Execute(text, route.Intent, arg, 1f));   // tehlikeli işler Run içinde yine onay ister
    }

    async Task<ActionResult?> Run(Execute e)
    {
        var request = new ActionRequest(e.Text, e.Intent, e.Remainder)
        {
            Progress = new Progress<string>(ShowPartial),
            Status = new Progress<string>(s => { if (_partials == 0) ShowLive(s, SymbolRegular.Globe24); }),   // cevap yazılmaya başlayınca aşama yazısı biter
            TargetWindow = _targetWindow != 0 ? _targetWindow : OtherForeground(),
        };
        var confirmed = false;
        if (_host.Router.NeedsConfirmation(request))
        {
            var pre = await _host.Router.PrecheckAsync(request);
            if (pre is not null) return pre;
            var question = await Task.Run(() => _host.Router.ConfirmQuestion(request));
            var answer = await Ask(question, [("yes", "Evet"), ("no", "Hayır")], focusIndex: 1);
            if (answer != "yes") return null;
            confirmed = true;
            ShowThinking();
        }
        _intent ??= e.Intent;
        return await _host.Router.RunAsync(request, confirmed);
    }

    async Task<string?> Ask(string question, IReadOnlyList<(string Id, string Label)> options, int focusIndex = 0)
    {
        _pendingChoice = new TaskCompletionSource<string?>();
        ShowResult(question, BubbleKind.Ask, buttons: options, focusIndex: focusIndex);
        _sounds.Play("confirm");
        if (AutoDecline is { } decline)
        {
            await Task.Delay(700);
            decline(question);
            _pendingChoice.TrySetResult(null);
        }
        var result = await _pendingChoice.Task;
        _pendingChoice = null;
        Buttons.Children.Clear();
        return result;
    }

    // ---------- Yardımcılar ----------

    /// <summary>İlk cümle başlık, kalanı açıklama: "Bugün Ankara: şu an 3°, açık." / "En yüksek 5°…".</summary>
    static (string Title, string Detail) Split(string message)
    {
        var lines = message.Split('\n');
        if (lines.Length > 1) return (lines[0], string.Join("\n", lines[1..]));
        var cut = message.IndexOf(". ", StringComparison.Ordinal);
        return cut > 0 && cut < message.Length - 2 ? (message[..(cut + 1)], message[(cut + 2)..]) : (message, "");
    }

    static SymbolRegular IconFor(string? intent, string message) => intent switch
    {
        "music.play" or "media.pause" or "media.next" or "media.previous" => SymbolRegular.MusicNote224,
        "volume.up" or "volume.down" or "volume.set" => SymbolRegular.Speaker224,
        "volume.mute" => SymbolRegular.SpeakerMute24,
        "weather" => message.Contains("gök gürültülü") ? SymbolRegular.WeatherThunderstorm24
            : System.Text.RegularExpressions.Regex.IsMatch(message, @"\bkar(lı)?\b") ? SymbolRegular.WeatherSnow24   // "Ankara" değil, "kar"
            : message.Contains("yağmur") || message.Contains("sağanak") || message.Contains("çisel") ? SymbolRegular.WeatherRain24
            : message.Contains("kapalı") || message.Contains("bulut") ? SymbolRegular.WeatherCloudy24
            : message.Contains("açık") ? SymbolRegular.WeatherSunny24 : SymbolRegular.WeatherPartlyCloudyDay24,
        "web.search" or "youtube.search" => SymbolRegular.Search24,
        "site.open" => SymbolRegular.Globe24,
        "app.open" or "app.close" => SymbolRegular.Apps24,
        "app.uninstall" => SymbolRegular.Delete24,
        "folder.open" => SymbolRegular.Folder24,
        "screenshot" => SymbolRegular.Screenshot24,
        "pc.lock" => SymbolRegular.LockClosed24,
        "power.shutdown" or "power.restart" or "power.sleep" => SymbolRegular.Power24,
        "time.now" => SymbolRegular.Clock24,
        "timer.set" => SymbolRegular.Timer24,
        "screen.explain" => SymbolRegular.ScanText24,
        "wifi.on" => SymbolRegular.Wifi124,
        "wifi.off" => SymbolRegular.WifiOff24,
        "brightness.set" => SymbolRegular.BrightnessHigh24,
        "audio.output" => SymbolRegular.HeadphonesSoundWave24,
        "theme.dark" => SymbolRegular.WeatherMoon24,
        "theme.light" => SymbolRegular.WeatherSunny24,
        "settings.open" => SymbolRegular.Settings24,
        "reminder.set" or "reminder.list" or "reminder.cancel" => SymbolRegular.Alert24,
        "news" => SymbolRegular.News24,
        "bluetooth.connect" or "bluetooth.disconnect" => SymbolRegular.BluetoothConnected24,
        "answer" => SymbolRegular.Sparkle24,
        _ => SymbolRegular.CheckmarkCircle24,
    };

    void EnsureShown()
    {
        if (IsVisible) return;
        var area = SystemParameters.WorkArea;
        Left = OffScreen ? -30000 : area.Right - Width;   // geliştirici kipinde ekranın dışında çizilir (görüntüsü yine kaydedilir)
        Top = area.Top;
        Show();
    }

    /// <summary>Giriş: sağ üstte büyüyerek ve hafif aşağı kayarak belirir.</summary>
    void Enter()
    {
        Card.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, Fast));
        CardShift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-12, 0, Morph) { EasingFunction = EaseOut });
        var pop = new DoubleAnimation(0.6, 1, Morph) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.35 } };
        CardScale.BeginAnimation(ScaleTransform.ScaleXProperty, pop);
        CardScale.BeginAnimation(ScaleTransform.ScaleYProperty, pop);
    }

    void Layers(bool input)
    {
        InputLayer.BeginAnimation(OpacityProperty, null);
        InputLayer.Opacity = input ? 1 : 0;
        InputLayer.Visibility = input ? Visibility.Visible : Visibility.Collapsed;
        foreach (var l in new UIElement[] { BallLayer, ResultLayer })
        {
            l.BeginAnimation(OpacityProperty, null);
            l.Opacity = 0;
            l.Visibility = Visibility.Collapsed;
        }
        BallLogo.Spin(false);
        StopDots();
    }

    static void Animate(FrameworkElement e, DependencyProperty p, double to, Duration d, IEasingFunction? ease = null)
    {
        var from = (double)e.GetValue(p);
        if (double.IsNaN(from)) from = p == WidthProperty ? e.ActualWidth : e.ActualHeight;
        e.BeginAnimation(p, new DoubleAnimation(from, to, d) { EasingFunction = ease ?? EaseInOut, FillBehavior = FillBehavior.HoldEnd });
    }

    static readonly Dictionary<UIElement, int> FadeGeneration = [];

    /// <summary>
    /// Katmanı yumuşakça gösterir/gizler. Her çağrı bir sıra numarası alır: eski bir "gizle" animasyonunun bitişi,
    /// arada yeniden gösterilmiş katmanı kapatamaz (hızlı sonuçlarda boş beyaz kart hatası buydu).
    /// </summary>
    static void Fade(UIElement e, bool show, int delayMs = 0)
    {
        var generation = FadeGeneration[e] = FadeGeneration.GetValueOrDefault(e) + 1;
        if (show) e.Visibility = Visibility.Visible;
        var a = new DoubleAnimation(show ? 1 : 0, TimeSpan.FromMilliseconds(show ? 180 : 110)) { BeginTime = TimeSpan.FromMilliseconds(delayMs) };
        if (!show) a.Completed += (_, _) => { if (FadeGeneration[e] == generation) e.Visibility = Visibility.Collapsed; };
        e.BeginAnimation(OpacityProperty, a);
    }

    void StartDots()
    {
        Dots.Visibility = Visibility.Visible;
        Dots.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(160)) { BeginTime = TimeSpan.FromMilliseconds(200) });
        var i = 0;
        foreach (var dot in new[] { Dot1, Dot2, Dot3 })
        {
            var start = TimeSpan.FromMilliseconds(150 * i++);
            var bounce = new DoubleAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever, BeginTime = start, Duration = TimeSpan.FromMilliseconds(900) };
            bounce.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            bounce.KeyFrames.Add(new EasingDoubleKeyFrame(-3, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(220)), EaseOut));
            bounce.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(440)), EaseInOut));
            ((TranslateTransform)dot.RenderTransform).BeginAnimation(TranslateTransform.YProperty, bounce);
            dot.BeginAnimation(OpacityProperty, new DoubleAnimation(0.35, 1, TimeSpan.FromMilliseconds(450)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, BeginTime = start });
        }
    }

    void StopDots()
    {
        if (Dots.Visibility != Visibility.Visible) return;
        var a = new DoubleAnimation(0, TimeSpan.FromMilliseconds(100));
        a.Completed += (_, _) =>
        {
            if (_mode == Mode.Thinking) return;
            Dots.Visibility = Visibility.Collapsed;
            foreach (var dot in new Ellipse[] { Dot1, Dot2, Dot3 })
            {
                ((TranslateTransform)dot.RenderTransform).BeginAnimation(TranslateTransform.YProperty, null);
                dot.BeginAnimation(OpacityProperty, null);
            }
        };
        Dots.BeginAnimation(OpacityProperty, a);
    }

    async void ScheduleHide(int ms)
    {
        _autoHide?.Cancel();
        var cts = _autoHide = new CancellationTokenSource();
        try
        {
            await Task.Delay(ms, cts.Token);
            if (_mode == Mode.Result && _pendingChoice is null && !Card.IsMouseOver) HideBox();
        }
        catch (TaskCanceledException) { }
    }

    // ---------- Ekran görüntüsü kipi (README) ----------

    public void DemoInput(string text)
    {
        ShowBox();
        Input.Text = text;
        Input.CaretIndex = text.Length;
    }

    public void DemoType(char c) { Input.Text += c; Input.CaretIndex = Input.Text.Length; }

    public void DemoThinking() => ShowThinking();

    public void DemoResult(string message, BubbleKind kind, string? intent = null, IReadOnlyList<string>? buttons = null)
    {
        ShowResult(message, kind, intent is null ? null : IconFor(intent, message), buttons?.Select(b => (b, b)).ToList(), focusIndex: buttons?.Count == 2 ? 1 : 0);
        _autoHide?.Cancel();
    }

    /// <summary>Baloncuğun pencere içindeki dikdörtgeni (gölge payıyla), ekran görüntüsünü kırpmak için.</summary>
    public Rect CardBounds()
    {
        var right = Root.ActualWidth;
        var w = Math.Max(FullWidth, Card.ActualWidth) + 40;
        var top = Card.Margin.Top - 16;
        return new Rect(right - w, top, w, Math.Max(Card.ActualHeight + Card.Margin.Top, Dots.Margin.Top + 20) + 22 - top);
    }
}
