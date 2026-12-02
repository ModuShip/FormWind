using System;
using System.Drawing;
using System.Windows.Forms;
using Xunit;

namespace FormWind.Tests;

/// <summary>first:, last:, odd:, even: (place among the siblings) and open: (the control's drop-down is open).</summary>
[Collection(UiCollection.Name)]
public class StructuralVariantTests
{
    private static readonly Color Gray = ColorTranslator.FromHtml("#f3f4f6");
    private static readonly Color White = Color.White;

    private sealed class FakeDropDown : Control, ITwOpenable
    {
        private bool _open;
        private EventHandler? _openChanged;

        // Explicit: a public property on a control needs Designer serialization settings (WFO1000).
        bool ITwOpenable.IsOpen => _open;

        event EventHandler? ITwOpenable.OpenChanged
        {
            add => _openChanged += value;
            remove => _openChanged -= value;
        }

        public void SetOpen(bool open)
        {
            _open = open;
            _openChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    [Theory]
    [InlineData("first:bg-white")]
    [InlineData("last:border-b-0")]
    [InlineData("odd:bg-gray-100 even:bg-white")]
    [InlineData("open:ring-2")]
    [InlineData("dark:first:hover:bg-gray-800")]
    public void Structural_variants_are_recognized(string classes)
    {
        Assert.Empty(new TwTheme().Parse(classes).Unknown);
    }

    [Fact]
    public void Structural_variants_rank_after_dark_and_before_interaction()
    {
        var parsed = new TwTheme().Parse("hover:bg-red-500 first:bg-blue-500 dark:bg-black");

        Assert.Equal(ColorTranslator.FromHtml("#ef4444").ToArgb(), parsed.Resolve(TwState.First | TwState.Hover).BackColor?.ToArgb());
        Assert.Equal(ColorTranslator.FromHtml("#3b82f6").ToArgb(), parsed.Resolve(TwState.First | TwState.Dark).BackColor?.ToArgb());
    }

    [Fact]
    public void States_follow_the_controls_order()
    {
        using var panel = new Panel();
        var a = new Label();
        var b = new Label();
        var c = new Label();
        panel.Controls.AddRange(new Control[] { a, b, c });

        Assert.Equal(TwState.First | TwState.Odd, TwStructureStates.Of(a));
        Assert.Equal(TwState.Even, TwStructureStates.Of(b));
        Assert.Equal(TwState.Last | TwState.Odd, TwStructureStates.Of(c));
        Assert.Equal(TwState.None, TwStructureStates.Of(new Label()));
    }

    [Fact]
    public void Zebra_rows_restyle_when_a_sibling_is_added_or_removed()
    {
        using var form = new Form();
        using var provider = new TailwindProvider { Theme = new TwTheme() };
        var panel = new Panel { Parent = form };
        var rows = new Label[3];
        for (int i = 0; i < rows.Length; i++)
        {
            rows[i] = new Label { Parent = panel };
            provider.SetClasses(rows[i], "odd:bg-gray-100 even:bg-white");
        }

        Assert.Equal(Gray.ToArgb(), rows[0].BackColor.ToArgb());
        Assert.Equal(White.ToArgb(), rows[1].BackColor.ToArgb());

        panel.Controls.Remove(rows[0]);

        Assert.Equal(Gray.ToArgb(), rows[1].BackColor.ToArgb());
        Assert.Equal(White.ToArgb(), rows[2].BackColor.ToArgb());

        var header = new Label();
        panel.Controls.Add(header);
        provider.SetClasses(header, "odd:bg-gray-100 even:bg-white");

        Assert.Equal(Gray.ToArgb(), header.BackColor.ToArgb());
        rows[0].Dispose();
    }

    [Fact]
    public void Open_follows_the_drop_down()
    {
        using var form = new Form();
        using var provider = new TailwindProvider { Theme = new TwTheme() };
        var dropDown = new FakeDropDown { Parent = form };
        provider.SetClasses(dropDown, "bg-white open:bg-gray-100");

        dropDown.SetOpen(true);
        Assert.Equal(Gray.ToArgb(), dropDown.BackColor.ToArgb());

        dropDown.SetOpen(false);
        Assert.Equal(White.ToArgb(), dropDown.BackColor.ToArgb());
    }

    [Fact]
    public void Classes_without_structural_variants_watch_nothing()
    {
        using var form = new Form();
        using var provider = new TailwindProvider { Theme = new TwTheme() };
        var dropDown = new FakeDropDown { Parent = form };
        provider.SetClasses(dropDown, "bg-white open:bg-gray-100");
        provider.SetClasses(dropDown, "bg-white");

        dropDown.SetOpen(true);

        Assert.Equal(White.ToArgb(), dropDown.BackColor.ToArgb());
    }
}
