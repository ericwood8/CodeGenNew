using System.Text;
using CodeGenNew.Core.References;
using CodeGenNew.Core.Sql;
using CodeGenNew.Core.Tenant;

namespace CodeGenNew.Core.Rust;

/// <summary> The child rows a table's Rust routes save with a row (<c>EditableChildren</c>), child lists and one-to-one extensions: the body of a create or update is read twice, for the row and for the child rows,
/// and all are saved in one transaction. </summary>
public static class RustExtensionWriter
{
    private const string Map = "serde_json::Map<String, serde_json::Value>";

    /// <summary> Whether <c>save_children</c> takes the pool (to check a foreign key) and the caller. </summary>
    private static bool NeedsPool(IReadOnlyList<ExtensionSave> saves, IReadOnlyList<ChildListSave> lists) => saves.Any(s => s.Foreign.Count > 0) || lists.Any(l => l.Foreign.Count > 0);

    public static bool NeedsUser(IReadOnlyList<ExtensionSave> saves, IReadOnlyList<ChildListSave> lists) => saves.Any(s => s.NeedsUser) || lists.Any(l => l.NeedsUser);

    /// <summary> <c>Children</c>, a check of each child table's foreign keys and <c>save_children</c>. </summary>
    public static string Helpers(RustTable parent, IReadOnlyList<ExtensionSave> saves, IReadOnlyList<ChildListSave> lists, ProjectSettings project, DialectInfo di)
    {
        var o = new StringBuilder();
        void L(string s = "") => o.Append(s).Append('\n');
        L("/// The child rows of a body (EditableChildren). A list left out or null leaves those rows alone. A one-to-one extension left out leaves its row alone, null removes it, an object holds its values.");
        L("#[derive(serde::Deserialize)]");
        L("struct Children {");
        foreach (var save in lists)
        {
            L($"    #[serde(rename = \"{save.JsonName}\", default)]");
            L($"    {save.Snake}: Option<Vec<{Map}>>,");
        }
        foreach (var save in saves)
        {
            L($"    #[serde(rename = \"{save.JsonName}\", default, deserialize_with = \"present\")]");
            L($"    {save.Snake}: Option<Option<{Map}>>,");
        }
        L("}");
        if (saves.Count > 0)
        {
            L();
            L("/// Tells a property sent as null from one that is not sent.");
            L($"fn present<'de, D: serde::Deserializer<'de>>(deserializer: D) -> Result<Option<Option<{Map}>>, D::Error> {{");
            L("    serde::Deserialize::deserialize(deserializer).map(Some)");
            L("}");
        }
        var checkedTables = lists.Where(l => l.Foreign.Count > 0).Select(l => (l.Table, l.Foreign, Name: l.Snake))
            .Concat(saves.Where(s => s.Foreign.Count > 0).Select(s => (s.Table, s.Foreign, Name: s.Snake)));
        foreach (var (table, foreign, name) in checkedTables)
        {
            var child = RustTable.Of(table, project);
            L();
            L($"use crate::models::{child.Module}::{child.Struct};");
            o.Append(ForeignRowRouters.RustHelper(table, child, foreign, project, di, "_" + name));
        }
        string key = parent.Key.BaseType == "String" ? "&str" : parent.Key.BaseType;
        L();
        L($"async fn save_children(tx: &mut sqlx::Transaction<'_, crate::support::Db>, {(NeedsPool(saves, lists) ? "pool: &Pool, " : "")}{(NeedsUser(saves, lists) ? "user: &crate::auth::CurrentUser, " : "")}id: {key}, sent: Children) -> ApiResult<()> {{");
        foreach (var save in lists)
            List(L, save, project, di);
        foreach (var save in saves)
            Extension(L, save, project);
        L("    Ok(())");
        L("}");
        return o.ToString();
    }

    private static string Refused => $"ApiError::Rejected(400, \"{ProblemTypes.InvalidRows}\", \"{ExtensionSave.Title}\"";

    // the rows of one child: a stored row that is no longer listed is removed, a row with a key is changed and a row without one is added
    private static void List(Action<string> L, ChildListSave save, ProjectSettings project, DialectInfo di)
    {
        var child = RustTable.Of(save.Table, project);
        var key = child.FieldOf(save.Key);
        var link = child.FieldOf(save.Link);
        var tenant = save.Tenant is null ? null : child.FieldOf(save.Tenant);
        string noun = ForeignRowPlan.Noun(save.Table);
        string repo = $"crate::repos::{child.Module}", model = $"crate::models::{child.Module}::{child.Struct}";
        string where = $"{di.Quote(save.Link.DbName)} = {di.Placeholder(1)}" + (save.Tenant is null ? "" : $" AND {di.Quote(save.Tenant.DbName)} = {di.Placeholder(2)}");
        L($"    if let Some(rows) = sent.{save.Snake} {{");
        if (tenant is not null)
            L($"        let tenant = user.tenant_id.ok_or_else(|| {Refused}, \"{TenantWords.NoTenant}\".into()))?;");
        L($"        let stored = sqlx::query_as::<_, {model}>({RustTable.Raw($"SELECT {child.SelectList} FROM {child.Table} WHERE {where}")}).bind(id){(tenant is null ? "" : ".bind(tenant)")}.fetch_all(&mut **tx).await?;");
        L($"        let mut sent_rows: Vec<{model}> = Vec::new();");
        L("        for mut values in rows {");
        L($"            values.entry(\"{key.Json}\").or_insert(serde_json::json!(0));");
        L($"            values.insert(\"{link.Json}\".into(), serde_json::json!(id));");
        if (tenant is not null)
            L($"            values.insert(\"{tenant.Json}\".into(), serde_json::json!(tenant));");
        L("            sent_rows.push(serde_json::from_value(values.into())");
        L($"                .map_err(|error| {Refused}, format!(\"The {noun} cannot be read: {{error}}\")))?);");
        L("        }");
        L("        let mut kept = std::collections::HashSet::new();");
        L("        for row in sent_rows.iter() {");
        L($"            if row.{key.Name} != 0 && !(stored.iter().any(|old| old.{key.Name} == row.{key.Name}) && kept.insert(row.{key.Name})) {{");
        L($"                return Err({Refused}, format!(\"The row with the key {{}}{save.NotOfThisRow}\", row.{key.Name})));");
        L("            }");
        L("        }");
        L("        // the removals first, so a unique value they held can be used again");
        L($"        for old in stored.iter().filter(|old| !kept.contains(&old.{key.Name})) {{");
        L($"            {repo}::delete_in(tx, old.{key.Name}).await?;");
        L("        }");
        L("        for row in sent_rows.iter() {");
        if (save.Foreign.Count > 0)
            L($"            refuse_foreign_rows_{save.Snake}(pool, user, row, stored.iter().find(|old| old.{key.Name} == row.{key.Name})).await?;");
        L($"            if row.{key.Name} == 0 {{");
        L($"                {repo}::insert_in(tx, row).await?;");
        L("            } else {");
        L($"                {repo}::update_in(tx, row.{key.Name}, row).await?;");
        L("            }");
        L("        }");
        L("    }");
    }

    private static void Extension(Action<string> L, ExtensionSave save, ProjectSettings project)
    {
        var child = RustTable.Of(save.Table, project);
        var link = child.FieldOf(save.Link);
        var tenant = save.Tenant is null ? null : child.FieldOf(save.Tenant);
        string noun = ForeignRowPlan.Noun(save.Table);
        string repo = $"crate::repos::{child.Module}", model = $"crate::models::{child.Module}::{child.Struct}";
        L($"    if let Some(values) = sent.{save.Snake} {{");
        L($"        let current = {repo}::get_by_id_in(tx, id).await?;");
        L("        match values {");
        L("            None => {");
        L("                if current.is_some() {");
        L($"                    {repo}::delete_in(tx, id).await?;");
        L("                }");
        L("            }");
        L("            Some(mut values) => {");
        L($"                values.insert(\"{link.Json}\".into(), serde_json::json!(id));");
        if (tenant is not null)
        {
            L($"                let tenant = user.tenant_id.ok_or_else(|| {Refused}, \"{TenantWords.NoTenant}\".into()))?;");
            L($"                values.insert(\"{tenant.Json}\".into(), serde_json::json!(tenant));");
        }
        L($"                let row: {model} = serde_json::from_value(values.into())");
        L($"                    .map_err(|error| {Refused}, format!(\"The {noun} cannot be read: {{error}}\")))?;");
        if (save.Foreign.Count > 0)
            L($"                refuse_foreign_rows_{save.Snake}(pool, user, &row, current.as_ref()).await?;");
        L("                if current.is_some() {");
        L($"                    {repo}::update_in(tx, id, &row).await?;");
        L("                } else {");
        L($"                    {repo}::insert_in(tx, &row).await?;");
        L("                }");
        L("            }");
        L("        }");
        L("    }");
    }

    /// <summary> The statements of a handler that save the row and its child rows; <paramref name="write"/> is the row's own statement against <c>tx</c>. </summary>
    public static string Save(IReadOnlyList<ExtensionSave> saves, IReadOnlyList<ChildListSave> lists, string write, string idExpression) =>
        "    let mut tx = pool.begin().await?;\n"
        + write
        + $"    save_children(&mut tx, {(NeedsPool(saves, lists) ? "&pool, " : "")}{(NeedsUser(saves, lists) ? "&user, " : "")}{idExpression}, children).await?;\n"
        + "    tx.commit().await?;";

    /// <summary> The statements that read the row and the child rows from the body's bytes. </summary>
    public static string Read(RustTable table, bool mutable) =>
        $"    let {(mutable ? "mut " : "")}row = Json::<{table.Struct}>::from_bytes(&body)?.0;\n"
        + "    let children = Json::<Children>::from_bytes(&body)?.0;";
}
