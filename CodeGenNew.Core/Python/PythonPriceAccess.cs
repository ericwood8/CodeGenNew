using System.Text;
using CodeGenNew.Core.Price;
using CodeGenNew.Core.Rust;

namespace CodeGenNew.Core.Python;

/// <summary> The Python counterpart of <see cref="PriceAccessCode"/>, written into the cart router and the price table's router. </summary>
public static class PythonPriceAccess
{
    /// <summary> The imports the helpers need beside <c>select</c>, <c>Session</c> and <c>ApiError</c>. </summary>
    public static IEnumerable<string> Imports(PriceAccess access, ProjectSettings project)
    {
        foreach (var table in new[] { access.Person?.Table, access.Group?.Table, access.InTenant?.Table }.OfType<TableModel>().Distinct())
        {
            var model = PythonTable.Of(table, project);
            yield return $"from app.models.{model.Module} import {model.Class}";
        }
    }

    public static string Helpers(PriceAccess access, ProjectSettings project)
    {
        var b = new StringBuilder();
        void L(string text = "") => b.Append(text).Append('\n');
        if (access.Person is { } person)
        {
            var people = PythonTable.Of(person.Table, project);
            L("def price_buyer(session: Session, user) -> int | None:");
            L("    \"\"\"The buyer the signed-in person is; None for a person who is no buyer.\"\"\"");
            string here = "";
            if (access.InTenant is { } rows)
            {
                var buyers = PythonTable.Of(rows.Table, project);
                here = $", select({buyers.Class}.{Field(buyers, rows.Key)}).where({buyers.Class}.{Field(buyers, rows.Key)} == {people.Class}.{Field(people, person.Buyer)}, {buyers.Class}.{Field(buyers, rows.Tenant)} == user.tenant_id).exists()";
            }
            L($"    return session.scalar(select({people.Class}.{Field(people, person.Buyer)}).where({people.Class}.{Field(people, person.Name)} == user.name{here}))");
            L();
            L();
        }
        if (access.Group is { } group)
        {
            var buyers = PythonTable.Of(group.Table, project);
            L("def buyer_group(session: Session, buyer) -> str | None:");
            L("    \"\"\"The customer group of a buyer, which chooses the price list; None when they have none.\"\"\"");
            L("    if buyer is None:");
            L("        return None");
            L($"    group = session.scalar(select({buyers.Class}.{Field(buyers, group.Column)}).where({buyers.Class}.{Field(buyers, group.Key)} == buyer))");
            L("    return group.strip().upper() if group and group.strip() else None");
            L();
            L();
        }
        if (access.Hides)
        {
            string role = access.Roles.Count == 0 ? "True"
                : PermissionTables.IsConfigured(project) ? "any(r.startswith(\"@\") and r[1:] in user.permissions or r == user.role or r in user.roles for r in PRICE_ROLES)"
                : "user.role in PRICE_ROLES";
            if (access.Roles.Count > 0)
            {
                L($"PRICE_ROLES = ({string.Join(", ", access.Roles.Select(RustNames.Str))},)");
                L();
                L();
            }
            L("def sees_prices(session: Session, user) -> bool:");
            L("    \"\"\"HiddenPriceText: a visitor sees no price; a signed-in buyer sees their own, anyone else needs a role of PriceViewRoles.\"\"\"");
            L("    if user is None or getattr(user, \"visitor\", False):");
            L("        return False");
            L(access.Roles.Count == 0 || access.Person is null ? $"    return {role}" : $"    return {role} or price_buyer(session, user) is not None");
            L();
            L();
            L("def need_prices(session: Session, user) -> None:");
            L("    if not sees_prices(session, user):");
            L($"        raise ApiError({HttpStatus.Forbidden}, \"{PriceHiddenWords.Title}\", problem_type=\"{PriceHiddenWords.Type}\", detail={RustNames.Str(access.HiddenText!)})");
            L();
            L();
        }
        return b.ToString();
    }

    private static string Field(PythonTable table, ColumnModel column) => table.Fields.First(f => f.Column.Name.EqualsIgnoreCase(column.Name)).Name;
}
