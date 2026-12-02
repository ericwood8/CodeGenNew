using CodeGenNew.Core.OrderQuantity;

namespace CodeGenNew.Core.Python;

/// <summary> The Python (FastAPI) counterpart of <see cref="OrderQuantityWriter"/> (<c>OrderQuantityTables</c>). The words are <see cref="OrderQuantityWords"/>. </summary>
public static class PythonOrderQuantityWriter
{
    /// <summary> The line table and its product table as Python names. </summary>
    public sealed record Names(string Quantity, string Link, PythonTable Product, string ProductKey, string? Minimum, string? Multiple, string? Tenant, string? ProductTenant, PriceNames? Prices = null, string? ProductOwner = null, string? Unit = null, string? Entered = null);

    /// <summary> The price rows that carry a rule: <c>Context</c> is the line's field that leads to the currency, through <c>Parent</c> when there is one. </summary>
    public sealed record PriceNames(string Query, string Context, string ContextType, PythonTable? Parent, string? ParentKey, string? ParentCurrency, PythonTable Rows, string RowKey, string RowList, string RowItem,
        string RowBreak, string? Minimum, string? Multiple, PythonTable Lists, string ListKey, string Currency, string From, string To, string? Group)
    {
        /// <summary> The model classes the lookup reads, with their modules. </summary>
        public IEnumerable<PythonTable> Tables => Parent is null ? [Rows, Lists] : [Parent, Rows, Lists];
    }

    public static Names? NamesFor(OrderQuantityShape? shape, PythonTable line, ProjectSettings project)
    {
        if (shape is null)
            return null;
        var product = PythonTable.Of(shape.Product, project);
        return new Names(line.FieldOf(shape.Quantity).Name, line.FieldOf(shape.Link).Name, product, product.FieldOf(shape.ProductKey).Name,
            shape.Minimum is null ? null : product.FieldOf(shape.Minimum).Name, shape.Multiple is null ? null : product.FieldOf(shape.Multiple).Name,
            shape.Tenant is null ? null : line.FieldOf(shape.Tenant).Name, shape.ProductTenant is null ? null : product.FieldOf(shape.ProductTenant).Name, PriceNamesFor(shape.Prices, line, project), shape.ProductOwner is null ? null : product.FieldOf(shape.ProductOwner).Name,
            Units.UnitPlan.ForLine(shape.Line, project) is { } unit ? line.FieldOf(unit.Unit).Name : null, Units.UnitPlan.ForLine(shape.Line, project) is { } entered ? line.FieldOf(entered.Entered).Name : null);
    }

    private static PriceNames? PriceNamesFor(OrderPriceSource? source, PythonTable line, ProjectSettings project)
    {
        if (source is null)
            return null;
        var rows = PythonTable.Of(source.Rows.Table, project);
        var lists = PythonTable.Of(source.Rows.ListTable, project);
        var parent = source.Parent is null ? null : PythonTable.Of(source.Parent, project);
        var context = line.FieldOf(source.Context);
        return new PriceNames(source.Query, context.Name, source.Parent is null ? "str" : "int", parent, parent?.FieldOf(source.ParentKey!).Name, parent?.FieldOf(source.Currency).Name, rows,
            rows.FieldOf(source.Rows.Key).Name, rows.FieldOf(source.Rows.List).Name, rows.FieldOf(source.Rows.Item).Name, rows.FieldOf(source.Rows.MinQuantity).Name,
            source.Minimum is null ? null : rows.FieldOf(source.Minimum).Name, source.Multiple is null ? null : rows.FieldOf(source.Multiple).Name, lists, lists.FieldOf(source.Rows.ListKey).Name,
            lists.FieldOf(source.Rows.Currency).Name, lists.FieldOf(source.Rows.ValidFrom).Name, lists.FieldOf(source.Rows.ValidTo).Name, source.Rows.Group is null ? null : lists.FieldOf(source.Rows.Group).Name);
    }

    /// <summary> The words the helper needs from <c>datetime</c> and <c>sqlalchemy</c> for price rows. </summary>
    public static string[] DateWords(Names n) => n.Prices is null ? [] : ["date"];

    public static string[] SqlAlchemyWords(Names n) => n.Prices is null ? ["select"] : ["select", "func", "or_"];

    private static string PriceHelper(PriceNames p)
    {
        string wanted = p.Parent is null
            ? $"    asked = {p.Query}\n"
            : $"    with session.no_autoflush:\n        asked = None if {p.Query} is None else session.scalars(select({p.Parent.Class}.{p.ParentCurrency}).where({p.Parent.Class}.{p.ParentKey} == {p.Query}).limit(1)).first()\n";
        string noGroup = p.Group is null ? "" : $", {p.Lists.Class}.{p.Group}.is_(None)";
        var has = new[] { p.Minimum, p.Multiple }.OfType<string>().Select(f => $"{p.Rows.Class}.{f}.is_not(None)").ToList();
        string stated = has.Count == 1 ? has[0] : $"or_({string.Join(", ", has)})";
        string Pick(string? field) => field is null ? "None" : $"row.{field}";
        return $"def price_rule_of(session: Session, product, {p.Query}):\n"
            + "    \"\"\"The rule of the price row of the product in the list in force today in the order's currency with no customer group, or None.\"\"\"\n"
            + wanted
            + "    if product is None or not asked or not str(asked).strip():\n"
            + "        return None\n"
            + "    day = date.today()\n"
            + $"    lists = select({p.Lists.Class}.{p.ListKey}).where(func.upper({p.Lists.Class}.{p.Currency}) == str(asked).strip().upper(), {p.Lists.Class}.{p.From} <= day, or_({p.Lists.Class}.{p.To}.is_(None), {p.Lists.Class}.{p.To} >= day){noGroup})\n"
            + "    with session.no_autoflush:\n"
            + $"        rows = session.scalars(select({p.Rows.Class}).where({p.Rows.Class}.{p.RowItem} == product, {p.Rows.Class}.{p.RowList}.in_(lists), {stated})).all()\n"
            + "    if not rows:\n"
            + "        return None\n"
            + $"    row = min(rows, key=lambda r: (amount(r.{p.RowBreak}), r.{p.RowKey}))\n"
            + $"    return {Pick(p.Minimum)}, {Pick(p.Multiple)}\n"
            + "\n\n";
    }

    /// <summary> The helpers above the routes of the line table. </summary>
    public static string Helper(Names n) => TemplateText.FillAll(HelperText, ("§PRODUCT", n.Product.Class), ("§PK", n.ProductKey), ("§QTY", n.Quantity), ("§LINK", n.Link),
        ("§MINIMUM", Value(n, n.Minimum)), ("§MULTIPLE", Value(n, n.Multiple)),
        ("§W_MIN", OrderQuantityWords.MinimumWord), ("§W_ONLY", OrderQuantityWords.OnlyMultipleWord), ("§W_ALSO", OrderQuantityWords.AlsoMultipleWord),
        ("§TITLE", OrderQuantityWords.RefusedTitle), ("§TYPE", OrderQuantityWords.RefusedType), ("§REFUSED", OrderQuantityWords.Refused),
        // a tenant-owned product is read within the tenant of the line
        ("§TENANTPARAM", n.ProductTenant is null ? "" : ", tenant: int"), ("§TENANTWHERE", n.ProductTenant is null ? "" : $", {n.Product.Class}.{n.ProductTenant} == tenant"),
        ("§TENANTARG", n.Tenant is null ? "" : $", row.{n.Tenant}"),
        ("§PRICEHELPER", n.Prices is null ? "" : PriceHelper(n.Prices)),
        ("§CTXPARAM", n.Prices is null ? "" : $", {n.Prices.Query}=None"),
        ("§OWNERSPARAM", n.ProductOwner is null ? "" : ", owners=None"),
        ("§HIDDEN", n.ProductOwner is null ? "" : $"    if owners is not None:\n        with session.no_autoflush:\n            seen = session.scalars(select({n.Product.Class}.{n.ProductKey}).where({n.Product.Class}.{n.ProductKey} == product, {n.Product.Class}.{n.ProductOwner}.in_(owners)).limit(1)).first()\n        if seen is None:   # a product of another owner tells nothing\n            return {{\"minimum\": None, \"multiple\": None, \"first\": None, \"text\": \"\"}}\n"), ("§CTXKEY", n.Prices is null ? "" : $", row.{n.Prices.Context}"),
        ("§UNITKEY", n.Unit is null || n.Entered is null ? "" : $", row.{n.Unit}, amount(row.{n.Entered})"),
        ("§JUDGED", n.Unit is null || n.Entered is null ? $"row.{n.Quantity}" : $"row.{n.Entered} if row.{n.Unit} is not None and row.{n.Entered} is not None else row.{n.Quantity}"), ("§CTXARG", n.Prices is null ? "" : $", row.{n.Prices.Context}"),
        ("§CHOOSE", n.Prices is null ? "" : $"    priced = price_rule_of(session, product, {n.Prices.Query})\n    if priced is not None:\n        minimum, multiple = amount(priced[0]), amount(priced[1])\n"));

    private static string Value(Names n, string? field) => field is null ? "None" : $"found.{field} if found is not None else None";

    /// <summary> The route; it goes before the route that reads one row by its key. </summary>
    public static string Route(Names n, string route, string readDepends, string userParameter) => TemplateText.FillAll(RouteText, ("§ROUTE", route), ("§RULE", OrderQuantityPlan.RuleRoute),
        ("§READ", readDepends), ("§USER", userParameter), ("§TENANTARG", n.ProductTenant is null ? "" : ", user.tenant_id"),
        ("§CTXPARAM", n.Prices is null ? "" : $"{n.Prices.Query}: {n.Prices.ContextType} | None = None, "), ("§CTXARG", n.Prices is null ? "" : $", {n.Prices.Query}"),
        ("§SIGNEDIN", n.ProductOwner is null || userParameter.Length > 0 ? "" : ", user: CurrentUser = Depends(require_user)"), ("§OWNERSARG", n.ProductOwner is null ? "" : ", owners=visible_owners(user)"));

    /// <summary> The line of an update, before the sent values are put on the row. </summary>
    public const string StoredLine = "    quantity_stored = order_key(row)";

    public const string CreateLine = "    check_order_quantity(session, row, None)";

    public const string UpdateLine = "    check_order_quantity(session, row, quantity_stored)";

    private const string HelperText = """"
def amount(value) -> Decimal | None:
    return None if value is None else Decimal(str(value))


def number_text(value: Decimal) -> str:
    text = format(value, "f")
    return text.rstrip("0").rstrip(".") if "." in text else text


§PRICEHELPERdef order_rule_of(session: Session, product§TENANTPARAM§CTXPARAM§OWNERSPARAM) -> dict:
    """The smallest quantity and the multiple of a product, the first quantity both allow and the words of the rule (empty when the product has none or is not found)."""
§HIDDEN    found = None
    if product is not None:
        with session.no_autoflush:
            found = session.scalars(select(§PRODUCT).where(§PRODUCT.§PK == product§TENANTWHERE).limit(1)).first()
    minimum = amount(§MINIMUM)
    multiple = amount(§MULTIPLE)
§CHOOSE    minimum = minimum if minimum is not None and minimum > 0 else None
    multiple = multiple if multiple is not None and multiple > 0 else None
    first = minimum
    if multiple is not None:
        least = max(minimum or multiple, multiple)
        first = (least / multiple).to_integral_value(rounding=ROUND_CEILING) * multiple
    text = ""
    if minimum is not None:
        text = "§W_MIN" + number_text(minimum) + ("§W_ALSO" + number_text(multiple) if multiple is not None else "")
    elif multiple is not None:
        text = "§W_ONLY" + number_text(multiple)
    return {"minimum": minimum, "multiple": multiple, "first": first, "text": text}


def order_key(row) -> tuple:
    return row.§LINK, amount(row.§QTY)§CTXKEY§UNITKEY


def check_order_quantity(session: Session, row, stored: tuple | None) -> None:
    """A quantity the product's order rule does not allow is refused (400). A saved line whose product and quantity stay as they are is not judged again."""
    if stored == order_key(row) or row.§QTY is None or row.§LINK is None:
        return
    rule = order_rule_of(session, row.§LINK§TENANTARG§CTXARG)
    quantity = amount(§JUDGED)
    if (rule["minimum"] is not None and quantity < rule["minimum"]) or (rule["multiple"] is not None and quantity % rule["multiple"] != 0):
        session.rollback()
        raise ApiError(400, "§TITLE", problem_type="§TYPE", detail="§REFUSED" + rule["text"] + ".")
"""";

    private const string RouteText = """"
@router.get("§ROUTE/§RULE"§READ)
def order_rule(product: int | None = None, §CTXPARAMsession: Session = Depends(get_session)§USER§SIGNEDIN):
    """The order rule of a product, for the quantity box of a line."""
    return order_rule_of(session, product§TENANTARG§CTXARG§OWNERSARG)
"""";
}
