using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FormWind;

/// <summary>Rounded rectangle drawing helpers. All drawing is anti-aliased with a half-pixel offset.</summary>
internal static class TwPainter
{
    /// <summary>Limits the radius to half of the control's shorter side (<c>rounded-full</c> = pill shape).</summary>
    public static float EffectiveRadius(float radius, Size size) =>
        Math.Max(0f, Math.Min(radius, Math.Min(size.Width, size.Height) / 2f));

    public static GraphicsPath CreateRoundedRect(RectangleF bounds, float radius)
    {
        var path = new GraphicsPath();
        if (radius <= 0.5f)
        {
            path.AddRectangle(bounds);
            return path;
        }

        float diameter = radius * 2;
        path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    /// <summary>A rectangle with its own radius at each corner (<c>rounded-t-lg</c>); the radii are used as given.</summary>
    public static GraphicsPath CreateRoundedRect(RectangleF bounds, TwCorners corners)
    {
        if (corners.IsUniform) return CreateRoundedRect(bounds, corners.TopLeft);

        var path = new GraphicsPath();
        void Corner(float radius, float x, float y, float startAngle, PointF square)
        {
            if (radius <= 0.5f) path.AddLine(square, square);
            else path.AddArc(x, y, radius * 2, radius * 2, startAngle, 90);
        }

        Corner(corners.TopLeft, bounds.X, bounds.Y, 180, new PointF(bounds.X, bounds.Y));
        Corner(corners.TopRight, bounds.Right - corners.TopRight * 2, bounds.Y, 270, new PointF(bounds.Right, bounds.Y));
        Corner(corners.BottomRight, bounds.Right - corners.BottomRight * 2, bounds.Bottom - corners.BottomRight * 2, 0, new PointF(bounds.Right, bounds.Bottom));
        Corner(corners.BottomLeft, bounds.X, bounds.Bottom - corners.BottomLeft * 2, 90, new PointF(bounds.X, bounds.Bottom));
        path.CloseFigure();
        return path;
    }

    /// <summary>The control's rounded shape from its chrome: per-corner radii, each limited to half of the shorter side.</summary>
    public static GraphicsPath CreateRoundedRect(RectangleF bounds, TwChrome chrome, Size size) =>
        CreateRoundedRect(bounds, chrome.Corners.Effective(size));

    /// <summary>Fills the background (solid or gradient) in the chrome's shape, per-corner radii included.</summary>
    public static void FillSurface(Graphics graphics, Rectangle bounds, TwChrome chrome, Color color,
        PixelOffsetMode offset = PixelOffsetMode.Half)
    {
        if (chrome.Corners.IsUniform)
        {
            FillSurface(graphics, bounds, chrome.Radius, color, chrome.Gradient, offset);
            return;
        }
        if (bounds.Width <= 0 || bounds.Height <= 0) return;
        if (chrome.Gradient is null && color.A == 0) return;

        using Brush brush = chrome.Gradient is TwGradient gradient ? gradient.CreateBrush(bounds) : new SolidBrush(color);
        var state = graphics.Save();
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = offset;
        using (var path = CreateRoundedRect(bounds, chrome, bounds.Size))
            graphics.FillPath(brush, path);
        graphics.Restore(state);
    }

    /// <summary>
    /// Paints what the parent draws behind <paramref name="control"/> (its background, gradient or image and its own painting),
    /// so a transparent control shows the parent's surface instead of a box of its color. Falls back to
    /// <see cref="PaintParentBackground"/> without visual styles.
    /// </summary>
    public static void PaintParentSurface(Control control, Graphics graphics)
    {
        if (control.Parent is null || !Application.RenderWithVisualStyles)
        {
            PaintParentBackground(control, graphics);
            return;
        }
        // Üst denetim WM_PRINTCLIENT ile bu dikdörtgene çizer (zemin + OnPaint); boyamasının yarı saydam kalan yerleri için
        // önce düz renk.
        PaintParentBackground(control, graphics);
        ButtonRenderer.DrawParentBackground(graphics, control.ClientRectangle, control);
    }

    /// <summary>Fills the area outside the corners with the parent's background color.</summary>
    public static void PaintParentBackground(Control control, Graphics graphics)
    {
        var color = control.Parent?.BackColor ?? SystemColors.Control;
        if (color.A < 255) color = SystemColors.Control;
        using var brush = new SolidBrush(color);
        graphics.FillRectangle(brush, control.ClientRectangle);
    }

    public static void FillRounded(Graphics graphics, Rectangle bounds, float radius, Color color)
    {
        if (color.A == 0 || bounds.Width <= 0 || bounds.Height <= 0) return;
        using var brush = new SolidBrush(color);
        FillRounded(graphics, bounds, radius, brush);
    }

    /// <summary>Fills the background with a solid color or (if any) a gradient.</summary>
    public static void FillSurface(Graphics graphics, Rectangle bounds, float radius, Color color, TwGradient? gradient,
        PixelOffsetMode offset = PixelOffsetMode.Half)
    {
        if (gradient is TwGradient g && bounds.Width > 0 && bounds.Height > 0)
        {
            using var brush = g.CreateBrush(bounds);
            FillRounded(graphics, bounds, radius, brush, offset);
            return;
        }
        if (color.A == 0 || bounds.Width <= 0 || bounds.Height <= 0) return;
        using var solid = new SolidBrush(color);
        FillRounded(graphics, bounds, radius, solid, offset);
    }

    /// <summary>Draws the border: a rounded frame when all sides are equal, otherwise only the defined sides (without corners).</summary>
    public static void StrokeChrome(Graphics graphics, Rectangle bounds, TwChrome chrome, PixelOffsetMode offset = PixelOffsetMode.Half)
    {
        if (!chrome.HasBorder || chrome.BorderColor.A == 0) return;
        if (chrome.IsUniformBorder && chrome.Corners.IsUniform && chrome.BorderStyle == TwBorderStyle.Solid)
        {
            StrokeRounded(graphics, bounds, chrome.Radius, chrome.BorderTop, chrome.BorderColor, offset);
            return;
        }
        if (chrome.IsUniformBorder)
        {
            StrokeShape(graphics, bounds, chrome, offset);
            return;
        }
        if (chrome.BorderStyle != TwBorderStyle.Solid)
        {
            StrokeSides(graphics, bounds, chrome);
            return;
        }

        using var brush = new SolidBrush(chrome.BorderColor);
        if (chrome.BorderTop > 0) graphics.FillRectangle(brush, new RectangleF(bounds.X, bounds.Y, bounds.Width, chrome.BorderTop));
        if (chrome.BorderBottom > 0) graphics.FillRectangle(brush, new RectangleF(bounds.X, bounds.Bottom - chrome.BorderBottom, bounds.Width, chrome.BorderBottom));
        if (chrome.BorderLeft > 0) graphics.FillRectangle(brush, new RectangleF(bounds.X, bounds.Y, chrome.BorderLeft, bounds.Height));
        if (chrome.BorderRight > 0) graphics.FillRectangle(brush, new RectangleF(bounds.Right - chrome.BorderRight, bounds.Y, chrome.BorderRight, bounds.Height));
    }

    // A uniform border around per-corner radii or with a dash pattern: the path inset by half the width, like StrokeRounded.
    private static void StrokeShape(Graphics graphics, Rectangle bounds, TwChrome chrome, PixelOffsetMode offset)
    {
        float width = chrome.BorderTop;
        if (bounds.Width <= width || bounds.Height <= width) return;
        float inset = width / 2f;
        var rect = new RectangleF(bounds.X + inset, bounds.Y + inset, bounds.Width - width, bounds.Height - width);

        var state = graphics.Save();
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = offset;
        using (var pen = BorderPen(chrome.BorderColor, width, chrome.BorderStyle))
        using (var path = CreateRoundedRect(rect, chrome.Corners.Effective(bounds.Size, inset)))
            graphics.DrawPath(pen, path);
        graphics.Restore(state);
    }

    // Dashed or dotted sides of different widths: a line along each side, without corners.
    private static void StrokeSides(Graphics graphics, Rectangle bounds, TwChrome chrome)
    {
        void Side(float width, float x1, float y1, float x2, float y2)
        {
            if (width <= 0) return;
            using var pen = BorderPen(chrome.BorderColor, width, chrome.BorderStyle);
            graphics.DrawLine(pen, x1, y1, x2, y2);
        }

        Side(chrome.BorderTop, bounds.Left, bounds.Top + chrome.BorderTop / 2f, bounds.Right, bounds.Top + chrome.BorderTop / 2f);
        Side(chrome.BorderBottom, bounds.Left, bounds.Bottom - chrome.BorderBottom / 2f, bounds.Right, bounds.Bottom - chrome.BorderBottom / 2f);
        Side(chrome.BorderLeft, bounds.Left + chrome.BorderLeft / 2f, bounds.Top, bounds.Left + chrome.BorderLeft / 2f, bounds.Bottom);
        Side(chrome.BorderRight, bounds.Right - chrome.BorderRight / 2f, bounds.Top, bounds.Right - chrome.BorderRight / 2f, bounds.Bottom);
    }

    // CSS draws dashes about three widths long with equal gaps and round dots one width apart; GDI+ dash lengths are in
    // multiples of the pen width.
    private static Pen BorderPen(Color color, float width, TwBorderStyle style)
    {
        var pen = new Pen(color, width);
        switch (style)
        {
            case TwBorderStyle.Dashed:
                pen.DashPattern = new[] { 3f, 2f };
                break;
            case TwBorderStyle.Dotted:
                pen.DashPattern = new[] { 1f, 1f };
                break;
        }
        return pen;
    }

    private static void FillRounded(Graphics graphics, Rectangle bounds, float radius, Brush brush, PixelOffsetMode offset = PixelOffsetMode.Half)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0) return;
        var r = EffectiveRadius(radius, bounds.Size);
        if (r <= 0.5f)
        {
            graphics.FillRectangle(brush, bounds);
            return;
        }

        var state = graphics.Save();
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = offset;
        using (var path = CreateRoundedRect(bounds, r))
            graphics.FillPath(brush, path);
        graphics.Restore(state);
    }

    public static void StrokeRounded(Graphics graphics, Rectangle bounds, float radius, float width, Color color,
        PixelOffsetMode offset = PixelOffsetMode.Half)
    {
        if (width <= 0 || color.A == 0 || bounds.Width <= width || bounds.Height <= width) return;

        float inset = width / 2f;
        var rect = new RectangleF(bounds.X + inset, bounds.Y + inset, bounds.Width - width, bounds.Height - width);
        var r = Math.Max(0f, EffectiveRadius(radius, bounds.Size) - inset);

        var state = graphics.Save();
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = offset;
        using (var pen = new Pen(color, width))
        using (var path = CreateRoundedRect(rect, r))
            graphics.DrawPath(pen, path);
        graphics.Restore(state);
    }

    public static TextFormatFlags ToTextFormatFlags(ContentAlignment alignment)
    {
        var flags = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
        int value = (int)alignment;

        if ((value & 0x111) != 0) flags |= TextFormatFlags.Left;
        else if ((value & 0x222) != 0) flags |= TextFormatFlags.HorizontalCenter;
        else flags |= TextFormatFlags.Right;

        if ((value & 0x7) != 0) flags |= TextFormatFlags.Top;
        else if ((value & 0x70) != 0) flags |= TextFormatFlags.VerticalCenter;
        else flags |= TextFormatFlags.Bottom;

        return flags;
    }
}
