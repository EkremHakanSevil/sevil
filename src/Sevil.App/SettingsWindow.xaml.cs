using System.Windows;
using System.Windows.Input;
using Sevil.Core;

namespace Sevil.App;

public partial class SettingsWindow : Wpf.Ui.Controls.FluentWindow
{
    readonly SevilSettings _original;
    public SevilSettings Result { get; private set; }

    public SettingsWindow(SevilSettings settings)
    {
        InitializeComponent();
        _original = Result = settings;
        Hotkey.Text = settings.Hotkey;
        Execute.Value = settings.ExecuteThreshold;
        Ask.Value = settings.AskThreshold;
        Volume.Value = settings.SoundVolume;
        SoundsOn.IsChecked = settings.SoundsEnabled;
        LlmOn.IsChecked = settings.LlmEnabled;
        LocationBox.Text = settings.Location;
        foreach (System.Windows.Controls.ComboBoxItem item in ThemeBox.Items)
            if ((string)item.Tag == settings.Theme) ThemeBox.SelectedItem = item;
        Autostart.IsChecked = settings.StartWithWindows;
        Aliases.Text = string.Join(Environment.NewLine, settings.Aliases.Select(a => $"{a.Key} = {a.Value}"));
    }

    void Hotkey_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        e.Handled = true;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin or Key.Tab)
            return;
        var parts = new List<string>();
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        parts.Add(key.ToString());
        Hotkey.Text = string.Join("+", parts);
    }

    void Save_Click(object sender, RoutedEventArgs e)
    {
        var aliases = new Dictionary<string, string>();
        foreach (var line in Aliases.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var kv = line.Split('=', 2, StringSplitOptions.TrimEntries);
            if (kv.Length == 2 && kv[0].Length > 0 && kv[1].Length > 0) aliases[kv[0]] = kv[1];
        }
        var ask = (float)Math.Min(Ask.Value, Execute.Value - 0.05);
        Result = _original with
        {
            Hotkey = HotkeyManager.TryParse(Hotkey.Text, out _, out _) ? Hotkey.Text : _original.Hotkey,
            ExecuteThreshold = (float)Execute.Value,
            AskThreshold = ask,
            SoundVolume = Volume.Value,
            SoundsEnabled = SoundsOn.IsChecked == true,
            LlmEnabled = LlmOn.IsChecked == true,
            Location = LocationBox.Text.Trim(),
            Theme = (string)((System.Windows.Controls.ComboBoxItem)ThemeBox.SelectedItem).Tag,
            StartWithWindows = Autostart.IsChecked == true,
            Aliases = aliases,
        };
        DialogResult = true;
    }
}
