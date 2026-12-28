using System.Text;
using System.Text.Json;
using CodeGenNew.Core.Quoting;
using CodeGenNew.Core.Rate;

namespace CodeGenNew.Core.Python;

/// <summary> The Python (FastAPI) counterpart of <see cref="QuoteWriter"/> (<c>QuoteTables</c>, the seller side, and <c>RfqTables</c>, the buyer side): the quote's router module gets a session event that refuses a write to an
/// accepted or superseded quote or to its lines, and the routes accept, revise and expire-due; the request for quotation's module gets the route compare. The words are <see cref="QuoteWords"/>. </summary>
public static class PythonQuoteWriter
{
    public enum Role { Quote, Request }

    public sealed record Names(QuoteShape Shape, Role Role, PythonTable Quote, PythonTable Line, PythonTable Order, PythonTable OrderLine, PythonTable Party, PythonTable Item, PythonTable? Request, PythonTable? RequestLine);

    public static Names? NamesFor(TableModel table, ProjectSettings project, DatabaseModel database)
    {
        var quote = QuotePlan.ForQuote(table, project, database);
        var request = quote is null ? QuotePlan.ForRequest(table, project, database)?.Quote : null;
        var shape = quote ?? request;
        if (shape is null)
            return null;
        PythonTable P(TableModel t) => PythonTable.Of(t, project);
        return new Names(shape, quote is not null ? Role.Quote : Role.Request, P(shape.Table), P(shape.Line), P(shape.Order.Table), P(shape.Order.Line), P(shape.PartyTable), P(shape.ItemTable),
            shape.Request is null ? null : P(shape.Request.Table), shape.Request is null ? null : P(shape.Request.Line));
    }

    public static Names? NamesFor(TableModel table, ProjectSettings project) => RatePlan.Remembered(project) is { } database ? NamesFor(table, project, database) : null;

    /// <summary> The model imports the module needs besides the table itself. </summary>
    public static IEnumerable<string> Imports(Names n)
    {
        yield return "from datetime import date as QuoteDate, datetime as QuoteDateTime";
        yield return "from decimal import Decimal as QuoteDecimal";
        yield return "from sqlalchemy import func as quote_func, update as quote_update";
        string own = n.Role == Role.Quote ? n.Quote.Class : n.Request!.Class;
        var seen = new HashSet<string> { own };
        foreach (var t in new[] { n.Quote, n.Line, n.Order, n.OrderLine, n.Party, n.Item, n.Request, n.RequestLine }.OfType<PythonTable>())
            if (seen.Add(t.Class))
                yield return $"from app.models.{t.Module} import {t.Class}";
    }

    private static string Text(string value) => JsonSerializer.Serialize(value);

    private static string Fill(Names n, string text)
    {
        var s = n.Shape;
        string Q(ColumnModel c) => n.Quote.FieldOf(c).Name;
        string L(ColumnModel c) => n.Line.FieldOf(c).Name;
        string O(ColumnModel c) => n.Order.FieldOf(c).Name;
        var tokens = new List<(string, string)>
        {
            ("§QUOTE", n.Quote.Class), ("§LINE", n.Line.Class), ("§ORDERLINE", n.OrderLine.Class), ("§ORDER", n.Order.Class), ("§PARTYCLASS", n.Party.Class), ("§ITEMCLASS", n.Item.Class),
            ("§Q_KEY", Q(s.Key)), ("§Q_STATUS", Q(s.Status)), ("§Q_PARTY", Q(s.Party)), ("§Q_REVISION", Q(s.Revision)),
            ("§L_KEY", L(s.LineKey)), ("§L_QUOTE", L(s.LineQuote)), ("§L_PRICE", L(s.LinePrice)),
            ("§O_KEY", O(s.Order.Key)), ("§O_PARTY", O(s.Order.Party)),
            ("§ROUTE", n.Quote.Route),
            ("§RULE_TYPE", Text(QuoteWords.RuleType)), ("§RULE_TITLE", Text(QuoteWords.RuleTitle)),
            ("§W_FROZEN", Text(QuoteWords.Frozen)), ("§W_BYACTION", Text(QuoteWords.StatusByAction)), ("§W_NOTOPEN", Text(QuoteWords.NotOpen)), ("§W_EXPIRED", Text(QuoteWords.Expired)),
            ("§W_NOLINES", Text(QuoteWords.NoLines)), ("§W_NOCUSTOMER", Text(QuoteWords.NoCustomer)), ("§W_REQUESTCLOSED", Text(QuoteWords.RequestClosed)), ("§W_NOTREVISABLE", Text(QuoteWords.NotRevisable)),
            ("§DRAFT", Text(QuotePlan.Draft)), ("§SUBMITTED", Text(QuotePlan.Submitted)), ("§ACCEPTED", Text(QuotePlan.Accepted)), ("§REJECTED", Text(QuotePlan.Rejected)), ("§EXPIRED", Text(QuotePlan.Expired)), ("§SUPERSEDED", Text(QuotePlan.Superseded)),
        };
        return TemplateText.FillAll(text.Replace("\r\n", "\n"), [.. tokens]);
    }

    // a column the accept leaves out but the database gives a default: SQLAlchemy writes NULL for what is not set, so the default is set here
    private static string DefaultsOf(PythonTable table, TableModel model, IEnumerable<ColumnModel?> written)
    {
        var names = written.OfType<ColumnModel>().Select(c => c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var o = new StringBuilder();
        foreach (var c in model.Columns.Where(c => !c.IsPrimaryKey && !c.IsComputed && !c.IsIdentity && !names.Contains(c.Name) && !c.IsNullable && c.DatabaseDefaultSql is not null))
        {
            string text = c.DatabaseDefaultSql!.Trim().Trim('(', ')').Trim();
            string? value = text.Length >= 2 && text[0] == '\'' && text[^1] == '\'' ? Text(text[1..^1])
                : decimal.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _) ? (c.IsBooleanColumn ? (text == "0" ? "False" : "True") : c.CSharpBase() == "decimal" ? $"QuoteDecimal(\"{text}\")" : text)
                : c.IsDateColumn && (text.Contains("date", StringComparison.OrdinalIgnoreCase) || text.Contains("now", StringComparison.OrdinalIgnoreCase) || text.Contains("current", StringComparison.OrdinalIgnoreCase)) ? "QuoteDateTime.now()" : null;
            if (value is not null)
                o.Append($", {table.FieldOf(c).Name}={value}");
        }
        return o.ToString();
    }

    // a value read from a column, in the type the column of the order holds
    private static string Num(ColumnModel target, string expression) => target.CSharpBase() switch
    {
        "decimal" => $"QuoteDecimal(str({expression}))",
        "double" or "float" => $"float({expression})",
        _ => $"int({expression})",
    };

    /// <summary> The session event and the helpers, written before the routes (in the module of the quote table). </summary>
    public static string Helpers(Names n)
    {
        var s = n.Shape;
        string L(ColumnModel c) => n.Line.FieldOf(c).Name;
        // the lines of a quote as (item, quantity, price): a seller's line names them, a buyer's line prices a line of the request
        string lines = s.Buyer
            ? $"""
    rows = session.execute(select({n.RequestLine!.Class}.{n.RequestLine.FieldOf(s.Request!.LineItem).Name}, {n.RequestLine.Class}.{n.RequestLine.FieldOf(s.Request.LineQuantity).Name}, §LINE.§L_PRICE)
                           .join(§LINE, §LINE.{L(s.LineRequest!)} == {n.RequestLine.Class}.{n.RequestLine.FieldOf(s.Request.LineKey).Name}).where(§LINE.§L_QUOTE == id).order_by(§LINE.§L_KEY)).all()
"""
            : $"""
    rows = session.execute(select(§LINE.{L(s.LineItem!)}, §LINE.{L(s.LineQuantity!)}, §LINE.§L_PRICE).where(§LINE.§L_QUOTE == id).order_by(§LINE.§L_KEY)).all()
""";
        string text = $$""""
# QuoteTables and RfqTables: a write to a quote or to a line of a quote that is accepted or superseded is refused, and neither status is set by hand.
def quote_rule(message):
    return ApiError(409, §RULE_TITLE, problem_type=§RULE_TYPE, detail=message)


def quote_word(status):
    return (status or "").strip().lower()


def quote_frozen(status):
    return status in (§ACCEPTED, §SUPERSEDED)


@event.listens_for(Session, "before_flush")
def check_quotes(session, flush_context, instances):
    for row in list(session.new) + [r for r in session.dirty if session.is_modified(r)] + list(session.deleted):
        stored = row not in session.new
        if isinstance(row, §QUOTE):
            now = quote_word(row.§Q_STATUS)
            was = quote_word(session.scalar(select(§QUOTE.§Q_STATUS).where(§QUOTE.§Q_KEY == row.§Q_KEY))) if stored else ""
            if quote_frozen(was):
                raise quote_rule(§W_FROZEN)
            if row not in session.deleted and was != now and quote_frozen(now):
                raise quote_rule(§W_BYACTION)
        elif isinstance(row, §LINE):
            quotes = [row.§L_QUOTE]
            if stored:
                quotes.append(session.scalar(select(§LINE.§L_QUOTE).where(§LINE.§L_KEY == row.§L_KEY)))
            for status in session.scalars(select(§QUOTE.§Q_STATUS).where(§QUOTE.§Q_KEY.in_([q for q in quotes if q is not None]))).all():
                if quote_frozen(quote_word(status)):
                    raise quote_rule(§W_FROZEN)


def quote_lines(session, id):
{{lines}}
    return [(item, QuoteDecimal(str(quantity)), QuoteDecimal(str(price))) for item, quantity, price in rows]


"""";
        return Fill(n, text);
    }

    /// <summary> The routes of the quote table: accept, revise and expire-due. </summary>
    public static string Routes(Names n, string readDepends, string userParameter, string writeDepends)
    {
        var s = n.Shape;
        string Q(ColumnModel c) => n.Quote.FieldOf(c).Name;
        string O(ColumnModel c) => n.Order.FieldOf(c).Name;
        string OL(ColumnModel c) => n.OrderLine.FieldOf(c).Name;

        string orderValues = "§O_PARTY=head.§Q_PARTY";
        if (s.Order.Status is not null && s.Order.PlacedStatus is not null)
            orderValues += $", {O(s.Order.Status)}={Text(s.Order.PlacedStatus)}";
        if (s.Order.Currency is not null && s.Currency is not null)
            orderValues += $", {O(s.Order.Currency)}=head.{Q(s.Currency)}" + (s.Order.Currency.IsNullable ? "" : " or \"\"");
        if (s.Order.Total is not null)
            orderValues += $", {O(s.Order.Total)}={Num(s.Order.Total, "total")}";
        if (s.Order.PlacedOn is not null)
            orderValues += $", {O(s.Order.PlacedOn)}={(s.Order.PlacedOn.IsUtcMoment ? StampTime.Python(s.Order.PlacedOn) : "QuoteDateTime.now()")}";
        string lineValues = $"{OL(s.Order.LineOrder)}=order.§O_KEY, {OL(s.Order.LineItem)}=item, {OL(s.Order.LineQuantity)}={Num(s.Order.LineQuantity, "quantity")}, {OL(s.Order.LinePrice)}={Num(s.Order.LinePrice, "price")}";
        if (s.Order.LineTotal is not null)
            lineValues += $", {OL(s.Order.LineTotal)}={Num(s.Order.LineTotal, "quantity * price")}";
        foreach (var copy in s.Order.Copies)
            lineValues += $", {OL(copy.Target)}=items[item].{n.Item.FieldOf(copy.Source).Name}" + (copy.Source.IsNullable && !copy.Target.IsNullable ? (copy.Source.IsStringColumn ? " or \"\"" : " or 0") : "");
        lineValues += DefaultsOf(n.OrderLine, s.Order.Line, [s.Order.LineOrder, s.Order.LineItem, s.Order.LineQuantity, s.Order.LinePrice, s.Order.LineTotal, .. s.Order.Copies.Select(c => c.Target)]);
        orderValues += DefaultsOf(n.Order, s.Order.Table, [s.Order.Party, s.Order.Status, s.Order.Currency, s.Order.Total, s.Order.PlacedOn]);

        string valid = s.ValidUntil is null ? "" : $$"""
    valid = head.{{Q(s.ValidUntil)}}
    if valid is not None and (valid.date() if isinstance(valid, QuoteDateTime) else valid) < QuoteDate.today():
        raise quote_rule(§W_EXPIRED)

""";
        string partyGuard = s.PartyOptional ? "    if head.§Q_PARTY is None:\n        raise quote_rule(§W_NOCUSTOMER)\n" : "";
        string acceptedStamp = s.AcceptedOn is null ? "" : $", {Q(s.AcceptedOn)}=QuoteDate.today()";
        string requestCheck = s.Request is null ? "" : $$"""
    if head.{{Q(s.Request.Link)}} is not None and quote_word(session.scalar(select({{n.Request!.Class}}.{{n.Request.FieldOf(s.Request.Status).Name}}).where({{n.Request.Class}}.{{n.Request.FieldOf(s.Request.Key).Name}} == head.{{Q(s.Request.Link)}}))) in ({{Text(QuotePlan.RequestClosed)}}, {{Text(QuotePlan.RequestCancelled)}}):
        raise quote_rule(§W_REQUESTCLOSED)

""";
        string requestClose = s.Request is null ? "" : $$"""
    # the others that were still open are turned down and the request is closed
    session.execute(quote_update(§QUOTE).where(§QUOTE.{{Q(s.Request.Link)}} == head.{{Q(s.Request.Link)}}, §QUOTE.§Q_KEY != id, quote_func.lower(§QUOTE.§Q_STATUS).in_([§DRAFT, §SUBMITTED]))
                    .values(§Q_STATUS=§REJECTED).execution_options(synchronize_session=False))
    session.execute(quote_update({{n.Request!.Class}}).where({{n.Request.Class}}.{{n.Request.FieldOf(s.Request.Key).Name}} == head.{{Q(s.Request.Link)}}, quote_func.lower({{n.Request.Class}}.{{n.Request.FieldOf(s.Request.Status).Name}}).notin_([{{Text(QuotePlan.RequestClosed)}}, {{Text(QuotePlan.RequestCancelled)}}]))
                    .values({{n.Request.FieldOf(s.Request.Status).Name}}={{Text(QuotePlan.RequestClosed)}}).execution_options(synchronize_session=False))

""";
        string linkOrder = s.OrderLink is null ? "" : $"    session.execute(quote_update(§QUOTE).where(§QUOTE.§Q_KEY == id).values({Q(s.OrderLink)}=order.§O_KEY).execution_options(synchronize_session=False))\n";
        string copyLoad = s.Order.Copies.Count == 0 ? "" : $"    items = {{row.{n.Item.FieldOf(s.ItemKey).Name}: row for row in session.scalars(select(§ITEMCLASS).where(§ITEMCLASS.{n.Item.FieldOf(s.ItemKey).Name}.in_([line[0] for line in rows]))).all()}}\n";
        var overridden = new[] { s.Key, s.Revision, s.Status, s.AcceptedOn, s.OrderLink, s.Previous }.OfType<ColumnModel>().Select(c => c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        string headCopy = string.Concat(n.Quote.Fields.Where(f => !f.Column.IsPrimaryKey && !f.Column.IsComputed && !f.Column.IsIdentity && !overridden.Contains(f.Column.Name)).Select(f => $"        {f.Name}=old.{f.Name},\n"));
        string previous = s.Previous is null ? "" : $"        {Q(s.Previous)}=id,\n";
        var lineOverridden = new[] { s.LineKey, s.LineQuote }.Select(c => c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        string lineCopy = string.Concat(n.Line.Fields.Where(f => !f.Column.IsPrimaryKey && !f.Column.IsComputed && !f.Column.IsIdentity && !lineOverridden.Contains(f.Column.Name)).Select(f => $", {f.Name}=row.{f.Name}"));
        string expireBody = s.ValidUntil is null
            ? "    return {\"expired\": 0}"
            : $"    result = session.execute(quote_update(§QUOTE).where(quote_func.lower(§QUOTE.§Q_STATUS).in_([§DRAFT, §SUBMITTED]), §QUOTE.{Q(s.ValidUntil)} < QuoteDate.today())\n"
              + $"                            .values(§Q_STATUS=§EXPIRED).execution_options(synchronize_session=False))\n    session.commit()\n    return {{\"expired\": result.rowcount}}";

        return Fill(n, $$""""
@router.post("§ROUTE/{id}/{{QuotePlan.AcceptRoute}}"{{writeDepends}})
def accept_quote(id: int, session: Session = Depends(get_session){{userParameter}}):
    """Turns a draft or submitted quote that has not expired into an order and its lines, in one transaction."""
    head = session.execute(select(§QUOTE).where(§QUOTE.§Q_KEY == id).execution_options(populate_existing=True)).scalars().first()
    if head is None:
        raise ApiError(404, "Not found.")
    if quote_word(head.§Q_STATUS) not in (§DRAFT, §SUBMITTED):
        raise quote_rule(§W_NOTOPEN)
{{partyGuard}}{{valid}}{{requestCheck}}    rows = quote_lines(session, id)
    if not rows:
        raise quote_rule(§W_NOLINES)
    # only a quote that is still open is taken, so two accepts make one order
    taken = session.execute(quote_update(§QUOTE).where(§QUOTE.§Q_KEY == id, quote_func.lower(§QUOTE.§Q_STATUS).in_([§DRAFT, §SUBMITTED]))
                            .values(§Q_STATUS=§ACCEPTED{{acceptedStamp}}).execution_options(synchronize_session=False)).rowcount
    if taken == 0:
        raise quote_rule(§W_NOTOPEN)
{{copyLoad.Replace("line[0] for line in rows", "line[0] for line in rows")}}    total = sum(quantity * price for _, quantity, price in rows)
    order = §ORDER({{orderValues}})
    session.add(order)
    session.flush()
    session.add_all([§ORDERLINE({{lineValues}}) for item, quantity, price in rows])
    session.flush()
{{linkOrder}}{{requestClose}}    session.commit()
    return {"quote": id, "order": order.§O_KEY, "status": §ACCEPTED}


@router.post("§ROUTE/{id}/{{QuotePlan.ReviseRoute}}", status_code=201{{writeDepends}})
def revise_quote(id: int, response: Response, session: Session = Depends(get_session){{userParameter}}):
    """Copies a quote that is not accepted or superseded into the next revision, a draft with the same lines, and retires the earlier one."""
    old = session.execute(select(§QUOTE).where(§QUOTE.§Q_KEY == id).execution_options(populate_existing=True)).scalars().first()
    if old is None:
        raise ApiError(404, "Not found.")
    if quote_frozen(quote_word(old.§Q_STATUS)):
        raise quote_rule(§W_NOTREVISABLE)
    lines = session.execute(select(§LINE).where(§LINE.§L_QUOTE == id).order_by(§LINE.§L_KEY).execution_options(populate_existing=True)).scalars().all()
    retired = session.execute(quote_update(§QUOTE).where(§QUOTE.§Q_KEY == id, quote_func.lower(§QUOTE.§Q_STATUS).notin_([§ACCEPTED, §SUPERSEDED]))
                              .values(§Q_STATUS=§SUPERSEDED).execution_options(synchronize_session=False)).rowcount
    if retired == 0:
        raise quote_rule(§W_NOTREVISABLE)
    following = §QUOTE(
{{headCopy}}{{previous}}        {{Q(s.Revision)}}=old.§Q_REVISION + 1,
        §Q_STATUS=§DRAFT,
    )
    session.add(following)
    session.flush()
    session.add_all([§LINE(§L_QUOTE=following.§Q_KEY{{lineCopy}}) for row in lines])
    session.commit()
    response.headers["Location"] = f"§ROUTE/{following.§Q_KEY}"
    return {"previous": id, "quote": following.§Q_KEY, "revision": following.§Q_REVISION}


@router.post("§ROUTE/{{QuotePlan.ExpireRoute}}"{{writeDepends}})
def expire_quotes(session: Session = Depends(get_session){{userParameter}}):
    """Marks every draft or submitted quote whose validity date has passed as expired; the answer is how many."""
{{expireBody}}


"""");
    }

    /// <summary> The compare route of the request for quotation (buyer side). </summary>
    public static string Compare(Names n, string readDepends, string userParameter)
    {
        var s = n.Shape;
        var r = s.Request!;
        string Q(ColumnModel c) => n.Quote.FieldOf(c).Name;
        string L(ColumnModel c) => n.Line.FieldOf(c).Name;
        string R(ColumnModel c) => n.Request!.FieldOf(c).Name;
        string RL(ColumnModel c) => n.RequestLine!.FieldOf(c).Name;
        string description = r.ItemDescription is null ? "None" : $"item_row.{n.Item.FieldOf(r.ItemDescription).Name}";
        string supplierName = s.PartyName is null ? "None" : $"party.{n.Party.FieldOf(s.PartyName).Name}";
        string valid = s.ValidUntil is null ? "None" : $"row.{Q(s.ValidUntil)}.isoformat() if row.{Q(s.ValidUntil)} is not None else None";
        string title = r.Title is null ? "None" : $"head.{R(r.Title)}";
        string text = $$""""
@router.get("§ROUTE/{id}/{{QuotePlan.CompareRoute}}"{{readDepends}})
def compare_quotations(id: int, session: Session = Depends(get_session){{userParameter}}):
    """The quotations of a request for quotation side by side: what each offers for each line, each total and the cheapest."""
    head = session.execute(select(§REQUESTCLASS).where(§REQUESTCLASS.{{R(r.Key)}} == id).execution_options(populate_existing=True)).scalars().first()
    if head is None:
        raise ApiError(404, "Not found.")
    wanted = session.execute(select(§REQUESTLINECLASS, §ITEMCLASS).join(§ITEMCLASS, §ITEMCLASS.{{n.Item.FieldOf(r.ItemKey).Name}} == §REQUESTLINECLASS.{{RL(r.LineItem)}})
                             .where(§REQUESTLINECLASS.{{RL(r.LineRequest)}} == id).order_by(§REQUESTLINECLASS.{{RL(r.LineKey)}})).all()
    offers = session.execute(select(§QUOTE, §PARTYCLASS).join(§PARTYCLASS, §PARTYCLASS.{{n.Party.FieldOf(s.PartyKey).Name}} == §QUOTE.§Q_PARTY)
                             .where(§QUOTE.{{Q(r.Link)}} == id, quote_func.lower(§QUOTE.§Q_STATUS).in_([§DRAFT, §SUBMITTED, §ACCEPTED])).order_by(§QUOTE.§Q_KEY).execution_options(populate_existing=True)).all()
    ids = [row.§Q_KEY for row, _ in offers]
    prices = {}
    for quote, line, price in session.execute(select(§LINE.§L_QUOTE, §LINE.{{L(s.LineRequest!)}}, §LINE.§L_PRICE).where(§LINE.§L_QUOTE.in_(ids))).all():
        prices[(quote, line)] = QuoteDecimal(str(price))
    quotations = []
    for row, party in offers:
        complete = len(wanted) > 0 and all((row.§Q_KEY, line.{{RL(r.LineKey)}}) in prices for line, _ in wanted)
        total = sum(QuoteDecimal(str(line.{{RL(r.LineQuantity)}})) * prices[(row.§Q_KEY, line.{{RL(r.LineKey)}})] for line, _ in wanted) if complete else None
        quotations.append({"quotation": row.§Q_KEY, "supplier": row.§Q_PARTY, "supplierName": {{supplierName}}, "revision": row.§Q_REVISION, "status": row.§Q_STATUS.strip(),
                           "validUntil": {{valid}}, "complete": complete, "total": None if total is None else float(total)})
    complete_ones = sorted((q for q in quotations if q["complete"]), key=lambda q: (q["total"], q["quotation"]))
    lines = []
    for line, item_row in wanted:
        priced = [{"quotation": row.§Q_KEY, "supplier": row.§Q_PARTY, "supplierName": {{supplierName}}, "price": float(prices[(row.§Q_KEY, line.{{RL(r.LineKey)}})]),
                   "total": float(prices[(row.§Q_KEY, line.{{RL(r.LineKey)}})] * QuoteDecimal(str(line.{{RL(r.LineQuantity)}})))}
                  for row, party in offers if (row.§Q_KEY, line.{{RL(r.LineKey)}}) in prices]
        cheapest = sorted(priced, key=lambda o: (o["price"], o["quotation"]))
        lines.append({"line": line.{{RL(r.LineKey)}}, "item": line.{{RL(r.LineItem)}}, "description": {{description}}, "quantity": float(line.{{RL(r.LineQuantity)}}), "offers": priced,
                      "cheapest": cheapest[0]["quotation"] if cheapest else None})
    return {"request": id, "status": head.{{R(r.Status)}}.strip(), "title": {{title}}, "lines": lines, "quotations": quotations, "best": complete_ones[0]["quotation"] if complete_ones else None}


"""";
        return Fill(n, text.Replace("§REQUESTCLASS", n.Request!.Class).Replace("§REQUESTLINECLASS", n.RequestLine!.Class).Replace("§ROUTE", n.Request.Route));
    }
}
