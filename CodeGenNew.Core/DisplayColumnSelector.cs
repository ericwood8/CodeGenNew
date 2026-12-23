namespace CodeGenNew.Core;

/// <summary> Decides which columns of a table are its "critical display columns" -- what a Lookup shows a person
/// so they can recognize a row (its description/name/number), as opposed to its ID. </summary>
public static class DisplayColumnSelector
{
    /// <summary> Columns whose name matches SpecialLogicColumns.config's DisplayColumn rule (ColumnModel.DisplayRank
    /// set), best first: a column that is always filled before one that may be empty (an empty one makes a blank drop-down row), then in the rule's pattern order (a name before a number or a code, so a customer's drop-down shows CustomerName, not AccountNumber), then in table order. Primary-key and foreign-key columns are never display columns: they ARE the IDs a Lookup
    /// returns anyway, and a key column that happens to match a pattern (RegionCode against "*Code") must not hide
    /// the real description next to it. If nothing matches, falls back to the first ordinary, short, required string column (never a
    /// long note or an optional column: those are often empty, so a drop-down built on them shows blank rows); if there is none, returns empty. </summary>
    /// <param name="foreignKeyColumns"> Names of this table's columns that take part in a foreign key. </param>
    public static List<ColumnModel> SelectDisplayColumns(this IReadOnlyList<ColumnModel> columns, IReadOnlyCollection<string> foreignKeyColumns)
    {
        bool IsKey(ColumnModel c) =>
            c.IsPrimaryKey || foreignKeyColumns.Contains(c.Name, StringComparer.OrdinalIgnoreCase);

        var chosen = columns.Where(c => c.IsDisplayColumn && !IsKey(c)).OrderBy(c => c.IsNullable).ThenBy(c => c.DisplayRank).ThenBy(c => c.OrdinalPosition).ToList();
        if (chosen.Count > 0)
            return chosen;

        var fallback = columns.FirstOrDefault(c =>
            c.IsStringColumn && !IsKey(c) && !c.IsAuditColumn && !c.IsNullable && !c.IsLongTextColumn
            && !c.IsLargeTextColumn);
        return fallback is null ? [] : [fallback];
    }
}
