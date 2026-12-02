#if !NETFRAMEWORK
using System.Drawing;
using FormWind.Convert;
using Xunit;

namespace FormWind.Tests;

/// <summary>W3C design tokens (Figma Variables, Tokens Studio) imported into tw.config.json.</summary>
public class TokenImporterTests
{
    private const string Tokens = @"{
      ""color"": {
        ""$type"": ""color"",
        ""brand"": {
          ""500"": { ""$value"": ""#2563eb"" },
          ""600"": { ""$value"": { ""colorSpace"": ""srgb"", ""components"": [0.114, 0.306, 0.847], ""hex"": ""#1d4ed8"" } }
        },
        ""canvas"": { ""$value"": ""#f8fafc"" },
        ""overlay"": { ""$value"": ""#0f172a80"" },
        ""primary"": { ""$value"": ""{color.brand.500}"" }
      },
      ""radius"": { ""$type"": ""dimension"", ""card"": { ""$value"": ""10px"" }, ""default"": { ""$value"": { ""value"": 0.375, ""unit"": ""rem"" } } },
      ""spacing"": { ""$type"": ""dimension"", ""gutter"": { ""$value"": ""20px"" } },
      ""font-size"": { ""$type"": ""dimension"", ""Body"": { ""$value"": ""14px"" } },
      ""shadow"": {
        ""$type"": ""shadow"",
        ""card"": { ""$value"": [
          { ""color"": ""#00000014"", ""offsetX"": ""0px"", ""offsetY"": ""4px"", ""blur"": ""12px"", ""spread"": ""-2px"" },
          { ""color"": ""{color.overlay}"", ""offsetX"": ""0px"", ""offsetY"": ""1px"", ""blur"": ""2px"", ""spread"": ""0px"" }
        ] }
      },
      ""motion"": { ""fast"": { ""$type"": ""duration"", ""$value"": ""120ms"" } },
      ""misc"": { ""width"": { ""$type"": ""dimension"", ""$value"": ""300px"" } }
    }";

    [Fact]
    public void Imports_every_supported_section_and_loads_as_a_theme()
    {
        var result = TokenImporter.Import(Tokens);
        var theme = TwTheme.FromJson(TokenImporter.Merge(null, result));

        Assert.Equal(10, theme.Parse("rounded-card").Resolve(TwState.None).Radius);
        Assert.Equal(6, theme.Parse("rounded").Resolve(TwState.None).Radius);
        Assert.Equal(20, theme.Parse("p-gutter").Resolve(TwState.None).Padding.Left);
        Assert.Equal(14f, theme.Parse("text-body").Resolve(TwState.None).FontSizePx);
        Assert.Equal(2, TwShadowLayer.Resolve(theme.Parse("shadow-card").Resolve(TwState.None)).Length);
        Assert.True(theme.TryGetColor("brand", "600", out var brand600));
        Assert.Equal(ColorTranslator.FromHtml("#1d4ed8").ToArgb(), brand600.ToArgb());
    }

    [Fact]
    public void Aliases_resolve_to_the_target_value()
    {
        var theme = TwTheme.FromJson(TokenImporter.Merge(null, TokenImporter.Import(Tokens)));

        Assert.True(theme.TryGetColor("primary", "", out var primary));
        Assert.Equal(ColorTranslator.FromHtml("#2563eb").ToArgb(), primary.ToArgb());
    }

    [Fact]
    public void A_css_hex_with_alpha_keeps_its_alpha()
    {
        var theme = TwTheme.FromJson(TokenImporter.Merge(null, TokenImporter.Import(Tokens)));

        Assert.True(theme.TryGetColor("overlay", "", out var overlay));
        Assert.Equal(Color.FromArgb(128, 15, 23, 42).ToArgb(), overlay.ToArgb());
    }

    [Fact]
    public void Tokens_without_a_section_are_reported_not_dropped_silently()
    {
        var result = TokenImporter.Import(Tokens);

        Assert.Contains(result.Skipped, s => s.StartsWith("motion.fast:"));
        Assert.Contains(result.Skipped, s => s.StartsWith("misc.width:"));
    }

    [Fact]
    public void Merge_keeps_other_settings_and_adds_shades_to_existing_colors()
    {
        const string config = @"{
          // comment
          ""preset"": ""fluent"",
          ""colors"": { ""brand"": { ""50"": ""#eff6ff"" } },
          ""components"": { ""panel"": ""card"" }
        }";

        var merged = TwTheme.FromJson(TokenImporter.Merge(config, TokenImporter.Import(Tokens)));

        Assert.True(merged.TryGetColor("brand", "50", out _));
        Assert.True(merged.TryGetColor("brand", "500", out _));
        Assert.Equal("card", merged.GetComponent("panel"));
    }

    [Fact]
    public void Unresolved_aliases_and_inset_shadows_are_skipped_with_a_reason()
    {
        const string tokens = @"{
          ""color"": { ""$type"": ""color"", ""ghost"": { ""$value"": ""{color.missing}"" } },
          ""shadow"": { ""$type"": ""shadow"", ""inner"": { ""$value"": { ""color"": ""#000"", ""offsetX"": ""0"", ""offsetY"": ""1px"", ""blur"": ""2px"", ""inset"": true } } }
        }";

        var result = TokenImporter.Import(tokens);

        Assert.Equal(0, result.Count);
        Assert.Contains(result.Skipped, s => s.StartsWith("color.ghost:") && s.Contains("points to no token"));
        Assert.Contains(result.Skipped, s => s.StartsWith("shadow.inner:") && s.Contains("inset"));
    }

    [Fact]
    public void Invalid_json_is_a_format_error()
    {
        Assert.Throws<System.FormatException>(() => TokenImporter.Import("{ not json"));
        Assert.Throws<System.FormatException>(() => TokenImporter.Import("[]"));
    }
}
#endif
