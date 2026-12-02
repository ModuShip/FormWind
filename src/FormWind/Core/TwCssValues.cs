using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text;

namespace FormWind;

/// <summary>
/// Reads the CSS value forms that design tokens and arbitrary classes use: lengths (<c>12px</c>, <c>0.75rem</c>), colors
/// (<c>#RRGGBBAA</c>, <c>rgb()</c>, <c>oklch()</c>) and <c>box-shadow</c> lists.
/// </summary>
internal static class TwCssValues
{
    private const float RemPixels = 16f;

    // Tailwind's shadow color when a layer does not name one: rgb(0 0 0 / 0.1).
    private static readonly Color DefaultShadowColor = Color.FromArgb(26, 0, 0, 0);

    /// <summary>A length in pixels: a bare number, <c>px</c> or <c>rem</c> (16 px).</summary>
    public static bool TryParseLength(string? text, out float pixels)
    {
        pixels = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var value = text!.Trim();
        float scale = 1f;
        if (value.EndsWith("rem", StringComparison.OrdinalIgnoreCase))
        {
            value = value.Substring(0, value.Length - 3);
            scale = RemPixels;
        }
        else if (value.EndsWith("px", StringComparison.OrdinalIgnoreCase))
        {
            value = value.Substring(0, value.Length - 2);
        }
        if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            || float.IsNaN(number) || float.IsInfinity(number))
            return false;
        pixels = number * scale;
        return true;
    }

    /// <summary>
    /// A CSS color: <c>#RGB</c>, <c>#RGBA</c>, <c>#RRGGBB</c>, <c>#RRGGBBAA</c> (alpha last, as in CSS), <c>rgb()</c>/<c>rgba()</c>
    /// with commas or spaces and an optional <c>/ alpha</c>, <c>oklch()</c> or a named color (<c>black</c>).
    /// </summary>
    public static bool TryParseColor(string? text, out Color color)
    {
        color = Color.Empty;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var value = text!.Trim();
        if (value.StartsWith("#", StringComparison.Ordinal)) return TryParseHex(value.Substring(1), out color);
        if (value.StartsWith("oklch", StringComparison.OrdinalIgnoreCase)) return TwOklch.TryParse(value, out color);
        if (value.StartsWith("rgb", StringComparison.OrdinalIgnoreCase)) return TryParseRgb(value, out color);
        if (!IsWord(value)) return false;
        var named = Color.FromName(value);
        if (!named.IsKnownColor) return false;
        color = Color.FromArgb(named.A, named.R, named.G, named.B);
        return true;
    }

    /// <summary>
    /// A <c>box-shadow</c> list: layers separated by commas, each <c>offset-x offset-y [blur [spread]] [color]</c>. The first
    /// layer is drawn on top. <c>none</c> is an empty list; <c>inset</c> shadows are not supported.
    /// </summary>
    /// <exception cref="FormatException">The value is not a supported shadow.</exception>
    public static TwShadowLayer[] ParseShadow(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) throw new FormatException("A shadow value cannot be empty.");
        var value = text!.Trim();
        if (string.Equals(value, "none", StringComparison.OrdinalIgnoreCase)) return Array.Empty<TwShadowLayer>();

        var layers = new List<TwShadowLayer>();
        foreach (var layer in SplitTopLevel(value, ','))
            layers.Add(ParseShadowLayer(layer));
        return layers.ToArray();
    }

    private static TwShadowLayer ParseShadowLayer(string text)
    {
        var lengths = new List<float>();
        Color? color = null;
        foreach (var part in SplitTopLevel(text, ' '))
        {
            if (string.Equals(part, "inset", StringComparison.OrdinalIgnoreCase))
                throw new FormatException($"Inset shadows are not supported: {text}");
            if (TryParseLength(part, out var length))
            {
                if (color.HasValue) throw new FormatException($"The color must come after the lengths in a shadow: {text}");
                lengths.Add(length);
                continue;
            }
            if (color.HasValue || !TryParseColor(part, out var parsed))
                throw new FormatException($"Invalid shadow value '{part}' in: {text}");
            color = parsed;
        }

        if (lengths.Count < 2 || lengths.Count > 4)
            throw new FormatException($"A shadow needs 2 to 4 lengths (offset-x offset-y [blur [spread]]): {text}");
        var blur = lengths.Count > 2 ? lengths[2] : 0f;
        if (blur < 0) throw new FormatException($"A shadow's blur cannot be negative: {text}");
        var spread = lengths.Count > 3 ? lengths[3] : 0f;
        return new TwShadowLayer(lengths[0], lengths[1], blur, spread, color ?? DefaultShadowColor);
    }

    // Splits on the separator outside parentheses, so "rgb(0, 0, 0)" stays one part; empty parts are dropped.
    internal static List<string> SplitTopLevel(string text, char separator)
    {
        var parts = new List<string>();
        var current = new StringBuilder();
        int depth = 0;
        foreach (var c in text)
        {
            if (c == '(') depth++;
            else if (c == ')') depth = Math.Max(0, depth - 1);

            bool split = depth == 0 && (c == separator || (separator == ' ' && char.IsWhiteSpace(c)));
            if (split)
            {
                AddPart(parts, current);
                continue;
            }
            current.Append(c);
        }
        AddPart(parts, current);
        return parts;
    }

    private static void AddPart(List<string> parts, StringBuilder current)
    {
        var part = current.ToString().Trim();
        if (part.Length > 0) parts.Add(part);
        current.Clear();
    }

    private static bool TryParseHex(string hex, out Color color)
    {
        color = Color.Empty;
        if (hex.Length is not (3 or 4 or 6 or 8)) return false;
        foreach (var c in hex)
            if (!Uri.IsHexDigit(c)) return false;

        if (hex.Length <= 4)
        {
            var expanded = new StringBuilder(hex.Length * 2);
            foreach (var c in hex) expanded.Append(c).Append(c);
            hex = expanded.ToString();
        }

        int Byte(int index) => int.Parse(hex.Substring(index, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        int alpha = hex.Length == 8 ? Byte(6) : 255;
        color = Color.FromArgb(alpha, Byte(0), Byte(2), Byte(4));
        return true;
    }

    private static bool TryParseRgb(string text, out Color color)
    {
        color = Color.Empty;
        int open = text.IndexOf('('), close = text.LastIndexOf(')');
        if (open < 0 || close < open) return false;

        var inner = text.Substring(open + 1, close - open - 1).Replace('/', ' ').Replace(',', ' ');
        var parts = inner.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length is not (3 or 4)) return false;

        var channels = new int[3];
        for (int i = 0; i < 3; i++)
        {
            if (!TryChannel(parts[i], 255, out var channel)) return false;
            channels[i] = channel;
        }
        int alpha = 255;
        if (parts.Length == 4 && !TryChannel(parts[3], 1, out alpha)) return false;
        color = Color.FromArgb(alpha, channels[0], channels[1], channels[2]);
        return true;
    }

    // A channel as a number on the given scale (255 for colors, 1 for alpha) or a percentage; returned as 0-255.
    private static bool TryChannel(string text, double scale, out int value)
    {
        value = 0;
        bool percent = text.EndsWith("%", StringComparison.Ordinal);
        var number = percent ? text.Substring(0, text.Length - 1) : text;
        if (!double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)) return false;
        double fraction = percent ? parsed / 100 : parsed / scale;
        value = (int)Math.Round(Math.Max(0, Math.Min(1, fraction)) * 255);
        return true;
    }

    private static bool IsWord(string text)
    {
        foreach (var c in text)
            if (!char.IsLetter(c)) return false;
        return true;
    }
}
