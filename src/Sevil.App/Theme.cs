using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using Wpf.Ui.Appearance;

namespace Sevil.App;

/// <summary>Açık/koyu tema. "system" seçiliyse Windows'un uygulama temasını izler.</summary>
public static class Theme
{
    static string _mode = "system";
    static bool _listening;

    public static bool IsDark { get; private set; }
    public static event Action? Changed;

    public static void Apply(string mode)
    {
        _mode = mode;
        IsDark = mode switch { "dark" => true, "light" => false, _ => SystemIsDark() };
        var r = Application.Current.Resources;
        void Set(string key, string hex) => r[key] = Freeze(new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)));
        if (IsDark)
        {
            Set("BubbleBg", "#F2262626"); Set("BubbleBorder", "#3DFFFFFF"); Set("TextMain", "#F2F2F2"); Set("TextSoft", "#A8A8A8");
            Set("LogoArc", "#5DCAA5"); Set("LogoCore", "#9FE1CB");
            Set("Accent", "#5DCAA5"); Set("Danger", "#F09595"); Set("Warn", "#FAC775"); Set("Info", "#85B7EB");
            Set("ButtonBg", "#1FFFFFFF"); Set("ButtonHover", "#33FFFFFF"); Set("ButtonFocus", "#5DCAA5"); Set("Placeholder", "#7A7A7A");
        }
        else
        {
            Set("BubbleBg", "#FAFFFFFF"); Set("BubbleBorder", "#1F000000"); Set("TextMain", "#1F1F1F"); Set("TextSoft", "#5E5E5E");
            Set("LogoArc", "#0F6E56"); Set("LogoCore", "#5DCAA5");
            Set("Accent", "#0F6E56"); Set("Danger", "#A32D2D"); Set("Warn", "#854F0B"); Set("Info", "#185FA5");
            Set("ButtonBg", "#0F000000"); Set("ButtonHover", "#1F000000"); Set("ButtonFocus", "#0F6E56"); Set("Placeholder", "#9A9A9A");
        }
        ApplicationThemeManager.Apply(IsDark ? ApplicationTheme.Dark : ApplicationTheme.Light, Wpf.Ui.Controls.WindowBackdropType.None, false);
        if (!_listening)
        {
            _listening = true;
            SystemEvents.UserPreferenceChanged += (_, e) =>
            {
                if (e.Category == UserPreferenceCategory.General && _mode == "system")
                    Application.Current.Dispatcher.Invoke(() => Apply("system"));
            };
        }
        Changed?.Invoke();
    }

    static Brush Freeze(Brush b) { b.Freeze(); return b; }

    static bool SystemIsDark()
    {
        using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return k?.GetValue("AppsUseLightTheme") is int v && v == 0;
    }
}
