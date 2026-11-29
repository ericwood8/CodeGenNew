using CodeGenNew.Core.Manufacturer;

namespace CodeGenNew.Core.Python;

/// <summary> The Python (FastAPI) counterpart of <see cref="ManufacturerNumberWriter"/> (<c>ManufacturerNumberTables</c>). The words are <see cref="ManufacturerWords"/>. </summary>
public static class PythonManufacturerWriter
{
    /// <summary> The product table (and the table of old and alternate numbers, when there is one) as Python names. </summary>
    public sealed record Names(string Class, string Key, string Maker, string Number, IReadOnlyList<(string Field, bool Nullable)> Others, PythonTable? Numbers, string? Link, string? Value, string? Tenant, string? NumberTenant);

    public static Names? NamesFor(ManufacturerNumberShape? shape, PythonTable product, ProjectSettings project)
    {
        if (shape is null)
            return null;
        var numbers = shape.Numbers is null ? null : PythonTable.Of(shape.Numbers, project);
        return new Names(product.Class, product.FieldOf(shape.Key).Name, product.FieldOf(shape.Maker).Name, product.FieldOf(shape.Number).Name,
            shape.Others.Select(c => (product.FieldOf(c).Name, c.IsNullable)).ToList(), numbers, numbers?.FieldOf(shape.Link!).Name, numbers?.FieldOf(shape.Value!).Name,
            shape.Tenant is null ? null : product.FieldOf(shape.Tenant).Name, shape.NumberTenant is null ? null : numbers!.FieldOf(shape.NumberTenant).Name);
    }

    /// <summary> The helper above the routes of the product table. </summary>
    public static string Helper(Names n) => TemplateText.FillAll(HelperText, ("§CLASS", n.Class), ("§KEY", n.Key), ("§MAKER", n.Maker), ("§NUMBER", n.Number),
        ("§TITLE", ManufacturerWords.TakenTitle), ("§TYPE", ManufacturerWords.TakenType), ("§W_TAKEN", ManufacturerWords.Taken),
        ("§WITHIN", n.Tenant is null ? "" : " within its tenant"), ("§TENANTPARAM", n.Tenant is null ? "" : "tenant: int, "), ("§TENANTWHERE", n.Tenant is null ? "" : $", {n.Class}.{n.Tenant} == tenant"),
        ("§TENANTARG", n.Tenant is null ? "" : $"row.{n.Tenant}, "));

    /// <summary> The two routes; they go before the route that reads one row by its key. </summary>
    public static string Routes(Names n, string route, string schema, string readDepends, string userParameter)
    {
        var others = n.Others.Select(o => $"func.lower({n.Class}.{o.Field}) == wanted").ToList();
        if (n.Numbers is not null)
            others.Add($"{n.Class}.{n.Key}.in_(select({n.Numbers.Class}.{n.Link}).where(func.lower({n.Numbers.Class}.{n.Value}) == wanted{(n.NumberTenant is null ? "" : $", {n.Numbers.Class}.{n.NumberTenant} == user.tenant_id")}))");
        var any = new[] { $"func.lower({n.Class}.{n.Number}) == wanted" }.Concat(others).ToList();
        string anyText = any.Count == 1 ? any[0] : $"or_({string.Join(", ", any)})";
        string redirect = others.Count == 0 ? "" : TemplateText.FillAll(RedirectText, ("§CLASS", n.Class), ("§OLD", others.Count == 1 ? others[0] : $"or_({string.Join(", ", others)})"),
            ("§MAKER", n.Maker), ("§NUMBER", n.Number), ("§ROUTE", route), ("§ADDRESS", ManufacturerNumberPlan.AddressRoute));
        return TemplateText.FillAll(RouteText, ("§CLASS", n.Class), ("§SCHEMA", schema), ("§ROUTE", route), ("§READ", readDepends), ("§USER", userParameter), ("§MAKER", n.Maker), ("§NUMBER", n.Number),
            ("§ANY", anyText), ("§REDIRECT", redirect), ("§FIND", ManufacturerNumberPlan.FindRoute), ("§ADDRESS", ManufacturerNumberPlan.AddressRoute),
            ("§LIMIT", ManufacturerWords.FindLimit.ToString()), ("§W_VALUE", ManufacturerWords.ValueNeeded), ("§UNKNOWN_TITLE", ManufacturerWords.UnknownTitle),
            ("§UNKNOWN_TYPE", ManufacturerWords.UnknownType), ("§W_UNKNOWN", ManufacturerWords.Unknown),
            // a tenant-owned table answers only the rows of the caller's tenant
            ("§LIMITFIND", n.Tenant is null ? "" : $"    statement = only_tenant(statement, {n.Class}.{n.Tenant}, user)\n"),
            ("§LIMITMAKER", n.Tenant is null ? "" : $"    of_maker = only_tenant(of_maker, {n.Class}.{n.Tenant}, user)\n"));
    }

    /// <summary> The names the routes import beyond what a route module already has. </summary>
    public static bool NeedsRedirect(Names n) => n.Others.Count > 0 || n.Numbers is not null;

    /// <summary> The line after <c>check_manufacturer_number</c> that keeps the pair for <see cref="RefusedLines"/>. </summary>
    public static string PairLine(Names n) => $"    pair = (row.{n.Maker}, row.{n.Number}{(n.Tenant is null ? "" : $", row.{n.Tenant}")})";

    /// <summary> The lines after the rollback of a commit the database refused: a pair another row holds by now (stopped by the unique index) answers as the rule does. </summary>
    public static string RefusedLines(string key) =>
        $"        if manufacturer_number_taken(session, *pair, {key}):   # the unique index stopped a pair another request saved a moment ago\n            raise manufacturer_number_refusal()";

    private const string HelperText = """"
def manufacturer_number_taken(session: Session, maker: str, number: str, §TENANTPARAMkey) -> bool:
    """Whether a row other than the one with this key holds the manufacturer code and catalog number§WITHIN, compared without regard to case."""
    others = [func.lower(§CLASS.§MAKER) == maker.lower(), func.lower(§CLASS.§NUMBER) == number.lower()§TENANTWHERE]
    if key is not None:
        others.append(§CLASS.§KEY != key)
    return session.scalars(select(§CLASS.§KEY).where(*others).limit(1)).first() is not None


def manufacturer_number_refusal() -> ApiError:
    return ApiError(409, "§TITLE", problem_type="§TYPE", detail="§W_TAKEN")


def check_manufacturer_number(session: Session, row) -> None:
    """The pair is held by one product only: both are trimmed, and a pair another row holds (compared without regard to case) is refused."""
    row.§MAKER = (row.§MAKER or "").strip()
    row.§NUMBER = (row.§NUMBER or "").strip()
    with session.no_autoflush:
        taken = manufacturer_number_taken(session, row.§MAKER, row.§NUMBER, §TENANTARGrow.§KEY)
    if taken:
        raise manufacturer_number_refusal()
"""";

    private const string RouteText = """"
@router.get("§ROUTE/§FIND", response_model=list[§SCHEMA]§READ)
def by_number(value: str | None = None, manufacturer: str | None = None, session: Session = Depends(get_session)§USER):
    """The products that have this number: the catalog number, another number of the product, or an old or alternate number (of this manufacturer, when one is given); at most §LIMIT."""
    if value is None or not value.strip():
        raise ApiError(400, "§W_VALUE")
    wanted = value.strip().lower()
    statement = select(§CLASS).where(§ANY)
    if manufacturer is not None and manufacturer.strip():
        statement = statement.where(func.lower(§CLASS.§MAKER) == manufacturer.strip().lower())
§LIMITFIND    return session.scalars(statement.order_by(§CLASS.§MAKER, §CLASS.§NUMBER).limit(§LIMIT)).all()


@router.get("§ROUTE/§ADDRESS/{manufacturer}/{number:path}", response_model=§SCHEMA§READ)
def by_manufacturer(manufacturer: str, number: str, session: Session = Depends(get_session)§USER):
    """The address of a product: manufacturer code and catalog number. An old or alternate number of a product of that manufacturer is redirected to the current pair."""
    maker, wanted = manufacturer.strip().lower(), number.strip().lower()
    of_maker = select(§CLASS).where(func.lower(§CLASS.§MAKER) == maker)
§LIMITMAKER    current = session.scalars(of_maker.where(func.lower(§CLASS.§NUMBER) == wanted).limit(1)).first()
    if current is not None:
        return current
§REDIRECT    raise ApiError(404, "§UNKNOWN_TITLE", problem_type="§UNKNOWN_TYPE", detail="§W_UNKNOWN")
"""";

    private const string RedirectText = """"
    held = session.scalars(of_maker.where(§OLD).limit(2)).all()
    if len(held) == 1:   # a number two products carry names neither of them
        address = f"§ROUTE/§ADDRESS/{quote(held[0].§MAKER, safe='')}/{quote(held[0].§NUMBER, safe='')}"
        return RedirectResponse(address, status_code=307)

"""";
}
