using System;
using System.Collections.Generic;
using System.Text;

namespace EdifierControl
{
    internal sealed class EdifierPacket
    {
        public byte Command;
        public byte Status;
        public byte[] Payload;
        public byte[] Raw;
    }

    internal static class EdifierProtocol
    {
        public const byte AncOff = 0xA0;
        public const byte AncAmbient = 0xA1;
        public const byte AncStrong = 0xA4;
        public const byte AncWind = 0xA6;
        public const byte AncMedium = 0xA7;

        public const byte ModeGame = 0xA4;
        public const byte ModeMusic = 0xA5;
        public const byte ModeSpatial = 0xA7;

        public const byte EqCustom = 0xA0;
        public const byte EqTreble = 0xA1;
        public const byte EqDynamic = 0xA4;
        public const byte EqEdifier = 0xA5;
        public const byte EqBass = 0xA6;
        public const byte EqVocal = 0xA7;

        static readonly byte[] AmbientOffset = { 4, 1, 0, 3, 2, 13, 12 };

        public static byte[] Build(byte command, byte[] payload)
        {
            if (payload == null) payload = new byte[0];
            byte[] packet = new byte[6 + payload.Length];
            packet[0] = 0xAA;
            packet[1] = 0xEC;
            packet[2] = command;
            packet[3] = 0x00;
            packet[4] = (byte)payload.Length;
            if (payload.Length > 0)
                Buffer.BlockCopy(payload, 0, packet, 5, payload.Length);
            int sum = 0;
            for (int i = 0; i < packet.Length - 1; i++)
                sum += packet[i];
            packet[packet.Length - 1] = (byte)sum;
            return packet;
        }

        public static byte[] Query(byte command)
        {
            return Build(command, null);
        }

        public static byte[] SetAnc(byte mode)
        {
            return Build(0xC1, new byte[] { 0xB5, mode });
        }

        public static byte[] SetAmbientLevel(int level)
        {
            if (level < -3) level = -3;
            if (level > 3) level = 3;
            byte offset = AmbientOffset[level + 3];
            return Build(0xC1, new byte[] { 0xB5, AncAmbient, (byte)(0xA0 + offset) });
        }

        public static byte[] SetAudioMode(byte mode)
        {
            return Build(0x09, new byte[] { mode });
        }

        public static byte[] SetEq(byte mode)
        {
            return Build(0xC4, new byte[] { mode });
        }

        public static byte[] SetName(string name)
        {
            byte[] raw = Encoding.UTF8.GetBytes(name ?? "");
            for (int i = 0; i < raw.Length; i++)
                raw[i] ^= 0xA5;
            return Build(0xCA, raw);
        }

        public static int PacketLength(List<byte> buffer)
        {
            if (buffer.Count < 2) return 0;
            byte head = buffer[0];
            if (head != 0xBB && head != 0xCC)
                return -1;
            if (buffer[1] == 0xEC)
            {
                if (buffer.Count < 6) return 0;
                int dataLen = buffer[4];
                return 6 + dataLen;
            }
            int oldLen = buffer[1] + 4;
            return oldLen;
        }

        public static EdifierPacket Parse(byte[] data)
        {
            if (data == null || data.Length < 6) return null;
            if (data[1] == 0xEC)
            {
                int sum = 0;
                for (int i = 0; i < data.Length - 1; i++)
                    sum += data[i];
                if ((byte)sum != data[data.Length - 1])
                    return null;
                int payloadLen = data[4];
                if (data.Length < 6 + payloadLen) return null;
                byte[] payload = new byte[payloadLen];
                if (payloadLen > 0)
                    Buffer.BlockCopy(data, 5, payload, 0, payloadLen);
                return new EdifierPacket
                {
                    Command = data[2],
                    Status = data[3],
                    Payload = payload,
                    Raw = data
                };
            }
            return null;
        }

        public static string DecodeXorText(byte[] payload)
        {
            if (payload == null || payload.Length == 0) return "";
            byte[] copy = new byte[payload.Length];
            for (int i = 0; i < payload.Length; i++)
                copy[i] = (byte)(payload[i] ^ 0xA5);
            return Encoding.UTF8.GetString(copy).TrimEnd('\0');
        }

        public static int DecodeBattery(byte[] payload)
        {
            if (payload == null || payload.Length == 0) return -1;
            int value = payload[0] ^ 0xA5;
            if (value < 0) value = 0;
            if (value > 100) value = 100;
            return value;
        }

        public static string DecodeFirmware(byte[] payload)
        {
            if (payload == null || payload.Length < 3) return "";
            int major = payload[0] ^ 0xA5;
            int minor = payload[1] ^ 0xA5;
            int patch = payload[2] ^ 0xA5;
            return major + "." + minor + "." + patch;
        }

        public static int DecodeAmbientLevel(byte encoded)
        {
            int off = encoded - 0xA0;
            switch (off)
            {
                case 0: return -1;
                case 1: return -2;
                case 2: return 1;
                case 3: return 0;
                case 4: return -3;
                case 12: return 3;
                case 13: return 2;
                default: return 0;
            }
        }

        public static string AncName(byte mode)
        {
            switch (mode)
            {
                case AncOff: return Loc.T("AncOff");
                case AncAmbient: return Loc.T("AncAmbient");
                case AncStrong: return Loc.T("AncStrong");
                case AncWind: return Loc.T("AncWind");
                case AncMedium: return Loc.T("AncMedium");
                default: return "0x" + mode.ToString("X2");
            }
        }

        public static string AudioModeName(byte mode)
        {
            switch (mode)
            {
                case ModeGame: return Loc.T("Games");
                case ModeMusic: return Loc.T("Music");
                case ModeSpatial: return Loc.T("Spatial");
                default: return "0x" + mode.ToString("X2");
            }
        }

        public static string EqName(byte mode)
        {
            switch (mode)
            {
                case EqEdifier: return "EDIFIER";
                case EqDynamic: return "Dynamic";
                case EqVocal: return "Vocal";
                case EqBass: return "Bass Boost";
                case EqTreble: return "Treble";
                case EqCustom: return "Custom";
                default: return "0x" + mode.ToString("X2");
            }
        }
    }
}
