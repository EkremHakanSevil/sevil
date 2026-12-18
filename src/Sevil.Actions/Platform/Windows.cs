using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Sevil.Actions.Platform;

/// <summary>Ekrandaki üst düzey pencereler (başlık + süreç adı). Mağaza uygulamaları da dahil.</summary>
public sealed record TopWindow(nint Handle, string Title, string ProcessName);

public static partial class Windows
{
    const uint WM_CLOSE = 0x0010;

    public static List<TopWindow> List()
    {
        var list = new List<TopWindow>();
        var names = new Dictionary<uint, string>();
        EnumWindows((h, _) =>
        {
            if (!IsWindowVisible(h)) return true;
            var len = GetWindowTextLengthW(h);
            if (len == 0) return true;
            var sb = new char[len + 1];
            var n = GetWindowTextW(h, sb, sb.Length);
            GetWindowThreadProcessId(h, out var pid);
            if (!names.TryGetValue(pid, out var name))
            {
                try { name = Process.GetProcessById((int)pid).ProcessName; } catch (ArgumentException) { name = ""; }
                names[pid] = name;
            }
            list.Add(new TopWindow(h, new string(sb, 0, n), name));
            return true;
        }, 0);
        return list;
    }

    public static void Close(nint handle) => PostMessageW(handle, WM_CLOSE, 0, 0);
    public static nint Foreground() => GetForegroundWindow();
    public static void Minimize(nint handle) => ShowWindow(handle, 6);
    public static void Activate(nint handle) { if (handle != 0) SetForegroundWindow(handle); }
    public static bool Exists(nint handle) => IsWindow(handle) && IsWindowVisible(handle);

    [LibraryImport("user32.dll")]
    private static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(nint hwnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(nint hwnd, int cmd);

    delegate bool EnumProc(nint hwnd, nint lParam);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EnumWindows(EnumProc proc, nint lParam);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindowVisible(nint hwnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindow(nint hwnd);

    [LibraryImport("user32.dll")]
    private static partial int GetWindowTextLengthW(nint hwnd);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int GetWindowTextW(nint hwnd, [Out] char[] text, int max);

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(nint hwnd, out uint pid);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessageW(nint hwnd, uint msg, nint wParam, nint lParam);
}
