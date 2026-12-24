using System;
using System.Threading;
using System.Windows.Forms;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace RightEnter
{
[StructLayout(LayoutKind.Sequential)]
struct Pt
{
    public int x, y;
    public Pt(int a, int b)
    {
        x = a;
        y = b;
    }
}
[StructLayout(LayoutKind.Sequential)]
struct Rect
{
    public int l, t, r, b;
    public bool Includes(Pt p)
    {
        return p.x >= l && p.x < r && p.y >= t && p.y < b;
    }
}
[StructLayout(LayoutKind.Sequential)]
struct Gui
{
    public int size, flags;
    public IntPtr active, focus, capture, menu, move, caret;
    public Rect rect;
}
static class Native
{
    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr h, out uint id);
    [DllImport("user32.dll")]
    public static extern bool GetGUIThreadInfo(uint tid, ref Gui g);
    [DllImport("user32.dll")]
    public static extern bool IsChild(IntPtr h, IntPtr c);
    [DllImport("user32.dll")]
    public static extern bool GetClientRect(IntPtr h, out Rect r);
    [DllImport("user32.dll")]
    public static extern bool ClientToScreen(IntPtr h, ref Pt p);
    [DllImport("user32.dll")]
    public static extern bool ScreenToClient(IntPtr h, ref Pt p);
    [DllImport("user32.dll")]
    public static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool PostMessage(IntPtr h, uint msg, IntPtr wp, IntPtr lp);
    [DllImport("user32.dll")]
    public static extern bool SetProcessDpiAwarenessContext(IntPtr context);
    [DllImport("kernel32.dll")]
    public static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    public static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder path,
                                                        ref int len);
    [DllImport("kernel32.dll")]
    public static extern bool CloseHandle(IntPtr process);
    public static string Exe(uint id)
    {
        IntPtr h = OpenProcess(0x1000, false, id);
        if (h == IntPtr.Zero)
            return "";
        try
        {
            int len = 2048;
            var s = new StringBuilder(len);
            return QueryFullProcessImageName(h, 0, s, ref len) ? Path.GetFileName(s.ToString()) : "";
        }
        finally
        {
            CloseHandle(h);
        }
    }
    public static bool Allowed(string exe)
    {
        return String.Equals(exe, "ChatGPT.exe", StringComparison.OrdinalIgnoreCase) ||
               String.Equals(exe, "Codex.exe", StringComparison.OrdinalIgnoreCase);
    }
    public static bool Modifiers()
    {
        return GetAsyncKeyState(1) < 0 || GetAsyncKeyState(4) < 0 || GetAsyncKeyState(5) < 0 ||
               GetAsyncKeyState(6) < 0 || GetAsyncKeyState(16) < 0 || GetAsyncKeyState(17) < 0 ||
               GetAsyncKeyState(18) < 0 || GetAsyncKeyState(91) < 0 || GetAsyncKeyState(92) < 0;
    }
    [DllImport("user32.dll")]
    public static extern bool GetCursorPos(out Pt p);
    [DllImport("user32.dll")]
    public static extern IntPtr WindowFromPoint(Pt p);
    [DllImport("user32.dll")]
    public static extern IntPtr GetAncestor(IntPtr w, uint flags);
    [DllImport("user32.dll")]
    public static extern bool IsHungAppWindow(IntPtr w);
    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr w);
    [DllImport("user32.dll")]
    public static extern bool IsWindowEnabled(IntPtr w);
    [DllImport("user32.dll")]
    public static extern bool SetWindowPos(IntPtr w, IntPtr after, int x, int y, int cx, int cy, uint flags);
    public static bool Client(IntPtr w, Pt p)
    {
        Rect r;
        return GetClientRect(w, out r) && ScreenToClient(w, ref p) && r.Includes(p);
    }
    public static bool Same(IntPtr w, IntPtr other)
    {
        return other == w || (other != IntPtr.Zero && IsChild(w, other));
    }
    public static bool Snapshot(IntPtr w, out Gui g)
    {
        uint id;
        uint tid = GetWindowThreadProcessId(w, out id);
        g = new Gui();
        g.size = Marshal.SizeOf(typeof(Gui));
        return tid != 0 && GetGUIThreadInfo(tid, ref g) && (g.flags & 30) == 0 && !IsHungAppWindow(w) &&
               IsWindowEnabled(w) && IsWindowVisible(w);
    }
    public static bool Key(IntPtr dest)
    {
        return dest != IntPtr.Zero && PostMessage(dest, 0x100, (IntPtr)13, (IntPtr)0x001c0001) &&
               PostMessage(dest, 0x101, (IntPtr)13, (IntPtr)unchecked((int)0xc01c0001));
    }
}
// The badge only covers a small area under the pointer after a successful hold.
// It cannot activate, capture, move or hide the system pointer.
class Badge : Form
{
    public int released;
    public Badge()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(64, 64);
        BackColor = Color.FromArgb(128, 128, 128);
        DoubleBuffered = true;
        Opacity = 2.0 / 255.0;
        Text = "HoldReturn";
    }
    protected override bool ShowWithoutActivation
    {
        get {
            return true;
        }
    }
    protected override CreateParams CreateParams
    {
        get {
            var p = base.CreateParams;
            p.ExStyle |= 0x08000080;
            return p;
        }
    }
    public void Mark(Pt p)
    {
        if (!Visible)
        {
            Location = new Point(p.x - 32, p.y - 32);
            Show();
        }
        Native.SetWindowPos(Handle, (IntPtr)(-1), p.x - 32, p.y - 32, 64, 64, 0x0010);
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x21)
        {
            m.Result = (IntPtr)3;
            return;
        }
        if (m.Msg == 0x205)
        {
            released++;
            return;
        }
        if (m.Msg == 0x7b)
            return;
        base.WndProc(ref m);
    }
}
class Hold
{
    enum Phase
    {
        WaitUp,
        Ready,
        Press,
        Ack,
        Sent
    }
    Phase phase = Phase.WaitUp;
    public bool Waiting
    {
        get {
            return phase == Phase.Press || phase == Phase.Ack;
        }
    }
    public bool Committed
    {
        get {
            return phase == Phase.Sent;
        }
    }
    public int starts, shorts, sent, drag, aborted, errors;
    public string result = "ready";
    public const long Delay = 500;
    public readonly Badge badge;
    public readonly Func<IntPtr, bool> current;
    public readonly Func<bool> held;
    public readonly Func<IntPtr, Pt, bool> over;
    public IntPtr window, focus;
    Pt start;
    long began, confirmed;
    int released;
    public Hold(Badge ui, Func<IntPtr, bool> c, Func<bool> h, Func<IntPtr, Pt, bool> inside)
    {
        badge = ui;
        current = c;
        held = h;
        over = inside;
    }
    public void Abort(string why)
    {
        if (phase == Phase.Press || phase == Phase.Ack)
        {
            aborted++;
            result = why;
        }
        phase = Phase.WaitUp;
        if (badge.Visible)
            badge.Hide();
    }
    public void Step(long now, IntPtr w, bool down, Pt p, bool modified)
    {
        if (w == IntPtr.Zero || w != window)
        {
            Abort("focus changed");
            window = w;
            if (!down && w != IntPtr.Zero)
                phase = Phase.Ready;
            return;
        }
        if (phase == Phase.Sent)
        {
            if (!down || badge.released != released || now - confirmed > 3000 || modified || Moved(p, 34))
            {
                if (badge.Visible)
                    badge.Hide();
                phase = down ? Phase.WaitUp : Phase.Ready;
            }
            return;
        }
        if (!down)
        {
            if (phase == Phase.Press)
            {
                shorts++;
                result = "short";
            }
            if (phase == Phase.Ack)
                Abort("released during check");
            phase = Phase.Ready;
            return;
        }
        if (phase == Phase.WaitUp)
            return;
        if (modified)
        {
            Abort("combo");
            return;
        }
        Gui g;
        if (phase == Phase.Ready)
        {
            if (!over(w, p) || !Native.Snapshot(w, out g) || !Native.Same(w, g.focus))
            {
                Abort("outside");
                return;
            }
            start = p;
            began = now;
            focus = g.focus;
            starts++;
            phase = Phase.Press;
            result = "press";
            return;
        }
        if (Moved(p, 18))
        {
            drag++;
            Abort("drag");
            return;
        }
        if (phase == Phase.Press && now - began < Delay)
            return;
        if (now - began > 850 || !current(w) || !held() || !Native.Snapshot(w, out g) || g.focus != focus)
        {
            Abort("late or focus changed");
            return;
        }
        if (phase == Phase.Press)
        {
            if (!over(w, p))
            {
                Abort("outside");
                return;
            }
            if (g.capture != IntPtr.Zero && !Native.Same(w, g.capture))
            {
                Abort("foreign capture");
                return;
            }
            if (g.capture != IntPtr.Zero && !Native.PostMessage(g.capture, 0x1F, IntPtr.Zero, IntPtr.Zero))
            {
                errors++;
                Abort("cancel failed");
                return;
            }
            phase = Phase.Ack;
            if (g.capture != IntPtr.Zero)
                return;
        }
        if (g.capture != IntPtr.Zero)
            return;
        if (!held() || !current(w) || !over(w, p))
        {
            Abort("cancelled");
            return;
        }
        released = badge.released;
        badge.Mark(p);
        if (!current(w) || !held() || !Native.Snapshot(w, out g) || g.focus != focus ||
            g.capture != IntPtr.Zero)
        {
            Abort("focus lost");
            return;
        }
        if (!Native.Key(focus))
        {
            errors++;
            Abort("post failed");
            return;
        }
        sent++;
        confirmed = now;
        phase = Phase.Sent;
        result = "posted";
    }
    bool Moved(Pt p, int delta)
    {
        return Math.Abs(p.x - start.x) > delta || Math.Abs(p.y - start.y) > delta;
    }
}
}
