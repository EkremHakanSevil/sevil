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
    public static bool IsVisible(nint handle) => IsWindowVisible(handle);
    public static bool IsMinimized(nint handle) => IsIconic(handle);
    /// <summary>Görev çubuğunda simge durumunda gösterir; odağı almaz, öne gelmez (SW_SHOWMINNOACTIVE).</summary>
    public static void ShowMinimizedQuietly(nint handle) => ShowWindow(handle, 7);
    public static void Hide(nint handle) => ShowWindow(handle, 0);

    /// <summary>Sürecin başlıklı ana penceresi; tepsiye gizlenmiş (görünmez) olanlar da dahil.</summary>
    public static nint FindProcessWindow(string processName, string className)
    {
        var pids = Process.GetProcessesByName(processName).Select(p => (uint)p.Id).ToHashSet();
        if (pids.Count == 0) return 0;
        nint found = 0;
        var cls = new char[64];
        EnumWindows((h, _) =>
        {
            GetWindowThreadProcessId(h, out var pid);
            if (!pids.Contains(pid) || GetWindowTextLengthW(h) == 0) return true;
            var n = GetClassNameW(h, cls, cls.Length);
            if (new string(cls, 0, n) != className) return true;
            found = h;
            return false;
        }, 0);
        return found;
    }

    public static string Title(nint handle)
    {
        var len = GetWindowTextLengthW(handle);
        if (len == 0) return "";
        var sb = new char[len + 1];
        return new string(sb, 0, GetWindowTextW(handle, sb, sb.Length));
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsIconic(nint hwnd);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int GetClassNameW(nint hwnd, [Out] char[] name, int max);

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
