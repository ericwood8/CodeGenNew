namespace CodeGenNew.Core.OrderQuantity;

/// <summary> The C# (ASP.NET) of <c>OrderQuantityTables</c>: the shared <c>OrderRule</c> and, inside the line table's shape class, the check of a save and <c>GET order-rule</c>. </summary>
public static class OrderQuantityWriter
{
    /// <summary> Written once, ahead of the per-table classes. </summary>
    public static string Shared => TemplateText.FillAll(SharedText, ("§MIN", OrderQuantityWords.MinimumWord), ("§ONLY", OrderQuantityWords.OnlyMultipleWord), ("§ALSO", OrderQuantityWords.AlsoMultipleWord),
        ("§FORMAT", OrderQuantityWords.NumberFormat), ("§TYPE", OrderQuantityWords.RefusedType), ("§TITLE", OrderQuantityWords.RefusedTitle), ("§REFUSED", OrderQuantityWords.Refused));

    /// <summary> The members of <c>&lt;Table&gt;Shape</c>. </summary>
    public static string Code(OrderQuantityShape s, string contextType, Units.UnitLineShape? unitLine = null)
    {
        // IgnoreQueryFilters drops the tenant filter with the soft-delete one, so a tenant-owned product is read within the caller's tenant (an OData write is checked before the row is stamped)
        string sameTenant = s.ProductTenant is null ? "" : $" && p.{s.ProductTenant.CSharpName()} == context.CurrentTenantId";
        string quantity = s.Quantity.CSharpName(), link = s.Link.CSharpName();
        return TemplateText.FillAll(CodeText, ("§JUDGED", Judged(s, unitLine)), ("§CTX", contextType), ("§T", s.Line.TableName), ("§K", s.Key.CSharpName()), ("§QTY", quantity), ("§LINKTYPE", s.Link.CSharpBase()), ("§KT", s.Key.CSharpBase()), ("§LINK", link),
            ("§PRODUCT", s.Product.TableName), ("§PK", s.ProductKey.CSharpName()), ("§SAMETENANT", sameTenant),
            ("§MINIMUM", Value(s.Minimum)), ("§MULTIPLE", Value(s.Multiple)),
            ("§CTXPARAM", s.Prices is { } p1 ? $", {p1.Context.CSharpBase()}{(p1.Context.CSharpBase().EndsWith('?') ? "" : "?")} {p1.Query}" : ""),
            ("§CTXARG", s.Prices is { } p2 ? $", row.{p2.Context.CSharpName()}" : ""),
            ("§CTXSELECT", (s.Prices is { } p3 ? $", x.{p3.Context.CSharpName()}" : "") + (unitLine is null ? "" : $", x.{unitLine.Unit.CSharpName()}, x.{unitLine.Entered.CSharpName()}")),
            ("§CTXSAME", (s.Prices is { } p4 ? $" && stored.{p4.Context.CSharpName()} == row.{p4.Context.CSharpName()}" : "") + (unitLine is null ? "" : $" && stored.{unitLine.Unit.CSharpName()} == row.{unitLine.Unit.CSharpName()} && stored.{unitLine.Entered.CSharpName()} == row.{unitLine.Entered.CSharpName()}")),
            ("§FROMPRICE", s.Prices is null ? "" : PriceLines(s)),
            ("§VISIBLEPARAM", s.ProductOwner is null ? "" : ", int[]? visible = null"),
            ("§HIDDEN", s.ProductOwner is null ? "" : $"        if (visible is not null && !await context.Set<{s.Product.TableName}>().AsNoTracking().IgnoreQueryFilters().AnyAsync(p => p.{s.ProductKey.CSharpName()} == product && visible.Contains(p.{s.ProductOwner.CSharpName()})))\n            return OrderRule.Of(null, null);   // a product of another owner tells nothing\n"),
            ("§NOLINK", s.Link.IsNullable ? $"        if (row.{link} is not {{ }} product)\n            return null;\n" : $"        var product = row.{link};\n"));
    }

    /// <summary> What the rule judges: the quantity of the line, or the quantity in the unit when the line names a unit (<c>UnitLineTables</c>), so a multiple of 5 means 5 cases for a line in cases. </summary>
    public static string Judged(OrderQuantityShape s, Units.UnitLineShape? unitLine) => unitLine is null
        ? $"(decimal?)row.{s.Quantity.CSharpName()}"
        : $"row.{unitLine.Unit.CSharpName()} is not null && row.{unitLine.Entered.CSharpName()} is not null ? (decimal?)row.{unitLine.Entered.CSharpName()}.Value : (decimal?)row.{s.Quantity.CSharpName()}";

    private static string Value(ColumnModel? column) => column is null ? "(decimal?)null" : $"(decimal?)p.{column.CSharpName()}";

    private static string Value(ColumnModel? column, string row) => column is null ? "(decimal?)null" : $"(decimal?){row}.{column.CSharpName()}";

    // the rule of the price row in force comes before the product's own
    private static string PriceLines(OrderQuantityShape s)
    {
        var p = s.Prices!;
        var rows = p.Rows;
        string currency = p.Parent is null
            ? $"        string? asked = {p.Query};\n"
            : $"        string? asked = {p.Query} is null ? null : await context.Set<{p.Parent.TableName}>().AsNoTracking().Where(d => d.{p.ParentKey!.CSharpName()} == {p.Query}).Select(d => d.{p.Currency.CSharpName()}).FirstOrDefaultAsync();\n";
        string noGroup = rows.Group is null ? "" : $" && l.{rows.Group.CSharpName()} == null";
        string has = string.Join(" || ", new[] { p.Minimum, p.Multiple }.Where(c => c is { IsNullable: true }).Select(c => $"x.{c!.CSharpName()} != null"));
        if (new[] { p.Minimum, p.Multiple }.Any(c => c is { IsNullable: false }))
            has = "";
        return currency
            + "        if (product is not null && !string.IsNullOrWhiteSpace(asked))\n"
            + "        {\n"
            + "            string wanted = asked.Trim().ToUpperInvariant();\n"
            + "            var day = DateTime.Today;\n"
            + $"            var lists = context.Set<{rows.ListTable.TableName}>().AsNoTracking().Where(l => l.{rows.Currency.CSharpName()}.ToUpper() == wanted && l.{rows.ValidFrom.CSharpName()} <= day && (l.{rows.ValidTo.CSharpName()} == null || l.{rows.ValidTo.CSharpName()} >= day){noGroup}).Select(l => l.{rows.ListKey.CSharpName()});\n"
            + $"            var priced = await context.Set<{rows.Table.TableName}>().AsNoTracking().Where(x => x.{rows.Item.CSharpName()} == product && lists.Contains(x.{rows.List.CSharpName()}){(has.Length > 0 ? $" && ({has})" : "")}).ToListAsync();\n"
            + "            // of the rows that state a rule, the one with the smallest quantity break (ordered here, as SQLite holds a decimal as text)\n"
            + $"            if (priced.OrderBy(x => (decimal)x.{rows.MinQuantity.CSharpName()}).ThenBy(x => x.{rows.Key.CSharpName()}).FirstOrDefault() is {{ }} row)\n"
            + $"                return OrderRule.Of({Value(p.Minimum, "row")}, {Value(p.Multiple, "row")});\n"
            + "        }\n";
    }

    public const string SaveLines = "        if (await CheckOrderQuantityAsync(context, row, isNew) is { } quantityProblem)\n            return quantityProblem;\n";

    /// <summary> The map line; <c>§R</c> and <c>§AUTH</c> are filled by the caller. </summary>
    public static string MapLine(OrderQuantityShape s, string contextType)
    {
        string more = s.Prices is { } p ? $", [FromQuery(Name = \"{p.Query}\")] {p.Context.CSharpBase().TrimEnd('?')}? {p.Query}" : "";
        string pass = s.Prices is { } q ? $", {q.Query}" : "";
        if (s.ProductOwner is null)
            return $"        app.MapGet(\"§R/{OrderQuantityPlan.RuleRoute}\", async ([FromServices] {contextType} context, [FromQuery(Name = \"{OrderQuantityPlan.ProductQuery}\")] {s.Link.CSharpBase()}? product{more}) => Results.Ok(await OrderRuleOfAsync(context, product{pass})))§AUTH;\n";
        return $"        app.MapGet(\"§R/{OrderQuantityPlan.RuleRoute}\", async (HttpContext http, [FromServices] {contextType} context, [FromQuery(Name = \"{OrderQuantityPlan.ProductQuery}\")] {s.Link.CSharpBase()}? product{more}) =>\n"
            + "        {\n"
            + "            int[]? visible = (await http.RequestServices.GetRequiredService<IOwnerScope>().VisibleOwnersAsync(http.User, http.RequestAborted))?.ToArray();\n"
            + $"            return Results.Ok(await OrderRuleOfAsync(context, product{pass}, visible));\n"
            + "        })§AUTH;\n";
    }

    private const string SharedText = """"
/// <summary> The smallest quantity and the multiple a product is ordered in; <c>First</c> is the smallest quantity both allow and <c>Text</c> names the rule (empty when the product has none). </summary>
public sealed record OrderRule(decimal? Minimum, decimal? Multiple, decimal? First, string Text)
{
    public static OrderRule Of(decimal? minimum, decimal? multiple)
    {
        decimal? min = minimum > 0 ? minimum : null, step = multiple > 0 ? multiple : null;
        decimal? first = step is { } m ? Math.Ceiling(Math.Max(min ?? m, m) / m) * m : min;
        static string N(decimal value) => value.ToString("§FORMAT", System.Globalization.CultureInfo.InvariantCulture);
        string text = (min, step) switch
        {
            ({ } a, { } b) => "§MIN" + N(a) + "§ALSO" + N(b),
            ({ } a, null) => "§MIN" + N(a),
            (null, { } b) => "§ONLY" + N(b),
            _ => ""
        };
        return new OrderRule(min, step, first, text);
    }

    /// <summary> Whether the quantity is at least the minimum and a whole number of the multiple; nothing is rounded. </summary>
    public bool Allows(decimal? quantity) => quantity is not { } q || ((Minimum is not { } min || q >= min) && (Multiple is not { } step || q % step == 0));

    public IResult Refusal() => RowShapeProblems.Problem(400, "§TYPE", "§TITLE", "§REFUSED" + Text + ".");
}


"""";

    private const string CodeText = """
    /// <summary> The order rule of a product: no rule when the product is not given or not found. </summary>
    public static async Task<OrderRule> OrderRuleOfAsync(§CTX context, §LINKTYPE? product§CTXPARAM§VISIBLEPARAM)
    {
§HIDDEN§FROMPRICE        var found = await context.Set<§PRODUCT>().AsNoTracking().IgnoreQueryFilters().Where(p => p.§PK == product§SAMETENANT)
            .Select(p => new { Minimum = §MINIMUM, Multiple = §MULTIPLE }).FirstOrDefaultAsync();
        return OrderRule.Of(found?.Minimum, found?.Multiple);
    }

    /// <summary> A quantity the product's order rule does not allow is refused (400). A saved line whose product and quantity stay as they are is not judged again, so a changed rule does not block its other fields. </summary>
    public static async Task<IResult?> CheckOrderQuantityAsync(§CTX context, §T row, bool isNew)
    {
        if (!isNew && await context.Set<§T>().AsNoTracking().IgnoreQueryFilters().Where(x => x.§K == row.§K).Select(x => new { x.§LINK, x.§QTY§CTXSELECT }).FirstOrDefaultAsync() is { } stored
            && stored.§LINK == row.§LINK && stored.§QTY == row.§QTY§CTXSAME)
            return null;
§NOLINK        var rule = await OrderRuleOfAsync(context, product§CTXARG);
        return rule.Allows(§JUDGED) ? null : rule.Refusal();
    }

    /// <summary> A copy is a new line: a quantity the rule does not allow today is not copied. </summary>
    public static async Task<IResult?> CheckOrderCloneAsync(§CTX context, §KT id)
    {
        var source = await context.Set<§T>().AsNoTracking().FirstOrDefaultAsync(x => x.§K == id);
        return source is null ? null : await CheckOrderQuantityAsync(context, source, true);
    }


""";

    /// <summary> The rule for the rows a form of the parent saves with it (<c>EditableChildren</c>): <paramref name="s"/> is the line table, <c>parentLink</c> its key to the parent. </summary>
    public static string RowsCheck(OrderQuantityShape s, string contextType, string parentType, ColumnModel parentLink, Units.UnitLineShape? unitLine = null) => TemplateText.FillAll(RowsText,
        ("§JUDGED", Judged(s, unitLine)),
        ("§CTXSELECT", s.Prices is { } a ? $", x.{a.Context.CSharpName()}" : ""),
        // the child rows do not carry the parent's key yet
        ("§CTXSAME", s.Prices is { } b ? $" && x.{b.Context.CSharpName()} == {(b.Context.Name.EqualsIgnoreCase(parentLink.Name) ? "parentId" : "row." + b.Context.CSharpName())}" : ""),
        ("§CTXARG", s.Prices is { } c ? $", {(c.Context.Name.EqualsIgnoreCase(parentLink.Name) ? "parentId" : "row." + c.Context.CSharpName())}" : ""),
        ("§CTX", contextType), ("§T", s.Line.TableName), ("§K", s.Key.CSharpName()), ("§QTY", s.Quantity.CSharpName()), ("§LINK", s.Link.CSharpName()), ("§PARENTTYPE", parentType), ("§PARENT", parentLink.CSharpName()), ("§NAME", RowsCheckName(parentLink.Name)));

    public static string RowsCheckName(string parentColumn) => $"CheckOrderRowsBy{parentColumn}Async";

    private const string RowsText = """
    /// <summary> The same rule for the rows a form of the parent saves with it (EditableChildren): a new row, and a row whose product or quantity changes, is judged. </summary>
    public static async Task<IResult?> §NAME(DbContext context, §PARENTTYPE parentId, List<§T> rows)
    {
        var stored = await context.Set<§T>().AsNoTracking().Where(x => x.§PARENT == parentId).Select(x => new { x.§K, x.§LINK, x.§QTY§CTXSELECT }).ToListAsync();
        foreach (var row in rows)
        {
            if (stored.Any(x => x.§K == row.§K && x.§LINK == row.§LINK && x.§QTY == row.§QTY§CTXSAME))
                continue;
            var rule = await OrderRuleOfAsync((§CTX)context, row.§LINK§CTXARG);
            if (!rule.Allows(§JUDGED))
                return rule.Refusal();
        }
        return null;
    }


""";
}
