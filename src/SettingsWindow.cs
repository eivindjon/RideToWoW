using System;
using System.Drawing;
using System.Windows.Forms;

namespace RideToWoW
{
    internal sealed class SettingsWindow : Form
    {
        private readonly NumericUpDown speed = new NumericUpDown();
        private readonly CheckBox invert = new CheckBox();
        private readonly CheckBox keyboardTurn = new CheckBox();
        private readonly TextBox names = new TextBox();
        private readonly Settings original;
        internal Settings Result { get; private set; }

        internal SettingsWindow(Settings settings)
        {
            original = settings;
            Text = "Settings · Ride to WoW";
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 10);
            ClientSize = new Size(630, 187);
            MinimumSize = new Size(600, 226);
            AutoScaleMode = AutoScaleMode.Dpi;
            MinimizeBox = MaximizeBox = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(17), ColumnCount = 1, RowCount = 3 };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 57));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 39));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Controls.Add(layout);

            var processes = new Panel { Dock = DockStyle.Fill };
            var caption = new Label { Text = "Game processes (.exe names, separated by commas)", Dock = DockStyle.Top, Height = 23 };
            names.Text = settings.GameNames;
            names.Dock = DockStyle.Bottom;
            processes.Controls.Add(names);
            processes.Controls.Add(caption);
            layout.Controls.Add(processes, 0, 0);

            var camera = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
            camera.Controls.Add(new Label { Text = "Mouse speed", AutoSize = true, Padding = new Padding(0, 3, 4, 0) });
            speed.Minimum = 200;
            speed.Maximum = 1800;
            speed.Increment = 25;
            speed.Value = settings.CameraSpeed;
            speed.Width = 80;
            camera.Controls.Add(speed);
            invert.Text = "Invert camera pitch";
            invert.Checked = settings.InvertPitch;
            invert.AutoSize = true;
            invert.Margin = new Padding(14, 5, 0, 0);
            camera.Controls.Add(invert);
            keyboardTurn.Text = "Turn with A/D";
            keyboardTurn.Checked = settings.KeyboardTurn;
            keyboardTurn.AutoSize = true;
            keyboardTurn.Margin = new Padding(14, 5, 0, 0);
            camera.Controls.Add(keyboardTurn);
            layout.Controls.Add(camera, 0, 1);

            var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 9, 0, 0) };
            var save = new Button { Text = "Save", Width = 88, Height = 31 };
            var cancel = new Button { Text = "Cancel", Width = 88, Height = 31, DialogResult = DialogResult.Cancel };
            var reset = new Button { Text = "Defaults", Width = 100, Height = 31 };
            save.Click += (sender, args) => Save();
            reset.Click += (sender, args) => ResetGeneralSettings();
            footer.Controls.Add(save);
            footer.Controls.Add(cancel);
            footer.Controls.Add(reset);
            layout.Controls.Add(footer, 0, 2);
            CancelButton = cancel;
        }

        private void Save()
        {
            var candidate = original.Copy();
            candidate.CameraSpeed = (int)speed.Value;
            candidate.InvertPitch = invert.Checked;
            candidate.KeyboardTurn = keyboardTurn.Checked;
            candidate.GameNames = names.Text;
            try
            {
                candidate.Save();
                Result = candidate;
                DialogResult = DialogResult.OK;
            }
            catch (Exception error)
            {
                MessageBox.Show(this, error.Message, "Settings", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ResetGeneralSettings()
        {
            var settings = new Settings();
            names.Text = settings.GameNames;
            speed.Value = settings.CameraSpeed;
            invert.Checked = settings.InvertPitch;
            keyboardTurn.Checked = settings.KeyboardTurn;
        }
    }
}
