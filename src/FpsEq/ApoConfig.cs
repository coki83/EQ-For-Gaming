using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Win32;

namespace FpsEq
{
    /// <summary>Reads/writes Equalizer APO's config so the selected preset is applied system-wide.</summary>
    public static class ApoConfig
    {
        const string IncludeLine = "Include: FPS-EQ\\active.txt";

        public static string InstallPath { get; private set; }
        public static bool Installed => InstallPath != null && Directory.Exists(ConfigDir);
        static string ConfigDir => Path.Combine(InstallPath, "config");
        static string ConfigFile => Path.Combine(ConfigDir, "config.txt");
        static string FpsDir => Path.Combine(ConfigDir, "FPS-EQ");
        static string ActiveFile => Path.Combine(FpsDir, "active.txt");
        static string BackupFile => Path.Combine(FpsDir, "config.backup.txt");

        public static void Detect()
        {
            InstallPath = null;
            foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
            {
                try
                {
                    using (var hk = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view))
                    using (var k = hk.OpenSubKey(@"SOFTWARE\EqualizerAPO"))
                    {
                        var p = k?.GetValue("InstallPath") as string;
                        if (!string.IsNullOrEmpty(p) && Directory.Exists(p)) { InstallPath = p; return; }
                    }
                }
                catch { }
            }
            foreach (var env in new[] { "ProgramW6432", "ProgramFiles" })
            {
                var pf = Environment.GetEnvironmentVariable(env);
                if (pf == null) continue;
                var p = Path.Combine(pf, "EqualizerAPO");
                if (Directory.Exists(p)) { InstallPath = p; return; }
            }
        }

        public static string ConfiguratorExe
        {
            get
            {
                if (!Installed) return null;
                foreach (var n in new[] { "Configurator.exe", "DeviceSelector.exe" })
                {
                    var p = Path.Combine(InstallPath, n);
                    if (File.Exists(p)) return p;
                }
                return null;
            }
        }

        /// <summary>
        /// Starts Equalizer APO's device picker. It's a Qt app that loads its plugins from the "qt"
        /// folder relative to the working directory, so it must be started from the APO folder.
        /// </summary>
        public static System.Diagnostics.Process LaunchConfigurator()
        {
            var exe = ConfiguratorExe;
            if (exe == null) throw new InvalidOperationException("Equalizer APO's device selector was not found.");
            var psi = new System.Diagnostics.ProcessStartInfo(exe)
            {
                UseShellExecute = false,
                WorkingDirectory = InstallPath,
            };
            string qt = Path.Combine(InstallPath, "qt");
            foreach (var k in new[] { "QT_PLUGIN_PATH", "QT_QPA_PLATFORM_PLUGIN_PATH", "QT_QPA_PLATFORM" })
                psi.EnvironmentVariables.Remove(k);
            if (Directory.Exists(qt))
            {
                psi.EnvironmentVariables["QT_PLUGIN_PATH"] = qt;
                psi.EnvironmentVariables["QT_QPA_PLATFORM_PLUGIN_PATH"] = Path.Combine(qt, "platforms");
            }
            return System.Diagnostics.Process.Start(psi);
        }

        public static bool IsHooked =>
            Installed && File.Exists(ConfigFile) &&
            File.ReadAllLines(ConfigFile).Any(l => l.Trim().Equals(IncludeLine, StringComparison.OrdinalIgnoreCase));

        /// <summary>Makes config.txt include only our active.txt (backing up the original once).</summary>
        static void EnsureHooked()
        {
            Directory.CreateDirectory(FpsDir);
            if (IsHooked) return;
            if (File.Exists(ConfigFile) && !File.Exists(BackupFile))
                File.Copy(ConfigFile, BackupFile);
            File.WriteAllText(ConfigFile,
                "# Managed by FPS EQ. Your previous config is saved in FPS-EQ\\config.backup.txt\r\n" +
                IncludeLine + "\r\n", new UTF8Encoding(false));
        }

        /// <summary>Writes the preset. Equalizer APO picks up the change instantly.</summary>
        public static void Apply(string configText)
        {
            if (!Installed) throw new InvalidOperationException("Equalizer APO is not installed.");
            EnsureHooked();
            File.WriteAllText(ActiveFile, configText.Replace("\r\n", "\n").Replace("\n", "\r\n"), new UTF8Encoding(false));
        }

        public static void ApplyFlat() => Apply("# FPS EQ preset: Off\r\nPreamp: 0 dB\r\n");

        /// <summary>Restores the user's original config.txt and removes FPS EQ files.</summary>
        public static void Restore()
        {
            if (!Installed) return;
            if (File.Exists(BackupFile)) File.Copy(BackupFile, ConfigFile, true);
            else if (File.Exists(ConfigFile))
                File.WriteAllLines(ConfigFile, File.ReadAllLines(ConfigFile).Where(l => !l.Trim().Equals(IncludeLine, StringComparison.OrdinalIgnoreCase)));
            if (Directory.Exists(FpsDir)) Directory.Delete(FpsDir, true);
        }
    }
}
