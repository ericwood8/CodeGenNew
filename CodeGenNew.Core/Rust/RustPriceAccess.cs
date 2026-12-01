using System.Text;
using CodeGenNew.Core.Price;
using CodeGenNew.Core.Sql;

namespace CodeGenNew.Core.Rust;

/// <summary> The Rust counterpart of <see cref="PriceAccessCode"/>, written into the cart router and the price table's router. The types are named in full, so the file needs no <c>use</c> for them. </summary>
public static class RustPriceAccess
{
    private const string User = "crate::auth::CurrentUser";

    public static string Helpers(PriceAccess access, ProjectSettings project, SqlDialect dialect, bool lookup)
    {
        // only what the file calls is written, so nothing is dead code
        bool asksBuyer = access is { Hides: true, Person: not null } && access.Roles.Count > 0;
        var di = DialectInfo.For(dialect);
        string big = dialect == SqlDialect.MySql ? "SIGNED" : "BIGINT";
        var b = new StringBuilder();
        void L(string text = "") => b.Append(text).Append('\n');
        string Start(string sql) => $"sqlx::QueryBuilder::<crate::support::Db>::new({RustTable.Raw(sql)})";
        if (access.Person is { } person && (asksBuyer || lookup && access.OwnGroup))
        {
            var people = RustTable.Of(person.Table, project);
            L("/// The buyer the signed-in person is; None for a person who is no buyer.");
            L($"async fn price_buyer(pool: &crate::support::Pool, user: &{User}) -> ApiResult<Option<i64>> {{");
            L($"    let mut builder = {Start($"SELECT CAST({di.Quote(person.Buyer.DbName)} AS {big}) FROM {people.Table} WHERE {di.Quote(person.Name.DbName)} = ")};");
            L("    builder.push_bind(user.name.clone());");
            if (access.InTenant is { } rows)
            {
                var held = RustTable.Of(rows.Table, project);
                L($"    builder.push({RustTable.Raw($" AND EXISTS (SELECT 1 FROM {held.Table} b WHERE b.{di.Quote(rows.Key.DbName)} = {people.Table}.{di.Quote(person.Buyer.DbName)} AND b.{di.Quote(rows.Tenant.DbName)} = ")});");
                L("    builder.push_bind(user.tenant_id);");
                L("    builder.push(\")\");");
            }
            L("    Ok(builder.build_query_scalar::<Option<i64>>().fetch_optional(pool).await?.flatten())");
            L("}");
            L();
        }
        if (access.Group is { } group && (!lookup || access.OwnGroup))
        {
            var buyers = RustTable.Of(group.Table, project);
            L("/// The customer group of a buyer, which chooses the price list; None when they have none.");
            L("async fn buyer_group(pool: &crate::support::Pool, buyer: Option<i64>) -> ApiResult<Option<String>> {");
            L("    let Some(buyer) = buyer else { return Ok(None) };");
            L($"    let mut builder = {Start($"SELECT {di.Quote(group.Column.DbName)} FROM {buyers.Table} WHERE {di.Quote(group.Key.DbName)} = ")};");
            L("    builder.push_bind(buyer);");
            L("    let group = builder.build_query_scalar::<Option<String>>().fetch_optional(pool).await?.flatten();");
            L("    Ok(group.map(|group| group.trim().to_uppercase()).filter(|group| !group.is_empty()))");
            L("}");
            L();
        }
        if (access.Hides)
        {
            if (access.Roles.Count > 0)
            {
                L($"const PRICE_ROLES: &[&str] = &[{string.Join(", ", access.Roles.Select(RustNames.Str))}];");
                L();
            }
            string role = access.Roles.Count == 0 ? "true"
                : PermissionTables.IsConfigured(project)
                    ? "PRICE_ROLES.iter().any(|entry| match entry.strip_prefix('@') {\n        Some(permission) => user.permissions.iter().any(|held| held == permission),\n        None => user.role.as_deref() == Some(*entry) || user.roles.iter().any(|held| held == entry),\n    })"
                    : "user.role.as_deref().is_some_and(|role| PRICE_ROLES.contains(&role))";
            L("/// HiddenPriceText: a visitor sees no price; a signed-in buyer sees their own, anyone else needs a role of PriceViewRoles.");
            L($"async fn sees_prices({(asksBuyer ? "pool" : "_pool")}: &crate::support::Pool, user: Option<&{User}>) -> ApiResult<bool> {{");
            if (access.Roles.Count == 0)
                L("    Ok(user.is_some())");
            else
            {
                L("    let Some(user) = user else { return Ok(false) };");
                L($"    let role = {role};");
                L(asksBuyer ? "    Ok(role || price_buyer(pool, user).await?.is_some())" : "    Ok(role)");
            }
            L("}");
            L();
            L($"async fn need_prices(pool: &crate::support::Pool, user: Option<&{User}>) -> ApiResult<()> {{");
            L("    if sees_prices(pool, user).await? {");
            L("        return Ok(());");
            L("    }");
            L($"    Err(ApiError::Rejected({HttpStatus.Forbidden}, \"{PriceHiddenWords.Type}\", \"{PriceHiddenWords.Title}\", {RustNames.Str(access.HiddenText!)}.into()))");
            L("}");
            L();
        }
        return b.ToString();
    }
}
