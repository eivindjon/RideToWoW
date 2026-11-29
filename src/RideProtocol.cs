using System;

namespace RideToWoW
{
    [Flags]
    internal enum RideButton : uint
    {
        Left = 1, Up = 2, Right = 4, Down = 8,
        A = 0x10, B = 0x20, Y = 0x40, Z = 0x100,
        LS1 = 0x200, LS2 = 0x400, LB = 0x800, PowerLeft = 0x1000,
        RS1 = 0x2000, RS2 = 0x4000, RB = 0x10000, PowerRight = 0x20000,
        LeftPaddle = 0x40000, RightPaddle = 0x80000
    }

    internal struct RideState
    {
        internal RideButton Buttons;
        internal int LeftPaddle;
        internal int RightPaddle;

        internal RideButton DigitalButtons(RideButton previous)
        {
            const int pressThreshold = 35;
            const int releaseThreshold = 22;
            var result = Buttons;
            if (Math.Abs(LeftPaddle) >= ((previous & RideButton.LeftPaddle) != 0 ? releaseThreshold : pressThreshold))
                result |= RideButton.LeftPaddle;
            if (Math.Abs(RightPaddle) >= ((previous & RideButton.RightPaddle) != 0 ? releaseThreshold : pressThreshold))
                result |= RideButton.RightPaddle;
            return result;
        }
    }

    internal static class RideProtocol
    {
        internal static readonly Guid CurrentService = new Guid("0000fc82-0000-1000-8000-00805f9b34fb");
        internal static readonly Guid LegacyService = Characteristic(1);
        internal static Guid Characteristic(int number)
        {
            return new Guid(number.ToString("x8") + "-19ca-4651-86e5-fa29dcdd09d1");
        }

        internal static bool Parse(byte[] packet, bool currentMap, out RideState state)
        {
            state = new RideState();
            if (packet.Length < 2 || packet[0] != 0x23) return false;
            try
            {
                var reader = new Fields(packet, 1, packet.Length);
                bool hasButtons = false;
                RideState decoded = new RideState();
                while (reader.More)
                {
                    uint tag = reader.Varint();
                    if (tag == 8)
                    {
                        uint bits = ~reader.Varint();
                        decoded.Buttons = (RideButton)(currentMap
                            ? (bits & 0x7F) | ((bits & 0x0F80) << 1) | ((bits & 0x3000) << 1) | ((bits & 0xC000) << 2)
                            : bits & 0x37F7F);
                        hasButtons = true;
                    }
                    else if (tag == 18)
                    {
                        Fields group = reader.Message();
                        // Some captures use a repeated group, others send a lever record directly.
                        if (group.More && (group.Bytes[group.Position] == 8 || group.Bytes[group.Position] == 16))
                            ReadPaddle(group, ref decoded);
                        else
                            while (group.More)
                            {
                                uint record = group.Varint();
                                if (record == 10) ReadPaddle(group.Message(), ref decoded);
                                else group.Skip(record);
                            }
                    }
                    else if (tag == 26) ReadPaddle(reader.Message(), ref decoded);
                    else reader.Skip(tag);
                }
                if (!hasButtons) return false;
                state = decoded;
                return true;
            }
            catch (FormatException) { return false; }
        }

        private static void ReadPaddle(Fields fields, ref RideState state)
        {
            uint id = 0, value = 0;
            while (fields.More)
            {
                uint tag = fields.Varint();
                if (tag == 8) id = fields.Varint();
                else if (tag == 16) value = fields.Varint();
                else fields.Skip(tag);
            }
            int signed = (int)(value >> 1) ^ -(int)(value & 1);
            signed = Math.Max(-100, Math.Min(100, signed));
            if (id == 0) state.LeftPaddle = signed;
            if (id == 1) state.RightPaddle = signed;
        }

        private sealed class Fields
        {
            internal readonly byte[] Bytes;
            internal int Position;
            private readonly int end;
            internal bool More { get { return Position < end; } }

            internal Fields(byte[] bytes, int start, int limit) { Bytes = bytes; Position = start; end = limit; }

            internal uint Varint()
            {
                uint value = 0;
                for (int shift = 0; shift <= 28 && More; shift += 7)
                {
                    uint next = Bytes[Position++];
                    if (shift == 28 && next > 15) break;
                    value |= (next & 127) << shift;
                    if ((next & 128) == 0) return value;
                }
                throw new FormatException();
            }

            internal Fields Message()
            {
                uint length = Varint();
                if (length > end - Position) throw new FormatException();
                var slice = new Fields(Bytes, Position, Position + (int)length);
                Position += (int)length;
                return slice;
            }

            internal void Skip(uint tag)
            {
                if (tag < 8) throw new FormatException();
                switch (tag & 7)
                {
                    case 0: Varint(); return;
                    case 1: Advance(8); return;
                    case 2: Advance(Varint()); return;
                    case 5: Advance(4); return;
                    default: throw new FormatException();
                }
            }

            private void Advance(uint count)
            {
                if (count > end - Position) throw new FormatException();
                Position += (int)count;
            }
        }
    }
}
