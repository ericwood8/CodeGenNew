using CodeGenNew.Core.Stock;

namespace CodeGenNew.Core.Python;

/// <summary> The Python (FastAPI) counterpart of <see cref="StockWriter"/> (<c>StockTables</c>): the ledger table's router gets the stock routes (receive, reserve, commit, release, expire, adjust, available, low, check) and the level table's router
/// refuses a change of the quantities by hand. Every change of the level is one guarded UPDATE and a ledger row, committed together. The words are <see cref="StockWords"/>. </summary>
public static class PythonStockWriter
{
    /// <summary> The Python names the stock routes of a ledger table need. </summary>
    public sealed record Names(PythonTable Ledger, PythonTable Level, PythonTable Hold, PythonTable Items, string LvItem, string LvOn, string LvRes, string? LvReorder, string ItemAnn, string ItemKey, string LgItem, string LgKind, string LgQty, string LgStamp,
        string? LgRef, string? LgExpires, string HKey, string HKeyAnn, string HItem, string HQty, string HStatus, string HCreated, string HExpires, string? HResolved, string? HRef, string Now, int RefMax, int HoldMinutes, int SweepMinutes = 0, Place? At = null)
    {
        /// <summary> The tables whose model the routes read. </summary>
        public IEnumerable<PythonTable> Related => (At is null ? [Level, Hold, Items] : At.Lots is null ? [Level, Hold, Items, At.Places] : new[] { Level, Hold, Items, At.Places, At.Lots }).DistinctBy(t => t.Class).Where(t => t.Class != Ledger.Class);

        /// <summary> What fills <paramref name="field"/>: UTC for a create or change date, else <paramref name="local"/>. </summary>

        internal string Stamped(PythonTable table, string field, string local)

        {

            var column = table.Fields.First(f => f.Name == field).Column;

            return column.IsAuditDateColumn ? StampTime.Python(column) : local;

        }



        /// <summary> The Python words the routes need from <c>datetime</c>. </summary>
        public static string[] DateWords => ["datetime", "timedelta"];
    }

    /// <summary> The names of stock per location (<c>StockLocationTables</c>). </summary>
    public sealed record Place(PythonTable Places, string Key, string Ann, string Level, string Ledger, string Hold, string? Maximum, string? OrderQuantity, string? LeadTime, string? Group, bool GroupIsGuid, int GroupLength,
        string? LotLedger = null, PythonTable? Lots = null, string? LotKey = null, string? LotItem = null);

    /// <summary> The names a level table's router needs for its save and delete checks; the last four are the ranges of a level with a location. </summary>
    public sealed record LevelNames(string On, string Res, string? Minimum = null, string? Maximum = null, string? OrderQuantity = null, string? LeadTime = null);

    public static Names? LedgerNames(StockShape? stock, PythonTable ledger, ProjectSettings project)
    {
        if (stock is null)
            return null;
        var level = PythonTable.Of(stock.Level, project);
        var hold = PythonTable.Of(stock.Reservation.Table, project);
        var items = PythonTable.Of(stock.ItemTable, project);
        var l = stock.Ledger;
        var h = stock.Reservation;
        int refMax = new[] { l.Reference?.CharacterLength ?? 0, h.Reference?.CharacterLength ?? 0 }.Where(n => n > 0).DefaultIfEmpty(0).Min();
        return new Names(ledger, level, hold, items, level.FieldOf(stock.Item).Name, level.FieldOf(stock.OnHand).Name, level.FieldOf(stock.Reserved).Name, stock.Reorder is null ? null : level.FieldOf(stock.Reorder).Name, level.FieldOf(stock.Item).Annotation,
            items.FieldOf(stock.ItemKey).Name, ledger.FieldOf(l.Item).Name, ledger.FieldOf(l.Kind).Name, ledger.FieldOf(l.Quantity).Name, ledger.FieldOf(l.Stamp).Name, l.Reference is null ? null : ledger.FieldOf(l.Reference).Name,
            l.Expires is null ? null : ledger.FieldOf(l.Expires).Name, hold.FieldOf(h.Key).Name, hold.FieldOf(h.Key).Annotation, hold.FieldOf(h.Item).Name, hold.FieldOf(h.Quantity).Name, hold.FieldOf(h.Status).Name, hold.FieldOf(h.Created).Name, hold.FieldOf(h.Expires).Name,
            h.Resolved is null ? null : hold.FieldOf(h.Resolved).Name, h.Reference is null ? null : hold.FieldOf(h.Reference).Name, "datetime.now()", refMax, project.StockHoldMinutes, project.StockSweepMinutes,
            PlaceNames(stock, level, ledger, hold, project));
    }

    private static Place? PlaceNames(StockShape stock, PythonTable level, PythonTable ledger, PythonTable hold, ProjectSettings project)
    {
        if (stock.Place is not { } p)
            return null;
        var places = PythonTable.Of(p.Table, project);
        string? Of(ColumnModel? c) => c is null ? null : level.FieldOf(c).Name;
        var lots = p.Lot is null ? null : PythonTable.Of(p.Lot.Table, project);
        return new Place(places, places.FieldOf(p.Key).Name, level.FieldOf(p.Level).Annotation, level.FieldOf(p.Level).Name, ledger.FieldOf(p.Ledger).Name, hold.FieldOf(p.Hold).Name,
            Of(p.Maximum), Of(p.OrderQuantity), Of(p.LeadTime), p.TransferGroup is null ? null : ledger.FieldOf(p.TransferGroup).Name, p.TransferGroup?.CSharpBase() == "Guid", p.TransferGroup?.CharacterLength ?? 0,
            p.Lot is null ? null : ledger.FieldOf(p.Lot.Ledger).Name, lots, p.Lot is null ? null : lots!.FieldOf(p.Lot.Key).Name, p.Lot?.Item is null ? null : lots!.FieldOf(p.Lot.Item).Name);
    }

    public static LevelNames? LevelFor(StockShape? stock, PythonTable level)
    {
        if (stock is null)
            return null;
        string? Of(ColumnModel? c) => c is null ? null : level.FieldOf(c).Name;
        var names = new LevelNames(level.FieldOf(stock.OnHand).Name, level.FieldOf(stock.Reserved).Name);
        return stock.Place is not { } p ? names : names with { Minimum = Of(stock.Reorder), Maximum = Of(p.Maximum), OrderQuantity = Of(p.OrderQuantity), LeadTime = Of(p.LeadTime) };
    }

    public const string LevelCreateLine = "    check_stock_new(row)";
    public const string LevelUpdateLine = "    check_stock_changes(row, body.changes())";
    public const string LevelDeleteLine = "    check_stock_delete(row)";

    private static (string, string)[] Words(string suffix = "") =>
    [
        ("§INVALIDTITLE", StockWords.InvalidTitle), ("§INVALIDTYPE", StockWords.InvalidType), ("§UNKNOWNTITLE", StockWords.UnknownTitle), ("§UNKNOWNTYPE", StockWords.UnknownType), ("§SHORTTITLE", StockWords.ShortTitle), ("§SHORTTYPE", StockWords.ShortType),
        ("§CLOSEDTITLE", StockWords.ClosedTitle), ("§CLOSEDTYPE", StockWords.ClosedType), ("§CONFLICTTITLE", StockWords.ConflictTitle), ("§CONFLICTTYPE", StockWords.ConflictType), ("§MANAGEDTITLE", StockWords.ManagedTitle), ("§MANAGEDTYPE", StockWords.ManagedType),
        ("§BELOWTITLE", StockWords.BelowReservedTitle), ("§BELOWTYPE", StockWords.BelowReservedType), ("§W_NEEDSITEM", StockWords.NeedsItem), ("§W_ITEMMISSING", StockWords.ItemMissing), ("§W_QUANTITY", StockWords.QuantityPositive), ("§W_COUNT", StockWords.CountNeeded),
        ("§W_KIND", StockWords.KindBad), ("§W_MINUTES", StockWords.MinutesBad), ("§W_SHORT", StockWords.ShortStock), ("§W_RESMISSING", StockWords.ReservationMissing), ("§W_CLOSED", StockWords.ReservationClosed), ("§W_INCONSISTENT", StockWords.ReservationInconsistent),
        ("§W_BELOW", StockWords.BelowReserved), ("§W_CONFLICT", StockWords.Conflict), ("§W_MANAGED", StockWords.Managed), ("§W_INUSE", StockWords.InUse),
        ("§RECEIPT", StockPlan.Receipt), ("§SALE", StockPlan.Sale), ("§RETURN", StockPlan.Return), ("§ADJUSTMENT", StockPlan.Adjustment), ("§RESERVATION", StockPlan.Reservation), ("§RELEASE", StockPlan.Release),
        ("§HELD", StockPlan.Held), ("§COMMITTED", StockPlan.Committed), ("§RELEASED", StockPlan.Released), ("§EXPIRED", StockPlan.Expired),
    ];

    /// <summary> The checks of the level table, written before its routes. </summary>
    public static string LevelHelper(LevelNames n)
    {
        string text = TemplateText.Fill(LevelText, [("§ON", n.On), ("§RES", n.Res), .. Words()]);
        var bad = new[] { n.Minimum, n.OrderQuantity, n.LeadTime }.OfType<string>().Select(f => $"(value(\"{f}\") is not None and value(\"{f}\") < 0)").ToList();
        if (n.Maximum is { } max)
            bad.Add($"(value(\"{max}\") is not None and value(\"{max}\") < {(n.Minimum is { } min ? $"(value(\"{min}\") or 0)" : "0")})");
        if (bad.Count == 0)
            return text;
        // the ranges of the level, read from the changes over the stored row
        string range = $"def check_stock_range(row, changes: dict) -> None:\n    value = lambda name: changes[name] if name in changes else getattr(row, name)\n    if {string.Join(" or ", bad)}:\n"
            + $"        raise ApiError(400, \"{StockWords.InvalidTitle}\", problem_type=\"{StockWords.InvalidType}\", detail=\"{StockWords.RangeBad}\")\n\n\n";
        return range + text
            .Replace("    if (row." + n.On + " or 0) != 0", "    check_stock_range(row, {})\n    if (row." + n.On + " or 0) != 0", StringComparison.Ordinal)
            .Replace("    for name in (\"" + n.On + "\"", "    check_stock_range(row, changes)\n    for name in (\"" + n.On + "\"", StringComparison.Ordinal);
    }

    /// <summary> The request body, the helpers and the guarded updates, written before the routes of the ledger table. </summary>
    public static string LedgerHelper(Names n)
    {
        string text = HelperText;
        if (n.At is { } place)
            text += "\n\n\n" + PlaceHelperText + (place.Lots is null ? "" : "\n\n\n" + LotHelperText.Replace("§LOTSCLASS", place.Lots.Class).Replace("§LOTKEY", place.LotKey)
                .Replace("§LOTITEM", place.LotItem is null ? "" : $", {place.Lots.Class}.{place.LotItem} == item"));
        return Fill(n.SweepMinutes > 0 ? text + "\n\n\n" + SweepText : text, n);
    }

    private const string LotHelperText = """"
def check_lot(session: Session, lot: int | None, item: int) -> int | None:
    """The lot of a receipt, a stock-take or a transfer: none, or one of this item."""
    if lot is not None and session.scalar(select(§LOTSCLASS.§LOTKEY).where(§LOTSCLASS.§LOTKEY == lot§LOTITEM)) is None:
        raise stock_invalid("§W_LOT")
    return lot
"""";

    private const string PlaceHelperText = """"
def read_place(value) -> int:
    if value is None:
        raise stock_invalid("§W_NEEDSLOCATION")
    return value


def check_place(session: Session, location: int) -> None:
    if session.scalar(select(§PLACES.§PLACEKEY).where(§PLACES.§PLACEKEY == location)) is None:
        raise stock_invalid("§W_LOCATIONMISSING")
"""";

    /// <summary> The name of the job main.py starts for the sweep (StockSweepMinutes). </summary>
    public const string SweepJob = "stock_sweep_every";

    private const string SweepText = """"
STOCK_SWEEP_MINUTES = §SWEEP


def _sweep_once() -> None:
    with SessionLocal() as session:
        expire_holds(session)


async def stock_sweep_every() -> None:
    """Frees the holds that have run out every STOCK_SWEEP_MINUTES minutes (StockSweepMinutes); the first run is one interval after the start. Run it in one instance of the API only."""
    while True:
        await asyncio.sleep(STOCK_SWEEP_MINUTES * 60)
        try:
            await asyncio.to_thread(_sweep_once)
        except Exception:
            logging.getLogger("stock").exception("The scheduled stock sweep failed.")
"""";

    private static string Between(string text, string from, string to, string replacement)
    {
        int start = text.IndexOf(from, StringComparison.Ordinal), end = text.IndexOf(to, StringComparison.Ordinal);
        return text[..start] + replacement.TrimEnd() + "\n\n\n" + text[end..];
    }

    private static string Routes(Names n)
    {
        string text = RouteText;
        if (n.At is not { } at)
            return text;
        text = Between(text, "@router.get(\"§ROUTE/§AVAILABLEROUTE\"", "@router.post(\"§ROUTE/§RECEIVEROUTE\"", PlaceReadText);
        return text + "\n\n\n" + PlaceTransferText.Replace("§GROUPVALUE", at.Group is null ? "None" : at.GroupIsGuid ? "uuid.uuid4()" : at.GroupLength is > 0 and < 36 ? $"str(uuid.uuid4())[:{at.GroupLength}]" : "str(uuid.uuid4())")
            .Replace("§GROUPARG", at.Group is null ? "" : $", {at.Group}=group");
    }

    public static string LedgerRoutes(Names n, string route, string readDepends, string userParameter, string writeDepends) =>
        Fill(Routes(n), n, ("§ROUTE", route), ("§READ", readDepends), ("§USER", userParameter), ("§WRITE", writeDepends), ("§AVAILABLEROUTE", StockPlan.AvailableRoute), ("§LOWROUTE", StockPlan.LowRoute), ("§CHECKROUTE", StockPlan.CheckRoute),
            ("§RECEIVEROUTE", StockPlan.ReceiveRoute), ("§RESERVEROUTE", StockPlan.ReserveRoute), ("§COMMITROUTE", StockPlan.CommitRoute), ("§RELEASEROUTE", StockPlan.ReleaseRoute), ("§EXPIREROUTE", StockPlan.ExpireRoute), ("§ADJUSTROUTE", StockPlan.AdjustRoute), ("§TRANSFERROUTE", StockPlan.TransferRoute));

    private static string Fill(string text, Names n, params (string Token, string Value)[] more)
    {
        string clip = n.RefMax > 0 ? $"text[:{n.RefMax}]" : "text";
        string ledgerRef(string value) => n.LgRef is null ? "" : $", {n.LgRef}={value}";
        string holdRef = n.HRef is null ? "" : $", {n.HRef}=reference";
        var p = n.At;
        string lowOrder = p?.OrderQuantity is { } oq ? $"{n.Level.Class}.{oq}" : "0";
        var values = new List<(string, string)>
        {
            ("§ANDLEVEL", p is null ? "" : $", {n.Level.Class}.{p.Level} == location"), ("§ANDROW", p is null ? "" : $", {p.Level}=location"), ("§ANDLEDGER", p is null ? "" : $", {p.Ledger}=location"),
            ("§ANDHOLD", p is null ? "" : $", {p.Hold}=location"), ("§WITHAT", p is null ? "" : ", location"), ("§ATPARAM", p is null ? "" : ", location: int"), ("§ATECHO", p is null ? "" : "\"location\": location, "),
            ("§READAT", p is null ? "" : "    location = read_place(body.location)\n"), ("§CHECKAT", p is null ? "" : "\n    check_place(session, location)"), ("§HOLDAT", p is null ? "" : $"\n    location = hold.{p.Hold}"),
            ("§PLACEFIELDS", p is null ? "" : "\n    location: int | None = None\n    to: int | None = None"), ("§PLACES", p?.Places.Class ?? ""), ("§PLACEKEY", p?.Key ?? ""), ("§PLACEANN", p?.Ann ?? ""),
            ("§LVAT", p?.Level ?? ""), ("§LGAT", p?.Ledger ?? ""),
            ("§LOTFIELD", p?.Lots is null ? "" : "\n    lot: int | None = None"), ("§LOTREAD", p?.Lots is null ? "" : "\n    lot = check_lot(session, body.lot, item)"),
            ("§LOTSET", p?.LotLedger is null ? "" : $", {p.LotLedger}=lot"),
            ("§NEWZERO", p?.OrderQuantity is { } zero ? $", {zero}=0" : ""),
            ("§ORDERCOLUMN", lowOrder), ("§MAXCOLUMN", p?.Maximum is { } mx ? $"{n.Level.Class}.{mx}" : "literal(None)"), ("§LEADCOLUMN", p?.LeadTime is { } lt ? $"{n.Level.Class}.{lt}" : "literal(None)"),
            ("§LEDGER", n.Ledger.Class), ("§LEVEL", n.Level.Class), ("§HOLD", n.Hold.Class), ("§ITEMS", n.Items.Class), ("§LVITEM", n.LvItem), ("§LVON", n.LvOn), ("§LVRES", n.LvRes), ("§ITEMANN", n.ItemAnn), ("§ITEMKEY", n.ItemKey),
            ("§LGITEM", n.LgItem), ("§LGKIND", n.LgKind), ("§LGQTY", n.LgQty), ("§LGSTAMP", n.LgStamp), ("§HKEYANN", n.HKeyAnn), ("§HKEY", n.HKey), ("§HITEM", n.HItem), ("§HQTY", n.HQty), ("§HSTATUS", n.HStatus), ("§HCREATED", n.HCreated), ("§HEXPIRES", n.HExpires),
            ("§MOVENOW", n.Stamped(n.Ledger, n.LgStamp, n.Now)), ("§STAMPNOW", n.Stamped(n.Ledger, n.LgStamp, "now")), ("§HOLDNOW", n.Stamped(n.Hold, n.HCreated, "now")), ("§NOW", n.Now), ("§MINUTES", n.HoldMinutes.ToString()), ("§SWEEP", n.SweepMinutes.ToString()), ("§CLIP", clip),
            ("§REORDERVALUE", n.LvReorder is null ? "0" : $"{n.Level.Class}.{n.LvReorder}"), ("§REORDERATTR", n.LvReorder is null ? "0" : "row." + n.LvReorder), ("§REORDERINIT", n.LvReorder is null ? "" : $", {n.LvReorder}=0"),
            ("§LEDGERREFNOTE", ledgerRef("note")), ("§LEDGERREFREF", ledgerRef("reference")), ("§LEDGERREFSTOCKTAKE", ledgerRef("reference or \"stock-take\"")),
            ("§LEDGEREXPIRES", n.LgExpires is null ? "" : $", {n.LgExpires}=expires"), ("§HOLDREF", holdRef),
            ("§HOLDREFNOTE", n.HRef is null ? "None" : "hold." + n.HRef), ("§HRESOLVED", n.HResolved is null ? "" : $", {n.Hold.Class}.{n.HResolved}: now"),
        };
        values.AddRange(Words());
        values.Add(("§W_NEEDSLOCATION", StockWords.NeedsLocation));
        values.Add(("§W_LOCATIONMISSING", StockWords.LocationMissing));
        values.Add(("§W_TARGET", StockWords.NeedsTarget));
        values.Add(("§W_LOT", StockWords.LotBad));
        values.Add(("§TRANSFEROUT", StockPlan.TransferOut));
        values.Add(("§TRANSFERIN", StockPlan.TransferIn));
        values.AddRange(more);
        return TemplateText.Fill(text, [.. values]);
    }

    private const string LevelText = """"
def check_stock_new(row) -> None:
    """A new level starts with nothing on hand and nothing reserved: the quantities change through the stock routes of the ledger."""
    if (row.§ON or 0) != 0 or (row.§RES or 0) != 0:
        raise ApiError(400, "§MANAGEDTITLE", problem_type="§MANAGEDTYPE", detail="§W_MANAGED")


def check_stock_changes(row, changes: dict) -> None:
    """An update does not change either quantity."""
    for name in ("§ON", "§RES"):
        if name in changes and changes[name] != getattr(row, name):
            raise ApiError(400, "§MANAGEDTITLE", problem_type="§MANAGEDTYPE", detail="§W_MANAGED")


def check_stock_delete(row) -> None:
    """A level that still has stock or reservations is not deleted."""
    if row.§ON != 0 or row.§RES != 0:
        raise ApiError(409, "§MANAGEDTITLE", problem_type="§MANAGEDTYPE", detail="§W_INUSE")
"""";

    private const string HelperText = """"
class StockRequest(BaseModel):
    """What the stock routes read: the item and the quantity (or the count), and optionally a reference, the minutes a hold lasts and the kind of a receipt."""
    item: int | None = None
    quantity: int | None = None
    counted: int | None = None
    reference: str | None = None
    minutes: int | None = None
    kind: str | None = None§PLACEFIELDS§LOTFIELD


def stock_invalid(detail: str) -> ApiError:
    return ApiError(400, "§INVALIDTITLE", problem_type="§INVALIDTYPE", detail=detail)


def stock_closed(detail: str = "§W_CLOSED") -> ApiError:
    return ApiError(409, "§CLOSEDTITLE", problem_type="§CLOSEDTYPE", detail=detail)


def stock_conflict(detail: str = "§W_CONFLICT") -> ApiError:
    return ApiError(409, "§CONFLICTTITLE", problem_type="§CONFLICTTYPE", detail=detail)


def read_stock(body: StockRequest, needs_quantity: bool):
    """The item, the quantity (above zero when the route needs one) and the reference of a request, or the problem."""
    if body.item is None:
        raise stock_invalid("§W_NEEDSITEM")
    if needs_quantity and (body.quantity is None or body.quantity <= 0):
        raise stock_invalid("§W_QUANTITY")
    text = (body.reference or "").strip()
    return body.item, body.quantity or 0, (§CLIP if text else None)


def stock_level(session: Session, item: int§ATPARAM) -> dict:
    """What an item has: on hand, reserved, available (on hand less reserved), the reorder level and whether it is at or under it."""
    row = session.execute(select(§LEVEL.§LVON, §LEVEL.§LVRES, §REORDERVALUE).where(§LEVEL.§LVITEM == item§ANDLEVEL)).first()
    on_hand, reserved, reorder = (row[0], row[1], row[2]) if row is not None else (0, 0, 0)
    return {"item": item, §ATECHO"onHand": on_hand, "reserved": reserved, "available": on_hand - reserved, "reorderLevel": reorder, "low": on_hand - reserved <= reorder}


def resolve_hold(session: Session, hold, status: str, now, sell: bool) -> bool:
    """Closes one hold that is still held: committed (the stock leaves: a sale), released or expired (the stock is available again). Only one caller moves a hold out of held; the level moves with a guarded update and the ledger gets the rows, in one commit."""
    key = hold.§HKEY
    item = hold.§HITEM
    quantity = hold.§HQTY§HOLDAT
    note = §HOLDREFNOTE or f"reservation {key}"
    claimed = session.execute(update(§HOLD).where(§HOLD.§HKEY == key, §HOLD.§HSTATUS == "§HELD").values({§HOLD.§HSTATUS: status§HRESOLVED}), execution_options={"synchronize_session": False}).rowcount
    if claimed == 0:
        session.rollback()
        return False
    moved = update(§LEVEL).where(§LEVEL.§LVITEM == item§ANDLEVEL, §LEVEL.§LVRES >= quantity)
    if sell:
        moved = moved.where(§LEVEL.§LVON >= quantity).values({§LEVEL.§LVON: §LEVEL.§LVON - quantity, §LEVEL.§LVRES: §LEVEL.§LVRES - quantity})
    else:
        moved = moved.values({§LEVEL.§LVRES: §LEVEL.§LVRES - quantity})
    if session.execute(moved, execution_options={"synchronize_session": False}).rowcount == 0:
        session.rollback()
        return False
    session.add(§LEDGER(§LGITEM=item§ANDLEDGER, §LGKIND="§RELEASE", §LGQTY=-quantity, §LGSTAMP=§STAMPNOW§LEDGERREFNOTE))
    if sell:
        session.add(§LEDGER(§LGITEM=item§ANDLEDGER, §LGKIND="§SALE", §LGQTY=-quantity, §LGSTAMP=§STAMPNOW§LEDGERREFNOTE))
    session.commit()
    return True


def expire_holds(session: Session, item: int | None = None) -> int:
    """Gives back every hold (of one item, or of all) whose time has run out; the number of holds closed."""
    now = §NOW
    query = select(§HOLD).where(§HOLD.§HSTATUS == "§HELD", §HOLD.§HEXPIRES <= now)
    if item is not None:
        query = query.where(§HOLD.§HITEM == item)
    closed = 0
    for hold in session.scalars(query).all():
        if resolve_hold(session, hold, "§EXPIRED", now, False):
            closed += 1
    return closed


def close_hold(session: Session, id, status: str, sell: bool) -> dict:
    hold = session.get(§HOLD, id)
    if hold is None:
        raise ApiError(404, "§UNKNOWNTITLE", problem_type="§UNKNOWNTYPE", detail="§W_RESMISSING")
    now = §NOW
    item = hold.§HITEM§HOLDAT
    if hold.§HSTATUS == "§HELD" and hold.§HEXPIRES <= now:
        resolve_hold(session, hold, "§EXPIRED", now, False)
        raise stock_closed()
    if hold.§HSTATUS != "§HELD":
        raise stock_closed()
    if not resolve_hold(session, hold, status, now, sell):
        still = session.scalar(select(§HOLD.§HKEY).where(§HOLD.§HKEY == id, §HOLD.§HSTATUS == "§HELD"))
        raise stock_conflict("§W_INCONSISTENT") if still is not None else stock_closed()
    return {"reservation": id, "status": status, "level": stock_level(session, item§WITHAT)}
"""";

    private const string RouteText = """"
@router.get("§ROUTE/§AVAILABLEROUTE"§READ)
def stock_available(item: §ITEMANN | None = Query(None), session: Session = Depends(get_session)§USER):
    """What an item has: on hand, reserved, available (on hand less reserved), the reorder level and whether it is at or under it."""
    if item is None:
        raise stock_invalid("§W_NEEDSITEM")
    if session.scalar(select(§ITEMS.§ITEMKEY).where(§ITEMS.§ITEMKEY == item)) is None:
        raise ApiError(404, "§UNKNOWNTITLE", problem_type="§UNKNOWNTYPE", detail="§W_ITEMMISSING")
    return stock_level(session, item)


@router.get("§ROUTE/§LOWROUTE"§READ)
def stock_low(session: Session = Depends(get_session)§USER):
    """The items whose available stock (on hand less reserved) is at or under the reorder level, the lowest first."""
    available = §LEVEL.§LVON - §LEVEL.§LVRES
    rows = session.execute(select(§LEVEL.§LVITEM, §LEVEL.§LVON, §LEVEL.§LVRES, §REORDERVALUE).where(available <= §REORDERVALUE).order_by(available, §LEVEL.§LVITEM)).all()
    return [{"item": item, "onHand": on_hand, "reserved": reserved, "available": on_hand - reserved, "reorderLevel": reorder} for item, on_hand, reserved, reorder in rows]


@router.get("§ROUTE/§CHECKROUTE"§READ)
def stock_check(session: Session = Depends(get_session)§USER):
    """Works the level of every item out again from the ledger (receipts, sales, returns and adjustments for what is on hand; reservations and releases for what is reserved) and lists the items where the table differs."""
    sums: dict = {}
    for item, kind, total in session.execute(select(§LEDGER.§LGITEM, §LEDGER.§LGKIND, func.sum(§LEDGER.§LGQTY)).group_by(§LEDGER.§LGITEM, §LEDGER.§LGKIND)).all():
        on_hand, reserved = sums.get(item, (0, 0))
        if kind in ("§RECEIPT", "§SALE", "§RETURN", "§ADJUSTMENT"):
            on_hand += int(total or 0)
        elif kind in ("§RESERVATION", "§RELEASE"):
            reserved += int(total or 0)
        sums[item] = (on_hand, reserved)
    levels = session.execute(select(§LEVEL.§LVITEM, §LEVEL.§LVON, §LEVEL.§LVRES)).all()
    differences = []
    known = set()
    for item, on_hand, reserved in levels:
        known.add(item)
        ledger_on_hand, ledger_reserved = sums.get(item, (0, 0))
        if ledger_on_hand != on_hand or ledger_reserved != reserved:
            differences.append({"item": item, "onHand": on_hand, "ledgerOnHand": ledger_on_hand, "reserved": reserved, "ledgerReserved": ledger_reserved})
    for item, (ledger_on_hand, ledger_reserved) in sums.items():
        if item not in known and (ledger_on_hand != 0 or ledger_reserved != 0):
            differences.append({"item": item, "onHand": 0, "ledgerOnHand": ledger_on_hand, "reserved": 0, "ledgerReserved": ledger_reserved})
    return {"levels": len(levels), "mismatches": len(differences), "differences": differences}


@router.post("§ROUTE/§RECEIVEROUTE", status_code=201§WRITE)
def stock_receive(body: StockRequest, session: Session = Depends(get_session)§USER):
    """Puts stock on hand (a receipt, or a return when kind is return): the level goes up and a ledger row says why. The first receipt of an item adds its level row."""
    item, quantity, reference = read_stock(body, True)
    kind = (body.kind or "§RECEIPT").strip().lower()
    if kind not in ("§RECEIPT", "§RETURN"):
        raise stock_invalid("§W_KIND")
§READAT    if session.scalar(select(§ITEMS.§ITEMKEY).where(§ITEMS.§ITEMKEY == item)) is None:
        raise stock_invalid("§W_ITEMMISSING")§CHECKAT§LOTREAD
    changed = session.execute(update(§LEVEL).where(§LEVEL.§LVITEM == item§ANDLEVEL).values({§LEVEL.§LVON: §LEVEL.§LVON + quantity}), execution_options={"synchronize_session": False}).rowcount
    if changed == 0:
        session.add(§LEVEL(§LVITEM=item§ANDROW, §LVON=quantity, §LVRES=0§REORDERINIT§NEWZERO))
    session.add(§LEDGER(§LGITEM=item§ANDLEDGER, §LGKIND=kind, §LGQTY=quantity, §LGSTAMP=§MOVENOW§LEDGERREFREF§LOTSET))
    try:
        session.commit()
    except IntegrityError:
        session.rollback()
        raise stock_conflict()
    return stock_level(session, item§WITHAT)


@router.post("§ROUTE/§RESERVEROUTE", status_code=201§WRITE)
def stock_reserve(body: StockRequest, session: Session = Depends(get_session)§USER):
    """Holds stock for a buyer: one guarded update takes the quantity out of what is available (on hand less reserved), so two buyers never take the last item; the hold lasts the minutes asked (default §MINUTES)."""
    item, quantity, reference = read_stock(body, True)
    if body.minutes is not None and body.minutes <= 0:
        raise stock_invalid("§W_MINUTES")
§READAT    expire_holds(session, item)
    now = §NOW
    expires = now + timedelta(minutes=body.minutes or §MINUTES)
    taken = session.execute(update(§LEVEL).where(§LEVEL.§LVITEM == item§ANDLEVEL, §LEVEL.§LVON - §LEVEL.§LVRES >= quantity).values({§LEVEL.§LVRES: §LEVEL.§LVRES + quantity}), execution_options={"synchronize_session": False}).rowcount
    if taken == 0:
        session.rollback()
        raise ApiError(409, "§SHORTTITLE", problem_type="§SHORTTYPE", detail="§W_SHORT")
    hold = §HOLD(§HITEM=item§ANDHOLD, §HQTY=quantity, §HSTATUS="§HELD", §HCREATED=§HOLDNOW, §HEXPIRES=expires§HOLDREF)
    session.add(hold)
    session.add(§LEDGER(§LGITEM=item§ANDLEDGER, §LGKIND="§RESERVATION", §LGQTY=quantity, §LGSTAMP=§STAMPNOW§LEDGERREFREF§LEDGEREXPIRES))
    session.commit()
    return {"reservation": hold.§HKEY, "item": item, §ATECHO"quantity": quantity, "expiresOn": expires.isoformat(), "level": stock_level(session, item§WITHAT)}


@router.post("§ROUTE/§COMMITROUTE/{id}"§WRITE)
def stock_commit(id: §HKEYANN, session: Session = Depends(get_session)§USER):
    """Turns a hold into a sale: the quantity leaves what is on hand and what is reserved, and the ledger gets a release row and a sale row. A hold that is not held any more, or has run out, is refused (409)."""
    return close_hold(session, id, "§COMMITTED", True)


@router.post("§ROUTE/§RELEASEROUTE/{id}"§WRITE)
def stock_release(id: §HKEYANN, session: Session = Depends(get_session)§USER):
    """Gives a hold back: the quantity is available again."""
    return close_hold(session, id, "§RELEASED", False)


@router.post("§ROUTE/§EXPIREROUTE"§WRITE)
def stock_expire(session: Session = Depends(get_session)§USER):
    """Gives back every hold whose time has run out; the number of holds closed."""
    return {"expired": expire_holds(session)}


@router.post("§ROUTE/§ADJUSTROUTE"§WRITE)
def stock_adjust(body: StockRequest, session: Session = Depends(get_session)§USER):
    """A stock-take: the counted quantity becomes what is on hand and a ledger row (an adjustment of the difference, which may be zero) says so. A count below what is reserved is refused."""
    item, _, reference = read_stock(body, False)
    if body.counted is None or body.counted < 0:
        raise stock_invalid("§W_COUNT")
    counted = body.counted
§READAT    if session.scalar(select(§ITEMS.§ITEMKEY).where(§ITEMS.§ITEMKEY == item)) is None:
        raise stock_invalid("§W_ITEMMISSING")§CHECKAT§LOTREAD
    stored = session.execute(select(§LEVEL.§LVON, §LEVEL.§LVRES).where(§LEVEL.§LVITEM == item§ANDLEVEL)).first()
    on_hand, reserved = (stored[0], stored[1]) if stored is not None else (0, 0)
    if counted < reserved:
        raise ApiError(409, "§BELOWTITLE", problem_type="§BELOWTYPE", detail="§W_BELOW")
    if stored is None:
        session.add(§LEVEL(§LVITEM=item§ANDROW, §LVON=counted, §LVRES=0§REORDERINIT§NEWZERO))
    elif session.execute(update(§LEVEL).where(§LEVEL.§LVITEM == item§ANDLEVEL, §LEVEL.§LVON == on_hand, §LEVEL.§LVRES == reserved).values({§LEVEL.§LVON: counted}), execution_options={"synchronize_session": False}).rowcount == 0:
        session.rollback()
        raise stock_conflict()
    session.add(§LEDGER(§LGITEM=item§ANDLEDGER, §LGKIND="§ADJUSTMENT", §LGQTY=counted - on_hand, §LGSTAMP=§MOVENOW§LEDGERREFSTOCKTAKE§LOTSET))
    try:
        session.commit()
    except IntegrityError:
        session.rollback()
        raise stock_conflict()
    return {"item": item, §ATECHO"counted": counted, "difference": counted - on_hand, "level": stock_level(session, item§WITHAT)}
"""";

    private const string PlaceReadText = """"
@router.get("§ROUTE/§AVAILABLEROUTE"§READ)
def stock_available(item: §ITEMANN | None = Query(None), location: §PLACEANN | None = Query(None), session: Session = Depends(get_session)§USER):
    """What an item has at a location: on hand, reserved, available (on hand less reserved), the minimum and whether it is at or under it."""
    if item is None:
        raise stock_invalid("§W_NEEDSITEM")
    if location is None:
        raise stock_invalid("§W_NEEDSLOCATION")
    if session.scalar(select(§ITEMS.§ITEMKEY).where(§ITEMS.§ITEMKEY == item)) is None:
        raise ApiError(404, "§UNKNOWNTITLE", problem_type="§UNKNOWNTYPE", detail="§W_ITEMMISSING")
    if session.scalar(select(§PLACES.§PLACEKEY).where(§PLACES.§PLACEKEY == location)) is None:
        raise ApiError(404, "§UNKNOWNTITLE", problem_type="§UNKNOWNTYPE", detail="§W_LOCATIONMISSING")
    return stock_level(session, item, location)


@router.get("§ROUTE/§LOWROUTE"§READ)
def stock_low(location: §PLACEANN | None = Query(None), session: Session = Depends(get_session)§USER):
    """The items at or under the minimum, of one location or of every location (location, then the lowest first), with what to order (the quantity to order, or what brings the location up to its maximum) and the lead time."""
    available = §LEVEL.§LVON - §LEVEL.§LVRES
    query = select(§LEVEL.§LVITEM, §LEVEL.§LVAT, §LEVEL.§LVON, §LEVEL.§LVRES, §REORDERVALUE, §ORDERCOLUMN, §MAXCOLUMN, §LEADCOLUMN).where(available <= §REORDERVALUE)
    if location is not None:
        query = query.where(§LEVEL.§LVAT == location)
    answer = []
    for item, at, on_hand, reserved, minimum, order, maximum, lead in session.execute(query.order_by(§LEVEL.§LVAT, available, §LEVEL.§LVITEM)).all():
        free = on_hand - reserved
        suggested = order if order else (maximum - free if maximum is not None and maximum > free else 0)
        answer.append({"item": item, "location": at, "onHand": on_hand, "reserved": reserved, "available": free, "reorderLevel": minimum, "orderQuantity": suggested, "leadTimeDays": lead})
    return answer


@router.get("§ROUTE/§CHECKROUTE"§READ)
def stock_check(session: Session = Depends(get_session)§USER):
    """Works the level of every item and location out again from the ledger (receipts, sales, returns, adjustments and transfers for what is on hand; reservations and releases for what is reserved) and lists the rows where the table differs."""
    sums: dict = {}
    for item, at, kind, total in session.execute(select(§LEDGER.§LGITEM, §LEDGER.§LGAT, §LEDGER.§LGKIND, func.sum(§LEDGER.§LGQTY)).group_by(§LEDGER.§LGITEM, §LEDGER.§LGAT, §LEDGER.§LGKIND)).all():
        on_hand, reserved = sums.get((item, at), (0, 0))
        if kind in ("§RECEIPT", "§SALE", "§RETURN", "§ADJUSTMENT", "§TRANSFERIN", "§TRANSFEROUT"):
            on_hand += int(total or 0)
        elif kind in ("§RESERVATION", "§RELEASE"):
            reserved += int(total or 0)
        sums[(item, at)] = (on_hand, reserved)
    levels = session.execute(select(§LEVEL.§LVITEM, §LEVEL.§LVAT, §LEVEL.§LVON, §LEVEL.§LVRES)).all()
    differences = []
    known = set()
    for item, at, on_hand, reserved in levels:
        known.add((item, at))
        ledger_on_hand, ledger_reserved = sums.get((item, at), (0, 0))
        if ledger_on_hand != on_hand or ledger_reserved != reserved:
            differences.append({"item": item, "location": at, "onHand": on_hand, "ledgerOnHand": ledger_on_hand, "reserved": reserved, "ledgerReserved": ledger_reserved})
    for (item, at), (ledger_on_hand, ledger_reserved) in sums.items():
        if (item, at) not in known and (ledger_on_hand != 0 or ledger_reserved != 0):
            differences.append({"item": item, "location": at, "onHand": 0, "ledgerOnHand": ledger_on_hand, "reserved": 0, "ledgerReserved": ledger_reserved})
    return {"levels": len(levels), "mismatches": len(differences), "differences": differences}
"""";

    private const string PlaceTransferText = """"
@router.post("§ROUTE/§TRANSFERROUTE"§WRITE)
def stock_transfer(body: StockRequest, session: Session = Depends(get_session)§USER):
    """Moves stock between two locations: one guarded update takes the quantity out of what is available where it leaves, the other location gets it, and the ledger gets a transfer-out and a transfer-in row, committed together."""
    item, quantity, reference = read_stock(body, True)
    location = read_place(body.location)
    to = body.to
    if to is None or to == location:
        raise stock_invalid("§W_TARGET")
    if session.scalar(select(§ITEMS.§ITEMKEY).where(§ITEMS.§ITEMKEY == item)) is None:
        raise stock_invalid("§W_ITEMMISSING")
    check_place(session, location)
    check_place(session, to)§LOTREAD
    expire_holds(session, item)
    now = §NOW
    group = §GROUPVALUE
    reference = reference or "transfer"
    taken = session.execute(update(§LEVEL).where(§LEVEL.§LVITEM == item, §LEVEL.§LVAT == location, §LEVEL.§LVON - §LEVEL.§LVRES >= quantity).values({§LEVEL.§LVON: §LEVEL.§LVON - quantity}), execution_options={"synchronize_session": False}).rowcount
    if taken == 0:
        session.rollback()
        raise ApiError(409, "§SHORTTITLE", problem_type="§SHORTTYPE", detail="§W_SHORT")
    arrived = session.execute(update(§LEVEL).where(§LEVEL.§LVITEM == item, §LEVEL.§LVAT == to).values({§LEVEL.§LVON: §LEVEL.§LVON + quantity}), execution_options={"synchronize_session": False}).rowcount
    if arrived == 0:
        session.add(§LEVEL(§LVITEM=item, §LVAT=to, §LVON=quantity, §LVRES=0§REORDERINIT§NEWZERO))
    session.add(§LEDGER(§LGITEM=item, §LGAT=location, §LGKIND="§TRANSFEROUT", §LGQTY=-quantity, §LGSTAMP=§STAMPNOW§LEDGERREFREF§GROUPARG§LOTSET))
    session.add(§LEDGER(§LGITEM=item, §LGAT=to, §LGKIND="§TRANSFERIN", §LGQTY=quantity, §LGSTAMP=§STAMPNOW§LEDGERREFREF§GROUPARG§LOTSET))
    try:
        session.commit()
    except IntegrityError:
        session.rollback()
        raise stock_conflict()
    return {"item": item, "quantity": quantity, "from": stock_level(session, item, location), "to": stock_level(session, item, to)}
"""";
}
