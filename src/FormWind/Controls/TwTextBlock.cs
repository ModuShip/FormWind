using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace FormWind;

/// <summary>The role of a paragraph in a <see cref="TwTextBlock"/>.</summary>
public enum TwTextParagraphKind
{
    /// <summary>In the control's own font and color.</summary>
    Body,

    /// <summary>Bold, close to the paragraph after it; styled with <c>label:</c>.</summary>
    Heading,

    /// <summary>In a softer color; styled with <c>hint:</c>.</summary>
    Muted,
}

/// <summary>A paragraph of a <see cref="TwTextBlock"/>; it wraps to the width of the control and may hold line breaks.</summary>
public sealed class TwTextParagraph
{
    public TwTextParagraph(string text, TwTextParagraphKind kind = TwTextParagraphKind.Body)
    {
        Text = text ?? throw new ArgumentNullException(nameof(text));
        Kind = kind;
    }

    public string Text { get; }

    public TwTextParagraphKind Kind { get; }
}

/// <summary>The paragraphs of a <see cref="TwTextBlock"/>, from top to bottom.</summary>
public sealed class TwTextParagraphCollection : Collection<TwTextParagraph>
{
    private readonly Action _changed;

    internal TwTextParagraphCollection(Action changed) => _changed = changed;

    /// <summary>Adds a paragraph.</summary>
    public void Add(string text, TwTextParagraphKind kind = TwTextParagraphKind.Body) => Add(new TwTextParagraph(text, kind));

    /// <summary>Replaces all paragraphs and lays the control out once.</summary>
    public void Reset(IEnumerable<TwTextParagraph> paragraphs)
    {
        var items = (paragraphs ?? throw new ArgumentNullException(nameof(paragraphs))).ToList();
        if (items.Contains(null!)) throw new ArgumentException("A paragraph cannot be null.", nameof(paragraphs));
        Items.Clear();
        foreach (var item in items) Items.Add(item);
        _changed();
    }

    protected override void InsertItem(int index, TwTextParagraph item)
    {
        base.InsertItem(index, item ?? throw new ArgumentNullException(nameof(item)));
        _changed();
    }

    protected override void SetItem(int index, TwTextParagraph item)
    {
        base.SetItem(index, item ?? throw new ArgumentNullException(nameof(item)));
        _changed();
    }

    protected override void RemoveItem(int index)
    {
        base.RemoveItem(index);
        _changed();
    }

    protected override void ClearItems()
    {
        base.ClearItems();
        _changed();
    }
}

/// <summary>
/// Several wrapped paragraphs (a help page, a definition list, the explanation of a page) drawn by one control instead of a
/// <see cref="Label"/> each: one window handle and one drawing surface. With <c>AutoSize</c> (the default) the width is yours
/// and the height follows the text. Styled with the control's own classes (<c>text-sm text-surface-700</c>), headings with
/// <c>label:</c>, muted paragraphs with <c>hint:</c>, the space between paragraphs with <c>gap-*</c>. The text cannot be
/// selected; use a read-only <see cref="TwTextBox"/> for text to copy.
/// <code>
/// var block = new TwTextBlock { Dock = DockStyle.Top };
/// block.Paragraphs.Add("MTBF", TwTextParagraphKind.Heading);
/// block.Paragraphs.Add("Mean time between two failures of the same machine.");
/// tw.SetClasses(block, "text-sm label:text-base label:font-semibold gap-3");
/// </code>
/// </summary>
[ToolboxItem(true)]
[Description("Several wrapped paragraphs drawn by one control.")]
[DefaultProperty(nameof(Text))]
public class TwTextBlock : Control
{
    private const TextFormatFlags Flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.WordBreak;

    private int _paragraphGap = 8;
    private Color _headingColor = Color.Empty, _mutedColor = Color.Empty;
    private Font? _headingFont, _mutedFont;
    private (int Width, int Dpi, List<Rectangle> Places, int Height)? _measured;

    public TwTextBlock()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.CacheText, true);
        SetStyle(ControlStyles.Selectable, false);
        BackColor = Color.Transparent;
        TabStop = false;
        Paragraphs = new TwTextParagraphCollection(ContentChanged);
        AutoSize = true;
    }

    protected override Size DefaultSize => new Size(240, 60);

    /// <summary>
    /// The paragraphs; while there are none, each line of <see cref="Control.Text"/> is a body paragraph.
    /// <see cref="TwTextParagraphCollection.Reset"/> replaces many at once.
    /// </summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public TwTextParagraphCollection Paragraphs { get; }

    /// <summary>Space between paragraphs (96 DPI pixels), half of it after a heading; default 8 (set with <c>gap-*</c>).</summary>
    [Category("Layout"), DefaultValue(8)]
    public int ParagraphGap
    {
        get => _paragraphGap;
        set
        {
            value = Math.Max(0, value);
            if (_paragraphGap == value) return;
            _paragraphGap = value;
            ContentChanged();
        }
    }

    [Browsable(true), EditorBrowsable(EditorBrowsableState.Always), DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    [DefaultValue(true)]
    public override bool AutoSize
    {
        get => base.AutoSize;
        set
        {
            base.AutoSize = value;
            if (value) FitHeight();
        }
    }

    // Oluşturulurken (Paragraphs atanmadan) sorulabilir.
    private IReadOnlyList<TwTextParagraph> Shown =>
        Paragraphs is { Count: > 0 } ? Paragraphs
        : Text.Length == 0 ? Array.Empty<TwTextParagraph>()
        : Text.Replace("\r\n", "\n").Split('\n').Where(line => line.Trim().Length > 0).Select(line => new TwTextParagraph(line)).ToArray();

    private int Scale(int pixels) => (int)Math.Round(pixels * TwDpi.DeviceDpi(this) / 96f);

    private Font FontOf(TwTextParagraphKind kind) => kind switch
    {
        TwTextParagraphKind.Heading => _headingFont ?? TwFonts.Get(Font.FontFamily.Name, Font.SizeInPoints, FontStyle.Bold),
        TwTextParagraphKind.Muted => _mutedFont ?? Font,
        _ => Font,
    };

    private Color ColorOf(TwTextParagraphKind kind)
    {
        var color = kind switch
        {
            TwTextParagraphKind.Heading when !_headingColor.IsEmpty => _headingColor,
            TwTextParagraphKind.Muted => !_mutedColor.IsEmpty ? _mutedColor : TwCharts.Blend(ForeColor, TwCharts.Surface(this), 0.4f),
            _ => ForeColor,
        };
        return Enabled ? color : TwCharts.Blend(color, TwCharts.Surface(this), 0.5f);
    }

    /// <summary>Where each shown paragraph is drawn in a control of a width, and the height they need with the padding.</summary>
    internal (List<Rectangle> Places, int Height) Measure(int width)
    {
        int dpi = TwDpi.DeviceDpi(this);
        if (_measured is { } last && last.Width == width && last.Dpi == dpi) return (last.Places, last.Height);
        int room = Math.Max(1, width - Padding.Horizontal), top = Padding.Top, gap = 0;
        var places = new List<Rectangle>();
        foreach (var paragraph in Shown)
        {
            top += gap;
            var text = paragraph.Text.Length > 0 ? paragraph.Text : " ";
            int height = TextRenderer.MeasureText(text, FontOf(paragraph.Kind), new Size(room, int.MaxValue), Flags).Height;
            places.Add(new Rectangle(Padding.Left, top, room, height));
            top += height;
            gap = Scale(_paragraphGap) / (paragraph.Kind == TwTextParagraphKind.Heading ? 2 : 1);
        }
        _measured = (width, dpi, places, top + Padding.Bottom);
        return (places, top + Padding.Bottom);
    }

    // Yerleşim motorları sınırsız genişliği 0, 1 ya da int.MaxValue ile sorar: genişlik uygulamanındır, yalnız yükseklik hesaplanır.
    public override Size GetPreferredSize(Size proposedSize)
    {
        int width = proposedSize.Width > 1 && proposedSize.Width < short.MaxValue ? proposedSize.Width : Width;
        if (MaximumSize.Width > 0) width = Math.Min(width, MaximumSize.Width);
        width = Math.Max(width, MinimumSize.Width);
        return new Size(width, Measure(width).Height);
    }

    private bool HeightFollowsText => AutoSize && Dock is not (DockStyle.Left or DockStyle.Right or DockStyle.Fill);

    protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified)
    {
        if (Paragraphs != null && HeightFollowsText)
        {
            height = Measure(width).Height;
            specified |= BoundsSpecified.Height;
        }
        base.SetBoundsCore(x, y, width, height, specified);
    }

    private void FitHeight()
    {
        if (HeightFollowsText) Height = Measure(Width).Height;
    }

    private void ContentChanged()
    {
        _measured = null;
        FitHeight();
        Parent?.PerformLayout(this, nameof(Bounds));
        Invalidate();
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        ContentChanged();
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        ContentChanged();
    }

    protected override void OnPaddingChanged(EventArgs e)
    {
        base.OnPaddingChanged(e);
        ContentChanged();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var flags = Flags | TextFormatFlags.PreserveGraphicsClipping;
        if (TwRtl.NeedsMirroring(this)) flags |= TextFormatFlags.Right | TextFormatFlags.RightToLeft;
        var shown = Shown;
        var places = Measure(Width).Places;
        using var batch = new TwTextBatch(e.Graphics);
        for (int i = 0; i < shown.Count; i++)
            if (places[i].IntersectsWith(e.ClipRectangle))
                batch.DrawText(shown[i].Text, FontOf(shown[i].Kind), places[i], ColorOf(shown[i].Kind), flags);
    }

    /// <summary>Styles of the headings (<c>label:</c>) and the muted paragraphs (<c>hint:</c>); <c>null</c> = the built-in look.</summary>
    internal void SetPartStyles(Color? heading, Font? headingFont, Color? muted, Font? mutedFont)
    {
        _headingColor = heading ?? Color.Empty;
        _headingFont = headingFont;
        _mutedColor = muted ?? Color.Empty;
        _mutedFont = mutedFont;
        ContentChanged();
    }

    protected override AccessibleObject CreateAccessibilityInstance() => new TextBlockAccessibleObject(this);

    private sealed class TextBlockAccessibleObject : ControlAccessibleObject
    {
        private readonly TwTextBlock _owner;

        public TextBlockAccessibleObject(TwTextBlock owner) : base(owner) => _owner = owner;

        public override AccessibleRole Role => _owner.AccessibleRole == AccessibleRole.Default ? AccessibleRole.StaticText : _owner.AccessibleRole;

        public override string? Name => _owner.AccessibleName ?? string.Join(Environment.NewLine, _owner.Shown.Select(p => p.Text));
    }
}
