using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace EdifierControl
{
    internal sealed class PairedDevice
    {
        public string Name;
        public string Address;
        public bool Connected;
    }

    internal static class BluetoothControl
    {
        public static List<PairedDevice> ListPaired()
        {
            var result = new List<PairedDevice>();
            IntPtr radio;
            IntPtr findRadio = OpenRadio(out radio);
            var search = new NativeMethods.BLUETOOTH_DEVICE_SEARCH_PARAMS();
            search.dwSize = Marshal.SizeOf(typeof(NativeMethods.BLUETOOTH_DEVICE_SEARCH_PARAMS));
            search.fReturnAuthenticated = 1;
            search.fReturnRemembered = 1;
            search.fReturnConnected = 1;
            search.fReturnUnknown = 0;
            search.fIssueInquiry = 0;
            search.cTimeoutMultiplier = 1;
            search.hRadio = radio;

            var info = NewInfo();
            IntPtr find = NativeMethods.BluetoothFindFirstDevice(ref search, ref info);
            if (find != IntPtr.Zero)
            {
                do
                {
                    result.Add(new PairedDevice
                    {
                        Name = info.szName ?? "",
                        Address = NativeMethods.FormatMac(info.Address),
                        Connected = info.fConnected != 0
                    });
                    info = NewInfo();
                }
                while (NativeMethods.BluetoothFindNextDevice(find, ref info));
                NativeMethods.BluetoothFindDeviceClose(find);
            }
            CloseRadio(findRadio, radio);
            return result;
        }

        public static string SetHandsFree(string mac, bool enable)
        {
            IntPtr radio;
            IntPtr findRadio = OpenRadio(out radio);
            try
            {
                var info = NewInfo();
                info.Address = NativeMethods.ParseMac(mac);
                uint getRc = NativeMethods.BluetoothGetDeviceInfo(radio, ref info);
                if (getRc != 0)
                    return Loc.F("BtReadDeviceFail", getRc);

                Guid handsfree = NativeMethods.HandsfreeService;
                Guid headset = NativeMethods.HeadsetService;
                int flag = enable ? NativeMethods.BLUETOOTH_SERVICE_ENABLE : NativeMethods.BLUETOOTH_SERVICE_DISABLE;
                uint hf = NativeMethods.BluetoothSetServiceState(radio, ref info, ref handsfree, flag);
                uint hs = NativeMethods.BluetoothSetServiceState(radio, ref info, ref headset, flag);
                if (!enable && (hf == 1168 || hs == 1168 || hf == 1060 || hs == 1060))
                    return "";
                if (hf != 0 && hf != 0x3E5 && hf != 1004 && hf != 1168)
                    return Loc.F("HandsFreeCode", hf);
                if (hs != 0 && hs != 0x3E5 && hs != 1004 && hs != 1168)
                    return Loc.F("HeadsetCode", hs);
                return "";
            }
            finally
            {
                CloseRadio(findRadio, radio);
            }
        }

        static NativeMethods.BLUETOOTH_DEVICE_INFO NewInfo()
        {
            var info = new NativeMethods.BLUETOOTH_DEVICE_INFO();
            info.dwSize = Marshal.SizeOf(typeof(NativeMethods.BLUETOOTH_DEVICE_INFO));
            return info;
        }

        static IntPtr OpenRadio(out IntPtr radio)
        {
            var p = new NativeMethods.BLUETOOTH_FIND_RADIO_PARAMS();
            p.dwSize = Marshal.SizeOf(typeof(NativeMethods.BLUETOOTH_FIND_RADIO_PARAMS));
            IntPtr find = NativeMethods.BluetoothFindFirstRadio(ref p, out radio);
            if (find == IntPtr.Zero)
                throw new InvalidOperationException(Loc.T("AdapterMissing"));
            return find;
        }

        static void CloseRadio(IntPtr find, IntPtr radio)
        {
            if (radio != IntPtr.Zero) NativeMethods.CloseHandle(radio);
            if (find != IntPtr.Zero) NativeMethods.BluetoothFindRadioClose(find);
        }
    }
}
