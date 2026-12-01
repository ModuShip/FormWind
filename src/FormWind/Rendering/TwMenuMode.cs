using System;
using System.Reflection;
using System.Windows.Forms;

namespace FormWind;

/// <summary>
/// Whether a <see cref="ToolStripDropDown"/> (a context menu, a drop-down list, a popover) is open on this thread. WinForms
/// keeps it in the internal <c>ToolStripManager.ModalMenuFilter.InMenuMode</c>; while it is set, mouse moves meant for other
/// windows are swallowed.
/// </summary>
internal static class TwMenuMode
{
    private static readonly Lazy<Func<bool>?> Reader = new Lazy<Func<bool>?>(CreateReader);

    /// <summary>Tests swap it to simulate an open menu.</summary>
    internal static Func<bool>? Override { get; set; }

    public static bool IsActive()
    {
        if (Override is { } simulated) return simulated();
        var reader = Reader.Value;
        if (reader is null) return false;
        try
        {
            return reader();
        }
        catch (TargetInvocationException ex)
        {
            System.Diagnostics.Trace.TraceWarning("FormWind: reading ToolStripManager's menu mode failed: " + ex.InnerException?.Message);
            return false;
        }
    }

    private static Func<bool>? CreateReader()
    {
        var filter = typeof(ToolStripManager).GetNestedType("ModalMenuFilter", BindingFlags.NonPublic);
        var property = filter?.GetProperty("InMenuMode", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        if (property?.GetGetMethod(nonPublic: true) is not { } getter || getter.ReturnType != typeof(bool)) return null;
        return () => (bool)getter.Invoke(null, null)!;
    }
}
