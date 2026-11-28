using System;
using System.Drawing;
using System.Windows.Forms;

namespace FpsEq
{
    public class SettingsForm : Form
    {
        readonly float dpi;
        int S(int px) => (int)Math.Round(px * dpi);

        public readonly CheckBox ChkStartup = new CheckBox(), ChkMinimized = new CheckBox(),
                                 ChkCloseToTray = new CheckBox(), ChkSafeBoost = new CheckBox();
        public readonly TrackBar TrkMaxBoost = new TrackBar();
        readonly Label lblMax = new Label();

        public SettingsForm(Settings s, float scale)
        {
            dpi = scale;
            Text = "FPS EQ settings";
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            Font = new Font("Segoe UI", 9.5f);
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Theme.Back; ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(S(480), S(420));

            int y = S(16);
            Label Section(string t)
            {
                var l = new Label { Text = t, AutoSize = true, ForeColor = Theme.Accent2, Font = new Font("Segoe UI Semibold", 9f), Location = new Point(S(18), y) };
                Controls.Add(l); y += S(28); return l;
            }
            void Check(CheckBox c, string text, bool value, string hint)
            {
                c.Text = text; c.Checked = value; c.AutoSize = true; c.ForeColor = Theme.Text; c.Location = new Point(S(20), y);
                Controls.Add(c); y += S(24);
                if (hint != null)
                {
                    Controls.Add(new Label { Text = hint, ForeColor = Theme.TextDim, Location = new Point(S(38), y), Size = new Size(S(420), S(34)) });
                    y += S(36);
                }
                else y += S(8);
            }

            Section("STARTUP");
            Check(ChkStartup, "Start FPS EQ with Windows", s.StartWithWindows, "Opens at sign-in without the admin prompt. The EQ itself works even without this.");
            Check(ChkMinimized, "Start minimized to the tray", s.StartMinimized, null);
            Check(ChkCloseToTray, "Closing the window keeps FPS EQ in the tray", s.CloseToTray, null);

            y += S(6);
            Section("VOLUME");
            Controls.Add(new Label { Text = "Maximum volume boost", AutoSize = true, Location = new Point(S(20), y + S(6)) });
            TrkMaxBoost.Minimum = 6; TrkMaxBoost.Maximum = 24; TrkMaxBoost.TickFrequency = 3; TrkMaxBoost.SmallChange = 1; TrkMaxBoost.LargeChange = 3;
            TrkMaxBoost.Value = Math.Max(6, Math.Min(24, s.MaxBoostDb));
            TrkMaxBoost.AutoSize = false; TrkMaxBoost.Size = new Size(S(200), S(36)); TrkMaxBoost.Location = new Point(S(190), y); TrkMaxBoost.BackColor = Theme.Back;
            lblMax.AutoSize = true; lblMax.Location = new Point(S(400), y + S(6));
            TrkMaxBoost.ValueChanged += (a, b) => lblMax.Text = "+" + TrkMaxBoost.Value + " dB";
            lblMax.Text = "+" + TrkMaxBoost.Value + " dB";
            Controls.Add(TrkMaxBoost); Controls.Add(lblMax);
            y += S(46);
            Check(ChkSafeBoost, "Prevent distortion (limit boost so loud sounds never clip)", s.SafeBoost,
                "Off = louder, but very loud moments (explosions, drops) may crackle.");

            var ok = new Button { Text = "Save", DialogResult = DialogResult.OK, Size = new Size(S(110), S(36)), Location = new Point(S(352), S(370)) };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Size = new Size(S(110), S(36)), Location = new Point(S(232), S(370)) };
            foreach (var b in new[] { ok, cancel })
            {
                b.FlatStyle = FlatStyle.Flat; b.ForeColor = Theme.Text; b.Cursor = Cursors.Hand;
                b.FlatAppearance.BorderColor = b == ok ? Theme.Accent : Theme.GridStrong; b.BackColor = b == ok ? Theme.Accent : Theme.Panel2;
            }
            Controls.Add(ok); Controls.Add(cancel);
            AcceptButton = ok; CancelButton = cancel;
            ClientSize = new Size(S(480), Math.Max(S(420), y + S(60)));
            ok.Top = cancel.Top = ClientSize.Height - S(50);
        }
    }
}
