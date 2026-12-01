using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace FormWind;

/// <summary>What opens a <see cref="TwInfoTip"/>'s card.</summary>
public enum TwInfoTipTrigger
{
    /// <summary>Resting the pointer on the icon, a click, Enter or Space (default).</summary>
    HoverAndClick,

    /// <summary>Only a click, Enter or Space; the card stays until a click outside, Esc or another click on the icon.</summary>
    Click,
}

/// <summary>How a <see cref="TwInfoTip"/> draws its icon.</summary>
public enum TwInfoTipIconStyle
{
    /// <summary>The icon set's outline glyph in the text color (default).</summary>
    Outline,

    /// <summary>A filled circle in the text color with the glyph (<c>i</c>, <c>?</c>) cut out in the background color.</summary>
    Filled,
}

/// <summary>
/// A small info icon next to a term ("OEE", "MTBF") that opens a definition card: hovering shows it without taking the focus
/// and it stays while the pointer is in the card; a click, Enter or Space opens and closes it (with
/// <see cref="ClickOpensCard"/> = <c>false</c> a click and Enter raise <c>Click</c> instead). The card has a bold
/// <see cref="Title"/> and the wrapped <see cref="Description"/>, in the colors around the icon (dark on a dark page) until
/// <see cref="Card"/> is given classes or colors of its own. A font, padding or classes given to <see cref="Card"/> are kept:
/// the card is measured with them. <see cref="Trigger"/>, <see cref="ShowArrow"/> and <see cref="IconStyle"/> make a
/// click-only, pointing, filled help icon.
/// <code>
/// var oee = new TwInfoTip { Title = "OEE", Description = "Availability × performance × quality." };
/// header.Controls.Add(oee);
/// </code>
/// </summary>
[ToolboxItem(true)]
[DefaultProperty(nameof(Description))]
[Description("Info icon that shows a definition card.")]
public class TwInfoTip : Control
{
    private const int CardPadding = 12;
    private const int DefaultCardWidth = 280;
    private const int HoverDelay = 300;

    private readonly Label _title;
    private readonly Label _description;
    private readonly Label _footer;
    private TwPopover? _popover;
    private string _iconName = "info";
    private string _titleText = "";
    private string _descriptionText = "";
    private string _footerText = "";
    private Font? _footerFont;
    private const float FooterFontScale = 0.9f;
    private const float FooterFade = 0.6f;
    private int _maxCardWidth = DefaultCardWidth;
    private bool _hovered;
    private Font? _boldFont;
    // Uygulama ya da sınıflar kartın rengini verdiyse ikonun çevresinin renkleri artık atanmaz.
    private bool _customBack, _customFore, _customFont, _customPadding, _assigning;
    private TwInfoTipTrigger _trigger = TwInfoTipTrigger.HoverAndClick;
    private bool _showArrow;

    public TwInfoTip()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
        BackColor = Color.Transparent;
        TabStop = true;
        Cursor = Cursors.Help;
        AccessibleRole = AccessibleRole.HelpBalloon;
        _title = new Label { AutoSize = true, Dock = DockStyle.Top, UseMnemonic = false, BackColor = Color.Transparent };
        _description = new Label { AutoSize = true, Dock = DockStyle.Top, UseMnemonic = false, BackColor = Color.Transparent };
        _footer = new Label { AutoSize = true, Dock = DockStyle.Top, UseMnemonic = false, BackColor = Color.Transparent };
        Card = new TwPanel { CornerRadius = 8, BorderWidth = 1, Padding = new Padding(CardPadding) };
        // Dock = Top sırası: sonra eklenen üstte durur.
        Card.Controls.Add(_footer);
        Card.Controls.Add(_description);
        Card.Controls.Add(_title);
        Card.BackColorChanged += (_, _) => _customBack |= !_assigning;
        Card.ForeColorChanged += (_, _) => _customFore |= !_assigning;
        Card.FontChanged += (_, _) => _customFont |= !_assigning;
        Card.PaddingChanged += (_, _) => _customPadding |= !_assigning;
    }

    /// <summary>What opens the card: hover and click (default) or only a click (no card when the pointer passes over).</summary>
    [Category("Behavior"), DefaultValue(TwInfoTipTrigger.HoverAndClick)]
    public TwInfoTipTrigger Trigger
    {
        get => _trigger;
        set
        {
            if (_trigger == value) return;
            _trigger = value;
            if (_popover is null) return;
            if (value == TwInfoTipTrigger.Click) _popover.StopHover(this);
            else _popover.ShowOnHover(this, HoverDelay);
        }
    }

    /// <summary>The card points at the icon with a small arrow (<see cref="TwPopover.ShowArrow"/>).</summary>
    [Category("Appearance"), DefaultValue(false)]
    public bool ShowArrow
    {
        get => _showArrow;
        set
        {
            _showArrow = value;
            if (_popover != null) _popover.ShowArrow = value;
        }
    }

    /// <summary>How the icon is drawn: the outline glyph (default) or a filled circle.</summary>
    [Category("Appearance"), DefaultValue(TwInfoTipIconStyle.Outline)]
    public TwInfoTipIconStyle IconStyle
    {
        get => _iconStyle;
        set
        {
            if (_iconStyle == value) return;
            _iconStyle = value;
            Invalidate();
        }
    }

    private TwInfoTipIconStyle _iconStyle = TwInfoTipIconStyle.Outline;

    protected override Size DefaultSize => new Size(16, 16);

    /// <summary>The card's bold first line; empty = no title line.</summary>
    [Category("Appearance"), DefaultValue(""), Localizable(true)]
    public string Title
    {
        get => _titleText;
        set
        {
            _titleText = value ?? "";
            AccessibleName = _titleText.Length > 0 ? _titleText : null;
        }
    }

    /// <summary>The definition, wrapped at <see cref="MaxCardWidth"/>.</summary>
    [Category("Appearance"), DefaultValue(""), Localizable(true)]
    public string Description
    {
        get => _descriptionText;
        set
        {
            _descriptionText = value ?? "";
            AccessibleDescription = _descriptionText.Length > 0 ? _descriptionText : null;
        }
    }

    /// <summary>
    /// A faint, smaller last line under the description ("Click for details" when <see cref="ClickOpensCard"/> is <c>false</c>
    /// and a click opens a glossary page); empty = none.
    /// </summary>
    [Category("Appearance"), DefaultValue(""), Localizable(true)]
    public string Footer
    {
        get => _footerText;
        set => _footerText = value ?? "";
    }

    /// <summary>The icon drawn (a name of the icon set); default <c>info</c>, <c>help</c> for a question mark.</summary>
    [Category("Appearance"), DefaultValue("info")]
    public string IconName
    {
        get => _iconName;
        set
        {
            _iconName = string.IsNullOrEmpty(value) ? "info" : value;
            Invalidate();
        }
    }

    /// <summary>The widest the card gets before the description wraps (96 DPI pixels).</summary>
    [Category("Layout"), DefaultValue(DefaultCardWidth)]
    public int MaxCardWidth
    {
        get => _maxCardWidth;
        set => _maxCardWidth = Math.Max(80, value);
    }

    /// <summary>The card shown in the popover; give it classes (<c>card</c>, <c>bg-*</c>) or colors to style it.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public TwPanel Card { get; }

    /// <summary>Whether the card is open.</summary>
    [Browsable(false)]
    public bool IsOpen => _popover?.IsOpen == true;

    /// <summary>Opens the card.</summary>
    public void ShowCard()
    {
        if (!IsHandleCreated || !Visible) return;
        Popover.Show(this);
    }

    /// <summary>Closes the card.</summary>
    public void HideCard() => _popover?.Close();

    private TwPopover Popover
    {
        get
        {
            if (_popover != null) return _popover;
            _popover = new TwPopover { Content = Card, FocusContent = false, Placement = TwPopoverPlacement.BottomStart, ShowArrow = _showArrow };
            _popover.Opening += (_, _) => PrepareCard();
            if (_trigger == TwInfoTipTrigger.HoverAndClick) _popover.ShowOnHover(this, HoverDelay);
            return _popover;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        _ = Popover;   // the hover opening starts with the icon on screen
    }

    private int Scale(int pixels) => (int)Math.Round(pixels * TwDpi.DeviceDpi(this) / 96f);

    // Kart, açılışta metinlere ve ikonun çevresinin renklerine göre hazırlanır.
    private void PrepareCard()
    {
        int width = Scale(_maxCardWidth);
        _assigning = true;
        try
        {
            if (!_customBack) Card.BackColor = TwColorsOf.EffectiveBack(this);
            if (!_customFore) Card.ForeColor = ForeColor;
            // Kartın kendi fontu ve dolgusu (Card.Font / Card.Padding ya da sınıfların text-* / p-* değeri) korunur.
            if (!_customFont) Card.Font = Font;
            if (!_customPadding) Card.Padding = new Padding(Scale(CardPadding));
        }
        finally
        {
            _assigning = false;
        }
        Card.BorderColor = TwMotion.Blend(Card.BackColor, Card.ForeColor, 0.18f);

        var font = Card.Font;
        var cardPadding = Card.Padding;
        _title.Text = _titleText;
        _title.Visible = _titleText.Length > 0;
        if (_boldFont is null || !_boldFont.FontFamily.Equals(font.FontFamily) || _boldFont.Size != font.Size)
        {
            var old = _boldFont;
            _boldFont = new Font(font, FontStyle.Bold);
            _title.Font = _boldFont;
            old?.Dispose();
        }
        _title.Margin = Padding.Empty;
        _description.Text = _descriptionText;
        _description.Visible = _descriptionText.Length > 0;
        int inner = Math.Max(1, width - cardPadding.Horizontal);
        _description.MaximumSize = new Size(inner, 0);

        var footer = PrepareFooter(inner, font);
        // Visible okunmaz: kart gizli açılır pencerede dururken etiketler görünmez sayılır ve ikinci açılışta ölçülmezdi.
        bool hasTitle = _titleText.Length > 0, hasDescription = _descriptionText.Length > 0;
        var title = hasTitle ? TextRenderer.MeasureText(_titleText, _title.Font, new Size(inner, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix) : Size.Empty;
        var text = hasDescription ? _description.GetPreferredSize(new Size(inner, 0)) : Size.Empty;
        int gap = hasTitle && hasDescription ? Scale(4) : 0;
        _title.Padding = new Padding(0, 0, 0, gap);
        int contentWidth = Math.Max(Math.Max(title.Width, text.Width), footer.Width);
        Card.Size = new Size(Math.Min(width, contentWidth + cardPadding.Horizontal), title.Height + gap + text.Height + footer.Height + cardPadding.Vertical);
    }

    // Alt satır: kartın yazı renginin soluğu, biraz küçük yazı; üstündeki metinden boşlukla ayrılır.
    private Size PrepareFooter(int inner, Font font)
    {
        _footer.Text = _footerText;
        _footer.Visible = _footerText.Length > 0;
        if (_footerText.Length == 0) return Size.Empty;
        float size = Math.Max(1f, font.Size * FooterFontScale);
        if (_footerFont is null || !_footerFont.FontFamily.Equals(font.FontFamily) || _footerFont.Size != size)
        {
            var old = _footerFont;
            _footerFont = new Font(font.FontFamily, size, font.Style, font.Unit);
            _footer.Font = _footerFont;
            old?.Dispose();
        }
        _footer.ForeColor = TwMotion.Blend(Card.BackColor, Card.ForeColor, FooterFade);
        int gap = _titleText.Length > 0 || _descriptionText.Length > 0 ? Scale(6) : 0;
        _footer.Padding = new Padding(0, gap, 0, 0);
        _footer.MaximumSize = new Size(inner, 0);
        var measured = _footer.GetPreferredSize(new Size(inner, 0));
        return measured;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        TwPainter.PaintParentBackground(this, e.Graphics);
        var back = TwColorsOf.EffectiveBack(this);
        var color = Enabled
            ? _hovered || Focused || IsOpen ? ForeColor : TwMotion.Blend(back, ForeColor, 0.6f)
            : TwMotion.Blend(back, ForeColor, 0.35f);
        int size = Math.Min(Width, Height);
        var bounds = new Rectangle((Width - size) / 2, (Height - size) / 2, size, size);
        if (_iconStyle == TwInfoTipIconStyle.Filled) PaintFilled(e.Graphics, bounds, color, back);
        else TwIconRenderer.DrawIcon(e.Graphics, _iconName, size, bounds, color);
        if (Focused && ShowFocusCues)
            TwPainter.StrokeRounded(e.Graphics, ClientRectangle, size / 2f, 1f, ForeColor);
    }

    // Dolu daire ve içinde zemin renginde "i" ya da "?" (help/question ikonlarında).
    private void PaintFilled(Graphics graphics, Rectangle bounds, Color color, Color back)
    {
        var state = graphics.Save();
        graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using (var brush = new SolidBrush(color)) graphics.FillEllipse(brush, bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1);
        graphics.Restore(state);
        string glyph = _iconName.IndexOf("help", StringComparison.OrdinalIgnoreCase) >= 0
            || _iconName.IndexOf("question", StringComparison.OrdinalIgnoreCase) >= 0 ? "?" : "i";
        float points = Math.Max(1f, bounds.Height * 0.62f * 72f / TwDpi.DeviceDpi(this));
        using var font = new Font(Font.FontFamily, points, FontStyle.Bold);
        TextRenderer.DrawText(graphics, glyph, font, bounds, back.A == 255 ? back : SystemColors.Window,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hovered = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hovered = false;
        Invalidate();
    }

    /// <summary>
    /// Whether a click and Enter open and close the card (default). <c>false</c> = they raise <see cref="Control.Click"/> only
    /// (e.g. to open a glossary page) and close an open card; the card still opens on hover and Space toggles it for the keyboard.
    /// </summary>
    [Category("Behavior"), DefaultValue(true)]
    public bool ClickOpensCard { get; set; } = true;

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        if (ClickOpensCard) Toggle();
        else HideCard();
    }

    // Enter formun AcceptButton'una, Esc CancelButton'una gitmeden ikona gelir (Esc yalnızca kart açıkken).
    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Enter or Keys.Space || keyData == Keys.Escape && IsOpen || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Enter && !ClickOpensCard)
        {
            OnClick(EventArgs.Empty);
            e.Handled = true;
        }
        else if (e.KeyCode is Keys.Enter or Keys.Space)
        {
            Toggle();
            e.Handled = true;
        }
        else if (e.KeyCode == Keys.Escape && IsOpen)
        {
            HideCard();
            e.Handled = true;
        }
    }

    private void Toggle()
    {
        if (IsOpen && !Popover.IsOpenFromHover) HideCard();
        else ShowCard();
        Invalidate();
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            // Açılır pencere kartın sahibidir; hiç açılmadıysa kart burada atılır.
            if (_popover != null) _popover.Dispose();
            else Card.Dispose();
            _boldFont?.Dispose();
            _footerFont?.Dispose();
        }
        base.Dispose(disposing);
    }
}
