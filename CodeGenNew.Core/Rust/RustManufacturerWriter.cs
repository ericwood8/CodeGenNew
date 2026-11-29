using CodeGenNew.Core.Manufacturer;
using CodeGenNew.Core.Sql;

namespace CodeGenNew.Core.Rust;

/// <summary> The Rust (axum, sqlx) counterpart of <see cref="ManufacturerNumberWriter"/> (<c>ManufacturerNumberTables</c>). The words are <see cref="ManufacturerWords"/>. </summary>
public static class RustManufacturerWriter
{
    /// <summary> The product table as Rust names; every database name is quoted. <c>Numbers</c> is the table of old and alternate numbers with its link and value columns. </summary>
    public sealed record Names(string Struct, string Table, string SelectList, string KeyColumn, string KeyType, string KeyField, string MakerField, string MakerColumn, string NumberField, string NumberColumn,
        IReadOnlyList<string> OtherColumns, (string Table, string Link, string Value)? Numbers, (string Field, string Column)? Tenant, string? NumberTenantColumn);

    public static Names? NamesFor(ManufacturerNumberShape? shape, RustTable product, ProjectSettings project, DialectInfo dialect, string keyType)
    {
        if (shape is null)
            return null;
        string Q(ColumnModel c) => dialect.Quote(c.DbName);
        (string, string, string)? numbers = shape.Numbers is null ? null : (RustTable.Of(shape.Numbers, project).Table, Q(shape.Link!), Q(shape.Value!));
        return new Names(product.Struct, product.Table, product.SelectList, Q(shape.Key), keyType, product.FieldOf(shape.Key).Name, product.FieldOf(shape.Maker).Name, Q(shape.Maker),
            product.FieldOf(shape.Number).Name, Q(shape.Number), shape.Others.Select(Q).ToList(), numbers,
            shape.Tenant is null ? null : (product.FieldOf(shape.Tenant).Name, Q(shape.Tenant)), shape.NumberTenant is null ? null : Q(shape.NumberTenant));
    }

    /// <summary> The route lines to add to the product table's router. </summary>
    public static string RouteLines(string route, string readLayer) =>
        $"        .route(\"{route}/{ManufacturerNumberPlan.FindRoute}\", get(by_number){readLayer})\n"
        + $"        .route(\"{route}/{ManufacturerNumberPlan.AddressRoute}/{{manufacturer}}/{{*number}}\", get(by_manufacturer){readLayer})\n";

    public const string CheckLine = "    check_manufacturer_number(&pool, None, &mut row).await?;";

    public const string UpdateCheckLine = "    check_manufacturer_number(&pool, Some(id), &mut row).await?;";

    public const string InsertLines = "    let row = match repo::insert(&pool, &row).await {\n        Ok(saved) => saved,\n        Err(error) => return Err(manufacturer_number_refused(&pool, None, &mut row, error).await),\n    };";

    public static string UpdateLines(string idArgument) =>
        $"    match repo::update(&pool, {idArgument}, &row).await {{\n        Ok(saved) => saved.map(Json).ok_or(ApiError::NotFound),\n        Err(error) => Err(manufacturer_number_refused(&pool, Some(id), &mut row, error).await),\n    }}";

    public static string Code(Names n, string route)
    {
        // each condition binds the wanted number again, so the pieces are pushed one by one
        var conditions = new List<(string Before, string After)> { ($"LOWER({n.NumberColumn}) = ", "") };
        conditions.AddRange(n.OtherColumns.Select(c => ($"LOWER({c}) = ", "")));
        // a tenant-owned numbers table is asked for the caller's tenant before the number, so its condition holds a second bind
        string? numbersOfTenant = n.Numbers is { } owned && n.NumberTenantColumn is not null ? $"{n.KeyColumn} IN (SELECT {owned.Link} FROM {owned.Table} WHERE {n.NumberTenantColumn} = " : null;
        if (n.Numbers is { } numbers)
            conditions.Add((numbersOfTenant is null ? $"{n.KeyColumn} IN (SELECT {numbers.Link} FROM {numbers.Table} WHERE LOWER({numbers.Value}) = " : $" AND LOWER({numbers.Value}) = ", ")"));
        // the rows of the caller's tenant only; a caller in no tenant matches none (the bound value is NULL)
        string OfTenant() => n.Tenant is { } limit ? $"    builder.push({RustTable.Raw($" AND {limit.Column} = ")}).push_bind(user.tenant_id);\n" : "";
        string Push(IEnumerable<(string Before, string After)> list) => string.Concat(list.Select((c, i) =>
        {
            string or = i == 0 ? "" : " OR ";
            string start = numbersOfTenant is not null && c.Before.StartsWith(" AND ")
                ? $"    builder.push({RustTable.Raw(or + numbersOfTenant)}).push_bind(user.tenant_id).push({RustTable.Raw(c.Before)})"
                : $"    builder.push({RustTable.Raw(or + c.Before)})";
            return $"{start}.push_bind(wanted.clone()){(c.After.Length > 0 ? $".push({RustTable.Raw(c.After)})" : "")};\n";
        }));
        string redirect = conditions.Count == 1 ? "" : TemplateText.FillAll(RedirectText, ("§STRUCT", n.Struct), ("§SELECT", RustTable.Raw($"SELECT {n.SelectList} FROM {n.Table} WHERE LOWER({n.MakerColumn}) = ")),
            ("§AND", RustTable.Raw(" AND (")), ("§PUSH", Push(conditions.Skip(1))), ("§MAKERFIELD", n.MakerField), ("§NUMBERFIELD", n.NumberField),
            ("§ROUTE", route), ("§ADDRESS", ManufacturerNumberPlan.AddressRoute), ("§OFTENANT", OfTenant()), ("§LIMITTWO", RustTable.Raw(" LIMIT 2")), ("§ENDGROUP", RustTable.Raw(")")));

        return TemplateText.FillAll(CodeText, ("§STRUCT", n.Struct), ("§KT", n.KeyType), ("§MAKERFIELD", n.MakerField), ("§NUMBERFIELD", n.NumberField),
            ("§COUNT", RustTable.Raw($"SELECT COUNT(*) FROM {n.Table} WHERE LOWER({n.MakerColumn}) = ")), ("§ANDNUMBER", RustTable.Raw($" AND LOWER({n.NumberColumn}) = ")), ("§ANDKEY", RustTable.Raw($" AND {n.KeyColumn} <> ")),
            ("§FINDSELECT", RustTable.Raw($"SELECT {n.SelectList} FROM {n.Table} WHERE (")), ("§FINDPUSH", Push(conditions)), ("§CLOSE", RustTable.Raw(")")),
            ("§ANDMAKER", RustTable.Raw($" AND LOWER({n.MakerColumn}) = ")), ("§ORDER", RustTable.Raw($" ORDER BY {n.MakerColumn}, {n.NumberColumn} LIMIT {ManufacturerWords.FindLimit}")),
            ("§CURRENT", RustTable.Raw($"SELECT {n.SelectList} FROM {n.Table} WHERE LOWER({n.MakerColumn}) = ")), ("§CURRENTNUMBER", RustTable.Raw($" AND LOWER({n.NumberColumn}) = ")),
            ("§REDIRECT", redirect), ("§LIMIT", ManufacturerWords.FindLimit.ToString()), ("§TYPE", ManufacturerWords.TakenType), ("§TITLE", ManufacturerWords.TakenTitle), ("§W_TAKEN", ManufacturerWords.Taken),
            ("§W_VALUE", ManufacturerWords.ValueNeeded), ("§UNKNOWN_TYPE", ManufacturerWords.UnknownType), ("§UNKNOWN_TITLE", ManufacturerWords.UnknownTitle), ("§W_UNKNOWN", ManufacturerWords.Unknown),
            ("§OFTENANT", OfTenant()), ("§USERARG", n.Tenant is null ? "" : "Extension(user): Extension<CurrentUser>, "), ("§WITHIN", n.Tenant is null ? "" : " within its tenant"),
            ("§SAMETENANT", n.Tenant is { } held ? $"    builder.push({RustTable.Raw($" AND {held.Column} = ")}).push_bind(row.{held.Field});\n" : ""));
    }

    private const string CodeText = """"
/// The manufacturer code and catalog number pair is held by one product only§WITHIN: both are trimmed, and a pair another row holds (compared without regard to case) is refused (409).
async fn check_manufacturer_number(pool: &Pool, row_id: Option<§KT>, row: &mut §STRUCT) -> ApiResult<()> {
    row.§MAKERFIELD = row.§MAKERFIELD.trim().to_string();
    row.§NUMBERFIELD = row.§NUMBERFIELD.trim().to_string();
    let mut builder = sqlx::QueryBuilder::<Db>::new(§COUNT);
    builder.push_bind(row.§MAKERFIELD.to_lowercase()).push(§ANDNUMBER).push_bind(row.§NUMBERFIELD.to_lowercase());
§SAMETENANT    if let Some(id) = row_id {
        builder.push(§ANDKEY).push_bind(id);
    }
    if builder.build_query_scalar::<i64>().fetch_one(pool).await? > 0 {
        return Err(ApiError::Rejected(409, "§TYPE", "§TITLE", "§W_TAKEN".into()));
    }
    Ok(())
}

/// The answer to a save the database refused: a pair another row holds by now (stopped by the unique index) answers as the rule does.
async fn manufacturer_number_refused(pool: &Pool, row_id: Option<§KT>, row: &mut §STRUCT, error: sqlx::Error) -> ApiError {
    let unique = matches!(&error, sqlx::Error::Database(database) if database.kind() == sqlx::error::ErrorKind::UniqueViolation);
    if unique {
        if let Err(taken) = check_manufacturer_number(pool, row_id, row).await {
            return taken;
        }
    }
    error.into()
}

#[derive(serde::Deserialize)]
struct NumberQuery {
    value: Option<String>,
    manufacturer: Option<String>,
}

/// The products that have this number: the catalog number, another number of the product, or an old or alternate number (of this manufacturer, when one is given); at most §LIMIT.
async fn by_number(State(pool): State<Pool>, §USERARGaxum::extract::Query(query): axum::extract::Query<NumberQuery>) -> ApiResult<Json<Vec<§STRUCT>>> {
    let wanted = query.value.unwrap_or_default().trim().to_lowercase();
    if wanted.is_empty() {
        return Err(ApiError::BadRequest("§W_VALUE".into()));
    }
    let mut builder = sqlx::QueryBuilder::<Db>::new(§FINDSELECT);
§FINDPUSH    builder.push(§CLOSE);
§OFTENANT    if let Some(maker) = query.manufacturer.map(|m| m.trim().to_lowercase()).filter(|m| !m.is_empty()) {
        builder.push(§ANDMAKER).push_bind(maker);
    }
    builder.push(§ORDER);
    Ok(Json(builder.build_query_as::<§STRUCT>().fetch_all(&pool).await?))
}

/// The address of a product: manufacturer code and catalog number. An old or alternate number of a product of that manufacturer is redirected to the current pair.
async fn by_manufacturer(State(pool): State<Pool>, §USERARGaxum::extract::Path((manufacturer, number)): axum::extract::Path<(String, String)>) -> ApiResult<axum::response::Response> {
    use axum::response::IntoResponse;
    let maker = manufacturer.trim().to_lowercase();
    let wanted = number.trim().to_lowercase();
    let mut builder = sqlx::QueryBuilder::<Db>::new(§CURRENT);
    builder.push_bind(maker.clone()).push(§CURRENTNUMBER).push_bind(wanted.clone());
§OFTENANT    if let Some(current) = builder.build_query_as::<§STRUCT>().fetch_optional(&pool).await? {
        return Ok(Json(current).into_response());
    }
§REDIRECT    Err(ApiError::Rejected(404, "§UNKNOWN_TYPE", "§UNKNOWN_TITLE", "§W_UNKNOWN".into()))
}

"""";

    // a number two products carry names neither of them
    private const string RedirectText = """"
    let mut builder = sqlx::QueryBuilder::<Db>::new(§SELECT);
    builder.push_bind(maker).push(§AND);
§PUSH    builder.push(§ENDGROUP);
§OFTENANT    builder.push(§LIMITTWO);
    let held = builder.build_query_as::<§STRUCT>().fetch_all(&pool).await?;
    if held.len() == 1 {
        let encode = |text: &str| text.bytes().map(|b| if b.is_ascii_alphanumeric() || b"-._~".contains(&b) { (b as char).to_string() } else { format!("%{b:02X}") }).collect::<String>();
        let address = format!("§ROUTE/§ADDRESS/{}/{}", encode(&held[0].§MAKERFIELD), encode(&held[0].§NUMBERFIELD));
        return Ok(axum::response::Redirect::temporary(&address).into_response());
    }

"""";
}
