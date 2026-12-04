using CodeGenNew.Core.Python;

namespace CodeGenNew.Core.Cart;

/// <summary> The Python counterpart of <see cref="OrderTrackWriter"/>: <c>GET /order-track?number=&amp;email=</c> in the cart routes module. </summary>
public static class PythonOrderTrack
{
    /// <summary> The tables the route reads beyond those of the cart. </summary>
    public static IEnumerable<PythonTable> Models(OrderTrackShape t, ProjectSettings project) =>
        t.Shipment is null ? [] : [PythonTable.Of(t.Shipment.Shipment, project)];

    public static IEnumerable<string> Imports(OrderTrackShape t, ProjectSettings project)
    {
        yield return "import time";
        yield return "from fastapi import Request";
        if (t.Shipment is not null)
            yield return $"from app.routes.{PythonTable.Of(t.Shipment.Shipment, project).Module} import tracking_url";
    }

    public static string Code(OrderTrackShape t, ProjectSettings project)
    {
        var o = t.Orders;
        var order = PythonTable.Of(o.Table, project);
        var line = PythonTable.Of(o.Line, project);
        var buyer = PythonTable.Of(t.BuyerTable, project);
        string F(PythonTable table, ColumnModel column) => table.FieldOf(column).Name;
        string key = $"{order.Class}.{F(order, t.Number)}";
        string read = t.NumberIsText
            ? "    wanted_number = number.strip()\n"
            : "    try:\n        wanted_number = int(number.strip())\n    except ValueError:\n        raise track_unknown()\n";
        string description = t.Description is null ? "None" : $"row.{F(line, t.Description)}";
        string shipments = "[]";
        string shipmentCode = "";
        if (t.Shipment is { } s)
        {
            var shipment = PythonTable.Of(s.Shipment, project);
            string carrier = s.Carrier is null ? "None" : $"row.{F(shipment, s.Carrier)}", tracking = s.Tracking is null ? "None" : $"row.{F(shipment, s.Tracking)}";
            shipmentCode = $"    rows = session.scalars(select({shipment.Class}).where({shipment.Class}.{F(shipment, s.Order)} == found.{F(order, o.Key)}).order_by({shipment.Class}.{F(shipment, s.Key)})).all()\n"
                + $"    sent = [{{\"status\": (row.{F(shipment, s.Status)} or \"\").strip(), \"carrier\": {carrier}, \"tracking\": {tracking}, \"trackingUrl\": tracking_url({carrier}, {tracking}), \"shippedOn\": {(s.ShippedOn is null ? "None" : $"row.{F(shipment, s.ShippedOn)}")}}} for row in rows]\n";
            shipments = "sent";
        }
        string target = project.ApiAuth ? "track_router" : "router";
        string routerLine = project.ApiAuth ? "track_router = APIRouter()   # main.py includes it without the sign-in check\n\n\n" : "";
        string status = o.Status is null ? "None" : $"(found.{F(order, o.Status)} or \"\").strip()";
        string emailMatch = $"func.lower({buyer.Class}.{F(buyer, t.Email)}) == email.strip().lower()";
        return $$""""


TRACKS_PER_MINUTE = {{project.CartVisitorPerMinute}}
_tracks: dict[str, tuple[int, int]] = {}


def limit_track(request: Request) -> None:
    """One address makes at most TRACKS_PER_MINUTE order lookups a minute (CartVisitorPerMinute); the count is of this process."""
    address = request.client.host if request.client else ""
    minute = int(time.time() // 60)
    if len(_tracks) > 10000:
        _tracks.clear()
    seen, count = _tracks.get(address, (minute, 0))
    count = count + 1 if seen == minute else 1
    _tracks[address] = (minute, count)
    if count > TRACKS_PER_MINUTE:
        raise ApiError(429, "{{CartWords.BusyTitle}}", problem_type="{{CartWords.BusyType}}", detail="{{CartWords.Busy}}")


{{routerLine}}def track_unknown() -> ApiError:
    """A wrong number and a wrong email answer the same, so the route cannot be used to find orders."""
    return ApiError(404, "{{OrderTrackWords.UnknownTitle}}", problem_type="{{OrderTrackWords.UnknownType}}", detail="{{OrderTrackWords.Unknown}}")


@{{target}}.get("{{OrderTrackWords.Path}}", dependencies=[Depends(limit_track)])
def order_track(number: str | None = Query(None), email: str | None = Query(None), session: Session = Depends(get_session)):
    """The status, lines and shipments of an order, for a guest who knows its number and the email of its customer."""
    if not number or not number.strip() or not email or not email.strip():
        raise ApiError(400, "{{OrderTrackWords.InvalidTitle}}", problem_type="{{OrderTrackWords.InvalidType}}", detail="{{OrderTrackWords.Invalid}}")
{{read}}    found = session.scalars(select({{order.Class}}).where({{key}} == wanted_number)).first()
    if found is None or session.scalar(select(func.count()).select_from({{buyer.Class}}).where({{buyer.Class}}.{{F(buyer, t.BuyerKey)}} == found.{{F(order, o.Buyer)}}, {{emailMatch}})) == 0:
        raise track_unknown()
    rows = session.scalars(select({{line.Class}}).where({{line.Class}}.{{F(line, o.LineOrder)}} == found.{{F(order, o.Key)}}).order_by({{line.Class}}.{{F(line, o.LineKey)}})).all()
    lines = [{"description": {{description}}, "quantity": row.{{F(line, o.LineQuantity)}}, "unitPrice": row.{{F(line, o.LinePrice)}}} for row in rows]
{{shipmentCode}}    return {"number": str(found.{{F(order, t.Number)}}), "status": {{status}}, "placedOn": {{(o.PlacedOn is null ? "None" : $"found.{F(order, o.PlacedOn)}")}}, "currency": {{(o.Currency is null ? "None" : $"found.{F(order, o.Currency)}")}}, "total": {{(o.Total is null ? "None" : $"found.{F(order, o.Total)}")}}, "lines": lines, "shipments": {{shipments}}}

"""";
    }
}
