using CodeGenNew.Core.OrderQuantity;
using CodeGenNew.Core.Sql;

namespace CodeGenNew.Core.Rust;

/// <summary> The Rust (axum, sqlx) counterpart of <see cref="OrderQuantityWriter"/> (<c>OrderQuantityTables</c>). The words are <see cref="OrderQuantityWords"/>. </summary>
public static class RustOrderQuantityWriter
{
    /// <summary> The line table and its product table as Rust names; every database name is quoted. </summary>
    public sealed record Names(string Struct, string Table, string KeyColumn, string KeyType, RustField Link, string LinkColumn, RustField Quantity, string QuantityColumn,
        string ProductTable, string ProductKey, string? Minimum, string? Multiple, string Real, RustField? Tenant, string? ProductTenant, PriceNames? Prices = null, string? ProductOwner = null,
        RustField? UnitField = null, string? UnitColumn = null, RustField? EnteredField = null, string? EnteredColumn = null);

    /// <summary> The price rows that carry a rule: <c>Context</c> is the line's field that leads to the currency, through the parent table when there is one. </summary>
    public sealed record PriceNames(string Query, RustField Context, string ContextColumn, string? ParentSelect, string Select, string NoGroup, string Currency, string From, string To, string Break, string RowKey);

    public static Names? NamesFor(OrderQuantityShape? shape, RustTable line, ProjectSettings project, DialectInfo dialect, string keyType)
    {
        if (shape is null)
            return null;
        string Q(ColumnModel c) => dialect.Quote(c.DbName);
        string real = dialect.Dialect switch { SqlDialect.PostgreSql => "DOUBLE PRECISION", SqlDialect.MySql => "DOUBLE", _ => "REAL" };
        var unit = Units.UnitPlan.ForLine(shape.Line, project);
        return new Names(line.Struct, line.Table, Q(shape.Key), keyType, line.FieldOf(shape.Link), Q(shape.Link), line.FieldOf(shape.Quantity), Q(shape.Quantity),
            RustTable.Of(shape.Product, project).Table, Q(shape.ProductKey), shape.Minimum is null ? null : Q(shape.Minimum), shape.Multiple is null ? null : Q(shape.Multiple), real,
            shape.Tenant is null ? null : line.FieldOf(shape.Tenant), shape.ProductTenant is null ? null : Q(shape.ProductTenant), PriceNamesFor(shape.Prices, line, project, dialect, real), shape.ProductOwner is null ? null : Q(shape.ProductOwner),
            unit is null ? null : line.FieldOf(unit.Unit), unit is null ? null : Q(unit.Unit), unit is null ? null : line.FieldOf(unit.Entered), unit is null ? null : Q(unit.Entered));
    }

    private static PriceNames? PriceNamesFor(OrderPriceSource? source, RustTable line, ProjectSettings project, DialectInfo dialect, string real)
    {
        if (source is null)
            return null;
        string Q(ColumnModel c) => dialect.Quote(c.DbName);
        var rows = source.Rows;
        string rowTable = RustTable.Of(rows.Table, project).Table, listTable = RustTable.Of(rows.ListTable, project).Table;
        string Column(ColumnModel? c) => c is null ? "NULL" : $"CAST(p.{Q(c)} AS {real})";
        string stated = string.Join(" OR ", new[] { source.Minimum, source.Multiple }.OfType<ColumnModel>().Select(c => $"p.{Q(c)} IS NOT NULL"));
        string select = $"SELECT {Column(source.Minimum)}, {Column(source.Multiple)} FROM {rowTable} p INNER JOIN {listTable} l ON l.{Q(rows.ListKey)} = p.{Q(rows.List)} WHERE ({stated}) AND p.{Q(rows.Item)} = ";
        return new PriceNames(source.Query, line.FieldOf(source.Context), Q(source.Context), source.Parent is null ? null : $"SELECT {Q(source.Currency)} FROM {RustTable.Of(source.Parent, project).Table} WHERE {Q(source.ParentKey!)} = ",
            select, rows.Group is null ? "" : $" AND l.{Q(rows.Group)} IS NULL", Q(rows.Currency), $"l.{Q(rows.ValidFrom)}", $"l.{Q(rows.ValidTo)}", Q(rows.MinQuantity), Q(rows.Key));
    }

    public static string RouteLine(string route, string readLayer) => $"        .route(\"{route}/{OrderQuantityPlan.RuleRoute}\", get(order_rule){readLayer})\n";

    public const string CreateLine = "    check_order_quantity(&pool, None, &row).await?;";

    public const string UpdateLine = "    check_order_quantity(&pool, Some(id), &row).await?;";

    private static string EnteredF64(Names n) => n.EnteredField!.BaseType switch
    {
        "Decimal" => $"row.{n.EnteredField.Name}.as_ref().and_then(rust_decimal::prelude::ToPrimitive::to_f64)",
        "f32" => $"row.{n.EnteredField.Name}.map(|value| value as f64)",
        _ => $"row.{n.EnteredField.Name}",
    };

    /// <summary> What the rule judges: the quantity in the unit when the line names a unit (<c>UnitLineTables</c>), else the quantity. </summary>
    private static string Judged(Names n) => n.UnitField is null || n.EnteredField is null
        ? "quantity.to_string().parse().unwrap_or(f64::NAN)"
        : $"if row.{n.UnitField.Name}.is_some() && {EnteredF64(n)}.is_some() {{ {EnteredF64(n)}.unwrap_or(f64::NAN) }} else {{ quantity.to_string().parse().unwrap_or(f64::NAN) }}";

    /// <summary> A saved line whose unit and quantity in the unit stay as they are is not judged again. </summary>
    private static string UnitSame(Names n) => n.UnitField is null || n.EnteredField is null ? "" :
        $"        builder.push({RustTable.Raw($" AND COALESCE({n.UnitColumn}, -1) = ")}).push_bind(row.{n.UnitField.Name}.unwrap_or(-1));\n"
        + $"        builder.push({RustTable.Raw($" AND COALESCE(CAST({n.EnteredColumn} AS {n.Real}), -1) = ")}).push_bind({EnteredF64(n)}.unwrap_or(-1.0));\n";

    public static string Code(Names n)
    {
        string Column(string? column) => column is null ? "NULL" : $"CAST({column} AS {n.Real})";
        string Value(RustField field) => field.IsOption ? $"row.{field.Name}.clone()" : $"Some(row.{field.Name}.clone())";
        // a tenant-owned product is read within the tenant of the line, and for the form within the tenant of the caller
        string within = n.ProductTenant is null ? "" : $"    builder.push({RustTable.Raw($" AND {n.ProductTenant} = ")}).push_bind(tenant);\n";
        string tenantType = n.Tenant is null ? "" : n.Tenant.IsOption ? n.Tenant.Type : $"Option<{n.Tenant.Type}>";
        return TemplateText.FillAll(CodeText, ("§STRUCT", n.Struct), ("§KT", n.KeyType),
            ("§LINKTYPE", n.Link.IsOption ? n.Link.Type["Option<".Length..^1] : n.Link.Type),
            ("§SELECT", RustTable.Raw($"SELECT {Column(n.Minimum)}, {Column(n.Multiple)} FROM {n.ProductTable} WHERE {n.ProductKey} = ")),
            ("§WITHIN", within), ("§TENANTPARAM", n.ProductTenant is null ? "" : $", tenant: {tenantType}"),
            ("§LINKVALUE", Value(n.Link)), ("§QTYVALUE", Value(n.Quantity)),
            ("§SAME", RustTable.Raw($"SELECT COUNT(*) FROM {n.Table} WHERE {n.KeyColumn} = ")), ("§SAMELINK", RustTable.Raw($" AND {n.LinkColumn} = ")), ("§SAMEQTY", RustTable.Raw($" AND {n.QuantityColumn} = ")),
            ("§CHECKTENANT", n.ProductTenant is null ? "" : $", {Value(n.Tenant!)}"),
            ("§USERARG", n.ProductTenant is null ? "" : "Extension(user): Extension<CurrentUser>, "), ("§USERTENANT", n.ProductTenant is null ? "" : ", user.tenant_id"),
            ("§W_MIN", OrderQuantityWords.MinimumWord), ("§W_ONLY", OrderQuantityWords.OnlyMultipleWord), ("§W_ALSO", OrderQuantityWords.AlsoMultipleWord),
            ("§TYPE", OrderQuantityWords.RefusedType), ("§TITLE", OrderQuantityWords.RefusedTitle), ("§REFUSED", OrderQuantityWords.Refused),
            ("§PRICEFN", n.Prices is null ? "" : PriceFunction(n)),
            ("§CTXPARAM", n.Prices is null ? "" : $", {n.Prices.Query}: Option<{ContextType(n.Prices)}>"),
            ("§CHOOSE", n.Prices is null ? "" : $"    if let Some((minimum, multiple)) = price_rule_of(pool, product, {n.Prices.Query}).await? {{\n        return Ok(OrderRule::of(minimum, multiple));\n    }}\n"),
            ("§CHECKCTX", n.Prices is null ? "" : $", {Value(n.Prices.Context)}"),
            ("§SAMECTX", (n.Prices is null ? "" : $"        builder.push({RustTable.Raw($" AND {n.Prices.ContextColumn} = ")}).push_bind(row.{n.Prices.Context.Name}.clone());\n") + UnitSame(n)),
            ("§JUDGED", Judged(n)),
            ("§QUERYFIELD", n.Prices is null ? "" : $"    {n.Prices.Query}: Option<{ContextType(n.Prices)}>,\n"),
            ("§QUERYPASS", n.Prices is null ? "" : $", query.{n.Prices.Query}"),
            ("§OWNERUSER", n.ProductOwner is null || n.ProductTenant is not null ? "" : "axum::Extension(user): axum::Extension<crate::auth::CurrentUser>, "),
            ("§HIDDEN", n.ProductOwner is null ? "" : "    // a product of another owner tells nothing\n    let seen = match user.scope() {\n        crate::auth::Scope::All => true,\n        crate::auth::Scope::Nobody => false,\n        crate::auth::Scope::Owner(owner) => {\n"
                + $"            let mut builder = sqlx::QueryBuilder::<Db>::new({RustTable.Raw($"SELECT COUNT(*) FROM {n.ProductTable} WHERE {n.ProductKey} = ")});\n"
                + $"            builder.push_bind(query.product).push({RustTable.Raw($" AND {n.ProductOwner} = ")}).push_bind(owner);\n"
                + "            builder.build_query_scalar::<i64>().fetch_one(&pool).await? > 0\n        }\n    };\n    if !seen {\n        return Ok(Json(OrderRule::of(None, None)));\n    }\n"));
    }

    private static string Value(RustField field) => field.IsOption ? $"row.{field.Name}.clone()" : $"Some(row.{field.Name}.clone())";

    private static string ContextType(PriceNames p) => p.Context.IsOption ? p.Context.Type["Option<".Length..^1] : p.Context.Type;

    private static string PriceFunction(Names n)
    {
        var p = n.Prices!;
        string asked = p.ParentSelect is null
            ? $"    let asked = {p.Query};\n"
            : $"    let asked = match {p.Query} {{\n        Some(key) => {{\n            let mut builder = sqlx::QueryBuilder::<Db>::new({RustTable.Raw(p.ParentSelect)});\n            builder.push_bind(key);\n            builder.build_query_scalar::<Option<String>>().fetch_optional(pool).await?.flatten()\n        }}\n        None => None,\n    }};\n";
        return $"/// The rule of the price row of the product in the list in force today in the order's currency with no customer group; of the rows that state one, the one with the smallest quantity break.\n"
            + $"async fn price_rule_of(pool: &Pool, product: {(n.Link.IsOption ? n.Link.Type["Option<".Length..^1] : n.Link.Type)}, {p.Query}: Option<{ContextType(p)}>) -> ApiResult<Option<(Option<f64>, Option<f64>)>> {{\n"
            + asked
            + "    let Some(asked) = asked.map(|a| a.trim().to_uppercase()).filter(|a| !a.is_empty()) else { return Ok(None) };\n"
            + "    let day = chrono::Local::now().date_naive();\n"
            + $"    let mut builder = sqlx::QueryBuilder::<Db>::new({RustTable.Raw(p.Select)});\n"
            + "    builder.push_bind(product);\n"
            + $"    builder.push({RustTable.Raw($" AND UPPER(l.{p.Currency}) = ")}).push_bind(asked);\n"
            + $"    builder.push({RustTable.Raw($" AND {p.From} <= ")}).push_bind(day);\n"
            + $"    builder.push({RustTable.Raw($" AND ({p.To} IS NULL OR {p.To} >= ")}).push_bind(day).push({RustTable.Raw(")" + p.NoGroup)});\n"
            + $"    builder.push({RustTable.Raw($" ORDER BY p.{p.Break}, p.{p.RowKey} LIMIT 1")});\n"
            + "    Ok(builder.build_query_as::<(Option<f64>, Option<f64>)>().fetch_optional(pool).await?)\n"
            + "}\n\n";
    }

    private const string CodeText = """"
/// The smallest quantity and the multiple a product is ordered in; `first` is the smallest quantity both allow and `text` names the rule (empty when the product has none).
#[derive(serde::Serialize)]
pub(crate) struct OrderRule {
    minimum: Option<f64>,
    multiple: Option<f64>,
    first: Option<f64>,
    pub(crate) text: String,
}

impl OrderRule {
    fn of(minimum: Option<f64>, multiple: Option<f64>) -> OrderRule {
        let (minimum, multiple) = (minimum.filter(|m| *m > 0.0), multiple.filter(|m| *m > 0.0));
        let first = match multiple {
            Some(step) => Some((minimum.unwrap_or(step).max(step) / step - 1e-9).ceil() * step),
            None => minimum,
        };
        let text = match (minimum, multiple) {
            (Some(least), Some(step)) => format!("§W_MIN{least}§W_ALSO{step}"),
            (Some(least), None) => format!("§W_MIN{least}"),
            (None, Some(step)) => format!("§W_ONLY{step}"),
            (None, None) => String::new(),
        };
        OrderRule { minimum, multiple, first, text }
    }

    /// Whether the quantity is at least the minimum and a whole number of the multiple; nothing is rounded.
    pub(crate) fn allows(&self, quantity: f64) -> bool {
        let enough = self.minimum.is_none_or(|least| quantity >= least - 1e-9);
        let whole = self.multiple.is_none_or(|step| (quantity / step - (quantity / step).round()).abs() < 1e-9);
        enough && whole
    }
}

§PRICEFN/// The order rule of a product: no rule when the product is not given or not found.
pub(crate) async fn order_rule_of(pool: &Pool, product: Option<§LINKTYPE>§TENANTPARAM§CTXPARAM) -> ApiResult<OrderRule> {
    let Some(product) = product else { return Ok(OrderRule::of(None, None)) };
§CHOOSE    let mut builder = sqlx::QueryBuilder::<Db>::new(§SELECT);
    builder.push_bind(product);
§WITHIN    let found = builder.build_query_as::<(Option<f64>, Option<f64>)>().fetch_optional(pool).await?;
    let (minimum, multiple) = found.unwrap_or((None, None));
    Ok(OrderRule::of(minimum, multiple))
}

/// A quantity the product's order rule does not allow is refused (400). A saved line whose product and quantity stay as they are is not judged again.
async fn check_order_quantity(pool: &Pool, row_id: Option<§KT>, row: &§STRUCT) -> ApiResult<()> {
    let (Some(product), Some(quantity)) = (§LINKVALUE, §QTYVALUE) else { return Ok(()) };
    if let Some(id) = row_id {
        let mut builder = sqlx::QueryBuilder::<Db>::new(§SAME);
        builder.push_bind(id).push(§SAMELINK).push_bind(product.clone()).push(§SAMEQTY).push_bind(quantity.clone());
§SAMECTX        if builder.build_query_scalar::<i64>().fetch_one(pool).await? > 0 {
            return Ok(());
        }
    }
    let rule = order_rule_of(pool, Some(product)§CHECKTENANT§CHECKCTX).await?;
    if rule.allows(§JUDGED) {
        return Ok(());
    }
    Err(ApiError::Rejected(400, "§TYPE", "§TITLE", format!("§REFUSED{}.", rule.text)))
}

#[derive(serde::Deserialize)]
struct OrderRuleQuery {
    product: Option<§LINKTYPE>,
§QUERYFIELD}

/// The order rule of a product, for the quantity box of a line.
async fn order_rule(State(pool): State<Pool>, §USERARG§OWNERUSERaxum::extract::Query(query): axum::extract::Query<OrderRuleQuery>) -> ApiResult<Json<OrderRule>> {
§HIDDEN    Ok(Json(order_rule_of(&pool, query.product§USERTENANT§QUERYPASS).await?))
}
"""";
}
