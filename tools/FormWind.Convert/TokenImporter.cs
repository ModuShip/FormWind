using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace FormWind.Convert;

/// <summary>
/// Turns a W3C Design Tokens (DTCG) file — what Figma Variables exporters and Tokens Studio write — into the token sections
/// of <c>tw.config.json</c>: colors, borderRadius, fontSize, spacing and boxShadow. Groups nest; a token is an object with
/// <c>$value</c>, its type comes from <c>$type</c> on it or on a parent group, and <c>{group.token}</c> aliases are resolved.
/// Dimensions go to radius, font size or spacing by a word in their path (radius, font-size, spacing …); tokens that fit no
/// section are listed in <see cref="Result.Skipped"/>.
/// </summary>
public static class TokenImporter
{
    private const int MaxAliasDepth = 16;
    private static readonly Regex AliasRx = new Regex(@"^\{([^{}]+)\}$", RegexOptions.CultureInvariant);

    // Words that name a section; they are dropped from token names (color.brand.500 → brand-500).
    private static readonly HashSet<string> CategoryWords = new HashSet<string>(StringComparer.Ordinal)
    {
        "color", "colors", "palette", "radius", "radii", "borderradius", "rounded", "fontsize", "fontsizes", "spacing",
        "space", "size", "sizes", "shadow", "shadows", "boxshadow", "elevation", "typography", "font", "text", "dimension",
    };

    private static readonly string[] RadiusWords = { "radius", "radii", "borderradius", "rounded", "corner" };
    private static readonly string[] FontSizeWords = { "fontsize", "fontsizes", "textsize" };
    private static readonly string[] SpacingWords = { "spacing", "space", "gap", "size", "sizes", "padding", "margin", "inset" };

    /// <summary>The token sections and the tokens left out, with the reason.</summary>
    public sealed class Result
    {
        public JsonObject Colors { get; } = new JsonObject();
        public JsonObject BorderRadius { get; } = new JsonObject();
        public JsonObject FontSize { get; } = new JsonObject();
        public JsonObject Spacing { get; } = new JsonObject();
        public JsonObject BoxShadow { get; } = new JsonObject();
        public List<string> Skipped { get; } = new List<string>();

        public int Count => Colors.Sum(c => c.Value is JsonObject shades ? shades.Count : 1)
            + BorderRadius.Count + FontSize.Count + Spacing.Count + BoxShadow.Count;

        /// <summary>The sections that have tokens, keyed as in <c>tw.config.json</c>.</summary>
        public IEnumerable<KeyValuePair<string, JsonObject>> Sections()
        {
            if (Colors.Count > 0) yield return new("colors", Colors);
            if (BorderRadius.Count > 0) yield return new("borderRadius", BorderRadius);
            if (FontSize.Count > 0) yield return new("fontSize", FontSize);
            if (Spacing.Count > 0) yield return new("spacing", Spacing);
            if (BoxShadow.Count > 0) yield return new("boxShadow", BoxShadow);
        }
    }

    private sealed record Token(string Path, string[] Segments, string? Type, JsonElement Value);

    /// <exception cref="FormatException">The file is not valid JSON or not a token file.</exception>
    public static Result Import(string json)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        }
        catch (JsonException ex)
        {
            throw new FormatException($"Token file is not valid JSON: {ex.Message}", ex);
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                throw new FormatException("A token file must be a JSON object of groups and tokens.");

            var tokens = new Dictionary<string, Token>(StringComparer.Ordinal);
            Collect(document.RootElement, new List<string>(), null, tokens);

            var result = new Result();
            foreach (var token in tokens.Values)
                AddToken(token, tokens, result);
            return result;
        }
    }

    /// <summary>
    /// Merges the sections into a theme file's JSON (an empty object when <paramref name="config"/> is null): colors are added
    /// shade by shade, the other sections key by key; other settings stay. Comments in the file are not kept.
    /// </summary>
    public static string Merge(string? config, Result result)
    {
        var root = string.IsNullOrWhiteSpace(config)
            ? new JsonObject()
            : JsonNode.Parse(config!, documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }) as JsonObject
              ?? throw new FormatException("tw.config.json must be a JSON object.");

        foreach (var (key, section) in result.Sections())
        {
            if (root[key] is not JsonObject target)
            {
                target = new JsonObject();
                root[key] = target;
            }
            foreach (var entry in section)
            {
                if (key == "colors" && entry.Value is JsonObject shades && target[entry.Key] is JsonObject existing)
                {
                    foreach (var shade in shades) existing[shade.Key] = shade.Value?.DeepClone();
                }
                else
                {
                    target[entry.Key] = entry.Value?.DeepClone();
                }
            }
        }
        return root.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
    }

    private static void Collect(JsonElement group, List<string> path, string? inheritedType, Dictionary<string, Token> tokens)
    {
        var type = group.TryGetProperty("$type", out var ownType) && ownType.ValueKind == JsonValueKind.String
            ? ownType.GetString()
            : inheritedType;

        if (group.TryGetProperty("$value", out var value))
        {
            var key = string.Join(".", path);
            tokens[key] = new Token(key, path.ToArray(), type, value.Clone());
            return;
        }

        foreach (var property in group.EnumerateObject())
        {
            if (property.Name.StartsWith("$", StringComparison.Ordinal) || property.Value.ValueKind != JsonValueKind.Object) continue;
            path.Add(property.Name);
            Collect(property.Value, path, type, tokens);
            path.RemoveAt(path.Count - 1);
        }
    }

    private static void AddToken(Token token, Dictionary<string, Token> tokens, Result result)
    {
        JsonElement value;
        string? type;
        try
        {
            (value, type) = ResolveAlias(token, tokens);
        }
        catch (FormatException ex)
        {
            result.Skipped.Add($"{token.Path}: {ex.Message}");
            return;
        }

        try
        {
            switch (type)
            {
                case "color":
                    AddColor(token, Css.Color(value), result);
                    break;
                case "dimension":
                    AddDimension(token, Css.Dimension(value), result);
                    break;
                case "shadow":
                    Put(result.BoxShadow, token, Css.Shadow(value, tokens), result);
                    break;
                case "typography" when value.ValueKind == JsonValueKind.Object && value.TryGetProperty("fontSize", out var size):
                    Put(result.FontSize, token, JsonValue.Create(Css.Pixels(Css.Dimension(Resolve(size, tokens)))), result);
                    break;
                default:
                    result.Skipped.Add($"{token.Path}: type '{type ?? "(none)"}' has no tw.config.json section.");
                    break;
            }
        }
        catch (FormatException ex)
        {
            result.Skipped.Add($"{token.Path}: {ex.Message}");
        }
    }

    private static void AddColor(Token token, string color, Result result)
    {
        var words = NameWords(token.Segments);
        if (words.Count == 0)
        {
            result.Skipped.Add($"{token.Path}: no name left after the section words.");
            return;
        }

        // A numeric last word is a shade (brand.500 → colors.brand["500"]); color names cannot contain '-'.
        var last = words[words.Count - 1];
        bool shade = words.Count > 1 && last.All(char.IsDigit);
        var name = string.Concat(shade ? words.Take(words.Count - 1) : words);
        if (!char.IsLetter(name[0]))
        {
            result.Skipped.Add($"{token.Path}: a color name must start with a letter ('{name}').");
            return;
        }

        if (!shade)
        {
            result.Colors[name] = color;
            return;
        }
        if (result.Colors[name] is not JsonObject shades)
        {
            shades = new JsonObject();
            result.Colors[name] = shades;
        }
        shades[last] = color;
    }

    private static void AddDimension(Token token, float pixels, Result result)
    {
        var compact = token.Segments.Select(Compact).ToArray();
        JsonObject? section =
            compact.Any(s => RadiusWords.Contains(s)) ? result.BorderRadius
            : compact.Any(s => FontSizeWords.Contains(s)) ? result.FontSize
            : compact.Any(s => SpacingWords.Contains(s)) ? result.Spacing
            : null;
        if (section is null)
        {
            result.Skipped.Add($"{token.Path}: a dimension outside a radius, font size or spacing group.");
            return;
        }
        Put(section, token, JsonValue.Create(Css.Pixels(pixels)), result);
    }

    private static void Put(JsonObject section, Token token, JsonNode? value, Result result)
    {
        var name = TokenName(token.Segments);
        if (name is null)
        {
            result.Skipped.Add($"{token.Path}: no name left after the section words.");
            return;
        }
        section[name] = value;
    }

    // Words of the path without the section words, lowercase letters and digits: Color/Brand Primary/500 → brand, primary, 500.
    private static List<string> NameWords(IEnumerable<string> segments)
    {
        var words = new List<string>();
        foreach (var segment in segments)
        {
            if (CategoryWords.Contains(Compact(segment))) continue;
            foreach (Match word in Regex.Matches(SplitCamel(segment).ToLowerInvariant(), "[a-z0-9]+"))
                words.Add(word.Value);
        }
        return words;
    }

    // A theme token name: the words joined by '-' ("default" maps to DEFAULT); null when nothing is left.
    private static string? TokenName(IEnumerable<string> segments)
    {
        var words = NameWords(segments);
        if (words.Count == 0) return null;
        var name = string.Join("-", words);
        return name == "default" ? TwTheme.DefaultTokenName : name;
    }

    private static string Compact(string segment) => Regex.Replace(segment.ToLowerInvariant(), "[^a-z0-9]", "");

    private static string SplitCamel(string text) => Regex.Replace(text, "(?<=[a-z0-9])(?=[A-Z])", " ");

    private static (JsonElement Value, string? Type) ResolveAlias(Token token, Dictionary<string, Token> tokens)
    {
        var current = token;
        for (int depth = 0; depth < MaxAliasDepth; depth++)
        {
            if (current.Value.ValueKind != JsonValueKind.String || AliasRx.Match(current.Value.GetString()!) is not { Success: true } alias)
                return (current.Value, token.Type ?? current.Type);
            if (!tokens.TryGetValue(alias.Groups[1].Value, out var target))
                throw new FormatException($"alias {current.Value.GetString()} points to no token.");
            current = target;
        }
        throw new FormatException("aliases nest too deep (a cycle?).");
    }

    // A value inside a composite token (a shadow's color, a typography's font size) may be an alias too.
    private static JsonElement Resolve(JsonElement value, Dictionary<string, Token> tokens)
    {
        for (int depth = 0; depth < MaxAliasDepth; depth++)
        {
            if (value.ValueKind != JsonValueKind.String || AliasRx.Match(value.GetString()!) is not { Success: true } alias) return value;
            if (!tokens.TryGetValue(alias.Groups[1].Value, out var target))
                throw new FormatException($"alias {value.GetString()} points to no token.");
            value = target.Value;
        }
        throw new FormatException("aliases nest too deep (a cycle?).");
    }

    /// <summary>DTCG values written as the CSS FormWind's theme file reads.</summary>
    private static class Css
    {
        // A color: a string (#hex, rgb(), oklch()) or the 2025 object form { colorSpace, components, alpha, hex }.
        public static string Color(JsonElement value)
        {
            if (value.ValueKind == JsonValueKind.String) return CheckColor(value.GetString()!);
            if (value.ValueKind != JsonValueKind.Object) throw new FormatException($"unsupported color value {value}.");

            double alpha = value.TryGetProperty("alpha", out var a) && a.ValueKind == JsonValueKind.Number ? a.GetDouble() : 1;
            if (value.TryGetProperty("hex", out var hex) && hex.ValueKind == JsonValueKind.String)
                return WithAlpha(CheckColor(hex.GetString()!), alpha);

            var space = value.TryGetProperty("colorSpace", out var s) ? s.GetString() : null;
            if (space != "srgb" || !value.TryGetProperty("components", out var components) || components.GetArrayLength() != 3)
                throw new FormatException($"only sRGB colors (or a hex fallback) are supported, not '{space}'.");
            var channels = components.EnumerateArray().Select(c => (int)Math.Round(Math.Max(0, Math.Min(1, c.GetDouble())) * 255)).ToArray();
            return WithAlpha($"#{channels[0]:x2}{channels[1]:x2}{channels[2]:x2}", alpha);
        }

        // A dimension in pixels: "4px", "0.25rem", a number, or the 2025 object form { value, unit }.
        public static float Dimension(JsonElement value)
        {
            if (value.ValueKind == JsonValueKind.Number) return value.GetSingle();
            if (value.ValueKind == JsonValueKind.String && TwCssLength(value.GetString()!, out var pixels)) return pixels;
            if (value.ValueKind == JsonValueKind.Object && value.TryGetProperty("value", out var number) && number.ValueKind == JsonValueKind.Number)
            {
                var unit = value.TryGetProperty("unit", out var u) ? u.GetString() : "px";
                return unit switch
                {
                    "px" => number.GetSingle(),
                    "rem" => number.GetSingle() * 16,
                    _ => throw new FormatException($"unsupported unit '{unit}' (px or rem)."),
                };
            }
            throw new FormatException($"unsupported dimension value {value}.");
        }

        // A shadow: one { color, offsetX, offsetY, blur, spread, inset } or an array of them, as a CSS box-shadow list.
        public static JsonNode Shadow(JsonElement value, Dictionary<string, Token> tokens)
        {
            var layers = value.ValueKind == JsonValueKind.Array ? value.EnumerateArray().ToList() : new List<JsonElement> { value };
            var css = new List<string>();
            foreach (var layer in layers.Select(l => Resolve(l, tokens)))
            {
                if (layer.ValueKind != JsonValueKind.Object) throw new FormatException($"unsupported shadow layer {layer}.");
                if (layer.TryGetProperty("inset", out var inset) && inset.ValueKind == JsonValueKind.True)
                    throw new FormatException("inset shadows are not supported.");
                string Length(string name) =>
                    layer.TryGetProperty(name, out var length) ? Px(Dimension(Resolve(length, tokens))) : "0";
                var color = layer.TryGetProperty("color", out var c) ? Color(Resolve(c, tokens)) : "rgb(0 0 0 / 0.1)";
                css.Add($"{Length("offsetX")} {Length("offsetY")} {Length("blur")} {Length("spread")} {color}");
            }
            return JsonValue.Create(string.Join(", ", css))!;
        }

        public static float Pixels(float value) => (float)Math.Round(value, 2);

        private static string Px(float pixels) => pixels == 0 ? "0" : Pixels(pixels).ToString(CultureInfo.InvariantCulture) + "px";

        private static bool TwCssLength(string text, out float pixels)
        {
            pixels = 0;
            var value = text.Trim();
            float scale = 1;
            if (value.EndsWith("rem", StringComparison.OrdinalIgnoreCase)) { value = value[..^3]; scale = 16; }
            else if (value.EndsWith("px", StringComparison.OrdinalIgnoreCase)) value = value[..^2];
            if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)) return false;
            pixels = number * scale;
            return true;
        }

        private static readonly Regex HexRx = new Regex("^#(?:[0-9a-fA-F]{3,4}|[0-9a-fA-F]{6}|[0-9a-fA-F]{8})$", RegexOptions.CultureInvariant);

        // A color the theme file reads the same way. Hex with alpha is CSS #RRGGBBAA here, while the theme file reads 8 hex
        // digits as #AARRGGBB, so colors with alpha are written as rgb(); the theme check turns an unreadable one into a
        // skipped token.
        private static string CheckColor(string color)
        {
            var text = color.Trim();
            if (HexRx.IsMatch(text) && (text.Length == 5 || text.Length == 9))
            {
                var hex = text.Length == 5 ? string.Concat(text.Skip(1).Select(c => new string(c, 2))) : text.Substring(1);
                int Byte(int index) => int.Parse(hex.Substring(index, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                text = Rgb(Byte(0), Byte(2), Byte(4), Byte(6) / 255.0);
            }
            try
            {
                new TwTheme().SetColor("probe", text, text);
                return text;
            }
            catch (FormatException)
            {
                throw new FormatException($"unsupported color '{color}'.");
            }
        }

        private static string WithAlpha(string color, double alpha)
        {
            // A hex that already carried alpha came back as rgb(); its own alpha wins.
            if (alpha >= 1 || !color.StartsWith("#", StringComparison.Ordinal)) return color;
            var opaque = System.Drawing.ColorTranslator.FromHtml(color);
            return Rgb(opaque.R, opaque.G, opaque.B, alpha);
        }

        private static string Rgb(int r, int g, int b, double alpha)
        {
            if (alpha >= 1) return $"#{r:x2}{g:x2}{b:x2}";
            var a = Math.Round(Math.Max(0, alpha), 3).ToString(CultureInfo.InvariantCulture);
            return $"rgb({r} {g} {b} / {a})";
        }
    }
}
