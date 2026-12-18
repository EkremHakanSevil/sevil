using System.Runtime.InteropServices;

namespace Sevil.Actions.Platform;

public sealed record BtAudioDevice(string Name, string EndpointName, bool Connected);

/// <summary>
/// Eşleştirilmiş Bluetooth kulaklık/hoparlörü bağlar ya da ayırır. Windows'un bunun için kolay bir API'si yok;
/// ses aygıtının Bluetooth sürücüsüne "tek seferlik yeniden bağlan" (KSPROPERTY_ONESHOT_RECONNECT) isteği gönderilir.
/// Ayarlar'da "Bağlan"a basmakla aynı işi yapar.
/// </summary>
public static unsafe class BluetoothAudio
{
    const int ERender = 0, StateActive = 1, StateUnplugged = 8;
    static readonly Guid KsPropSetBtAudio = new("7FA06C40-B8F6-4C7E-8556-E8C33A12E54D");
    const uint OneShotReconnect = 0, OneShotDisconnect = 1, KsPropertyTypeGet = 1;

    /// <summary>Bluetooth ses aygıtları (her aygıt bir kez; "Stereo" ve "Hands-Free" uçları birleştirilir).</summary>
    public static IReadOnlyList<BtAudioDevice> List()
    {
        var all = Endpoints().ToList();
        foreach (var e in all) Marshal.Release(e.Ks);
        return all.GroupBy(e => e.Device.Name).Select(g => g.OrderByDescending(e => e.Device.Connected).First().Device).ToList();
    }

    /// <summary>Aygıtı bağlar (connect=true) ya da ayırır. Bulunamazsa false.</summary>
    public static bool Send(string deviceName, bool connect)
    {
        var sent = false;
        foreach (var (device, ks) in Endpoints().ToList())
        {
            // Aygıtın her ucuna (stereo ve hands-free) gönderilir: tek uca giden "ayır" isteği diğer profili bağlı bırakıyordu.
            if (device.Name == deviceName)
            {
                var prop = new KsIdentifier { Set = KsPropSetBtAudio, Id = connect ? OneShotReconnect : OneShotDisconnect, Flags = KsPropertyTypeGet };
                uint returned;
                // IKsControl::KsProperty (sanal tablo 3. sıra). COM sarmalayıcısı bu arayüzü iş parçacıkları arasında taşıyamadığı için doğrudan çağrılır.
                var fn = (delegate* unmanaged[Stdcall]<nint, KsIdentifier*, uint, nint, uint, uint*, int>)(*(nint**)ks)[3];
                if (fn(ks, &prop, (uint)sizeof(KsIdentifier), 0, 0, &returned) >= 0) sent = true;
            }
            Marshal.Release(ks);
        }
        return sent;
    }

    /// <summary>"Kulaklıklar (X Stereo)" / "Kulaklık (X Hands-Free AG Audio)" → "X".</summary>
    public static string DeviceName(string endpointName)
    {
        var s = endpointName;
        var open = s.IndexOf('(');
        if (open >= 0 && s.EndsWith(')')) s = s[(open + 1)..^1];
        foreach (var suffix in new[] { " Hands-Free AG Audio", " Hands-Free", " Stereo", " - Find My" })
            s = s.Replace(suffix, "", StringComparison.OrdinalIgnoreCase);
        return s.Trim();
    }

    static IEnumerable<(BtAudioDevice Device, nint Ks)> Endpoints()
    {
        var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        if (enumerator.EnumAudioEndpoints(ERender, StateActive | StateUnplugged, out var collection) < 0) yield break;
        collection.GetCount(out var count);
        for (uint i = 0; i < count; i++)
        {
            if (collection.Item(i, out var device) < 0) continue;
            var found = Inspect(enumerator, device);
            if (found is not null) yield return found.Value;
        }
    }

    static (BtAudioDevice, nint)? Inspect(IMMDeviceEnumerator enumerator, IMMDevice device)
    {
        try
        {
            device.GetState(out var state);
            var iid = typeof(IDeviceTopology).GUID;
            if (device.Activate(ref iid, 23, 0, out var topoObj) < 0) return null;
            var topology = (IDeviceTopology)topoObj;
            if (topology.GetConnector(0, out var connector) < 0) return null;
            if (connector.GetDeviceIdConnectedTo(out var otherId) < 0 || otherId is null) return null;
            if (!otherId.Contains("BTHENUM", StringComparison.OrdinalIgnoreCase) && !otherId.Contains("BTHHFENUM", StringComparison.OrdinalIgnoreCase))
                return null;   // Bluetooth değil
            // Bağlı olduğu uç, Bluetooth sürücüsünün ses aygıtıdır; "yeniden bağlan" isteği onun IKsControl arayüzüne gider.
            if (enumerator.GetDevice(otherId, out var filter) < 0) return null;
            var ksIid = typeof(IKsControl).GUID;
            if (((IMMDeviceRaw)filter).Activate(ref ksIid, 23 /* CLSCTX_ALL */, 0, out var ksPtr) < 0 || ksPtr == 0) return null;
            var name = FriendlyName(device) ?? "";
            return (new BtAudioDevice(DeviceName(name), name, state == StateActive), ksPtr);
        }
        catch (Exception e) when (e is COMException or InvalidCastException) { return null; }
    }

    static string? FriendlyName(IMMDevice device)
    {
        if (device.OpenPropertyStore(0, out var store) < 0) return null;
        var key = new PropertyKey { Fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), Pid = 14 };
        if (store.GetValue(ref key, out var v) < 0) return null;
        return v.Vt == 31 /* VT_LPWSTR */ ? Marshal.PtrToStringUni(v.Ptr) : null;
    }

    [StructLayout(LayoutKind.Sequential)] struct KsIdentifier { public Guid Set; public uint Id; public uint Flags; }
    [StructLayout(LayoutKind.Sequential)] struct PropertyKey { public Guid Fmtid; public int Pid; }
    [StructLayout(LayoutKind.Explicit, Size = 24)] struct PropVariant { [FieldOffset(0)] public short Vt; [FieldOffset(8)] public nint Ptr; }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator;

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        int EnumAudioEndpoints(int dataFlow, int stateMask, out IMMDeviceCollection devices);
        int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
        int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
    }

    /// <summary>IMMDevice'ın aynısı; Activate ham işaretçi döndürür (IKsControl .NET sarmalayıcısına çevrilemiyor).</summary>
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceRaw { int Activate(ref Guid iid, int clsCtx, nint activationParams, out nint iface); }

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

    [ComImport, Guid("2A07407E-6497-4A18-9787-32F79BD0D98F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDeviceTopology
    {
        int GetConnectorCount(out uint count);
        int GetConnector(uint index, out IConnector connector);
    }

    [ComImport, Guid("9c2c4058-23f5-41de-877a-df3af236a09e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IConnector
    {
        int GetType(out int type);
        int GetDataFlow(out int flow);
        int ConnectTo(IConnector to);
        int Disconnect();
        int IsConnected([MarshalAs(UnmanagedType.Bool)] out bool connected);
        int GetConnectedTo(out nint to);
        int GetConnectorIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string id);
        int GetDeviceIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    /// <summary>IKsControl arayüz kimliği (çağrı sanal tablo üzerinden yapılır).</summary>
    [ComImport, Guid("28F54685-06FD-11D2-B27A-00A0C9223196"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IKsControl { }
}
