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
            Require(Math.Abs(page.EmSizeMm - 8.81944f) < 0.0001f, "25pt 실측 크기");
            Require(page.Letters.All(l => l.Box.Width >= page.EmSizeMm &&
                l.Box.Height >= page.EmSizeMm), "이름과 부서 글자 공간");
            Require(page.FitsEnvelope(), "기본 위치");
            Require(Math.Abs(page.Letters[2].Box.Bottom - (paper.Height - 20)) < 0.001f,
                "펼친 끝단을 포함한 총길이에서 이름 위치 계산");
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
            Require(Math.Abs(page.FeedOffsetMm(210) - (210 - paper.Width) / 2) < 0.001f, "A4 가운데 급지");
            Require(page.FeedOffsetMm(paper.Width) == 0, "봉투 규격 급지");
            Require(page.FeedOffsetMm(0) == 0, "급지 폭 미제공 시 원점");
            foreach (var alignment in new[] { FeedAlignment.Left, FeedAlignment.Right })
            {
                adjust.Feed = alignment;
                var aligned = new Inscription(paper, adjust, "총무부", "홍길동");
                float expected = alignment == FeedAlignment.Left ? 0 : 210 - paper.Width;
                Require(aligned.FeedOffsetMm(210) == expected, "A4 가장자리 급지");
                Require(aligned.Letters[0].Box == page.Letters[0].Box, "급지 위치와 무관한 봉투 내 글자 위치");
            }
            var longest = new Inscription(paper, adjust, new string('부', 28), new string('김', 20));
            Require(longest.Letters.Count == 48 && longest.FitsEnvelope(), "최대 길이 이름과 부서 출력");
            Require(longest.Letters[20].Box.X > longest.Letters[47].Box.X, "긴 부서명 오른쪽 열부터 읽기");
            for (int i = 0; i < longest.Letters.Count; i++)
                for (int j = 0; j < i; j++)
                    Require(!longest.Letters[i].Box.IntersectsWith(longest.Letters[j].Box), "글자 사이 간격");
            adjust.Down = 25;
            Require(!new Inscription(paper, adjust, "", "홍길동").FitsEnvelope(), "봉투 밖 보정 감지");
        }

        static void CheckFront(Envelope paper, bool reverse)
        {
            var adjustment = new Adjustment { Right = 2, Down = -3, Reverse = reverse };
            var page = Inscription.Front(paper, adjustment, "祝結婚");
            Require(page.IsFront && !new Inscription(paper, adjustment, "", "김").IsFront, "전·후면 선택");
            Require(string.Concat(page.Letters.Select(l => l.Text)) == "祝結婚", "전면 경조사 문구만 출력");
            Require(page.FitsEnvelope(), "전면 인쇄 범위");
            Require(Math.Abs(page.EmSizeMm - 40f * 25.4f / 72f) < 0.0001f, "전면 40pt 실측 크기");
            var first = page.Letters[0].Box;
            var last = page.Letters[2].Box;
            float centerY = (paper.Height + Envelope.FlapDepth) / 2 - 3;
            Require(Math.Abs((first.Top + last.Bottom) / 2 - centerY) < 0.001f, "앞면 몸통의 세로 중앙");
            foreach (var letter in page.Letters)
                Require(Math.Abs(letter.Box.Left + letter.Box.Width / 2 - (paper.Width / 2 + 2)) < 0.001f,
                    "한 세로줄의 가로 중앙");
            var middle = page.Letters[1].Box;
            Require(page.Letters.All(l => l.Box.Width == 16 && l.Box.Height == 16), "전면 16 mm 글자 칸");
            Require(middle.Top - first.Bottom == 16 && last.Top - middle.Bottom == 16,
                "글자 사이 한 칸씩 띄우기");
            using (var image = Render(page))
            {
                foreach (var letter in page.Letters)
                {
                    var r = letter.Box;
                    int left = (int)((reverse ? paper.Width - r.Right : r.Left) * 5);
                    int top = (int)((reverse ? paper.Height - r.Bottom : r.Top) * 5);
                    bool ink = false;
                    for (int x=left; !ink && x<left+(int)(r.Width*5); x++)
                        for (int y=top; !ink && y<top+(int)(r.Height*5); y++)
                            ink = image.GetPixel(x,y).R < 170;
                    Require(ink, "전면 문구 렌더링 " + letter.Text);
                }
            }
            adjustment = new Adjustment();
            int limit = Inscription.FrontMaxLength(paper);
            Require(limit == 7, "한 칸 띄운 전면 입력 한도");
            Require(Inscription.Front(paper, adjustment, new string('축', limit)).FitsEnvelope(), "한 줄 최대 길이");
            Require(!Inscription.Front(paper, adjustment, new string('축', limit+1)).FitsEnvelope(), "긴 문구 감지");
            Require(Inscription.Front(paper, adjustment, "   ").Letters.Count == 0, "빈 직접 입력");
            var custom = Inscription.Front(paper, adjustment, "  축 고희  ");
            Require(string.Concat(custom.Letters.Select(l => l.Text)) == "축고희" &&
                custom.Letters[1].Box.Top - custom.Letters[0].Box.Top == 64, "직접 입력 한글 정규화와 띄어쓰기");
        }

        public static void Main()
        {
            Require(Envelope.Company.Width == 100.3f && Envelope.Company.Height == 240, "회사 규격");
            Require(Envelope.Union.Width == 100.5f && Envelope.Union.Height == 239, "조합 규격");
            foreach (var paper in new[] { Envelope.Company, Envelope.Union })
                foreach (bool reverse in new[] { false, true })
                {
                    CheckSheet(paper, reverse);
                    CheckFront(paper, reverse);
                }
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
                a.Down = -2; a.Reverse = true; a.Feed = FeedAlignment.Right; prefs.Put(a); prefs.Save(path);
                var loaded = Preferences.Load(path);
                Require(loaded.LastPrinter == "P1566" && loaded.LastEnvelope == Envelope.Company.Name, "마지막 선택");
                var saved = loaded.For("P1566", Envelope.Company.Name);
                Require(saved.Right == 1.5m && saved.Down == -2 && saved.Reverse && saved.Feed == FeedAlignment.Right, "보정 저장 및 재읽기");
                Require(!loaded.For("다른 프린터", Envelope.Company.Name).Reverse, "프린터별 보정");
                Require(loaded.For("P1566", Envelope.Union.Name).Right == 0, "봉투별 보정");
            }
            finally { if (File.Exists(path)) File.Delete(path); }
            Console.WriteLine("두 규격의 전면·후면 배치, 한글·한자 렌더링, 회전·보정, A4 급지 위치, 설정 재읽기 통과");
        }
    }
}
