using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace FormWind;

/// <summary>
/// The classes that change a control's size or position: width and height, spacing, flex and grid layout, font size and
/// line height, in any variant or part (<c>row:h-10</c>, <c>md:w-64</c>). <see cref="TailwindProvider.PreserveLayout"/>
/// leaves them out, so the bounds laid out in the Designer stay as they are.
/// </summary>
internal static class TwLayoutClasses
{
    private static readonly Regex Layout = new Regex(
        @"^(?:"
        + @"(?:w|h|size|min-w|max-w|min-h|max-h)-.+"
        + @"|(?:p|px|py|pt|pr|pb|pl|ps|pe|m|mx|my|mt|mr|mb|ml|ms|me)-.+"
        + @"|(?:inline-)?(?:flex|grid)"
        + @"|(?:flex|grid|gap|justify|items|self|content|place|basis|order|col|row)-.+"
        + @"|(?:grow|shrink)(?:-.+)?"
        + @")$",
        RegexOptions.CultureInvariant);

    private static readonly Regex FontSize = new Regex(
        @"^(?:"
        + @"text-(?:xs|sm|base|lg|xl|[2-9]xl)(?:/.+)?"
        + @"|text-\[[0-9.]+(?:px|pt|rem|em)\]"
        + @"|leading-.+"
        + @")$",
        RegexOptions.CultureInvariant);

    /// <summary>The classes without the layout classes.</summary>
    public static string Strip(string? classes, bool fontSizes = true) => Strip(classes, fontSizes, theme: null);

    private static string Strip(string? classes, bool fontSizes, TwTheme? theme)
    {
        if (string.IsNullOrWhiteSpace(classes)) return classes ?? "";
        var kept = classes!.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Where(c => !IsLayout(c, fontSizes, theme));
        return string.Join(" ", kept);
    }

    /// <summary>
    /// The classes without the layout classes, the theme's components opened first: a component such as <c>btn</c> or
    /// <c>input</c> (also given by <see cref="TailwindProvider.AutoStyle"/>) carries padding and heights of its own.
    /// </summary>
    public static string Strip(string? classes, TwTheme theme, bool fontSizes = true) =>
        Strip(TwParser.ExpandComponents(classes, theme), fontSizes, theme);

    /// <summary>
    /// Whether the class sets a size, spacing, layout or (with <paramref name="fontSizes"/>) font size; a font size token
    /// (<c>text-body</c>) is recognized when the <paramref name="theme"/> is given.
    /// </summary>
    public static bool IsLayout(string token, bool fontSizes = true, TwTheme? theme = null)
    {
        int colon = LastVariantColon(token);
        var utility = colon < 0 ? token : token.Substring(colon + 1);
        utility = utility.TrimStart('!', '-');
        return Layout.IsMatch(utility) || (fontSizes && (FontSize.IsMatch(utility) || IsFontSizeToken(utility, theme)));
    }

    private static bool IsFontSizeToken(string utility, TwTheme? theme) =>
        theme != null && utility.StartsWith("text-", StringComparison.Ordinal) && theme.TryGetFontSize(utility.Substring(5), out _);

    // The colon that ends the variants; colons inside [arbitrary values] belong to the value.
    private static int LastVariantColon(string token)
    {
        int depth = 0, last = -1;
        for (int i = 0; i < token.Length; i++)
        {
            char c = token[i];
            if (c == '[') depth++;
            else if (c == ']') depth = Math.Max(0, depth - 1);
            else if (c == ':' && depth == 0) last = i;
        }
        return last;
    }
}
