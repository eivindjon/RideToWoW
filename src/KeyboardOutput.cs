using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace RideToWoW
{
    internal interface IOutput : IDisposable
    {
        void Apply(RideState state);
        void Tick(double seconds);
        void Release();
    }

    internal sealed class KeyBinding
    {
        internal const Keys WheelUp = (Keys)0x1001;
        internal const Keys WheelDown = (Keys)0x1002;

        private static readonly Dictionary<string, Keys> Aliases = new Dictionary<string, Keys>(StringComparer.OrdinalIgnoreCase)
        {
            { "Space", Keys.Space }, { "Ctrl", Keys.LControlKey }, { "Shift", Keys.LShiftKey }, { "Alt", Keys.LMenu },
            { "Esc", Keys.Escape }, { "Enter", Keys.Return }, { "Minus", Keys.OemMinus },
            { "Mouse3", Keys.MButton }, { "Mouse4", Keys.XButton1 }, { "Mouse5", Keys.XButton2 },
            { "WheelUp", WheelUp }, { "WheelDown", WheelDown }
        };

        internal readonly Keys[] KeysInOrder;
        internal KeyBinding(Keys[] keys) { KeysInOrder = keys; }

        internal static KeyBinding Parse(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return new KeyBinding(new Keys[0]);
            var keys = new List<Keys>();
            foreach (string raw in text.Split('+'))
            {
                string part = raw.Trim();
                Keys key;
                if (part.Length == 1 && part[0] >= '0' && part[0] <= '9') key = Keys.D0 + (part[0] - '0');
                else if (!Aliases.TryGetValue(part, out key) && (part.Length == 0 || !char.IsLetter(part[0]) ||
                    !Enum.TryParse(part, true, out key) || !Enum.IsDefined(typeof(Keys), key))) throw Invalid(text);
                if (key == Keys.ShiftKey) key = Keys.LShiftKey;
                if (key == Keys.ControlKey) key = Keys.LControlKey;
                if (key == Keys.Menu) key = Keys.LMenu;
                if (!Supported(key) || keys.Contains(key)) throw Invalid(text);
                if (keys.Any(value => !Modifier(value))) throw Invalid(text);
                keys.Add(key);
            }
            return new KeyBinding(keys.ToArray());
        }

        internal static bool Modifier(Keys key)
        {
            return key == Keys.LShiftKey || key == Keys.RShiftKey || key == Keys.LControlKey ||
                key == Keys.RControlKey || key == Keys.LMenu || key == Keys.RMenu;
        }

        internal static bool Supported(Keys key)
        {
            return key == Keys.MButton || key == Keys.XButton1 || key == Keys.XButton2 || key == WheelUp || key == WheelDown ||
                ((int)key >= 8 && (int)key <= 254 && Enum.IsDefined(typeof(Keys), key));
        }

        internal static string Capture(Keys key, Keys modifiers)
        {
            var parts = new List<string>();
            if ((modifiers & Keys.Control) != 0 && key != Keys.LControlKey && key != Keys.RControlKey) parts.Add("Ctrl");
            if ((modifiers & Keys.Shift) != 0 && key != Keys.LShiftKey && key != Keys.RShiftKey) parts.Add("Shift");
            if ((modifiers & Keys.Alt) != 0 && key != Keys.LMenu && key != Keys.RMenu) parts.Add("Alt");
            parts.Add(Name(key));
            return string.Join("+", parts);
        }

        private static string Name(Keys key)
        {
            if (key >= Keys.D0 && key <= Keys.D9) return ((int)(key - Keys.D0)).ToString();
            switch (key)
            {
                case Keys.Escape: return "Esc";
                case Keys.Return: return "Enter";
                case Keys.LShiftKey: return "Shift";
                case Keys.LControlKey: return "Ctrl";
                case Keys.LMenu: return "Alt";
                case Keys.MButton: return "Mouse3";
                case Keys.XButton1: return "Mouse4";
                case Keys.XButton2: return "Mouse5";
                case WheelUp: return "WheelUp";
                case WheelDown: return "WheelDown";
                default: return key.ToString();
            }
        }

        internal static string Display(string text)
        {
            var keys = Parse(text).KeysInOrder;
            return keys.Length == 0 ? "—" : string.Join("+", keys.Select(key =>
            {
                if (key == WheelUp) return "Wheel up";
                if (key == WheelDown) return "Wheel down";
                if (key == Keys.Space) return "Space";
                if (key == Keys.Back) return "Backspace";
                if (key >= Keys.NumPad0 && key <= Keys.NumPad9) return "Num " + (int)(key - Keys.NumPad0);
                if (key.ToString().StartsWith("Oem", StringComparison.Ordinal)) return WindowsInput.LocalKeyName(key);
                return Name(key);
            }));
        }

        private static FormatException Invalid(string text)
        {
            return new FormatException("Invalid key: " + text + ". Try W, 1, F7, or Ctrl+1.");
        }
    }

    internal sealed class BindingRow
    {
        internal readonly RideButton Button;
        internal readonly string Label;
        internal readonly string Normal;
        internal readonly string Layer;

        internal BindingRow(RideButton button, string label, string normal, string layer = null)
        { Button = button; Label = label; Normal = normal; Layer = layer; }
    }

    internal sealed class KeyboardOutput : IOutput
    {
        internal static readonly BindingRow[] Rows =
        {
            new BindingRow(RideButton.Up, "↑  Move forward", "W"),
            new BindingRow(RideButton.Down, "↓  Move backward", "S"),
            new BindingRow(RideButton.Left, "←  Strafe left", "Q"),
            new BindingRow(RideButton.Right, "→  Strafe right", "E"),
            new BindingRow(RideButton.A, "A  Jump", "Space", "9"),
            new BindingRow(RideButton.B, "B  Action bar", "3", "8"),
            new BindingRow(RideButton.Y, "Y  Action bar", "2", "7"),
            new BindingRow(RideButton.Z, "Z  Action bar", "1", "6"),
            new BindingRow(RideButton.LS1, "LS1  Toggle autorun", "F6", "M"),
            new BindingRow(RideButton.LS2, "LS2  Target next enemy", "Tab", "Shift+Tab"),
            new BindingRow(RideButton.RS1, "RS1  Action bar", "4", "0"),
            new BindingRow(RideButton.RS2, "RS2  Action bar", "5", "Minus"),
            new BindingRow(RideButton.RB, "Right Drop  Interact", "F7", "Escape"),
            new BindingRow(RideButton.PowerLeft, "Left power", ""),
            new BindingRow(RideButton.PowerRight, "Right power", ""),
        };

        private readonly WindowsInput windows;
        private readonly Settings settings;
        private readonly Dictionary<RideButton, KeyBinding> held = new Dictionary<RideButton, KeyBinding>();
        private readonly HashSet<Keys> down = new HashSet<Keys>();
        private double x, y, remainderX, remainderY;
        private bool rightMouse;
        private int turnDirection;

        internal KeyboardOutput(Settings settings, WindowsInput windows)
        {
            this.settings = settings;
            this.windows = windows;
        }

        public void Apply(RideState state)
        {
            var buttons = state.Buttons;
            if (state.Has(RideButton.Up) && state.Has(RideButton.Down)) buttons &= ~(RideButton.Up | RideButton.Down);
            if (state.Has(RideButton.Left) && state.Has(RideButton.Right)) buttons &= ~(RideButton.Left | RideButton.Right);
            bool layer = state.Has(RideButton.LB);
            List<Keys> scrolls = null;
            foreach (var row in Rows)
            {
                if ((buttons & row.Button) == 0) held.Remove(row.Button);
                else if (!held.ContainsKey(row.Button))
                {
                    var binding = settings.Binding(row, layer);
                    held.Add(row.Button, binding);
                    var scroll = binding.KeysInOrder.LastOrDefault();
                    if (scroll == KeyBinding.WheelUp || scroll == KeyBinding.WheelDown)
                    {
                        if (scrolls == null) scrolls = new List<Keys>();
                        scrolls.Add(scroll);
                    }
                }
            }
            double camera = PaddleStrength(state.RightPaddle) - PaddleStrength(state.LeftPaddle);
            var desired = new HashSet<Keys>(held.Values.SelectMany(binding => binding.KeysInOrder)
                .Where(key => key != KeyBinding.WheelUp && key != KeyBinding.WheelDown));
            if (settings.KeyboardTurn && !layer)
            {
                // Hysteresis keeps light pressure around the threshold from flickering the key.
                double threshold = Math.Sign(camera) == turnDirection ? 0.08 : 0.15;
                turnDirection = Math.Abs(camera) >= threshold ? Math.Sign(camera) : 0;
                if (turnDirection != 0) desired.Add(turnDirection < 0 ? Keys.A : Keys.D);
            }
            else turnDirection = 0;
            SetKeys(desired);
            if (scrolls != null)
                foreach (var scroll in scrolls) windows.Key(scroll, true);
            x = layer || settings.KeyboardTurn ? 0 : camera;
            y = layer ? camera * (settings.InvertPitch ? -1 : 1) : 0;
            if (x == 0 && y == 0) EndLook();
        }

        internal static double PaddleStrength(int value)
        {
            double pressure = Math.Max(0, Math.Min(1, (Math.Abs(value) - 8) / 92.0));
            return Math.Pow(pressure, 1.45);
        }

        public void Tick(double seconds)
        {
            if (x == 0 && y == 0) return;
            if (!rightMouse && !windows.RightMouseDown)
            {
                windows.MouseButton(true);
                rightMouse = true;
            }
            double speed = settings.CameraSpeed;
            remainderX += x * speed * seconds;
            remainderY += y * speed * 0.75 * seconds;
            int dx = (int)remainderX, dy = (int)remainderY;
            if (dx == 0 && dy == 0) return;
            windows.Move(dx, dy);
            remainderX -= dx;
            remainderY -= dy;
        }

        private void SetKeys(HashSet<Keys> desired)
        {
            foreach (Keys key in down.Except(desired).OrderBy(KeyBinding.Modifier).ToArray())
            {
                windows.Key(key, false);
                down.Remove(key);
            }
            foreach (Keys key in desired.Except(down).OrderByDescending(KeyBinding.Modifier).ToArray())
            {
                windows.Key(key, true);
                down.Add(key);
            }
        }

        private void EndLook()
        {
            if (rightMouse) windows.MouseButton(false);
            rightMouse = false;
            remainderX = remainderY = 0;
        }

        public void Release()
        {
            x = y = 0;
            turnDirection = 0;
            EndLook();
            held.Clear();
            SetKeys(new HashSet<Keys>());
        }

        public void Dispose() { Release(); }
    }

    internal class WindowsInput
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct MouseData { public int X, Y; public uint Data, Flags, Time; public IntPtr Extra; }
        [StructLayout(LayoutKind.Sequential)]
        private struct KeyData { public ushort Key, Scan; public uint Flags, Time; public IntPtr Extra; }
        [StructLayout(LayoutKind.Explicit)]
        private struct InputData
        {
            [FieldOffset(0)] public MouseData Mouse;
            [FieldOffset(0)] public KeyData Key;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct NativeInput { public uint Type; public InputData Data; }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint count, ref NativeInput input, int size);
        [DllImport("user32.dll")]
        private static extern uint MapVirtualKey(uint code, uint mapType);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetKeyNameText(int lParam, StringBuilder name, int size);
        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int key);

        internal virtual bool RightMouseDown { get { return GetAsyncKeyState(2) < 0; } }

        internal virtual void Key(Keys key, bool pressed)
        {
            if (key == KeyBinding.WheelUp || key == KeyBinding.WheelDown)
            {
                if (pressed) Mouse(0, 0, 0x0800, key == KeyBinding.WheelUp ? 120 : -120);
                return;
            }
            if (key == Keys.MButton)
            {
                Mouse(0, 0, pressed ? 0x0020u : 0x0040u);
                return;
            }
            if (key == Keys.XButton1 || key == Keys.XButton2)
            {
                Mouse(0, 0, pressed ? 0x0080u : 0x0100u, key == Keys.XButton1 ? 1 : 2);
                return;
            }
            uint scan = MapVirtualKey((uint)key, 4);
            var data = new KeyData { Scan = (ushort)(scan & 255), Flags = 8 };
            if (scan == 0) { data.Key = (ushort)key; data.Flags = 0; }
            if ((scan >> 8) == 0xE0) data.Flags |= 1;
            if (!pressed) data.Flags |= 2;
            Send(new NativeInput { Type = 1, Data = new InputData { Key = data } });
        }

        internal virtual void MouseButton(bool pressed) { Mouse(0, 0, pressed ? 0x0008u : 0x0010u); }
        internal virtual void Move(int x, int y) { Mouse(x, y, 0x2001); }

        internal static string LocalKeyName(Keys key)
        {
            uint scan = MapVirtualKey((uint)key, 4);
            var text = new StringBuilder(32);
            int parameter = (int)((scan & 255) << 16) | ((scan >> 8) == 0xE0 ? 1 << 24 : 0);
            return GetKeyNameText(parameter, text, text.Capacity) > 0 ? text.ToString() : key.ToString();
        }

        private static void Mouse(int x, int y, uint flags, int data = 0)
        {
            Send(new NativeInput { Data = new InputData { Mouse = new MouseData { X = x, Y = y, Flags = flags, Data = unchecked((uint)data) } } });
        }

        private static void Send(NativeInput input)
        {
            if (SendInput(1, ref input, Marshal.SizeOf(typeof(NativeInput))) != 1)
                throw new InvalidOperationException("Windows rejected the input. Run WoW without administrator privileges.");
        }
    }
}
