using System;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Windows.Forms;

namespace FormWind;

/// <summary>Letter spacing (<c>tracking-*</c>) and case (<c>uppercase</c> …) of the text a control draws itself.</summary>
internal readonly struct TwTextStyle : IEquatable<TwTextStyle>
{
    public TwTextStyle(float letterSpacingEm, TwTextTransform transform)
    {
        LetterSpacingEm = letterSpacingEm;
        Transform = transform;
    }

    public static TwTextStyle None => default;

    public float LetterSpacingEm { get; }
    public TwTextTransform Transform { get; }

    public static TwTextStyle FromStyle(TwStyle style) =>
        new TwTextStyle(style.LetterSpacing ?? 0f, style.TextTransform ?? TwTextTransform.None);

    /// <summary>The letter spacing in pixels for a font at the control's DPI (1 em = the font's size).</summary>
    public float SpacingPixels(Font font, int dpi) => LetterSpacingEm * font.SizeInPoints * dpi / 72f;

    /// <summary>The text as it is shown; the current culture decides the case (Turkish i → İ).</summary>
    public string Apply(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        var culture = CultureInfo.CurrentCulture;
        return Transform switch
        {
            TwTextTransform.Uppercase => text.ToUpper(culture),
            TwTextTransform.Lowercase => text.ToLower(culture),
            TwTextTransform.Capitalize => Capitalize(text, culture),
            _ => text,
        };
    }

    // CSS capitalize: the first letter of each word upper case, the rest unchanged.
    private static string Capitalize(string text, CultureInfo culture)
    {
        var result = new StringBuilder(text.Length);
        bool wordStart = true;
        foreach (var c in text)
        {
            result.Append(wordStart && char.IsLetter(c) ? char.ToUpper(c, culture) : c);
            wordStart = char.IsWhiteSpace(c) || c == '-';
        }
        return result.ToString();
    }

    public bool Equals(TwTextStyle other) => LetterSpacingEm == other.LetterSpacingEm && Transform == other.Transform;

    public override bool Equals(object? obj) => obj is TwTextStyle other && Equals(other);

    public override int GetHashCode() => LetterSpacingEm.GetHashCode() ^ (int)Transform;
}

/// <summary>Controls that draw their text themselves and take <see cref="TwTextStyle"/> (<see cref="TwButton"/>, <see cref="TwHeading"/>).</summary>
internal interface ITwTextStyle
{
    void SetTextStyle(TwTextStyle style);
}

/// <summary>
/// Draws and measures single-line text with letter spacing, which TextRenderer does not have: the text is drawn one text
/// element at a time, each at the width of the text before it plus the spacing (so kerning inside the prefix is kept).
/// Multi-line, right-to-left and mnemonic (&amp;) text is drawn without the spacing.
/// </summary>
internal static class TwText
{
    private const TextFormatFlags Piece = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;

    public static void Draw(IDeviceContext dc, string text, Font font, Rectangle bounds, Color color, TextFormatFlags flags, float spacing)
    {
        if (spacing == 0 || !CanSpace(text, flags))
        {
            TextRenderer.DrawText(dc, text, font, bounds, color, flags);
            return;
        }

        int padding = Padding(dc, text, font, flags);
        var size = Measure(dc, text, font, Piece, spacing);
        int x = (flags & TextFormatFlags.HorizontalCenter) != 0 ? bounds.X + (bounds.Width - size.Width) / 2
            : (flags & TextFormatFlags.Right) != 0 ? bounds.Right - size.Width - padding
            : bounds.X + padding;
        int y = (flags & TextFormatFlags.VerticalCenter) != 0 ? bounds.Y + (bounds.Height - size.Height) / 2
            : (flags & TextFormatFlags.Bottom) != 0 ? bounds.Bottom - size.Height
            : bounds.Y;

        var elements = StringInfo.GetTextElementEnumerator(text);
        while (elements.MoveNext())
        {
            int index = elements.ElementIndex;
            var before = index == 0 ? 0 : TextRenderer.MeasureText(dc, text.Substring(0, index), font, Size.Empty, Piece).Width;
            var left = x + before + (int)Math.Round(spacing * CountElements(text, index));
            if (left >= bounds.Right) break;
            TextRenderer.DrawText(dc, elements.GetTextElement(), font, new Point(left, y), color, Piece);
        }
    }

    /// <summary>The text's size with <paramref name="flags"/>, widened by the spacing between its text elements.</summary>
    public static Size Measure(IDeviceContext? dc, string text, Font font, TextFormatFlags flags, float spacing)
    {
        var size = dc is null ? TextRenderer.MeasureText(text, font, Size.Empty, flags) : TextRenderer.MeasureText(dc, text, font, Size.Empty, flags);
        if (spacing == 0 || !CanSpace(text, flags)) return size;
        int gaps = Math.Max(0, CountElements(text, text.Length) - 1);
        return new Size(size.Width + (int)Math.Round(spacing * gaps), size.Height);
    }

    // TextRenderer pads each side by about a sixth of the font height unless NoPadding is given.
    private static int Padding(IDeviceContext dc, string text, Font font, TextFormatFlags flags)
    {
        if ((flags & TextFormatFlags.NoPadding) != 0) return 0;
        var padded = TextRenderer.MeasureText(dc, text, font, Size.Empty, (flags & ~TextFormatFlags.NoPadding) | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
        var bare = TextRenderer.MeasureText(dc, text, font, Size.Empty, Piece).Width;
        return Math.Max(0, (padded - bare) / 2);
    }

    private static bool CanSpace(string text, TextFormatFlags flags) =>
        !string.IsNullOrEmpty(text)
        && text.IndexOf('\n') < 0
        && (flags & (TextFormatFlags.WordBreak | TextFormatFlags.RightToLeft)) == 0
        && ((flags & TextFormatFlags.NoPrefix) != 0 || text.IndexOf('&') < 0);

    private static int CountElements(string text, int end)
    {
        int count = 0;
        var elements = StringInfo.GetTextElementEnumerator(text);
        while (elements.MoveNext() && elements.ElementIndex < end) count++;
        return count;
    }
}
