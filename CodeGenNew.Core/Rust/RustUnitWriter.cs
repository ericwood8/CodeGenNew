using CodeGenNew.Core.Sql;
using CodeGenNew.Core.Units;

namespace CodeGenNew.Core.Rust;

/// <summary> The Rust (axum, sqlx) counterpart of <see cref="UnitWriter"/> (<c>UnitTables</c>): the check of a pack level save and the route convert of the table. The words are <see cref="UnitWords"/>.
/// Quantities are worked out as 64 bit floats and rounded to four places. </summary>
public static class RustUnitWriter
{
    public sealed record Names(UnitShape Shape, RustTable Table, RustTable Unit, RustTable Item, DialectInfo Dialect, RustTable? Identifier);

    public static Names? For(UnitShape? shape, ProjectSettings project, DialectInfo dialect) =>
        shape is null ? null : new Names(shape, RustTable.Of(shape.Table, project), RustTable.Of(shape.UnitTable, project), RustTable.Of(shape.ItemTable, project), dialect, shape.Identifier is null ? null : RustTable.Of(shape.Identifier.Table, project));

    public sealed record LineNames(UnitLineShape Shape, RustTable Line, RustTable Pack, RustTable Item, DialectInfo Dialect, IReadOnlyList<RustTable> Hops);

    public static LineNames? LineFor(UnitLineShape? shape, ProjectSettings project, DialectInfo dialect) =>
        shape is null ? null : new LineNames(shape, RustTable.Of(shape.Table, project), RustTable.Of(shape.Pack.Table, project), RustTable.Of(shape.Pack.ItemTable, project), dialect, (shape.Via ?? []).Select(h => RustTable.Of(h.Target, project)).ToList());

    public const string LineCall = "    apply_unit_line(&pool, &mut row).await?;";

    private static string ToF64(RustField field, string value) => field.BaseType switch { "Decimal" => $"rust_decimal::prelude::ToPrimitive::to_f64({value}).unwrap_or(0.0)", "f64" => $"*{value}", "f32" => $"*{value} as f64", _ => $"*{value} as f64" };

    private static string FromF64(RustField field, string value) => field.BaseType switch
    {
        "Decimal" => $"rust_decimal::prelude::FromPrimitive::from_f64({value}).unwrap_or_default()",
        "f64" => value,
        "f32" => $"{value} as f32",
        _ => $"{value}.round() as {field.BaseType}",
    };

    public static string LineCode(LineNames n)
    {
        var s = n.Shape;
        var p = s.Pack;
        var d = n.Dialect;
        var entered = n.Line.FieldOf(s.Entered);
        var quantity = n.Line.FieldOf(s.Quantity);
        string itemDecl = "", itemBind = s.Via is null ? $"row.{n.Line.FieldOf(s.Item).Name}" : "";
        if (s.Via is { Count: > 0 } via)
        {
            string bigint = d.Dialect == SqlDialect.MySql ? "SIGNED" : "BIGINT";
            itemDecl = $"    let mut item_key: i64 = row.{n.Line.FieldOf(via[0].Fk).Name} as i64;\n";
            for (int i = 0; i < via.Count; i++)
            {
                string next = i == via.Count - 1 ? Q(d, s.Item) : Q(d, via[i + 1].Fk);
                itemDecl += $"    let mut builder = sqlx::QueryBuilder::<Db>::new(r#\"SELECT CAST({next} AS {bigint}) FROM {n.Hops[i].Table} WHERE {Q(d, via[i].TargetKey)} = \"#);\n"
                    + "    builder.push_bind(item_key);\n"
                    + "    let Some(found) = builder.build_query_as::<(i64,)>().fetch_optional(pool).await? else {\n"
                    + "        return Err(ApiError::Rejected(404, " + Text(UnitWords.UnknownType) + ", " + Text(UnitWords.UnknownTitle) + ", " + Text(UnitWords.Unknown) + ".to_string()));\n    };\n"
                    + "    item_key = found.0;\n";
            }
            itemBind = "item_key";
        }
        string clearRs = "", setPriceRs = "";
        if (s.PerUnit is not null && s.Price is not null)
        {
            var perUnit = n.Line.FieldOf(s.PerUnit);
            var price = n.Line.FieldOf(s.Price);
            string priceValue = price.BaseType switch { "Decimal" => $"rust_decimal::prelude::ToPrimitive::to_f64(&row.{price.Name}).unwrap_or(0.0)", "f32" => $"row.{price.Name} as f64", _ => $"row.{price.Name}" };
            string worked = $"(({priceValue}) * held * 10000.0).round() / 10000.0";
            clearRs = $"        row.{perUnit.Name} = None;\n";
            setPriceRs = $"    row.{perUnit.Name} = Some({FromF64(perUnit, $"({worked})")});\n";
        }
        string itemFractions = p.Fractions is null ? "" : """
    let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT §Q_FRACTIONS FROM §ITEMTABLE WHERE §Q_IK = "#);
    builder.push_bind(§ITEMBIND);
    if builder.build_query_as::<(bool,)>().fetch_optional(pool).await?.is_some_and(|found| !found.0) {
        allowed = false;
    }
""".Replace("\r\n", "\n") + "\n";
        return Fill("""
/// A line that names a unit and the quantity in it stores the quantity of the base unit.
async fn apply_unit_line(pool: &Pool, row: &mut §STRUCT) -> ApiResult<()> {
    let Some(unit) = row.§UNITF else {
§CLEARRS        return Ok(());
    };
    let Some(entered) = row.§ENTEREDF.as_ref().map(|value| §TOENTERED) else {
        return Err(ApiError::Rejected(400, §LN_TYPE, §LN_TITLE, §LN_TEXT.to_string()));
    };
§ITEMDECL
    let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT CAST(§Q_PQ AS §DBL) FROM §PACKTABLE WHERE §Q_PITEM = "#);
    builder.push_bind(§ITEMBIND);
    builder.push(r#" AND §Q_PUNIT = "#);
    builder.push_bind(unit);
    let held = builder.build_query_as::<(f64,)>().fetch_optional(pool).await?.map(|found| found.0).filter(|held| *held > 0.0);
    let Some(held) = held else {
        return Err(ApiError::Rejected(404, §UNK_TYPE, §UNK_TITLE, §UNK_TEXT.to_string()));
    };
    let stored = entered * held;
    let mut allowed = §FRACTIONAL;
§ITEMFRACTIONS    if (stored - stored.round()).abs() > 1e-9 && !allowed {
        return Err(ApiError::Rejected(400, §FR_TYPE, §FR_TITLE, §FR_TEXT.to_string()));
    }
    row.§QF = §FROMSTORED;
§SETPRICERS
    Ok(())
}
""".Replace("§ITEMFRACTIONS", itemFractions), d, ("§STRUCT", n.Line.Struct), ("§UNITF", n.Line.FieldOf(s.Unit).Name), ("§ENTEREDF", entered.Name), ("§TOENTERED", ToF64(entered, "value")),
            ("§Q_PQ", Q(d, p.Quantity)), ("§PACKTABLE", n.Pack.Table), ("§Q_PITEM", Q(d, p.Item)), ("§Q_PUNIT", Q(d, p.Unit)), ("§FRACTIONAL", s.Quantity.IsFractionalColumn ? "true" : "false"),
            ("§Q_FRACTIONS", p.Fractions is null ? "" : Q(d, p.Fractions)), ("§ITEMTABLE", n.Item.Table), ("§Q_IK", Q(d, p.ItemKey)), ("§QF", quantity.Name), ("§FROMSTORED", FromF64(quantity, "stored")),
            ("§CLEARRS", clearRs), ("§SETPRICERS", setPriceRs), ("§ITEMDECL", itemDecl), ("§ITEMBIND", itemBind));
    }

    public static string RouteLine(string route, string readLayer) => $"        .route(\"{route}/{UnitPlan.ConvertRoute}\", get(convert_units){readLayer})\n";

    public const string CreateLine = "    check_unit(&pool, None, &row).await?;";

    public const string UpdateLine = "    check_unit(&pool, Some(id), &row).await?;";

    private static string Text(string value) => "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    private static string Fill(string text, DialectInfo dialect, params (string Token, string Value)[] more)
    {
        var words = new (string, string)[]
        {
            ("§BIG", dialect.Dialect == SqlDialect.MySql ? "SIGNED" : "BIGINT"), ("§TXT", dialect.Dialect == SqlDialect.MySql ? "CHAR" : "TEXT"),
            ("§DBL", dialect.Dialect switch { SqlDialect.MySql => "DOUBLE", SqlDialect.PostgreSql => "DOUBLE PRECISION", _ => "REAL" }),
            ("§Q_TYPE", Text(UnitWords.QuantityType)), ("§Q_TITLE", Text(UnitWords.QuantityTitle)), ("§Q_TEXT", Text(UnitWords.Quantity)),
            ("§BQ_TYPE", Text(UnitWords.BaseQuantityType)), ("§BQ_TITLE", Text(UnitWords.BaseQuantityTitle)), ("§BQ_TEXT", Text(UnitWords.BaseQuantity)),
            ("§TAKEN_TYPE", Text(UnitWords.TakenType)), ("§TAKEN_TITLE", Text(UnitWords.TakenTitle)), ("§TAKEN_TEXT", Text(UnitWords.Taken)),
            ("§BT_TYPE", Text(UnitWords.BaseTakenType)), ("§BT_TITLE", Text(UnitWords.BaseTakenTitle)), ("§BT_TEXT", Text(UnitWords.BaseTaken)),
            ("§BAD_TYPE", Text(UnitWords.InvalidType)), ("§BAD_TITLE", Text(UnitWords.InvalidTitle)), ("§W_NEEDS", Text(UnitWords.NeedsConvert)),
            ("§UNK_TYPE", Text(UnitWords.UnknownType)), ("§UNK_TITLE", Text(UnitWords.UnknownTitle)), ("§UNK_TEXT", Text(UnitWords.Unknown)),
            ("§GT_TYPE", Text(UnitWords.GtinType)), ("§GT_TITLE", Text(UnitWords.GtinTitle)), ("§GT_TEXT", Text(UnitWords.Gtin)),
            ("§LN_TYPE", Text(UnitWords.LineType)), ("§LN_TITLE", Text(UnitWords.LineTitle)), ("§LN_TEXT", Text(UnitWords.Line)),
            ("§FR_TYPE", Text(UnitWords.FractionType)), ("§FR_TITLE", Text(UnitWords.FractionTitle)), ("§FR_TEXT", Text(UnitWords.Fraction)),
        };
        return TemplateText.FillAll(text.Replace("\r\n", "\n"), [.. more, .. words]);
    }

    private static string Q(DialectInfo dialect, ColumnModel column) => dialect.Quote(column.DbName);

    /// <summary> The quantity of a row as a 64 bit float, whichever type the dialect gives a decimal column. </summary>
    private static string Held(Names n)
    {
        string field = "row." + n.Table.FieldOf(n.Shape.Quantity).Name;
        return n.Table.FieldOf(n.Shape.Quantity).BaseType switch
        {
            "Decimal" => $"rust_decimal::prelude::ToPrimitive::to_f64(&{field}).unwrap_or(0.0)",
            "f64" => field,
            _ => $"{field} as f64",
        };
    }

    public static string Code(Names n)
    {
        var s = n.Shape;
        var d = n.Dialect;
        string baseField = s.Base is null ? "" : n.Table.FieldOf(s.Base).Name;
        string baseQuantity = s.Base is null ? "" : "    if row.§BASEF && held != 1.0 {\n        return Err(ApiError::Rejected(400, §BQ_TYPE, §BQ_TITLE, §BQ_TEXT.to_string()));\n    }\n";
        string baseTaken = s.Base is null ? "" : """
    if row.§BASEF {
        let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT §Q_KEY FROM §TABLE WHERE §Q_ITEM = "#);
        builder.push_bind(row.§ITEMF);
        builder.push(r#" AND §Q_BASE = "#);
        builder.push_bind(true);
        if builder.build_query_as::<(§KT,)>().fetch_all(pool).await?.into_iter().any(|found| Some(found.0) != row_id) {
            return Err(ApiError::Rejected(409, §BT_TYPE, §BT_TITLE, §BT_TEXT.to_string()));
        }
    }

""";
        string gtinCheck = "";
        if (s.Gtin is not null)
        {
            var gtinField = n.Table.FieldOf(s.Gtin);
            string value = gtinField.IsOption ? $"row.{gtinField.Name}.as_deref()" : $"Some(row.{gtinField.Name}.as_str())";
            string identifier = n.Identifier is null || s.Identifier is null ? "" : $$"""
        if !taken {
            let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT CAST({{Q(d, s.Identifier.Key)}} AS §BIG) FROM {{n.Identifier.Table}} WHERE {{Q(d, s.Identifier.Value)}} = "#);
            builder.push_bind(gtin.to_string());
            builder.push(r#" AND {{Q(d, s.Identifier.Item)}} <> "#);
            builder.push_bind(row.§ITEMF);
            taken = !builder.build_query_as::<(i64,)>().fetch_all(pool).await?.is_empty();
        }

""";
            gtinCheck = $$"""
    if let Some(gtin) = {{value}}.map(str::trim).filter(|text| !text.is_empty()) {
        let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT §Q_KEY FROM §TABLE WHERE {{Q(d, s.Gtin)}} = "#);
        builder.push_bind(gtin.to_string());
        builder.push(r#" AND §Q_ITEM <> "#);
        builder.push_bind(row.§ITEMF);
        let mut taken = !builder.build_query_as::<(§KT,)>().fetch_all(pool).await?.is_empty();
{{identifier}}        if taken {
            return Err(ApiError::Rejected(409, §GT_TYPE, §GT_TITLE, §GT_TEXT.to_string()));
        }
    }

""".Replace("\r\n", "\n");
        }
        string price = s.Price is null ? "    let (from_price, to_price): (Option<f64>, Option<f64>) = (None, None);\n" : $$"""
    let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT CAST({{Q(d, s.Price)}} AS §DBL) FROM §ITEMTABLE WHERE §Q_IK = "#);
    builder.push_bind(item);
    let base_price = builder.build_query_as::<(Option<f64>,)>().fetch_optional(&pool).await?.and_then(|found| found.0);
    let from_price = base_price.map(|price| (price * source.1 * 10000.0).round() / 10000.0);
    let to_price = base_price.map(|price| (price * target.1 * 10000.0).round() / 10000.0);

""".Replace("\r\n", "\n");
        string fraction = s.Fractions is null ? "" : """
    let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT §Q_FRACTIONS FROM §ITEMTABLE WHERE §Q_IK = "#);
    builder.push_bind(item);
    let fractions = builder.build_query_as::<(bool,)>().fetch_optional(&pool).await?;
    if fractions.is_some_and(|found| !found.0) && (result - result.round()).abs() > 1e-9 {
        return Err(ApiError::Rejected(400, §FR_TYPE, §FR_TITLE, §FR_TEXT.to_string()));
    }

""";
        return Fill("""
/// A unit holds more than zero of the base unit, the base unit holds exactly 1, an item has a unit once and one base unit.
async fn check_unit(pool: &Pool, row_id: Option<§KT>, row: &§STRUCT) -> ApiResult<()> {
    let held: f64 = §HELD;
    if held <= 0.0 {
        return Err(ApiError::Rejected(400, §Q_TYPE, §Q_TITLE, §Q_TEXT.to_string()));
    }
§BASEQUANTITY    let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT §Q_KEY FROM §TABLE WHERE §Q_ITEM = "#);
    builder.push_bind(row.§ITEMF);
    builder.push(r#" AND §Q_UNIT = "#);
    builder.push_bind(row.§UNITF);
    if builder.build_query_as::<(§KT,)>().fetch_all(pool).await?.into_iter().any(|found| Some(found.0) != row_id) {
        return Err(ApiError::Rejected(409, §TAKEN_TYPE, §TAKEN_TITLE, §TAKEN_TEXT.to_string()));
    }
§BASETAKEN§GTINCHECK    Ok(())
}

#[derive(serde::Deserialize)]
struct ConvertQuery {
    item: Option<§IT>,
    from: Option<String>,
    to: Option<String>,
    quantity: Option<f64>,
}

fn unit_quantity_text(value: f64) -> String {
    let text = format!("{:.4}", value);
    text.trim_end_matches('0').trim_end_matches('.').to_string()
}

/// A quantity of an item in one of its units, in another of its units.
async fn convert_units(State(pool): State<Pool>, axum::extract::Query(query): axum::extract::Query<ConvertQuery>) -> ApiResult<Json<serde_json::Value>> {
    let wanted = |text: Option<String>| text.map(|value| value.trim().to_lowercase()).filter(|value| !value.is_empty());
    let (Some(item), Some(from), Some(to), Some(quantity)) = (query.item, wanted(query.from), wanted(query.to), query.quantity) else {
        return Err(ApiError::Rejected(400, §BAD_TYPE, §BAD_TITLE, §W_NEEDS.to_string()));
    };
    let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT CAST(u.§Q_UC AS §TXT), CAST(p.§Q_Q AS §DBL) FROM §TABLE p JOIN §UNITTABLE u ON u.§Q_UK = p.§Q_UNIT WHERE p.§Q_ITEM = "#);
    builder.push_bind(item);
    builder.push(r#" AND LOWER(CAST(u.§Q_UC AS §TXT)) IN ("#);
    builder.push_bind(from.clone());
    builder.push(", ");
    builder.push_bind(to.clone());
    builder.push(")");
    let found = builder.build_query_as::<(String, f64)>().fetch_all(&pool).await?;
    let source = found.iter().find(|row| row.0.to_lowercase() == from);
    let target = found.iter().find(|row| row.0.to_lowercase() == to);
    let (Some(source), Some(target)) = (source, target) else {
        return Err(ApiError::Rejected(404, §UNK_TYPE, §UNK_TITLE, §UNK_TEXT.to_string()));
    };
    if target.1 <= 0.0 {
        return Err(ApiError::Rejected(404, §UNK_TYPE, §UNK_TITLE, §UNK_TEXT.to_string()));
    }
    let result = (quantity * source.1 / target.1 * 10000.0).round() / 10000.0;
§FRACTION§PRICE    let summary = format!("{} {} = {} {}", unit_quantity_text(quantity), source.0, unit_quantity_text(result), target.0);
    Ok(Json(serde_json::json!({ "item": item, "from": source.0, "to": target.0, "quantity": quantity, "result": result, "fromPrice": from_price, "toPrice": to_price, "summary": summary })))
}
""".Replace("§BASEQUANTITY", baseQuantity).Replace("§BASETAKEN", baseTaken).Replace("§GTINCHECK", gtinCheck).Replace("§PRICE", price).Replace("§FRACTION", fraction), d,
            ("§KT", n.Table.FieldOf(s.Key).BaseType), ("§STRUCT", n.Table.Struct), ("§TABLE", n.Table.Table), ("§UNITTABLE", n.Unit.Table), ("§ITEMTABLE", n.Item.Table), ("§HELD", Held(n)),
            ("§BASEF", baseField), ("§Q_KEY", Q(d, s.Key)), ("§Q_ITEM", Q(d, s.Item)), ("§Q_UNIT", Q(d, s.Unit)), ("§Q_Q", Q(d, s.Quantity)), ("§Q_UC", Q(d, s.UnitCode)), ("§Q_UK", Q(d, s.UnitKey)),
            ("§Q_BASE", s.Base is null ? "" : Q(d, s.Base)), ("§Q_FRACTIONS", s.Fractions is null ? "" : Q(d, s.Fractions)), ("§Q_IK", Q(d, s.ItemKey)), ("§ITEMF", n.Table.FieldOf(s.Item).Name),
            ("§UNITF", n.Table.FieldOf(s.Unit).Name), ("§IT", n.Item.FieldOf(s.ItemKey).BaseType));
    }
}
