using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace EdifierControl
{
    internal sealed class AudioEndpoint
    {
        public string Id;
        public string Name;
        public string InterfaceName;
        public bool Capture;
        public bool Active;

        public string SearchText
        {
            get { return ((Name ?? "") + " " + (InterfaceName ?? "")).Trim(); }
        }
    }

    internal static class WindowsAudio
    {
        const uint DEVICE_STATE_ACTIVE = 0x1;
        const uint DEVICE_STATE_DISABLED = 0x2;
        const uint DEVICE_STATE_NOTPRESENT = 0x4;
        const uint DEVICE_STATE_UNPLUGGED = 0x8;
        const int STGM_READ = 0;
        const int eConsole = 0;
        const int eMultimedia = 1;
        const int eCommunications = 2;
        const int eRender = 0;
        const int eCapture = 1;

        static readonly PROPERTYKEY PKEY_Device_FriendlyName = new PROPERTYKEY
        {
            fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"),
            pid = 14
        };

        public static List<AudioEndpoint> ListEndpoints(bool capture, bool includeDisabled)
        {
            var list = new List<AudioEndpoint>();
            string flow = capture ? "Capture" : "Render";
            string prefix = capture ? "{0.0.1.00000000}." : "{0.0.0.00000000}.";
            using (var root = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\" + flow))
            {
                if (root == null) return list;
                foreach (string sub in root.GetSubKeyNames())
                {
                    using (var key = root.OpenSubKey(sub))
                    {
                        if (key == null) continue;
                        int state = Convert.ToInt32(key.GetValue("DeviceState", 0));
                        bool active = (state & (int)DEVICE_STATE_ACTIVE) != 0;
                        bool disabled = (state & (int)DEVICE_STATE_DISABLED) != 0;
                        if (!includeDisabled && !active) continue;
                        if (includeDisabled && !active && !disabled) continue;
                        string id = prefix + sub;
                        string iface = ReadRegistryInterface(key);
                        string name = ReadNameById(id);
                        if (string.IsNullOrEmpty(name))
                            name = ReadRegistryName(key);
                        if (!string.IsNullOrEmpty(iface) && (name ?? "").IndexOf(iface, StringComparison.OrdinalIgnoreCase) < 0)
                            name = string.IsNullOrEmpty(name) ? iface : name + " (" + iface + ")";
                        list.Add(new AudioEndpoint
                        {
                            Id = id,
                            Name = name,
                            InterfaceName = iface,
                            Capture = capture,
                            Active = active
                        });
                    }
                }
            }
            return list;
        }

        static string ReadNameById(string id)
        {
            try
            {
                IMMDevice device = GetDevice(id);
                if (device == null) return "";
                return ReadName(device);
            }
            catch
            {
                return "";
            }
        }

        static string ReadRegistryName(Microsoft.Win32.RegistryKey key)
        {
            using (var props = key.OpenSubKey("Properties"))
            {
                if (props == null) return "";
                object value = props.GetValue("{a45c254e-df1c-4efd-8020-67d146a850e0},2");
                if (value == null)
                    value = props.GetValue("{b3f8fa53-0004-438e-9003-51a46e139bfc},6");
                return value == null ? "" : Convert.ToString(value);
            }
        }

        static string ReadRegistryInterface(Microsoft.Win32.RegistryKey key)
        {
            using (var props = key.OpenSubKey("Properties"))
            {
                if (props == null) return "";
                object value = props.GetValue("{b3f8fa53-0004-438e-9003-51a46e139bfc},6");
                return value == null ? "" : Convert.ToString(value);
            }
        }

        public static AudioEndpoint FindByName(bool capture, string contains)
        {
            foreach (AudioEndpoint ep in ListEndpoints(capture, true))
            {
                if (!string.IsNullOrEmpty(ep.SearchText) &&
                    ep.SearchText.IndexOf(contains, StringComparison.OrdinalIgnoreCase) >= 0)
                    return ep;
            }
            return null;
        }

        public static string GetDefaultName(bool capture)
        {
            try
            {
                var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
                IMMDevice device;
                enumerator.GetDefaultAudioEndpoint(capture ? eCapture : eRender, eMultimedia, out device);
                if (device == null) return "";
                return ReadName(device);
            }
            catch
            {
                return "";
            }
        }

        public static void SetDefault(string deviceId)
        {
            var policy = (IPolicyConfig)new PolicyConfigClient();
            policy.SetDefaultEndpoint(deviceId, eConsole);
            policy.SetDefaultEndpoint(deviceId, eMultimedia);
            policy.SetDefaultEndpoint(deviceId, eCommunications);
        }

        public static void SetVisible(string deviceId, bool visible)
        {
            var policy = (IPolicyConfig)new PolicyConfigClient();
            policy.SetEndpointVisibility(deviceId, visible);
        }

        public static float GetMicVolume(string deviceId)
        {
            IAudioEndpointVolume volume = OpenVolume(deviceId);
            if (volume == null) return -1;
            float level;
            volume.GetMasterVolumeLevelScalar(out level);
            return level;
        }

        public static void SetMicVolume(string deviceId, float level)
        {
            IAudioEndpointVolume volume = OpenVolume(deviceId);
            if (volume == null) return;
            if (level < 0) level = 0;
            if (level > 1) level = 1;
            volume.SetMasterVolumeLevelScalar(level, Guid.Empty);
            volume.SetMute(false, Guid.Empty);
        }

        public static float GetMicPeak(string deviceId)
        {
            IMMDevice device = GetDevice(deviceId);
            if (device == null) return 0;
            object obj;
            Guid iid = typeof(IAudioMeterInformation).GUID;
            device.Activate(ref iid, 23, IntPtr.Zero, out obj);
            var meter = obj as IAudioMeterInformation;
            if (meter == null) return 0;
            float peak;
            meter.GetPeakValue(out peak);
            return peak;
        }

        static IAudioEndpointVolume OpenVolume(string deviceId)
        {
            IMMDevice device = GetDevice(deviceId);
            if (device == null) return null;
            object obj;
            Guid iid = typeof(IAudioEndpointVolume).GUID;
            device.Activate(ref iid, 23, IntPtr.Zero, out obj);
            return obj as IAudioEndpointVolume;
        }

        static IMMDevice GetDevice(string deviceId)
        {
            if (string.IsNullOrEmpty(deviceId)) return null;
            var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
            IMMDevice device;
            enumerator.GetDevice(deviceId, out device);
            return device;
        }

        static string ReadName(IMMDevice device)
        {
            IPropertyStore store;
            device.OpenPropertyStore(STGM_READ, out store);
            PROPVARIANT value;
            PROPERTYKEY key = PKEY_Device_FriendlyName;
            store.GetValue(ref key, out value);
            string name = value.GetString();
            PropVariantClear(ref value);
            return name ?? "";
        }

        [DllImport("ole32.dll")]
        static extern int PropVariantClear(ref PROPVARIANT pvar);

        [StructLayout(LayoutKind.Sequential)]
        struct PROPERTYKEY
        {
            public Guid fmtid;
            public int pid;
        }

        [StructLayout(LayoutKind.Explicit)]
        struct PROPVARIANT
        {
            [FieldOffset(0)] public ushort vt;
            [FieldOffset(8)] public IntPtr pointerValue;

            public string GetString()
            {
                if (vt == 31 && pointerValue != IntPtr.Zero)
                    return Marshal.PtrToStringUni(pointerValue);
                return "";
            }
        }

        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        class MMDeviceEnumerator { }

        [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]
        class PolicyConfigClient { }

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
            void GetAt(int iProp, out PROPERTYKEY pkey);
            void GetValue(ref PROPERTYKEY key, out PROPVARIANT pv);
            void SetValue(ref PROPERTYKEY key, ref PROPVARIANT propvar);
            void Commit();
        }

        [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPolicyConfig
        {
            [PreserveSig] int GetMixFormat(string pszDeviceName, IntPtr ppFormat);
            [PreserveSig] int GetDeviceFormat(string pszDeviceName, bool bDefault, IntPtr ppFormat);
            [PreserveSig] int ResetDeviceFormat(string pszDeviceName);
            [PreserveSig] int SetDeviceFormat(string pszDeviceName, IntPtr pEndpointFormat, IntPtr mixFormat);
            [PreserveSig] int GetProcessingPeriod(string pszDeviceName, bool bDefault, IntPtr pmftDefaultPeriod, IntPtr pmftMinimumPeriod);
            [PreserveSig] int SetProcessingPeriod(string pszDeviceName, IntPtr pmftPeriod);
            [PreserveSig] int GetShareMode(string pszDeviceName, IntPtr pMode);
            [PreserveSig] int SetShareMode(string pszDeviceName, IntPtr mode);
            [PreserveSig] int GetPropertyValue(string pszDeviceName, bool bFxStore, IntPtr key, IntPtr pv);
            [PreserveSig] int SetPropertyValue(string pszDeviceName, bool bFxStore, IntPtr key, IntPtr pv);
            [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string wszDeviceId, int eRole);
            [PreserveSig] int SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string wszDeviceId, bool bVisible);
        }

        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioEndpointVolume
        {
            [PreserveSig] int RegisterControlChangeNotify(IntPtr pNotify);
            [PreserveSig] int UnregisterControlChangeNotify(IntPtr pNotify);
            [PreserveSig] int GetChannelCount(out uint pnChannelCount);
            [PreserveSig] int SetMasterVolumeLevel(float fLevelDB, Guid pguidEventContext);
            [PreserveSig] int SetMasterVolumeLevelScalar(float fLevel, Guid pguidEventContext);
            [PreserveSig] int GetMasterVolumeLevel(out float pfLevelDB);
            [PreserveSig] int GetMasterVolumeLevelScalar(out float pfLevel);
            [PreserveSig] int SetChannelVolumeLevel(uint nChannel, float fLevelDB, Guid pguidEventContext);
            [PreserveSig] int SetChannelVolumeLevelScalar(uint nChannel, float fLevel, Guid pguidEventContext);
            [PreserveSig] int GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);
            [PreserveSig] int GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);
            [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, Guid pguidEventContext);
            [PreserveSig] int GetMute(out bool pbMute);
        }

        [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioMeterInformation
        {
            [PreserveSig] int GetPeakValue(out float pfPeak);
            [PreserveSig] int GetMeteringChannelCount(out int pnChannelCount);
            [PreserveSig] int GetChannelsPeakValues(int u32ChannelCount, [Out] float[] afPeakValues);
            [PreserveSig] int QueryHardwareSupport(out int pdwHardwareSupportMask);
        }
    }
}
