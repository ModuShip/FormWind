using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using FormWind.Tests.Performance;
using Xunit;

namespace FormWind.Tests;

/// <summary>
/// The 0.2.0 update report, behavior fixes: a tab strip without a selection and with a minimum size, text box height, field
/// layout after late classes, automatic theme opt-out, grid selection colors and the DPI helpers.
/// </summary>
[Collection(UiCollection.Name)]
public class UpdateReportFixTests
{
    private static Form OffScreenForm(int width = 400, int height = 240) => new Form
    {
        ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-3000, -3000), ClientSize = new Size(width, height),
    };

    private static void Pump()
    {
        for (int i = 0; i < 3; i++) Application.DoEvents();
    }

    // ---- H2: MinimumSize of an auto-sized strip ----

    [Fact]
    public void Preferred_size_of_a_tab_strip_respects_its_minimum_size() => Sta.Run(() =>
    {
        using var strip = new TwTabStrip { AutoSize = true, MinimumSize = new Size(500, 60) };
        strip.Tabs.Add("A");

        var size = strip.GetPreferredSize(Size.Empty);

        Assert.Equal(new Size(500, 60), size);
    });

    [Fact]
    public void Preferred_size_of_a_tab_strip_respects_its_maximum_size() => Sta.Run(() =>
    {
        using var strip = new TwTabStrip { AutoSize = true, MaximumSize = new Size(20, 0) };
        strip.Tabs.Add("A long tab title");

        Assert.Equal(20, strip.GetPreferredSize(Size.Empty).Width);
    });

    // ---- H3: h-* and vertical centering of the single-line text box ----

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Height_class_of_a_text_box_survives_font_and_handle_changes(bool classesAfterShow) => Sta.Run(() =>
    {
        using var provider = new TailwindProvider();
        using var form = OffScreenForm();
        var box = new TwTextBox { Text = "Metin", Location = new Point(10, 10), Width = 200 };
        form.Controls.Add(box);
        if (!classesAfterShow) provider.SetClasses(box, "input h-[48px] text-sm");
        form.Show();
        Pump();
        if (classesAfterShow) provider.SetClasses(box, "input h-[48px] text-sm");
        Pump();
        int expected = TwDpi.Scale(box, 48);
        Assert.Equal(expected, box.Height);

        box.Font = new Font(box.Font.FontFamily, box.Font.Size + 1);
        Pump();

        Assert.Equal(expected, box.Height);
    });

    [Fact]
    public void Text_of_a_single_line_text_box_is_centered_vertically() => Sta.Run(() =>
    {
        using var provider = new TailwindProvider();
        using var form = OffScreenForm();
        var box = new TwTextBox { Text = "Metin", Width = 200 };
        form.Controls.Add(box);
        provider.SetClasses(box, "input h-[60px]");
        form.Show();
        Pump();

        var inner = box.InnerTextBox.Bounds;

        Assert.InRange(Math.Abs(inner.Top - (box.ClientSize.Height - inner.Bottom)), 0, 1);
    });

    [Fact]
    public void Removing_the_height_class_returns_to_the_text_height() => Sta.Run(() =>
    {
        using var provider = new TailwindProvider();
        using var form = OffScreenForm();
        var box = new TwTextBox { Width = 200 };
        form.Controls.Add(box);
        form.Show();
        provider.SetClasses(box, "p-1");
        Pump();
        int natural = box.Height;

        provider.SetClasses(box, "p-1 h-[60px]");
        Pump();
        Assert.Equal(TwDpi.Scale(box, 60), box.Height);
        provider.SetClasses(box, "p-1");
        Pump();

        Assert.Equal(natural, box.Height);
    });

    [Fact]
    public void Multiline_text_box_fills_the_padding_area() => Sta.Run(() =>
    {
        using var form = OffScreenForm();
        var box = new TwTextBox { Multiline = true, Size = new Size(200, 120) };
        form.Controls.Add(box);
        form.Show();
        Pump();

        Assert.Equal(box.DisplayRectangle, box.InnerTextBox.Bounds);
    });

    // ---- H1: a strip without a selection ----

    private static TwTabStrip Strip(bool allowNoSelection)
    {
        var strip = new TwTabStrip { AllowNoSelection = allowNoSelection, Size = new Size(300, 40) };
        strip.Tabs.AddRange(new[] { "Bir", "İki", "Üç" });
        return strip;
    }

    [Fact]
    public void Tab_strip_accepts_minus_one_only_with_AllowNoSelection() => Sta.Run(() =>
    {
        using var strict = Strip(false);
        using var free = Strip(true);
        var seen = new List<int>();
        free.SelectedIndexChanged += (_, _) => seen.Add(free.SelectedIndex);

        strict.SelectedIndex = -1;
        free.SelectedIndex = -1;
        free.SelectedIndex = -5;
        free.SelectedIndex = 2;

        Assert.Equal(0, strict.SelectedIndex);
        Assert.Equal(new[] { -1, 2 }, seen);
    });

    [Fact]
    public void No_selection_can_be_set_before_the_tabs_and_ends_when_it_is_not_allowed() => Sta.Run(() =>
    {
        using var strip = new TwTabStrip { AllowNoSelection = true, SelectedIndex = -1 };
        strip.Tabs.AddRange(new[] { "Bir", "İki" });
        Assert.Equal(-1, strip.SelectedIndex);

        strip.AllowNoSelection = false;

        Assert.Equal(0, strip.SelectedIndex);
    });

    [Theory]
    [InlineData(TwTabVariant.Underline)]
    [InlineData(TwTabVariant.Pills)]
    [InlineData(TwTabVariant.Segmented)]
    public void Unselected_strip_draws_every_tab_alike(TwTabVariant variant) => Sta.Run(() =>
    {
        using var provider = new TailwindProvider();
        using var form = OffScreenForm();
        var strip = Strip(true);
        strip.Variant = variant;
        form.Controls.Add(strip);
        provider.SetClasses(strip, "text-black selected:text-[#ff0000] selected:border-[#ff0000] selected:bg-[#ff0000]");
        form.Show();
        Pump();

        int Red()
        {
            using var picture = new Bitmap(strip.Width, strip.Height);
            strip.DrawToBitmap(picture, strip.ClientRectangle);
            int count = 0;
            for (int x = 0; x < picture.Width; x++)
                for (int y = 0; y < picture.Height; y++)
                {
                    var c = picture.GetPixel(x, y);
                    if (c.R > 200 && c.G < 60 && c.B < 60) count++;
                }
            return count;
        }

        Assert.True(Red() > 0);
        strip.SelectedIndex = -1;
        Assert.Equal(0, Red());
    });

    [Fact]
    public void Tab_control_goes_to_the_first_or_last_page_from_no_selection() => Sta.Run(() =>
    {
        using var form = OffScreenForm();
        var tabs = new TwTabControl { Size = new Size(300, 200) };
        tabs.Strip.AllowNoSelection = true;
        tabs.AddPage("Bir");
        tabs.AddPage("İki");
        form.Controls.Add(tabs);
        form.Show();

        tabs.SelectedIndex = -1;
        Assert.Null(tabs.SelectedTab);
        Assert.DoesNotContain(tabs.TabPages, p => p.Visible);
        tabs.AddPage("Üç");
        Assert.Equal(-1, tabs.SelectedIndex);
    });

    // ---- H6, A4: automatic theme per form ----

    private sealed class SelfStyledForm : Form
    {
        public readonly TailwindProvider Provider = new TailwindProvider();

        protected override void Dispose(bool disposing)
        {
            if (disposing) Provider.Dispose();
            base.Dispose(disposing);
        }
    }

    [Fact]
    public void Only_a_provider_in_use_keeps_the_automatic_theme_away() => Sta.Run(() =>
    {
        using var unused = new SelfStyledForm();
        using var container = new SelfStyledForm();
        using var classes = new SelfStyledForm();
        container.Provider.ContainerControl = container;
        classes.Provider.SetClasses(classes, "bg-white");

        Assert.False(TwAutoTheme.HasOwnProvider(unused));
        Assert.True(TwAutoTheme.HasOwnProvider(container));
        Assert.True(TwAutoTheme.HasOwnProvider(classes));
    });

    [Fact]
    public void Exclude_and_Include_decide_for_one_form() => Sta.Run(() =>
    {
        var filter = TwAutoTheme.Filter;
        TwAutoTheme.Install();
        try
        {
            using var excluded = OffScreenForm();
            using var filtered = OffScreenForm();
            TwAutoTheme.Exclude(excluded);
            TwAutoTheme.Include(filtered);
            TwAutoTheme.Filter = _ => false;
            excluded.Show();
            filtered.Show();
            Assert.Null(TwAutoTheme.GetProvider(excluded));
            Assert.NotNull(TwAutoTheme.GetProvider(filtered));

            var styled = filtered.BackColor;
            TwAutoTheme.Exclude(filtered);
            Assert.Null(TwAutoTheme.GetProvider(filtered));
            Assert.Equal(SystemColors.Control.ToArgb(), filtered.BackColor.ToArgb());
            TwAutoTheme.Include(filtered);
            Assert.NotNull(TwAutoTheme.GetProvider(filtered));
            Assert.Equal(styled.ToArgb(), filtered.BackColor.ToArgb());
        }
        finally
        {
            TwAutoTheme.Filter = filter;
            TwAutoTheme.Uninstall();
        }
    });

    // ---- H9: selection colors ----

    [Fact]
    public void Selection_colors_follow_the_grid_classes() => Sta.Run(() =>
    {
        using var provider = new TailwindProvider();
        using var form = OffScreenForm();
        var grid = new DataGridView();
        form.Controls.Add(grid);
        Assert.Equal(SystemColors.Highlight.ToArgb(), TwGrid.GetSelectionColor(grid).ToArgb());

        provider.SetClasses(grid, "selected:bg-[#112233] selected:text-[#ddeeff]");
        Assert.Equal(ColorTranslator.FromHtml("#112233").ToArgb(), TwGrid.GetSelectionColor(grid).ToArgb());
        Assert.Equal(ColorTranslator.FromHtml("#ddeeff").ToArgb(), TwGrid.GetSelectionForeColor(grid).ToArgb());

        grid.RowsDefaultCellStyle.SelectionBackColor = Color.Red;
        Assert.Equal(Color.Red.ToArgb(), TwGrid.GetSelectionColor(grid).ToArgb());
    });

    // ---- P4, P5: DPI helpers ----

    [Fact]
    public void Scale_without_a_control_follows_the_simulated_dpi() => Sta.Run(() =>
    {
        int changes = 0;
        EventHandler count = (_, _) => changes++;
        TwDpi.Changed += count;
        try
        {
            using (TwDpi.Simulate(144))
            {
                Assert.Equal(1.5f, TwDpi.Factor);
                Assert.Equal(12, TwDpi.Scale(8));
                Assert.Equal(1, changes);
            }
            Assert.Equal(2, changes);
            Assert.Equal(TwDpi.SystemDpi / 96f, TwDpi.Factor);
        }
        finally
        {
            TwDpi.Changed -= count;
        }
    });

    // ---- H7: a field styled after Load ----

    [Theory]
    [InlineData(true, DockStyle.None)]
    [InlineData(true, DockStyle.Top)]
    [InlineData(false, DockStyle.None)]
    public void Automatically_styled_field_is_laid_out(bool autoSize, DockStyle dock) => Sta.Run(() =>
    {
        using var provider = new TailwindProvider();
        using var form = OffScreenForm();
        var fields = new Control[] { new TwTextBox(), new TwSelect(), new TwDatePicker() }
            .Select(editor =>
            {
                var field = new TwField { LabelText = "Etiket", HintText = "Açıklama", AutoSize = autoSize, Dock = dock, Width = 240, Height = 90 };
                field.Controls.Add(editor);
                return field;
            }).ToArray();
        form.Controls.AddRange(fields);
        form.Show();
        Pump();

        provider.ContainerControl = form;
        provider.AutoStyle = true;
        Pump();
        Rectangle[] Bounds() => fields.SelectMany(f => f.Controls.Cast<Control>().Select(c => c.Bounds).Append(f.Bounds)).ToArray();
        var before = Bounds();
        foreach (var field in fields) field.PerformLayout();
        form.PerformLayout();

        Assert.Equal(Bounds(), before);
    });

    [Theory]
    [InlineData("field")]
    [InlineData("p-4 label:text-lg hint:text-base")]
    public void Field_styled_after_load_is_laid_out(string classes) => Sta.Run(() =>
    {
        using var provider = new TailwindProvider();
        using var form = OffScreenForm();
        var box = new TwTextBox();
        var field = new TwField { LabelText = "Etiket", HintText = "Açıklama", AutoSize = true, Width = 240 };
        field.Controls.Add(box);
        form.Controls.Add(field);
        form.Show();
        Pump();

        provider.SetClasses(field, classes);
        provider.SetClasses(box, "input text-lg h-[52px]");
        Pump();
        var before = field.Controls.Cast<Control>().Select(c => c.Bounds).Append(field.Bounds).ToArray();
        field.PerformLayout();
        form.PerformLayout();

        Assert.Equal(field.Controls.Cast<Control>().Select(c => c.Bounds).Append(field.Bounds).ToArray(), before);
    });
}
