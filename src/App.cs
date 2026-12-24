using System;
using System.Threading;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Diagnostics;
using System.Windows.Forms;
using System.Runtime.InteropServices;
namespace RightEnter
{
sealed class Tray : IDisposable
{
    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr h);
    readonly NotifyIcon icon = new NotifyIcon();
    readonly Icon[] images = new Icon[3];
    readonly Prefs prefs;
    readonly ContextMenuStrip menu = new ContextMenuStrip();
    static readonly bool zh =
        System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh";
    readonly string[] names = zh ? new[] { "A　细环", "B　微型键帽", "C　双弧" }
                                 : new[] { "A   Ring", "B   Keycap", "C   Twin arcs" };
    readonly string[] modes = zh ? new[] { "按方案默认", "仅触发时", "全部显示进度" }
                                 : new[] { "Style default", "Confirmation only", "Always show progress" };
    public readonly ToolStripMenuItem[] styles = new ToolStripMenuItem[3],
                                        progress = new ToolStripMenuItem[3];
    public readonly ToolStripMenuItem play;
    public bool enabled = true, requested;
    readonly Hold h;
    readonly Feedback fx;
    static Icon Make(int style)
    {
        using (var b = new Bitmap(48, 48))
        {
            using (var g = Graphics.FromImage(b))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                using (var fill = new SolidBrush(new[] {
                           Color.FromArgb(59, 78, 111), Color.FromArgb(32, 91, 178),
                               Color.FromArgb(6, 117, 102)
                       }[style]))
                {
                    g.FillEllipse(fill, 1, 1, 46, 46);
                    g.DrawEllipse(Pens.White, 1, 1, 46, 46);
                }
                using (var f = new Font("Segoe UI", 31, FontStyle.Bold, GraphicsUnit.Pixel)) using (
                    var fmt = new StringFormat { Alignment = StringAlignment.Center,
                                                 LineAlignment = StringAlignment.Center })
                    g.DrawString("ABC" [style].ToString(), f, Brushes.White, new RectangleF(0, -1, 48, 48),
                                 fmt);
            }
            var ptr = b.GetHicon();
            try
            {
                using (var borrowed = Icon.FromHandle(ptr)) return (Icon)borrowed.Clone();
            }
            finally
            {
                DestroyIcon(ptr);
            }
        }
    }
    void Sync()
    {
        for (int i = 0; i < 3; i++)
        {
            styles[i].Checked = i == prefs.style;
            progress[i].Checked = i == prefs.progress;
        }
        icon.Icon = images[prefs.style];
        icon.Text = "HoldReturn · " + (enabled ? names[prefs.style] : (zh ? "暂停" : "Paused")) + " · " +
                    modes[prefs.progress];
    }
    void Choose(int i, bool isMode)
    {
        if (isMode)
            prefs.progress = i;
        else
            prefs.style = i;
        Sync();
        if (!prefs.Save())
            icon.ShowBalloonTip(2500, "HoldReturn",
                                zh ? "本次选择已生效，但未能保存。"
                                   : "Preference active for this session only.",
                                ToolTipIcon.Warning);
    }
    public Tray(Prefs p, Hold hold, Feedback feedback, bool show)
    {
        prefs = p;
        h = hold;
        fx = feedback;
        var on = new ToolStripMenuItem(zh ? "启用右键长按回车"
                                          : "Enable hold for Enter") { Checked = true, CheckOnClick = true };
        on.CheckedChanged += delegate
        {
            enabled = on.Checked;
            h.Abort("disabled");
            fx.Interrupt();
            Sync();
        };
        menu.Items.Add(on);
        var effects = new ToolStripMenuItem(zh ? "回车动效" : "Enter animation");
        var when = new ToolStripMenuItem(zh ? "进度显示" : "Progress");
        for (int j = 0; j < 3; ++j)
        {
            int i = j;
            images[i] = Make(i);
            styles[i] = new ToolStripMenuItem(names[i], null, delegate { Choose(i, false); });
            progress[i] = new ToolStripMenuItem(modes[i], null, delegate { Choose(i, true); });
            effects.DropDownItems.Add(styles[i]);
            when.DropDownItems.Add(progress[i]);
        }
        effects.DropDownItems.Add(new ToolStripSeparator());
        effects.DropDownItems.Add(when);
        play = new ToolStripMenuItem(zh ? "预览当前动效" : "Preview animation", null,
                                     delegate { requested = true; });
        effects.DropDownItems.Add(play);
        menu.Items.Add(effects);
        var stats = menu.Items.Add(zh ? "统计" : "Session");
        stats.Enabled = false;
        menu.Opening += delegate
        {
            stats.Text = zh ? ("长按回车 " + h.sent + " 次 · 短按 " + h.shorts + " 次")
                            : ("Enter " + h.sent + " · Short clicks " + h.shorts);
        };
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(zh ? "退出" : "Exit", null, delegate { Application.Exit(); });
        icon.ContextMenuStrip = menu;
        icon.DoubleClick += delegate
        {
            requested = true;
        };
        Sync();
        icon.Visible = show;
    }
    public void Dispose()
    {
        icon.Visible = false;
        icon.Dispose();
        menu.Dispose();
        foreach (var i in images)
            i.Dispose();
    }
}
static class Run
{
    static readonly string dir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HoldReturn");

    static uint cached;
    static bool allowed;
    static int faults;
    static bool prev;

    static IntPtr Target()
    {
        IntPtr w = Native.GetForegroundWindow();
        if (w == IntPtr.Zero)
            return w;
        uint id;
        if (Native.GetWindowThreadProcessId(w, out id) == 0)
            return IntPtr.Zero;
        if (cached != id)
        {
            allowed = Native.Allowed(Native.Exe(id));
            cached = id;
        }
        return allowed ? w : IntPtr.Zero;
    }
    static bool Down()
    {
        return Native.GetAsyncKeyState(2) < 0;
    }
    static bool CursorOn(IntPtr w, Pt p)
    {
        return Native.Client(w, p) && Native.GetAncestor(Native.WindowFromPoint(p), 2) == w;
    }
    [STAThread]
    static int Main()
    {
        Native.SetProcessDpiAwarenessContext((IntPtr)(-4));
        bool first;
        using (var mutex = new Mutex(true, @"Local\RightEnterHoldReturn4", out first))
        {
            if (!first)
            {
                MessageBox.Show(System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName ==
                                        "zh"
                                    ? "HoldReturn 已在运行，请检查系统托盘。"
                                    : "HoldReturn is already running. Check your system tray.",
                                "HoldReturn", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return 0;
            }
            Application.EnableVisualStyles();
            var prefs = new Prefs(dir);
            using (var badge = new Badge()) using (var fx = new Feedback(prefs)) using (
                var t = new System.Windows.Forms.Timer())
            {
                var sw = Stopwatch.StartNew();
                var h = new Hold(badge, w => Target() == w, () => Down() && !Native.Modifiers(), CursorOn);
                using (var tray = new Tray(prefs, h, fx, true))
                {

                    t.Interval = 16;
                    t.Tick += delegate
                    {
                        try
                        {
                            long now = sw.ElapsedMilliseconds;
                            IntPtr w = tray.enabled ? Target() : IntPtr.Zero;
                            bool live = w != IntPtr.Zero;
                            bool down = live && Down();
                            bool rising = down && !prev;

                            prev = down;
                            Pt pt = new Pt();
                            if (down && !Native.GetCursorPos(out pt))
                            {
                                h.Abort("no position");
                                fx.Interrupt();
                                return;
                            }
                            bool modified = down && Native.Modifiers();
                            h.Step(now, w, down, pt, modified);
                            if (tray.requested)
                            {
                                tray.requested = false;
                                Pt pointer;
                                if (!down && !h.Committed && !h.Waiting && Native.GetCursorPos(out pointer))
                                    fx.Preview(now, pointer);
                            }
                            fx.Observe(h, now, w, down, pt, modified, rising);
                            int next = live || fx.Active ? 16 : 150;
                            if (t.Interval != next)
                                t.Interval = next;
                        }
                        catch
                        {
                            faults++;
                            h.Abort("fault");
                            fx.Interrupt();
                            if (faults >= 3)
                                Application.Exit();
                        }
                    };
                    t.Start();
                    try
                    {
                        Application.Run();
                    }
                    finally
                    {
                        t.Stop();
                        h.Abort("exit");
                        fx.Interrupt();
                    }
                }
            }
        }
        return 0;
    }
}
}
