using CodeGenNew.Core.Rust;
using CodeGenNew.Core.Sql;

namespace CodeGenNew.Core.Cart;

/// <summary> The Rust counterpart of <see cref="AccessRequestWriter"/>: the access request routes and the credit application download, in the cart routes module. </summary>
public static class RustAccessRequest
{
    public const string Router = "apply_router";

    public static string Code(AccessRequestShape? a, CreditApplicationShape? credit, DatabaseModel database, ProjectSettings project)
    {
        var di = DialectInfo.For(database.Dialect);
        string Q(ColumnModel c) => di.Quote(c.DbName);
        string Raw(string sql) => RustTable.Raw(sql);
        bool mySql = database.Dialect == SqlDialect.MySql;
        string big = mySql ? "SIGNED" : "BIGINT", text = mySql ? "CHAR" : "TEXT";
        string code = "";

        if (a is not null)
        {
            var applicant = RustTable.Of(a.Table, project);
            var user = RustTable.Of(a.User.Table, project);
            var buyer = RustTable.Of(a.BuyerTable, project);
            var boxes = a.Boxes;
            string Var(AccessRequestField b) => "box_" + b.Column.Name.ToLowerInvariant();
            string reads = string.Concat(boxes.Select(b => $"    let {Var(b)} = read(\"{b.Json}\");\n"));
            string missing = string.Join(" || ", boxes.Where(b => b.Required).Select(b => $"{Var(b)}.is_none()"));
            string lengths = string.Concat(boxes.Where(b => b.Max > 0).Select(b => $"    if {Var(b)}.as_ref().is_some_and(|v| v.chars().count() > {b.Max}) {{\n        return Err(ApiError::Rejected(400, \"{AccessRequestWords.InvalidType}\", \"{AccessRequestWords.InvalidTitle}\", \"{AccessRequestWords.TooLong(b.Label, b.Max)}\".into()));\n    }}\n"));
            var insertColumns = boxes.Select(b => Q(b.Column)).Append(Q(a.Status));
            var insertValues = boxes.Select(b => $"{Var(b)}.clone()").Append($"\"{AccessRequestWords.Pending}\"");
            string applicantInsert = Insert(applicant.Table, insertColumns, insertValues, Q(a.Key), "&pool", "    ", mySql, big, "_made");

            string Cast(ColumnModel c) => $"CAST({Q(c)} AS {text})";
            string selectApplicant = $"SELECT {Cast(a.Status)}, {Cast(a.Name)}, {Cast(a.Email)} FROM {applicant.Table} WHERE {Q(a.Key)} = ";
            string setStatus = $"UPDATE {applicant.Table} SET {Q(a.Status)} = ";
            string whereKey = $" WHERE {Q(a.Key)} = ";
            string taken = $"SELECT COUNT(*) FROM {user.Table} WHERE LOWER({Q(a.User.UserName)}) = ";

            var buyerColumns = new List<string>();
            var buyerValues = new List<string>();
            if (a.BuyerName is not null)
            {
                buyerColumns.Add(Q(a.BuyerName));
                buyerValues.Add("name.clone()");
            }
            if (a.BuyerEmail is not null)
            {
                buyerColumns.Add(Q(a.BuyerEmail));
                buyerValues.Add("email.clone()");
            }
            var userColumns = new List<string> { Q(a.User.UserName), Q(a.User.PasswordHash) };
            var userValues = new List<string> { "login.clone()", $"\"{AccessRequestWords.NoPassword}\"" };
            if (a.UserBuyer is not null)
            {
                userColumns.Add(Q(a.UserBuyer));
                userValues.Add($"customer as {user.FieldOf(a.UserBuyer).BaseType}");
            }
            string buyerInsert = Insert(buyer.Table, buyerColumns, buyerValues, Q(a.BuyerKey), "&mut *transaction", "    ", mySql, big, "customer");
            string userInsert = Insert(user.Table, userColumns, userValues, Q(a.UserKey), "&mut *transaction", "    ", mySql, big, "person");

            string tokenCode = "";
            string tokenValue = "None::<String>";
            if (a.Link is { } link)
            {
                var t = link.Token;
                var table = RustTable.Of(t.Table, project);
                string Bare(string type) => type.StartsWith("Option<", StringComparison.Ordinal) ? type["Option<".Length..^1] : type;
                string now = Bare(table.FieldOf(t.Expiry).Type) switch
                {
                    var type when type.Contains("Utc") => "chrono::Utc::now()",
                    var type when type.Contains("FixedOffset") => "chrono::Local::now().fixed_offset()",
                    _ => "chrono::Local::now().naive_local()"
                };
                var columns = new List<string> { Q(t.Hash), Q(t.Expiry), Q(t.Person!) };
                var values = new List<string> { "hashed(&secret)", $"{now} + chrono::Duration::days({AccessRequestWords.LinkDays})", $"person as {table.FieldOf(t.Person!).BaseType}" };
                foreach (var end in t.Ends.Where(e => e.IsBooleanColumn))
                {
                    columns.Add(Q(end));
                    values.Add("false");
                }
                tokenCode = "    let secret = format!(\"{}{}\", uuid::Uuid::new_v4().simple(), uuid::Uuid::new_v4().simple());\n"
                    + Insert(table.Table, columns, values, Q(t.Key), "&mut *transaction", "    ", mySql, big, "_link");
                tokenValue = "Some(secret)";
            }

            code += $$"""

/// One address sends at most {{project.CartVisitorPerMinute}} access requests a minute (CartVisitorPerMinute); the count is of this process.
async fn limit_apply(request: axum::extract::Request, next: axum::middleware::Next) -> ApiResult<axum::response::Response> {
    static APPLIES: std::sync::LazyLock<std::sync::Mutex<std::collections::HashMap<String, (u64, u32)>>> = std::sync::LazyLock::new(Default::default);
    let address = request.extensions().get::<axum::extract::ConnectInfo<std::net::SocketAddr>>().map(|info| info.0.ip().to_string()).unwrap_or_default();
    let minute = std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).map(|time| time.as_secs() / 60).unwrap_or_default();
    let count = {
        let mut applies = APPLIES.lock().unwrap_or_else(std::sync::PoisonError::into_inner);
        if applies.len() > 10000 {
            applies.clear();
        }
        let seen = applies.entry(address).or_insert((minute, 0));
        *seen = if seen.0 == minute { (minute, seen.1 + 1) } else { (minute, 1) };
        seen.1
    };
    if count > {{project.CartVisitorPerMinute}} {
        return Err(ApiError::Rejected(429, "{{CartWords.BusyType}}", "{{CartWords.BusyTitle}}", "{{CartWords.Busy}}".into()));
    }
    Ok(next.run(request).await)
}

/// A person asks for access: a row of {{applicant.Table}} with the status {{AccessRequestWords.Pending}}. Nobody is signed in.
async fn request_access(State(pool): State<Pool>, ApiJson(body): ApiJson<std::collections::HashMap<String, Option<String>>>) -> ApiResult<(axum::http::StatusCode, Json<serde_json::Value>)> {
    let read = |name: &str| body.get(name).and_then(|value| value.as_deref()).map(str::trim).filter(|value| !value.is_empty()).map(str::to_string);
{{reads}}    if {{missing}} {
        return Err(ApiError::Rejected(400, "{{AccessRequestWords.InvalidType}}", "{{AccessRequestWords.InvalidTitle}}", "{{AccessRequestWords.Required}}".into()));
    }
    if !{{Var(boxes[1])}}.as_deref().is_some_and(|value| value.contains('@')) {
        return Err(ApiError::Rejected(400, "{{AccessRequestWords.InvalidType}}", "{{AccessRequestWords.InvalidTitle}}", "{{AccessRequestWords.BadEmail}}".into()));
    }
{{lengths}}{{applicantInsert}}    Ok((axum::http::StatusCode::CREATED, Json(serde_json::json!({ "message": "{{AccessRequestWords.Received}}" }))))
}

/// An administrator approves or refuses a request. Approving makes the customer and the person (with no password) and, with a password reset token table, a token for the person to set one.
async fn decide_request(pool: Pool, id: i64, approve: bool) -> ApiResult<Json<serde_json::Value>> {
    let mut builder = sqlx::QueryBuilder::<Db>::new({{Raw(selectApplicant)}});
    builder.push_bind(id);
    let Some((status, name, email)) = builder.build_query_as::<(Option<String>, Option<String>, Option<String>)>().fetch_optional(&pool).await? else {
        return Err(ApiError::Rejected(404, "{{AccessRequestWords.UnknownType}}", "{{AccessRequestWords.UnknownTitle}}", "{{AccessRequestWords.Unknown}}".into()));
    };
    if !status.unwrap_or_default().trim().eq_ignore_ascii_case("{{AccessRequestWords.Pending}}") {
        return Err(ApiError::Rejected(409, "{{AccessRequestWords.DecidedType}}", "{{AccessRequestWords.DecidedTitle}}", "{{AccessRequestWords.Decided}}".into()));
    }
    if !approve {
        let mut builder = sqlx::QueryBuilder::<Db>::new({{Raw(setStatus)}});
        builder.push_bind("{{AccessRequestWords.Refused}}").push({{Raw(whereKey)}}).push_bind(id);
        builder.build().execute(&pool).await?;
        return Ok(Json(serde_json::json!({ "status": "{{AccessRequestWords.Refused}}", "customer": null, "user": null, "token": null })));
    }
    let login = email.clone().unwrap_or_default().trim().to_string();
    let mut builder = sqlx::QueryBuilder::<Db>::new({{Raw(taken)}});
    builder.push_bind(login.to_lowercase());
    if builder.build_query_scalar::<i64>().fetch_one(&pool).await? > 0 {
        return Err(ApiError::Rejected(409, "{{AccessRequestWords.TakenType}}", "{{AccessRequestWords.TakenTitle}}", "{{AccessRequestWords.Taken}}".into()));
    }
    let mut transaction = pool.begin().await?;
{{buyerInsert}}{{userInsert}}{{tokenCode}}    let mut builder = sqlx::QueryBuilder::<Db>::new({{Raw(setStatus)}});
    builder.push_bind("{{AccessRequestWords.Approved}}").push({{Raw(whereKey)}}).push_bind(id);
    builder.build().execute(&mut *transaction).await?;
    transaction.commit().await?;
    Ok(Json(serde_json::json!({ "status": "{{AccessRequestWords.Approved}}", "customer": customer, "user": person, "token": {{tokenValue}} })))
}

async fn approve_request(State(pool): State<Pool>, Path(id): Path<i64>) -> ApiResult<Json<serde_json::Value>> {
    decide_request(pool, id, true).await
}

async fn refuse_request(State(pool): State<Pool>, Path(id): Path<i64>) -> ApiResult<Json<serde_json::Value>> {
    decide_request(pool, id, false).await
}

""";
            if (a.Link is not null)
                code += "\nfn hashed(key: &str) -> String {\n    use sha2::{Digest, Sha256};\n    Sha256::digest(key.as_bytes()).iter().map(|byte| format!(\"{byte:02x}\")).collect()\n}\n";
        }

        if (credit is not null)
        {
            var asset = RustTable.Of(credit.Asset.Table, project);
            code += $$"""

/// The credit application form of the branch, for anyone: the file of the asset row CreditApplicationAsset names.
async fn credit_application(State(pool): State<Pool>) -> ApiResult<axum::response::Response> {
    crate::routes::asset_files::download_{{asset.Module}}(State(pool), Path({{credit.KeyText}})).await
}

""";
        }
        return code + Environment.NewLine + PublicRouter(a, credit);
    }

    /// <summary> The public router (the request form and the credit application), and the administrators' routes added to the cart router. </summary>
    private static string PublicRouter(AccessRequestShape? a, CreditApplicationShape? credit)
    {
        var lines = new List<string>();
        if (a is not null)
            lines.Add($"        .route(\"{AccessRequestWords.Path}\", post(request_access).route_layer(axum::middleware::from_fn(limit_apply)))");
        if (credit is not null)
            lines.Add($"        .route(\"{AccessRequestWords.CreditPath}\", get(credit_application))");
        return $"/// The access request form and the credit application: open to anyone.\npub fn {Router}() -> Router<Pool> {{\n    Router::new()\n{string.Join("\n", lines)}\n}}\n";
    }

    public static IEnumerable<string> AdminRoutes(AccessRequestShape a, string admin)
    {
        yield return $"        .route(\"{AccessRequestWords.Path}/{{id}}/{AccessRequestWords.ApproveRoute}\", post(approve_request){admin})";
        yield return $"        .route(\"{AccessRequestWords.Path}/{{id}}/{AccessRequestWords.RefuseRoute}\", post(refuse_request){admin})";
    }

    private static string Insert(string table, IEnumerable<string> columns, IEnumerable<string> values, string keyColumn, string executor, string indent, bool mySql, string big, string key)
    {
        var o = new System.Text.StringBuilder();
        void L(string text) => o.Append(indent).Append(text).Append('\n');
        L($"let mut builder = sqlx::QueryBuilder::<Db>::new({RustTable.Raw($"INSERT INTO {table} ({string.Join(", ", columns)}) VALUES (")});");
        L("let mut values = builder.separated(\", \");");
        foreach (string value in values)
            L($"values.push_bind({value});");
        L("values.push_unseparated(\")\");");
        if (mySql)
            L($"let {key} = builder.build().execute({executor}).await?.last_insert_id() as i64;");
        else
        {
            L($"builder.push({RustTable.Raw($" RETURNING CAST({keyColumn} AS {big})")});");
            L($"let {key} = builder.build_query_scalar::<i64>().fetch_one({executor}).await?;");
        }
        return o.ToString();
    }
}
