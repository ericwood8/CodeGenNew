using System.Text.Json;
using CodeGenNew.Core.Packing;

namespace CodeGenNew.Core.Python;

/// <summary> The Python (FastAPI) counterpart of <see cref="PackingWriter"/> (<c>PackingTables</c>). The unit's router module gets the check of a unit save and the routes rollup, packing-list and packing-check;
/// the content's router module gets the check of a content save (hazardous goods, quantity packed against quantity shipped). The words are <see cref="PackingWords"/>. </summary>
public static class PythonPackingWriter
{
    public sealed record Names(PackingShape Shape, PythonTable Unit, PythonTable Content, PythonTable? Item, PythonTable? Line);

    public static Names? NamesFor(PackingShape? shape, ProjectSettings project) =>
        shape is null ? null : new Names(shape, PythonTable.Of(shape.Unit, project), PythonTable.Of(shape.Content, project),
            shape.Shipped is { } shipped ? PythonTable.Of(shipped.Shape.Item, project) : null, shape.Shipped?.Shape.Description is not null ? PythonTable.Of(shape.Shipped!.Shape.Line, project) : null);

    /// <summary> The imports the module needs besides its own table. </summary>
    public static IEnumerable<string> Imports(Names n, bool unitModule)
    {
        var tables = unitModule ? new[] { n.Content, n.Item, n.Line } : new[] { n.Unit, n.Item };
        foreach (var t in tables.OfType<PythonTable>().DistinctBy(t => t.Class))
            yield return $"from app.models.{t.Module} import {t.Class}";
        if (unitModule)
        {
            yield return "from decimal import Decimal as PackDecimal";
            yield return "from html import escape as pack_escape";
        }
    }

    private static string Text(string value) => JsonSerializer.Serialize(value);

    private static string Fill(Names n, string text)
    {
        var s = n.Shape;
        string U(ColumnModel? c) => c is null ? "None" : n.Unit.FieldOf(c).Name;
        string C(ColumnModel? c) => c is null ? "None" : n.Content.FieldOf(c).Name;
        string Row(ColumnModel? c) => c is null ? "None" : "row." + n.Unit.FieldOf(c).Name;
        string Num(ColumnModel? c) => c is null ? "None" : "pack_number(row." + n.Unit.FieldOf(c).Name + ")";
        string CRow(ColumnModel? c) => c is null ? "None" : "row." + n.Content.FieldOf(c).Name;
        string Forbids(string value) => s.Flag is null ? "False" : s.Forbids ? $"bool({value})" : $"not {value}";
        var shape = s.Shipped?.Shape;
        string I(ColumnModel? c) => c is null || n.Item is null ? "None" : n.Item.FieldOf(c).Name;
        string L(ColumnModel? c) => c is null || n.Line is null ? "None" : n.Line.FieldOf(c).Name;
        return TemplateText.FillAll(text.Replace("\r\n", "\n"),
        [
            ("§UNIT", n.Unit.Class), ("§CONTENT", n.Content.Class), ("§ITEM", n.Item?.Class ?? "None"), ("§LINE", n.Line?.Class ?? "None"), ("§ROUTE", n.Unit.Route),
            ("§U_KEY", U(s.Key)), ("§U_PARENT", U(s.Parent)), ("§U_FLAG", U(s.Flag)), ("§U_SHIPMENT", U(s.Shipment)),
            ("§FORBIDS_FOUND", Forbids("found[0]")), ("§FORBIDS_ROW", Forbids(Row(s.Flag))),
            ("§R_CODE", Row(s.Code)), ("§R_TYPE", Row(s.UnitType)), ("§R_SEAL", Row(s.Seal)), ("§R_WEIGHT", Num(s.Weight)), ("§R_LENGTH", Num(s.Length)), ("§R_WIDTH", Num(s.Width)), ("§R_HEIGHT", Num(s.Height)),
            ("§R_SHIPMENT", Row(s.Shipment)), ("§DIVISOR", s.DimensionDivisor.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            ("§C_KEY", C(s.ContentKey)), ("§C_UNIT", C(s.ContentUnit)), ("§C_QTY", C(s.Quantity)), ("§C_ITEM", C(s.ShipmentItem)), ("§C_HAZ", C(s.Hazardous)),
            ("§CR_HAZ", CRow(s.Hazardous)), ("§CR_UNIT", CRow(s.ContentUnit)), ("§CR_QTY", CRow(s.Quantity)), ("§CR_ITEM", CRow(s.ShipmentItem)), ("§CR_KEY", CRow(s.ContentKey)),
            ("§CR_TMIN", CRow(s.TempMin)), ("§CR_TMAX", CRow(s.TempMax)),
            ("§I_KEY", I(shape?.ItemKey)), ("§I_SHIPMENT", I(shape?.ItemShipment)), ("§I_LINE", I(shape?.ItemLine)), ("§I_QTY", I(shape?.Quantity)),
            ("§L_KEY", L(shape?.LineKey)), ("§L_TEXT", L(shape?.Description)),
            ("§HAZ_TYPE", Text(PackingWords.HazardType)), ("§HAZ_TITLE", Text(PackingWords.HazardTitle)), ("§HAZ_TEXT", Text(PackingWords.Hazard)), ("§HAZ_INSIDE", Text(PackingWords.HazardInside)),
            ("§OVER_TYPE", Text(PackingWords.OverType)), ("§OVER_TITLE", Text(PackingWords.OverTitle)), ("§OVER_TEXT", Text(PackingWords.Over)),
            ("§BAD_TYPE", Text(PackingWords.InvalidType)), ("§BAD_TITLE", Text(PackingWords.InvalidTitle)), ("§W_NEEDS", Text(PackingWords.NeedsShipment)), ("§W_NEEDS_ONLY", Text(PackingWords.NeedsShipmentOnly)),
            ("§W_MISSING", Text(PackingWords.UnitMissing)),
            ("§WRONG_TITLE", Text(PackingWords.WrongShipmentTitle)), ("§WRONG_TYPE", Text(PackingWords.WrongShipmentType)), ("§WRONG_TEXT", Text(PackingWords.WrongShipment)),
            ("§BELOW_TITLE", Text(PackingWords.BelowTitle)), ("§BELOW_TYPE", Text(PackingWords.BelowType)), ("§BELOW_TEXT", Text(PackingWords.Below)), ("§W_LIST", PackingWords.Untitled),
        ]);
    }

    private static bool HasHazard(Names n) => n.Shape.Flag is not null && n.Shape.Hazardous is not null;

    /// <summary> The line of a create, before the row is added. </summary>
    public static string CreateLine(Names n, bool unitModule) => unitModule ? "    check_packing_unit(session, row, True)" : "    check_packing_content(session, row)";

    /// <summary> The line of an update, after the sent values are put on the row. </summary>
    public static string UpdateLine(Names n, bool unitModule) => unitModule ? "    check_packing_unit(session, row, False)" : "    check_packing_content(session, row)";

    /// <summary> The helpers and checks above the routes of the unit table. </summary>
    public static string UnitHelpers(Names n)
    {
        string text = UnitHelperText.Replace("§HAZARD_CHECK", HasHazard(n) ? HazardUnitCheck : "    return\n");
        text = text.Replace("§FORBIDS_FUNCTION", HasHazard(n) ? ForbidsFunction : "");
        text = text.Replace("§CONTENT_HAZ", n.Shape.Hazardous is null ? "False" : "bool(row.§C_HAZ)").Replace("§CONTENT_TMIN", n.Shape.TempMin is null ? "None" : "pack_number(row.§C_TMIN)")
            .Replace("§CONTENT_TMAX", n.Shape.TempMax is null ? "None" : "pack_number(row.§C_TMAX)").Replace("§CONTENT_ITEM", n.Shape.ShipmentItem is null ? "None" : "row.§C_ITEM");
        text = text.Replace("§C_TMIN", n.Content.FieldOf(n.Shape.TempMin ?? n.Shape.ContentKey).Name).Replace("§C_TMAX", n.Content.FieldOf(n.Shape.TempMax ?? n.Shape.ContentKey).Name);
        text = text.Replace("§ROOTS", Roots(n)).Replace("§LABELS", Labels(n));
        return Fill(n, text);
    }

    private const string ForbidsFunction = """"
def pack_forbids(session: Session, unit) -> bool:
    """Whether the unit, or a unit it sits inside, is marked not for hazardous goods."""
    seen = set()
    with session.no_autoflush:
        while unit is not None and unit not in seen:
            seen.add(unit)
            found = session.execute(select(§UNIT.§U_FLAG, §UNIT.§U_PARENT).where(§UNIT.§U_KEY == unit)).first()
            if found is None:
                return False
            if §FORBIDS_FOUND:
                return True
            unit = found[1]
    return False


"""";

    private const string HazardUnitCheck = """
    if is_new:
        return
    if not (§FORBIDS_ROW or pack_forbids(session, row.§U_PARENT)):
        return
    with session.no_autoflush:
        inside = [row.§U_KEY]
        level = [row.§U_KEY]
        while level:
            level = [key for key in session.scalars(select(§UNIT.§U_KEY).where(§UNIT.§U_PARENT.in_(level))).all() if key not in inside]
            inside += level
        held = session.execute(select(§CONTENT.§C_HAZ).where(§CONTENT.§C_UNIT.in_(inside))).scalars().all()
    if any(held):
        session.rollback()
        raise ApiError(400, §HAZ_TITLE, problem_type=§HAZ_TYPE, detail=§HAZ_INSIDE)
""";

    private static string Roots(Names n)
    {
        if (n.Shape.Shipment is null)
            return "    return []";
        return """
    rows = session.execute(select(§UNIT.§U_KEY, §UNIT.§U_PARENT).where(§UNIT.§U_SHIPMENT == shipment)).all()
    keys = {key for key, _ in rows}
    return [key for key, parent in rows if parent is None or parent not in keys]
""";
    }

    private static string Labels(Names n)
    {
        if (n.Item is null)
            return "    return {}";
        string texts = n.Line is null
            ? "    texts = {}"
            : "    texts = dict(session.execute(select(§LINE.§L_KEY, §LINE.§L_TEXT).where(§LINE.§L_KEY.in_([line for _, line in items]))).all())";
        return string.Join("\n",
            "    ids = sorted({row[\"item\"] for row in rows if row[\"item\"] is not None})",
            "    items = session.execute(select(§ITEM.§I_KEY, §ITEM.§I_LINE).where(§ITEM.§I_KEY.in_(ids))).all()",
            texts,
            "    return {key: (texts.get(line) or f\"shipment item #{key}\") for key, line in items}");
    }

    private const string UnitHelperText = """"
def pack_number(value) -> PackDecimal | None:
    return None if value is None else PackDecimal(str(value))


§FORBIDS_FUNCTION
def check_packing_unit(session: Session, row, is_new: bool) -> None:
    """A unit that holds hazardous goods, directly or in a unit inside it, cannot be marked not for hazardous goods or moved into a unit that is (400)."""
§HAZARD_CHECK

def pack_nodes(session: Session, roots: list) -> dict:
    """The units of the roots and every unit inside them, level by level."""
    nodes: dict = {}
    level = list(roots)
    while level:
        for row in session.execute(select(§UNIT).where(§UNIT.§U_KEY.in_(level)).execution_options(populate_existing=True)).scalars().all():
            nodes[row.§U_KEY] = {"key": row.§U_KEY, "parent": row.§U_PARENT, "code": §R_CODE, "type": §R_TYPE, "seal": §R_SEAL, "weight": §R_WEIGHT,
                                 "length": §R_LENGTH, "width": §R_WIDTH, "height": §R_HEIGHT, "shipment": §R_SHIPMENT}
        level = [key for key in session.scalars(select(§UNIT.§U_KEY).where(§UNIT.§U_PARENT.in_(list(nodes)))).all() if key not in nodes]
    return nodes


def pack_contents(session: Session, units: list) -> list:
    rows = session.execute(select(§CONTENT).where(§CONTENT.§C_UNIT.in_(units)).execution_options(populate_existing=True)).scalars().all()
    return [{"unit": row.§C_UNIT, "quantity": int(row.§C_QTY), "hazardous": §CONTENT_HAZ, "tempMin": §CONTENT_TMIN, "tempMax": §CONTENT_TMAX, "item": §CONTENT_ITEM} for row in rows]


def pack_volume(node: dict) -> PackDecimal | None:
    if node["length"] is None or node["width"] is None or node["height"] is None:
        return None
    return node["length"] * node["width"] * node["height"] / PackDecimal("§DIVISOR")


def pack_roots(session: Session, shipment) -> list:
§ROOTS


def pack_labels(session: Session, rows: list) -> dict:
§LABELS


"""";

    /// <summary> The routes of the unit table; they go before the route that reads one row by its key. </summary>
    public static string Routes(Names n, string readDepends, string userParameter)
    {
        string shipmentParameter = n.Shape.Shipment is null ? "" : "shipment: int | None = Query(None), ";
        string rootsLine = n.Shape.Shipment is null ? "    else:\n        raise ApiError(400, §BAD_TITLE, problem_type=§BAD_TYPE, detail=§W_NEEDS)\n"
            : "    elif shipment is not None:\n        roots = pack_roots(session, shipment)\n    else:\n        raise ApiError(400, §BAD_TITLE, problem_type=§BAD_TYPE, detail=§W_NEEDS)\n";
        string check = n.Shape.Shipped is null ? "" : CheckRoute;
        string text = RouteText.Replace("§SHIPMENT_PARAM", shipmentParameter).Replace("§ROOTS_LINE", rootsLine).Replace("§CHECK_ROUTE", check)
            .Replace("§READ", readDepends).Replace("§USER", userParameter)
            .Replace("§ROLLUP", PackingPlan.RollupRoute).Replace("§LISTROUTE", PackingPlan.ListRoute).Replace("§CHECKROUTE", PackingPlan.CheckRoute);
        return Fill(n, text);
    }

    private const string CheckRoute = """"
@router.get("§ROUTE/§CHECKROUTE"§READ)
def packing_check(shipment: int | None = Query(None), session: Session = Depends(get_session)§USER):
    """What each item of a shipment ships against what the units hold of it."""
    if shipment is None:
        raise ApiError(400, §BAD_TITLE, problem_type=§BAD_TYPE, detail=§W_NEEDS_ONLY)
    items = session.execute(select(§ITEM.§I_KEY, §ITEM.§I_QTY).where(§ITEM.§I_SHIPMENT == shipment).order_by(§ITEM.§I_KEY)).all()
    packed = session.execute(select(§CONTENT.§C_ITEM, §CONTENT.§C_QTY).where(§CONTENT.§C_ITEM.in_([key for key, _ in items]))).all()
    rows = []
    for key, shipped in items:
        held = sum(int(quantity) for item, quantity in packed if item == key)
        rows.append({"item": key, "shipped": int(shipped), "packed": held, "difference": int(shipped) - held, "status": "packed" if held == int(shipped) else "short" if held < int(shipped) else "over"})
    return {"shipment": shipment, "complete": all(row["status"] == "packed" for row in rows), "items": rows}


"""";

    private const string RouteText = """"
@router.get("§ROUTE/{id}/§ROLLUP"§READ)
def packing_rollup(id: int, session: Session = Depends(get_session)§USER):
    """What a unit holds with everything inside it: weight, volume, counts, hazardous goods and the storage temperatures all the goods allow."""
    nodes = pack_nodes(session, [id])
    if not nodes:
        raise ApiError(404, §BAD_TITLE, problem_type=§BAD_TYPE, detail=§W_MISSING)
    rows = pack_contents(session, list(nodes))
    root = nodes[id]
    weight = sum((node["weight"] or PackDecimal(0) for node in nodes.values()), PackDecimal(0))
    volume = pack_volume(root)
    contained = sum((pack_volume(node) or PackDecimal(0) for node in nodes.values() if node["parent"] == id), PackDecimal(0))
    lows = [row["tempMin"] for row in rows if row["tempMin"] is not None]
    highs = [row["tempMax"] for row in rows if row["tempMax"] is not None]
    low = max(lows) if lows else None
    high = min(highs) if highs else None
    return {"unit": id, "code": root["code"], "weight": weight, "ownWeight": root["weight"] or PackDecimal(0), "volume": volume, "containedVolume": contained,
            "fits": volume is None or contained <= volume, "units": len(nodes), "rows": len(rows), "quantity": sum(row["quantity"] for row in rows),
            "hazardous": any(row["hazardous"] for row in rows), "temperatureMin": low, "temperatureMax": high,
            "temperatureClash": low is not None and high is not None and low > high}


@router.get("§ROUTE/§LISTROUTE"§READ)
def packing_list(§SHIPMENT_PARAMunit: int | None = Query(None), session: Session = Depends(get_session)§USER):
    """The units of a shipment (or one unit and what is inside it) as a page to print."""
    if unit is not None:
        roots = [unit]
§ROOTS_LINE    nodes = pack_nodes(session, roots)
    rows = pack_contents(session, list(nodes))
    labels = pack_labels(session, rows)

    def text(value):
        return pack_escape("" if value is None else str(value))

    page = ["<!doctype html>", "<html lang=\"en\">", "<head>", "<meta charset=\"utf-8\">", "<title>§W_LIST</title>",
            "<style>body{font-family:sans-serif;margin:24px}ul{list-style:none;padding-left:22px}li{margin:4px 0}.u{font-weight:bold}.h{color:#b00020}</style>", "</head>", "<body>", "<h1>§W_LIST</h1>", "<ul>"]
    written: set = set()

    def write(key):
        node = nodes.get(key)
        if node is None or key in written:
            return
        written.add(key)
        line = f"<li><span class=\"u\">{text(node['code'] if node['code'] is not None else '#' + str(key))}</span>"
        if node["type"]:
            line += f" {text(node['type'])}"
        if node["seal"]:
            line += f", seal {text(node['seal'])}"
        if node["weight"] is not None:
            line += f", {text(node['weight'])} kg"
        page.append(line)
        held = [row for row in rows if row["unit"] == key]
        children = [child for child in nodes.values() if child["parent"] == key]
        if held or children:
            page.append("<ul>")
            for row in held:
                page.append(f"<li>{text(row['quantity'])} × {text(labels.get(row['item'], 'item'))}" + (" <span class=\"h\">(hazardous)</span>" if row["hazardous"] else "") + "</li>")
            for child in children:
                write(child["key"])
            page.append("</ul>")
        page.append("</li>")

    for root in roots:
        write(root)
    page += ["</ul>", "</body>", "</html>", ""]
    return HTMLResponse("\n".join(page))


§CHECK_ROUTE
"""";

    /// <summary> The helper above the routes of the content table. </summary>
    public static string ContentHelpers(Names n)
    {
        var s = n.Shape;
        string text = ContentHelperText.Replace("§FORBIDS_FUNCTION", HasHazard(n) ? ForbidsFunction : "")
            .Replace("§HAZARD_PART", HasHazard(n) ? "        if §CR_HAZ and pack_forbids(session, §CR_UNIT):\n            session.rollback()\n            raise ApiError(400, §HAZ_TITLE, problem_type=§HAZ_TYPE, detail=§HAZ_TEXT)\n" : "")
            .Replace("§WRONG_PART", s.Shipment is null || s.Shipped is null ? "" : WrongPart + "\n")
            .Replace("§SHIPMENT_FUNCTION", s.Shipment is null || s.Shipped is null ? "" : ShipmentFunction)
            .Replace("§OVER_PART", s.Shipped is null ? "" : OverPart + "\n");
        return Fill(n, text);
    }

    private const string OverPart = """
        if §CR_ITEM is not None:
            limit = session.scalar(select(§ITEM.§I_QTY).where(§ITEM.§I_KEY == §CR_ITEM))
            if limit is not None:
                others = session.scalars(select(§CONTENT.§C_QTY).where(§CONTENT.§C_ITEM == §CR_ITEM, §CONTENT.§C_KEY != §CR_KEY)).all()
                if sum(int(quantity) for quantity in others) + int(§CR_QTY) > int(limit):
                    session.rollback()
                    raise ApiError(400, §OVER_TITLE, problem_type=§OVER_TYPE, detail=§OVER_TEXT)
""";

    private const string ShipmentFunction = """"
def pack_unit_shipment(session: Session, unit):
    """The shipment of a unit: its own, else that of the nearest unit above it that has one."""
    seen = set()
    while unit is not None and unit not in seen:
        seen.add(unit)
        found = session.execute(select(§UNIT.§U_SHIPMENT, §UNIT.§U_PARENT).where(§UNIT.§U_KEY == unit)).first()
        if found is None:
            return None
        if found[0] is not None:
            return found[0]
        unit = found[1]
    return None


"""";

    private const string WrongPart = """
        if §CR_ITEM is not None:
            unit_side = pack_unit_shipment(session, §CR_UNIT)
            item_side = session.scalar(select(§ITEM.§I_SHIPMENT).where(§ITEM.§I_KEY == §CR_ITEM))
            if unit_side is not None and item_side is not None and unit_side != item_side:
                session.rollback()
                raise ApiError(400, §WRONG_TITLE, problem_type=§WRONG_TYPE, detail=§WRONG_TEXT)
""";

    /// <summary> The imports, the check and the line of the shipment item's route module. </summary>
    public static IEnumerable<string> ItemImports(Names n) => [$"from app.models.{n.Content.Module} import {n.Content.Class}"];

    public const string ItemUpdateLine = "    check_packing_item(session, row)";

    public static string ItemHelpers(Names n) => Fill(n, """"
def check_packing_item(session: Session, row) -> None:
    """A shipment item cannot ship less than is already packed of it (400)."""
    with session.no_autoflush:
        packed = session.scalars(select(§CONTENT.§C_QTY).where(§CONTENT.§C_ITEM == row.§I_KEY)).all()
    if sum(int(quantity) for quantity in packed) > int(row.§I_QTY):
        session.rollback()
        raise ApiError(400, §BELOW_TITLE, problem_type=§BELOW_TYPE, detail=§BELOW_TEXT)
"""");

    private const string ContentHelperText = """"
§SHIPMENT_FUNCTION§FORBIDS_FUNCTION
def check_packing_content(session: Session, row) -> None:
    """A hazardous item is refused in a unit marked not for hazardous goods (or inside one), and the quantity packed of a shipment item is never more than the shipment ships (400)."""
    with session.no_autoflush:
§HAZARD_PART§WRONG_PART§OVER_PART        return


"""";
}
