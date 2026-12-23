using CodeGenNew.Core.Naming;

namespace CodeGenNew.Core.Api;

/// <summary> The React side of <c>SortedTables</c>: a new row starts on the next free place of its group. </summary>
public static class SortedRowScreens
{
    /// <summary> The api module's call. </summary>
    public static string ReactApiLine() =>
        "  nextSortOrder: (group: Record<string, number | string | undefined>) => request<{ next: number }>(`${apiUrl}/next-sort-order?` + new URLSearchParams(Object.entries(group).filter(([, value]) => value !== undefined && value !== 0 && value !== '').map(([name, value]) => [name, String(value)]))),";

    /// <summary> An effect of the list page: while a new row is open, ask for the next place whenever its group changes, and fill it in unless the person typed another number. </summary>
    public static IEnumerable<string> ReactEffect(SortedRowShape shape, string apiVar)
    {
        string key = JsonNames.Camel(shape.Key.Name), sort = JsonNames.Camel(shape.Sort.Name);
        string group = string.Join(", ", shape.Groups.Select(g => $"{JsonNames.Camel(g.Name)}: selectedRow.{JsonNames.Camel(g.Name)}"));
        string deps = string.Join(", ", shape.Groups.Select(g => $"selectedRow?.{JsonNames.Camel(g.Name)}"));
        yield return "  // SortedTables: a new row starts on the next free place of its group";
        yield return "  const sortStart = useRef<number | null>(null);";
        yield return "  useEffect(() => {";
        yield return $"    if (!selectedRow || selectedRow.{key}) return;";
        yield return $"    {apiVar}.nextSortOrder({{ {group} }}).then((answer) => setSelectedRow((row) => {{";
        yield return $"      if (!row || row.{key} || (row.{sort} && row.{sort} !== sortStart.current)) return row;";
        yield return "      sortStart.current = answer.next;";
        yield return $"      return {{ ...row, {sort}: answer.next }};";
        yield return "    })).catch(() => {});";
        yield return $"  }}, [{deps}, selectedRow === null]);";
        yield return "";
    }
}
