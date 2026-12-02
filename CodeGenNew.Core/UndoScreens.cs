using CodeGenNew.Core.Api;

namespace CodeGenNew.Core;

/// <summary> Undo of a delete on the list screens: the row that was just deleted is saved again from what the screen held, so a mistaken delete costs one click. It is offered for a plain table (a single
/// database-assigned whole-number key, no name/active shape, no soft delete, no row shape of the project's lists), because the table's rules would not let a copy of any other kind of row be saved as it was. </summary>
public static class UndoScreens
{
    public const string Caption = "Undo";

    public const string DeletedText = "Deleted.";

    public const string FailedText = "Problem while undoing!";

    public static bool Applies(TableModel table, ProjectSettings project) =>
        table.PrimaryKeyColumns is [{ IsIdentity: true, IsInt32Column: true }]
        && !table.IsNameActiveTable
        && !table.HasSoftDelete
        && !RowShapePlan.Has(table, project)
        && !project.NoClone(table.TableName);
}
