using System;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace FormWind;

/// <summary>Where a <see cref="TwNumberBox"/> puts its buttons.</summary>
public enum TwNumberBoxLayout
{
    /// <summary>▲ and ▼ stacked on the right (default).</summary>
    Spin,

    /// <summary>− on the left, + on the right and the value centered between them ("− 12 +"); with <c>rounded-full</c> a pill.</summary>
    Stepper,
}

/// <summary>
/// Number box: a <see cref="TwTextBox"/> with up/down buttons on the right (or − and + on both sides with
/// <see cref="ButtonLayout"/> = <see cref="TwNumberBoxLayout.Stepper"/>). Holding a button repeats; ↑/↓ and the mouse wheel
/// change the value too. The text is validated on focus loss or Enter and clamped to <see cref="Minimum"/>–<see cref="Maximum"/>.
/// Styled with TwTextBox classes such as <c>input</c>.
/// </summary>
[ToolboxItem(true)]
[DefaultEvent(nameof(ValueChanged))]
[DefaultProperty(nameof(Value))]
[Description("Number box with up/down buttons.")]
public class TwNumberBox : TwTextBox
{
    private readonly Timer _repeat = new Timer();
    private decimal _value;
    private decimal _minimum;
    private decimal _maximum = 100;
    private decimal _increment = 1;
    private int _decimalPlaces;
    private int _repeatDirection;
    private bool _updating;
    private TwNumberBoxLayout _buttonLayout;
    private string? _format;

    /// <summary>
    /// <see cref="TwNumberBoxLayout.Spin"/> (▲▼ on the right, default) or <see cref="TwNumberBoxLayout.Stepper"/> (− value +,
    /// the value centered). <see cref="Increment"/> is the step of both.
    /// </summary>
    [Category("Appearance"), DefaultValue(TwNumberBoxLayout.Spin)]
    public TwNumberBoxLayout ButtonLayout
    {
        get => _buttonLayout;
        set
        {
            if (_buttonLayout == value) return;
            _buttonLayout = value;
            InnerTextBox.TextAlign = value == TwNumberBoxLayout.Stepper ? HorizontalAlignment.Center : HorizontalAlignment.Left;
            PerformLayout();
            Invalidate();
        }
    }

    /// <summary>
    /// A .NET numeric format for the shown value (<c>"0.0 'mm'"</c>, <c>"P0"</c>); <c>null</c> (default) = <c>N</c> with
    /// <see cref="DecimalPlaces"/>. Typed text is read back ignoring the format's own letters (the unit).
    /// </summary>
    [Category("Data"), DefaultValue(null)]
    public string? Format
    {
        get => _format;
        set
        {
            _format = string.IsNullOrEmpty(value) ? null : value;
            UpdateText();
        }
    }

    public TwNumberBox()
    {
        InnerTextBox.KeyDown += OnInnerKeyDown;
        InnerTextBox.Leave += (_, _) => Commit();
        InnerTextBox.MouseWheel += (_, e) => Step(Math.Sign(e.Delta));
        _repeat.Tick += (_, _) =>
        {
            _repeat.Interval = 60;
            Step(_repeatDirection);
        };
        UpdateText();
    }

    public event EventHandler? ValueChanged;

    [Category("Data"), DefaultValue(typeof(decimal), "0")]
    public decimal Value
    {
        get => _value;
        set
        {
            var clamped = Clamp(Math.Round(value, _decimalPlaces));
            if (clamped == _value)
            {
                UpdateText();
                return;
            }
            _value = clamped;
            UpdateText();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    [Category("Data"), DefaultValue(typeof(decimal), "0")]
    public decimal Minimum
    {
        get => _minimum;
        set
        {
            _minimum = value;
            if (_maximum < value) _maximum = value;
            Value = _value;
        }
    }

    [Category("Data"), DefaultValue(typeof(decimal), "100")]
    public decimal Maximum
    {
        get => _maximum;
        set
        {
            _maximum = value;
            if (_minimum > value) _minimum = value;
            Value = _value;
        }
    }

    [Category("Data"), DefaultValue(typeof(decimal), "1")]
    public decimal Increment
    {
        get => _increment;
        set => _increment = Math.Abs(value);
    }

    [Category("Data"), DefaultValue(0)]
    public int DecimalPlaces
    {
        get => _decimalPlaces;
        set
        {
            _decimalPlaces = Math.Max(0, Math.Min(10, value));
            Value = _value;
        }
    }

    // Stepper düzeninde düğmeler kare (kutunun yüksekliği kadar, en az 24 px).
    private int StepperWidth => _buttonLayout == TwNumberBoxLayout.Stepper
        ? Math.Max((int)Math.Round(24 * TwDpi.DeviceDpi(this) / 96f), Height - BorderInsets().Vertical)
        : (int)Math.Round(22 * TwDpi.DeviceDpi(this) / 96f);

    /// <summary>The text box is placed to the left of the buttons (between them with <see cref="TwNumberBoxLayout.Stepper"/>).</summary>
    public override Rectangle DisplayRectangle
    {
        get
        {
            var rect = base.DisplayRectangle;
            if (_buttonLayout == TwNumberBoxLayout.Stepper)
                return new Rectangle(rect.X + StepperWidth, rect.Y, Math.Max(0, rect.Width - 2 * StepperWidth), rect.Height);
            return new Rectangle(rect.X, rect.Y, Math.Max(0, rect.Width - StepperWidth), rect.Height);
        }
    }

    /// <summary>Converts the text to a value (current culture); if invalid the previous value is written back.</summary>
    public void Commit()
    {
        if (TryParse(InnerTextBox.Text, out var parsed)) Value = parsed;
        else UpdateText();
    }

    // Biçimin birimi ve yüzde işareti gibi sayı dışı karakterler atılarak okunur.
    private bool TryParse(string text, out decimal value)
    {
        var culture = CultureInfo.CurrentCulture;
        // "%" biçiminde gösterilen değer yüzde olarak okunur: "50" ve "50 %" ikisi de 0,5.
        bool percent = _format is { } format && (format.IndexOf('%') >= 0 || format.StartsWith("P", StringComparison.OrdinalIgnoreCase));
        if (decimal.TryParse(text, NumberStyles.Number, culture, out value))
        {
            if (percent) value /= 100m;
            return true;
        }
        var number = culture.NumberFormat;
        var kept = new System.Text.StringBuilder();
        foreach (char c in text)
        {
            if (char.IsDigit(c) || number.NumberDecimalSeparator.IndexOf(c) >= 0 || number.NumberGroupSeparator.IndexOf(c) >= 0
                || number.NegativeSign.IndexOf(c) >= 0)
                kept.Append(c);
        }
        if (!decimal.TryParse(kept.ToString(), NumberStyles.Number, culture, out value)) return false;
        if (percent) value /= 100m;
        return true;
    }

    /// <summary>Changes the value by <paramref name="direction"/> × <see cref="Increment"/>.</summary>
    public void Step(int direction)
    {
        if (direction == 0) return;
        Commit();
        Value = _value + direction * _increment;
    }

    private Color? _arrowColor;
    private int? _arrowSize;

    /// <summary>Color of ▲▼ from <c>arrow:text-*</c>; <c>null</c> = the text color.</summary>
    internal Color? ArrowColor
    {
        get => _arrowColor;
        set
        {
            if (_arrowColor == value) return;
            _arrowColor = value;
            Invalidate();
        }
    }

    /// <summary>Size of ▲▼ from <c>arrow:w-*</c> (device pixels); <c>null</c> = from the font.</summary>
    internal int? ArrowSize
    {
        get => _arrowSize;
        set
        {
            if (_arrowSize == value) return;
            _arrowSize = value;
            Invalidate();
        }
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        PerformLayout();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var stepper = StepperBounds();
        var color = Enabled ? ForeColor : Color.FromArgb(128, ForeColor);
        var line = BorderColor.IsEmpty ? Color.FromArgb(60, color) : BorderColor;
        if (ArrowColor is Color arrowColor) color = Enabled ? arrowColor : Color.FromArgb(128 * arrowColor.A / 255, arrowColor);
        if (_buttonLayout == TwNumberBoxLayout.Stepper)
        {
            PaintStepper(e.Graphics, color);
            return;
        }
        using (var pen = new Pen(line))
            e.Graphics.DrawLine(pen, stepper.Left, stepper.Top + 4, stepper.Left, stepper.Bottom - 4);

        int em = ArrowSize ?? TwIconRenderer.EmPixels(Math.Max(6f, Font.SizeInPoints * 0.75f), TwDpi.DeviceDpi(this));
        var half = stepper.Height / 2;
        TwIconRenderer.DrawIcon(e.Graphics, "chevron-up", em, new Rectangle(stepper.X, stepper.Y, stepper.Width, half), color);
        TwIconRenderer.DrawIcon(e.Graphics, "chevron-down", em, new Rectangle(stepper.X, stepper.Y + half, stepper.Width, stepper.Height - half), color);
    }

    // − solda, + sağda; kenarlıkla çizilmiş kutuda değerden ince çizgilerle ayrılır.
    private void PaintStepper(Graphics graphics, Color color)
    {
        var minus = MinusBounds();
        var plus = StepperBounds();
        int em = ArrowSize ?? TwIconRenderer.EmPixels(Math.Max(6f, Font.SizeInPoints * 0.9f), TwDpi.DeviceDpi(this));
        var faded = Color.FromArgb(color.A * 2 / 5, color);
        TwIconRenderer.DrawIcon(graphics, "minus", em, minus, _value > _minimum ? color : faded);
        TwIconRenderer.DrawIcon(graphics, "plus", em, plus, _value < _maximum ? color : faded);
    }

    private Rectangle MinusBounds()
    {
        var border = BorderInsets();
        return new Rectangle(border.Left, border.Top, StepperWidth, Math.Max(0, Height - border.Vertical));
    }

    // Tıklanan noktanın yönü: +1 artır, -1 azalt, 0 düğme değil.
    private int DirectionAt(Point point)
    {
        var stepper = StepperBounds();
        if (_buttonLayout == TwNumberBoxLayout.Stepper)
            return stepper.Contains(point) ? 1 : MinusBounds().Contains(point) ? -1 : 0;
        if (!stepper.Contains(point)) return 0;
        return point.Y < stepper.Top + stepper.Height / 2 ? 1 : -1;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        int direction = DirectionAt(e.Location);
        if (e.Button == MouseButtons.Left && direction != 0)
        {
            _repeatDirection = direction;
            Step(_repeatDirection);
            _repeat.Interval = 400; // ilk tekrar gecikmesi
            _repeat.Start();
            InnerTextBox.Focus();
            return;
        }
        base.OnMouseDown(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        _repeat.Stop();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Cursor = DirectionAt(e.Location) != 0 ? Cursors.Default : Cursors.IBeam;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _repeat.Dispose();
        base.Dispose(disposing);
    }

    private Rectangle StepperBounds()
    {
        var border = BorderInsets();
        return new Rectangle(Width - border.Right - StepperWidth, border.Top, StepperWidth, Math.Max(0, Height - border.Vertical));
    }

    private void OnInnerKeyDown(object? sender, KeyEventArgs e)
    {
        switch (e.KeyCode)
        {
            case Keys.Up: Step(1); e.Handled = true; break;
            case Keys.Down: Step(-1); e.Handled = true; break;
            case Keys.Enter: Commit(); e.SuppressKeyPress = true; break;
        }
    }

    private decimal Clamp(decimal value) => Math.Max(_minimum, Math.Min(_maximum, value));

    private void UpdateText()
    {
        if (_updating) return;
        _updating = true;
        try
        {
            InnerTextBox.Text = _value.ToString(_format ?? "N" + _decimalPlaces.ToString(CultureInfo.InvariantCulture), CultureInfo.CurrentCulture);
        }
        finally
        {
            _updating = false;
        }
    }
}
