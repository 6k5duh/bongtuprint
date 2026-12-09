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
        internal const float FlapDepth = 21f; // Illustrated flap, included in total height.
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
    }

    internal sealed class Inscription
    {
        internal float EmSizeMm { get { return (IsFront ? 40f : 25f) * 25.4f / 72f; } }
        const float FrontCell = 16f, FrontPitch = 2 * FrontCell;
        const float RowPitch = 10f, ColumnPitch = 12.5f;
        static readonly FontFamily LetterFamily = SelectLetterFamily();

        static FontFamily SelectLetterFamily()
        {
            string[] families = Environment.OSVersion.Platform == PlatformID.Win32NT
                ? new[] { "GungsuhChe", "궁서체", "Gungsuh", "궁서", "Batang", "Malgun Gothic" }
                : new[] { "Noto Serif CJK KR", "Noto Sans CJK KR" };
            foreach (string name in families)
            {
                try { return new FontFamily(name); }
                catch (ArgumentException) { } // This optional font is not installed.
            }
            return FontFamily.GenericSerif;
        }

        public readonly Envelope Paper;
        public readonly List<Letter> Letters = new List<Letter>();
        public readonly bool Reverse;
        public readonly bool IsFront;
        readonly FeedAlignment feed;

        Inscription(Envelope paper, Adjustment adjustment, bool isFront)
        {
            Paper = paper;
            Reverse = adjustment.Reverse;
            feed = adjustment.Feed;
            IsFront = isFront;
        }

        public Inscription(Envelope paper, Adjustment adjustment, string department, string name)
            : this(paper, adjustment, false)
        {
            float x = 16 + (float)adjustment.Right;
            float bottom = paper.Height - 19 + (float)adjustment.Down;
            // Reserve the same space for the open flap even after position calibration.
            int nameRows = (int)((paper.Height - 19 - 20) / RowPitch);
            int deptRows = (int)((paper.Height - 23 - 20) / RowPitch);
            int nameColumns = AddColumns(TextElements(name), x, bottom, nameRows);
            AddColumns(TextElements(department), x + ColumnPitch * nameColumns, bottom - 4, deptRows);
        }

        internal static int FrontMaxLength(Envelope paper)
        {
            // Only the spaces between characters consume an extra cell.
            return 1 + (int)((paper.Height - Envelope.FlapDepth - FrontCell) / FrontPitch);
        }

        public static Inscription Front(Envelope paper, Adjustment adjustment, string phrase)
        {
            var page = new Inscription(paper, adjustment, true);
            var elements = TextElements(phrase);
            float centerX = paper.Width / 2 + (float)adjustment.Right;
            float centerY = (paper.Height + Envelope.FlapDepth) / 2 + (float)adjustment.Down;
            float firstCenter = centerY - (elements.Count - 1) * FrontPitch / 2;
            for (int i = 0; i < elements.Count; i++)
                page.PlaceLetter(elements[i], centerX, firstCenter + i * FrontPitch - FrontCell / 2, FrontCell);
            return page;
        }

        static List<string> TextElements(string text)
        {
            var result = new List<string>();
            var iterator = StringInfo.GetTextElementEnumerator(text.Trim().Normalize(NormalizationForm.FormC));
            while (iterator.MoveNext()) result.Add(iterator.GetTextElement());
            return result;
        }

        private int AddColumns(List<string> elements, float leftColumnX, float bottom, int maxRows)
        {
            int columns = Math.Max(1, (elements.Count + maxRows - 1) / maxRows);
            int rows = (elements.Count + columns - 1) / columns;
            for (int i = 0; i < elements.Count; i++)
            {
                // Read down each column, starting at the rightmost column of the field.
                float x = leftColumnX + (columns - 1 - i / rows) * ColumnPitch;
                float y = bottom - (rows - i % rows) * RowPitch;
                PlaceLetter(elements[i], x, y, RowPitch);
            }
            return columns;
        }

        void PlaceLetter(string text, float centerX, float top, float cell)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            Letters.Add(new Letter { Text = text, Box = new RectangleF(centerX - cell / 2, top, cell, cell) });
        }

        public bool FitsEnvelope()
        {
            float top = IsFront ? Envelope.FlapDepth : 0;
            var bounds = new RectangleF(0, top, Paper.Width, Paper.Height - top);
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
                using (var brush = new SolidBrush(ink))
                using (var format = new StringFormat(StringFormat.GenericTypographic))
                {
                    foreach (Letter letter in Letters)
                    {
                        // Use the same scalable glyph outlines for the screen and the printer.
                        using (var glyph = new GraphicsPath())
                        {
                            glyph.AddString(letter.Text, LetterFamily, (int)FontStyle.Regular, 1000, PointF.Empty, format);
                            if (glyph.PointCount == 0) continue;
                            RectangleF bounds = glyph.GetBounds();
                            float scale = Math.Min(EmSizeMm / 1000f,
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
