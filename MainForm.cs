using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Windows.Forms;

namespace SaturationPanel
{
    internal sealed class MainForm : Form
    {
        private int level;
        private bool autoStart;
        private bool syncingSlider;
        private bool syncingAuto;
        private bool hasPendingApply;
        private int pendingLevel;
        private int pollFailures;

        private SaturationSlider slider;
        private PercentDisplay percent;
        private PillButton[] presetButtons;
        private int[] presetValues = new int[] { 100, 120, 140, 160, 180, 200 };
        private ToggleSwitch autoToggle;
        private PillButton doneButton;
        private IconButton closeButton;
        private AppLogoControl logo;
        private Label titleLabel;
        private Label subtitleLabel;
        private Label lbl0, lbl100, lbl200, autoLabel, footerLabel;
        private TextLink stopLink;
        private System.Windows.Forms.Timer applyTimer;
        private System.Windows.Forms.Timer pollTimer;
        private ToolTip toolTip;

        private static readonly Color TextMain = Color.FromArgb(238, 240, 250);
        private static readonly Color TextDim = Color.FromArgb(152, 158, 184);

        public MainForm(int initialLevel, bool initialAutoStart)
        {
            level = Math.Max(0, Math.Min(200, initialLevel));
            autoStart = initialAutoStart;

            Text = "Насыщенность экрана";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = true;
            KeyPreview = true;
            BackColor = Color.FromArgb(15, 17, 26);
            DoubleBuffered = true;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(Ui.P(440), Ui.P(436));
            Font = new Font("Segoe UI", 9f, FontStyle.Regular, GraphicsUnit.Point);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            BuildUi();
            ApplyStateToUi();

            applyTimer = new System.Windows.Forms.Timer();
            applyTimer.Interval = 35;
            applyTimer.Tick += ApplyTimerTick;

            pollTimer = new System.Windows.Forms.Timer();
            pollTimer.Interval = 700;
            pollTimer.Tick += PollTimerTick;
            pollTimer.Start();

            toolTip = new ToolTip();
            toolTip.AutoPopDelay = 6000;
            toolTip.InitialDelay = 350;
            toolTip.ReshowDelay = 100;
            toolTip.SetToolTip(doneButton, "Закрыть окно настроек.\nНасыщенность продолжит работать в фоне — без значка в трее.");
            toolTip.SetToolTip(closeButton, "Закрыть окно. Насыщенность останется работать в фоне.");
            toolTip.SetToolTip(autoLabel, "Запускать фоновый режим при входе в Windows.\nНастройка сохраняется и применяется автоматически.");
            toolTip.SetToolTip(stopLink, "Сбрасывает насыщенность на 100% и завершает фоновый процесс.\nЧтобы режим не запускался с Windows, выключите автозапуск.");
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= 0x20000; // CS_DROPSHADOW
                return cp;
            }
        }

        private Rectangle R(float x, float y, float w, float h)
        {
            return new Rectangle(Ui.P(x), Ui.P(y), Ui.P(w), Ui.P(h));
        }

        private Label MakeLabel(string text, float pt, FontStyle style, Color color, Rectangle bounds, ContentAlignment align)
        {
            Label l = new Label();
            l.Text = text;
            l.Font = new Font("Segoe UI", pt, style, GraphicsUnit.Point);
            l.ForeColor = color;
            l.BackColor = Color.Transparent;
            l.Bounds = bounds;
            l.TextAlign = align;
            l.AutoSize = false;
            l.UseMnemonic = false;
            return l;
        }

        private void AttachDrag(Control c)
        {
            c.MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) NativeMethods.BeginWindowDrag(Handle);
            };
        }

        private void BuildUi()
        {
            logo = new AppLogoControl();
            logo.Bounds = R(20, 16, 30, 30);
            logo.Cursor = Cursors.SizeAll;
            AttachDrag(logo);
            Controls.Add(logo);

            titleLabel = MakeLabel("Насыщенность", 13.5f, FontStyle.Bold, TextMain, R(58, 17, 250, 28), ContentAlignment.MiddleLeft);
            titleLabel.Cursor = Cursors.SizeAll;
            AttachDrag(titleLabel);
            Controls.Add(titleLabel);

            closeButton = new IconButton();
            closeButton.Bounds = R(390, 14, 36, 32);
            closeButton.Click += delegate { Close(); };
            Controls.Add(closeButton);

            percent = new PercentDisplay();
            percent.Bounds = R(24, 50, 392, 84);
            Controls.Add(percent);

            subtitleLabel = MakeLabel("НАСЫЩЕННОСТЬ ЭКРАНА", 8.75f, FontStyle.Bold, Color.FromArgb(138, 144, 170),
                R(24, 134, 392, 20), ContentAlignment.MiddleCenter);
            Controls.Add(subtitleLabel);

            slider = new SaturationSlider();
            slider.Bounds = R(28, 164, 384, 40);
            slider.ValueChanged += delegate
            {
                if (syncingSlider) return;
                SetLevelFromUi(slider.Value);
            };
            Controls.Add(slider);

            lbl0 = MakeLabel("0%", 8f, FontStyle.Regular, Color.FromArgb(112, 118, 144), R(21, 204, 40, 18), ContentAlignment.MiddleCenter);
            lbl100 = MakeLabel("100%", 8f, FontStyle.Regular, Color.FromArgb(112, 118, 144), R(188, 204, 64, 18), ContentAlignment.MiddleCenter);
            lbl200 = MakeLabel("200%", 8f, FontStyle.Regular, Color.FromArgb(112, 118, 144), R(379, 204, 40, 18), ContentAlignment.MiddleCenter);
            Controls.Add(lbl0);
            Controls.Add(lbl100);
            Controls.Add(lbl200);

            presetButtons = new PillButton[presetValues.Length];
            for (int i = 0; i < presetValues.Length; i++)
            {
                int v = presetValues[i];
                PillButton b = new PillButton();
                b.Text = v + "%";
                b.Font = new Font("Segoe UI", 9f, FontStyle.Bold, GraphicsUnit.Point);
                b.Bounds = R(28 + i * 65, 238, 59, 34);
                b.Click += delegate { SetLevelFromUi(v); };
                presetButtons[i] = b;
                Controls.Add(b);
            }

            autoToggle = new ToggleSwitch();
            autoToggle.Bounds = R(28, 312, 46, 26);
            autoToggle.CheckedChanged += delegate
            {
                if (syncingAuto) return;
                string resp = Ipc.Send("AUTOSTART " + (autoToggle.Checked ? "1" : "0"), 500);
                bool au;
                if (ParseAutostart(resp, out au))
                {
                    if (au != autoStart)
                    {
                        autoStart = au;
                        ApplyStateToUi();
                    }
                }
            };
            Controls.Add(autoToggle);

            autoLabel = MakeLabel("Запускать с Windows", 9.5f, FontStyle.Regular, Color.FromArgb(226, 229, 242),
                R(84, 311, 220, 28), ContentAlignment.MiddleLeft);
            autoLabel.Cursor = Cursors.Hand;
            autoLabel.Click += delegate { autoToggle.Checked = !autoToggle.Checked; };
            Controls.Add(autoLabel);

            doneButton = new PillButton();
            doneButton.Text = "Готово";
            doneButton.Accent = true;
            doneButton.Font = new Font("Segoe UI", 9f, FontStyle.Bold, GraphicsUnit.Point);
            doneButton.Bounds = R(322, 309, 90, 32);
            doneButton.Click += delegate { Close(); };
            Controls.Add(doneButton);

            footerLabel = MakeLabel("Закройте окно — насыщенность останется работать в фоне\n100% — обычная картинка · 200% — максимум",
                8f, FontStyle.Regular, Color.FromArgb(112, 118, 142), R(28, 348, 384, 38), ContentAlignment.MiddleCenter);
            Controls.Add(footerLabel);

            stopLink = new TextLink();
            stopLink.Text = "Полностью выключить насыщенность и фоновый режим";
            stopLink.Font = new Font("Segoe UI", 8.25f, FontStyle.Regular, GraphicsUnit.Point);
            stopLink.Bounds = R(28, 390, 384, 22);
            stopLink.Click += delegate
            {
                DialogResult confirm = MessageBox.Show(this,
                    "Выключить насыщенность и закрыть фоновый режим?",
                    "Насыщенность", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (confirm != DialogResult.Yes) return;
                Ipc.Send("EXIT", 900);
                Close();
            };
            Controls.Add(stopLink);

            this.MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left && e.Y <= Ui.P(54)) NativeMethods.BeginWindowDrag(Handle);
            };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            NativeMethods.EnableRoundedCorners(Handle);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (LinearGradientBrush bg = new LinearGradientBrush(new Rectangle(0, 0, Width, Height),
                Color.FromArgb(25, 29, 46), Color.FromArgb(13, 15, 24), 90f))
                g.FillRectangle(bg, ClientRectangle);

            DrawGlow(g, new RectangleF(Ui.F(255), Ui.F(-105), Ui.F(320), Ui.F(250)), Color.FromArgb(255, 80, 150), 30);
            DrawGlow(g, new RectangleF(Ui.F(-110), Ui.F(-115), Ui.F(300), Ui.F(240)), Color.FromArgb(255, 150, 70), 22);
        }

        private static void DrawGlow(Graphics g, RectangleF rect, Color color, int alpha)
        {
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddEllipse(rect);
                using (PathGradientBrush br = new PathGradientBrush(path))
                {
                    br.CenterPoint = new PointF(rect.X + rect.Width / 2f, rect.Y + rect.Height / 2f);
                    br.CenterColor = Color.FromArgb(alpha, color);
                    br.SurroundColors = new Color[] { Color.FromArgb(0, color) };
                    g.FillPath(br, path);
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            using (Pen p = new Pen(Color.FromArgb(42, 48, 70), Math.Max(1f, Ui.F(1f))))
                g.DrawLine(p, Ui.P(28), Ui.P(292), Width - Ui.P(28), Ui.P(292));
        }

        private void ApplyStateToUi()
        {
            syncingSlider = true;
            slider.Value = level;
            syncingSlider = false;
            percent.Value = level;
            for (int i = 0; i < presetButtons.Length; i++)
                presetButtons[i].Selected = (presetValues[i] == level);
            syncingAuto = true;
            autoToggle.Checked = autoStart;
            syncingAuto = false;
        }

        private void SetLevelFromUi(int v)
        {
            v = Math.Max(0, Math.Min(200, v));
            level = v;
            percent.Value = level;
            if (slider.Value != level)
            {
                syncingSlider = true;
                slider.Value = level;
                syncingSlider = false;
            }
            for (int i = 0; i < presetButtons.Length; i++)
                presetButtons[i].Selected = (presetValues[i] == level);
            pendingLevel = level;
            hasPendingApply = true;
            if (!applyTimer.Enabled) applyTimer.Start();
        }

        private void ApplyTimerTick(object sender, EventArgs e)
        {
            applyTimer.Stop();
            if (!hasPendingApply) return;
            hasPendingApply = false;
            Ipc.Send("SET " + pendingLevel, 500);
        }

        private static bool ParseStatus(string resp, out int lv, out bool au)
        {
            lv = 100;
            au = true;
            if (string.IsNullOrEmpty(resp)) return false;
            string[] p = resp.Trim().Split(' ');
            if (p.Length < 3 || p[0] != "OK") return false;
            if (!int.TryParse(p[1], out lv)) return false;
            au = (p[2] == "1");
            return true;
        }

        private static bool ParseAutostart(string resp, out bool au)
        {
            au = false;
            if (string.IsNullOrEmpty(resp)) return false;
            string[] p = resp.Trim().Split(' ');
            if (p.Length < 2 || p[0] != "OK") return false;
            au = (p[1] == "1");
            return true;
        }

        private void PollTimerTick(object sender, EventArgs e)
        {
            if (hasPendingApply || applyTimer.Enabled) return;
            string resp = Ipc.Send("STATUS", 250);
            int lv;
            bool au;
            if (!ParseStatus(resp, out lv, out au))
            {
                pollFailures++;
                if (pollFailures % 4 == 0)
                    ThreadPool.QueueUserWorkItem(delegate { Ipc.EnsureDaemon(Application.ExecutablePath); });
                return;
            }
            pollFailures = 0;
            bool changed = false;
            if (lv != level)
            {
                level = lv;
                changed = true;
            }
            if (au != autoStart)
            {
                autoStart = au;
                changed = true;
            }
            if (changed) ApplyStateToUi();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape)
            {
                e.Handled = true;
                Close();
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            applyTimer.Stop();
            pollTimer.Stop();
            base.OnFormClosing(e);
        }
    }
}
