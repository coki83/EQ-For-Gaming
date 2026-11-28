using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace FpsEq
{
    /// <summary>Draws the EQ frequency response (20 Hz - 20 kHz, -12..+12 dB) with highlighted footstep zones.</summary>
    public class CurveView : Control
    {
        public IList<Band> Bands = new List<Band>();
        public double Intensity = 1;
        public bool Bypassed;
        public float Scale_ = 1f;
        public List<double[]> Overlay;   // optional: raw headset response (normalised)
        public string OverlayLabel;

        const double MinF = 20, MaxF = 20000, Range = 12;

        public CurveView()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            BackColor = Theme.Panel;
        }

        float X(double f, Rectangle r) => r.Left + (float)(Math.Log10(f / MinF) / Math.Log10(MaxF / MinF) * r.Width);
        float Y(double db, Rectangle r) => r.Top + (float)((Range - db) / (2 * Range) * r.Height);

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            int sc(int v) => (int)(v * Scale_);
            var r = new Rectangle(sc(46), sc(14), Width - sc(62), Height - sc(40));
            if (r.Width < 50 || r.Height < 50) return;

            using (var zone = new SolidBrush(Color.FromArgb(28, Theme.Accent2)))
            using (var zoneFont = new Font(Font.FontFamily, 7.5f))
            using (var zoneText = new SolidBrush(Color.FromArgb(150, Theme.Accent2)))
            {
                g.FillRectangle(zone, X(250, r), r.Top, X(600, r) - X(250, r), r.Height);
                g.FillRectangle(zone, X(2000, r), r.Top, X(6000, r) - X(2000, r), r.Height);
                g.DrawString("step body", zoneFont, zoneText, X(250, r) + 3, r.Top + 2);
                g.DrawString("step detail", zoneFont, zoneText, X(2000, r) + 3, r.Top + 2);
            }

            using (var grid = new Pen(Theme.Grid))
            using (var axis = new Pen(Theme.GridStrong))
            using (var txt = new SolidBrush(Theme.TextDim))
            using (var small = new Font(Font.FontFamily, 8f))
            {
                foreach (var f in new double[] { 20, 50, 100, 200, 500, 1000, 2000, 5000, 10000, 20000 })
                {
                    float x = X(f, r);
                    g.DrawLine(grid, x, r.Top, x, r.Bottom);
                    string s = f >= 1000 ? (f / 1000) + "k" : f.ToString();
                    var sz = g.MeasureString(s, small);
                    g.DrawString(s, small, txt, x - sz.Width / 2, r.Bottom + 4);
                }
                for (int db = -12; db <= 12; db += 3)
                {
                    float y = Y(db, r);
                    g.DrawLine(db == 0 ? axis : grid, r.Left, y, r.Right, y);
                    string s = (db > 0 ? "+" : "") + db;
                    var sz = g.MeasureString(s, small);
                    g.DrawString(s, small, txt, r.Left - sz.Width - 4, y - sz.Height / 2);
                }
            }

            if (Overlay != null && Overlay.Count > 1)
            {
                var op = Overlay.Where(p => p[0] >= MinF && p[0] <= MaxF)
                    .Select(p => new PointF(X(p[0], r), Y(Math.Max(-Range, Math.Min(Range, p[1])), r))).ToArray();
                if (op.Length > 1)
                    using (var pen = new Pen(Color.FromArgb(150, Theme.TextDim), 1.5f) { DashStyle = DashStyle.Dash })
                        g.DrawLines(pen, op);
                if (!string.IsNullOrEmpty(OverlayLabel))
                    using (var f = new Font(Font.FontFamily, 8f))
                    using (var br = new SolidBrush(Theme.TextDim))
                    {
                        var sz = g.MeasureString(OverlayLabel, f);
                        g.DrawString(OverlayLabel, f, br, r.Right - sz.Width - 4, r.Bottom - sz.Height - 4);
                    }
            }

            var pts = new List<PointF>();
            for (int i = 0; i <= r.Width; i += 2)
            {
                double f = MinF * Math.Pow(MaxF / MinF, (double)i / r.Width);
                double db = Bypassed ? 0 : Dsp.Response(Bands, Intensity, f);
                db = Math.Max(-Range, Math.Min(Range, db));
                pts.Add(new PointF(r.Left + i, Y(db, r)));
            }
            if (pts.Count > 1)
            {
                var fill = new List<PointF>(pts) { new PointF(pts[pts.Count - 1].X, Y(0, r)), new PointF(pts[0].X, Y(0, r)) };
                var col = Bypassed ? Theme.TextDim : Theme.Accent;
                using (var b = new SolidBrush(Color.FromArgb(45, col))) g.FillPolygon(b, fill.ToArray());
                using (var p = new Pen(col, 2.5f)) g.DrawLines(p, pts.ToArray());
            }

            if (!Bypassed)
            {
                using (var dot = new SolidBrush(Theme.Text))
                    foreach (var b in Bands)
                    {
                        if (b.Freq < MinF || b.Freq > MaxF) continue;
                        float x = X(b.Freq, r), y = Y(Math.Max(-Range, Math.Min(Range, Dsp.Response(Bands, Intensity, b.Freq))), r);
                        g.FillEllipse(dot, x - 3.5f, y - 3.5f, 7, 7);
                    }
            }
            else
            {
                using (var f = new Font(Font.FontFamily, 14f, FontStyle.Bold))
                using (var br = new SolidBrush(Theme.TextDim))
                {
                    const string s = "EQ OFF (bypassed)";
                    var sz = g.MeasureString(s, f);
                    g.DrawString(s, f, br, r.Left + (r.Width - sz.Width) / 2, Y(0, r) - sz.Height - 8);
                }
            }
        }
    }

    public static class Theme
    {
        public static readonly Color Back = Color.FromArgb(17, 19, 24);
        public static readonly Color Panel = Color.FromArgb(24, 27, 34);
        public static readonly Color Panel2 = Color.FromArgb(33, 37, 46);
        public static readonly Color Grid = Color.FromArgb(40, 45, 56);
        public static readonly Color GridStrong = Color.FromArgb(85, 92, 108);
        public static readonly Color Text = Color.FromArgb(230, 233, 240);
        public static readonly Color TextDim = Color.FromArgb(140, 148, 165);
        public static readonly Color Accent = Color.FromArgb(255, 70, 85);
        public static readonly Color Accent2 = Color.FromArgb(80, 220, 255);
        public static readonly Color Good = Color.FromArgb(90, 210, 130);
        public static readonly Color Warn = Color.FromArgb(255, 190, 70);
    }
}
