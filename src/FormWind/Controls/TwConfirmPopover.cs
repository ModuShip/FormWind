using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace FormWind;

/// <summary>
/// A ready-made confirmation popover next to the control that asks: a bold <see cref="Title"/>, the wrapped
/// <see cref="Message"/> and Cancel / confirm buttons. Enter confirms (from either button), Esc or a click outside cancels.
/// The confirm button is red with <see cref="Danger"/>. The card follows the anchor's form into dark mode.
/// <code>
/// var confirm = new TwConfirmPopover { Title = "Delete the record?", Message = "This cannot be undone.", ConfirmText = "Delete", Danger = true };
/// confirm.Confirmed += (_, _) => DeleteRecord();
/// btnDelete.Click += (_, _) => confirm.Show(btnDelete);
/// </code>
/// </summary>
[ToolboxItem(false)]
[DefaultEvent(nameof(Confirmed))]
public class TwConfirmPopover : TwPopover
{
    private const int CardPadding = 12;
    private const int MessageWidth = 280;
    private const int Gap = 6;
    private const int ButtonGap = 8;

    private readonly TailwindProvider _tw = new TailwindProvider();
    private readonly TwPanel _card;
    private readonly Label _title;
    private readonly Label _message;
    private readonly TwButton _cancel;
    private readonly TwButton _confirm;
    private bool _confirmed;
    private bool _danger;

    public TwConfirmPopover()
    {
        _card = new TwPanel();
        _title = new Label { AutoSize = true, UseMnemonic = false, BackColor = Color.Transparent };
        _message = new Label { AutoSize = true, UseMnemonic = false, BackColor = Color.Transparent };
        _cancel = new TwButton { AutoSize = true, MinimumSize = new Size(72, 0) };
        _confirm = new TwButton { AutoSize = true, MinimumSize = new Size(72, 0) };
        _card.Controls.AddRange(new Control[] { _title, _message, _cancel, _confirm });
        _tw.SetClasses(_card, "bg-white border border-surface-200 rounded-lg dark:bg-surface-800 dark:border-surface-700");
        _tw.SetClasses(_title, "text-sm font-semibold text-surface-900 dark:text-white");
        _tw.SetClasses(_message, "text-sm text-surface-600 dark:text-surface-300");
        _tw.SetClasses(_cancel, "btn-ghost px-3 py-1.5");
        UpdateConfirmClasses();

        _cancel.Click += (_, _) => Close();
        _confirm.Click += (_, _) => Confirm();
        foreach (var button in new[] { _cancel, _confirm })
            button.PreviewKeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) e.IsInputKey = true; };
        _cancel.KeyDown += OnButtonKeyDown;
        _confirm.KeyDown += OnButtonKeyDown;

        Content = _card;
        FocusContent = true;
        Opening += (_, _) => Prepare();
        Opened += (_, _) => _confirm.Focus();
        Closed += (_, _) =>
        {
            if (!_confirmed) Cancelled?.Invoke(this, EventArgs.Empty);
        };
    }

    /// <summary>The confirm button was pressed (click, Enter); the popover is closed.</summary>
    public event EventHandler? Confirmed;

    /// <summary>The popover closed without confirming (Cancel, Esc, a click outside).</summary>
    public event EventHandler? Cancelled;

    /// <summary>The bold first line; empty = none.</summary>
    [DefaultValue(""), Localizable(true)]
    public string Title { get; set; } = "";

    /// <summary>The explanation under the title, wrapped at 280 px.</summary>
    [DefaultValue(""), Localizable(true)]
    public string Message { get; set; } = "";

    /// <summary>The confirm button's text; <c>null</c> = <see cref="TwTexts.Ok"/>.</summary>
    [DefaultValue(null), Localizable(true)]
    public string? ConfirmText { get; set; }

    /// <summary>The cancel button's text; <c>null</c> = <see cref="TwTexts.Cancel"/>.</summary>
    [DefaultValue(null), Localizable(true)]
    public string? CancelText { get; set; }

    /// <summary>The confirm button is red (a delete).</summary>
    [DefaultValue(false)]
    public bool Danger
    {
        get => _danger;
        set
        {
            _danger = value;
            UpdateConfirmClasses();
        }
    }

    /// <summary>The card's dark colors; <c>null</c> (default) = those of the anchor's form (its title bar).</summary>
    [DefaultValue(null)]
    public bool? Dark { get; set; }

    /// <summary>The card (a <see cref="TwPanel"/>), to give it classes of your own.</summary>
    [Browsable(false)]
    public TwPanel Card => _card;

    /// <summary>The confirm button.</summary>
    [Browsable(false)]
    public TwButton ConfirmButton => _confirm;

    /// <summary>The cancel button.</summary>
    [Browsable(false)]
    public TwButton CancelButton => _cancel;

    /// <summary>Confirms as the confirm button does: closes the popover and raises <see cref="Confirmed"/>.</summary>
    public void Confirm()
    {
        _confirmed = true;
        Close();
        Confirmed?.Invoke(this, EventArgs.Empty);
    }

    private void UpdateConfirmClasses() => _tw.SetClasses(_confirm, (_danger ? "btn-danger" : "btn-primary") + " px-3 py-1.5");

    private void OnButtonKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Enter) return;
        e.Handled = e.SuppressKeyPress = true;
        Confirm();
    }

    // Metinler, renk kipi ve yerleşim açılıştan hemen önce kurulur.
    private void Prepare()
    {
        _confirmed = false;
        bool dark = Dark ?? (Anchor?.FindForm() is Form form && TwTitleBar.For(form).Dark);
        _tw.DarkMode = dark;

        float scale = (Anchor is { } anchor ? TwDpi.DeviceDpi(anchor) : 96) / 96f;
        int Scale(int pixels) => (int)Math.Round(pixels * scale);

        var texts = TwTexts.Current;
        _title.Text = Title;
        _title.Visible = Title.Length > 0;
        _message.Text = Message;
        _message.Visible = Message.Length > 0;
        _message.MaximumSize = new Size(Scale(MessageWidth), 0);
        _cancel.Text = CancelText ?? texts.Cancel;
        _confirm.Text = ConfirmText ?? texts.Ok;

        int padding = Scale(CardPadding), gap = Scale(Gap), buttonGap = Scale(ButtonGap);
        int y = padding;
        int width = 0;
        if (_title.Visible)
        {
            var size = _title.GetPreferredSize(Size.Empty);
            _title.SetBounds(padding, y, size.Width, size.Height);
            y += size.Height + gap;
            width = Math.Max(width, size.Width);
        }
        if (_message.Visible)
        {
            var size = _message.GetPreferredSize(new Size(Scale(MessageWidth), 0));
            _message.SetBounds(padding, y, size.Width, size.Height);
            y += size.Height + gap;
            width = Math.Max(width, size.Width);
        }
        y += gap;
        var cancel = _cancel.GetPreferredSize(Size.Empty);
        var confirm = _confirm.GetPreferredSize(Size.Empty);
        cancel = new Size(Math.Max(cancel.Width, Scale(72)), cancel.Height);
        confirm = new Size(Math.Max(confirm.Width, Scale(72)), confirm.Height);
        int buttons = cancel.Width + buttonGap + confirm.Width;
        width = Math.Max(width, buttons);
        int right = padding + width;
        _confirm.SetBounds(right - confirm.Width, y, confirm.Width, confirm.Height);
        _cancel.SetBounds(right - confirm.Width - buttonGap - cancel.Width, y, cancel.Width, cancel.Height);
        y += Math.Max(cancel.Height, confirm.Height) + padding;
        _card.Size = new Size(width + 2 * padding, y);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _tw.Dispose();
        base.Dispose(disposing);
    }
}
