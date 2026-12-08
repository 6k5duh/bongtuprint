using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Bongtu
{
    internal static class Theme
    {
        public static readonly Color Ink = Color.FromArgb(33, 55, 49);
        public static readonly Color Green = Color.FromArgb(32, 86, 69);
        public static readonly Color Muted = Color.FromArgb(81, 101, 92);
        public static readonly Color Line = Color.FromArgb(205, 215, 206);
        public static readonly Color Canvas = Color.FromArgb(234, 239, 231);
        public static Font Font(float points, bool bold = false)
        {
            return new Font(Environment.OSVersion.Platform == PlatformID.Win32NT ?
                "Malgun Gothic" : "Noto Sans CJK KR", points, bold ? FontStyle.Bold : FontStyle.Regular);
        }
    }

    internal sealed class Preview : Control
    {
        public Inscription Page;
        public bool Sample;
        public Preview() { DoubleBuffered = true; Dock = DockStyle.Fill; BackColor = Theme.Canvas; }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Page == null) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float ui = g.DpiX / 96f;
            float scale = Math.Min((Width - 78 * ui) / Page.Paper.Width, (Height - 64 * ui) / Page.Paper.Height);
            if (scale <= 0) return;
            float w = scale * Page.Paper.Width, h = scale * Page.Paper.Height;
            float x = (Width - w) / 2 - 7 * ui, y = (Height - h) / 2 + 6 * ui;
            using (var guides = new Pen(Color.FromArgb(142, 160, 147), ui))
            using (var brush = new SolidBrush(Theme.Muted))
            using (var font = Theme.Font(9))
            using (var centered = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                float guideY = y - 8 * ui, guideX = x + w + 10 * ui;
                g.DrawLine(guides, x, guideY, x + w, guideY);
                g.DrawLine(guides, x, guideY - 3 * ui, x, guideY + 3 * ui);
                g.DrawLine(guides, x+w, guideY - 3 * ui, x+w, guideY + 3 * ui);
                g.DrawString(Page.Paper.Width.ToString("0.#") + " mm", font, brush, new PointF(x+w/2, guideY - 10*ui), centered);
                g.DrawLine(guides, guideX, y, guideX, y+h);
                g.DrawLine(guides, guideX-3*ui, y, guideX+3*ui, y);
                g.DrawLine(guides, guideX-3*ui, y+h, guideX+3*ui, y+h);
                GraphicsState label = g.Save();
                g.TranslateTransform(guideX + 11*ui, y+h/2);
                g.RotateTransform(90);
                g.DrawString(Page.Paper.Height.ToString("0.#") + " mm", font, brush, PointF.Empty, centered);
                g.Restore(label);
            }
            using (var shadow = new SolidBrush(Color.FromArgb(43, 62, 70, 56)))
                g.FillRectangle(shadow, x+2*ui, y+3*ui, w, h);
            g.FillRectangle(Brushes.White, x, y, w, h);
            GraphicsState sheet = g.Save();
            g.TranslateTransform(x, y);
            g.ScaleTransform(scale, scale);
            float width = Page.Paper.Width, height = Page.Paper.Height;
            if (Page.Reverse) { g.TranslateTransform(width, height); g.RotateTransform(180); }
            using (var seam = new Pen(Color.FromArgb(222, 225, 217), 0.42f))
            using (var flap = new SolidBrush(Color.FromArgb(248, 249, 244)))
            {
                g.DrawLine(seam, width / 2, 19, width / 2, height - 8);
                PointF[] top = { PointF.Empty, new PointF(width, 0), new PointF(width-5, 16),
                    new PointF(width/2, 21), new PointF(5, 16) };
                g.FillPolygon(flap, top);
                g.DrawPolygon(seam, top);
                g.DrawLines(seam, new[] { new PointF(0, height), new PointF(5, height-8),
                    new PointF(width-5, height-8), new PointF(width, height) });
                g.DrawRectangle(seam, 0, 0, width, height);
            }
            g.SetClip(new RectangleF(0, 0, width, height), CombineMode.Intersect);
            Page.Draw(g, Sample ? Theme.Muted : Color.Black, false);
            g.Restore(sheet);
        }
    }
}
