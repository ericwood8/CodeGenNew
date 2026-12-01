using CodeGenNew.Core.Sql;

namespace CodeGenNew.Core.References;

/// <summary> A platform administrator's account: a person who belongs to no tenant and whose own row makes them an administrator (the flag, or the role column). A membership would end their platform rights, so a
/// tenant's administrator is not offered them and cannot add them. These are the tests that tell such a row apart, for the C# of the ASP.NET and desktop apps and the SQL of the Python and Rust ones. </summary>
public static class PlatformAccounts
{
    /// <summary> A C# test that <paramref name="alias"/>, a row of the user table, is not an administrator; "true" when no column says who is. </summary>
    public static string NotAdministratorCs(UserTableShape user, ProjectSettings project, string alias)
    {
        var tests = new List<string>();
        if (user.Admin is { } flag)
            tests.Add($"{alias}.{flag.CSharpName()} != true");
        if (user.Role is { } role)
        {
            if (!user.RoleIsFlag)
                tests.Add($"{alias}.{role.CSharpName()} != {CSharpText.Quote(project.AuthAdminRole)}");
            else
            {
                if (user.RoleWhenTrue == project.AuthAdminRole)
                    tests.Add($"{alias}.{role.CSharpName()} != true");
                if (user.RoleWhenFalse == project.AuthAdminRole)
                    tests.Add($"{alias}.{role.CSharpName()} != false");
            }
        }
        return tests.Count == 0 ? "true" : string.Join(" && ", tests);
    }

    /// <summary> The same as SQL, each part with a leading AND; empty when no column says who is. </summary>
    public static string NotAdministratorSql(UserTableShape user, ProjectSettings project, DialectInfo di, string alias)
    {
        string Not(ColumnModel column, string value) => $" AND ({alias}.{di.Quote(column.DbName)} IS NULL OR {alias}.{di.Quote(column.DbName)} <> {value})";
        string sql = user.Admin is { } flag ? Not(flag, di.BooleanLiteral(true)) : "";
        if (user.Role is { } role)
        {
            if (!user.RoleIsFlag)
                sql += Not(role, "'" + project.AuthAdminRole.Replace("'", "''") + "'");
            else
            {
                if (user.RoleWhenTrue == project.AuthAdminRole)
                    sql += Not(role, di.BooleanLiteral(true));
                if (user.RoleWhenFalse == project.AuthAdminRole)
                    sql += Not(role, di.BooleanLiteral(false));
            }
        }
        return sql;
    }
}
