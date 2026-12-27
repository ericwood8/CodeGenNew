using CodeGenNew.Core.Sql;
using CodeGenNew.Core.Stock;

namespace CodeGenNew.Core.Rust;

/// <summary> The Rust (axum, sqlx) counterpart of <see cref="StockWriter"/> (<c>StockTables</c>): the ledger table's router gets the stock routes (receive, reserve, commit, release, expire, adjust, available, low, check) and the level table's router
/// refuses a change of the quantities by hand. Every change of the level is one guarded UPDATE and a ledger row, in one transaction. The numbers are read and bound as 64-bit whole numbers (the columns are cast), the times as naive date-times. </summary>
public static class RustStockWriter
{
    /// <summary> The names the level table's save and delete checks need; <c>Range</c> is the condition a level with a location breaks (empty for none). </summary>
    public sealed record LevelNames(string Struct, string KeyType, string On, string Res, string Range = "");

    public static LevelNames? LevelFor(StockShape? stock, RustTable level, string keyType) =>
        stock is null ? null : new LevelNames(level.Struct, keyType, level.FieldOf(stock.OnHand).Name, level.FieldOf(stock.Reserved).Name, Range(stock, level));

    private static string Range(StockShape stock, RustTable level)
    {
        if (stock.Place is not { } p)
            return "";
        string Field(ColumnModel c) => "row." + level.FieldOf(c).Name;
        string Below(ColumnModel c, string floor) => c.IsNullable ? $"{Field(c)}.is_some_and(|v| v < {floor})" : $"{Field(c)} < {floor}";
        var bad = new[] { stock.Reorder, p.OrderQuantity, p.LeadTime }.OfType<ColumnModel>().Select(c => Below(c, "0")).ToList();
        if (p.Maximum is { } max)
            bad.Add(Below(max, stock.Reorder is { } min ? Field(min) : "0"));
        return string.Join(" || ", bad);
    }

    public const string LevelCreateLine = "    check_stock_new(&row)?;";
    public const string LevelUpdateLine = "    check_stock_changes(&pool, id, &row).await?;";
    public const string LevelDeleteLine = "    check_stock_delete(&pool, id).await?;";

    public static string RouteLines(string route, string layer, bool placed = false) =>
        $"        .route(\"{route}/{StockPlan.AvailableRoute}\", get(stock_available){layer})\n"
        + $"        .route(\"{route}/{StockPlan.LowRoute}\", get(stock_low){layer})\n"
        + $"        .route(\"{route}/{StockPlan.CheckRoute}\", get(stock_check){layer})\n"
        + $"        .route(\"{route}/{StockPlan.ReceiveRoute}\", post(stock_receive){layer})\n"
        + $"        .route(\"{route}/{StockPlan.ReserveRoute}\", post(stock_reserve){layer})\n"
        + $"        .route(\"{route}/{StockPlan.CommitRoute}/{{id}}\", post(stock_commit){layer})\n"
        + $"        .route(\"{route}/{StockPlan.ReleaseRoute}/{{id}}\", post(stock_release){layer})\n"
        + $"        .route(\"{route}/{StockPlan.ExpireRoute}\", post(stock_expire){layer})\n"
        + $"        .route(\"{route}/{StockPlan.AdjustRoute}\", post(stock_adjust){layer})\n"
        + (placed ? $"        .route(\"{route}/{StockPlan.TransferRoute}\", post(stock_transfer){layer})\n" : "");

    public static string LevelCode(LevelNames n)
    {
        string text = LevelText;
        if (n.Range.Length > 0)
            text = $"fn check_stock_range(row: &§STRUCT) -> ApiResult<()> {{\n    if {n.Range} {{\n        return Err(ApiError::Rejected(400, \"§INVALIDTYPE\", \"§INVALIDTITLE\", \"{StockWords.RangeBad}\".into()));\n    }}\n    Ok(())\n}}\n\n"
                + text.Replace("fn check_stock_new(row: &§STRUCT) -> ApiResult<()> {\n", "fn check_stock_new(row: &§STRUCT) -> ApiResult<()> {\n    check_stock_range(row)?;\n")
                    .Replace("    if let Some(stored) = repo::get_by_id(pool, id).await? {\n        if stored.§ON != row.§ON", "    check_stock_range(row)?;\n    if let Some(stored) = repo::get_by_id(pool, id).await? {\n        if stored.§ON != row.§ON");
        return TemplateText.Fill(text.Replace("\r\n", "\n"), [("§STRUCT", n.Struct), ("§KT", n.KeyType), ("§ON", n.On), ("§RES", n.Res), .. Words()]);
    }

    private static (string, string)[] Words() =>
    [
        ("§INVALIDTITLE", StockWords.InvalidTitle), ("§INVALIDTYPE", StockWords.InvalidType), ("§UNKNOWNTITLE", StockWords.UnknownTitle), ("§UNKNOWNTYPE", StockWords.UnknownType), ("§SHORTTITLE", StockWords.ShortTitle), ("§SHORTTYPE", StockWords.ShortType),
        ("§CLOSEDTITLE", StockWords.ClosedTitle), ("§CLOSEDTYPE", StockWords.ClosedType), ("§CONFLICTTITLE", StockWords.ConflictTitle), ("§CONFLICTTYPE", StockWords.ConflictType), ("§MANAGEDTITLE", StockWords.ManagedTitle), ("§MANAGEDTYPE", StockWords.ManagedType),
        ("§BELOWTITLE", StockWords.BelowReservedTitle), ("§BELOWTYPE", StockWords.BelowReservedType), ("§W_NEEDSITEM", StockWords.NeedsItem), ("§W_ITEMMISSING", StockWords.ItemMissing), ("§W_QUANTITY", StockWords.QuantityPositive), ("§W_COUNT", StockWords.CountNeeded),
        ("§W_KIND", StockWords.KindBad), ("§W_MINUTES", StockWords.MinutesBad), ("§W_SHORT", StockWords.ShortStock), ("§W_RESMISSING", StockWords.ReservationMissing), ("§W_CLOSED", StockWords.ReservationClosed), ("§W_INCONSISTENT", StockWords.ReservationInconsistent),
        ("§W_BELOW", StockWords.BelowReserved), ("§W_CONFLICT", StockWords.Conflict), ("§W_MANAGED", StockWords.Managed), ("§W_INUSE", StockWords.InUse),
        ("§RECEIPT", StockPlan.Receipt), ("§SALE", StockPlan.Sale), ("§RETURN", StockPlan.Return), ("§ADJUSTMENT", StockPlan.Adjustment), ("§RESERVATION", StockPlan.Reservation), ("§RELEASE", StockPlan.Release),
        ("§HELD", StockPlan.Held), ("§COMMITTED", StockPlan.Committed), ("§RELEASED", StockPlan.Released), ("§EXPIRED", StockPlan.Expired),
    ];

    /// <summary> The helpers and the routes of the ledger table. </summary>
    public static string Code(StockShape s, RustTable ledger, ProjectSettings project, DialectInfo di)
    {
        var level = RustTable.Of(s.Level, project);
        var hold = RustTable.Of(s.Reservation.Table, project);
        var items = RustTable.Of(s.ItemTable, project);
        var l = s.Ledger;
        var h = s.Reservation;
        string Q(ColumnModel c) => di.Quote(c.DbName);
        string P(int n) => di.Placeholder(n);
        string big(string expression) => $"CAST({expression} AS {(di.Dialect == SqlDialect.MySql ? "SIGNED" : "BIGINT")})";
        string lvItem = Q(s.Item), lvOn = Q(s.OnHand), lvRes = Q(s.Reserved), lvReorder = s.Reorder is null ? "0" : Q(s.Reorder);
        string reorderBig = big(lvReorder);
        const string UtcNaive = "chrono::Utc::now().naive_utc()";
        string lgItem = Q(l.Item), lgKind = Q(l.Kind), lgQty = Q(l.Quantity), lgStamp = Q(l.Stamp);
        string hKey = Q(h.Key), hItem = Q(h.Item), hQty = Q(h.Quantity), hStatus = Q(h.Status), hCreated = Q(h.Created), hExpires = Q(h.Expires);
        int refMax = new[] { l.Reference?.CharacterLength ?? 0, h.Reference?.CharacterLength ?? 0 }.Where(n => n > 0).DefaultIfEmpty(0).Min();

        // stock per location (StockLocationTables): the location follows the item in every statement
        var p = s.Place;
        bool at = p is not null;
        string lvAt = at ? Q(p!.Level) : "";
        string andLevel(int n) => at ? $" AND {lvAt} = {P(n)}" : "";
        int a = at ? 1 : 0;

        // the ledger row: the item, the kind, the quantity and the time, then the reference and the time a hold ends when the table has those columns
        var ledgerColumns = at ? new List<string> { lgItem, Q(p!.Ledger), lgKind, lgQty, lgStamp } : new List<string> { lgItem, lgKind, lgQty, lgStamp };
        string ledgerBinds = "";
        if (l.Reference is not null)
        {
            ledgerColumns.Add(Q(l.Reference));
            ledgerBinds += ".bind(reference)";
        }
        if (l.Expires is not null)
        {
            ledgerColumns.Add(Q(l.Expires));
            ledgerBinds += ".bind(expires)";
        }
        if (p?.TransferGroup is not null)
        {
            ledgerColumns.Add(Q(p.TransferGroup));
            ledgerBinds += ".bind(group)";
        }
        if (p?.Lot is not null)
        {
            ledgerColumns.Add(Q(p.Lot.Ledger));
            ledgerBinds += ".bind(lot)";
        }
        string sqlLedger = $"INSERT INTO {ledger.Table} ({string.Join(", ", ledgerColumns)}) VALUES ({string.Join(", ", ledgerColumns.Select((_, i) => P(i + 1)))})";

        var holdColumns = at ? new List<string> { hItem, Q(p!.Hold), hQty, hStatus, hCreated, hExpires } : new List<string> { hItem, hQty, hStatus, hCreated, hExpires };
        string holdNow = h.Created.IsAuditDateColumn ? UtcNaive : "now";
        string holdBinds = at ? ".bind(item).bind(location).bind(quantity).bind(HELD).bind(" + holdNow + ").bind(expires)" : ".bind(item).bind(quantity).bind(HELD).bind(" + holdNow + ").bind(expires)";
        if (h.Reference is not null)
        {
            holdColumns.Add(Q(h.Reference));
            holdBinds += ".bind(reference.clone())";
        }
        string insertHold = $"INSERT INTO {hold.Table} ({string.Join(", ", holdColumns)}) VALUES ({string.Join(", ", holdColumns.Select((_, i) => P(i + 1)))})";
        string holdReference = h.Reference is null ? "''" : Q(h.Reference);
        string holdSelect = $"SELECT {big(hKey)}, {big(hItem)}, {big(hQty)}, {hStatus}, {hExpires}, {holdReference}{(at ? ", " + big(Q(p!.Hold)) : "")} FROM {hold.Table}";
        string newHold = di.SupportsReturning
            ? $"let id: i64 = sqlx::query_scalar::<Db, i64>({RustTable.Raw(insertHold + " RETURNING " + big(hKey))}){holdBinds}.fetch_one(&mut *tx).await?;"
            : $"let id: i64 = sqlx::query({RustTable.Raw(insertHold)}){holdBinds}.execute(&mut *tx).await?.last_insert_id() as i64;";
        string claim = h.Resolved is null
            ? $"UPDATE {hold.Table} SET {hStatus} = {P(1)} WHERE {hKey} = {P(2)} AND {hStatus} = {P(3)}"
            : $"UPDATE {hold.Table} SET {hStatus} = {P(1)}, {Q(h.Resolved)} = {P(2)} WHERE {hKey} = {P(3)} AND {hStatus} = {P(4)}";
        string claimBinds = h.Resolved is null ? ".bind(status).bind(hold.key).bind(HELD)" : ".bind(status).bind(now).bind(hold.key).bind(HELD)";
        var zeroColumns = new[] { s.Reorder, p?.OrderQuantity }.OfType<ColumnModel>().Select(Q).ToList();
        string newLevel = $"INSERT INTO {level.Table} ({lvItem}, {(at ? lvAt + ", " : "")}{lvOn}, {lvRes}{string.Concat(zeroColumns.Select(c => ", " + c))}) VALUES ({P(1)}, {P(2)}, {(at ? P(3) + ", " : "")}0{string.Concat(zeroColumns.Select(_ => ", 0"))})";

        string code = (at ? Placed(CodeText.Replace("\r\n", "\n")) : CodeText.Replace("\r\n", "\n"));
        string groupType = p?.TransferGroup?.CSharpBase() == "Guid" ? "uuid::Uuid" : "String";
        string groupValue = p?.TransferGroup is null ? "()" : groupType != "String" ? "Some(uuid::Uuid::new_v4())"
            : p.TransferGroup.CharacterLength is > 0 and < 36 ? $"Some(uuid::Uuid::new_v4().to_string().chars().take({p.TransferGroup.CharacterLength}).collect::<String>())" : "Some(uuid::Uuid::new_v4().to_string())";
        var lots = p?.Lot;
        string lotCheck = lots is null ? "" : RustTable.Raw($"SELECT COUNT(*) FROM {RustTable.Of(lots.Table, project).Table} WHERE {Q(lots.Key)} = {P(1)}{(lots.Item is null ? "" : $" AND {Q(lots.Item)} = {P(2)}")}");
        return TemplateText.FillAll(project.StockSweepMinutes > 0 ? code + "\n" + SweepText : code, [
            ("§SWEEP", project.StockSweepMinutes.ToString()),
            ("§LOTHELPER", lots is null ? "" : $"\n\n/// The lot of a receipt, a stock-take or a transfer: none, or one of this item.\nasync fn check_lot(pool: &Pool, lot: Option<i64>, item: i64) -> ApiResult<Option<i64>> {{\n    let _ = item;\n    if let Some(lot) = lot {{\n        let found = sqlx::query_scalar::<Db, i64>({lotCheck}).bind(lot){(lots.Item is null ? "" : ".bind(item)")}.fetch_one(pool).await?;\n        if found == 0 {{\n            return Err(stock_invalid(\"{StockWords.LotBad}\"));\n        }}\n    }}\n    Ok(lot)\n}}"),
            ("§LOTFIELD", lots is null ? "" : "\n    lot: Option<i64>,"), ("§LOTREAD", lots is null ? "" : "\n    let lot = check_lot(&pool, body.lot, item).await?;"),
            ("§LOTPARAM", lots is null ? "" : ", lot: Option<i64>"), ("§NOLOT", lots is null ? "" : ", None"), ("§LOTARG", lots is null ? "" : ", lot"),
            ("§BAT", at ? ".bind(location)" : ""), ("§ATARG", at ? ", location" : ""), ("§ATPARAM", at ? ", location: i64" : ""), ("§ATJSON", at ? "\"location\": location, " : ""),
            ("§HOLDBAT", at ? ".bind(hold.location)" : ""), ("§HOLDATARG", at ? ", hold.location" : ""), ("§HOLDTYPE", at ? ", i64" : ""), ("§HOLDFIELD", at ? "\n    location: i64," : ""), ("§HOLDINIT", at ? ", location: row.6" : ""),
            ("§PLACEFIELDS", at ? "\n    location: Option<i64>,\n    to: Option<i64>," : ""), ("§QUERYFIELD", at ? "\n    location: Option<i64>," : ""),
            ("§GROUPPARAM", p?.TransferGroup is null ? "" : $", group: Option<{groupType}>"), ("§NOGROUP", p?.TransferGroup is null ? "" : ", None"), ("§GROUPLET", p?.TransferGroup is null ? "" : $"let group = {groupValue};\n    "),
            ("§GROUPARG", p?.TransferGroup is null ? "" : ", group.clone()"),
            ("§READAT", at ? "let location = read_place(body.location)?;\n    " : ""), ("§CHECKAT", at ? "\n    check_place(&pool, location).await?;" : ""),
            ("§SQL_PLACE", at ? RustTable.Raw($"SELECT COUNT(*) FROM {RustTable.Of(p!.Table, project).Table} WHERE {Q(p.Key)} = {P(1)}") : ""),
            ("§SQL_TAKE", at ? RustTable.Raw($"UPDATE {level.Table} SET {lvOn} = {lvOn} - {P(1)} WHERE {lvItem} = {P(2)} AND {lvAt} = {P(3)} AND {lvOn} - {lvRes} >= {P(4)}") : ""),
            ("§SQL_LEVEL_ALL", RustTable.Raw(at ? $"SELECT {big(lvItem)}, {big(lvAt)}, {big(lvOn)}, {big(lvRes)} FROM {level.Table}" : $"SELECT {big(lvItem)}, {big(lvOn)}, {big(lvRes)} FROM {level.Table}")),
            ("§SQL_LEVEL", RustTable.Raw($"SELECT {big(lvOn)}, {big(lvRes)}, {reorderBig} FROM {level.Table} WHERE {lvItem} = {P(1)}{andLevel(2)}")),
            ("§SQL_ITEM", RustTable.Raw($"SELECT COUNT(*) FROM {items.Table} WHERE {Q(s.ItemKey)} = {P(1)}")),
            ("§SQL_LOW", RustTable.Raw(at
                ? $"SELECT {big(lvItem)}, {big(lvAt)}, {big(lvOn)}, {big(lvRes)}, {reorderBig}, {big(p!.OrderQuantity is null ? "0" : Q(p.OrderQuantity))}, {big(p.Maximum is null ? "NULL" : Q(p.Maximum))}, {big(p.LeadTime is null ? "NULL" : Q(p.LeadTime))} FROM {level.Table} WHERE {lvOn} - {lvRes} <= {lvReorder} ORDER BY {lvAt}, {lvOn} - {lvRes}, {lvItem}"
                : $"SELECT {big(lvItem)}, {big(lvOn)}, {big(lvRes)}, {reorderBig} FROM {level.Table} WHERE {lvOn} - {lvRes} <= {lvReorder} ORDER BY {lvOn} - {lvRes}, {lvItem}")),
            ("§SQL_SUMS", RustTable.Raw(at
                ? $"SELECT {big(lgItem)}, {big(Q(p!.Ledger))}, {lgKind}, {big($"SUM({lgQty})")} FROM {ledger.Table} GROUP BY {lgItem}, {Q(p.Ledger)}, {lgKind}"
                : $"SELECT {big(lgItem)}, {lgKind}, {big($"SUM({lgQty})")} FROM {ledger.Table} GROUP BY {lgItem}, {lgKind}")),
            ("§SQL_ADD_ON", RustTable.Raw($"UPDATE {level.Table} SET {lvOn} = {lvOn} + {P(1)} WHERE {lvItem} = {P(2)}{andLevel(3)}")),
            ("§SQL_NEW_LEVEL", RustTable.Raw(newLevel)),
            ("§SQL_LEDGER", RustTable.Raw(sqlLedger)),
            ("§SQL_RESERVE", RustTable.Raw($"UPDATE {level.Table} SET {lvRes} = {lvRes} + {P(1)} WHERE {lvItem} = {P(2)}{andLevel(3)} AND {lvOn} - {lvRes} >= {P(3 + a)}")),
            ("§SQL_CLAIM", RustTable.Raw(claim)),
            ("§SQL_SELL", RustTable.Raw($"UPDATE {level.Table} SET {lvOn} = {lvOn} - {P(1)}, {lvRes} = {lvRes} - {P(2)} WHERE {lvItem} = {P(3)}{andLevel(4)} AND {lvRes} >= {P(4 + a)} AND {lvOn} >= {P(5 + a)}")),
            ("§SQL_GIVE", RustTable.Raw($"UPDATE {level.Table} SET {lvRes} = {lvRes} - {P(1)} WHERE {lvItem} = {P(2)}{andLevel(3)} AND {lvRes} >= {P(3 + a)}")),
            ("§SQL_HOLD_DUE_ITEM", RustTable.Raw($"{holdSelect} WHERE {hStatus} = {P(1)} AND {hExpires} <= {P(2)} AND {hItem} = {P(3)}")),
            ("§SQL_HOLD_DUE", RustTable.Raw($"{holdSelect} WHERE {hStatus} = {P(1)} AND {hExpires} <= {P(2)}")),
            ("§SQL_HOLD", RustTable.Raw($"{holdSelect} WHERE {hKey} = {P(1)}")),
            ("§SQL_STILL", RustTable.Raw($"SELECT COUNT(*) FROM {hold.Table} WHERE {hKey} = {P(1)} AND {hStatus} = {P(2)}")),
            ("§SQL_STORED", RustTable.Raw($"SELECT {big(lvOn)}, {big(lvRes)} FROM {level.Table} WHERE {lvItem} = {P(1)}{andLevel(2)}")),
            ("§SQL_ADJUST", RustTable.Raw($"UPDATE {level.Table} SET {lvOn} = {P(1)} WHERE {lvItem} = {P(2)}{andLevel(3)} AND {lvOn} = {P(3 + a)} AND {lvRes} = {P(4 + a)}")),
            ("§STAMPPARAM", l.Stamp.IsAuditDateColumn ? "_stamp" : "stamp"), ("§STAMPVALUE", l.Stamp.IsAuditDateColumn ? UtcNaive : "stamp"), ("§LEDGERBINDS", ledgerBinds), ("§CLAIMBINDS", claimBinds), ("§NEWHOLD", newHold),
            ("§CLIP", refMax > 0 ? $"text.chars().take({refMax}).collect::<String>()" : "text.to_string()"), ("§MINUTES", project.StockHoldMinutes.ToString()),
            ("§HOLDREFNOTE", ""), ("§W_NEEDSLOCATION", StockWords.NeedsLocation), ("§W_LOCATIONMISSING", StockWords.LocationMissing), ("§W_TARGET", StockWords.NeedsTarget),
            ("§TRANSFEROUT", StockPlan.TransferOut), ("§TRANSFERIN", StockPlan.TransferIn), .. Words()]);
    }

    private static string Between(string text, string from, string to, string replacement)
    {
        int start = text.IndexOf(from, StringComparison.Ordinal), end = text.IndexOf(to, StringComparison.Ordinal);
        return text[..start] + replacement.Replace("\r\n", "\n").TrimEnd() + "\n\n" + text[end..];
    }

    /// <summary> The available, low and check routes of stock with a location, and the transfer. </summary>
    private static string Placed(string text) =>
        Between(text, "/// What an item has: on hand, reserved, available (on hand less reserved), the reorder level and whether it is at or under it.\nasync fn stock_available",
            "/// Puts stock on hand", PlaceReadText) + PlaceTransferText.Replace("\r\n", "\n");

    /// <summary> The function main.rs reaches through routes::start_background for the sweep (StockSweepMinutes). </summary>
    public const string SweepFunction = "start_stock_sweep";

    private const string SweepText = """"

const STOCK_SWEEP_MINUTES: u64 = §SWEEP;

/// Frees the holds that have run out every STOCK_SWEEP_MINUTES minutes (StockSweepMinutes); the first run is one interval after the start. Run it in one instance of the API only.
pub fn start_stock_sweep(pool: Pool) {
    tokio::spawn(async move {
        let every = std::time::Duration::from_secs(STOCK_SWEEP_MINUTES * 60);
        let mut timer = tokio::time::interval_at(tokio::time::Instant::now() + every, every);
        loop {
            timer.tick().await;
            if expire_holds(&pool, None).await.is_err() {
                eprintln!("The scheduled stock sweep failed.");
            }
        }
    });
}
"""";

    private const string LevelText = """"
fn check_stock_new(row: &§STRUCT) -> ApiResult<()> {
    if row.§ON != 0 || row.§RES != 0 {
        return Err(ApiError::Rejected(400, "§MANAGEDTYPE", "§MANAGEDTITLE", "§W_MANAGED".into()));
    }
    Ok(())
}

/// An update does not change either quantity.
async fn check_stock_changes(pool: &Pool, id: §KT, row: &§STRUCT) -> ApiResult<()> {
    if let Some(stored) = repo::get_by_id(pool, id).await? {
        if stored.§ON != row.§ON || stored.§RES != row.§RES {
            return Err(ApiError::Rejected(400, "§MANAGEDTYPE", "§MANAGEDTITLE", "§W_MANAGED".into()));
        }
    }
    Ok(())
}

/// A level that still has stock or reservations is not deleted.
async fn check_stock_delete(pool: &Pool, id: §KT) -> ApiResult<()> {
    if let Some(stored) = repo::get_by_id(pool, id).await? {
        if stored.§ON != 0 || stored.§RES != 0 {
            return Err(ApiError::Rejected(409, "§MANAGEDTYPE", "§MANAGEDTITLE", "§W_INUSE".into()));
        }
    }
    Ok(())
}

"""";

    private const string PlaceReadText = """"
fn read_place(value: Option<i64>) -> ApiResult<i64> {
    value.ok_or_else(|| stock_invalid("§W_NEEDSLOCATION"))
}

async fn place_exists(pool: &Pool, location: i64) -> ApiResult<bool> {
    Ok(sqlx::query_scalar::<Db, i64>(§SQL_PLACE).bind(location).fetch_one(pool).await? > 0)
}

async fn check_place(pool: &Pool, location: i64) -> ApiResult<()> {
    if !place_exists(pool, location).await? {
        return Err(stock_invalid("§W_LOCATIONMISSING"));
    }
    Ok(())
}

/// What an item has at a location: on hand, reserved, available (on hand less reserved), the minimum and whether it is at or under it.
async fn stock_available(State(pool): State<Pool>, Query(query): Query<ItemQuery>) -> ApiResult<Json<serde_json::Value>> {
    let Some(item) = query.item else {
        return Err(stock_invalid("§W_NEEDSITEM"));
    };
    let location = read_place(query.location)?;
    if !item_exists(&pool, item).await? {
        return Err(ApiError::Rejected(404, "§UNKNOWNTYPE", "§UNKNOWNTITLE", "§W_ITEMMISSING".into()));
    }
    if !place_exists(&pool, location).await? {
        return Err(ApiError::Rejected(404, "§UNKNOWNTYPE", "§UNKNOWNTITLE", "§W_LOCATIONMISSING".into()));
    }
    Ok(Json(stock_level(&pool, item, location).await?))
}

/// The items at or under the minimum, of one location or of every location (location, then the lowest first), with what to order (the quantity to order, or what brings the location up to its maximum) and the lead time.
async fn stock_low(State(pool): State<Pool>, Query(query): Query<ItemQuery>) -> ApiResult<Json<serde_json::Value>> {
    let rows = sqlx::query_as::<Db, (i64, i64, i64, i64, i64, i64, Option<i64>, Option<i64>)>(§SQL_LOW).fetch_all(&pool).await?;
    let list: Vec<serde_json::Value> = rows
        .into_iter()
        .filter(|row| query.location.is_none_or(|location| row.1 == location))
        .map(|(item, location, on_hand, reserved, minimum, order, maximum, lead)| {
            let available = on_hand - reserved;
            let suggested = if order > 0 { order } else { maximum.map_or(0, |top| (top - available).max(0)) };
            serde_json::json!({ "item": item, "location": location, "onHand": on_hand, "reserved": reserved, "available": available, "reorderLevel": minimum, "orderQuantity": suggested, "leadTimeDays": lead })
        })
        .collect();
    Ok(Json(serde_json::Value::Array(list)))
}

/// Works the level of every item and location out again from the ledger (receipts, sales, returns, adjustments and transfers for what is on hand; reservations and releases for what is reserved) and lists the rows where the table differs.
async fn stock_check(State(pool): State<Pool>) -> ApiResult<Json<serde_json::Value>> {
    let mut sums: std::collections::HashMap<(i64, i64), (i64, i64)> = std::collections::HashMap::new();
    for (item, location, kind, total) in sqlx::query_as::<Db, (i64, i64, String, i64)>(§SQL_SUMS).fetch_all(&pool).await? {
        let entry = sums.entry((item, location)).or_insert((0, 0));
        if ["§RECEIPT", "§SALE", "§RETURN", "§ADJUSTMENT", "§TRANSFERIN", "§TRANSFEROUT"].contains(&kind.as_str()) {
            entry.0 += total;
        } else if ["§RESERVATION", "§RELEASE"].contains(&kind.as_str()) {
            entry.1 += total;
        }
    }
    let levels = sqlx::query_as::<Db, (i64, i64, i64, i64)>(§SQL_LEVEL_ALL).fetch_all(&pool).await?;
    let mut differences: Vec<serde_json::Value> = Vec::new();
    let mut known = std::collections::HashSet::new();
    for (item, location, on_hand, reserved) in &levels {
        known.insert((*item, *location));
        let (ledger_on_hand, ledger_reserved) = sums.get(&(*item, *location)).copied().unwrap_or((0, 0));
        if ledger_on_hand != *on_hand || ledger_reserved != *reserved {
            differences.push(serde_json::json!({ "item": item, "location": location, "onHand": on_hand, "ledgerOnHand": ledger_on_hand, "reserved": reserved, "ledgerReserved": ledger_reserved }));
        }
    }
    for ((item, location), (ledger_on_hand, ledger_reserved)) in &sums {
        if !known.contains(&(*item, *location)) && (*ledger_on_hand != 0 || *ledger_reserved != 0) {
            differences.push(serde_json::json!({ "item": item, "location": location, "onHand": 0, "ledgerOnHand": ledger_on_hand, "reserved": 0, "ledgerReserved": ledger_reserved }));
        }
    }
    Ok(Json(serde_json::json!({ "levels": levels.len(), "mismatches": differences.len(), "differences": differences })))
}
"""";

    private const string PlaceTransferText = """"
/// Moves stock between two locations: one guarded update takes the quantity out of what is available where it leaves, the other location gets it, and the ledger gets a transfer-out and a transfer-in row, in one transaction.
async fn stock_transfer(State(pool): State<Pool>, ApiJson(body): ApiJson<StockRequest>) -> ApiResult<Json<serde_json::Value>> {
    let (item, quantity, reference) = read_stock(&body, true)?;
    let location = read_place(body.location)?;
    let Some(to) = body.to.filter(|to| *to != location) else {
        return Err(stock_invalid("§W_TARGET"));
    };
    if !item_exists(&pool, item).await? {
        return Err(stock_invalid("§W_ITEMMISSING"));
    }
    check_place(&pool, location).await?;
    check_place(&pool, to).await?;§LOTREAD
    expire_holds(&pool, Some(item)).await?;
    let now = chrono::Local::now().naive_local();
    let note = reference.unwrap_or_else(|| "transfer".to_string());
    §GROUPLETlet mut tx = pool.begin().await?;
    let taken = sqlx::query(§SQL_TAKE).bind(quantity).bind(item).bind(location).bind(quantity).execute(&mut *tx).await?.rows_affected();
    if taken == 0 {
        tx.rollback().await?;
        return Err(ApiError::Rejected(409, "§SHORTTYPE", "§SHORTTITLE", "§W_SHORT".into()));
    }
    let arrived = sqlx::query(§SQL_ADD_ON).bind(quantity).bind(item).bind(to).execute(&mut *tx).await?.rows_affected();
    if arrived == 0 {
        sqlx::query(§SQL_NEW_LEVEL).bind(item).bind(to).bind(quantity).execute(&mut *tx).await.map_err(|_| stock_conflict("§W_CONFLICT"))?;
    }
    add_ledger(&mut tx, item, location, "§TRANSFEROUT", -quantity, now, Some(&note), None§GROUPARG§LOTARG).await?;
    add_ledger(&mut tx, item, to, "§TRANSFERIN", quantity, now, Some(&note), None§GROUPARG§LOTARG).await?;
    tx.commit().await?;
    let from = stock_level(&pool, item, location).await?;
    Ok(Json(serde_json::json!({ "item": item, "quantity": quantity, "from": from, "to": stock_level(&pool, item, to).await? })))
}
"""";

    private const string CodeText = """"
const HELD: &str = "§HELD";

#[derive(serde::Deserialize)]
struct StockRequest {
    item: Option<i64>,
    quantity: Option<i64>,
    counted: Option<i64>,
    reference: Option<String>,
    minutes: Option<i64>,
    kind: Option<String>,§PLACEFIELDS§LOTFIELD
}

#[derive(serde::Deserialize)]
struct ItemQuery {
    item: Option<i64>,§QUERYFIELD
}

struct HoldRow {
    key: i64,
    item: i64,
    quantity: i64,
    status: String,
    expires: chrono::NaiveDateTime,
    reference: Option<String>,§HOLDFIELD
}

type HoldTuple = (i64, i64, i64, String, chrono::NaiveDateTime, Option<String>§HOLDTYPE);

fn hold_row(row: HoldTuple) -> HoldRow {
    HoldRow { key: row.0, item: row.1, quantity: row.2, status: row.3, expires: row.4, reference: row.5§HOLDINIT }
}

fn stock_invalid(detail: &str) -> ApiError {
    ApiError::Rejected(400, "§INVALIDTYPE", "§INVALIDTITLE", detail.into())
}

fn stock_closed(detail: &str) -> ApiError {
    ApiError::Rejected(409, "§CLOSEDTYPE", "§CLOSEDTITLE", detail.into())
}

fn stock_conflict(detail: &str) -> ApiError {
    ApiError::Rejected(409, "§CONFLICTTYPE", "§CONFLICTTITLE", detail.into())
}

/// The item, the quantity (above zero when the route needs one) and the reference of a request, or the problem.
fn read_stock(body: &StockRequest, needs_quantity: bool) -> ApiResult<(i64, i64, Option<String>)> {
    let Some(item) = body.item else {
        return Err(stock_invalid("§W_NEEDSITEM"));
    };
    let quantity = body.quantity.unwrap_or(0);
    if needs_quantity && quantity <= 0 {
        return Err(stock_invalid("§W_QUANTITY"));
    }
    let text = body.reference.as_deref().unwrap_or("").trim();
    let reference = if text.is_empty() { None } else { Some(§CLIP) };
    Ok((item, quantity, reference))
}

/// What an item has: on hand, reserved, available (on hand less reserved), the reorder level and whether it is at or under it.
async fn stock_level(pool: &Pool, item: i64§ATPARAM) -> ApiResult<serde_json::Value> {
    let (on_hand, reserved, reorder) = sqlx::query_as::<Db, (i64, i64, i64)>(§SQL_LEVEL).bind(item)§BAT.fetch_optional(pool).await?.unwrap_or((0, 0, 0));
    let available = on_hand - reserved;
    let low = available <= reorder;
    Ok(serde_json::json!({ "item": item, §ATJSON"onHand": on_hand, "reserved": reserved, "available": available, "reorderLevel": reorder, "low": low }))
}

async fn item_exists(pool: &Pool, item: i64) -> ApiResult<bool> {
    Ok(sqlx::query_scalar::<Db, i64>(§SQL_ITEM).bind(item).fetch_one(pool).await? > 0)
}

async fn add_ledger(tx: &mut sqlx::Transaction<'_, Db>, item: i64§ATPARAM, kind: &str, quantity: i64, §STAMPPARAM: chrono::NaiveDateTime, reference: Option<&str>, expires: Option<chrono::NaiveDateTime>§GROUPPARAM§LOTPARAM) -> ApiResult<()> {
    let _ = (&reference, &expires);
    sqlx::query(§SQL_LEDGER).bind(item)§BAT.bind(kind).bind(quantity).bind(§STAMPVALUE)§LEDGERBINDS.execute(&mut **tx).await?;
    Ok(())
}§LOTHELPER

/// Closes one hold that is still held: committed (the stock leaves: a sale), released or expired (the stock is available again). Only one caller moves a hold out of held; the level moves with a guarded update and the ledger gets the rows, in one transaction.
async fn resolve_hold(pool: &Pool, hold: &HoldRow, status: &str, now: chrono::NaiveDateTime, sell: bool) -> ApiResult<bool> {
    let note = hold.reference.clone().unwrap_or_else(|| format!("reservation {}", hold.key));
    let mut tx = pool.begin().await?;
    let claimed = sqlx::query(§SQL_CLAIM)§CLAIMBINDS.execute(&mut *tx).await?.rows_affected();
    if claimed == 0 {
        tx.rollback().await?;
        return Ok(false);
    }
    let moved = if sell {
        sqlx::query(§SQL_SELL).bind(hold.quantity).bind(hold.quantity).bind(hold.item)§HOLDBAT.bind(hold.quantity).bind(hold.quantity).execute(&mut *tx).await?.rows_affected()
    } else {
        sqlx::query(§SQL_GIVE).bind(hold.quantity).bind(hold.item)§HOLDBAT.bind(hold.quantity).execute(&mut *tx).await?.rows_affected()
    };
    if moved == 0 {
        tx.rollback().await?;
        return Ok(false);
    }
    add_ledger(&mut tx, hold.item§HOLDATARG, "§RELEASE", -hold.quantity, now, Some(&note), None§NOGROUP§NOLOT).await?;
    if sell {
        add_ledger(&mut tx, hold.item§HOLDATARG, "§SALE", -hold.quantity, now, Some(&note), None§NOGROUP§NOLOT).await?;
    }
    tx.commit().await?;
    Ok(true)
}

/// Gives back every hold (of one item, or of all) whose time has run out; the number of holds closed.
pub async fn expire_holds(pool: &Pool, item: Option<i64>) -> ApiResult<i64> {
    let now = chrono::Local::now().naive_local();
    let due: Vec<HoldTuple> = match item {
        Some(item) => sqlx::query_as::<Db, HoldTuple>(§SQL_HOLD_DUE_ITEM).bind(HELD).bind(now).bind(item).fetch_all(pool).await?,
        None => sqlx::query_as::<Db, HoldTuple>(§SQL_HOLD_DUE).bind(HELD).bind(now).fetch_all(pool).await?,
    };
    let mut closed = 0;
    for row in due {
        if resolve_hold(pool, &hold_row(row), "§EXPIRED", now, false).await? {
            closed += 1;
        }
    }
    Ok(closed)
}

pub async fn close_hold(pool: &Pool, id: i64, status: &str, sell: bool) -> ApiResult<Json<serde_json::Value>> {
    let Some(row) = sqlx::query_as::<Db, HoldTuple>(§SQL_HOLD).bind(id).fetch_optional(pool).await? else {
        return Err(ApiError::Rejected(404, "§UNKNOWNTYPE", "§UNKNOWNTITLE", "§W_RESMISSING".into()));
    };
    let hold = hold_row(row);
    let now = chrono::Local::now().naive_local();
    if hold.status == HELD && hold.expires <= now {
        resolve_hold(pool, &hold, "§EXPIRED", now, false).await?;
        return Err(stock_closed("§W_CLOSED"));
    }
    if hold.status != HELD {
        return Err(stock_closed("§W_CLOSED"));
    }
    if !resolve_hold(pool, &hold, status, now, sell).await? {
        let still = sqlx::query_scalar::<Db, i64>(§SQL_STILL).bind(id).bind(HELD).fetch_one(pool).await?;
        return Err(if still > 0 { stock_conflict("§W_INCONSISTENT") } else { stock_closed("§W_CLOSED") });
    }
    let level = stock_level(pool, hold.item§HOLDATARG).await?;
    Ok(Json(serde_json::json!({ "reservation": id, "status": status, "level": level })))
}

/// What an item has: on hand, reserved, available (on hand less reserved), the reorder level and whether it is at or under it.
async fn stock_available(State(pool): State<Pool>, Query(query): Query<ItemQuery>) -> ApiResult<Json<serde_json::Value>> {
    let Some(item) = query.item else {
        return Err(stock_invalid("§W_NEEDSITEM"));
    };
    if !item_exists(&pool, item).await? {
        return Err(ApiError::Rejected(404, "§UNKNOWNTYPE", "§UNKNOWNTITLE", "§W_ITEMMISSING".into()));
    }
    Ok(Json(stock_level(&pool, item).await?))
}

/// The items whose available stock (on hand less reserved) is at or under the reorder level, the lowest first.
async fn stock_low(State(pool): State<Pool>) -> ApiResult<Json<serde_json::Value>> {
    let rows = sqlx::query_as::<Db, (i64, i64, i64, i64)>(§SQL_LOW).fetch_all(&pool).await?;
    let list: Vec<serde_json::Value> = rows.into_iter().map(|(item, on_hand, reserved, reorder)| serde_json::json!({ "item": item, "onHand": on_hand, "reserved": reserved, "available": on_hand - reserved, "reorderLevel": reorder })).collect();
    Ok(Json(serde_json::Value::Array(list)))
}

/// Works the level of every item out again from the ledger (receipts, sales, returns and adjustments for what is on hand; reservations and releases for what is reserved) and lists the items where the table differs.
async fn stock_check(State(pool): State<Pool>) -> ApiResult<Json<serde_json::Value>> {
    let mut sums: std::collections::HashMap<i64, (i64, i64)> = std::collections::HashMap::new();
    for (item, kind, total) in sqlx::query_as::<Db, (i64, String, i64)>(§SQL_SUMS).fetch_all(&pool).await? {
        let entry = sums.entry(item).or_insert((0, 0));
        if ["§RECEIPT", "§SALE", "§RETURN", "§ADJUSTMENT"].contains(&kind.as_str()) {
            entry.0 += total;
        } else if ["§RESERVATION", "§RELEASE"].contains(&kind.as_str()) {
            entry.1 += total;
        }
    }
    let levels = sqlx::query_as::<Db, (i64, i64, i64)>(§SQL_LEVEL_ALL).fetch_all(&pool).await?;
    let mut differences: Vec<serde_json::Value> = Vec::new();
    let mut known = std::collections::HashSet::new();
    for (item, on_hand, reserved) in &levels {
        known.insert(*item);
        let (ledger_on_hand, ledger_reserved) = sums.get(item).copied().unwrap_or((0, 0));
        if ledger_on_hand != *on_hand || ledger_reserved != *reserved {
            differences.push(serde_json::json!({ "item": item, "onHand": on_hand, "ledgerOnHand": ledger_on_hand, "reserved": reserved, "ledgerReserved": ledger_reserved }));
        }
    }
    for (item, (ledger_on_hand, ledger_reserved)) in &sums {
        if !known.contains(item) && (*ledger_on_hand != 0 || *ledger_reserved != 0) {
            differences.push(serde_json::json!({ "item": item, "onHand": 0, "ledgerOnHand": ledger_on_hand, "reserved": 0, "ledgerReserved": ledger_reserved }));
        }
    }
    Ok(Json(serde_json::json!({ "levels": levels.len(), "mismatches": differences.len(), "differences": differences })))
}

/// Puts stock on hand (a receipt, or a return when kind is return): the level goes up and a ledger row says why. The first receipt of an item adds its level row.
async fn stock_receive(State(pool): State<Pool>, ApiJson(body): ApiJson<StockRequest>) -> ApiResult<Response> {
    let (item, quantity, reference) = read_stock(&body, true)?;
    let kind = body.kind.as_deref().unwrap_or("§RECEIPT").trim().to_lowercase();
    if kind != "§RECEIPT" && kind != "§RETURN" {
        return Err(stock_invalid("§W_KIND"));
    }
    §READATif !item_exists(&pool, item).await? {
        return Err(stock_invalid("§W_ITEMMISSING"));
    }§CHECKAT§LOTREAD
    let now = chrono::Local::now().naive_local();
    let mut tx = pool.begin().await?;
    let changed = sqlx::query(§SQL_ADD_ON).bind(quantity).bind(item)§BAT.execute(&mut *tx).await?.rows_affected();
    if changed == 0 {
        sqlx::query(§SQL_NEW_LEVEL).bind(item)§BAT.bind(quantity).execute(&mut *tx).await.map_err(|_| stock_conflict("§W_CONFLICT"))?;
    }
    add_ledger(&mut tx, item§ATARG, &kind, quantity, now, reference.as_deref(), None§NOGROUP§LOTARG).await?;
    tx.commit().await?;
    Ok(created(format!("available?item={}", item), stock_level(&pool, item§ATARG).await?))
}

/// Holds stock for a buyer: one guarded update takes the quantity out of what is available (on hand less reserved), so two buyers never take the last item; the hold lasts the minutes asked (default §MINUTES).
async fn stock_reserve(State(pool): State<Pool>, ApiJson(body): ApiJson<StockRequest>) -> ApiResult<Response> {
    let (item, quantity, reference) = read_stock(&body, true)?;
    if body.minutes.is_some_and(|m| m <= 0) {
        return Err(stock_invalid("§W_MINUTES"));
    }
    §READATexpire_holds(&pool, Some(item)).await?;
    let now = chrono::Local::now().naive_local();
    let expires = now + chrono::Duration::minutes(body.minutes.unwrap_or(§MINUTES));
    let mut tx = pool.begin().await?;
    let taken = sqlx::query(§SQL_RESERVE).bind(quantity).bind(item)§BAT.bind(quantity).execute(&mut *tx).await?.rows_affected();
    if taken == 0 {
        tx.rollback().await?;
        return Err(ApiError::Rejected(409, "§SHORTTYPE", "§SHORTTITLE", "§W_SHORT".into()));
    }
    §NEWHOLD
    add_ledger(&mut tx, item§ATARG, "§RESERVATION", quantity, now, reference.as_deref(), Some(expires)§NOGROUP§NOLOT).await?;
    tx.commit().await?;
    let level = stock_level(&pool, item§ATARG).await?;
    Ok(created(format!("reserve/{}", id), serde_json::json!({ "reservation": id, "item": item, §ATJSON"quantity": quantity, "expiresOn": expires.format("%Y-%m-%dT%H:%M:%S").to_string(), "level": level })))
}

/// Turns a hold into a sale: the quantity leaves what is on hand and what is reserved, and the ledger gets a release row and a sale row. A hold that is not held any more, or has run out, is refused (409).
async fn stock_commit(State(pool): State<Pool>, Path(id): Path<i64>) -> ApiResult<Json<serde_json::Value>> {
    close_hold(&pool, id, "§COMMITTED", true).await
}

/// Gives a hold back: the quantity is available again.
async fn stock_release(State(pool): State<Pool>, Path(id): Path<i64>) -> ApiResult<Json<serde_json::Value>> {
    close_hold(&pool, id, "§RELEASED", false).await
}

/// Gives back every hold whose time has run out; the number of holds closed.
async fn stock_expire(State(pool): State<Pool>) -> ApiResult<Json<serde_json::Value>> {
    Ok(Json(serde_json::json!({ "expired": expire_holds(&pool, None).await? })))
}

/// A stock-take: the counted quantity becomes what is on hand and a ledger row (an adjustment of the difference, which may be zero) says so. A count below what is reserved is refused.
async fn stock_adjust(State(pool): State<Pool>, ApiJson(body): ApiJson<StockRequest>) -> ApiResult<Json<serde_json::Value>> {
    let (item, _, reference) = read_stock(&body, false)?;
    let Some(counted) = body.counted.filter(|c| *c >= 0) else {
        return Err(stock_invalid("§W_COUNT"));
    };
    §READATif !item_exists(&pool, item).await? {
        return Err(stock_invalid("§W_ITEMMISSING"));
    }§CHECKAT§LOTREAD
    let stored = sqlx::query_as::<Db, (i64, i64)>(§SQL_STORED).bind(item)§BAT.fetch_optional(&pool).await?;
    let found = stored.is_some();
    let (on_hand, reserved) = stored.unwrap_or((0, 0));
    if counted < reserved {
        return Err(ApiError::Rejected(409, "§BELOWTYPE", "§BELOWTITLE", "§W_BELOW".into()));
    }
    let now = chrono::Local::now().naive_local();
    let mut tx = pool.begin().await?;
    if !found {
        sqlx::query(§SQL_NEW_LEVEL).bind(item)§BAT.bind(counted).execute(&mut *tx).await.map_err(|_| stock_conflict("§W_CONFLICT"))?;
    } else if counted != on_hand {
        let changed = sqlx::query(§SQL_ADJUST).bind(counted).bind(item)§BAT.bind(on_hand).bind(reserved).execute(&mut *tx).await?.rows_affected();
        if changed == 0 {
            tx.rollback().await?;
            return Err(stock_conflict("§W_CONFLICT"));
        }
    }
    let note = reference.unwrap_or_else(|| "stock-take".to_string());
    add_ledger(&mut tx, item§ATARG, "§ADJUSTMENT", counted - on_hand, now, Some(&note), None§NOGROUP§LOTARG).await?;
    tx.commit().await?;
    Ok(Json(serde_json::json!({ "item": item, §ATJSON"counted": counted, "difference": counted - on_hand, "level": stock_level(&pool, item§ATARG).await? })))
}

"""";
}
