using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace RideToWoW
{
    internal sealed class XboxOutput : IOutput
    {
        private static readonly Guid BusInterface = new Guid("96e42b22-f5e9-42f8-b043-ed0f932f014f");
        private const uint Plug = (0x2aU << 16) | (2U << 14) | (0x801U << 2);
        private const uint Unplug = Plug + 4;
        private const uint CheckVersion = Plug + 8;
        private const uint Submit = Plug + 0x201 * 4;

        [StructLayout(LayoutKind.Sequential)]
        private struct DeviceInterface
        {
            internal uint Size;
            internal Guid Class;
            internal uint Flags;
            internal IntPtr Reserved;
        }

        [DllImport("setupapi.dll", EntryPoint = "SetupDiGetClassDevsW", SetLastError = true)]
        private static extern IntPtr DeviceSet(ref Guid guid, IntPtr enumerator, IntPtr parent, uint flags);
        [DllImport("setupapi.dll", EntryPoint = "SetupDiEnumDeviceInterfaces", SetLastError = true)]
        private static extern bool EnumInterface(IntPtr set, IntPtr info, ref Guid guid, uint index, ref DeviceInterface item);
        [DllImport("setupapi.dll", EntryPoint = "SetupDiGetDeviceInterfaceDetailW", SetLastError = true)]
        private static extern bool InterfaceDetail(IntPtr set, ref DeviceInterface item, IntPtr detail, uint size, out uint required, IntPtr info);
        [DllImport("setupapi.dll", EntryPoint = "SetupDiDestroyDeviceInfoList")]
        private static extern bool DestroySet(IntPtr set);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFile(string path, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool DeviceIoControl(SafeFileHandle bus, uint code, byte[] input, int size, IntPtr output,
            int outputSize, out uint received, IntPtr overlapped);

        private Settings settings;
        private readonly SafeFileHandle bus;
        private uint slot;
        private byte[] previous;

        internal XboxOutput(Settings settings)
        {
            this.settings = settings;
            bus = OpenBus();
            try
            {
                if (!Call(CheckVersion, Packet(8, 1))) throw Failure("The ViGEmBus version was rejected");
                for (uint index = 1; index <= 16; index++)
                {
                    var plug = Packet(16, index);
                    Put(plug, 12, 0x045E);
                    Put(plug, 14, 0x028E);
                    if (Call(Plug, plug)) { slot = index; break; }
                }
                if (slot == 0) throw Failure("Could not create the Xbox controller");
            }
            catch { bus.Dispose(); throw; }
        }

        internal void UpdateSettings(Settings value) { settings = value; }

        private static SafeFileHandle OpenBus()
        {
            var guid = BusInterface;
            IntPtr set = DeviceSet(ref guid, IntPtr.Zero, IntPtr.Zero, 0x12);
            if (set == new IntPtr(-1)) throw Failure("Could not find ViGEmBus");
            try
            {
                var item = new DeviceInterface { Size = (uint)Marshal.SizeOf(typeof(DeviceInterface)) };
                for (uint i = 0; EnumInterface(set, IntPtr.Zero, ref guid, i, ref item); i++)
                {
                    uint size;
                    InterfaceDetail(set, ref item, IntPtr.Zero, 0, out size, IntPtr.Zero);
                    if (size == 0) continue;
                    IntPtr buffer = Marshal.AllocHGlobal((int)size);
                    try
                    {
                        Marshal.WriteInt32(buffer, IntPtr.Size == 8 ? 8 : 6);
                        if (!InterfaceDetail(set, ref item, buffer, size, out size, IntPtr.Zero)) continue;
                        var path = Marshal.PtrToStringUni(IntPtr.Add(buffer, 4));
                        var handle = CreateFile(path, 0xC0000000, 3, IntPtr.Zero, 3, 0x80, IntPtr.Zero);
                        if (!handle.IsInvalid) return handle;
                        handle.Dispose();
                    }
                    finally { Marshal.FreeHGlobal(buffer); }
                }
                throw new InvalidOperationException("Xbox mode requires ViGEmBus. Use keyboard mode or install the official driver.");
            }
            finally { DestroySet(set); }
        }

        public void Apply(RideState state)
        {
            var report = Report(state, slot, settings);
            if (previous != null && SameControls(previous, report)) return;
            if (!Call(Submit, report))
            {
                int error = Marshal.GetLastWin32Error();
                // Windows may still be enumerating the virtual controller after it was plugged in.
                if (previous == null && (error == 2 || error == 21 || error == 1167 || error == 5)) return;
                throw new InvalidOperationException("The Xbox controller did not respond. " + new Win32Exception(error).Message);
            }
            previous = report;
        }

        internal static byte[] Report(RideState state, uint slot, Settings settings)
        {
            bool layer = state.Has(RideButton.LB);
            double x = (state.Has(RideButton.Right) ? 1 : 0) - (state.Has(RideButton.Left) ? 1 : 0);
            double y = (state.Has(RideButton.Up) ? 1 : 0) - (state.Has(RideButton.Down) ? 1 : 0);
            double movement = x != 0 && y != 0 ? 23170 : 32767;
            double camera = KeyboardOutput.PaddleStrength(state.RightPaddle) - KeyboardOutput.PaddleStrength(state.LeftPaddle);
            // Cover XInput's stick dead zone while preserving fine pressure control.
            double aim = camera == 0 ? 0 : Math.Sign(camera) * (7900 + Math.Abs(camera) * 24867);
            int buttons = 0;
            if (state.Has(RideButton.B)) buttons |= 0x1000;
            if (state.Has(RideButton.A)) buttons |= 0x2000;
            if (state.Has(RideButton.Z)) buttons |= 0x4000;
            if (state.Has(RideButton.Y)) buttons |= layer ? 0x0020 : 0x8000;
            if (state.Has(RideButton.LS2)) buttons |= 0x0100;
            if (state.Has(RideButton.RS2)) buttons |= 0x0200;
            if (state.Has(RideButton.RB)) buttons |= 0x0010;
            if (layer)
            {
                if (y > 0) buttons |= 1;
                if (y < 0) buttons |= 2;
                if (x < 0) buttons |= 4;
                if (x > 0) buttons |= 8;
            }
            var report = Packet(20, slot);
            Put(report, 8, buttons);
            report[10] = state.Has(RideButton.LS1) ? (byte)255 : (byte)0;
            report[11] = state.Has(RideButton.RS1) ? (byte)255 : (byte)0;
            Put(report, 12, layer ? 0 : (int)(x * movement));
            Put(report, 14, layer ? 0 : (int)(y * movement));
            Put(report, 16, layer ? 0 : (int)aim);
            Put(report, 18, layer ? (int)(aim * (settings.InvertPitch ? 1 : -1)) : 0);
            return report;
        }

        private static bool SameControls(byte[] a, byte[] b)
        {
            for (int i = 8; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        private static byte[] Packet(int length, uint number)
        {
            var packet = new byte[length];
            packet[0] = (byte)length;
            Buffer.BlockCopy(BitConverter.GetBytes(number), 0, packet, 4, 4);
            return packet;
        }

        private static void Put(byte[] bytes, int position, int value)
        {
            bytes[position] = unchecked((byte)value);
            bytes[position + 1] = unchecked((byte)(value >> 8));
        }

        private bool Call(uint code, byte[] packet)
        {
            uint received;
            return DeviceIoControl(bus, code, packet, packet.Length, IntPtr.Zero, 0, out received, IntPtr.Zero);
        }

        private static Exception Failure(string message)
        {
            return new InvalidOperationException(message + ". " + new Win32Exception(Marshal.GetLastWin32Error()).Message);
        }

        public void Release() { if (previous != null) Apply(new RideState()); }
        public void Tick(double seconds) { }

        public void Dispose()
        {
            try { if (slot != 0) Call(Unplug, Packet(8, slot)); }
            finally { bus.Dispose(); }
        }
    }
}
