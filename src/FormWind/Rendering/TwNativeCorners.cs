using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace FormWind;

/// <summary>How Windows 11 draws the corners of a window (<see cref="TwNativeCorners.Set"/>).</summary>
public enum TwCornerPreference
{
    /// <summary>The system decides (frameless and small windows get square corners).</summary>
    Default = 0,

    /// <summary>Square corners.</summary>
    Square = 1,

    /// <summary>Rounded corners (8 px).</summary>
    Round = 2,

    /// <summary>Small rounded corners (4 px), as menus and tool tips have.</summary>
    RoundSmall = 3,
}

/// <summary>
/// Windows 11 rounded corners for a window the system would leave square: a frameless form, a popup, a small dialog.
/// Drawn by the desktop window manager, so the corners are smooth and keep the window's shadow, unlike a clipping
/// <see cref="Control.Region"/>. Does nothing on older Windows. Call it once the handle exists (in <c>OnHandleCreated</c>
/// or <c>Load</c>); a form whose handle is recreated needs it again.
/// <code>
/// protected override void OnHandleCreated(EventArgs e)
/// {
///     base.OnHandleCreated(e);
///     TwNativeCorners.Round(this);
/// }
/// </code>
/// </summary>
public static class TwNativeCorners
{
    private const int DwmwaWindowCornerPreference = 33;
    private const int DwmwaBorderColor = 34;
    // DWMWA_COLOR_NONE: no border; DWMWA_COLOR_DEFAULT: the system's border.
    private const uint DwmColorNone = 0xFFFFFFFE;
    private const uint DwmColorDefault = 0xFFFFFFFF;

    /// <summary>Rounds <paramref name="form"/>'s corners; returns whether Windows accepted it.</summary>
    public static bool Round(Form form) => Set(form, TwCornerPreference.Round);

    /// <summary>Sets how Windows draws <paramref name="form"/>'s corners; returns whether Windows accepted it.</summary>
    public static bool Set(Form form, TwCornerPreference preference)
    {
        if (form is null) throw new ArgumentNullException(nameof(form));
        if (!form.IsHandleCreated) return false;
        try
        {
            int value = (int)preference;
            return DwmSetWindowAttribute(form.Handle, DwmwaWindowCornerPreference, ref value, sizeof(int)) == 0;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            // Eski Windows: köşeler düz kalır.
            return false;
        }
    }

    /// <summary>
    /// Sets the color of the thin border Windows 11 draws around <paramref name="form"/> (<c>DWMWA_BORDER_COLOR</c>), to match
    /// a frameless window's or sheet's own frame. <see cref="Color.Empty"/> gives back the system's border,
    /// <see cref="Color.Transparent"/> removes it. Returns whether Windows accepted it (<c>false</c> before Windows 11).
    /// </summary>
    public static bool SetBorderColor(Form form, Color color)
    {
        if (form is null) throw new ArgumentNullException(nameof(form));
        if (!form.IsHandleCreated) return false;
        uint value = color.IsEmpty ? DwmColorDefault
            : color.A == 0 ? DwmColorNone
            : (uint)(color.R | (color.G << 8) | (color.B << 16));   // COLORREF: 0x00BBGGRR
        try
        {
            int raw = unchecked((int)value);
            return DwmSetWindowAttribute(form.Handle, DwmwaBorderColor, ref raw, sizeof(int)) == 0;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            return false;
        }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
