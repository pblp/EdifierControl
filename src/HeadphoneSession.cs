using System;
using System.Threading;

namespace EdifierControl
{
    internal sealed class HeadphoneState
    {
        public int Battery = -1;
        public string Firmware = "";
        public string Name = "";
        public string Mac = "";
        public byte Anc = 0xFF;
        public int AmbientLevel;
        public byte AudioMode = 0xFF;
        public byte Eq = 0xFF;
        public string Track = "";
        public string Artist = "";
        public bool Playing;
    }

    internal sealed class HeadphoneSession : IDisposable
    {
        readonly RfcommClient _client = new RfcommClient();
        readonly object _stateLock = new object();
        public HeadphoneState State = new HeadphoneState();
        public event Action StateChanged;
        public event Action<string> Log;
        public event Action Disconnected;

        public bool IsConnected { get { return _client.IsConnected; } }

        public HeadphoneSession()
        {
            _client.PacketReceived += OnPacket;
            _client.Log += ForwardLog;
            _client.Disconnected += OnDisconnected;
        }

        public void Connect(string mac)
        {
            State.Mac = mac;
            _client.Connect(mac);
            Refresh();
        }

        public void Disconnect()
        {
            _client.Disconnect();
        }

        public void Refresh()
        {
            Send(EdifierProtocol.Query(0xD0));
            Thread.Sleep(80);
            Send(EdifierProtocol.Query(0xC6));
            Thread.Sleep(80);
            Send(EdifierProtocol.Query(0xCC));
            Thread.Sleep(80);
            Send(EdifierProtocol.Query(0x08));
            Thread.Sleep(80);
            Send(EdifierProtocol.Query(0xD5));
            Thread.Sleep(80);
            Send(EdifierProtocol.Query(0xC9));
            Thread.Sleep(80);
            Send(EdifierProtocol.Query(0xC8));
        }

        public void SetAnc(byte mode) { Send(EdifierProtocol.SetAnc(mode)); }
        public void SetAmbient(int level) { Send(EdifierProtocol.SetAmbientLevel(level)); }
        public void SetAudioMode(byte mode) { Send(EdifierProtocol.SetAudioMode(mode)); }
        public void SetEq(byte mode) { Send(EdifierProtocol.SetEq(mode)); }
        public void SetName(string name) { Send(EdifierProtocol.SetName(name)); }
        public void PowerOff() { Send(EdifierProtocol.Query(0xCE)); }
        public void DisconnectDevice() { Send(EdifierProtocol.Query(0xCD)); }
        public void Repair() { Send(EdifierProtocol.Query(0xCF)); }
        public void FactoryReset() { Send(EdifierProtocol.Query(0x07)); }
        public void SendRaw(byte[] packet) { Send(packet); }

        void Send(byte[] packet)
        {
            _client.Send(packet);
        }

        void OnPacket(EdifierPacket packet)
        {
            lock (_stateLock)
            {
                switch (packet.Command)
                {
                    case 0xD0:
                        State.Battery = EdifierProtocol.DecodeBattery(packet.Payload);
                        break;
                    case 0xC6:
                        State.Firmware = EdifierProtocol.DecodeFirmware(packet.Payload);
                        break;
                    case 0xCC:
                        if (packet.Payload.Length >= 2 && packet.Payload[0] == 0xB5)
                        {
                            State.Anc = packet.Payload[1];
                            if (packet.Payload.Length >= 3 && packet.Payload[1] == EdifierProtocol.AncAmbient)
                                State.AmbientLevel = EdifierProtocol.DecodeAmbientLevel(packet.Payload[2]);
                        }
                        break;
                    case 0xC1:
                        Send(EdifierProtocol.Query(0xCC));
                        break;
                    case 0x08:
                    case 0x09:
                        if (packet.Payload.Length >= 1)
                            State.AudioMode = packet.Payload[0];
                        break;
                    case 0xD5:
                    case 0xC4:
                        if (packet.Payload.Length >= 1)
                            State.Eq = packet.Payload[0];
                        if (packet.Command == 0xC4)
                            Send(EdifierProtocol.Query(0xD5));
                        break;
                    case 0xC9:
                        State.Name = EdifierProtocol.DecodeXorText(packet.Payload);
                        break;
                    case 0xC8:
                        if (packet.Payload.Length >= 6)
                        {
                            byte[] mac = new byte[6];
                            for (int i = 0; i < 6; i++)
                                mac[i] = (byte)(packet.Payload[i] ^ 0xA5);
                            State.Mac = string.Format("{0:X2}:{1:X2}:{2:X2}:{3:X2}:{4:X2}:{5:X2}",
                                mac[0], mac[1], mac[2], mac[3], mac[4], mac[5]);
                        }
                        break;
                    case 0x50:
                        DecodeTrack(packet.Payload);
                        break;
                }
            }
            Action changed = StateChanged;
            if (changed != null) changed();
        }

        void DecodeTrack(byte[] payload)
        {
            if (payload == null || payload.Length < 1) return;
            State.Playing = payload[0] == 0xA4;
            if (payload.Length < 3) return;
            int titleLen = payload[1] ^ 0xA5;
            int artistLen = payload[2] ^ 0xA5;
            if (payload.Length < 3 + titleLen + artistLen) return;
            byte[] title = new byte[titleLen];
            byte[] artist = new byte[artistLen];
            Buffer.BlockCopy(payload, 3, title, 0, titleLen);
            Buffer.BlockCopy(payload, 3 + titleLen, artist, 0, artistLen);
            State.Track = EdifierProtocol.DecodeXorText(title);
            State.Artist = EdifierProtocol.DecodeXorText(artist);
        }

        void OnDisconnected(string reason)
        {
            ForwardLog(reason);
            Action handler = Disconnected;
            if (handler != null) handler();
        }

        void ForwardLog(string text)
        {
            Action<string> handler = Log;
            if (handler != null) handler(text);
        }

        public void Dispose()
        {
            _client.Dispose();
        }
    }
}
