using System;
using System.Drawing;
using System.IO;
using System.Linq;

namespace Bongtu
{
    internal static class LayoutChecks
    {
        static void Require(bool value, string message)
        {
            if (!value) throw new Exception(message);
        }

        static Bitmap Render(Inscription page)
        {
            const int pixelsPerMm = 5;
            var b = new Bitmap((int)Math.Ceiling(page.Paper.Width * pixelsPerMm),
                (int)Math.Ceiling(page.Paper.Height * pixelsPerMm));
            using (var g = Graphics.FromImage(b))
            {
                g.Clear(Color.White);
                g.ScaleTransform(pixelsPerMm, pixelsPerMm);
                page.Draw(g, Color.Black, true);
            }
            return b;
        }

        static void CheckSheet(Envelope paper, bool reverse)
        {
            var adjust = new Adjustment { Reverse = reverse, Right = 2.5m, Down = -1 };
            var page = new Inscription(paper, adjust, "총무부", "홍길동");
            Require(string.Concat(page.Letters.Select(l => l.Text)) == "홍길동총무부", "글자 순서");
            Require(page.Letters[0].Box.Bottom <= page.Letters[1].Box.Top, "세로쓰기");
            Require(page.Letters[3].Box.Left > page.Letters[0].Box.Right, "이름 오른쪽 부서");
            Require(page.Letters[3].FontSize < page.Letters[0].FontSize, "부서의 글자 크기");
            Require(page.Fits(new RectangleF(3, 4, paper.Width-6, paper.Height-8)), "기본 위치");
            Require(!page.Fits(new RectangleF(0, 0, 2, 2)), "잘림 감지");
            using (var image = Render(page))
            {
                foreach (var letter in page.Letters)
                {
                    RectangleF box = letter.Box;
                    float x = reverse ? paper.Width - box.Right : box.X;
                    float y = reverse ? paper.Height - box.Bottom : box.Y;
                    int ink = 0;
                    for (int i=(int)(x*5); i<(x+box.Width)*5; i++)
                        for (int j=(int)(y*5); j<(y+box.Height)*5; j++)
                            if (image.GetPixel(i,j).R < 170) ink++;
                    Require(ink > 10, "한글 글리프 출력 " + letter.Text);
                }
            }
            float actual = (float)Math.Round(paper.Width * 600 / 25.4) * 25.4f / 600;
            Require(WindowsPrint.CorrectSheet(actual, paper.Height, paper, 600, 600), "장치 단위 반올림");
            Require(!WindowsPrint.CorrectSheet(210, 297, paper, 600, 600), "A4 대체 차단");
            Envelope other = paper == Envelope.Company ? Envelope.Union : Envelope.Company;
            Require(!WindowsPrint.CorrectSheet(other.Width, other.Height, paper, 600, 600), "다른 봉투 규격");
        }

        public static void Main()
        {
            Require(Envelope.Company.Width10 == 1003 && Envelope.Company.Height10 == 2400, "회사 규격");
            Require(Envelope.Union.Width10 == 1005 && Envelope.Union.Height10 == 2390, "조합 규격");
            foreach (var paper in new[] { Envelope.Company, Envelope.Union })
                foreach (bool reverse in new[] { false, true }) CheckSheet(paper, reverse);
            var nameOnly = new Inscription(Envelope.Company, new Adjustment(), "  ", "  이준  ");
            Require(nameOnly.Letters.Count == 2, "이름만 출력");
            var unicode = new Inscription(Envelope.Company, new Adjustment(), "", "홍");
            Require(unicode.Letters.Count == 1 && unicode.Letters[0].Text == "홍", "한글 정규화");
            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString() + ".xml");
            try
            {
                var prefs = new Preferences { LastPrinter = "P1566", LastEnvelope = Envelope.Company.Name };
                var a = prefs.For("P1566", Envelope.Company.Name);
                a.Right = 1.5m; prefs.Put(a); prefs.Save(path);
                a.Down = -2; a.Reverse = true; prefs.Put(a); prefs.Save(path);
                var loaded = Preferences.Load(path);
                Require(loaded.LastPrinter == "P1566" && loaded.LastEnvelope == Envelope.Company.Name, "마지막 선택");
                var saved = loaded.For("P1566", Envelope.Company.Name);
                Require(saved.Right == 1.5m && saved.Down == -2 && saved.Reverse, "보정 저장 및 재읽기");
                Require(!loaded.For("다른 프린터", Envelope.Company.Name).Reverse, "프린터별 보정");
                Require(loaded.For("P1566", Envelope.Union.Name).Right == 0, "봉투별 보정");
            }
            finally { if (File.Exists(path)) File.Delete(path); }
            Console.WriteLine("두 규격, 한글 렌더링, 회전·보정, 용지 검사, 설정 재읽기 통과");
        }
    }
}
