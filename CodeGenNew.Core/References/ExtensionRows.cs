using CodeGenNew.Core.Rust;

namespace CodeGenNew.Core.References;

/// <summary> A one-to-one extension a table's create and update save with its row (<see cref="EditableChild.ExtensionsOf"/>), as the Python and Rust routes need it. <c>Link</c> is the extension's key, which is also its
/// link to the row, <c>Tenant</c> its tenant column, and <c>Foreign</c> its other foreign keys that a caller may only point at a row they can see. </summary>
public sealed record ExtensionSave(TableModel Table, string JsonName, ColumnModel Link, ColumnModel? Tenant, IReadOnlyList<ForeignRow> Foreign)
{
    /// <summary> The refusal of an object that cannot be a row of the extension. </summary>
    public const string Title = "Invalid rows";

    public static IReadOnlyList<ExtensionSave> Of(TableModel parent, ProjectSettings project, DatabaseModel? database)
    {
        if (database is null)
            return [];
        var saves = new List<ExtensionSave>();
        foreach (var child in EditableChild.ExtensionsOf(parent, project))
        {
            var table = database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(child.ReferencingTable));
            if (table is null || table.PrimaryKeyColumns.Count != 1 || project.NoApiFor(table.TableName, default))
                continue;
            var link = table.PrimaryKeyColumns[0];
            var tenant = Core.Tenant.TenantPlan.ChildTenantColumn(child, project) is { } column ? table.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(column.Name)) : null;
            // the link is the row being saved, which is not stored yet when it is checked, and the tenant column is written by the server
            var foreign = ForeignRowWords.Applies(project)
                ? ForeignRowPlan.For(table, project, database).Where(r => !r.Column.Name.EqualsIgnoreCase(link.Name) && !(tenant is not null && r.Column.Name.EqualsIgnoreCase(tenant.Name))).ToList()
                : [];
            saves.Add(new ExtensionSave(table, EditableChild.ExtensionJsonName(child), link, tenant, foreign));
        }
        return saves;
    }

    /// <summary> Whether the save reads the caller: to stamp their tenant or to check what they point at. </summary>
    public bool NeedsUser => Tenant is not null || Foreign.Count > 0;

    /// <summary> The extension's name as a snake case identifier (<c>customer_profile</c>). </summary>
    public string Snake => RustNames.Snake(Table.TableName);
}
