using CodeGenNew.Core.Naming;
using CodeGenNew.Core.Settings;

namespace CodeGenNew.Core;

/// <summary> <c>LookupFilters=Payment:SalesOrderId:CustomerId</c>: the drop-down of <paramref name="Reference"/> lists only the rows whose <paramref name="Shared"/> is the one chosen on the React form. </summary>
public sealed record ReactLookupFilter(ColumnModel Reference, ColumnModel Shared)
{
    /// <summary> The most rows one owner's list holds: the largest page the API serves. </summary>
    private const int MostRows = 1000;

    /// <summary> The filters of the form's table. An entry whose columns the form does not show is left out. </summary>
    public static IReadOnlyList<ReactLookupFilter> For(FormModel form, ProjectSettings project) =>
        SettingParts.Items(project.LookupFilters)
            .Where(p => p[0].EqualsIgnoreCase(form.Table.TableName))
            .Select(p => (Reference: Column(form, SettingParts.At(p, 1)), Shared: Column(form, SettingParts.At(p, 2))))
            .Where(f => f.Reference is not null && f.Shared is not null && form.ParentOf(f.Reference) is not null)
            .Select(f => new ReactLookupFilter(f.Reference!, f.Shared!))
            .ToList();

    private static ColumnModel? Column(FormModel form, string? name) => form.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(name ?? ""));

    private string Keys => JsonNames.Camel(Reference.Name) + "Choices";

    /// <summary> The keys the chosen owner has, read again whenever the owner changes. </summary>
    public IReadOnlyList<string> Load(string parentApi)
    {
        string owner = JsonNames.Camel(Shared.Name), set = "set" + Reference.CSharpName() + "Choices";
        return
        [
            $"  // only the rows of the chosen {Shared.Label} are offered",
            $"  const [{Keys}, {set}] = useState<unknown[]>([]);",
            "  useEffect(() => {",
            $"    const owner = selectedRow?.{owner};",
            $"    {set}([]);",
            "    if (!owner) return;",
            "    let current = true;",
            $"    {parentApi}.getPage(1, {MostRows}, {{ {owner}: String(owner) }}).then((result) => {{ if (current) {set}(result.items.map((item) => item.id)); }}).catch(() => {{}});",
            "    return () => { current = false; };",
            $"  }}, [selectedRow?.{owner}]);",
            ""
        ];
    }

    /// <summary> The options of the drop-down: the owner's rows, and the one the form already holds so a saved row still shows it. </summary>
    public string Options(string list, string key) =>
        $"{list}.filter((p) => {Keys}.includes(p.{key}) || p.{key} === selectedRow.{JsonNames.Camel(Reference.Name)})";

    /// <summary> What a change of <paramref name="column"/> also sets: the picks that belonged to the previous owner are cleared. </summary>
    public static string Cleared(IReadOnlyList<ReactLookupFilter> filters, ColumnModel column) =>
        string.Concat(filters.Where(f => f.Shared == column).Select(f => $", {JsonNames.Camel(f.Reference.Name)}: {(f.Reference.IsNullable ? "undefined" : "0")}"));
}
