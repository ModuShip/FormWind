using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace FormWind;

/// <summary>The <see cref="TwButton.PaintContent"/> event: the background and border are drawn, the text and icon are next.</summary>
public sealed class TwButtonPaintEventArgs : PaintEventArgs
{
    public TwButtonPaintEventArgs(Graphics graphics, Rectangle clipRectangle, Rectangle contentBounds) : base(graphics, clipRectangle) =>
        ContentBounds = contentBounds;

    /// <summary>The area inside the padding, where the text and icon go.</summary>
    public Rectangle ContentBounds { get; }

    /// <summary>Set to skip FormWind's text and icon (the handler drew the content itself); the focus cue is still drawn.</summary>
    public bool Handled { get; set; }
}

/// <summary>
/// A button that paints its own background, corners and text. <see cref="ButtonBase.Image"/> is not drawn yet; to draw
/// content of your own, handle <see cref="PaintContent"/> (raised once the background and border are drawn) and read
/// <see cref="IsHovered"/> / <see cref="IsPressed"/>. Overriding <c>OnPaint</c> works too; the <c>Paint</c> event is not
/// raised. Outside its rounded corners it fills <see cref="SurroundColor"/> (the parent's color by default) or leaves them
/// out of the window (<see cref="ClipCorners"/>). While <see cref="IsBusy"/> a spinner turns before the text and clicks are ignored:
/// <code>
/// await btnSave.RunBusyAsync(() => SaveAsync());   // same as: IsBusy = true; try { await SaveAsync(); } finally { IsBusy = false; }
/// </code>
/// </summary>
[ToolboxItem(true)]
[Description("Owner-drawn button with rounded corners.")]
public class TwButton : Button, ITwChrome, ITwTextStyle
{
    private TwChrome _chrome = TwChrome.None;
    private string _iconName = "";
    private TwIconPosition _iconPosition = TwIconPosition.Left;
    private int _iconSpacing = 8;
    private bool _busy;
    private bool _hovered, _pressed;
    private Color _surroundColor = Color.Empty;
    private bool _clipCorners;
    private PixelOffsetMode _edgeOffset = PixelOffsetMode.Half;
    private TextFormatFlags _textFlags = TextFormatFlags.Default;

    /// <summary>Raised after the background and border are drawn, before the text and icon (owner-drawn content).</summary>
    public event EventHandler<TwButtonPaintEventArgs>? PaintContent;

    /// <summary>The pointer is over the button.</summary>
    [Browsable(false)]
    public bool IsHovered => _hovered;

    /// <summary>The left mouse button is held down on the button (or Space is down while it has focus).</summary>
    [Browsable(false)]
    public bool IsPressed => _pressed;

    /// <summary>
    /// The color painted outside the rounded corners; <see cref="Color.Empty"/> (default) = the parent's background. Give the
    /// color of the surface really behind the button (a card it overlaps without being its child).
    /// </summary>
    [Category("FormWind"), Description("Color outside the rounded corners; empty = the parent's background.")]
    public Color SurroundColor
    {
        get => _surroundColor;
        set
        {
            _surroundColor = value;
            Invalidate();
        }
    }

    private bool ShouldSerializeSurroundColor() => !_surroundColor.IsEmpty;

    private void ResetSurroundColor() => SurroundColor = Color.Empty;

    /// <summary>
    /// Cuts the rounded corners out of the button's window (a <c>Region</c>), so whatever is behind shows there, also a sibling
    /// the button overlaps. The cut edge is not anti-aliased. A <c>Region</c> the application set itself is left alone.
    /// </summary>
    [Category("FormWind"), DefaultValue(false), Description("Cuts the rounded corners out of the window.")]
    public bool ClipCorners
    {
        get => _clipCorners;
        set
        {
            if (_clipCorners == value) return;
            _clipCorners = value;
            UpdateCornerRegion();
            Invalidate();
        }
    }

    /// <summary>
    /// How the background and border are placed on the pixel grid: <see cref="PixelOffsetMode.Half"/> (default) lands edges
    /// on whole pixels; <see cref="PixelOffsetMode.Default"/> gives the soft half-pixel edge of plain GDI+ drawing.
    /// </summary>
    [Category("FormWind"), DefaultValue(PixelOffsetMode.Half), Description("Pixel offset of the background and border edges.")]
    public PixelOffsetMode EdgePixelOffset
    {
        get => _edgeOffset;
        set
        {
            _edgeOffset = value;
            Invalidate();
        }
    }

    /// <summary>
    /// Extra <see cref="System.Windows.Forms.TextFormatFlags"/> for the text (e.g. <c>NoPadding</c> to match a label drawn with
    /// <c>TextRenderer</c> and <c>NoPadding</c>); combined with the alignment FormWind derives from <c>TextAlign</c>.
    /// </summary>
    [Category("FormWind"), DefaultValue(TextFormatFlags.Default), Description("Extra TextRenderer flags for the text.")]
    public TextFormatFlags TextFlags
    {
        get => _textFlags;
        set
        {
            _textFlags = value;
            Invalidate();
        }
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _hovered = true;
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hovered = false;
        _pressed = false;
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs mevent)
    {
        if (mevent.Button == MouseButtons.Left) _pressed = true;
        base.OnMouseDown(mevent);
    }

    protected override void OnMouseUp(MouseEventArgs mevent)
    {
        if (mevent.Button == MouseButtons.Left) _pressed = false;
        base.OnMouseUp(mevent);
    }

    protected override void OnKeyDown(KeyEventArgs kevent)
    {
        if (kevent.KeyCode == Keys.Space) _pressed = true;
        base.OnKeyDown(kevent);
    }

    protected override void OnKeyUp(KeyEventArgs kevent)
    {
        if (kevent.KeyCode == Keys.Space) _pressed = false;
        base.OnKeyUp(kevent);
    }

    protected override void OnLostFocus(EventArgs e)
    {
        _pressed = false;
        base.OnLostFocus(e);
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (_clipCorners) UpdateCornerRegion();
    }

    // Yalnızca kendi verdiği bölgeyi değiştirir ve atar; uygulamanın atadığı Region'a dokunmaz.
    private void UpdateCornerRegion()
    {
        var old = Region;
        if (old != null && !_ownRegion) return;
        float radius = TwPainter.EffectiveRadius(_chrome.Radius, Size);
        if (!_clipCorners || radius <= 0.5f || Width <= 0 || Height <= 0)
        {
            _ownRegion = false;
            if (old != null)
            {
                Region = null;
                old.Dispose();
            }
            return;
        }
        using var path = TwPainter.CreateRoundedRect(new RectangleF(0, 0, Width, Height), _chrome, Size);
        _ownRegion = true;
        Region = new Region(path);
        old?.Dispose();
    }

    private bool _ownRegion;

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        _focusVisible = TwFocusVisible.LastInputWasKeyboard;
        Invalidate();
    }

    // Odak halkası yalnızca odak klavyeyle geldiyse çizilir (bkz. TwFocusVisible).
    private bool _focusVisible;

    public TwButton()
    {
        TwFocusVisible.EnsureInstalled();
        SetStyle(
            ControlStyles.AllPaintingInWmPaint
            | ControlStyles.UserPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw
            | ControlStyles.SupportsTransparentBackColor,
            true);
    }

    private bool _wordWrap;

    /// <summary>
    /// Wraps the text at word boundaries onto more lines instead of shortening it with "…" (the <c>whitespace-normal</c> class
    /// sets it, <c>whitespace-nowrap</c> clears it). A text with a line break (<c>\n</c>) is drawn on several lines either way.
    /// With an icon the text stays on one line.
    /// </summary>
    [Category("FormWind"), DefaultValue(false), Description("Wraps the text onto more lines instead of shortening it with \"…\".")]
    public bool WordWrap
    {
        get => _wordWrap;
        set
        {
            if (_wordWrap == value) return;
            _wordWrap = value;
            Invalidate();
        }
    }

    [Category("FormWind"), DefaultValue(0f), Description("Corner radius (pixels). The value from Classes wins when set.")]
    public float CornerRadius
    {
        get => _chrome.Radius;
        set => SetUniform(Math.Max(0f, value), _chrome.BorderTop, _chrome.BorderColor);
    }

    [Category("FormWind"), DefaultValue(0f), Description("Border width (pixels, all sides).")]
    public float BorderWidth
    {
        get => _chrome.BorderTop;
        set => SetUniform(_chrome.Radius, Math.Max(0f, value), _chrome.BorderColor);
    }

    [Category("FormWind"), Description("Border color.")]
    public Color BorderColor
    {
        get => _chrome.BorderColor;
        set => SetUniform(_chrome.Radius, _chrome.BorderTop, value);
    }

    private void SetUniform(float radius, float width, Color color)
    {
        _chrome = new TwChrome(radius, width, width, width, width, color, _chrome.Gradient);
        Invalidate();
    }

    [Category("FormWind"), DefaultValue(""), TypeConverter(typeof(TwIconNameConverter))]
    [Description("Icon drawn next to the text (e.g. plus, save) or a code point (#E710).")]
    public string IconName
    {
        get => _iconName;
        set { _iconName = value ?? ""; Invalidate(); }
    }

    [Category("FormWind"), DefaultValue(TwIconPosition.Left)]
    public TwIconPosition IconPosition
    {
        get => _iconPosition;
        set { _iconPosition = value; Invalidate(); }
    }

    [Category("FormWind"), DefaultValue(8), Description("Space between the icon and the text (96 DPI pixels).")]
    public int IconSpacing
    {
        get => _iconSpacing;
        set { _iconSpacing = Math.Max(0, value); Invalidate(); }
    }

    /// <summary>
    /// Work started by the button is running: a spinner turns before the text (in place of the icon) and further clicks,
    /// Enter, Space and <see cref="Button.PerformClick"/> are ignored, so the work is not started twice. Screen readers
    /// hear the button as busy. The spinner stands still when animations are off.
    /// </summary>
    [Category("Behavior"), DefaultValue(false)]
    public bool IsBusy
    {
        get => _busy;
        set
        {
            if (_busy == value) return;
            _busy = value;
            TwAnimations.Track(this, value ? TwAnimation.Spin : TwAnimation.None);
            // AutoSize düğme göstergeye yer açar (ikonu yoksa).
            if (AutoSize) Parent?.PerformLayout(this, nameof(IsBusy));
            Invalidate();
            AccessibilityNotifyClients(AccessibleEvents.StateChange, -1);
        }
    }

    /// <summary>
    /// Runs <paramref name="work"/> with the button busy (<see cref="IsBusy"/>) and makes it usable again when the work ends,
    /// also when it fails (the exception is passed on). Nothing runs when the button is already busy.
    /// <code>
    /// btnSave.Click += async (_, _) => await btnSave.RunBusyAsync(() => SaveAsync());
    /// </code>
    /// </summary>
    /// <returns><c>false</c> when the button was already busy and the work did not run.</returns>
    public Task<bool> RunBusyAsync(Func<Task> work)
    {
        if (work is null) throw new ArgumentNullException(nameof(work));
        return _busy ? Task.FromResult(false) : RunBusy(work);
    }

    private async Task<bool> RunBusy(Func<Task> work)
    {
        IsBusy = true;
        try
        {
            await work();
        }
        finally
        {
            if (!IsDisposed) IsBusy = false;
        }
        return true;
    }

    /// <summary>Ignored while <see cref="IsBusy"/>: no <c>Click</c> and no <see cref="Button.DialogResult"/>.</summary>
    protected override void OnClick(EventArgs e)
    {
        if (_busy) return;
        base.OnClick(e);
    }

    protected override AccessibleObject CreateAccessibilityInstance() => new TwButtonAccessibleObject(this);

    private sealed class TwButtonAccessibleObject : ButtonBaseAccessibleObject
    {
        private readonly TwButton _owner;

        public TwButtonAccessibleObject(TwButton owner) : base(owner) => _owner = owner;

        public override AccessibleRole Role => _owner.AccessibleRole != AccessibleRole.Default ? _owner.AccessibleRole : AccessibleRole.PushButton;

        public override AccessibleStates State => _owner._busy ? base.State | AccessibleStates.Busy : base.State;

        public override void DoDefaultAction()
        {
            if (!_owner._busy) base.DoDefaultAction();
        }
    }

    /// <summary>Whether a spinner or an icon is drawn next to the text.</summary>
    private bool HasGlyph => _busy || TwTheme.Current.HasIcon(_iconName);

    private bool ShouldSerializeBorderColor() => !_chrome.BorderColor.IsEmpty;

    private void ResetBorderColor() => BorderColor = Color.Empty;

    void ITwChrome.SetChrome(TwChrome chrome)
    {
        if (_chrome.Equals(chrome)) return;
        bool radiusChanged = !_chrome.Corners.Equals(chrome.Corners);
        _chrome = chrome;
        if (radiusChanged && _clipCorners) UpdateCornerRegion();
        Invalidate();
    }

    private TwTextStyle _textStyle;

    void ITwTextStyle.SetTextStyle(TwTextStyle style)
    {
        if (_textStyle.Equals(style)) return;
        _textStyle = style;
        // The shown text's width changed: an AutoSize button is sized again by its parent's layout.
        if (AutoSize) Parent?.PerformLayout(this, nameof(Text));
        Invalidate();
    }

    // The text as drawn (uppercase …) and the letter spacing in pixels.
    private string ShownText => _textStyle.Apply(Text);

    private float LetterSpacing => _textStyle.SpacingPixels(Font, TwDpi.DeviceDpi(this));

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        if (_surroundColor.IsEmpty || _surroundColor.A < 255) TwPainter.PaintParentBackground(this, graphics);
        if (!_surroundColor.IsEmpty && _surroundColor.A > 0)
            using (var surround = new SolidBrush(_surroundColor)) graphics.FillRectangle(surround, ClientRectangle);
        TwPainter.FillSurface(graphics, ClientRectangle, _chrome, BackColor, _edgeOffset);
        TwPainter.StrokeChrome(graphics, ClientRectangle, _chrome, _edgeOffset);

        var textBounds = new Rectangle(
            Padding.Left,
            Padding.Top,
            Math.Max(0, Width - Padding.Horizontal),
            Math.Max(0, Height - Padding.Vertical));

        if (PaintContent is { } paintContent)
        {
            var args = new TwButtonPaintEventArgs(graphics, e.ClipRectangle, textBounds);
            paintContent(this, args);
            if (args.Handled)
            {
                PaintFocus(graphics);
                return;
            }
        }

        var flags = TwPainter.ToTextFormatFlags(TextAlign) | _textFlags;
        if (!HasGlyph && (WordWrap || Text.IndexOf('\n') >= 0))
            flags = (flags & ~(TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis)) | TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl;
        if (TwRtl.NeedsMirroring(this)) flags = TwRtl.Mirror(flags);
        if (!UseMnemonic) flags |= TextFormatFlags.NoPrefix;
        else if (!ShowKeyboardCues) flags |= TextFormatFlags.HidePrefix;

        if (HasGlyph)
            DrawIconAndText(graphics, _iconName, textBounds, flags);
        else
            TwText.Draw(graphics, ShownText, Font, textBounds, TwDisabledText.TextColor(this), flags, LetterSpacing);

        PaintFocus(graphics);
    }

    private void PaintFocus(Graphics graphics)
    {
        if (Focused && _focusVisible)
        {
            var inset = (int)Math.Ceiling(TwPainter.EffectiveRadius(_chrome.Radius, Size) / 2) + 3;
            var focus = Rectangle.Inflate(ClientRectangle, -inset, -3);
            ControlPaint.DrawFocusRectangle(graphics, focus, ForeColor, BackColor);
        }
    }

    /// <summary>The size for AutoSize: the text's size plus the icon and its spacing when an icon is drawn.</summary>
    public override Size GetPreferredSize(Size proposedSize)
    {
        if (!HasGlyph) return WithTextStyle(base.GetPreferredSize(proposedSize));
        // Boyut çizimle aynı ölçülerden hesaplanır. base.GetPreferredSize kullanılmaz: GrowOnly kipinde mevcut boyutu
        // da kattığından ikon payı her yerleşimde yeniden eklenir ve düğme durmadan büyürdü.
        const TextFormatFlags measure = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
        int em = TwIconRenderer.EmPixels(Font.SizeInPoints, TwDpi.DeviceDpi(this));
        bool hasText = !string.IsNullOrEmpty(Text);
        int gap = hasText ? (int)Math.Round(IconSpacing * TwDpi.DeviceDpi(this) / 96f) : 0;
        var text = hasText ? TwText.Measure(null, ShownText, Font, measure, LetterSpacing) : Size.Empty;
        var size = new Size(Padding.Horizontal + em + gap + text.Width + 1, Padding.Vertical + Math.Max(em, text.Height));
        return AutoSizeMode == AutoSizeMode.GrowOnly ? new Size(Math.Max(size.Width, Width), Math.Max(size.Height, Height)) : size;
    }

    // Button measures its own Text; the shown text (uppercase, letter spacing) can be wider or narrower by this much.
    private Size WithTextStyle(Size size)
    {
        if (_textStyle.Equals(TwTextStyle.None) || string.IsNullOrEmpty(Text)) return size;
        const TextFormatFlags measure = TextFormatFlags.SingleLine;
        int shown = TwText.Measure(null, ShownText, Font, measure, LetterSpacing).Width;
        int plain = TextRenderer.MeasureText(Text, Font, Size.Empty, measure).Width;
        return new Size(Math.Max(0, size.Width + shown - plain), size.Height);
    }

    // Meşgul göstergesi: soluk bir halka üstünde dönen çeyrek eksik yay (animate-spin ile aynı saat: saniyede bir tur).
    private void DrawSpinner(Graphics graphics, Rectangle box, Color color)
    {
        float stroke = Math.Max(1.5f, box.Width / 8f);
        var ring = RectangleF.Inflate(box, -stroke / 2 - 1, -stroke / 2 - 1);
        if (ring.Width <= 0) return;
        var state = graphics.Save();
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var track = new Pen(Color.FromArgb(color.A / 4, color), stroke)) graphics.DrawEllipse(track, ring);
        using (var arc = new Pen(color, stroke) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            graphics.DrawArc(arc, ring, TwAnimations.SpinAngle(this) - 90, 270);
        graphics.Restore(state);
    }

    private static Rectangle AlignVertically(Rectangle column, int size, TextFormatFlags vertical)
    {
        int y = (vertical & TextFormatFlags.VerticalCenter) != 0 ? column.Y + (column.Height - size) / 2
            : (vertical & TextFormatFlags.Bottom) != 0 ? column.Bottom - size
            : column.Y;
        return new Rectangle(column.X, y, column.Width, size);
    }

    // İkon ve metin tek bir grup olarak TextAlign'a göre hizalanır; metin sığmazsa kısaltılır.
    private void DrawIconAndText(Graphics graphics, string icon, Rectangle bounds, TextFormatFlags textFlags)
    {
        const TextFormatFlags measure = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
        int em = TwIconRenderer.EmPixels(Font.SizeInPoints, TwDpi.DeviceDpi(this));
        var iconSize = new Size(em, em);

        bool hasText = !string.IsNullOrEmpty(Text);
        int gap = hasText ? (int)Math.Round(IconSpacing * TwDpi.DeviceDpi(this) / 96f) : 0;
        var shown = ShownText;
        int textWidth = hasText ? TwText.Measure(graphics, shown, Font, measure, LetterSpacing).Width : 0;
        textWidth = Math.Min(textWidth, Math.Max(0, bounds.Width - iconSize.Width - gap));
        int total = iconSize.Width + gap + textWidth;

        int x = (textFlags & TextFormatFlags.HorizontalCenter) != 0 ? bounds.X + (bounds.Width - total) / 2
            : (textFlags & TextFormatFlags.Right) != 0 ? bounds.Right - total
            : bounds.X;

        var vertical = textFlags & (TextFormatFlags.Top | TextFormatFlags.VerticalCenter | TextFormatFlags.Bottom);
        // Sağdan sola: ikon metnin öbür yanına geçer (IconPosition okuma yönüne göredir). Meşgul göstergesi hep metnin önündedir.
        bool iconFirst = (_busy || IconPosition == TwIconPosition.Left) != TwRtl.NeedsMirroring(this);
        var iconRect = new Rectangle(iconFirst ? x : x + textWidth + gap, bounds.Y, iconSize.Width, bounds.Height);
        var textRect = new Rectangle(iconFirst ? x + iconSize.Width + gap : x, bounds.Y, textWidth, bounds.Height);

        if (_busy) DrawSpinner(graphics, AlignVertically(iconRect, em, vertical), TwDisabledText.TextColor(this));
        else TwIconRenderer.DrawIcon(graphics, icon, em, AlignVertically(iconRect, em, vertical), TwDisabledText.TextColor(this));
        if (hasText)
        {
            var flags = (textFlags & ~(TextFormatFlags.HorizontalCenter | TextFormatFlags.Right)) | TextFormatFlags.NoPadding;
            TwText.Draw(graphics, shown, Font, textRect, TwDisabledText.TextColor(this), flags, LetterSpacing);
        }
    }
}

public enum TwIconPosition
{
    Left,
    Right,
}
