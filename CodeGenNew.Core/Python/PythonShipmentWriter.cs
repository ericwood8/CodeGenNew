using System.Text.Json;
using CodeGenNew.Core.Shipping;

namespace CodeGenNew.Core.Python;

/// <summary> The Python (FastAPI) counterpart of <see cref="ShipmentWriter"/> (<c>ShipmentTables</c>): the shipment's router module gets session events that check every flush that touches a shipment, its items,
/// an order or its lines and write the order's status, and the routes open, ship-open, slip and tracking. </summary>
public static class PythonShipmentWriter
{
    public sealed record Names(ShipmentShape Shape, PythonTable Shipment, PythonTable Item, PythonTable Line, PythonTable Order, IReadOnlyList<(string Carrier, string Url)> Carriers);

    public static Names? NamesFor(ShipmentShape? shape, ProjectSettings project) =>
        shape is null ? null : new Names(shape, PythonTable.Of(shape.Shipment, project), PythonTable.Of(shape.Item, project), PythonTable.Of(shape.Line, project), PythonTable.Of(shape.OrderTable, project), ShipmentPlan.CarrierUrls(project));

    /// <summary> The model imports the module needs besides the shipment itself. </summary>
    public static IEnumerable<string> Imports(Names n) =>
        new[] { n.Item, n.Line, n.Order }.Select(t => $"from app.models.{t.Module} import {t.Class}");

    private static string Text(string value) => JsonSerializer.Serialize(value);

    private static string Fill(Names n, string text)
    {
        var s = n.Shape;
        string shipment = n.Shipment.Class, item = n.Item.Class, line = n.Line.Class, order = n.Order.Class;
        string S(ColumnModel c) => n.Shipment.FieldOf(c).Name;
        string I(ColumnModel c) => n.Item.FieldOf(c).Name;
        string L(ColumnModel c) => n.Line.FieldOf(c).Name;
        string O(ColumnModel c) => n.Order.FieldOf(c).Name;
        return TemplateText.FillAll(text.Replace("\r\n", "\n"),
        [
            ("§S_KEY", S(s.Key)), ("§S_ORDER", S(s.Order)), ("§S_STATUS", S(s.Status)),
            ("§I_KEY", I(s.ItemKey)), ("§I_SHIPMENT", I(s.ItemShipment)), ("§I_LINE", I(s.ItemLine)), ("§I_QTY", I(s.Quantity)),
            ("§L_KEY", L(s.LineKey)), ("§L_ORDER", L(s.LineOrder)), ("§L_ORDERED", L(s.Ordered)), ("§L_DESCRIPTION", s.Description is null ? "None" : "row." + L(s.Description)),
            ("§O_KEY", O(s.OrderKey)), ("§O_STATUS", O(s.OrderStatus)),
            ("§SHIPMENT", shipment), ("§ITEM", item), ("§LINE", line), ("§ORDER", order),
            ("§ROUTE", n.Shipment.Route),
            ("§CARRIER_READ", s.Carrier is null ? "None" : "row." + S(s.Carrier)),
            ("§TRACKING_READ", s.Tracking is null ? "None" : "row." + S(s.Tracking)),
            ("§SHIPPED_ON_READ", s.ShippedOn is null ? "None" : "row." + S(s.ShippedOn)),
            ("§CARRIERS", string.Join(", ", n.Carriers.Select(c => $"{Text(c.Carrier.ToLowerInvariant())}: {Text(c.Url)}"))),
            ("§PLACED_L", Text(s.Placed.ToLowerInvariant())), ("§PARTLY_L", Text(s.Partly.ToLowerInvariant())), ("§SHIPPED_L", Text(s.Shipped.ToLowerInvariant())),
            ("§PLACED", Text(s.Placed)), ("§PARTLY", Text(s.Partly)), ("§SHIPPED", Text(s.Shipped)),
            ("§RULE_TYPE", Text(ShipmentWords.RuleType)), ("§RULE_TITLE", Text(ShipmentWords.RuleTitle)), ("§BAD_TYPE", Text(ShipmentWords.InvalidType)), ("§BAD_TITLE", Text(ShipmentWords.InvalidTitle)),
            ("§W_ORDER", Text(ShipmentWords.NeedsOrder)), ("§W_CARRIER", Text(ShipmentWords.NeedsCarrier)), ("§W_NO_ORDER", Text(ShipmentWords.OrderMissing)),
            ("§W_STATUS", Text(ShipmentWords.OrderNotShippable)), ("§W_NOTHING", Text(ShipmentWords.NothingOpen)), ("§W_OVER", Text(ShipmentWords.OverShipped)),
            ("§W_WRONG", Text(ShipmentWords.WrongOrder)), ("§W_ZERO", Text(ShipmentWords.ZeroShipped)),("§W_DERIVED", Text(ShipmentWords.DerivedStatus)),
            ("§STYLE", Text(ShipmentWriter.SlipStyle)),
        ]);
    }

    /// <summary> The helpers and the session events, written before the routes. </summary>
    public static string Helpers(Names n)
    {
        var s = n.Shape;
        string stamp = s.ShippedOn is null ? "" :
            $"    session.execute(sql_update(§SHIPMENT).where(§SHIPMENT.§S_ORDER == order, §SHIPMENT.{n.Shipment.FieldOf(s.ShippedOn).Name}.is_(None), func.lower(§SHIPMENT.§S_STATUS).in_([\"{ShipmentPlan.Sent}\", \"{ShipmentPlan.Delivered}\"]))\n"
            + $"                    .values({n.Shipment.FieldOf(s.ShippedOn).Name}=datetime.now()).execution_options(synchronize_session=False))\n";
        return Fill(n, $$""""
# ShipmentTables: every flush that touches a shipment, its items, an order or its lines is checked against the ordered quantities and writes the order's status, inside the same transaction.
SHIPPING_KEY = "shipping_{{n.Shipment.Module}}"
CARRIER_PAGES = {§CARRIERS}


def shipment_rule(message):
    return ApiError(409, §RULE_TITLE, problem_type=§RULE_TYPE, detail=message)


def shipment_invalid(message):
    return ApiError(400, §BAD_TITLE, problem_type=§BAD_TYPE, detail=message)


def tracking_url(carrier, number):
    page = CARRIER_PAGES.get((carrier or "").strip().lower())
    return page.replace("{{ShipmentPlan.NumberMark}}", quote(number.strip(), safe="")) if page and number and number.strip() else None


def status_word(status):
    return (status or "").strip().lower()


def follows(status):
    return status in (§PLACED_L, §PARTLY_L, §SHIPPED_L)


def lock_order(session, order):
    """Takes the order row first, so two writes of one order's shipments are checked one after the other."""
    session.execute(sql_update(§ORDER).where(§ORDER.§O_KEY == order).values(§O_STATUS=§ORDER.§O_STATUS).execution_options(synchronize_session=False))


def order_shipping(session, order):
    """The lines of an order with what is on shipments and what has been shipped, and whether a shipment holds a line of another order."""
    lines = session.execute(select(§LINE).where(§LINE.§L_ORDER == order).order_by(§LINE.§L_KEY).execution_options(populate_existing=True)).scalars().all()
    shipments = dict(session.execute(select(§SHIPMENT.§S_KEY, §SHIPMENT.§S_STATUS).where(§SHIPMENT.§S_ORDER == order)).all())
    items = session.execute(select(§ITEM.§I_SHIPMENT, §ITEM.§I_LINE, §ITEM.§I_QTY).where(§ITEM.§I_SHIPMENT.in_(list(shipments)))).all()
    states = {key: status_word(status) for key, status in shipments.items()}
    result = []
    for row in lines:
        own = [item for item in items if item[1] == row.§L_KEY]
        allocated = sum(item[2] for item in own if states[item[0]] not in ("{{ShipmentPlan.Returned}}", "{{ShipmentPlan.Cancelled}}"))
        shipped = sum(item[2] for item in own if states[item[0]] in ("{{ShipmentPlan.Sent}}", "{{ShipmentPlan.Delivered}}"))
        result.append({"line": row.§L_KEY, "description": §L_DESCRIPTION, "ordered": row.§L_ORDERED, "allocated": allocated, "shipped": shipped, "open": max(0, row.§L_ORDERED - allocated)})
    known = {row.§L_KEY for row in lines}
    return result, any(item[1] not in known for item in items)


def settle_order(session, order, derive):
    """Refuses quantities and statuses that do not fit, then writes the order's status when the flush asks for it."""
    status = session.scalar(select(§ORDER.§O_STATUS).where(§ORDER.§O_KEY == order))
    if status is None:
        return
    lines, wrong = order_shipping(session, order)
    if wrong:
        raise shipment_rule(§W_WRONG)
    if session.scalar(select(func.count()).select_from(§ITEM).where(§ITEM.§I_QTY <= 0, §ITEM.§I_SHIPMENT.in_(select(§SHIPMENT.§S_KEY).where(§SHIPMENT.§S_ORDER == order)))):
        raise shipment_rule(§W_ZERO)
    if any(line["allocated"] > line["ordered"] for line in lines):
        raise shipment_rule(§W_OVER)
    status = status_word(status)
    if not follows(status):
        if any(line["shipped"] > 0 for line in lines):
            raise shipment_rule(§W_STATUS)
        return
    if not derive:
        return
{{stamp}}    if lines and all(line["shipped"] >= line["ordered"] for line in lines):
        wanted = §SHIPPED
    else:
        wanted = §PARTLY if any(line["shipped"] > 0 for line in lines) else §PLACED
    if status != wanted.lower():
        session.execute(sql_update(§ORDER).where(§ORDER.§O_KEY == order).values(§O_STATUS=wanted).execution_options(synchronize_session=False))


@event.listens_for(Session, "before_flush")
def note_shipping(session, flush_context, instances):
    orders, derive = session.info.setdefault(SHIPPING_KEY, (set(), set()))

    def touched(order):
        orders.add(order)
        derive.add(order)

    def has_shipments(order):
        return session.scalar(select(§SHIPMENT.§S_KEY).where(§SHIPMENT.§S_ORDER == order).limit(1)) is not None

    for row in list(session.new) + [r for r in session.dirty if session.is_modified(r)] + list(session.deleted):
        stored = row not in session.new
        if isinstance(row, §SHIPMENT):
            if row.§S_ORDER is not None:
                touched(row.§S_ORDER)
            if stored:
                before = session.scalar(select(§SHIPMENT.§S_ORDER).where(§SHIPMENT.§S_KEY == row.§S_KEY))
                if before is not None:
                    touched(before)
        elif isinstance(row, §ITEM):
            parents = [row.§I_SHIPMENT]
            if stored:
                parents.append(session.scalar(select(§ITEM.§I_SHIPMENT).where(§ITEM.§I_KEY == row.§I_KEY)))
            for order in session.scalars(select(§SHIPMENT.§S_ORDER).where(§SHIPMENT.§S_KEY.in_([p for p in parents if p is not None]))).all():
                touched(order)
        elif isinstance(row, §LINE):
            heads = [row.§L_ORDER]
            if stored:
                heads.append(session.scalar(select(§LINE.§L_ORDER).where(§LINE.§L_KEY == row.§L_KEY)))
            for order in heads:
                # a line change moves the status only of an order that has shipments
                if order is not None and has_shipments(order):
                    touched(order)
        elif isinstance(row, §ORDER) and row not in session.deleted:
            was = status_word(session.scalar(select(§ORDER.§O_STATUS).where(§ORDER.§O_KEY == row.§O_KEY))) if stored else ""
            now = status_word(row.§O_STATUS) if row.§O_STATUS is not None else was
            if was == now:
                continue
            if now in (§PARTLY_L, §SHIPPED_L) or (was in (§PARTLY_L, §SHIPPED_L) and has_shipments(row.§O_KEY)):
                raise shipment_rule(§W_DERIVED)
            if stored:
                orders.add(row.§O_KEY)
    for order in sorted(orders):
        lock_order(session, order)


@event.listens_for(Session, "after_flush")
def check_shipping(session, flush_context):
    orders, derive = session.info.pop(SHIPPING_KEY, (set(), set()))
    for order in sorted(orders):
        settle_order(session, order, order in derive)
    for row in list(session.identity_map.values()):
        if (isinstance(row, §ORDER) and row.§O_KEY in orders) or (isinstance(row, §SHIPMENT) and inspect(row).dict.get("§S_ORDER") in orders):
            session.expire(row)


"""");
    }

    /// <summary> The routes of the shipment table, written before the routes with a key so that <c>open</c> is not read as a key. </summary>
    public static string Routes(Names n, string readDepends = "", string userParameter = "", string writeDepends = "")
    {
        var s = n.Shape;
        string carrierSet = s.Carrier is null ? "" : $", {n.Shipment.FieldOf(s.Carrier).Name}=carrier" + (s.Carrier.IsNullable ? "" : " or \"\"");
        string trackingSet = s.Tracking is null ? "" : $", {n.Shipment.FieldOf(s.Tracking).Name}=tracking_number" + (s.Tracking.IsNullable ? "" : " or \"\"");
        string needsCarrier = s.Carrier is { IsNullable: false } ? "    if carrier is None:\n        raise shipment_rule(§W_CARRIER)\n" : "";
        return Fill(n, $$""""
def order_answer(session, order):
    status = session.scalar(select(§ORDER.§O_STATUS).where(§ORDER.§O_KEY == order))
    if status is None:
        return None
    lines, _ = order_shipping(session, order)
    rows = session.execute(select(§SHIPMENT).where(§SHIPMENT.§S_ORDER == order).order_by(§SHIPMENT.§S_KEY).execution_options(populate_existing=True)).scalars().all()
    shipments = [{"shipment": row.§S_KEY, "status": row.§S_STATUS.strip(), "carrier": §CARRIER_READ, "trackingNumber": §TRACKING_READ,
                  "trackingUrl": tracking_url(§CARRIER_READ, §TRACKING_READ)} for row in rows]
    return {"order": order, "status": status.strip(), "lines": lines, "shipments": shipments}


@router.get("§ROUTE/{{ShipmentPlan.OpenRoute}}"{{readDepends}})
def shipment_open(order: int | None = Query(None), session: Session = Depends(get_session){{userParameter}}):
    """What is left to ship of an order and the shipments it has."""
    if order is None:
        raise shipment_invalid(§W_ORDER)
    answer = order_answer(session, order)
    if answer is None:
        raise shipment_invalid(§W_NO_ORDER)
    return answer


@router.post("§ROUTE/{{ShipmentPlan.ShipOpenRoute}}", status_code=201{{writeDepends}})
def shipment_ship_open(response: Response, order: int | None = Query(None), carrier: str | None = Query(None), tracking_number: str | None = Query(None, alias="trackingNumber"),
                       session: Session = Depends(get_session){{userParameter}}):
    """A shipment, still being packed, of everything of the order that is on no shipment yet."""
    if order is None:
        raise shipment_invalid(§W_ORDER)
    carrier = (carrier or "").strip() or None
    tracking_number = (tracking_number or "").strip() or None
{{needsCarrier}}    lock_order(session, order)
    status = session.scalar(select(§ORDER.§O_STATUS).where(§ORDER.§O_KEY == order))
    if status is None:
        raise shipment_rule(§W_NO_ORDER)
    if not follows(status_word(status)):
        raise shipment_rule(§W_STATUS)
    open_lines = [line for line in order_shipping(session, order)[0] if line["open"] > 0]
    if not open_lines:
        raise shipment_rule(§W_NOTHING)
    shipment = §SHIPMENT(§S_ORDER=order, §S_STATUS="{{ShipmentPlan.Packing}}"{{carrierSet}}{{trackingSet}})
    session.add(shipment)
    session.flush()
    key = shipment.§S_KEY
    session.add_all([§ITEM(§I_SHIPMENT=key, §I_LINE=line["line"], §I_QTY=line["open"]) for line in open_lines])
    session.commit()
    response.headers["Location"] = f"§ROUTE/{key}"
    return {"shipment": key, "order": order_answer(session, order)}


@router.get("§ROUTE/{id}/{{ShipmentPlan.SlipRoute}}"{{readDepends}})
def shipment_slip(id: int, session: Session = Depends(get_session){{userParameter}}):
    """The packing slip of a shipment as a page to print."""
    row = session.get(§SHIPMENT, id)
    if row is None:
        raise ApiError(404, "Not found.")
    items = session.execute(select(§ITEM.§I_LINE, §ITEM.§I_QTY).where(§ITEM.§I_SHIPMENT == id).order_by(§ITEM.§I_KEY)).all()
    carrier, tracking, shipped_on = §CARRIER_READ, §TRACKING_READ, §SHIPPED_ON_READ
    order, status = row.§S_ORDER, row.§S_STATUS.strip()
    lines = {line["line"]: line for line in order_shipping(session, order)[0]}

    def text(value):
        return escape("" if value is None else str(value))

    page = ["<!doctype html>", "<html lang=\"en\">", "<head>", "<meta charset=\"utf-8\">", f"<title>Packing slip {id}</title>", "<style>" + §STYLE + "</style>", "</head>", "<body>"]
    head = f"<h1>Packing slip {id}</h1>\n<p>Order {text(order)}<br>Status {text(status)}"
    if carrier is not None:
        head += f"<br>Carrier {text(carrier)}"
    if tracking is not None:
        head += f"<br>Tracking number {text(tracking)}"
    if shipped_on is not None:
        head += f"<br>Shipped on {shipped_on:%Y-%m-%d}"
    page += [head + "</p>", "<table>", "<tr><th>Line</th><th>Description</th><th class=\"n\">Ordered</th><th class=\"n\">In this shipment</th></tr>"]
    for line, quantity in items:
        of = lines.get(line, {})
        page.append(f"<tr><td>{text(line)}</td><td>{text(of.get('description'))}</td><td class=\"n\">{text(of.get('ordered'))}</td><td class=\"n\">{text(quantity)}</td></tr>")
    page += ["</table>", "<p><button onclick=\"window.print()\">Print</button></p>", "</body>", "</html>", ""]
    return HTMLResponse("\n".join(page))


@router.get("§ROUTE/{id}/{{ShipmentPlan.TrackingRoute}}"{{readDepends}})
def shipment_tracking(id: int, session: Session = Depends(get_session){{userParameter}}):
    """The tracking number of a shipment and the address of its carrier's page for it (null when the carrier has none)."""
    row = session.get(§SHIPMENT, id)
    if row is None:
        raise ApiError(404, "Not found.")
    return {"shipment": id, "carrier": §CARRIER_READ, "trackingNumber": §TRACKING_READ, "url": tracking_url(§CARRIER_READ, §TRACKING_READ)}


"""");
    }
}
