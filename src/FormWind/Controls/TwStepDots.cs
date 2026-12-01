using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FormWind;

/// <summary>
/// A row of small dots that shows the step of a wizard or carousel: the done steps and the current one in
/// <c>ForeColor</c> (the current one wider, a pill), the rest in <see cref="InactiveColor"/>. A click on a dot
/// raises <see cref="StepClicked"/> when <see cref="Clickable"/> is set. <c>text-*</c> classes give the active color.
/// <code>
/// var dots = new TwStepDots { Count = 4, Current = 1 };
/// </code>
/// </summary>
[ToolboxItem(true)]
[DefaultEvent(nameof(StepClicked))]
[Description("Row of dots showing the current step.")]
public class TwStepDots : Control
{
    private int _count = 3;
    private int _current;
    private int _dotSize = 8;
    private int _gap = 6;
    private Color _inactiveColor = Color.Empty;

    public TwStepDots()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        SetStyle(ControlStyles.Selectable, false);
        BackColor = Color.Transparent;
        ForeColor = ColorTranslator.FromHtml("#2563eb");
        AccessibleRole = AccessibleRole.ProgressBar;
        UpdateAccessibleName();
    }

    protected override Size DefaultSize => new Size(60, 12);

    /// <summary>A dot was clicked (<see cref="Clickable"/>); the argument is its index.</summary>
    public event EventHandler<TwStepEventArgs>? StepClicked;

    /// <summary>Number of steps (dots).</summary>
    [Category("Behavior"), DefaultValue(3)]
    public int Count
    {
        get => _count;
        set
        {
            _count = Math.Max(1, value);
            _current = Math.Min(_current, _count - 1);
            Changed();
        }
    }

    /// <summary>The current step (0-based); the dots before it count as done.</summary>
    [Category("Behavior"), DefaultValue(0)]
    public int Current
    {
        get => _current;
        set
        {
            value = Math.Max(0, Math.Min(_count - 1, value));
            if (_current == value) return;
            _current = value;
            Changed();
        }
    }

    /// <summary>Diameter of a dot (96 DPI pixels); the current one is three times as wide.</summary>
    [Category("Appearance"), DefaultValue(8)]
    public int DotSize
    {
        get => _dotSize;
        set
        {
            _dotSize = Math.Max(2, value);
            Changed();
        }
    }

    /// <summary>Space between the dots (96 DPI pixels).</summary>
    [Category("Appearance"), DefaultValue(6)]
    public int Gap
    {
        get => _gap;
        set
        {
            _gap = Math.Max(0, value);
            Changed();
        }
    }

    /// <summary>The active color is <c>ForeColor</c>; this is the color of the steps still ahead (empty = the active color at 25 %).</summary>
    [Category("Appearance")]
    public Color InactiveColor
    {
        get => _inactiveColor;
        set
        {
            _inactiveColor = value;
            Invalidate();
        }
    }

    private bool ShouldSerializeInactiveColor() => !_inactiveColor.IsEmpty;

    private void ResetInactiveColor() => InactiveColor = Color.Empty;

    /// <summary>Whether a click on a dot raises <see cref="StepClicked"/> (and shows the hand cursor).</summary>
    [Category("Behavior"), DefaultValue(false)]
    public bool Clickable { get; set; }

    private int Scale(int pixels) => (int)Math.Round(pixels * TwDpi.DeviceDpi(this) / 96f);

    private int DotWidth(int index) => index == _current ? Scale(_dotSize) * 3 : Scale(_dotSize);

    public override Size GetPreferredSize(Size proposedSize)
    {
        int width = 0;
        for (int i = 0; i < _count; i++) width += DotWidth(i) + (i > 0 ? Scale(_gap) : 0);
        return new Size(width + Padding.Horizontal, Scale(_dotSize) + Padding.Vertical);
    }

    /// <summary>The bounds of the dot at <paramref name="index"/> in client coordinates.</summary>
    public Rectangle GetDotBounds(int index)
    {
        if (index < 0 || index >= _count) return Rectangle.Empty;
        var preferred = GetPreferredSize(Size.Empty);
        int x = Padding.Left + Math.Max(0, (Width - preferred.Width) / 2);
        for (int i = 0; i < index; i++) x += DotWidth(i) + Scale(_gap);
        int size = Scale(_dotSize);
        var bounds = new Rectangle(x, (Height - size) / 2, DotWidth(index), size);
        if (TwRtl.NeedsMirroring(this)) bounds.X = Width - bounds.Right;
        return bounds;
    }

    private void Changed()
    {
        UpdateAccessibleName();
        if (AutoSize) Parent?.PerformLayout(this, nameof(Count));
        Invalidate();
    }

    private void UpdateAccessibleName() => AccessibleName = $"{_current + 1} / {_count}";

    protected override void OnPaint(PaintEventArgs e)
    {
        if (BackColor.A < 255) TwPainter.PaintParentBackground(this, e.Graphics);
        if (BackColor.A > 0) using (var back = new SolidBrush(BackColor)) e.Graphics.FillRectangle(back, ClientRectangle);
        var active = Enabled ? ForeColor : Color.FromArgb(128, ForeColor);
        var inactive = _inactiveColor.IsEmpty ? Color.FromArgb(Math.Max(1, active.A / 4), active) : _inactiveColor;
        for (int i = 0; i < _count; i++)
            TwPainter.FillRounded(e.Graphics, GetDotBounds(i), 9999, i <= _current ? active : inactive);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Cursor = Clickable && IndexAt(e.Location) >= 0 ? Cursors.Hand : Cursors.Default;
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (!Clickable || e.Button != MouseButtons.Left) return;
        int index = IndexAt(e.Location);
        if (index >= 0) StepClicked?.Invoke(this, new TwStepEventArgs(index));
    }

    // Tıklama alanı noktayı ve yarım boşluğu kapsar.
    private int IndexAt(Point point)
    {
        int half = Scale(_gap) / 2 + 1;
        for (int i = 0; i < _count; i++)
            if (Rectangle.Inflate(GetDotBounds(i), half, Math.Max(half, Height)).Contains(point)) return i;
        return -1;
    }
}

/// <summary>The step of a <see cref="TwStepDots.StepClicked"/> event.</summary>
public sealed class TwStepEventArgs : EventArgs
{
    public TwStepEventArgs(int index) => Index = index;

    /// <summary>The clicked step (0-based).</summary>
    public int Index { get; }
}
