using System.Text;
using System.Text.Json;
using CodeGenNew.Core.Traceability;

namespace CodeGenNew.Core.Python;

/// <summary> The Python (FastAPI) counterpart of <see cref="TraceWriter"/> (<c>LotTables</c> and <c>IdentifierTables</c>). The lot's router module gets the routes trace and pick, the serial's the check of a save (the lot is a
/// lot of its own item) and the identifier's the check of a save (a scheme and a value belong to one row) and the route identify. The words are <see cref="TraceWords"/>. </summary>
public static class PythonTraceWriter
{
    public sealed record LotNames(LotShape Shape, PythonTable Lot, IReadOnlyList<(LotLedger Ledger, PythonTable Table)> Ledgers, PythonTable? Serial);

    public sealed record SerialNames(LotShape Shape, PythonTable Serial, PythonTable Lot);

    public sealed record IdentifierNames(IdentifierShape Shape, PythonTable Table);

    public static LotNames? LotFor(LotShape? shape, ProjectSettings project) =>
        shape is null ? null : new LotNames(shape, PythonTable.Of(shape.Lot, project), shape.Ledgers.Select(l => (l, PythonTable.Of(l.Table, project))).ToList(), shape.Serial is null ? null : PythonTable.Of(shape.Serial.Table, project));

    public static SerialNames? SerialFor(LotShape? shape, ProjectSettings project) =>
        shape?.Serial is null ? null : new SerialNames(shape, PythonTable.Of(shape.Serial.Table, project), PythonTable.Of(shape.Lot, project));

    public static IdentifierNames? IdentifierFor(IdentifierShape? shape, ProjectSettings project) => shape is null ? null : new IdentifierNames(shape, PythonTable.Of(shape.Table, project));

    public static IEnumerable<string> LotImports(LotNames n)
    {
        var tables = n.Ledgers.Select(l => l.Table).Concat(n.Serial is null ? [] : [n.Serial]);
        foreach (var t in tables.DistinctBy(t => t.Class))
            yield return $"from app.models.{t.Module} import {t.Class}";
        yield return "from datetime import date as trace_date, datetime as trace_datetime";
    }

    public static IEnumerable<string> SerialImports(SerialNames n)
    {
        yield return $"from app.models.{n.Lot.Module} import {n.Lot.Class}";
    }

    public const string SerialLine = "    check_serial_lot(session, row)";

    public const string IdentifierLine = "    check_identifier(session, row)";

    private static string Text(string value) => JsonSerializer.Serialize(value);

    private static string Fill(string text, params (string Token, string Value)[] more)
    {
        var words = new (string, string)[]
        {
            ("§BAD_TYPE", Text(TraceWords.InvalidType)), ("§BAD_TITLE", Text(TraceWords.InvalidTitle)), ("§W_NEEDS_PICK", Text(TraceWords.NeedsPick)), ("§W_NEEDS_LOOKUP", Text(TraceWords.NeedsLookup)),
            ("§W_NOLOT", Text(TraceWords.NoLot)), ("§W_NOIDENTIFIER", Text(TraceWords.NoIdentifier)),
            ("§TAKEN_TYPE", Text(TraceWords.TakenType)), ("§TAKEN_TITLE", Text(TraceWords.TakenTitle)), ("§TAKEN_TEXT", Text(TraceWords.Taken)),
            ("§WRONG_TYPE", Text(TraceWords.WrongLotType)), ("§WRONG_TITLE", Text(TraceWords.WrongLotTitle)), ("§WRONG_TEXT", Text(TraceWords.WrongLot)),
        };
        return TemplateText.FillAll(text.Replace("\r\n", "\n"), [.. more, .. words]);
    }

    private static string Name(PythonTable table, ColumnModel? column) => column is null ? "None" : table.FieldOf(column).Name;

    /// <summary> The helpers above the routes of the lot table. </summary>
    public static string LotHelpers(LotNames n) => Fill("""
def trace_day(value) -> str | None:
    if value is None:
        return None
    return (value.date() if isinstance(value, trace_datetime) else value).isoformat()


def trace_past(value, today) -> bool:
    if value is None:
        return False
    return (value.date() if isinstance(value, trace_datetime) else value) < today


TRACE_KINDS = [§KINDS]


""", ("§KINDS", string.Join(", ", TracePlan.OnHandKinds.Select(Text))));

    /// <summary> The routes of the lot table; they go before the route that reads one row by its key. </summary>
    public static string LotRoutes(LotNames n, string readDepends, string userParameter)
    {
        var s = n.Shape;
        string best = s.BestBefore is null ? "None" : n.Lot.FieldOf(s.BestBefore).Name;
        var traceLedgers = new StringBuilder();
        var pickLedgers = new StringBuilder();
        foreach (var (ledger, table) in n.Ledgers)
        {
            string key = Name(table, ledger.Key), kind = Name(table, ledger.Kind), quantity = Name(table, ledger.Quantity), lot = Name(table, ledger.Lot), item = Name(table, ledger.Item);
            string at = ledger.Stamp is null ? "None" : $"trace_day({table.Class}.{Name(table, ledger.Stamp)})";
            string at2 = ledger.Stamp is null ? "None" : $"trace_day(row.{Name(table, ledger.Stamp)})";
            string reference = ledger.Reference is null ? "None" : $"row.{Name(table, ledger.Reference)}";
            traceLedgers.Append($$"""
    for row in session.scalars(select({{table.Class}}).where({{table.Class}}.{{lot}} == id)).all():
        lines.append({"ledger": "{{ledger.Table.TableName}}", "id": row.{{key}}, "kind": row.{{kind}}, "quantity": int(row.{{quantity}}), "at": {{at2}}, "reference": {{reference}}})

""");
            pickLedgers.Append($$"""
    for owner, amount in session.execute(select({{table.Class}}.{{lot}}, {{table.Class}}.{{quantity}}).where({{table.Class}}.{{item}} == item, {{table.Class}}.{{kind}}.in_(TRACE_KINDS), {{table.Class}}.{{lot}}.is_not(None))).all():
        held[owner] = held.get(owner, 0) + int(amount)

""");
            _ = at;
        }
        string serials = "    serials = []\n";
        if (n.Serial is { } serial)
        {
            var sh = s.Serial!;
            string status = sh.Status is null ? "None" : $"row.{Name(serial, sh.Status)}";
            string sale = sh.SaleLine is null ? "None" : $"row.{Name(serial, sh.SaleLine)}";
            serials = $$"""
    serials = [{"id": row.{{Name(serial, sh.Key)}}, "serial": row.{{Name(serial, sh.Serial)}}, "status": {{status}}, "saleLine": {{sale}}}
               for row in session.scalars(select({{serial.Class}}).where({{serial.Class}}.{{Name(serial, sh.Lot)}} == id).order_by({{serial.Class}}.{{Name(serial, sh.Key)}})).all()]

""";
        }
        return Fill(""""
@router.get("§ROUTE/{id}/§TRACE"§READ)
def lot_trace(id: int, session: Session = Depends(get_session)§USER):
    """Every ledger line that moved the lot, every serial of it and what is on hand (the trace of a recall)."""
    lot = session.execute(select(§LOT.§L_NUMBER, §LOT.§L_ITEM, §BEST).where(§LOT.§L_KEY == id)).first()
    if lot is None:
        raise ApiError(404, §BAD_TITLE, problem_type=§BAD_TYPE, detail=§W_NOLOT)
    lines: list = []
§TRACE_LEDGERS    lines.sort(key=lambda line: (line["at"] or "", line["id"]))
§SERIALS    on_hand = sum(line["quantity"] for line in lines if line["kind"] in TRACE_KINDS)
    sold = len([row for row in serials if row["saleLine"] is not None or row["status"] == "sold"])
    expired = trace_past(lot[2], trace_date.today())
    best = trace_day(lot[2])
    date_text = "" if best is None else f", expired {best}" if expired else f", best before {best}"
    summary = f"Lot {lot[0]} of item {lot[1]}: {on_hand} on hand, {len(lines)} ledger line(s), {len(serials)} serial(s) ({sold} sold){date_text}"
    return {"lot": id, "lotNumber": lot[0], "item": lot[1], "bestBefore": best, "expired": expired, "onHand": on_hand, "moved": len(lines), "serials": len(serials), "sold": sold,
            "lines": lines, "serialRows": serials, "summary": summary}


@router.get("§ROUTE/§PICK"§READ)
def lot_pick(item: int | None = Query(None), quantity: int | None = Query(None), session: Session = Depends(get_session)§USER):
    """The lots to take a quantity of an item from: the first to expire first, none that has expired or holds nothing."""
    if item is None or quantity is None or quantity <= 0:
        raise ApiError(400, §BAD_TITLE, problem_type=§BAD_TYPE, detail=§W_NEEDS_PICK)
    lots = session.execute(select(§LOT.§L_KEY, §LOT.§L_NUMBER, §BEST).where(§LOT.§L_ITEM == item)).all()
    held: dict = {}
§PICK_LEDGERS    today = trace_date.today()
    left = quantity
    take = []
    for lot in sorted((row for row in lots if not trace_past(row[2], today)), key=lambda row: (row[2] is None, trace_day(row[2]) or "", row[0])):
        on_hand = held.get(lot[0], 0)
        if on_hand <= 0 or left <= 0:
            continue
        taken = min(on_hand, left)
        take.append({"lot": lot[0], "lotNumber": lot[1], "bestBefore": trace_day(lot[2]), "onHand": on_hand, "take": taken})
        left -= taken
    names = ", ".join(f"{row['take']} from lot {row['lotNumber']}" + ("" if row["bestBefore"] is None else f" (best before {row['bestBefore']})") for row in take) or "no lot has stock"
    return {"item": item, "quantity": quantity, "enough": left == 0, "short": left, "lots": take, "summary": f"Item {item}: " + (f"take {names}" if left == 0 else f"short by {left}, {names}")}


"""", ("§ROUTE", n.Lot.Route), ("§TRACE", TracePlan.TraceRoute), ("§PICK", TracePlan.PickRoute), ("§READ", readDepends), ("§USER", userParameter), ("§LOT", n.Lot.Class),
            ("§L_KEY", Name(n.Lot, s.Key)), ("§L_NUMBER", Name(n.Lot, s.Number)), ("§L_ITEM", Name(n.Lot, s.Item)), ("§BEST", s.BestBefore is null ? "None" : $"{n.Lot.Class}.{best}"),
            ("§TRACE_LEDGERS", traceLedgers.ToString()), ("§PICK_LEDGERS", pickLedgers.ToString()), ("§SERIALS", serials));
    }

    /// <summary> The check of a serial save, above the routes of the serial table. </summary>
    public static string SerialHelpers(SerialNames n)
    {
        var sh = n.Shape.Serial!;
        string guard = sh.Lot.IsNullable ? $"    if row.{Name(n.Serial, sh.Lot)} is None:\n        return\n" : "";
        return Fill($$""""
def check_serial_lot(session: Session, row) -> None:
    """A serial that names a lot names a lot of its own item (400)."""
{{guard}}    with session.no_autoflush:
        fits = session.scalars(select(§LOT.§L_KEY).where(§LOT.§L_KEY == row.§S_LOT, §LOT.§L_ITEM == row.§S_ITEM)).first()
    if fits is None:
        session.rollback()
        raise ApiError(400, §WRONG_TITLE, problem_type=§WRONG_TYPE, detail=§WRONG_TEXT)


"""", ("§LOT", n.Lot.Class), ("§L_KEY", Name(n.Lot, n.Shape.Key)), ("§L_ITEM", Name(n.Lot, n.Shape.Item)), ("§S_LOT", Name(n.Serial, sh.Lot)), ("§S_ITEM", Name(n.Serial, sh.Item)));
    }

    /// <summary> The check of an identifier save and the route identify. </summary>
    public static string IdentifierHelpers(IdentifierNames n)
    {
        var s = n.Shape;
        return Fill(""""
def check_identifier(session: Session, row) -> None:
    """A scheme and a value belong to one row (409)."""
    with session.no_autoflush:
        query = select(§T.§KEY).where(§T.§SCHEME == row.§SCHEME, §T.§VALUE == row.§VALUE)
        if row.§KEY is not None:
            query = query.where(§T.§KEY != row.§KEY)
        taken = session.scalars(query).first()
    if taken is not None:
        session.rollback()
        raise ApiError(409, §TAKEN_TITLE, problem_type=§TAKEN_TYPE, detail=§TAKEN_TEXT)


"""", ("§T", n.Table.Class), ("§KEY", Name(n.Table, s.Key)), ("§SCHEME", Name(n.Table, s.Scheme)), ("§VALUE", Name(n.Table, s.Value)));
    }

    public static string IdentifierRoutes(IdentifierNames n, string readDepends, string userParameter)
    {
        var s = n.Shape;
        return Fill(""""
@router.get("§ROUTE/§IDENTIFY"§READ)
def identifier_identify(value: str | None = Query(None), scheme: str | None = Query(None), session: Session = Depends(get_session)§USER):
    """The item that has an identifier, by its value and, when it is known, its scheme."""
    if value is None or not value.strip():
        raise ApiError(400, §BAD_TITLE, problem_type=§BAD_TYPE, detail=§W_NEEDS_LOOKUP)
    query = select(§T.§KEY, §T.§ITEM, §T.§SCHEME, §T.§VALUE).where(§T.§VALUE == value.strip()).order_by(§T.§KEY)
    if scheme is not None and scheme.strip():
        query = query.where(§T.§SCHEME == scheme.strip())
    rows = session.execute(query).all()
    if not rows:
        raise ApiError(404, §BAD_TITLE, problem_type=§BAD_TYPE, detail=§W_NOIDENTIFIER)
    first = rows[0]
    more = f" ({len(rows)} rows match, the first is shown)" if len(rows) > 1 else ""
    return {"identifier": first[0], "item": first[1], "scheme": first[2], "value": first[3], "matches": len(rows), "summary": f"{first[2]} {first[3]} belongs to item {first[1]}{more}"}


"""", ("§ROUTE", n.Table.Route), ("§IDENTIFY", TracePlan.LookupRoute), ("§READ", readDepends), ("§USER", userParameter), ("§T", n.Table.Class), ("§KEY", Name(n.Table, s.Key)), ("§ITEM", Name(n.Table, s.Item)),
            ("§SCHEME", Name(n.Table, s.Scheme)), ("§VALUE", Name(n.Table, s.Value)));
    }
}
