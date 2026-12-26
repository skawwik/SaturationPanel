using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace SaturationPanel
{
    internal static class Draw
    {
        public static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            GraphicsPath p = new GraphicsPath();
            float d = Math.Max(1f, Math.Min(radius * 2f, Math.Min(r.Width, r.Height)));
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static Color[] VividColors()
        {
            return new Color[]
            {
                Color.FromArgb(255, 255, 190, 72),
                Color.FromArgb(255, 255, 112, 84),
                Color.FromArgb(255, 255, 62, 150),
                Color.FromArgb(255, 196, 92, 255),
                Color.FromArgb(255, 92, 140, 255)
            };
        }
    }

    internal sealed class PercentDisplay : Control
    {
        private int value = 100;
        private readonly Font bigFont;

        public PercentDisplay()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            bigFont = new Font("Segoe UI", 44f, FontStyle.Bold, GraphicsUnit.Point);
        }

        public int Value
        {
            get { return value; }
            set { this.value = Math.Max(0, Math.Min(200, value)); Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            string text = value + "%";
            RectangleF rect = new RectangleF(0, 0, Width, Height);
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                using (LinearGradientBrush br = new LinearGradientBrush(new PointF(0, 0), new PointF(Width, 0), Color.White, Color.White))
                {
                    ColorBlend cb = new ColorBlend();
                    cb.Positions = new float[] { 0f, 0.4f, 0.7f, 1f };
                    cb.Colors = new Color[]
                    {
                        Color.FromArgb(255, 194, 72),
                        Color.FromArgb(255, 255, 94, 140),
                        Color.FromArgb(255, 208, 106, 255),
                        Color.FromArgb(255, 102, 166, 255)
                    };
                    br.InterpolationColors = cb;
                    using (SolidBrush shadow = new SolidBrush(Color.FromArgb(80, 0, 0, 0)))
                        g.DrawString(text, bigFont, shadow, new RectangleF(0, Ui.F(3f), Width, Height), sf);
                    g.DrawString(text, bigFont, br, rect, sf);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) bigFont.Dispose();
            base.Dispose(disposing);
        }
    }

    internal sealed class SaturationSlider : Control
    {
        private int value = 100;
        private bool dragging;
        private bool hover;
        private bool focused;

        public event EventHandler ValueChanged;

        public SaturationSlider()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            TabStop = true;
            Cursor = Cursors.Hand;
        }

        public int Value
        {
            get { return value; }
            set
            {
                int v = Math.Max(0, Math.Min(200, value));
                if (v == this.value) return;
                this.value = v;
                Invalidate();
                if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
            }
        }

        private RectangleF TrackRect()
        {
            float pad = Ui.F(13f);
            float h = Ui.F(12f);
            return new RectangleF(pad, (Height - h) / 2f, Width - 2f * pad, h);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF tr = TrackRect();
            using (GraphicsPath path = Draw.RoundRect(tr, tr.Height / 2f))
            {
                using (LinearGradientBrush br = new LinearGradientBrush(new PointF(tr.Left, 0), new PointF(tr.Right, 0), Color.Gray, Color.Red))
                {
                    ColorBlend cb = new ColorBlend();
                    cb.Positions = new float[] { 0f, 0.25f, 0.5f, 0.75f, 1f };
                    cb.Colors = new Color[]
                    {
                        Color.FromArgb(82, 88, 108),
                        Color.FromArgb(124, 106, 146),
                        Color.FromArgb(255, 122, 70),
                        Color.FromArgb(255, 64, 158),
                        Color.FromArgb(255, 206, 74)
                    };
                    br.InterpolationColors = cb;
                    g.FillPath(br, path);
                }
                using (Pen outline = new Pen(Color.FromArgb(38, 255, 255, 255), Math.Max(1f, Ui.F(1f))))
                    g.DrawPath(outline, path);
            }

            float t = value / 200f;
            float cx = tr.Left + t * tr.Width;
            float cy = tr.Top + tr.Height / 2f;
            float r = Ui.F(dragging ? 11f : 10f);

            using (SolidBrush sh = new SolidBrush(Color.FromArgb(70, 0, 0, 0)))
                g.FillEllipse(sh, cx - r, cy - r + Ui.F(2.5f), 2f * r, 2f * r);

            if (hover || dragging || focused)
            {
                using (Pen halo = new Pen(Color.FromArgb(120, 255, 105, 170), Ui.F(1.6f)))
                    g.DrawEllipse(halo, cx - r - Ui.F(3f), cy - r - Ui.F(3f), 2f * r + Ui.F(6f), 2f * r + Ui.F(6f));
            }

            using (SolidBrush fill = new SolidBrush(Color.FromArgb(250, 251, 255)))
                g.FillEllipse(fill, cx - r, cy - r, 2f * r, 2f * r);
            using (Pen border = new Pen(Color.FromArgb(35, 40, 56), Math.Max(1f, Ui.F(1.2f))))
                g.DrawEllipse(border, cx - r, cy - r, 2f * r, 2f * r);
            float dr = Ui.F(3.2f);
            using (SolidBrush dot = new SolidBrush(Color.FromArgb(255, 255, 86, 140)))
                g.FillEllipse(dot, cx - dr, cy - dr, 2f * dr, 2f * dr);
        }

        private void UpdateFromMouse(int x)
        {
            RectangleF tr = TrackRect();
            float t = (x - tr.Left) / Math.Max(1f, tr.Width);
            t = Math.Max(0f, Math.Min(1f, t));
            Value = (int)Math.Round(t * 200f);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                Focus();
                dragging = true;
                Capture = true;
                UpdateFromMouse(e.X);
                Invalidate();
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragging) UpdateFromMouse(e.X);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && dragging)
            {
                dragging = false;
                Capture = false;
                UpdateFromMouse(e.X);
                Invalidate();
            }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); focused = true; Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); focused = false; Invalidate(); }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            Focus();
            Value = Value + (e.Delta > 0 ? 5 : -5);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys k = keyData & Keys.KeyCode;
            if (k == Keys.Left || k == Keys.Right || k == Keys.Up || k == Keys.Down ||
                k == Keys.Home || k == Keys.End || k == Keys.PageUp || k == Keys.PageDown)
                return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            int step = (e.Shift ? 10 : 1);
            if (e.KeyCode == Keys.Left) { Value = Value - step; e.Handled = true; }
            else if (e.KeyCode == Keys.Right) { Value = Value + step; e.Handled = true; }
            else if (e.KeyCode == Keys.Down) { Value = Value - 5; e.Handled = true; }
            else if (e.KeyCode == Keys.Up) { Value = Value + 5; e.Handled = true; }
            else if (e.KeyCode == Keys.PageDown) { Value = Value - 10; e.Handled = true; }
            else if (e.KeyCode == Keys.PageUp) { Value = Value + 10; e.Handled = true; }
            else if (e.KeyCode == Keys.Home) { Value = 0; e.Handled = true; }
            else if (e.KeyCode == Keys.End) { Value = 200; e.Handled = true; }
        }
    }

    internal sealed class PillButton : Control
    {
        private bool hover;
        private bool pressed;
        private bool selected;
        private bool accent;

        public PillButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            TabStop = false;
        }

        public bool Selected
        {
            get { return selected; }
            set { if (selected != value) { selected = value; Invalidate(); } }
        }

        public bool Accent
        {
            get { return accent; }
            set { if (accent != value) { accent = value; Invalidate(); } }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; pressed = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { pressed = true; Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); pressed = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            float radius = Ui.F(10f);
            using (GraphicsPath path = Draw.RoundRect(r, radius))
            {
                if (selected)
                {
                    using (LinearGradientBrush br = new LinearGradientBrush(new PointF(0, 0), new PointF(Width, Height),
                        Color.FromArgb(255, 121, 68), Color.FromArgb(255, 235, 58, 140)))
                        g.FillPath(br, path);
                    using (Pen hl = new Pen(Color.FromArgb(70, 255, 255, 255), Math.Max(1f, Ui.F(1f))))
                        g.DrawPath(hl, path);
                }
                else
                {
                    Color fill;
                    if (accent) fill = pressed ? Color.FromArgb(82, 88, 128) : hover ? Color.FromArgb(66, 72, 110) : Color.FromArgb(46, 52, 82);
                    else fill = pressed ? Color.FromArgb(58, 65, 94) : hover ? Color.FromArgb(48, 55, 82) : Color.FromArgb(34, 39, 60);
                    using (SolidBrush br = new SolidBrush(fill))
                        g.FillPath(br, path);
                    Color borderColor = accent ? Color.FromArgb(98, 108, 156) : Color.FromArgb(56, 63, 90);
                    using (Pen p = new Pen(borderColor, Math.Max(1f, Ui.F(1f))))
                        g.DrawPath(p, path);
                }
            }
            Color textColor = selected ? Color.FromArgb(255, 255, 255) : Color.FromArgb(230, 233, 245);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Width, Height), textColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }

    internal sealed class TextLink : Control
    {
        private bool hover;

        public TextLink()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            TabStop = true;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys k = keyData & Keys.KeyCode;
            return k == Keys.Enter || k == Keys.Space || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
            {
                OnClick(EventArgs.Empty);
                e.Handled = true;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            bool active = hover || Focused;
            Color col = active ? Color.FromArgb(255, 224, 236) : Color.FromArgb(142, 149, 178);
            TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
            Size sz = TextRenderer.MeasureText(g, Text, Font, new Size(Width, Height), flags);
            int x = (Width - sz.Width) / 2;
            int y = (Height - sz.Height) / 2;
            TextRenderer.DrawText(g, Text, Font, new Point(x, y), col, flags);
            if (active)
            {
                using (Pen p = new Pen(col, Math.Max(1f, Ui.F(1f))))
                    g.DrawLine(p, x, y + sz.Height - 1, x + sz.Width, y + sz.Height - 1);
            }
        }
    }

    internal sealed class ToggleSwitch : Control
    {
        private bool isChecked;
        private bool hover;

        public event EventHandler CheckedChanged;

        public ToggleSwitch()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            TabStop = true;
        }

        public bool Checked
        {
            get { return isChecked; }
            set
            {
                if (isChecked == value) return;
                isChecked = value;
                Invalidate();
                if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
            }
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            Checked = !Checked;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override bool IsInputKey(Keys keyData)
        {
            return (keyData & Keys.KeyCode) == Keys.Space || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                Checked = !Checked;
                e.Handled = true;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float inset = Ui.F(1f);
            RectangleF track = new RectangleF(inset, inset, Width - 2f * inset, Height - 2f * inset);
            using (GraphicsPath path = Draw.RoundRect(track, track.Height / 2f))
            {
                if (isChecked)
                {
                    using (LinearGradientBrush br = new LinearGradientBrush(new PointF(0, 0), new PointF(Width, Height),
                        Color.FromArgb(255, 255, 140, 74), Color.FromArgb(255, 244, 64, 150)))
                        g.FillPath(br, path);
                }
                else
                {
                    using (SolidBrush br = new SolidBrush(hover ? Color.FromArgb(50, 56, 80) : Color.FromArgb(38, 43, 64)))
                        g.FillPath(br, path);
                    using (Pen p = new Pen(Color.FromArgb(66, 74, 106), Math.Max(1f, Ui.F(1f))))
                        g.DrawPath(p, path);
                }
            }
            float knob = Ui.F(19f);
            float kx = isChecked ? Width - knob - Ui.F(3.5f) : Ui.F(3.5f);
            float ky = (Height - knob) / 2f;
            using (SolidBrush sh = new SolidBrush(Color.FromArgb(60, 0, 0, 0)))
                g.FillEllipse(sh, kx, ky + Ui.F(1.5f), knob, knob);
            using (SolidBrush kb = new SolidBrush(Color.FromArgb(252, 253, 255)))
                g.FillEllipse(kb, kx, ky, knob, knob);
            if (Focused)
            {
                using (Pen fp = new Pen(Color.FromArgb(140, 255, 255, 255), Math.Max(1f, Ui.F(1.2f))))
                    g.DrawEllipse(fp, kx - Ui.F(2.5f), ky - Ui.F(2.5f), knob + Ui.F(5f), knob + Ui.F(5f));
            }
        }
    }

    internal sealed class IconButton : Control
    {
        private bool hover;
        private bool pressed;

        public IconButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            TabStop = false;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; pressed = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { pressed = true; Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); pressed = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (hover || pressed)
            {
                RectangleF bg = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                using (GraphicsPath path = Draw.RoundRect(bg, Ui.F(9f)))
                using (SolidBrush br = new SolidBrush(pressed ? Color.FromArgb(75, 82, 118) : Color.FromArgb(48, 54, 82)))
                    g.FillPath(br, path);
            }
            float c = Ui.F(5.2f);
            float cx = Width / 2f, cy = Height / 2f;
            Color col = hover ? Color.FromArgb(255, 255, 255) : Color.FromArgb(158, 165, 190);
            using (Pen p = new Pen(col, Math.Max(1.6f, Ui.F(1.8f))))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                g.DrawLine(p, cx - c, cy - c, cx + c, cy + c);
                g.DrawLine(p, cx + c, cy - c, cx - c, cy + c);
            }
        }
    }

    internal sealed class AppLogoControl : Control
    {
        public AppLogoControl()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF tile = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (GraphicsPath tp = Draw.RoundRect(tile, Ui.F(9f)))
            {
                using (LinearGradientBrush br = new LinearGradientBrush(tile, Color.FromArgb(255, 44, 51, 84), Color.FromArgb(255, 18, 21, 36), 90f))
                    g.FillPath(br, tp);
                using (Pen p = new Pen(Color.FromArgb(90, 255, 255, 255), Math.Max(1f, Ui.F(1f))))
                    g.DrawPath(p, tp);
            }
            RectangleF circle = new RectangleF(Width * 0.2f, Height * 0.2f, Width * 0.6f, Height * 0.6f);
            using (LinearGradientBrush cb = new LinearGradientBrush(new PointF(0, circle.Top), new PointF(0, circle.Bottom), Color.White, Color.White))
            {
                ColorBlend blend = new ColorBlend();
                blend.Positions = new float[] { 0f, 0.25f, 0.5f, 0.75f, 1f };
                blend.Colors = Draw.VividColors();
                cb.InterpolationColors = blend;
                g.FillEllipse(cb, circle);
            }
            using (Pen ring = new Pen(Color.FromArgb(210, 255, 255, 255), Math.Max(1f, Ui.F(1.4f))))
                g.DrawEllipse(ring, circle);
        }
    }
}
