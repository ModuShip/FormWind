using System;
using System.Windows.Forms;

namespace FormWind;

/// <summary>
/// The DPI values FormWind scales with, and a way to simulate another display scale in tests.
/// <para>
/// Class values are 96 DPI pixels (<c>text-[13px]</c>, <c>h-10</c>) and are multiplied by <see cref="DeviceDpi(Control)"/> / 96;
/// font sizes in points are converted with <see cref="SystemDpi"/>. An application that multiplies class values by its own
/// scale factor therefore scales them twice: on a developer machine at 100 % nothing shows, at 125 % text is 25 % too large.
/// <see cref="Simulate(int)"/> makes FormWind behave as on another scale without changing the display:
/// </para>
/// <code>
/// using (TwDpi.Simulate(120))            // 125 %
/// using (var form = new MainForm())
/// using (var picture = TwOffscreen.Render(form))
///     picture.Save("main-125.png");
/// </code>
/// </summary>
/// <remarks>
/// On .NET Framework, WinForms applies the <c>DpiAwareness</c> setting from app.config when the first <see cref="Control"/> is
/// created. GDI+ reads the screen DPI once when it starts: if a <c>Font</c> is created before that (e.g. while loading the theme),
/// GDI+ stays at 96 DPI in a PerMonitorV2 application and native controls (TextBox) draw their fonts too small. FormWind
/// initializes WinForms' DPI handling before touching GDI+.
/// </remarks>
public static class TwDpi
{
#if NETFRAMEWORK
    private static bool _initialized;
#endif

    private static int _systemDpi;

    /// <summary>
    /// The process's system DPI (the primary screen at startup). Font sizes in points are converted to pixels with this DPI;
    /// under PerMonitorV2 a control on a screen with another DPI needs its font enlarged by <see cref="FontScale"/>.
    /// </summary>
    public static int SystemDpi
    {
        get
        {
            if (_systemDpi == 0)
            {
                EnsureInitialized();
                using var g = System.Drawing.Graphics.FromHwnd(System.IntPtr.Zero);
                _systemDpi = (int)System.Math.Round(g.DpiY);
            }
            return _systemDpi;
        }
    }

    /// <summary>
    /// Ratio between the control's screen and the system DPI (1 in DPI-unaware and system-aware applications, unless
    /// <see cref="Simulate(int)"/> is active); <c>text-*</c> font sizes are multiplied by it.
    /// </summary>
    public static float FontScale(Control control) => DeviceDpi(control) / (float)SystemDpi;

    /// <summary>
    /// DPI of the screen the control is on. On .NET Framework some controls (e.g. Label) do not update their own
    /// <c>DeviceDpi</c> when the screen changes; the form's value is used.
    /// </summary>
    public static int DeviceDpi(Control control) => DeviceDpiOverride ?? control.FindForm()?.DeviceDpi ?? control.DeviceDpi;

    /// <summary>
    /// <paramref name="pixels"/> at 96 DPI (the unit of class values) in device pixels of the control's screen, for sizes set
    /// in code: <c>TwDpi.Scale(this, 8)</c> is 12 at 150 %.
    /// </summary>
    public static int Scale(Control control, int pixels)
    {
        if (control is null) throw new ArgumentNullException(nameof(control));
        return (int)Math.Round(pixels * DeviceDpi(control) / 96f, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Scale of positions and sizes computed in code without a control at hand (1.25 at 125 %): the simulated DPI
    /// (<see cref="Simulate(int)"/>) or <see cref="SystemDpi"/>, over 96. Class values are already scaled by FormWind: do not
    /// multiply them. Under PerMonitorV2 use <see cref="Scale(Control, int)"/>, which knows the control's screen.
    /// </summary>
    public static float Factor => (DeviceDpiOverride ?? SystemDpi) / 96f;

    /// <summary><paramref name="pixels"/> at 96 DPI multiplied by <see cref="Factor"/> and rounded.</summary>
    public static int Scale(int pixels) => (int)Math.Round(pixels * Factor, MidpointRounding.AwayFromZero);

    /// <summary>
    /// A simulation (<see cref="Simulate(int)"/>) started or ended. Recompute sizes and fonts kept in static fields here: those
    /// computed before the simulation stay at the old scale. Static event: unsubscribe objects that live shorter than the application.
    /// Not raised when a window moves to another screen (WinForms' <c>DpiChanged</c>).
    /// </summary>
    public static event EventHandler? Changed;

    private static void SetSimulatedDpi(int? dpi)
    {
        if (DeviceDpiOverride == dpi) return;
        DeviceDpiOverride = dpi;
        Changed?.Invoke(null, EventArgs.Empty);
    }

    // Testler: sınıf değerlerinin ölçeklendiği ekran DPI'si (ör. %150 için 144). Uygulamalar Simulate kullanır.
    internal static int? DeviceDpiOverride { get; set; }

    /// <summary>The DPI <see cref="Simulate(int)"/> currently simulates, or <c>null</c> when the real displays are used.</summary>
    public static int? SimulatedDpi => DeviceDpiOverride;

    /// <summary>
    /// Makes FormWind draw as on a display with <paramref name="dpi"/> (120 = 125 %, 144 = 150 %) until the returned scope is
    /// disposed: <see cref="DeviceDpi(Control)"/> returns it, so class sizes (<c>h-10</c>, <c>p-4</c>) and <c>text-*</c> fonts
    /// get the pixel sizes they would have there (<c>text-[13px]</c> at 120 is 16.25 px). Fonts are still rendered by GDI at the
    /// real <see cref="SystemDpi"/>, which does not change. Controls styled inside the scope get the simulated sizes; controls
    /// styled before it keep theirs until they are styled again (<see cref="TailwindProvider.RefreshAll"/>). Fonts that do not
    /// come from a <c>text-*</c> class and WinForms' own scaling (<c>AutoScaleMode</c>, native control metrics) do not change.
    /// Sizes set in code or in the designer (<c>Height = 30</c>) therefore stay as they are, while on a real display
    /// <c>AutoScaleMode</c> would enlarge them: a box whose padding and font grow but whose height was set in code clips its
    /// text only under the simulation. Give such sizes as classes (<c>h-[30px]</c>) or with <see cref="Scale(Control, int)"/>
    /// to check them at another scale. The setting is process-wide: use it from one UI thread, and dispose nested scopes in reverse order (each restores the
    /// value it replaced). Start it before the application's static fields are initialized (first line of <c>Main</c>): sizes and
    /// fonts already computed with <see cref="Factor"/> or <see cref="Scale(int)"/> keep the old scale; <see cref="Changed"/> tells when to
    /// compute them again.
    /// </summary>
    public static IDisposable Simulate(int dpi)
    {
        if (dpi < 48 || dpi > 960) throw new ArgumentOutOfRangeException(nameof(dpi), dpi, "48–960");
        var scope = new SimulationScope(DeviceDpiOverride);
        SetSimulatedDpi(dpi);
        return scope;
    }

    private sealed class SimulationScope : IDisposable
    {
        private readonly int? _previous;
        private bool _disposed;

        public SimulationScope(int? previous) => _previous = previous;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            SetSimulatedDpi(_previous);
        }
    }

    internal static bool EnsureInitialized()
    {
#if NETFRAMEWORK
        if (!_initialized)
        {
            _initialized = true;
            // WinForms DPI ayarını (app.config DpiAwareness) ilk Control'de uygular. Kontrol oluşturmadan aynı başlatıcı
            // çağrılır: FormWind Main'den önce (statik alanda TwFonts.Register) başlasa da uygulamanın
            // SetCompatibleTextRenderingDefault ve EnableVisualStyles çağrılarına bir kontrol önce gelmiş olmaz.
            var init = typeof(Control).Assembly.GetType("System.Windows.Forms.DpiHelper")?.GetMethod("InitializeDpiHelperForWinforms",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic,
                null, System.Type.EmptyTypes, null);
            try
            {
                if (init != null) init.Invoke(null, null);
                else using (new Control()) { }
            }
            catch (System.Reflection.TargetInvocationException)
            {
                using (new Control()) { }
            }
        }
#endif
        return true;
    }
}
