using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace FormWind;

// Şeritler (her grup kendi satırında) ve ardışık olaylar arasındaki aralık etiketleri.
public partial class TwTimeline
{
    private IReadOnlyList<string> _lanes = Array.Empty<string>();
    private bool _showIntervals;
    private Func<TimeSpan, string>? _intervalFormat;

    /// <summary>
    /// The lanes from top to bottom, by the names events use in <see cref="TwTimelineEvent.Lane"/>; a lane without events is
    /// drawn empty. Lanes of events that are not listed follow in the order they first appear, so the list can stay empty
    /// (the default) when that order is fine. The lanes share the height: when it is not enough for the dates above the dots
    /// and the values under them, the dates move to the ends of the axis and then the values are left out (hovering shows both).
    /// <code>
    /// timeline.Items.Add(new TwTimelineEvent(day, 22, "DR-24410") { Lane = "Spindle" });
    /// timeline.Items.Add(new TwTimelineEvent(day.AddDays(4), 31, "DR-24533") { Lane = "Coolant" });
    /// </code>
    /// </summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public IReadOnlyList<string> Lanes
    {
        get => _lanes;
        set
        {
            _lanes = (value ?? Array.Empty<string>()).ToArray();
            Invalidate();
        }
    }

    /// <summary>
    /// Writes the time between consecutive events (of the same lane) on a bridge under them, to show whether the gaps shrink.
    /// Intervals too narrow for their text are written together as their number and average ("3 × ~4 d"). It takes about 20
    /// pixels (96 DPI) below the values. Off by default.
    /// </summary>
    [Category("Appearance"), DefaultValue(false)]
    public bool ShowIntervals
    {
        get => _showIntervals;
        set
        {
            _showIntervals = value;
            Invalidate();
        }
    }

    /// <summary>
    /// Text of an interval; <c>null</c> (the default) writes whole days, hours or minutes (<see cref="TwTexts.IntervalDays"/>,
    /// <see cref="TwTexts.IntervalHours"/>, <see cref="TwTexts.IntervalMinutes"/>).
    /// </summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Func<TimeSpan, string>? IntervalFormat
    {
        get => _intervalFormat;
        set
        {
            _intervalFormat = value;
            Invalidate();
        }
    }

    // ---- Şeritlerin yerleşimi ----

    private bool HasLanes => _lanes.Count > 0 || Items.Any(e => e.Lane.Length > 0);

    /// <summary>The rows of the timeline: one per lane, or a single unnamed one.</summary>
    internal sealed class TimelineRows
    {
        public IReadOnlyList<string> Names = new[] { "" };
        public bool HasLanes, ShowDates = true, ShowValues = true, ShowIntervals;
        public int LineHeight;
        public float Left, Right, LabelLeft, LabelWidth, FirstDotY, RowHeight, MaxRadius, AxisTextTop, IntervalTop;

        public int Count => Names.Count;

        public float DotY(int row) => FirstDotY + row * RowHeight;

        public int IndexOf(string lane)
        {
            for (int i = 0; i < Names.Count; i++)
                if (string.Equals(Names[i], lane, StringComparison.Ordinal)) return i;
            return 0;
        }
    }

    internal TimelineRows ComputeRows()
    {
        float s = DpiScale, gap = 6 * s;
        int line = TextRenderer.MeasureText("Ag", Font, Size.Empty, Flags).Height;
        var content = Rectangle.FromLTRB(Padding.Left, Padding.Top, Math.Max(Padding.Left, Width - Padding.Right), Math.Max(Padding.Top, Height - Padding.Bottom));
        float radius = 9 * s, text = line + gap, interval = _showIntervals ? line + gap : 0;
        var rows = new TimelineRows
        {
            LineHeight = line, Left = content.Left, Right = content.Right, LabelLeft = content.Left, MaxRadius = radius,
            FirstDotY = content.Top + text + radius, ShowIntervals = _showIntervals,
        };
        // Şeritsiz çizelge üstten dizilir; sığmayan alt satır kırpılır.
        rows.IntervalTop = radius + text + gap / 2;
        if (!HasLanes) return rows;

        rows.HasLanes = true;
        rows.Names = _lanes.Concat(Items.Select(e => e.Lane)).Distinct().ToList();
        rows.LabelWidth = Math.Min(content.Width / 3f, rows.Names.Max(name => TextRenderer.MeasureText(name, Font, Size.Empty, Flags).Width));
        rows.Left += rows.LabelWidth + (rows.LabelWidth > 0 ? 12 * s : 0);

        // Yükseklik yetmezse önce tarihler eksenin uçlarına iner, sonra değerler bırakılır; en son noktalar küçülür.
        float dots = radius * 2 + gap;
        rows.RowHeight = content.Height / (float)rows.Count;
        rows.ShowDates = rows.RowHeight >= dots + text * 2 + interval;
        if (!rows.ShowDates)
        {
            rows.RowHeight = Math.Max(1, content.Height - line) / (float)rows.Count;
            rows.AxisTextTop = content.Bottom - line;
        }
        rows.ShowValues = rows.RowHeight >= dots + text + interval;
        rows.ShowIntervals = _showIntervals && rows.RowHeight >= dots + interval;
        rows.MaxRadius = Math.Max(1, Math.Min(radius, (rows.RowHeight - 2 * s) / 2));
        float above = rows.ShowDates ? text : 0, below = (rows.ShowValues ? text : 0) + (rows.ShowIntervals ? interval : 0);
        rows.IntervalTop = rows.MaxRadius + (rows.ShowValues ? text : 0) + gap / 2;
        rows.FirstDotY = content.Top + (rows.RowHeight - above - below) / 2 + above;
        return rows;
    }

    private void PaintLaneLabels(Graphics g, TimelineRows rows, float left, float right, Color muted)
    {
        const TextFormatFlags LabelFlags = Flags | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter;
        for (int row = 0; row < rows.Count; row++)
        {
            var bounds = new Rectangle((int)rows.LabelLeft, (int)(rows.DotY(row) - rows.LineHeight / 2f), (int)Math.Ceiling(rows.LabelWidth), rows.LineHeight);
            TextRenderer.DrawText(g, rows.Names[row], Font, bounds, Enabled ? ForeColor : muted, LabelFlags);
        }
        if (rows.ShowDates || Items.Count == 0) return;
        // Olayların tarihleri sığmayınca eksenin iki ucu yazılır.
        var axis = Rectangle.FromLTRB((int)(left - rows.MaxRadius), (int)rows.AxisTextTop, (int)(right + rows.MaxRadius), (int)rows.AxisTextTop + rows.LineHeight);
        TextRenderer.DrawText(g, DateText(_start ?? Items.Min(e => e.Time)), Font, axis, muted, Flags);
        TextRenderer.DrawText(g, DateText(_end ?? Items.Max(e => e.Time)), Font, axis, muted, Flags | TextFormatFlags.Right);
    }

    // Üst ya da alt şeritte, vurgulanan olaya zamanca en yakın olay; vurgu yoksa ilk olay.
    private int InNextLane(int direction)
    {
        if (_hover < 0) return Order()[0];
        var rows = ComputeRows();
        var time = Items[_hover].Time;
        for (int row = rows.IndexOf(Items[_hover].Lane) + direction; row >= 0 && row < rows.Count; row += direction)
        {
            var inLane = Order().Where(i => rows.IndexOf(Items[i].Lane) == row).ToList();
            if (inLane.Count > 0) return inLane.OrderBy(i => (Items[i].Time - time).Duration()).First();
        }
        return _hover;
    }

    // ---- Aralıklar ----

    /// <summary>One bridge: from an event to a later one of the same lane, with the text of the intervals it covers.</summary>
    internal readonly struct IntervalLabel
    {
        public IntervalLabel(int from, int to, string text)
        {
            From = from;
            To = to;
            Text = text;
        }

        public int From { get; }
        public int To { get; }
        public string Text { get; }
    }

    /// <summary>
    /// Divides the events (their places and times, in time order) into bridges that are wide enough for their text; an
    /// interval that is too narrow is joined with the next ones, and what is left at the end with the last bridge.
    /// </summary>
    internal static List<IntervalLabel> GroupIntervals(IReadOnlyList<float> places, IReadOnlyList<DateTime> times,
        Func<int, TimeSpan, string> format, Func<string, float> measure)
    {
        IntervalLabel Label(int from, int to)
        {
            int count = to - from;
            return new IntervalLabel(from, to, format(count, new TimeSpan((times[to] - times[from]).Ticks / count)));
        }
        bool Fits(IntervalLabel label) => measure(label.Text) <= places[label.To] - places[label.From];

        var labels = new List<IntervalLabel>();
        int start = 0;
        for (int end = 1; end < places.Count; end++)
        {
            var label = Label(start, end);
            if (!Fits(label)) continue;
            labels.Add(label);
            start = end;
        }
        if (start >= places.Count - 1) return labels;
        if (labels.Count > 0)
        {
            start = labels[labels.Count - 1].From;
            labels.RemoveAt(labels.Count - 1);
        }
        var rest = Label(start, places.Count - 1);
        // Hiç sığmıyorsa yalnız köprü çizilir.
        labels.Add(Fits(rest) ? rest : new IntervalLabel(rest.From, rest.To, ""));
        return labels;
    }

    private string IntervalText(int count, TimeSpan average)
    {
        var text = _intervalFormat != null ? _intervalFormat(average) ?? "" : DefaultIntervalText(average);
        return count == 1 ? text : string.Format(CultureInfo.CurrentCulture, TwTexts.Current.IntervalAverage, count, text);
    }

    private static string DefaultIntervalText(TimeSpan interval)
    {
        var (format, amount) = interval.TotalDays >= 1 ? (TwTexts.Current.IntervalDays, interval.TotalDays)
            : interval.TotalHours >= 1 ? (TwTexts.Current.IntervalHours, interval.TotalHours)
            : (TwTexts.Current.IntervalMinutes, interval.TotalMinutes);
        return string.Format(CultureInfo.CurrentCulture, format, Math.Round(amount, MidpointRounding.AwayFromZero));
    }

    private void PaintIntervals(Graphics g, List<int> lane, PointF[] centers, TimelineRows rows, Color surface, Color muted, float s)
    {
        if (lane.Count < 2) return;
        float pad = 6 * s, top = centers[lane[0]].Y + rows.IntervalTop, middle = top + rows.LineHeight / 2f, tick = 3 * s;
        var labels = GroupIntervals(lane.Select(i => centers[i].X).ToList(), lane.Select(i => Items[i].Time).ToList(), IntervalText,
            text => TextRenderer.MeasureText(text, Font, Size.Empty, Flags).Width + 2 * pad + 4 * tick);
        using var bridge = new Pen(TwCharts.Grid(this, _colors), Math.Max(1f, s));
        foreach (var label in labels)
        {
            // Komşu köprüler birbirine değmesin diye uçlardan birer piksel içeride.
            float from = centers[lane[label.From]].X + s, to = centers[lane[label.To]].X - s;
            if (to <= from) continue;
            g.DrawLine(bridge, from, middle, to, middle);
            g.DrawLine(bridge, from, middle - tick, from, middle + tick);
            g.DrawLine(bridge, to, middle - tick, to, middle + tick);
            if (label.Text.Length == 0) continue;
            var size = TextRenderer.MeasureText(label.Text, Font, Size.Empty, Flags);
            var chip = Rectangle.Round(new RectangleF((from + to - size.Width) / 2 - pad, top - s, size.Width + 2 * pad, rows.LineHeight + 2 * s));
            TwPainter.FillRounded(g, chip, chip.Height / 2f, TwCharts.Blend(surface, ForeColor, _colors.Dark ? 0.14f : 0.08f));
            TextRenderer.DrawText(g, label.Text, Font, chip, muted, Flags | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}
