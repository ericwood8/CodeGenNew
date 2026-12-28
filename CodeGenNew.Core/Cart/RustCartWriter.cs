using System.Text;
using CodeGenNew.Core.OrderQuantity;
using CodeGenNew.Core.Price;
using CodeGenNew.Core.Rust;
using CodeGenNew.Core.Sql;

namespace CodeGenNew.Core.Cart;

/// <summary> The Rust (axum, sqlx) counterpart of <see cref="CartWriter"/>: <c>src/routes/cart_routes.rs</c>, written once for the database by RS_Cart. The routes, answers and words are those of the ASP.NET API. </summary>
public static class RustCartWriter
{
    public const string Module = "cart_routes";

    public static string File(DatabaseModel database, ProjectSettings project)
    {
        var s = CartPlan.For(database, project)!;
        // AvailabilityBranchColumn: a cart line says nothing of availability for a branch that has the switch off, as the product list does
        bool branch = s.Availability && CodeGenNew.Core.Catalog.CatalogAvailability.BranchOf(database, project) is not null;
        var o = s.Orders;
        var lists = s.Lists;
        var track = OrderTrackPlan.For(database, project);
        var asking = AccessRequestPlan.For(database, project);
        var credit = AccessRequestPlan.CreditFor(database, project);
        var di = DialectInfo.For(database.Dialect);
        var cart = RustTable.Of(s.Cart, project);
        var item = RustTable.Of(s.Item, project);
        var product = RustTable.Of(s.Product, project);
        var buyer = RustTable.Of(s.BuyerTable, project);
        string route = cart.Route;
        var prices_ = s.Prices;
        bool pricesLimited = prices_ is not null && (prices_.IsLimited || prices_.Owner is not null || prices_.ListOwner is not null);
        bool guests = s.Session is not null;
        var person = s.Person;
        bool ownedRows = s.Owner is not null || o?.Owner is not null || lists?.Owner is not null || s.ProductOwner is not null || prices_ is { Owner: not null } or { ListOwner: not null }
            || s.OwnerThrough is not null || o?.Through is not null || lists?.Through is not null || s.ProductThrough is not null;
        bool tenanted = s.Tenanted || s.ProductTenant is not null || s.BuyerTenant is not null || pricesLimited && prices_!.Owner is null && prices_.ListOwner is null;
        // HiddenPriceText and PriceGroupColumn: who sees the cart's prices and which price list is theirs
        var access = PriceAccessPlan.For(database, project);
        bool hides = access is { Hides: true };
        bool narrowedByCaller = project.ApiAuth && (ownedRows || tenanted || person is not null);
        bool who = narrowedByCaller || hides;
        // a visitor of a project with tenants works in the tenant the host name names
        bool byHost = guests && project.ApiAuth && narrowedByCaller && project.TenantTable is not null;
        // the signed-in person and the session key of a visitor, taken from the request
        bool called = who || guests;
        var archive = s.Archive is null || (s.Touched ?? s.Created) is null ? null : s.Archive;
        var holds = s.HoldsStock ? s.Stock : null;
        string param = called ? "caller: Caller, " : "";
        string pass = called ? ", &caller" : "";
        string inner = called ? ", caller: &Caller" : "";
        string hand = called ? ", caller" : "";
        string currencyDefault = project.CurrencyCode ?? "USD";
        bool mySql = database.Dialect == SqlDialect.MySql;
        string real = database.Dialect switch { SqlDialect.PostgreSql => "DOUBLE PRECISION", SqlDialect.MySql => "DOUBLE", _ => "REAL" };
        string big = mySql ? "SIGNED" : "BIGINT";

        // UnitLineTables names the cart item table: a product is put in the cart in one of its units
        var units = s.Units;
        var orderUnits = o?.Units;
        string text = mySql ? "CHAR" : "TEXT";
        // QuickOrderCustomLines: a cart line may have no product
        var custom = s.Custom;
        bool excel = project.QuickOrderExcel;

        string Q(ColumnModel c) => di.Quote(c.DbName);
        string Int(ColumnModel c) => $"CAST({Q(c)} AS {big})";
        string Real(ColumnModel c) => $"CAST({Q(c)} AS {real})";
        string Raw(string text) => RustTable.Raw(text);
        // a new builder over a fixed beginning of a statement
        string Start(string sql) => $"sqlx::QueryBuilder::<Db>::new({Raw(sql)})";
        string Push(string sql) => $".push({Raw(sql)})";
        // the status words: text, or the key of the word in the lookup table (read by a sub-select, or by status_id where a value is bound)
        var statusLookup = s.StatusKey is null ? null : RustTable.Of(s.StatusKey.Lookup, project);
        string StatusSql(string word) => s.StatusKey is not { } k ? $"'{word}'" : $"(SELECT {Q(k.Key)} FROM {statusLookup!.Table} WHERE LOWER(TRIM({Q(k.Code)})) = '{word}')";
        string StatusBind(string word) => s.StatusKey is null ? $"\"{word}\"" : $"status_id(&pool, \"{word}\").await?";
        string StatusIdText() => s.StatusKey is not { } k ? "" : $$"""

/// The key of a status word in {{k.Lookup.TableName}}, matched to its {{k.Code.Name}} without regard to case.
async fn status_id(pool: &Pool, word: &str) -> ApiResult<i64> {
    let rows = {{Start($"SELECT {Int(k.Key)}, {Q(k.Code)} FROM {statusLookup!.Table}")}}.build_query_as::<(i64, Option<String>)>().fetch_all(pool).await?;
    rows.into_iter()
        .find(|(_, code)| code.as_deref().unwrap_or_default().trim().eq_ignore_ascii_case(word))
        .map(|(id, _)| id)
        .ok_or_else(|| ApiError::Rejected(500, "about:blank", "Cart status missing", format!("The status '{word}' is not in {{k.Lookup.TableName}}: add a row whose {{k.Code.Name}} is {}.", word.to_uppercase())))
}

""";
        string StatusRead() => s.StatusKey is not { } k ? Q(s.Status) : $"(SELECT LOWER(TRIM({Q(k.Code)})) FROM {statusLookup!.Table} WHERE {statusLookup.Table}.{Q(k.Key)} = {cart.Table}.{Q(s.Status)})";

        string Bare(string type) => type.StartsWith("Option<", StringComparison.Ordinal) ? type["Option<".Length..^1] : type;
        string Now(RustTable table, ColumnModel column) => Bare(table.FieldOf(column).Type) switch
        {
            "chrono::NaiveDate" or "NaiveDate" => "chrono::Local::now().date_naive()",
            var t when t.Contains("Utc") => "chrono::Utc::now()",
            var t when t.Contains("FixedOffset") => "chrono::Local::now().fixed_offset()",
            _ => column.IsUtcMoment || column.IsAuditDateColumn && column.IsDateTimeColumn ? "chrono::Utc::now().naive_utc()" : "chrono::Local::now().naive_local()"
        };
        // a stock hold's times stay local: the stock screens compare them with the local time
        string HoldNow(RustTable table, ColumnModel column) => Now(table, column).Replace("chrono::Utc::now().naive_utc()", "chrono::Local::now().naive_local()");
        // the value of a quantity as the column holds it
        string Amount(ColumnModel column, string value) => column.IsIntegerColumn ? $"{value} as i64" : value;

        var b = new StringBuilder();
        void L(string text = "") => b.Append(text).Append('\n');

        // the caller of a request: who is signed in, and the hash of a visitor's session key
        void Callers()
        {
            L("struct Caller {");
            if (project.ApiAuth)
                L("    user: Option<CurrentUser>,");
            if (guests)
                L("    guest: Option<String>,");
            if (byHost)
                L("    visiting: Option<i32>,");
            L("}");
            L();
            L(byHost ? "impl axum::extract::FromRequestParts<Pool> for Caller {" : "impl<S: Send + Sync> axum::extract::FromRequestParts<S> for Caller {");
            L("    type Rejection = ApiError;");
            L();
            L($"    async fn from_request_parts(parts: &mut axum::http::request::Parts, {(byHost ? "pool: &Pool" : "_: &S")}) -> Result<Self, ApiError> {{");
            if (byHost)
            {
                L("        // a visitor works in the tenant of the host name (TenantHostColumn), when it is switched on");
                L("        let mut visiting = None;");
                L("        if parts.extensions.get::<CurrentUser>().is_none() {");
                L("            let host = parts.headers.get(axum::http::header::HOST).and_then(|value| value.to_str().ok());");
                L("            visiting = crate::tenancy::host_tenant(pool, host).await?;");
                L("            if let Some(tenant) = visiting {");
                L("                crate::tenancy::ensure_active(pool, tenant).await?;");
                L("            }");
                L("        }");
            }
            var fields = new List<string>();
            if (project.ApiAuth)
                fields.Add("user: parts.extensions.get::<CurrentUser>().cloned()");
            if (guests)
                fields.Add($"guest: parts.headers.get(\"{CartWords.SessionHeader.ToLowerInvariant()}\").and_then(|value| value.to_str().ok()).filter(|key| !key.is_empty()).map(hashed)");
            if (byHost)
                fields.Add("visiting");
            L($"        Ok(Caller {{ {string.Join(", ", fields)} }})");
            L("    }");
            L("}");
            L();
            if (who)
            {
                L("impl Caller {");
                L("    fn user(&self) -> ApiResult<&CurrentUser> {");
                L("        self.user.as_ref().ok_or(ApiError::Unauthorized)");
                L("    }");
                if (byHost)
                {
                    L();
                    L("    /// The tenant the caller works in: the sign-in's, or for a visitor the host name's.");
                    L("    fn tenant(&self) -> ApiResult<Option<i32>> {");
                    L("        match &self.user {");
                    L("            Some(user) => Ok(user.tenant_id),");
                    L($"            None => self.visiting.map(Some).ok_or_else(|| unknown(\"{CartWords.NoShop}\")),");
                    L("        }");
                    L("    }");
                }
                L("}");
                L();
            }
            if (guests)
            {
                L("fn hashed(key: &str) -> String {");
                L("    use sha2::{Digest, Sha256};");
                L("    Sha256::digest(key.as_bytes()).iter().map(|byte| format!(\"{byte:02x}\")).collect()");
                L("}");
                L();
            }
            if (person is not null)
            {
                var people = RustTable.Of(person.Table, project);
                L("/// The customer the signed-in person is; None for a person who may act for any customer.");
                L("async fn own_buyer(pool: &Pool, caller: &Caller) -> ApiResult<Option<i64>> {");
                L("    let Some(user) = &caller.user else { return Ok(None) };");
                L($"    let mut builder = {Start($"SELECT {Int(person.Buyer)} FROM {people.Table} WHERE {Q(person.Name)} = ")};");
                L("    builder.push_bind(user.name.clone());");
                L("    Ok(builder.build_query_scalar::<Option<i64>>().fetch_optional(pool).await?.flatten())");
                L("}");
                L();
            }
        }

        // the stock of each product is held for the order: one guarded update each, in product order, so two checkouts never take the last one
        void HoldStock()
        {
            var stock = holds!;
            var l = stock.Ledger;
            var h = stock.Reservation;
            var level = RustTable.Of(stock.Level, project);
            var hold = RustTable.Of(h.Table, project);
            var ledger = RustTable.Of(l.Table, project);
            int refMax = new[] { l.Reference?.CharacterLength ?? 0, h.Reference?.CharacterLength ?? 0 }.Where(n => n > 0).DefaultIfEmpty(0).Min();
            L(refMax > 0 && refMax < 18 ? "    let reference = order.to_string();" : $"    let reference = format!(\"{CartWords.HoldReference}{{order}}\");");
            L("    let mut wanted = std::collections::BTreeMap::<i64, f64>::new();");
            L("    for (_, product, quantity, ..) in &lines {");
            L("        *wanted.entry(*product).or_default() += quantity;");
            L("    }");
            L("    let mut short = Vec::new();");
            L("    for (product, quantity) in wanted {");
            L("        let quantity = quantity.ceil() as i64;");
            var place = stock.Place;
            string indent = place is null ? "        " : "            ";
            string take = place is null ? "quantity" : "take";
            if (place is not null)
            {
                string signed = $"CAST({{0}} AS {(mySql ? "SIGNED" : "BIGINT")})";
                string free = $"{Q(stock.OnHand)} - {Q(stock.Reserved)}";
                L("        // from the location with the most available, and the next when one is not enough");
                L("        let mut left = quantity;");
                L("        for _ in 0..100 {");
                L("            if left <= 0 {");
                L("                break;");
                L("            }");
                L($"            let mut builder = {Start($"SELECT {string.Format(signed, Q(place.Level))}, {string.Format(signed, free)} FROM {level.Table} WHERE {Q(stock.Item)} = ")};");
                L($"            builder.push_bind(product){Push($" AND {free} > 0 ORDER BY {free} DESC, {Q(place.Level)} LIMIT 1")};");
                L("            let Some((location, free)) = builder.build_query_as::<(i64, i64)>().fetch_optional(&mut *transaction).await? else {");
                L("                break;");
                L("            };");
                L("            let take = left.min(free);");
            }
            L($"{indent}let mut builder = {Start($"UPDATE {level.Table} SET {Q(stock.Reserved)} = {Q(stock.Reserved)} + ")};");
            L($"{indent}builder.push_bind({take}){Push($" WHERE {Q(stock.Item)} = ")}.push_bind(product){(place is null ? "" : Push($" AND {Q(place.Level)} = ") + ".push_bind(location)")}{Push($" AND {Q(stock.OnHand)} - {Q(stock.Reserved)} >= ")}.push_bind({take});");
            L($"{indent}if builder.build().execute(&mut *transaction).await?.rows_affected() == 0 {{");
            if (place is null)
            {
                L("            short.push(product);");
                L("            continue;");
                L("        }");
            }
            else
            {
                L("                continue;   // another checkout took some of it: look again");
                L("            }");
            }
            var holdColumns = place is null ? new List<ColumnModel> { h.Item, h.Quantity, h.Status, h.Created, h.Expires } : new List<ColumnModel> { h.Item, place.Hold, h.Quantity, h.Status, h.Created, h.Expires };
            if (h.Reference is not null)
                holdColumns.Add(h.Reference);
            L($"{indent}let mut builder = {Start($"INSERT INTO {hold.Table} ({string.Join(", ", holdColumns.Select(Q))}) VALUES (")};");
            L($"{indent}let mut values = builder.separated(\", \");");
            L($"{indent}values.push_bind(product);");
            if (place is not null)
                L($"{indent}values.push_bind(location);");
            L($"{indent}values.push_bind({take});");
            L($"{indent}values.push_bind(\"{Stock.StockPlan.Held}\");");
            L($"{indent}values.push_bind({HoldNow(hold, h.Created)});");
            L($"{indent}values.push_bind({HoldNow(hold, h.Expires)} + chrono::Duration::days({project.CartHoldDays}));");
            if (h.Reference is not null)
                L($"{indent}values.push_bind(reference.clone());");
            L($"{indent}values.push_unseparated(\")\");");
            L($"{indent}builder.build().execute(&mut *transaction).await?;");
            var rowColumns = place is null ? new List<ColumnModel> { l.Item, l.Kind, l.Quantity, l.Stamp } : new List<ColumnModel> { l.Item, place.Ledger, l.Kind, l.Quantity, l.Stamp };
            if (l.Reference is not null)
                rowColumns.Add(l.Reference);
            if (l.Expires is not null)
                rowColumns.Add(l.Expires);
            L($"{indent}let mut builder = {Start($"INSERT INTO {ledger.Table} ({string.Join(", ", rowColumns.Select(Q))}) VALUES (")};");
            L($"{indent}let mut values = builder.separated(\", \");");
            L($"{indent}values.push_bind(product);");
            if (place is not null)
                L($"{indent}values.push_bind(location);");
            L($"{indent}values.push_bind(\"{Stock.StockPlan.Reservation}\");");
            L($"{indent}values.push_bind({take});");
            L($"{indent}values.push_bind({HoldNow(ledger, l.Stamp)});");
            if (l.Reference is not null)
                L($"{indent}values.push_bind(reference.clone());");
            if (l.Expires is not null)
                L($"{indent}values.push_bind({HoldNow(ledger, l.Expires)} + chrono::Duration::days({project.CartHoldDays}));");
            L($"{indent}values.push_unseparated(\")\");");
            L($"{indent}builder.build().execute(&mut *transaction).await?;");
            if (place is not null)
            {
                L("            left -= take;");
                L("        }");
                L("        if left > 0 {");
                L("            short.push(product);");
                L("        }");
            }
            L("    }");
            L("    if !short.is_empty() {");
            L("        // leaving here rolls the order and the holds back");
            L("        let mut names = Vec::new();");
            L("        for product in short {");
            if (s.Number is null)
                L("            names.push(product.to_string());");
            else
            {
                L($"            let mut builder = {Start($"SELECT {Q(s.Number)} FROM {product.Table} WHERE {Q(s.ProductKey)} = ")};");
                L("            builder.push_bind(product);");
                L("            names.push(builder.build_query_scalar::<Option<String>>().fetch_one(&mut *transaction).await?.unwrap_or_default());");
            }
            L("        }");
            L($"        return Err(ApiError::Rejected(409, \"{CartWords.ShortStockType}\", \"{CartWords.ShortStockTitle}\", format!(\"{CartWords.ShortStock}{{}}.\", names.join(\", \"))));");
            L("    }");
        }

        void Guests()
        {
            var columns = new List<ColumnModel> { s.Status, s.Session! };
            var values = new List<string> { StatusBind(CartWords.Open), "hashed(&key)" };
            if (s.Currency is not null)
            {
                columns.Add(s.Currency);
                values.Add($"query.currency.as_deref().map(str::trim).filter(|c| !c.is_empty()).unwrap_or(\"{currencyDefault}\").to_uppercase()");
            }
            if (s.Created is not null)
            {
                columns.Add(s.Created);
                values.Add(Now(cart, s.Created));
            }
            if (s.Touched is not null && s.Touched != s.Created)
            {
                columns.Add(s.Touched);
                values.Add(Now(cart, s.Touched));
            }
            L("/// A new cart for a visitor, with the session key that opens it again; only the key's hash is stored.");
            if (byHost && s.Tenant is not null)
            {
                columns.Add(s.Tenant);
                values.Add("caller.tenant()?");
            }
            L($"async fn open_guest(State(pool): State<Pool>, {(byHost || hides ? "caller: Caller, " : "")}Query(query): Query<OpenQuery>) -> ApiResult<Json<serde_json::Value>> {{");
            if (hides)
                L("    need_prices(&pool, caller.user.as_ref()).await?;");
            L("    let key = format!(\"{}{}\", uuid::Uuid::new_v4().simple(), uuid::Uuid::new_v4().simple());");
            b.Append(Insert(cart.Table, columns.Select(Q), values, Q(s.Key), "&pool", "    ", mySql, big, "id"));
            L(byHost ? "    let caller = Caller { guest: Some(hashed(&key)), ..caller };" : $"    let caller = Caller {{ {(project.ApiAuth ? "user: None, " : "")}guest: Some(hashed(&key)) }};");
            L("    let cart = find_cart(&pool, id, false, &caller).await?;");
            L("    Ok(Json(serde_json::json!({ \"session\": key, \"cart\": view(&pool, &cart).await? })))");
            L("}");
            L();
            L("/// Gives a visitor's cart to a customer: it becomes that customer's cart, or its lines are added to the open cart the customer already has.");
            L($"async fn claim(State(pool): State<Pool>, {param}Path(id): Path<i64>, Query(query): Query<OpenQuery>) -> ApiResult<Json<CartResult>> {{");
            L("    let mut visit = find_cart(&pool, id, false, &caller).await?;");
            L($"    if visit.buyer.is_some() {{\n        return Err(invalid(\"{CartWords.NotAnonymous}\"));\n    }}");
            L($"    if !visit.status.eq_ignore_ascii_case(\"{CartWords.Open}\") {{\n        return Err(closed());\n    }}");
            Customer();
            BuyerExists();
            L($"    if builder.build_query_scalar::<i64>().fetch_one(&pool).await? == 0 {{\n        return Err(unknown(\"{CartWords.NoBuyer}\"));\n    }}");
            L($"    let mut builder = {Start($"SELECT {Int(s.Key)} FROM {cart.Table} WHERE {Q(s.Buyer)} = ")};");
            L($"    builder.push_bind(customer){Push($" AND {Q(s.Status)} = {StatusSql(CartWords.Open)} ORDER BY {Q(s.Key)} DESC LIMIT 1")};");
            L("    let Some(open) = builder.build_query_scalar::<i64>().fetch_optional(&pool).await? else {");
            L($"        let mut builder = {Start($"UPDATE {cart.Table} SET {Q(s.Session!)} = NULL, {Q(s.Buyer)} = ")};");
            L($"        builder.push_bind(customer){Push($" WHERE {Q(s.Key)} = ")}.push_bind(id);");
            L("        builder.build().execute(&pool).await?;");
            L("        touch(&pool, id).await?;");
            L("        visit.buyer = Some(customer);");
            L("        return Ok(Json(CartResult { cart: view(&pool, &visit).await?, unmatched: Vec::new() }));");
            L("    };");
            L("    let target = find_cart(&pool, open, true, &caller).await?;");
            if (custom is not null)
            {
                // the visitor's custom lines have no product to add together: they are copied to the customer's cart
                var copied = new List<ColumnModel> { s.ItemCart, s.Quantity, s.UnitPrice };
                var read = new List<string> { Q(s.Quantity), Q(s.UnitPrice) };
                foreach (var column in new[] { s.Added, custom.Name, custom.Maker, custom.Note, custom.Image, s.ItemTenant }.OfType<ColumnModel>())
                {
                    copied.Add(column);
                    read.Add(Q(column));
                }
                L($"    let mut builder = {Start($"INSERT INTO {item.Table} ({string.Join(", ", copied.Select(Q))}) SELECT ")};");
                L($"    builder.push_bind(open){Push($", {string.Join(", ", read)} FROM {item.Table} WHERE {Q(s.ItemCart)} = ")}.push_bind(id){Push($" AND {Q(s.ItemProduct)} IS NULL")};");
                L("    builder.build().execute(&pool).await?;");
            }
            if (units is null)
            {
                L($"    let mut builder = {Start($"SELECT {Int(s.ItemProduct)}, {Real(s.Quantity)} FROM {item.Table} WHERE {Q(s.ItemCart)} = ")};");
                L($"    builder.push_bind(id){Push($"{(custom is null ? "" : $" AND {Q(s.ItemProduct)} IS NOT NULL")} ORDER BY {Q(s.ItemKey)}")};");
                L("    let lines = builder.build_query_as::<(i64, f64)>().fetch_all(&pool).await?;");
                L("    let mut unmatched = Vec::new();");
                L("    for (index, (product, quantity)) in lines.into_iter().enumerate() {");
                L($"        let mut builder = {Start($"SELECT {Real(s.Quantity)} FROM {item.Table} WHERE {Q(s.ItemCart)} = ")};");
                L($"        builder.push_bind(open){Push($" AND {Q(s.ItemProduct)} = ")}.push_bind(product);");
                L("        let held = builder.build_query_scalar::<f64>().fetch_optional(&pool).await?.unwrap_or_default();");
                L($"        if let Some(why) = put_product(&pool, &target, product, held + quantity{pass}).await? {{");
            }
            else
            {
                // a visitor's line keeps its unit when the customer's cart has no line of the product, or one in the same unit: the quantities are added in that unit
                L($"    let mut builder = {Start($"SELECT {Int(s.ItemProduct)}, {Real(s.Quantity)}, {Int(units.Unit)}, {Real(units.Entered)} FROM {item.Table} WHERE {Q(s.ItemCart)} = ")};");
                L($"    builder.push_bind(id){Push($" ORDER BY {Q(s.ItemKey)}")};");
                L("    let lines = builder.build_query_as::<(i64, f64, Option<i64>, Option<f64>)>().fetch_all(&pool).await?;");
                L("    let mut unmatched = Vec::new();");
                L("    for (index, (product, quantity, unit, entered)) in lines.into_iter().enumerate() {");
                L($"        let mut builder = {Start($"SELECT {Real(s.Quantity)}, {Int(units.Unit)}, {Real(units.Entered)} FROM {item.Table} WHERE {Q(s.ItemCart)} = ")};");
                L($"        builder.push_bind(open){Push($" AND {Q(s.ItemProduct)} = ")}.push_bind(product);");
                L("        let held = builder.build_query_as::<(f64, Option<i64>, Option<f64>)>().fetch_optional(&pool).await?;");
                L("        let mut total = held.map_or(0.0, |found| found.0) + quantity;");
                L("        let mut code: Option<String> = None;");
                L("        if let (Some(unit_key), Some(unit_entered)) = (unit, entered) {");
                L("            if held.is_none_or(|found| found.1 == Some(unit_key) && found.2.is_some()) {");
                L($"                let mut builder = {Start($"SELECT CAST({Q(units.Pack.UnitCode)} AS {text}) FROM {RustTable.Of(units.Pack.UnitTable, project).Table} WHERE {Q(units.Pack.UnitKey)} = ")};");
                L("                builder.push_bind(unit_key);");
                L("                code = builder.build_query_scalar::<String>().fetch_optional(&pool).await?;");
                L("                total = held.and_then(|found| found.2).unwrap_or(0.0) + unit_entered;");
                L("            }");
                L("        }");
                L($"        if let Some(why) = put_product(&pool, &target, product, total, code.as_deref(){pass}).await? {{");
            }
            L(project.QuickOrderChoices ? "            unmatched.push(Unmatched { line: index + 1, text: String::new(), reason: why, choices: None });" : "            unmatched.push(Unmatched { line: index + 1, text: String::new(), reason: why });");
            L("        }");
            L("    }");
            if (s.Note is { } carried)
            {
                // a visitor's note goes with the line, unless the customer's cart already has a note on it
                L($"    let mut builder = {Start($"SELECT CAST({Q(s.ItemProduct)} AS {big}), CAST({Q(carried)} AS {text}) FROM {item.Table} WHERE {Q(s.ItemCart)} = ")};");
                L($"    builder.push_bind(id){Push($" AND {Q(s.ItemProduct)} IS NOT NULL AND {Q(carried)} IS NOT NULL")};");
                L("    let notes = builder.build_query_as::<(i64, String)>().fetch_all(&pool).await?;");
                L("    for (product, note) in notes {");
                L($"        let mut builder = {Start($"UPDATE {item.Table} SET {Q(carried)} = ")};");
                L($"        builder.push_bind(cut_note(&note)){Push($" WHERE {Q(s.ItemCart)} = ")}.push_bind(open){Push($" AND {Q(s.ItemProduct)} = ")}.push_bind(product){Push($" AND ({Q(carried)} IS NULL OR {Q(carried)} = '')")};");
                L("        builder.build().execute(&pool).await?;");
                L("    }");
            }
            L($"    let mut builder = {Start($"UPDATE {cart.Table} SET {Q(s.Status)} = {StatusSql(CartWords.Abandoned)} WHERE {Q(s.Key)} = ")};");
            L("    builder.push_bind(id);");
            L("    builder.build().execute(&pool).await?;");
            L("    Ok(Json(CartResult { cart: view(&pool, &target).await?, unmatched }))");
            L("}");
            L();
        }

        void Archive()
        {
            var carts = RustTable.Of(archive!.Cart, project);
            var items = RustTable.Of(archive.Item, project);
            string Value((ColumnModel From, ColumnModel To) pair) => pair.From.IsNullable && !pair.To.IsNullable ? $"COALESCE({Q(pair.From)}, {(pair.From.IsStringColumn ? "''" : "0")})" : Q(pair.From);
            void Copy(RustTable from, RustTable to, IReadOnlyList<(ColumnModel From, ColumnModel To)> pairs, ColumnModel? stamped, ColumnModel where)
            {
                var targets = pairs.Select(p => Q(p.To)).ToList();
                if (stamped is not null)
                    targets.Add(Q(stamped));
                L($"        let mut builder = {Start($"INSERT INTO {to.Table} ({string.Join(", ", targets)}) SELECT {string.Join(", ", pairs.Select(Value))}")};");
                if (stamped is not null)
                    L($"        builder.push(\", \").push_bind({Now(to, stamped)});");
                L($"        builder{Push($" FROM {from.Table} WHERE {Q(where)} = ")}.push_bind(key);");
                L("        builder.build().execute(&mut *transaction).await?;");
            }
            L();
            L($"/// Moves the abandoned carts and their lines to {archive.Cart.TableName} and {archive.Item.TableName}, each cart in its own transaction.");
            L("async fn archive_abandoned(pool: &Pool) -> ApiResult<usize> {");
            L($"    let ids = {Start($"SELECT {Int(s.Key)} FROM {cart.Table} WHERE {Q(s.Status)} = {StatusSql(CartWords.Abandoned)}")}.build_query_scalar::<i64>().fetch_all(pool).await?;");
            L("    for key in &ids {");
            L("        let key = *key;");
            L("        let mut transaction = pool.begin().await?;");
            Copy(cart, carts, archive.Copied, archive.Stamp, s.Key);
            Copy(item, items, archive.ItemCopied, archive.ItemStamp, s.ItemCart);
            foreach (var (table, column) in new[] { (item, s.ItemCart), (cart, s.Key) })
            {
                L($"        let mut builder = {Start($"DELETE FROM {table.Table} WHERE {Q(column)} = ")};");
                L("        builder.push_bind(key);");
                L("        builder.build().execute(&mut *transaction).await?;");
            }
            L("        transaction.commit().await?;");
            L("    }");
            L("    Ok(ids.len())");
            L("}");
        }

        L($"//! The cart routes: open, read, set and remove a product, quick order{(o is null ? "" : ", reorder, checkout")}{(lists is null ? "" : ", add a saved list")} and expiry. Generated by RS_Cart.");
        L("use axum::{");
        L("    Json, Router,");
        L(excel ? "    extract::{DefaultBodyLimit, Multipart, Path, Query, State}," : "    extract::{Path, Query, State},");
        if (guests && project.ApiAuth)
        {
            L("    extract::Request,");
            L("    middleware::Next,");
        }
        if (project.ApiAuth)
            L("    middleware,");
        L("    routing::{get, post, put},");
        L("};");
        L("use serde::{Deserialize, Serialize};");
        L();
        if (project.ApiAuth)
        {
            var words = new List<string> { "ADMIN_ROLE" };
            if (who || guests)
                words.Add("CurrentUser");
            if (ownedRows)
                words.Add("Scope");
            words.Add("check_roles");
            if (guests)
                words.Add("require_user");
            L($"use crate::auth::{{{string.Join(", ", words)}}};");
        }
        L("use crate::support::{ApiError, ApiJson, ApiResult, Db, Pool};");
        L();
        L($"const PASTE_LIMIT: usize = {CartWords.PasteLimit};");
        if (project.ApiAuth)
            L("const ADMIN: &[&str] = &[ADMIN_ROLE];");
        L();
        string admin = project.ApiAuth ? ".route_layer(middleware::from_fn(|request, next| check_roles(ADMIN, true, request, next)))" : "";
        L("/// The cart routes, merged with the tables' routers.");
        var visitors = new List<string>
        {
            $"        .route(\"{route}/{{id}}/{CartWords.ViewRoute}\", get(read))",
            $"        .route(\"{route}/{{id}}/{CartWords.ProductsRoute}/{{product}}\", put(set_product).delete(remove_product))",
            $"        .route(\"{route}/{{id}}/{CartWords.QuickRoute}\", post(quick_order))",
        };
        if (s.Note is not null)
            visitors.Add($"        .route(\"{route}/{{id}}/{CartWords.ProductsRoute}/{{product}}/{CartWords.NoteRoute}\", put(set_note))");
        if (project.CartSaveForLater)
            visitors.Add($"        .route(\"{route}/{{id}}/{CartWords.ProductsRoute}/{{product}}/{CartWords.SaveRoute}\", post(save_for_later))");
        if (project.CartLineActions)
        {
            visitors.Add($"        .route(\"{route}/{{id}}/{CartWords.ProductsRoute}\", axum::routing::delete(remove_all))");
            visitors.Add($"        .route(\"{route}/{{id}}/{CartWords.CountRoute}\", get(count))");
        }
        if (s.Makers is not null)
            visitors.Add($"        .route(\"{route}/{{id}}/{CartWords.ByMakerRoute}/{{code}}/{{number}}\", put(set_by_maker))");
        if (excel)
        {
            visitors.Add($"        .route(\"{route}/{CartWords.TemplateRoute}\", get(quick_order_template))");
            visitors.Add($"        .route(\"{route}/{{id}}/{CartWords.QuickRoute}/{CartWords.UploadRoute}\", post(quick_order_upload).layer(DefaultBodyLimit::max({project.QuickOrderUploadBytes} + 65536)))");
        }
        if (custom is not null)
            visitors.Add($"        .route(\"{route}/{{id}}/{CartWords.CustomRoute}/{{line}}\", put(set_custom).delete(remove_custom))");
        if (guests)
        {
            visitors.Add($"        .route(\"{route}/{CartWords.GuestRoute}\", post(open_guest))");
            visitors.Add($"        .route(\"{route}/{CartWords.CatalogRoute}\", get(catalog))");
        }
        L("pub fn router() -> Router<Pool> {");
        L("    Router::new()");
        L($"        .route(\"{route}/{CartWords.ExpireRoute}\", post(expire){admin})");
        L($"        .route(\"{route}/{CartWords.OpenRoute}\", post(open_cart))");
        L($"        .route(\"{route}/{CartWords.ChoicesRoute}\", get(choices))");
        if (track is not null && !project.ApiAuth)
            L($"        .merge({RustOrderTrack.Router}())");
        if (credit is not null && !project.ApiAuth)
            L($"        .merge({RustAccessRequest.Router}())");
        if (asking is not null)
            foreach (string adminRoute in RustAccessRequest.AdminRoutes(asking, admin))
                L(adminRoute);
        if (!(guests && project.ApiAuth))
            foreach (string visited in visitors)
                L(visited);
        if (guests)
            L($"        .route(\"{route}/{{id}}/{CartWords.ClaimRoute}\", post(claim))");
        if (person is not null)
            L($"        .route(\"{route}/{CartWords.MineRoute}\", get(own))");
        if (o is not null)
        {
            L($"        .route(\"{route}/{{id}}/{CartWords.ReorderRoute}\", post(reorder))");
            L($"        .route(\"{route}/{{id}}/{CartWords.CheckoutRoute}\", post(checkout))");
        }
        if (lists is not null)
            L($"        .route(\"{route}/{{id}}/{CartWords.AddListRoute}\", post(add_list))");
        if (branch)
            L("        .route_layer(middleware::from_fn(remember_headers))");
        L("}");
        L();
        if (branch)
        {
            L("tokio::task_local! {");
            L("    /// The headers of the request being answered, for the availability switch of the branch its host name names.");
            L("    static HEADERS: axum::http::HeaderMap;");
            L("}");
            L();
            L("async fn remember_headers(request: axum::extract::Request, next: axum::middleware::Next) -> axum::response::Response {");
            L("    HEADERS.scope(request.headers().clone(), next.run(request)).await");
            L("}");
            L();
        }
        if (guests && project.ApiAuth)
        {
            L("/// The routes an anonymous cart is used through: a token is read when one is sent, and the session key is checked where the cart is read.");
            // with tenants the sign-in check reads the database, so the router is given the pool
            bool pooled = project.WantsHostVisitors;
            L(pooled ? "pub fn public_router(pool: Pool) -> Router<Pool> {" : "pub fn public_router() -> Router<Pool> {");
            L("    Router::new()");
            foreach (string visited in visitors)
                L(visited);
            L(pooled ? "        .route_layer(middleware::from_fn_with_state(pool, |State(pool): State<Pool>, request: Request, next: Next| async move {"
                : "        .route_layer(middleware::from_fn(|request: Request, next: Next| async move {");
            L($"            if request.headers().contains_key(axum::http::header::AUTHORIZATION) {{ require_user({(pooled ? "State(pool), " : "")}request, next).await }} else {{ Ok(next.run(request).await) }}");
            L("        }))");
            L("        .route_layer(middleware::from_fn(limit_visitors))");
            if (branch)
                L("        .route_layer(middleware::from_fn(remember_headers))");
            L("}");
            L();
            L($"/// One address makes at most {project.CartVisitorPerMinute} requests a minute without a sign-in (CartVisitorPerMinute); the count is of this process.");
            L("async fn limit_visitors(request: Request, next: Next) -> ApiResult<axum::response::Response> {");
            L("    static VISITS: std::sync::LazyLock<std::sync::Mutex<std::collections::HashMap<String, (u64, u32)>>> = std::sync::LazyLock::new(Default::default);");
            L("    if !request.headers().contains_key(axum::http::header::AUTHORIZATION) {");
            L("        let address = request.extensions().get::<axum::extract::ConnectInfo<std::net::SocketAddr>>().map(|info| info.0.ip().to_string()).unwrap_or_default();");
            L("        let minute = std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).map(|time| time.as_secs() / 60).unwrap_or_default();");
            L("        let count = {");
            L("            let mut visits = VISITS.lock().unwrap_or_else(std::sync::PoisonError::into_inner);");
            L("            if visits.len() > 10000 {");
            L("                visits.clear();");
            L("            }");
            L("            let seen = visits.entry(address).or_insert((minute, 0));");
            L("            *seen = if seen.0 == minute { (minute, seen.1 + 1) } else { (minute, 1) };");
            L("            seen.1");
            L("        };");
            L($"        if count > {project.CartVisitorPerMinute} {{");
            L($"            return Err(ApiError::Rejected(429, \"{CartWords.BusyType}\", \"{CartWords.BusyTitle}\", \"{CartWords.Busy}\".into()));");
            L("        }");
            L("    }");
            L("    Ok(next.run(request).await)");
            L("}");
            L();
        }
        if (called)
            Callers();

        L(TemplateText.FillAll(SharedText, ("§INVALIDTITLE", CartWords.InvalidTitle), ("§INVALIDTYPE", CartWords.InvalidType), ("§UNKNOWNTITLE", CartWords.UnknownTitle), ("§UNKNOWNTYPE", CartWords.UnknownType),
            ("§CLOSEDTITLE", CartWords.ClosedTitle), ("§CLOSEDTYPE", CartWords.ClosedType), ("§STATUSID", StatusIdText()), ("§CLOSED", CartWords.Closed),
            ("§UNITFIELDS", units is null ? "" : "    unit: Option<String>,\n    #[serde(rename = \"unitQuantity\")]\n    unit_quantity: Option<f64>,\n    #[serde(rename = \"packPrice\")]\n    pack_price: Option<f64>,\n"),
            ("§UNITBODY", units is null ? "" : "    unit: Option<String>,\n"),
            ("§HELDFIELD", project.QuickOrderChoices ? "\n    #[serde(skip_serializing_if = \"Option::is_none\")]\n    choices: Option<Vec<Choice>>," : ""),
            ("§NOTEFIELD", (s.Note is null ? "" : "    note: Option<String>,\n") + (s.Availability ? "    #[serde(skip_serializing_if = \"Option::is_none\")]\n    availability: Option<String>,\n" : "")),
            ("§NOTEBODY", s.Note is null ? "" : "\n#[derive(Deserialize)]\nstruct CartLineNote {\n    note: Option<String>,\n}\n"),
            ("§PRODUCT", custom is null ? "i64" : "Option<i64>"), ("§CUSTOMFIELD", custom is null ? "" : "    custom: Option<CartCustomLine>,\n")));
        if (custom is not null)
            CustomLines();
        if (excel)
            ExcelRoutes();
        if (access is not null)
            b.Append(RustPriceAccess.Helpers(access, project, database.Dialect, false));

        if (ownedRows)
        {
            L("/// Narrows a statement to the rows of the owner the caller may see.");
            L("fn mine(builder: &mut sqlx::QueryBuilder<Db>, column: &'static str, user: &CurrentUser) {");
            L("    match user.scope() {");
            L("        Scope::All => {}");
            L("        Scope::Nobody => {");
            L("            builder.push(\" AND 1 = 0\");");
            L("        }");
            L("        Scope::Owner(owner) => {");
            L("            builder.push(\" AND \").push(column).push(\" = \").push_bind(owner);");
            L("        }");
            L("    }");
            L("}");
            L();
        }
        // the lines that narrow `builder` to what the caller may reach
        string Narrow(ColumnModel? owner, ColumnModel? tenant, string indent = "    ", CartThrough? via = null)
        {
            var narrowed = new StringBuilder();
            if (via is not null)
            {
                // owned through a parent: the key must be of a parent row the caller may see
                var parent = RustTable.Of(via.Parent, project);
                narrowed.Append($"{indent}builder{Push($" AND {Q(via.Link)} IN (SELECT {Q(via.Key)} FROM {parent.Table} WHERE 1 = 1")};\n");
                narrowed.Append($"{indent}mine(&mut builder, {Raw(Q(via.Owner))}, caller.user()?);\n");
                narrowed.Append($"{indent}builder.push(\")\");\n");
            }
            if (owner is not null)
                narrowed.Append($"{indent}mine(&mut builder, {Raw(Q(owner))}, caller.user()?);\n");
            if (tenant is not null)
                narrowed.Append($"{indent}builder{Push($" AND {Q(tenant)} = ")}.push_bind(caller.user()?.tenant_id);\n");
            return narrowed.ToString();
        }
        bool productsLimited = s.ProductOwner is not null || s.ProductTenant is not null || s.ProductThrough is not null;

        // ---- the cart row ----
        L("struct CartRow {");
        L("    id: i64,");
        L("    buyer: Option<i64>,");
        L("    status: String,");
        L("    currency: String,");
        L("}");
        L();
        string currencySelect = s.Currency is null ? $"'{currencyDefault}'" : $"COALESCE({Q(s.Currency)}, '{currencyDefault}')";
        L($"async fn find_cart(pool: &Pool, id: i64, need_open: bool{inner}) -> ApiResult<CartRow> {{");
        if (hides)
            L("    need_prices(pool, caller.user.as_ref()).await?;");
        string keyColumn = guests ? Q(s.Session!) : "CAST(NULL AS CHAR(64))";
        L($"    let mut builder = {Start($"SELECT {Int(s.Key)}, {Int(s.Buyer)}, {StatusRead()}, {currencySelect}, {keyColumn} FROM {cart.Table} WHERE {Q(s.Key)} = ")};");
        L("    builder.push_bind(id);");
        b.Append(Narrow(s.Owner, s.Tenant, via: s.OwnerThrough));
        L("    let found = builder.build_query_as::<(i64, Option<i64>, Option<String>, String, Option<String>)>().fetch_optional(pool).await?;");
        L($"    let Some((id, buyer, status, currency, key)) = found else {{ return Err(unknown(\"{CartWords.NoCart}\")) }};");
        if (guests)
        {
            L("    // a cart with no customer is opened by its session key only");
            L($"    let allowed = match buyer {{\n        None => caller.guest.is_some() && key == caller.guest,\n        Some(_) => {(project.ApiAuth ? "caller.user.is_some()" : "true")},\n    }};");
            L($"    if !allowed {{\n        return Err(unknown(\"{CartWords.NoCart}\"));\n    }}");
        }
        else
            L("    let _ = key;");
        if (person is not null)
            L($"    if let Some(mine) = own_buyer(pool, caller).await? {{\n        if buyer.is_some() && buyer != Some(mine) {{\n            return Err(unknown(\"{CartWords.NoCart}\"));\n        }}\n    }}");
        L("    let row = CartRow { id, buyer, status: status.unwrap_or_default().trim().to_string(), currency: currency.trim().to_string() };");
        L($"    if need_open && !row.status.eq_ignore_ascii_case(\"{CartWords.Open}\") {{");
        L("        return Err(closed());");
        L("    }");
        L("    Ok(row)");
        L("}");
        L();
        L("async fn touch(pool: &Pool, id: i64) -> ApiResult<()> {");
        if (s.Touched is { } touched)
        {
            L($"    let mut builder = {Start($"UPDATE {cart.Table} SET {Q(touched)} = ")};");
            L($"    builder.push_bind({Now(cart, touched)}){Push($" WHERE {Q(s.Key)} = ")}.push_bind(id);");
            L("    builder.build().execute(pool).await?;");
        }
        else
            L("    let _ = (pool, id);");
        L("    Ok(())");
        L("}");
        L();

        // ---- price ----
        string productType = Bare(item.FieldOf(s.ItemProduct).Type);
        L($"/// Today's price of a product for the quantity{(s.Prices is null ? "" : " (the price list of the cart's currency, else the product's own price)")}; None when there is none.");
        L($"async fn price_of(pool: &Pool, currency: &str, {(access?.Group is null ? "" : "buyer: Option<i64>, ")}product: i64, quantity: f64{inner}) -> ApiResult<Option<f64>> {{");
        if (access?.Group is not null)
            L(s.Prices is null ? "    let _ = buyer;" : "    let group = buyer_group(pool, buyer).await?;");
        if (called && !pricesLimited)
            L("    let _ = caller;");
        if (s.Prices is { } prices)
        {
            var priceTable = RustTable.Of(s.Prices.Table, project);
            var field = priceTable.FieldOf(prices.Price);
            string itemType = Bare(priceTable.FieldOf(prices.Item).Type);
            string allowedKeys = "None";
            if (pricesLimited)
            {
                var priceKey = s.Prices.Key;
                string keyType = Bare(priceTable.FieldOf(priceKey).Type);
                L($"    let mut builder = {Start($"SELECT {Int(priceKey)} FROM {priceTable.Table} WHERE 1 = 1")};");
                b.Append(Narrow(prices.Owner, Tenant.TenantPlan.OwnedBy(prices.Table, project)?.Column));
                if (prices.ListOwner is { } listOwner)
                {
                    var priceLists = RustTable.Of(prices.ListTable, project);
                    L($"    builder{Push($" AND {Q(prices.List)} IN (SELECT {Q(prices.ListKey)} FROM {priceLists.Table} WHERE 1 = 1")};");
                    b.Append(Narrow(listOwner, null));
                    L("    builder.push(\")\");");
                }
                L($"    let allowed: Vec<{keyType}> = builder.build_query_scalar::<i64>().fetch_all(pool).await?.into_iter().map(|key| key as {keyType}).collect();");
                allowedKeys = "Some(&allowed)";
            }
            L($"    if let Some(row) = crate::routes::{priceTable.Module}::find_price(pool, product as {itemType}, quantity, chrono::Local::now().date_naive(), &currency.to_uppercase(), {(access?.Group is null ? "None" : "group.as_deref()")}, {allowedKeys}).await? {{");
            L(field.IsOption ? $"        return Ok(row.{field.Name}.map(|price| price.to_string().parse().unwrap_or_default()));" : $"        return Ok(Some(row.{field.Name}.to_string().parse().unwrap_or_default()));");
            L("    }");
        }
        else
            L("    let _ = (currency, quantity);");
        if (s.Price is null)
            L("    let _ = (pool, product);\n    Ok(None)");
        else
        {
            L($"    let mut builder = {Start($"SELECT {Real(s.Price)} FROM {product.Table} WHERE {Q(s.ProductKey)} = ")};");
            L("    builder.push_bind(product);");
            L("    Ok(builder.build_query_scalar::<Option<f64>>().fetch_optional(pool).await?.flatten())");
        }
        L("}");
        L();

        // ---- the order rule of a cart line ----
        var cartRule = OrderQuantityPlan.IsLineTable(s.Item.TableName, project) ? OrderQuantityPlan.For(s.Item, project, database) : null;
        var lineRule = o is not null && OrderQuantityPlan.IsLineTable(o.Line.TableName, project) ? OrderQuantityPlan.For(o.Line, project, database) : null;
        var rule = cartRule ?? lineRule;
        L("/// Why the product's order rule does not allow the quantity, or None.");
        // a tenant-owned product's rule is read within the caller's tenant
        bool ruleByTenant = rule?.ProductTenant is not null && called;
        L($"async fn rule_refusal(pool: &Pool, cart: &CartRow, product: i64, quantity: f64{(ruleByTenant ? inner : "")}) -> ApiResult<Option<String>> {{");
        if (rule is null)
            L("    let _ = (pool, cart, product, quantity);\n    Ok(None)");
        else
        {
            var ruled = RustTable.Of(rule.Line, project);
            string link = Bare(ruled.FieldOf(rule.Link).Type);
            string context = "";
            if (rule.Prices is { } source)
            {
                string contextType = Bare(ruled.FieldOf(source.Context).Type);
                // the cart line leads to the cart's currency; an order line of a new order has no row to read it from
                context = cartRule is null ? ", None" : source.Parent is null ? ", Some(cart.currency.clone())" : $", Some(cart.id as {contextType})";
            }
            if (rule.Prices is null || cartRule is null)
                L("    let _ = cart;");
            string within = ruleByTenant ? ", caller.user()?.tenant_id" : "";
            L($"    let rule = crate::routes::{ruled.Module}::order_rule_of(pool, Some(product as {link}){within}{context}).await?;");
            L($"    Ok(if rule.allows(quantity) {{ None }} else {{ Some(format!(\"{OrderQuantityWords.Refused}{{}}.\", rule.text)) }})");
        }
        L("}");
        L();

        // ---- put ----
        L("/// Sets the quantity of a product in the cart at today's price, adding the line when the cart has none. Answers why not, or None.");
        L($"async fn put_product(pool: &Pool, cart: &CartRow, product: i64, quantity: f64{(units is null ? "" : ", unit: Option<&str>")}{inner}) -> ApiResult<Option<String>> {{");
        L($"    if quantity <= 0.0 {{\n        return Ok(Some(\"{CartWords.QuantityPositive}\".to_string()));\n    }}");
        if (units is not null)
            L("    let unit = unit.map(str::trim).filter(|code| !code.is_empty());");
        if (s.WholeQuantities)
            L($"    if {(units is null ? "" : "unit.is_none() && (")}quantity.fract() != 0.0 || quantity > f64::from(i32::MAX){(units is null ? "" : ")")} {{\n        return Ok(Some(\"{CartWords.QuantityWhole}\".to_string()));\n    }}");
        L($"    let mut builder = {Start($"SELECT COUNT(*) FROM {product.Table} WHERE {Q(s.ProductKey)} = ")};");
        L("    builder.push_bind(product);");
        b.Append(Narrow(s.ProductOwner, s.ProductTenant, via: s.ProductThrough));
        L($"    if builder.build_query_scalar::<i64>().fetch_one(pool).await? == 0 {{\n        return Ok(Some(\"{CartWords.NoProduct}\".to_string()));\n    }}");
        if (units is not null)
        {
            // a unit the product has gives the quantity of the base unit, which is what is priced; the order rule judges the quantity in the unit
            var pack = units.Pack;
            L("    let entered = quantity;");
            L("    let mut quantity = quantity;");
            L("    let mut unit_id: Option<i64> = None;");
            L("    let mut pack_held = 1.0;");
            L("    if let Some(code) = unit {");
            L($"        let mut builder = {Start($"SELECT CAST(p.{Q(pack.Unit)} AS {big}), CAST(p.{Q(pack.Quantity)} AS {real}) FROM {RustTable.Of(pack.Table, project).Table} p INNER JOIN {RustTable.Of(pack.UnitTable, project).Table} u ON u.{Q(pack.UnitKey)} = p.{Q(pack.Unit)} WHERE p.{Q(pack.Item)} = ")};");
            L($"        builder.push_bind(product){Push($" AND LOWER(CAST(u.{Q(pack.UnitCode)} AS {text})) = ")}.push_bind(code.to_lowercase());");
            L("        let found = builder.build_query_as::<(i64, f64)>().fetch_optional(pool).await?.filter(|found| found.1 > 0.0);");
            L($"        let Some((id, held)) = found else {{ return Ok(Some(\"{Units.UnitWords.Unknown}\".to_string())) }};");
            L("        let stored = entered * held;");
            L($"        let mut allowed = {(units.Quantity.IsFractionalColumn ? "true" : "false")};");
            if (pack.Fractions is not null)
            {
                L($"        let mut builder = {Start($"SELECT {Q(pack.Fractions)} FROM {RustTable.Of(pack.ItemTable, project).Table} WHERE {Q(pack.ItemKey)} = ")};");
                L("        builder.push_bind(product);");
                L("        if builder.build_query_as::<(bool,)>().fetch_optional(pool).await?.is_some_and(|found| !found.0) {");
                L("            allowed = false;");
                L("        }");
            }
            L("        if (stored - stored.round()).abs() > 1e-9 && !allowed {");
            L($"            return Ok(Some(\"{Units.UnitWords.Fraction}\".to_string()));");
            L("        }");
            L("        (unit_id, pack_held, quantity) = (Some(id), held, stored);");
            L("    }");
        }
        L($"    let Some(price) = price_of(pool, &cart.currency, {(access?.Group is null ? "" : "cart.buyer, ")}product, quantity{hand}).await? else {{ return Ok(Some(\"{CartWords.NoPrice}\".to_string())) }};");
        if (units is not null)
        {
            L($"    let pack_price = unit_id.map(|_| money(price * pack_held));");
            L($"    let mut builder = {Start($"SELECT {Int(s.ItemKey)}, {Real(s.Quantity)}, {Int(units.Unit)}, {Real(units.Entered)} FROM {item.Table} WHERE {Q(s.ItemCart)} = ")};");
        }
        else
            L($"    let mut builder = {Start($"SELECT {Int(s.ItemKey)}, {Real(s.Quantity)} FROM {item.Table} WHERE {Q(s.ItemCart)} = ")};");
        L($"    builder.push_bind(cart.id){Push($" AND {Q(s.ItemProduct)} = ")}.push_bind(product);");
        if (units is null)
        {
            L("    let line = builder.build_query_as::<(i64, f64)>().fetch_optional(pool).await?;");
            L("    if line.is_none_or(|(_, held)| (held - quantity).abs() > 1e-9) {");
            L($"        if let Some(why) = rule_refusal(pool, cart, product, quantity{(ruleByTenant ? hand : "")}).await? {{");
        }
        else
        {
            L("    let line = builder.build_query_as::<(i64, f64, Option<i64>, Option<f64>)>().fetch_optional(pool).await?;");
            L("    let judged = if unit_id.is_some() { entered } else { quantity };");
            L("    if line.is_none_or(|(_, held, held_unit, held_entered)| (held - quantity).abs() > 1e-9 || held_unit != unit_id || (held_entered.unwrap_or(-1.0) - unit_id.map_or(-1.0, |_| entered)).abs() > 1e-9) {");
            L($"        if let Some(why) = rule_refusal(pool, cart, product, judged{(ruleByTenant ? hand : "")}).await? {{");
        }
        L("            return Ok(Some(why));");
        L("        }");
        L("    }");
        L("    match line {");
        L(units is null ? "        Some((key, _)) => {" : "        Some((key, ..)) => {");
        L($"            let mut builder = {Start($"UPDATE {item.Table} SET {Q(s.Quantity)} = ")};");
        string unitUpdate = units is null ? "" : Push($", {Q(units.Unit)} = ") + ".push_bind(unit_id)" + Push($", {Q(units.Entered)} = ") + ".push_bind(unit_id.map(|_| entered))"
            + (units.PerUnit is null ? "" : Push($", {Q(units.PerUnit)} = ") + ".push_bind(pack_price)");
        L($"            builder.push_bind({Amount(s.Quantity, "quantity")}){Push($", {Q(s.UnitPrice)} = ")}.push_bind(price){unitUpdate}{Push($" WHERE {Q(s.ItemKey)} = ")}.push_bind(key);");
        L("            builder.build().execute(pool).await?;");
        L("        }");
        L("        None => {");
        var columns = new List<ColumnModel> { s.ItemCart, s.ItemProduct, s.Quantity, s.UnitPrice };
        if (s.Added is not null)
            columns.Add(s.Added);
        if (s.ItemTenant is not null)
            columns.Add(s.ItemTenant);
        if (units is not null)
        {
            columns.Add(units.Unit);
            columns.Add(units.Entered);
            if (units.PerUnit is not null)
                columns.Add(units.PerUnit);
        }
        L($"            let mut builder = {Start($"INSERT INTO {item.Table} ({string.Join(", ", columns.Select(Q))}) VALUES (")};");
        L("            let mut values = builder.separated(\", \");");
        L("            values.push_bind(cart.id);");
        L("            values.push_bind(product);");
        L($"            values.push_bind({Amount(s.Quantity, "quantity")});");
        L("            values.push_bind(price);");
        if (s.Added is { } added)
            L($"            values.push_bind({Now(item, added)});");
        if (s.ItemTenant is not null)
            L("            values.push_bind(caller.user()?.tenant_id);");
        if (units is not null)
        {
            L("            values.push_bind(unit_id);");
            L("            values.push_bind(unit_id.map(|_| entered));");
            if (units.PerUnit is not null)
                L("            values.push_bind(pack_price);");
        }
        L("            values.push_unseparated(\")\");");
        L("            builder.build().execute(pool).await?;");
        L("        }");
        L("    }");
        L("    touch(pool, cart.id).await?;");
        L("    Ok(None)");
        L("}");
        L();

        // ---- view ----
        L("async fn view(pool: &Pool, cart: &CartRow) -> ApiResult<CartView> {");
        string number = s.Number is null ? "''" : $"COALESCE(p.{Q(s.Number)}, '')";
        string description = s.Description is null ? "''" : s.DescriptionFallback is { } alt ? $"COALESCE(NULLIF(p.{Q(s.Description)}, ''), p.{Q(alt)}, '')" : $"COALESCE(p.{Q(s.Description)}, '')";
        string available = s.Stock is not { } stock ? $"CAST(NULL AS {big})"
            : stock.Place is null
                ? $"(SELECT CAST(k.{Q(stock.OnHand)} - k.{Q(stock.Reserved)} AS {big}) FROM {RustTable.Of(stock.Level, project).Table} k WHERE k.{Q(stock.Item)} = l.{Q(s.ItemProduct)} LIMIT 1)"
                : $"(SELECT CAST(SUM(k.{Q(stock.OnHand)} - k.{Q(stock.Reserved)}) AS {big}) FROM {RustTable.Of(stock.Level, project).Table} k WHERE k.{Q(stock.Item)} = l.{Q(s.ItemProduct)})";
        string unitSelect = units is null ? "" : $", CAST(un.{Q(units.Pack.UnitCode)} AS {text}), CAST(l.{Q(units.Entered)} AS {real}), {(units.PerUnit is null ? $"CAST(NULL AS {real})" : $"CAST(l.{Q(units.PerUnit)} AS {real})")}";
        string unitJoin = units is null ? "" : $" LEFT JOIN {RustTable.Of(units.Pack.UnitTable, project).Table} un ON un.{Q(units.Pack.UnitKey)} = l.{Q(units.Unit)}";
        string Optional(ColumnModel? column) => column is null ? $"CAST(NULL AS {text})" : $"CAST(l.{Q(column)} AS {text})";
        string customSelect = custom is null ? "" : $", CAST(l.{Q(s.ItemKey)} AS {big}), {Optional(custom.Name)}, {Optional(custom.Maker)}, {Optional(custom.Note)}, {Optional(custom.Image)}";
        string select = $"SELECT CAST(l.{Q(s.ItemProduct)} AS {big}), {number}, {description}, CAST(l.{Q(s.Quantity)} AS {real}), CAST(l.{Q(s.UnitPrice)} AS {real}), {available}{unitSelect}{customSelect} FROM {item.Table} l {(custom is null ? "INNER" : "LEFT")} JOIN {product.Table} p ON p.{Q(s.ProductKey)} = l.{Q(s.ItemProduct)}{unitJoin} WHERE l.{Q(s.ItemCart)} = ";
        string noteInit = (s.Note is null ? "" : ", note: None") + (s.Availability ? ", availability: None" : "");
        L($"    let mut builder = {Start(select)};");
        L($"    builder.push_bind(cart.id){Push($" ORDER BY l.{Q(s.ItemKey)}")};");
        if (custom is not null)
        {
            L("    let rows = builder.build_query_as::<(Option<i64>, String, String, f64, f64, Option<i64>, i64, Option<String>, Option<String>, Option<String>, Option<String>)>().fetch_all(pool).await?;");
            L(s.Note is null && !s.Availability ? "    let lines: Vec<CartLine> = rows" : "    let mut lines: Vec<CartLine> = rows");
            L("        .into_iter()");
            L("        .map(|(product, number, description, quantity, unit_price, available, line, name, manufacturer, note, image)| {");
            L("            let name = name.unwrap_or_default();");
            L("            let (description, custom) = if product.is_none() { (name.clone(), Some(CartCustomLine { line, name, manufacturer, note, image })) } else { (description, None) };");
            L("            CartLine { product, number, description, quantity, unit_price, line_total: money(quantity * unit_price), available, custom" + noteInit + " }");
            L("        })");
        }
        else if (units is null)
        {
            L("    let rows = builder.build_query_as::<(i64, String, String, f64, f64, Option<i64>)>().fetch_all(pool).await?;");
            L(s.Note is null && !s.Availability ? "    let lines: Vec<CartLine> = rows" : "    let mut lines: Vec<CartLine> = rows");
            L("        .into_iter()");
            L("        .map(|(product, number, description, quantity, unit_price, available)| CartLine { product, number, description, quantity, unit_price, line_total: money(quantity * unit_price), available" + noteInit + " })");
        }
        else
        {
            L("    let rows = builder.build_query_as::<(i64, String, String, f64, f64, Option<i64>, Option<String>, Option<f64>, Option<f64>)>().fetch_all(pool).await?;");
            L(s.Note is null && !s.Availability ? "    let lines: Vec<CartLine> = rows" : "    let mut lines: Vec<CartLine> = rows");
            L("        .into_iter()");
            L("        .map(|(product, number, description, quantity, unit_price, available, unit, unit_quantity, pack_price)| CartLine { product, number, description, quantity, unit_price, line_total: money(quantity * unit_price), available, unit, unit_quantity, pack_price" + noteInit + " })");
        }
        L("        .collect();");
        if (s.Availability)
        {
            string lookup = $"crate::routes::{product.Module}::catalog_availability(pool, &lines.iter().filter_map(|line| {(custom is null ? "Some(line.product)" : "line.product")}).collect::<Vec<i64>>()).await?";
            if (branch)
            {
                L("    let shown = match HEADERS.try_with(|headers| headers.clone()) {");
                L("        Ok(headers) => crate::tenancy::availability_on(pool, &headers).await?,");
                L("        Err(_) => true,");
                L("    };");
                L($"    let sentences = if shown {{ {lookup} }} else {{ Default::default() }};");
            }
            else
                L($"    let sentences = {lookup};");
            L("    for line in &mut lines {");
            L($"        line.availability = {(custom is null ? "sentences.get(&line.product)" : "line.product.and_then(|held| sentences.get(&held))")}.cloned();");
            L("    }");
        }
        if (s.Note is { } noteColumn)
        {
            // the note of each line, read apart so the line queries stay as they are
            L($"    let mut builder = {Start($"SELECT CAST(l.{Q(s.ItemProduct)} AS {big}), CAST(l.{Q(noteColumn)} AS {text}) FROM {item.Table} l WHERE l.{Q(s.ItemCart)} = ")};");
            L($"    builder.push_bind(cart.id){Push($" AND l.{Q(s.ItemProduct)} IS NOT NULL AND l.{Q(noteColumn)} IS NOT NULL")};");
            L("    let notes = builder.build_query_as::<(i64, String)>().fetch_all(pool).await?;");
            L("    for line in &mut lines {");
            L($"        line.note = notes.iter().find(|(held, _)| {(custom is null ? "*held == line.product" : "Some(*held) == line.product")}).map(|(_, note)| note.clone());");
            L("    }");
        }
        string currencyOut = s.Currency is null ? "None" : "Some(cart.currency.clone())";
        L($"    Ok(CartView {{ id: cart.id, customer: cart.buyer, status: cart.status.clone(), currency: {currencyOut}, total: money(lines.iter().map(|line| line.line_total).sum()), lines }})");
        L("}");
        L();

        // ---- numbers ----
        var main = s.Number is not null && s.MatchColumns.Contains(s.Number) ? s.Number : s.MatchColumns[0];
        var others = s.MatchColumns.Where(c => c != main).ToList();
        L("/// The products a number names: its own number first, then the other numbers a product is known by.");
        L($"async fn matching(pool: &Pool, number: &str{inner}) -> ApiResult<Vec<i64>> {{");
        if (called && !productsLimited)
            L("    let _ = caller;");
        L("    let wanted = number.trim().to_lowercase();");
        L($"    let mut builder = {Start($"SELECT {Int(s.ProductKey)} FROM {product.Table} WHERE LOWER({Q(main)}) = ")};");
        L("    builder.push_bind(wanted.clone());");
        b.Append(Narrow(s.ProductOwner, s.ProductTenant, via: s.ProductThrough));
        string take = project.QuickOrderChoices ? CartWords.ChoiceLimit.ToString() : "2";
        L($"    builder{Push($" LIMIT {take}")};");
        L("    let mut found = builder.build_query_scalar::<i64>().fetch_all(pool).await?;");
        if (others.Count > 0)
        {
            L("    if found.is_empty() {");
            L($"        let mut builder = {Start($"SELECT {Int(s.ProductKey)} FROM {product.Table} WHERE (LOWER({Q(others[0])}) = ")};");
            L("        builder.push_bind(wanted.clone());");
            foreach (var other in others.Skip(1))
                L($"        builder{Push($" OR LOWER({Q(other)}) = ")}.push_bind(wanted.clone());");
            L("        builder.push(\")\");");
            b.Append(Narrow(s.ProductOwner, s.ProductTenant, "        ", s.ProductThrough));
            L($"        builder{Push($" LIMIT {take}")};");
            L("        found = builder.build_query_scalar::<i64>().fetch_all(pool).await?;");
            L("    }");
        }
        if (s.Numbers is { } known)
        {
            var numbers = RustTable.Of(known.Table, project);
            L("    if found.is_empty() {");
            L($"        let mut builder = {Start($"SELECT DISTINCT CAST({Q(known.Link)} AS {big}) FROM {numbers.Table} WHERE LOWER({Q(known.Value)}) = ")};");
            L("        builder.push_bind(wanted);");
            if (known.Type is not null)
            {
                L($"        builder{Push($" AND {Q(known.Type)} IN (SELECT {Q(known.TypeKey!)} FROM {RustTable.Of(known.TypeTable!, project).Table} WHERE {Q(known.Searched!)} = ")};");
                L("        builder.push_bind(true);");
                L("        builder.push(\")\");");
            }
            if (productsLimited)
            {
                L($"        builder{Push($" AND {Q(known.Link)} IN (SELECT {Q(s.ProductKey)} FROM {product.Table} WHERE 1 = 1")};");
                b.Append(Narrow(s.ProductOwner, s.ProductTenant, "        ", s.ProductThrough));
                L("        builder.push(\")\");");
            }
            L($"        builder{Push($" LIMIT {take}")};");
            L("        found = builder.build_query_scalar::<i64>().fetch_all(pool).await?;");
            L("    }");
        }
        L("    Ok(found)");
        L("}");
        L();
        string listText = units is null ? ListText : ListWithUnits(ListText);
        if (custom is not null)
            listText = CustomPaste(listText);
        if (project.QuickOrderChoices)
        {
            string makerSelect = s.Makers is { } mk ? $"CAST(p.{Q(mk.Maker)} AS {text})" : $"CAST(NULL AS {text})";
            L("/// A product a pasted number names, for the buyer to pick when it names more than one.");
            L("#[derive(Serialize)]");
            L("struct Choice {");
            L("    product: i64,");
            L("    number: String,");
            L("    description: String,");
            L("    manufacturer: Option<String>,");
            L("}");
            L();
            L("/// The products a held line may be: what the buyer needs to tell them apart.");
            L("async fn held_choices(pool: &Pool, ids: &[i64]) -> ApiResult<Vec<Choice>> {");
            L("    let mut ids = ids.to_vec();");
            L("    ids.sort();");
            L("    let mut choices = Vec::new();");
            L("    for id in ids {");
            L($"        let mut builder = {Start($"SELECT CAST(p.{Q(s.ProductKey)} AS {big}), {number}, {description}, {makerSelect} FROM {product.Table} p WHERE p.{Q(s.ProductKey)} = ")};");
            L("        builder.push_bind(id);");
            L("        if let Some((product, number, description, manufacturer)) = builder.build_query_as::<(i64, String, String, Option<String>)>().fetch_optional(pool).await? {");
            L("            choices.push(Choice { product, number, description, manufacturer });");
            L("        }");
            L("    }");
            L("    Ok(choices)");
            L("}");
            L();
            listText = HeldChoices(listText);
        }
        L(TemplateText.FillAll(listText, ("§W_MIXED", CartWords.MixedUnits), ("§W_NOQUANTITY", CartWords.NoQuantity), ("§W_ZEROQUANTITY", CartWords.ZeroQuantity), ("§W_NOMATCH", CartWords.NoMatch), ("§W_MANY", CartWords.ManyMatches), ("§W_TOOMANY", CartWords.TooMany), ("§IN", inner), ("§HAND", hand)));

        // ---- routes ----
        // a person who is a buyer acts for that buyer only
        void Customer()
        {
            if (person is not null)
                L($"    let asked = match own_buyer(&pool, &caller).await? {{\n        Some(mine) if query.customer.is_some_and(|c| c != mine) => return Err(unknown(\"{CartWords.NoBuyer}\")),\n        Some(mine) => Some(mine),\n        None => query.customer,\n    }};");
            else
                L("    let asked = query.customer;");
            L($"    let Some(customer) = asked else {{ return Err(invalid(\"{CartWords.NeedsBuyer}\")) }};");
        }
        void BuyerExists()
        {
            L($"    let mut builder = {Start($"SELECT COUNT(*) FROM {buyer.Table} WHERE {Q(s.BuyerKey)} = ")};");
            L("    builder.push_bind(customer);");
            b.Append(Narrow(s.OwnerThrough?.Owner, s.BuyerTenant));
        }
        L($"async fn open_cart(State(pool): State<Pool>, {param}Query(query): Query<OpenQuery>) -> ApiResult<Json<CartView>> {{");
        if (hides)
            L("    need_prices(&pool, caller.user.as_ref()).await?;");
        Customer();
        if (s.Tenant is not null)
            L($"    if caller.user()?.tenant_id.is_none() {{\n        return Err(invalid(\"{CartWords.NeedsTenant}\"));\n    }}");
        BuyerExists();
        L($"    if builder.build_query_scalar::<i64>().fetch_one(&pool).await? == 0 {{\n        return Err(unknown(\"{CartWords.NoBuyer}\"));\n    }}");
        L($"    let mut builder = {Start($"SELECT {Int(s.Key)} FROM {cart.Table} WHERE {Q(s.Buyer)} = ")};");
        L($"    builder.push_bind(customer){Push($" AND {Q(s.Status)} = {StatusSql(CartWords.Open)}")};");
        b.Append(Narrow(s.Owner, s.Tenant, via: s.OwnerThrough));
        L($"    builder{Push($" ORDER BY {Q(s.Key)} DESC LIMIT 1")};");
        L("    let id = match builder.build_query_scalar::<i64>().fetch_optional(&pool).await? {");
        L("        Some(id) => id,");
        L("        None => {");
        if (s.Owner is not null)
            L("            let Some(owner) = caller.user()?.owner_id else { return Err(invalid(\"Your sign-in names no owner.\")) };");
        var cartColumns = new List<ColumnModel> { s.Buyer, s.Status };
        var cartValues = new List<string> { "customer", StatusBind(CartWords.Open) };
        if (s.Currency is not null)
        {
            cartColumns.Add(s.Currency);
            cartValues.Add($"query.currency.as_deref().map(str::trim).filter(|c| !c.is_empty()).unwrap_or(\"{currencyDefault}\").to_uppercase()");
        }
        if (s.Created is not null)
        {
            cartColumns.Add(s.Created);
            cartValues.Add(Now(cart, s.Created));
        }
        if (s.Touched is not null && s.Touched != s.Created)
        {
            cartColumns.Add(s.Touched);
            cartValues.Add(Now(cart, s.Touched));
        }
        if (s.Owner is not null)
        {
            cartColumns.Add(s.Owner);
            cartValues.Add("owner");
        }
        if (s.Tenant is not null)
        {
            cartColumns.Add(s.Tenant);
            cartValues.Add("caller.user()?.tenant_id");
        }
        b.Append(Insert(cart.Table, cartColumns.Select(Q), cartValues, Q(s.Key), "&pool", "            ", mySql, big, "key"));
        L("            key");
        L("        }");
        L("    };");
        L($"    let cart = find_cart(&pool, id, false{pass}).await?;");
        L("    Ok(Json(view(&pool, &cart).await?))");
        L("}");
        L();
        if (person is not null)
        {
            L($"async fn own(State(pool): State<Pool>, {param.TrimEnd(' ', ',')}) -> ApiResult<Json<serde_json::Value>> {{");
            if (hides)
                L("    need_prices(&pool, caller.user.as_ref()).await?;");
            L("    Ok(Json(serde_json::json!({ \"customer\": own_buyer(&pool, &caller).await? })))");
            L("}");
            L();
        }

        // ---- choices ----
        string orderRow = "OrderChoice", dateType = o?.PlacedOn is null ? "String" : Qualified(Bare(RustTable.Of(o.Table, project).FieldOf(o.PlacedOn).Type));
        L("#[derive(Serialize)]");
        L($"struct {orderRow} {{");
        L("    id: i64,");
        L("    #[serde(skip_serializing_if = \"Option::is_none\")]");
        L("    number: Option<String>,");
        L("    #[serde(rename = \"placedOn\")]");
        L($"    placed_on: Option<{dateType}>,");
        L("    total: Option<f64>,");
        L("}");
        L();
        L("/// What a customer's cart can be filled from: the orders and the saved lists.");
        L($"async fn choices(State(pool): State<Pool>, {param}Query(query): Query<OpenQuery>) -> ApiResult<Json<Choices>> {{");
        if (hides)
            L("    need_prices(&pool, caller.user.as_ref()).await?;");
        if (called && person is null && o?.Owner is null && o?.Tenant is null && lists?.Owner is null && lists?.Tenant is null && o?.Through is null && lists?.Through is null)
            L("    let _ = &caller;");
        Customer();
        if (o is not null)
        {
            var order = RustTable.Of(o.Table, project);
            string placed = o.PlacedOn is null ? "NULL" : Q(o.PlacedOn);
            string total = o.Total is null ? $"CAST(NULL AS {real})" : Real(o.Total);
            L($"    let mut builder = {Start($"SELECT {Int(o.Key)}, {(o.Number is null ? $"CAST(NULL AS {text})" : Q(o.Number))}, {placed}, {total} FROM {order.Table} WHERE {Q(o.Buyer)} = ")};");
            L("    builder.push_bind(customer);");
            b.Append(Narrow(o.Owner, o.Tenant, via: o.Through));
            L($"    builder{Push($" ORDER BY {Q(o.Key)} DESC LIMIT 50")};");
            L($"    let orders = builder.build_query_as::<(i64, Option<String>, Option<{dateType}>, Option<f64>)>().fetch_all(&pool).await?.into_iter().map(|(id, number, placed_on, total)| OrderChoice {{ id, number, placed_on, total }}).collect();");
        }
        else
            L("    let _ = customer;\n    let orders = Vec::new();");
        if (lists is not null)
        {
            var list = RustTable.Of(lists.List, project);
            var listItem = RustTable.Of(lists.Item, project);
            L($"    let mut builder = {Start($"SELECT {Int(lists.Key)}, {Q(lists.Name)}, (SELECT COUNT(*) FROM {listItem.Table} i WHERE i.{Q(lists.ItemList)} = {list.Table}.{Q(lists.Key)}) FROM {list.Table} WHERE {Q(lists.Buyer)} = ")};");
            L("    builder.push_bind(customer);");
            b.Append(Narrow(lists.Owner, lists.Tenant, via: lists.Through));
            L($"    builder{Push($" ORDER BY {Q(lists.Name)}")};");
            L("    let lists = builder.build_query_as::<(i64, String, i64)>().fetch_all(&pool).await?.into_iter().map(|(id, name, lines)| ListChoice { id, name, lines }).collect();");
        }
        else
            L("    let lists = Vec::new();");
        L("    Ok(Json(Choices { orders, lists }))");
        L("}");
        L();

        L($"async fn read(State(pool): State<Pool>, {param}Path(id): Path<i64>) -> ApiResult<Json<CartView>> {{");
        L($"    let cart = find_cart(&pool, id, false{pass}).await?;");
        L("    Ok(Json(view(&pool, &cart).await?))");
        L("}");
        L();
        L($"async fn set_product(State(pool): State<Pool>, {param}Path((id, product)): Path<(i64, i64)>, ApiJson(body): ApiJson<CartQuantity>) -> ApiResult<Json<CartView>> {{");
        L($"    let cart = find_cart(&pool, id, true{pass}).await?;");
        L($"    if let Some(why) = put_product(&pool, &cart, product, body.quantity{(units is null ? "" : ", body.unit.as_deref()")}{pass}).await? {{");
        L($"        return Err(if why == \"{CartWords.NoProduct}\" {{ unknown(&why) }} else {{ invalid(&why) }});");
        L("    }");
        L("    Ok(Json(view(&pool, &cart).await?))");
        L("}");
        L();
        L($"async fn remove_product(State(pool): State<Pool>, {param}Path((id, product)): Path<(i64, i64)>) -> ApiResult<Json<CartView>> {{");
        L($"    let cart = find_cart(&pool, id, true{pass}).await?;");
        L($"    let mut builder = {Start($"DELETE FROM {item.Table} WHERE {Q(s.ItemCart)} = ")};");
        L($"    builder.push_bind(cart.id){Push($" AND {Q(s.ItemProduct)} = ")}.push_bind(product);");
        L("    if builder.build().execute(&pool).await?.rows_affected() > 0 {");
        L("        touch(&pool, cart.id).await?;");
        L("    }");
        L("    Ok(Json(view(&pool, &cart).await?))");
        L("}");
        L();
        if (project.CartSaveForLater && lists is not null)
        {
            var saved = RustTable.Of(lists.List, project);
            var savedItem = RustTable.Of(lists.Item, project);
            string listName = CartCustomColumns.Limit(lists.Name) is > 0 and var nameLimit && nameLimit < CartWords.SavedListName.Length ? CartWords.SavedListName[..nameLimit] : CartWords.SavedListName;
            L("/// Moves a line of an open cart into the buyer's saved list, made when the buyer has none, in one transaction.");
            L($"async fn save_for_later(State(pool): State<Pool>, {param}Path((id, product)): Path<(i64, i64)>) -> ApiResult<Json<CartView>> {{");
            L($"    let cart = find_cart(&pool, id, true{pass}).await?;");
            L($"    let Some(buyer) = cart.buyer else {{ return Err(invalid(\"{CartWords.NeedsSignIn}\")) }};");
            L($"    let mut builder = {Start($"SELECT {Real(s.Quantity)} FROM {item.Table} WHERE {Q(s.ItemCart)} = ")};");
            L($"    builder.push_bind(cart.id){Push($" AND {Q(s.ItemProduct)} = ")}.push_bind(product);");
            L($"    let Some(quantity) = builder.build_query_scalar::<f64>().fetch_optional(&pool).await? else {{ return Err(unknown(\"{CartWords.NotInCart}\")) }};");
            L("    let mut transaction = pool.begin().await?;");
            L($"    let mut builder = {Start($"SELECT {Int(lists.Key)} FROM {saved.Table} WHERE {Q(lists.Buyer)} = ")};");
            L($"    builder.push_bind(buyer){Push($" AND {Q(lists.Name)} = ")}.push_bind(\"{listName}\"){Push(" ORDER BY 1 LIMIT 1")};");
            L("    let existing = builder.build_query_scalar::<i64>().fetch_optional(&mut *transaction).await?;");
            L("    let list_id = match existing {");
            L("        Some(found) => found,");
            L("        None => {");
            b.Append(Insert(saved.Table, [Q(lists.Buyer), Q(lists.Name)], ["buyer", $"\"{listName}\""], Q(lists.Key), "&mut *transaction", "            ", mySql, big, "created"));
            L("            created");
            L("        }");
            L("    };");
            L($"    let mut builder = {Start($"SELECT {Int(lists.ItemKey)}, {Real(lists.Quantity)} FROM {savedItem.Table} WHERE {Q(lists.ItemList)} = ")};");
            L($"    builder.push_bind(list_id){Push($" AND {Q(lists.ItemProduct)} = ")}.push_bind(product);");
            L("    let held = builder.build_query_as::<(i64, f64)>().fetch_optional(&mut *transaction).await?;");
            L("    if let Some((key, held)) = held {");
            L($"        let mut builder = {Start($"UPDATE {savedItem.Table} SET {Q(lists.Quantity)} = ")};");
            L($"        builder.push_bind({(lists.Quantity.IsIntegerColumn ? "(held + quantity) as i64" : "held + quantity")}){Push($" WHERE {Q(lists.ItemKey)} = ")}.push_bind(key);");
            L("        builder.build().execute(&mut *transaction).await?;");
            L("    } else {");
            L($"        let mut builder = {Start($"INSERT INTO {savedItem.Table} ({Q(lists.ItemList)}, {Q(lists.ItemProduct)}, {Q(lists.Quantity)}) VALUES (")};");
            L("        let mut values = builder.separated(\", \");");
            L("        values.push_bind(list_id);");
            L("        values.push_bind(product);");
            L($"        values.push_bind({Amount(lists.Quantity, "quantity")});");
            L("        values.push_unseparated(\")\");");
            L("        builder.build().execute(&mut *transaction).await?;");
            L("    }");
            L($"    let mut builder = {Start($"DELETE FROM {item.Table} WHERE {Q(s.ItemCart)} = ")};");
            L($"    builder.push_bind(cart.id){Push($" AND {Q(s.ItemProduct)} = ")}.push_bind(product);");
            L("    builder.build().execute(&mut *transaction).await?;");
            L("    transaction.commit().await?;");
            L("    touch(&pool, cart.id).await?;");
            L("    Ok(Json(view(&pool, &cart).await?))");
            L("}");
            L();
        }
        if (project.CartLineActions)
        {
            L("/// Removes every line of an open cart.");
            L($"async fn remove_all(State(pool): State<Pool>, {param}Path(id): Path<i64>) -> ApiResult<Json<CartView>> {{");
            L($"    let cart = find_cart(&pool, id, true{pass}).await?;");
            L($"    let mut builder = {Start($"DELETE FROM {item.Table} WHERE {Q(s.ItemCart)} = ")};");
            L("    builder.push_bind(cart.id);");
            L("    builder.build().execute(&pool).await?;");
            L("    touch(&pool, cart.id).await?;");
            L("    Ok(Json(view(&pool, &cart).await?))");
            L("}");
            L();
            L("#[derive(Serialize)]");
            L("struct CartCount {");
            L("    lines: i64,");
            L("    quantity: f64,");
            L("}");
            L();
            L("/// How many lines the cart has and how much quantity they hold.");
            L($"async fn count(State(pool): State<Pool>, {param}Path(id): Path<i64>) -> ApiResult<Json<CartCount>> {{");
            L($"    let cart = find_cart(&pool, id, false{pass}).await?;");
            L($"    let mut builder = {Start($"SELECT COUNT(*), CAST(COALESCE(SUM({Q(s.Quantity)}), 0) AS {real}) FROM {item.Table} WHERE {Q(s.ItemCart)} = ")};");
            L("    builder.push_bind(cart.id);");
            L("    let (lines, quantity) = builder.build_query_as::<(i64, f64)>().fetch_one(&pool).await?;");
            L("    Ok(Json(CartCount { lines, quantity }))");
            L("}");
            L();
        }
        if (s.Note is { } noted)
        {
            int noteMax = CartCustomColumns.Limit(noted);
            L("/// The note as stored: trimmed, cut to the column, and none when empty.");
            L("fn cut_note(text: &str) -> Option<String> {");
            L(noteMax > 0 ? $"    let text: String = text.trim().chars().take({noteMax}).collect();" : "    let text = text.trim().to_string();");
            L("    let text = text.trim_end().to_string();");
            L("    if text.is_empty() { None } else { Some(text) }");
            L("}");
            L();
            L($"async fn set_note(State(pool): State<Pool>, {param}Path((id, product)): Path<(i64, i64)>, ApiJson(body): ApiJson<CartLineNote>) -> ApiResult<Json<CartView>> {{");
            L($"    let cart = find_cart(&pool, id, true{pass}).await?;");
            L($"    let mut builder = {Start($"SELECT COUNT(*) FROM {item.Table} WHERE {Q(s.ItemCart)} = ")};");
            L($"    builder.push_bind(cart.id){Push($" AND {Q(s.ItemProduct)} = ")}.push_bind(product);");
            L("    if builder.build_query_scalar::<i64>().fetch_one(&pool).await? == 0 {");
            L($"        return Err(unknown(\"{CartWords.NotInCart}\"));");
            L("    }");
            L($"    let mut builder = {Start($"UPDATE {item.Table} SET {Q(noted)} = ")};");
            L($"    builder.push_bind(body.note.as_deref().and_then(cut_note)){Push($" WHERE {Q(s.ItemCart)} = ")}.push_bind(cart.id){Push($" AND {Q(s.ItemProduct)} = ")}.push_bind(product);");
            L("    builder.build().execute(&pool).await?;");
            L("    touch(&pool, cart.id).await?;");
            L("    Ok(Json(view(&pool, &cart).await?))");
            L("}");
            L();
        }
        if (s.Makers is { } makers)
        {
            L($"async fn set_by_maker(State(pool): State<Pool>, {param}Path((id, code, number)): Path<(i64, String, String)>, ApiJson(body): ApiJson<CartQuantity>) -> ApiResult<Json<CartView>> {{");
            L($"    let mut builder = {Start($"SELECT {Int(s.ProductKey)} FROM {product.Table} WHERE LOWER({Q(makers.Maker)}) = ")};");
            L($"    builder.push_bind(code.trim().to_lowercase()){Push($" AND LOWER({Q(makers.Number)}) = ")}.push_bind(number.trim().to_lowercase());");
            b.Append(Narrow(s.ProductOwner, s.ProductTenant, via: s.ProductThrough));
            L($"    builder{Push(" LIMIT 2")};");
            L("    let found = builder.build_query_scalar::<i64>().fetch_all(&pool).await?;");
            L($"    let [key] = found[..] else {{ return Err(unknown(\"{CartWords.NoProduct}\")) }};");
            L($"    set_product(State(pool), {(called ? "caller, " : "")}Path((id, key)), ApiJson(body)).await");
            L("}");
            L();
        }
        L($"async fn quick_order(State(pool): State<Pool>, {param}Path(id): Path<i64>, ApiJson(body): ApiJson<CartPaste>) -> ApiResult<Json<CartResult>> {{");
        L($"    let cart = find_cart(&pool, id, true{pass}).await?;");
        L($"    fill_from_paste(&pool, &cart, body.text.as_deref().unwrap_or_default(){pass}).await.map(Json)");
        L("}");
        L();

        void CopyFrom(string function, string query, RustTable head, ColumnModel headKey, ColumnModel headBuyer, ColumnModel? headOwner, string missing, RustTable rows, ColumnModel link, ColumnModel productColumn, ColumnModel quantity, ColumnModel key, ColumnModel? headTenant, CartThrough? headVia, Units.UnitLineShape? lineUnits = null)
        {
            string shown = s.Number is null ? "''" : $"COALESCE(p.{Q(s.Number)}, '')";
            L($"async fn {function}(State(pool): State<Pool>, {param}Path(id): Path<i64>, Query(query): Query<FromQuery>) -> ApiResult<Json<CartResult>> {{");
            L($"    let cart = find_cart(&pool, id, true{pass}).await?;");
            if (guests)
                L($"    if cart.buyer.is_none() {{\n        return Err(invalid(\"{CartWords.NeedsBuyer}\"));\n    }}");
            L($"    let Some(from) = query.{query} else {{ return Err(unknown(\"{missing}\")) }};");
            L($"    let mut builder = {Start($"SELECT COUNT(*) FROM {head.Table} WHERE {Q(headKey)} = ")};");
            L($"    builder.push_bind(from){Push($" AND {Q(headBuyer)} = ")}.push_bind(cart.buyer);");
            b.Append(Narrow(headOwner, headTenant, via: headVia));
            L($"    if builder.build_query_scalar::<i64>().fetch_one(&pool).await? == 0 {{\n        return Err(unknown(\"{missing}\"));\n    }}");
            bool withUnits = units is not null && lineUnits is not null;
            string unitColumns = withUnits ? $", CAST(un.{Q(units!.Pack.UnitCode)} AS {text}), CAST(r.{Q(lineUnits!.Entered)} AS {real})" : "";
            string unitJoin = withUnits ? $" LEFT JOIN {RustTable.Of(units!.Pack.UnitTable, project).Table} un ON un.{Q(units.Pack.UnitKey)} = r.{Q(lineUnits!.Unit)}" : "";
            L($"    let mut builder = {Start($"SELECT {shown}, CAST(r.{Q(productColumn)} AS {big}), CAST(r.{Q(quantity)} AS {real}){unitColumns} FROM {rows.Table} r INNER JOIN {product.Table} p ON p.{Q(s.ProductKey)} = r.{Q(productColumn)}{unitJoin} WHERE r.{Q(link)} = ")};");
            L($"    builder.push_bind(from){Push($" ORDER BY r.{Q(key)}")};");
            if (withUnits)
            {
                L("    let found = builder.build_query_as::<(String, i64, f64, Option<String>, Option<f64>)>().fetch_all(&pool).await?;");
                L("    let wanted = found.into_iter().enumerate().map(|(index, (text, product, quantity, unit, entered))| (index + 1, text, product, entered.filter(|_| unit.is_some()).unwrap_or(quantity), unit)).collect();");
            }
            else
            {
                L("    let found = builder.build_query_as::<(String, i64, f64)>().fetch_all(&pool).await?;");
                L(units is null ? "    let wanted = found.into_iter().enumerate().map(|(index, (text, product, quantity))| (index + 1, text, product, quantity)).collect();" : "    let wanted = found.into_iter().enumerate().map(|(index, (text, product, quantity))| (index + 1, text, product, quantity, None)).collect();");
            }
            L($"    put_all(&pool, &cart, wanted, Vec::new(){pass}).await.map(Json)");
            L("}");
            L();
        }

        if (o is not null)
            CopyFrom("reorder", "order", RustTable.Of(o.Table, project), o.Key, o.Buyer, o.Owner, CartWords.NoOrder, RustTable.Of(o.Line, project), o.LineOrder, o.LineProduct, o.LineQuantity, o.LineKey, o.Tenant, o.Through, o.Units);
        if (lists is not null)
            CopyFrom("add_list", "list", RustTable.Of(lists.List, project), lists.Key, lists.Buyer, lists.Owner, CartWords.NoList, RustTable.Of(lists.Item, project), lists.ItemList, lists.ItemProduct, lists.Quantity, lists.ItemKey, lists.Tenant, lists.Through, lists.Units);

        // ---- checkout ----
        if (o is not null)
        {
            var order = RustTable.Of(o.Table, project);
            var line = RustTable.Of(o.Line, project);
            L("/// Turns the cart into an order and its lines in one transaction. A price that changed since a product was added is written to the cart and answered 409.");
            L($"async fn checkout(State(pool): State<Pool>, {param}Path(id): Path<i64>) -> ApiResult<Json<Ordered>> {{");
            L($"    let cart = find_cart(&pool, id, true{pass}).await?;");
            if (guests)
                L($"    if cart.buyer.is_none() {{\n        return Err(invalid(\"{CartWords.NeedsBuyer}\"));\n    }}");
            if (o.Tenant is not null || o.LineTenant is not null)
                L($"    if caller.user()?.tenant_id.is_none() {{\n        return Err(invalid(\"{CartWords.NeedsTenant}\"));\n    }}");
            string lineUnitSelect = units is null ? "" : $", {Int(units.Unit)}, {Real(units.Entered)}";
            L($"    let mut builder = {Start($"SELECT {Int(s.ItemKey)}, {Int(s.ItemProduct)}, {Real(s.Quantity)}, {Real(s.UnitPrice)}{lineUnitSelect} FROM {item.Table} WHERE {Q(s.ItemCart)} = ")};");
            L($"    builder.push_bind(cart.id){Push($"{(custom is null ? "" : $" AND {Q(s.ItemProduct)} IS NOT NULL")} ORDER BY {Q(s.ItemKey)}")};");
            L(units is null ? "    let lines = builder.build_query_as::<(i64, i64, f64, f64)>().fetch_all(&pool).await?;" : "    let lines = builder.build_query_as::<(i64, i64, f64, f64, Option<i64>, Option<f64>)>().fetch_all(&pool).await?;");
            if (custom is not null)
            {
                L($"    let mut builder = {Start($"SELECT CAST(l.{Q(s.Quantity)} AS {real}), {Optional(custom.Name)}, {Optional(custom.Maker)}, {Optional(custom.Note)}, {Optional(custom.Image)} FROM {item.Table} l WHERE l.{Q(s.ItemCart)} = ")};");
                L($"    builder.push_bind(cart.id){Push($" AND {Q(s.ItemProduct)} IS NULL ORDER BY {Q(s.ItemKey)}")};");
                L("    let customs = builder.build_query_as::<(f64, Option<String>, Option<String>, Option<String>, Option<String>)>().fetch_all(&pool).await?;");
            }
            if (s.Note is { } cartNote && s.NoteOrder is not null)
            {
                L($"    let mut builder = {Start($"SELECT CAST({Q(s.ItemProduct)} AS {big}), CAST({Q(cartNote)} AS {text}) FROM {item.Table} WHERE {Q(s.ItemCart)} = ")};");
                L($"    builder.push_bind(cart.id){Push($" AND {Q(s.ItemProduct)} IS NOT NULL AND {Q(cartNote)} IS NOT NULL")};");
                L("    let notes = builder.build_query_as::<(i64, String)>().fetch_all(&pool).await?;");
            }
            L($"    if lines.is_empty(){(custom is null ? "" : " && customs.is_empty()")} {{\n        return Err(ApiError::Rejected(400, \"{CartWords.EmptyType}\", \"{CartWords.EmptyTitle}\", \"{CartWords.Empty}\".to_string()));\n    }}");
            L("    let mut changed = false;");
            L(units is null ? "    for (key, product, quantity, held) in &lines {" : "    for (key, product, quantity, held, _, entered) in &lines {");
            if (productsLimited)
            {
                L($"        let mut builder = {Start($"SELECT COUNT(*) FROM {product.Table} WHERE {Q(s.ProductKey)} = ")};");
                L("        builder.push_bind(*product);");
                b.Append(Narrow(s.ProductOwner, s.ProductTenant, "        ", s.ProductThrough));
                L($"        if builder.build_query_scalar::<i64>().fetch_one(&pool).await? == 0 {{\n            return Err(invalid(\"{CartWords.NoProduct}\"));\n        }}");
            }
            L($"        let Some(price) = price_of(&pool, &cart.currency, {(access?.Group is null ? "" : "cart.buyer, ")}*product, *quantity{pass}).await? else {{ return Err(invalid(\"{CartWords.NoPrice}\")) }};");
            L("        if (price - held).abs() > 1e-9 {");
            if (units is { PerUnit: not null })
            {
                L($"            let mut builder = {Start($"UPDATE {item.Table} SET {Q(s.UnitPrice)} = ")};");
                L($"            builder.push_bind(price){Push($", {Q(units.PerUnit)} = ")}.push_bind(entered.filter(|held_entered| *held_entered > 0.0).map(|held_entered| money(price * quantity / held_entered))){Push($" WHERE {Q(s.ItemKey)} = ")}.push_bind(*key);");
            }
            else
            {
                L($"            let mut builder = {Start($"UPDATE {item.Table} SET {Q(s.UnitPrice)} = ")};");
                L($"            builder.push_bind(price){Push($" WHERE {Q(s.ItemKey)} = ")}.push_bind(*key);");
            }
            L("            builder.build().execute(&pool).await?;");
            L("            changed = true;");
            L("        }");
            L("    }");
            L($"    if changed {{\n        touch(&pool, cart.id).await?;\n        return Err(ApiError::Rejected(409, \"{CartWords.PriceChangedType}\", \"{CartWords.PriceChangedTitle}\", \"{CartWords.PriceChanged}\".to_string()));\n    }}");
            L(units is null ? "    for (_, product, quantity, _) in &lines {" : "    for (_, product, quantity, _, unit, entered) in &lines {");
            L($"        if let Some(why) = rule_refusal(&pool, &cart, *product, {(units is null ? "*quantity" : "if unit.is_some() { entered.unwrap_or(*quantity) } else { *quantity }")}{(ruleByTenant ? pass : "")}).await? {{\n            return Err(ApiError::Rejected(400, \"{OrderQuantityWords.RefusedType}\", \"{OrderQuantityWords.RefusedTitle}\", why));\n        }}");
            L("    }");
            if (holds is not null)
                L($"    for (_, product, ..) in &lines {{\n        crate::routes::{RustTable.Of(holds.Ledger.Table, project).Module}::expire_holds(&pool, Some(*product)).await?;\n    }}");
            L("    let mut transaction = pool.begin().await?;");
            L("    // the guarded update comes first, so two checkouts of one cart make one order");
            L($"    let mut builder = {Start($"UPDATE {cart.Table} SET {Q(s.Status)} = {StatusSql(CartWords.Converted)} WHERE {Q(s.Key)} = ")};");
            L($"    builder.push_bind(cart.id){Push($" AND {Q(s.Status)} = {StatusSql(CartWords.Open)}")};");
            L("    if builder.build().execute(&mut *transaction).await?.rows_affected() == 0 {\n        return Err(closed());\n    }");
            var headColumns = new List<ColumnModel> { o.Buyer };
            var headValues = new List<string> { "cart.buyer" };
            if (o.Status is not null)
            {
                headColumns.Add(o.Status);
                headValues.Add($"\"{o.PlacedStatus}\"");
            }
            if (o.Currency is not null)
            {
                headColumns.Add(o.Currency);
                headValues.Add("cart.currency.clone()");
            }
            if (o.PlacedOn is not null)
            {
                headColumns.Add(o.PlacedOn);
                headValues.Add(Now(order, o.PlacedOn));
            }
            if (o.Total is not null)
            {
                headColumns.Add(o.Total);
                headValues.Add(units is null ? "money(lines.iter().map(|(_, _, quantity, price)| quantity * price).sum())" : "money(lines.iter().map(|(_, _, quantity, price, ..)| quantity * price).sum())");
            }
            if (o.Tenant is not null)
            {
                headColumns.Add(o.Tenant);
                headValues.Add("caller.user()?.tenant_id");
            }
            var headSelect = headColumns.Select(Q).ToList();
            string ownerCopy = "";
            if (o.Owner is not null && s.Owner is not null)
                ownerCopy = $"    let mut builder = {Start($"UPDATE {order.Table} SET {Q(o.Owner)} = (SELECT {Q(s.Owner)} FROM {cart.Table} WHERE {Q(s.Key)} = ")};\n    builder.push_bind(cart.id){Push($") WHERE {Q(o.Key)} = ")}.push_bind(order);\n    builder.build().execute(&mut *transaction).await?;\n";
            b.Append(Insert(order.Table, headSelect, headValues, Q(o.Key), "&mut *transaction", "    ", mySql, big, "order"));
            b.Append(ownerCopy);
            L(units is null ? "    for (_, product, quantity, price) in &lines {" : "    for (_, product, quantity, price, unit, entered) in &lines {");
            var targets = new List<string> { Q(o.LineOrder), Q(o.LineProduct), Q(o.LineQuantity), Q(o.LinePrice) };
            bool carryUnits = units is not null && orderUnits is not null;
            if (carryUnits)
            {
                targets.Add(Q(orderUnits!.Unit));
                targets.Add(Q(orderUnits.Entered));
                if (orderUnits.PerUnit is not null && orderUnits.Price is not null)
                    targets.Add(Q(orderUnits.PerUnit));
            }
            targets.AddRange(o.Copies.Select(c => Q(c.Target)));
            var snapshot = SnapshotPlan.For(o.Line, project, database);
            if (snapshot?.Total is { } lineTotal)
                targets.Add(Q(lineTotal.Target));
            if (s.Note is not null && s.NoteOrder is { } noteTarget)
                targets.Add(Q(noteTarget));
            if (o.LineTenant is not null)
                targets.Add(Q(o.LineTenant));
            L($"        let mut builder = {Start($"INSERT INTO {line.Table} ({string.Join(", ", targets)}) SELECT ")};");
            L($"        builder.push_bind(order).push(\", \").push_bind(*product).push(\", \").push_bind({Amount(o.LineQuantity, "*quantity")}).push(\", \").push_bind(*price);");
            if (carryUnits)
            {
                L("        builder.push(\", \").push_bind(*unit).push(\", \").push_bind(*entered);");
                if (orderUnits!.PerUnit is not null && orderUnits.Price is not null)
                    L("        builder.push(\", \").push_bind(entered.filter(|held_entered| *held_entered > 0.0).map(|held_entered| money(*price * *quantity / held_entered)));");
            }
            foreach (var copy in o.Copies)
                L($"        builder{Push($", {(s.DescriptionFallback is { } fallback && copy.Source == s.Description ? $"COALESCE(NULLIF({Q(copy.Source)}, ''), {Q(fallback)}, '')" : copy.Source.IsNullable && !copy.Target.IsNullable && copy.Target.IsStringColumn ? $"COALESCE({Q(copy.Source)}, '')" : Q(copy.Source))}")};");
            if (snapshot?.Total is not null)
                L("        builder.push(\", \").push_bind(money(*quantity * *price));");
            if (s.Note is not null && s.NoteOrder is { } noteValue)
                L($"        builder.push(\", \").push_bind(notes.iter().find(|(held, _)| held == product).map(|(_, note)| note.clone()){(noteValue.IsNullable ? "" : ".unwrap_or_default()")});");
            if (o.LineTenant is not null)
                L("        builder.push(\", \").push_bind(caller.user()?.tenant_id);");
            L($"        builder{Push($" FROM {product.Table} WHERE {Q(s.ProductKey)} = ")}.push_bind(*product);");
            L("        builder.build().execute(&mut *transaction).await?;");
            L("    }");
            if (custom is not null && s.CustomOrder is { } onLine)
            {
                // a custom line has no product: its order line carries the name and a note that it needs a price
                var own = new List<ColumnModel> { o.LineOrder, o.LineQuantity, o.LinePrice, onLine.Name };
                if (onLine.Maker is not null && custom.Maker is not null)
                    own.Add(onLine.Maker);
                if (onLine.Note is not null)
                    own.Add(onLine.Note);
                if (onLine.Image is not null && custom.Image is not null)
                    own.Add(onLine.Image);
                if (o.LineTenant is not null)
                    own.Add(o.LineTenant);
                var named = o.Copies.Where(c => !c.Target.IsNullable && c.Target.IsStringColumn).Select(c => c.Target).ToList();
                L("    for (quantity, name, maker, note, image) in &customs {");
                L($"        let mut builder = {Start($"INSERT INTO {line.Table} ({string.Join(", ", own.Concat(named).Select(Q))}) VALUES (")};");
                L("        let mut values = builder.separated(\", \");");
                L("        values.push_bind(order);");
                L($"        values.push_bind({Amount(o.LineQuantity, "*quantity")});");
                L("        values.push_bind(0.0_f64);");
                L("        values.push_bind(name.clone());");
                if (onLine.Maker is not null && custom.Maker is not null)
                    L("        values.push_bind(maker.clone());");
                else
                    L("        let _ = maker;");
                if (onLine.Note is not null)
                    L($"        values.push_bind(format!(\"{CartWords.NeedsPrice} {{}}\", note.as_deref().unwrap_or_default()).trim().to_string());");
                else
                    L("        let _ = note;");
                if (onLine.Image is not null && custom.Image is not null)
                    L("        values.push_bind(image.clone());");
                else
                    L("        let _ = image;");
                if (o.LineTenant is not null)
                    L("        values.push_bind(caller.user()?.tenant_id);");
                foreach (var _ in named)
                    L("        values.push_bind(name.clone().unwrap_or_default());");
                L("        values.push_unseparated(\")\");");
                L("        builder.build().execute(&mut *transaction).await?;");
                L("    }");
            }
            if (s.Order is not null)
            {
                L($"    let mut builder = {Start($"UPDATE {cart.Table} SET {Q(s.Order)} = ")};");
                L($"    builder.push_bind(order){Push($" WHERE {Q(s.Key)} = ")}.push_bind(cart.id);");
                L("    builder.build().execute(&mut *transaction).await?;");
            }
            if (holds is not null)
                HoldStock();
            if (o.Number is { } numberColumn)
            {
                L($"    let mut builder = {Start($"SELECT {Q(numberColumn)} FROM {order.Table} WHERE {Q(o.Key)} = ")};");
                L("    builder.push_bind(order);");
                L("    let number = builder.build_query_scalar::<Option<String>>().fetch_optional(&mut *transaction).await?.flatten();");
            }
            else
                L("    let number: Option<String> = None;");
            L("    transaction.commit().await?;");
            L("    Ok(Json(Ordered { order, number }))");
            L("}");
            L();
        }

        if (guests)
        {
            Guests();
            Catalog();
        }

        // ---- expiry ----
        var stamp = s.Touched ?? s.Created;
        L($"/// Marks the open carts nobody touched for {project.CartExpiryDays} days (CartExpiryDays, or days=) as abandoned.");
        string answer = archive is null && !s.Settles ? "Abandoned" : "serde_json::Value";
        L($"async fn expire(State(pool): State<Pool>, Query(query): Query<ExpireQuery>) -> ApiResult<Json<{answer}>> {{");
        string settledField = s.Settles ? ", \"settled\": settle_orders(&pool).await?" : "";
        if (stamp is null)
            L(s.Settles ? $"    let _ = query.days;\n    Ok(Json(serde_json::json!({{ \"abandoned\": 0{settledField} }})))" : "    let _ = (pool, query.days);\n    Ok(Json(Abandoned { abandoned: 0 }))");
        else
        {
            L($"    let days = query.days.filter(|d| *d > 0).unwrap_or({project.CartExpiryDays});");
            L($"    let before = {Now(cart, stamp)} - chrono::Duration::days(days);");
            L($"    let mut builder = {Start($"UPDATE {cart.Table} SET {Q(s.Status)} = {StatusSql(CartWords.Abandoned)} WHERE {Q(s.Status)} = {StatusSql(CartWords.Open)} AND {Q(stamp)} < ")};");
            L("    builder.push_bind(before);");
            if (archive is null && !s.Settles)
                L("    Ok(Json(Abandoned { abandoned: builder.build().execute(&pool).await?.rows_affected() }))");
            else
            {
                L("    let abandoned = builder.build().execute(&pool).await?.rows_affected();");
                string archived = archive is null ? "" : ", \"archived\": archive_abandoned(&pool).await?";
                L($"    Ok(Json(serde_json::json!({{ \"abandoned\": abandoned{archived}{settledField} }})))");
            }
        }
        L("}");
        if (archive is not null)
            Archive();
        if (s.Settles)
            Settle();
        if (project.CartSweepMinutes > 0)
            Sweep();
        // every tenant of a row comes from the caller, who for a visitor has the host name's
        if (track is not null)
            b.Append(RustOrderTrack.Code(track, database, project));
        if (asking is not null || credit is not null)
            b.Append(RustAccessRequest.Code(asking, credit, database, project));
        return byHost ? b.ToString().Replace("caller.user()?.tenant_id", "caller.tenant()?") : b.ToString();

        // the Excel template to fill in and the workbook that comes back
        void ExcelRoutes()
        {
            string limit = project.QuickOrderUploadBytes.ToString();
            L("/// A workbook of two columns to fill in: the catalog number and the quantity" + (units is null ? "" : " and a unit") + ".");
            L("fn template_bytes() -> Result<Vec<u8>, rust_xlsxwriter::XlsxError> {");
            L("    let mut book = rust_xlsxwriter::Workbook::new();");
            L("    let sheet = book.add_worksheet();");
            L($"    sheet.set_name(\"{CartWords.TemplateSheet}\")?;");
            L($"    sheet.write_string(0, 0, \"{CartWords.TemplateNumber}\")?;");
            L($"    sheet.write_string(0, 1, \"{CartWords.TemplateQuantity}\")?;");
            if (units is not null)
                L($"    sheet.write_string(0, 2, \"{CartWords.TemplateUnit}\")?;");
            L("    book.save_to_buffer()");
            L("}");
            L();
            L("async fn quick_order_template() -> ApiResult<axum::response::Response> {");
            L("    use axum::response::IntoResponse;");
            L("    let bytes = template_bytes().map_err(|error| ApiError::BadRequest(error.to_string()))?;");
            L($"    Ok(([(axum::http::header::CONTENT_TYPE, \"{CartWords.XlsxType}\"), (axum::http::header::CONTENT_DISPOSITION, \"attachment; filename=\\\"{CartWords.TemplateFile}\\\"\")], bytes).into_response())");
            L("}");
            L();
            L("/// One line each, as the paste box takes it; the first row is a heading when its quantity is not a number. None when the bytes are not a workbook.");
            L("fn sheet_text(bytes: &[u8]) -> Option<String> {");
            L("    use calamine::{Reader, Xlsx, open_workbook_from_rs};");
            L("    let mut book: Xlsx<_> = open_workbook_from_rs(std::io::Cursor::new(bytes)).ok()?;");
            L("    let range = book.worksheet_range_at(0)?.ok()?;");
            L("    let mut lines = Vec::new();");
            L("    for (index, row) in range.rows().enumerate() {");
            L("        let cell = |at: usize| row.get(at).map(|value| value.to_string().trim().to_string()).unwrap_or_default();");
            L(units is null ? "        let (number, quantity) = (cell(0), cell(1));" : "        let (number, quantity, unit) = (cell(0), cell(1), cell(2));");
            L("        if index == 0 && quantity.parse::<f64>().is_err() {");
            L("            continue;");
            L("        }");
            L("        if number.is_empty() {");
            L("            continue;");
            L("        }");
            L(units is null ? "        lines.push(format!(\"{number}\\t{quantity}\"));" : "        lines.push(format!(\"{number}\\t{quantity}{}\", if unit.is_empty() { String::new() } else { format!(\" {unit}\") }));");
            L($"        if lines.len() > {CartWords.PasteLimit} {{");
            L("            break;");
            L("        }");
            L("    }");
            L("    Some(lines.join(\"\\n\"))");
            L("}");
            L();
            L("async fn quick_order_upload(State(pool): State<Pool>, " + param + "Path(id): Path<i64>, mut multipart: Multipart) -> ApiResult<Json<CartResult>> {");
            L($"    let cart = find_cart(&pool, id, true{pass}).await?;");
            L("    let mut upload: Option<(String, Vec<u8>)> = None;");
            L("    while let Some(field) = multipart.next_field().await.map_err(|error| invalid(&error.body_text()))? {");
            L("        if let Some(name) = field.file_name().map(str::to_string) {");
            L("            let bytes = field.bytes().await.map_err(|error| invalid(&error.body_text()))?.to_vec();");
            L("            upload = Some((name, bytes));");
            L("            break;");
            L("        }");
            L("    }");
            L($"    let Some((name, bytes)) = upload else {{ return Err(invalid(\"{CartWords.NeedsFile}\")) }};");
            L($"    if !name.to_lowercase().ends_with(\".xlsx\") {{\n        return Err(invalid(\"{CartWords.NeedsFile}\"));\n    }}");
            L($"    if bytes.len() > {limit} {{\n        return Err(invalid(\"{CartWords.TooBig}\"));\n    }}");
            L($"    let Some(text) = sheet_text(&bytes) else {{ return Err(invalid(\"{CartWords.NotXlsx}\")) }};");
            L($"    fill_from_paste(&pool, &cart, &text{pass}).await.map(Json)");
            L("}");
            L();
        }

        // custom lines: a pasted number that names no product is kept under the pasted text, and the buyer may name it and say what it is
        void CustomLines()
        {
            int nameMax = CartCustomColumns.Limit(custom!.Name);
            string Max(ColumnModel? column) => CartCustomColumns.Limit(column).ToString();
            string held = project.QuickOrderChoices ? ", choices: None" : "";
            L("#[derive(Serialize)]");
            L("struct CartCustomLine {");
            L("    line: i64,");
            L("    name: String,");
            L("    manufacturer: Option<String>,");
            L("    note: Option<String>,");
            L("    image: Option<String>,");
            L("}");
            L();
            L("/// The details of a custom line; a value left out stays as it was.");
            L("#[derive(Deserialize)]");
            L("#[allow(dead_code)]");
            L("struct CartCustomBody {");
            L("    quantity: Option<f64>,");
            L("    name: Option<String>,");
            L("    manufacturer: Option<String>,");
            L("    note: Option<String>,");
            L("    image: Option<String>,");
            L("}");
            L();
            L("/// The text trimmed, and cut to what the column holds (0: no limit).");
            L("fn cut(text: &str, max: usize) -> String {");
            L("    let text = text.trim();");
            L("    if max > 0 && text.chars().count() > max { text.chars().take(max).collect::<String>().trim_end().to_string() } else { text.to_string() }");
            L("}");
            L();
            L("fn custom_problem(quantity: f64) -> Option<&'static str> {");
            L($"    if quantity <= 0.0 {{\n        return Some(\"{CartWords.QuantityPositive}\");\n    }}");
            if (s.WholeQuantities)
                L($"    if quantity.fract() != 0.0 || quantity > f64::from(i32::MAX) {{\n        return Some(\"{CartWords.QuantityWhole}\");\n    }}");
            L("    None");
            L("}");
            L();
            L("/// A pasted number that names no product is kept as a custom line under the pasted text; its quantity is set, so a second paste changes nothing.");
            L($"async fn put_custom(pool: &Pool, cart: &CartRow, named: &[(usize, String, String, f64)], unmatched: &mut Vec<Unmatched>{inner}) -> ApiResult<()> {{");
            if (called && s.ItemTenant is null)
                L("    let _ = caller;");
            L("    let mut keys: Vec<String> = Vec::new();");
            L("    for (_, _, number, _) in named {");
            L($"        let key = cut(number, {nameMax}).to_lowercase();");
            L("        if !keys.contains(&key) {");
            L("            keys.push(key);");
            L("        }");
            L("    }");
            L("    for key in keys {");
            L($"        let rows: Vec<&(usize, String, String, f64)> = named.iter().filter(|w| cut(&w.2, {nameMax}).to_lowercase() == key).collect();");
            L("        let quantity: f64 = rows.iter().map(|w| w.3).sum();");
            L("        if let Some(why) = custom_problem(quantity) {");
            L($"            unmatched.extend(rows.iter().map(|w| Unmatched {{ line: w.0, text: w.1.clone(), reason: why.to_string(){held} }}));");
            L("            continue;");
            L("        }");
            L($"        let mut builder = {Start($"SELECT {Int(s.ItemKey)} FROM {item.Table} WHERE {Q(s.ItemCart)} = ")};");
            L($"        builder.push_bind(cart.id){Push($" AND {Q(s.ItemProduct)} IS NULL AND LOWER(CAST({Q(custom.Name)} AS {text})) = ")}.push_bind(key.clone());");
            L("        match builder.build_query_scalar::<i64>().fetch_optional(pool).await? {");
            L("            Some(line) => {");
            L($"                let mut builder = {Start($"UPDATE {item.Table} SET {Q(s.Quantity)} = ")};");
            L($"                builder.push_bind({Amount(s.Quantity, "quantity")}){Push($" WHERE {Q(s.ItemKey)} = ")}.push_bind(line);");
            L("                builder.build().execute(pool).await?;");
            L("            }");
            L("            None => {");
            var made = new List<ColumnModel> { s.ItemCart, s.Quantity, s.UnitPrice };
            if (s.Added is not null)
                made.Add(s.Added);
            made.Add(custom.Name);
            if (custom.Maker is not null)
                made.Add(custom.Maker);
            if (custom.Note is not null)
                made.Add(custom.Note);
            if (s.ItemTenant is not null)
                made.Add(s.ItemTenant);
            L($"                let mut builder = {Start($"INSERT INTO {item.Table} ({string.Join(", ", made.Select(Q))}) VALUES (")};");
            L("                let mut values = builder.separated(\", \");");
            L("                values.push_bind(cart.id);");
            L($"                values.push_bind({Amount(s.Quantity, "quantity")});");
            L("                values.push_bind(0.0_f64);");
            if (s.Added is { } added)
                L($"                values.push_bind({Now(item, added)});");
            L($"                values.push_bind(cut(&rows[0].2, {nameMax}));");
            if (custom.Maker is not null)
                L($"                values.push_bind(\"{CartWords.CustomMaker}\");");
            if (custom.Note is not null)
                L($"                values.push_bind(\"{CartWords.CustomNote}\");");
            if (s.ItemTenant is not null)
                L("                values.push_bind(caller.user()?.tenant_id);");
            L("                values.push_unseparated(\")\");");
            L("                builder.build().execute(pool).await?;");
            L("            }");
            L("        }");
            L("    }");
            L("    touch(pool, cart.id).await?;");
            L("    Ok(())");
            L("}");
            L();
            L("/// Changes a custom line: its name, manufacturer, note, picture and quantity.");
            L($"async fn set_custom(State(pool): State<Pool>, {param}Path((id, line)): Path<(i64, i64)>, ApiJson(body): ApiJson<CartCustomBody>) -> ApiResult<Json<CartView>> {{");
            L($"    let cart = find_cart(&pool, id, true{pass}).await?;");
            L($"    let mut builder = {Start($"SELECT COUNT(*) FROM {item.Table} WHERE {Q(s.ItemKey)} = ")};");
            L($"    builder.push_bind(line){Push($" AND {Q(s.ItemCart)} = ")}.push_bind(cart.id){Push($" AND {Q(s.ItemProduct)} IS NULL")};");
            L($"    if builder.build_query_scalar::<i64>().fetch_one(&pool).await? == 0 {{\n        return Err(unknown(\"{CartWords.NoLine}\"));\n    }}");
            L($"    if body.name.as_deref().is_some_and(|name| name.trim().is_empty()) {{\n        return Err(invalid(\"{CartWords.NoCustomName}\"));\n    }}");
            L("    if let Some(why) = body.quantity.and_then(custom_problem) {");
            L("        return Err(invalid(why));");
            L("    }");
            void Update(string field, ColumnModel? column, string value)
            {
                if (column is null)
                    return;
                L($"    if let Some({field}) = &body.{field} {{");
                L($"        let mut builder = {Start($"UPDATE {item.Table} SET {Q(column)} = ")};");
                L($"        builder.push_bind({value}){Push($" WHERE {Q(s.ItemKey)} = ")}.push_bind(line);");
                L("        builder.build().execute(&pool).await?;");
                L("    }");
            }
            Update("name", custom.Name, $"cut({"name"}, {nameMax})");
            Update("manufacturer", custom.Maker, $"cut(manufacturer, {Max(custom.Maker)})");
            Update("note", custom.Note, $"cut(note, {Max(custom.Note)})");
            Update("image", custom.Image, $"cut(image, {Max(custom.Image)})");
            L("    if let Some(quantity) = body.quantity {");
            L($"        let mut builder = {Start($"UPDATE {item.Table} SET {Q(s.Quantity)} = ")};");
            L($"        builder.push_bind({Amount(s.Quantity, "quantity")}){Push($" WHERE {Q(s.ItemKey)} = ")}.push_bind(line);");
            L("        builder.build().execute(&pool).await?;");
            L("    }");
            L("    touch(&pool, cart.id).await?;");
            L("    Ok(Json(view(&pool, &cart).await?))");
            L("}");
            L();
            L($"async fn remove_custom(State(pool): State<Pool>, {param}Path((id, line)): Path<(i64, i64)>) -> ApiResult<Json<CartView>> {{");
            L($"    let cart = find_cart(&pool, id, true{pass}).await?;");
            L($"    let mut builder = {Start($"DELETE FROM {item.Table} WHERE {Q(s.ItemKey)} = ")};");
            L($"    builder.push_bind(line){Push($" AND {Q(s.ItemCart)} = ")}.push_bind(cart.id){Push($" AND {Q(s.ItemProduct)} IS NULL")};");
            L("    if builder.build().execute(&pool).await?.rows_affected() > 0 {");
            L("        touch(&pool, cart.id).await?;");
            L("    }");
            L("    Ok(Json(view(&pool, &cart).await?))");
            L("}");
            L();
        }

        void Catalog()
        {
            var productTable = RustTable.Of(s.Product, project);
            string number = s.Number is null ? "''" : $"COALESCE({Q(s.Number)}, '')";
            string description = s.Description is null ? "''" : s.DescriptionFallback is { } alt3 ? $"COALESCE(NULLIF({Q(s.Description)}, ''), {Q(alt3)}, '')" : $"COALESCE({Q(s.Description)}, '')";
            var searched = new[] { s.Number, s.Description }.OfType<ColumnModel>().Select(Q).ToList();
            L("#[derive(Serialize)]");
            L("struct Offered {");
            L("    product: i64,");
            L("    number: String,");
            L("    description: String,");
            L("    price: Option<f64>,");
            if (hides)
            {
                L("    #[serde(rename = \"priceText\")]");
                L("    price_text: Option<&'static str>,");
            }
            L("}");
            L();
            L("#[derive(Deserialize)]");
            L("struct Search {");
            L("    search: Option<String>,");
            L("}");
            L();
            L("/// The products a visitor may search: number, description and today's price for one.");
            L($"async fn catalog(State(pool): State<Pool>, {(byHost || hides ? "caller: Caller, " : "")}Query(query): Query<Search>) -> ApiResult<Json<Vec<Offered>>> {{");
            // a visitor has neither a sign-in nor, here, a session key
            var empty = new List<string>();
            if (project.ApiAuth)
                empty.Add("user: None");
            empty.Add("guest: None");
            if (!byHost && !hides)
                L($"    let caller = Caller {{ {string.Join(", ", empty)} }};");
            if (hides)
                L("    let sees = sees_prices(&pool, caller.user.as_ref()).await?;");
            if (access?.Group is not null)
                L(person is not null && (byHost || hides) ? "    let buyer = own_buyer(&pool, &caller).await?;" : "    let buyer: Option<i64> = None;");
            L("    let wanted = query.search.unwrap_or_default().trim().to_lowercase();");
            L($"    let mut builder = {Start($"SELECT {Int(s.ProductKey)}, {number}, {description} FROM {productTable.Table} WHERE 1 = 1")};");
            b.Append(Narrow(null, s.ProductTenant));
            if (searched.Count > 0)
            {
                L("    if !wanted.is_empty() {");
                L("        let pattern = format!(\"%{}%\", wanted.replace('%', \"\").replace('_', \"\"));");
                for (int i = 0; i < searched.Count; i++)
                    L($"        builder{Push($"{(i == 0 ? " AND (" : " OR ")}LOWER({searched[i]}) LIKE ")}.push_bind(pattern.clone());");
                L("        builder.push(\")\");");
                L("    }");
            }
            L($"    builder{Push($" ORDER BY {Q(s.Number ?? s.ProductKey)} LIMIT {CartWords.CatalogTake}")};");
            L("    let rows = builder.build_query_as::<(i64, String, String)>().fetch_all(&pool).await?;");
            L("    let mut found = Vec::with_capacity(rows.len());");
            L("    for (product, number, description) in rows {");
            string offered = $"price_of(&pool, \"{currencyDefault}\", {(access?.Group is null ? "" : "buyer, ")}product, 1.0{(called ? ", &caller" : "")}).await?";
            L(hides ? $"        let price = if sees {{ {offered} }} else {{ None }};" : $"        let price = {offered};");
            L(hides ? $"        found.push(Offered {{ product, number, description, price, price_text: if sees {{ None }} else {{ Some({RustNames.Str(access!.HiddenText!)}) }} }});" : "        found.push(Offered { product, number, description, price });");
            L("    }");
            L("    Ok(Json(found))");
            L("}");
            L();
        }

        void Settle()
        {
            var h = holds!.Reservation;
            var holdTable = RustTable.Of(h.Table, project);
            var order = RustTable.Of(o!.Table, project);
            string ledger = RustTable.Of(holds.Ledger.Table, project).Module;
            string path = order.Route.ToLowerInvariant();
            L();
            L($"/// Commits the stock held for an order whose status now says {s.CommitStatus ?? "-"}, and releases it when it says {s.ReleaseStatus ?? "-"}.");
            L("pub async fn settle_orders(pool: &Pool) -> ApiResult<i64> {");
            L($"    let held = sqlx::query_as::<Db, (i64, String)>({Raw($"SELECT {Int(h.Key)}, {Q(h.Reference!)} FROM {holdTable.Table} WHERE {Q(h.Status)} = {di.Placeholder(1)} AND {Q(h.Reference!)} LIKE '{CartWords.HoldReference}%'")})");
            L($"        .bind(\"{Stock.StockPlan.Held}\").fetch_all(pool).await?;");
            L("    let mut settled = 0;");
            L("    for (hold, reference) in held {");
            L($"        let Ok(number) = reference.trim().trim_start_matches(\"{CartWords.HoldReference}\").parse::<i64>() else {{ continue }};");
            L($"        let status = sqlx::query_scalar::<Db, Option<String>>({Raw($"SELECT {Q(o.Status!)} FROM {order.Table} WHERE {Q(o.Key)} = {di.Placeholder(1)}")}).bind(number).fetch_optional(pool).await?;");
            L("        let status = status.flatten().unwrap_or_default().trim().to_lowercase();");
            foreach (var (wanted, state, sell) in new[] { (s.CommitStatus, "committed", "true"), (s.ReleaseStatus, "released", "false") })
            {
                if (wanted is null)
                    continue;
                // a hold that ran out, or was closed by somebody else, is left alone
                L($"        if status == \"{wanted.ToLowerInvariant()}\" && crate::routes::{ledger}::close_hold(pool, hold, \"{state}\", {sell}).await.is_ok() {{");
                L("            settled += 1;");
                L("        }");
            }
            L("    }");
            L("    Ok(settled)");
            L("}");
            L();
            L("/// After a write under the orders route the holds are settled, before the answer is sent.");
            L("pub async fn settle_after(State(pool): State<Pool>, request: axum::extract::Request, next: axum::middleware::Next) -> axum::response::Response {");
            L("    let path = request.uri().path().to_ascii_lowercase();");
            // a shipment's writes also move the order's status
            var under = new[] { path }.Concat(Shipping.ShipmentPlan.MovingTables(database, project, o!.Table).Select(t => RustTable.Of(t, project).Route.ToLowerInvariant()))
                .Select(route => $"path == \"{route}\" || path.starts_with(\"{route}/\")");
            L($"    let writes = request.method() != axum::http::Method::GET && ({string.Join(" || ", under)});");
            L("    let response = next.run(request).await;");
            L("    if writes && response.status().as_u16() < 400 && settle_orders(&pool).await.is_err() {");
            L("        eprintln!(\"The stock holds of the orders were not settled; POST expire settles them.\");");
            L("    }");
            L("    response");
            L("}");
        }

        void Sweep()
        {
            L();
            L($"/// The expiry every {project.CartSweepMinutes} minutes (CartSweepMinutes); run it in one instance of the API only.");
            L("pub fn start_cart_sweep(pool: Pool) {");
            L("    tokio::spawn(async move {");
            L($"        let every = std::time::Duration::from_secs({project.CartSweepMinutes} * 60);");
            L("        let mut timer = tokio::time::interval_at(tokio::time::Instant::now() + every, every);");
            L("        loop {");
            L("            timer.tick().await;");
            L("            if expire(State(pool.clone()), Query(ExpireQuery { days: None })).await.is_err() {");
            L("                eprintln!(\"The scheduled cart expiry failed.\");");
            L("            }");
            L("        }");
            L("    });");
            L("}");
        }
    }

    // a model's date type with its full path (the models import chrono's names, this file does not)
    private static string Qualified(string type) => type.Contains("chrono::", StringComparison.Ordinal) ? type
        : type.Replace("NaiveDateTime", "chrono::NaiveDateTime").Replace("NaiveDate>", "chrono::NaiveDate>").Replace("DateTime<", "chrono::DateTime<").Replace("<Utc>", "<chrono::Utc>").Replace("<FixedOffset>", "<chrono::FixedOffset>") switch
        {
            "NaiveDate" => "chrono::NaiveDate",
            var named => named
        };

    // an INSERT that answers the new row's key into `key`
    private static string Insert(string table, IEnumerable<string> columns, IEnumerable<string> values, string keyColumn, string executor, string indent, bool mySql, string big, string key)
    {
        var o = new StringBuilder();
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

    private const string SharedText = """
#[derive(Serialize)]
struct CartLine {
    product: §PRODUCT,
    number: String,
    description: String,
    quantity: f64,
    #[serde(rename = "unitPrice")]
    unit_price: f64,
    #[serde(rename = "lineTotal")]
    line_total: f64,
    available: Option<i64>,
§CUSTOMFIELD§UNITFIELDS§NOTEFIELD}

#[derive(Serialize)]
struct CartView {
    id: i64,
    customer: Option<i64>,
    status: String,
    currency: Option<String>,
    total: f64,
    lines: Vec<CartLine>,
}

/// A pasted line, or a line of an order or list, that could not be put in the cart, and why.
#[derive(Serialize)]
struct Unmatched {
    line: usize,
    text: String,
    reason: String,§HELDFIELD
}

#[derive(Serialize)]
struct CartResult {
    cart: CartView,
    unmatched: Vec<Unmatched>,
}

#[derive(Serialize)]
struct ListChoice {
    id: i64,
    name: String,
    lines: i64,
}

#[derive(Serialize)]
struct Choices {
    orders: Vec<OrderChoice>,
    lists: Vec<ListChoice>,
}

#[derive(Serialize)]
#[allow(dead_code)]
struct Ordered {
    order: i64,
    #[serde(skip_serializing_if = "Option::is_none")]
    number: Option<String>,
}

#[derive(Serialize)]
#[allow(dead_code)]
struct Abandoned {
    abandoned: u64,
}

#[derive(Deserialize)]
struct CartQuantity {
    quantity: f64,
§UNITBODY}

#[derive(Deserialize)]
struct CartPaste {
    text: Option<String>,
}
§NOTEBODY
#[derive(Deserialize)]
struct OpenQuery {
    customer: Option<i64>,
    #[allow(dead_code)]
    currency: Option<String>,
}

#[derive(Deserialize)]
#[allow(dead_code)]
struct FromQuery {
    order: Option<i64>,
    list: Option<i64>,
}

#[derive(Deserialize)]
struct ExpireQuery {
    days: Option<i64>,
}

fn invalid(detail: &str) -> ApiError {
    ApiError::Rejected(400, "§INVALIDTYPE", "§INVALIDTITLE", detail.to_string())
}

fn unknown(detail: &str) -> ApiError {
    ApiError::Rejected(404, "§UNKNOWNTYPE", "§UNKNOWNTITLE", detail.to_string())
}

fn closed() -> ApiError {
    ApiError::Rejected(409, "§CLOSEDTYPE", "§CLOSEDTITLE", "§CLOSED".to_string())
}
§STATUSID
/// An amount rounded to four places, so a sum of doubles does not print its error.
fn money(value: f64) -> f64 {
    (value * 10000.0).round() / 10000.0
}

""";

    /// <summary> The pasted-line text for a cart whose lines state a unit: the quantity may be followed by the code of a unit, and lines of one product that name different units are not added together. </summary>
    private static string ListWithUnits(string text)
    {
        static string Lf(string value) => value.Replace("\r\n", "\n");
        text = Lf(text);
        void Swap(string old, string with)
        {
            if (!text.Contains(Lf(old)))
                throw new InvalidOperationException("The cart list text changed: " + old);
            text = text.Replace(Lf(old), Lf(with));
        }
        Swap("/// One line each: a number, then a tab, a comma or an x, then a quantity.", "/// One line each: a number, then a tab, a comma or an x, then a quantity and, for a product with units, the code of the unit.");
        Swap("fn parse(text: &str) -> Vec<(usize, String, String, Option<f64>)> {", "fn parse(text: &str) -> Vec<(usize, String, String, Option<f64>, Option<String>)> {");
        Swap(QuantityOld, QuantityNew);
        Swap("wanted: Vec<(usize, String, i64, f64)>, mut unmatched", "wanted: Vec<(usize, String, i64, f64, Option<String>)>, mut unmatched");
        Swap("for (_, _, product, _) in &wanted {", "for (_, _, product, _, _) in &wanted {");
        Swap(TotalOld, TotalNew);
        Swap("for (line, text, number, quantity) in lines {", "for (line, text, number, quantity, unit) in lines {");
        Swap("[product] => wanted.push((line, text, product, quantity)),", "[product] => wanted.push((line, text, product, quantity, unit)),");
        return text;
    }

    private const string QuantityOld = """
        let quantity = at
            .map(|x| line[x + 1..].trim())
            .filter(|amount| !number.is_empty() && !amount.is_empty() && amount.chars().all(|c| c.is_ascii_digit() || c == '.'))
            .and_then(|amount| amount.parse::<f64>().ok());
        lines.push((index + 1, line.to_string(), number, quantity));
""";

    private const string QuantityNew = """
        let amount = at.map_or("", |x| line[x + 1..].trim());
        let cut = amount.find(|c: char| !(c.is_ascii_digit() || c == '.')).unwrap_or(amount.len());
        let (digits, unit) = if cut > 0 && cut < amount.len() { (&amount[..cut], Some(amount[cut..].trim().to_string())) } else { (amount, None) };
        let quantity = Some(digits)
            .filter(|amount| !number.is_empty() && !amount.is_empty() && amount.chars().all(|c| c.is_ascii_digit() || c == '.'))
            .and_then(|amount| amount.parse::<f64>().ok());
        lines.push((index + 1, line.to_string(), number, quantity, if quantity.is_some() { unit } else { None }));
""";

    // a pasted number that names no product becomes a custom line
    private static string CustomPaste(string text)
    {
        text = text.Replace("\r\n", "\n");
        const string none = "            [] => unmatched.push(Unmatched { line, text, reason: \"§W_NOMATCH\".to_string() }),";
        const string start = "    let (mut wanted, mut unmatched) = (Vec::new(), Vec::new());\n";
        const string end = "    put_all(pool, cart, wanted, unmatched§HAND).await\n}";
        if (!text.Contains(none) || !text.Contains(start) || !text.Contains(end))
            throw new InvalidOperationException("The quick order text of the Rust cart changed.");
        return text.Replace(none, "            [] => named.push((line, text, number.clone(), quantity)),")
            .Replace(start, start + "    let mut named: Vec<(usize, String, String, f64)> = Vec::new();\n")
            .Replace(end, "    put_custom(pool, cart, &named, &mut unmatched§HAND).await?;\n" + end);
    }

    // an unmatched line carries its candidates when a number names more than one product
    private static string HeldChoices(string text)
    {
        text = System.Text.RegularExpressions.Regex.Replace(text, @"(Unmatched \{[^{}]*?reason: [^{}]*?) \}", "$1, choices: None }");
        const string many = "_ => unmatched.push(Unmatched { line, text, reason: \"§W_MANY\".to_string(), choices: None }),";
        if (!text.Contains(many))
            throw new InvalidOperationException("The held line arm of the Rust quick order text changed.");
        return text.Replace(many, "_ => {\n            let choices = held_choices(pool, &found).await?;\n            unmatched.push(Unmatched { line, text, reason: \"§W_MANY\".to_string(), choices: Some(choices) });\n        }");
    }

    private const string TotalOld = """
        let total = wanted.iter().filter(|w| w.2 == product).map(|w| w.3).sum();
        if let Some(why) = put_product(pool, cart, product, total§HAND).await? {
            unmatched.extend(wanted.iter().filter(|w| w.2 == product).map(|w| Unmatched { line: w.0, text: w.1.clone(), reason: why.clone() }));
        }
""";

    private const string TotalNew = """
        let rows: Vec<_> = wanted.iter().filter(|w| w.2 == product).collect();
        let named = |unit: &Option<String>| unit.as_deref().map(|code| code.trim().to_lowercase());
        if rows.iter().any(|w| named(&w.4) != named(&rows[0].4)) {
            unmatched.extend(rows.iter().map(|w| Unmatched { line: w.0, text: w.1.clone(), reason: "§W_MIXED".to_string() }));
            continue;
        }
        let total = rows.iter().map(|w| w.3).sum();
        if let Some(why) = put_product(pool, cart, product, total, rows[0].4.as_deref()§HAND).await? {
            unmatched.extend(rows.iter().map(|w| Unmatched { line: w.0, text: w.1.clone(), reason: why.clone() }));
        }
""";

    private const string ListText = """
/// One line each: a number, then a tab, a comma or an x, then a quantity.
fn parse(text: &str) -> Vec<(usize, String, String, Option<f64>)> {
    let mut lines = Vec::new();
    for (index, raw) in text.split('\n').enumerate() {
        let line = raw.trim();
        if line.is_empty() {
            continue;
        }
        let mut at = line.rfind(['\t', ',']);
        if at.is_none() {
            let bytes = line.as_bytes();
            at = (1..line.len().saturating_sub(1)).rev().find(|&x| {
                (bytes[x] == b'x' || bytes[x] == b'X') && bytes[x - 1].is_ascii_whitespace() && line[x + 1..].trim_start().starts_with(|c: char| c.is_ascii_digit())
            });
        }
        let number = at.map_or(line, |x| line[..x].trim()).to_string();
        let quantity = at
            .map(|x| line[x + 1..].trim())
            .filter(|amount| !number.is_empty() && !amount.is_empty() && amount.chars().all(|c| c.is_ascii_digit() || c == '.'))
            .and_then(|amount| amount.parse::<f64>().ok());
        lines.push((index + 1, line.to_string(), number, quantity));
    }
    lines
}

/// Lines of one product are added together, then the product is set once.
async fn put_all(pool: &Pool, cart: &CartRow, wanted: Vec<(usize, String, i64, f64)>, mut unmatched: Vec<Unmatched>§IN) -> ApiResult<CartResult> {
    let mut products: Vec<i64> = Vec::new();
    for (_, _, product, _) in &wanted {
        if !products.contains(product) {
            products.push(*product);
        }
    }
    for product in products {
        let total = wanted.iter().filter(|w| w.2 == product).map(|w| w.3).sum();
        if let Some(why) = put_product(pool, cart, product, total§HAND).await? {
            unmatched.extend(wanted.iter().filter(|w| w.2 == product).map(|w| Unmatched { line: w.0, text: w.1.clone(), reason: why.clone() }));
        }
    }
    unmatched.sort_by_key(|u| u.line);
    Ok(CartResult { cart: view(pool, cart).await?, unmatched })
}

async fn fill_from_paste(pool: &Pool, cart: &CartRow, text: &str§IN) -> ApiResult<CartResult> {
    let lines = parse(text);
    if lines.len() > PASTE_LIMIT {
        return Err(invalid("§W_TOOMANY"));
    }
    let (mut wanted, mut unmatched) = (Vec::new(), Vec::new());
    for (line, text, number, quantity) in lines {
        let Some(quantity) = quantity else {
            unmatched.push(Unmatched { line, text, reason: "§W_NOQUANTITY".to_string() });
            continue;
        };
        if quantity <= 0.0 {
            unmatched.push(Unmatched { line, text, reason: "§W_ZEROQUANTITY".to_string() });
            continue;
        }
        let found = matching(pool, &number§HAND).await?;
        match found[..] {
            [product] => wanted.push((line, text, product, quantity)),
            [] => unmatched.push(Unmatched { line, text, reason: "§W_NOMATCH".to_string() }),
            _ => unmatched.push(Unmatched { line, text, reason: "§W_MANY".to_string() }),
        }
    }
    put_all(pool, cart, wanted, unmatched§HAND).await
}

""";
}
