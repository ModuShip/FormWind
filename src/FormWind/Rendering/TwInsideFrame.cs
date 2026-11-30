using System;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace FormWind;

/// <summary>
/// The border and corners of a native text box (<c>frame-inside</c>) drawn in the box's own non-client area instead of on
/// its parent around it (<see cref="TwOutset"/>): a control placed over the box (a popup panel, a sibling higher in the z
/// order) no longer hides the frame, and the frame does not depend on the parent repainting. The frame takes room inside
/// the box's bounds; an auto-sized single-line box grows by it, so the text keeps its height. Rounded corners are filled
/// with the parent's background color.
/// </summary>
internal sealed class TwInsideFrame : NativeWindow
{
    private static readonly ConditionalWeakTable<TextBoxBase, TwInsideFrame> Table = new ConditionalWeakTable<TextBoxBase, TwInsideFrame>();

    private readonly TextBoxBase _box;
    private TwChrome _chrome;
    private float _gap;
    private bool _attached = true;
    private bool? _originalAutoSize;
    private int _grownBy;

    private TwInsideFrame(TextBoxBase box)
    {
        _box = box;
        box.HandleCreated += OnHandleCreated;
        box.BackColorChanged += OnColorChanged;
        box.ParentChanged += OnParentChanged;
        HookParent();
        if (box.IsHandleCreated) AssignHandle(box.Handle);
    }

    public static bool IsAttached(TextBoxBase box) => Table.TryGetValue(box, out var frame) && frame._attached;

    /// <summary>The frame drawn now; <c>null</c> when none is.</summary>
    public static TwChrome? FrameOf(TextBoxBase box) => Table.TryGetValue(box, out var frame) && frame._attached ? frame._chrome : null;

    /// <summary>Room the frame takes on each side (device pixels).</summary>
    public static Padding InsetOf(TextBoxBase box) => Table.TryGetValue(box, out var frame) && frame._attached ? frame.Inset : Padding.Empty;

    public static void Attach(TextBoxBase box, TwChrome chrome, float gap)
    {
        var frame = Table.GetValue(box, b => new TwInsideFrame(b));
        bool resized = !frame._attached || frame.Inset != InsetFor(chrome, gap);
        frame._attached = true;
        frame._chrome = chrome;
        frame._gap = gap;
        if (resized) frame.Relayout();
        else frame.RedrawFrame();
    }

    public static void Detach(TextBoxBase box)
    {
        if (!Table.TryGetValue(box, out var frame) || !frame._attached) return;
        frame._attached = false;
        frame.Relayout();
    }

    private Padding Inset => _attached ? InsetFor(_chrome, _gap) : Padding.Empty;

    private static Padding InsetFor(TwChrome chrome, float gap) => new Padding(
        (int)Math.Ceiling(gap + chrome.BorderLeft), (int)Math.Ceiling(gap + chrome.BorderTop),
        (int)Math.Ceiling(gap + chrome.BorderRight), (int)Math.Ceiling(gap + chrome.BorderBottom));

    // Tek satırlı AutoSize kutunun yüksekliği yazıya göre hesaplanır ve çerçeveyi bilmez: AutoSize kapatılıp yükseklik
    // çerçeve kadar büyütülür, çerçeve kalkınca geri verilir.
    private void Relayout()
    {
        int vertical = Inset.Vertical;
        if (_box is TextBox { Multiline: false } && (_originalAutoSize ?? _box.AutoSize))
        {
            if (vertical > 0 && _originalAutoSize is null)
            {
                _originalAutoSize = true;
                int height = _box.PreferredHeight;
                _box.AutoSize = false;
                _box.Height = height + vertical;
                _grownBy = vertical;
            }
            else if (vertical > 0)
            {
                _box.Height += vertical - _grownBy;
                _grownBy = vertical;
            }
            else if (_originalAutoSize is true)
            {
                _box.Height -= _grownBy;
                _box.AutoSize = true;
                _originalAutoSize = null;
                _grownBy = 0;
            }
        }
        if (_box.IsHandleCreated)
            SetWindowPos(_box.Handle, IntPtr.Zero, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoZOrder | SwpNoActivate | SwpFrameChanged);
        RedrawFrame();
    }

    private void RedrawFrame()
    {
        if (_box.IsHandleCreated) RedrawWindow(_box.Handle, IntPtr.Zero, IntPtr.Zero, RdwFrame | RdwInvalidate);
    }

    private Control? _parent;

    private void HookParent()
    {
        if (_parent != null) _parent.BackColorChanged -= OnColorChanged;
        _parent = _box.Parent;
        if (_parent != null) _parent.BackColorChanged += OnColorChanged;
    }

    private void OnParentChanged(object? sender, EventArgs e)
    {
        HookParent();
        RedrawFrame();
    }

    private void OnColorChanged(object? sender, EventArgs e)
    {
        if (_attached) RedrawFrame();
    }

    private void OnHandleCreated(object? sender, EventArgs e)
    {
        if (Handle != _box.Handle) AssignHandle(_box.Handle);
        // Yeni pencere çerçevesiz hesaplanmış olabilir: istemci alanı yeniden hesaplanır.
        if (_attached) Relayout();
    }

    protected override void WndProc(ref Message m)
    {
        switch (m.Msg)
        {
            case WmNcCalcSize when _attached:
            {
                // İlk RECT önerilen pencere alanıdır (wParam 0 iken tek RECT): çerçeve kadar daraltılıp kalanı (kaydırma
                // çubukları) kutunun kendi hesabına bırakılır.
                var inset = Inset;
                var rect = Marshal.PtrToStructure<Rect>(m.LParam);
                rect.Left += inset.Left;
                rect.Top += inset.Top;
                rect.Right = Math.Max(rect.Left, rect.Right - inset.Right);
                rect.Bottom = Math.Max(rect.Top, rect.Bottom - inset.Bottom);
                Marshal.StructureToPtr(rect, m.LParam, false);
                base.WndProc(ref m);
                return;
            }
            case WmNcPaint when _attached:
                base.WndProc(ref m);
                PaintFrame();
                m.Result = IntPtr.Zero;
                return;
            case WmNcDestroy:
                base.WndProc(ref m);
                ReleaseHandle();
                return;
        }
        base.WndProc(ref m);
    }

    private void PaintFrame()
    {
        var dc = GetWindowDC(_box.Handle);
        if (dc == IntPtr.Zero) return;
        try
        {
            using var graphics = Graphics.FromHdc(dc);
            var bounds = new Rectangle(Point.Empty, _box.Size);
            var inset = Inset;
            // Yalnızca çerçeve şeridi boyanır; içerisi (yazı ve kaydırma çubukları) kutunundur.
            using var ring = new Region(bounds);
            ring.Exclude(Rectangle.FromLTRB(inset.Left, inset.Top, bounds.Width - inset.Right, bounds.Height - inset.Bottom));
            graphics.Clip = ring;
            using (var corners = new SolidBrush(_box.Parent?.BackColor ?? SystemColors.Control))
                graphics.FillRectangle(corners, bounds);
            graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            TwPainter.FillRounded(graphics, bounds, _chrome.Radius, _box.BackColor);
            TwPainter.StrokeChrome(graphics, bounds, _chrome);
        }
        finally
        {
            ReleaseDC(_box.Handle, dc);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    private const int WmNcCalcSize = 0x0083;
    private const int WmNcPaint = 0x0085;
    private const int WmNcDestroy = 0x0082;
    private const int SwpNoSize = 0x0001;
    private const int SwpNoMove = 0x0002;
    private const int SwpNoZOrder = 0x0004;
    private const int SwpNoActivate = 0x0010;
    private const int SwpFrameChanged = 0x0020;
    private const int RdwInvalidate = 0x0001;
    private const int RdwFrame = 0x0400;

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int cx, int cy, int flags);

    [DllImport("user32.dll")]
    private static extern bool RedrawWindow(IntPtr hwnd, IntPtr update, IntPtr region, int flags);

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindowDC(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
}
