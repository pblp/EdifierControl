using System;
using System.Runtime.InteropServices;

internal static class AudioComProbe
{
    [STAThread]
    static void Main()
    {
        var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        Console.WriteLine("enumerator ok");
        IMMDevice device;
        enumerator.GetDefaultAudioEndpoint(0, 1, out device);
        Console.WriteLine("default render ok " + (device != null));
        string id;
        device.GetId(out id);
        Console.WriteLine("id=" + id);
        IMMDeviceCollection collection;
        enumerator.EnumAudioEndpoints(0, 1, out collection);
        Console.WriteLine("enum ok " + (collection != null));
        uint count;
        collection.GetCount(out count);
        Console.WriteLine("count=" + count);
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    class MMDeviceEnumerator { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        void EnumAudioEndpoints(int dataFlow, uint dwStateMask, out IMMDeviceCollection ppDevices);
        void GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppEndpoint);
        void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string pwstrId, out IMMDevice ppDevice);
        void RegisterEndpointNotificationCallback(IntPtr pClient);
        void UnregisterEndpointNotificationCallback(IntPtr pClient);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-C0A12E8D9B6E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection
    {
        void GetCount(out uint pcDevices);
        void Item(uint nDevice, out IMMDevice ppDevice);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        void Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
        void OpenPropertyStore(int stgmAccess, out IPropertyStore ppProperties);
        void GetId([MarshalAs(UnmanagedType.LPWStr)] out string ppstrId);
        void GetState(out int pdwState);
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        void GetCount(out int cProps);
        void GetAt(int iProp, IntPtr pkey);
        void GetValue(IntPtr key, IntPtr pv);
        void SetValue(IntPtr key, IntPtr propvar);
        void Commit();
    }
}
