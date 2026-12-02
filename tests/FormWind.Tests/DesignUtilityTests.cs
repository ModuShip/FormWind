using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Xunit;

namespace FormWind.Tests;

/// <summary>
/// Utilities for carrying a custom design into classes: per-corner radius, border style, opacity, letter spacing, text
/// case and arbitrary shadows.
/// </summary>
[Collection(UiCollection.Name)]
public class DesignUtilityTests
{
    private readonly TwTheme _theme = new TwTheme();

    private TwStyle Style(string classes, TwState state = TwState.None) => _theme.Parse(classes).Resolve(state);

    [Fact]
    public void Corner_classes_set_their_corners_only()
    {
        var style = Style("rounded-lg rounded-t-none rounded-br-[20px]");

        Assert.Equal(8, style.Radius);
        Assert.Equal(0, style.RadiusTopLeft);
        Assert.Equal(0, style.RadiusTopRight);
        Assert.Equal(20, style.RadiusBottomRight);
        Assert.Null(style.RadiusBottomLeft);
        Assert.Equal(20, style.MaxCornerRadius);
    }

    [Fact]
    public void A_later_rounded_class_resets_every_corner()
    {
        Assert.Null(Style("rounded-t-none rounded-lg").RadiusTopLeft);
        Assert.Null(Style("rounded-t-none hover:rounded-lg", TwState.Hover).RadiusTopLeft);
        Assert.Equal(0, Style("rounded-t-none hover:rounded-lg").RadiusTopLeft);
    }

    [Fact]
    public void Chrome_carries_the_corners_and_paints_them()
    {
        var chrome = TwChrome.FromStyle(Style("rounded-t-xl border border-dashed"), 1f, Color.Gray);

        Assert.Equal(12f, chrome.Radius);
        Assert.Equal(new TwCorners(12, 12, 0, 0), chrome.Corners);
        Assert.Equal(TwBorderStyle.Dashed, chrome.BorderStyle);

        using var bitmap = new Bitmap(40, 40);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.Clear(Color.White);
            TwPainter.FillSurface(graphics, new Rectangle(0, 0, 40, 40), chrome, Color.Black);
        }
        // The rounded top left corner is cut, the square bottom left corner is filled.
        Assert.Equal(Color.White.ToArgb(), bitmap.GetPixel(0, 0).ToArgb());
        Assert.Equal(Color.Black.ToArgb(), bitmap.GetPixel(0, 39).ToArgb());
    }

    [Fact]
    public void A_uniform_chrome_keeps_the_old_shape()
    {
        var chrome = TwChrome.FromStyle(Style("rounded-lg border"), 1f, Color.Gray);

        Assert.True(chrome.Corners.IsUniform);
        Assert.Equal(TwChrome.FromStyle(Style("rounded-lg border"), 1f, Color.Gray), chrome);
        Assert.NotEqual(TwChrome.FromStyle(Style("rounded-lg border border-dotted"), 1f, Color.Gray), chrome);
    }

    [Theory]
    [InlineData("border-dashed", TwBorderStyle.Dashed)]
    [InlineData("border-dotted", TwBorderStyle.Dotted)]
    [InlineData("border-dashed border-solid", TwBorderStyle.Solid)]
    public void Border_style_classes(string classes, TwBorderStyle expected)
    {
        Assert.Equal(expected, Style(classes).BorderStyle);
    }

    [Theory]
    [InlineData("tracking-tight", -0.025f)]
    [InlineData("tracking-widest", 0.1f)]
    [InlineData("tracking-[0.08em]", 0.08f)]
    [InlineData("tracking-[-0.02em]", -0.02f)]
    public void Letter_spacing_is_kept_in_em(string classes, float expected)
    {
        Assert.Equal(expected, Style(classes).LetterSpacing);
    }

    [Theory]
    [InlineData("uppercase", TwTextTransform.Uppercase)]
    [InlineData("lowercase", TwTextTransform.Lowercase)]
    [InlineData("capitalize", TwTextTransform.Capitalize)]
    [InlineData("uppercase normal-case", TwTextTransform.None)]
    public void Text_transform_classes(string classes, TwTextTransform expected)
    {
        Assert.Equal(expected, Style(classes).TextTransform);
    }

    [Theory]
    [InlineData("en-US", "hello world-wide iPHONE", "Hello World-Wide IPHONE")]
    [InlineData("tr-TR", "iyi günler", "İyi Günler")]
    public void Capitalize_uppercases_the_first_letter_of_each_word_in_the_current_culture(string culture, string text, string expected)
    {
        var previous = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo(culture);
            Assert.Equal(expected, new TwTextStyle(0, TwTextTransform.Capitalize).Apply(text));
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = previous;
        }
    }

    [Theory]
    [InlineData("opacity-50", 0.5f)]
    [InlineData("opacity-0", 0f)]
    [InlineData("opacity-100", 1f)]
    public void Opacity_classes(string classes, float expected)
    {
        Assert.Equal(expected, Style(classes).Opacity);
    }

    [Theory]
    [InlineData("opacity-101")]
    [InlineData("tracking-[2px]")]
    [InlineData("rounded-x-lg")]
    [InlineData("shadow-[0_4px_wat]")]
    [InlineData("shadow-[inset_0_1px_2px_#000]")]
    public void Malformed_values_stay_unknown(string classes)
    {
        Assert.Equal(new[] { classes }, _theme.Parse(classes).Unknown);
    }

    [Fact]
    public void Arbitrary_shadows_read_css_with_underscores()
    {
        var style = Style("shadow-[0_4px_12px_-2px_rgb(15_23_42/0.12),1px_1px_0_#fff]");

        var layers = TwShadowLayer.Resolve(style);
        Assert.Equal(TwShadowSize.Custom, style.Shadow);
        Assert.Equal(2, layers.Length);
        Assert.Equal(new TwShadowLayer(0, 4, 12, -2, Color.FromArgb(31, 15, 23, 42)), layers[0]);
        Assert.Equal(new TwShadowLayer(1, 1, 0, 0, Color.White), layers[1]);
    }

    [Fact]
    public void Opacity_mixes_the_colors_toward_the_parent_and_fades_the_shadow()
    {
        using var parent = new Panel { BackColor = Color.White };
        using var child = new Label { Parent = parent };

        var flattened = TwOpacity.Flatten(child, Style("bg-black text-white opacity-50 shadow-md"));

        Assert.Equal(Color.FromArgb(255, 127, 127, 127).ToArgb(), flattened.BackColor?.ToArgb());
        Assert.Equal((byte)255, flattened.ForeColor!.Value.A);
        var faded = TwShadowLayer.Resolve(flattened);
        Assert.Equal(13, faded[0].Color.A);
    }

    [Fact]
    public void Opacity_keeps_a_transparent_background_and_skips_unset_colors()
    {
        using var child = new Label();

        var flattened = TwOpacity.Flatten(child, Style("bg-transparent opacity-40"));

        Assert.Equal((byte)0, flattened.BackColor!.Value.A);
        Assert.Null(flattened.ForeColor);
        var same = Style("bg-black");
        Assert.Same(same, TwOpacity.Flatten(child, same));
    }

    [Fact]
    public void Letter_spacing_widens_the_measured_text()
    {
        using var font = new Font("Segoe UI", 9f);

        var plain = TwText.Measure(null, "SAVE", font, TextFormatFlags.SingleLine, 0);
        var spaced = TwText.Measure(null, "SAVE", font, TextFormatFlags.SingleLine, 2f);
        var multiline = TwText.Measure(null, "SAVE\nNOW", font, TextFormatFlags.WordBreak, 2f);

        Assert.Equal(plain.Width + 6, spaced.Width);
        Assert.Equal(TextRenderer.MeasureText("SAVE\nNOW", font, Size.Empty, TextFormatFlags.WordBreak), multiline);
    }

    [Fact]
    public void A_button_sizes_itself_to_its_shown_text()
    {
        using var form = new Form();
        var provider = new TailwindProvider { Theme = _theme };
        using var button = new TwButton { Text = "save", AutoSize = true, Parent = form };
        provider.SetClasses(button, "px-4");
        var before = button.GetPreferredSize(Size.Empty).Width;

        provider.SetClasses(button, "px-4 uppercase tracking-widest");

        Assert.True(button.GetPreferredSize(Size.Empty).Width > before);
        provider.Dispose();
    }

    [Fact]
    public void Merge_groups_corners_border_style_and_case()
    {
        Assert.Equal("rounded-b-none rounded-t-lg", TwClassMerge.Merge("rounded-t-none rounded-b-none", "rounded-t-lg"));
        Assert.Equal("rounded-xl", TwClassMerge.Merge("rounded-t-none rounded-b-none", "rounded-xl"));
        Assert.Equal("border-red-500 border-dashed", TwClassMerge.Merge("border-red-500 border-dotted", "border-dashed"));
        Assert.Equal("lowercase", TwClassMerge.Merge("uppercase", "lowercase"));
    }

#if !NETFRAMEWORK
    [Theory]
    [InlineData("shadow-[0_4px_12px_#0001]", null)]
    [InlineData("rounded-t-[10px]", null)]
    [InlineData("tracking-[0.08em]", null)]
    [InlineData("tracking-[2px]", "letter spacing is given in em, as in 'tracking-[0.08em]'.")]
    public void The_analyzer_accepts_the_new_arbitrary_values(string token, string? problem)
    {
        Assert.Equal(problem, FormWind.Analyzers.MalformedClassAnalyzer.Problem(token));
    }
#endif
}
