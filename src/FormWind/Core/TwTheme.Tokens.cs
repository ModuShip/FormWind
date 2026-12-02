using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace FormWind;

// Design tokens: named radius, font size, spacing and shadow values that classes refer to (rounded-card, text-body,
// p-gutter, shadow-card). A token with the name of a built-in value (md, lg …) replaces it; DEFAULT is the value of the
// bare class (rounded, shadow).
public sealed partial class TwTheme
{
    /// <summary>The token name used by the bare class: <c>rounded</c>, <c>shadow</c>.</summary>
    public const string DefaultTokenName = "DEFAULT";

    // Lowercase words joined by '-' or '.': card, card-lg, 1.5. Matches what a class can carry after its prefix.
    private static readonly Regex TokenNameRx = new Regex(@"^[a-z0-9]+(?:[.-][a-z0-9]+)*$", RegexOptions.CultureInvariant);

    private readonly Dictionary<string, int> _radii = new Dictionary<string, int>(StringComparer.Ordinal);
    private readonly Dictionary<string, float> _fontSizes = new Dictionary<string, float>(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _spacing = new Dictionary<string, int>(StringComparer.Ordinal);
    private readonly Dictionary<string, TwShadowLayer[]> _shadows = new Dictionary<string, TwShadowLayer[]>(StringComparer.Ordinal);

    /// <summary>Sets a corner radius token: <c>rounded-{name}</c> (and <c>rounded</c> for <see cref="DefaultTokenName"/>).</summary>
    /// <exception cref="ArgumentException">The name is not a valid token name.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="pixels"/> is negative.</exception>
    public void SetRadius(string name, int pixels)
    {
        ValidateTokenName(name);
        if (pixels < 0) throw new ArgumentOutOfRangeException(nameof(pixels), "A radius cannot be negative.");
        _radii[name] = pixels;
        _cache.Clear();
    }

    public bool TryGetRadius(string name, out int pixels) => _radii.TryGetValue(name ?? "", out pixels);

    /// <summary>Sets a font size token: <c>text-{name}</c>. A theme color with the same name wins over it.</summary>
    /// <exception cref="ArgumentException">The name is not a valid token name.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="pixels"/> is not positive.</exception>
    public void SetFontSize(string name, float pixels)
    {
        ValidateTokenName(name);
        if (!(pixels > 0) || float.IsInfinity(pixels))
            throw new ArgumentOutOfRangeException(nameof(pixels), "A font size must be a positive number.");
        _fontSizes[name] = pixels;
        _cache.Clear();
    }

    public bool TryGetFontSize(string name, out float pixels) => _fontSizes.TryGetValue(name ?? "", out pixels);

    /// <summary>
    /// Sets a spacing token used by every spacing and size class: <c>p-{name}</c>, <c>m-{name}</c>, <c>gap-{name}</c>,
    /// <c>w-{name}</c>, <c>basis-{name}</c> … A numeric name (<c>4</c>) replaces that step of the scale.
    /// </summary>
    /// <exception cref="ArgumentException">The name is not a valid token name.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="pixels"/> is negative.</exception>
    public void SetSpacing(string name, int pixels)
    {
        ValidateTokenName(name);
        if (pixels < 0) throw new ArgumentOutOfRangeException(nameof(pixels), "A spacing value cannot be negative.");
        _spacing[name] = pixels;
        _cache.Clear();
    }

    public bool TryGetSpacing(string name, out int pixels) => _spacing.TryGetValue(name ?? "", out pixels);

    /// <summary>
    /// Sets a shadow token from a CSS <c>box-shadow</c> value: <c>shadow-{name}</c>. Layers are separated by commas, each
    /// <c>offset-x offset-y [blur [spread]] [color]</c>; colors are <c>#RRGGBB[AA]</c>, <c>rgb()</c> or <c>oklch()</c>, and a
    /// layer without a color uses <c>rgb(0 0 0 / 0.1)</c>. <c>shadow-{color}</c> still recolors the layers.
    /// <code>theme.SetShadow("card", "0 1px 2px rgb(0 0 0 / 0.06), 0 4px 12px -2px rgb(0 0 0 / 0.08)");</code>
    /// </summary>
    /// <exception cref="ArgumentException">The name is not a valid token name.</exception>
    /// <exception cref="FormatException">The value is not a supported shadow (inset shadows are not supported).</exception>
    public void SetShadow(string name, string value)
    {
        ValidateTokenName(name);
        _shadows[name] = TwCssValues.ParseShadow(value);
        _cache.Clear();
    }

    internal bool TryGetShadow(string name, out TwShadowLayer[] layers) => _shadows.TryGetValue(name ?? "", out layers!);

    internal IEnumerable<string> RadiusTokens => _radii.Keys;
    internal IEnumerable<string> FontSizeTokens => _fontSizes.Keys;
    internal IEnumerable<string> SpacingTokens => _spacing.Keys;
    internal IEnumerable<string> ShadowTokens => _shadows.Keys;

    private static void ValidateTokenName(string name)
    {
        if (name == DefaultTokenName) return;
        if (name is null || !TokenNameRx.IsMatch(name))
            throw new ArgumentException(
                $"Invalid token name '{name}': use lowercase letters and digits joined by '-' or '.' (card, card-lg, 1.5), or {DefaultTokenName}.",
                nameof(name));
    }

    // "borderRadius", "fontSize", "spacing", "boxShadow": the keys of Tailwind's theme, so its values can be copied over.
    private void ApplyTokenJson(JsonElement root)
    {
        if (root.TryGetProperty("borderRadius", out var radii))
        {
            foreach (var entry in Entries(radii, "borderRadius"))
                SetRadius(entry.Name, NonNegativePixels(entry.Value, "borderRadius." + entry.Name));
        }

        if (root.TryGetProperty("fontSize", out var fontSizes))
        {
            foreach (var entry in Entries(fontSizes, "fontSize"))
            {
                // Tailwind's [size, lineHeight] form: the line height is not used (line heights are not applied yet).
                var value = entry.Value.ValueKind == JsonValueKind.Array && entry.Value.GetArrayLength() > 0
                    ? entry.Value[0]
                    : entry.Value;
                var pixels = Length(value, "fontSize." + entry.Name);
                if (pixels <= 0) throw new FormatException($"tw.config.json: 'fontSize.{entry.Name}' must be positive.");
                SetFontSize(entry.Name, pixels);
            }
        }

        if (root.TryGetProperty("spacing", out var spacing))
        {
            foreach (var entry in Entries(spacing, "spacing"))
                SetSpacing(entry.Name, NonNegativePixels(entry.Value, "spacing." + entry.Name));
        }

        if (root.TryGetProperty("boxShadow", out var shadows))
        {
            foreach (var entry in Entries(shadows, "boxShadow"))
            {
                try
                {
                    SetShadow(entry.Name, entry.Value.GetString() ?? "");
                }
                catch (FormatException ex)
                {
                    throw new FormatException($"tw.config.json: invalid 'boxShadow.{entry.Name}': {ex.Message}", ex);
                }
            }
        }
    }

    private static IEnumerable<JsonProperty> Entries(JsonElement element, string key)
    {
        if (element.ValueKind != JsonValueKind.Object)
            throw new FormatException($"tw.config.json: '{key}' must be an object of name/value pairs.");
        foreach (var entry in element.EnumerateObject())
        {
            if (entry.Name != DefaultTokenName && !TokenNameRx.IsMatch(entry.Name))
                throw new FormatException($"tw.config.json: invalid token name '{key}.{entry.Name}' (lowercase letters and digits joined by '-' or '.').");
            yield return entry;
        }
    }

    // A number (pixels) or a string with px or rem.
    private static float Length(JsonElement value, string key)
    {
        if (value.ValueKind == JsonValueKind.Number && value.TryGetSingle(out var number) && !float.IsInfinity(number)) return number;
        if (value.ValueKind == JsonValueKind.String && TwCssValues.TryParseLength(value.GetString(), out var pixels)) return pixels;
        throw new FormatException($"tw.config.json: invalid length for '{key}': {value} (a number, \"12px\" or \"0.75rem\").");
    }

    private static int NonNegativePixels(JsonElement value, string key)
    {
        var pixels = Length(value, key);
        if (pixels < 0 || pixels > int.MaxValue) throw new FormatException($"tw.config.json: '{key}' must be zero or a positive length.");
        return (int)Math.Round(pixels, MidpointRounding.AwayFromZero);
    }
}
