using System;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Ride to WoW")]
[assembly: AssemblyDescription("Zwift Ride controller mapper for World of Warcraft: Forever")]
[assembly: AssemblyProduct("Ride to WoW")]
[assembly: AssemblyVersion("1.2.0.0")]
[assembly: AssemblyFileVersion("1.2.0.0")]

namespace RideToWoW
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            using (var single = new Mutex(false, @"Local\RideToWoW.ControllerMapper"))
            {
                bool owned;
                try { owned = single.WaitOne(0); }
                catch (AbandonedMutexException) { owned = true; }
                if (!owned)
                {
                    MessageBox.Show("Ride to WoW is already running.", "Ride to WoW");
                    return;
                }
                try
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    Application.Run(new MainWindow());
                }
                catch (Exception error)
                {
                    MessageBox.Show(error.GetBaseException().Message, "Ride to WoW", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                finally { single.ReleaseMutex(); }
            }
        }
    }
}
