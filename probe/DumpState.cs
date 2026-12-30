using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

internal static class DumpState
{
    const int AF_BTH = 32;
    const int SOCK_STREAM = 1;
    const int BTHPROTO_RFCOMM = 3;
    const int SOL_SOCKET = 0xffff;
    const int SO_RCVTIMEO = 0x1006;

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    struct SOCKADDR_BTH
    {
        public ushort addressFamily;
        public ulong btAddr;
        public Guid serviceClassId;
        public uint port;
    }

    [DllImport("ws2_32.dll")] static extern int WSAStartup(ushort v, IntPtr d);
    [DllImport("ws2_32.dll")] static extern IntPtr socket(int af, int type, int protocol);
    [DllImport("ws2_32.dll")] static extern int connect(IntPtr s, IntPtr name, int namelen);
    [DllImport("ws2_32.dll")] static extern int send(IntPtr s, byte[] buf, int len, int flags);
    [DllImport("ws2_32.dll")] static extern int recv(IntPtr s, byte[] buf, int len, int flags);
    [DllImport("ws2_32.dll")] static extern int closesocket(IntPtr s);
    [DllImport("ws2_32.dll")] static extern int setsockopt(IntPtr s, int level, int optname, ref int optval, int optlen);
    [DllImport("ws2_32.dll")] static extern int WSAGetLastError();

    static ulong ParseMac(string mac)
    {
        string[] p = mac.Split(':');
        ulong v = 0;
        for (int i = 0; i < 6; i++) v = (v << 8) | Convert.ToByte(p[i], 16);
        return v;
    }

    static byte[] NewCmd(byte cmd)
    {
        byte[] pkt = new byte[6];
        pkt[0] = 0xAA; pkt[1] = 0xEC; pkt[2] = cmd; pkt[3] = 0x00; pkt[4] = 0x00;
        int sum = 0; for (int i = 0; i < 5; i++) sum += pkt[i];
        pkt[5] = (byte)sum;
        return pkt;
    }

    static string Hex(byte[] data, int len)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < len; i++) { if (i > 0) sb.Append(' '); sb.Append(data[i].ToString("X2")); }
        return sb.ToString();
    }

    static int Main(string[] args)
    {
        string mac = args.Length > 0 ? args[0] : "";
        if (mac.Length == 0)
        {
            Console.WriteLine("Usage: DumpState.exe AA:BB:CC:DD:EE:FF");
            return 1;
        }
        IntPtr wsa = Marshal.AllocHGlobal(512);
        WSAStartup(0x0202, wsa);
        IntPtr s = socket(AF_BTH, SOCK_STREAM, BTHPROTO_RFCOMM);
        int timeout = 3000;
        setsockopt(s, SOL_SOCKET, SO_RCVTIMEO, ref timeout, 4);
        var addr = new SOCKADDR_BTH();
        addr.addressFamily = AF_BTH;
        addr.btAddr = ParseMac(mac);
        addr.serviceClassId = new Guid("EDF00000-EDFE-DFED-FEDF-EDFEDFEDFEDF");
        int size = Marshal.SizeOf(typeof(SOCKADDR_BTH));
        IntPtr ptr = Marshal.AllocHGlobal(size);
        Marshal.StructureToPtr(addr, ptr, false);
        int rc = connect(s, ptr, size);
        Console.WriteLine("connect=" + rc + " err=" + WSAGetLastError());
        if (rc != 0) return 1;

        byte[] cmds = new byte[] { 0xD0, 0xC6, 0xCC, 0x08, 0xD5, 0xC9, 0xC8 };
        byte[] buf = new byte[512];
        foreach (byte cmd in cmds)
        {
            byte[] pkt = NewCmd(cmd);
            send(s, pkt, pkt.Length, 0);
            Thread.Sleep(300);
            int n = recv(s, buf, buf.Length, 0);
            Console.WriteLine("CMD " + cmd.ToString("X2") + " => " + (n > 0 ? Hex(buf, n) : ("none " + WSAGetLastError())));
        }
        closesocket(s);
        return 0;
    }
}
