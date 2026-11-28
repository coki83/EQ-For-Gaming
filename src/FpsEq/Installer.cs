using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace FpsEq
{
    /// <summary>Installs FPS EQ itself and downloads/installs Equalizer APO.</summary>
    public static class Installer
    {
        const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\FPS-EQ";
        const string FallbackVersion = "1.4.2";

        public static string InstallDir =>
            Path.Combine(Environment.GetEnvironmentVariable("ProgramW6432") ?? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "FPS EQ");
        public static string InstalledExe => Path.Combine(InstallDir, "FPS-EQ.exe");
        static string StartMenuLnk => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), "FPS EQ.lnk");
        static string DesktopLnk => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), "FPS EQ.lnk");

        public static bool RunningFromInstallDir =>
            string.Equals(Path.GetFullPath(Process.GetCurrentProcess().MainModule.FileName), Path.GetFullPath(InstalledExe), StringComparison.OrdinalIgnoreCase);

        public static bool AppInstalled => File.Exists(InstalledExe);

        // ---------- FPS EQ itself ----------

        public static void InstallApp()
        {
            Directory.CreateDirectory(InstallDir);
            var self = Process.GetCurrentProcess().MainModule.FileName;
            if (!RunningFromInstallDir) File.Copy(self, InstalledExe, true);

            CreateShortcut(StartMenuLnk, InstalledExe);
            CreateShortcut(DesktopLnk, InstalledExe);

            using (var k = Registry.LocalMachine.CreateSubKey(UninstallKey))
            {
                k.SetValue("DisplayName", "FPS EQ");
                k.SetValue("DisplayVersion", "1.4.0");
                k.SetValue("Publisher", "FPS EQ");
                k.SetValue("DisplayIcon", InstalledExe);
                k.SetValue("InstallLocation", InstallDir);
                k.SetValue("UninstallString", "\"" + InstalledExe + "\" --uninstall");
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                k.SetValue("EstimatedSize", 200, RegistryValueKind.DWord);
            }
        }

        static void CreateShortcut(string lnk, string target)
        {
            try
            {
                var t = Type.GetTypeFromProgID("WScript.Shell");
                object shell = Activator.CreateInstance(t);
                object sc = t.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
                var st = sc.GetType();
                st.InvokeMember("TargetPath", System.Reflection.BindingFlags.SetProperty, null, sc, new object[] { target });
                st.InvokeMember("WorkingDirectory", System.Reflection.BindingFlags.SetProperty, null, sc, new object[] { Path.GetDirectoryName(target) });
                st.InvokeMember("IconLocation", System.Reflection.BindingFlags.SetProperty, null, sc, new object[] { target + ",0" });
                st.InvokeMember("Description", System.Reflection.BindingFlags.SetProperty, null, sc, new object[] { "FPS EQ - footstep EQ presets for shooters" });
                st.InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, sc, null);
                Marshal.FinalReleaseComObject(sc);
                Marshal.FinalReleaseComObject(shell);
            }
            catch { /* shortcuts are a convenience; never fail the install over them */ }
        }

        /// <summary>Removes FPS EQ: restores the APO config, shortcuts, registry, then deletes its folder.</summary>
        public static void UninstallApp()
        {
            ApoConfig.Detect();
            try { ApoConfig.Restore(); } catch { }
            Startup.Disable();
            foreach (var f in new[] { StartMenuLnk, DesktopLnk }) try { File.Delete(f); } catch { }
            try { Registry.LocalMachine.DeleteSubKeyTree(UninstallKey, false); } catch { }
            try
            {
                var appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FPS-EQ");
                if (Directory.Exists(appData)) Directory.Delete(appData, true);
            }
            catch { }
            // The running exe can't delete itself; let cmd do it a moment after we exit.
            if (Directory.Exists(InstallDir))
                Process.Start(new ProcessStartInfo("cmd.exe", "/c timeout /t 2 /nobreak >nul & rmdir /s /q \"" + InstallDir + "\"")
                { CreateNoWindow = true, UseShellExecute = false });
        }

        // ---------- Equalizer APO ----------

        static string Arch()
        {
            var a = (Environment.GetEnvironmentVariable("PROCESSOR_ARCHITEW6432") ?? Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE") ?? "").ToUpperInvariant();
            if (a == "ARM64") return "ARM64";
            return Environment.Is64BitOperatingSystem ? "x64" : "x86";
        }

        static WebClient Client()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var wc = new WebClient();
            wc.Headers[HttpRequestHeader.UserAgent] = "FPS-EQ/1.1 (Windows)";
            return wc;
        }

        /// <summary>Finds the newest Equalizer APO release on SourceForge; falls back to a known version.</summary>
        public static string LatestApoVersion()
        {
            try
            {
                using (var wc = Client())
                {
                    var rss = wc.DownloadString("https://sourceforge.net/projects/equalizerapo/rss?path=/");
                    var m = Regex.Match(rss, @"/files/(\d+(?:\.\d+)+)/EqualizerAPO-" + Arch() + @"-\1\.exe/download");
                    if (m.Success) return m.Groups[1].Value;
                }
            }
            catch { }
            return FallbackVersion;
        }

        public static string DownloadApo(Action<int> progress, CancellationToken ct)
        {
            string ver = LatestApoVersion();
            string file = "EqualizerAPO-" + Arch() + "-" + ver + ".exe";
            string url = "https://downloads.sourceforge.net/project/equalizerapo/" + ver + "/" + file;
            string dir = Path.Combine(Path.GetTempPath(), "FPS-EQ-setup");
            Directory.CreateDirectory(dir);
            string dest = Path.Combine(dir, file);

            using (var wc = Client())
            using (ct.Register(wc.CancelAsync))
            {
                var done = new ManualResetEventSlim();
                Exception err = null;
                wc.DownloadProgressChanged += (s, e) => progress(e.ProgressPercentage);
                wc.DownloadFileCompleted += (s, e) => { err = e.Error ?? (e.Cancelled ? new OperationCanceledException() : null); done.Set(); };
                wc.DownloadFileAsync(new Uri(url), dest);
                done.Wait();
                if (err != null) throw err;
            }

            // Sanity check: must be a real Windows installer, not an HTML error page.
            var fi = new FileInfo(dest);
            byte[] head = new byte[2];
            using (var fs = File.OpenRead(dest)) fs.Read(head, 0, 2);
            if (fi.Length < 1_000_000 || head[0] != 'M' || head[1] != 'Z')
                throw new Exception("The Equalizer APO download looks broken. Check your internet connection and try again.");
            return dest;
        }

        /// <summary>Runs the Equalizer APO installer silently (it's an NSIS installer, /S = silent).</summary>
        /// <returns>true if the APO installer opened its own Configurator window (so we don't open it twice).</returns>
        public static bool InstallApo(string setupExe)
        {
            bool sawConfigurator = false;
            var p = Process.Start(new ProcessStartInfo(setupExe, "/S") { UseShellExecute = true });
            while (!p.WaitForExit(400))
                if (Process.GetProcessesByName("Configurator").Length > 0 || Process.GetProcessesByName("DeviceSelector").Length > 0)
                    sawConfigurator = true;
            for (int i = 0; i < 20 && !ApoInstalledNow(); i++) Thread.Sleep(500);
            if (!ApoInstalledNow()) throw new Exception("Equalizer APO setup did not finish. Try again, or run it manually from " + setupExe);
            try { File.Delete(setupExe); } catch { }
            return sawConfigurator;
        }

        static bool ApoInstalledNow() { ApoConfig.Detect(); return ApoConfig.Installed; }

        /// <summary>Opens the Equalizer APO Configurator so the user can tick their headset; waits for it to close.</summary>
        public static void RunConfigurator()
        {
            var p = ApoConfig.LaunchConfigurator();
            p?.WaitForExit();
        }

        public static void Reboot() =>
            Process.Start(new ProcessStartInfo("shutdown.exe", "/r /t 5 /c \"Restarting to finish FPS EQ setup\"") { CreateNoWindow = true, UseShellExecute = false });
    }
}
