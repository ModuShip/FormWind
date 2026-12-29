using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace FormWind;

/// <summary>
/// Converts a class string to a variant/style dictionary. A pure function; the cache is in <see cref="TwTheme.Parse"/>.
/// </summary>
internal static class TwParser
{
    private const int MaxComponentDepth = 5;
    private const RegexOptions Options = RegexOptions.Compiled | RegexOptions.CultureInvariant;

    private static readonly char[] Separators = { ' ', '\t', '\r', '\n' };

    // A theme token name after a class prefix (p-gutter, rounded-card-lg, text-body): see TwTheme.SetSpacing and the like.
    private const string TokenName = @"[a-z0-9]+(?:[.-][a-z0-9]+)*";
    private const string SpacingValue = @"\d+(?:\.5)?|px|\[\d+px\]|" + TokenName;
    // A step of the spacing scale without a theme token: whole and half units (p-4, p-0.5).
    private static readonly Regex ScaleStepRx = new Regex(@"^\d+(?:\.5)?$", Options);

    // Renk class'ları: önek-renk[-ton][/saydamlık] ya da önek-[#hex][/saydamlık]. "ring-offset", "ring"den önce denenmeli.
    // Tireli adın (crit-tx) her parçasında bir harf vardır: yalnız rakamdan oluşan parça tondur (bg-crit-tx-500).
    internal const string ColorName = "[a-z][a-z0-9]*(?:-[0-9]*[a-z][a-z0-9]*)*";
    private const string ColorTargets = "bg|text|border|divide|ring-offset|ring|shadow|from|via|to|fill|accent";
    private static readonly Regex ColorRx = new Regex(@"^(" + ColorTargets + ")-(" + ColorName + @")(?:-(\d{2,3}))?(?:/(\d{1,3}))?$", Options);
    private static readonly Regex ArbitraryColorRx = new Regex(@"^(" + ColorTargets + @")-\[(#[0-9a-fA-F]{6}|#[0-9a-fA-F]{3})\](?:/(\d{1,3}))?$", Options);
    private static readonly Regex BorderSideRx = new Regex(@"^border-([xytrbl])(?:-(0|2|4|8))?$", Options);
    private static readonly Regex ShadowRx = new Regex(@"^shadow(?:-(" + TokenName + "))?$", Options);
    private static readonly Regex RingRx = new Regex(@"^ring(?:-(0|1|2|4|8))?$", Options);
    private static readonly Regex RingOffsetRx = new Regex(@"^ring-offset-(0|1|2|4|8)$", Options);
    private static readonly Regex GradientRx = new Regex(@"^bg-gradient-to-(r|l|t|b|tr|tl|br|bl)$", Options);
    private static readonly Regex DurationRx = new Regex(@"^(duration|delay)-(0|75|100|150|200|300|500|700|1000|\[\d+ms\])$", Options);
    private static readonly Regex FontSizeRx = new Regex(@"^text-(xs|sm|base|lg|xl|2xl|3xl|4xl|\[\d{1,3}(?:\.\d{1,2})?px\])$", Options);
    private static readonly Regex SpacingRx = new Regex(@"^([pm])([xytrbl]?)-(" + SpacingValue + ")$", Options);
    private static readonly Regex SizeRx = new Regex(@"^([wh])-(" + SpacingValue + @"|\d+/\d+)$", Options);
    private static readonly Regex MinMaxRx = new Regex(@"^(min|max)-([wh])-(" + SpacingValue + ")$", Options);
    private static readonly Regex GapRx = new Regex(@"^gap(?:-([xy]))?-(" + SpacingValue + ")$", Options);
    private static readonly Regex BasisRx = new Regex(@"^basis-(" + SpacingValue + @"|\d+/\d+)$", Options);
    private static readonly Regex GridColumnsRx = new Regex(@"^grid-cols-(\d{1,2})$", Options);
    private static readonly Regex ColumnSpanRx = new Regex(@"^col-span-(\d{1,2}|full)$", Options);
    private static readonly Regex GridRowsRx = new Regex(@"^grid-rows-(\d{1,2})$", Options);
    private static readonly Regex RowSpanRx = new Regex(@"^row-span-(\d{1,2}|full)$", Options);
    private static readonly Regex RadiusRx = new Regex(@"^rounded(?:-(\[\d+px\]|" + TokenName + "))?$", Options);
    private static readonly Regex CornerRadiusRx = new Regex(@"^rounded-(tl|tr|br|bl|t|r|b|l)(?:-(\[\d+px\]|" + TokenName + "))?$", Options);
    private static readonly Regex OpacityRx = new Regex(@"^opacity-(\d{1,3})$", Options);
    private static readonly Regex ArbitraryTrackingRx = new Regex(@"^tracking-\[(-?\d{1,2}(?:\.\d{1,3})?)em\]$", Options);
    // shadow-[0_4px_12px_rgb(0_0_0/0.1)]: a CSS box-shadow with '_' for spaces, as in Tailwind.
    private static readonly Regex ArbitraryShadowRx = new Regex(@"^shadow-\[([^\[\]]+)\]$", Options);
    private static readonly Regex BorderWidthRx = new Regex(@"^border(?:-(0|2|4|8))?$", Options);

    private static readonly Dictionary<string, float> FontSizes = new Dictionary<string, float>
    {
        ["xs"] = 12, ["sm"] = 14, ["base"] = 16, ["lg"] = 18, ["xl"] = 20, ["2xl"] = 24, ["3xl"] = 30, ["4xl"] = 36,
    };

    private static readonly Dictionary<string, int> Radii = new Dictionary<string, int>
    {
        [""] = 4, ["none"] = 0, ["sm"] = 2, ["md"] = 6, ["lg"] = 8, ["xl"] = 12, ["2xl"] = 16, ["3xl"] = 24, ["full"] = 9999,
    };

    // max-w-md gibi adlandırılmış genişlikler (Tailwind v3, 1 rem = 16 px).
    private static readonly Dictionary<string, int> NamedSizes = new Dictionary<string, int>
    {
        ["xs"] = 320, ["sm"] = 384, ["md"] = 448, ["lg"] = 512, ["xl"] = 576, ["2xl"] = 672,
        ["3xl"] = 768, ["4xl"] = 896, ["5xl"] = 1024, ["6xl"] = 1152, ["7xl"] = 1280,
    };

    /// <summary>Removes extra whitespace; used as the cache key.</summary>
    public static string Normalize(string? classes) =>
        string.IsNullOrWhiteSpace(classes)
            ? ""
            : string.Join(" ", classes!.Split(Separators, StringSplitOptions.RemoveEmptyEntries));

    public static TwParsed Parse(string? classes, TwTheme theme)
    {
        if (theme is null) throw new ArgumentNullException(nameof(theme));

        var variants = new Dictionary<(TwState Conditions, string? Part), TwVariant>();
        var unknown = new List<string>();

        foreach (var token in Expand(classes, theme))
        {
            var variantName = "";
            var utility = token;
            int separator = token.LastIndexOf(':');
            if (separator > 0)
            {
                variantName = token.Substring(0, separator);
                utility = token.Substring(separator + 1);
            }

            if (!TryParseConditions(variantName, out var conditions, out var part))
            {
                unknown.Add(token);
                continue;
            }

            if (!variants.TryGetValue((conditions, part), out var variant))
            {
                variant = new TwVariant(conditions, part, variantName);
                variants.Add((conditions, part), variant);
            }

            if (!TryApplyUtility(utility, variant.Style, theme))
                unknown.Add(token);
        }

        // Önce en yüksek öncelikli durum, eşitlikte daha az koşullu varyant: "hover" < "dark:hover" < "active".
        // motion-safe:/motion-reduce: dark: gibi ortam koşuludur, sıraya girmez: forced-colors: yine en son uygulanır.
        var ordered = variants.Values
            .OrderBy(v => HighestRank(v.Conditions & ~TwState.Motion))
            .ThenBy(v => BitCount(v.Conditions))
            .ToList();

        return new TwParsed(Normalize(classes), ordered, unknown);
    }

    // Keyfi değerlerdeki çok uzun sayılar (w-[99999999999px]) int'e sığmaz: class tanınmaz, istisna SetClasses'tan dışarı
    // çıkıp uygulamayı düşürmez.
    private static bool TryApplyUtility(string utility, TwStyle style, TwTheme theme)
    {
        try
        {
            return ApplyUtility(utility, style, theme);
        }
        catch (OverflowException)
        {
            return false;
        }
    }

    // Bileşenler açılır. Her bileşenin açılımı bir kez hesaplanır ve tekrarlayan class'lar ayıklanır (her class'ın son geçtiği
    // yer kalır; sonra gelen kazandığından sonuç değişmez): kendini birden çok kez içeren bileşen ("a": "a a a …") açılımı
    // üstel büyütüp ayrıştırmayı saniyelerce kilitliyordu. Açılmakta olan bir bileşene yeniden başvuru açılmaz (döngü); o
    // ad tanınmayan class olarak kalır.
    /// <summary>The classes with the theme's components opened (<c>btn</c> → <c>px-4 py-2 …</c>), as a class string.</summary>
    internal static string ExpandComponents(string? classes, TwTheme theme) => string.Join(" ", Expand(classes, theme));

    private static List<string> Expand(string? classes, TwTheme theme)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(classes)) return result;
        var expanded = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var active = new HashSet<string>(StringComparer.Ordinal);
        foreach (var token in classes!.Split(Separators, StringSplitOptions.RemoveEmptyEntries))
            result.AddRange(ExpandToken(token, theme, expanded, active));
        return result;
    }

    private static List<string> ExpandToken(string token, TwTheme theme, Dictionary<string, List<string>> expanded, HashSet<string> active)
    {
        if (expanded.TryGetValue(token, out var known)) return known;
        var component = active.Count < MaxComponentDepth && !active.Contains(token) ? theme.GetComponent(token) : null;
        if (component is null) return ExpandColorPair(token, theme);

        active.Add(token);
        var tokens = new List<string>();
        foreach (var inner in component.Split(Separators, StringSplitOptions.RemoveEmptyEntries))
            tokens.AddRange(ExpandToken(inner, theme, expanded, active));
        active.Remove(token);

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var distinct = new List<string>(tokens.Count);
        for (int i = tokens.Count - 1; i >= 0; i--)
            if (seen.Add(tokens[i])) distinct.Add(tokens[i]);
        distinct.Reverse();
        expanded[token] = distinct;
        return distinct;
    }

    // Açık/koyu çift renk (TwTheme.SetColor(name, light, dark)): "hover:bg-menu" açık değeriyle kalır, yanına koyu değer
    // "dark:hover:bg-[#hex]" olarak eklenir. Zaten dark: altındaysa doğrudan koyu değere döner.
    private static List<string> ExpandColorPair(string token, TwTheme theme)
    {
        int separator = token.LastIndexOf(':');
        var variant = separator > 0 ? token.Substring(0, separator + 1) : "";
        var utility = token.Substring(variant.Length);
        var match = ColorRx.Match(utility);
        if (!match.Success || !theme.TryGetDarkColor(match.Groups[2].Value, match.Groups[3].Value, out var dark))
            return new List<string>(1) { token };

        var hex = "#" + dark.R.ToString("X2", CultureInfo.InvariantCulture) + dark.G.ToString("X2", CultureInfo.InvariantCulture)
                  + dark.B.ToString("X2", CultureInfo.InvariantCulture);
        var darkUtility = match.Groups[1].Value + "-[" + hex + "]" + (match.Groups[4].Success ? "/" + match.Groups[4].Value : "");
        bool inDark = variant.Split(':').Contains("dark");
        return inDark
            ? new List<string>(1) { variant + darkUtility }
            : new List<string>(2) { token, "dark:" + variant + darkUtility };
    }

    // Kontrol parçaları. Bir varyantta en fazla bir parça olabilir; parçayı tanımayan kontrol onu yok sayar.
    /// <summary>The part prefixes (FW005 keeps its own copy; a test checks they match).</summary>
    internal static IReadOnlyCollection<string> PartNames => Parts;

    private static readonly HashSet<string> Parts = new HashSet<string>(StringComparer.Ordinal)
    {
        "header", "cell", "alt", "selected", "row", "row-header", // DataGridView
        "match", "group", "footer",                               // DataGridView: arama eşleşmesi, grup başlığı, alt toplam
        "item", "menu", "top",                                     // ToolStrip / MenuStrip / TwSelect (top: şeridin kendi öğeleri)
        "caption",                                                 // Form başlık çubuğu
        "placeholder",                                             // TwTextBox
        "label", "hint", "error",                                  // TwField
        "icon", "dot", "remove",                                   // TwChip
        "arrow",                                                   // TwNumberBox
    };

    internal static bool TryParseConditions(string name, out TwState conditions, out string? part)
    {
        conditions = TwState.None;
        part = null;
        if (name.Length == 0) return true;

        foreach (var segment in name.Split(':'))
        {
            switch (segment)
            {
                case "dark": conditions |= TwState.Dark; break;
                case "forced-colors": conditions |= TwState.HighContrast; break;
                case "rtl": conditions |= TwState.Rtl; break;
                case "ltr": conditions |= TwState.Ltr; break;
                case "checked": conditions |= TwState.Checked; break;
                case "first": conditions |= TwState.First; break;
                case "last": conditions |= TwState.Last; break;
                case "odd": conditions |= TwState.Odd; break;
                case "even": conditions |= TwState.Even; break;
                case "open": conditions |= TwState.Open; break;
                case "focus": conditions |= TwState.Focus; break;
                case "focus-visible": conditions |= TwState.FocusVisible; break;
                case "hover": conditions |= TwState.Hover; break;
                case "group-hover": conditions |= TwState.GroupHover; break;
                case "active": conditions |= TwState.Active; break;
                case "disabled": conditions |= TwState.Disabled; break;
                case "invalid": conditions |= TwState.Invalid; break;
                case "sm": conditions |= TwState.Sm; break;
                case "md": conditions |= TwState.Md; break;
                case "lg": conditions |= TwState.Lg; break;
                case "xl": conditions |= TwState.Xl; break;
                case "2xl": conditions |= TwState.Xxl; break;
                case "motion-safe": conditions |= TwState.MotionSafe; break;
                case "motion-reduce": conditions |= TwState.MotionReduce; break;
                default:
                    if (part != null || !Parts.Contains(segment)) return false;
                    part = segment;
                    break;
            }
        }
        return true;
    }

    private static bool ApplyUtility(string utility, TwStyle style, TwTheme theme)
    {
        // Sabit anahtar kelimeler önce: regex zincirine girmeden (parse süresinin büyük kısmı) eşleşir.
        if (ApplyKeyword(utility, style, theme)) return true;

        Match match;

        if ((match = ArbitraryColorRx.Match(utility)).Success)
        {
            if (!TryApplyOpacity(ColorTranslator.FromHtml(match.Groups[2].Value), match.Groups[3], out var arbitrary)) return false;
            SetColor(style, match.Groups[1].Value, arbitrary);
            return true;
        }

        if ((match = ColorRx.Match(utility)).Success
            && theme.TryGetColor(match.Groups[2].Value, match.Groups[3].Value, out var color))
        {
            if (!TryApplyOpacity(color, match.Groups[4], out color)) return false;
            SetColor(style, match.Groups[1].Value, color);
            return true;
        }

        if ((match = BorderSideRx.Match(utility)).Success)
        {
            var width = match.Groups[2].Success ? int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture) : 1;
            SetSides(style.BorderSides, match.Groups[1].Value, width);
            return true;
        }

        if ((match = ShadowRx.Match(utility)).Success)
            return TryApplyShadow(match.Groups[1].Value, style, theme);

        if ((match = ArbitraryShadowRx.Match(utility)).Success)
            return TryApplyArbitraryShadow(match.Groups[1].Value, style);

        if ((match = OpacityRx.Match(utility)).Success)
        {
            var percent = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
            if (percent > 100) return false;
            style.Opacity = percent / 100f;
            return true;
        }

        if ((match = ArbitraryTrackingRx.Match(utility)).Success)
        {
            style.LetterSpacing = float.Parse(match.Groups[1].Value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
            return true;
        }

        if ((match = RingRx.Match(utility)).Success)
        {
            style.RingWidth = match.Groups[1].Success ? int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) : 3;
            return true;
        }

        if ((match = RingOffsetRx.Match(utility)).Success)
        {
            style.RingOffset = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
            return true;
        }

        if ((match = DurationRx.Match(utility)).Success)
        {
            var value = match.Groups[2].Value;
            int ms = value.StartsWith("[", StringComparison.Ordinal)
                ? int.Parse(value.Substring(1, value.Length - 4), NumberStyles.None, CultureInfo.InvariantCulture)
                : int.Parse(value, CultureInfo.InvariantCulture);
            if (match.Groups[1].Value == "duration") style.DurationMs = ms;
            else style.DelayMs = ms;
            return true;
        }

        if ((match = GradientRx.Match(utility)).Success)
        {
            style.GradientDirection = match.Groups[1].Value switch
            {
                "r" => TwGradientDirection.ToRight,
                "l" => TwGradientDirection.ToLeft,
                "t" => TwGradientDirection.ToTop,
                "b" => TwGradientDirection.ToBottom,
                "tr" => TwGradientDirection.ToTopRight,
                "tl" => TwGradientDirection.ToTopLeft,
                "br" => TwGradientDirection.ToBottomRight,
                _ => TwGradientDirection.ToBottomLeft,
            };
            return true;
        }

        if (utility.StartsWith("text-", StringComparison.Ordinal) && theme.TryGetFontSize(utility.Substring(5), out var tokenSize))
        {
            style.FontSizePx = tokenSize;
            return true;
        }

        if ((match = FontSizeRx.Match(utility)).Success)
        {
            var size = match.Groups[1].Value;
            // text-[13px]: keyfi boyut (dönüştürme aracı ve tasarım dosyalarındaki ara değerler için).
            var pixels = size[0] == '['
                ? float.Parse(size.Substring(1, size.Length - 4), System.Globalization.CultureInfo.InvariantCulture)
                : FontSizes[size];
            // text-[0px]: sıfır boyutlu font oluşturulamaz; class tanınmaz.
            if (pixels <= 0) return false;
            style.FontSizePx = pixels;
            return true;
        }

        if ((match = SpacingRx.Match(utility)).Success)
        {
            if (ToPixels(match.Groups[3].Value, theme) is not int pixels) return false;
            var sides = match.Groups[1].Value == "p" ? style.Padding : style.Margin;
            SetSides(sides, match.Groups[2].Value, pixels);
            return true;
        }

        if ((match = SizeRx.Match(utility)).Success)
        {
            // w-auto stays unknown as before; TryParseLength reads "auto" only for basis-auto.
            if (match.Groups[2].Value == "auto") return false;
            if (!TryParseLength(match.Groups[2].Value, theme, out var length)) return false;
            if (match.Groups[1].Value == "w") style.Width = length;
            else style.Height = length;
            return true;
        }

        if ((match = MinMaxRx.Match(utility)).Success)
        {
            var value = match.Groups[3].Value;
            if ((NamedSizes.TryGetValue(value, out var named) ? named : ToPixels(value, theme)) is not int pixels) return false;
            bool min = match.Groups[1].Value == "min";
            if (match.Groups[2].Value == "w")
            {
                if (min) style.MinWidth = pixels;
                else style.MaxWidth = pixels;
            }
            else
            {
                if (min) style.MinHeight = pixels;
                else style.MaxHeight = pixels;
            }
            return true;
        }

        if ((match = GapRx.Match(utility)).Success)
        {
            if (ToPixels(match.Groups[2].Value, theme) is not int pixels) return false;
            var axis = match.Groups[1].Value;
            if (axis != "y") style.GapX = pixels;
            if (axis != "x") style.GapY = pixels;
            return true;
        }

        if ((match = BasisRx.Match(utility)).Success)
        {
            if (!TryParseLength(match.Groups[1].Value, theme, out var basis)) return false;
            style.FlexBasis = basis;
            return true;
        }

        if ((match = GridColumnsRx.Match(utility)).Success)
        {
            var columns = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
            if (columns < 1 || columns > 12) return false;
            style.GridColumns = columns;
            return true;
        }

        if ((match = GridRowsRx.Match(utility)).Success)
        {
            var rows = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
            if (rows < 1 || rows > 12) return false;
            style.GridRows = rows;
            return true;
        }

        if ((match = RowSpanRx.Match(utility)).Success)
        {
            if (match.Groups[1].Value == "full")
            {
                style.RowSpan = int.MaxValue;
                return true;
            }
            var rowSpan = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
            if (rowSpan < 1 || rowSpan > 12) return false;
            style.RowSpan = rowSpan;
            return true;
        }

        if ((match = ColumnSpanRx.Match(utility)).Success)
        {
            if (match.Groups[1].Value == "full")
            {
                style.ColumnSpan = int.MaxValue;
                return true;
            }
            var span = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
            if (span < 1 || span > 12) return false;
            style.ColumnSpan = span;
            return true;
        }

        if ((match = CornerRadiusRx.Match(utility)).Success)
        {
            if (ResolveRadius(match.Groups[2].Value, theme) is not int corner) return false;
            SetCorners(style, match.Groups[1].Value, corner);
            return true;
        }

        if ((match = RadiusRx.Match(utility)).Success)
        {
            if (ResolveRadius(match.Groups[1].Value, theme) is not int radius) return false;
            style.Radius = radius;
            // rounded-lg after rounded-t-none sets every corner again, as border-radius does in CSS.
            style.RadiusTopLeft = style.RadiusTopRight = style.RadiusBottomRight = style.RadiusBottomLeft = null;
            return true;
        }

        if ((match = BorderWidthRx.Match(utility)).Success)
        {
            style.BorderWidth = match.Groups[1].Success
                ? int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)
                : 1;
            return true;
        }

        return false;
    }

    private static bool ApplyKeyword(string utility, TwStyle style, TwTheme theme)
    {
        switch (utility)
        {
            case "font-thin": style.FontWeight = 100; return true;
            case "font-extralight": style.FontWeight = 200; return true;
            case "font-light": style.FontWeight = 300; return true;
            case "font-normal": style.FontWeight = 400; return true;
            case "font-medium": style.FontWeight = 500; return true;
            case "font-semibold": style.FontWeight = 600; return true;
            case "font-bold": style.FontWeight = 700; return true;
            case "font-extrabold": style.FontWeight = 800; return true;
            case "font-black": style.FontWeight = 900; return true;
            case "font-sans": style.FontFamily = theme.FontFamilySans; return true;
            case "font-mono": style.FontFamily = theme.FontFamilyMono; return true;
            case "italic": style.Italic = true; return true;
            case "not-italic": style.Italic = false; return true;
            case "underline": style.Underline = true; return true;
            case "no-underline": style.Underline = false; return true;
            case "uppercase": style.TextTransform = TwTextTransform.Uppercase; return true;
            case "lowercase": style.TextTransform = TwTextTransform.Lowercase; return true;
            case "capitalize": style.TextTransform = TwTextTransform.Capitalize; return true;
            case "normal-case": style.TextTransform = TwTextTransform.None; return true;
            case "tracking-tighter": style.LetterSpacing = -0.05f; return true;
            case "tracking-tight": style.LetterSpacing = -0.025f; return true;
            case "tracking-normal": style.LetterSpacing = 0f; return true;
            case "tracking-wide": style.LetterSpacing = 0.025f; return true;
            case "tracking-wider": style.LetterSpacing = 0.05f; return true;
            case "tracking-widest": style.LetterSpacing = 0.1f; return true;
            case "border-solid": style.BorderStyle = TwBorderStyle.Solid; return true;
            case "border-dashed": style.BorderStyle = TwBorderStyle.Dashed; return true;
            case "border-dotted": style.BorderStyle = TwBorderStyle.Dotted; return true;
            case "text-left": style.TextAlign = TwTextAlign.Left; return true;
            case "text-center": style.TextAlign = TwTextAlign.Center; return true;
            case "text-right": style.TextAlign = TwTextAlign.Right; return true;
            case "cursor-pointer": style.Cursor = Cursors.Hand; return true;
            case "cursor-default": style.Cursor = Cursors.Default; return true;
            case "cursor-text": style.Cursor = Cursors.IBeam; return true;
            case "hidden": style.Hidden = true; return true;
            case "visible": style.Hidden = false; return true;

            case "block": style.Display = TwDisplay.Block; return true;
            case "flex": style.Display = TwDisplay.Flex; return true;
            case "grid": style.Display = TwDisplay.Grid; return true;
            case "flex-row": style.FlexDirection = TwFlexDirection.Row; return true;
            case "flex-col": style.FlexDirection = TwFlexDirection.Column; return true;
            case "flex-wrap": style.FlexWrap = true; return true;
            case "flex-nowrap": style.FlexWrap = false; return true;

            case "flex-1": SetFlex(style, 1, 1, TwLength.Pixels(0)); return true;
            case "flex-auto": SetFlex(style, 1, 1, TwLength.Auto); return true;
            case "flex-initial": SetFlex(style, 0, 1, TwLength.Auto); return true;
            case "flex-none": SetFlex(style, 0, 0, TwLength.Auto); return true;
            case "grow": style.FlexGrow = 1; return true;
            case "grow-0": style.FlexGrow = 0; return true;
            case "shrink": style.FlexShrink = 1; return true;
            case "shrink-0": style.FlexShrink = 0; return true;

            case "justify-start": style.JustifyContent = TwJustify.Start; return true;
            case "justify-end": style.JustifyContent = TwJustify.End; return true;
            case "justify-center": style.JustifyContent = TwJustify.Center; return true;
            case "justify-between": style.JustifyContent = TwJustify.Between; return true;
            case "justify-around": style.JustifyContent = TwJustify.Around; return true;
            case "justify-evenly": style.JustifyContent = TwJustify.Evenly; return true;

            case "items-start":
            case "items-baseline": style.AlignItems = TwAlign.Start; return true;
            case "items-end": style.AlignItems = TwAlign.End; return true;
            case "items-center": style.AlignItems = TwAlign.Center; return true;
            case "items-stretch": style.AlignItems = TwAlign.Stretch; return true;

            case "self-start": style.AlignSelf = TwAlign.Start; return true;
            case "self-end": style.AlignSelf = TwAlign.End; return true;
            case "self-center": style.AlignSelf = TwAlign.Center; return true;
            case "self-stretch": style.AlignSelf = TwAlign.Stretch; return true;
            case "self-auto": return true; // varsayılan: konteynerin items-* değeri

            case "group": style.IsGroup = true; return true;
            case "object-cover": style.ObjectFit = TwImageFit.Cover; return true;
            case "object-contain": style.ObjectFit = TwImageFit.Contain; return true;
            case "object-fill": style.ObjectFit = TwImageFit.Fill; return true;
            case "transition":
            case "transition-all": SetTransition(style, TwTransitionProperty.All); return true;
            case "transition-colors": SetTransition(style, TwTransitionProperty.Colors); return true;
            case "transition-shadow": SetTransition(style, TwTransitionProperty.Shadow); return true;
            case "transition-none": style.Transition = false; style.TransitionProperty = TwTransitionProperty.None; return true;
            case "ease-linear": style.Easing = TwEasing.Linear; return true;
            case "ease-in": style.Easing = TwEasing.In; return true;
            case "ease-out": style.Easing = TwEasing.Out; return true;
            case "ease-in-out": style.Easing = TwEasing.InOut; return true;
            case "animate-spin": style.Animation = TwAnimation.Spin; return true;
            case "animate-pulse": style.Animation = TwAnimation.Pulse; return true;
            case "animate-none": style.Animation = TwAnimation.None; return true;

            case "truncate": style.Truncate = true; style.NoWrap = true; return true;
            case "frame-inside": style.FrameInside = true; return true;
            case "frame-outside": style.FrameInside = false; return true;
            case "backdrop-mica": style.Backdrop = TwBackdrop.Mica; return true;
            case "backdrop-acrylic": style.Backdrop = TwBackdrop.Acrylic; return true;
            case "backdrop-tabbed": style.Backdrop = TwBackdrop.Tabbed; return true;
            case "backdrop-none": style.Backdrop = TwBackdrop.None; return true;
            // Buzlu cam (TwPanel): arkadaki çizim bulanıklaştırılır; yarı saydam bg-*/NN ile birlikte kullanılır.
            case "backdrop-blur-none": style.BackdropBlur = 0; return true;
            case "backdrop-blur-sm": style.BackdropBlur = 4; return true;
            case "backdrop-blur": style.BackdropBlur = 8; return true;
            case "backdrop-blur-md": style.BackdropBlur = 12; return true;
            case "backdrop-blur-lg": style.BackdropBlur = 16; return true;
            case "backdrop-blur-xl": style.BackdropBlur = 24; return true;
            case "backdrop-blur-2xl": style.BackdropBlur = 40; return true;
            case "backdrop-blur-3xl": style.BackdropBlur = 64; return true;
            case "whitespace-nowrap": style.NoWrap = true; return true;
            case "whitespace-normal": style.NoWrap = false; return true;

            case "divide-x": style.DivideX = true; return true;
            case "divide-y": style.DivideY = true; return true;
            case "divide-x-0": style.DivideX = false; return true;
            case "divide-y-0": style.DivideY = false; return true;
        }

        return false;
    }

    private static void SetTransition(TwStyle style, TwTransitionProperty properties)
    {
        style.Transition = true;
        style.TransitionProperty = properties;
    }

    private static void SetFlex(TwStyle style, float grow, float shrink, TwLength basis)
    {
        style.FlexGrow = grow;
        style.FlexShrink = shrink;
        style.FlexBasis = basis;
    }

    // "full" = 1, "1/2" = 0,5, "auto" = auto, aksi halde piksel.
    private static bool TryParseLength(string value, TwTheme theme, out TwLength length)
    {
        length = TwLength.Auto;
        if (value == "auto") return true;
        if (value == "full")
        {
            length = TwLength.Fraction(1);
            return true;
        }

        int slash = value.IndexOf('/');
        if (slash > 0)
        {
            var numerator = int.Parse(value.Substring(0, slash), CultureInfo.InvariantCulture);
            var denominator = int.Parse(value.Substring(slash + 1), CultureInfo.InvariantCulture);
            if (denominator == 0 || numerator > denominator) return false;
            length = TwLength.Fraction(numerator / (float)denominator);
            return true;
        }

        if (ToPixels(value, theme) is not int pixels) return false;
        length = TwLength.Pixels(pixels);
        return true;
    }

    private static void SetColor(TwStyle style, string target, Color color)
    {
        switch (target)
        {
            case "bg": style.BackColor = color; break;
            case "text": style.ForeColor = color; break;
            case "border": style.BorderColor = color; break;
            case "divide": style.DivideColor = color; break;
            case "ring": style.RingColor = color; break;
            case "ring-offset": style.RingOffsetColor = color; break;
            case "shadow": style.ShadowColor = color; break;
            case "from": style.GradientFrom = color; break;
            case "via": style.GradientVia = color; break;
            case "to": style.GradientTo = color; break;
            case "fill": style.FillColor = color; break;
            case "accent": style.AccentColor = color; break;
        }
    }

    // "/50" → %50 saydamlık. Saydamlık verilmemişse renk olduğu gibi kalır.
    private static bool TryApplyOpacity(Color color, Group opacity, out Color result)
    {
        result = color;
        if (!opacity.Success) return true;
        var percent = int.Parse(opacity.Value, CultureInfo.InvariantCulture);
        if (percent > 100) return false;
        result = Color.FromArgb((int)Math.Round(color.A * percent / 100.0), color.R, color.G, color.B);
        return true;
    }

    private static void SetSides(TwSides sides, string axis, int pixels)
    {
        switch (axis)
        {
            case "": sides.Left = sides.Top = sides.Right = sides.Bottom = pixels; break;
            case "x": sides.Left = sides.Right = pixels; break;
            case "y": sides.Top = sides.Bottom = pixels; break;
            case "l": sides.Left = pixels; break;
            case "t": sides.Top = pixels; break;
            case "r": sides.Right = pixels; break;
            case "b": sides.Bottom = pixels; break;
        }
    }

    // A spacing value in pixels: a theme spacing token (which may replace a step of the scale), px, [12px] or a number of
    // spacing units. Null for a name the theme does not define.
    private static int? ToPixels(string value, TwTheme theme)
    {
        if (theme.TryGetSpacing(value, out var token)) return token;
        if (value == "px") return 1;
        if (value.StartsWith("[", StringComparison.Ordinal)) return ParseBracketPixels(value);
        if (!ScaleStepRx.IsMatch(value)) return null;
        var units = double.Parse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
        return (int)Math.Round(units * theme.SpacingUnit);
    }

    // rounded, rounded-lg, rounded-[10px], rounded-card: a theme token first (it may replace a built-in size), then the scale.
    private static int? ResolveRadius(string key, TwTheme theme)
    {
        if (key.StartsWith("[", StringComparison.Ordinal)) return ParseBracketPixels(key);
        if (theme.TryGetRadius(key.Length == 0 ? TwTheme.DefaultTokenName : key, out var token)) return token;
        return Radii.TryGetValue(key, out var builtIn) ? builtIn : null;
    }

    // rounded-t-lg: t/r/b/l set two corners, tl/tr/br/bl one.
    private static void SetCorners(TwStyle style, string corners, int radius)
    {
        bool Has(string a, string b) => corners == a || corners == b;
        if (Has("t", "tl") || corners == "l") style.RadiusTopLeft = radius;
        if (Has("t", "tr") || corners == "r") style.RadiusTopRight = radius;
        if (Has("b", "br") || corners == "r") style.RadiusBottomRight = radius;
        if (Has("b", "bl") || corners == "l") style.RadiusBottomLeft = radius;
    }

    private static bool TryApplyArbitraryShadow(string value, TwStyle style)
    {
        try
        {
            style.Shadow = TwShadowSize.Custom;
            style.CustomShadow = TwCssValues.ParseShadow(value.Replace('_', ' '));
            return true;
        }
        catch (FormatException)
        {
            style.Shadow = null;
            style.CustomShadow = null;
            return false;
        }
    }

    // shadow, shadow-md, shadow-card: a theme token first (it may replace a built-in size), then the Tailwind presets.
    private static bool TryApplyShadow(string key, TwStyle style, TwTheme theme)
    {
        if (theme.TryGetShadow(key.Length == 0 ? TwTheme.DefaultTokenName : key, out var layers))
        {
            style.Shadow = TwShadowSize.Custom;
            style.CustomShadow = layers;
            return true;
        }

        TwShadowSize? size = key switch
        {
            "" => TwShadowSize.Base,
            "sm" => TwShadowSize.Sm,
            "md" => TwShadowSize.Md,
            "lg" => TwShadowSize.Lg,
            "xl" => TwShadowSize.Xl,
            "2xl" => TwShadowSize.Xl2,
            "none" => TwShadowSize.None,
            _ => null,
        };
        if (size is null) return false;
        style.Shadow = size;
        style.CustomShadow = null;
        return true;
    }

    // "[12px]" -> 12
    private static int ParseBracketPixels(string value) =>
        int.Parse(value.Substring(1, value.Length - 4), NumberStyles.None, CultureInfo.InvariantCulture);

    // The order variants apply in, a later state winning. The older states keep their bit order; the structural ones come
    // right after dark:, before checked:, as in Tailwind (so hover:, focus: and the rest override them).
    private static readonly TwState[] Precedence =
    {
        TwState.Dark, TwState.First, TwState.Last, TwState.Odd, TwState.Even, TwState.Open, TwState.Checked, TwState.Focus,
        TwState.FocusVisible, TwState.GroupHover, TwState.Hover, TwState.Active, TwState.Disabled, TwState.Invalid,
        TwState.Sm, TwState.Md, TwState.Lg, TwState.Xl, TwState.Xxl, TwState.Ltr, TwState.Rtl, TwState.HighContrast,
    };

    private static int HighestRank(TwState state)
    {
        for (int i = Precedence.Length - 1; i >= 0; i--)
            if ((state & Precedence[i]) != 0) return i + 1;
        return 0;
    }

    private static int BitCount(TwState state)
    {
        int value = (int)state, count = 0;
        while (value != 0)
        {
            count += value & 1;
            value >>= 1;
        }
        return count;
    }
}
