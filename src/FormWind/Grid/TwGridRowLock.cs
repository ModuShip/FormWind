using System;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace FormWind;

public static partial class TwGrid
{
    /// <summary>
    /// Locks whole rows (row rights) with one check: in a locked row every Tw input column (<see cref="TwTextColumn"/>,
    /// <see cref="TwSelectColumn"/>) is drawn as plain text, the list does not open, and editing any cell is cancelled
    /// (FormWind cancels <c>CellBeginEdit</c>). Combines with <see cref="SetCellLock"/> and
    /// <see cref="TwSelectColumn.LockedFor"/>: a cell is locked when any of them says so (<see cref="IsCellLocked"/>). The
    /// check gets only rows the grid and its data source agree on. <c>null</c> removes the lock.
    /// <code>
    /// TwGrid.SetRowLock(grid, row => !CanEdit(grid.Rows[row]));
    /// </code>
    /// </summary>
    public static void SetRowLock(DataGridView grid, Func<int, bool>? locked)
    {
        if (grid is null) throw new ArgumentNullException(nameof(grid));
        TwRowLock.SetRow(grid, locked);
    }

    /// <summary>The check given to <see cref="SetRowLock"/> (<c>null</c> = none).</summary>
    public static Func<int, bool>? GetRowLock(DataGridView grid)
    {
        if (grid is null) throw new ArgumentNullException(nameof(grid));
        return TwRowLock.GetRow(grid);
    }

    /// <summary>
    /// Whether <see cref="SetRowLock"/>'s check locks the row at <paramref name="rowIndex"/>, for a grid that draws some
    /// cells itself (<c>CellPainting</c>) and should mark locked rows by the same rule. <c>false</c> without a row lock and
    /// for rows the grid and its data source do not agree on (<c>-1</c>, past the end).
    /// </summary>
    public static bool IsRowLocked(DataGridView grid, int rowIndex)
    {
        if (grid is null) throw new ArgumentNullException(nameof(grid));
        return TwRowLock.IsRowLocked(grid, rowIndex);
    }

    /// <summary>
    /// Locks single cells with one check given the row and the column index (a code typed only in a new row, a subcategory
    /// that only some categories have): a locked <see cref="TwTextColumn"/> or <see cref="TwSelectColumn"/> cell is drawn as
    /// plain text, its list does not open, and editing it is cancelled (FormWind cancels <c>CellBeginEdit</c>); the other
    /// cells of the row stay editable. Combines with <see cref="SetRowLock"/> and <see cref="TwSelectColumn.LockedFor"/>.
    /// <c>null</c> removes the lock.
    /// <para>Cells of other columns (a plain <see cref="DataGridViewTextBoxColumn"/>, a check box column) keep their own drawing,
    /// but editing a locked one is cancelled the same way. The empty new row of <c>AllowUserToAddRows</c> is asked too, with
    /// its index (<c>grid.NewRowIndex</c>); a rule that only applies to existing records leaves it out with
    /// <c>grid.Rows[row].IsNewRow</c>, or reads the row's data, which is empty there.</para>
    /// <code>
    /// // The code can only be typed in a new row; the description stays editable everywhere.
    /// TwGrid.SetCellLock(grid, (row, column) => column == codeColumn.Index &amp;&amp; !grid.Rows[row].IsNewRow);
    /// </code>
    /// </summary>
    public static void SetCellLock(DataGridView grid, Func<int, int, bool>? locked)
    {
        if (grid is null) throw new ArgumentNullException(nameof(grid));
        TwRowLock.SetCell(grid, locked);
    }

    /// <summary>The check given to <see cref="SetCellLock"/> (<c>null</c> = none).</summary>
    public static Func<int, int, bool>? GetCellLock(DataGridView grid)
    {
        if (grid is null) throw new ArgumentNullException(nameof(grid));
        return TwRowLock.GetCell(grid);
    }

    /// <summary>
    /// Whether the cell at <paramref name="rowIndex"/>, <paramref name="columnIndex"/> is locked by <see cref="SetRowLock"/>,
    /// <see cref="SetCellLock"/> or the column's <see cref="TwSelectColumn.LockedFor"/>: the one rule FormWind draws and
    /// cancels edits by. <c>false</c> for rows the grid and its data source do not agree on.
    /// </summary>
    public static bool IsCellLocked(DataGridView grid, int rowIndex, int columnIndex)
    {
        if (grid is null) throw new ArgumentNullException(nameof(grid));
        if (columnIndex >= 0 && columnIndex < grid.Columns.Count && grid.Columns[columnIndex] is TwSelectColumn select)
            return select.IsLockedAt(rowIndex);
        return TwRowLock.IsLocked(grid, rowIndex, columnIndex);
    }
}

/// <summary>
/// The row and cell locks of a grid (<see cref="TwGrid.SetRowLock"/>, <see cref="TwGrid.SetCellLock"/>): the checks and the
/// <c>CellBeginEdit</c> handler.
/// </summary>
internal sealed class TwRowLock
{
    private static readonly ConditionalWeakTable<DataGridView, TwRowLock> s_locks = new();
    private Func<int, bool>? _row;
    private Func<int, int, bool>? _cell;

    public static void SetRow(DataGridView grid, Func<int, bool>? locked) => Update(grid, rowLock => rowLock._row = locked);

    public static void SetCell(DataGridView grid, Func<int, int, bool>? locked) => Update(grid, rowLock => rowLock._cell = locked);

    // Kilit yoksa ızgaraya olay bağlanmaz; iki denetim de kalkınca kayıt ve olay kaldırılır.
    private static void Update(DataGridView grid, Action<TwRowLock> assign)
    {
        if (!s_locks.TryGetValue(grid, out var rowLock))
        {
            rowLock = new TwRowLock();
            assign(rowLock);
            if (rowLock.IsEmpty) return;
            s_locks.Add(grid, rowLock);
            grid.CellBeginEdit += OnCellBeginEdit;
        }
        else
        {
            assign(rowLock);
            if (rowLock.IsEmpty)
            {
                grid.CellBeginEdit -= OnCellBeginEdit;
                s_locks.Remove(grid);
            }
        }
        // Kilit çizimi değiştirir (düz metin / giriş kutusu); açık bir düzenleme kilitli hücrede kalmasın.
        var current = grid.CurrentCellAddress;
        if (!rowLock.IsEmpty && grid.IsCurrentCellInEditMode && IsLocked(grid, current.Y, current.X))
        {
            grid.CancelEdit();
            grid.EndEdit();
        }
        grid.Invalidate();
    }

    private bool IsEmpty => _row is null && _cell is null;

    public static Func<int, bool>? GetRow(DataGridView grid) => s_locks.TryGetValue(grid, out var rowLock) ? rowLock._row : null;

    public static Func<int, int, bool>? GetCell(DataGridView grid) => s_locks.TryGetValue(grid, out var rowLock) ? rowLock._cell : null;

    // Yalnızca ızgara ile veri kaynağının uzlaştığı satırlar sorulur (bkz. TwSelectColumn.ItemsAt).
    public static bool IsRowLocked(DataGridView? grid, int rowIndex) =>
        grid is not null && s_locks.TryGetValue(grid, out var rowLock) && rowLock._row is { } row && TwInputCell.HasRow(grid, rowIndex) && row(rowIndex);

    /// <summary>The row lock or the cell lock covers the cell (a column's own <c>LockedFor</c> is not asked here).</summary>
    public static bool IsLocked(DataGridView? grid, int rowIndex, int columnIndex)
    {
        if (grid is null || !s_locks.TryGetValue(grid, out var rowLock) || !TwInputCell.HasRow(grid, rowIndex)) return false;
        return rowLock._row?.Invoke(rowIndex) == true || columnIndex >= 0 && rowLock._cell?.Invoke(rowIndex, columnIndex) == true;
    }

    private static void OnCellBeginEdit(object? sender, DataGridViewCellCancelEventArgs e)
    {
        if (!e.Cancel && IsLocked(sender as DataGridView, e.RowIndex, e.ColumnIndex)) e.Cancel = true;
    }
}
