using CodeGenNew.Core.Rust;
using CodeGenNew.Core.Shipping;
using CodeGenNew.Core.Tenant;
using CodeGenNew.Core.Totals;
using CodeGenNew.Core.Tax;

namespace CodeGenNew.Core.References;

/// <summary> An editable child table whose list a table's create and update save with its row (<see cref="EditableChild.Of"/>), as the Python and Rust routes need it: <c>Key</c> is the child's own numbered key,
/// <c>Link</c> its column that holds the row's key, <c>Tenant</c> its tenant column, and <c>Foreign</c> its other foreign keys that a caller may only point at a row they can see. <c>Problem</c> says why the
/// two APIs cannot save the list, when the child has save rules of its own. </summary>
public sealed record ChildListSave(TableModel Table, string JsonName, ColumnModel Key, ColumnModel Link, ColumnModel? Tenant, IReadOnlyList<ForeignRow> Foreign, string? Problem)
{
    public static IReadOnlyList<ChildListSave> Of(TableModel parent, ProjectSettings project, DatabaseModel? database)
    {
        if (database is null)
            return [];
        var saves = new List<ChildListSave>();
        foreach (var child in EditableChild.Of(parent, project))
        {
            var table = database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(child.ReferencingTable));
            if (table is null || table.PrimaryKeyColumns.Count != 1 || project.NoApiFor(table.TableName, default))
                continue;
            var link = table.Columns.First(c => c.Name.EqualsIgnoreCase(child.ReferencingColumns[0]));
            var tenant = Core.Tenant.TenantPlan.ChildTenantColumn(child, project) is { } column ? table.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(column.Name)) : null;
            // the link is the row being saved, which is not stored yet when it is checked, and the tenant column is written by the server
            var foreign = ForeignRowWords.Applies(project)
                ? ForeignRowPlan.For(table, project, database).Where(r => !r.Column.Name.EqualsIgnoreCase(link.Name) && !(tenant is not null && r.Column.Name.EqualsIgnoreCase(tenant.Name))).ToList()
                : [];
            saves.Add(new ChildListSave(table, EditableChild.JsonName(child), table.PrimaryKeyColumns[0], link, tenant, foreign, ProblemOf(parent, table, link, project, database)));
        }
        return saves;
    }

    // the list is written past the child's own routes, so a rule those routes keep would be skipped
    private static string? ProblemOf(TableModel parent, TableModel child, ColumnModel link, ProjectSettings project, DatabaseModel database)
    {
        bool Plain(object shape) => shape is ExtensionShape or TenantOwnedShape or TemporalShape or KeySequenceShape or TaxCategoryShape or ArchiveShape or PartitionShape
            || shape is OwnerLinkShape owned && owned.ForeignKey.EqualsIgnoreCase(link.Name);
        var rule = TableShapes.For(child, project, database).All.FirstOrDefault(shape => !Plain(shape));
        string? what = rule is not null ? "the shape " + rule.GetType().Name
            : GatePlan.HasRules(project, child) ? "change gates or guarded columns"
            : DocumentTotalsPlan.All(project, database).Any(t => t.Lines.TableName == child.TableName || t.Allowance?.Table.TableName == child.TableName) ? "document totals"
            : ShipmentPlan.Touching(child, project, database).Count > 0 ? "a shipment check"
            : null;
        return what is null ? null
            : $"{parent.TableName} saves {child.TableName} rows in its form (EditableChildren), and {child.TableName} has {what}: the Python and Rust APIs do not save such a list. Take it out of EditableChildren, or generate the ASP.NET API.";
    }

    /// <summary> Whether the save reads the caller: to stamp their tenant or to check what they point at. </summary>
    public bool NeedsUser => Tenant is not null || Foreign.Count > 0;

    /// <summary> The property of the body as a snake case identifier (<c>organization_contacts</c>). </summary>
    public string Snake => RustNames.Snake(JsonName);

    /// <summary> What the refusal of a row that is not one of the parent's says before and after the row's key. </summary>
    public string NotOfThisRow => $" is not one of this row's {JsonName}.";
}
