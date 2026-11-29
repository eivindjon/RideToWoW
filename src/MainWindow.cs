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
        private Settings settings;
        private HashSet<string> gameNames;
        private readonly KeyboardOutput output;
        private RideState last;
        private RideButton controllerButtons;
        private bool linked, paused, active, waitForNeutral, closing;
        private IntPtr foreground;
        private bool gameInFront;
        private string foregroundName = "";
        private string failure, notice;

        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);

        internal MainWindow()
        {
            settings = Settings.Load();
            output = new KeyboardOutput(settings, new WindowsInput());
            Text = "Ride to WoW";
            Font = new Font("Segoe UI", 10);
            BackColor = paper;
            ForeColor = ink;
            ClientSize = new Size(770, 652);
            MinimumSize = new Size(690, 610);
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            Build();
            ApplySettings(settings);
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
                    controllerButtons = 0;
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

        private void ApplySettings(Settings updated)
        {
            Silence();
            settings = updated;
            output.Settings = settings;
            gameNames = settings.ProcessNames();
            foreground = IntPtr.Zero;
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
                if (editor.ShowDialog(this) == DialogResult.OK) ApplySettings(editor.Result);
            }
        }

        private void Poll()
        {
            CheckActive(false);
            if (clock.ElapsedMilliseconds >= nextFlashExpiry) RenderBoard();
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
                if (enabled) { active = true; waitForNeutral = controllerButtons != 0; }
                else { Silence(); RenderBoard(); }
            }
            if (active && waitForNeutral && controllerButtons == 0) waitForNeutral = false;
            if (active && inputChanged && !waitForNeutral)
                try { output.Apply(controllerButtons); } catch (Exception error) { StopOutput(error); }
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
            try { output.Release(); }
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
            base.OnFormClosing(e);
        }
    }
}
