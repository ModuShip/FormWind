using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace FormWind;

public enum TwDialogKind
{
    Info,
    Success,
    Warning,
    Error,
    Question,

    /// <summary>No icon: the title and message start at the left edge (<see cref="TwToast"/> still shows the info icon).</summary>
    None,
}

/// <summary>Where a <see cref="TwDialog"/> shows its title.</summary>
public enum TwDialogTitle
{
    /// <summary>Only in the dialog, above the message; the window's title bar stays empty (default).</summary>
    Body,

    /// <summary>Only in the window's title bar, as <c>MessageBox</c> does.</summary>
    Caption,

    /// <summary>In both places (before 0.2.1).</summary>
    Both,
}

public enum TwDialogButtons
{
    Ok,
    OkCancel,
    YesNo,
    YesNoCancel,
}

/// <summary><see cref="TwDialog"/> options.</summary>
public sealed class TwDialogOptions
{
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public TwDialogKind Kind { get; set; } = TwDialogKind.Info;
    public TwDialogButtons Buttons { get; set; } = TwDialogButtons.Ok;

    /// <summary>Where the title is shown: above the message (default), in the title bar, or both.</summary>
    public TwDialogTitle TitlePlacement { get; set; } = TwDialogTitle.Body;

    /// <summary>The button Enter presses (default: the first positive button).</summary>
    public DialogResult? DefaultResult { get; set; }

    /// <summary>The positive button is drawn red (as in a delete confirmation).</summary>
    public bool Danger { get; set; }

    /// <summary>Dark mode; when not set, taken from the owner form's title bar (if it has FormWind classes).</summary>
    public bool? Dark { get; set; }

    /// <summary>
    /// The dialog's surface (and title bar) color; when not set, <see cref="TwDialog.LightBackColor"/> or
    /// <see cref="TwDialog.DarkBackColor"/>, so the dialog can match the application's own surface (<c>#2a2a2c</c>).
    /// </summary>
    public Color? BackColor { get; set; }

    /// <summary>Text of the positive button (OK / Yes), e.g. "Save"; when not set, <see cref="TwDialog.Texts"/>.</summary>
    public string? OkText { get; set; }

    /// <summary>
    /// A text box under the message (a name for a saved search); the dialog gets OK and Cancel unless <see cref="Buttons"/>
    /// says otherwise. After OK, <see cref="TwDialogForm.InputText"/> holds the text.
    /// </summary>
    public bool ShowInput { get; set; }

    /// <summary>The text box's initial text (selected when the dialog opens).</summary>
    public string InputText { get; set; } = "";

    /// <summary>Label above the text box.</summary>
    public string InputLabel { get; set; } = "";

    /// <summary>Hint in the empty text box.</summary>
    public string InputPlaceholder { get; set; } = "";

    /// <summary>OK is refused while the text is empty (with <see cref="TwTexts.Required"/>).</summary>
    public bool InputRequired { get; set; }

    /// <summary>Longest text allowed (0 = no limit).</summary>
    public int InputMaxLength { get; set; }

    /// <summary>Checks the text when OK is pressed: returns an error to show under the box, or <c>null</c> to close.</summary>
    public Func<string, string?>? InputValidator { get; set; }
}

/// <summary>
/// A stylable dialog instead of MessageBox: icon, title, message and right-aligned buttons.
/// <code>
/// if (TwDialog.Show(this, "Delete this order?", "Confirm delete", TwDialogKind.Warning, TwDialogButtons.YesNo, danger: true) == DialogResult.Yes) …
/// </code>
/// Button texts come from <see cref="TwTexts"/> and can be overridden with <see cref="Texts"/>. Esc cancels/answers no, Enter is the default button.
/// <para><c>Show</c> and <c>Prompt</c> may be called from any thread, like <c>MessageBox.Show</c>: called off the UI thread they
/// run on the owner's thread, and on a thread of their own when no owner is given.</para>
/// </summary>
public static class TwDialog
{
    /// <summary>
    /// Overrides button texts (e.g. <c>Texts[DialogResult.Yes] = "Delete"</c>). Buttons not listed here
    /// take their text from <see cref="TwTexts.Current"/>.
    /// </summary>
    public static Dictionary<DialogResult, string> Texts { get; } = new Dictionary<DialogResult, string>();

    /// <summary>Surface of light dialogs and toasts' dialogs app-wide; <see cref="Color.Empty"/> = the surface of the theme's <c>card</c> component (white by default).</summary>
    public static Color LightBackColor { get; set; } = Color.Empty;

    /// <summary>
    /// Surface of dark dialogs app-wide; <see cref="Color.Empty"/> = the dark surface of the theme's <c>card</c> component, so
    /// the dialog follows the theme's palette (before 0.1.6 it was always <c>gray-800</c>, which looks bluish next to a neutral
    /// application). Set it to the application's own dark surface (e.g. <c>ColorTranslator.FromHtml("#2a2a2c")</c>) to match it exactly.
    /// </summary>
    public static Color DarkBackColor { get; set; } = Color.Empty;

    internal static string TextFor(DialogResult result)
    {
        if (Texts.TryGetValue(result, out var text)) return text;
        var texts = TwTexts.Current;
        return result switch
        {
            DialogResult.OK => texts.Ok,
            DialogResult.Cancel => texts.Cancel,
            DialogResult.Yes => texts.Yes,
            DialogResult.No => texts.No,
            _ => result.ToString(),
        };
    }

    public static DialogResult Show(IWin32Window? owner, string message, string? title = null,
        TwDialogKind kind = TwDialogKind.Info, TwDialogButtons buttons = TwDialogButtons.Ok, bool danger = false) =>
        Show(owner, new TwDialogOptions { Message = message, Title = title ?? "", Kind = kind, Buttons = buttons, Danger = danger });

    /// <summary>
    /// Asks for a line of text: the message, a text box and OK/Cancel. Returns the text (trimmed), or <c>null</c> when cancelled.
    /// <code>
    /// var name = TwDialog.Prompt(this, "Name of the saved search", "Save search", placeholder: "e.g. Line 2 · night shift",
    ///     validator: text =&gt; names.Contains(text) ? "This name is taken." : null);
    /// </code>
    /// </summary>
    public static string? Prompt(IWin32Window? owner, string message, string? title = null, string text = "", string placeholder = "",
        Func<string, string?>? validator = null)
    {
        var options = new TwDialogOptions
        {
            Message = message ?? "",
            Title = title ?? "",
            Kind = TwDialogKind.Question,
            InputText = text ?? "",
            InputPlaceholder = placeholder ?? "",
            InputRequired = true,
            InputValidator = validator,
        };
        return Prompt(owner, options);
    }

    /// <summary>
    /// Asks for a line of text with every option: the positive button's text (<see cref="TwDialogOptions.OkText"/>, e.g.
    /// "Save"), the longest text (<see cref="TwDialogOptions.InputMaxLength"/>), the label and the surface. The dialog always
    /// has the text box. Returns the text (trimmed), or <c>null</c> when cancelled.
    /// </summary>
    public static string? Prompt(IWin32Window? owner, TwDialogOptions options)
    {
        if (options is null) throw new ArgumentNullException(nameof(options));
        options.ShowInput = true;
        return OnUiThread(owner, () =>
        {
            using var dialog = Create(options, owner as Control);
            var result = owner is null ? dialog.ShowDialog() : dialog.ShowDialog(owner);
            return result == DialogResult.OK ? dialog.InputText : null;
        });
    }

    public static DialogResult Show(IWin32Window? owner, TwDialogOptions options)
    {
        if (options is null) throw new ArgumentNullException(nameof(options));
        return OnUiThread(owner, () =>
        {
            using var dialog = Create(options, owner as Control);
            return owner is null ? dialog.ShowDialog() : dialog.ShowDialog(owner);
        });
    }

    /// <summary>
    /// Runs <paramref name="show"/> where a form may be shown: on the owner's UI thread when called from another thread, else on
    /// a new STA thread when the calling thread is not STA (a thread-pool worker without an owner), as <c>MessageBox</c> does.
    /// </summary>
    internal static T OnUiThread<T>(IWin32Window? owner, Func<T> show)
    {
        var target = owner as Control ?? (owner is not null ? Control.FromHandle(owner.Handle) : null);
        if (target is { IsDisposed: false, IsHandleCreated: true } && target.InvokeRequired)
            return (T)target.Invoke(show)!;
        if (System.Threading.Thread.CurrentThread.GetApartmentState() == System.Threading.ApartmentState.STA) return show();

        T result = default!;
        Exception? error = null;
        var thread = new System.Threading.Thread(() =>
        {
            try
            {
                result = show();
            }
            catch (Exception ex)
            {
                error = ex;
            }
        });
        thread.SetApartmentState(System.Threading.ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();
        return result;
    }


    /// <summary>Creates the dialog without showing it (for customization and tests).</summary>
    public static TwDialogForm Create(TwDialogOptions options, Control? owner = null)
    {
        bool dark = options.Dark ?? (owner?.FindForm() is Form form && TwTitleBar.For(form).Dark);
        return new TwDialogForm(options, dark);
    }
}

/// <summary><see cref="TwDialog"/>'un formu.</summary>
public sealed class TwDialogForm : Form
{
    private readonly TailwindProvider _tw = new TailwindProvider();
    private readonly List<TwButton> _buttons = new List<TwButton>();

    internal TwDialogForm(TwDialogOptions options, bool dark)
    {
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 9f);
        Text = options.TitlePlacement == TwDialogTitle.Body ? "" : options.Title;
        AccessibleName = options.Title.Length > 0 ? options.Title : null;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        ShowIcon = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        KeyPreview = true;
        AccessibleRole = AccessibleRole.Dialog;
        Options = options;

        var root = new TwPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        Controls.Add(root);
        var body = new TwPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        root.Controls.Add(body);

        var (icon, tone) = options.Kind switch
        {
            TwDialogKind.Success => ("check", "green"),
            TwDialogKind.Warning => ("warning", "amber"),
            TwDialogKind.Error => ("error", "red"),
            TwDialogKind.Question => ("help", "blue"),
            TwDialogKind.None => ("", "blue"),
            _ => ("info", "blue"),
        };
        // Simgesiz diyalogda rozet gizlenir (başlık ve ileti sol kenardan başlar).
        var badge = new TwPanel { Size = new Size(40, 40), Visible = options.Kind != TwDialogKind.None };
        body.Controls.Add(badge);
        // Şeffaf zemin: yuvarlak rozetin köşelerini ikonun kare zemini örtmesin.
        IconBadge = new TwIcon { IconName = icon, Dock = DockStyle.Fill, AccessibleName = options.Kind.ToString(), BackColor = Color.Transparent };
        badge.Controls.Add(IconBadge);

        var texts = new TwPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        body.Controls.Add(texts);
        TitleLabel = new Label { AutoSize = true, Text = options.Title, Visible = options.Title.Length > 0 && options.TitlePlacement != TwDialogTitle.Caption };
        MessageLabel = new Label { AutoSize = true, Text = options.Message, MaximumSize = new Size(360, 0) };
        texts.Controls.Add(TitleLabel);
        texts.Controls.Add(MessageLabel);
        if (options.ShowInput)
        {
            InputBox = new TwTextBox { Text = options.InputText ?? "", PlaceholderText = options.InputPlaceholder ?? "", Size = new Size(360, 34) };
            if (options.InputMaxLength > 0) InputBox.MaxLength = options.InputMaxLength;
            InputField = new TwField { LabelText = options.InputLabel ?? "", Required = options.InputRequired, Validator = options.InputValidator, Width = 360 };
            InputField.Controls.Add(InputBox);
            texts.Controls.Add(InputField);
        }

        var row = new TwPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        root.Controls.Add(row);
        // Metin girişli diyalog varsayılan olarak Tamam ve İptal alır (yalnızca Tamam iptal edilemezdi).
        var buttons = options.ShowInput && options.Buttons == TwDialogButtons.Ok ? TwDialogButtons.OkCancel : options.Buttons;
        var results = buttons switch
        {
            TwDialogButtons.OkCancel => new[] { DialogResult.Cancel, DialogResult.OK },
            TwDialogButtons.YesNo => new[] { DialogResult.No, DialogResult.Yes },
            TwDialogButtons.YesNoCancel => new[] { DialogResult.Cancel, DialogResult.No, DialogResult.Yes },
            _ => new[] { DialogResult.OK },
        };
        var primary = results[results.Length - 1];
        foreach (var result in results)
        {
            var label = result == primary && !string.IsNullOrEmpty(options.OkText) ? options.OkText! : TwDialog.TextFor(result);
            var button = new TwButton { Text = label, DialogResult = result, AutoSize = true, MinimumSize = new Size(88, 0) };
            row.Controls.Add(button);
            _buttons.Add(button);
            _tw.SetClasses(button, result == primary ? (options.Danger ? "btn-danger" : "btn-primary") : "btn-ghost");
            // Button.OnClick formun DialogResult'ını Click olayından önce atar; geçersiz metinde olay onu geri alır.
            if (options.ShowInput && result is DialogResult.OK or DialogResult.Yes) button.Click += ValidateInput;
        }

        var defaultResult = options.DefaultResult ?? primary;
        AcceptButton = _buttons.Find(b => b.DialogResult == defaultResult) ?? _buttons[_buttons.Count - 1];
        CancelButton = _buttons.Find(b => b.DialogResult is DialogResult.Cancel or DialogResult.No) ?? (results.Length == 1 ? _buttons[0] : null);

        // Zemin: seçenek ya da uygulama geneli renk (TwDialog.DarkBackColor), yoksa temanın card yüzeyi.
        var surface = options.BackColor ?? (dark ? TwDialog.DarkBackColor : TwDialog.LightBackColor);
        if (surface.IsEmpty && TwTheme.Current.Parse("card").Resolve(dark ? TwState.Dark : TwState.None).BackColor is Color card)
            surface = card;
        string back = surface is { IsEmpty: false, A: > 0 } own
            ? $"bg-[#{own.R:x2}{own.G:x2}{own.B:x2}]"
            : "bg-white dark:bg-gray-800";
        string caption = surface is { IsEmpty: false, A: > 0 } ? "caption:" + back : "dark:caption:bg-gray-800";
        _tw.SetClasses(this, $"font-sans {back} {caption}{(dark ? " dark:caption:text-gray-100" : "")}");
        _tw.SetClasses(root, $"flex flex-col gap-6 p-6 {back}");
        _tw.SetClasses(body, "flex items-start gap-4");
        _tw.SetClasses(badge, $"rounded-full bg-{tone}-100 dark:bg-{tone}-900");
        _tw.SetClasses(IconBadge, $"text-xl text-{tone}-600 dark:text-{tone}-300");
        _tw.SetClasses(texts, "flex flex-col gap-1 pt-1");
        _tw.SetClasses(TitleLabel, "text-base font-semibold text-gray-900 dark:text-white");
        _tw.SetClasses(MessageLabel, "text-sm text-gray-600 dark:text-gray-300");
        _tw.SetClasses(row, "flex justify-end gap-2");
        if (InputField != null) _tw.SetClasses(InputField, "field pt-3");
        if (InputBox != null) _tw.SetClasses(InputBox, "input");
        _tw.DarkMode = dark;
        ResumeLayout(true);

        // Açılırken solarak belirir; animasyon kapalıyken katmanlı pencere hiç oluşmaz.
        Opacity = TwMotion.Enabled ? 0 : 1;
        _fadeIn = new TwTween(this);
        _fadeIn.Tick += (_, _) => Opacity = _fadeIn.Progress;
        _fadeIn.Completed += (_, _) => Opacity = 1;
    }

    private readonly TwTween _fadeIn;

    /// <summary>Fade-in time when the dialog opens (ms).</summary>
    internal const int FadeDuration = 150;

    public TwDialogOptions Options { get; }

    public IReadOnlyList<TwButton> Buttons => _buttons;

    public Label TitleLabel { get; }

    public Label MessageLabel { get; }

    public TwIcon IconBadge { get; }

    /// <summary>The text box of a dialog with <see cref="TwDialogOptions.ShowInput"/> (<c>null</c> otherwise).</summary>
    public TwTextBox? InputBox { get; }

    /// <summary>The field around <see cref="InputBox"/> (label and error).</summary>
    public TwField? InputField { get; }

    /// <summary>The entered text, trimmed ("" without an input).</summary>
    public string InputText => InputBox?.Text.Trim() ?? "";

    // Olumlu düğmeye basılınca metin denetlenir; hata varsa diyalog açık kalır ve hata kutunun altında gösterilir.
    private void ValidateInput(object? sender, EventArgs e)
    {
        if (InputField is null || InputBox is null) return;
        var error = InputField.Validate();
        _tw.SetError(InputBox, error);
        if (error is null) return;
        DialogResult = DialogResult.None;
        InputBox.Focus();
        InputBox.InnerTextBox.SelectAll();
    }

    /// <summary>The dialog's class provider (to change its look).</summary>
    public TailwindProvider Provider => _tw;

    // Kapanırken solar: diyalog hemen kapanır (DialogResult ve ShowDialog'un dönüşü gecikmez), son görüntüsü solarak kaybolur.
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (e.Cancel || !Visible) return;
        _fadeIn.Stop();
        TwFadeOut.Play(this, Owner, TwMotion.Timings.DialogFade, roundCorners: true);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (Opacity < 1)
        {
            _fadeIn.Start(TwMotion.Timings.DialogFade);
            if (!_fadeIn.Running) Opacity = 1;
        }
        if (InputBox != null)
        {
            InputBox.Focus();
            InputBox.InnerTextBox.SelectAll();
        }
        else (AcceptButton as Control)?.Focus();
        // Ekran okuyucu diyaloğu açılınca mesajı okusun.
        AccessibilityNotifyClients(AccessibleEvents.SystemDialogStart, -1);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _fadeIn.Dispose();
            _tw.Dispose();
        }
        base.Dispose(disposing);
    }
}
