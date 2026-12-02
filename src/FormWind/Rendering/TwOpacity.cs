using System.Drawing;
using System.Windows.Forms;

namespace FormWind;

/// <summary>
/// <c>opacity-*</c> for controls that cannot be translucent: a WinForms child window has no alpha of its own and most native
/// controls reject a transparent BackColor. The colors the classes give are mixed toward what is under the control instead,
/// which is what a translucent flat surface looks like. Images and the parts Windows draws (scrollbars) do not fade.
/// </summary>
internal static class TwOpacity
{
    /// <summary>The style with its colors faded; the same instance when it has no opacity below 1.</summary>
    public static TwStyle Flatten(Control control, TwStyle style)
    {
        if (style.Opacity is not float opacity || opacity >= 1f) return style;
        float amount = opacity <= 0f ? 0f : opacity;

        var flattened = new TwStyle();
        flattened.MergeFrom(style);

        var under = Under(control);
        flattened.BackColor = Fade(style.BackColor, under, amount);
        // The text, border and accents sit on the control's own (faded) surface.
        var surface = flattened.BackColor is Color { A: 255 } back ? back : under;
        flattened.ForeColor = Fade(style.ForeColor, surface, amount);
        flattened.BorderColor = Fade(style.BorderColor, surface, amount);
        flattened.DivideColor = Fade(style.DivideColor, surface, amount);
        flattened.AccentColor = Fade(style.AccentColor, surface, amount);
        flattened.FillColor = Fade(style.FillColor, surface, amount);
        flattened.GradientFrom = Fade(style.GradientFrom, under, amount);
        flattened.GradientVia = Fade(style.GradientVia, under, amount);
        flattened.GradientTo = Fade(style.GradientTo, under, amount);
        return flattened;
    }

    // What a translucent control shows through: the parent's background (system control color when that is not opaque
    // either, as TwPainter.PaintParentBackground does).
    private static Color Under(Control control)
    {
        var back = control.Parent?.BackColor ?? SystemColors.Control;
        return back.A == 255 ? back : SystemColors.Control;
    }

    // The color drawn over 'under' with its own alpha times the opacity, as an opaque color. A fully transparent color
    // (bg-transparent) stays transparent.
    private static Color? Fade(Color? color, Color under, float opacity)
    {
        if (color is not Color value) return null;
        if (value.A == 0) return value;
        var coverage = value.A / 255f * opacity;
        var mixed = TwMotion.Blend(under, Color.FromArgb(255, value), coverage);
        return Color.FromArgb(255, mixed);
    }
}
