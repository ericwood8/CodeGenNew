namespace CodeGenNew.Core;

/// <summary> Which child tables are the parts of their parent (the lines, items or details of a header), read from the keys and the names: <c>PurchaseOrderLine</c> of <c>PurchaseOrder</c>,
/// <c>InfoDetail</c> of <c>InfoHeader</c>, and the parts of a part. A part is kept on its parent's page whatever <c>MaxChildGrids</c> says, and needs no menu entry of its own. </summary>
public static class DetailParts
{
    private static readonly HashSet<string> PartWords = new(StringComparer.OrdinalIgnoreCase) { "Line", "Lines", "Item", "Items", "Detail", "Details", "Link", "Links" };
    private static readonly HashSet<string> HeaderWords = new(StringComparer.OrdinalIgnoreCase) { "Header", "Hdr", "Master" };

    /// <summary> Whether <paramref name="child"/>, a table with a foreign key to <paramref name="parent"/>, is a part of it. <paramref name="grandparents"/> are the tables the parent has a foreign key to. </summary>
    public static bool IsPart(string child, string parent, IEnumerable<string> grandparents)
    {
        if (child.EqualsIgnoreCase(parent))
            return false;
        var words = Words(child);
        if (NamesPartOf(words, parent))
            return true;
        foreach (string grandparent in grandparents.Where(g => !g.EqualsIgnoreCase(parent) && !g.EqualsIgnoreCase(child)))
        {
            if (!NamesPartOf(Words(parent), grandparent))
                continue;
            // a table named after a part (RequestLineNotes of RequestLine), or a part of the same header that hangs from a part (MemoLink from MemoItem of Memo)
            if (StartsWith(words, Stem(parent)) || (PartWords.Contains(words[^1]) && StartsWith(words, Stem(grandparent))))
                return true;
        }
        return false;
    }

    // the child's name holds the parent's (less Header), with a part word somewhere after it
    private static bool NamesPartOf(string[] child, string parent)
    {
        var stem = Stem(parent);
        for (int at = 0; at + stem.Length < child.Length; at++)
            if (StartsWith(child[at..], stem) && child[(at + stem.Length)..].Any(PartWords.Contains))
                return true;
        return false;
    }

    private static string[] Words(string table) => Labels.Words(table).Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private static string[] Stem(string table)
    {
        var words = Words(table);
        return words.Length > 1 && HeaderWords.Contains(words[^1]) ? words[..^1] : words;
    }

    private static bool StartsWith(string[] words, string[] start) =>
        words.Length >= start.Length && words.Take(start.Length).SequenceEqual(start, StringComparer.OrdinalIgnoreCase);

    /// <summary> The tables whose rows are reached from a parent's page: a part with its own key, so the parent's grid opens its page. Read from each table's foreign keys, which every model of a
    /// whole database carries. </summary>
    public static IReadOnlySet<string> Reached(DatabaseModel database, ProjectSettings project) =>
        database.Tables.SelectMany(t => Of(database, t, project)).ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary> The parts of one table of the database. </summary>
    public static IEnumerable<string> Of(DatabaseModel database, TableModel parent, ProjectSettings project)
    {
        var grandparents = parent.ForeignKeys.Select(f => f.ReferencedTable).ToList();
        return database.Tables
            .Where(c => c.PrimaryKeyColumns.Count == 1 && !project.NoApiFor(c.TableName, default)
                && c.ForeignKeys.Any(f => f.ReferencingColumns.Count == 1 && f.ReferencedTable.EqualsIgnoreCase(parent.TableName))
                && IsPart(c.TableName, parent.TableName, grandparents))
            .Select(c => c.TableName);
    }
}
