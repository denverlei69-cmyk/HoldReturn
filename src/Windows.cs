using System;
using System.Runtime.InteropServices;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Threading;
namespace RightEnter
{
// Top-down premultiplied DIB. The same surface is reused until monitor DPI changes.
sealed class Surface : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    struct DIB
    {
        public uint size;
        public int width, height;
        public ushort planes, bpp;
        public uint compression, bytes;
        public int xppm, yppm;
        public uint used, important;
    }
    [DllImport("gdi32.dll")]
    static extern IntPtr CreateCompatibleDC(IntPtr src);
    [DllImport("gdi32.dll")]
    static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")]
    static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")]
    static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")]
    static extern IntPtr CreateDIBSection(IntPtr dc, ref DIB bmi, uint colors, out IntPtr mem, IntPtr section,
                                          uint offset);
    IntPtr dib, previous;
    public IntPtr dc, mem;
    public Bitmap frame;
    public Surface(int n)
    {
        try
        {
            dc = CreateCompatibleDC(IntPtr.Zero);
            if (dc == IntPtr.Zero)
                throw new Win32Exception();
            DIB d = new DIB { size = 40, width = n, height = -n, planes = 1, bpp = 32 };
            dib = CreateDIBSection(dc, ref d, 0, out mem, IntPtr.Zero, 0);
            if (dib == IntPtr.Zero || mem == IntPtr.Zero)
                throw new Win32Exception();
            previous = SelectObject(dc, dib);
            if (previous == IntPtr.Zero)
                throw new Win32Exception();
            frame = new Bitmap(n, n, n * 4, PixelFormat.Format32bppPArgb, mem);
        }
        catch
        {
            Dispose();
            throw;
        }
    }
    public void Dispose()
    {
        if (frame != null)
        {
            frame.Dispose();
            frame = null;
        }
        if (previous != IntPtr.Zero)
        {
            SelectObject(dc, previous);
            previous = IntPtr.Zero;
        }
        if (dib != IntPtr.Zero)
        {
            DeleteObject(dib);
            dib = IntPtr.Zero;
        }
        if (dc != IntPtr.Zero)
        {
            DeleteDC(dc);
            dc = IntPtr.Zero;
        }
    }
}
sealed class Picture : NativeWindow, IDisposable
{
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    struct Blend
    {
        public byte op, flags, alpha, format;
    }
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool UpdateLayeredWindow(IntPtr w, IntPtr dc, ref Pt dst, ref Pt size, IntPtr src,
                                           ref Pt origin, uint key, ref Blend blend, uint flags);
    [DllImport("user32.dll")]
    static extern bool ShowWindow(IntPtr w, int show);
    Surface buf;
    public bool Visible { get; private set; }
    public Picture()
    {
        var cp = new CreateParams();
        cp.ExStyle = 0x080800A0; // no activation, layered, tool window, mouse-transparent
        cp.Style = unchecked((int)0x80000000);
        cp.Caption = "HoldReturn · Visual";
        cp.Width = 1;
        cp.Height = 1;
        CreateHandle(cp);
    }
    public Bitmap Prepare(int n)
    {
        if (buf != null && buf.frame.Width != n)
        {
            buf.Dispose();
            buf = null;
        }
        if (buf == null)
            buf = new Surface(n);
        return buf.frame;
    }
    public void Present(Pt point)
    {
        int n = buf.frame.Width;
        Pt s = new Pt(n, n), pos = new Pt(point.x - n / 2, point.y - n / 2), zero = new Pt();
        Blend blend = new Blend { alpha = 255, format = 1 };
        if (!UpdateLayeredWindow(Handle, IntPtr.Zero, ref pos, ref s, buf.dc, ref zero, 0, ref blend, 2))
            throw new Win32Exception();
        if (!Visible)
        {
            if (!Native.SetWindowPos(Handle, (IntPtr)(-1), pos.x, pos.y, n, n, 0x0050))
                throw new Win32Exception();
            Visible = true;
        }
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x84)
        {
            m.Result = (IntPtr)(-1);
            return;
        }
        if (m.Msg == 0x21)
        {
            m.Result = (IntPtr)3;
            return;
        }
        base.WndProc(ref m);
    }
    public void Hide()
    {
        if (Visible)
        {
            ShowWindow(Handle, 0);
            Visible = false;
        }
    }
    public void Dispose()
    {
        Hide();
        if (Handle != IntPtr.Zero)
            DestroyHandle();
        if (buf != null)
            buf.Dispose();
    }
}
sealed class Colors
{
    [DllImport("user32.dll")]
    static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")]
    static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")]
    static extern bool BitBlt(IntPtr dst, int x, int y, int w, int h, IntPtr src, int left, int top,
                              uint code);
    [DllImport("gdi32.dll")]
    static extern bool GdiFlush();
    public volatile bool light;
    static int busy;
    // Measure brightness locally once per gesture. No pixels or positions are saved.
    public void Check(Pt p)
    {
        if (Interlocked.Exchange(ref busy, 1) != 0)
            return;
        ThreadPool.QueueUserWorkItem(delegate {
            try
            {
                using (var s = new Surface(15))
                {
                    IntPtr dc = GetDC(IntPtr.Zero);
                    if (dc == IntPtr.Zero)
                        return;
                    try
                    {
                        if (!BitBlt(s.dc, 0, 0, 15, 15, dc, p.x - 7, p.y - 7, 0xcc0020))
                            return;
                        GdiFlush();
                    }
                    finally
                    {
                        ReleaseDC(IntPtr.Zero, dc);
                    }
                    int high = 0;
                    for (int i = 0; i < 225; i++)
                    {
                        int v = Marshal.ReadInt32(s.mem, 4 * i);
                        if (54 * ((v >> 16) & 255) + 183 * ((v >> 8) & 255) + 19 * (v & 255) > 128 * 256)
                            high++;
                    }
                    light = high >= 113;
                }
            }
            catch
            {
            }
            finally
            {
                Interlocked.Exchange(ref busy, 0);
            }
        });
    }
}
static class Display
{
    [StructLayout(LayoutKind.Sequential)]
    struct Info
    {
        public int size;
        public Rect screen, work;
        public uint flags;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct CursorInfo
    {
        public int size, flags;
        public IntPtr handle;
        public Pt pt;
    }
    [DllImport("user32.dll")]
    static extern IntPtr MonitorFromPoint(Pt p, int flags);
    [DllImport("user32.dll")]
    static extern bool GetMonitorInfo(IntPtr m, ref Info info);
    [DllImport("shcore.dll")]
    static extern int GetDpiForMonitor(IntPtr m, int type, out uint dx, out uint dy);
    [DllImport("user32.dll")]
    static extern bool GetCursorInfo(ref CursorInfo info);
    [DllImport("user32.dll")]
    static extern IntPtr LoadCursor(IntPtr inst, IntPtr id);
    [DllImport("user32.dll")]
    static extern bool SystemParametersInfo(uint action, uint param, out int value, uint flags);
    public static bool Motion()
    {
        int v;
        return !SystemParametersInfo(0x1042, 0, out v, 0) || v != 0;
    }
    public static bool IsText()
    {
        CursorInfo c = new CursorInfo { size = Marshal.SizeOf(typeof(CursorInfo)) };
        return GetCursorInfo(ref c) && c.handle != IntPtr.Zero &&
               c.handle == LoadCursor(IntPtr.Zero, (IntPtr)32513);
    }
    public static double Scale(Pt p, out Rect r)
    {
        IntPtr m = MonitorFromPoint(p, 2);
        Info i = new Info { size = Marshal.SizeOf(typeof(Info)) };
        GetMonitorInfo(m, ref i);
        r = i.screen;
        uint dx, dy;
        if (GetDpiForMonitor(m, 0, out dx, out dy) == 0 && dx >= 72 && dx <= 768)
            return dx / 96.0;
        return 1;
    }
}
}
