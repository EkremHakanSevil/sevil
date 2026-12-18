using Microsoft.Win32;

namespace Sevil.App;

/// <summary>Windows açılınca S.E.V.I.L'i başlatma (HKCU Run anahtarı). Sadece kullanıcı ayarlardan açarsa yazılır.</summary>
public static class Autostart
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static void Apply(bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
        if (key is null) return;
        if (enabled) key.SetValue("Sevil", $"\"{Environment.ProcessPath}\"");
        else if (key.GetValue("Sevil") is not null) key.DeleteValue("Sevil");
    }
}
