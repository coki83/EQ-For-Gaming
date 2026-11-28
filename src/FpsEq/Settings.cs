using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace FpsEq
{
    /// <summary>Per-user settings and custom band edits, stored in %APPDATA%\FPS-EQ\settings.ini.</summary>
    public class Settings
    {
        public string SelectedId = "universal";
        public int IntensityPercent = 100;
        public bool Bypassed;
        public int VolumeBoostDb = 0, MaxBoostDb = 12;
        public bool SafeBoost, StartWithWindows, StartMinimized = true, CloseToTray;
        // Headset correction (squig.link)
        public string SquigUrl = SquigSource.DefaultUrl;
        public string HeadsetFile = "", HeadsetName = "", TargetName = "";
        public bool HeadsetOn;
        public List<Band> HeadsetBands = new List<Band>();
        public Dictionary<string, List<Band>> Custom = new Dictionary<string, List<Band>>();

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FPS-EQ");
        static string FilePath => Path.Combine(Dir, "settings.ini");

        public static Settings Load()
        {
            var s = new Settings();
            try
            {
                if (!File.Exists(FilePath)) return s;
                foreach (var raw in File.ReadAllLines(FilePath))
                {
                    int eq = raw.IndexOf('=');
                    if (eq < 0) continue;
                    string k = raw.Substring(0, eq).Trim(), v = raw.Substring(eq + 1).Trim();
                    if (k == "selected") s.SelectedId = v;
                    else if (k == "intensity" && int.TryParse(v, out var i)) s.IntensityPercent = Math.Max(0, Math.Min(150, i));
                    else if (k == "bypassed") s.Bypassed = v == "1";
                    else if (k == "boost" && int.TryParse(v, out var bo)) s.VolumeBoostDb = Math.Max(0, Math.Min(24, bo));
                    else if (k == "maxboost" && int.TryParse(v, out var mb)) s.MaxBoostDb = Math.Max(6, Math.Min(24, mb));
                    else if (k == "safeboost") s.SafeBoost = v == "1";
                    else if (k == "autostart") s.StartWithWindows = v == "1";
                    else if (k == "startmin") s.StartMinimized = v == "1";
                    else if (k == "closetray") s.CloseToTray = v == "1";
                    else if (k == "squig") s.SquigUrl = v;
                    else if (k == "hp.file") s.HeadsetFile = v;
                    else if (k == "hp.name") s.HeadsetName = v;
                    else if (k == "hp.target") s.TargetName = v;
                    else if (k == "hp.on") s.HeadsetOn = v == "1";
                    else if (k == "hp.bands") s.HeadsetBands = ParseBands(v) ?? new List<Band>();
                    else if (k.StartsWith("bands.")) { var b = ParseBands(v); if (b != null) s.Custom[k.Substring(6)] = b; }
                }
            }
            catch { }
            return s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                var sb = new StringBuilder();
                sb.AppendLine("selected=" + SelectedId);
                sb.AppendLine("intensity=" + IntensityPercent);
                sb.AppendLine("bypassed=" + (Bypassed ? "1" : "0"));
                sb.AppendLine("boost=" + VolumeBoostDb);
                sb.AppendLine("maxboost=" + MaxBoostDb);
                sb.AppendLine("safeboost=" + (SafeBoost ? "1" : "0"));
                sb.AppendLine("autostart=" + (StartWithWindows ? "1" : "0"));
                sb.AppendLine("startmin=" + (StartMinimized ? "1" : "0"));
                sb.AppendLine("closetray=" + (CloseToTray ? "1" : "0"));
                sb.AppendLine("squig=" + SquigUrl);
                sb.AppendLine("hp.file=" + HeadsetFile);
                sb.AppendLine("hp.name=" + HeadsetName);
                sb.AppendLine("hp.target=" + TargetName);
                sb.AppendLine("hp.on=" + (HeadsetOn ? "1" : "0"));
                sb.AppendLine("hp.bands=" + BandsToString(HeadsetBands));
                foreach (var kv in Custom)
                    sb.AppendLine("bands." + kv.Key + "=" + string.Join(";", kv.Value.Select(b =>
                        string.Format(Inv, "{0},{1},{2},{3}", b.Type, b.Freq, b.Gain, b.Q))));
                File.WriteAllText(FilePath, sb.ToString(), new UTF8Encoding(false));
            }
            catch { }
        }

        static string BandsToString(List<Band> bands) => string.Join(";", bands.Select(b =>
            string.Format(Inv, "{0},{1},{2},{3}", b.Type, b.Freq, b.Gain, b.Q)));

        static List<Band> ParseBands(string v)
        {
            try
            {
                var list = new List<Band>();
                foreach (var part in v.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var f = part.Split(',');
                    list.Add(new Band((FilterType)Enum.Parse(typeof(FilterType), f[0]),
                        double.Parse(f[1], Inv), double.Parse(f[2], Inv), double.Parse(f[3], Inv)));
                }
                return list;
            }
            catch { return null; }
        }
    }
}
