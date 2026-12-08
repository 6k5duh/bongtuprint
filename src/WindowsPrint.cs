using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace Bongtu
{
    internal static class WindowsPrint
    {
        // Fixed public fields of DEVMODEW. Preserve the driver's private data at the end.
        const int Fields = 72, Orientation = 76, PaperSize = 78, PaperLength = 80,
            PaperWidth = 82, Scale = 84, Copies = 86, Duplex = 94, FormName = 102;
        const int DmPaper = 2 | 4 | 8 | 0x10000;
        const int InAndOut = 8 | 2;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DocInfo
        {
            public int Size;
            public string Name, Output, DataType;
            public int Flags;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct FormInfo
        {
            public uint Flags;
            public IntPtr Name;
            public int Width, Height, Left, Top, Right, Bottom;
        }

        [DllImport("winspool.drv", ExactSpelling=true, EntryPoint="OpenPrinterW", CharSet=CharSet.Unicode, SetLastError=true)]
        static extern bool OpenPrinter(string name, out IntPtr printer, IntPtr defaults);
        [DllImport("winspool.drv")] static extern bool ClosePrinter(IntPtr printer);
        [DllImport("winspool.drv", ExactSpelling=true, EntryPoint="DocumentPropertiesW", CharSet=CharSet.Unicode)]
        static extern int DocumentProperties(IntPtr owner, IntPtr printer, string name, IntPtr output, IntPtr input, int mode);
        [DllImport("winspool.drv", ExactSpelling=true, EntryPoint="EnumFormsW", SetLastError=true)]
        static extern bool EnumForms(IntPtr printer, uint level, IntPtr buffer, uint size, out uint needed, out uint count);
        [DllImport("gdi32.dll", ExactSpelling=true, EntryPoint="CreateDCW", CharSet=CharSet.Unicode, SetLastError=true)]
        static extern IntPtr CreateDC(string driver, string device, string output, IntPtr mode);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern int GetDeviceCaps(IntPtr dc, int index);
        [DllImport("gdi32.dll", ExactSpelling=true, EntryPoint="StartDocW", CharSet=CharSet.Unicode, SetLastError=true)]
        static extern int StartDoc(IntPtr dc, ref DocInfo info);
        [DllImport("gdi32.dll", SetLastError=true)] static extern int StartPage(IntPtr dc);
        [DllImport("gdi32.dll", SetLastError=true)] static extern int EndPage(IntPtr dc);
        [DllImport("gdi32.dll", SetLastError=true)] static extern int EndDoc(IntPtr dc);
        [DllImport("gdi32.dll")] static extern int AbortDoc(IntPtr dc);

        static string FindForm(IntPtr printer, Envelope paper)
        {
            uint size, count;
            EnumForms(printer, 1, IntPtr.Zero, 0, out size, out count);
            if (size == 0 || size > 16 * 1024 * 1024) return null;
            IntPtr buffer = Marshal.AllocHGlobal((int)size);
            try
            {
                uint used;
                if (!EnumForms(printer, 1, buffer, size, out used, out count)) return null;
                int stride = Marshal.SizeOf(typeof(FormInfo));
                for (int i = 0; i < count; i++)
                {
                    var form = (FormInfo)Marshal.PtrToStructure(IntPtr.Add(buffer, i * stride), typeof(FormInfo));
                    if (form.Width == paper.Width10 * 100 && form.Height == paper.Height10 * 100)
                        return Marshal.PtrToStringUni(form.Name);
                }
                return null;
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }

        enum MediaRequest { Custom, Registered, DriverDefault }

        static IntPtr Configure(IntPtr handle, string printer, IntPtr mode, Envelope paper,
            MediaRequest request, string registeredForm)
        {
            if (DocumentProperties(IntPtr.Zero, handle, printer, mode, IntPtr.Zero, 2) != 1)
                throw new InvalidOperationException("프린터의 기본 설정을 읽을 수 없습니다.");
            int fields = Marshal.ReadInt32(mode, Fields);
            Marshal.WriteInt16(mode, Orientation, 1);
            fields |= 1;
            if ((fields & 16) != 0) Marshal.WriteInt16(mode, Scale, 100);
            if ((fields & 256) != 0) Marshal.WriteInt16(mode, Copies, 1);
            if ((fields & 4096) != 0) Marshal.WriteInt16(mode, Duplex, 1);
            if (request != MediaRequest.DriverDefault)
            {
                fields &= ~DmPaper;
                Marshal.WriteInt16(mode, PaperSize, 0);
                Marshal.WriteInt16(mode, FormName, 0);
                if (request == MediaRequest.Custom)
                {
                    fields |= 4 | 8;
                    Marshal.WriteInt16(mode, PaperLength, paper.Height10);
                    Marshal.WriteInt16(mode, PaperWidth, paper.Width10);
                }
                else
                {
                    fields |= 0x10000;
                    char[] chars = (registeredForm + "\0").ToCharArray();
                    Marshal.Copy(chars, 0, IntPtr.Add(mode, FormName), chars.Length);
                }
            }
            Marshal.WriteInt32(mode, Fields, fields);
            if (DocumentProperties(IntPtr.Zero, handle, printer, mode, mode, InAndOut) != 1) return IntPtr.Zero;
            return CreateDC("WINSPOOL", printer, null, mode);
        }

        internal static bool CorrectSheet(float width, float height, Envelope paper, int dpiX, int dpiY)
        {
            // Physical device dimensions are integral pixels. Allow one dot of rounding.
            return dpiX > 0 && dpiY > 0 &&
                Math.Abs(width - paper.Width) <= 25.4f / dpiX + 0.06f &&
                Math.Abs(height - paper.Height) <= 25.4f / dpiY + 0.06f;
        }

        public static void Print(string printer, Inscription page)
        {
            if (page.Letters.Count == 0) throw new InvalidOperationException("인쇄할 이름을 입력해 주세요.");
            IntPtr handle;
            if (!OpenPrinter(printer, out handle, IntPtr.Zero))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "선택한 프린터를 열 수 없습니다.");
            IntPtr mode = IntPtr.Zero;
            try
            {
                int size = DocumentProperties(IntPtr.Zero, handle, printer, IntPtr.Zero, IntPtr.Zero, 0);
                if (size < 166) throw new InvalidOperationException("프린터 드라이버의 용지 설정을 읽을 수 없습니다.");
                mode = Marshal.AllocHGlobal(size);
                string form = FindForm(handle, page.Paper);
                string measured = "";
                foreach (MediaRequest request in Enum.GetValues(typeof(MediaRequest)))
                {
                    if (request == MediaRequest.Registered && (string.IsNullOrEmpty(form) || form.Length >= 32)) continue;
                    IntPtr dc = Configure(handle, printer, mode, page.Paper, request, form);
                    if (dc == IntPtr.Zero) continue;
                    try
                    {
                        int dx = GetDeviceCaps(dc, 88), dy = GetDeviceCaps(dc, 90);
                        if (dx <= 0 || dy <= 0) continue;
                        float width = GetDeviceCaps(dc, 110) * 25.4f / dx;
                        float height = GetDeviceCaps(dc, 111) * 25.4f / dy;
                        if (!CorrectSheet(width, height, page.Paper, dx, dy))
                        {
                            measured = string.Format(" (드라이버 응답 {0:0.#} × {1:0.#} mm)", width, height);
                            continue;
                        }
                        int left = GetDeviceCaps(dc, 112), top = GetDeviceCaps(dc, 113);
                        var printable = new RectangleF(left * 25.4f / dx, top * 25.4f / dy,
                            GetDeviceCaps(dc, 8) * 25.4f / dx, GetDeviceCaps(dc, 10) * 25.4f / dy);
                        if (!page.Fits(printable))
                            throw new InvalidOperationException("글자가 프린터의 인쇄 가능 영역을 벗어납니다. 위치 보정에서 글자를 안쪽으로 옮겨 주세요.");
                        Spool(dc, page, dx, dy, left, top);
                        return;
                    }
                    finally { DeleteDC(dc); }
                }
                throw new InvalidOperationException("선택한 프린터에서 " + page.Paper.SizeText +
                    " 용지를 확인할 수 없습니다." + measured + "\nWindows 인쇄 기본 설정에서 이 크기의 사용자 지정 용지를 등록·선택한 후 다시 시도해 주세요.");
            }
            finally
            {
                if (mode != IntPtr.Zero) Marshal.FreeHGlobal(mode);
                ClosePrinter(handle);
            }
        }

        static void Check(int result, string action)
        {
            if (result <= 0) throw new Win32Exception(Marshal.GetLastWin32Error(), action + " 중 인쇄가 중단되었습니다.");
        }

        static void Spool(IntPtr dc, Inscription page, int dx, int dy, int left, int top)
        {
            var doc = new DocInfo { Size = Marshal.SizeOf(typeof(DocInfo)), Name = page.Paper.Name + " · 경조사 봉투" };
            Check(StartDoc(dc, ref doc), "인쇄 접수");
            try
            {
                Check(StartPage(dc), "용지 준비");
                using (var g = Graphics.FromHdc(dc))
                {
                    g.PageUnit = GraphicsUnit.Pixel;
                    g.TranslateTransform(-left, -top);
                    g.ScaleTransform(dx / 25.4f, dy / 25.4f);
                    page.Draw(g, Color.Black, true);
                    g.Flush(FlushIntention.Sync);
                }
                Check(EndPage(dc), "페이지 전송");
                Check(EndDoc(dc), "인쇄 완료");
            }
            catch { AbortDoc(dc); throw; }
        }
    }
}
