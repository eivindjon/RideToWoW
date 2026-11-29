using System;
using System.Linq;
using System.Windows.Forms;

namespace RideToWoW
{
    internal sealed partial class MainWindow : IMessageFilter
    {
        private bool pickingButton;
        private BindingRow editRow;
        private bool editLayer;
        private string bindingFeedback;
        private readonly BindingCapture capture = new BindingCapture();

        private bool EditingBinding { get { return pickingButton || editRow != null; } }

        private void PickFromController()
        {
            if (settings.Xbox) return;
            Silence();
            editRow = null;
            pickingButton = true;
            capture.Reset();
            bindingFeedback = null;
            RefreshBindingPanel();
            RenderBoard();
        }

        private void SelectFromPress(RideButton pressed)
        {
            if (!pickingButton || !ContainsFocus) return;
            var choices = KeyboardOutput.Rows.Where(row => (row.Button & pressed) != 0).ToArray();
            if (choices.Length == 1) BeginBinding(choices[0]);
            else if (choices.Length > 1)
                editorHint.Text = "Several buttons were pressed together. Release them and try one at a time.";
        }

        private void SelectTile(RideButton key)
        {
            if (settings.Xbox) return;
            BindingRow row;
            if (Bindable.TryGetValue(key, out row)) BeginBinding(row);
            else if (key == RideButton.LB)
            {
                CloseBinding();
                layerMode.SelectedIndex = 1 - layerMode.SelectedIndex;
            }
        }

        private void BeginBinding(BindingRow row)
        {
            Silence();
            pickingButton = false;
            editRow = row;
            editLayer = DisplayLayer;
            capture.Reset();
            bindingFeedback = null;
            RefreshBindingPanel();
            RenderBoard();
        }

        private void CloseBinding()
        {
            if (!EditingBinding) return;
            pickingButton = false;
            editRow = null;
            capture.Reset();
            RefreshBindingPanel();
            RenderBoard();
        }

        private void SaveBinding(string binding)
        {
            if (editRow == null) return;
            var row = editRow;
            var layer = editLayer;
            var oldBinding = settings.KeyText(row, layer);
            var next = settings.Copy();
            var key = Settings.KeyName(row, layer);
            if (binding == null) next.Keys.Remove(key);
            else next.Keys[key] = binding;
            try { next.Save(); }
            catch (Exception error)
            {
                capture.Reset();
                editorHint.Text = "Could not save the binding. " + error.Message;
                return;
            }

            var newBinding = next.KeyText(row, layer);
            string display = KeyBinding.Display(newBinding);
            var stillShared = newBinding.Length == 0 || newBinding == oldBinding ? null :
                KeyboardOutput.Rows.FirstOrDefault(other => other != row &&
                    KeyBinding.Parse(next.KeyText(other, layer)).KeysInOrder.SequenceEqual(KeyBinding.Parse(newBinding).KeysInOrder));
            settings = next;
            CloseBinding();
            SetOutput(false);
            bindingFeedback = tiles[row.Button].FullName + (layer ? " with Drop" : "") + " → " + display + " · saved";
            if (stillShared != null) bindingFeedback += " · also bound to " + tiles[stillShared.Button].FullName;
            RefreshBindingPanel();
        }

        private void RefreshBindingPanel()
        {
            pick.Enabled = !settings.Xbox && !pickingButton;
            cancel.Enabled = EditingBinding;
            remove.Enabled = reset.Enabled = editRow != null;
            if (editRow != null)
            {
                string target = tiles[editRow.Button].FullName;
                string layer = editLayer ? "with left Drop" : "base layer";
                editorText.Text = target + "  /  " + layer + "  /  " + KeyBinding.Display(settings.KeyText(editRow, editLayer));
                editorHint.Text = "Press your WoW key, key combo, mouse button 3–5, or scroll the wheel.";
            }
            else if (pickingButton)
            {
                editorText.Text = "1 of 2   Press the Ride button you want to bind";
                editorHint.Text = "Hold left Drop while pressing the button to edit the second layer.";
            }
            else
            {
                editorText.Text = settings.Xbox ? "Xbox button map" : bindingFeedback ?? "Edit a binding";
                editorHint.Text = settings.Xbox ? "Select Keyboard and mouse to edit WoW key bindings."
                    : "Click a button above or select Bind from Ride.";
            }
        }

        public bool PreFilterMessage(ref Message message)
        {
            if (!EditingBinding || !ContainsFocus) return false;
            int type = message.Msg;
            if (type != 0x100 && type != 0x101 && type != 0x104 && type != 0x105 &&
                type != 0x207 && type != 0x20A && type != 0x20B) return false;

            if (pickingButton)
            {
                if (type == 0x100 && (Keys)message.WParam.ToInt32() == Keys.Escape)
                {
                    CloseBinding();
                    return true;
                }
                return false;
            }

            if (type == 0x207 || type == 0x20A || type == 0x20B)
            {
                int highWord = (short)(message.WParam.ToInt64() >> 16);
                Keys mouse = type == 0x207 ? Keys.MButton :
                    type == 0x20A ? (highWord > 0 ? KeyBinding.WheelUp : KeyBinding.WheelDown) :
                    highWord == 1 ? Keys.XButton1 : Keys.XButton2;
                SaveBinding(KeyBinding.Capture(mouse, ModifierKeys));
                return true;
            }

            long data = message.LParam.ToInt64();
            Keys key = BindingCapture.PhysicalKey((Keys)message.WParam.ToInt32(), data);
            if (type == 0x100 || type == 0x104)
            {
                if ((data & (1L << 30)) == 0) capture.Press(key, ModifierKeys);
            }
            else
            {
                string binding = capture.Release(key);
                if (binding != null) SaveBinding(binding);
            }
            return true;
        }
    }

    internal sealed class BindingCapture
    {
        private Keys pending;
        private string binding;

        internal void Press(Keys key, Keys modifiers)
        {
            if (!KeyBinding.Supported(key) || (pending != Keys.None && !KeyBinding.Modifier(pending))) return;
            pending = key;
            binding = KeyBinding.Capture(key, modifiers);
        }

        internal string Release(Keys key)
        {
            if (key != pending) return null;
            var result = binding;
            Reset();
            return result;
        }

        internal void Reset() { pending = Keys.None; binding = null; }

        internal static Keys PhysicalKey(Keys key, long data)
        {
            bool extended = (data & (1 << 24)) != 0;
            if (key == Keys.ShiftKey) return ((data >> 16) & 255) == 0x36 ? Keys.RShiftKey : Keys.LShiftKey;
            if (key == Keys.ControlKey) return extended ? Keys.RControlKey : Keys.LControlKey;
            if (key == Keys.Menu) return extended ? Keys.RMenu : Keys.LMenu;
            return key;
        }
    }
}
