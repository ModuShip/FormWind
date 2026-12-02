using System;
using System.Drawing;
using Xunit;

namespace FormWind.Tests;

/// <summary>Theme design tokens: borderRadius, fontSize, spacing and boxShadow in tw.config.json and the classes using them.</summary>
// UiCollection: one test replaces TwTheme.Current, which the other UI tests read.
[Collection(UiCollection.Name)]
public class DesignTokenTests
{
    private const string TokenTheme = @"{
        ""borderRadius"": { ""DEFAULT"": ""5px"", ""card"": 10, ""md"": ""0.5rem"" },
        ""fontSize"": { ""body"": ""14px"", ""title"": [""20px"", ""28px""] },
        ""spacing"": { ""gutter"": ""20px"", ""4"": 18 },
        ""boxShadow"": { ""card"": ""0 1px 2px rgb(0 0 0 / 0.06), 2px 4px 12px -2px #0000001a"", ""DEFAULT"": ""0 2px 4px black"" }
    }";

    private static TwTheme Theme() => TwTheme.FromJson(TokenTheme);

    private static TwStyle Style(TwTheme theme, string classes, TwState state = TwState.None) =>
        theme.Parse(classes).Resolve(state);

    [Fact]
    public void Radius_tokens_resolve_and_replace_built_in_sizes()
    {
        var theme = Theme();

        Assert.Equal(10, Style(theme, "rounded-card").Radius);
        Assert.Equal(5, Style(theme, "rounded").Radius);
        Assert.Equal(8, Style(theme, "rounded-md").Radius);
        Assert.Equal(8, Style(new TwTheme(), "rounded-lg").Radius);
        Assert.Equal(12, Style(theme, "rounded-[12px]").Radius);
    }

    [Fact]
    public void Font_size_tokens_resolve_and_the_line_height_of_the_array_form_is_ignored()
    {
        var theme = Theme();

        Assert.Equal(14f, Style(theme, "text-body").FontSizePx);
        Assert.Equal(20f, Style(theme, "text-title").FontSizePx);
        Assert.Equal(16f, Style(theme, "text-base").FontSizePx);
    }

    [Fact]
    public void A_color_with_the_same_name_wins_over_a_font_size_token()
    {
        var theme = Theme();
        theme.SetColor("body", Color.Red);

        var style = Style(theme, "text-body");

        Assert.Equal(Color.Red.ToArgb(), style.ForeColor?.ToArgb());
        Assert.Null(style.FontSizePx);
    }

    [Fact]
    public void Spacing_tokens_apply_to_every_spacing_and_size_class()
    {
        var theme = Theme();

        var style = Style(theme, "p-gutter mx-gutter gap-gutter w-gutter max-h-gutter");

        Assert.Equal(20, style.Padding.Left);
        Assert.Equal(20, style.Padding.Bottom);
        Assert.Equal(20, style.Margin.Left);
        Assert.Equal(20, style.GapX);
        Assert.Equal((TwLength?)TwLength.Pixels(20), style.Width);
        Assert.Equal(20, style.MaxHeight);
    }

    [Fact]
    public void A_numeric_spacing_token_replaces_that_step_of_the_scale()
    {
        var theme = Theme();

        Assert.Equal(18, Style(theme, "p-4").Padding.Top);
        Assert.Equal(12, Style(theme, "p-3").Padding.Top);
    }

    [Fact]
    public void Shadow_tokens_keep_their_layers_offsets_and_colors()
    {
        var style = Style(Theme(), "shadow-card");

        Assert.Equal(TwShadowSize.Custom, style.Shadow);
        var layers = TwShadowLayer.Resolve(style);
        Assert.Equal(2, layers.Length);
        Assert.Equal(new TwShadowLayer(0, 1, 2, 0, Color.FromArgb(15, 0, 0, 0)), layers[0]);
        Assert.Equal(new TwShadowLayer(2, 4, 12, -2, Color.FromArgb(26, 0, 0, 0)), layers[1]);
    }

    [Fact]
    public void The_default_shadow_token_replaces_the_bare_shadow_class()
    {
        var layers = TwShadowLayer.Resolve(Style(Theme(), "shadow"));

        Assert.Equal(new[] { new TwShadowLayer(0, 2, 4, 0, Color.FromArgb(255, 0, 0, 0)) }, layers);
    }

    [Fact]
    public void A_shadow_color_recolors_every_layer_of_a_token()
    {
        var layers = TwShadowLayer.Resolve(Style(Theme(), "shadow-card shadow-[#ff0000]/50"));

        Assert.All(layers, layer => Assert.Equal(Color.FromArgb(128, 255, 0, 0).ToArgb(), layer.Color.ToArgb()));
    }

    [Fact]
    public void A_later_preset_replaces_the_custom_layers_in_a_variant()
    {
        var theme = Theme();

        var hovered = Style(theme, "shadow-card hover:shadow-md", TwState.Hover);
        var resting = Style(theme, "shadow-card hover:shadow-md");

        Assert.Equal(TwShadowSize.Md, hovered.Shadow);
        Assert.Equal(TwShadowLayer.Preset(TwShadowSize.Md, null), TwShadowLayer.Resolve(hovered));
        Assert.Equal(TwShadowSize.Custom, resting.Shadow);
    }

    [Fact]
    public void A_horizontal_shadow_offset_widens_the_outset()
    {
        var theme = new TwTheme();
        theme.SetShadow("still", "0 0 4px #000");
        theme.SetShadow("moved", "10px 0 4px #000");

        var still = TwOutsetSpec.FromStyle(Style(theme, "shadow-still"), 1f);
        var moved = TwOutsetSpec.FromStyle(Style(theme, "shadow-moved"), 1f);

        Assert.Equal(still.Extent + 10, moved.Extent);
    }

    [Theory]
    [InlineData("rounded-unknown")]
    [InlineData("shadow-unknown")]
    [InlineData("p-unknown")]
    [InlineData("p-1.25")]
    [InlineData("w-auto")]
    [InlineData("text-unknown")]
    public void Undefined_tokens_and_old_unknown_values_stay_unknown(string classes)
    {
        Assert.Equal(new[] { classes }, Theme().Parse(classes).Unknown);
    }

    [Fact]
    public void Code_sets_tokens_like_the_theme_file()
    {
        var theme = new TwTheme();
        theme.SetRadius("pill", 999);
        theme.SetFontSize("caption", 11.5f);
        theme.SetSpacing("rail", 56);
        theme.SetShadow("float", "0 8px 24px rgba(15, 23, 42, 0.12)");

        var style = Style(theme, "rounded-pill text-caption w-rail shadow-float");

        Assert.Equal(999, style.Radius);
        Assert.Equal(11.5f, style.FontSizePx);
        Assert.Equal((TwLength?)TwLength.Pixels(56), style.Width);
        Assert.Equal(Color.FromArgb(31, 15, 23, 42).ToArgb(), TwShadowLayer.Resolve(style)[0].Color.ToArgb());
    }

    [Theory]
    [InlineData(@"{ ""borderRadius"": { ""card"": ""10em"" } }")]
    [InlineData(@"{ ""borderRadius"": { ""card"": -2 } }")]
    [InlineData(@"{ ""borderRadius"": [ 1, 2 ] }")]
    [InlineData(@"{ ""fontSize"": { ""body"": 0 } }")]
    [InlineData(@"{ ""spacing"": { ""Gutter"": 4 } }")]
    [InlineData(@"{ ""boxShadow"": { ""card"": ""inset 0 1px 2px #000"" } }")]
    [InlineData(@"{ ""boxShadow"": { ""card"": ""0 1px 2px nocolor"" } }")]
    [InlineData(@"{ ""boxShadow"": { ""card"": ""1px"" } }")]
    public void Invalid_token_values_are_rejected_with_a_format_exception(string json)
    {
        Assert.Throws<FormatException>(() => TwTheme.FromJson(json));
    }

    [Fact]
    public void Invalid_token_names_are_rejected_in_code()
    {
        var theme = new TwTheme();

        Assert.Throws<ArgumentException>(() => theme.SetRadius("Card", 4));
        Assert.Throws<ArgumentException>(() => theme.SetSpacing("a b", 4));
        Assert.Throws<ArgumentOutOfRangeException>(() => theme.SetFontSize("body", 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => theme.SetRadius("card", -1));
    }

    [Theory]
    [InlineData("#0000001a", 26, 0, 0, 0)]
    [InlineData("#f00", 255, 255, 0, 0)]
    [InlineData("#f008", 136, 255, 0, 0)]
    [InlineData("rgb(10 20 30 / 0.5)", 128, 10, 20, 30)]
    [InlineData("rgba(10, 20, 30, 25%)", 64, 10, 20, 30)]
    [InlineData("black", 255, 0, 0, 0)]
    public void Css_colors_are_read_with_the_alpha_last(string text, int a, int r, int g, int b)
    {
        Assert.True(TwCssValues.TryParseColor(text, out var color));
        Assert.Equal(Color.FromArgb(a, r, g, b).ToArgb(), color.ToArgb());
    }

    [Fact]
    public void Token_classes_are_suggested_and_merged_with_the_current_theme()
    {
        var previous = TwTheme.Current;
        try
        {
            TwTheme.Current = Theme();

            Assert.Equal("text-red-500 text-body", TwClassMerge.Merge("text-red-500 text-lg", "text-body"));
            Assert.Equal("shadow-card", TwClassMerge.Merge("shadow-md", "shadow-card"));
            Assert.Equal("rounded-card", TwSuggestions.For("rounded-crad", TwTheme.Current));
        }
        finally
        {
            TwTheme.Current = previous;
        }
    }

    [Fact]
    public void Preserve_layout_strips_font_size_tokens()
    {
        Assert.Equal("bg-white", TwLayoutClasses.Strip("bg-white text-body p-gutter", Theme()));
    }
}
