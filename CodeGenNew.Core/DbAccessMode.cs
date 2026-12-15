using CodeGenNew.Core.Sql;

namespace CodeGenNew.Core;

/// <summary> How the code a project generates reaches the database for search, sort, paging, clone and the many-to-many editors. </summary>
public enum DbAccessMode { SPsOrFunctions, LinqOverEf }

public static class AccessModes
{
    /// <summary> The mode a project uses for a database: the project's <c>AccessMode</c> setting, else <see cref="DbAccessMode.LinqOverEf"/> where the database has no routines and <see cref="DbAccessMode.SPsOrFunctions"/> elsewhere.
    /// A setting of <c>Routines</c> over a database without them is not honoured. </summary>
    public static DbAccessMode For(ProjectSettings project, SqlDialect dialect)
    {
        if (!DialectInfo.For(dialect).SupportsRoutines)
            return DbAccessMode.LinqOverEf;
        return project.AccessModeSetting ?? DbAccessMode.SPsOrFunctions;
    }
}
