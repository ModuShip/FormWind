using System;
using System.Windows.Forms;

namespace FormWind;

/// <summary>Controls with a drop-down of their own that <c>open:</c> follows (TwSelect, TwDatePicker, TwPeriodPicker).</summary>
internal interface ITwOpenable
{
    bool IsOpen { get; }

    event EventHandler? OpenChanged;
}

/// <summary>
/// The states that come from where a control is rather than from input: its place among its siblings (<c>first:</c>,
/// <c>last:</c>, <c>odd:</c>, <c>even:</c>) and whether its drop-down is open (<c>open:</c>).
/// </summary>
internal static class TwStructureStates
{
    public const TwState All = TwState.Positions | TwState.Open;

    /// <summary>
    /// The control's structural states. Siblings count in <c>Controls</c> order (what flex, grid and FlowLayoutPanel lay out
    /// by), hidden ones included, as CSS counts elements with <c>display: none</c>.
    /// </summary>
    public static TwState Of(Control control)
    {
        var state = TwState.None;
        if (control.Parent is Control parent)
        {
            int index = parent.Controls.GetChildIndex(control, throwException: false);
            if (index >= 0)
            {
                if (index == 0) state |= TwState.First;
                if (index == parent.Controls.Count - 1) state |= TwState.Last;
                state |= index % 2 == 0 ? TwState.Odd : TwState.Even;
            }
        }
        if (control is ComboBox { DroppedDown: true } || control is ITwOpenable { IsOpen: true }) state |= TwState.Open;
        return state;
    }
}

/// <summary>
/// Calls back when a structural state may have changed: a sibling added, removed or moved (<c>SetChildIndex</c>,
/// <c>BringToFront</c>), the control moved to another parent, its drop-down opened or closed.
/// </summary>
internal sealed class TwStructureWatch : IDisposable
{
    private const string ChildIndexProperty = "ChildIndex";

    private readonly Control _control;
    private readonly Action _changed;
    private readonly bool _positions;
    private readonly bool _open;
    private Control? _parent;

    public TwStructureWatch(Control control, TwState states, Action changed)
    {
        _control = control;
        _changed = changed;
        _positions = (states & TwState.Positions) != 0;
        _open = (states & TwState.Open) != 0;

        if (_positions)
        {
            _control.ParentChanged += OnParentChanged;
            HookParent(_control.Parent);
        }
        if (_open)
        {
            if (_control is ComboBox combo)
            {
                combo.DropDown += OnChanged;
                combo.DropDownClosed += OnChanged;
            }
            if (_control is ITwOpenable openable) openable.OpenChanged += OnChanged;
        }
    }

    public void Dispose()
    {
        if (_positions)
        {
            _control.ParentChanged -= OnParentChanged;
            HookParent(null);
        }
        if (_open)
        {
            if (_control is ComboBox combo)
            {
                combo.DropDown -= OnChanged;
                combo.DropDownClosed -= OnChanged;
            }
            if (_control is ITwOpenable openable) openable.OpenChanged -= OnChanged;
        }
    }

    private void HookParent(Control? parent)
    {
        if (_parent != null)
        {
            _parent.ControlAdded -= OnSiblingsChanged;
            _parent.ControlRemoved -= OnSiblingsChanged;
            _parent.Layout -= OnParentLayout;
        }
        _parent = parent;
        if (_parent != null)
        {
            _parent.ControlAdded += OnSiblingsChanged;
            _parent.ControlRemoved += OnSiblingsChanged;
            _parent.Layout += OnParentLayout;
        }
    }

    private void OnParentChanged(object? sender, EventArgs e)
    {
        HookParent(_control.Parent);
        _changed();
    }

    // The control itself leaving is handled by ParentChanged.
    private void OnSiblingsChanged(object? sender, ControlEventArgs e)
    {
        if (e.Control != _control) _changed();
    }

    // SetChildIndex and BringToFront raise no event of their own; the parent lays out again with this property. Restyling
    // suspends and resumes the parent's layout, which must not happen inside the parent's own layout, so it waits for the
    // message loop. Without a handle nothing is shown yet and the first handle restyles anyway.
    private void OnParentLayout(object? sender, LayoutEventArgs e)
    {
        if (e.AffectedProperty != ChildIndexProperty || !_control.IsHandleCreated) return;
        _control.BeginInvoke(_changed);
    }

    private void OnChanged(object? sender, EventArgs e) => _changed();
}
