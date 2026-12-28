using System.Text;
using CodeGenNew.Core.Quoting;
using CodeGenNew.Core.Rate;
using CodeGenNew.Core.Sql;

namespace CodeGenNew.Core.Rust;

/// <summary> The Rust (axum, sqlx) counterpart of <see cref="QuoteWriter"/> (<c>QuoteTables</c>, the seller side, and <c>RfqTables</c>, the buyer side). The quote table checks its writes and has the routes accept, revise and expire-due,
/// its line table checks its writes, and the request for quotation has the route compare. The words are <see cref="QuoteWords"/>. Every statement is plain SQL over casts to a few types, so one text serves the three databases;
/// quantities and prices are 64 bit floats and rounded to two places. </summary>
public static class RustQuoteWriter
{
    public enum Role { Quote, Line, Request }

    public sealed record Names(QuoteShape Shape, Role Role, RustTable Quote, RustTable Line, RustTable Order, RustTable OrderLine, RustTable Party, RustTable Item, RustTable? Request, RustTable? RequestLine, DialectInfo Dialect);

    public static Names? NamesFor(TableModel table, ProjectSettings project, DatabaseModel database)
    {
        var dialect = DialectInfo.For(table.Dialect);
        QuoteShape? shape = QuotePlan.ForQuote(table, project, database);
        var role = Role.Quote;
        if (shape is null && QuotePlan.ForLine(table, project, database) is { } line)
            (shape, role) = (line.Quote, Role.Line);
        if (shape is null && QuotePlan.ForRequest(table, project, database) is { } request)
            (shape, role) = (request.Quote, Role.Request);
        if (shape is null)
            return null;
        RustTable R(TableModel t) => RustTable.Of(t, project);
        return new Names(shape, role, R(shape.Table), R(shape.Line), R(shape.Order.Table), R(shape.Order.Line), R(shape.PartyTable), R(shape.ItemTable),
            shape.Request is null ? null : R(shape.Request.Table), shape.Request is null ? null : R(shape.Request.Line), dialect);
    }

    public static Names? NamesFor(TableModel table, ProjectSettings project) => RatePlan.Remembered(project) is { } database ? NamesFor(table, project, database) : null;

    private static string Text(string value) => "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    private static string Q(Names n, ColumnModel column) => n.Dialect.Quote(column.DbName);

    private static string Fill(Names n, string text, params (string Token, string Value)[] more)
    {
        var s = n.Shape;
        var d = n.Dialect;
        string big = d.Dialect == SqlDialect.MySql ? "SIGNED" : "BIGINT";
        string txt = d.Dialect == SqlDialect.MySql ? "CHAR" : "TEXT";
        string dbl = d.Dialect switch { SqlDialect.MySql => "DOUBLE", SqlDialect.PostgreSql => "DOUBLE PRECISION", _ => "REAL" };
        var tokens = new List<(string, string)>
        {
            ("§BIG", big), ("§TXT", txt), ("§DBL", dbl),
            ("§QUOTE", n.Quote.Table), ("§LINE", n.Line.Table), ("§ORDERLINE", n.OrderLine.Table), ("§ORDER", n.Order.Table),
            ("§Q_KEY", Q(n, s.Key)), ("§Q_STATUS", Q(n, s.Status)), ("§Q_PARTY", Q(n, s.Party)), ("§Q_REVISION", Q(n, s.Revision)),
            ("§L_KEY", Q(n, s.LineKey)), ("§L_QUOTE", Q(n, s.LineQuote)), ("§L_PRICE", Q(n, s.LinePrice)),
            ("§KEYT", n.Quote.Key.BaseType), ("§LKEYT", n.Line.Key.BaseType),
            ("§RULE_TYPE", Text(QuoteWords.RuleType)), ("§RULE_TITLE", Text(QuoteWords.RuleTitle)),
            ("§W_FROZEN", Text(QuoteWords.Frozen)), ("§W_BYACTION", Text(QuoteWords.StatusByAction)), ("§W_NOTOPEN", Text(QuoteWords.NotOpen)), ("§W_EXPIRED", Text(QuoteWords.Expired)),
            ("§W_NOLINES", Text(QuoteWords.NoLines)), ("§W_NOCUSTOMER", Text(QuoteWords.NoCustomer)), ("§W_REQUESTCLOSED", Text(QuoteWords.RequestClosed)), ("§W_NOTREVISABLE", Text(QuoteWords.NotRevisable)),
            ("§DRAFT", QuotePlan.Draft), ("§SUBMITTED", QuotePlan.Submitted), ("§ACCEPTED", QuotePlan.Accepted), ("§REJECTED", QuotePlan.Rejected), ("§EXPIRED", QuotePlan.Expired), ("§SUPERSEDED", QuotePlan.Superseded),
        };
        return TemplateText.FillAll(text.Replace("\r\n", "\n"), [.. more, .. tokens]);
    }

    private const string Common = """
fn quote_rule(message: &str) -> ApiError {
    ApiError::Rejected(409, §RULE_TYPE, §RULE_TITLE, message.to_string())
}

fn quote_word(status: &str) -> String {
    status.trim().to_lowercase()
}

fn quote_frozen(status: &str) -> bool {
    matches!(quote_word(status).as_str(), "§ACCEPTED" | "§SUPERSEDED")
}

""";

    private const string CheckQuote = """
/// A write to a quote that is accepted or superseded is refused, and neither status is set by hand.
async fn check_quote(pool: &Pool, id: Option<§KEYT>, status: Option<&str>) -> ApiResult<()> {
    let mut was = String::new();
    if let Some(id) = id {
        let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT CAST(§Q_STATUS AS §TXT) FROM §QUOTE WHERE §Q_KEY = "#);
        builder.push_bind(id);
        if let Some(found) = builder.build_query_as::<(String,)>().fetch_optional(pool).await? {
            was = quote_word(&found.0);
        }
    }
    if quote_frozen(&was) {
        return Err(quote_rule(§W_FROZEN));
    }
    if let Some(status) = status {
        if quote_word(status) != was && quote_frozen(status) {
            return Err(quote_rule(§W_BYACTION));
        }
    }
    Ok(())
}

""";

    private const string CheckLine = """
/// A write to a line of a quote that is accepted or superseded is refused.
async fn check_quote_line(pool: &Pool, id: Option<§LKEYT>, quote: Option<§KEYT>) -> ApiResult<()> {
    let mut quotes: Vec<i64> = quote.into_iter().map(|key| key as i64).collect();
    if let Some(id) = id {
        let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT CAST(§L_QUOTE AS §BIG) FROM §LINE WHERE §L_KEY = "#);
        builder.push_bind(id);
        if let Some(found) = builder.build_query_as::<(i64,)>().fetch_optional(pool).await? {
            quotes.push(found.0);
        }
    }
    for key in quotes {
        let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT CAST(§Q_STATUS AS §TXT) FROM §QUOTE WHERE §Q_KEY = "#);
        builder.push_bind(key);
        if builder.build_query_as::<(String,)>().fetch_optional(pool).await?.is_some_and(|found| quote_frozen(&found.0)) {
            return Err(quote_rule(§W_FROZEN));
        }
    }
    Ok(())
}

""";

    /// <summary> The calls the create, update and delete of the table make before a row is written. </summary>
    public static string CreateLine(Names n) => n.Role switch
    {
        Role.Quote => $"    check_quote(&pool, None, Some(&row.{n.Quote.FieldOf(n.Shape.Status).Name})).await?;",
        Role.Line => $"    check_quote_line(&pool, None, Some(row.{n.Line.FieldOf(n.Shape.LineQuote).Name})).await?;",
        _ => "",
    };

    public static string UpdateLine(Names n) => n.Role switch
    {
        Role.Quote => $"    check_quote(&pool, Some(id), Some(&row.{n.Quote.FieldOf(n.Shape.Status).Name})).await?;",
        Role.Line => $"    check_quote_line(&pool, Some(id), Some(row.{n.Line.FieldOf(n.Shape.LineQuote).Name})).await?;",
        _ => "",
    };

    public static string DeleteLine(Names n) => n.Role switch
    {
        Role.Quote => "    check_quote(&pool, Some(id), None).await?;",
        Role.Line => "    check_quote_line(&pool, Some(id), None).await?;",
        _ => "",
    };

    public static bool Writes(Names n) => n.Role != Role.Request;

    public static string RouteLines(Names n, string route, string readLayer, string writeLayer) => n.Role switch
    {
        Role.Quote => $"        .route(\"{route}/{{id}}/{QuotePlan.AcceptRoute}\", post(accept_quote){writeLayer})\n"
            + $"        .route(\"{route}/{{id}}/{QuotePlan.ReviseRoute}\", post(revise_quote){writeLayer})\n"
            + $"        .route(\"{route}/{QuotePlan.ExpireRoute}\", post(expire_quotes){writeLayer})\n",
        Role.Request => $"        .route(\"{route}/{{id}}/{QuotePlan.CompareRoute}\", get(compare_quotations){readLayer})\n",
        _ => "",
    };

    public static string Code(Names n)
    {
        if (n.Role == Role.Request)
            return Compare(n);
        if (n.Role == Role.Line)
            return Fill(n, Common + CheckLine);
        return Fill(n, Common + CheckQuote) + Actions(n);
    }

    // the one place that makes the statements of the actions, so the three databases read the same text
    private static string Actions(Names n)
    {
        var s = n.Shape;
        var d = n.Dialect;
        bool mySql = d.Dialect == SqlDialect.MySql;
        string C(ColumnModel c) => Q(n, c);
        string key = n.Quote.Key.BaseType;
        string orderKeyC = C(s.Order.Key);
        string insertedKey(string keyColumn, string executor) => mySql
            ? $"    let new_key = builder.build().execute({executor}).await?.last_insert_id() as i64;\n"
            : $"    builder.push(r#\" RETURNING CAST({keyColumn} AS BIGINT)\"#);\n    let new_key = builder.build_query_scalar::<i64>().fetch_one({executor}).await?;\n";

        // the lines to put on the order: seller lines name their item and quantity, buyer lines the request line that does
        string lineSql = s.Buyer
            ? $"SELECT CAST(r.{C(s.Request!.LineItem)} AS BIGINT), CAST(r.{C(s.Request.LineQuantity)} AS §DBL), CAST(l.§L_PRICE AS §DBL) FROM §LINE AS l JOIN {n.RequestLine!.Table} AS r ON r.{C(s.Request.LineKey)} = l.{C(s.LineRequest!)} WHERE l.§L_QUOTE = "
            : $"SELECT CAST(l.{C(s.LineItem!)} AS BIGINT), CAST(l.{C(s.LineQuantity!)} AS §DBL), CAST(l.§L_PRICE AS §DBL) FROM §LINE AS l WHERE l.§L_QUOTE = ";
        const string lineOrder = " ORDER BY l.§L_KEY";

        string requestSelect = s.Request is null ? "" : $", CAST({C(s.Request.Link)} AS BIGINT)";
        string requestType = s.Request is null ? "" : ", Option<i64>";
        string requestCheck = s.Request is null ? "" : $$"""
    if let Some(request) = head.4 {
        let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT CAST({{C(s.Request.Status)}} AS §TXT) FROM {{n.Request!.Table}} WHERE {{C(s.Request.Key)}} = "#);
        builder.push_bind(request);
        if builder.build_query_as::<(String,)>().fetch_optional(&mut *tx).await?.is_some_and(|found| matches!(quote_word(&found.0).as_str(), "{{QuotePlan.RequestClosed}}" | "{{QuotePlan.RequestCancelled}}")) {
            return Err(quote_rule(§W_REQUESTCLOSED));
        }
    }

""";
        string requestClose = s.Request is null ? "" : $$"""
    // the others that were still open are turned down and the request is closed
    if let Some(request) = head.4 {
        let mut builder = sqlx::QueryBuilder::<Db>::new(r#"UPDATE §QUOTE SET §Q_STATUS = '§REJECTED' WHERE {{C(s.Request.Link)}} = "#);
        builder.push_bind(request);
        builder.push(r#" AND §Q_KEY <> "#);
        builder.push_bind(id);
        builder.push(r#" AND LOWER(§Q_STATUS) IN ('§DRAFT', '§SUBMITTED')"#);
        builder.build().execute(&mut *tx).await?;
        let mut builder = sqlx::QueryBuilder::<Db>::new(r#"UPDATE {{n.Request!.Table}} SET {{C(s.Request.Status)}} = '{{QuotePlan.RequestClosed}}' WHERE {{C(s.Request.Key)}} = "#);
        builder.push_bind(request);
        builder.push(r#" AND LOWER({{C(s.Request.Status)}}) NOT IN ('{{QuotePlan.RequestClosed}}', '{{QuotePlan.RequestCancelled}}')"#);
        builder.build().execute(&mut *tx).await?;
    }
""";

        // the order row and its lines: the columns the database gives a default are left out, the columns of the item of the same name are selected from it
        var cols = new List<string> { C(s.Order.Party) };
        var sel = new List<string> { $"q.{C(s.Party)}" };
        var binds = new List<string>();
        if (s.Order.Status is not null && s.Order.PlacedStatus is not null)
        {
            cols.Add(C(s.Order.Status));
            sel.Add($"'{s.Order.PlacedStatus.Replace("'", "''")}'");
        }
        if (s.Order.Currency is not null && s.Currency is not null)
        {
            cols.Add(C(s.Order.Currency));
            sel.Add($"q.{C(s.Currency)}");
        }
        if (s.Order.Total is not null)
        {
            cols.Add(C(s.Order.Total));
            sel.Add("§BINDPLACE");
            binds.Add("total");
        }
        if (s.Order.PlacedOn is not null)
        {
            cols.Add(C(s.Order.PlacedOn));
            sel.Add("§BINDPLACE");
            binds.Add("now");
        }
        string orderInsert = $"""INSERT INTO §ORDER ({string.Join(", ", cols)}) SELECT {string.Join(", ", sel)} FROM §QUOTE AS q WHERE q.§Q_KEY = """;
        var orderBuilder = new StringBuilder();
        // the statement is pushed in parts so a bound value sits where it belongs
        var parts = orderInsert.Split("§BINDPLACE");
        orderBuilder.Append($"    let mut builder = sqlx::QueryBuilder::<Db>::new(r#\"{parts[0]}\"#);\n");
        for (int i = 0; i < binds.Count; i++)
        {
            orderBuilder.Append($"    builder.push_bind({binds[i]});\n");
            orderBuilder.Append($"    builder.push(r#\"{parts[i + 1]}\"#);\n");
        }
        if (binds.Count == 0)
            orderBuilder.Clear().Append($"    let mut builder = sqlx::QueryBuilder::<Db>::new(r#\"{parts[0]}\"#);\n");
        // the WHERE of the last part ends the statement with the quote's key
        orderBuilder.Append("    builder.push_bind(id);\n");

        var lineCols = new List<string> { C(s.Order.LineOrder), C(s.Order.LineItem), C(s.Order.LineQuantity), C(s.Order.LinePrice) };
        var lineSel = new List<string> { "§BIND", "§BIND", "§BIND", "§BIND" };
        if (s.Order.LineTotal is not null)
        {
            lineCols.Add(C(s.Order.LineTotal));
            lineSel.Add("§BIND");
        }
        foreach (var copy in s.Order.Copies)
        {
            lineCols.Add(C(copy.Target));
            lineSel.Add($"i.{C(copy.Source)}");
        }
        string quantityBind = s.Order.LineQuantity.IsIntegerColumn ? "quantity.round() as i64" : "quantity";
        string lineInsert = $"INSERT INTO §ORDERLINE ({string.Join(", ", lineCols)}) SELECT {string.Join(", ", lineSel)} FROM {n.Item.Table} AS i WHERE i.{C(s.ItemKey)} = ";
        var lineBuilder = new StringBuilder();
        var binders = new List<string> { "new_key", "item", quantityBind, "price" };
        if (s.Order.LineTotal is not null)
            binders.Add("(quantity * price * 100.0).round() / 100.0");
        var lineParts = lineInsert.Split("§BIND");
        lineBuilder.Append($"        let mut builder = sqlx::QueryBuilder::<Db>::new(r#\"{lineParts[0]}\"#);\n");
        for (int i = 0; i < binders.Count; i++)
        {
            lineBuilder.Append($"        builder.push_bind({binders[i]});\n");
            lineBuilder.Append($"        builder.push(r#\"{lineParts[i + 1]}\"#);\n");
        }
        lineBuilder.Append("        builder.push_bind(item);\n");
        lineBuilder.Append("        builder.build().execute(&mut *tx).await?;\n");

        string partyGuard = s.PartyOptional ? "    if head.1.is_none() {\n        return Err(quote_rule(§W_NOCUSTOMER));\n    }\n" : "";
        string valid = s.ValidUntil is null ? "" : $$"""
    if head.3.as_deref().is_some_and(|valid| valid.get(..10).unwrap_or(valid) < today.to_string().as_str()) {
        return Err(quote_rule(§W_EXPIRED));
    }
""";
        string validSelect = s.ValidUntil is null ? ", CAST(NULL AS §TXT)" : $", CAST({C(s.ValidUntil)} AS §TXT)";
        string acceptedStamp = s.AcceptedOn is null ? "" : $", {C(s.AcceptedOn)} = ";
        string stampBind = s.AcceptedOn is null ? "" : "    builder.push_bind(today);\n";
        string linkOrder = s.OrderLink is null ? "" : $$"""
    let mut builder = sqlx::QueryBuilder::<Db>::new(r#"UPDATE §QUOTE SET {{C(s.OrderLink)}} = "#);
    builder.push_bind(order_key);
    builder.push(r#" WHERE §Q_KEY = "#);
    builder.push_bind(id);
    builder.build().execute(&mut *tx).await?;
""";

        // the next revision copies every column of the earlier one but the key, and says which it follows
        var overridden = new[] { s.Key, s.Revision, s.Status, s.AcceptedOn, s.OrderLink, s.Previous }.OfType<ColumnModel>().Select(c => c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var copied = n.Quote.Fields.Where(f => !f.Column.IsPrimaryKey && !f.Column.IsComputed && !f.Column.IsIdentity && !overridden.Contains(f.Column.Name)).Select(f => f.Column).ToList();
        var headCols = new List<string>();
        var headSel = new List<string>();
        foreach (var c in copied) { headCols.Add(C(c)); headSel.Add($"src.{C(c)}"); }
        if (s.Previous is not null) { headCols.Add(C(s.Previous)); headSel.Add($"src.§Q_KEY"); }
        headCols.Add("§Q_REVISION"); headSel.Add("src.§Q_REVISION + 1");
        headCols.Add("§Q_STATUS"); headSel.Add("'§DRAFT'");
        string headInsert = $"INSERT INTO §QUOTE ({string.Join(", ", headCols)}) SELECT {string.Join(", ", headSel)} FROM §QUOTE AS src WHERE src.§Q_KEY = ";
        var copiedLines = n.Line.Fields.Where(f => !f.Column.IsPrimaryKey && !f.Column.IsComputed && !f.Column.IsIdentity && !new[] { s.LineKey, s.LineQuote }.Any(o => o.Name.EqualsIgnoreCase(f.Column.Name))).Select(f => f.Column).ToList();
        string lineCopyInsert = $"INSERT INTO §LINE (§L_QUOTE{string.Concat(copiedLines.Select(c => ", " + C(c)))}) SELECT "; // the new key is bound next
        string lineCopyTail = $"{string.Concat(copiedLines.Select(c => ", src." + C(c)))} FROM §LINE AS src WHERE src.§L_QUOTE = ";
        string expire = s.ValidUntil is null ? "    Ok(Json(serde_json::json!({ \"expired\": 0 })))" : $$"""
    let today = chrono::Local::now().date_naive();
    let mut builder = sqlx::QueryBuilder::<Db>::new(r#"UPDATE §QUOTE SET §Q_STATUS = '§EXPIRED' WHERE LOWER(§Q_STATUS) IN ('§DRAFT', '§SUBMITTED') AND {{C(s.ValidUntil)}} < "#);
    builder.push_bind(today);
    let expired = builder.build().execute(&pool).await?.rows_affected();
    Ok(Json(serde_json::json!({ "expired": expired })))
""";

        string placedNow = s.Order.PlacedOn?.IsUtcMoment == true ? "chrono::Utc::now().naive_utc()" : "chrono::Local::now().naive_local()";
        return Fill(n, $$""""
/// Turns a draft or submitted quote that has not expired into an order and its lines, in one transaction.
async fn accept_quote(State(pool): State<Pool>, Path(id): Path<§KEYT>) -> ApiResult<Json<serde_json::Value>> {
    let today = chrono::Local::now().date_naive();
    let now = {{placedNow}};
    let mut tx = pool.begin().await?;
    let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT CAST(§Q_STATUS AS §TXT), CAST(§Q_PARTY AS §BIG), CAST({{(s.Currency is null ? "NULL" : C(s.Currency))}} AS §TXT){{validSelect}}{{requestSelect}} FROM §QUOTE WHERE §Q_KEY = "#);
    builder.push_bind(id);
    let Some(head) = builder.build_query_as::<(String, Option<i64>, Option<String>, Option<String>{{requestType}})>().fetch_optional(&mut *tx).await? else {
        return Err(ApiError::NotFound);
    };
    if !matches!(quote_word(&head.0).as_str(), "§DRAFT" | "§SUBMITTED") {
        return Err(quote_rule(§W_NOTOPEN));
    }
{{partyGuard}}{{valid}}
{{requestCheck}}    let mut builder = sqlx::QueryBuilder::<Db>::new(r#"{{lineSql}}"#);
    builder.push_bind(id);
    builder.push(r#"{{lineOrder}}"#);
    let rows = builder.build_query_as::<(i64, f64, f64)>().fetch_all(&mut *tx).await?;
    if rows.is_empty() {
        return Err(quote_rule(§W_NOLINES));
    }
    // only a quote that is still open is taken, so two accepts make one order
    let mut builder = sqlx::QueryBuilder::<Db>::new(r#"UPDATE §QUOTE SET §Q_STATUS = '§ACCEPTED'{{acceptedStamp}}"#);
{{stampBind}}    builder.push(r#" WHERE §Q_KEY = "#);
    builder.push_bind(id);
    builder.push(r#" AND LOWER(§Q_STATUS) IN ('§DRAFT', '§SUBMITTED')"#);
    if builder.build().execute(&mut *tx).await?.rows_affected() == 0 {
        return Err(quote_rule(§W_NOTOPEN));
    }
    let total = (rows.iter().map(|(_, quantity, price)| quantity * price).sum::<f64>() * 100.0).round() / 100.0;
{{orderBuilder}}{{insertedKey(orderKeyC, "&mut *tx")}}    let order_key = new_key;
    for (item, quantity, price) in rows {
{{lineBuilder}}    }
{{linkOrder}}{{requestClose}}    tx.commit().await?;
    Ok(Json(serde_json::json!({ "quote": id, "order": order_key, "status": "§ACCEPTED" })))
}

/// Copies a quote that is not accepted or superseded into the next revision, a draft with the same lines, and retires the earlier one.
async fn revise_quote(State(pool): State<Pool>, Path(id): Path<§KEYT>) -> ApiResult<(StatusCode, Json<serde_json::Value>)> {
    let mut tx = pool.begin().await?;
    let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT CAST(§Q_STATUS AS §TXT) FROM §QUOTE WHERE §Q_KEY = "#);
    builder.push_bind(id);
    let Some(old) = builder.build_query_as::<(String,)>().fetch_optional(&mut *tx).await? else {
        return Err(ApiError::NotFound);
    };
    if quote_frozen(&old.0) {
        return Err(quote_rule(§W_NOTREVISABLE));
    }
    let mut builder = sqlx::QueryBuilder::<Db>::new(r#"UPDATE §QUOTE SET §Q_STATUS = '§SUPERSEDED' WHERE §Q_KEY = "#);
    builder.push_bind(id);
    builder.push(r#" AND LOWER(§Q_STATUS) NOT IN ('§ACCEPTED', '§SUPERSEDED')"#);
    if builder.build().execute(&mut *tx).await?.rows_affected() == 0 {
        return Err(quote_rule(§W_NOTREVISABLE));
    }
    let mut builder = sqlx::QueryBuilder::<Db>::new(r#"{{headInsert}}"#);
    builder.push_bind(id);
{{insertedKey(C(s.Key), "&mut *tx")}}    let mut builder = sqlx::QueryBuilder::<Db>::new(r#"{{lineCopyInsert}}"#);
    builder.push_bind(new_key);
    builder.push(r#"{{lineCopyTail}}"#);
    builder.push_bind(id);
    builder.build().execute(&mut *tx).await?;
    let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT CAST(§Q_REVISION AS §BIG) FROM §QUOTE WHERE §Q_KEY = "#);
    builder.push_bind(new_key);
    let revision = builder.build_query_scalar::<i64>().fetch_one(&mut *tx).await?;
    tx.commit().await?;
    Ok((StatusCode::CREATED, Json(serde_json::json!({ "previous": id, "quote": new_key, "revision": revision }))))
}

/// Marks every draft or submitted quote whose validity date has passed as expired; the answer is how many.
async fn expire_quotes(State(pool): State<Pool>) -> ApiResult<Json<serde_json::Value>> {
{{expire}}
}

"""");
    }

    /// <summary> The compare of a request for quotation: what each quotation offers for each line, each total and the cheapest. </summary>
    private static string Compare(Names n)
    {
        var s = n.Shape;
        var r = s.Request!;
        string C(ColumnModel c) => Q(n, c);
        string description = r.ItemDescription is null ? "CAST(NULL AS §TXT)" : $"CAST(i.{C(r.ItemDescription)} AS §TXT)";
        string supplier = s.PartyName is null ? "CAST(NULL AS §TXT)" : $"CAST(p.{C(s.PartyName)} AS §TXT)";
        string valid = s.ValidUntil is null ? "CAST(NULL AS §TXT)" : $"CAST(q.{C(s.ValidUntil)} AS §TXT)";
        string title = r.Title is null ? "CAST(NULL AS §TXT)" : $"CAST({C(r.Title)} AS §TXT)";
        return Fill(n, $$""""
/// The quotations of a request for quotation side by side: what each offers for each line, each total and the cheapest.
async fn compare_quotations(State(pool): State<Pool>, Path(id): Path<{{n.Request!.Key.BaseType}}>) -> ApiResult<Json<serde_json::Value>> {
    let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT CAST({{C(r.Status)}} AS §TXT), {{title}} FROM {{n.Request!.Table}} WHERE {{C(r.Key)}} = "#);
    builder.push_bind(id);
    let Some(head) = builder.build_query_as::<(String, Option<String>)>().fetch_optional(&pool).await? else {
        return Err(ApiError::NotFound);
    };
    let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT CAST(l.{{C(r.LineKey)}} AS §BIG), CAST(l.{{C(r.LineItem)}} AS §BIG), {{description}}, CAST(l.{{C(r.LineQuantity)}} AS §DBL) FROM {{n.RequestLine!.Table}} AS l JOIN {{n.Item.Table}} AS i ON i.{{C(s.ItemKey)}} = l.{{C(r.LineItem)}} WHERE l.{{C(r.LineRequest)}} = "#);
    builder.push_bind(id);
    builder.push(r#" ORDER BY l.{{C(r.LineKey)}}"#);
    let wanted = builder.build_query_as::<(i64, i64, Option<String>, f64)>().fetch_all(&pool).await?;
    let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT CAST(q.§Q_KEY AS §BIG), CAST(q.§Q_PARTY AS §BIG), {{supplier}}, CAST(q.§Q_REVISION AS §BIG), CAST(q.§Q_STATUS AS §TXT), {{valid}} FROM §QUOTE AS q JOIN {{n.Party.Table}} AS p ON p.{{C(s.PartyKey)}} = q.§Q_PARTY WHERE q.{{C(r.Link)}} = "#);
    builder.push_bind(id);
    builder.push(r#" AND LOWER(q.§Q_STATUS) IN ('§DRAFT', '§SUBMITTED', '§ACCEPTED') ORDER BY q.§Q_KEY"#);
    let offers = builder.build_query_as::<(i64, i64, Option<String>, i64, String, Option<String>)>().fetch_all(&pool).await?;
    let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT CAST(l.§L_QUOTE AS §BIG), CAST(l.{{C(s.LineRequest!)}} AS §BIG), CAST(l.§L_PRICE AS §DBL) FROM §LINE AS l WHERE l.§L_QUOTE IN (SELECT §Q_KEY FROM §QUOTE WHERE {{C(r.Link)}} = "#);
    builder.push_bind(id);
    builder.push(")");
    let prices = builder.build_query_as::<(i64, i64, f64)>().fetch_all(&pool).await?;
    let price_of = |quote: i64, line: i64| prices.iter().find(|p| p.0 == quote && p.1 == line).map(|p| p.2);
    let round = |value: f64| (value * 100.0).round() / 100.0;
    let quotations: Vec<serde_json::Value> = offers.iter().map(|(quote, supplier, name, revision, status, valid)| {
        let complete = !wanted.is_empty() && wanted.iter().all(|w| price_of(*quote, w.0).is_some());
        let total = complete.then(|| round(wanted.iter().map(|w| w.3 * price_of(*quote, w.0).unwrap_or(0.0)).sum::<f64>()));
        serde_json::json!({ "quotation": quote, "supplier": supplier, "supplierName": name, "revision": revision, "status": status.trim(), "validUntil": valid.as_deref().map(|v| v.get(..10).unwrap_or(v)), "complete": complete, "total": total })
    }).collect();
    let mut complete: Vec<(f64, i64)> = quotations.iter().filter(|q| q["complete"] == true).map(|q| (q["total"].as_f64().unwrap_or(0.0), q["quotation"].as_i64().unwrap_or(0))).collect();
    complete.sort_by(|a, b| a.partial_cmp(b).unwrap_or(std::cmp::Ordering::Equal));
    let lines: Vec<serde_json::Value> = wanted.iter().map(|(line, item, description, quantity)| {
        let mut priced: Vec<(f64, i64, serde_json::Value)> = offers.iter().filter_map(|(quote, supplier, name, ..)| price_of(*quote, *line).map(|price| {
            (price, *quote, serde_json::json!({ "quotation": quote, "supplier": supplier, "supplierName": name, "price": price, "total": round(price * quantity) }))
        })).collect();
        priced.sort_by(|a, b| (a.0, a.1).partial_cmp(&(b.0, b.1)).unwrap_or(std::cmp::Ordering::Equal));
        let cheapest = priced.first().map(|p| p.1);
        serde_json::json!({ "line": line, "item": item, "description": description, "quantity": quantity, "offers": priced.into_iter().map(|p| p.2).collect::<Vec<_>>(), "cheapest": cheapest })
    }).collect();
    Ok(Json(serde_json::json!({ "request": id, "status": head.0.trim(), "title": head.1, "lines": lines, "quotations": quotations, "best": complete.first().map(|c| c.1) })))
}

"""");
    }
}
