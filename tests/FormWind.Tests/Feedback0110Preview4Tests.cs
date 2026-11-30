using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using FormWind.Tests.Performance;
using Xunit;

namespace FormWind.Tests;

/// <summary>
/// The 0.1.10-preview.4 user feedback report: the chip strip's wheel reaching the scrolled page too, its wheel mode and
/// drag to scroll, switching hover cards from icon to icon, the grid's row and cell locks and TwAutoTheme's PreserveLayout.
/// </summary>
[Collection(UiCollection.Name)]
public class Feedback0110Preview4Tests
{
    private const int WM_MOUSEMOVE = 0x0200;
    private const int WM_LBUTTONDOWN = 0x0201;
    private const int WM_LBUTTONUP = 0x0202;
    private const int WM_MOUSEWHEEL = 0x020A;
    private const int WM_MOUSEHWHEEL = 0x020E;
    private const int MK_LBUTTON = 0x0001;
    private const int MK_SHIFT = 0x0004;

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    private static IntPtr Pack(int low, int high) => (IntPtr)unchecked((int)((uint)(ushort)low | ((uint)(ushort)high << 16)));

    private static void Wheel(Control target, int delta, int keys = 0, int message = WM_MOUSEWHEEL)
    {
        var screen = target.PointToScreen(new Point(target.Width / 2, target.Height / 2));
        SendMessage(target.Handle, message, Pack(keys, delta), Pack(screen.X, screen.Y));
    }

    private static void Mouse(Control target, int message, Point client, int keys) =>
        SendMessage(target.Handle, message, (IntPtr)keys, Pack(client.X, client.Y));

    // The report's setup: an AutoScroll panel, a tall inner panel and a 250 × 32 strip of 15 chips.
    private sealed class Page : IDisposable
    {
        public readonly Form Form;
        public readonly Panel Outer;
        public readonly TwChipStrip Strip;

        public Page()
        {
            Form = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-3000, -3000), ClientSize = new Size(700, 500) };
            Outer = new Panel { AutoScroll = true, Dock = DockStyle.Fill };
            var inner = new Panel { Size = new Size(600, 2000) };
            Strip = new TwChipStrip { Location = new Point(10, 10), Size = new Size(250, 32), ScrollFade = true };
            for (int i = 0; i < 15; i++) Strip.Controls.Add(new TwChip { Text = "Durum: Muhendis " + i });
            inner.Controls.Add(Strip);
            Outer.Controls.Add(inner);
            Form.Controls.Add(Outer);
            Form.Show();
            Application.DoEvents();
        }

        public int PageOffset => Outer.VerticalScroll.Value;

        public Control Chip(int index) => Strip.Chips[index];

        public void Dispose() => Form.Dispose();
    }

    // ---- H2: the wheel over the strip moves the strip or the page, never both ----

    [Fact]
    public void Wheel_on_the_strip_does_not_scroll_the_page_too() => Sta.Run(() =>
    {
        using var page = new Page();
        Assert.True(page.Strip.MaxScrollOffset > 0);

        Wheel(page.Strip, -120);
        Assert.True(page.Strip.ScrollOffset > 0);
        Assert.Equal(0, page.PageOffset);
    });

    [Fact]
    public void Wheel_on_a_chip_does_not_scroll_the_page_too() => Sta.Run(() =>
    {
        using var page = new Page();

        Wheel(page.Chip(2), -120);
        Assert.True(page.Strip.ScrollOffset > 0);
        Assert.Equal(0, page.PageOffset);
    });

    [Fact]
    public void Wheel_at_the_strips_end_scrolls_the_page_from_the_strip_and_from_a_chip() => Sta.Run(() =>
    {
        using var page = new Page();
        page.Strip.ScrollOffset = page.Strip.MaxScrollOffset;
        Application.DoEvents();

        Wheel(page.Strip, -120);
        Assert.Equal(page.Strip.MaxScrollOffset, page.Strip.ScrollOffset);
        int afterStrip = page.PageOffset;
        Assert.True(afterStrip > 0, "the strip at its end kept the wheel from the page");

        var visibleChip = page.Strip.Chips[page.Strip.Chips.Length - 1];
        Wheel(visibleChip, -120);
        Assert.True(page.PageOffset > afterStrip, "a chip at the strip's end kept the wheel from the page");
    });

    // ---- Ö1: wheel mode ----

    [Fact]
    public void ShiftOrHorizontal_leaves_the_plain_wheel_to_the_page() => Sta.Run(() =>
    {
        using var page = new Page();
        page.Strip.WheelMode = TwWheelMode.ShiftOrHorizontal;

        Wheel(page.Strip, -120);
        Wheel(page.Chip(1), -120);
        Assert.Equal(0, page.Strip.ScrollOffset);
        Assert.True(page.PageOffset > 0);
    });

    [Fact]
    public void ShiftOrHorizontal_scrolls_the_strip_on_shift_wheel_and_tilt_wheel() => Sta.Run(() =>
    {
        using var page = new Page();
        page.Strip.WheelMode = TwWheelMode.ShiftOrHorizontal;

        Wheel(page.Chip(1), -120, MK_SHIFT);
        int afterShift = page.Strip.ScrollOffset;
        Assert.True(afterShift > 0);

        Wheel(page.Chip(1), 120, message: WM_MOUSEHWHEEL);   // tilt right = toward the end
        Assert.True(page.Strip.ScrollOffset > afterShift);
        Assert.Equal(0, page.PageOffset);
    });

    [Fact]
    public void Tilt_wheel_scrolls_the_strip_in_the_default_mode_too() => Sta.Run(() =>
    {
        using var page = new Page();
        Assert.Equal(TwWheelMode.Always, page.Strip.WheelMode);

        Wheel(page.Strip, 120, message: WM_MOUSEHWHEEL);
        Assert.True(page.Strip.ScrollOffset > 0);
    });

    // ---- Ö1: drag to scroll ----

    [Fact]
    public void Dragging_a_chip_past_the_threshold_scrolls_and_does_not_click_it() => Sta.Run(() =>
    {
        using var page = new Page();
        page.Strip.DragToScroll = true;
        var chip = page.Chip(1);
        int clicks = 0;
        chip.Click += (_, _) => clicks++;

        var start = new Point(chip.Width / 2, chip.Height / 2);
        var stripStart = page.Strip.PointToClient(chip.PointToScreen(start));
        Mouse(chip, WM_LBUTTONDOWN, start, MK_LBUTTON);
        Mouse(chip, WM_MOUSEMOVE, new Point(start.X - 30, start.Y), MK_LBUTTON);
        Assert.True(page.Strip.Capture, "the strip did not take the mouse once the drag started");
        Assert.False(chip.Capture);                                                 // no button-up, so no Click
        Assert.Equal(30, page.Strip.ScrollOffset);

        // The pointer moves on; the strip has the capture now, so positions are in its client coordinates.
        Mouse(page.Strip, WM_MOUSEMOVE, new Point(stripStart.X - 60, stripStart.Y), MK_LBUTTON);
        Assert.Equal(60, page.Strip.ScrollOffset);
        Mouse(page.Strip, WM_LBUTTONUP, new Point(stripStart.X - 60, stripStart.Y), 0);

        Assert.False(page.Strip.Capture);
        Assert.Equal(0, clicks);
        Assert.Equal(0, page.PageOffset);
    });

    [Fact]
    public void A_move_under_the_threshold_still_clicks_the_chip() => Sta.Run(() =>
    {
        using var page = new Page();
        page.Strip.DragToScroll = true;
        var chip = page.Chip(1);
        int clicks = 0;
        chip.Click += (_, _) => clicks++;

        var start = new Point(chip.Width / 2, chip.Height / 2);
        // WinForms raises Click on the button-up only for the window under the point (WindowFromPoint), which an off-screen
        // test form is not; what decides the click is that the chip keeps the mouse.
        Mouse(chip, WM_LBUTTONDOWN, start, MK_LBUTTON);
        Mouse(chip, WM_MOUSEMOVE, new Point(start.X - 2, start.Y), MK_LBUTTON);
        Assert.True(chip.Capture, "the chip lost the mouse under the threshold, so it would not be clicked");
        Assert.False(page.Strip.Capture);
        Mouse(chip, WM_LBUTTONUP, new Point(start.X - 2, start.Y), 0);

        Assert.Equal(0, page.Strip.ScrollOffset);
    });

    [Fact]
    public void Without_DragToScroll_a_drag_does_not_scroll() => Sta.Run(() =>
    {
        using var page = new Page();
        var chip = page.Chip(1);

        var start = new Point(chip.Width / 2, chip.Height / 2);
        Mouse(chip, WM_LBUTTONDOWN, start, MK_LBUTTON);
        Mouse(chip, WM_MOUSEMOVE, new Point(start.X - 30, start.Y), MK_LBUTTON);
        Mouse(chip, WM_LBUTTONUP, new Point(start.X - 30, start.Y), 0);

        Assert.Equal(0, page.Strip.ScrollOffset);
    });

    [Fact]
    public void Dragging_the_strips_background_scrolls() => Sta.Run(() =>
    {
        using var page = new Page();
        page.Strip.DragToScroll = true;
        page.Strip.Gap = 20;
        Application.DoEvents();
        var first = page.Chip(0);
        var gapPoint = new Point(first.Right + 5, page.Strip.Height / 2);

        Mouse(page.Strip, WM_LBUTTONDOWN, gapPoint, MK_LBUTTON);
        Mouse(page.Strip, WM_MOUSEMOVE, new Point(gapPoint.X - 40, gapPoint.Y), MK_LBUTTON);
        Mouse(page.Strip, WM_LBUTTONUP, new Point(gapPoint.X - 40, gapPoint.Y), 0);

        Assert.Equal(40, page.Strip.ScrollOffset);
    });

    [Fact]
    public void A_press_whose_release_was_lost_does_not_drag_on_hover() => Sta.Run(() =>
    {
        using var page = new Page();
        page.Strip.DragToScroll = true;
        var chip = page.Chip(1);

        var start = new Point(chip.Width / 2, chip.Height / 2);
        Mouse(chip, WM_LBUTTONDOWN, start, MK_LBUTTON);
        chip.Capture = false;                                                       // a modal window, Alt+Tab
        var stripPoint = page.Strip.PointToClient(chip.PointToScreen(start));
        Mouse(page.Strip, WM_MOUSEMOVE, new Point(stripPoint.X - 30, stripPoint.Y), 0);

        Assert.Equal(0, page.Strip.ScrollOffset);
        Assert.False(page.Strip.Capture);
    });

    [Fact]
    public void Dragging_a_right_to_left_strip_follows_the_pointer() => Sta.Run(() =>
    {
        using var page = new Page();
        page.Strip.RightToLeft = RightToLeft.Yes;
        page.Strip.DragToScroll = true;
        Application.DoEvents();
        var chip = page.Chip(1);

        // Right to left the first chip sits at the right; the hidden chips are on the left, so the pointer drags right.
        var start = new Point(chip.Width / 2, chip.Height / 2);
        Mouse(chip, WM_LBUTTONDOWN, start, MK_LBUTTON);
        Mouse(chip, WM_MOUSEMOVE, new Point(start.X + 30, start.Y), MK_LBUTTON);
        Assert.Equal(30, page.Strip.ScrollOffset);
        Mouse(page.Strip, WM_LBUTTONUP, Point.Empty, 0);
    });

    [Fact]
    public void A_chip_removed_while_pressed_does_not_leave_a_drag_behind() => Sta.Run(() =>
    {
        using var page = new Page();
        page.Strip.DragToScroll = true;
        var chip = page.Chip(1);

        var start = new Point(chip.Width / 2, chip.Height / 2);
        var stripPoint = page.Strip.PointToClient(chip.PointToScreen(start));
        Mouse(chip, WM_LBUTTONDOWN, start, MK_LBUTTON);
        page.Strip.Controls.Remove(chip);
        chip.Dispose();
        Mouse(page.Strip, WM_MOUSEMOVE, new Point(stripPoint.X - 30, stripPoint.Y), 0);

        Assert.Equal(0, page.Strip.ScrollOffset);
    });

    // ---- H1 / Ö5: from one hover card to the next icon ----

    [Fact]
    public void A_hover_card_closes_at_once_when_the_pointer_rests_on_another_hover_anchor() => Sta.Run(() =>
    {
        using var form = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(40, 40), ClientSize = new Size(300, 120) };
        var a = new TwInfoTip { Title = "OEE", Description = "A", Location = new Point(20, 20) };
        var b = new TwInfoTip { Title = "MTBF", Description = "B", Location = new Point(60, 20) };
        form.Controls.AddRange(new Control[] { a, b });
        form.Show();
        Application.DoEvents();
        var cardA = Popover(a);
        var cardB = Popover(b);

        var t0 = DateTime.UtcNow;
        var insideA = a.PointToScreen(new Point(5, 5));
        var insideB = b.PointToScreen(new Point(5, 5));
        cardA.BeginHover(a, t0);
        cardA.HoverTick(insideA, t0.AddMilliseconds(320));
        Assert.True(a.IsOpen);

        // The pointer moves onto B while A's card is open (B gets no MouseEnter): A closes without its close delay.
        cardA.HoverTick(insideB, t0.AddMilliseconds(400));
        Assert.False(a.IsOpen);

        // B opens 300 ms after the pointer reached it, as when no card had been open.
        cardB.HoverTick(insideB, t0.AddMilliseconds(650));
        Assert.False(b.IsOpen);
        cardB.HoverTick(insideB, t0.AddMilliseconds(710));
        Assert.True(b.IsOpen);
        b.HideCard();
    });

    [Fact]
    public void A_hover_card_keeps_its_close_delay_when_the_pointer_is_on_no_anchor() => Sta.Run(() =>
    {
        using var form = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(40, 40), ClientSize = new Size(300, 120) };
        var a = new TwInfoTip { Title = "OEE", Description = "A", Location = new Point(20, 20) };
        form.Controls.Add(a);
        form.Show();
        Application.DoEvents();
        var cardA = Popover(a);

        var t0 = DateTime.UtcNow;
        cardA.BeginHover(a, t0);
        cardA.HoverTick(a.PointToScreen(new Point(5, 5)), t0.AddMilliseconds(320));
        var outside = form.PointToScreen(new Point(250, 100));
        cardA.HoverTick(outside, t0.AddMilliseconds(400));
        Assert.True(a.IsOpen);
        cardA.HoverTick(outside, t0.AddMilliseconds(710));
        Assert.False(a.IsOpen);
    });

    // ---- Ö2 / Ö3: row lock query and cell lock ----

    private static DataGridView LockGrid(Form form, out TwSelectColumn line)
    {
        var table = new System.Data.DataTable();
        table.Columns.Add("Line", typeof(string));
        table.Columns.Add("Note", typeof(string));
        table.Columns.Add("Plain", typeof(string));
        table.Rows.Add("P1", "a", "x");
        table.Rows.Add("P2", "b", "y");
        table.Rows.Add("P1", "c", "z");
        var grid = new DataGridView { Dock = DockStyle.Fill, AutoGenerateColumns = false, AllowUserToAddRows = false };
        line = new TwSelectColumn { DataPropertyName = "Line", Width = 120 };
        line.Items.AddRange(new object[] { "P1", "P2" });
        grid.Columns.Add(line);
        grid.Columns.Add(new TwTextColumn { DataPropertyName = "Note", Width = 120, EditOnFocus = false });
        grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Plain", Width = 120 });
        grid.DataSource = table;
        form.Controls.Add(grid);
        form.Show();
        form.Activate();
        Application.DoEvents();
        return grid;
    }

    private static Form GridForm() =>
        new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-3000, -3000), ClientSize = new Size(500, 300) };

    [Fact]
    public void IsRowLocked_answers_with_the_row_lock() => Sta.Run(() =>
    {
        using var form = GridForm();
        var grid = LockGrid(form, out _);
        Assert.False(TwGrid.IsRowLocked(grid, 1));

        TwGrid.SetRowLock(grid, row => row == 1);
        Assert.True(TwGrid.IsRowLocked(grid, 1));
        Assert.False(TwGrid.IsRowLocked(grid, 0));
        Assert.False(TwGrid.IsRowLocked(grid, -1));                                // a shared row is not asked
        Assert.False(TwGrid.IsRowLocked(grid, 99));
        Assert.Throws<ArgumentNullException>(() => TwGrid.IsRowLocked(null!, 0));
    });

    [Fact]
    public void IsCellLocked_combines_the_row_lock_the_cell_lock_and_LockedFor() => Sta.Run(() =>
    {
        using var form = GridForm();
        var grid = LockGrid(form, out var line);
        line.LockedFor = row => row == 2;
        TwGrid.SetRowLock(grid, row => row == 1);
        TwGrid.SetCellLock(grid, (row, column) => row == 0 && column == 1);

        Assert.True(TwGrid.IsCellLocked(grid, 1, 2));                               // row lock
        Assert.True(TwGrid.IsCellLocked(grid, 0, 1));                               // cell lock
        Assert.False(TwGrid.IsCellLocked(grid, 0, 0));
        Assert.True(TwGrid.IsCellLocked(grid, 2, 0));                               // the select column's LockedFor
        Assert.False(TwGrid.IsCellLocked(grid, 2, 1));
        Assert.False(TwGrid.IsRowLocked(grid, 0));                                  // a locked cell does not lock its row
    });

    [Fact]
    public void Cell_lock_cancels_editing_and_keeps_the_list_closed_only_in_that_cell() => Sta.Run(() =>
    {
        using var form = GridForm();
        var grid = LockGrid(form, out var line);
        Func<int, int, bool> locked = (row, column) => row == 1 && column is 0 or 1;
        TwGrid.SetCellLock(grid, locked);
        Assert.Same(locked, TwGrid.GetCellLock(grid));

        grid.CurrentCell = grid[1, 1];
        Assert.False(grid.BeginEdit(true));                                         // the text cell
        grid.CurrentCell = grid[2, 1];
        Assert.True(grid.BeginEdit(true));                                          // same row, unlocked cell
        grid.EndEdit();
        grid.CurrentCell = grid[1, 0];
        Assert.True(grid.BeginEdit(true));
        grid.EndEdit();

        ((TwSelectCell)grid[0, 1]).ShowDropDown(1);
        Assert.Null(TwSelectCell.OpenMenu);
        Assert.True(line.IsLockedAt(1));
        Assert.False(line.IsLockedAt(0));

        TwGrid.SetCellLock(grid, null);
        Assert.Null(TwGrid.GetCellLock(grid));
        grid.CurrentCell = grid[1, 1];
        Assert.True(grid.BeginEdit(true));
        grid.EndEdit();
    });

    [Fact]
    public void Removing_the_cell_lock_keeps_the_row_lock() => Sta.Run(() =>
    {
        using var form = GridForm();
        var grid = LockGrid(form, out _);
        TwGrid.SetRowLock(grid, row => row == 1);
        TwGrid.SetCellLock(grid, (row, column) => row == 0);
        TwGrid.SetCellLock(grid, null);

        Assert.True(TwGrid.IsRowLocked(grid, 1));
        grid.CurrentCell = grid[1, 1];
        Assert.False(grid.BeginEdit(true));
        grid.CurrentCell = grid[1, 0];
        Assert.True(grid.BeginEdit(true));
        grid.EndEdit();
    });

    [Fact]
    public void Setting_a_cell_lock_ends_an_edit_in_a_cell_it_locks() => Sta.Run(() =>
    {
        using var form = GridForm();
        var grid = LockGrid(form, out _);
        grid.CurrentCell = grid[1, 0];
        Assert.True(grid.BeginEdit(true));

        TwGrid.SetCellLock(grid, (row, column) => row == 0 && column == 1);
        Assert.False(grid.IsCurrentCellInEditMode);
    });

    // ---- Ö4: PreserveLayout with TwAutoTheme ----

    private static readonly string NoThemeFile = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "formwind-no-theme-" + Guid.NewGuid().ToString("N") + ".json");

    private static void WithAutoTheme(Action action) => Sta.Run(() =>
    {
        TwAutoTheme.Install(NoThemeFile);
        try
        {
            action();
        }
        finally
        {
            TwAutoTheme.Uninstall();
            TwAutoTheme.PreserveLayout = false;
        }
    });

    private static Form DesignerForm(out Button button, out TextBox text)
    {
        var form = new Form { StartPosition = FormStartPosition.Manual, Location = new Point(-10000, -10000), ShowInTaskbar = false, ClientSize = new Size(300, 200) };
        button = new Button { Location = new Point(10, 10), Size = new Size(75, 23), Padding = new Padding(1) };
        text = new TextBox { Location = new Point(10, 50), Size = new Size(120, 20) };
        form.Controls.Add(button);
        form.Controls.Add(text);
        return form;
    }

    [Fact]
    public void Without_PreserveLayout_the_automatic_classes_change_the_designer_layout() => WithAutoTheme(() =>
    {
        using var form = DesignerForm(out var button, out _);
        form.Show();
        Assert.NotEqual(new Padding(1), button.Padding);                            // the guard below means something
        form.Close();
    });

    [Fact]
    public void TwAutoTheme_PreserveLayout_keeps_the_designer_layout_of_every_form() => WithAutoTheme(() =>
    {
        TwAutoTheme.PreserveLayout = true;
        using var form = DesignerForm(out var button, out var text);
        form.Show();

        Assert.True(TwAutoTheme.GetProvider(form)!.PreserveLayout);
        Assert.Equal(new Padding(1), button.Padding);
        Assert.Equal(new Size(75, 23), button.Size);
        Assert.Equal(new Size(120, 20).Width, text.Width);
        form.Close();
    });

    [Fact]
    public void FormAttached_comes_before_the_classes_so_a_form_can_preserve_its_layout() => WithAutoTheme(() =>
    {
        using var form = DesignerForm(out var button, out _);
        string? automaticWhenAttached = "not raised";
        EventHandler<TwAutoThemeEventArgs> handler = (_, e) =>
        {
            if (e.Form != form) return;
            automaticWhenAttached = e.Provider.GetAutomaticClasses(button);
            e.Provider.PreserveLayout = true;
        };
        TwAutoTheme.FormAttached += handler;
        try
        {
            form.Show();
        }
        finally
        {
            TwAutoTheme.FormAttached -= handler;
        }

        Assert.True(string.IsNullOrEmpty(automaticWhenAttached), "the classes were applied before FormAttached: " + automaticWhenAttached);
        Assert.Equal(new Padding(1), button.Padding);
        Assert.False(string.IsNullOrEmpty(TwAutoTheme.GetProvider(form)!.GetAutomaticClasses(button)));
        form.Close();
    });

    [Fact]
    public void A_FormAttached_handler_can_still_turn_AutoStyle_off() => WithAutoTheme(() =>
    {
        using var form = DesignerForm(out var button, out _);
        EventHandler<TwAutoThemeEventArgs> handler = (_, e) =>
        {
            if (e.Form == form) e.Provider.AutoStyle = false;
        };
        TwAutoTheme.FormAttached += handler;
        try
        {
            form.Show();
        }
        finally
        {
            TwAutoTheme.FormAttached -= handler;
        }

        var provider = TwAutoTheme.GetProvider(form)!;
        Assert.False(provider.AutoStyle);
        Assert.True(string.IsNullOrEmpty(provider.GetAutomaticClasses(button)));
        Assert.Equal(new Padding(1), button.Padding);
        form.Close();
    });

    [Fact]
    public void PreserveLayout_leaves_out_the_layout_classes_inside_components() => Sta.Run(() =>
    {
        using var provider = new TailwindProvider { PreserveLayout = true };
        using var button = new TwButton { Size = new Size(100, 30), Padding = new Padding(2) };
        provider.SetClasses(button, "btn btn-primary");

        Assert.Equal(new Size(100, 30), button.Size);
        Assert.Equal(new Padding(2), button.Padding);
        Assert.Equal(System.Drawing.ColorTranslator.FromHtml("#2563eb").ToArgb(), button.BackColor.ToArgb());
    });

    private static TwPopover Popover(TwInfoTip tip) =>
        (TwPopover)typeof(TwInfoTip).GetField("_popover", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(tip)!;
}
