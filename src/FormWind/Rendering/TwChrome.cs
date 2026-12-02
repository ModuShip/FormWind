using System.Diagnostics.CodeAnalysis;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace FormWind;

public enum TwShadowSize
{
    None,
    Sm,
    Base,
    Md,
    Lg,
    Xl,
    Xl2,

    /// <summary>Layers given as a CSS <c>box-shadow</c>: a theme shadow (<c>shadow-card</c>) or an arbitrary one (<c>shadow-[…]</c>).</summary>
    Custom,
}

public enum TwGradientDirection
{
    ToRight,
    ToLeft,
    ToTop,
    ToBottom,
    ToTopRight,
    ToTopLeft,
    ToBottomRight,
    ToBottomLeft,
}

/// <summary>A Tailwind gradient: <c>from</c>, an optional <c>via</c> and <c>to</c>. A missing end is the transparent version of the other end.</summary>
public readonly struct TwGradient : IEquatable<TwGradient>
{
    public TwGradient(TwGradientDirection direction, Color? from, Color? via, Color? to)
    {
        Direction = direction;
        var start = from ?? Color.FromArgb(0, to ?? Color.Black);
        From = start;
        Via = via;
        To = to ?? Color.FromArgb(0, via ?? start);
    }

    public TwGradientDirection Direction { get; }
    public Color From { get; }
    public Color? Via { get; }
    public Color To { get; }

    [Experimental(TwExperimental.DiagnosticId, UrlFormat = TwExperimental.UrlFormat)]
    public static TwGradient? FromStyle(TwStyle style) =>
        style.HasGradient
            ? new TwGradient(style.GradientDirection!.Value, style.GradientFrom, style.GradientVia, style.GradientTo)
            : null;

    public Brush CreateBrush(Rectangle bounds)
    {
        var (start, end) = Direction switch
        {
            TwGradientDirection.ToRight => (new PointF(bounds.Left, 0), new PointF(bounds.Right, 0)),
            TwGradientDirection.ToLeft => (new PointF(bounds.Right, 0), new PointF(bounds.Left, 0)),
            TwGradientDirection.ToTop => (new PointF(0, bounds.Bottom), new PointF(0, bounds.Top)),
            TwGradientDirection.ToBottom => (new PointF(0, bounds.Top), new PointF(0, bounds.Bottom)),
            TwGradientDirection.ToTopRight => (new PointF(bounds.Left, bounds.Bottom), new PointF(bounds.Right, bounds.Top)),
            TwGradientDirection.ToTopLeft => (new PointF(bounds.Right, bounds.Bottom), new PointF(bounds.Left, bounds.Top)),
            TwGradientDirection.ToBottomRight => (new PointF(bounds.Left, bounds.Top), new PointF(bounds.Right, bounds.Bottom)),
            _ => (new PointF(bounds.Right, bounds.Top), new PointF(bounds.Left, bounds.Bottom)),
        };
        if (start == end) end = new PointF(end.X + 1, end.Y + 1);

        var brush = new LinearGradientBrush(start, end, From, To);
        if (Via is Color via)
        {
            brush.InterpolationColors = new ColorBlend(3)
            {
                Colors = new[] { From, via, To },
                Positions = new[] { 0f, 0.5f, 1f },
            };
        }
        return brush;
    }

    public bool Equals(TwGradient other) =>
        Direction == other.Direction && From.ToArgb() == other.From.ToArgb()
        && Via?.ToArgb() == other.Via?.ToArgb() && To.ToArgb() == other.To.ToArgb();

    public override bool Equals(object? obj) => obj is TwGradient other && Equals(other);

    public override int GetHashCode() => ((int)Direction * 397) ^ From.ToArgb() ^ (To.ToArgb() * 31);
}

/// <summary>Surface information passed to owner-drawn controls: corners, per-side borders and an optional gradient. Values are DPI-scaled.</summary>
public readonly struct TwChrome : IEquatable<TwChrome>
{
    public TwChrome(float radius, float left, float top, float right, float bottom, Color borderColor, TwGradient? gradient = null)
        : this(radius, left, top, right, bottom, borderColor, gradient, corners: null, TwBorderStyle.Solid)
    {
    }

    private TwChrome(float radius, float left, float top, float right, float bottom, Color borderColor, TwGradient? gradient,
        TwCorners? corners, TwBorderStyle borderStyle)
    {
        // With per-corner radii Radius is the largest one, so "is it rounded" checks keep working.
        Radius = corners is TwCorners c && !c.IsUniform ? c.Max : radius;
        BorderLeft = left;
        BorderTop = top;
        BorderRight = right;
        BorderBottom = bottom;
        BorderColor = borderColor;
        Gradient = gradient;
        _corners = corners is TwCorners own && !own.IsUniform ? own : null;
        BorderStyle = borderStyle;
    }

    // Null when every corner has Radius.
    private readonly TwCorners? _corners;

    public static TwChrome None => new TwChrome(0, 0, 0, 0, 0, Color.Empty);

    /// <summary>The corner radius; with per-corner radii (<c>rounded-t-lg</c>) the largest one.</summary>
    public float Radius { get; }

    /// <summary>The radius of each corner (<c>rounded-t-lg</c>, <c>rounded-bl-none</c>); every corner is <see cref="Radius"/> without them.</summary>
    internal TwCorners Corners => _corners ?? TwCorners.Uniform(Radius);

    /// <summary><c>border-dashed</c>, <c>border-dotted</c>; <see cref="TwBorderStyle.Solid"/> by default.</summary>
    internal TwBorderStyle BorderStyle { get; }
    public float BorderLeft { get; }
    public float BorderTop { get; }
    public float BorderRight { get; }
    public float BorderBottom { get; }
    public Color BorderColor { get; }
    public TwGradient? Gradient { get; }

    public bool HasBorder => BorderLeft > 0 || BorderTop > 0 || BorderRight > 0 || BorderBottom > 0;

    public bool IsUniformBorder => BorderLeft == BorderTop && BorderTop == BorderRight && BorderRight == BorderBottom;

    [Experimental(TwExperimental.DiagnosticId, UrlFormat = TwExperimental.UrlFormat)]
    public static TwChrome FromStyle(TwStyle style, float scale, Color defaultBorderColor)
    {
        float all = style.BorderWidth ?? 0;
        float Side(int? side) => (side ?? all) * scale;
        float radius = (style.Radius ?? 0) * scale;
        float Corner(int? corner) => corner.HasValue ? corner.Value * scale : radius;
        var corners = new TwCorners(
            Corner(style.RadiusTopLeft), Corner(style.RadiusTopRight), Corner(style.RadiusBottomRight), Corner(style.RadiusBottomLeft));
        return new TwChrome(
            radius,
            Side(style.BorderSides.Left),
            Side(style.BorderSides.Top),
            Side(style.BorderSides.Right),
            Side(style.BorderSides.Bottom),
            style.BorderColor ?? defaultBorderColor,
            TwGradient.FromStyle(style),
            corners,
            style.BorderStyle ?? TwBorderStyle.Solid);
    }

    /// <summary>The same chrome with another border color (a frame of a border color transition).</summary>
    internal TwChrome WithBorderColor(Color color) =>
        new TwChrome(Radius, BorderLeft, BorderTop, BorderRight, BorderBottom, color, Gradient, _corners, BorderStyle);

    public bool Equals(TwChrome other) =>
        Radius == other.Radius && BorderLeft == other.BorderLeft && BorderTop == other.BorderTop
        && BorderRight == other.BorderRight && BorderBottom == other.BorderBottom
        && BorderColor.ToArgb() == other.BorderColor.ToArgb() && Nullable.Equals(Gradient, other.Gradient)
        && Corners.Equals(other.Corners) && BorderStyle == other.BorderStyle;

    public override bool Equals(object? obj) => obj is TwChrome other && Equals(other);

    public override int GetHashCode() => Radius.GetHashCode() ^ BorderColor.ToArgb() ^ BorderTop.GetHashCode();
}

/// <summary>The radius of each corner, clockwise from the top left. Values are DPI-scaled pixels.</summary>
internal readonly struct TwCorners : IEquatable<TwCorners>
{
    public TwCorners(float topLeft, float topRight, float bottomRight, float bottomLeft)
    {
        TopLeft = Math.Max(0f, topLeft);
        TopRight = Math.Max(0f, topRight);
        BottomRight = Math.Max(0f, bottomRight);
        BottomLeft = Math.Max(0f, bottomLeft);
    }

    public static TwCorners Uniform(float radius) => new TwCorners(radius, radius, radius, radius);

    public float TopLeft { get; }
    public float TopRight { get; }
    public float BottomRight { get; }
    public float BottomLeft { get; }

    public float Max => Math.Max(Math.Max(TopLeft, TopRight), Math.Max(BottomRight, BottomLeft));

    public bool IsUniform => TopLeft == TopRight && TopRight == BottomRight && BottomRight == BottomLeft;

    /// <summary>Each corner limited like <see cref="TwPainter.EffectiveRadius"/> (half of the shorter side), then shrunk by <paramref name="inset"/>.</summary>
    public TwCorners Effective(Size size, float inset = 0)
    {
        float Fit(float radius) => Math.Max(0f, TwPainter.EffectiveRadius(radius, size) - inset);
        return new TwCorners(Fit(TopLeft), Fit(TopRight), Fit(BottomRight), Fit(BottomLeft));
    }

    public bool Equals(TwCorners other) =>
        TopLeft == other.TopLeft && TopRight == other.TopRight && BottomRight == other.BottomRight && BottomLeft == other.BottomLeft;

    public override bool Equals(object? obj) => obj is TwCorners other && Equals(other);

    public override int GetHashCode() => TopLeft.GetHashCode() ^ (TopRight.GetHashCode() * 3) ^ (BottomRight.GetHashCode() * 7) ^ (BottomLeft.GetHashCode() * 11);
}
