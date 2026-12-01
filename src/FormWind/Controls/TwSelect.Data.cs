using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Forms;

namespace FormWind;

// TwSelect'in veri bağlaması: ComboBox ile aynı adlar (DataSource, DisplayMember, ValueMember, SelectedValue).
public partial class TwSelect
{
    private object? _dataSource;
    private string _displayMember = "";
    private string _valueMember = "";
    private readonly List<object?> _dataItems = new List<object?>();
    private IBindingList? _boundList;
    private IList? _list;
    private string? _warnedMember;

    /// <summary>Raised when <see cref="SelectedValue"/> changes (also through <see cref="SelectedIndex"/>).</summary>
    public event EventHandler? SelectedValueChanged;

    /// <summary>
    /// The list the items come from: an <see cref="IList"/>, an <see cref="IListSource"/> (<c>DataTable</c>) or a
    /// <see cref="BindingSource"/>. Each item is shown as its <see cref="DisplayMember"/> (or <c>ToString()</c>). Changes of an
    /// <see cref="IBindingList"/> update the menu; the selection keeps its value when the item is still there. <c>null</c> keeps
    /// the current <see cref="Items"/> as plain strings.
    /// </summary>
    [Category("Data"), DefaultValue(null), AttributeProvider(typeof(IListSource))]
    [RefreshProperties(RefreshProperties.Repaint)]
    public object? DataSource
    {
        get => _dataSource;
        set
        {
            if (value != null && value is not IList && value is not IListSource && value is not IEnumerable)
                throw new ArgumentException("DataSource must be an IList, an IListSource or an IEnumerable.", nameof(value));
            if (ReferenceEquals(_dataSource, value)) return;
            _dataSource = value;
            Rebind();
        }
    }

    /// <summary>The property (or column) shown for each item; empty (or a name the items do not have) = the item's <c>ToString()</c>.</summary>
    [Category("Data"), DefaultValue("")]
    public string DisplayMember
    {
        get => _displayMember;
        set
        {
            value ??= "";
            if (_displayMember == value) return;
            _displayMember = value;
            RefreshDisplayTexts();
        }
    }

    /// <summary>The property (or column) <see cref="SelectedValue"/> reads; empty = the item itself.</summary>
    [Category("Data"), DefaultValue("")]
    public string ValueMember
    {
        get => _valueMember;
        set
        {
            value ??= "";
            if (_valueMember == value) return;
            _valueMember = value;
            OnSelectedValueChanged(EventArgs.Empty);
        }
    }

    /// <summary>The data item selected (a row, an object of the list); <c>null</c> when nothing is selected or no data source is set.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public object? SelectedDataItem =>
        _dataSource != null && SelectedIndex >= 0 && SelectedIndex < _dataItems.Count ? _dataItems[SelectedIndex] : null;

    /// <summary>
    /// The <see cref="ValueMember"/> of the selected item (the item itself without one; the text without a data source).
    /// Setting it selects the first item with an equal value, or nothing when none has it.
    /// </summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    [Bindable(true)]
    public object? SelectedValue
    {
        get
        {
            if (_dataSource is null) return SelectedItem;
            return SelectedDataItem is { } item ? ValueOf(item) : null;
        }
        set => SelectedIndex = IndexOfValue(value);
    }

    /// <summary>The index of the first item whose value (<see cref="ValueMember"/>) equals <paramref name="value"/>; -1 if none.</summary>
    public int IndexOfValue(object? value)
    {
        if (value is null || value is DBNull) return -1;
        if (_dataSource is null) return Items.IndexOf(Convert.ToString(value, System.Globalization.CultureInfo.CurrentCulture) ?? "");
        for (int i = 0; i < _dataItems.Count; i++)
            if (ValuesEqual(ValueOf(_dataItems[i]), value)) return i;
        return -1;
    }

    private object? _lastValue;
    private bool _hasLastValue;

    protected virtual void OnSelectedValueChanged(EventArgs e)
    {
        var value = SelectedValue;
        if (_hasLastValue && ValuesEqual(_lastValue, value)) return;
        _lastValue = value;
        _hasLastValue = true;
        SelectedValueChanged?.Invoke(this, e);
    }

    private static bool ValuesEqual(object? a, object? b)
    {
        if (a is null || a is DBNull) return b is null || b is DBNull;
        if (b is null || b is DBNull) return false;
        if (a.Equals(b)) return true;
        // 5 (int) ile 5L (long) gibi sayısal türler aynı değer sayılır (DataTable sütunları çoğu zaman long/decimal).
        if (a is IConvertible && b is IConvertible && IsNumber(a) && IsNumber(b))
            return Convert.ToDecimal(a, System.Globalization.CultureInfo.InvariantCulture) == Convert.ToDecimal(b, System.Globalization.CultureInfo.InvariantCulture);
        return false;
    }

    private static bool IsNumber(object value) =>
        value is byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal;

    private object? ValueOf(object? item) => MemberOf(item, _valueMember);

    private string DisplayOf(object? item)
    {
        var value = MemberOf(item, _displayMember);
        return value is null || value is DBNull ? "" : Convert.ToString(value, System.Globalization.CultureInfo.CurrentCulture) ?? "";
    }

    private object? MemberOf(object? item, string member)
    {
        if (item is null || member.Length == 0) return item;
        var property = _list is not null
            ? ListBindingHelper.GetListItemProperties(_list).Find(member, ignoreCase: true)
            : TypeDescriptor.GetProperties(item).Find(member, ignoreCase: true);
        property ??= TypeDescriptor.GetProperties(item).Find(member, ignoreCase: true);
        if (property is not null) return property.GetValue(item);
        // ComboBox gibi: bilinmeyen üye öğenin kendisine düşer (bir kez uyarılır); liste değişikliği yapan kod çökmez.
        if (_warnedMember != member)
        {
            _warnedMember = member;
            System.Diagnostics.Trace.TraceWarning($"FormWind: '{member}' is not a property or column of {Name}'s data source items; the item itself is used.");
        }
        return item;
    }

    // Veri kaynağı değişti: liste yeniden okunur, IBindingList değişiklikleri dinlenir.
    private void Rebind()
    {
        if (_boundList != null) _boundList.ListChanged -= OnListChanged;
        _boundList = null;
        _list = null;
        if (_dataSource != null)
        {
            var resolved = ListBindingHelper.GetList(_dataSource);
            _list = resolved as IList;
            _boundList = resolved as IBindingList;
            if (_boundList != null) _boundList.ListChanged += OnListChanged;
        }
        Reload(keepValue: false);
    }

    private void OnListChanged(object? sender, ListChangedEventArgs e)
    {
        if (IsDisposed || Disposing) return;
        if (e.ListChangedType is ListChangedType.PropertyDescriptorAdded or ListChangedType.PropertyDescriptorDeleted
            or ListChangedType.PropertyDescriptorChanged) return;
        if (InvokeRequired)
        {
            if (IsHandleCreated) BeginInvoke((Action)(() =>
            {
                if (!IsDisposed) Reload(keepValue: true);
            }));
            return;
        }
        Reload(keepValue: true);
    }

    private void RefreshDisplayTexts()
    {
        if (_dataSource is null) return;
        Reload(keepValue: true);
    }

    // Öğeler ve görünen metinler yeniden kurulur; seçim aynı değerdeki öğede kalır.
    private void Reload(bool keepValue)
    {
        var value = keepValue ? SelectedValue : null;
        _dataItems.Clear();
        Items.Clear();
        if (_dataSource != null)
        {
            IEnumerable source = _list ?? (ListBindingHelper.GetList(_dataSource) as IEnumerable) ?? Array.Empty<object>();
            foreach (var item in source)
            {
                _dataItems.Add(item);
                Items.Add(DisplayOf(item));
            }
        }
        int index = keepValue ? IndexOfValue(value) : -1;
        // SelectedIndex değişmese de (aynı sıra) metin ve değer değişmiş olabilir.
        SelectedIndex = index;
        Invalidate();
        if (AutoSize) Parent?.PerformLayout(this, nameof(DataSource));
        OnSelectedValueChanged(EventArgs.Empty);
    }

    private void UnbindData()
    {
        if (_boundList is null) return;
        _boundList.ListChanged -= OnListChanged;
        _boundList = null;
    }
}
