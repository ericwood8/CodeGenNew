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
        var o = s.Orders;
        var lists = s.Lists;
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

        string Q(ColumnModel c) => di.Quote(c.DbName);
        string Int(ColumnModel c) => $"CAST({Q(c)} AS {big})";
        string Real(ColumnModel c) => $"CAST({Q(c)} AS {real})";
        string Raw(string text) => RustTable.Raw(text);
        // a new builder over a fixed beginning of a statement
        string Start(string sql) => $"sqlx::QueryBuilder::<Db>::new({Raw(sql)})";
        string Push(string sql) => $".push({Raw(sql)})";

        string Bare(string type) => type.StartsWith("Option<", StringComparison.Ordinal) ? type["Option<".Length..^1] : type;
        string Now(RustTable table, ColumnModel column) => Bare(table.FieldOf(column).Type) switch
        {
            "chrono::NaiveDate" or "NaiveDate" => "chrono::Local::now().date_naive()",
            var t when t.Contains("Utc") => "chrono::Utc::now()",
            var t when t.Contains("FixedOffset") => "chrono::Local::now().fixed_offset()",
            _ => "chrono::Local::now().naive_local()"
        };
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
            L("    for (_, product, quantity, _) in &lines {");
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
            L($"{indent}values.push_bind({Now(hold, h.Created)});");
            L($"{indent}values.push_bind({Now(hold, h.Expires)} + chrono::Duration::days({project.CartHoldDays}));");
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
            L($"{indent}values.push_bind({Now(ledger, l.Stamp)});");
            if (l.Reference is not null)
                L($"{indent}values.push_bind(reference.clone());");
            if (l.Expires is not null)
                L($"{indent}values.push_bind({Now(ledger, l.Expires)} + chrono::Duration::days({project.CartHoldDays}));");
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
            var values = new List<string> { $"\"{CartWords.Open}\"", "hashed(&key)" };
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
            L($"    builder.push_bind(customer){Push($" AND {Q(s.Status)} = '{CartWords.Open}' ORDER BY {Q(s.Key)} DESC LIMIT 1")};");
            L("    let Some(open) = builder.build_query_scalar::<i64>().fetch_optional(&pool).await? else {");
            L($"        let mut builder = {Start($"UPDATE {cart.Table} SET {Q(s.Session!)} = NULL, {Q(s.Buyer)} = ")};");
            L($"        builder.push_bind(customer){Push($" WHERE {Q(s.Key)} = ")}.push_bind(id);");
            L("        builder.build().execute(&pool).await?;");
            L("        touch(&pool, id).await?;");
            L("        visit.buyer = Some(customer);");
            L("        return Ok(Json(CartResult { cart: view(&pool, &visit).await?, unmatched: Vec::new() }));");
            L("    };");
            L("    let target = find_cart(&pool, open, true, &caller).await?;");
            L($"    let mut builder = {Start($"SELECT {Int(s.ItemProduct)}, {Real(s.Quantity)} FROM {item.Table} WHERE {Q(s.ItemCart)} = ")};");
            L($"    builder.push_bind(id){Push($" ORDER BY {Q(s.ItemKey)}")};");
            L("    let lines = builder.build_query_as::<(i64, f64)>().fetch_all(&pool).await?;");
            L("    let mut unmatched = Vec::new();");
            L("    for (index, (product, quantity)) in lines.into_iter().enumerate() {");
            L($"        let mut builder = {Start($"SELECT {Real(s.Quantity)} FROM {item.Table} WHERE {Q(s.ItemCart)} = ")};");
            L($"        builder.push_bind(open){Push($" AND {Q(s.ItemProduct)} = ")}.push_bind(product);");
            L("        let held = builder.build_query_scalar::<f64>().fetch_optional(&pool).await?.unwrap_or_default();");
            L($"        if let Some(why) = put_product(&pool, &target, product, held + quantity{pass}).await? {{");
            L("            unmatched.push(Unmatched { line: index + 1, text: String::new(), reason: why });");
            L("        }");
            L("    }");
            L($"    let mut builder = {Start($"UPDATE {cart.Table} SET {Q(s.Status)} = '{CartWords.Abandoned}' WHERE {Q(s.Key)} = ")};");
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
            L($"    let ids = {Start($"SELECT {Int(s.Key)} FROM {cart.Table} WHERE {Q(s.Status)} = '{CartWords.Abandoned}'")}.build_query_scalar::<i64>().fetch_all(pool).await?;");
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
        L("    extract::{Path, Query, State},");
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
        if (s.Makers is not null)
            visitors.Add($"        .route(\"{route}/{{id}}/{CartWords.ByMakerRoute}/{{code}}/{{number}}\", put(set_by_maker))");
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
        L("}");
        L();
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
            ("§CLOSEDTITLE", CartWords.ClosedTitle), ("§CLOSEDTYPE", CartWords.ClosedType), ("§CLOSED", CartWords.Closed)));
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
        L($"    let mut builder = {Start($"SELECT {Int(s.Key)}, {Int(s.Buyer)}, {Q(s.Status)}, {currencySelect}, {keyColumn} FROM {cart.Table} WHERE {Q(s.Key)} = ")};");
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
        L($"async fn put_product(pool: &Pool, cart: &CartRow, product: i64, quantity: f64{inner}) -> ApiResult<Option<String>> {{");
        L($"    if quantity <= 0.0 {{\n        return Ok(Some(\"{CartWords.QuantityPositive}\".to_string()));\n    }}");
        if (s.WholeQuantities)
            L($"    if quantity.fract() != 0.0 || quantity > f64::from(i32::MAX) {{\n        return Ok(Some(\"{CartWords.QuantityWhole}\".to_string()));\n    }}");
        L($"    let mut builder = {Start($"SELECT COUNT(*) FROM {product.Table} WHERE {Q(s.ProductKey)} = ")};");
        L("    builder.push_bind(product);");
        b.Append(Narrow(s.ProductOwner, s.ProductTenant, via: s.ProductThrough));
        L($"    if builder.build_query_scalar::<i64>().fetch_one(pool).await? == 0 {{\n        return Ok(Some(\"{CartWords.NoProduct}\".to_string()));\n    }}");
        L($"    let Some(price) = price_of(pool, &cart.currency, {(access?.Group is null ? "" : "cart.buyer, ")}product, quantity{hand}).await? else {{ return Ok(Some(\"{CartWords.NoPrice}\".to_string())) }};");
        L($"    let mut builder = {Start($"SELECT {Int(s.ItemKey)}, {Real(s.Quantity)} FROM {item.Table} WHERE {Q(s.ItemCart)} = ")};");
        L($"    builder.push_bind(cart.id){Push($" AND {Q(s.ItemProduct)} = ")}.push_bind(product);");
        L("    let line = builder.build_query_as::<(i64, f64)>().fetch_optional(pool).await?;");
        L("    if line.is_none_or(|(_, held)| (held - quantity).abs() > 1e-9) {");
        L($"        if let Some(why) = rule_refusal(pool, cart, product, quantity{(ruleByTenant ? hand : "")}).await? {{");
        L("            return Ok(Some(why));");
        L("        }");
        L("    }");
        L("    match line {");
        L("        Some((key, _)) => {");
        L($"            let mut builder = {Start($"UPDATE {item.Table} SET {Q(s.Quantity)} = ")};");
        L($"            builder.push_bind({Amount(s.Quantity, "quantity")}){Push($", {Q(s.UnitPrice)} = ")}.push_bind(price){Push($" WHERE {Q(s.ItemKey)} = ")}.push_bind(key);");
        L("            builder.build().execute(pool).await?;");
        L("        }");
        L("        None => {");
        var columns = new List<ColumnModel> { s.ItemCart, s.ItemProduct, s.Quantity, s.UnitPrice };
        if (s.Added is not null)
            columns.Add(s.Added);
        if (s.ItemTenant is not null)
            columns.Add(s.ItemTenant);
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
        string description = s.Description is null ? "''" : $"COALESCE(p.{Q(s.Description)}, '')";
        string available = s.Stock is not { } stock ? $"CAST(NULL AS {big})"
            : stock.Place is null
                ? $"(SELECT CAST(k.{Q(stock.OnHand)} - k.{Q(stock.Reserved)} AS {big}) FROM {RustTable.Of(stock.Level, project).Table} k WHERE k.{Q(stock.Item)} = l.{Q(s.ItemProduct)} LIMIT 1)"
                : $"(SELECT CAST(SUM(k.{Q(stock.OnHand)} - k.{Q(stock.Reserved)}) AS {big}) FROM {RustTable.Of(stock.Level, project).Table} k WHERE k.{Q(stock.Item)} = l.{Q(s.ItemProduct)})";
        string select = $"SELECT CAST(l.{Q(s.ItemProduct)} AS {big}), {number}, {description}, CAST(l.{Q(s.Quantity)} AS {real}), CAST(l.{Q(s.UnitPrice)} AS {real}), {available} FROM {item.Table} l INNER JOIN {product.Table} p ON p.{Q(s.ProductKey)} = l.{Q(s.ItemProduct)} WHERE l.{Q(s.ItemCart)} = ";
        L($"    let mut builder = {Start(select)};");
        L($"    builder.push_bind(cart.id){Push($" ORDER BY l.{Q(s.ItemKey)}")};");
        L("    let rows = builder.build_query_as::<(i64, String, String, f64, f64, Option<i64>)>().fetch_all(pool).await?;");
        L("    let lines: Vec<CartLine> = rows");
        L("        .into_iter()");
        L("        .map(|(product, number, description, quantity, unit_price, available)| CartLine { product, number, description, quantity, unit_price, line_total: money(quantity * unit_price), available })");
        L("        .collect();");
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
        L($"    builder{Push(" LIMIT 2")};");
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
            L($"        builder{Push(" LIMIT 2")};");
            L("        found = builder.build_query_scalar::<i64>().fetch_all(pool).await?;");
            L("    }");
        }
        if (s.Makers is { Numbers: not null } maker)
        {
            var numbers = RustTable.Of(maker.Numbers, project);
            L("    if found.is_empty() {");
            L($"        let mut builder = {Start($"SELECT DISTINCT CAST({Q(maker.Link!)} AS {big}) FROM {numbers.Table} WHERE LOWER({Q(maker.Value!)}) = ")};");
            L("        builder.push_bind(wanted);");
            if (productsLimited)
            {
                L($"        builder{Push($" AND {Q(maker.Link!)} IN (SELECT {Q(s.ProductKey)} FROM {product.Table} WHERE 1 = 1")};");
                b.Append(Narrow(s.ProductOwner, s.ProductTenant, "        ", s.ProductThrough));
                L("        builder.push(\")\");");
            }
            L($"        builder{Push(" LIMIT 2")};");
            L("        found = builder.build_query_scalar::<i64>().fetch_all(pool).await?;");
            L("    }");
        }
        L("    Ok(found)");
        L("}");
        L();
        L(TemplateText.FillAll(ListText, ("§W_NOQUANTITY", CartWords.NoQuantity), ("§W_NOMATCH", CartWords.NoMatch), ("§W_MANY", CartWords.ManyMatches), ("§W_TOOMANY", CartWords.TooMany), ("§IN", inner), ("§HAND", hand)));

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
        L($"    builder.push_bind(customer){Push($" AND {Q(s.Status)} = '{CartWords.Open}'")};");
        b.Append(Narrow(s.Owner, s.Tenant, via: s.OwnerThrough));
        L($"    builder{Push($" ORDER BY {Q(s.Key)} DESC LIMIT 1")};");
        L("    let id = match builder.build_query_scalar::<i64>().fetch_optional(&pool).await? {");
        L("        Some(id) => id,");
        L("        None => {");
        if (s.Owner is not null)
            L("            let Some(owner) = caller.user()?.owner_id else { return Err(invalid(\"Your sign-in names no owner.\")) };");
        var cartColumns = new List<ColumnModel> { s.Buyer, s.Status };
        var cartValues = new List<string> { "customer", $"\"{CartWords.Open}\"" };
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
            L($"    let mut builder = {Start($"SELECT {Int(o.Key)}, {placed}, {total} FROM {order.Table} WHERE {Q(o.Buyer)} = ")};");
            L("    builder.push_bind(customer);");
            b.Append(Narrow(o.Owner, o.Tenant, via: o.Through));
            L($"    builder{Push($" ORDER BY {Q(o.Key)} DESC LIMIT 50")};");
            L($"    let orders = builder.build_query_as::<(i64, Option<{dateType}>, Option<f64>)>().fetch_all(&pool).await?.into_iter().map(|(id, placed_on, total)| OrderChoice {{ id, placed_on, total }}).collect();");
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
        L($"    if let Some(why) = put_product(&pool, &cart, product, body.quantity{pass}).await? {{");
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

        void CopyFrom(string function, string query, RustTable head, ColumnModel headKey, ColumnModel headBuyer, ColumnModel? headOwner, string missing, RustTable rows, ColumnModel link, ColumnModel productColumn, ColumnModel quantity, ColumnModel key, ColumnModel? headTenant, CartThrough? headVia)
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
            L($"    let mut builder = {Start($"SELECT {shown}, CAST(r.{Q(productColumn)} AS {big}), CAST(r.{Q(quantity)} AS {real}) FROM {rows.Table} r INNER JOIN {product.Table} p ON p.{Q(s.ProductKey)} = r.{Q(productColumn)} WHERE r.{Q(link)} = ")};");
            L($"    builder.push_bind(from){Push($" ORDER BY r.{Q(key)}")};");
            L("    let found = builder.build_query_as::<(String, i64, f64)>().fetch_all(&pool).await?;");
            L("    let wanted = found.into_iter().enumerate().map(|(index, (text, product, quantity))| (index + 1, text, product, quantity)).collect();");
            L($"    put_all(&pool, &cart, wanted, Vec::new(){pass}).await.map(Json)");
            L("}");
            L();
        }

        if (o is not null)
            CopyFrom("reorder", "order", RustTable.Of(o.Table, project), o.Key, o.Buyer, o.Owner, CartWords.NoOrder, RustTable.Of(o.Line, project), o.LineOrder, o.LineProduct, o.LineQuantity, o.LineKey, o.Tenant, o.Through);
        if (lists is not null)
            CopyFrom("add_list", "list", RustTable.Of(lists.List, project), lists.Key, lists.Buyer, lists.Owner, CartWords.NoList, RustTable.Of(lists.Item, project), lists.ItemList, lists.ItemProduct, lists.Quantity, lists.ItemKey, lists.Tenant, lists.Through);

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
            L($"    let mut builder = {Start($"SELECT {Int(s.ItemKey)}, {Int(s.ItemProduct)}, {Real(s.Quantity)}, {Real(s.UnitPrice)} FROM {item.Table} WHERE {Q(s.ItemCart)} = ")};");
            L($"    builder.push_bind(cart.id){Push($" ORDER BY {Q(s.ItemKey)}")};");
            L("    let lines = builder.build_query_as::<(i64, i64, f64, f64)>().fetch_all(&pool).await?;");
            L($"    if lines.is_empty() {{\n        return Err(ApiError::Rejected(400, \"{CartWords.EmptyType}\", \"{CartWords.EmptyTitle}\", \"{CartWords.Empty}\".to_string()));\n    }}");
            L("    let mut changed = false;");
            L("    for (key, product, quantity, held) in &lines {");
            if (productsLimited)
            {
                L($"        let mut builder = {Start($"SELECT COUNT(*) FROM {product.Table} WHERE {Q(s.ProductKey)} = ")};");
                L("        builder.push_bind(*product);");
                b.Append(Narrow(s.ProductOwner, s.ProductTenant, "        ", s.ProductThrough));
                L($"        if builder.build_query_scalar::<i64>().fetch_one(&pool).await? == 0 {{\n            return Err(invalid(\"{CartWords.NoProduct}\"));\n        }}");
            }
            L($"        let Some(price) = price_of(&pool, &cart.currency, {(access?.Group is null ? "" : "cart.buyer, ")}*product, *quantity{pass}).await? else {{ return Err(invalid(\"{CartWords.NoPrice}\")) }};");
            L("        if (price - held).abs() > 1e-9 {");
            L($"            let mut builder = {Start($"UPDATE {item.Table} SET {Q(s.UnitPrice)} = ")};");
            L($"            builder.push_bind(price){Push($" WHERE {Q(s.ItemKey)} = ")}.push_bind(*key);");
            L("            builder.build().execute(&pool).await?;");
            L("            changed = true;");
            L("        }");
            L("    }");
            L($"    if changed {{\n        touch(&pool, cart.id).await?;\n        return Err(ApiError::Rejected(409, \"{CartWords.PriceChangedType}\", \"{CartWords.PriceChangedTitle}\", \"{CartWords.PriceChanged}\".to_string()));\n    }}");
            L("    for (_, product, quantity, _) in &lines {");
            L($"        if let Some(why) = rule_refusal(&pool, &cart, *product, *quantity{(ruleByTenant ? pass : "")}).await? {{\n            return Err(ApiError::Rejected(400, \"{OrderQuantityWords.RefusedType}\", \"{OrderQuantityWords.RefusedTitle}\", why));\n        }}");
            L("    }");
            if (holds is not null)
                L($"    for (_, product, _, _) in &lines {{\n        crate::routes::{RustTable.Of(holds.Ledger.Table, project).Module}::expire_holds(&pool, Some(*product)).await?;\n    }}");
            L("    let mut transaction = pool.begin().await?;");
            L("    // the guarded update comes first, so two checkouts of one cart make one order");
            L($"    let mut builder = {Start($"UPDATE {cart.Table} SET {Q(s.Status)} = '{CartWords.Converted}' WHERE {Q(s.Key)} = ")};");
            L($"    builder.push_bind(cart.id){Push($" AND {Q(s.Status)} = '{CartWords.Open}'")};");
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
                headValues.Add("money(lines.iter().map(|(_, _, quantity, price)| quantity * price).sum())");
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
            L("    for (_, product, quantity, price) in &lines {");
            var targets = new List<string> { Q(o.LineOrder), Q(o.LineProduct), Q(o.LineQuantity), Q(o.LinePrice) };
            targets.AddRange(o.Copies.Select(c => Q(c.Target)));
            var snapshot = SnapshotPlan.For(o.Line, project, database);
            if (snapshot?.Total is { } lineTotal)
                targets.Add(Q(lineTotal.Target));
            if (o.LineTenant is not null)
                targets.Add(Q(o.LineTenant));
            L($"        let mut builder = {Start($"INSERT INTO {line.Table} ({string.Join(", ", targets)}) SELECT ")};");
            L($"        builder.push_bind(order).push(\", \").push_bind(*product).push(\", \").push_bind({Amount(o.LineQuantity, "*quantity")}).push(\", \").push_bind(*price);");
            foreach (var copy in o.Copies)
                L($"        builder{Push($", {(copy.Source.IsNullable && !copy.Target.IsNullable && copy.Target.IsStringColumn ? $"COALESCE({Q(copy.Source)}, '')" : Q(copy.Source))}")};");
            if (snapshot?.Total is not null)
                L("        builder.push(\", \").push_bind(money(*quantity * *price));");
            if (o.LineTenant is not null)
                L("        builder.push(\", \").push_bind(caller.user()?.tenant_id);");
            L($"        builder{Push($" FROM {product.Table} WHERE {Q(s.ProductKey)} = ")}.push_bind(*product);");
            L("        builder.build().execute(&mut *transaction).await?;");
            L("    }");
            if (s.Order is not null)
            {
                L($"    let mut builder = {Start($"UPDATE {cart.Table} SET {Q(s.Order)} = ")};");
                L($"    builder.push_bind(order){Push($" WHERE {Q(s.Key)} = ")}.push_bind(cart.id);");
                L("    builder.build().execute(&mut *transaction).await?;");
            }
            if (holds is not null)
                HoldStock();
            L("    transaction.commit().await?;");
            L("    Ok(Json(Ordered { order }))");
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
            L($"    let mut builder = {Start($"UPDATE {cart.Table} SET {Q(s.Status)} = '{CartWords.Abandoned}' WHERE {Q(s.Status)} = '{CartWords.Open}' AND {Q(stamp)} < ")};");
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
        return byHost ? b.ToString().Replace("caller.user()?.tenant_id", "caller.tenant()?") : b.ToString();

        void Catalog()
        {
            var productTable = RustTable.Of(s.Product, project);
            string number = s.Number is null ? "''" : $"COALESCE({Q(s.Number)}, '')";
            string description = s.Description is null ? "''" : $"COALESCE({Q(s.Description)}, '')";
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
    product: i64,
    number: String,
    description: String,
    quantity: f64,
    #[serde(rename = "unitPrice")]
    unit_price: f64,
    #[serde(rename = "lineTotal")]
    line_total: f64,
    available: Option<i64>,
}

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
    reason: String,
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
}

#[derive(Serialize)]
#[allow(dead_code)]
struct Abandoned {
    abandoned: u64,
}

#[derive(Deserialize)]
struct CartQuantity {
    quantity: f64,
}

#[derive(Deserialize)]
struct CartPaste {
    text: Option<String>,
}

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

/// An amount rounded to four places, so a sum of doubles does not print its error.
fn money(value: f64) -> f64 {
    (value * 10000.0).round() / 10000.0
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
