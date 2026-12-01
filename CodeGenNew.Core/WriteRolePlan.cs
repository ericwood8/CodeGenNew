using CodeGenNew.Core.Tenant;





namespace CodeGenNew.Core;

/// <summary> Who may read and who may create, change and delete the rows of a table (the project's <c>ReadRoles</c>, <c>TableReadRoles</c>, <c>WriteRoles</c> and <c>TableWriteRoles</c>, with <c>ApiAuth</c>).
/// The administrator role (<c>AuthAdminRole</c>) always may use a table that has a rule. The REST routes, the OData routes and the Angular screens all ask this one rule. </summary>
public static class WriteRolePlan
{
    /// <summary> The roles allowed to write the table, the administrator role first; empty when any signed-in person may (no rule, or no <c>ApiAuth</c>). </summary>
    public static IReadOnlyList<string> For(ProjectSettings project, string table)
    {
        if (TableEntry(project.TableWriteRoles, table) is not null)
            return Resolve(project, table, project.WriteRoles, project.TableWriteRoles);
        if (IsPermissionTable(project, table))
            return [project.AuthAdminRole];
        var roles = Resolve(project, table, project.WriteRoles, null);
        if (!Price.PriceColumnPlan.HasColumns(project, table))
            return roles;
        // PriceColumns: a person who is not sent a row's price would save the row without it, so only price roles change these tables
        var viewers = PriceViewFor(project);
        return roles.Count == 0 ? viewers : roles.Where(r => viewers.Contains(r, StringComparer.OrdinalIgnoreCase)).ToList();
    }

    /// <summary> The tables that hold roles and permissions (<c>PermissionTables</c>) are written by the administrator role unless <c>TableWriteRoles</c> says otherwise: whoever changes them decides who may do what. </summary>
    private static bool IsPermissionTable(ProjectSettings project, string table) =>
        PermissionTables.IsConfigured(project) && project.PermissionTables.Contains(table, StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<string> WriteFor(ProjectSettings project, TableModel table) => For(project, table.TableName);

    /// <summary> The roles allowed to read the table, the administrator role first; empty when any signed-in person may. </summary>
    public static IReadOnlyList<string> ReadFor(ProjectSettings project, string table) =>
        // the rows of the price tables hold every group's price, so PriceViewRoles reads them when they have no entry of their own
        Resolve(project, table, project.PriceViewRoles.Length > 0 && Price.PriceAccessPlan.IsPriceTable(project, table) ? project.PriceViewRoles : project.ReadRoles, project.TableReadRoles);

    /// <summary> The roles of <c>PriceViewRoles</c> that see prices, the administrator role among them; empty: every signed-in person. </summary>
    public static IReadOnlyList<string> PriceViewFor(ProjectSettings project) => Resolve(project, "", project.PriceViewRoles, null);

    public static IReadOnlyList<string> ReadFor(ProjectSettings project, TableModel table) => ReadFor(project, table.TableName);

    /// <summary> The write roles the WinUI3 screens apply: those of the table when the app signs in, else none. </summary>
    public static IReadOnlyList<string> ForDesktop(ProjectSettings project, TableModel table) => TenantPlan.HasDesktopSignIn(project) ? WriteFor(project, table) : [];

    /// <summary> The roles as the items of a C# or TypeScript array: <c>"Administrator", "Manager"</c>, or with single quotes for TypeScript. </summary>
    public static string Literal(IReadOnlyList<string> roles, char quote = '"') =>
        string.Join(", ", roles.Select(r => quote + r.Replace("\\", "\\\\").Replace(quote.ToString(), "\\" + quote) + quote));

    private static IReadOnlyList<string> Resolve(ProjectSettings project, string table, string[] wholeProject, string? perTable)
    {
        if (!project.ApiAuth)
            return [];
        IReadOnlyList<string> roles = TableEntry(perTable, table) ?? (IReadOnlyList<string>)wholeProject;
        if (roles.Count == 0)
            return [];
        roles = PermissionPlan.Expand(project, roles);
        return new[] { project.AuthAdminRole }.Concat(roles).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static List<string>? TableEntry(string? setting, string table)
    {
        foreach (string entry in (setting ?? "").Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            int colon = entry.IndexOf(':');
            if (colon < 0 || !entry[..colon].Trim().EqualsIgnoreCase(table))
                continue;
            return entry[(colon + 1)..].Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();
        }
        return null;
    }
}
