using System.Text.Json;
using CodeGenNew.Core.Units;

namespace CodeGenNew.Core.Python;

/// <summary> The Python (FastAPI) counterpart of <see cref="UnitWriter"/> (<c>UnitTables</c>): the check of a pack level save and the route convert of the table. The words are <see cref="UnitWords"/>. </summary>
public static class PythonUnitWriter
{
    public sealed record Names(UnitShape Shape, PythonTable Table, PythonTable Unit, PythonTable Item, ProjectSettings Project);

    public static Names? For(UnitShape? shape, ProjectSettings project) =>
        shape is null ? null : new Names(shape, PythonTable.Of(shape.Table, project), PythonTable.Of(shape.UnitTable, project), PythonTable.Of(shape.ItemTable, project), project);

    public static IEnumerable<string> Imports(Names n)
    {
        yield return "from decimal import Decimal as UnitDecimal";
        yield return "from sqlalchemy import func as unit_func";
        yield return $"from app.models.{n.Unit.Module} import {n.Unit.Class} as UnitOfMeasureRow";
        if (n.Shape.Fractions is not null || n.Shape.Price is not null)
            yield return $"from app.models.{n.Item.Module} import {n.Item.Class} as UnitItemRow";
        if (n.Shape.Identifier is { } identifier)
        {
            var table = PythonTable.Of(identifier.Table, n.Project);
            yield return $"from app.models.{table.Module} import {table.Class} as UnitIdentifierRow";
        }
    }

    public sealed record LineNames(UnitLineShape Shape, PythonTable Line, PythonTable Pack, PythonTable Item, IReadOnlyList<PythonTable> Hops);

    public static LineNames? LineFor(UnitLineShape? shape, ProjectSettings project) =>
        shape is null ? null : new LineNames(shape, PythonTable.Of(shape.Table, project), PythonTable.Of(shape.Pack.Table, project), PythonTable.Of(shape.Pack.ItemTable, project), (shape.Via ?? []).Select(h => PythonTable.Of(h.Target, project)).ToList());

    public static IEnumerable<string> LineImports(LineNames n)
    {
        yield return "from decimal import Decimal as UnitDecimal";
        yield return $"from app.models.{n.Pack.Module} import {n.Pack.Class} as UnitPackRow";
        if (n.Shape.Pack.Fractions is not null)
            yield return $"from app.models.{n.Item.Module} import {n.Item.Class} as UnitItemRow";
        for (int i = 0; i < n.Hops.Count; i++)
            yield return $"from app.models.{n.Hops[i].Module} import {n.Hops[i].Class} as UnitHopRow{i}";
    }

    public const string LineCall = "    apply_unit_line(session, row)";

    public const string CheckLine = "    check_unit(session, row)";

    private static string Text(string value) => JsonSerializer.Serialize(value);

    private static string Fill(string text, params (string Token, string Value)[] more)
    {
        var words = new (string, string)[]
        {
            ("§Q_TYPE", Text(UnitWords.QuantityType)), ("§Q_TITLE", Text(UnitWords.QuantityTitle)), ("§Q_TEXT", Text(UnitWords.Quantity)),
            ("§BQ_TYPE", Text(UnitWords.BaseQuantityType)), ("§BQ_TITLE", Text(UnitWords.BaseQuantityTitle)), ("§BQ_TEXT", Text(UnitWords.BaseQuantity)),
            ("§TAKEN_TYPE", Text(UnitWords.TakenType)), ("§TAKEN_TITLE", Text(UnitWords.TakenTitle)), ("§TAKEN_TEXT", Text(UnitWords.Taken)),
            ("§BT_TYPE", Text(UnitWords.BaseTakenType)), ("§BT_TITLE", Text(UnitWords.BaseTakenTitle)), ("§BT_TEXT", Text(UnitWords.BaseTaken)),
            ("§BAD_TYPE", Text(UnitWords.InvalidType)), ("§BAD_TITLE", Text(UnitWords.InvalidTitle)), ("§W_NEEDS", Text(UnitWords.NeedsConvert)),
            ("§UNK_TYPE", Text(UnitWords.UnknownType)), ("§UNK_TITLE", Text(UnitWords.UnknownTitle)), ("§UNK_TEXT", Text(UnitWords.Unknown)),
            ("§GT_TYPE", Text(UnitWords.GtinType)), ("§GT_TITLE", Text(UnitWords.GtinTitle)), ("§GT_TEXT", Text(UnitWords.Gtin)),
            ("§LN_TYPE", Text(UnitWords.LineType)), ("§LN_TITLE", Text(UnitWords.LineTitle)), ("§LN_TEXT", Text(UnitWords.Line)),
            ("§FR_TYPE", Text(UnitWords.FractionType)), ("§FR_TITLE", Text(UnitWords.FractionTitle)), ("§FR_TEXT", Text(UnitWords.Fraction)),
        };
        return TemplateText.FillAll(text.Replace("\r\n", "\n"), [.. more, .. words]);
    }

    private static string F(PythonTable table, ColumnModel column) => table.FieldOf(column).Name;

    public static string Helpers(Names n)
    {
        var s = n.Shape;
        string baseQuantity = s.Base is null ? "" : $"    if row.{F(n.Table, s.Base)} and held != 1:\n        session.rollback()\n        raise ApiError(400, §BQ_TITLE, problem_type=§BQ_TYPE, detail=§BQ_TEXT)\n";
        string baseTaken = s.Base is null ? "" :
            $"    if row.{F(n.Table, s.Base)}:\n        with session.no_autoflush:\n            query = select(§T.§KEY).where(§T.§ITEM == row.§ITEM, §T.{F(n.Table, s.Base)}.is_(True))\n            if row.§KEY is not None:\n                query = query.where(§T.§KEY != row.§KEY)\n            other = session.scalars(query).first()\n        if other is not None:\n            session.rollback()\n            raise ApiError(409, §BT_TITLE, problem_type=§BT_TYPE, detail=§BT_TEXT)\n";
        string gtinCheck = "";
        if (s.Gtin is not null)
        {
            var gtin = F(n.Table, s.Gtin);
            gtinCheck = $"    if row.{gtin} is not None and str(row.{gtin}).strip():\n        gtin = str(row.{gtin}).strip()\n        with session.no_autoflush:\n"
                + $"            other = session.scalars(select(§T.§KEY).where(§T.{gtin} == gtin, §T.§ITEM != row.§ITEM)).first()\n";
            if (s.Identifier is { } identifier)
            {
                var table = PythonTable.Of(identifier.Table, n.Project);
                gtinCheck += $"            if other is None:\n                other = session.scalars(select(UnitIdentifierRow.{F(table, identifier.Key)}).where(UnitIdentifierRow.{F(table, identifier.Value)} == gtin, UnitIdentifierRow.{F(table, identifier.Item)} != row.§ITEM)).first()\n";
            }
            gtinCheck += "        if other is not None:\n            session.rollback()\n            raise ApiError(409, §GT_TITLE, problem_type=§GT_TYPE, detail=§GT_TEXT)\n";
        }
        return Fill(""""
def check_unit(session: Session, row) -> None:
    """A unit holds more than zero of the base unit, the base unit holds exactly 1, an item has a unit once and one base unit."""
    held = UnitDecimal(str(row.§Q))
    if held <= 0:
        session.rollback()
        raise ApiError(400, §Q_TITLE, problem_type=§Q_TYPE, detail=§Q_TEXT)
§BASEQUANTITY    with session.no_autoflush:
        query = select(§T.§KEY).where(§T.§ITEM == row.§ITEM, §T.§UNIT == row.§UNIT)
        if row.§KEY is not None:
            query = query.where(§T.§KEY != row.§KEY)
        taken = session.scalars(query).first()
    if taken is not None:
        session.rollback()
        raise ApiError(409, §TAKEN_TITLE, problem_type=§TAKEN_TYPE, detail=§TAKEN_TEXT)
§BASETAKEN§GTINCHECK

"""".Replace("§BASEQUANTITY", baseQuantity).Replace("§BASETAKEN", baseTaken).Replace("§GTINCHECK", gtinCheck), ("§T", n.Table.Class), ("§Q", F(n.Table, s.Quantity)), ("§ITEM", F(n.Table, s.Item)), ("§UNIT", F(n.Table, s.Unit)), ("§KEY", F(n.Table, s.Key)));
    }

    public static string Routes(Names n, string readDepends, string userParameter)
    {
        var s = n.Shape;
        string fraction = s.Fractions is null ? "" :
            $"    allowed = session.scalars(select(UnitItemRow.{F(n.Item, s.Fractions)}).where(UnitItemRow.{F(n.Item, s.ItemKey)} == item)).first()\n    if allowed is not None and not allowed and result != result.to_integral_value():\n        raise ApiError(400, §FR_TITLE, problem_type=§FR_TYPE, detail=§FR_TEXT)\n";
        string price = s.Price is null
            ? "    from_price = None\n    to_price = None\n"
            : $"    base_price = session.scalars(select(UnitItemRow.{F(n.Item, s.Price)}).where(UnitItemRow.{F(n.Item, s.ItemKey)} == item)).first()\n"
            + "    from_price = None if base_price is None else float(round(UnitDecimal(str(base_price)) * UnitDecimal(str(source[1])), 4))\n"
            + "    to_price = None if base_price is None else float(round(UnitDecimal(str(base_price)) * UnitDecimal(str(target[1])), 4))\n";
        return Fill(""""
def unit_text(value: UnitDecimal) -> str:
    text = format(value.quantize(UnitDecimal("0.0001")).normalize(), "f")
    return text


@router.get("§ROUTE/§CONVERT"§READ)
def convert_units(item: int | None = Query(None), from_unit: str | None = Query(None, alias="from"), to_unit: str | None = Query(None, alias="to"), quantity: UnitDecimal | None = Query(None), session: Session = Depends(get_session)§USER):
    """A quantity of an item in one of its units, in another of its units."""
    if item is None or quantity is None or from_unit is None or not from_unit.strip() or to_unit is None or not to_unit.strip():
        raise ApiError(400, §BAD_TITLE, problem_type=§BAD_TYPE, detail=§W_NEEDS)
    wanted_from = from_unit.strip().lower()
    wanted_to = to_unit.strip().lower()
    rows = session.execute(
        select(UnitOfMeasureRow.§UC, §T.§Q)
        .join(UnitOfMeasureRow, UnitOfMeasureRow.§UK == §T.§UNIT)
        .where(§T.§ITEM == item, unit_func.lower(UnitOfMeasureRow.§UC).in_([wanted_from, wanted_to]))
    ).all()
    source = next((row for row in rows if str(row[0]).lower() == wanted_from), None)
    target = next((row for row in rows if str(row[0]).lower() == wanted_to), None)
    if source is None or target is None or UnitDecimal(str(target[1])) <= 0:
        raise ApiError(404, §UNK_TITLE, problem_type=§UNK_TYPE, detail=§UNK_TEXT)
    result = quantity * UnitDecimal(str(source[1])) / UnitDecimal(str(target[1]))
§FRACTION§PRICE    summary = f"{unit_text(quantity)} {source[0]} = {unit_text(result)} {target[0]}"
    return {"item": item, "from": str(source[0]), "to": str(target[0]), "quantity": float(quantity), "result": float(result), "fromPrice": from_price, "toPrice": to_price, "summary": summary}


"""", ("§ROUTE", n.Table.Route), ("§CONVERT", UnitPlan.ConvertRoute), ("§READ", readDepends), ("§USER", userParameter), ("§T", n.Table.Class), ("§Q", F(n.Table, s.Quantity)), ("§ITEM", F(n.Table, s.Item)),
            ("§UNIT", F(n.Table, s.Unit)), ("§UC", F(n.Unit, s.UnitCode)), ("§UK", F(n.Unit, s.UnitKey)), ("§FRACTION", fraction), ("§PRICE", price));
    }

    public static string LineHelpers(LineNames n)
    {
        var s = n.Shape;
        var p = s.Pack;
        string itemFractions = p.Fractions is null ? "" :
            $"    item_fractions = session.scalars(select(UnitItemRow.{F(n.Item, p.Fractions)}).where(UnitItemRow.{F(n.Item, p.ItemKey)} == §ITEMEXPR)).first()\n    if item_fractions is not None and not item_fractions:\n        allowed = False\n";
        string stored = s.Quantity.CSharpBase() is "decimal" or "double" or "float" ? "float(stored)" : "int(stored)";
        string itemDecl = "", itemExpr = s.Via is null ? $"row.{F(n.Line, s.Item)}" : "";
        if (s.Via is { Count: > 0 } via)
        {
            itemDecl = $"        item_key = row.{F(n.Line, via[0].Fk)}\n";
            for (int i = 0; i < via.Count; i++)
            {
                string next = i == via.Count - 1 ? F(n.Hops[i], s.Item) : F(n.Hops[i], via[i + 1].Fk);
                itemDecl += $"        item_key = session.scalars(select(UnitHopRow{i}.{next}).where(UnitHopRow{i}.{F(n.Hops[i], via[i].TargetKey)} == item_key)).first()\n"
                    + "        if item_key is None:\n            session.rollback()\n            raise ApiError(400, " + Text(UnitWords.UnknownTitle) + ", problem_type=" + Text(UnitWords.UnknownType) + ", detail=" + Text(UnitWords.Unknown) + ")\n";
            }
            itemExpr = "item_key";
        }
        string clearPy = s.PerUnit is null ? "" : $"        row.{F(n.Line, s.PerUnit)} = None\n";
        string setPricePy = "";
        if (s.PerUnit is not null && s.Price is not null)
        {
            string worked = $"round(UnitDecimal(str(row.{F(n.Line, s.Price)})) * UnitDecimal(str(held)), 4)";
            setPricePy = $"    row.{F(n.Line, s.PerUnit)} = {(s.PerUnit.CSharpBase().TrimEnd('?') == "decimal" ? worked : $"float({worked})")}\n";
        }
        return Fill(""""
def apply_unit_line(session: Session, row) -> None:
    """A line that names a unit and the quantity in it stores the quantity of the base unit."""
    if row.§UNIT is None:
§CLEARPY        return
    if row.§ENTERED is None:
        session.rollback()
        raise ApiError(400, §LN_TITLE, problem_type=§LN_TYPE, detail=§LN_TEXT)
    with session.no_autoflush:
§ITEMDECL
        held = session.scalars(select(UnitPackRow.§PQ).where(UnitPackRow.§PITEM == §ITEMEXPR, UnitPackRow.§PUNIT == row.§UNIT)).first()
        if held is None or UnitDecimal(str(held)) <= 0:
            session.rollback()
            raise ApiError(400, §UNK_TITLE, problem_type=§UNK_TYPE, detail=§UNK_TEXT)
        stored = UnitDecimal(str(row.§ENTERED)) * UnitDecimal(str(held))
        allowed = §FRACTIONAL
§ITEMFRACTIONS    if stored != stored.to_integral_value() and not allowed:
        session.rollback()
        raise ApiError(400, §FR_TITLE, problem_type=§FR_TYPE, detail=§FR_TEXT)
    row.§Q = §STORED
§SETPRICEPY


"""".Replace("§ITEMFRACTIONS", itemFractions), ("§UNIT", F(n.Line, s.Unit)), ("§ENTERED", F(n.Line, s.Entered)), ("§PQ", F(n.Pack, p.Quantity)), ("§PITEM", F(n.Pack, p.Item)),
            ("§CLEARPY", clearPy), ("§SETPRICEPY", setPricePy), ("§ITEMDECL", itemDecl.TrimEnd('\n')), ("§ITEMEXPR", itemExpr),
            ("§PUNIT", F(n.Pack, p.Unit)), ("§Q", F(n.Line, s.Quantity)), ("§FRACTIONAL", s.Quantity.IsFractionalColumn ? "True" : "False"), ("§STORED", stored));
    }
}
