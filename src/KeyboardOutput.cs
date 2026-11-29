using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace RideToWoW
{
    internal sealed class KeyBinding
    {
        private static readonly Dictionary<string, Keys> Aliases = new Dictionary<string, Keys>(StringComparer.OrdinalIgnoreCase)
        {
            { "Space", Keys.Space }, { "Ctrl", Keys.LControlKey }, { "Shift", Keys.LShiftKey }, { "Alt", Keys.LMenu },
            { "Esc", Keys.Escape }, { "Enter", Keys.Return }, { "Minus", Keys.OemMinus }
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
            if (keys.Count > 1 && Modifier(keys[keys.Count - 1])) throw Invalid(text);
            return new KeyBinding(keys.ToArray());
        }

        internal static bool Modifier(Keys key)
        {
            return key == Keys.LShiftKey || key == Keys.RShiftKey || key == Keys.LControlKey ||
                key == Keys.RControlKey || key == Keys.LMenu || key == Keys.RMenu;
        }

        internal static bool Supported(Keys key)
        {
            return (int)key >= 8 && (int)key <= 254 && Enum.IsDefined(typeof(Keys), key);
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
                default: return key.ToString();
            }
        }

        internal static string Display(string text)
        {
            var keys = Parse(text).KeysInOrder;
            return keys.Length == 0 ? "—" : string.Join("+", keys.Select(key =>
            {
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

    internal sealed class KeyboardOutput
    {
        internal static readonly BindingRow[] Rows =
        {
            new BindingRow(RideButton.Up, "↑  Move forward", "W"),
            new BindingRow(RideButton.Down, "↓  Move backward", "S"),
            new BindingRow(RideButton.Left, "←  Turn left", "A"),
            new BindingRow(RideButton.Right, "→  Turn right", "D"),
            new BindingRow(RideButton.LeftPaddle, "Left paddle  Turn left", "A"),
            new BindingRow(RideButton.RightPaddle, "Right paddle  Turn right", "D"),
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
        private static readonly Dictionary<RideButton, BindingRow> ByButton = Rows.ToDictionary(row => row.Button);
        private readonly List<Keys> down = new List<Keys>();
        private RideButton previous;
        internal RideButton ActiveButton { get; private set; }
        internal Settings Settings { private get; set; }

        internal KeyboardOutput(Settings settings, WindowsInput windows)
        {
            Settings = settings;
            this.windows = windows;
        }

        internal void Apply(RideButton buttons)
        {
            var pressed = buttons & ~previous & ~RideButton.LB;
            previous = buttons;
            if (ActiveButton != 0 && (buttons & ActiveButton) == 0) ReleaseKeys();
            BindingRow row;
            // Drop only selects a layer. If multiple action buttons rise together, the gesture is ambiguous.
            if (!ByButton.TryGetValue(pressed, out row)) return;
            var binding = Settings.Binding(row, (buttons & RideButton.LB) != 0);
            if (binding.KeysInOrder.Length == 0) return;

            // A new press replaces the current shortcut. Older held buttons never resume on release.
            ReleaseKeys();
            ActiveButton = pressed;
            foreach (var key in binding.KeysInOrder)
            {
                windows.Key(key, true);
                down.Add(key);
            }
        }

        private void ReleaseKeys()
        {
            for (int i = down.Count - 1; i >= 0; i--)
            {
                windows.Key(down[i], false);
                down.RemoveAt(i);
            }
            ActiveButton = 0;
        }

        internal void Release()
        {
            previous = 0;
            ReleaseKeys();
        }
    }

    internal class WindowsInput
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct KeyData { public ushort Key, Scan; public uint Flags, Time; public IntPtr Extra; }
        // Win32 INPUT is 40 bytes on x64, including its native union and padding.
        [StructLayout(LayoutKind.Explicit, Size = 40)]
        private struct NativeInput
        {
            [FieldOffset(0)] public uint Type;
            [FieldOffset(8)] public KeyData Key;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint count, ref NativeInput input, int size);
        [DllImport("user32.dll")]
        private static extern uint MapVirtualKey(uint code, uint mapType);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetKeyNameText(int lParam, StringBuilder name, int size);
        internal virtual void Key(Keys key, bool pressed)
        {
            if (!KeyBinding.Supported(key)) throw new ArgumentOutOfRangeException("key");
            uint scan = MapVirtualKey((uint)key, 4);
            var data = new KeyData { Scan = (ushort)(scan & 255), Flags = 8 };
            if (scan == 0) { data.Key = (ushort)key; data.Flags = 0; }
            if ((scan >> 8) == 0xE0) data.Flags |= 1;
            if (!pressed) data.Flags |= 2;
            var input = new NativeInput { Type = 1, Key = data };
            if (SendInput(1, ref input, Marshal.SizeOf(typeof(NativeInput))) != 1)
                throw new InvalidOperationException("Windows rejected the input. Run WoW without administrator privileges.");
        }

        internal static string LocalKeyName(Keys key)
        {
            uint scan = MapVirtualKey((uint)key, 4);
            var text = new StringBuilder(32);
            int parameter = (int)((scan & 255) << 16) | ((scan >> 8) == 0xE0 ? 1 << 24 : 0);
            return GetKeyNameText(parameter, text, text.Capacity) > 0 ? text.ToString() : key.ToString();
        }

    }
}
