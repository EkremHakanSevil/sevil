using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;

namespace Sevil.App;

/// <summary>Sistem genelinde kısayol tuşu. "Ctrl+Alt+J" ya da tek tuş ("F13", "Pause").</summary>
public sealed partial class HotkeyManager : IDisposable
{
    const int WM_HOTKEY = 0x0312, Id = 0x4A56;
    const uint MOD_ALT = 1, MOD_CONTROL = 2, MOD_SHIFT = 4, MOD_WIN = 8, MOD_NOREPEAT = 0x4000;

    readonly HwndSource _source;
    bool _registered;
    public event Action? Pressed;

    public HotkeyManager(nint hwnd)
    {
        _source = HwndSource.FromHwnd(hwnd);
        _source.AddHook(Hook);
    }

    public bool Register(string gesture)
    {
        Unregister();
        if (!TryParse(gesture, out var mods, out var vk)) return false;
        _registered = RegisterHotKey(_source.Handle, Id, mods | MOD_NOREPEAT, vk);
        return _registered;
    }

    public static bool TryParse(string gesture, out uint mods, out uint vk)
    {
        mods = 0;
        vk = 0;
        var parts = gesture.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0) return false;
        foreach (var p in parts[..^1])
        {
            switch (p.ToLowerInvariant())
            {
                case "ctrl": case "control": mods |= MOD_CONTROL; break;
                case "alt": mods |= MOD_ALT; break;
                case "shift": mods |= MOD_SHIFT; break;
                case "win": mods |= MOD_WIN; break;
                default: return false;
            }
        }
        if (!Enum.TryParse<Key>(parts[^1], true, out var key)) return false;
        vk = (uint)KeyInterop.VirtualKeyFromKey(key);
        return vk != 0;
    }

    nint Hook(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY && wParam == Id) { Pressed?.Invoke(); handled = true; }
        return 0;
    }

    void Unregister()
    {
        if (_registered) UnregisterHotKey(_source.Handle, Id);
        _registered = false;
    }

    public void Dispose()
    {
        Unregister();
        _source.RemoveHook(Hook);
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool RegisterHotKey(nint hWnd, int id, uint mods, uint vk);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnregisterHotKey(nint hWnd, int id);
}
