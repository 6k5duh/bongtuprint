using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text;

namespace Bongtu
{
    internal sealed class Envelope
    {
        public readonly string Name;
        // Millimetres from edge to edge, including the unfolded flap.
        public readonly float Width, Height;
        private Envelope(string name, float width, float height)
        {
            Name = name;
            Width = width;
            Height = height;
        }
        public string SizeText { get { return string.Format("{0:0.#} × {1:0.#} mm", Width, Height); } }
        public static readonly Envelope Company = new Envelope("회사 봉투", 100.3f, 240);
        public static readonly Envelope Union = new Envelope("조합 봉투", 100.5f, 239);
    }

    public enum FeedAlignment { Center, Left, Right }

    public sealed class Adjustment
    {
        public string Printer = "";
        public string EnvelopeName = "";
        public decimal Right, Down;
        public bool Reverse;
        public FeedAlignment Feed;
    }

    internal sealed class Letter
    {
        public string Text;
        public RectangleF Box;
        public float FontSize;
    }

    internal sealed class Inscription
    {
        public readonly Envelope Paper;
        public readonly List<Letter> Letters = new List<Letter>();
        public readonly bool Reverse;
        readonly FeedAlignment feed;

        public Inscription(Envelope paper, Adjustment adjustment, string department, string name)
        {
            Paper = paper;
            Reverse = adjustment.Reverse;
            feed = adjustment.Feed;
            float x = 16 + (float)adjustment.Right;
            float bottom = paper.Height - 19 + (float)adjustment.Down;
            AddColumn(name, x, bottom, 6.2f, 8f);
            AddColumn(department, x + 10, bottom - 4, 4.4f, 5.9f);
        }

        private void AddColumn(string text, float x, float bottom, float fontSize, float step)
        {
            string clean = text.Trim().Normalize(NormalizationForm.FormC);
            int[] starts = StringInfo.ParseCombiningCharacters(clean);
            for (int i = 0; i < starts.Length; i++)
            {
                int end = i + 1 == starts.Length ? clean.Length : starts[i + 1];
                string value = clean.Substring(starts[i], end - starts[i]);
                if (string.IsNullOrWhiteSpace(value)) continue;
                Letters.Add(new Letter {
                    Text = value, FontSize = fontSize,
                    Box = new RectangleF(x - step / 2, bottom - step * (starts.Length - i), step, step)
                });
            }
        }

        public bool FitsEnvelope()
        {
            var bounds = new RectangleF(0, 0, Paper.Width, Paper.Height);
            return Letters.TrueForAll(letter => bounds.Contains(letter.Box));
        }

        // A wider driver page sets the feed guide origin, never the inscription scale.
        public float FeedOffsetMm(float driverWidthMm)
        {
            if (driverWidthMm <= 0 || feed == FeedAlignment.Left) return 0;
            float difference = driverWidthMm - Paper.Width;
            return feed == FeedAlignment.Right ? difference : difference / 2;
        }

        // Caller supplies a world transform mapping millimetres to device pixels.
        public void Draw(Graphics g, Color ink, bool feedOrientation)
        {
            GraphicsState state = g.Save();
            try
            {
                if (feedOrientation && Reverse)
                {
                    g.TranslateTransform(Paper.Width, Paper.Height);
                    g.RotateTransform(180);
                }
                g.SmoothingMode = SmoothingMode.AntiAlias;
                bool windows = Environment.OSVersion.Platform == PlatformID.Win32NT;
                using (var preferred = new Font(windows ? "Batang" : "Noto Serif CJK KR", 12))
                using (var fallback = new Font(windows ? "Malgun Gothic" : "Noto Sans CJK KR", 12))
                using (var brush = new SolidBrush(ink))
                using (var format = new StringFormat(StringFormat.GenericTypographic))
                {
                    bool hasBatang = preferred.Name == "Batang" || preferred.Name == "바탕";
                    FontFamily family = windows && !hasBatang ? fallback.FontFamily : preferred.FontFamily;
                    foreach (Letter letter in Letters)
                    {
                        // Use the same scalable glyph outlines for the screen and the printer.
                        using (var glyph = new GraphicsPath())
                        {
                            glyph.AddString(letter.Text, family, (int)FontStyle.Regular, 1000, PointF.Empty, format);
                            if (glyph.PointCount == 0) continue;
                            RectangleF bounds = glyph.GetBounds();
                            float scale = Math.Min(letter.FontSize / 1000f,
                                Math.Min(letter.Box.Width / bounds.Width, letter.Box.Height / bounds.Height));
                            float x = letter.Box.X + letter.Box.Width / 2 - (bounds.X + bounds.Width / 2) * scale;
                            float y = letter.Box.Y + letter.Box.Height / 2 - (bounds.Y + bounds.Height / 2) * scale;
                            using (var placement = new Matrix(scale, 0, 0, scale, x, y))
                                glyph.Transform(placement);
                            g.FillPath(brush, glyph);
                        }
                    }
                }
            }
            finally { g.Restore(state); }
        }
    }
}
