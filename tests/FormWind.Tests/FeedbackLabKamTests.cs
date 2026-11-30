using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using FormWind.Tests.Performance;
using Xunit;

namespace FormWind.Tests;

/// <summary>
/// The LaboratuvarKamera usage report on 0.1.10-preview.4: grid headers set in code, the frameless window's client size and
/// first Resize, font classes on an AutoScaleMode.Font form, public native corners, separate hover colors for a menu bar's
/// own items, the notification's text width and a text box frame drawn on the box itself.
/// </summary>
[Collection(UiCollection.Name)]
public class FeedbackLabKamTests
{
    private static Form HostForm(int width = 300, int height = 200) =>
        new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-3000, -3000), ClientSize = new Size(width, height) };

    private static void Pump(int milliseconds = 50)
    {
        var clock = Stopwatch.StartNew();
        while (clock.ElapsedMilliseconds < milliseconds)
        {
            Application.DoEvents();
            Thread.Sleep(5);
        }
    }

    // ---- 1: header border and row headers set in code are kept ----

    [Fact]
    public void Grid_keeps_header_border_and_row_headers_set_in_code() => Sta.Run(() =>
    {
        using var provider = new TailwindProvider();
        using var grid = new DataGridView();
        provider.SetClasses(grid, "bg-white header:bg-gray-50 header:text-gray-700 cell:px-3");
        Assert.Equal(DataGridViewHeaderBorderStyle.Single, grid.ColumnHeadersBorderStyle);

        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        grid.RowHeadersVisible = false;
        provider.DarkMode = true;
        provider.DarkMode = false;

        Assert.Equal(DataGridViewHeaderBorderStyle.None, grid.ColumnHeadersBorderStyle);
        Assert.False(grid.RowHeadersVisible);
    });

    [Fact]
    public void Grid_header_classes_still_win_over_code() => Sta.Run(() =>
    {
        using var provider = new TailwindProvider();
        using var grid = new DataGridView();
        provider.SetClasses(grid, "header:bg-gray-50");
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Raised;

        provider.SetClasses(grid, "header:bg-gray-50 header:border-0");
        Assert.Equal(DataGridViewHeaderBorderStyle.None, grid.ColumnHeadersBorderStyle);

        provider.SetClasses(grid, "header:bg-gray-50 row-header:hidden");
        Assert.False(grid.RowHeadersVisible);
    });

    // ---- 2 + 3: the frameless window keeps the Designer's client size and raises Resize ----

    [Fact]
    public void Window_chrome_keeps_the_client_size_and_raises_resize() => Sta.Run(() =>
    {
        using var form = HostForm(400, 300);
        int resizes = 0;
        TwWindowChrome.Attach(form);
        form.Resize += (_, _) => resizes++;
        form.Show();
        Pump();

        Assert.Equal(new Size(400, 300), form.ClientSize);
        Assert.True(resizes > 0);

        var chrome = TwWindowChrome.Get(form)!;
        chrome.Detach();
        Assert.Equal(new Size(400, 300), form.ClientSize);
        TwWindowChrome.Attach(form);
        Assert.Equal(new Size(400, 300), form.ClientSize);
    });

    [Fact]
    public void Window_chrome_can_keep_the_window_size_instead() => Sta.Run(() =>
    {
        using var form = HostForm(400, 300);
        form.Show();
        var chrome = TwWindowChrome.Attach(form);
        chrome.Detach();
        var outer = form.Size;
        chrome.KeepClientSize = false;
        TwWindowChrome.Attach(form);

        Assert.Equal(outer, form.Size);
        Assert.True(form.ClientSize.Height > 300);
    });

    // ---- 4: font classes do not rescale an AutoScaleMode.Font form ----

    [Fact]
    public void Font_classes_on_an_autoscale_font_form_do_not_rescale_it() => Sta.Run(() =>
    {
        using var provider = new TailwindProvider();
        using var form = new Form { AutoScaleMode = AutoScaleMode.Font, AutoScaleDimensions = new SizeF(6F, 13F), Font = new Font("Microsoft Sans Serif", 8.25f) };
        var button = new Button { Bounds = new Rectangle(10, 10, 100, 30) };
        form.Controls.Add(button);
        form.PerformLayout();
        var before = button.Bounds;

        provider.SetClasses(form, "text-lg font-semibold");
        form.PerformLayout();

        Assert.True(form.Font.SizeInPoints > 8.25f);
        Assert.Equal(before, button.Bounds);
        Assert.Equal(AutoScaleMode.Font, form.AutoScaleMode);

        provider.SetClasses(form, "");
        form.PerformLayout();
        Assert.Equal(before, button.Bounds);
    });

    // ---- 5: TwNativeCorners is public ----

    [Fact]
    public void Native_corners_need_a_handle() => Sta.Run(() =>
    {
        using var form = new Form();
        Assert.False(TwNativeCorners.Round(form));
        Assert.Throws<ArgumentNullException>(() => TwNativeCorners.Set(null!, TwCornerPreference.Round));
        _ = form.Handle;
        // Windows 11 kabul eder; eski Windows'ta false döner, ikisi de hata değildir.
        TwNativeCorners.Set(form, TwCornerPreference.RoundSmall);
    });

    // ---- 6: top: gives the menu bar's own items their own hover colors ----

    [Fact]
    public void Top_part_sets_the_hover_of_the_strips_own_items() => Sta.Run(() =>
    {
        using var provider = new TailwindProvider();
        using var strip = new MenuStrip();
        var file = new ToolStripMenuItem("File");
        var open = new ToolStripMenuItem("Open");
        file.DropDownItems.Add(open);
        strip.Items.Add(file);
        provider.SetClasses(strip, "bg-white item:hover:bg-gray-100 top:hover:bg-blue-50 top:hover:text-blue-700");

        var style = TwMenuStyle.Of(strip)!;
        Assert.Equal(ColorTranslator.FromHtml("#eff6ff").ToArgb(), style.TopItemHoverBack.ToArgb());
        Assert.Equal(ColorTranslator.FromHtml("#1d4ed8").ToArgb(), style.TopItemHoverFore.ToArgb());
        Assert.Equal(ColorTranslator.FromHtml("#f3f4f6").ToArgb(), style.ItemHoverBack.ToArgb());

        var colors = ((TwToolStripRenderer)strip.Renderer).Colors;
        Assert.Equal(style.TopItemHoverBack.ToArgb(), colors.HoverBackOf(file).ToArgb());
        Assert.Equal(style.ItemHoverBack.ToArgb(), colors.HoverBackOf(open).ToArgb());
        Assert.Equal(style.TopItemHoverFore.ToArgb(), colors.ForeOf(file, highlighted: true).ToArgb());
    });

    [Fact]
    public void Without_top_part_the_strips_items_use_the_item_hover() => Sta.Run(() =>
    {
        using var provider = new TailwindProvider();
        using var strip = new MenuStrip();
        provider.SetClasses(strip, "bg-white item:hover:bg-gray-100");

        var style = TwMenuStyle.Of(strip)!;
        Assert.Equal(style.ItemHoverBack, style.TopItemHoverBack);
        Assert.Equal(style.ItemHoverFore, style.TopItemHoverFore);
    });

    // ---- 7: notification text width ----

    [Fact]
    public void Toast_text_width_can_be_set() => Sta.Run(() =>
    {
        int saved = TwToast.MaxTextWidth;
        using var owner = HostForm();
        owner.Show();
        try
        {
            TwToast.MaxTextWidth = 480;
            var toast = TwToast.Show(owner, new string('x', 30) + " " + new string('y', 30) + " " + new string('z', 30));
            float scale = TwDpi.DeviceDpi(toast) / 96f;
            Assert.Equal(480, toast.MaxTextWidth);
            Assert.True(toast.MessageLabel.Width > 280 * scale);
            Assert.True(toast.MessageLabel.Width <= Math.Round(480 * scale));

            toast.MaxTextWidth = 400;
            toast.MinTextWidth = 400;
            Assert.Equal((int)Math.Round(400 * scale), toast.MessageLabel.Width);
            toast.Close();
        }
        finally
        {
            TwToast.MaxTextWidth = saved;
        }
    });

    // ---- 8: frame-inside draws the text box frame on the box ----

    [Fact]
    public void Frame_inside_draws_on_the_box_not_on_the_parent() => Sta.Run(() =>
    {
        using var form = HostForm();
        using var provider = new TailwindProvider();
        var box = new TextBox { Location = new Point(20, 20), Width = 160 };
        form.Controls.Add(box);
        form.Show();

        provider.SetClasses(box, "border border-gray-300 rounded-md frame-inside");

        Assert.True(TwInsideFrame.IsAttached(box));
        Assert.Equal(BorderStyle.None, box.BorderStyle);
        var inset = TwInsideFrame.InsetOf(box);
        Assert.True(inset.Top > 0);
        Assert.Equal(box.Height - inset.Vertical, box.ClientSize.Height);
        Assert.Equal(box.PreferredHeight, box.ClientSize.Height);
        Assert.Null(TwOutset.IsAttached(box) ? TwOutset.For(box).Spec?.Frame : null);

        provider.SetClasses(box, "border border-gray-300 rounded-md");
        Assert.False(TwInsideFrame.IsAttached(box));
        Assert.True(box.AutoSize);
        Assert.NotNull(TwOutset.For(box).Spec?.Frame);
        Assert.Equal(box.Height, box.ClientSize.Height);
    });

    [Fact]
    public void Frame_inside_and_outside_are_one_group() =>
        Assert.Equal("border frame-outside", TwClassMerge.Merge("border frame-inside", "frame-outside"));
}
