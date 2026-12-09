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
        const int Fields = 72, Orientation = 76, Scale = 84, Copies = 86, Duplex = 94;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DocInfo
        {
            public int Size;
            public string Name, Output, DataType;
            public int Flags;
        }

        [DllImport("winspool.drv", ExactSpelling=true, EntryPoint="OpenPrinterW", CharSet=CharSet.Unicode, SetLastError=true)]
        static extern bool OpenPrinter(string name, out IntPtr printer, IntPtr defaults);
        [DllImport("winspool.drv")] static extern bool ClosePrinter(IntPtr printer);
        [DllImport("winspool.drv", ExactSpelling=true, EntryPoint="DocumentPropertiesW", CharSet=CharSet.Unicode)]
        static extern int DocumentProperties(IntPtr owner, IntPtr printer, string name, IntPtr output, IntPtr input, int mode);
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

        public static void Print(string printer, Inscription page)
        {
            if (page.Letters.Count == 0) throw new InvalidOperationException(page.IsFront ?
                "전면에 인쇄할 문구를 입력해 주세요." : "인쇄할 이름을 입력해 주세요.");
            if (!page.FitsEnvelope())
                throw new InvalidOperationException("글자가 봉투 가장자리를 벗어납니다. 위치 보정에서 글자를 안쪽으로 옮겨 주세요.");

            IntPtr handle;
            if (!OpenPrinter(printer, out handle, IntPtr.Zero))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "선택한 프린터를 열 수 없습니다.");
            IntPtr mode = IntPtr.Zero, dc = IntPtr.Zero;
            try
            {
                int size = DocumentProperties(IntPtr.Zero, handle, printer, IntPtr.Zero, IntPtr.Zero, 0);
                if (size < Duplex + sizeof(short)) throw new InvalidOperationException("프린터 설정을 읽을 수 없습니다.");
                mode = Marshal.AllocHGlobal(size);
                if (DocumentProperties(IntPtr.Zero, handle, printer, mode, IntPtr.Zero, 2) != 1)
                    throw new InvalidOperationException("프린터의 기본 설정을 읽을 수 없습니다.");

                // Retain the selected form, paper dimensions and tray. Print one portrait page at actual size.
                int fields = Marshal.ReadInt32(mode, Fields);
                Marshal.WriteInt16(mode, Orientation, 1);
                Marshal.WriteInt32(mode, Fields, fields | 1);
                if ((fields & 16) != 0) Marshal.WriteInt16(mode, Scale, 100);
                if ((fields & 256) != 0) Marshal.WriteInt16(mode, Copies, 1);
                if ((fields & 4096) != 0) Marshal.WriteInt16(mode, Duplex, 1);
                if (DocumentProperties(IntPtr.Zero, handle, printer, mode, mode, 8 | 2) != 1)
                    throw new InvalidOperationException("프린터에서 인쇄 설정을 적용할 수 없습니다.");
                dc = CreateDC("WINSPOOL", printer, null, mode);
                if (dc == IntPtr.Zero)
                    throw new Win32Exception(Marshal.GetLastWin32Error(), "프린터를 준비할 수 없습니다.");

                int dx = GetDeviceCaps(dc, 88), dy = GetDeviceCaps(dc, 90);
                if (dx <= 0 || dy <= 0) throw new InvalidOperationException("프린터의 인쇄 해상도를 읽을 수 없습니다.");
                float feedX = page.FeedOffsetMm(GetDeviceCaps(dc, 110) * 25.4f / dx) * dx / 25.4f;
                Spool(dc, page, dx, dy, feedX - GetDeviceCaps(dc, 112), -GetDeviceCaps(dc, 113));
            }
            finally
            {
                if (dc != IntPtr.Zero) DeleteDC(dc);
                if (mode != IntPtr.Zero) Marshal.FreeHGlobal(mode);
                ClosePrinter(handle);
            }
        }

        static void Check(int result, string action)
        {
            if (result <= 0) throw new Win32Exception(Marshal.GetLastWin32Error(), action + " 중 인쇄가 중단되었습니다.");
        }

        static void Spool(IntPtr dc, Inscription page, int dx, int dy, float originX, float originY)
        {
            var doc = new DocInfo { Size = Marshal.SizeOf(typeof(DocInfo)), Name = page.Paper.Name + " · 경조사 봉투" };
            Check(StartDoc(dc, ref doc), "인쇄 접수");
            try
            {
                Check(StartPage(dc), "용지 준비");
                using (var g = Graphics.FromHdc(dc))
                {
                    g.PageUnit = GraphicsUnit.Pixel;
                    g.TranslateTransform(originX, originY);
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
