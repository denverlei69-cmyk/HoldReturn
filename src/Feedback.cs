using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
namespace RightEnter
{
sealed class Prefs
{
    public int style = 0, progress = 0;
    public string ShortName
    {
        get {
            return "ABC" [style].ToString();
        }
    }
    public bool Early
    {
        get {
            return progress == 2 || (progress == 0 && style == 0);
        }
    }
    readonly string path;
    public Prefs(string dir)
    {
        path = Path.Combine(dir, "choice.txt");
        if (File.Exists(path))
        {
            try
            {
                string[] a = File.ReadAllLines(path);
                if (a.Length >= 2)
                {
                    int i = "ABC".IndexOf(a[0], StringComparison.Ordinal);
                    int j;
                    if (a[0].Length == 1 && i >= 0)
                        style = i;
                    if (Int32.TryParse(a[1], out j) && j >= 0 && j <= 2)
                        progress = j;
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
    public bool Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".new";
            File.WriteAllLines(temp, new[] { ShortName, progress.ToString() });
            if (File.Exists(path))
                File.Replace(temp, path, null);
            else
                File.Move(temp, path);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
}
// Observes the outcome of Hold.Step, never submits input or modifies the gesture.
sealed class Feedback : IDisposable
{
    readonly Prefs prefs;
    readonly Art art = new Art();
    readonly Picture picture = new Picture();
    Colors surface;
    Pt anchor;
    Rect bounds;
    double scale;
    int lastStart, lastSent, style;
    bool early, text, motion;
    long started, posted, cancelled;
    bool preview;
    IntPtr owner;
    public int frames, posts, failures, previews;
    public int CurrentStyle
    {
        get {
            return style;
        }
    }
    public bool CurrentEarly
    {
        get {
            return early;
        }
    }
    public bool Visible
    {
        get {
            return picture.Visible;
        }
    }
    public bool Active { get; private set; }
    public Feedback(Prefs p)
    {
        prefs = p;
    }
    public void Interrupt()
    {
        Active = false;
        preview = false;
        picture.Hide();
    }
    void Begin(long now, Pt p, IntPtr w, bool demo)
    {
        Interrupt();
        started = now;
        posted = cancelled = -1;
        anchor = p;
        owner = w;
        style = prefs.style;
        early = prefs.Early;
        scale = Display.Scale(p, out bounds);
        text = Display.IsText();
        motion = Display.Motion();
        surface = new Colors();
        surface.Check(p);
        preview = demo;
        Active = true;
    }
    public void Preview(long now, Pt p)
    {
        try
        {
            Begin(now, p, IntPtr.Zero, true);
            previews++;
        }
        catch
        {
            Interrupt();
            failures++;
        }
    }
    public void Observe(Hold h, long now, IntPtr w, bool down, Pt p, bool modified, bool rising)
    {
        try
        {
            if (lastStart != h.starts)
            {
                lastStart = h.starts;
                Begin(now, p, w, false);
            }
            else if (rising)
                Interrupt();
            if (!Active)
                return;
            if (preview)
            {
                if (down)
                {
                    Interrupt();
                    return;
                }
                // A demo is purely visual, with no dependency on or mutation of Hold.
                if (now - started >= Hold.Delay && posted < 0)
                    posted = started + Hold.Delay;
            }
            else
            {
                if (owner != w || w == IntPtr.Zero)
                {
                    Interrupt();
                    return;
                }
                if (lastSent != h.sent && h.Committed && h.result == "posted")
                {
                    posted = now;
                    anchor = p;
                    posts++;
                }
                else if (posted < 0)
                {
                    if (h.Waiting)
                        anchor = p;
                    else if (cancelled < 0)
                    {
                        if (!early || now - started < 86)
                        {
                            Interrupt();
                            return;
                        }
                        cancelled = now;
                    }
                }
                else if (modified || (down && !h.Committed))
                {
                    Interrupt();
                    return;
                }
            }
            Paint(now);
        }
        catch
        {
            Interrupt();
            failures++;
        }
        finally
        {
            lastSent = h.sent;
        }
    }
    void Paint(long now)
    {
        long elapsed = (cancelled < 0 ? now : cancelled) - started, age = posted < 0 ? -1 : now - posted,
             fade = cancelled < 0 ? -1 : now - cancelled;
        if (age >= (style == 0 ? 340 : style == 1 ? 354 : 366) || fade >= 78)
        {
            Interrupt();
            return;
        }
        if (age < 0 && (!early || elapsed < 86))
            return;
        if (!bounds.Includes(anchor))
            scale = Display.Scale(anchor, out bounds);
        int sx = anchor.x + 34 * scale > bounds.r ? -1 : 1, sy = anchor.y - 28 * scale < bounds.t ? -1 : 1;
        int n = 2 * (int)Math.Ceiling(48 * scale);
        Bitmap b = picture.Prepare(n);
        art.Render(b, style, surface.light, text, early, motion, sx, sy, scale, elapsed, age, fade);
        picture.Present(anchor);
        frames++;
    }
    public void Dispose()
    {
        picture.Dispose();
        art.Dispose();
    }
}
}
