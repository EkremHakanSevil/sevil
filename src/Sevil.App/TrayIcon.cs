using System.Drawing;
using System.Windows.Forms;

namespace Sevil.App;

public sealed class TrayIcon : IDisposable
{
    readonly NotifyIcon _icon;

    public TrayIcon(string hotkey, Action open, Action settings, Action learning, Action exit)
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("S.E.V.I.L'i aç", null, (_, _) => open());
        menu.Items.Add("Ayarlar", null, (_, _) => settings());
        menu.Items.Add("Öğrenme listesi", null, (_, _) => learning());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Çıkış", null, (_, _) => exit());
        var ico = Path.Combine(AppContext.BaseDirectory, "assets", "icon.ico");
        _icon = new NotifyIcon
        {
            Icon = File.Exists(ico) ? new Icon(ico) : SystemIcons.Application,
            Text = $"S.E.V.I.L ({hotkey})",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _icon.DoubleClick += (_, _) => open();
    }

    public void SetHotkey(string hotkey) => _icon.Text = $"S.E.V.I.L ({hotkey})";

    public void Warn(string title, string text) => _icon.ShowBalloonTip(5000, title, text, ToolTipIcon.Warning);
    /// <summary>Windows bildirimi (bildirim merkezinde de kalır).</summary>
    public void Info(string title, string text) => _icon.ShowBalloonTip(10000, title, text, ToolTipIcon.Info);

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }
}
