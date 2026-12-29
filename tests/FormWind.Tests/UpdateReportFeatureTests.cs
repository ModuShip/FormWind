using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Windows.Forms;
using FormWind.Tests.Performance;
using Xunit;

namespace FormWind.Tests;

/// <summary>
/// The 0.2.0 update report, performance and additions: capture budget, GDI shadow blending, timeline lanes and intervals,
/// heatmap dimming and totals, text block, chip dot, modeless sheets and hyphenated color names.
/// </summary>
[Collection(UiCollection.Name)]
public class UpdateReportFeatureTests
{
    private static Form NewForm(int width = 640, int height = 400) => new Form
    {
        ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(100, 100), ClientSize = new Size(width, height),
    };

    private static void Pump()
    {
        for (int i = 0; i < 3; i++) Application.DoEvents();
    }

    private static Bitmap Draw(Control control)
    {
        var picture = new Bitmap(control.Width, control.Height);
        control.DrawToBitmap(picture, new Rectangle(Point.Empty, control.Size));
        return picture;
    }

    private static void WithoutMotion(Action action)
    {
        bool enabled = TwMotion.Enabled;
        TwMotion.Enabled = false;
        try { action(); }
        finally { TwMotion.Enabled = enabled; }
    }

    // ---- P1: capture budget ----

    private static List<string> CaptureSources(int transitions, int? maxCaptureMs)
    {
        using var form = NewForm();
        var page = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
        form.Controls.Add(page);
        form.Show();
        Pump();
        var sources = new List<string>();
        EventHandler<TwTransitionEventArgs> listener = (_, e) => sources.Add(e.CaptureSource);
        TwDiagnostics.TransitionCompleted += listener;
        try
        {
            for (int i = 0; i < transitions; i++)
                TwTransition.CrossFade(page, () => { }, new TwMotionOptions { DurationMs = 30, Capture = TwTransitionCapture.Drawing, MaxCaptureMs = maxCaptureMs });
        }
        finally
        {
            TwDiagnostics.TransitionCompleted -= listener;
        }
        return sources;
    }

    [Fact]
    public void Transition_after_a_capture_over_the_budget_goes_without_a_picture_and_measures_again_later() => Sta.Run(() =>
        // Hiçbir yakalama 0 ms'ye sığmaz.
        Assert.Equal(new[] { "DrawToBitmap", "Background", "Background", "Background", "Background", "Background", "DrawToBitmap" }, CaptureSources(7, 0)));

    [Theory]
    [InlineData(null)]
    [InlineData(60_000)]
    public void Capture_within_the_budget_is_always_taken(int? budget) => Sta.Run(() =>
        Assert.All(CaptureSources(3, budget), source => Assert.Equal("DrawToBitmap", source)));

    [Fact]
    public void Capture_budget_cannot_be_negative() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new TwMotionOptions { MaxCaptureMs = -1 });

    // ---- P2: shadows blended with GDI ----

    private sealed class BufferedPanel : Panel
    {
        public BufferedPanel() => DoubleBuffered = true;
    }

    private static (Bitmap Picture, long Readbacks) Shadowed(Panel parent, PaintEventHandler? before = null)
    {
        using var provider = new TailwindProvider();
        using var form = NewForm(320, 220);
        parent.Dock = DockStyle.Fill;
        parent.BackColor = Color.FromArgb(230, 238, 250);
        if (before != null) parent.Paint += before;
        form.Controls.Add(parent);
        var card = new Panel { Bounds = new Rectangle(40, 40, 200, 100) };
        parent.Controls.Add(card);
        provider.SetClasses(card, "bg-white rounded-lg shadow-lg ring-2 ring-blue-500/50");
        form.Show();
        Pump();
        long readbacks = TwDiagnostics.ShadowParentReadbacks;
        var picture = Draw(parent);
        return (picture, TwDiagnostics.ShadowParentReadbacks - readbacks);
    }

    [Fact]
    public void Shadow_on_an_unbuffered_parent_looks_the_same_and_reads_nothing_back() => Sta.Run(() =>
    {
        var (gdi, readbacks) = Shadowed(new Panel());
        var (gdiPlus, _) = Shadowed(new BufferedPanel());
        using (gdi)
        using (gdiPlus)
        {
            Assert.Equal(0, readbacks);
            int shaded = 0;
            for (int y = 0; y < gdi.Height; y++)
            {
                for (int x = 0; x < gdi.Width; x++)
                {
                    Color a = gdi.GetPixel(x, y), b = gdiPlus.GetPixel(x, y);
                    // İki harmanlayıcı yuvarlamada en çok bir-iki ton ayrılır.
                    Assert.True(Math.Abs(a.R - b.R) <= 2 && Math.Abs(a.G - b.G) <= 2 && Math.Abs(a.B - b.B) <= 2, $"{x},{y}: {a} / {b}");
                    if (a.ToArgb() != Color.FromArgb(230, 238, 250).ToArgb()) shaded++;
                }
            }
            Assert.True(shaded > 200 * 100, "no shadow: " + shaded);
        }
    });

    [Fact]
    public void Shadow_follows_a_transform_left_on_the_graphics() => Sta.Run(() =>
    {
        var (picture, readbacks) = Shadowed(new Panel(), (_, e) => e.Graphics.TranslateTransform(0, 1));
        using (picture) Assert.True(readbacks > 0);   // GDI dönüşümü izlemez: GDI+ yolu
    });

    // ---- E1, E2: timeline ----

    private static readonly DateTime Day = new DateTime(2026, 9, 1);

    private sealed class KeyTimeline : TwTimeline
    {
        public void Key(Keys key) => OnKeyDown(new KeyEventArgs(key));
    }

    private static KeyTimeline LaneTimeline(int height) => new KeyTimeline
    {
        Size = new Size(600, height), AnimateOnShow = false, AnimateChanges = false,
        Items =
        {
            new TwTimelineEvent(Day, 10, "A1") { Lane = "Spindle" },
            new TwTimelineEvent(Day.AddDays(10), 20, "A2") { Lane = "Spindle" },
            new TwTimelineEvent(Day.AddDays(10), 5, "B1") { Lane = "Coolant" },
            new TwTimelineEvent(Day.AddDays(20), 15, "B2") { Lane = "Coolant" },
        },
    };

    [Fact]
    public void Lanes_draw_events_on_their_own_rows_over_one_time_axis() => Sta.Run(() =>
    {
        using var timeline = LaneTimeline(200);

        var (_, _, _, centers, _) = timeline.ComputeLayout();
        Assert.Equal(centers[0].Y, centers[1].Y);
        Assert.Equal(centers[2].Y, centers[3].Y);
        Assert.True(centers[2].Y > centers[0].Y + 60);
        Assert.Equal(centers[1].X, centers[2].X, 3);          // aynı gün, aynı yer
        Assert.Equal(new[] { "Spindle", "Coolant" }, timeline.ComputeRows().Names);
        Assert.Equal(2, timeline.ItemAt(Point.Round(centers[2])));

        timeline.Lanes = new[] { "Coolant", "Hydraulics" };
        Assert.Equal(new[] { "Coolant", "Hydraulics", "Spindle" }, timeline.ComputeRows().Names);
        Assert.StartsWith("Coolant, B1, ", timeline.GetItemText(2));
        using var picture = Draw(timeline);
    });

    [Theory]
    [InlineData(200, true, true)]
    [InlineData(130, false, true)]
    [InlineData(80, false, false)]
    [InlineData(6, false, false)]
    public void Lanes_give_up_dates_then_values_when_the_height_is_short(int height, bool dates, bool values) => Sta.Run(() =>
    {
        using var timeline = LaneTimeline(height);

        var rows = timeline.ComputeRows();

        Assert.Equal(dates, rows.ShowDates);
        Assert.Equal(values, rows.ShowValues);
        Assert.True(rows.MaxRadius >= 1);
        using var picture = Draw(timeline);
    });

    [Fact]
    public void Up_and_down_keys_move_to_the_nearest_event_of_the_next_lane() => Sta.Run(() =>
    {
        using var timeline = LaneTimeline(200);
        timeline.HoverIndex = 1;

        timeline.Key(Keys.Down);
        Assert.Equal(2, timeline.HoverIndex);
        timeline.Key(Keys.Down);
        Assert.Equal(2, timeline.HoverIndex);
        timeline.Key(Keys.Up);
        Assert.Equal(1, timeline.HoverIndex);
    });

    private static string Describe(IReadOnlyList<float> places, params int[] days) =>
        string.Join(" ", TwTimeline.GroupIntervals(places, days.Select(d => Day.AddDays(d)).ToList(),
            (count, average) => count + "x" + average.TotalDays, text => 20).Select(l => l.From + "-" + l.To + ":" + l.Text));

    [Fact]
    public void Narrow_intervals_are_written_together_with_their_average()
    {
        Assert.Equal("0-1:1x5 1-2:1x3", Describe(new float[] { 0, 50, 80 }, 0, 5, 8));
        Assert.Equal("0-2:2x2 2-3:1x9", Describe(new float[] { 0, 12, 24, 100 }, 0, 1, 4, 13));   // dar olan sonrakiyle
        Assert.Equal("0-2:2x3", Describe(new float[] { 0, 50, 60 }, 0, 5, 6));                      // sonda kalan öncekiyle
        Assert.Equal("0-2:", Describe(new float[] { 0, 5, 10 }, 0, 1, 2));                           // hiç sığmıyor: yalnız köprü
        Assert.Equal("", Describe(new float[] { 0 }, 0));
    }

    [Fact]
    public void Intervals_are_drawn_under_the_values_in_the_format_given() => Sta.Run(() =>
    {
        using var timeline = LaneTimeline(260);
        using var plain = Draw(timeline);
        var spans = new List<TimeSpan>();
        timeline.IntervalFormat = span => { spans.Add(span); return "x"; };
        timeline.ShowIntervals = true;

        using var picture = Draw(timeline);

        Assert.True(timeline.ComputeRows().ShowIntervals);
        Assert.NotEmpty(spans);
        Assert.All(spans, span => Assert.Equal(TimeSpan.FromDays(10), span));
        Assert.False(Same(plain, picture));
        timeline.IntervalFormat = null;
        using var defaults = Draw(timeline);
    });

    private static bool Same(Bitmap a, Bitmap b)
    {
        for (int y = 0; y < a.Height; y++)
            for (int x = 0; x < a.Width; x++)
                if (a.GetPixel(x, y) != b.GetPixel(x, y)) return false;
        return true;
    }

    // ---- E3, E4: heatmap ----

    private static TwHeatmap Heatmap()
    {
        var heatmap = new TwHeatmap { Size = new Size(400, 200), AnimateOnShow = false, AnimateChanges = false, HighColor = Color.Red, ValueFormat = "0" };
        heatmap.SetData(new[] { "L1", "L2", "L3" }, new[] { "Mon", "Tue" }, new[,] { { 1, 2 }, { double.NaN, 40 }, { double.NaN, double.NaN } });
        return heatmap;
    }

    [Fact]
    public void Dimmed_cells_fade_toward_the_surface_and_the_others_keep_their_shade() => Sta.Run(() =>
    {
        using var heatmap = Heatmap();
        using (Draw(heatmap)) { }
        var before = heatmap.PaintedCellColor(1, 1)!.Value;

        heatmap.IsDimmed = (row, _) => row == 1;
        using (Draw(heatmap)) { }

        Assert.True(heatmap.PaintedCellColor(1, 1)!.Value.G > before.G + 100, heatmap.PaintedCellColor(1, 1).ToString());
        Assert.Equal(heatmap.GetCellColor(2).ToArgb(), heatmap.PaintedCellColor(0, 1)!.Value.ToArgb());
    });

    [Fact]
    public void Totals_leave_missing_values_out_and_take_their_room_from_the_grid() => Sta.Run(() =>
    {
        using var heatmap = Heatmap();
        var grid = heatmap.ComputeLayout().Grid;
        heatmap.ShowRowTotals = heatmap.ShowColumnTotals = true;

        Assert.Equal(3, heatmap.GetRowTotal(0));
        Assert.Equal(40, heatmap.GetRowTotal(1));
        Assert.True(double.IsNaN(heatmap.GetRowTotal(2)));
        Assert.Equal(42, heatmap.GetColumnTotal(1));
        var layout = heatmap.ComputeLayout();
        Assert.True(layout.Grid.Right < grid.Right && layout.Grid.Bottom < grid.Bottom);
        Assert.Equal(-1, heatmap.ItemAt(new Point(layout.Grid.Right + 4, layout.Grid.Top + 4)));
        Assert.EndsWith(TwTexts.Current.Total + ": 43", heatmap.AccessibilityObject.Value);
        using var picture = Draw(heatmap);

        // Sabit hücre boyunda tercih edilen boyut toplamları da kapsar.
        heatmap.CellSize = new Size(20, 20);
        var with = heatmap.GetPreferredSize(Size.Empty);
        heatmap.ShowRowTotals = heatmap.ShowColumnTotals = false;
        var without = heatmap.GetPreferredSize(Size.Empty);
        Assert.True(with.Width > without.Width && with.Height > without.Height);
    });

    // ---- E5: text block ----

    private const string LongText = "Mean time between two failures of the same machine, measured over the chosen period and without planned stops.";

    [Fact]
    public void Text_block_height_follows_its_wrapped_text() => Sta.Run(() =>
    {
        using var form = NewForm();
        var block = new TwTextBlock { Width = 400 };
        form.Controls.Add(block);
        block.Paragraphs.Add("MTBF", TwTextParagraphKind.Heading);
        block.Paragraphs.Add(LongText);
        block.Paragraphs.Add("Hours", TwTextParagraphKind.Muted);
        form.Show();
        int wide = block.Height;

        block.Width = 150;
        Assert.Equal(150, block.Width);
        Assert.True(block.Height > wide, block.Height + " / " + wide);
        var (places, height) = block.Measure(block.Width);
        Assert.Equal(height, block.Height);
        Assert.True(places[1].Top - places[0].Bottom < places[2].Top - places[1].Bottom);   // başlık paragrafına yakın

        block.Dock = DockStyle.Top;
        Assert.Equal(form.ClientSize.Width, block.Width);
        Assert.Equal(block.Measure(block.Width).Height, block.Height);
        block.AutoSize = false;
        block.Dock = DockStyle.None;
        block.Size = new Size(100, 30);
        Assert.Equal(new Size(100, 30), block.Size);
    });

    [Fact]
    public void Text_block_draws_lines_of_its_text_until_it_has_paragraphs() => Sta.Run(() =>
    {
        using var block = new TwTextBlock { Width = 300, Text = "One\r\n\r\nTwo" };
        Assert.Equal(2, block.Measure(300).Places.Count);
        Assert.Equal("One" + Environment.NewLine + "Two", block.AccessibilityObject.Name);
        Assert.Equal(AccessibleRole.StaticText, block.AccessibilityObject.Role);

        block.Paragraphs.Reset(new[] { new TwTextParagraph("Three") });
        Assert.Single(block.Measure(300).Places);
        Assert.Throws<ArgumentException>(() => block.Paragraphs.Reset(new TwTextParagraph[] { null! }));
        Assert.Throws<ArgumentNullException>(() => block.Paragraphs.Add((TwTextParagraph)null!));
        Assert.Single(block.Paragraphs);
    });

    [Fact]
    public void Text_block_takes_heading_muted_and_gap_classes() => Sta.Run(() =>
    {
        using var provider = new TailwindProvider();
        using var form = NewForm();
        var block = new TwTextBlock { Width = 300, BackColor = Color.White };
        block.Paragraphs.Add("Heading", TwTextParagraphKind.Heading);
        block.Paragraphs.Add("Body");
        form.Controls.Add(block);
        form.Show();
        int before = block.Height;

        provider.SetClasses(block, "bg-white text-black label:text-2xl label:text-[#ff0000] gap-10");

        Assert.Equal(40, block.ParagraphGap);
        Assert.True(block.Height > before);
        using var picture = Draw(block);
        Assert.True(Enumerable.Range(0, picture.Width).Any(x => Enumerable.Range(0, picture.Height)
            .Any(y => picture.GetPixel(x, y) is { R: > 200, G: < 90, B: < 90 })), "no red heading");
    });

    // ---- E6: chip ----

    [Fact]
    public void Checked_chip_keeps_its_dot_when_asked() => Sta.Run(() =>
    {
        using var chip = new TwChip { Text = "Arıza", Checkable = true, DotColor = Color.Red, BackColor = Color.White, ForeColor = Color.Black };
        bool HasDot()
        {
            using var picture = Draw(chip);
            return picture.GetPixel(chip.Padding.Left + chip.GetPreferredSize(Size.Empty).Height / 6, picture.Height / 2) is { R: > 200, G: < 60 };
        }
        Assert.True(HasDot());
        int width = chip.GetPreferredSize(Size.Empty).Width;

        chip.Checked = true;
        Assert.False(HasDot());
        chip.KeepDotWhenChecked = true;
        Assert.True(HasDot());
        Assert.Equal(width, chip.GetPreferredSize(Size.Empty).Width);
        // Noktası olmayan çip onay işaretini gösterir.
        chip.DotColor = Color.Empty;
        Assert.NotEqual(width, chip.GetPreferredSize(Size.Empty).Width);
    });

    // ---- A1: modeless sheets ----

    private static Form Framed(string text = "Sheet") => new Form { ShowInTaskbar = false, ClientSize = new Size(300, 200), Text = text };

    [Fact]
    public void Modeless_form_is_a_sheet_until_it_is_closed() => Sta.Run(() => WithoutMotion(() =>
    {
        using var host = NewForm();
        host.Show();
        var sheet = Framed();

        TwSheet.Show(sheet, host);
        Pump();
        Assert.True(TwSheet.IsSheet(sheet));
        Assert.False(sheet.Modal);
        Assert.Equal(FormBorderStyle.None, sheet.FormBorderStyle);
        Assert.Equal(new Size(300, 200), sheet.ClientSize);
        var backdrop = TwSheet.BackdropOf(sheet)!;
        Assert.Equal(host.RectangleToScreen(host.ClientRectangle), backdrop.Bounds);
        Assert.True(host.Enabled);

        sheet.Close();
        Pump();
        Assert.False(TwSheet.IsSheet(sheet));
        Assert.True(backdrop.IsDisposed);
        Assert.True(sheet.IsDisposed);
    }));

    [Fact]
    public void Hidden_or_disposed_modeless_sheet_leaves_no_backdrop() => Sta.Run(() => WithoutMotion(() =>
    {
        using var host = NewForm();
        host.Show();
        using var sheet = Framed();
        TwSheet.Show(sheet, host);
        var backdrop = TwSheet.BackdropOf(sheet)!;

        sheet.Hide();
        Assert.False(TwSheet.IsSheet(sheet));
        Assert.True(backdrop.IsDisposed);
        Assert.Equal(FormBorderStyle.Sizable, sheet.FormBorderStyle);

        TwSheet.Show(sheet, host);
        backdrop = TwSheet.BackdropOf(sheet)!;
        sheet.Dispose();
        Assert.True(backdrop.IsDisposed);
    }));

    [Fact]
    public void Modeless_sheet_stays_a_sheet_while_its_owner_is_minimized() => Sta.Run(() => WithoutMotion(() =>
    {
        using var host = NewForm();
        host.Show();
        using var sheet = Framed();
        TwSheet.Show(sheet, host);
        Pump();

        host.WindowState = FormWindowState.Minimized;
        Pump();
        host.WindowState = FormWindowState.Normal;
        Pump();

        Assert.True(TwSheet.IsSheet(sheet));
        Assert.Equal(FormBorderStyle.None, sheet.FormBorderStyle);
        var area = host.RectangleToScreen(host.ClientRectangle);
        Assert.True(area.Contains(sheet.Bounds), area + " / " + sheet.Bounds);
        Assert.Equal(new Size(300, 200), sheet.ClientSize);
    }));

    [Fact]
    public void Modeless_sheet_without_dimming_does_not_cover_its_owner() => Sta.Run(() => WithoutMotion(() =>
    {
        using var host = NewForm();
        host.Show();
        using var sheet = Framed();
        TwSheet.Show(sheet, host, new TwSheetOptions { DimOpacity = 0 });
        Assert.True(TwSheet.IsSheet(sheet));
        Assert.Null(TwSheet.BackdropOf(sheet));
        sheet.Close();
    }));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Attached_owner_turns_modeless_forms_into_sheets_only_when_asked(bool include) => Sta.Run(() => WithoutMotion(() =>
    {
        using var host = NewForm();
        host.Show();
        TwSheet.Attach(host, new TwSheetOptions { IncludeModeless = include, Filter = f => f.Text != "Not" });
        using var framed = Framed();
        using var popup = new Form { ShowInTaskbar = false, FormBorderStyle = FormBorderStyle.None };
        using var filtered = Framed("Not");

        framed.Show(host);
        popup.Show(host);
        filtered.Show(host);

        Assert.Equal(include, TwSheet.IsSheet(framed));
        Assert.False(TwSheet.IsSheet(popup));
        Assert.False(TwSheet.IsSheet(filtered));
    }));

    // ---- A3: color names ----

    [Theory]
    [InlineData("crit-tx")]
    [InlineData("tx3")]
    [InlineData("ui-card-2x")]
    [InlineData("t-line")]
    public void Color_name_may_have_hyphens_and_digits(string name)
    {
        var theme = new TwTheme();
        theme.SetColor(name, Color.Red, Color.Blue);
        theme.SetColor(name, "500", Color.Lime);

        var style = theme.Parse($"bg-{name} border-{name}-500 ring-offset-{name} hover:text-{name}/50");

        Assert.Empty(style.Unknown);
        Assert.Equal(Color.Red.ToArgb(), style.Resolve(TwState.None).BackColor!.Value.ToArgb());
        Assert.Equal(Color.Blue.ToArgb(), style.Resolve(TwState.Dark).BackColor!.Value.ToArgb());
        Assert.Equal(Color.Lime.ToArgb(), style.Resolve(TwState.None).BorderColor!.Value.ToArgb());
        Assert.Equal(128, style.Resolve(TwState.Hover).ForeColor!.Value.A, 1.0);
    }

    [Theory]
    [InlineData("crit-")]
    [InlineData("-crit")]
    [InlineData("crit--tx")]
    [InlineData("crit-500")]
    [InlineData("3tx")]
    [InlineData("Crit")]
    [InlineData("crit\n")]
    public void Color_name_that_reads_as_a_shade_or_breaks_the_rule_is_rejected(string name) =>
        Assert.Throws<ArgumentException>(() => new TwTheme().SetColor(name, Color.Red));

    [Fact]
    public void Utilities_with_hyphens_still_work_beside_hyphenated_colors()
    {
        var theme = new TwTheme();
        theme.SetColor("crit-tx", Color.Red);
        var parsed = theme.Parse("bg-gradient-to-r from-crit-tx to-blue-500 border-t-2 ring-offset-2 text-2xl shadow-lg");
        Assert.Empty(parsed.Unknown);
        Assert.Equal(TwGradientDirection.ToRight, parsed.Resolve(TwState.None).GradientDirection);
    }

#if NETFRAMEWORK   // Showcase yalnız net472 hedefinde başvurulur
    /// <summary>The classes the gallery prints under each control are the ones it applies, so a typo would teach a wrong name.</summary>
    [Fact]
    public void The_gallery_shows_only_known_classes() => Sta.Run(() => WithoutMotion(() =>
    {
        using var form = new FormWind.Showcase.GalleryForm { ShowInTaskbar = false };
        form.Show();
        Pump();

        var cards = form.Controls.OfType<FlowLayoutPanel>().Single().Controls.OfType<TwPanel>().ToList();
        Assert.True(cards.Count >= 20, "cards: " + cards.Count);
        var classes = cards.Select(card => card.Controls.OfType<Label>().Last().Text).ToList();
        Assert.Empty(classes.SelectMany(text => new TwTheme().Parse(text).Unknown));
    }));
#endif
}
