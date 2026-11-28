using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace FpsEq
{
    public class SquigPhone
    {
        public string Display;   // "HyperX Cloud Core Wireless"
        public string File;      // measurement base name (without " L.txt")
        public override string ToString() => Display;
    }

    /// <summary>
    /// Reads a squig.link (CrinGraph) database: config.js -> DIR + targets, DIR/phone_book.json -> headsets,
    /// DIR/&lt;file&gt; L.txt / R.txt -> measurements, DIR/&lt;name&gt; Target.txt -> target curves.
    /// </summary>
    public class SquigSource
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public const string DefaultUrl = "https://gadgetrytech.squig.link/headsets/";

        public string BaseUrl;          // ends with '/'
        public string DataDir = "data/";
        public string ShareName;        // from ?share=..., if the user pasted a share link
        public List<SquigPhone> Phones = new List<SquigPhone>();
        public List<string> Targets = new List<string>();

        static string CacheDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FPS-EQ", "cache");

        /// <summary>Accepts any squig.link URL (site root, share link, index.html) and normalises it.</summary>
        public static SquigSource FromUrl(string url)
        {
            url = (url ?? "").Trim();
            if (url.Length == 0) url = DefaultUrl;
            if (!url.StartsWith("http", StringComparison.OrdinalIgnoreCase)) url = "https://" + url;
            var u = new Uri(url);
            var s = new SquigSource();
            var q = u.Query.TrimStart('?').Split('&').Select(p => p.Split('=')).FirstOrDefault(p => p.Length == 2 && p[0] == "share");
            if (q != null) s.ShareName = Uri.UnescapeDataString(q[1]).Split(',')[0].Replace('_', ' ').Trim();
            string path = u.AbsolutePath;
            if (!path.EndsWith("/")) path = path.Substring(0, path.LastIndexOf('/') + 1);
            s.BaseUrl = u.GetLeftPart(UriPartial.Authority) + path;
            return s;
        }

        static WebClient Client()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var wc = new WebClient { Encoding = Encoding.UTF8 };
            wc.Headers[HttpRequestHeader.UserAgent] = "FPS-EQ/1.2 (Windows)";
            return wc;
        }

        static string Get(string url)
        {
            using (var wc = Client()) return wc.DownloadString(url);
        }

        static string Enc(string name) => Uri.EscapeDataString(name).Replace("%2F", "/");

        /// <summary>Downloads config.js and phone_book.json. Throws with a friendly message on failure.</summary>
        public void Load()
        {
            string config = "";
            try { config = Get(BaseUrl + "config.js"); } catch { /* some sites keep defaults */ }
            var dm = Regex.Match(config, @"\bDIR\s*=\s*[""']([^""']+)[""']");
            if (dm.Success) DataDir = dm.Groups[1].Value.TrimStart('/');
            if (!DataDir.EndsWith("/")) DataDir += "/";

            // Target names: every files:[ "...", ... ] list inside the targets block.
            var tblock = Regex.Match(config, @"targets\s*=\s*\[(.*?)\]\s*;", RegexOptions.Singleline);
            var src = tblock.Success ? tblock.Groups[1].Value : config;
            foreach (Match fm in Regex.Matches(src, @"files\s*:\s*\[([^\]]*)\]"))
                foreach (Match nm in Regex.Matches(fm.Groups[1].Value, @"[""']([^""']+)[""']"))
                    if (!Targets.Contains(nm.Groups[1].Value)) Targets.Add(nm.Groups[1].Value);

            string json;
            try { json = Get(BaseUrl + DataDir + "phone_book.json"); }
            catch (Exception ex) { throw new Exception("Couldn't load the headset list from " + BaseUrl + " (" + ex.Message + ")"); }

            object[] root;
            try { root = Json.Parse(json) as object[]; } catch { root = null; }
            if (root == null) throw new Exception("That site's headset list is in an unexpected format.");
            foreach (var bo in root.OfType<Dictionary<string, object>>())
            {
                string brand = bo.TryGetValue("name", out var bn) ? bn as string ?? "" : "";
                if (!bo.TryGetValue("phones", out var po) || !(po is object[] phones)) continue;
                foreach (var ph in phones)
                {
                    if (ph is string sname) { Add(brand, sname, sname, null); continue; }
                    if (!(ph is Dictionary<string, object> d)) continue;
                    string name = d.TryGetValue("name", out var n) ? n as string ?? "" : "";
                    object fo = d.TryGetValue("file", out var f) ? f : null;
                    object[] suffix = d.TryGetValue("suffix", out var sf) ? sf as object[] : null;
                    if (fo is string fs) Add(brand, name, fs, null);
                    else if (fo is object[] fa)
                        for (int i = 0; i < fa.Length; i++)
                            if (fa[i] is string fi) Add(brand, name, fi, suffix != null && i < suffix.Length ? suffix[i] as string : null);
                }
            }
            Phones = Phones.GroupBy(p => p.File).Select(g => g.First()).OrderBy(p => p.Display, StringComparer.OrdinalIgnoreCase).ToList();
            if (Phones.Count == 0) throw new Exception("No headsets found on " + BaseUrl);
        }

        void Add(string brand, string name, string file, string suffix)
        {
            string disp = name.StartsWith(brand, StringComparison.OrdinalIgnoreCase) || brand.Length == 0 ? name : brand + " " + name;
            if (!string.IsNullOrEmpty(suffix)) disp += " " + suffix;
            Phones.Add(new SquigPhone { Display = disp.Trim(), File = file });
        }

        public SquigPhone FindShared()
        {
            if (string.IsNullOrEmpty(ShareName)) return null;
            Func<string, string> norm = x => Regex.Replace(x.ToLowerInvariant(), @"[^a-z0-9]", "");
            var key = norm(ShareName);
            return Phones.FirstOrDefault(p => norm(p.File) == key) ?? Phones.FirstOrDefault(p => norm(p.Display) == key)
                ?? Phones.FirstOrDefault(p => norm(p.Display).Contains(key));
        }

        // ---------- curves ----------

        /// <summary>Parses a frequency response text file (REW export or plain "freq dB" lines).</summary>
        public static List<double[]> ParseCurve(string text)
        {
            var pts = new List<double[]>();
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0 || !(char.IsDigit(line[0]) || line[0] == '.')) continue;
                var parts = line.Split(new[] { '\t', ' ', ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 2) continue;
                if (double.TryParse(parts[0], NumberStyles.Float, Inv, out var f) &&
                    double.TryParse(parts[1], NumberStyles.Float, Inv, out var db) && f > 0 && !double.IsNaN(db))
                    pts.Add(new[] { f, db });
            }
            pts.Sort((a, b) => a[0].CompareTo(b[0]));
            return pts;
        }

        string Cached(string relPath)
        {
            string safe = Regex.Replace(new Uri(BaseUrl).Host + "_" + relPath, @"[^A-Za-z0-9._ -]", "_");
            string file = Path.Combine(CacheDir, safe);
            if (File.Exists(file)) return File.ReadAllText(file);
            string text = Get(BaseUrl + DataDir + Enc(relPath));
            Directory.CreateDirectory(CacheDir);
            File.WriteAllText(file, text);
            return text;
        }

        /// <summary>Average of the L and R measurements (whichever exist), in dB.</summary>
        public List<double[]> LoadMeasurement(SquigPhone p)
        {
            var chans = new List<List<double[]>>();
            foreach (var ch in new[] { " L.txt", " R.txt" })
                try { var c = ParseCurve(Cached(p.File + ch)); if (c.Count > 10) chans.Add(c); } catch { }
            if (chans.Count == 0)
                try { var c = ParseCurve(Cached(p.File + ".txt")); if (c.Count > 10) chans.Add(c); } catch { }
            if (chans.Count == 0) throw new Exception("No measurement found for " + p.Display + " on this site.");
            if (chans.Count == 1) return chans[0];
            var grid = AutoEq.Grid();
            var a = AutoEq.Resample(chans[0], grid); var b = AutoEq.Resample(chans[1], grid);
            return grid.Select((f, i) => new[] { f, (a[i] + b[i]) / 2 }).ToList();
        }

        public List<double[]> LoadTarget(string name)
        {
            var c = ParseCurve(Cached(name + " Target.txt"));
            if (c.Count < 10) throw new Exception("Target \"" + name + "\" couldn't be read.");
            return c;
        }
    }

    /// <summary>Fits parametric EQ filters that move a measured response toward a target (AutoEQ-style).</summary>
    public static class AutoEq
    {
        public const double FitMax = 10000;   // headset measurements above ~10 kHz aren't reliable enough to EQ
        const double MaxBoost = 6, MaxCut = -12;

        public static double[] Grid()
        {
            var g = new List<double>();
            for (double f = 20; f <= 20000; f *= Math.Pow(2, 1.0 / 24)) g.Add(f);
            return g.ToArray();
        }

        public static double[] Resample(List<double[]> curve, double[] grid)
        {
            var r = new double[grid.Length];
            int j = 0;
            for (int i = 0; i < grid.Length; i++)
            {
                double f = grid[i];
                if (f <= curve[0][0]) { r[i] = curve[0][1]; continue; }
                if (f >= curve[curve.Count - 1][0]) { r[i] = curve[curve.Count - 1][1]; continue; }
                while (j < curve.Count - 2 && curve[j + 1][0] < f) j++;
                double f0 = Math.Log(curve[j][0]), f1 = Math.Log(curve[j + 1][0]), t = (Math.Log(f) - f0) / (f1 - f0);
                r[i] = curve[j][1] + t * (curve[j + 1][1] - curve[j][1]);
            }
            return r;
        }

        /// <summary>Shifts a curve so its average between 300 Hz and 3 kHz is 0 dB.</summary>
        public static double[] Normalize(double[] db, double[] grid)
        {
            var idx = Enumerable.Range(0, grid.Length).Where(i => grid[i] >= 300 && grid[i] <= 3000).ToList();
            double m = idx.Average(i => db[i]);
            return db.Select(v => v - m).ToArray();
        }

        static double[] Smooth(double[] v, int halfWidth)
        {
            var r = new double[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                int a = Math.Max(0, i - halfWidth), b = Math.Min(v.Length - 1, i + halfWidth);
                double s = 0; for (int k = a; k <= b; k++) s += v[k];
                r[i] = s / (b - a + 1);
            }
            return r;
        }

        /// <summary>Returns correction filters (low shelf + peaks) for measurement -> target.</summary>
        public static List<Band> Fit(List<double[]> measurement, List<double[]> target, int maxFilters = 10)
        {
            var grid = Grid();
            var m = Normalize(Resample(measurement, grid), grid);
            var t = Normalize(Resample(target, grid), grid);
            var want = Smooth(grid.Select((f, i) => t[i] - m[i]).ToArray(), 2);   // ~1/6 octave smoothing
            for (int i = 0; i < grid.Length; i++)
            {
                if (grid[i] > FitMax) want[i] *= Math.Max(0, 1 - Math.Log(grid[i] / FitMax, 2));  // fade out above 10 kHz
                want[i] = Math.Max(MaxCut, Math.Min(MaxBoost, want[i]));
            }

            var bands = new List<Band>();
            // Bass trend with one low shelf.
            var low = Enumerable.Range(0, grid.Length).Where(i => grid[i] >= 25 && grid[i] <= 90).Select(i => want[i]).DefaultIfEmpty(0).Average();
            if (Math.Abs(low) > 1) bands.Add(new Band(FilterType.LSC, 105, Math.Round(Math.Max(MaxCut, Math.Min(MaxBoost, low)), 1), 0.7));

            for (int n = 0; n < maxFilters; n++)
            {
                var res = Residual(want, bands, grid);
                int best = -1; double bestAbs = 0;
                for (int i = 0; i < grid.Length; i++)
                    if (grid[i] >= 30 && grid[i] <= FitMax && Math.Abs(res[i]) > bestAbs) { bestAbs = Math.Abs(res[i]); best = i; }
                if (best < 0 || bestAbs < 1.0) break;

                double g = res[best], half = g / 2;
                int lo = best, hi = best;
                while (lo > 0 && Math.Sign(res[lo]) == Math.Sign(g) && Math.Abs(res[lo]) > Math.Abs(half)) lo--;
                while (hi < grid.Length - 1 && Math.Sign(res[hi]) == Math.Sign(g) && Math.Abs(res[hi]) > Math.Abs(half)) hi++;
                double bw = Math.Max(0.15, Math.Log(grid[hi] / grid[lo], 2));
                double q = Math.Sqrt(Math.Pow(2, bw)) / (Math.Pow(2, bw) - 1);
                q = Math.Max(0.5, Math.Min(5, q));
                bands.Add(new Band(FilterType.PK, Math.Round(grid[best]), g, q));
            }

            // Refine gains a few times (each filter pulled toward the residual at its centre).
            for (int pass = 0; pass < 6; pass++)
            {
                foreach (var b in bands)
                {
                    var res = Residual(want, bands, grid);
                    int i = Nearest(grid, b.Type == FilterType.LSC ? 50 : b.Freq);
                    b.Gain = Math.Max(MaxCut, Math.Min(MaxBoost, b.Gain + 0.7 * res[i]));
                }
            }
            foreach (var b in bands) { b.Gain = Math.Round(b.Gain, 1); b.Q = Math.Round(b.Q, 2); }
            return bands.Where(b => Math.Abs(b.Gain) >= 0.3).ToList();
        }

        static int Nearest(double[] grid, double f)
        {
            int best = 0;
            for (int i = 1; i < grid.Length; i++) if (Math.Abs(Math.Log(grid[i] / f)) < Math.Abs(Math.Log(grid[best] / f))) best = i;
            return best;
        }

        static double[] Residual(double[] want, List<Band> bands, double[] grid) =>
            grid.Select((f, i) => want[i] - Dsp.Response(bands, 1, f)).ToArray();

        /// <summary>Measurement after correction, normalised (for the graph).</summary>
        public static List<double[]> Normalized(List<double[]> curve)
        {
            var grid = Grid();
            var v = Normalize(Resample(curve, grid), grid);
            return grid.Select((f, i) => new[] { f, v[i] }).ToList();
        }
    }
}
