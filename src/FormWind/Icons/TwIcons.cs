using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;

namespace FormWind;

/// <summary>
/// Name → code point table for the icon font shipped with Windows (Segoe Fluent Icons / Segoe MDL2 Assets).
/// Both fonts use the same code points for these icons. More icons can be added with <see cref="Register"/>, as SVG with
/// <see cref="RegisterSvg"/> (also to replace a font icon app-wide) or <c>icons</c> in the theme file; <c>#E710</c> can be
/// written for a code point directly. <see cref="Weight"/> and <see cref="Scale"/> make every icon bolder or larger.
/// </summary>
public static class TwIcons
{
    private static readonly Dictionary<string, char> Map = new Dictionary<string, char>(StringComparer.OrdinalIgnoreCase)
    {
        // Eylemler
        ["plus"] = '', ["minus"] = '', ["x"] = '', ["check"] = '',
        ["edit"] = '', ["trash"] = '', ["save"] = '', ["search"] = '',
        ["filter"] = '', ["sort"] = '', ["refresh"] = '', ["sync"] = '',
        ["download"] = '', ["upload"] = '', ["print"] = '', ["share"] = '',
        ["copy"] = '', ["cut"] = '', ["paste"] = '', ["undo"] = '',
        ["redo"] = '', ["send"] = '', ["attach"] = '', ["link"] = '',
        ["pin"] = '', ["zoom-in"] = '', ["zoom-out"] = '', ["fullscreen"] = '',
        ["power"] = '', ["external-link"] = '', ["moon"] = '', ["sun"] = '',

        // Gezinme
        ["home"] = '', ["menu"] = '', ["more"] = '', ["settings"] = '',
        ["arrow-left"] = '', ["arrow-right"] = '', ["arrow-up"] = '', ["arrow-down"] = '',
        ["chevron-left"] = '', ["chevron-right"] = '', ["chevron-up"] = '', ["chevron-down"] = '',
        ["list"] = '', ["grid"] = '',

        // Nesneler
        ["user"] = '', ["users"] = '', ["mail"] = '', ["phone"] = '',
        ["calendar"] = '', ["clock"] = '', ["history"] = '', ["bell"] = '',
        ["folder"] = '', ["folder-open"] = '', ["file"] = '', ["image"] = '',
        ["camera"] = '', ["cart"] = '', ["tag"] = '', ["flag"] = '',
        ["globe"] = '', ["map-pin"] = '', ["location"] = '', ["calculator"] = '', ["key"] = '',
        ["lock"] = '', ["unlock"] = '', ["shield"] = '', ["eye"] = '',
        ["eye-off"] = '', ["heart"] = '', ["heart-filled"] = '', ["star"] = '',
        ["star-filled"] = '',

        // Durum
        ["info"] = '', ["warning"] = '', ["error"] = '', ["help"] = '',

        // Sonradan eklenenler (Segoe Fluent Icons ve MDL2'de aynı kod noktaları)
        ["log-out"] = '', ["sign-out"] = '', ["sidebar"] = '', ["panel-right"] = '',
        ["wrench"] = '', ["tool"] = '', ["gauge"] = '', ["paperclip"] = '',
    };

    /// <summary>The first installed icon font; when none is installed (Windows 7/8) "Segoe MDL2 Assets" is returned and icons are not drawn.</summary>
    public static string DefaultFontFamily { get; } =
        TwFonts.IsInstalled("Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";

    public static IEnumerable<string> Names => Map.Keys.Concat(BuiltInSvg.Keys).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n, StringComparer.Ordinal);

    // İkon fontunda karşılığı olmayan simgeler: 24×24 çizgi SVG'ler (FormWind'in kendi çizimleri), fontun 1,5 px'lik çizgisine yakın.
    private const string SvgHead = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1.5\" stroke-linecap=\"round\" stroke-linejoin=\"round\">";

    private static readonly Dictionary<string, string> BuiltInSvgSource = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["bookmark"] = SvgHead + "<path d=\"M5.5 2.5h13v19.5l-6.5-4.75-6.5 4.75z\"/></svg>",
        ["bookmark-filled"] = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 24 24\" fill=\"currentColor\" stroke=\"currentColor\" stroke-width=\"1.5\" stroke-linejoin=\"round\"><path d=\"M5.5 2.5h13v19.5l-6.5-4.75-6.5 4.75z\"/></svg>",
        ["factory"] = SvgHead + "<path d=\"M2 21.5V11l5.75 3.5V11l5.75 3.5V11l5.75 3.5V2.5H22v19z\"/><path d=\"M6 18.25h2M11 18.25h2M16 18.25h2\"/></svg>",
        ["ruler"] = SvgHead + "<path d=\"M3.5 15.5 15.5 3.5l5 5-12 12z\"/><path d=\"M7.5 11.5 9.5 13.5M10.5 8.5l1.5 1.5M13.5 5.5l2 2\"/></svg>",
    };

    // RegisterSvg ile uygulama genelinde verilen SVG simgeleri; aynı adlı font glifini de geçer.
    private static readonly Dictionary<string, TwSvgIcon> RegisteredSvg = new Dictionary<string, TwSvgIcon>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Adds an SVG icon for every theme (Lucide, Heroicons, Tabler files work as they are), or replaces a font icon of the same
    /// name (<c>x</c>, <c>camera</c>) app-wide. Drawn in the text color where it is used. A theme's own
    /// <see cref="TwTheme.SetSvgIcon"/> still wins.
    /// </summary>
    public static void RegisterSvg(string name, string svg)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("The icon name cannot be empty.", nameof(name));
        var icon = TwSvgIcon.Parse(svg);
        lock (RegisteredSvg) RegisteredSvg[name] = icon;
    }

    private static float _weight = 1f;

    /// <summary>
    /// How bold every icon is drawn: 1 (default) as designed, up to 3. SVG icons scale their line width; font icons get an
    /// outline of the extra width (they cannot get thinner than the font). Use it when the Fluent icons look thin next to
    /// the application's own drawings.
    /// </summary>
    public static float Weight
    {
        get => _weight;
        set => _weight = Math.Max(0.25f, Math.Min(3f, value));
    }

    private static float _scale = 1f;

    /// <summary>The size of every icon relative to its box: 1 (default), 0.5 to 2. The icon stays centered.</summary>
    public static float Scale
    {
        get => _scale;
        set => _scale = Math.Max(0.5f, Math.Min(2f, value));
    }

    private static Dictionary<string, TwSvgIcon>? _builtInSvg;

    private static Dictionary<string, TwSvgIcon> BuiltInSvg
    {
        get
        {
            if (_builtInSvg is null)
            {
                var parsed = new Dictionary<string, TwSvgIcon>(StringComparer.OrdinalIgnoreCase);
                foreach (var pair in BuiltInSvgSource) parsed[pair.Key] = TwSvgIcon.Parse(pair.Value);
                _builtInSvg = parsed;
            }
            return _builtInSvg;
        }
    }

    // Yerleşik SVG simgesi; Register ile aynı adla verilen glif onu geçer.
    internal static bool TryGetBuiltInSvg(string name, out TwSvgIcon? icon)
    {
        lock (RegisteredSvg) if (RegisteredSvg.TryGetValue(name, out icon)) return true;
        icon = null;
        lock (Map) if (Map.ContainsKey(name)) return false;
        return BuiltInSvg.TryGetValue(name, out icon);
    }

    // RegisterSvg ile verilmiş mi (temanın glifini de geçer).
    internal static bool IsRegisteredSvg(string name)
    {
        lock (RegisteredSvg) return RegisteredSvg.ContainsKey(name);
    }

    public static void Register(string name, char glyph)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("İkon adı boş olamaz.", nameof(name));
        lock (Map) Map[name] = glyph;
    }

    public static bool TryGetGlyph(string name, out char glyph)
    {
        if (name.StartsWith("#", StringComparison.Ordinal)) return TryParseCodePoint(name.Substring(1), out glyph);
        lock (Map) return Map.TryGetValue(name, out glyph);
    }

    /// <summary>
    /// Whether <paramref name="name"/> draws an icon: a built-in or registered name, an icon of <see cref="TwTheme.Current"/>, or a code
    /// point (<c>#E710</c>). An empty name counts as known (no icon). An unknown name draws nothing; FormWind reports it
    /// through <see cref="TailwindProvider.StyleError"/> when the control is styled, and the FW003 analyzer warns about literals.
    /// </summary>
    public static bool IsKnown(string? name) => string.IsNullOrWhiteSpace(name) || TwTheme.Current.HasIcon(name);

    // Stillenen kontrolün bilinmeyen ikon adı (TwIcon, TwButton, TwChip); null = ikon yok ya da temada/tabloda var.
    internal static string? UnknownIconOf(System.Windows.Forms.Control control, TwTheme theme)
    {
        var name = control switch
        {
            TwIcon icon => icon.IconName,
            TwButton button => button.IconName,
            TwChip chip => chip.IconName,
            _ => null,
        };
        return string.IsNullOrWhiteSpace(name) || theme.HasIcon(name) ? null : name;
    }

    /// <summary>Parses a code point in the form "E710", "#E710" or "U+E710" (BMP only).</summary>
    public static bool TryParseCodePoint(string? value, out char glyph)
    {
        glyph = '\0';
        if (string.IsNullOrWhiteSpace(value)) return false;
        var hex = value!.Trim();
        if (hex.StartsWith("#", StringComparison.Ordinal)) hex = hex.Substring(1);
        else if (hex.StartsWith("U+", StringComparison.OrdinalIgnoreCase)) hex = hex.Substring(2);

        if (!int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var code) || code <= 0 || code > 0xFFFF)
            return false;
        glyph = (char)code;
        return true;
    }
}

/// <summary>Drop-down of icon names in the Properties window (free text can be typed too).</summary>
public sealed class TwIconNameConverter : StringConverter
{
    public override bool GetStandardValuesSupported(ITypeDescriptorContext? context) => true;

    public override bool GetStandardValuesExclusive(ITypeDescriptorContext? context) => false;

    public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext? context) =>
        new StandardValuesCollection(TwIcons.Names.ToArray());
}
