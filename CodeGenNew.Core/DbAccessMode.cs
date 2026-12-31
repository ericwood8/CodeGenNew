using CodeGenNew.Core.Sql;

namespace CodeGenNew.Core;

/// <summary> How the code a project generates reaches the database for search, sort, paging, clone and the many-to-many editors. </summary>
public enum DbAccessMode { SPsOrFunctions, LinqOverEf }

public static class AccessModes
{
    /// <summary> What a project's <c>AccessMode</c> setting and a template's <c>AccessMode=</c> line say: <c>Ef</c> or <c>Routines</c> (the enum's own names LinqOverEf and SPsOrFunctions are accepted too); null for anything else. </summary>
    public static DbAccessMode? Parse(string? text) => text?.Trim().ToLowerInvariant() switch
    {
        "ef" or "linqoveref" => DbAccessMode.LinqOverEf,
        "routines" or "spsorfunctions" => DbAccessMode.SPsOrFunctions,
        _ => null
    };

    /// <summary> The mode a project uses for a database: the project's <c>AccessMode</c> setting, else <see cref="DbAccessMode.LinqOverEf"/> where the database has no routines and <see cref="DbAccessMode.SPsOrFunctions"/> elsewhere.
    /// A setting of <c>Routines</c> over a database without them is not honoured. </summary>
    public static DbAccessMode For(ProjectSettings project, SqlDialect dialect)
    {
        if (!DialectInfo.For(dialect).SupportsRoutines)
            return DbAccessMode.LinqOverEf;
        // a global variable that limits the rows is a query filter of the context, which a routine cannot use
        return project.AccessModeSetting ?? (Globals.GlobalVariablePlan.HasScope(project) ? DbAccessMode.LinqOverEf : DbAccessMode.SPsOrFunctions);
    }
}
