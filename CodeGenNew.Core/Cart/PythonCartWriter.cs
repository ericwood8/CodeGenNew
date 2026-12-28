using System.Text;
using CodeGenNew.Core.OrderQuantity;
using CodeGenNew.Core.Price;
using CodeGenNew.Core.Python;
using CodeGenNew.Core.Tenant;

namespace CodeGenNew.Core.Cart;

/// <summary> The Python (FastAPI) counterpart of <see cref="CartWriter"/>: <c>app/routes/cart_routes.py</c>, written once for the database by PY_Cart. The routes, answers and words are those of the ASP.NET API. </summary>
public static class PythonCartWriter
{
    /// <summary> The module of the cart routes; listed before the tables' routers, so <c>/choices</c> is not read as a cart's key. </summary>
    public const string Module = "cart_routes";

    public static string File(DatabaseModel database, ProjectSettings project)
    {
        var s = CartPlan.For(database, project)!;
        // AvailabilityBranchColumn: a cart line says nothing of availability for a branch that has the switch off, as the product list does
        bool branch = s.Availability && Catalog.CatalogAvailability.BranchOf(database, project) is not null;
        var o = s.Orders;
        var lists = s.Lists;
        var cart = PythonTable.Of(s.Cart, project);
        var item = PythonTable.Of(s.Item, project);
        var product = PythonTable.Of(s.Product, project);
        var buyer = PythonTable.Of(s.BuyerTable, project);
        string route = cart.Route;
        var prices_ = s.Prices;
        bool guests = s.Session is not null;
        var person = s.Person;
        var track = OrderTrackPlan.For(database, project);
        var asking = AccessRequestPlan.For(database, project);
        var credit = AccessRequestPlan.CreditFor(database, project);
        bool owned = s.Owner is not null || o?.Owner is not null || lists?.Owner is not null || s.ProductOwner is not null || prices_ is { Owner: not null } or { ListOwner: not null }
            || s.OwnerThrough is not null || o?.Through is not null || lists?.Through is not null || s.ProductThrough is not null;
        bool tenanted = s.Tenanted || s.ProductTenant is not null || s.BuyerTenant is not null || prices_ is { IsLimited: true };
        // HiddenPriceText and PriceGroupColumn: who sees the cart's prices and which price list is theirs
        var access = PriceAccessPlan.For(database, project);
        bool hides = access is { Hides: true };
        // the signed-in caller is needed to narrow what a route reads, and to know whether they see prices
        bool narrowedByCaller = project.ApiAuth && (owned || tenanted || person is not null);
        bool who = narrowedByCaller || hides;
        // a visitor of a project with tenants works in the tenant the host name names
        bool byHost = guests && project.ApiAuth && narrowedByCaller && project.TenantTable is not null;
        var userTable = person is null ? null : PythonTable.Of(person.Table, project);
        var archive = s.Archive is null || (s.Touched ?? s.Created) is null ? null : s.Archive;
        var archiveCart = archive is null ? null : PythonTable.Of(archive.Cart, project);
        var archiveItem = archive is null ? null : PythonTable.Of(archive.Item, project);
        var holds = s.HoldsStock ? s.Stock : null;
        var holdTable = holds is null ? null : PythonTable.Of(holds.Reservation.Table, project);
        var ledgerTable = holds is null ? null : PythonTable.Of(holds.Ledger.Table, project);
        var priceList = prices_ is null ? null : PythonTable.Of(prices_.ListTable, project);
        string currencyDefault = project.CurrencyCode ?? "USD";
        var statusLookup = s.StatusKey is null ? null : PythonTable.Of(s.StatusKey.Lookup, project);

        string F(PythonTable table, ColumnModel column) => table.FieldOf(column).Name;
        string C(ColumnModel column) => F(cart, column);
        string I(ColumnModel column) => F(item, column);
        string P(ColumnModel column) => F(product, column);
        // the status words: text, or the key of the word in the lookup table (status_id reads it)
        string StatusIs(string word) => statusLookup is null ? $"\"{word}\"" : $"status_id(session, \"{word}\")";
        string StatusText(string row, bool lower) => statusLookup is null ? $"({row}.{C(s.Status)} or \"\").strip(){(lower ? ".lower()" : "")}" : $"status_word(session, {row}.{C(s.Status)})";
        string Today(ColumnModel column) => column.CSharpBase() == "DateOnly" ? "date.today()" : StampTime.Python(column);

        var models = new List<PythonTable> { cart, item, product, buyer };
        var order = o is null ? null : PythonTable.Of(o.Table, project);
        var orderLine = o is null ? null : PythonTable.Of(o.Line, project);
        var list = lists is null ? null : PythonTable.Of(lists.List, project);
        var listItem = lists is null ? null : PythonTable.Of(lists.Item, project);
        var level = s.Stock is null ? null : PythonTable.Of(s.Stock.Level, project);
        var priceTable = s.Prices is null ? null : PythonTable.Of(s.Prices.Table, project);
        var numbers = s.Numbers is null ? null : PythonTable.Of(s.Numbers.Table, project);
        var numberTypes = s.Numbers?.TypeTable is null ? null : PythonTable.Of(s.Numbers.TypeTable, project);
        // UnitLineTables names the cart item table: a product is put in the cart in one of its units
        var units = s.Units;
        var packTable = units is null ? null : PythonTable.Of(units.Pack.Table, project);
        var unitTable = units is null ? null : PythonTable.Of(units.Pack.UnitTable, project);
        var orderUnits = o?.Units;
        if (s.ProductThrough is { } productVia)
            models.Add(PythonTable.Of(productVia.Parent, project));
        models.AddRange(new[] { order, orderLine, list, listItem, level, numbers, numberTypes, packTable, unitTable, userTable, statusLookup, archiveCart, archiveItem, holdTable, ledgerTable, prices_ is null || !(prices_.IsLimited || prices_.Owner is not null || prices_.ListOwner is not null) ? null : priceTable, prices_?.ListOwner is null ? null : priceList }.OfType<PythonTable>());

        if (track is not null)
            models.AddRange(PythonOrderTrack.Models(track, project));
        models.AddRange(PythonAccessRequest.Models(asking, credit, project));

        // the checks a saved line goes through, as the tables' own routes run them
        bool itemRule = OrderQuantityPlan.IsLineTable(s.Item.TableName, project);
        bool orderRule = o is not null && OrderQuantityPlan.IsLineTable(o.Line.TableName, project);
        bool snapshot = o is not null && SnapshotPlan.IsListed(o.Line.TableName, project);
        // QuickOrderCustomLines: a cart line may have no product
        var custom = s.Custom;
        bool excel = project.QuickOrderExcel;
        string CustomBlank(ColumnModel? column) => column is null ? "None" : $"line.{F(item, column)}";

        var b = new StringBuilder();
        void L(string text = "") => b.Append(text).Append('\n');

        L($"\"\"\"The cart routes: open, read, set and remove a product, quick order{(o is null ? "" : ", reorder, checkout")}{(lists is null ? "" : ", add a saved list")} and expiry. Generated by PY_Cart.\"\"\"");
        bool runs = s.Settles || project.CartSweepMinutes > 0;
        if (runs)
        {
            L("import asyncio");
            L("import logging");
        }
        if (branch)
            L("from contextvars import ContextVar");
        L("from datetime import date, datetime, timedelta");
        L("from decimal import Decimal, InvalidOperation");
        if (holds is not null)
            L("from math import ceil");
        if (guests)
        {
            L("import hashlib");
            L("import secrets");
            if (project.ApiAuth)
                L("import time");
        }
        L();
        L($"from fastapi import APIRouter, Depends{(guests ? ", Header" : "")}, Query{(guests && project.ApiAuth || s.Settles || branch ? ", Request" : "")}");
        L("from pydantic import BaseModel");
        if (excel)
        {
            L("from io import BytesIO");
            L("from fastapi import File, UploadFile");
            L("from fastapi.responses import Response");
            L("from openpyxl import Workbook, load_workbook");
        }
        L($"from sqlalchemy import {(archive is null ? "" : "delete, ")}func, select, update");
        L("from sqlalchemy.orm import Session");
        L();
        var authWords = new List<string>();
        if (who || guests && project.ApiAuth)
            authWords.AddRange(["CurrentUser", "require_user"]);
        if (owned)
            authWords.Add("visible_owners");
        if (project.ApiAuth)
            authWords.AddRange(["ADMIN_ROLE", "require_roles"]);
        if (authWords.Count > 0)
            L($"from app.auth import {string.Join(", ", authWords.Distinct().Order(StringComparer.Ordinal))}");
        L(runs ? "from app.db import SessionLocal, get_session" : "from app.db import get_session");
        if (byHost)
            L("from app.routes.tenancy import ensure_active, host_tenant");
        foreach (var model in models.DistinctBy(m => m.Module).OrderBy(m => m.Module, StringComparer.Ordinal))
            L($"from app.models.{model.Module} import {model.Class}");
        if (itemRule)
            L($"from app.routes.{item.Module} import check_order_quantity as check_cart_rule, order_key as cart_key");
        if (units is not null)
            L($"from app.routes.{item.Module} import apply_unit_line");
        if (orderUnits is not null)
            L($"from app.routes.{orderLine!.Module} import apply_unit_line as apply_order_units");
        if (orderRule)
            L($"from app.routes.{orderLine!.Module} import check_order_quantity as check_line_rule");
        if (snapshot)
            L($"from app.routes.{orderLine!.Module} import fill_snapshot");
        if (priceTable is not null)
            L($"from app.routes.{priceTable.Module} import find_price");
        if (s.Availability)
            L($"from app.routes.{product.Module} import catalog_availability");
        if (branch)
            L("from app.routes.tenancy import availability_on");
        if (holds is not null)
            L($"from app.routes.{ledgerTable!.Module} import {(s.Settles ? "close_hold, expire_holds" : "expire_holds")}");
        L("from app.support import ApiError");
        if (track is not null)
            foreach (string line in PythonOrderTrack.Imports(track, project))
                L(line);
        foreach (string line in PythonAccessRequest.Imports(asking, credit, project))
            L(line);
        if (access is not null)
            foreach (string line in PythonPriceAccess.Imports(access, project))
                L(line);
        L();
        if (branch)
        {
            L("# the host name of the request, for the availability switch of the branch it names");
            L("host_of_request: ContextVar[str | None] = ContextVar(\"host_of_request\", default=None)");
            L();
            L();
            L("async def remember_host(request: Request) -> None:");
            L("    host_of_request.set(request.url.hostname)");
            L();
            L();
        }
        L(branch ? "router = APIRouter(dependencies=[Depends(remember_host)])" : "router = APIRouter()");
        if (guests && project.ApiAuth)
        {
            L($"VISITS_PER_MINUTE = {project.CartVisitorPerMinute}");
            L("_visits: dict[str, tuple[int, int]] = {}");
            L();
            L();
            L("def limit_visitors(request: Request) -> None:");
            L($"    \"\"\"One address makes at most VISITS_PER_MINUTE requests a minute without a sign-in (CartVisitorPerMinute); the count is of this process.\"\"\"");
            L("    if request.headers.get(\"authorization\"):");
            L("        return");
            L("    address = request.client.host if request.client else \"\"");
            L("    minute = int(time.time() // 60)");
            L("    if len(_visits) > 10000:");
            L("        _visits.clear()");
            L("    seen, count = _visits.get(address, (minute, 0))");
            L("    count = count + 1 if seen == minute else 1");
            L("    _visits[address] = (minute, count)");
            L("    if count > VISITS_PER_MINUTE:");
            L($"        raise ApiError(429, \"{CartWords.BusyTitle}\", problem_type=\"{CartWords.BusyType}\", detail=\"{CartWords.Busy}\")");
            L();
            L();
            L($"public_router = APIRouter(dependencies=[Depends(limit_visitors){(branch ? ", Depends(remember_host)" : "")}])   # the routes an anonymous cart is used through: the session key is checked where the cart is read");
        }
        L($"PASTE_LIMIT = {CartWords.PasteLimit}");
        L();
        L();
        L("class CartQuantity(BaseModel):");
        L("    quantity: Decimal");
        if (units is not null)
            L("    unit: str | None = None");
        L();
        L();
        L("class CartPaste(BaseModel):");
        L("    text: str | None = None");
        L();
        L();
        if (s.Note is not null)
        {
            L("class CartLineNote(BaseModel):");
            L("    \"\"\"The note on a line; an empty note clears it.\"\"\"");
            L("    note: str | None = None");
            L();
            L();
        }
        if (custom is not null)
        {
            L("class CartCustomBody(BaseModel):");
            L("    \"\"\"The details of a custom line; a value left out stays as it was.\"\"\"");
            L("    quantity: Decimal | None = None");
            L("    name: str | None = None");
            L("    manufacturer: str | None = None");
            L("    note: str | None = None");
            L("    image: str | None = None");
            L();
            L();
        }
        L("def invalid(detail: str) -> ApiError:");
        L($"    return ApiError(400, \"{CartWords.InvalidTitle}\", problem_type=\"{CartWords.InvalidType}\", detail=detail)");
        L();
        L();
        L("def unknown(detail: str) -> ApiError:");
        L($"    return ApiError(404, \"{CartWords.UnknownTitle}\", problem_type=\"{CartWords.UnknownType}\", detail=detail)");
        L();
        L();
        L("def closed() -> ApiError:");
        L($"    return ApiError(409, \"{CartWords.ClosedTitle}\", problem_type=\"{CartWords.ClosedType}\", detail=\"{CartWords.Closed}\")");
        L();
        L();
        if (s.StatusKey is { } statusKey && statusLookup is not null)
        {
            L("def status_id(session: Session, word: str) -> int:");
            L($"    \"\"\"The key of a status word in {statusKey.Lookup.TableName}, matched to its {statusKey.Code.Name} without regard to case.\"\"\"");
            L($"    for key, code in session.execute(select({statusLookup.Class}.{F(statusLookup, statusKey.Key)}, {statusLookup.Class}.{F(statusLookup, statusKey.Code)})).all():");
            L("        if (code or \"\").strip().lower() == word:");
            L("            return key");
            L($"    raise RuntimeError(f\"The status '{{word}}' is not in {statusKey.Lookup.TableName}: add a row whose {statusKey.Code.Name} is {{word.upper()}}.\")");
            L();
            L();
            L("def status_word(session: Session, key: int | None) -> str:");
            L($"    \"\"\"The word of a status key (in lower case), or empty for a key {statusKey.Lookup.TableName} does not hold.\"\"\"");
            L($"    code = session.scalar(select({statusLookup.Class}.{F(statusLookup, statusKey.Code)}).where({statusLookup.Class}.{F(statusLookup, statusKey.Key)} == key))");
            L("    return (code or \"\").strip().lower()");
            L();
            L();
        }

        // what every helper is given about the caller, what a signed-in route asks for, and what a route open to visitors asks for
        string userParam = (who ? ", user" : "") + (guests ? ", guest" : "");
        string userArg = userParam;
        string userDepends = who ? ", user: CurrentUser = Depends(require_user)" : "";
        string sessionKey = $", guest: str | None = Header(None, alias=\"{CartWords.SessionHeader}\")";
        string openDepends = (guests && project.ApiAuth ? ", user: CurrentUser | None = Depends(optional_user)" : userDepends) + (guests ? sessionKey : "");
        string signedDepends = userDepends + (guests ? sessionKey : "");
        string openRouter = guests && project.ApiAuth ? "public_router" : "router";
        // narrows a query to the rows of the owners the caller may see, and of the caller's tenant
        List<string> Mine(ColumnModel? owner, PythonTable table, ColumnModel? tenant = null, string indent = "    ", CartThrough? via = null)
        {
            var narrowed = new List<string>();
            if (via is not null)
            {
                var parent = PythonTable.Of(via.Parent, project);
                narrowed.AddRange([$"{indent}owners = visible_owners(user)", $"{indent}if owners is not None:",
                    $"{indent}    statement = statement.where({table.Class}.{F(table, via.Link)}.in_(select({parent.Class}.{F(parent, via.Key)}).where({parent.Class}.{F(parent, via.Owner)}.in_(owners))))"]);
            }
            if (owner is not null)
                narrowed.AddRange([$"{indent}owners = visible_owners(user)", $"{indent}if owners is not None:", $"{indent}    statement = statement.where({table.Class}.{F(table, owner)}.in_(owners))"]);
            if (tenant is not null)
                narrowed.Add($"{indent}statement = statement.where({table.Class}.{F(table, tenant)} == user.tenant_id)");
            return narrowed;
        }
        string Tenant(PythonTable table, ColumnModel? column) => column is null ? "" : $", {F(table, column)}=user.tenant_id";
        void Lines(IEnumerable<string> lines)
        {
            foreach (string line in lines)
                L(line);
        }

        if (guests)
        {
            L("def hashed(key: str) -> str:");
            L("    return hashlib.sha256(key.encode()).hexdigest()");
            L();
            L();
            if (byHost)
            {
                L("class Visitor:");
                L("    \"\"\"A visitor who has not signed in, in the tenant of the host name (TenantHostColumn).\"\"\"");
                L();
                L("    visitor = True");
                L("    name = \"\"");
                L("    role = None");
                L("    owner_id = None");
                L("    is_admin = False");
                L();
                L("    def __init__(self, tenant_id: int):");
                L("        self.tenant_id = tenant_id");
                L();
                L();
                L("def optional_user(request: Request):");
                L("    \"\"\"The signed-in caller, or the visitor of the host name's tenant; a bad token is refused as everywhere else.\"\"\"");
                L("    if request.headers.get(\"authorization\"):");
                L("        return require_user(request)");
                L("    tenant = host_tenant(request.url.hostname)");
                L("    if tenant is None:");
                L($"        raise unknown(\"{CartWords.NoShop}\")");
                L("    ensure_active(tenant)");
                L("    return Visitor(tenant)");
                L();
                L();
            }
            else if (project.ApiAuth)
            {
                L("def optional_user(request: Request) -> CurrentUser | None:");
                L("    \"\"\"The signed-in caller, or None for a visitor who sends no token; a bad token is refused as everywhere else.\"\"\"");
                L("    return require_user(request) if request.headers.get(\"authorization\") else None");
                L();
                L();
            }
        }
        if (person is not null)
        {
            L("def mine(session: Session, user) -> int | None:");
            L("    \"\"\"The customer the signed-in person is; None for a person who may act for any customer.\"\"\"");
            L("    if user is None:");
            L("        return None");
            L($"    return session.scalar(select({userTable!.Class}.{F(userTable, person.Buyer)}).where({userTable.Class}.{F(userTable, person.Name)} == user.name))");
            L();
            L();
            L("def own_customer(session: Session, user, customer: int | None) -> int | None:");
            L("    own = mine(session, user)");
            L("    if own is None:");
            L("        return customer");
            L("    if customer is not None and customer != own:");
            L($"        raise unknown(\"{CartWords.NoBuyer}\")");
            L("    return own");
            L();
            L();
        }
        if (tenanted)
        {
            L("def in_tenant(user) -> None:");
            L("    if user is None or user.tenant_id is None:");
            L($"        raise invalid(\"{CartWords.NeedsTenant}\")");
            L();
            L();
        }
        if (access is not null)
            foreach (string line in PythonPriceAccess.Helpers(access, project).TrimEnd('\n').Split('\n'))
                L(line);
        if (access is not null)
        {
            L();
            L();
        }
        L($"def products_of(statement{userParam}):");
        L("    \"\"\"Only the products the caller may buy.\"\"\"");
        Lines(Mine(s.ProductOwner, product, s.ProductTenant, via: s.ProductThrough));
        L("    return statement");
        L();
        L();
        L($"def find_cart(session: Session, key{userParam}, need_open: bool = False) -> {cart.Class}:");
        if (hides)
            L("    need_prices(session, user)");
        L($"    statement = select({cart.Class}).where({cart.Class}.{C(s.Key)} == key)");
        Lines(Mine(s.Owner, cart, s.Tenant, via: s.OwnerThrough));
        L("    cart = session.scalars(statement).first()");
        if (guests)
        {
            L("    # a cart with no customer is opened by its session key only");
            L($"    if cart is not None and cart.{C(s.Buyer)} is None:");
            L($"        if guest is None or cart.{C(s.Session!)} != hashed(guest):");
            L("            cart = None");
            if (project.ApiAuth)
            {
                L(byHost ? "    elif getattr(user, \"visitor\", False):" : "    elif user is None:");
                L("        cart = None");
            }
        }
        if (person is not null)
        {
            L($"    if cart is not None and cart.{C(s.Buyer)} is not None:");
            L("        own = mine(session, user)");
            L($"        if own is not None and cart.{C(s.Buyer)} != own:");
            L("            cart = None");
        }
        L("    if cart is None:");
        L($"        raise unknown(\"{CartWords.NoCart}\")");
        L($"    if need_open and {StatusText("cart", true)} != \"{CartWords.Open}\":");
        L("        raise closed()");
        L("    return cart");
        L();
        L();
        L($"def touch(cart: {cart.Class}) -> None:");
        L(s.Touched is null ? "    pass" : $"    cart.{C(s.Touched)} = {Today(s.Touched)}");
        L();
        L();

        string currency = s.Currency is null ? $"\"{currencyDefault}\"" : $"(cart.{C(s.Currency)} or \"{currencyDefault}\")";
        L($"def price_of(session: Session, cart: {cart.Class}, product, quantity: Decimal{userParam}) -> Decimal | None:");
        L($"    \"\"\"Today's price of a product for the quantity{(s.Prices is null ? "" : " (the price list of the cart's currency, else the product's own price)")}; None when there is none.\"\"\"");
        if (s.Prices is { } prices)
        {
            var scopeLines = new List<string>();
            if (prices.IsLimited || prices.Owner is not null || prices.ListOwner is not null)
            {
                var priceOwner = prices.Owner;
                scopeLines.AddRange(Mine(priceOwner, priceTable!, TenantPlan.OwnedBy(prices.Table, project)?.Column, "        "));
                if (prices.ListOwner is { } listOwner)
                    scopeLines.AddRange(["        owners = visible_owners(user)", "        if owners is not None:",
                        $"            statement = statement.where({priceTable!.Class}.{F(priceTable, prices.List)}.in_(select({priceList!.Class}.{F(priceList, prices.ListKey)}).where({priceList.Class}.{F(priceList, listOwner)}.in_(owners))))"]);
            }
            if (scopeLines.Count > 0)
            {
                L("    def scope(statement):");
                Lines(scopeLines);
                L("        return statement");
                L();
            }
            L($"    row = find_price(session, product, quantity, date.today(), {currency}.strip().upper(), {(access?.Group is null ? "None" : $"buyer_group(session, cart.{C(s.Buyer)})")}{(scopeLines.Count > 0 ? ", scope" : "")})");
            L("    if row is not None:");
            L($"        return Decimal(str(row.{F(priceTable!, prices.Price)}))");
        }
        if (s.Price is null)
            L("    return None");
        else
        {
            L($"    value = session.scalar(select({product.Class}.{P(s.Price)}).where({product.Class}.{P(s.ProductKey)} == product))");
            L("    return None if value is None else Decimal(str(value))");
        }
        L();
        L();

        string stored = $"{I(s.Quantity)}";
        if (units is not null)
        {
            L("def unit_of(session: Session, product, code: str):");
            L("    \"\"\"The unit of a product that a code names: one of the product's own pack levels.\"\"\"");
            L($"    return session.scalars(select({packTable!.Class}.{F(packTable, units.Pack.Unit)}).join({unitTable!.Class}, {unitTable.Class}.{F(unitTable, units.Pack.UnitKey)} == {packTable.Class}.{F(packTable, units.Pack.Unit)})"
                + $".where({packTable.Class}.{F(packTable, units.Pack.Item)} == product, func.lower({unitTable.Class}.{F(unitTable, units.Pack.UnitCode)}) == code.strip().lower())).first()");
            L();
            L();
        }
        if (s.Note is { } noteColumn)
        {
            int noteMax = CartCustomColumns.Limit(noteColumn);
            L("def cut_note(text: str | None) -> str | None:");
            L("    text = (text or \"\").strip()");
            L(noteMax > 0 ? $"    return text[:{noteMax}].rstrip() or None" : "    return text or None");
            L();
            L();
        }
        L($"def put(session: Session, cart: {cart.Class}, product, quantity: Decimal{(units is null ? "" : ", unit: str | None")}{userParam}{(s.Note is null ? "" : ", note: str | None = None")}) -> str | None:");
        L("    \"\"\"Sets the quantity of a product in the cart at today's price, adding the line when the cart has none. Answers why not, or None.\"\"\"");
        L("    if quantity <= 0:");
        L($"        return \"{CartWords.QuantityPositive}\"");
        if (s.WholeQuantities)
        {
            L($"    if {(units is null ? "" : "not unit and ")}quantity != quantity.to_integral_value():");
            L($"        return \"{CartWords.QuantityWhole}\"");
        }
        L($"    if session.scalar(products_of(select({product.Class}.{P(s.ProductKey)}).where({product.Class}.{P(s.ProductKey)} == product){userArg})) is None:");
        L($"        return \"{CartWords.NoProduct}\"");
        if (units is not null)
        {
            // a unit the product has gives the quantity of the base unit, which is what is priced
            string entered = units.Entered.CSharpBase().TrimEnd('?') == "decimal" ? "quantity" : "float(quantity)";
            string probePrice = units.PerUnit is not null && units.Price is not null ? $", {I(units.Price)}=0" : "";
            L("    unit_id = None");
            L("    if unit and unit.strip():");
            L("        unit_id = unit_of(session, product, unit)");
            L("        if unit_id is None:");
            L($"            return \"{Units.UnitWords.Unknown}\"");
            L($"        probe = {item.Class}({I(s.ItemProduct)}=product, {I(units.Unit)}=unit_id, {I(units.Entered)}={entered}{probePrice})");
            L("        try:");
            L("            apply_unit_line(session, probe)");
            L("        except ApiError as refused:");
            L("            return refused.detail");
            L($"        entered, quantity = quantity, Decimal(str(probe.{I(s.Quantity)}))");
        }
        L($"    price = price_of(session, cart, product, quantity{userArg})");
        L("    if price is None:");
        L($"        return \"{CartWords.NoPrice}\"");
        L($"    line = session.scalars(select({item.Class}).where({item.Class}.{I(s.ItemCart)} == cart.{C(s.Key)}, {item.Class}.{I(s.ItemProduct)} == product)).first()");
        L("    is_new = line is None");
        if (itemRule)
            L("    stored = None if is_new else cart_key(line)");
        L("    if is_new:");
        L($"        line = {item.Class}({I(s.ItemCart)}=cart.{C(s.Key)}, {I(s.ItemProduct)}=product{(s.Added is null ? "" : $", {I(s.Added)}={Today(s.Added)}")}{Tenant(item, s.ItemTenant)})");
        L($"    with session.no_autoflush:");
        L($"        line.{stored} = {(s.WholeQuantities ? "int(quantity)" : "quantity")}");
        if (units is not null)
        {
            L($"        line.{I(units.Unit)} = unit_id");
            L($"        line.{I(units.Entered)} = None if unit_id is None else {(units.Entered.CSharpBase().TrimEnd('?') == "decimal" ? "entered" : "float(entered)")}");
        }
        L($"        line.{I(s.UnitPrice)} = price");
        if (s.Note is { } kept)
        {
            L($"        if note and note.strip() and not (line.{I(kept)} or \"\").strip():");
            L($"            line.{I(kept)} = cut_note(note)");
        }
        if (units is not null)
        {
            L("        try:");
            L("            apply_unit_line(session, line)");
            L("        except ApiError as refused:");
            L("            return refused.detail");
        }
        if (itemRule)
        {
            L("        try:");
            L("            check_cart_rule(session, line, stored)");
            L("        except ApiError as refused:");
            L("            return refused.detail");
        }
        L("    if is_new:");
        L("        session.add(line)");
        L("    touch(cart)");
        L("    session.commit()");
        L("    return None");
        L();
        L();

        if (custom is not null)
        {
            int nameMax = CartCustomColumns.Limit(custom.Name);
            string Max(ColumnModel? column) => CartCustomColumns.Limit(column).ToString();
            L("def cut(text: str | None, limit: int) -> str | None:");
            L("    text = text.strip() if text is not None else None");
            L("    return text[:limit].rstrip() if text is not None and limit > 0 else text");
            L();
            L();
            L("def custom_problem(quantity: Decimal) -> str | None:");
            L("    if quantity <= 0:");
            L($"        return \"{CartWords.QuantityPositive}\"");
            if (s.WholeQuantities)
            {
                L("    if quantity != quantity.to_integral_value():");
                L($"        return \"{CartWords.QuantityWhole}\"");
            }
            L("    return None");
            L();
            L();
            L($"def put_custom(session: Session, cart: {cart.Class}, named: list, unmatched: list{userParam}) -> None:");
            L("    \"\"\"A pasted number that names no product is kept as a custom line under the pasted text; its quantity is set, so a second paste changes nothing.\"\"\"");
            L("    groups: dict = {}");
            L("    for line, text, number, quantity in named:");
            L($"        groups.setdefault(cut(number, {nameMax}).lower(), []).append((line, text, number, quantity))");
            L("    for key, rows in groups.items():");
            L("        quantity = sum((amount for _, _, _, amount in rows), Decimal(0))");
            L("        why = custom_problem(quantity)");
            L("        if why is not None:");
            L("            unmatched.extend({\"line\": line, \"text\": text, \"reason\": why} for line, text, _, _ in rows)");
            L("            continue");
            L($"        row = session.scalars(select({item.Class}).where({item.Class}.{I(s.ItemCart)} == cart.{C(s.Key)}, {item.Class}.{I(s.ItemProduct)}.is_(None), func.lower({item.Class}.{I(custom.Name)}) == key)).first()");
            L("        if row is None:");
            string made = $"{I(s.ItemCart)}=cart.{C(s.Key)}, {I(s.UnitPrice)}=Decimal(0){(s.Added is null ? "" : $", {I(s.Added)}={Today(s.Added)}")}, {I(custom.Name)}=cut(rows[0][2], {nameMax})"
                + (custom.Maker is null ? "" : $", {I(custom.Maker)}=\"{CartWords.CustomMaker}\"") + (custom.Note is null ? "" : $", {I(custom.Note)}=\"{CartWords.CustomNote}\"") + Tenant(item, s.ItemTenant);
            L($"            row = {item.Class}({made})");
            L("            session.add(row)");
            L($"        row.{I(s.Quantity)} = {(s.WholeQuantities ? "int(quantity)" : "quantity")}");
            L("    touch(cart)");
            L("    session.commit()");
            L();
            L();
            L($"def set_custom_row(row: {item.Class}, body: CartCustomBody) -> str | None:");
            L("    \"\"\"Changes the details of a custom line. Answers why not, or None.\"\"\"");
            L("    if body.name is not None:");
            L("        if not body.name.strip():");
            L($"            return \"{CartWords.NoCustomName}\"");
            L($"        row.{I(custom.Name)} = cut(body.name, {nameMax})");
            if (custom.Maker is not null)
            {
                L("    if body.manufacturer is not None:");
                L($"        row.{I(custom.Maker)} = cut(body.manufacturer, {Max(custom.Maker)})");
            }
            if (custom.Note is not null)
            {
                L("    if body.note is not None:");
                L($"        row.{I(custom.Note)} = cut(body.note, {Max(custom.Note)})");
            }
            if (custom.Image is not null)
            {
                L("    if body.image is not None:");
                L($"        row.{I(custom.Image)} = cut(body.image, {Max(custom.Image)})");
            }
            L("    if body.quantity is not None:");
            L("        why = custom_problem(body.quantity)");
            L("        if why is not None:");
            L("            return why");
            L($"        row.{I(s.Quantity)} = {(s.WholeQuantities ? "int(body.quantity)" : "body.quantity")}");
            L("    return None");
            L();
            L();
        }
        string UnitView() => units is null ? "" : $", \"unit\": unit_codes.get(line.{I(units.Unit)}), \"unitQuantity\": None if line.{I(units.Entered)} is None else Decimal(str(line.{I(units.Entered)})), "
            + $"\"packPrice\": {(units.PerUnit is null ? "None" : $"None if line.{I(units.PerUnit)} is None else Decimal(str(line.{I(units.PerUnit)}))")}";
        string number = s.Number is null ? "\"\"" : $"row.{P(s.Number)} or \"\"";
        string description = s.Description is null ? "\"\"" : s.DescriptionFallback is { } alt ? $"row.{P(s.Description)} or row.{P(alt)} or \"\"" : $"row.{P(s.Description)} or \"\"";
        L($"def view(session: Session, cart: {cart.Class}) -> dict:");
        L($"    lines = session.scalars(select({item.Class}).where({item.Class}.{I(s.ItemCart)} == cart.{C(s.Key)}).order_by({item.Class}.{I(s.ItemKey)})).all()");
        L(custom is null ? $"    ids = [line.{I(s.ItemProduct)} for line in lines]" : $"    ids = [line.{I(s.ItemProduct)} for line in lines if line.{I(s.ItemProduct)} is not None]");
        L($"    products = {{row.{P(s.ProductKey)}: row for row in session.scalars(select({product.Class}).where({product.Class}.{P(s.ProductKey)}.in_(ids)))}}");
        if (s.Availability)
            L(branch ? "    sentences = catalog_availability(session, ids) if availability_on(host_of_request.get()) else {}" : "    sentences = catalog_availability(session, ids)");
        if (s.Stock is { } stock)
        {
            if (stock.Place is null)
                L($"    stock = {{row.{F(level!, stock.Item)}: row.{F(level!, stock.OnHand)} - row.{F(level!, stock.Reserved)} for row in session.scalars(select({level!.Class}).where({level.Class}.{F(level, stock.Item)}.in_(ids)))}}");
            else
            {
                L("    stock: dict = {}");
                L($"    for row in session.scalars(select({level!.Class}).where({level.Class}.{F(level, stock.Item)}.in_(ids))):   # what an item has at all its locations");
                L($"        stock[row.{F(level, stock.Item)}] = stock.get(row.{F(level, stock.Item)}, 0) + row.{F(level, stock.OnHand)} - row.{F(level, stock.Reserved)}");
            }
        }
        if (units is not null)
        {
            L($"    unit_ids = [line.{I(units.Unit)} for line in lines if line.{I(units.Unit)} is not None]");
            L($"    unit_codes = {{row.{F(unitTable!, units.Pack.UnitKey)}: row.{F(unitTable!, units.Pack.UnitCode)} for row in session.scalars(select({unitTable!.Class}).where({unitTable.Class}.{F(unitTable, units.Pack.UnitKey)}.in_(unit_ids)))}}");
        }
        L("    views = []");
        L("    for line in lines:");
        L($"        quantity, price = Decimal(str(line.{I(s.Quantity)})), Decimal(str(line.{I(s.UnitPrice)}))");
        if (custom is not null)
        {
            L($"        if line.{I(s.ItemProduct)} is None:");
            L($"            views.append({{\"product\": None, \"number\": \"\", \"description\": line.{I(custom.Name)} or \"\", \"quantity\": quantity, \"unitPrice\": price, \"lineTotal\": quantity * price, \"available\": None,");
            L($"                          \"custom\": {{\"line\": line.{I(s.ItemKey)}, \"name\": line.{I(custom.Name)} or \"\", \"manufacturer\": {CustomBlank(custom.Maker)}, \"note\": {CustomBlank(custom.Note)}, \"image\": {CustomBlank(custom.Image)}}}}})");
            L("            continue");
        }
        L($"        row = products.get(line.{I(s.ItemProduct)})");
        L($"        views.append({{\"product\": line.{I(s.ItemProduct)}, \"number\": (\"\" if row is None else {number}), \"description\": (\"\" if row is None else {description}),");
        L($"                      \"quantity\": quantity, \"unitPrice\": price, \"lineTotal\": quantity * price, \"available\": {(s.Stock is null ? "None" : $"stock.get(line.{I(s.ItemProduct)})")}{UnitView()}{(custom is null ? "" : ", \"custom\": None")}{(s.Note is null ? "" : $", \"note\": line.{I(s.Note)}")}{(s.Availability ? $", \"availability\": sentences.get(line.{I(s.ItemProduct)})" : "")}}})");
        L($"    return {{\"id\": cart.{C(s.Key)}, \"customer\": cart.{C(s.Buyer)}, \"status\": {StatusText("cart", false)}, \"currency\": {(s.Currency is null ? "None" : $"(cart.{C(s.Currency)} or \"\").strip()")},");
        L("            \"total\": sum((line[\"lineTotal\"] for line in views), Decimal(0)), \"lines\": views}");
        L();
        L();

        // ---- numbers and pasted lines ----
        var main = s.Number is not null && s.MatchColumns.Contains(s.Number) ? s.Number : s.MatchColumns[0];
        var others = s.MatchColumns.Where(c => c != main).ToList();
        L($"def match(session: Session, number: str{userParam}) -> list:");
        L("    \"\"\"The products a number names: its own number first, then the other numbers a product is known by.\"\"\"");
        L("    wanted = number.strip().lower()");
        string take = project.QuickOrderChoices ? CartWords.ChoiceLimit.ToString() : "2";
        L($"    found = session.scalars(products_of(select({product.Class}.{P(s.ProductKey)}).where(func.lower({product.Class}.{P(main)}) == wanted){userArg}).limit({take})).all()");
        if (others.Count > 0)
        {
            L("    if not found:");
            L($"        found = session.scalars(products_of(select({product.Class}.{P(s.ProductKey)}).where({string.Join(" | ", others.Select(c => $"(func.lower({product.Class}.{P(c)}) == wanted)"))}){userArg}).limit({take})).all()");
        }
        if (s.Numbers is { } known)
        {
            string searched = known.Type is null ? "" : $", {numbers!.Class}.{F(numbers, known.Type)}.in_(select({numberTypes!.Class}.{F(numberTypes, known.TypeKey!)}).where({numberTypes.Class}.{F(numberTypes, known.Searched!)} == True))";
            L("    if not found:");
            L($"        found = session.scalars(select({numbers!.Class}.{F(numbers, known.Link)}).where(func.lower({numbers.Class}.{F(numbers, known.Value)}) == wanted{searched}, {numbers.Class}.{F(numbers, known.Link)}.in_(products_of(select({product.Class}.{P(s.ProductKey)}){userArg}))).distinct().limit({take})).all()");
        }
        L("    return list(found)");
        L();
        L();
        if (project.QuickOrderChoices)
        {
            string makerValue = s.Makers is { } mk ? $"row.{P(mk.Maker)}" : "None";
            L($"def held_choices(session: Session, ids: list{userParam}) -> list:");
            L("    \"\"\"The products a held line may be: what the buyer needs to tell them apart.\"\"\"");
            L($"    statement = products_of(select({product.Class}).where({product.Class}.{P(s.ProductKey)}.in_(ids)).order_by({product.Class}.{P(s.ProductKey)}){userArg})");
            L($"    return [{{\"product\": row.{P(s.ProductKey)}, \"number\": {number}, \"description\": {description}, \"manufacturer\": {makerValue}}} for row in session.scalars(statement)]");
            L();
            L();
        }
        L("def parse(text: str | None) -> list:");
        L($"    \"\"\"One line each: a number, then a tab, a comma or an x, then a quantity{(units is null ? "" : " and, for a product with units, the code of the unit")}.\"\"\"");
        L("    lines = []");
        L("    for index, raw in enumerate((text or \"\").split(\"\\n\"), start=1):");
        L("        line = raw.strip()");
        L("        if not line:");
        L("            continue");
        L("        at = max(line.rfind(\"\\t\"), line.rfind(\",\"))");
        L("        if at < 0:");
        L("            for x in range(len(line) - 2, 0, -1):");
        L("                rest = line[x + 1:].lstrip()");
        L("                if line[x] in \"xX\" and line[x - 1].isspace() and rest and rest[0] in \"0123456789\":");
        L("                    at = x");
        L("                    break");
        L("        number = line if at < 0 else line[:at].strip()");
        L("        amount = \"\" if at < 0 else line[at + 1:].strip()");
        if (units is not null)
        {
            L("        unit = None");
            L("        cut = 0");
            L("        while cut < len(amount) and amount[cut] in \"0123456789.\":");
            L("            cut += 1");
            L("        if 0 < cut < len(amount):");
            L("            unit, amount = amount[cut:].strip(), amount[:cut]");
        }
        L("        quantity = None");
        L("        if number and amount and all(c in \"0123456789.\" for c in amount):");
        L("            try:");
        L("                quantity = Decimal(amount)");
        L("            except InvalidOperation:");
        L("                quantity = None");
        L(units is null ? "        lines.append((index, line, number, quantity))" : "        lines.append((index, line, number, quantity, unit if quantity is not None else None))");
        L("    return lines");
        L();
        L();
        L($"def put_all(session: Session, cart: {cart.Class}, wanted: list, unmatched: list{userParam}) -> dict:");
        L("    \"\"\"Lines of one product are added together, then the product is set once.\"\"\"");
        L("    groups: dict = {}");
        if (units is null)
        {
            L("    for line, text, product, quantity in wanted:");
            L("        groups.setdefault(product, []).append((line, text, quantity))");
            L("    for product, rows in groups.items():");
            L($"        why = put(session, cart, product, sum((quantity for _, _, quantity in rows), Decimal(0)){userArg})");
            L("        if why is not None:");
            L("            unmatched.extend({\"line\": line, \"text\": text, \"reason\": why} for line, text, _ in rows)");
        }
        else
        {
            L("    for line, text, product, quantity, unit in wanted:");
            L("        groups.setdefault(product, []).append((line, text, quantity, unit))");
            L("    for product, rows in groups.items():");
            L("        if len({(unit or \"\").strip().lower() for _, _, _, unit in rows}) > 1:");
            L($"            unmatched.extend({{\"line\": line, \"text\": text, \"reason\": \"{CartWords.MixedUnits}\"}} for line, text, _, _ in rows)");
            L("            continue");
            L($"        why = put(session, cart, product, sum((quantity for _, _, quantity, _ in rows), Decimal(0)), rows[0][3]{userArg})");
            L("        if why is not None:");
            L("            unmatched.extend({\"line\": line, \"text\": text, \"reason\": why} for line, text, _, _ in rows)");
        }
        L("    return {\"cart\": view(session, cart), \"unmatched\": sorted(unmatched, key=lambda row: row[\"line\"])}");
        L();
        L();

        // ---- routes ----
        string findArgs = "session, id" + userArg;
        L($"@router.post(\"{route}/{CartWords.OpenRoute}\")");
        L($"def open_cart(customer: int | None = Query(None), currency: str | None = Query(None), session: Session = Depends(get_session){userDepends}):");
        if (hides)
            L("    need_prices(session, user)");
        if (person is not null)
            L("    customer = own_customer(session, user, customer)");
        if (s.Tenant is not null)
            L("    in_tenant(user)");
        L("    if customer is None:");
        L($"        raise invalid(\"{CartWords.NeedsBuyer}\")");
        string buyerMissing = $"select({buyer.Class}.{F(buyer, s.BuyerKey)}).where({buyer.Class}.{F(buyer, s.BuyerKey)} == customer{(s.BuyerTenant is null ? "" : $", {buyer.Class}.{F(buyer, s.BuyerTenant)} == user.tenant_id")})";
        if (s.OwnerThrough is { } buyerVia)
        {
            // the cart belongs to its buyer's owner
            L($"    statement = {buyerMissing}");
            Lines(Mine(buyerVia.Owner, buyer));
            L("    if session.scalar(statement) is None:");
        }
        else
            L($"    if session.scalar({buyerMissing}) is None:");
        L($"        raise unknown(\"{CartWords.NoBuyer}\")");
        L($"    statement = select({cart.Class}).where({cart.Class}.{C(s.Buyer)} == customer, {cart.Class}.{C(s.Status)} == {StatusIs(CartWords.Open)}).order_by({cart.Class}.{C(s.Key)}.desc())");
        Lines(Mine(s.Owner, cart, s.Tenant, via: s.OwnerThrough));
        L("    cart = session.scalars(statement).first()");
        L("    if cart is None:");
        if (s.Owner is not null)
        {
            L("        if user.owner_id is None:");
            L("            raise invalid(\"Your sign-in names no owner.\")");
        }
        var fields = new List<string> { $"{C(s.Buyer)}=customer", $"{C(s.Status)}={StatusIs(CartWords.Open)}" };
        if (s.Currency is not null)
            fields.Add($"{C(s.Currency)}=(currency or \"\").strip().upper() or \"{currencyDefault}\"");
        if (s.Created is not null)
            fields.Add($"{C(s.Created)}={Today(s.Created)}");
        if (s.Touched is not null && s.Touched != s.Created)
            fields.Add($"{C(s.Touched)}={Today(s.Touched)}");
        if (s.Owner is not null)
            fields.Add($"{C(s.Owner)}=user.owner_id");
        if (s.Tenant is not null)
            fields.Add($"{C(s.Tenant)}=user.tenant_id");
        L($"        cart = {cart.Class}({string.Join(", ", fields)})");
        L("        session.add(cart)");
        L("        session.commit()");
        L("    return view(session, cart)");
        L();
        L();
        if (person is not null)
        {
            L($"@router.get(\"{route}/{CartWords.MineRoute}\")");
            L("def own(session: Session = Depends(get_session), user: CurrentUser = Depends(require_user)):");
            if (hides)
                L("    need_prices(session, user)");
            L("    return {\"customer\": mine(session, user)}");
            L();
            L();
        }
        L($"@router.get(\"{route}/{CartWords.ChoicesRoute}\")");
        L($"def choices(customer: int | None = Query(None), session: Session = Depends(get_session){userDepends}):");
        L("    \"\"\"What a customer's cart can be filled from: the orders and the saved lists.\"\"\"");
        if (hides)
            L("    need_prices(session, user)");
        if (person is not null)
            L("    customer = own_customer(session, user, customer)");
        L("    if customer is None:");
        L($"        raise invalid(\"{CartWords.NeedsBuyer}\")");
        L("    orders, lists = [], []");
        if (o is not null)
        {
            L($"    statement = select({order!.Class}).where({order.Class}.{F(order, o.Buyer)} == customer).order_by({order.Class}.{F(order, o.Key)}.desc()).limit(50)");
            Lines(Mine(o.Owner, order, o.Tenant, via: o.Through));
            string placed = o.PlacedOn is null ? "None" : $"row.{F(order, o.PlacedOn)}";
            string total = o.Total is null ? "None" : $"row.{F(order, o.Total)}";
            L($"    orders = [{{\"id\": row.{F(order, o.Key)}, {(o.Number is null ? "" : $"\"number\": row.{F(order, o.Number)}, ")}\"placedOn\": {placed}, \"total\": {total}}} for row in session.scalars(statement)]");
        }
        if (lists is not null)
        {
            L($"    statement = select({list!.Class}).where({list.Class}.{F(list, lists.Buyer)} == customer).order_by({list.Class}.{F(list, lists.Name)})");
            Lines(Mine(lists.Owner, list, lists.Tenant, via: lists.Through));
            L($"    lists = [{{\"id\": row.{F(list, lists.Key)}, \"name\": row.{F(list, lists.Name)},");
            L($"              \"lines\": session.scalar(select(func.count()).select_from({listItem!.Class}).where({listItem.Class}.{F(listItem, lists.ItemList)} == row.{F(list, lists.Key)}))}} for row in session.scalars(statement)]");
        }
        L("    return {\"orders\": orders, \"lists\": lists}");
        L();
        L();
        L($"@{openRouter}.get(\"{route}/{{id}}/{CartWords.ViewRoute}\")");
        L($"def read(id: int, session: Session = Depends(get_session){openDepends}):");
        L($"    return view(session, find_cart({findArgs}))");
        L();
        L();
        L($"@{openRouter}.put(\"{route}/{{id}}/{CartWords.ProductsRoute}/{{product}}\")");
        L($"def set_product(id: int, product: int, body: CartQuantity, session: Session = Depends(get_session){openDepends}):");
        L($"    cart = find_cart({findArgs}, need_open=True)");
        L($"    why = put(session, cart, product, body.quantity{(units is null ? "" : ", body.unit")}{userArg})");
        L("    if why is not None:");
        L($"        raise unknown(why) if why == \"{CartWords.NoProduct}\" else invalid(why)");
        L("    return view(session, cart)");
        L();
        L();
        if (s.Note is { } noted)
        {
            L($"@{openRouter}.put(\"{route}/{{id}}/{CartWords.ProductsRoute}/{{product}}/{CartWords.NoteRoute}\")");
            L($"def set_note(id: int, product: int, body: CartLineNote, session: Session = Depends(get_session){openDepends}):");
            L($"    cart = find_cart({findArgs}, need_open=True)");
            L($"    line = session.scalars(select({item.Class}).where({item.Class}.{I(s.ItemCart)} == cart.{C(s.Key)}, {item.Class}.{I(s.ItemProduct)} == product)).first()");
            L("    if line is None:");
            L($"        raise unknown(\"{CartWords.NotInCart}\")");
            L($"    line.{I(noted)} = cut_note(body.note)");
            L("    touch(cart)");
            L("    session.commit()");
            L("    return view(session, cart)");
            L();
            L();
        }
        if (project.CartSaveForLater && lists is not null)
        {
            string listName = CartCustomColumns.Limit(lists.Name) is > 0 and var nameLimit && nameLimit < CartWords.SavedListName.Length ? CartWords.SavedListName[..nameLimit] : CartWords.SavedListName;
            L($"@{openRouter}.post(\"{route}/{{id}}/{CartWords.ProductsRoute}/{{product}}/{CartWords.SaveRoute}\")");
            L($"def save_for_later(id: int, product: int, session: Session = Depends(get_session){openDepends}):");
            L("    \"\"\"Moves a line of an open cart into the buyer's saved list, made when the buyer has none, in one transaction.\"\"\"");
            L($"    cart = find_cart({findArgs}, need_open=True)");
            L($"    if cart.{C(s.Buyer)} is None:");
            L($"        raise invalid(\"{CartWords.NeedsSignIn}\")");
            L($"    line = session.scalars(select({item.Class}).where({item.Class}.{I(s.ItemCart)} == cart.{C(s.Key)}, {item.Class}.{I(s.ItemProduct)} == product)).first()");
            L("    if line is None:");
            L($"        raise unknown(\"{CartWords.NotInCart}\")");
            L($"    saved = session.scalars(select({list!.Class}).where({list.Class}.{F(list, lists.Buyer)} == cart.{C(s.Buyer)}, {list.Class}.{F(list, lists.Name)} == \"{listName}\")).first()");
            L("    if saved is None:");
            L($"        saved = {list.Class}({F(list, lists.Buyer)}=cart.{C(s.Buyer)}, {F(list, lists.Name)}=\"{listName}\")");
            L("        session.add(saved)");
            L("        session.flush()");
            L($"    held = session.scalars(select({listItem!.Class}).where({listItem.Class}.{F(listItem, lists.ItemList)} == saved.{F(list, lists.Key)}, {listItem.Class}.{F(listItem, lists.ItemProduct)} == product)).first()");
            L("    if held is None:");
            L($"        session.add({listItem.Class}({F(listItem, lists.ItemList)}=saved.{F(list, lists.Key)}, {F(listItem, lists.ItemProduct)}=product, {F(listItem, lists.Quantity)}=line.{I(s.Quantity)}))");
            L("    else:");
            L($"        held.{F(listItem, lists.Quantity)} = held.{F(listItem, lists.Quantity)} + line.{I(s.Quantity)}");
            L("    session.delete(line)");
            L("    touch(cart)");
            L("    session.commit()");
            L("    return view(session, cart)");
            L();
            L();
        }
        if (project.CartLineActions)
        {
            L($"@{openRouter}.delete(\"{route}/{{id}}/{CartWords.ProductsRoute}\")");
            L($"def remove_all(id: int, session: Session = Depends(get_session){openDepends}):");
            L("    \"\"\"Removes every line of an open cart.\"\"\"");
            L($"    cart = find_cart({findArgs}, need_open=True)");
            L($"    for line in session.scalars(select({item.Class}).where({item.Class}.{I(s.ItemCart)} == cart.{C(s.Key)})).all():");
            L("        session.delete(line)");
            L("    touch(cart)");
            L("    session.commit()");
            L("    return view(session, cart)");
            L();
            L();
            L($"@{openRouter}.get(\"{route}/{{id}}/{CartWords.CountRoute}\")");
            L($"def count(id: int, session: Session = Depends(get_session){openDepends}):");
            L("    \"\"\"How many lines the cart has and how much quantity they hold.\"\"\"");
            L($"    cart = find_cart({findArgs})");
            L($"    quantities = session.scalars(select({item.Class}.{I(s.Quantity)}).where({item.Class}.{I(s.ItemCart)} == cart.{C(s.Key)})).all()");
            L("    return {\"lines\": len(quantities), \"quantity\": sum((Decimal(str(quantity)) for quantity in quantities), Decimal(0))}");
            L();
            L();
        }
        L($"@{openRouter}.delete(\"{route}/{{id}}/{CartWords.ProductsRoute}/{{product}}\")");
        L($"def remove_product(id: int, product: int, session: Session = Depends(get_session){openDepends}):");
        L($"    cart = find_cart({findArgs}, need_open=True)");
        L($"    line = session.scalars(select({item.Class}).where({item.Class}.{I(s.ItemCart)} == cart.{C(s.Key)}, {item.Class}.{I(s.ItemProduct)} == product)).first()");
        L("    if line is not None:");
        L("        session.delete(line)");
        L("        touch(cart)");
        L("        session.commit()");
        L("    return view(session, cart)");
        L();
        L();
        if (s.Makers is { } makers)
        {
            L($"@{openRouter}.put(\"{route}/{{id}}/{CartWords.ByMakerRoute}/{{code}}/{{number}}\")");
            L($"def set_by_maker(id: int, code: str, number: str, body: CartQuantity, session: Session = Depends(get_session){openDepends}):");
            L($"    found = session.scalars(products_of(select({product.Class}.{P(s.ProductKey)}).where(func.lower({product.Class}.{P(makers.Maker)}) == code.strip().lower(), func.lower({product.Class}.{P(makers.Number)}) == number.strip().lower()){userArg}).limit(2)).all()");
            L("    if len(found) != 1:");
            L($"        raise unknown(\"{CartWords.NoProduct}\")");
            L($"    return set_product(id, found[0], body, session{userArg})");
            L();
            L();
        }
        L($"@{openRouter}.post(\"{route}/{{id}}/{CartWords.QuickRoute}\")");
        L($"def quick_order(id: int, body: CartPaste, session: Session = Depends(get_session){openDepends}):");
        L($"    cart = find_cart({findArgs}, need_open=True)");
        if (excel)
        {
            L($"    return fill_from_paste(session, cart, body.text{userArg})");
            L();
            L();
            L($"def fill_from_paste(session: Session, cart: {cart.Class}, text: str | None{userParam}) -> dict:");
        }
        L(excel ? "    lines = parse(text)" : "    lines = parse(body.text)");
        L("    if len(lines) > PASTE_LIMIT:");
        L($"        raise invalid(\"{CartWords.TooMany}\")");
        L("    unmatched, wanted = [], []");
        if (custom is not null)
            L("    named = []");
        L(units is null ? "    for line, text, number, quantity in lines:" : "    for line, text, number, quantity, unit in lines:");
        L("        if quantity is None:");
        L($"            unmatched.append({{\"line\": line, \"text\": text, \"reason\": \"{CartWords.NoQuantity}\"}})");
        L("            continue");
        L("        if quantity <= 0:");
        L($"            unmatched.append({{\"line\": line, \"text\": text, \"reason\": \"{CartWords.ZeroQuantity}\"}})");
        L("            continue");
        L($"        found = match(session, number{userArg})");
        if (custom is not null)
        {
            L("        if not found:");
            L("            named.append((line, text, number, quantity))");
            L("            continue");
        }
        L("        if len(found) != 1:");
        if (project.QuickOrderChoices)
        {
            L($"            held = {{\"line\": line, \"text\": text, \"reason\": \"{CartWords.ManyMatches}\" if found else \"{CartWords.NoMatch}\"}}");
            L("            if found:");
            L($"                held[\"choices\"] = held_choices(session, found{userArg})");
            L("            unmatched.append(held)");
        }
        else
            L($"            unmatched.append({{\"line\": line, \"text\": text, \"reason\": \"{CartWords.ManyMatches}\" if found else \"{CartWords.NoMatch}\"}})");
        L("        else:");
        L(units is null ? "            wanted.append((line, text, found[0], quantity))" : "            wanted.append((line, text, found[0], quantity, unit))");
        if (custom is not null)
            L($"    put_custom(session, cart, named, unmatched{userArg})");
        L($"    return put_all(session, cart, wanted, unmatched{userArg})");
        L();
        L();
        if (excel)
            ExcelRoutes();
        if (custom is not null)
        {
            L($"@{openRouter}.put(\"{route}/{{id}}/{CartWords.CustomRoute}/{{line}}\")");
            L($"def set_custom(id: int, line: int, body: CartCustomBody, session: Session = Depends(get_session){openDepends}):");
            L("    \"\"\"Changes a custom line: its name, manufacturer, note, picture and quantity.\"\"\"");
            L($"    cart = find_cart({findArgs}, need_open=True)");
            L($"    row = session.scalars(select({item.Class}).where({item.Class}.{I(s.ItemCart)} == cart.{C(s.Key)}, {item.Class}.{I(s.ItemKey)} == line, {item.Class}.{I(s.ItemProduct)}.is_(None))).first()");
            L("    if row is None:");
            L($"        raise unknown(\"{CartWords.NoLine}\")");
            L("    why = set_custom_row(row, body)");
            L("    if why is not None:");
            L("        raise invalid(why)");
            L("    touch(cart)");
            L("    session.commit()");
            L("    return view(session, cart)");
            L();
            L();
            L($"@{openRouter}.delete(\"{route}/{{id}}/{CartWords.CustomRoute}/{{line}}\")");
            L($"def remove_custom(id: int, line: int, session: Session = Depends(get_session){openDepends}):");
            L($"    cart = find_cart({findArgs}, need_open=True)");
            L($"    row = session.scalars(select({item.Class}).where({item.Class}.{I(s.ItemCart)} == cart.{C(s.Key)}, {item.Class}.{I(s.ItemKey)} == line, {item.Class}.{I(s.ItemProduct)}.is_(None))).first()");
            L("    if row is not None:");
            L("        session.delete(row)");
            L("        touch(cart)");
            L("        session.commit()");
            L("    return view(session, cart)");
            L();
            L();
        }

        // the Excel template to fill in and the workbook that comes back
        void ExcelRoutes()
        {
            string limit = project.QuickOrderUploadBytes.ToString();
            L("def sheet_text(data: bytes) -> str:");
            L("    \"\"\"One line each, as the paste box takes it; the first row is a heading when its quantity is not a number.\"\"\"");
            L("    book = load_workbook(BytesIO(data), read_only=True, data_only=True)");
            L("    lines = []");
            L("    for index, row in enumerate(book.worksheets[0].iter_rows(values_only=True)):");
            L("        cells = [(\"\" if cell is None else str(cell).strip()) for cell in (list(row) + [None, None, None])[:3]]");
            L("        if index == 0:");
            L("            try:");
            L("                Decimal(cells[1])");
            L("            except InvalidOperation:");
            L("                continue");
            L("        if not cells[0]:");
            L("            continue");
            L(units is null ? "        lines.append(cells[0] + \"\\t\" + cells[1])" : "        lines.append(cells[0] + \"\\t\" + cells[1] + (\" \" + cells[2] if cells[2] else \"\"))");
            L("        if len(lines) > PASTE_LIMIT:");
            L("            break");
            L("    return \"\\n\".join(lines)");
            L();
            L();
            L($"@{openRouter}.get(\"{route}/{CartWords.TemplateRoute}\")");
            L($"def quick_order_template(session: Session = Depends(get_session){openDepends}):");
            L($"    \"\"\"A workbook of two columns to fill in: the catalog number and the quantity{(units is null ? "" : " and a unit")}.\"\"\"");
            L("    book = Workbook()");
            L("    sheet = book.active");
            L($"    sheet.title = \"{CartWords.TemplateSheet}\"");
            L($"    sheet.append([\"{CartWords.TemplateNumber}\", \"{CartWords.TemplateQuantity}\"{(units is null ? "" : $", \"{CartWords.TemplateUnit}\"")}])");
            L("    buffer = BytesIO()");
            L("    book.save(buffer)");
            L($"    return Response(buffer.getvalue(), media_type=\"{CartWords.XlsxType}\", headers={{\"Content-Disposition\": 'attachment; filename=\"{CartWords.TemplateFile}\"'}})");
            L();
            L();
            L($"@{openRouter}.post(\"{route}/{{id}}/{CartWords.QuickRoute}/{CartWords.UploadRoute}\")");
            L($"def quick_order_upload(id: int, file: UploadFile | None = File(None), session: Session = Depends(get_session){openDepends}):");
            L($"    cart = find_cart({findArgs}, need_open=True)");
            L("    if file is None or not (file.filename or \"\").lower().endswith(\".xlsx\"):");
            L($"        raise invalid(\"{CartWords.NeedsFile}\")");
            L($"    data = file.file.read({limit} + 1)");
            L($"    if len(data) > {limit}:");
            L($"        raise invalid(\"{CartWords.TooBig}\")");
            L("    try:");
            L("        text = sheet_text(data)");
            L("    except Exception:");
            L($"        raise invalid(\"{CartWords.NotXlsx}\")");
            L($"    return fill_from_paste(session, cart, text{userArg})");
            L();
            L();
        }

        // the lines of an order or a saved list, set in the cart
        void CopyFrom(string name, string function, string routeName, string query, PythonTable head, ColumnModel headKey, ColumnModel headBuyer, ColumnModel? headOwner, string missing,
            PythonTable rows, ColumnModel link, ColumnModel productColumn, ColumnModel quantity, ColumnModel key, ColumnModel? headTenant, CartThrough? headVia, Units.UnitLineShape? lineUnits = null)
        {
            L($"@router.post(\"{route}/{{id}}/{routeName}\")");
            L($"def {function}(id: int, {name}: int | None = Query(None, alias=\"{query}\"), session: Session = Depends(get_session){signedDepends}):");
            L($"    cart = find_cart({findArgs}, need_open=True)");
            if (guests)
                L($"    if cart.{C(s.Buyer)} is None:\n        raise invalid(\"{CartWords.NeedsBuyer}\")");
            L($"    statement = select({head.Class}).where({head.Class}.{F(head, headKey)} == {name}, {head.Class}.{F(head, headBuyer)} == cart.{C(s.Buyer)})");
            Lines(Mine(headOwner, head, headTenant, via: headVia));
            L($"    if {name} is None or session.scalars(statement).first() is None:");
            L($"        raise unknown(\"{missing}\")");
            string linked = custom is not null && productColumn.IsNullable ? $", {rows.Class}.{F(rows, productColumn)}.is_not(None)" : "";
            L($"    rows = session.scalars(select({rows.Class}).where({rows.Class}.{F(rows, link)} == {name}{linked}).order_by({rows.Class}.{F(rows, key)})).all()");
            string shown = s.Number is null ? "\"\"" : $"{product.Class}.{P(s.Number)}";
            L($"    names = {{key: text or \"\" for key, text in session.execute(select({product.Class}.{P(s.ProductKey)}, {(s.Number is null ? $"{product.Class}.{P(s.ProductKey)}" : shown)}).where({product.Class}.{P(s.ProductKey)}.in_([row.{F(rows, productColumn)} for row in rows])))}}");
            if (units is null)
                L($"    wanted = [(index, str(names.get(row.{F(rows, productColumn)}, \"\")), row.{F(rows, productColumn)}, Decimal(str(row.{F(rows, quantity)}))) for index, row in enumerate(rows, start=1)]");
            else if (lineUnits is null)
                L($"    wanted = [(index, str(names.get(row.{F(rows, productColumn)}, \"\")), row.{F(rows, productColumn)}, Decimal(str(row.{F(rows, quantity)})), None) for index, row in enumerate(rows, start=1)]");
            else
            {
                L($"    unit_codes = {{code_row.{F(unitTable!, units.Pack.UnitKey)}: code_row.{F(unitTable!, units.Pack.UnitCode)} for code_row in session.scalars(select({unitTable!.Class}).where({unitTable.Class}.{F(unitTable, units.Pack.UnitKey)}.in_([row.{F(rows, lineUnits.Unit)} for row in rows if row.{F(rows, lineUnits.Unit)} is not None])))}}");
                L($"    wanted = [(index, str(names.get(row.{F(rows, productColumn)}, \"\")), row.{F(rows, productColumn)}, Decimal(str(row.{F(rows, quantity)} if row.{F(rows, lineUnits.Unit)} is None or row.{F(rows, lineUnits.Entered)} is None else row.{F(rows, lineUnits.Entered)})), unit_codes.get(row.{F(rows, lineUnits.Unit)})) for index, row in enumerate(rows, start=1)]");
            }
            L($"    return put_all(session, cart, wanted, []{userArg})");
            L();
            L();
        }

        if (o is not null)
            CopyFrom("order", "reorder", CartWords.ReorderRoute, "order", order!, o.Key, o.Buyer, o.Owner, CartWords.NoOrder, orderLine!, o.LineOrder, o.LineProduct, o.LineQuantity, o.LineKey, o.Tenant, o.Through, o.Units);
        if (lists is not null)
            CopyFrom("saved", "add_list", CartWords.AddListRoute, "list", list!, lists.Key, lists.Buyer, lists.Owner, CartWords.NoList, listItem!, lists.ItemList, lists.ItemProduct, lists.Quantity, lists.ItemKey, lists.Tenant, lists.Through, lists.Units);

        if (o is not null)
        {
            L($"@router.post(\"{route}/{{id}}/{CartWords.CheckoutRoute}\")");
            L($"def checkout(id: int, session: Session = Depends(get_session){signedDepends}):");
            L("    \"\"\"Turns the cart into an order and its lines in one transaction. A price that changed since a product was added is written to the cart and answered 409.\"\"\"");
            L($"    cart = find_cart({findArgs}, need_open=True)");
            if (guests)
                L($"    if cart.{C(s.Buyer)} is None:\n        raise invalid(\"{CartWords.NeedsBuyer}\")");
            if (o.Tenant is not null || o.LineTenant is not null)
                L("    in_tenant(user)");
            L($"    lines = session.scalars(select({item.Class}).where({item.Class}.{I(s.ItemCart)} == id).order_by({item.Class}.{I(s.ItemKey)})).all()");
            L("    if not lines:");
            L($"        raise ApiError(400, \"{CartWords.EmptyTitle}\", problem_type=\"{CartWords.EmptyType}\", detail=\"{CartWords.Empty}\")");
            L("    changed = False");
            L("    for line in lines:");
            if (custom is not null)
            {
                L($"        if line.{I(s.ItemProduct)} is None:");
                L("            continue");
            }
            if (s.ProductOwner is not null || s.ProductTenant is not null || s.ProductThrough is not null)
                L($"        if session.scalar(products_of(select({product.Class}.{P(s.ProductKey)}).where({product.Class}.{P(s.ProductKey)} == line.{I(s.ItemProduct)}){userArg})) is None:\n            raise invalid(\"{CartWords.NoProduct}\")");
            L($"        price = price_of(session, cart, line.{I(s.ItemProduct)}, Decimal(str(line.{I(s.Quantity)})){userArg})");
            L("        if price is None:");
            L($"            raise invalid(\"{CartWords.NoPrice}\")");
            L($"        if Decimal(str(line.{I(s.UnitPrice)})) != price:");
            L($"            line.{I(s.UnitPrice)} = price");
            if (units is not null)
                L("            apply_unit_line(session, line)");
            L("            changed = True");
            L("    if changed:");
            L("        touch(cart)");
            L("        session.commit()");
            L($"        raise ApiError(409, \"{CartWords.PriceChangedTitle}\", problem_type=\"{CartWords.PriceChangedType}\", detail=\"{CartWords.PriceChanged}\")");
            if (itemRule)
            {
                L("    for line in lines:");
                L("        check_cart_rule(session, line, None)");
            }
            if (holds is not null)
            {
                L("    for line in lines:");
                L($"        expire_holds(session, line.{I(s.ItemProduct)})");
            }
            L("    # the guarded update comes first, so two checkouts of one cart make one order");
            L($"    taken = session.execute(update({cart.Class}).where({cart.Class}.{C(s.Key)} == id, {cart.Class}.{C(s.Status)} == {StatusIs(CartWords.Open)}).values({C(s.Status)}={StatusIs(CartWords.Converted)}))");
            L("    if taken.rowcount == 0:");
            L("        raise closed()");
            var header = new List<string> { $"{F(order!, o.Buyer)}=cart.{C(s.Buyer)}" };
            if (o.Status is not null)
                header.Add($"{F(order!, o.Status)}=\"{o.PlacedStatus}\"");
            if (o.Currency is not null)
                header.Add($"{F(order!, o.Currency)}={currency}");
            if (o.PlacedOn is not null)
                header.Add($"{F(order!, o.PlacedOn)}={Today(o.PlacedOn)}");
            if (o.Total is not null)
                header.Add($"{F(order!, o.Total)}=sum((Decimal(str(line.{I(s.Quantity)})) * Decimal(str(line.{I(s.UnitPrice)})) for line in lines), Decimal(0))");
            if (o.Owner is not null && s.Owner is not null)
                header.Add($"{F(order!, o.Owner)}=cart.{C(s.Owner)}");
            if (o.Tenant is not null)
                header.Add($"{F(order!, o.Tenant)}=user.tenant_id");
            L($"    order = {order!.Class}({string.Join(", ", header)})");
            L("    session.add(order)");
            L("    session.flush()");
            L("    for line in lines:");
            if (custom is not null && s.CustomOrder is { } onLine)
            {
                // a custom line has no product: its order line carries the name and a note that it needs a price
                var own = new List<string>
                {
                    $"{F(orderLine!, o.LineOrder)}=order.{F(order, o.Key)}", $"{F(orderLine!, o.LineQuantity)}=line.{I(s.Quantity)}", $"{F(orderLine!, o.LinePrice)}=0",
                    $"{F(orderLine!, onLine.Name)}=line.{I(custom.Name)}",
                };
                if (onLine.Maker is not null && custom.Maker is not null)
                    own.Add($"{F(orderLine!, onLine.Maker)}=line.{I(custom.Maker)}");
                if (onLine.Note is not null)
                    own.Add($"{F(orderLine!, onLine.Note)}=(\"{CartWords.NeedsPrice} \" + ({(custom.Note is null ? "\"\"" : $"line.{I(custom.Note)} or \"\"")})).strip()");
                if (onLine.Image is not null && custom.Image is not null)
                    own.Add($"{F(orderLine!, onLine.Image)}=line.{I(custom.Image)}");
                if (o.LineTenant is not null)
                    own.Add($"{F(orderLine!, o.LineTenant)}=user.tenant_id");
                own.AddRange(o.Copies.Where(c => !c.Target.IsNullable && c.Target.IsStringColumn).Select(c => $"{F(orderLine!, c.Target)}=line.{I(custom.Name)} or \"\""));
                L($"        if line.{I(s.ItemProduct)} is None:");
                L($"            row = {orderLine!.Class}({string.Join(", ", own)})");
                if (orderRule)
                    L("            check_line_rule(session, row, None)");
                L("            session.add(row)");
                L("            session.flush()");
                L("            continue");
            }
            if (o.Copies.Count > 0)
                L($"        source =session.scalars(select({product.Class}).where({product.Class}.{P(s.ProductKey)} == line.{I(s.ItemProduct)})).one()");
            var columns = new List<string>
            {
                $"{F(orderLine!, o.LineOrder)}=order.{F(order, o.Key)}", $"{F(orderLine!, o.LineProduct)}=line.{I(s.ItemProduct)}",
                $"{F(orderLine!, o.LineQuantity)}=line.{I(s.Quantity)}", $"{F(orderLine!, o.LinePrice)}=line.{I(s.UnitPrice)}"
            };
            if (units is not null && orderUnits is not null)
                columns.AddRange([$"{F(orderLine!, orderUnits.Unit)}=line.{I(units.Unit)}", $"{F(orderLine!, orderUnits.Entered)}=line.{I(units.Entered)}"]);
            columns.AddRange(o.Copies.Select(c => s.DescriptionFallback is { } alt && c.Source == s.Description ? $"{F(orderLine!, c.Target)}=source.{P(c.Source)} or source.{P(alt)} or \"\"" : $"{F(orderLine!, c.Target)}=source.{P(c.Source)}{(c.Source.IsNullable && !c.Target.IsNullable && c.Target.IsStringColumn ? " or \"\"" : "")}"));
            if (o.LineTenant is not null)
                columns.Add($"{F(orderLine!, o.LineTenant)}=user.tenant_id");
            if (s.Note is not null && s.NoteOrder is { } orderNote)
                columns.Add($"{F(orderLine!, orderNote)}=line.{I(s.Note)}{(orderNote.IsNullable ? "" : " or \"\"")}");
            L($"        row = {orderLine!.Class}({string.Join(", ", columns)})");
            if (snapshot)
                L("        fill_snapshot(session, row, True)");
            if (units is not null && orderUnits is not null)
                L("        apply_order_units(session, row)");
            if (orderRule)
                L("        check_line_rule(session, row, None)");
            L("        session.add(row)");
            L("        session.flush()");
            if (s.Order is not null)
                L($"    session.execute(update({cart.Class}).where({cart.Class}.{C(s.Key)} == id).values({C(s.Order)}=order.{F(order, o.Key)}))");
            L($"    key = order.{F(order, o.Key)}");
            if (holds is not null)
                HoldStock();
            L("    session.commit()");
            if (o.Number is null)
                L("    return {\"order\": key}");
            else
            {
                // the database may number the order, so it is read again
                L("    session.refresh(order)");
                L($"    return {{\"order\": key, \"number\": order.{F(order!, o.Number)}}}");
            }
            L();
            L();
        }

        if (guests)
            Guests();

        var stamp = s.Touched ?? s.Created;
        string admin = project.ApiAuth ? ", dependencies=[Depends(require_roles((ADMIN_ROLE,), True))]" : "";
        string settled = s.Settles ? ", \"settled\": settle_orders(session)" : "";
        L($"@router.post(\"{route}/{CartWords.ExpireRoute}\"{admin})");
        L("def expire(days: int | None = Query(None), session: Session = Depends(get_session)):");
        L($"    \"\"\"Marks the open carts nobody touched for {project.CartExpiryDays} days (CartExpiryDays, or days=) as abandoned.\"\"\"");
        if (stamp is null)
            L($"    return {{\"abandoned\": 0{settled}}}");
        else
        {
            L($"    before = {Today(stamp)} - timedelta(days=days if days and days > 0 else {project.CartExpiryDays})");
            L($"    taken = session.execute(update({cart.Class}).where({cart.Class}.{C(s.Status)} == {StatusIs(CartWords.Open)}, {cart.Class}.{C(stamp)} < before).values({C(s.Status)}={StatusIs(CartWords.Abandoned)}))");
            L("    session.commit()");
            L(archive is null ? $"    return {{\"abandoned\": taken.rowcount{settled}}}" : $"    return {{\"abandoned\": taken.rowcount, \"archived\": archive_abandoned(session){settled}}}");
        }
        if (track is not null)
            b.Append(PythonOrderTrack.Code(track, project));
        if (asking is not null || credit is not null)
            b.Append(PythonAccessRequest.Code(asking, credit, project));
        if (archive is not null)
            Archive();
        if (s.Settles)
            Settle();
        if (project.CartSweepMinutes > 0)
            Sweep();
        return b.ToString();

        void Settle()
        {
            var h = holds!.Reservation;
            L();
            L();
            L("def settle_orders(session: Session) -> int:");
            L($"    \"\"\"Commits the stock held for an order whose status now says {s.CommitStatus ?? "-"}, and releases it when it says {s.ReleaseStatus ?? "-"}.\"\"\"");
            L($"    held = session.execute(select({holdTable!.Class}.{F(holdTable, h.Key)}, {holdTable.Class}.{F(holdTable, h.Reference!)}).where({holdTable.Class}.{F(holdTable, h.Status)} == \"{Stock.StockPlan.Held}\", {holdTable.Class}.{F(holdTable, h.Reference!)}.like(\"{CartWords.HoldReference}%\"))).all()");
            L("    settled = 0");
            L("    for key, reference in held:");
            L($"        number = reference[{CartWords.HoldReference.Length}:].strip()");
            L("        if not number.isdigit():");
            L("            continue");
            L($"        status = (session.scalar(select({order!.Class}.{F(order, o!.Status!)}).where({order.Class}.{F(order, o.Key)} == int(number))) or \"\").strip().lower()");
            if (s.CommitStatus is not null)
            {
                L($"        if status == \"{s.CommitStatus.ToLowerInvariant()}\":");
                L("            settled += _close(session, key, \"committed\", True)");
            }
            if (s.ReleaseStatus is not null)
            {
                L($"        if status == \"{s.ReleaseStatus.ToLowerInvariant()}\":");
                L("            settled += _close(session, key, \"released\", False)");
            }
            L("    return settled");
            L();
            L();
            L("def _close(session: Session, key, status: str, sell: bool) -> int:");
            L("    try:");
            L("        close_hold(session, key, status, sell)");
            L("    except ApiError:");
            L("        return 0   # run out, or closed by somebody else");
            L("    return 1");
            L();
            L();
            L("def _settle_once() -> None:");
            L("    with SessionLocal() as session:");
            L("        settle_orders(session)");
            L();
            L();
            L("async def settle_after(request: Request, call_next):");
            L("    \"\"\"After a write under the orders route the holds are settled, before the answer is sent.\"\"\"");
            L("    response = await call_next(request)");
            L("    path = request.url.path.lower()");
            // a shipment's writes also move the order's status
            var under = new[] { order!.Route }.Concat(Shipping.ShipmentPlan.MovingTables(database, project, o!.Table).Select(t => PythonTable.Of(t, project).Route))
                .Select(route => $"path == \"{route.ToLowerInvariant()}\" or path.startswith(\"{route.ToLowerInvariant()}/\")");
            L($"    if request.method != \"GET\" and response.status_code < 400 and ({string.Join(" or ", under)}):");
            L("        try:");
            L("            await asyncio.to_thread(_settle_once)");
            L("        except Exception:");
            L("            logging.getLogger(\"cart\").exception(\"The stock holds of the orders were not settled; POST expire settles them.\")");
            L("    return response");
        }

        void Sweep()
        {
            L();
            L();
            L("def _expire_once() -> None:");
            L("    with SessionLocal() as session:");
            L("        expire(None, session)");
            L();
            L();
            L("async def cart_sweep_every() -> None:");
            L($"    \"\"\"The expiry every {project.CartSweepMinutes} minutes (CartSweepMinutes); run it in one instance of the API only.\"\"\"");
            L("    while True:");
            L($"        await asyncio.sleep({project.CartSweepMinutes} * 60)");
            L("        try:");
            L("            await asyncio.to_thread(_expire_once)");
            L("        except Exception:");
            L("            logging.getLogger(\"cart\").exception(\"The scheduled cart expiry failed.\")");
        }

        // the stock of each product is held for the order: one guarded update each, in product order, so two checkouts never take the last one
        void HoldStock()
        {
            var stock = holds!;
            var l = stock.Ledger;
            var h = stock.Reservation;
            int refMax = new[] { l.Reference?.CharacterLength ?? 0, h.Reference?.CharacterLength ?? 0 }.Where(n => n > 0).DefaultIfEmpty(0).Min();
            string reference = refMax > 0 && refMax < 18 ? "str(key)" : $"f\"{CartWords.HoldReference}{{key}}\"";
            string levelItem = $"{level!.Class}.{F(level, stock.Item)}", on = $"{level.Class}.{F(level, stock.OnHand)}", reserved = $"{level.Class}.{F(level, stock.Reserved)}";
            L("    now = datetime.now()");
            L($"    expires = now + timedelta(days={project.CartHoldDays})");
            L($"    reference = {reference}");
            L("    wanted: dict = {}");
            L("    for line in lines:");
            L($"        wanted[line.{I(s.ItemProduct)}] = wanted.get(line.{I(s.ItemProduct)}, Decimal(0)) + Decimal(str(line.{I(s.Quantity)}))");
            L("    short = []");
            L("    for item_id in sorted(wanted):");
            L("        quantity = ceil(wanted[item_id])");
            string holdRest = $"{F(holdTable!, h.Status)}=\"{Stock.StockPlan.Held}\", {F(holdTable!, h.Created)}=now, {F(holdTable!, h.Expires)}=expires{(h.Reference is null ? "" : $", {F(holdTable!, h.Reference)}=reference")}";
            string ledgerRest = $"{F(ledgerTable!, l.Stamp)}=now{(l.Reference is null ? "" : $", {F(ledgerTable!, l.Reference)}=reference")}{(l.Expires is null ? "" : $", {F(ledgerTable!, l.Expires)}=expires")}";
            if (stock.Place is not { } place)
            {
                L($"        held = session.execute(update({level.Class}).where({levelItem} == item_id, {on} - {reserved} >= quantity).values({F(level, stock.Reserved)}={reserved} + quantity))");
                L("        if held.rowcount == 0:");
                L("            short.append(item_id)");
                L("            continue");
                L($"        session.add({holdTable!.Class}({F(holdTable, h.Item)}=item_id, {F(holdTable, h.Quantity)}=quantity, {holdRest}))");
                L($"        session.add({ledgerTable!.Class}({F(ledgerTable, l.Item)}=item_id, {F(ledgerTable, l.Kind)}=\"{Stock.StockPlan.Reservation}\", {F(ledgerTable, l.Quantity)}=quantity, {ledgerRest}))");
            }
            else
            {
                // from the location with the most available, and the next when one is not enough
                string at = $"{level.Class}.{F(level, place.Level)}";
                L("        left = quantity");
                L("        for _ in range(100):");
                L("            if left <= 0:");
                L("                break");
                L($"            best = session.execute(select({at}, {on} - {reserved}).where({levelItem} == item_id, {on} - {reserved} > 0).order_by(({on} - {reserved}).desc(), {at})).first()");
                L("            if best is None:");
                L("                break");
                L("            location, free = best");
                L("            take = min(left, free)");
                L($"            held = session.execute(update({level.Class}).where({levelItem} == item_id, {at} == location, {on} - {reserved} >= take).values({F(level, stock.Reserved)}={reserved} + take), execution_options={{\"synchronize_session\": False}})");
                L("            if held.rowcount == 0:");
                L("                continue   # another checkout took some of it: look again");
                L($"            session.add({holdTable!.Class}({F(holdTable, h.Item)}=item_id, {F(holdTable, place.Hold)}=location, {F(holdTable, h.Quantity)}=take, {holdRest}))");
                L($"            session.add({ledgerTable!.Class}({F(ledgerTable, l.Item)}=item_id, {F(ledgerTable, place.Ledger)}=location, {F(ledgerTable, l.Kind)}=\"{Stock.StockPlan.Reservation}\", {F(ledgerTable, l.Quantity)}=take, {ledgerRest}))");
                L("            left -= take");
                L("        if left > 0:");
                L("            short.append(item_id)");
            }
            L("    if short:");
            L(s.Number is null ? "        names = [str(item_id) for item_id in short]"
                : $"        names = [text or \"\" for text in session.scalars(select({product.Class}.{P(s.Number)}).where({product.Class}.{P(s.ProductKey)}.in_(short)))]");
            L("        session.rollback()   # the order and the holds made so far are undone");
            L($"        raise ApiError(409, \"{CartWords.ShortStockTitle}\", problem_type=\"{CartWords.ShortStockType}\", detail=\"{CartWords.ShortStock}\" + \", \".join(names) + \".\")");
        }

        void Guests()
        {
            var fields = new List<string> { $"{C(s.Status)}={StatusIs(CartWords.Open)}", $"{C(s.Session!)}=hashed(key)" };
            if (s.Currency is not null)
                fields.Add($"{C(s.Currency)}=(currency or \"\").strip().upper() or \"{currencyDefault}\"");
            if (s.Created is not null)
                fields.Add($"{C(s.Created)}={Today(s.Created)}");
            if (s.Touched is not null && s.Touched != s.Created)
                fields.Add($"{C(s.Touched)}={Today(s.Touched)}");
            var searched = new[] { s.Number, s.Description }.OfType<ColumnModel>().Select(c => $"func.lower({product.Class}.{P(c)}).contains(wanted)").ToList();
            L($"@{openRouter}.get(\"{route}/{CartWords.CatalogRoute}\")");
            L($"def catalog(search: str | None = Query(None), session: Session = Depends(get_session){(byHost ? ", user=Depends(optional_user)" : hides ? ", caller=Depends(optional_user)" : "")}):");
            L("    \"\"\"The products a visitor may search: number, description and today's price for one.\"\"\"");
            if (who && !byHost)
                L("    user = None");
            L("    guest = None");
            L("    wanted = (search or \"\").strip().lower()");
            L($"    statement = products_of(select({product.Class}){userArg})");
            if (searched.Count > 0)
            {
                L("    if wanted:");
                L($"        statement = statement.where({string.Join(" | ", searched)})");
            }
            L($"    rows = session.scalars(statement.order_by({product.Class}.{P(s.Number ?? s.ProductKey)}).limit({CartWords.CatalogTake})).all()");
            L(s.Currency is null ? $"    cart = {cart.Class}()" : $"    cart = {cart.Class}({C(s.Currency)}=\"{currencyDefault}\")");
            string asker = byHost ? "user" : "caller";
            if (access is { OwnGroup: true } && (hides || byHost))
            {
                L($"    own = None if {asker} is None else price_buyer(session, {asker})");
                L($"    if own is not None:\n        cart.{C(s.Buyer)} = own");
            }
            if (hides)
                L($"    sees = sees_prices(session, {asker})");
            L("    return [{\"product\": row." + P(s.ProductKey) + ", \"number\": " + (s.Number is null ? "\"\"" : $"row.{P(s.Number)} or \"\"") + ", \"description\": " + (s.Description is null ? "\"\"" : s.DescriptionFallback is { } alt2 ? $"row.{P(s.Description)} or row.{P(alt2)} or \"\"" : $"row.{P(s.Description)} or \"\""));
            L($"             , \"price\": price_of(session, cart, row.{P(s.ProductKey)}, Decimal(1){userArg}){(hides ? $" if sees else None, \"priceText\": None if sees else {Rust.RustNames.Str(access!.HiddenText!)}" : "")}}} for row in rows]");
            L();
            L();
            L($"@{openRouter}.post(\"{route}/{CartWords.GuestRoute}\")");
            if (byHost && s.Tenant is not null)
                fields.Add($"{C(s.Tenant)}=user.tenant_id");
            L($"def open_guest(currency: str | None = Query(None), session: Session = Depends(get_session){(byHost || hides ? ", user=Depends(optional_user)" : "")}):");
            L("    \"\"\"A new cart for a visitor, with the session key that opens it again; only the key's hash is stored.\"\"\"");
            if (hides)
                L("    need_prices(session, user)");
            L("    key = secrets.token_hex(32)");
            L($"    cart = {cart.Class}({string.Join(", ", fields)})");
            L("    session.add(cart)");
            L("    session.commit()");
            L("    return {\"session\": key, \"cart\": view(session, cart)}");
            L();
            L();
            L($"@router.post(\"{route}/{{id}}/{CartWords.ClaimRoute}\")");
            L($"def claim(id: int, customer: int | None = Query(None), session: Session = Depends(get_session){signedDepends}):");
            L("    \"\"\"Gives a visitor's cart to a customer: it becomes that customer's cart, or its lines are added to the open cart the customer already has.\"\"\"");
            L($"    visit = find_cart({findArgs})");
            L($"    if visit.{C(s.Buyer)} is not None:");
            L($"        raise invalid(\"{CartWords.NotAnonymous}\")");
            L($"    if {StatusText("visit", true)} != \"{CartWords.Open}\":");
            L("        raise closed()");
            if (person is not null)
                L("    customer = own_customer(session, user, customer)");
            L("    if customer is None:");
            L($"        raise invalid(\"{CartWords.NeedsBuyer}\")");
            L($"    if session.scalar(select({buyer.Class}.{F(buyer, s.BuyerKey)}).where({buyer.Class}.{F(buyer, s.BuyerKey)} == customer)) is None:");
            L($"        raise unknown(\"{CartWords.NoBuyer}\")");
            L($"    cart = session.scalars(select({cart.Class}).where({cart.Class}.{C(s.Buyer)} == customer, {cart.Class}.{C(s.Status)} == {StatusIs(CartWords.Open)}).order_by({cart.Class}.{C(s.Key)}.desc())).first()");
            L("    unmatched = []");
            L("    if cart is None:");
            L($"        visit.{C(s.Buyer)} = customer");
            L($"        visit.{C(s.Session!)} = None");
            L("        touch(visit)");
            L("        session.commit()");
            L("        cart = visit");
            L("    else:");
            L($"        lines = session.scalars(select({item.Class}).where({item.Class}.{I(s.ItemCart)} == id).order_by({item.Class}.{I(s.ItemKey)})).all()");
            if (units is null)
            {
                if (custom is not null)
                {
                    // the visitor's custom lines have no product to add together: they are copied
                    string copied = $"{I(s.ItemCart)}=cart.{C(s.Key)}, {I(s.Quantity)}=line.{I(s.Quantity)}, {I(s.UnitPrice)}=line.{I(s.UnitPrice)}{(s.Added is null ? "" : $", {I(s.Added)}={Today(s.Added)}")}, {I(custom.Name)}=line.{I(custom.Name)}"
                        + (custom.Maker is null ? "" : $", {I(custom.Maker)}=line.{I(custom.Maker)}") + (custom.Note is null ? "" : $", {I(custom.Note)}=line.{I(custom.Note)}")
                        + (custom.Image is null ? "" : $", {I(custom.Image)}=line.{I(custom.Image)}") + Tenant(item, s.ItemTenant);
                    L("        for line in lines:");
                    L($"            if line.{I(s.ItemProduct)} is None:");
                    L($"                session.add({item.Class}({copied}))");
                }
                L($"        wanted = [(line.{I(s.ItemProduct)}, Decimal(str(line.{I(s.Quantity)})){(s.Note is null ? "" : $", line.{I(s.Note)}")}) for line in lines]");
                L($"        for number, (product, quantity{(s.Note is null ? "" : ", note")}) in enumerate(wanted, start=1):");
                if (custom is not null)
                {
                    L("            if product is None:");
                    L("                continue");
                }
                L($"            held = session.scalar(select({item.Class}.{I(s.Quantity)}).where({item.Class}.{I(s.ItemCart)} == cart.{C(s.Key)}, {item.Class}.{I(s.ItemProduct)} == product))");
                L($"            why = put(session, cart, product, Decimal(str(held or 0)) + quantity{userArg}{(s.Note is null ? "" : ", note=note")})");
            }
            else
            {
                // a visitor's line keeps its unit when the customer's cart has no line of the product, or one in the same unit: the quantities are added in that unit
                L("        for number, line in enumerate(lines, start=1):");
                L($"            product, unit = line.{I(s.ItemProduct)}, None");
                L($"            held = session.scalars(select({item.Class}).where({item.Class}.{I(s.ItemCart)} == cart.{C(s.Key)}, {item.Class}.{I(s.ItemProduct)} == product)).first()");
                L($"            quantity = Decimal(str(line.{I(s.Quantity)})) + (Decimal(0) if held is None else Decimal(str(held.{I(s.Quantity)})))");
                L($"            if line.{I(units.Unit)} is not None and line.{I(units.Entered)} is not None and (held is None or (held.{I(units.Unit)} == line.{I(units.Unit)} and held.{I(units.Entered)} is not None)):");
                L($"                unit = session.scalar(select({unitTable!.Class}.{F(unitTable, units.Pack.UnitCode)}).where({unitTable.Class}.{F(unitTable, units.Pack.UnitKey)} == line.{I(units.Unit)}))");
                L($"                quantity = Decimal(str(line.{I(units.Entered)})) + (Decimal(0) if held is None else Decimal(str(held.{I(units.Entered)})))");
                L($"            why = put(session, cart, product, quantity, unit{userArg}{(s.Note is null ? "" : $", note=line.{I(s.Note)}")})");
            }
            L("            if why is not None:");
            L("                unmatched.append({\"line\": number, \"text\": \"\", \"reason\": why})");
            L($"        visit.{C(s.Status)} = {StatusIs(CartWords.Abandoned)}");
            L("        session.commit()");
            L("    return {\"cart\": view(session, cart), \"unmatched\": unmatched}");
            L();
            L();
        }

        void Archive()
        {
            string Copy(PythonTable from, PythonTable to, (ColumnModel From, ColumnModel To) pair) => $"{F(to, pair.To)}=row.{F(from, pair.From)}";
            string Set(PythonTable from, PythonTable to, IReadOnlyList<(ColumnModel From, ColumnModel To)> pairs, ColumnModel? stamped) =>
                string.Join(", ", pairs.Select(p => Copy(from, to, p)).Concat(stamped is null ? [] : [$"{F(to, stamped)}={Today(stamped)}"]));
            L();
            L();
            L("def archive_abandoned(session: Session) -> int:");
            L($"    \"\"\"Moves the abandoned carts and their lines to {archive!.Cart.TableName} and {archive.Item.TableName}, each cart in its own transaction.\"\"\"");
            L($"    ids = session.scalars(select({cart.Class}.{C(s.Key)}).where({cart.Class}.{C(s.Status)} == {StatusIs(CartWords.Abandoned)})).all()");
            L("    for key in ids:");
            L($"        row = session.scalars(select({cart.Class}).where({cart.Class}.{C(s.Key)} == key)).one()");
            L($"        session.add({archiveCart!.Class}({Set(cart, archiveCart, archive.Copied, archive.Stamp)}))");
            L($"        for row in session.scalars(select({item.Class}).where({item.Class}.{I(s.ItemCart)} == key)).all():");
            L($"            session.add({archiveItem!.Class}({Set(item, archiveItem, archive.ItemCopied, archive.ItemStamp)}))");
            L("        session.flush()");
            L($"        session.execute(delete({item.Class}).where({item.Class}.{I(s.ItemCart)} == key))");
            L($"        session.execute(delete({cart.Class}).where({cart.Class}.{C(s.Key)} == key))");
            L("        session.commit()");
            L("    return len(ids)");
        }
    }
}
