using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace RightEnter
{
// Translation of index.html HR.draw. All geometry is in 96 dpi units about the
// hotspot. The actual system cursor is never drawn into this surface.
sealed class Art : IDisposable
{
    const int Sample = 2;
    static readonly int[,] Palette = { { 0xF3F8FF, 0x394A60 },
                                       { 0xB8DEFF, 0x235EA6 },
                                       { 0x90E4CD, 0x0B796B } };
    readonly Bitmap[] layers = new Bitmap[3];
    readonly Graphics[] ports = new Graphics[3];
    readonly ImageAttributes opacity = new ImageAttributes();
    readonly ColorMatrix alpha = new ColorMatrix();
    readonly Pen pen = new Pen(Color.White);
    readonly SolidBrush brush = new SolidBrush(Color.White);
    readonly GraphicsPath enter = new GraphicsPath();
    readonly GraphicsPath[] outer = new GraphicsPath[2], face = new GraphicsPath[2],
                            shine = new GraphicsPath[2];
    double centerX, centerY, density;
    int depth, ink, back;
    bool light;
    Graphics Port
    {
        get {
            return ports[depth];
        }
    }
    static double Clamp(double t)
    {
        return t <= 0 ? 0 : t >= 1 ? 1 : t;
    }
    static double Smooth(double t)
    {
        t = Clamp(t);
        return t * t * (3 - 2 * t);
    }
    static double Out(double t)
    {
        t = 1 - Clamp(t);
        return 1 - t * t * t;
    }
    static double Tail(double age, double hold, double fade)
    {
        return 1 - Smooth((age - hold) / fade);
    }
    static double F(double v)
    {
        return Math.Round(v, 3, MidpointRounding.AwayFromZero);
    }
    static Color RGBA(int rgb, double a)
    {
        return Color.FromArgb(((int)(Clamp(a) * 255 + .5) << 24) | rgb);
    }
    static GraphicsPath Rect(float x, float y, float w, float h, float r)
    {
        var p = new GraphicsPath();
        float d = 2 * r;
        p.AddArc(x, y, d, d, 180, 90);
        p.AddArc(x + w - d, y, d, d, 270, 90);
        p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        p.AddArc(x, y + h - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
    static void Quad(GraphicsPath p, float x1, float y1, float cx, float cy, float x2, float y2)
    {
        p.AddBezier(x1, y1, (x1 + 2 * cx) / 3, (y1 + 2 * cy) / 3, (x2 + 2 * cx) / 3, (y2 + 2 * cy) / 3, x2,
                    y2);
    }
    public Art()
    {
        pen.StartCap = pen.EndCap = LineCap.Round;
        pen.LineJoin = LineJoin.Round;
        enter.AddLine(6.1f, -5.25f, 6.1f, -1.15f);
        Quad(enter, 6.1f, -1.15f, 6.1f, 1.85f, 3.1f, 1.85f);
        enter.AddLine(3.1f, 1.85f, -6f, 1.85f);
        enter.StartFigure();
        enter.AddLine(-2.15f, -2f, -6f, 1.85f);
        enter.AddLine(-6f, 1.85f, -2.15f, 5.7f);
        for (int i = 0; i < 2; i++)
        {
            float v = i == 0 ? 11 : 10;
            outer[i] = Rect(-v - .42f, -8.42f, 2 * v + .84f, 18.84f, 5.62f);
            face[i] = Rect(-v, -9, 2 * v, 18, 5.2f);
            var a = shine[i] = new GraphicsPath();
            Quad(a, -v + 2.4f, -6.6f, -v + 3.5f, -8, -v + 5.3f, -8);
            a.AddLine(-v + 5.3f, -8, v - 5.3f, -8);
            Quad(a, v - 5.3f, -8, v - 3.5f, -8, v - 2.4f, -6.6f);
        }
    }
    void Resize(int w, int h)
    {
        if (layers[0] != null && layers[0].Width == w && layers[0].Height == h)
            return;
        ReleaseSurfaces();
        for (int i = 0; i < 3; i++)
        {
            layers[i] = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            var g = ports[i] = Graphics.FromImage(layers[i]);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
        }
    }
    void Place(double x, double y, double scale)
    {
        var g = Port;
        g.ResetTransform();
        g.TranslateTransform((float)(layers[0].Width * .5 + density * (centerX + x)),
                             (float)(layers[0].Height * .5 + density * (centerY + y)));
        g.ScaleTransform((float)(density * scale), (float)(density * scale));
    }
    // SVG opacity applies to a composited group, not independently to its
    // overlapping strokes. Two reusable scratch layers cover all nesting.
    void Begin(double a)
    {
        if (a < 1)
        {
            ++depth;
            Port.ResetTransform();
            Port.Clear(Color.Transparent);
        }
    }
    void End(double a)
    {
        if (a >= 1)
            return;
        var b = layers[depth--];
        Port.ResetTransform();
        alpha.Matrix33 = (float)a;
        opacity.SetColorMatrix(alpha);
        Port.DrawImage(b, new Rectangle(0, 0, b.Width, b.Height), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel,
                       opacity);
    }
    void Line(int rgb, double w, double a)
    {
        pen.Width = (float)w;
        pen.Color = RGBA(rgb, a);
    }
    void Fill(GraphicsPath p, int rgb, double a)
    {
        brush.Color = RGBA(rgb, a);
        Port.FillPath(brush, p);
    }
    void Dot(double x, double y, double r, int rgb, double a)
    {
        brush.Color = RGBA(rgb, F(a));
        Port.FillEllipse(brush, (float)(x - r), (float)(y - r), (float)(2 * r), (float)(2 * r));
    }
    void StrokeArc(float r, float start, float sweep)
    {
        if (sweep >= 359.98f)
            Port.DrawEllipse(pen, -r, -r, 2 * r, 2 * r);
        else
            Port.DrawArc(pen, -r, -r, 2 * r, 2 * r, start, sweep);
    }
    void Arc(double r, double start, double end, double width, double a, bool soft = false, double x = 0,
             double y = 0, double scale = 1)
    {
        a = F(Clamp(a));
        if (a <= 0 || end - start < .01)
            return;
        Begin(a);
        Place(x, y, scale);
        Line(back, width + (soft ? .70 : 1.05), light ? .56 : .43);
        StrokeArc((float)r, (float)start, (float)(end - start));
        Line(soft ? (light ? 0x314760 : 0xE5F1FF) : ink, width, soft ? (light ? .2 : .23) : .96);
        StrokeArc((float)r, (float)start, (float)(end - start));
        End(a);
    }
    void Progress(int style, double elapsed, double cancel, double radius)
    {
        double p = Math.Min(.956, Clamp(elapsed / 500)),
               vis = Smooth((elapsed - 86) / 54) * (cancel >= 0 ? 1 - Smooth(cancel / 78) : 1);
        if (vis <= .001)
            return;
        Arc(radius, 0, 360, 1.28, vis, true);
        if (style != 2)
        {
            Arc(radius, -90, -90 + 360 * p, style == 0 ? 1.72 : 1.48, style == 0 ? vis : .86 * vis);
            return;
        }
        double angle = p * 180;
        Arc(radius, 135 - angle, 135 + angle, 2.02, vis);
        Place(0, 0, 1);
        for (int i = -1; i < 2; i += 2)
        {
            double a = (135 + i * angle) * Math.PI / 180;
            double x = F(radius * Math.Cos(a)), y = F(radius * Math.Sin(a));
            Dot(x, y, 1.46, ink, vis);
            Dot(x, y, .72, 0xFFFFFF, .94 * vis);
        }
    }
    void Ring(bool text, bool early, double k, int fx, int fy, double radius, double age)
    {
        double cut = Math.Atan2(-.73 * fy, fx) * 180 / Math.PI;
        double open = Out(age / 52), amp = 1 - .53 * Smooth(age / 88), a0 = early ? 1 : Out((age + 7) / 57);
        double r = radius - k * Out(age / 144), gap = 35 * open;
        Arc(r, cut + gap, cut + 360 - gap, 1.72 - .32 * open, Tail(age, 122, 158) * amp * a0);
        double a = F(Smooth((age - 10) / 49) * Tail(age, 174, 166));
        if (a <= 0)
            return;
        double pop = Out((age - 12) / 73);
        Begin(a);
        Place((text ? 15.35 : 16.15) * fx, F(-11.75 * fy + (1 - pop) * k), F(1.02 - .09 * (1 - pop) * k));
        Line(back, 3.2, light ? .54 : .28);
        Port.DrawPath(pen, enter);
        Line(ink, 2.05, 1);
        Port.DrawPath(pen, enter);
        End(a);
    }
    void Keycap(bool text, bool early, double k, int fx, int fy, double radius, double age)
    {
        if (early)
            Arc(radius, 0, 360, 1.48, 1 - Smooth(age / 91));
        double pop = Out((age + 10) / 70), press = Smooth(age / 52) - Smooth((age - 52) / 86);
        double a = F(Tail(age, 196, 158) * pop);
        if (a <= 0)
            return;
        double x = F((text ? 15.8 : 13) * fx - centerX);
        double y = F((text ? -3 * fy : fy < 0 ? 31 : -13) - centerY + (press * .9 - (1 - pop) * 1.05) * k);
        double s = F(1 - k * ((1 - pop) * .085 + press * .048));
        int i = text ? 1 : 0;
        Begin(a);
        Place(x, y, s);
        Fill(outer[i], 0x061124, light ? .085 : .21);
        Fill(face[i], light ? 0xFBFDFF : 0x203852, light ? .91 : .82);
        Line(light ? 0x6D91B6 : 0xC6E4FF, .94, light ? .79 : .86);
        Port.DrawPath(pen, face[i]);
        Line(0xFFFFFF, .86, light ? .91 : .37);
        Port.DrawPath(pen, shine[i]);
        Place(x, y - .27 * s, .94 * s);
        Line(light ? 0x235EA6 : 0xE2F3FF, 2.25, 1);
        Port.DrawPath(pen, enter);
        End(a);
    }
    void Arcs(bool text, bool early, double k, int fx, int fy, double radius, double age)
    {
        double a = Out((age + 7) / 56), j = Out((age + 2) / 104);
        double gate = (early ? 1 : Out((age + 5) / 39)) * Tail(age, 38, 119);
        double angle = (early ? 180 : 100 + 80 * a) - 32 * Smooth((age - (early ? 0 : 12)) / 50);
        Arc(radius + k * 1.7 * Smooth(age / 156), 135 - angle, 135 + angle, 2.02, gate);
        double bal = early ? Smooth(age / 64) : Smooth((age - 21) / 56);
        double opacity = F(bal * Tail(age, 201, 165));
        if (opacity <= 0)
            return;
        double reach = (text ? 20.8 : 21.9) - (1 - j) * 3.6 * k;
        double x = F(reach * .7071 * fx), y = F(-reach * .7071 * fy), s = F(1 - .31 * (1 - j) * k);
        Begin(opacity);
        Place(x, y, s);
        Dot(0, 0, 10.32, light ? 0xF2FFFB : 0x153F3E, light ? .93 : .83);
        Arc(10.1, 0, 360, 1.04, .93, false, x, y, s);
        Place(x, y - .2 * s, .82 * s);
        Line(light ? 0x006959 : 0xD7FFF0, 2.34, 1);
        Port.DrawPath(pen, enter);
        End(opacity);
    }
    public void Render(Bitmap canvas, int style, bool light, bool text, bool early, bool motion, int flipX,
                       int flipY, double dpiScale, double elapsed, double age, double cancel)
    {
        Resize(canvas.Width * Sample, canvas.Height * Sample);
        depth = 0;
        density = dpiScale * Sample;
        centerX = text ? 0 : 5.9;
        centerY = text ? 0 : 9.15;
        this.light = light;
        ink = Palette[style, light ? 1 : 0];
        back = light ? 0xFFFFFF : 0x0C1829;
        double radius = (style == 0 ? 17.5 : style == 1 ? 17 : 18) - (text ? 1 : 0), k = motion ? 1 : 0;
        Port.ResetTransform();
        Port.Clear(Color.Transparent);
        if (age < 0)
        {
            if (early)
                Progress(style, elapsed, cancel, radius);
        }
        else if (cancel < 0)
        {
            if (style == 0)
                Ring(text, early, k, flipX, flipY, radius, age);
            else if (style == 1)
                Keycap(text, early, k, flipX, flipY, radius, age);
            else
                Arcs(text, early, k, flipX, flipY, radius, age);
        }
        using (var output = Graphics.FromImage(canvas))
        {
            output.CompositingMode = CompositingMode.SourceCopy;
            output.PixelOffsetMode = PixelOffsetMode.Half;
            output.InterpolationMode = InterpolationMode.Bilinear;
            output.DrawImage(layers[0], new Rectangle(0, 0, canvas.Width, canvas.Height), 0, 0,
                             layers[0].Width, layers[0].Height, GraphicsUnit.Pixel);
        }
    }
    void ReleaseSurfaces()
    {
        for (int i = 0; i < 3; i++)
        {
            if (ports[i] != null)
                ports[i].Dispose();
            if (layers[i] != null)
                layers[i].Dispose();
            ports[i] = null;
            layers[i] = null;
        }
    }
    public void Dispose()
    {
        ReleaseSurfaces();
        opacity.Dispose();
        pen.Dispose();
        brush.Dispose();
        enter.Dispose();
        for (int i = 0; i < 2; i++)
        {
            outer[i].Dispose();
            face[i].Dispose();
            shine[i].Dispose();
        }
    }
}
}
