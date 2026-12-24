using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace RightEnter
{
// The default suite links the renderer only. It needs no active desktop.
static class Integrity
{
    static int checks;

    static void Check(Bitmap image, int[] pixels, bool expectEmpty, string phase)
    {
        int size = image.Width;
        var bounds = new Rectangle(0, 0, size, size);
        var data = image.LockBits(bounds, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        try
        {
            Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
        }
        finally
        {
            image.UnlockBits(data);
        }
        bool empty = true;
        for (int i = 0; i < pixels.Length; i++)
        {
            int value = pixels[i];
            if (value == 0)
                continue;
            empty = false;
            int alpha = (value >> 24) & 255;
            if (((value >> 16) & 255) > alpha || ((value >> 8) & 255) > alpha || (value & 255) > alpha)
                throw new InvalidOperationException(phase + ": non-premultiplied color at pixel " + i);
            if (i < size || i >= pixels.Length - size || i % size == 0 || i % size == size - 1)
                throw new InvalidOperationException(phase + ": drawing reaches the canvas edge");
        }
        if (empty != expectEmpty)
            throw new InvalidOperationException(phase +
                                                (empty ? ": missing artwork" : ": expected a clear surface"));
        checks++;
    }

    static void Exercise(Art art, Bitmap image, int[] pixels, int style, int flags)
    {
        bool light = (flags & 1) != 0;
        bool text = (flags & 2) != 0;
        bool motion = (flags & 4) != 0;
        int flipX = (flags & 8) == 0 ? 1 : -1;
        int flipY = (flags & 16) == 0 ? 1 : -1;
        double scale = image.Width / 96.0;
        int end = style == 0 ? 340 : style == 1 ? 354 : 366;
        string id = String.Format("{0} dpi, {1}, flags={2}, ", image.Width, "ABC"[style], flags);
        art.Render(image, style, light, text, true, motion, flipX, flipY, scale, 335, -1, -1);
        Check(image, pixels, false, id + "progress");
        art.Render(image, style, light, text, true, motion, flipX, flipY, scale, 515, 98, -1);
        Check(image, pixels, false, id + "confirmation with progress");
        art.Render(image, style, light, text, false, motion, flipX, flipY, scale, 515, 98, -1);
        Check(image, pixels, false, id + "confirmation without progress");
        art.Render(image, style, light, text, true, motion, flipX, flipY, scale, 335, -1, 78);
        Check(image, pixels, true, id + "cancellation complete");
        art.Render(image, style, light, text, true, motion, flipX, flipY, scale, 515, end, -1);
        Check(image, pixels, true, id + "confirmation complete");
        art.Render(image, style, light, text, true, motion, flipX, flipY, scale, 86, -1, -1);
        Check(image, pixels, true, id + "fade-in boundary");
    }

    static int Main()
    {
        try
        {
            using (var art = new Art())
            {
                foreach (int size in new[] { 96, 120, 384 })
                {
                    var pixels = new int[size * size];
                    using (var image = new Bitmap(size, size, PixelFormat.Format32bppPArgb))
                    {
                        for (int style = 0; style < 3; style++)
                            for (int flags = 0; flags < 32; flags++)
                                Exercise(art, image, pixels, style, flags);
                    }
                }
            }
            if (checks != 1728)
                throw new InvalidOperationException("Incomplete frame matrix");
            Console.WriteLine("PASS: {0} offscreen frame checks", checks);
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
