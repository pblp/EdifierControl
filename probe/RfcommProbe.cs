using System;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

internal static class RfcommProbe
{
    const int AF_BTH = 32;
    const int SOCK_STREAM = 1;
    const int BTHPROTO_RFCOMM = 3;
    const int SOL_SOCKET = 0xffff;
    const int SO_RCVTIMEO = 0x1006;
    const int SO_SNDTIMEO = 0x1005;

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    struct SOCKADDR_BTH_PACK1
    {
        public ushort addressFamily;
        public ulong btAddr;
        public Guid serviceClassId;
        public uint port;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct SOCKADDR_BTH_DEFAULT
    {
        public ushort addressFamily;
        public ulong btAddr;
        public Guid serviceClassId;
        public uint port;
    }

    [DllImport("ws2_32.dll", SetLastError = true)]
    static extern int WSAStartup(ushort wVersionRequested, IntPtr lpWSAData);

    [DllImport("ws2_32.dll", SetLastError = true)]
    static extern IntPtr socket(int af, int type, int protocol);

    [DllImport("ws2_32.dll", SetLastError = true)]
    static extern int connect(IntPtr s, IntPtr name, int namelen);

    [DllImport("ws2_32.dll", SetLastError = true)]
    static extern int send(IntPtr s, byte[] buf, int len, int flags);

    [DllImport("ws2_32.dll", SetLastError = true)]
    static extern int recv(IntPtr s, byte[] buf, int len, int flags);

    [DllImport("ws2_32.dll", SetLastError = true)]
    static extern int closesocket(IntPtr s);

    [DllImport("ws2_32.dll", SetLastError = true)]
    static extern int bind(IntPtr s, IntPtr name, int namelen);

    [DllImport("ws2_32.dll", SetLastError = true)]
    static extern int setsockopt(IntPtr s, int level, int optname, ref int optval, int optlen);

    [DllImport("ws2_32.dll")]
    static extern int WSAGetLastError();

    [DllImport("ws2_32.dll", CharSet = CharSet.Unicode)]
    static extern int WSAAddressToString(IntPtr lpsaAddress, int dwAddressLength, IntPtr lpProtocolInfo, StringBuilder lpszAddressString, ref int lpdwAddressStringLength);

    static ulong ParseMac(string mac)
    {
        string[] p = mac.Split(':');
        ulong v = 0;
        for (int i = 0; i < 6; i++)
            v = (v << 8) | Convert.ToByte(p[i], 16);
        return v;
    }

    static byte[] NewCmd(byte cmd, byte[] payload)
    {
        if (payload == null) payload = new byte[0];
        byte[] pkt = new byte[6 + payload.Length];
        pkt[0] = 0xAA;
        pkt[1] = 0xEC;
        pkt[2] = cmd;
        pkt[3] = 0x00;
        pkt[4] = (byte)payload.Length;
        Buffer.BlockCopy(payload, 0, pkt, 5, payload.Length);
        int sum = 0;
        for (int i = 0; i < pkt.Length - 1; i++) sum += pkt[i];
        pkt[pkt.Length - 1] = (byte)sum;
        return pkt;
    }

    static string Hex(byte[] data, int len)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < len; i++)
        {
            if (i > 0) sb.Append(' ');
            sb.Append(data[i].ToString("X2"));
        }
        return sb.ToString();
    }

    static bool TryConnect(string mac, Guid uuid, uint port, bool pack1, bool bindFirst)
    {
        IntPtr s = socket(AF_BTH, SOCK_STREAM, BTHPROTO_RFCOMM);
        int timeout = 5000;
        setsockopt(s, SOL_SOCKET, SO_RCVTIMEO, ref timeout, 4);
        setsockopt(s, SOL_SOCKET, SO_SNDTIMEO, ref timeout, 4);

        int size;
        IntPtr ptr;
        if (pack1)
        {
            var addr = new SOCKADDR_BTH_PACK1();
            addr.addressFamily = AF_BTH;
            addr.btAddr = ParseMac(mac);
            addr.serviceClassId = uuid;
            addr.port = port;
            size = Marshal.SizeOf(typeof(SOCKADDR_BTH_PACK1));
            ptr = Marshal.AllocHGlobal(size);
            Marshal.StructureToPtr(addr, ptr, false);
        }
        else
        {
            var addr = new SOCKADDR_BTH_DEFAULT();
            addr.addressFamily = AF_BTH;
            addr.btAddr = ParseMac(mac);
            addr.serviceClassId = uuid;
            addr.port = port;
            size = Marshal.SizeOf(typeof(SOCKADDR_BTH_DEFAULT));
            ptr = Marshal.AllocHGlobal(size);
            Marshal.StructureToPtr(addr, ptr, false);
        }

        byte[] raw = new byte[size];
        Marshal.Copy(ptr, raw, 0, size);
        Console.WriteLine("try pack1=" + pack1 + " bind=" + bindFirst + " port=" + port + " uuid=" + uuid + " size=" + size + " bytes=" + Hex(raw, size));

        if (bindFirst)
        {
            IntPtr localPtr;
            int localSize;
            if (pack1)
            {
                var local = new SOCKADDR_BTH_PACK1();
                local.addressFamily = AF_BTH;
                local.btAddr = 0;
                local.serviceClassId = Guid.Empty;
                local.port = 0;
                localSize = Marshal.SizeOf(typeof(SOCKADDR_BTH_PACK1));
                localPtr = Marshal.AllocHGlobal(localSize);
                Marshal.StructureToPtr(local, localPtr, false);
            }
            else
            {
                var local = new SOCKADDR_BTH_DEFAULT();
                local.addressFamily = AF_BTH;
                local.btAddr = 0;
                local.serviceClassId = Guid.Empty;
                local.port = 0;
                localSize = Marshal.SizeOf(typeof(SOCKADDR_BTH_DEFAULT));
                localPtr = Marshal.AllocHGlobal(localSize);
                Marshal.StructureToPtr(local, localPtr, false);
            }
            int brc = bind(s, localPtr, localSize);
            Console.WriteLine("  bind=" + brc + " err=" + WSAGetLastError());
            Marshal.FreeHGlobal(localPtr);
        }

        int rc = connect(s, ptr, size);
        int err = WSAGetLastError();
        Console.WriteLine("  connect=" + rc + " err=" + err);
        Marshal.FreeHGlobal(ptr);
        if (rc != 0)
        {
            closesocket(s);
            return false;
        }

        byte[] cmd = NewCmd(0xD0, null);
        int sent = send(s, cmd, cmd.Length, 0);
        Console.WriteLine("  TX " + Hex(cmd, cmd.Length) + " sent=" + sent);
        Thread.Sleep(400);
        byte[] buf = new byte[512];
        int n = recv(s, buf, buf.Length, 0);
        if (n > 0) Console.WriteLine("  RX " + Hex(buf, n));
        else Console.WriteLine("  RX none err=" + WSAGetLastError());
        closesocket(s);
        return n > 0;
    }

    static int Main(string[] args)
    {
        if (args.Length == 0)
        {
            Console.WriteLine("Usage: RfcommProbe.exe AA:BB:CC:DD:EE:FF");
            return 1;
        }
        string mac = args[0];
        IntPtr wsa = Marshal.AllocHGlobal(512);
        int rc = WSAStartup(0x0202, wsa);
        Console.WriteLine("WSAStartup=" + rc + " pack1size=" + Marshal.SizeOf(typeof(SOCKADDR_BTH_PACK1)) + " defsize=" + Marshal.SizeOf(typeof(SOCKADDR_BTH_DEFAULT)));

        Guid[] uuids = new Guid[]
        {
            new Guid("EDF00000-EDFE-DFED-FEDF-EDFEDFEDFEDF"),
            new Guid("00001101-0000-1000-8000-00805F9B34FB"),
            new Guid("48090803-1A48-11E9-AB14-D663BD873D93")
        };

        foreach (Guid uuid in uuids)
        {
            if (TryConnect(mac, uuid, 0, true, false)) return 0;
            if (TryConnect(mac, uuid, 0, false, false)) return 0;
            if (TryConnect(mac, uuid, 0, true, true)) return 0;
        }

        for (uint ch = 1; ch <= 30; ch++)
        {
            if (TryConnect(mac, Guid.Empty, ch, true, false)) return 0;
        }

        Marshal.FreeHGlobal(wsa);
        return 1;
    }
}
