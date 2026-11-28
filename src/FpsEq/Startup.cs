using System;
using System.Diagnostics;
using System.IO;

namespace FpsEq
{
    /// <summary>
    /// "Start with Windows" via a Task Scheduler logon task. The app needs admin rights, and
    /// Windows silently skips elevated apps in the normal Run key; a task with RunLevel HIGHEST
    /// starts it elevated at logon without a UAC prompt.
    /// </summary>
    public static class Startup
    {
        const string TaskName = "FPS EQ";

        static string Exe => Installer.AppInstalled ? Installer.InstalledExe : Process.GetCurrentProcess().MainModule.FileName;

        static int Schtasks(string args, out string output)
        {
            var psi = new ProcessStartInfo("schtasks.exe", args)
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using (var p = Process.Start(psi))
            {
                output = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
                p.WaitForExit(10000);
                return p.ExitCode;
            }
        }

        public static bool IsEnabled
        {
            get { try { return Schtasks("/Query /TN \"" + TaskName + "\"", out _) == 0; } catch { return false; } }
        }

        public static void Enable()
        {
            // Small delay so the audio service is up before we write the config.
            string args = "/Create /F /TN \"" + TaskName + "\" /SC ONLOGON /RL HIGHEST /DELAY 0000:15 " +
                          "/TR \"\\\"" + Exe + "\\\" --tray\"";
            if (Schtasks(args, out var o) != 0) throw new Exception("Windows refused to create the startup task: " + o.Trim());
        }

        public static void Disable()
        {
            try { Schtasks("/Delete /F /TN \"" + TaskName + "\"", out _); } catch { }
        }
    }
}
