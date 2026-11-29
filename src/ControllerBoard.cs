using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace RideToWoW
{
    internal sealed partial class MainWindow
    {
        private static readonly Color InputAccent = Color.FromArgb(23, 112, 87);
        private static readonly Color InputFlash = Color.FromArgb(213, 240, 226);
        private static readonly Color Selection = Color.FromArgb(29, 82, 170);
        private static readonly Color SelectionBackground = Color.FromArgb(230, 238, 255);
        private static readonly Color TileBorder = Color.FromArgb(216, 225, 235);
        private static readonly Dictionary<RideButton, BindingRow> Bindable = KeyboardOutput.Rows.ToDictionary(row => row.Button);
        private readonly Dictionary<RideButton, InputTile> tiles = new Dictionary<RideButton, InputTile>();
        private readonly ToolTip toolTip = new ToolTip { InitialDelay = 280, ReshowDelay = 100 };
        private readonly Label recentInput = new Label();
        private readonly Label editorText = new Label();
        private readonly Label editorHint = new Label();
        private readonly Label layerLabel = new Label();
        private readonly ComboBox layerMode = new ComboBox();
        private readonly Button pick = new Button();
        private readonly Button remove = new Button();
        private readonly Button reset = new Button();
        private readonly Button cancel = new Button();
        private readonly PaddleMeter leftMeter = new PaddleMeter();
        private readonly PaddleMeter rightMeter = new PaddleMeter();
        private long nextFlashExpiry = long.MaxValue;
        private string recentBindings;

        private sealed class InputTile
        {
            internal Button Control;
            internal string Name, FullName, Xbox, Normal, Shifted, HeldBinding;
            internal long FlashUntil;
        }

        private bool DisplayLayer { get { return layerMode.SelectedIndex == 1 || last.Has(RideButton.LB); } }

        private void Build()
        {
            var shell = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(23, 16, 23, 15), ColumnCount = 1, RowCount = 6 };
            foreach (int height in new[] { 59, 64, 47 })
                shell.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 113));
            Controls.Add(shell);

            var header = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0) };
            header.Controls.Add(new Label { Text = "Ride to WoW", Font = new Font("Segoe UI Semibold", 24),
                AutoSize = true, Location = new Point(-4, 0) });
            header.Controls.Add(new Label { Text = "Zwift Ride / World of Warcraft: Forever", AutoSize = true,
                Location = new Point(1, 41), ForeColor = secondary });
            shell.Controls.Add(header, 0, 0);

            var status = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Margin = new Padding(0, 0, 0, 6),
                Padding = new Padding(13, 7, 13, 3) };
            connection.Text = "Starting Bluetooth …";
            connection.Font = new Font("Segoe UI Semibold", 11);
            connection.Height = 23;
            connection.Dock = DockStyle.Top;
            playing.Text = "Waiting for the game window";
            playing.ForeColor = secondary;
            playing.Dock = DockStyle.Fill;
            status.Controls.Add(playing);
            status.Controls.Add(connection);
            shell.Controls.Add(status, 0, 1);

            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, Margin = new Padding(0),
                WrapContents = false, Padding = new Padding(0, 5, 0, 0) };
            mode.DropDownStyle = ComboBoxStyle.DropDownList;
            mode.Width = 169;
            mode.Margin = new Padding(0, 3, 8, 0);
            mode.Items.AddRange(new object[] { "Keyboard and mouse", "Xbox (ViGEmBus)" });
            mode.SelectedIndexChanged += (sender, args) =>
            {
                if (changingMode) return;
                CloseBinding();
                if (SetOutput(mode.SelectedIndex == 1)) SaveOptions();
            };
            actions.Controls.Add(mode);
            ConfigureButton(pause, "Pause", 74);
            pause.Click += (sender, args) =>
            {
                paused = !paused;
                pause.Text = paused ? "Resume" : "Pause";
                if (paused) Silence();
                else failure = null;
                Poll();
            };
            actions.Controls.Add(pause);
            var edit = new Button();
            ConfigureButton(edit, "Settings", 105);
            edit.Click += (sender, args) => Edit();
            actions.Controls.Add(edit);
            layerLabel.Text = "Show";
            layerLabel.AutoSize = true;
            layerLabel.Margin = new Padding(13, 6, 5, 0);
            actions.Controls.Add(layerLabel);
            layerMode.DropDownStyle = ComboBoxStyle.DropDownList;
            layerMode.Width = 145;
            layerMode.Margin = new Padding(0, 3, 8, 0);
            layerMode.Items.AddRange(new object[] { "Base / live", "With left Drop" });
            layerMode.SelectedIndex = 0;
            layerMode.SelectedIndexChanged += (sender, args) => RenderBoard();
            actions.Controls.Add(layerMode);
            var pin = new CheckBox { Text = "Always on top", AutoSize = true, Margin = new Padding(5, 6, 0, 0) };
            pin.CheckedChanged += (sender, args) => TopMost = pin.Checked;
            actions.Controls.Add(pin);
            shell.Controls.Add(actions, 0, 2);

            var decks = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
            decks.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            decks.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            decks.Controls.Add(Deck(true), 0, 0);
            decks.Controls.Add(Deck(false), 1, 0);
            shell.Controls.Add(decks, 0, 3);

            recentInput.Dock = DockStyle.Fill;
            recentInput.AutoEllipsis = true;
            recentInput.ForeColor = secondary;
            recentInput.Margin = new Padding(1, 1, 0, 0);
            shell.Controls.Add(recentInput, 0, 4);
            shell.Controls.Add(BuildBindingPanel(), 0, 5);
        }

        private Panel Deck(bool left)
        {
            var card = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(13, 8, 13, 6),
                Margin = left ? new Padding(0, 0, 6, 6) : new Padding(6, 0, 0, 6) };
            var body = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1, Margin = new Padding(0) };
            body.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            body.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            card.Controls.Add(body);
            body.Controls.Add(new Label { Text = left ? "Left handlebar" : "Right handlebar", AutoSize = true,
                Font = new Font("Segoe UI Semibold", 11), Margin = new Padding(0, 2, 0, 0) }, 0, 0);

            var face = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 4, ColumnCount = 4, Margin = new Padding(0) };
            for (int i = 0; i < 4; i++)
            {
                face.RowStyles.Add(new RowStyle(SizeType.Percent, 25));
                face.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
            }
            if (left)
            {
                Tile(face, RideButton.Up, "↑", "Up arrow", "Stick ↑", 1, 0);
                Tile(face, RideButton.Left, "←", "Left arrow", "Stick ←", 0, 1);
                Tile(face, RideButton.Right, "→", "Right arrow", "Stick →", 2, 1);
                Tile(face, RideButton.Down, "↓", "Down arrow", "Stick ↓", 1, 2);
                Tile(face, RideButton.LB, "Drop", "Left Drop", "D-pad", 3, 1);
                Tile(face, RideButton.LS1, "LS1", "LS1", "LT", 0, 3);
                Tile(face, RideButton.LS2, "LS2", "LS2", "LB", 1, 3);
                Tile(face, RideButton.PowerLeft, "Power", "Left power", "", 3, 3);
            }
            else
            {
                Tile(face, RideButton.Y, "Y", "Y", "Y", 1, 0);
                Tile(face, RideButton.Z, "Z", "Z", "X", 0, 1);
                Tile(face, RideButton.A, "A", "A", "B", 2, 1);
                Tile(face, RideButton.B, "B", "B", "A", 1, 2);
                Tile(face, RideButton.RB, "Drop", "Right Drop", "Menu", 3, 1);
                Tile(face, RideButton.RS1, "RS1", "RS1", "RT", 0, 3);
                Tile(face, RideButton.RS2, "RS2", "RS2", "RB", 1, 3);
                Tile(face, RideButton.PowerRight, "Power", "Right power", "", 3, 3);
            }
            body.Controls.Add(face, 0, 1);
            var meter = left ? leftMeter : rightMeter;
            meter.Dock = DockStyle.Fill;
            meter.ForeColor = secondary;
            meter.Margin = new Padding(1, 5, 1, 0);
            body.Controls.Add(meter, 0, 2);
            return card;
        }

        private void Tile(TableLayoutPanel parent, RideButton key, string name, string fullName, string xbox, int column, int row)
        {
            var indicator = new Button { Dock = DockStyle.Fill, FlatStyle = FlatStyle.Flat, UseVisualStyleBackColor = false,
                Margin = new Padding(2), Cursor = Cursors.Hand, AutoEllipsis = true };
            indicator.FlatAppearance.BorderColor = TileBorder;
            indicator.Click += (sender, args) => SelectTile(key);
            tiles.Add(key, new InputTile { Control = indicator, Name = name, FullName = fullName, Xbox = xbox });
            parent.Controls.Add(indicator, column, row);
        }

        private static void ConfigureButton(Button button, string title, int width)
        {
            button.Text = title;
            button.Width = width;
            button.Height = 31;
            button.Margin = new Padding(0, 0, 7, 0);
        }

        private Panel BuildBindingPanel()
        {
            var panel = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Margin = new Padding(0),
                Padding = new Padding(12, 7, 10, 4) };
            var grid = new TableLayoutPanel { ColumnCount = 1, RowCount = 3, Dock = DockStyle.Fill, Margin = new Padding(0) };
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 23));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 27));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            panel.Controls.Add(grid);
            editorText.Dock = DockStyle.Fill;
            editorText.Font = new Font("Segoe UI Semibold", 11);
            editorText.AutoEllipsis = true;
            editorText.Margin = new Padding(0);
            grid.Controls.Add(editorText, 0, 0);
            editorHint.Dock = DockStyle.Fill;
            editorHint.ForeColor = secondary;
            editorHint.AutoEllipsis = true;
            editorHint.Margin = new Padding(0, 1, 0, 0);
            grid.Controls.Add(editorHint, 0, 1);

            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, Margin = new Padding(0), WrapContents = false };
            ConfigureButton(pick, "Bind from Ride", 136);
            ConfigureButton(remove, "Clear binding", 112);
            ConfigureButton(reset, "Restore default", 161);
            ConfigureButton(cancel, "Cancel", 74);
            pick.Click += (sender, args) => PickFromController();
            remove.Click += (sender, args) => SaveBinding("");
            reset.Click += (sender, args) => SaveBinding(null);
            cancel.Click += (sender, args) => CloseBinding();
            buttons.Controls.AddRange(new Control[] { pick, remove, reset, cancel });
            grid.Controls.Add(buttons, 0, 2);
            return panel;
        }

        private void ShowControllerInput(RideState value)
        {
            bool changed = value.Buttons != last.Buttons || value.LeftPaddle != last.LeftPaddle ||
                value.RightPaddle != last.RightPaddle;
            var pressed = value.Buttons & ~last.Buttons;
            last = value;
            if (pressed != 0)
            {
                var bindings = new List<string>();
                foreach (var pair in tiles)
                {
                    if ((pressed & pair.Key) == 0) continue;
                    pair.Value.FlashUntil = clock.ElapsedMilliseconds + 420;
                    pair.Value.HeldBinding = BindingDisplay(pair.Key, value.Has(RideButton.LB));
                    bindings.Add(pair.Value.FullName + " → " + pair.Value.HeldBinding);
                }
                recentBindings = string.Join("   ·   ", bindings);
                SelectFromPress(pressed);
            }
            if (changed) RenderBoard();
            CheckActive(true);
        }

        private void ResetBoardBindings()
        {
            foreach (var pair in Bindable)
            {
                var tile = tiles[pair.Key];
                tile.Normal = KeyBinding.Display(settings.KeyText(pair.Value, false));
                tile.Shifted = KeyBinding.Display(settings.KeyText(pair.Value, true));
            }
        }

        private void RenderBoard()
        {
            bool renderedLayer = DisplayLayer;
            long time = clock.ElapsedMilliseconds;
            nextFlashExpiry = long.MaxValue;
            var activeNames = new List<string>();
            foreach (var pair in tiles)
            {
                var key = pair.Key;
                var tile = pair.Value;
                bool down = last.Has(key);
                bool flash = tile.FlashUntil > time;
                bool selected = editRow != null && editRow.Button == key;
                if (flash) nextFlashExpiry = Math.Min(nextFlashExpiry, tile.FlashUntil);
                string binding = BindingDisplay(key, renderedLayer);
                string text = tile.Name + "\r\n" + binding;
                if (tile.Control.Text != text)
                {
                    tile.Control.Text = text;
                    tile.Control.AccessibleName = tile.FullName + ", " + binding;
                    toolTip.SetToolTip(tile.Control, tile.Control.AccessibleName);
                }
                tile.Control.BackColor = down ? InputAccent : flash ? InputFlash : selected ? SelectionBackground : paper;
                tile.Control.ForeColor = down ? Color.White : ink;
                tile.Control.FlatAppearance.BorderColor = selected ? Selection : down || flash ? InputAccent : TileBorder;
                if (down)
                    activeNames.Add(tile.FullName + " → " + (settings.Xbox ? BindingDisplay(key, last.Has(RideButton.LB)) : tile.HeldBinding));
            }
            string status = activeNames.Count > 0 ? "Held   " + string.Join("   ·   ", activeNames) :
                recentBindings != null ? "Last input   " + recentBindings : "Press a Ride button to test it.";
            if (recentInput.Text != status) recentInput.Text = status;
            leftMeter.ShowValue(last.LeftPaddle, renderedLayer);
            rightMeter.ShowValue(last.RightPaddle, renderedLayer);
        }

        private string BindingDisplay(RideButton key, bool layer)
        {
            if (settings.Xbox)
            {
                if (layer && (key == RideButton.Up || key == RideButton.Right || key == RideButton.Down || key == RideButton.Left))
                    return "D-pad " + tiles[key].Name;
                if (layer && key == RideButton.Y) return "View";
                return tiles[key].Xbox.Length == 0 ? "—" : tiles[key].Xbox;
            }
            if (key == RideButton.LB) return "Layer";
            var tile = tiles[key];
            return layer ? tile.Shifted : tile.Normal;
        }

        private sealed class PaddleMeter : Control
        {
            private int value;
            private bool layer;

            internal PaddleMeter()
            {
                DoubleBuffered = true;
                AccessibleName = "Orange paddle";
            }

            internal void ShowValue(int next, bool shifted)
            {
                if (value == next && layer == shifted) return;
                value = next;
                layer = shifted;
                AccessibleDescription = value + " %";
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                string label = (layer ? "Camera pitch" : "Orange paddle") + "   " + value + " %";
                TextRenderer.DrawText(e.Graphics, label, Font, new Point(0, 1), ForeColor);
                var track = new Rectangle(1, 26, Math.Max(0, Width - 2), 7);
                int center = track.Left + track.Width / 2;
                e.Graphics.FillRectangle(SystemBrushes.ControlLight, track);
                using (var fill = new SolidBrush(Color.FromArgb(196, 95, 28)))
                {
                    int length = (int)(Math.Abs(value) * track.Width / 200.0);
                    if (length > 0) e.Graphics.FillRectangle(fill, value < 0 ? center - length : center, track.Top, length, track.Height);
                }
                e.Graphics.DrawLine(SystemPens.ControlDark, center, track.Top - 2, center, track.Bottom + 1);
            }
        }
    }
}
