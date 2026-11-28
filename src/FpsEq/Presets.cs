using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace FpsEq
{
    public enum FilterType { HP, LSC, PK, HSC }

    public class Band
    {
        public FilterType Type;
        public double Freq, Gain, Q;
        public Band(FilterType t, double f, double g, double q) { Type = t; Freq = f; Gain = g; Q = q; }
        public Band Clone() => new Band(Type, Freq, Gain, Q);
    }

    public class Preset
    {
        public string Id;          // stable key, e.g. "cs2"
        public string Name;        // display name
        public string Description;
        public List<Band> Bands;
        public string Category = "Games";
        public Preset(string id, string name, string desc, params Band[] bands)
        { Id = id; Name = name; Description = desc; Bands = bands.ToList(); }
        public List<Band> CloneBands() => Bands.Select(b => b.Clone()).ToList();
    }

    public static class PresetLibrary
    {
        static Band HP(double f) => new Band(FilterType.HP, f, 0, 0.71);
        static Band LS(double f, double g) => new Band(FilterType.LSC, f, g, 0.71);
        static Band HS(double f, double g) => new Band(FilterType.HSC, f, g, 0.71);
        static Band PK(double f, double g, double q) => new Band(FilterType.PK, f, g, q);

        public static readonly List<Preset> All = new List<Preset>
        {
            new Preset("universal", "Universal Footsteps", "Good default for any shooter: cuts explosion rumble, lifts footsteps and reloads.",
                HP(30), LS(100,-4), PK(300,1.5,1.2), PK(600,-2,1.0), PK(2500,3,1.2), PK(4500,3.5,1.5), HS(10000,1)),
            new Preset("cs2", "Counter-Strike 2", "Footsteps sit around 400 Hz-4 kHz; strong low cut keeps grenades from masking steps. In game: Headphones EQ, L/R isolation on.",
                HP(35), LS(120,-5), PK(250,2,1.4), PK(700,-2,1.2), PK(2000,2,1.0), PK(4000,4,1.4), PK(8000,1.5,1.0)),
            new Preset("valorant", "Valorant", "Clear steps and ability cues, tames harsh UI sounds. In game: HRTF on.",
                HP(35), LS(110,-4), PK(350,2,1.3), PK(900,-1.5,1.0), PK(2800,1.5,1.5), PK(5000,3.5,1.4), HS(9000,1.5)),
            new Preset("apex", "Apex Legends", "Loud low-end mix: heavy bass cut, boosts footsteps and shield cracks.",
                HP(40), LS(150,-6), PK(400,2.5,1.2), PK(1000,-1.5,1.0), PK(3000,3,1.2), PK(6000,3,1.3), HS(11000,1)),
            new Preset("cod", "Call of Duty / Warzone", "Tames explosions and vehicles, lifts footsteps on hard and soft surfaces. In game: Headphones mix.",
                HP(40), LS(140,-6), PK(250,1.5,1.2), PK(500,2,1.4), PK(1200,-2,1.0), PK(3500,3.5,1.3), PK(7000,2,1.2)),
            new Preset("fortnite", "Fortnite", "Cuts building and storm noise, lifts chest shimmer and steps. In game: 3D Headphones on.",
                HP(35), LS(120,-4), PK(400,1.5,1.2), PK(800,-2,1.0), PK(2500,2.5,1.2), PK(5500,3,1.4), HS(10000,2)),
            new Preset("r6", "Rainbow Six Siege", "Destruction-heavy: boosts floor creaks (200-500 Hz) and steps (3-5 kHz). In game: Night Mode.",
                HP(35), LS(100,-5), PK(220,2,1.0), PK(450,2,1.4), PK(1000,-2,1.2), PK(3500,3.5,1.3), PK(8000,1.5,1.0)),
            new Preset("pubg", "PUBG: Battlegrounds", "Keeps gunshot crack for direction, boosts grass and gravel steps.",
                HP(35), LS(110,-4), PK(300,1.5,1.2), PK(800,-1.5,1.0), PK(2500,2.5,1.2), PK(4500,3.5,1.4), HS(9000,1.5)),
            new Preset("battlefield", "Battlefield", "Huge low-end mix: aggressive rumble cut, keeps gun bark, lifts steps and callouts.",
                HP(45), LS(160,-6), PK(500,1.5,1.0), PK(1500,1.5,1.0), PK(3500,3,1.3), PK(6500,2,1.3), HS(11000,1)),
            new Preset("ow2", "Overwatch 2", "Readable ability voice lines and enemy steps, mild low cut. In game: Dolby Atmos for headphones optional.",
                HP(30), LS(100,-3), PK(400,1.5,1.2), PK(900,-1.5,1.0), PK(2000,2.5,1.0), PK(4500,3,1.4), HS(10000,1)),
            new Preset("tarkov", "Escape from Tarkov", "Very quiet steps: strong lift on step body and detail, big low cut. In game: Binaural audio on.",
                HP(40), LS(130,-6), PK(350,3,1.2), PK(800,-2,1.2), PK(2000,1.5,1.2), PK(4000,4.5,1.3), PK(7500,2,1.2)),
            new Preset("hunt", "Hunt: Showdown", "Ambient-heavy: boosts steps and reloads, cuts wind and water rumble.",
                HP(40), LS(130,-5), PK(300,2,1.2), PK(700,-1.5,1.0), PK(2500,2.5,1.2), PK(4500,3.5,1.3), HS(9000,1)),
            new Preset("finals", "The Finals", "Destruction chaos: cuts debris rumble, boosts steps, gadgets and reloads.",
                HP(40), LS(150,-6), PK(400,2,1.2), PK(1000,-1.5,1.0), PK(3000,3,1.2), PK(6000,2.5,1.3), HS(10000,1)),
            new Preset("deltaforce", "Delta Force", "Large-scale warfare: vehicle and explosion cut, lifts infantry steps.",
                HP(45), LS(150,-6), PK(350,2,1.2), PK(1000,-1.5,1.0), PK(3500,3.5,1.3), PK(6500,2,1.3)),
            new Preset("abi", "Arena Breakout: Infinite", "Extraction shooter with quiet steps; like Tarkov with a bit less treble.",
                HP(40), LS(130,-5), PK(350,3,1.2), PK(800,-2,1.2), PK(2500,2,1.2), PK(4000,4,1.3), PK(7500,1,1.2)),
            new Preset("rivals", "Marvel Rivals", "Hero shooter: readable ability cues and steps, light bass trim.",
                HP(30), LS(100,-3), PK(400,1.5,1.2), PK(900,-1.5,1.0), PK(2500,2,1.2), PK(5000,3,1.4), HS(10000,1)),
            new Preset("arena", "Generic Arena Shooter", "Fast arena shooters (Splitgate, Quake-likes): tighter bass, sharper steps and hit sounds.",
                HP(35), LS(110,-4), PK(350,1.5,1.2), PK(800,-1.5,1.0), PK(3000,3,1.2), PK(5500,2.5,1.3), HS(10000,1)),
        };

        static Preset C(string cat, Preset p) { p.Category = cat; return p; }
        public static readonly string[] Categories = { "Games", "Music", "Movies & TV", "Other" };

        static PresetLibrary()
        {
            All.AddRange(new[]
            {
                // ---- Music ----
                C("Music", new Preset("m_balanced", "Music: Balanced", "Gentle 'fun' curve for everyday listening: a little more bass and sparkle, nothing harsh.",
                    PK(60,2.5,0.8), PK(250,-1,1.0), PK(3000,-0.5,1.2), HS(10000,2))),
                C("Music", new Preset("m_bass", "Bass Boost", "Deep, punchy low end without muddying vocals.",
                    LS(105,6), PK(300,-1.5,1.0), PK(4000,1,1.2))),
                C("Music", new Preset("m_rock", "Rock", "Punchy kick, crunchy guitars and clear cymbals.",
                    LS(90,3), PK(400,-1.5,1.0), PK(2500,2,1.0), PK(5000,1.5,1.5), HS(10000,2.5))),
                C("Music", new Preset("m_pop", "Pop", "Forward vocals and tight bass for modern pop.",
                    LS(80,2), PK(250,-1,1.0), PK(1500,1,1.0), PK(3500,2,1.2), HS(10000,1.5))),
                C("Music", new Preset("m_edm", "Electronic / EDM", "Big sub-bass and crisp highs for electronic music.",
                    PK(50,5,0.8), PK(150,1.5,1.0), PK(500,-2,1.0), PK(6000,1.5,1.0), HS(12000,3))),
                C("Music", new Preset("m_hiphop", "Hip-Hop / Rap", "Heavy 808s and clear vocals.",
                    PK(55,5,0.9), PK(120,2,1.0), PK(400,-2,1.0), PK(2000,1,1.0), PK(4000,1.5,1.4))),
                C("Music", new Preset("m_jazz", "Jazz", "Warm double bass, natural horns and soft cymbals.",
                    LS(100,2), PK(500,1,0.8), PK(3000,-1,1.0), HS(10000,1))),
                C("Music", new Preset("m_classical", "Classical", "Wide, natural orchestra with airy highs and a touch of warmth.",
                    LS(80,1.5), PK(2500,-1,0.8), HS(9000,2))),
                C("Music", new Preset("m_vocal", "Acoustic & Vocals", "Clear voices and instruments for acoustic, singer-songwriter and podcasts with music.",
                    HP(40), LS(120,-1.5), PK(300,-1,1.0), PK(2500,2.5,1.0), PK(5000,1.5,1.5))),
                C("Music", new Preset("m_lofi", "Lo-fi / Chill", "Warm and relaxed: softer highs for long listening sessions.",
                    LS(120,2.5), PK(800,1,0.8), PK(4000,-1.5,1.0), HS(9000,-2.5))),

                // ---- Movies & TV ----
                C("Movies & TV", new Preset("v_movie", "Movie / Cinema", "Cinematic rumble and clear dialogue, like a good theatre.",
                    PK(45,4,0.8), PK(300,-1,1.0), PK(2500,2,1.0), HS(10000,1.5))),
                C("Movies & TV", new Preset("v_action", "Action Movie", "Explosions with impact, gunfire with bite, dialogue still on top.",
                    PK(50,5,0.8), PK(400,-2,1.0), PK(2000,2,1.0), PK(5000,2,1.2), HS(11000,1.5))),
                C("Movies & TV", new Preset("v_dialogue", "Dialogue Boost", "Makes speech easy to follow in shows and films with quiet voices.",
                    HP(60), LS(150,-3), PK(1500,2,0.8), PK(3000,3,1.0), HS(9000,-1))),
                C("Movies & TV", new Preset("v_night", "Night Mode", "Late-night watching: less boomy bass, clearer voices at low volume.",
                    HP(70), LS(160,-6), PK(2500,3,0.9), HS(8000,-1))),
                C("Movies & TV", new Preset("v_anime", "Anime / Cartoons", "Bright voices and lively music for animated shows.",
                    LS(90,1.5), PK(350,-1,1.0), PK(3000,2.5,1.0), HS(10000,2))),

                // ---- Other ----
                C("Other", new Preset("o_voice", "Voice Chat / Calls", "Clear teammates on Discord, Teams and calls; removes rumble.",
                    HP(100), PK(300,-2,1.0), PK(2000,3,0.9), PK(4000,2,1.2), HS(9000,-2))),
                C("Other", new Preset("o_podcast", "Podcast / Audiobook", "Warm, clear spoken word that's easy on the ears for hours.",
                    HP(60), LS(150,-1), PK(1000,1,0.8), PK(3000,2,1.0), HS(9000,-2))),
                C("Other", new Preset("o_loud", "Low Volume Loudness", "For quiet listening: lifts bass and treble the way your ears lose them at low volume.",
                    LS(100,6), HS(9000,4))),
                C("Other", new Preset("o_treble", "Treble Boost", "More detail and air for dark-sounding headphones.",
                    PK(3500,1.5,1.0), HS(8000,4))),
                C("Other", new Preset("o_flat", "Flat (headset balance only)", "No EQ curve. Use with 'Balance my headset' for an accurate, neutral sound.")),
            });
        }

        public static Preset Find(string id) => All.FirstOrDefault(p => p.Id == id);
    }

    public static class Dsp
    {
        const double Fs = 48000;

        static void Coeffs(Band b, double gain, out double[] num, out double[] den)
        {
            double A = Math.Pow(10, gain / 40), w = 2 * Math.PI * b.Freq / Fs, c = Math.Cos(w), s = Math.Sin(w), al = s / (2 * b.Q);
            switch (b.Type)
            {
                case FilterType.PK:
                    num = new[] { 1 + al * A, -2 * c, 1 - al * A }; den = new[] { 1 + al / A, -2 * c, 1 - al / A }; break;
                case FilterType.LSC:
                {
                    double sa = 2 * Math.Sqrt(A) * al;
                    num = new[] { A * ((A + 1) - (A - 1) * c + sa), 2 * A * ((A - 1) - (A + 1) * c), A * ((A + 1) - (A - 1) * c - sa) };
                    den = new[] { (A + 1) + (A - 1) * c + sa, -2 * ((A - 1) + (A + 1) * c), (A + 1) + (A - 1) * c - sa };
                    break;
                }
                case FilterType.HSC:
                {
                    double sa = 2 * Math.Sqrt(A) * al;
                    num = new[] { A * ((A + 1) + (A - 1) * c + sa), -2 * A * ((A - 1) + (A + 1) * c), A * ((A + 1) + (A - 1) * c - sa) };
                    den = new[] { (A + 1) - (A - 1) * c + sa, 2 * ((A - 1) - (A + 1) * c), (A + 1) - (A - 1) * c - sa };
                    break;
                }
                default: // HP
                    num = new[] { (1 + c) / 2, -(1 + c), (1 + c) / 2 }; den = new[] { 1 + al, -2 * c, 1 - al }; break;
            }
        }

        /// <summary>Magnitude response in dB at frequency f, with gains scaled by intensity.</summary>
        public static double Response(IList<Band> bands, double intensity, double f)
        {
            double w = 2 * Math.PI * f / Fs;
            double cr = Math.Cos(w), ci = -Math.Sin(w);           // z^-1
            double c2r = Math.Cos(2 * w), c2i = -Math.Sin(2 * w);  // z^-2
            double mag = 1;
            foreach (var b in bands)
            {
                Coeffs(b, b.Gain * intensity, out var n, out var d);
                double nr = n[0] + n[1] * cr + n[2] * c2r, ni = n[1] * ci + n[2] * c2i;
                double dr = d[0] + d[1] * cr + d[2] * c2r, di = d[1] * ci + d[2] * c2i;
                mag *= Math.Sqrt(nr * nr + ni * ni) / Math.Sqrt(dr * dr + di * di);
            }
            return 20 * Math.Log10(mag);
        }

        public static double PeakBoost(IList<Band> bands, double intensity)
        {
            double mx = 0;
            for (int i = 0; i <= 400; i++)
                mx = Math.Max(mx, Response(bands, intensity, 20 * Math.Pow(1000, i / 400.0)));
            return mx;
        }

        /// <summary>Preamp that guarantees no clipping: -(peak + 0.5 dB), rounded down to 0.5 dB.</summary>
        public static double SafePreamp(IList<Band> bands, double intensity)
        {
            if (bands.Count == 0) return 0;
            return -Math.Ceiling((PeakBoost(bands, intensity) + 0.5) * 2) / 2;
        }

        public static string ToApoConfig(string name, IList<Band> bands, double intensity, double extraVolumeDb)
        {
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.AppendLine("# FPS EQ preset: " + name);
            sb.AppendLine("# Generated by FPS EQ app. Edit presets in the app, not here.");
            double pre = SafePreamp(bands, intensity) + extraVolumeDb;
            sb.AppendLine(string.Format(inv, "Preamp: {0:0.0} dB", pre));
            foreach (var b in bands)
            {
                if (b.Type == FilterType.HP)
                    sb.AppendLine(string.Format(inv, "Filter: ON HP Fc {0:0} Hz Q {1:0.00}", b.Freq, b.Q));
                else
                    sb.AppendLine(string.Format(inv, "Filter: ON {0} Fc {1:0} Hz Gain {2:0.0} dB Q {3:0.00}", b.Type, b.Freq, b.Gain * intensity, b.Q));
            }
            return sb.ToString();
        }
    }
}
