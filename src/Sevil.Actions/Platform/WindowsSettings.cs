using System.Management;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Windows.Devices.Radios;

namespace Sevil.Actions.Platform;

/// <summary>Wi-Fi radyosu (Windows.Devices.Radios). Uçak modu açıkken açılamayabilir.</summary>
public static class WifiRadio
{
    /// <summary>null: bu bilgisayarda Wi-Fi yok ya da erişim verilmedi.</summary>
    public static async Task<bool?> IsOnAsync()
    {
        var radio = await FindAsync();
        return radio is null ? null : radio.State == RadioState.On;
    }

    /// <summary>Başarılı olursa true; Wi-Fi yoksa ya da Windows izin vermezse false.</summary>
    public static async Task<bool> SetAsync(bool on)
    {
        var radio = await FindAsync();
        if (radio is null) return false;
        var result = await radio.SetStateAsync(on ? RadioState.On : RadioState.Off);
        return result == RadioAccessStatus.Allowed;
    }

    static async Task<Radio?> FindAsync()
    {
        if (await Radio.RequestAccessAsync() != RadioAccessStatus.Allowed) return null;
        return (await Radio.GetRadiosAsync()).FirstOrDefault(r => r.Kind == RadioKind.WiFi);
    }
}

/// <summary>Dahili ekran parlaklığı (WMI). Harici monitörlerde çoğu zaman desteklenmez.</summary>
public static class ScreenBrightness
{
    /// <summary>0-100; desteklenmiyorsa null.</summary>
    public static int? Get()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("root\\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness WHERE Active = TRUE");
            foreach (ManagementObject m in searcher.Get())
                using (m) return Convert.ToInt32(m["CurrentBrightness"]);
        }
        catch (ManagementException) { }
        return null;
    }

    public static bool Set(int level)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("root\\WMI", "SELECT * FROM WmiMonitorBrightnessMethods WHERE Active = TRUE");
            var any = false;
            foreach (ManagementObject m in searcher.Get())
                using (m) { m.InvokeMethod("WmiSetBrightness", [(uint)1, (byte)Math.Clamp(level, 0, 100)]); any = true; }
            return any;
        }
        catch (ManagementException) { return false; }
    }
}

/// <summary>Windows açık/koyu tema (uygulamalar ve görev çubuğu).</summary>
public static class WindowsTheme
{
    const string Key = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    public static bool IsDark()
    {
        using var k = Registry.CurrentUser.OpenSubKey(Key);
        return k?.GetValue("AppsUseLightTheme") is int v && v == 0;
    }

    public static void Set(bool dark)
    {
        using (var k = Registry.CurrentUser.CreateSubKey(Key))
        {
            k.SetValue("AppsUseLightTheme", dark ? 0 : 1, RegistryValueKind.DWord);
            k.SetValue("SystemUsesLightTheme", dark ? 0 : 1, RegistryValueKind.DWord);
        }
        // Açık pencerelere haber ver: Gezgin, görev çubuğu ve uygulamalar hemen yeni temaya geçer.
        SendMessageTimeout(0xFFFF /* HWND_BROADCAST */, 0x001A /* WM_SETTINGCHANGE */, 0, "ImmersiveColorSet", 0x0002 /* SMTO_ABORTIFHUNG */, 1000, out _);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern nint SendMessageTimeout(nint hWnd, uint msg, nint wParam, string lParam, uint flags, uint timeout, out nint result);
}

public sealed record AudioOutput(string Id, string Name, bool IsDefault);

/// <summary>Ses çıkış aygıtları ve varsayılanı değiştirme (Windows'un ses ayarındaki ile aynı, IPolicyConfig).</summary>
public static class AudioOutputs
{
    public static List<AudioOutput> List()
    {
        var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        string? defaultId = null;
        if (enumerator.GetDefaultAudioEndpoint(0, 1, out var def) >= 0) def.GetId(out defaultId);
        var list = new List<AudioOutput>();
        if (enumerator.EnumAudioEndpoints(0 /* eRender */, 1 /* DEVICE_STATE_ACTIVE */, out var collection) < 0) return list;
        collection.GetCount(out var count);
        for (uint i = 0; i < count; i++)
        {
            if (collection.Item(i, out var device) < 0 || device.GetId(out var id) < 0) continue;
            list.Add(new AudioOutput(id, FriendlyName(device) ?? id, id == defaultId));
        }
        return list;
    }

    public static void SetDefault(string id)
    {
        var policy = (IPolicyConfig)new PolicyConfigClient();
        for (var role = 0; role < 3; role++)   // konsol, multimedya, iletişim
            Marshal.ThrowExceptionForHR(policy.SetDefaultEndpoint(id, role));
    }

    static string? FriendlyName(IMMDevice device)
    {
        if (device.OpenPropertyStore(0, out var store) < 0) return null;
        var key = new PropertyKey { Fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), Pid = 14 };
        if (store.GetValue(ref key, out var v) < 0) return null;
        return v.Vt == 31 ? Marshal.PtrToStringUni(v.Ptr) : null;
    }

    [StructLayout(LayoutKind.Sequential)] struct PropertyKey { public Guid Fmtid; public int Pid; }
    [StructLayout(LayoutKind.Explicit, Size = 24)] struct PropVariant { [FieldOffset(0)] public short Vt; [FieldOffset(8)] public nint Ptr; }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator;
    [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")] class PolicyConfigClient;

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        int EnumAudioEndpoints(int dataFlow, int stateMask, out IMMDeviceCollection devices);
        int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection { int GetCount(out uint count); int Item(uint index, out IMMDevice device); }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        int Activate(ref Guid iid, int clsCtx, nint activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
        int OpenPropertyStore(int access, out IPropertyStore store);
        int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        int GetState(out int state);
    }

    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        int GetCount(out uint count);
        int GetAt(uint index, out PropertyKey key);
        int GetValue(ref PropertyKey key, out PropVariant value);
    }

    /// <summary>Belgelenmemiş ama Windows 7'den beri değişmeyen arayüz; yalnızca SetDefaultEndpoint kullanılır.</summary>
    [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicyConfig
    {
        int GetMixFormat(); int GetDeviceFormat(); int ResetDeviceFormat(); int SetDeviceFormat();
        int GetProcessingPeriod(); int SetProcessingPeriod(); int GetShareMode(); int SetShareMode();
        int GetPropertyValue(); int SetPropertyValue();
        int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string deviceId, int role);
        int SetEndpointVisibility();
    }
}
