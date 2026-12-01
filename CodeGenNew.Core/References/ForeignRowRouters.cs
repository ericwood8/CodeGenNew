using System.Text;
using CodeGenNew.Core.Python;
using CodeGenNew.Core.Rust;
using CodeGenNew.Core.Sql;

namespace CodeGenNew.Core.References;

/// <summary> The check of <see cref="ForeignRowPlan"/> in a table's Python router and Rust routes: create and update call it before they save. </summary>
public static class ForeignRowRouters
{
    // Python

    public const string PythonImport = "from sqlalchemy import text";

    /// <summary> <c>FOREIGN_ROWS</c>, <c>foreign_values</c> and <c>refuse_foreign_rows</c>; <paramref name="attribute"/> is the model's attribute of a column. </summary>
    public static string PythonHelpers(TableModel table, IReadOnlyList<ForeignRow> rows, ProjectSettings project, DialectInfo di, Func<ColumnModel, string> attribute, string suffix = "")
    {
        string list = "FOREIGN_ROWS" + suffix.ToUpperInvariant();   // a suffix tells the check of an extension from the table's own
        var o = new StringBuilder($"# a foreign key may only name a row the caller can see: (attribute, count for the caller's tenant, count for the caller's owner)\n{list} = [\n");
        foreach (var row in rows)
        {
            string tenant = ForeignRowStatements.Tenant(row, project, di, ":id", ":scope") is { } byTenant ? PythonNames.Str(byTenant) : "None";
            string owner = ForeignRowStatements.Owner(row, project, di, ":id", ":scope") is { } byOwner ? PythonNames.Str(byOwner) : "None";
            o.Append($"    ({PythonNames.Str(attribute(row.Column))}, {tenant}, {owner}),\n");
        }
        o.Append($"]\n\n\ndef foreign_values{suffix}(row) -> dict:\n    return {{name: getattr(row, name) for name, _, _ in {list}}}\n\n\n");
        o.Append($"def refuse_foreign_rows{suffix}(session: Session, user: CurrentUser, row, before: dict | None = None) -> None:\n");
        o.Append("    \"\"\"Another tenant's or owner's row is refused in the words of a missing one. A value an update leaves as it is stays unjudged.\"\"\"\n");
        bool anyTenant = rows.Any(r => ForeignRowStatements.Tenant(r, project, di, ":id", ":scope") is not null);
        bool anyOwner = rows.Any(r => r.OwnerLimited);
        if (anyOwner)
            o.Append("    owners = visible_owners(user)\n    owner = None if owners is None else owners[0] if owners else -1\n");
        o.Append($"    for name, by_tenant, by_owner in {list}:\n        value = getattr(row, name)\n        if value is None or (before is not None and before[name] == value):\n            continue\n");
        o.Append($"        for statement, scope in ({(anyTenant ? "(by_tenant, user.tenant_id)," : "")}{(anyOwner ? " (by_owner, owner)," : "")}):\n            if statement is None or scope is None:\n                continue\n");
        o.Append("            with session.no_autoflush:\n                found = session.execute(text(statement), {\"id\": value, \"scope\": scope}).scalar()\n");
        o.Append($"            if not found:\n                raise ApiError(400, {PythonNames.Str(ForeignRowWords.Title)}, problem_type={PythonNames.Str(ForeignRowWords.Type)}, detail={PythonNames.Str(ForeignRowWords.Detail(ForeignRowPlan.Noun(table)))})\n");
        return o.ToString();
    }

    // Rust

    /// <summary> <c>refuse_foreign_rows</c>: <paramref name="stored"/> rows leave an unchanged value unjudged. </summary>
    public static string RustHelper(TableModel table, RustTable rust, IReadOnlyList<ForeignRow> rows, ProjectSettings project, DialectInfo di, string suffix = "")
    {
        var o = new StringBuilder();
        o.Append("/// A foreign key may only name a row the caller can see (a row of their tenant or of their owner): another's is refused in the words of a missing one. A value an update leaves as it is stays unjudged.\n");
        o.Append($"async fn refuse_foreign_rows{suffix}(pool: &Pool, user: &crate::auth::CurrentUser, row: &{rust.Struct}, stored: Option<&{rust.Struct}>) -> ApiResult<()> {{\n");
        o.Append("    use crate::auth::Scope;\n");
        o.Append($"    let refused = || ApiError::Rejected(400, \"{ForeignRowWords.Type}\", \"{ForeignRowWords.Title}\", \"{ForeignRowWords.Detail(ForeignRowPlan.Noun(table))}\".into());\n");
        foreach (var row in rows)
        {
            var field = rust.FieldOf(row.Column);
            string value = field.BaseType == "String" ? "value.clone()" : "value";
            o.Append(field.IsOption ? $"    if let Some(value) = row.{field.Name}.clone()\n        && stored.map(|stored| &stored.{field.Name}) != Some(&row.{field.Name})\n    {{\n"
                : $"    if stored.map(|stored| &stored.{field.Name}) != Some(&row.{field.Name}) {{\n        let value = row.{field.Name}.clone();\n");
            if (ForeignRowStatements.Tenant(row, project, di, di.Placeholder(1), di.Placeholder(2)) is { } byTenant)
            {
                o.Append($"        if let Some(tenant) = user.tenant_id\n            && sqlx::query_scalar::<_, i64>({RustTable.Raw(byTenant)}).bind({value}).bind(tenant).fetch_one(pool).await? == 0\n        {{\n            return Err(refused());\n        }}\n");
            }
            if (ForeignRowStatements.Owner(row, project, di, di.Placeholder(1), di.Placeholder(2)) is { } byOwner)
            {
                o.Append($"        match user.scope() {{\n            Scope::All => {{}}\n            Scope::Owner(owner) => {{\n                if sqlx::query_scalar::<_, i64>({RustTable.Raw(byOwner)}).bind({value}).bind(owner).fetch_one(pool).await? == 0 {{\n                    return Err(refused());\n                }}\n            }}\n            Scope::Nobody => return Err(refused()),\n        }}\n");
            }
            o.Append("    }\n");
        }
        o.Append("    Ok(())\n}\n");
        return o.ToString();
    }
}
