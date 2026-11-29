using System;
using System.Drawing;
using System.Windows.Forms;

namespace RideToWoW
{
    internal sealed class SettingsWindow : Form
    {
        private readonly TextBox names = new TextBox();
        private readonly Settings original;
        internal Settings Result { get; private set; }

        internal SettingsWindow(Settings settings)
        {
            original = settings;
            Text = "Settings · Ride to WoW";
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 10);
            ClientSize = new Size(610, 155);
            AutoScaleMode = AutoScaleMode.Dpi;
            MinimizeBox = MaximizeBox = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(17), ColumnCount = 1, RowCount = 2 };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 57));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Controls.Add(layout);

            var processes = new Panel { Dock = DockStyle.Fill };
            var caption = new Label { Text = "Game processes (.exe names, separated by commas)", Dock = DockStyle.Top, Height = 23 };
            names.Text = settings.GameNames;
            names.Dock = DockStyle.Bottom;
            processes.Controls.Add(names);
            processes.Controls.Add(caption);
            layout.Controls.Add(processes, 0, 0);

            var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 9, 0, 0) };
            var save = new Button { Text = "Save", Width = 88, Height = 31 };
            var cancel = new Button { Text = "Cancel", Width = 88, Height = 31, DialogResult = DialogResult.Cancel };
            var reset = new Button { Text = "Defaults", Width = 100, Height = 31 };
            save.Click += (sender, args) => Save();
            reset.Click += (sender, args) => ResetGeneralSettings();
            footer.Controls.Add(save);
            footer.Controls.Add(cancel);
            footer.Controls.Add(reset);
            layout.Controls.Add(footer, 0, 1);
            CancelButton = cancel;
        }

        private void Save()
        {
            var candidate = original.Copy();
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
            names.Text = new Settings().GameNames;
        }
    }
}
