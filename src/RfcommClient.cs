using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace EdifierControl
{
    internal sealed class RfcommClient : IDisposable
    {
        readonly object _sync = new object();
        IntPtr _socket = IntPtr.Zero;
        Thread _reader;
        volatile bool _running;
        readonly List<byte> _rx = new List<byte>();

        public event Action<EdifierPacket> PacketReceived;
        public event Action<string> Disconnected;
        public event Action<string> Log;

        public bool IsConnected
        {
            get { return _socket != IntPtr.Zero && _running; }
        }

        static bool _wsaReady;

        static void EnsureWsa()
        {
            if (_wsaReady) return;
            IntPtr data = Marshal.AllocHGlobal(512);
            int rc = NativeMethods.WSAStartup(0x0202, data);
            Marshal.FreeHGlobal(data);
            if (rc != 0)
                throw new InvalidOperationException(Loc.F("WinsockFail", rc));
            _wsaReady = true;
        }

        public void Connect(string mac)
        {
            Disconnect();
            EnsureWsa();
            ulong address = NativeMethods.ParseMac(mac);
            if (address == 0)
                throw new ArgumentException(Loc.T("BadMac"));

            IntPtr sock = NativeMethods.socket(NativeMethods.AF_BTH, NativeMethods.SOCK_STREAM, NativeMethods.BTHPROTO_RFCOMM);
            if (sock == IntPtr.Zero || sock == new IntPtr(-1))
                throw new InvalidOperationException(Loc.F("SocketFail", NativeMethods.WSAGetLastError()));

            int timeout = 800;
            NativeMethods.setsockopt(sock, NativeMethods.SOL_SOCKET, NativeMethods.SO_RCVTIMEO, ref timeout, 4);
            int sendTimeout = 4000;
            NativeMethods.setsockopt(sock, NativeMethods.SOL_SOCKET, NativeMethods.SO_SNDTIMEO, ref sendTimeout, 4);

            var addr = new NativeMethods.SOCKADDR_BTH();
            addr.addressFamily = NativeMethods.AF_BTH;
            addr.btAddr = address;
            addr.serviceClassId = NativeMethods.EdifierRfcomm;
            addr.port = 0;
            int size = Marshal.SizeOf(typeof(NativeMethods.SOCKADDR_BTH));
            IntPtr ptr = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(addr, ptr, false);
                int rc = NativeMethods.connect(sock, ptr, size);
                if (rc != 0)
                {
                    int err = NativeMethods.WSAGetLastError();
                    NativeMethods.closesocket(sock);
                    throw new InvalidOperationException(Loc.F("RfcommFail", err));
                }
            }
            finally
            {
                Marshal.FreeHGlobal(ptr);
            }

            _socket = sock;
            _running = true;
            _rx.Clear();
            _reader = new Thread(ReadLoop);
            _reader.IsBackground = true;
            _reader.Name = "EdifierRfcomm";
            _reader.Start();
            WriteLog(Loc.F("RfcommOk", mac));
        }

        public void Send(byte[] packet)
        {
            IntPtr sock = _socket;
            if (sock == IntPtr.Zero || packet == null) return;
            lock (_sync)
            {
                int sent = NativeMethods.send(sock, packet, packet.Length, 0);
                if (sent != packet.Length)
                    WriteLog(Loc.F("SendFail", NativeMethods.WSAGetLastError()));
            }
        }

        void ReadLoop()
        {
            byte[] buf = new byte[1024];
            while (_running)
            {
                IntPtr sock = _socket;
                if (sock == IntPtr.Zero) break;
                int n = NativeMethods.recv(sock, buf, buf.Length, 0);
                if (!_running) break;
                if (n > 0)
                {
                    for (int i = 0; i < n; i++)
                        _rx.Add(buf[i]);
                    DrainPackets();
                    continue;
                }
                int err = NativeMethods.WSAGetLastError();
                if (n < 0 && err == NativeMethods.WSAETIMEDOUT)
                    continue;
                _running = false;
                Action<string> handler = Disconnected;
                if (handler != null)
                    handler(n == 0 ? Loc.T("PeerClosed") : Loc.F("LinkLost", err));
                break;
            }
        }

        void DrainPackets()
        {
            while (_rx.Count > 0)
            {
                int len = EdifierProtocol.PacketLength(_rx);
                if (len == 0) return;
                if (len < 0)
                {
                    _rx.RemoveAt(0);
                    continue;
                }
                if (_rx.Count < len) return;
                byte[] raw = _rx.GetRange(0, len).ToArray();
                _rx.RemoveRange(0, len);
                EdifierPacket packet = EdifierProtocol.Parse(raw);
                if (packet == null) continue;
                Action<EdifierPacket> handler = PacketReceived;
                if (handler != null) handler(packet);
            }
        }

        public void Disconnect()
        {
            _running = false;
            IntPtr sock = _socket;
            _socket = IntPtr.Zero;
            if (sock != IntPtr.Zero)
            {
                NativeMethods.shutdown(sock, 2);
                NativeMethods.closesocket(sock);
            }
            Thread reader = _reader;
            _reader = null;
            if (reader != null && reader.IsAlive && reader != Thread.CurrentThread)
                reader.Join(1000);
            _rx.Clear();
        }

        void WriteLog(string text)
        {
            Action<string> handler = Log;
            if (handler != null) handler(text);
        }

        public void Dispose()
        {
            Disconnect();
        }
    }
}
