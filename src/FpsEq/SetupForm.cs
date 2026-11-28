using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace FpsEq
{
    /// <summary>One-click setup: installs FPS EQ, downloads + installs Equalizer APO, picks headset, restarts.</summary>
    public class SetupForm : Form
    {
        readonly float dpi;
        int S(int px) => (int)Math.Round(px * dpi);

        readonly Label[] stepIcons, stepTexts;
        readonly string[] steps =
        {
            "Install FPS EQ (Start menu + desktop shortcut)",
            "Download Equalizer APO (free audio engine, ~12 MB)",
            "Install Equalizer APO",
            "Choose your headset",
            "Restart your PC",
        };
        readonly ProgressBar bar = new ProgressBar();
        readonly Label lblInfo = new Label();
        readonly Button btnGo = new Button(), btnSkip = new Button();
        readonly CancellationTokenSource cts = new CancellationTokenSource();
        bool running, needsReboot;

        public bool RebootRequested { get; private set; }

        public SetupForm()
        {
            Text = "FPS EQ setup";
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            Font = new Font("Segoe UI", 10f);
            AutoScaleMode = AutoScaleMode.None;
            using (var g = CreateGraphics()) dpi = g.DpiX / 96f;
            if (float.TryParse(Environment.GetEnvironmentVariable("FPSEQ_SCALE"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var forced)) dpi = forced;
            BackColor = Theme.Back; ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(S(560), S(430));

            var title = new Label { Text = "Set up FPS EQ", Font = new Font("Segoe UI Semibold", 16f), AutoSize = true, Location = new Point(S(24), S(18)) };
            var sub = new Label
            {
                Text = "One click installs everything you need. You'll only have to tick your headset in one window.",
                ForeColor = Theme.TextDim, Location = new Point(S(26), S(56)), Size = new Size(S(510), S(44))
            };
            Controls.Add(title); Controls.Add(sub);

            stepIcons = new Label[steps.Length]; stepTexts = new Label[steps.Length];
            for (int i = 0; i < steps.Length; i++)
            {
                int y = S(108 + i * 36);
                stepIcons[i] = new Label { Text = "○", ForeColor = Theme.TextDim, Location = new Point(S(28), y), Size = new Size(S(26), S(28)), Font = new Font("Segoe UI Symbol", 11f) };
                stepTexts[i] = new Label { Text = steps[i], ForeColor = Theme.TextDim, Location = new Point(S(58), y + S(3)), Size = new Size(S(470), S(26)) };
                Controls.Add(stepIcons[i]); Controls.Add(stepTexts[i]);
            }

            bar.Location = new Point(S(28), S(296)); bar.Size = new Size(S(504), S(10)); bar.Style = ProgressBarStyle.Continuous;
            lblInfo.Location = new Point(S(26), S(312)); lblInfo.Size = new Size(S(510), S(50)); lblInfo.ForeColor = Theme.TextDim;
            Controls.Add(bar); Controls.Add(lblInfo);

            Style(btnGo, true); btnGo.Text = "Install everything";
            btnGo.Size = new Size(S(200), S(40)); btnGo.Location = new Point(S(332), S(372));
            btnGo.Click += async (s, e) => await GoClicked();
            Style(btnSkip, false); btnSkip.Text = "Skip";
            btnSkip.Size = new Size(S(100), S(40)); btnSkip.Location = new Point(S(222), S(372));
            btnSkip.Click += (s, e) => Close();
            Controls.Add(btnGo); Controls.Add(btnSkip);
            AcceptButton = btnGo;
            CancelButton = btnSkip;

            ApoConfig.Detect();
            if (ApoConfig.Installed)
            {
                lblInfo.Text = "Equalizer APO is already installed, so setup only installs the app.";
                btnGo.Text = "Install FPS EQ";
                for (int i = 1; i < steps.Length; i++) Mark(i, "✓", Theme.TextDim, steps[i] + " (already done)");
            }
        }

        void Style(Button b, bool primary)
        {
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderColor = primary ? Theme.Accent : Theme.GridStrong;
            b.BackColor = primary ? Theme.Accent : Theme.Panel2;
            b.ForeColor = Theme.Text;
            b.Font = new Font("Segoe UI Semibold", 10f);
            b.Cursor = Cursors.Hand;
        }

        void Mark(int i, string icon, Color c, string text = null)
        {
            if (InvokeRequired) { Invoke(new Action(() => Mark(i, icon, c, text))); return; }
            stepIcons[i].Text = icon; stepIcons[i].ForeColor = c;
            stepTexts[i].ForeColor = c == Theme.TextDim ? Theme.TextDim : Theme.Text;
            if (text != null) stepTexts[i].Text = text;
        }

        void Info(string s) { if (InvokeRequired) Invoke(new Action(() => lblInfo.Text = s)); else lblInfo.Text = s; }
        void Progress(int p) { if (InvokeRequired) BeginInvoke(new Action(() => bar.Value = Math.Max(0, Math.Min(100, p)))); else bar.Value = p; }

        async Task GoClicked()
        {
            if (needsReboot)
            {
                RebootRequested = true;
                Installer.Reboot();
                Close();
                return;
            }
            if (!running && btnGo.Text == "Open FPS EQ") { Close(); return; }
            if (running) return;
            running = true; btnGo.Enabled = false; btnSkip.Enabled = false;
            bool apoWasInstalled = ApoConfig.Installed;
            int step = 0;
            try
            {
                Mark(0, "●", Theme.Accent2); Info("Installing FPS EQ...");
                await Task.Run(() => Installer.InstallApp());
                Mark(0, "✓", Theme.Good); Progress(10);

                if (!apoWasInstalled)
                {
                    step = 1; Mark(1, "●", Theme.Accent2); Info("Downloading Equalizer APO from SourceForge...");
                    string setup = await Task.Run(() => Installer.DownloadApo(p => Progress(10 + p * 6 / 10), cts.Token));
                    Mark(1, "✓", Theme.Good); Progress(70);

                    step = 2; Mark(2, "●", Theme.Accent2); Info("Installing Equalizer APO... (if a window pops up asking for your device, tick your headset and click OK)");
                    bool configuratorShown = await Task.Run(() => Installer.InstallApo(setup));
                    Mark(2, "✓", Theme.Good); Progress(85);

                    step = 3; Mark(3, "●", Theme.Accent2);
                    if (!configuratorShown && ApoConfig.ConfiguratorExe != null)
                    {
                        Info("A window will open listing your audio devices.");
                        MessageBox.Show(this,
                            "In the next window, tick the headset or headphones you game on (the \"Playback devices\" tab), then click OK.\n\n" +
                            "If it asks to restart, click No. FPS EQ will restart for you at the end.",
                            "Choose your headset", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        await Task.Run(() => Installer.RunConfigurator());
                    }
                    Mark(3, "✓", Theme.Good); Progress(100);

                    Mark(4, "●", Theme.Warn);
                    Info("Almost done. Windows needs one restart to switch on the audio engine. After restarting, open FPS EQ from your desktop.");
                    needsReboot = true;
                    btnGo.Text = "Restart now"; btnSkip.Text = "Later";
                }
                else
                {
                    Progress(100);
                    Info("All set! FPS EQ is installed. Pick a game and you're done.");
                    btnGo.Text = "Open FPS EQ"; btnSkip.Visible = false;
                }
            }
            catch (Exception ex)
            {
                Mark(step, "✕", Theme.Accent);
                Info("Something went wrong: " + ex.Message + "  Click the button to try again.");
                btnGo.Text = "Try again";
            }
            finally
            {
                running = false; btnGo.Enabled = true; btnSkip.Enabled = true;
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (running) { e.Cancel = true; return; }
            cts.Cancel();
            base.OnFormClosing(e);
        }
    }
}
