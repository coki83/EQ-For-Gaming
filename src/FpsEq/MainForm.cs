using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace FpsEq
{
    public class MainForm : Form
    {
        static readonly string[] TypeNames = { "High-pass", "Low shelf", "Peak", "High shelf" };
        static readonly FilterType[] TypeValues = { FilterType.HP, FilterType.LSC, FilterType.PK, FilterType.HSC };
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        readonly Settings settings = Settings.Load();
        List<Band> bands;
        Preset current;
        bool loading;

        readonly ListBox presetList = new ListBox();
        readonly CurveView curve = new CurveView();
        readonly Label lblName = new Label(), lblDesc = new Label(), lblIntensity = new Label(),
                       lblApo = new Label(), lblStatus = new Label(), lblPreamp = new Label();
        readonly Button btnApo = new Button(), btnBypass = new Button(), btnReset = new Button(),
                        btnRestore = new Button(), btnAdd = new Button(), btnRemove = new Button();
        readonly TrackBar trkIntensity = new TrackBar();
        readonly DataGridView grid = new DataGridView();
        readonly NotifyIcon tray = new NotifyIcon();
        bool trayTipShown;

        // Headset balancing (squig.link)
        readonly ComboBox cmbHeadset = new ComboBox(), cmbTarget = new ComboBox();
        readonly CheckBox chkHeadset = new CheckBox();
        readonly Button btnSource = new Button();
        readonly Label lblHp = new Label();
        SquigSource source;
        bool hpBusy, hpLoading;
        List<double[]> hpRaw;
        float dpi = 1f;
        int S(int px) => (int)Math.Round(px * dpi);
        Padding P(int l, int t, int r, int b) => new Padding(S(l), S(t), S(r), S(b));
        Size Z(int w, int h) => new Size(S(w), S(h));

        readonly bool startInTray;
        bool exiting;
        readonly TrackBar trkBoost = new TrackBar();
        readonly Label lblBoost = new Label();
        readonly Button btnSettings = new Button();

        public MainForm(bool fromStartup = false)
        {
            Text = "FPS EQ";
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Back;
            ForeColor = Theme.Text;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            using (var g = CreateGraphics()) dpi = g.DpiX / 96f;
            if (float.TryParse(Environment.GetEnvironmentVariable("FPSEQ_SCALE"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var forced)) dpi = forced;
            var wa = Screen.PrimaryScreen.WorkingArea;
            ClientSize = new Size(Math.Min(S(1080), wa.Width - 20), Math.Min(S(760), wa.Height - S(40)));
            MinimumSize = new Size(Math.Min(S(920), wa.Width), Math.Min(S(600), wa.Height));

            BuildLayout();
            BuildTray();

            ApoConfig.Detect();
            UpdateApoStatus();

            foreach (var cat in PresetLibrary.Categories)
            {
                presetList.Items.Add(cat.ToUpperInvariant());   // section header
                foreach (var p in PresetLibrary.All.Where(x => x.Category == cat)) presetList.Items.Add(p);
            }
            var sel = PresetLibrary.Find(settings.SelectedId) ?? PresetLibrary.All[0];
            trkIntensity.Value = settings.IntensityPercent;
            presetList.SelectedItem = sel;   // triggers load + apply
            SetBypass(settings.Bypassed, apply: true);
            startInTray = fromStartup && settings.StartMinimized;
            if (startInTray) { WindowState = FormWindowState.Minimized; ShowInTaskbar = false; }
            Shown += async (s, e) =>
            {
                if (startInTray) { Hide(); ShowInTaskbar = true; }
                await LoadSourceAsync(settings.SquigUrl, false);
            };
        }

        // ---------------- Layout ----------------

        void BuildLayout()
        {
            // Header
            var header = new Panel { Dock = DockStyle.Top, Height = S(72), BackColor = Theme.Panel, Padding = P(16, 0, 16, 0) };
            var titleBox = new FlowLayoutPanel { Dock = DockStyle.Left, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = P(0, 8, 0, 0), BackColor = Theme.Panel };
            var title = new Label { Text = "FPS EQ", Font = new Font("Segoe UI Semibold", 18f), ForeColor = Theme.Text, AutoSize = true, Margin = new Padding(0) };
            var sub = new Label { Text = "Hear footsteps first. System-wide EQ for games, music and movies.", ForeColor = Theme.TextDim, AutoSize = true, Margin = P(3, 0, 0, 0) };
            titleBox.Controls.Add(title); titleBox.Controls.Add(sub);
            var apoBox = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Padding = P(0, 18, 0, 0), BackColor = Theme.Panel };
            lblApo.AutoSize = true; lblApo.Margin = P(0, 8, 10, 0);
            StyleButton(btnApo, false); btnApo.Click += BtnApo_Click;
            btnSettings.Text = "\u2699 Settings"; StyleButton(btnSettings, false); btnSettings.Margin = P(8, 0, 0, 0);
            btnSettings.Click += (s, e) => OpenSettings();
            apoBox.Controls.Add(lblApo); apoBox.Controls.Add(btnApo); apoBox.Controls.Add(btnSettings);
            header.Controls.Add(titleBox); header.Controls.Add(apoBox);

            // Left: game list
            var left = new Panel { Dock = DockStyle.Left, Width = S(250), BackColor = Theme.Panel, Padding = P(10, 10, 6, 10) };
            var lblGames = new Label { Text = "PRESETS", Dock = DockStyle.Top, Height = S(26), ForeColor = Theme.TextDim, Font = new Font("Segoe UI Semibold", 8.5f) };
            presetList.Dock = DockStyle.Fill;
            presetList.BorderStyle = BorderStyle.None;
            presetList.BackColor = Theme.Panel;
            presetList.ForeColor = Theme.Text;
            presetList.DrawMode = DrawMode.OwnerDrawFixed;
            presetList.ItemHeight = S(34);
            presetList.IntegralHeight = false;
            presetList.DrawItem += PresetList_DrawItem;
            presetList.SelectedIndexChanged += (s, e) =>
            {
                if (presetList.SelectedItem is Preset p) LoadPreset(p);
                else if (presetList.SelectedItem is string && current != null) presetList.SelectedItem = current;   // headers aren't selectable
            };
            left.Controls.Add(presetList); left.Controls.Add(lblGames);

            // Main area
            var main = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 7, Padding = P(18, 12, 18, 10), BackColor = Theme.Back };
            main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            main.RowStyles.Add(new RowStyle(SizeType.AutoSize));          // name
            main.RowStyles.Add(new RowStyle(SizeType.AutoSize));          // description
            main.RowStyles.Add(new RowStyle(SizeType.AutoSize));          // headset balancing
            main.RowStyles.Add(new RowStyle(SizeType.Percent, 58));      // curve
            main.RowStyles.Add(new RowStyle(SizeType.AutoSize));          // intensity row
            main.RowStyles.Add(new RowStyle(SizeType.Percent, 42));      // grid
            main.RowStyles.Add(new RowStyle(SizeType.AutoSize));          // bottom bar

            lblName.Font = new Font("Segoe UI Semibold", 15f); lblName.AutoSize = true; lblName.ForeColor = Theme.Text;
            lblDesc.AutoSize = true; lblDesc.ForeColor = Theme.TextDim; lblDesc.MaximumSize = new Size(S(760), 0); lblDesc.Margin = P(3, 2, 3, 8);
            curve.Dock = DockStyle.Fill; curve.Font = Font; curve.Scale_ = dpi;

            // Intensity row
            var row = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Margin = P(0, 8, 0, 6) };
            var lblI = new Label { Text = "Intensity", AutoSize = true, Margin = P(0, 10, 6, 0), MinimumSize = Z(64, 0), ForeColor = Theme.TextDim };
            trkIntensity.Minimum = 0; trkIntensity.Maximum = 150; trkIntensity.TickFrequency = 25; trkIntensity.SmallChange = 5; trkIntensity.LargeChange = 25;
            trkIntensity.AutoSize = false; trkIntensity.Size = Z(260, 36); trkIntensity.BackColor = Theme.Back;
            trkIntensity.ValueChanged += (s, e) => { lblIntensity.Text = trkIntensity.Value + "%"; if (!loading) { settings.IntensityPercent = trkIntensity.Value; Refresh_(); } };
            lblIntensity.AutoSize = true; lblIntensity.Margin = P(0, 10, 18, 0); lblIntensity.MinimumSize = Z(44, 0);
            StyleButton(btnBypass, false); btnBypass.Click += (s, e) => SetBypass(!settings.Bypassed, apply: true);
            lblPreamp.AutoSize = true; lblPreamp.ForeColor = Theme.TextDim; lblPreamp.Margin = P(18, 10, 0, 0);
            var lblV = new Label { Text = "Volume", AutoSize = true, Margin = P(18, 10, 6, 0), ForeColor = Theme.TextDim };
            trkBoost.Minimum = 0; trkBoost.Maximum = Math.Max(6, settings.MaxBoostDb); trkBoost.TickFrequency = 3; trkBoost.SmallChange = 1; trkBoost.LargeChange = 3;
            trkBoost.AutoSize = false; trkBoost.Size = Z(150, 36); trkBoost.BackColor = Theme.Back;
            trkBoost.Value = Math.Min(trkBoost.Maximum, settings.VolumeBoostDb);
            lblBoost.AutoSize = true; lblBoost.Margin = P(0, 10, 0, 0); lblBoost.MinimumSize = Z(56, 0);
            lblBoost.Text = "+" + trkBoost.Value + " dB";
            trkBoost.ValueChanged += (s, e) => { lblBoost.Text = "+" + trkBoost.Value + " dB"; if (!loading) { settings.VolumeBoostDb = trkBoost.Value; Refresh_(); } };
            row.WrapContents = true;
            lblV.Margin = P(0, 10, 6, 0); lblV.MinimumSize = Z(64, 0);
            row.Controls.AddRange(new Control[] { lblI, trkIntensity, lblIntensity, btnBypass, lblV, trkBoost, lblBoost, lblPreamp });
            row.SetFlowBreak(btnBypass, true);
            trkBoost.Size = Z(260, 36);

            // Band grid
            var gridPanel = new Panel { Dock = DockStyle.Fill, Margin = P(0, 4, 0, 4) };
            BuildGrid();
            var gridBtns = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = P(10, 0, 0, 0) };
            btnAdd.Text = "+ Add band"; StyleButton(btnAdd, false); btnAdd.MinimumSize = Z(130, 32); btnAdd.Margin = P(0, 0, 0, 6); btnAdd.Click += (s, e) => AddBand();
            btnRemove.Text = "- Remove band"; StyleButton(btnRemove, false); btnRemove.MinimumSize = Z(130, 32); btnRemove.Margin = P(0, 0, 0, 6); btnRemove.Click += (s, e) => RemoveBand();
            btnReset.Text = "Reset preset"; StyleButton(btnReset, false); btnReset.MinimumSize = Z(130, 32); btnReset.Margin = P(0, 0, 0, 6); btnReset.Click += (s, e) => ResetPreset();
            gridBtns.Controls.AddRange(new Control[] { btnAdd, btnRemove, btnReset });
            gridPanel.Controls.Add(grid); gridPanel.Controls.Add(gridBtns);

            // Bottom bar
            var bottom = new Panel { Dock = DockStyle.Fill, Height = S(46), Margin = P(0, 4, 0, 0) };
            lblStatus.AutoSize = true; lblStatus.Location = new Point(0, S(12));
            btnRestore.Text = "Restore original Equalizer APO config"; StyleButton(btnRestore, false);
            btnRestore.Anchor = AnchorStyles.Right | AnchorStyles.Top; btnRestore.AutoSize = true;
            btnRestore.Click += BtnRestore_Click;
            bottom.Controls.Add(lblStatus); bottom.Controls.Add(btnRestore);
            bottom.Resize += (s, e) => btnRestore.Location = new Point(bottom.Width - btnRestore.Width, Math.Max(0, (bottom.Height - btnRestore.Height) / 2));

            main.Controls.Add(lblName, 0, 0);
            main.Controls.Add(lblDesc, 0, 1);
            main.Controls.Add(BuildHeadsetRow(), 0, 2);
            main.Controls.Add(curve, 0, 3);
            main.Controls.Add(row, 0, 4);
            main.Controls.Add(gridPanel, 0, 5);
            main.Controls.Add(bottom, 0, 6);

            Controls.Add(main);
            Controls.Add(left);
            Controls.Add(header);
        }

        void BuildGrid()
        {
            grid.Dock = DockStyle.Fill;
            grid.BackgroundColor = Theme.Panel;
            grid.BorderStyle = BorderStyle.None;
            grid.GridColor = Theme.Grid;
            grid.EnableHeadersVisualStyles = false;
            grid.RowHeadersVisible = false;
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = false;
            grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
            grid.MultiSelect = false;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.ScrollBars = ScrollBars.Vertical;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            grid.ColumnHeadersHeight = S(32);
            grid.RowTemplate.Height = S(30);
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            grid.ColumnHeadersDefaultCellStyle.Padding = P(4, 0, 0, 0);
            grid.DefaultCellStyle.Padding = P(4, 0, 0, 0);
            grid.DefaultCellStyle.BackColor = Theme.Panel;
            grid.DefaultCellStyle.ForeColor = Theme.Text;
            grid.DefaultCellStyle.SelectionBackColor = Theme.Panel2;
            grid.DefaultCellStyle.SelectionForeColor = Theme.Text;
            grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Panel2;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.TextDim;
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.Panel2;
            grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;

            var type = new DataGridViewComboBoxColumn { HeaderText = "Filter", FlatStyle = FlatStyle.Flat, DisplayStyle = DataGridViewComboBoxDisplayStyle.Nothing };
            type.Items.AddRange(TypeNames);
            type.DefaultCellStyle.BackColor = Theme.Panel;
            grid.Columns.Add(type);
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Frequency (Hz)" });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Gain (dB)" });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Q (width)" });
            foreach (DataGridViewColumn c in grid.Columns) c.SortMode = DataGridViewColumnSortMode.NotSortable;

            grid.CurrentCellDirtyStateChanged += (s, e) =>
            {
                if (grid.IsCurrentCellDirty && grid.CurrentCell is DataGridViewComboBoxCell)
                    grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            grid.CellValueChanged += (s, e) => { if (!loading && e.RowIndex >= 0) GridEdited(e.RowIndex); };
            grid.DataError += (s, e) => e.ThrowException = false;
        }

        void StyleButton(Button b, bool primary)
        {
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderColor = primary ? Theme.Accent : Theme.GridStrong;
            b.BackColor = primary ? Theme.Accent : Theme.Panel2;
            b.ForeColor = Theme.Text;
            b.AutoSize = true;
            b.Padding = P(8, 3, 8, 3);
            b.MinimumSize = Z(0, 32);
            b.Cursor = Cursors.Hand;
        }

        void PresetList_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            if (presetList.Items[e.Index] is string header)
            {
                using (var bg = new SolidBrush(Theme.Panel)) e.Graphics.FillRectangle(bg, e.Bounds);
                using (var hf = new Font("Segoe UI Semibold", 8.5f))
                    TextRenderer.DrawText(e.Graphics, header, hf, new Rectangle(e.Bounds.Left + 4, e.Bounds.Top + S(8), e.Bounds.Width - 4, e.Bounds.Height - S(8)),
                        Theme.Accent2, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
                return;
            }
            var p = (Preset)presetList.Items[e.Index];
            bool sel = (e.State & DrawItemState.Selected) != 0;
            using (var bg = new SolidBrush(sel ? Theme.Panel2 : Theme.Panel)) e.Graphics.FillRectangle(bg, e.Bounds);
            if (sel) using (var bar = new SolidBrush(Theme.Accent)) e.Graphics.FillRectangle(bar, e.Bounds.Left, e.Bounds.Top + 6, 4, e.Bounds.Height - 12);
            var name = p.Name + (settings.Custom.ContainsKey(p.Id) ? "  *" : "");
            TextRenderer.DrawText(e.Graphics, name, Font, new Rectangle(e.Bounds.Left + 14, e.Bounds.Top, e.Bounds.Width - 14, e.Bounds.Height),
                sel ? Theme.Text : Theme.TextDim, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }

        // ---------------- Tray ----------------

        void BuildTray()
        {
            tray.Icon = Icon ?? SystemIcons.Application;
            tray.Text = "FPS EQ";
            tray.Visible = true;
            var menu = new ContextMenuStrip();
            menu.Opening += (s, e) =>
            {
                menu.Items.Clear();
                foreach (var cat in PresetLibrary.Categories)
                {
                    var sub = new ToolStripMenuItem(cat) { Checked = current != null && current.Category == cat && !settings.Bypassed };
                    foreach (var p in PresetLibrary.All.Where(x => x.Category == cat))
                    {
                        var item = new ToolStripMenuItem(p.Name) { Checked = p == current && !settings.Bypassed };
                        var pp = p;
                        item.Click += (s2, e2) => { presetList.SelectedItem = pp; SetBypass(false, apply: true); };
                        sub.DropDownItems.Add(item);
                    }
                    menu.Items.Add(sub);
                }
                menu.Items.Add(new ToolStripSeparator());
                var off = new ToolStripMenuItem("EQ Off") { Checked = settings.Bypassed };
                off.Click += (s2, e2) => SetBypass(!settings.Bypassed, apply: true);
                menu.Items.Add(off);
                menu.Items.Add("Open FPS EQ", null, (s2, e2) => ShowFromTray());
                menu.Items.Add("Settings...", null, (s2, e2) => { ShowFromTray(); OpenSettings(); });
                menu.Items.Add("Exit", null, (s2, e2) => { exiting = true; tray.Visible = false; Application.Exit(); });
            };
            menu.Items.Add("..."); // so Opening fires
            tray.ContextMenuStrip = menu;
            tray.DoubleClick += (s, e) => ShowFromTray();
        }

        void ShowFromTray() { Show(); WindowState = FormWindowState.Normal; Activate(); }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (WindowState == FormWindowState.Minimized)
            {
                Hide();
                if (!trayTipShown)
                {
                    trayTipShown = true;
                    tray.ShowBalloonTip(2500, "FPS EQ", "Still running in the tray. Right-click the icon to switch presets.", ToolTipIcon.Info);
                }
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (settings.CloseToTray && !exiting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                if (!trayTipShown) { trayTipShown = true; tray.ShowBalloonTip(2500, "FPS EQ", "Still running in the tray. Right-click the icon to exit.", ToolTipIcon.Info); }
                return;
            }
            settings.Save();
            tray.Visible = false;
            base.OnFormClosing(e);
        }

        // ---------------- Logic ----------------

        void LoadPreset(Preset p)
        {
            current = p;
            settings.SelectedId = p.Id;
            bands = settings.Custom.TryGetValue(p.Id, out var custom) ? custom : p.CloneBands();
            lblName.Text = p.Name;
            lblDesc.Text = p.Description;
            FillGrid();
            Refresh_();
        }

        void FillGrid()
        {
            loading = true;
            grid.Rows.Clear();
            foreach (var b in bands)
                grid.Rows.Add(TypeNames[Array.IndexOf(TypeValues, b.Type)], b.Freq.ToString("0", Inv),
                    b.Type == FilterType.HP ? "-" : b.Gain.ToString("0.0", Inv), b.Q.ToString("0.00", Inv));
            for (int i = 0; i < grid.Rows.Count; i++)
                grid.Rows[i].Cells[2].ReadOnly = bands[i].Type == FilterType.HP;
            loading = false;
        }

        static double ParseNum(object v, double fallback, double min, double max)
        {
            var s = (v as string ?? "").Replace(',', '.').Trim();
            return double.TryParse(s, NumberStyles.Float, Inv, out var d) ? Math.Max(min, Math.Min(max, d)) : fallback;
        }

        void GridEdited(int i)
        {
            if (i >= bands.Count) return;
            var b = bands[i];
            var row = grid.Rows[i];
            int t = Array.IndexOf(TypeNames, row.Cells[0].Value as string);
            if (t >= 0) b.Type = TypeValues[t];
            b.Freq = ParseNum(row.Cells[1].Value, b.Freq, 20, 20000);
            if (b.Type != FilterType.HP) b.Gain = ParseNum(row.Cells[2].Value, b.Gain, -15, 12);
            b.Q = ParseNum(row.Cells[3].Value, b.Q, 0.1, 10);
            MarkCustom();
            BeginInvoke(new Action(FillGrid)); // normalise display after the edit finishes
            Refresh_();
        }

        void AddBand()
        {
            bands.Add(new Band(FilterType.PK, 1000, 0, 1.0));
            MarkCustom(); FillGrid(); Refresh_();
        }

        void RemoveBand()
        {
            if (grid.CurrentCell == null || bands.Count == 0) return;
            bands.RemoveAt(grid.CurrentCell.RowIndex);
            MarkCustom(); FillGrid(); Refresh_();
        }

        void ResetPreset()
        {
            settings.Custom.Remove(current.Id);
            presetList.Invalidate();
            LoadPreset(current);
        }

        void MarkCustom()
        {
            settings.Custom[current.Id] = bands;
            presetList.Invalidate();
        }

        void SetBypass(bool on, bool apply)
        {
            settings.Bypassed = on;
            btnBypass.Text = on ? "EQ is OFF - click to turn on" : "Turn EQ off (A/B compare)";
            btnBypass.BackColor = on ? Theme.Warn : Theme.Panel2;
            btnBypass.ForeColor = on ? Theme.Back : Theme.Text;
            if (apply) Refresh_();
        }

        /// <summary>Redraw the curve and push the current state to Equalizer APO.</summary>
        void Refresh_()
        {
            if (current == null || bands == null) return;
            double k = trkIntensity.Value / 100.0;
            var all = CombinedBands(k);
            curve.Bands = all; curve.Intensity = 1; curve.Bypassed = settings.Bypassed;
            curve.Overlay = settings.HeadsetOn ? hpRaw : null;
            curve.OverlayLabel = settings.HeadsetOn && hpRaw != null ? "- - -  " + settings.HeadsetName + " (raw)" : null;
            curve.Invalidate();
            double pre = Dsp.SafePreamp(all, 1);
            double boost = EffectiveBoost(pre);
            double net = pre + boost;
            lblPreamp.Text = settings.Bypassed ? "" : string.Format(Inv, "Net gain: {0:+0.0;-0.0;0} dB{1}", net,
                net > 0.05 ? "  (may crackle on very loud sounds)" : boost < settings.VolumeBoostDb ? "  (boost limited by distortion protection)" : "");
            lblPreamp.ForeColor = net > 0.05 ? Theme.Warn : Theme.TextDim;
            settings.Save();

            if (!ApoConfig.Installed) { SetStatus("Preview only: click \"Install everything\" at the top right to hear it.", Theme.Warn); return; }
            try
            {
                if (settings.Bypassed) { ApoConfig.ApplyFlat(); SetStatus("EQ is off. Sound is untouched.", Theme.Warn); }
                else
                {
                    string label = current.Name + (HeadsetActive ? " + " + settings.HeadsetName + " balance" : "");
                    ApoConfig.Apply(Dsp.ToApoConfig(label, all, 1, boost));
                    SetStatus("Active: " + label + "  (applied system-wide)", Theme.Good);
                }
                tray.Text = "FPS EQ - " + (settings.Bypassed ? "Off" : current.Name);
            }
            catch (Exception ex) { SetStatus("Could not apply: " + ex.Message, Theme.Accent); }
        }

        /// <summary>The user's boost, capped so the net gain stays at or below 0 dB when distortion protection is on.</summary>
        double EffectiveBoost(double preamp) =>
            settings.SafeBoost ? Math.Min(settings.VolumeBoostDb, Math.Max(0, -preamp)) : settings.VolumeBoostDb;

        void OpenSettings()
        {
            settings.StartWithWindows = Startup.IsEnabled;   // reflect reality (task may have been removed)
            using (var f = new SettingsForm(settings, dpi))
            {
                if (f.ShowDialog(this) != DialogResult.OK) return;
                settings.StartMinimized = f.ChkMinimized.Checked;
                settings.CloseToTray = f.ChkCloseToTray.Checked;
                settings.SafeBoost = f.ChkSafeBoost.Checked;
                settings.MaxBoostDb = f.TrkMaxBoost.Value;
                trkBoost.Maximum = settings.MaxBoostDb;
                if (settings.VolumeBoostDb > settings.MaxBoostDb) settings.VolumeBoostDb = settings.MaxBoostDb;
                trkBoost.Value = settings.VolumeBoostDb;
                try
                {
                    if (f.ChkStartup.Checked && !settings.StartWithWindows) Startup.Enable();
                    if (!f.ChkStartup.Checked && settings.StartWithWindows) Startup.Disable();
                    settings.StartWithWindows = f.ChkStartup.Checked;
                }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, "Start with Windows", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
                Refresh_();
            }
        }

        void SetStatus(string s, Color c) { lblStatus.Text = "●  " + s; lblStatus.ForeColor = c; }

        void UpdateApoStatus()
        {
            if (ApoConfig.Installed)
            {
                lblApo.Text = "Equalizer APO: found";
                lblApo.ForeColor = Theme.Good;
                btnApo.Text = "Audio device...";
                btnApo.Visible = ApoConfig.ConfiguratorExe != null;
            }
            else
            {
                lblApo.Text = "Equalizer APO: not installed";
                lblApo.ForeColor = Theme.Warn;
                btnApo.Text = "Install everything...";
                btnApo.Visible = true;
            }
            btnRestore.Enabled = ApoConfig.Installed;
        }

        void BtnApo_Click(object sender, EventArgs e)
        {
            try
            {
                if (ApoConfig.Installed && ApoConfig.ConfiguratorExe != null)
                {
                    MessageBox.Show(this, "In the window that opens, tick the headset or headphones you game on, click OK, then restart your PC if it asks.",
                        "Choose your audio device", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    ApoConfig.LaunchConfigurator();
                }
                else
                {
                    using (var setup = new SetupForm()) setup.ShowDialog(this);
                    ApoConfig.Detect();
                    UpdateApoStatus();
                    Refresh_();
                }
            }
            catch (Exception ex) { SetStatus(ex.Message, Theme.Accent); }
        }

        // ---------------- Headset balancing ----------------

        bool HeadsetActive => settings.HeadsetOn && settings.HeadsetBands.Count > 0;

        /// <summary>Headset correction (always 100%) followed by the game preset scaled by intensity.</summary>
        List<Band> CombinedBands(double k)
        {
            var list = new List<Band>();
            if (HeadsetActive) list.AddRange(settings.HeadsetBands.Select(b => b.Clone()));
            list.AddRange(bands.Select(b => new Band(b.Type, b.Freq, b.Gain * k, b.Q)));
            return list;
        }

        Control BuildHeadsetRow()
        {
            var box = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, Margin = P(0, 0, 0, 8), BackColor = Theme.Panel, Padding = P(10, 6, 10, 6) };
            chkHeadset.Text = "Balance my headset:"; chkHeadset.AutoSize = true; chkHeadset.ForeColor = Theme.Text; chkHeadset.Margin = P(0, 8, 8, 0);
            chkHeadset.Checked = settings.HeadsetOn;
            chkHeadset.CheckedChanged += async (s, e) =>
            {
                if (hpLoading) return;
                settings.HeadsetOn = chkHeadset.Checked;
                if (settings.HeadsetOn && settings.HeadsetBands.Count == 0) await ComputeHeadsetAsync();
                Refresh_();
            };
            foreach (var c in new[] { cmbHeadset, cmbTarget })
            {
                c.FlatStyle = FlatStyle.Flat; c.BackColor = Theme.Panel2; c.ForeColor = Theme.Text; c.Margin = P(0, 4, 10, 0);
            }
            cmbHeadset.Width = S(250); cmbHeadset.DropDownStyle = ComboBoxStyle.DropDown;
            cmbHeadset.AutoCompleteMode = AutoCompleteMode.SuggestAppend; cmbHeadset.AutoCompleteSource = AutoCompleteSource.ListItems;
            cmbHeadset.MaxDropDownItems = 20;
            cmbHeadset.Text = string.IsNullOrEmpty(settings.HeadsetName) ? "Loading headsets..." : settings.HeadsetName;
            cmbHeadset.SelectionChangeCommitted += async (s, e) => await HeadsetPicked();
            cmbHeadset.KeyDown += async (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await HeadsetPicked(); } };
            var lblT = new Label { Text = "Target:", AutoSize = true, ForeColor = Theme.TextDim, Margin = P(4, 8, 4, 0) };
            cmbTarget.Width = S(170); cmbTarget.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbTarget.SelectionChangeCommitted += async (s, e) => { settings.TargetName = cmbTarget.SelectedItem as string ?? ""; await ComputeHeadsetAsync(); };
            btnSource.Text = "Source..."; StyleButton(btnSource, false); btnSource.Margin = P(0, 0, 10, 0);
            btnSource.Click += async (s, e) => await PickSource();
            lblHp.AutoSize = true; lblHp.ForeColor = Theme.TextDim; lblHp.Margin = P(0, 8, 0, 0);
            box.Controls.AddRange(new Control[] { chkHeadset, cmbHeadset, lblT, cmbTarget, btnSource, lblHp });
            box.SetFlowBreak(btnSource, true);
            lblHp.Margin = P(2, 4, 0, 0);
            box.Resize += (s, e) => lblHp.MaximumSize = new Size(Math.Max(S(200), box.ClientSize.Width - S(24)), 0);
            var tip = new ToolTip();
            tip.SetToolTip(chkHeadset, "Uses a real measurement of your headset to flatten its sound toward the target, then adds the game preset on top.");
            tip.SetToolTip(cmbTarget, "Neutral targets (Harman, KEMAR DF) balance the headset. Game targets from the site already boost footsteps, so you may want a lower game Intensity with them.");
            tip.SetToolTip(btnSource, "Paste any squig.link page or share link, e.g. https://gadgetrytech.squig.link/headsets/?share=HyperX_Cloud_Core_Wireless");
            return box;
        }

        void HpInfo(string text, Color c) { lblHp.Text = text; lblHp.ForeColor = c; }

        async Task LoadSourceAsync(string url, bool userAction)
        {
            if (hpBusy) return;
            hpBusy = true;
            HpInfo("Loading headset list...", Theme.TextDim);
            try
            {
                var src = SquigSource.FromUrl(url);
                await Task.Run(() => src.Load());
                source = src;
                settings.SquigUrl = src.BaseUrl;
                hpLoading = true;
                cmbHeadset.Items.Clear(); cmbHeadset.Items.AddRange(src.Phones.ToArray());
                cmbTarget.Items.Clear(); cmbTarget.Items.AddRange(src.Targets.ToArray());
                var shared = src.FindShared();
                var ph = shared ?? src.Phones.FirstOrDefault(p => p.File == settings.HeadsetFile);
                if (ph != null) cmbHeadset.SelectedItem = ph; else cmbHeadset.Text = "Type your headset...";
                string tgt = src.Targets.Contains(settings.TargetName) ? settings.TargetName
                    : src.Targets.FirstOrDefault(t => t.IndexOf("Harman 2018", StringComparison.OrdinalIgnoreCase) >= 0)
                      ?? src.Targets.FirstOrDefault(t => t.IndexOf("Harman", StringComparison.OrdinalIgnoreCase) >= 0)
                      ?? src.Targets.FirstOrDefault();
                if (tgt != null) cmbTarget.SelectedItem = tgt;
                hpLoading = false;
                HpInfo(src.Phones.Count + " headsets from " + new Uri(src.BaseUrl).Host, Theme.TextDim);
                hpBusy = false;
                if (shared != null && (userAction || shared.File != settings.HeadsetFile))
                    await HeadsetPicked();
            }
            catch (Exception ex)
            {
                hpLoading = false;
                HpInfo(settings.HeadsetBands.Count > 0 ? "Offline: using saved " + settings.HeadsetName + " correction" : "Couldn't load headsets: " + ex.Message,
                    settings.HeadsetBands.Count > 0 ? Theme.TextDim : Theme.Warn);
                if (cmbHeadset.Items.Count == 0 && string.IsNullOrEmpty(settings.HeadsetName)) cmbHeadset.Text = "";
            }
            finally { hpBusy = false; }
            if (settings.HeadsetOn && hpRaw == null) await LoadRawOverlay();
        }

        async Task LoadRawOverlay()
        {
            if (source == null) return;
            var ph = source.Phones.FirstOrDefault(p => p.File == settings.HeadsetFile);
            if (ph == null) return;
            try { var raw = await Task.Run(() => source.LoadMeasurement(ph)); hpRaw = AutoEq.Normalized(raw); Refresh_(); } catch { }
        }

        async Task HeadsetPicked()
        {
            if (source == null || hpLoading) return;
            var ph = cmbHeadset.SelectedItem as SquigPhone
                ?? source.Phones.FirstOrDefault(p => p.Display.Equals(cmbHeadset.Text.Trim(), StringComparison.OrdinalIgnoreCase))
                ?? source.Phones.FirstOrDefault(p => p.Display.IndexOf(cmbHeadset.Text.Trim(), StringComparison.OrdinalIgnoreCase) >= 0);
            if (ph == null) { HpInfo("Headset not found on this site.", Theme.Warn); return; }
            if (cmbHeadset.SelectedItem != ph) cmbHeadset.SelectedItem = ph;
            settings.HeadsetFile = ph.File; settings.HeadsetName = ph.Display;
            await ComputeHeadsetAsync();
        }

        async Task ComputeHeadsetAsync()
        {
            if (source == null || hpBusy || string.IsNullOrEmpty(settings.HeadsetFile)) return;
            var ph = source.Phones.FirstOrDefault(p => p.File == settings.HeadsetFile);
            string tgt = cmbTarget.SelectedItem as string;
            if (ph == null || tgt == null) return;
            hpBusy = true;
            HpInfo("Measuring the difference to " + tgt + "...", Theme.TextDim);
            try
            {
                List<Band> fit = null; List<double[]> raw = null;
                await Task.Run(() =>
                {
                    raw = source.LoadMeasurement(ph);
                    fit = AutoEq.Fit(raw, source.LoadTarget(tgt));
                });
                hpRaw = AutoEq.Normalized(raw);
                settings.HeadsetBands = fit; settings.TargetName = tgt; settings.HeadsetOn = true;
                hpLoading = true; chkHeadset.Checked = true; hpLoading = false;
                HpInfo(string.Format("{0} balanced to {1} with {2} filters", ph.Display, tgt, fit.Count), Theme.Good);
                Refresh_();
            }
            catch (Exception ex) { HpInfo(ex.Message, Theme.Warn); }
            finally { hpBusy = false; }
        }

        async Task PickSource()
        {
            using (var f = new Form { Text = "Headset database", FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent,
                MinimizeBox = false, MaximizeBox = false, BackColor = Theme.Back, ForeColor = Theme.Text, Font = Font, AutoScaleMode = AutoScaleMode.None, ClientSize = Z(560, 150) })
            {
                var l = new Label { Text = "Paste a squig.link page or share link (any squig.link site works):", AutoSize = true, Location = new Point(S(14), S(14)) };
                var t = new TextBox { Text = settings.SquigUrl, Location = new Point(S(16), S(44)), Width = S(528), BackColor = Theme.Panel2, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle };
                var ok = new Button { Text = "Load", DialogResult = DialogResult.OK, Location = new Point(S(444), S(96)) };
                var reset = new Button { Text = "Default", Location = new Point(S(334), S(96)) };
                StyleButton(ok, true); StyleButton(reset, false);
                reset.Click += (s, e) => t.Text = SquigSource.DefaultUrl;
                f.Controls.AddRange(new Control[] { l, t, ok, reset });
                f.AcceptButton = ok;
                try { if (Clipboard.ContainsText() && Clipboard.GetText().Contains("squig.link")) t.Text = Clipboard.GetText().Trim(); } catch { }
                if (f.ShowDialog(this) != DialogResult.OK) return;
                await LoadSourceAsync(t.Text, true);
            }
        }

        void BtnRestore_Click(object sender, EventArgs e)
        {
            if (MessageBox.Show(this, "Put Equalizer APO back exactly as it was before FPS EQ? Your sound will return to how it was.",
                    "Restore original config", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            try
            {
                ApoConfig.Restore();
                SetStatus("Original Equalizer APO config restored. Pick a game to use FPS EQ again.", Theme.TextDim);
            }
            catch (Exception ex) { SetStatus("Could not restore: " + ex.Message, Theme.Accent); }
        }
    }
}
