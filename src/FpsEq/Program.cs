using System;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace FpsEq
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            if (args.Length == 3 && args[0] == "--autoeq-test")   // developer check: measurement.txt target.txt
            {
                var bands = AutoEq.Fit(SquigSource.ParseCurve(System.IO.File.ReadAllText(args[1])), SquigSource.ParseCurve(System.IO.File.ReadAllText(args[2])));
                Console.WriteLine(Dsp.ToApoConfig("autoeq-test", bands, 1, 0));
                return;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            if (args.Any(a => a.Equals("--uninstall", StringComparison.OrdinalIgnoreCase)))
            {
                if (MessageBox.Show("Remove FPS EQ and put your sound back the way it was?\n\n(Equalizer APO stays installed; remove it from Settings > Apps if you want.)",
                        "Uninstall FPS EQ", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    foreach (var p in System.Diagnostics.Process.GetProcessesByName("FPS-EQ"))
                        if (p.Id != System.Diagnostics.Process.GetCurrentProcess().Id) try { p.Kill(); p.WaitForExit(3000); } catch { }
                    Installer.UninstallApp();
                    MessageBox.Show("FPS EQ has been removed.", "Uninstall FPS EQ");
                }
                return;
            }

            using (var mutex = new Mutex(true, "FPS-EQ-single-instance", out bool first))
            {
                if (!first)
                {
                    MessageBox.Show("FPS EQ is already running. Look for its icon in the system tray.", "FPS EQ");
                    return;
                }
                ApoConfig.Detect();
                if (!Installer.AppInstalled || !ApoConfig.Installed)
                {
                    using (var setup = new SetupForm())
                    {
                        setup.ShowDialog();
                        if (setup.RebootRequested) return;
                    }
                }
                Application.Run(new MainForm(args.Any(a => a.Equals("--tray", StringComparison.OrdinalIgnoreCase))));
            }
        }
    }
}
