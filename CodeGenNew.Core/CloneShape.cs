using System.Data;
using CodeGenNew.Core.Api;
using CodeGenNew.Core.Party;

using CodeGenNew.Core.Manufacturer;

namespace CodeGenNew.Core;

/// <summary> Which tables a grid offers a Clone button for, and what a clone of one needs: the same rules SP_Clone follows when it writes <c>&lt;Table&gt;_Clone</c> (the
/// primary key, audit columns and unique values are handled deliberately), seen from the code that calls it. </summary>
public static class CloneShape
{
    // A column the clone sets by rule (a create date, the active flag, the deleted flag ...), not by copying or overriding the source's value.
    public static bool IsRuleColumn(TableModel m, ColumnModel c)
    {
        var active = m.HasActiveInactivePair ? m.ActiveColumn : null;
        var inactiveDate = m.HasActiveInactivePair ? m.InactiveDateColumn : null;
        return c.IsStampColumn
            || c.IsInactiveReasonColumn || c.IsAdminFlagColumn || c == active || c == inactiveDate
            || (m.HasSoftDelete && (c == m.IsDeletedColumn || c == m.DeletedDateColumn));
    }

    /// <summary> The columns a clone writes: everything except computed, row version and identity columns. </summary>
    public static IEnumerable<ColumnModel> Copyable(TableModel m) => m.Columns.Where(c => !c.IsComputed && !c.IsRowVersionColumn && !c.IsIdentity);

    /// <summary> The columns that record who created the row: a parameter of the clone routine (who is cloning it). </summary>
    public static List<ColumnModel> CreateUserColumns(TableModel m) => Copyable(m).Where(c => c.IsCreateUserColumn).ToList();

    /// <summary> The columns in a unique index (other than the key) that the clone routine takes an override for: a copy that kept the source's value could not be saved. </summary>
    public static List<ColumnModel> OverrideColumns(TableModel m) => Copyable(m)
        .Where(c => c.IsInUniqueIndex && !c.IsPrimaryKey && !IsRuleColumn(m, c) && !c.IsLargeTextColumn).ToList();

    /// <summary> The <see cref="OverrideColumns"/> a free value can be made for: a column limited to listed values keeps the source's, since a made up one would be refused. </summary>
    public static List<ColumnModel> SuggestedColumns(TableModel m) => OverrideColumns(m).Where(c => !c.HasChoices).ToList();

    /// <summary> A grid offers Clone for a table with a single database-assigned int key (the new key has to come from the routine), plain-repository shape (no name/active
    /// table), unique values that are all text (the repository suggests a free one: "A100" gives "A1002"), and not listed in the project's <c>NoCloneTables</c>. </summary>
    public static bool CanClone(TableModel m, ProjectSettings project) =>
        m.PrimaryKeyColumns.Count == 1
        && m.PrimaryKeyColumns[0].IsIdentity
        && m.PrimaryKeyColumns[0].IsInt32Column
        && !m.IsNameActiveTable
        && OverrideColumns(m).All(c => c.IsStringColumn && c.DbCastType is null)
        && !project.NoClone(m.TableName)
        && !EffectiveDatePlan.IsListed(m.TableName, project) && !DefaultRowPlan.IsListed(m.TableName, project) && !PartyPlan.IsIdentifierTable(m.TableName, project) && !ManufacturerNumberPlan.IsProductTable(m.TableName, project);

    /// <summary> Why CanClone is false, for a template's header comment or an error; null when it is true. </summary>
    public static string? WhyNot(TableModel m, ProjectSettings project)
    {
        if (CanClone(m, project)) return null;
        if (project.NoClone(m.TableName)) return "it is listed in the project's NoCloneTables";
        if (EffectiveDatePlan.IsListed(m.TableName, project)) return "a copy would have the same period as the row it copies (EffectiveDatedTables)";
        if (DefaultRowPlan.IsListed(m.TableName, project)) return "a copy of the default row would be a second default (DefaultRowTables)";
        if (PartyPlan.IsIdentifierTable(m.TableName, project)) return "a copy would repeat the identifier of the row it copies (PartyTables)";
        if (ManufacturerNumberPlan.IsProductTable(m.TableName, project)) return "a copy would repeat the manufacturer and catalog number of the row it copies (ManufacturerNumberTables)";
        if (m.PrimaryKeyColumns.Count != 1 || !m.PrimaryKeyColumns[0].IsIdentity || !m.PrimaryKeyColumns[0].IsInt32Column)
            return "its key is not a single database-assigned int (a clone needs a new key from the routine)";
        if (m.IsNameActiveTable) return "it is a name/active table (hand-maintained repository)";
        return "a unique column that is not text cannot be given a suggested new value";
    }
}
