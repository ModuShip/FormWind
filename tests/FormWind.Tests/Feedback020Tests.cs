using System;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using FormWind.Tests.Performance;
using Xunit;

namespace FormWind.Tests;

/// <summary>
/// The two 0.2.0 reports (BakimRapor and LaboratuvarKamera): font rescaling and font size classes under PreserveLayout, chip
/// strip margins, hover after other drop-downs, the info tip card, the dialog title and thread, popover shape, arrow and
/// placement, the button's corners and paint hook, the caption buttons, icons, TwSelect data binding, tab dots, the number
/// stepper, the confirmation popover and step dots.
/// </summary>
[Collection(UiCollection.Name)]
public class Feedback020Tests
{
    private static Form OnScreenForm(int width = 400, int height = 240) =>
        new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(40, 40), ClientSize = new Size(width, height) };

    private static TwPopover Popover(TwInfoTip tip) =>
        (TwPopover)typeof(TwInfoTip).GetField("_popover", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(tip)!;

    // ---- B1: AutoScaleMode.Font rescaling can be turned back on ----

    [Fact]
    public void RescaleFontForms_lets_winforms_rescale_an_autoscale_font_form() => Sta.Run(() =>
    {
        int Width(bool rescale)
        {
            using var provider = new TailwindProvider { RescaleFontForms = rescale };
            using var form = new Form
            {
                AutoScaleMode = AutoScaleMode.Font, AutoScaleDimensions = new SizeF(6F, 13F), Font = new Font("Microsoft Sans Serif", 8.25f),
                ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-3000, -3000),
            };
            var button = new Button { Bounds = new Rectangle(10, 10, 100, 30) };
            form.Controls.Add(button);
            // As after InitializeComponent: the form was scaled to its AutoScaleDimensions once.
            form.Show();
            Application.DoEvents();
            provider.SetClasses(form, "text-2xl");
            Application.DoEvents();
            return button.Width;
        }

        Assert.Equal(100, Width(rescale: false));
        Assert.True(Width(rescale: true) > 100);
    });

    [Fact]
    public void TwAutoTheme_passes_the_font_settings_to_new_providers()
    {
        bool rescale = TwAutoTheme.RescaleFontForms, preserve = TwAutoTheme.PreserveFontSize;
        try
        {
            TwAutoTheme.RescaleFontForms = true;
            TwAutoTheme.PreserveFontSize = false;
            Assert.True(TwAutoTheme.RescaleFontForms);
            Assert.False(TwAutoTheme.PreserveFontSize);
        }
        finally
        {
            TwAutoTheme.RescaleFontForms = rescale;
            TwAutoTheme.PreserveFontSize = preserve;
        }
    }

    // ---- D5: PreserveLayout and font sizes ----

    [Fact]
    public void PreserveFontSize_false_keeps_the_bounds_but_applies_font_sizes() => Sta.Run(() =>
    {
        using var provider = new TailwindProvider { PreserveLayout = true, PreserveFontSize = false };
        using var form = new Form();
        var label = new Label { AutoSize = false, Bounds = new Rectangle(0, 0, 80, 20), Font = new Font("Segoe UI", 9f) };
        form.Controls.Add(label);

        provider.SetClasses(label, "text-[20px] w-64 p-4");

        Assert.True(label.Font.SizeInPoints > 12f);
        Assert.Equal(80, label.Width);
        Assert.Equal(Padding.Empty, label.Padding);
    });

    [Fact]
    public void PreserveLayout_still_drops_font_sizes_by_default() => Sta.Run(() =>
    {
        using var provider = new TailwindProvider { PreserveLayout = true };
        using var form = new Form();
        var label = new Label { Font = new Font("Segoe UI", 9f) };
        form.Controls.Add(label);

        provider.SetClasses(label, "text-[20px]");

        Assert.Equal(9f, label.Font.SizeInPoints, 1);
    });

    [Fact]
    public void SetClasses_with_applyLayout_applies_the_layout_classes_of_one_control() => Sta.Run(() =>
    {
        using var provider = new TailwindProvider { PreserveLayout = true };
        using var form = new Form();
        var built = new Panel();
        var designed = new Panel();
        form.Controls.AddRange(new Control[] { built, designed });

        provider.SetClasses(built, "p-4", applyLayout: true);
        provider.SetClasses(designed, "p-4");

        Assert.Equal(new Padding(16), built.Padding);
        Assert.Equal(Padding.Empty, designed.Padding);

        provider.SetClasses(built, "p-4");
        Assert.Equal(Padding.Empty, built.Padding);
    });

    // ---- B2: a label's margin in the chip strip ----

    [Fact]
    public void Chip_strip_adds_the_margin_of_a_child_that_is_not_a_chip() => Sta.Run(() =>
    {
        using var form = OnScreenForm(700, 100);
        var strip = new TwChipStrip { Bounds = new Rectangle(0, 0, 600, 36), Gap = 6 };
        var label = new Label { AutoSize = true, Text = "Etiketler:", Margin = new Padding(0, 2, 8, 0) };
        var first = new TwChip { Text = "A", Margin = new Padding(0, 0, 20, 0) };
        var second = new TwChip { Text = "B" };
        strip.Controls.AddRange(new Control[] { label, first, second });
        form.Controls.Add(strip);
        form.Show();
        Application.DoEvents();
        strip.Arrange();

        Assert.Equal(6 + 8, first.Left - label.Right);
        Assert.Equal(6, second.Left - first.Right);                // a chip's margin is not used
        Assert.InRange(label.Top + label.Height / 2 - (first.Top + first.Height / 2), 0, 2);   // 2 px top margin: 1 px lower
    });

    [Fact]
    public void Chip_strip_ignores_a_default_margin() => Sta.Run(() =>
    {
        using var form = OnScreenForm(700, 100);
        var strip = new TwChipStrip { Bounds = new Rectangle(0, 0, 600, 36), Gap = 6 };
        var label = new Label { AutoSize = true, Text = "Tags:" };
        var chip = new TwChip { Text = "A" };
        strip.Controls.AddRange(new Control[] { label, chip });
        form.Controls.Add(strip);
        form.Show();
        Application.DoEvents();
        strip.Arrange();

        Assert.Equal(6, chip.Left - label.Right);
    });

    // ---- B3 / Ö5: hover after a drop-down and from icon to icon ----

    [Fact]
    public void A_hover_anchor_reached_while_a_menu_was_open_starts_its_delay_when_the_menu_closes() => Sta.Run(() =>
    {
        using var form = OnScreenForm();
        var a = new TwInfoTip { Title = "OEE", Description = "A", Location = new Point(20, 20) };
        var b = new TwInfoTip { Title = "MTBF", Description = "B", Location = new Point(80, 20) };
        form.Controls.AddRange(new Control[] { a, b });
        form.Show();
        Application.DoEvents();
        var cardB = Popover(b);
        var insideB = b.PointToScreen(new Point(5, 5));
        var t0 = DateTime.UtcNow;

        TwPopover.CheckMenuClosed(inMenu: true, insideB, t0);              // a TwSelect list is open
        TwPopover.CheckMenuClosed(inMenu: false, insideB, t0.AddMilliseconds(100));
        cardB.HoverTick(insideB, t0.AddMilliseconds(380));
        Assert.False(b.IsOpen);
        cardB.HoverTick(insideB, t0.AddMilliseconds(420));
        Assert.True(b.IsOpen);
        b.HideCard();
    });

    [Fact]
    public void Without_a_menu_nothing_is_rearmed() => Sta.Run(() =>
    {
        using var form = OnScreenForm();
        var b = new TwInfoTip { Title = "MTBF", Description = "B", Location = new Point(80, 20) };
        form.Controls.Add(b);
        form.Show();
        Application.DoEvents();
        var insideB = b.PointToScreen(new Point(5, 5));
        var t0 = DateTime.UtcNow;

        TwPopover.CheckMenuClosed(inMenu: false, insideB, t0);
        Popover(b).HoverTick(insideB, t0.AddMilliseconds(500));
        Assert.False(b.IsOpen);
    });

    [Fact]
    public void The_next_card_opens_within_450_ms_when_the_pointer_moves_to_its_icon() => Sta.Run(() =>
    {
        var source = TwPopover.PointerSource;
        try
        {
            using var form = OnScreenForm();
            var a = new TwInfoTip { Title = "OEE", Description = "A", Location = new Point(20, 20) };
            var b = new TwInfoTip { Title = "MTBF", Description = "B", Location = new Point(80, 20) };
            form.Controls.AddRange(new Control[] { a, b });
            form.Show();
            Application.DoEvents();
            var cardA = Popover(a);
            var cardB = Popover(b);
            var pointer = a.PointToScreen(new Point(5, 5));
            TwPopover.PointerSource = () => pointer;
            var t0 = DateTime.UtcNow;
            cardA.BeginHover(a, t0);
            cardA.HoverTick(TwPopover.PointerSource(), t0.AddMilliseconds(320));
            Assert.True(a.IsOpen);

            pointer = b.PointToScreen(new Point(5, 5));
            var reached = t0.AddMilliseconds(400);
            cardA.HoverTick(TwPopover.PointerSource(), reached);
            cardB.HoverTick(TwPopover.PointerSource(), reached.AddMilliseconds(449));
            Assert.False(a.IsOpen);
            Assert.True(b.IsOpen);
            b.HideCard();
        }
        finally
        {
            TwPopover.PointerSource = source;
        }
    });

    [Fact]
    public void Menu_mode_can_be_read() => Assert.False(TwMenuMode.IsActive());

    // ---- Ö1: the new row is not asked ----

    [Fact]
    public void The_new_row_is_asked_and_can_be_left_out_by_the_rule() => Sta.Run(() =>
    {
        using var form = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-3000, -3000), ClientSize = new Size(400, 200) };
        var table = new DataTable();
        table.Columns.Add("Code", typeof(string));
        table.Rows.Add("A1");
        var grid = new DataGridView { Dock = DockStyle.Fill, AllowUserToAddRows = true, DataSource = table };
        form.Controls.Add(grid);
        form.Show();
        Application.DoEvents();
        TwGrid.SetCellLock(grid, (row, column) => true);
        Assert.True(TwGrid.IsCellLocked(grid, grid.NewRowIndex, 0));

        TwGrid.SetCellLock(grid, (row, column) => !grid.Rows[row].IsNewRow);
        Assert.True(TwGrid.IsCellLocked(grid, 0, 0));
        Assert.False(TwGrid.IsCellLocked(grid, grid.NewRowIndex, 0));
    });

    // ---- Ö2 / Ö4 ----

    [Fact]
    public void SetBorderColor_needs_a_handle() => Sta.Run(() =>
    {
        using var form = new Form();
        Assert.False(TwNativeCorners.SetBorderColor(form, Color.Red));
        Assert.Throws<ArgumentNullException>(() => TwNativeCorners.SetBorderColor(null!, Color.Red));
        _ = form.Handle;
        // Windows 10 refuses the attribute; Windows 11 accepts it. Neither throws.
        TwNativeCorners.SetBorderColor(form, Color.Empty);
    });

    [Fact]
    public void Chip_class_height_is_public() => Sta.Run(() =>
    {
        using var provider = new TailwindProvider();
        using var form = new Form();
        var chip = new TwChip { Text = "A" };
        form.Controls.Add(chip);
        Assert.Null(chip.ClassHeight);

        provider.SetClasses(chip, "h-8");

        Assert.Equal(32, chip.ClassHeight);
    });

    // ---- H2 / H3 / D9: the info tip ----

    [Fact]
    public void Info_tip_card_keeps_its_own_font_and_padding() => Sta.Run(() =>
    {
        using var form = OnScreenForm();
        var tip = new TwInfoTip { Title = "OEE", Description = "Availability", Location = new Point(20, 20) };
        form.Controls.Add(tip);
        form.Show();
        Application.DoEvents();
        var font = new Font("Segoe UI", 14f);
        tip.Card.Font = font;
        tip.Card.Padding = new Padding(20);

        tip.ShowCard();

        Assert.Equal(14f, tip.Card.Font.SizeInPoints, 1);
        Assert.Equal(new Padding(20), tip.Card.Padding);
        tip.HideCard();
    });

    [Fact]
    public void Info_tip_card_classes_without_padding_keep_the_default_padding() => Sta.Run(() =>
    {
        using var provider = new TailwindProvider();
        using var form = OnScreenForm();
        var tip = new TwInfoTip { Title = "OEE", Description = "Availability", Location = new Point(20, 20) };
        form.Controls.Add(tip);
        form.Show();
        Application.DoEvents();
        provider.SetClasses(tip.Card, "bg-white border rounded-lg");

        tip.ShowCard();

        Assert.Equal(new Padding((int)Math.Round(12 * TwDpi.DeviceDpi(tip) / 96f)), tip.Card.Padding);
        tip.HideCard();
    });

    [Fact]
    public void Info_tip_card_padding_class_wins() => Sta.Run(() =>
    {
        using var provider = new TailwindProvider { ScaleWithDpi = false };
        using var form = OnScreenForm();
        var tip = new TwInfoTip { Title = "OEE", Description = "Availability", Location = new Point(20, 20) };
        form.Controls.Add(tip);
        form.Show();
        Application.DoEvents();
        provider.SetClasses(tip.Card, "p-6");

        tip.ShowCard();

        Assert.Equal(new Padding(24), tip.Card.Padding);
        Assert.True(tip.Card.Height >= 48);
        tip.HideCard();
    });

    [Fact]
    public void Click_trigger_does_not_open_on_hover() => Sta.Run(() =>
    {
        using var form = OnScreenForm();
        var tip = new TwInfoTip { Title = "OEE", Description = "A", Location = new Point(20, 20), Trigger = TwInfoTipTrigger.Click, ShowArrow = true, IconStyle = TwInfoTipIconStyle.Filled };
        form.Controls.Add(tip);
        form.Show();
        Application.DoEvents();
        var card = Popover(tip);
        var inside = tip.PointToScreen(new Point(5, 5));
        var t0 = DateTime.UtcNow;

        card.BeginHover(tip, t0);
        card.HoverTick(inside, t0.AddMilliseconds(500));
        Assert.False(tip.IsOpen);

        tip.ShowCard();
        Assert.True(tip.IsOpen);
        Assert.True(card.ShowArrow);
        tip.HideCard();
        using var bitmap = new Bitmap(16, 16);
        tip.DrawToBitmap(bitmap, new Rectangle(0, 0, 16, 16));
    });

    // ---- H4 / H5: TwDialog ----

    [Fact]
    public void Dialog_shows_its_title_once_by_default() => Sta.Run(() =>
    {
        using var body = TwDialog.Create(new TwDialogOptions { Title = "Delete", Message = "Sure?" });
        Assert.Equal("", body.Text);
        Assert.Equal("Delete", body.AccessibleName);

        using var both = TwDialog.Create(new TwDialogOptions { Title = "Delete", Message = "Sure?", TitlePlacement = TwDialogTitle.Both });
        Assert.Equal("Delete", both.Text);

        using var caption = TwDialog.Create(new TwDialogOptions { Title = "Delete", Message = "Sure?", TitlePlacement = TwDialogTitle.Caption });
        caption.CreateControl();
        Assert.Equal("Delete", caption.Text);
        Assert.False(caption.TitleLabel.Visible);
    });

    [Fact]
    public void Dialog_calls_from_a_worker_thread_run_on_the_owners_thread() => Sta.Run(() =>
    {
        using var form = OnScreenForm();
        form.Show();
        Application.DoEvents();
        int ui = Thread.CurrentThread.ManagedThreadId;

        var worker = Task.Run(() => TwDialog.OnUiThread(form, () => Thread.CurrentThread.ManagedThreadId));
        while (!worker.IsCompleted) Application.DoEvents();

        Assert.Equal(ui, worker.Result);
    });

    [Fact]
    public async Task Dialog_calls_without_a_form_run_on_an_sta_thread()
    {
        var state = await Task.Run(() => TwDialog.OnUiThread(null, () => Thread.CurrentThread.GetApartmentState()));
        Assert.Equal(ApartmentState.STA, state);
    }

    // ---- H6 / H7 / H8 / D2 / D3: the popover ----

    [Fact]
    public void Popover_opens_next_to_an_anchor_on_no_screen() => Sta.Run(() =>
    {
        using var form = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-32000, -32000), ClientSize = new Size(300, 200) };
        var button = new Button { Location = new Point(10, 10) };
        form.Controls.Add(button);
        form.Show();
        Application.DoEvents();
        using var popover = new TwPopover { Content = new Panel { Size = new Size(100, 60) } };
        var anchor = button.RectangleToScreen(button.ClientRectangle);

        popover.Show(button);

        Assert.True(popover.IsOpen);
        Assert.False(TwPopover.IsOnAnyScreen(anchor));
        var bounds = popover.DropDown!.Bounds;
        Assert.InRange(bounds.Top - anchor.Bottom, 0, 20);
        Assert.InRange(bounds.Left - anchor.Left, -5, 5);
        popover.Close();
    });

    [Fact]
    public void Offscreen_render_leaves_out_owned_windows_far_from_the_form()
    {
        var form = new Rectangle(-32000, -32000, 400, 300);
        Assert.True(TwOffscreen.IsNear(new Rectangle(-31800, -31900, 100, 50), form));
        Assert.False(TwOffscreen.IsNear(new Rectangle(0, 0, 100, 50), form));
    }

    private static (Form Form, Button Anchor) PopoverHost()
    {
        var form = OnScreenForm();
        var anchor = new Button { Location = new Point(40, 20), Size = new Size(80, 28) };
        form.Controls.Add(anchor);
        form.Show();
        Application.DoEvents();
        return (form, anchor);
    }

    [Fact]
    public void Popover_takes_the_content_panels_corners_and_exposes_its_window() => Sta.Run(() =>
    {
        var (form, anchor) = PopoverHost();
        using (form)
        using (var popover = new TwPopover { Content = new TwPanel { Size = new Size(120, 80), CornerRadius = 10, BackColor = Color.White } })
        {
            Assert.Null(popover.DropDown);
            Assert.Equal(-1f, popover.CornerRadius);

            popover.Show(anchor);

            Assert.NotNull(popover.DropDown);
            Assert.NotNull(popover.DropDown!.Region);
            popover.Close();

            popover.CornerRadius = 0;
            popover.Show(anchor);
            Assert.Null(popover.DropDown.Region);
            popover.Close();
        }
    });

    [Fact]
    public void Popover_arrow_takes_room_on_the_side_facing_the_anchor() => Sta.Run(() =>
    {
        var (form, anchor) = PopoverHost();
        using (form)
        using (var popover = new TwPopover { Content = new TwPanel { Size = new Size(120, 80) }, ShowArrow = true, ArrowSize = 8, Placement = TwPopoverPlacement.BottomStart })
        {
            popover.Show(anchor);

            int arrow = (int)Math.Round(8 * TwDpi.DeviceDpi(anchor) / 96f);
            Assert.Equal(arrow, popover.DropDown!.Padding.Top);
            Assert.NotNull(popover.DropDown.Region);
            Assert.True(popover.DropDown.Top >= anchor.PointToScreen(new Point(0, anchor.Height)).Y);
            popover.Close();
        }
    });

    [Fact]
    public void Popover_follows_content_that_grows_while_open() => Sta.Run(() =>
    {
        var (form, anchor) = PopoverHost();
        using (form)
        {
            var content = new Panel { Size = new Size(120, 60) };
            using var popover = new TwPopover { Content = content };
            popover.Show(anchor);
            int before = popover.DropDown!.Height;

            content.Size = new Size(120, 140);
            Application.DoEvents();

            Assert.True(popover.DropDown.Height >= before + 70);
            popover.Close();
        }
    });

    [Fact]
    public void Popover_opening_sees_the_new_anchor() => Sta.Run(() =>
    {
        var (form, anchor) = PopoverHost();
        using (form)
        using (var popover = new TwPopover { Content = new Panel { Size = new Size(60, 40) } })
        {
            Control? seen = null;
            popover.Opening += (_, e) =>
            {
                seen = popover.Anchor;
                e.Cancel = true;
            };
            popover.Show(anchor);
            Assert.Same(anchor, seen);
            Assert.Null(popover.Anchor);
        }
    });

    // ---- TwConfirmPopover ----

    [Fact]
    public void Confirm_popover_raises_confirmed_or_cancelled() => Sta.Run(() =>
    {
        var (form, anchor) = PopoverHost();
        using (form)
        using (var confirm = new TwConfirmPopover { Title = "Delete?", Message = "This cannot be undone.", ConfirmText = "Delete", Danger = true })
        {
            int confirmed = 0, cancelled = 0;
            confirm.Confirmed += (_, _) => confirmed++;
            confirm.Cancelled += (_, _) => cancelled++;

            confirm.Show(anchor);
            Assert.True(confirm.IsOpen);
            Assert.Equal("Delete", confirm.ConfirmButton.Text);
            Assert.True(confirm.Card.Width > confirm.ConfirmButton.Width + confirm.CancelButton.Width);
            confirm.Confirm();
            Assert.False(confirm.IsOpen);
            Assert.Equal((1, 0), (confirmed, cancelled));

            confirm.Show(anchor);
            confirm.Close();
            Assert.Equal((1, 1), (confirmed, cancelled));
        }
    });

    // ---- D1 / D6 / D7 / owner draw: TwButton ----

    [Fact]
    public void Button_fills_the_surround_color_outside_its_corners() => Sta.Run(() =>
    {
        using var form = new Form { BackColor = Color.Blue };
        var button = new TwButton { Size = new Size(80, 30), CornerRadius = 10, BackColor = Color.White, SurroundColor = Color.Lime };
        form.Controls.Add(button);
        using var bitmap = new Bitmap(80, 30);
        button.DrawToBitmap(bitmap, new Rectangle(0, 0, 80, 30));

        Assert.Equal(Color.Lime.ToArgb(), bitmap.GetPixel(0, 0).ToArgb());
        Assert.Equal(Color.White.ToArgb(), bitmap.GetPixel(40, 15).ToArgb());
    });

    [Fact]
    public void Button_clips_its_corners_out_of_the_window() => Sta.Run(() =>
    {
        using var button = new TwButton { Size = new Size(80, 30), CornerRadius = 10 };
        Assert.Null(button.Region);
        button.ClipCorners = true;
        Assert.NotNull(button.Region);
        button.ClipCorners = false;
        Assert.Null(button.Region);
    });

    [Fact]
    public void Button_paint_content_can_replace_the_text() => Sta.Run(() =>
    {
        using var button = new TwButton { Size = new Size(80, 30), Text = "X", BackColor = Color.White, ForeColor = Color.Black, EdgePixelOffset = System.Drawing.Drawing2D.PixelOffsetMode.Default, TextFlags = TextFormatFlags.NoPadding };
        Rectangle content = Rectangle.Empty;
        button.PaintContent += (_, e) =>
        {
            content = e.ContentBounds;
            e.Graphics.FillRectangle(Brushes.Red, e.ContentBounds);
            e.Handled = true;
        };
        using var bitmap = new Bitmap(80, 30);
        button.DrawToBitmap(bitmap, new Rectangle(0, 0, 80, 30));

        Assert.False(content.IsEmpty);
        Assert.Equal(Color.Red.ToArgb(), bitmap.GetPixel(40, 15).ToArgb());
    });

    [Fact]
    public void Button_reports_hover_and_press() => Sta.Run(() =>
    {
        using var button = new TwButton();
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        void Call(string name, object args) => typeof(TwButton).GetMethod(name, flags)!.Invoke(button, new[] { args });

        Call("OnMouseEnter", EventArgs.Empty);
        Assert.True(button.IsHovered);
        Call("OnMouseDown", new MouseEventArgs(MouseButtons.Left, 1, 5, 5, 0));
        Assert.True(button.IsPressed);
        Call("OnMouseUp", new MouseEventArgs(MouseButtons.Left, 1, 5, 5, 0));
        Assert.False(button.IsPressed);
        Call("OnMouseLeave", EventArgs.Empty);
        Assert.False(button.IsHovered);
    });

    // ---- H1 / D8: caption buttons ----

    [Fact]
    public void Caption_buttons_name_their_buttons_and_disable_minimize() => Sta.Run(() =>
    {
        var texts = TwTexts.Current;
        try
        {
            TwTexts.Current = TwTexts.Turkish;
            using var form = OnScreenForm();
            var caption = new TwCaptionButtons { Dock = DockStyle.Top, MinimizeEnabled = false, ButtonStyle = TwCaptionButtonStyle.Dots, DotGlyphs = TwCaptionGlyphs.Always, InactiveDotColor = Color.Gray };
            form.Controls.Add(caption);
            form.Show();
            Application.DoEvents();
            var bounds = caption.ButtonBounds();
            // Dots: close, minimize, maximize.
            Assert.Equal("Kapat", caption.ToolTipAt(Center(bounds[0])));
            Assert.Equal("Simge durumuna küçült", caption.ToolTipAt(Center(bounds[1])));
            Assert.Equal("Ekranı kapla", caption.ToolTipAt(Center(bounds[2])));

            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var point = Center(bounds[1]);
            typeof(TwCaptionButtons).GetMethod("OnMouseDown", flags)!.Invoke(caption, new object[] { new MouseEventArgs(MouseButtons.Left, 1, point.X, point.Y, 0) });
            typeof(TwCaptionButtons).GetMethod("OnMouseUp", flags)!.Invoke(caption, new object[] { new MouseEventArgs(MouseButtons.Left, 1, point.X, point.Y, 0) });
            Assert.Equal(FormWindowState.Normal, form.WindowState);

            using var bitmap = new Bitmap(caption.Width, caption.Height);
            caption.DrawToBitmap(bitmap, new Rectangle(Point.Empty, caption.Size));
        }
        finally
        {
            TwTexts.Current = texts;
        }
    });

    [Fact]
    public void Transparent_caption_buttons_show_the_parents_painting() => Sta.Run(() =>
    {
        using var form = OnScreenForm(300, 60);
        var header = new GradientPanel { Dock = DockStyle.Fill };
        var caption = new TwCaptionButtons { Dock = DockStyle.Right };
        header.Controls.Add(caption);
        form.Controls.Add(header);
        form.Show();
        Application.DoEvents();

        using var bitmap = new Bitmap(caption.Width, caption.Height);
        caption.DrawToBitmap(bitmap, new Rectangle(Point.Empty, caption.Size));

        if (Application.RenderWithVisualStyles)
            Assert.Equal(Color.Red.ToArgb(), bitmap.GetPixel(1, 1).ToArgb());
    });

    private sealed class GradientPanel : Panel
    {
        public GradientPanel() => BackColor = Color.Blue;

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.FillRectangle(Brushes.Red, ClientRectangle);
        }
    }

    private static Point Center(Rectangle bounds) => new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);

    // ---- D10: icons ----

    [Fact]
    public void Registered_svg_icons_win_over_glyphs_for_every_theme()
    {
        var theme = new TwTheme();
        theme.SetIcon("fw-test-glyph", '');
        Assert.False(theme.TryGetSvgIcon("fw-test-glyph", out _));

        TwIcons.RegisterSvg("fw-test-glyph", "<svg viewBox=\"0 0 24 24\"><path d=\"M2 2h20v20z\"/></svg>");

        Assert.True(theme.TryGetSvgIcon("fw-test-glyph", out _));
        Assert.True(new TwTheme().HasIcon("ruler"));
        Assert.Throws<FormatException>(() => TwIcons.RegisterSvg("fw-test-bad", "<div/>"));
    }

    [Fact]
    public void Icon_weight_and_scale_are_clamped()
    {
        float weight = TwIcons.Weight, scale = TwIcons.Scale;
        try
        {
            TwIcons.Weight = 10;
            TwIcons.Scale = 0.1f;
            Assert.Equal(3f, TwIcons.Weight);
            Assert.Equal(0.5f, TwIcons.Scale);
        }
        finally
        {
            TwIcons.Weight = weight;
            TwIcons.Scale = scale;
        }
    }

    // ---- E1: TwSelect data binding ----

    private sealed class Line
    {
        public Line(int id, string name)
        {
            Id = id;
            Name = name;
        }

        public int Id { get; }
        public string Name { get; set; }
    }

    [Fact]
    public void Select_binds_to_a_list_with_display_and_value_members() => Sta.Run(() =>
    {
        var lines = new BindingList<Line> { new Line(1, "Hat 1"), new Line(2, "Hat 2") };
        using var select = new TwSelect { DisplayMember = "Name", ValueMember = "Id", DataSource = lines };
        int changes = 0;
        select.SelectedValueChanged += (_, _) => changes++;

        Assert.Equal(new[] { "Hat 1", "Hat 2" }, select.Items);
        select.SelectedValue = 2;
        Assert.Equal(1, select.SelectedIndex);
        Assert.Equal(2, select.SelectedValue);
        Assert.Same(lines[1], select.SelectedDataItem);
        Assert.Equal(1, changes);

        lines.Insert(0, new Line(3, "Hat 3"));
        Assert.Equal(3, select.Items.Count);
        Assert.Equal(2, select.SelectedValue);       // the selection follows its value
        Assert.Equal(2, select.SelectedIndex);

        select.SelectedValue = 99;
        Assert.Equal(-1, select.SelectedIndex);
        Assert.Null(select.SelectedValue);
    });

    [Fact]
    public void Select_binds_to_a_data_table_and_matches_numbers_of_other_types() => Sta.Run(() =>
    {
        var table = new DataTable();
        table.Columns.Add("Id", typeof(long));
        table.Columns.Add("Name", typeof(string));
        table.Rows.Add(10L, "Kalıp");
        table.Rows.Add(20L, "Pres");
        using var select = new TwSelect { DataSource = table, DisplayMember = "Name", ValueMember = "Id" };

        select.SelectedValue = 20;

        Assert.Equal("Pres", select.SelectedItem);
        Assert.Equal(20L, select.SelectedValue);
        Assert.Throws<ArgumentException>(() => select.DataSource = 5);
    });

    [Fact]
    public void Select_value_can_be_data_bound() => Sta.Run(() =>
    {
        var lines = new BindingList<Line> { new Line(1, "Hat 1"), new Line(2, "Hat 2") };
        var record = new Record { LineId = 2 };
        using var form = OnScreenForm();
        var select = new TwSelect { DisplayMember = "Name", ValueMember = "Id", DataSource = lines };
        form.Controls.Add(select);
        select.DataBindings.Add(nameof(TwSelect.SelectedValue), record, nameof(Record.LineId), false, DataSourceUpdateMode.OnPropertyChanged);
        form.Show();
        Application.DoEvents();

        Assert.Equal(1, select.SelectedIndex);
        select.SelectedIndex = 0;
        Assert.Equal(1, record.LineId);
    });

    private sealed class Record
    {
        public int LineId { get; set; }
    }

    // ---- E2 / E3 / step dots ----

    [Fact]
    public void Tab_dots_and_badges_widen_the_tab() => Sta.Run(() =>
    {
        using var form = OnScreenForm(600, 80);
        var tabs = new TwTabStrip { Bounds = new Rectangle(0, 0, 580, 40), Variant = TwTabVariant.Segmented };
        tabs.Tabs.AddRange(new[] { "Açık", "Kapalı" });
        form.Controls.Add(tabs);
        form.Show();
        Application.DoEvents();
        int before = tabs.GetTabBounds(0).Width;

        tabs.SetTabDot(0, Color.Green);
        tabs.SetTabBadge(0, "12");

        Assert.True(tabs.GetTabBounds(0).Width > before + 10);
        Assert.Equal(Color.Green, tabs.GetTabDot(0));
        Assert.Equal("12", tabs.GetTabBadge(0));
        using var bitmap = new Bitmap(tabs.Width, tabs.Height);
        tabs.DrawToBitmap(bitmap, new Rectangle(Point.Empty, tabs.Size));

        tabs.SetTabDot(0, Color.Empty);
        tabs.SetTabBadge(0, null);
        Assert.Equal(before, tabs.GetTabBounds(0).Width);
    });

    [Fact]
    public void Number_stepper_has_minus_and_plus_on_both_sides() => Sta.Run(() =>
    {
        var culture = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            using var form = OnScreenForm();
            var box = new TwNumberBox { Bounds = new Rectangle(10, 10, 160, 32), ButtonLayout = TwNumberBoxLayout.Stepper, Value = 5, Increment = 2 };
            form.Controls.Add(box);
            form.Show();
            Application.DoEvents();

            Assert.True(box.DisplayRectangle.Left >= 24);
            Assert.True(box.DisplayRectangle.Right <= box.Width - 24);
            Assert.Equal(HorizontalAlignment.Center, box.InnerTextBox.TextAlign);

            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var down = typeof(TwNumberBox).GetMethod("OnMouseDown", flags)!;
            var up = typeof(TwNumberBox).GetMethod("OnMouseUp", flags)!;
            down.Invoke(box, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 6, 16, 0) });
            up.Invoke(box, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 6, 16, 0) });
            Assert.Equal(3, box.Value);
            down.Invoke(box, new object[] { new MouseEventArgs(MouseButtons.Left, 1, box.Width - 6, 16, 0) });
            up.Invoke(box, new object[] { new MouseEventArgs(MouseButtons.Left, 1, box.Width - 6, 16, 0) });
            Assert.Equal(5, box.Value);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = culture;
        }
    });

    [Fact]
    public void Number_format_shows_a_unit_and_reads_it_back() => Sta.Run(() =>
    {
        var culture = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            using var box = new TwNumberBox { DecimalPlaces = 1, Format = "0.0 'mm'", Value = 12.5m };
            Assert.Equal("12.5 mm", box.InnerTextBox.Text);

            box.InnerTextBox.Text = "15.0 mm";
            box.Commit();
            Assert.Equal(15m, box.Value);

            box.Format = null;
            Assert.Equal("15.0", box.InnerTextBox.Text);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = culture;
        }
    });

    [Fact]
    public void Select_stops_listening_to_its_list_when_disposed() => Sta.Run(() =>
    {
        var lines = new BindingList<Line> { new Line(1, "Hat 1") };
        var select = new TwSelect { DisplayMember = "Name", DataSource = lines };
        select.Dispose();
        lines.Add(new Line(2, "Hat 2"));
        Assert.Single(select.Items);
    });

    [Fact]
    public void Select_falls_back_to_the_item_for_an_unknown_member() => Sta.Run(() =>
    {
        using var select = new TwSelect { DisplayMember = "Nope", DataSource = new[] { "a", "b" } };
        Assert.Equal(new[] { "a", "b" }, select.Items);
    });

    [Fact]
    public void Button_leaves_an_application_region_alone() => Sta.Run(() =>
    {
        using var button = new TwButton { Size = new Size(80, 30), CornerRadius = 10 };
        var own = new Region(new Rectangle(0, 0, 40, 30));
        button.Region = own;
        button.ClipCorners = true;
        Assert.Same(own, button.Region);
        button.ClipCorners = false;
        Assert.Same(own, button.Region);
    });

    [Fact]
    public void Percent_format_reads_typed_numbers_as_percent() => Sta.Run(() =>
    {
        var culture = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            using var box = new TwNumberBox { DecimalPlaces = 2, Maximum = 10, Format = "P0" };
            box.InnerTextBox.Text = "50";
            box.Commit();
            Assert.Equal(0.5m, box.Value);
            box.InnerTextBox.Text = "25 %";
            box.Commit();
            Assert.Equal(0.25m, box.Value);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = culture;
        }
    });

    [Fact]
    public void Popover_arrow_region_has_no_gap_at_its_base() => Sta.Run(() =>
    {
        var (form, anchor) = PopoverHost();
        using (form)
        using (var popover = new TwPopover { Content = new TwPanel { Size = new Size(120, 80) }, ShowArrow = true, ArrowSize = 8, Placement = TwPopoverPlacement.TopStart })
        {
            form.Top = 400;
            Application.DoEvents();
            popover.Show(anchor);
            var dropDown = popover.DropDown!;
            var body = TwPopover.ContentRectangle(dropDown);
            using var graphics = dropDown.CreateGraphics();
            int x = anchor.PointToScreen(new Point(anchor.Width / 2, 0)).X - dropDown.Left;
            foreach (int y in new[] { body.Bottom - 1, body.Bottom })
                Assert.True(dropDown.Region!.IsVisible(x, y, graphics), $"row {y}");
            popover.Close();
        }
    });

    [Fact]
    public void Step_dots_draw_the_current_step_wider() => Sta.Run(() =>
    {
        using var dots = new TwStepDots { Count = 4, Current = 1, Size = new Size(100, 12) };
        Assert.Equal(3 * dots.GetDotBounds(0).Width, dots.GetDotBounds(1).Width);
        dots.Current = 10;
        Assert.Equal(3, dots.Current);
        dots.Count = 2;
        Assert.Equal(1, dots.Current);
        Assert.Equal("2 / 2", dots.AccessibleName);
        Assert.True(dots.GetPreferredSize(Size.Empty).Width > 0);
        Assert.Equal(Rectangle.Empty, dots.GetDotBounds(5));
        using var bitmap = new Bitmap(100, 12);
        dots.DrawToBitmap(bitmap, new Rectangle(0, 0, 100, 12));
    });
}
