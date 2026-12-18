using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using Sevil.Actions;
using Sevil.Core;

namespace Sevil.App;

public partial class MainWindow : Window
{
    readonly SevilHost _host;
    readonly Sounds _sounds;
    TaskCompletionSource<string?>? _pendingChoice;   // seçenek ya da onay bekleniyor
    CancellationTokenSource? _autoHide;
    bool _busy;

    public MainWindow(SevilHost host, Sounds sounds)
    {
        _host = host;
        _sounds = sounds;
        InitializeComponent();
        Input.TextChanged += (_, _) => Placeholder.Visibility = Input.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Deactivated += (_, _) => { if (_pendingChoice is null && !_busy) HideBox(); };
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { _pendingChoice?.TrySetResult(null); HideBox(); } };
    }

    public bool IsWaiting => _pendingChoice is not null;

    public void Toggle()
    {
        if (IsVisible && IsActive) HideBox();
        else ShowBox();
    }

    public void ShowBox(string? message = null)
    {
        _autoHide?.Cancel();
        if (!IsVisible)
        {
            Input.Text = "";
            ClearButtons();
            SetResponse(message ?? ReadyText(), HudState.Idle);
            Opacity = 0;
            Show();
            PlaceOnScreen();
            BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(140)));
            _sounds.Play("open");
        }
        else if (message is not null) SetResponse(message, HudState.Idle);
        Activate();
        Input.Focus();
    }

    public void HideBox()
    {
        _autoHide?.Cancel();
        if (_busy) return;
        _pendingChoice = null;
        Hide();
    }

    /// <summary>Saat dolunca, S.E.V.I.L kapalı olsa da kutuyu açar.</summary>
    public void Notify(string message)
    {
        ShowBox(message);
        Ring.SetState(HudState.Asking);
        _sounds.Play("confirm");
    }

    string ReadyText() =>
        _host.StartupError ?? (_host.Assistant is null ? "Hazırlanıyor…" : "Dinliyorum. Ne yapayım?");

    public void RefreshReady()
    {
        if (IsVisible && !_busy && _pendingChoice is null) SetResponse(ReadyText(), _host.StartupError is null ? HudState.Idle : HudState.Error);
    }

    void PlaceOnScreen()
    {
        UpdateLayout();
        var area = SystemParameters.WorkArea;
        Left = area.Left + (area.Width - ActualWidth) / 2;
        Top = area.Bottom - ActualHeight - 70;
    }

    /// <summary>Test kipi: sorular otomatik "vazgeç" ile cevaplanır; soru anında bu eylem çağrılır (ekran görüntüsü için).</summary>
    public Action<string>? AutoDecline { get; set; }
    public string ResponseText => Response.Text;

    async void Input_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || _busy) return;
        await SubmitAsync(Input.Text.Trim());
    }

    public async Task SubmitAsync(string text)
    {
        if (text.Length == 0 || _busy) return;
        Input.Text = text;
        var assistant = _host.Assistant;
        if (assistant is null) { SetResponse(ReadyText(), HudState.Error); return; }

        _busy = true;
        Input.IsReadOnly = true;
        SetResponse("…", HudState.Thinking);
        _sounds.Play("think");
        var results = new List<ActionResult>();
        try
        {
            var decisions = await Task.Run(() => assistant.Decide(text));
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
            Input.IsReadOnly = false;
        }

        if (results.Count == 0) { SetResponse("Tamam, yapmıyorum.", HudState.Idle); ScheduleHide(1500); return; }
        var ok = results.All(r => r.Ok);
        SetResponse(string.Join("  ·  ", results.Select(r => r.Message)), ok ? HudState.Success : HudState.Error);
        _sounds.Play(ok ? "success" : "error");
        Input.SelectAll();
        ScheduleHide(ok ? 1800 : 4500);
    }

    /// <summary>Bir kararı işler. null: kullanıcı vazgeçti.</summary>
    async Task<ActionResult?> Handle(Assistant assistant, Decision d)
    {
        switch (d)
        {
            case Execute e:
                return await Run(e);
            case Choose c:
                var options = c.Options.Select(o => (o.Intent, IntentLabels.For(o.Intent))).Append(("", "Hiçbiri")).ToList();
                var picked = await Ask($"Emin olamadım: \"{c.Text}\" ile ne demek istedin?", options);
                if (picked is null) return null;
                if (picked.Length == 0)
                {
                    assistant.MarkUnknown(c.Text);
                    return ActionResult.Fail("Öğrenme listesine yazdım, bunu sonra öğreteceğiz.");
                }
                return await Run(assistant.Teach(c.Text, picked));   // cümle öğrenilir, model arka planda yeniden eğitilir
            case Unknown u:
                return ActionResult.Fail($"\"{u.Text}\" isteğini henüz bilmiyorum. Öğrenme listesine yazdım.");
            default:
                return ActionResult.Fail("Anlamadım.");
        }
    }

    async Task<ActionResult?> Run(Execute e)
    {
        var request = new ActionRequest(e.Text, e.Intent, e.Remainder);
        var confirmed = false;
        if (_host.Router.NeedsConfirmation(request))
        {
            var pre = await _host.Router.PrecheckAsync(request);
            if (pre is not null) return pre;
            var question = await Task.Run(() => _host.Router.ConfirmQuestion(request));
            var answer = await Ask(question, [("yes", "Evet"), ("no", "Hayır")], focusIndex: 1);
            if (answer != "yes") return null;
            confirmed = true;
        }
        SetResponse("…", HudState.Thinking);
        return await _host.Router.RunAsync(request, confirmed);
    }

    async Task<string?> Ask(string question, IReadOnlyList<(string Id, string Label)> options, int focusIndex = 0)
    {
        _autoHide?.Cancel();
        SetResponse(question, HudState.Asking);
        _sounds.Play("confirm");
        _pendingChoice = new TaskCompletionSource<string?>();
        ClearButtons();
        Buttons.Visibility = Visibility.Visible;
        var buttons = new List<Button>();
        foreach (var (id, label) in options)
        {
            var b = new Button { Content = label, Style = (Style)FindResource("HudButton"), Margin = new Thickness(0, 0, 8, 6) };
            b.Click += (_, _) => _pendingChoice?.TrySetResult(id);
            Buttons.Children.Add(b);
            buttons.Add(b);
        }
        PlaceOnScreen();
        Activate();
        buttons[Math.Min(focusIndex, buttons.Count - 1)].Focus();   // onayda odak "Hayır"da: Enter'a basmak kaldırmaz
        if (AutoDecline is { } decline)
        {
            await Task.Delay(700);
            decline(question);
            _pendingChoice.TrySetResult(null);
        }
        var result = await _pendingChoice.Task;
        _pendingChoice = null;
        ClearButtons();
        return result;
    }

    void ClearButtons()
    {
        Buttons.Children.Clear();
        Buttons.Visibility = Visibility.Collapsed;
    }

    void SetResponse(string text, HudState state)
    {
        Response.Text = text;
        Ring.SetState(state);
    }

    async void ScheduleHide(int ms)
    {
        _autoHide?.Cancel();
        var cts = _autoHide = new CancellationTokenSource();
        try
        {
            await Task.Delay(ms, cts.Token);
            if (!IsKeyboardFocusWithin || Input.SelectionLength == Input.Text.Length) HideBox();
        }
        catch (TaskCanceledException) { }
    }

    /// <summary>README görselleri için: kutuyu belli bir halde gösterir.</summary>
    public void ShowDemo(string input, string response, HudState state, IReadOnlyList<string>? buttons = null)
    {
        if (!IsVisible) { Opacity = 1; Show(); }
        Input.Text = input;
        SetResponse(response, state);
        ClearButtons();
        if (buttons is not null)
        {
            Buttons.Visibility = Visibility.Visible;
            foreach (var b in buttons) Buttons.Children.Add(new Button { Content = b, Style = (Style)FindResource("HudButton"), Margin = new Thickness(0, 0, 8, 6) });
        }
        PlaceOnScreen();
    }
}
