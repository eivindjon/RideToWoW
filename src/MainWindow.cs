using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RideToWoW
{
    internal sealed partial class MainWindow : Form
    {
        private readonly Color paper = Color.FromArgb(245, 247, 250);
        private readonly Color ink = Color.FromArgb(27, 38, 54);
        private readonly Color secondary = Color.FromArgb(71, 86, 105);
        private readonly CancellationTokenSource done = new CancellationTokenSource();
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 15 };
        private readonly Label connection = new Label();
        private readonly Label playing = new Label();
        private readonly Button pause = new Button();
        private readonly ComboBox mode = new ComboBox();
        private Settings settings;
        private HashSet<string> gameNames;
        private IOutput output;
        private RideState last;
        private bool linked, paused, active, waitForNeutral, changingMode, closing;
        private long previousTick;
        private IntPtr foreground;
        private bool gameInFront;
        private string foregroundName = "";
        private string failure, notice;

        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);

        internal MainWindow()
        {
            settings = Settings.Load();
            gameNames = settings.ProcessNames();
            Text = "Ride to WoW";
            Font = new Font("Segoe UI", 10);
            BackColor = paper;
            ForeColor = ink;
            ClientSize = new Size(770, 652);
            MinimumSize = new Size(690, 610);
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            Build();
            SetOutput(settings.Xbox);
            timer.Tick += (sender, args) => Poll();
            Deactivate += (sender, args) => CloseBinding();
            Shown += (sender, args) =>
            {
                if (settings.LoadWarning != null) notice = settings.LoadWarning;
                Application.AddMessageFilter(this);
                timer.Start();
                StartBluetooth();
            };
        }

        private void StartBluetooth()
        {
            var bluetooth = new RideBluetooth();
            bluetooth.Status += value => Post(() => connection.Text = value);
            bluetooth.Link += value => Post(() =>
            {
                linked = value;
                if (!value)
                {
                    Silence();
                    last = new RideState();
                    recentBindings = null;
                    foreach (var tile in tiles.Values) tile.FlashUntil = 0;
                    RenderBoard();
                }
                else Poll();
            });
            bluetooth.Input += value => Post(() => ShowControllerInput(value));
            Task.Run(() => bluetooth.Run(done.Token));
        }

        private void Post(Action action)
        {
            if (closing || !IsHandleCreated) return;
            try { BeginInvoke(action); }
            catch (InvalidOperationException) { }
        }

        private bool SetOutput(bool xbox)
        {
            IOutput next = null;
            try
            {
                next = xbox ? (IOutput)new XboxOutput(settings) : new KeyboardOutput(settings, new WindowsInput());
                Silence();
                if (output != null) output.Dispose();
                output = next;
                settings.Xbox = xbox;
                failure = null;
                notice = null;
            }
            catch (Exception error)
            {
                if (next != null) next.Dispose();
                if (output == null)
                {
                    output = new KeyboardOutput(settings, new WindowsInput());
                    settings.Xbox = false;
                }
                notice = error.Message;
                UpdateMode();
                if (Visible) MessageBox.Show(this, error.Message, "Xbox mode", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return false;
            }
            UpdateMode();
            return true;
        }

        private void UpdateMode()
        {
            changingMode = true;
            mode.SelectedIndex = settings.Xbox ? 1 : 0;
            changingMode = false;
            ResetBoardBindings();
            RefreshBindingPanel();
            RenderBoard();
        }

        private void Edit()
        {
            CloseBinding();
            Silence();
            using (var editor = new SettingsWindow(settings))
            {
                if (editor.ShowDialog(this) != DialogResult.OK) return;
                bool xbox = settings.Xbox;
                settings = editor.Result;
                gameNames = settings.ProcessNames();
                foreground = IntPtr.Zero;
                if (xbox)
                {
                    ((XboxOutput)output).UpdateSettings(settings);
                    UpdateMode();
                }
                else SetOutput(false);
            }
        }

        private void SaveOptions()
        {
            try { settings.Save(); }
            catch (Exception error)
            {
                MessageBox.Show(this, error.Message, "Could not save settings", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void Poll()
        {
            long now = clock.ElapsedTicks;
            double seconds = Math.Min(0.05, (now - previousTick) / (double)Stopwatch.Frequency);
            previousTick = now;
            if (clock.ElapsedMilliseconds >= nextFlashExpiry) RenderBoard();
            CheckActive(false);
            if (active && !waitForNeutral)
                try
                {
                    if (settings.Xbox) output.Apply(last);
                    output.Tick(seconds);
                }
                catch (Exception error) { StopOutput(error); }
        }

        private void CheckActive(bool inputChanged)
        {
            var window = GetForegroundWindow();
            if (window != foreground)
            {
                foreground = window;
                foregroundName = "";
                uint processId;
                GetWindowThreadProcessId(window, out processId);
                try
                {
                    using (var process = Process.GetProcessById((int)processId))
                        foregroundName = process.ProcessName;
                }
                catch (ArgumentException) { }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
                gameInFront = gameNames.Contains(foregroundName);
            }
            bool enabled = linked && !paused && !EditingBinding && gameInFront && failure == null;
            if (enabled != active)
            {
                if (enabled) { active = true; waitForNeutral = !last.Neutral; }
                else Silence();
            }
            if (active && waitForNeutral && last.Neutral) waitForNeutral = false;
            if (active && inputChanged && !waitForNeutral)
                try { output.Apply(last); } catch (Exception error) { StopOutput(error); }
            string display = failure ?? (paused ? "Paused" :
                !linked ? notice ?? "Waiting for the Ride controllers" :
                EditingBinding ? "Editing a binding · game input paused" :
                !gameInFront ? notice ?? "Input test · switch to WoW to play" :
                waitForNeutral ? "Release the controls to resume" : "Active in " + foregroundName);
            if (playing.Text != display) playing.Text = display;
        }

        private void StopOutput(Exception error)
        {
            Silence();
            failure = error.Message;
            if (!paused)
            {
                paused = true;
                pause.Text = "Resume";
            }
        }

        private void Silence()
        {
            try { if (output != null) output.Release(); }
            catch (Exception error) { failure = error.Message; }
            active = false;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            closing = true;
            Application.RemoveMessageFilter(this);
            timer.Stop();
            done.Cancel();
            Silence();
            if (output != null)
                try { output.Dispose(); } catch (InvalidOperationException) { }
            base.OnFormClosing(e);
        }
    }
}
