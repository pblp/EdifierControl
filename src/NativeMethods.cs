using System;
using System.Runtime.InteropServices;
using System.Text;

namespace EdifierControl
{
    internal static class NativeMethods
    {
        public const int AF_BTH = 32;
        public const int SOCK_STREAM = 1;
        public const int BTHPROTO_RFCOMM = 3;
        public const int SOL_SOCKET = 0xffff;
        public const int SO_RCVTIMEO = 0x1006;
        public const int SO_SNDTIMEO = 0x1005;
        public const int WSAETIMEDOUT = 10060;
        public const int BLUETOOTH_SERVICE_DISABLE = 0x00;
        public const int BLUETOOTH_SERVICE_ENABLE = 0x01;

        public static readonly Guid HandsfreeService = new Guid("0000111E-0000-1000-8000-00805F9B34FB");
        public static readonly Guid HeadsetService = new Guid("00001108-0000-1000-8000-00805F9B34FB");
        public static readonly Guid EdifierRfcomm = new Guid("EDF00000-EDFE-DFED-FEDF-EDFEDFEDFEDF");

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct SOCKADDR_BTH
        {
            public ushort addressFamily;
            public ulong btAddr;
            public Guid serviceClassId;
            public uint port;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct BLUETOOTH_FIND_RADIO_PARAMS
        {
            public int dwSize;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct BLUETOOTH_DEVICE_INFO
        {
            public int dwSize;
            public ulong Address;
            public uint ulClassofDevice;
            public int fConnected;
            public int fRemembered;
            public int fAuthenticated;
            public SYSTEMTIME stLastSeen;
            public SYSTEMTIME stLastUsed;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 248)]
            public string szName;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct BLUETOOTH_DEVICE_SEARCH_PARAMS
        {
            public int dwSize;
            public int fReturnAuthenticated;
            public int fReturnRemembered;
            public int fReturnUnknown;
            public int fReturnConnected;
            public int fIssueInquiry;
            public byte cTimeoutMultiplier;
            public IntPtr hRadio;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct SYSTEMTIME
        {
            public ushort wYear, wMonth, wDayOfWeek, wDay, wHour, wMinute, wSecond, wMilliseconds;
        }

        [DllImport("ws2_32.dll", SetLastError = true)]
        public static extern int WSAStartup(ushort wVersionRequested, IntPtr lpWSAData);

        [DllImport("ws2_32.dll", SetLastError = true)]
        public static extern IntPtr socket(int af, int type, int protocol);

        [DllImport("ws2_32.dll", SetLastError = true)]
        public static extern int connect(IntPtr s, IntPtr name, int namelen);

        [DllImport("ws2_32.dll", SetLastError = true)]
        public static extern int send(IntPtr s, byte[] buf, int len, int flags);

        [DllImport("ws2_32.dll", SetLastError = true)]
        public static extern int recv(IntPtr s, byte[] buf, int len, int flags);

        [DllImport("ws2_32.dll", SetLastError = true)]
        public static extern int closesocket(IntPtr s);

        [DllImport("ws2_32.dll", SetLastError = true)]
        public static extern int shutdown(IntPtr s, int how);

        [DllImport("ws2_32.dll", SetLastError = true)]
        public static extern int setsockopt(IntPtr s, int level, int optname, ref int optval, int optlen);

        [DllImport("ws2_32.dll")]
        public static extern int WSAGetLastError();

        [DllImport("bthprops.cpl", SetLastError = true)]
        public static extern IntPtr BluetoothFindFirstRadio(ref BLUETOOTH_FIND_RADIO_PARAMS pbtfrp, out IntPtr phRadio);

        [DllImport("bthprops.cpl", SetLastError = true)]
        public static extern bool BluetoothFindRadioClose(IntPtr hFind);

        [DllImport("bthprops.cpl", SetLastError = true)]
        public static extern IntPtr BluetoothFindFirstDevice(ref BLUETOOTH_DEVICE_SEARCH_PARAMS searchParams, ref BLUETOOTH_DEVICE_INFO deviceInfo);

        [DllImport("bthprops.cpl", SetLastError = true)]
        public static extern bool BluetoothFindNextDevice(IntPtr hFind, ref BLUETOOTH_DEVICE_INFO deviceInfo);

        [DllImport("bthprops.cpl", SetLastError = true)]
        public static extern bool BluetoothFindDeviceClose(IntPtr hFind);

        [DllImport("bthprops.cpl", SetLastError = true)]
        public static extern uint BluetoothGetDeviceInfo(IntPtr hRadio, ref BLUETOOTH_DEVICE_INFO pbtdi);

        [DllImport("bthprops.cpl", SetLastError = true)]
        public static extern uint BluetoothSetServiceState(IntPtr hRadio, ref BLUETOOTH_DEVICE_INFO pbtdi, ref Guid pGuidService, int dwServiceFlags);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CloseHandle(IntPtr hObject);

        [DllImport("user32.dll")]
        public static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        public const byte VK_VOLUME_UP = 0xAF;
        public const byte VK_VOLUME_DOWN = 0xAE;
        public const byte VK_MEDIA_NEXT_TRACK = 0xB0;
        public const byte VK_MEDIA_PREV_TRACK = 0xB1;
        public const byte VK_MEDIA_PLAY_PAUSE = 0xB3;
        public const uint KEYEVENTF_KEYUP = 0x0002;

        public static ulong ParseMac(string mac)
        {
            if (string.IsNullOrWhiteSpace(mac)) return 0;
            string[] parts = mac.Trim().Split(new[] { ':', '-' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 6) return 0;
            ulong value = 0;
            for (int i = 0; i < 6; i++)
                value = (value << 8) | Convert.ToByte(parts[i], 16);
            return value;
        }

        public static string FormatMac(ulong address)
        {
            var sb = new StringBuilder();
            for (int i = 5; i >= 0; i--)
            {
                if (sb.Length > 0) sb.Append(':');
                sb.Append(((address >> (i * 8)) & 0xFF).ToString("X2"));
            }
            return sb.ToString();
        }
    }
}
