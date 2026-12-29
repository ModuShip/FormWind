using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace FormWind;

/// <summary>
/// Blends a picture onto a window with GDI's <c>AlphaBlend</c>. GDI+ (<see cref="Graphics.DrawImage(Image, Point)"/>) copies
/// the window's pixels back for every semi-transparent picture drawn on its device context, which cost about 2 ms per card
/// shadow; GDI blends in the window's own surface.
/// </summary>
internal static class TwAlphaBlend
{
    private const byte AcSrcOver = 0, AcSrcAlpha = 1, Opaque = 255;

    /// <summary>
    /// Draws into a transparent picture of <paramref name="area"/> and blends it onto <paramref name="target"/>;
    /// <c>false</c> (nothing drawn) when the target has a transform or clip GDI would not follow, or GDI fails.
    /// </summary>
    /// <param name="target">A graphics on a window's device context.</param>
    /// <param name="area">The part to draw, in the target's coordinates.</param>
    /// <param name="paint">Draws on a transparent graphics that has the target's coordinates.</param>
    public static bool TryDraw(Graphics target, Rectangle area, Action<Graphics> paint)
    {
        if (!FollowsDeviceCoordinates(target)) return false;
        var screen = CreateCompatibleDC(IntPtr.Zero);
        if (screen == IntPtr.Zero) return false;
        IntPtr section = IntPtr.Zero, previous = IntPtr.Zero;
        try
        {
            var header = new BitmapInfoHeader
            {
                Size = Marshal.SizeOf(typeof(BitmapInfoHeader)), Width = area.Width, Height = -area.Height, Planes = 1, BitCount = 32,
            };
            section = CreateDIBSection(screen, ref header, 0, out var bits, IntPtr.Zero, 0);
            if (section == IntPtr.Zero) return false;
            // CreateDIBSection belleği sıfırlar: resim saydam başlar.
            using (var picture = new Bitmap(area.Width, area.Height, area.Width * 4, PixelFormat.Format32bppPArgb, bits))
            using (var g = Graphics.FromImage(picture))
            {
                g.TranslateTransform(-area.X, -area.Y);
                g.SetClip(area);
                paint(g);
                g.Flush(System.Drawing.Drawing2D.FlushIntention.Sync);
            }
            previous = SelectObject(screen, section);
            var blend = new BlendFunction { Operation = AcSrcOver, SourceAlpha = Opaque, AlphaFormat = AcSrcAlpha };
            var hdc = target.GetHdc();
            try
            {
                return AlphaBlend(hdc, area.X, area.Y, area.Width, area.Height, screen, 0, 0, area.Width, area.Height, blend);
            }
            finally
            {
                target.ReleaseHdc(hdc);
            }
        }
        finally
        {
            if (previous != IntPtr.Zero) SelectObject(screen, previous);
            if (section != IntPtr.Zero) DeleteObject(section);
            DeleteDC(screen);
        }
    }

    // GetHdc, Graphics'in dönüşümünü ve kırpmasını taşımaz; aygıtın kendi kırpması (geçersiz bölge) ise geçerli kalır.
    private static bool FollowsDeviceCoordinates(Graphics graphics)
    {
        using var transform = graphics.Transform;
        if (!transform.IsIdentity) return false;
        using var clip = graphics.Clip;
        return clip.IsInfinite(graphics);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public int Size, Width, Height;
        public short Planes, BitCount;
        public int Compression, SizeImage, XPelsPerMeter, YPelsPerMeter, ColorsUsed, ColorsImportant;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct BlendFunction
    {
        public byte Operation, Flags, SourceAlpha, AlphaFormat;
    }

    [DllImport("msimg32.dll")]
    private static extern bool AlphaBlend(IntPtr target, int x, int y, int width, int height, IntPtr source, int sourceX, int sourceY,
        int sourceWidth, int sourceHeight, BlendFunction blend);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BitmapInfoHeader info, uint usage, out IntPtr bits, IntPtr section, uint offset);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr hdc, IntPtr handle);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr handle);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(IntPtr hdc);
}
