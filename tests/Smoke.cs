using System;
using System.IO;
using System.Windows.Forms;

namespace RightEnter
{
// Opt-in desktop checks. Drive preview times directly, never the live input loop.
static class Smoke
{
    static int passed;

    static void Check(string name, bool condition)
    {
        if (!condition)
            throw new InvalidOperationException(name);
        passed++;
    }

    static void Preview(Tray tray, Hold hold, Feedback fx, string directory, Pt center, int style, int mode)
    {
        string id = String.Format("{0}, mode {1}: ", "ABC"[style], mode);
        tray.styles[style].PerformClick();
        tray.progress[mode].PerformClick();
        tray.play.PerformClick();
        Check(id + "preview requested", tray.requested);
        tray.requested = false;
        var saved = new Prefs(directory);
        Check(id + "preference round-trip", saved.style == style && saved.progress == mode);
        for (int i = 0; i < 3; i++)
        {
            Check(id + "menu selection",
                  tray.styles[i].Checked == (i == style) && tray.progress[i].Checked == (i == mode));
        }

        IntPtr hit = Native.WindowFromPoint(center);
        IntPtr foreground = Native.GetForegroundWindow();
        fx.Preview(0, center);
        tray.styles[(style + 1) % 3].PerformClick();
        bool early = mode == 2 || (mode == 0 && style == 0);
        Check(id + "style held for current preview", fx.CurrentStyle == style && fx.CurrentEarly == early);
        foreach (int t in new[] { 0, 80, 320, 499, 502, 598, 695, 900 })
        {
            fx.Observe(hold, t, IntPtr.Zero, false, center, false, false);
            Application.DoEvents();
            bool visible = t >= 500 ? t < 500 + (style == 0   ? 340
                                                 : style == 1 ? 354
                                                              : 366)
                                    : early && t >= 86;
            Check(id + "visibility at " + t, fx.Visible == visible);
            Check(id + "pointer pass-through", Native.WindowFromPoint(center) == hit);
            Check(id + "no activation", foreground == Native.GetForegroundWindow());
            Check(id + "preview only",
                  !hold.badge.Visible && hold.sent == 0 && hold.starts == 0 && fx.posts == 0);
        }
    }

    static void CheckBadge(Badge badge, Pt center)
    {
        IntPtr foreground = Native.GetForegroundWindow();
        try
        {
            badge.Mark(center);
            Application.DoEvents();
            Check("badge does not activate", foreground == Native.GetForegroundWindow());
            foreach (int x in new[] { -32, 0, 31 })
            {
                foreach (int y in new[] { -32, 0, 31 })
                {
                    Pt p = new Pt(center.x + x, center.y + y);
                    Check("inside badge at " + x + "," + y, Native.WindowFromPoint(p) == badge.Handle);
                }
            }
            Check("outside badge", Native.WindowFromPoint(new Pt(center.x + 32, center.y)) != badge.Handle);
        }
        finally
        {
            badge.Hide();
        }
    }

    static void Exercise(string directory)
    {
        Check("scope", Native.Allowed("ChatGPT.exe") && Native.Allowed("codex.exe") &&
                           !Native.Allowed("chrome.exe") && !Native.Allowed("explorer.exe"));
        var prefs = new Prefs(directory);
        using (var badge = new Badge()) using (var fx = new Feedback(prefs))
        {
            var hold = new Hold(badge, w => false, () => false, (w, p) => false);
            using (var tray = new Tray(prefs, hold, fx, false))
            {
                Check("initial selection A",
                      prefs.style == 0 && prefs.progress == 0 && tray.styles[0].Checked);
                var screens = Screen.AllScreens;
                Check("interactive display", screens.Length > 0 && SystemInformation.UserInteractive);
                foreach (var screen in screens)
                {
                    var bounds = screen.Bounds;
                    var center = new Pt(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
                    for (int style = 0; style < 3; style++)
                        for (int mode = 0; mode < 3; mode++)
                            Preview(tray, hold, fx, directory, center, style, mode);
                    CheckBadge(badge, center);
                }
                Check("preview count", fx.previews == 9 * screens.Length);
                Check("no render faults", fx.failures == 0 && fx.frames > 0);
                Console.WriteLine("PASS: {0} desktop checks, {1} previews, {2} frames", passed, fx.previews,
                                  fx.frames);
            }
        }
    }

    [STAThread]
    static int Main()
    {
        try
        {
            Native.SetProcessDpiAwarenessContext((IntPtr)(-4));
            Application.EnableVisualStyles();
            string directory =
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "prefs-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                Exercise(directory);
            }
            finally
            {
                File.Delete(Path.Combine(directory, "choice.txt.new"));
                File.Delete(Path.Combine(directory, "choice.txt"));
                Directory.Delete(directory);
            }
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("FAIL: " + ex.Message);
            return 1;
        }
    }
}
}
