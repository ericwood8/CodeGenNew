using CodeGenNew.Core.Traceability;

namespace CodeGenNew.Core.Units;

/// <summary> The C# of <c>UnitTables</c>: a <c>&lt;Table&gt;Units</c> class in the context file (the API and the WinUI3 app share it) with the check of a pack level row and the conversion, and the route member of the table's
/// <c>&lt;Table&gt;Shape</c> class. The refusals are <see cref="TraceRefusal"/>, the words <see cref="UnitWords"/>. </summary>
public static class UnitWriter
{
    public static string UnitsClass(UnitShape s) => s.Table.TableName + "Units";

    public static string MapLines(UnitShape s, string contextType) =>
        $"        app.MapGet(\"§R/{UnitPlan.ConvertRoute}\", ([FromServices] {contextType} context, [FromQuery(Name = \"item\")] {s.Item.CSharpBase()}? item, [FromQuery(Name = \"from\")] string? fromUnit, [FromQuery(Name = \"to\")] string? toUnit, [FromQuery(Name = \"quantity\")] decimal? quantity) => ConvertUnitsAsync(context, item, fromUnit, toUnit, quantity))§AUTH;\n";

    /// <summary> The member of the table's <c>&lt;Table&gt;Shape</c> class. </summary>
    public static string Code(UnitShape s, string contextType) => TemplateText.FillAll("""
    /// <summary> A quantity of an item in one of its units, in another of its units. </summary>
    public static async Task<IResult> ConvertUnitsAsync(§CTX context, §IT? item, string? fromUnit, string? toUnit, decimal? quantity)
    {
        if (item is null || string.IsNullOrWhiteSpace(fromUnit) || string.IsNullOrWhiteSpace(toUnit) || quantity is null)
            return RowShapeProblems.Problem(400, "§W_TYPE", "§W_TITLE", "§W_NEEDS");
        var (answer, refusal) = await §NAME.ConvertAsync(context, item.Value, fromUnit, toUnit, quantity.Value);
        return refusal is null ? Results.Ok(answer) : RowShapeProblems.Problem(refusal.Status, refusal.Type, refusal.Title, refusal.Detail);
    }


""", ("§CTX", contextType), ("§IT", s.Item.CSharpBase()), ("§NAME", UnitsClass(s)), ("§W_TYPE", UnitWords.InvalidType), ("§W_TITLE", UnitWords.InvalidTitle), ("§W_NEEDS", UnitWords.NeedsConvert));

    public static string Rules(UnitShape s, string contextType)
    {
        string baseQuantity = s.Base is null ? "" : TemplateText.FillAll("""
        if (row.§B && quantity != 1)
            return new TraceRefusal(400, "§W_BQTYPE", "§W_BQTITLE", "§W_BQ");
""", ("§B", s.Base.CSharpName()), ("§W_BQTYPE", UnitWords.BaseQuantityType), ("§W_BQTITLE", UnitWords.BaseQuantityTitle), ("§W_BQ", UnitWords.BaseQuantity)) + "\n";
        string baseTaken = s.Base is null ? "" : TemplateText.FillAll("""
        if (row.§B && await context.Set<§T>().AsNoTracking().AnyAsync(x => x.§ITEM == row.§ITEM && x.§B && x.§K != row.§K))
            return new TraceRefusal(409, "§W_BTTYPE", "§W_BTTITLE", "§W_BT");
""", ("§B", s.Base.CSharpName()), ("§T", s.Table.TableName), ("§ITEM", s.Item.CSharpName()), ("§K", s.Key.CSharpName()), ("§W_BTTYPE", UnitWords.BaseTakenType), ("§W_BTTITLE", UnitWords.BaseTakenTitle), ("§W_BT", UnitWords.BaseTaken)) + "\n";
        string fraction = s.Fractions is null ? "" : TemplateText.FillAll("""
        bool? fractions = await context.Set<§I>().AsNoTracking().Where(x => x.§IK == item).Select(x => (bool?)x.§F).FirstOrDefaultAsync();
        if (fractions == false && result != decimal.Truncate(result))
            return (null, new TraceRefusal(400, "§W_FTYPE", "§W_FTITLE", "§W_F"));
""", ("§I", s.ItemTable.TableName), ("§IK", s.ItemKey.CSharpName()), ("§F", s.Fractions.CSharpName()), ("§W_FTYPE", UnitWords.FractionType), ("§W_FTITLE", UnitWords.FractionTitle), ("§W_F", UnitWords.Fraction)) + "\n";
        string identifier = s.Identifier is null ? "" : TemplateText.FillAll(" || await context.Set<§IT>().AsNoTracking().AnyAsync(x => x.§IV == gtin && x.§II != row.§ITEM)",
            ("§IT", s.Identifier.Table.TableName), ("§IV", s.Identifier.Value.CSharpName()), ("§II", s.Identifier.Item.CSharpName()), ("§ITEM", s.Item.CSharpName()));
        string gtinCheck = s.Gtin is null ? "" : TemplateText.FillAll("""
        if (!string.IsNullOrWhiteSpace(row.§G) && row.§G.Trim() is var gtin && (await context.Set<§T>().AsNoTracking().AnyAsync(x => x.§G == gtin && x.§ITEM != row.§ITEM)§IDENT))
            return new TraceRefusal(409, "§W_GTYPE", "§W_GTITLE", "§W_G");

""", ("§G", s.Gtin.CSharpName()), ("§T", s.Table.TableName), ("§ITEM", s.Item.CSharpName()), ("§IDENT", identifier), ("§W_GTYPE", UnitWords.GtinType), ("§W_GTITLE", UnitWords.GtinTitle), ("§W_G", UnitWords.Gtin));
        string price = s.Price is null ? "        decimal? basePrice = null;\n" : TemplateText.FillAll("""
        decimal? basePrice = await context.Set<§I>().AsNoTracking().Where(x => x.§IK == item).Select(x => (decimal?)x.§P).FirstOrDefaultAsync();

""", ("§I", s.ItemTable.TableName), ("§IK", s.ItemKey.CSharpName()), ("§P", s.Price.CSharpName()));
        return TemplateText.FillAll("""
/// <summary> The rules of UnitTables for §T (the same text serves the API and the desktop app): what a unit holds, one row for an item and a unit, one base unit, and the conversion between the units of an item. </summary>
public static class §NAME
{
    public sealed record ConvertAnswer(long Item, string From, string To, decimal Quantity, decimal Result, decimal? FromPrice, decimal? ToPrice, string Summary);

    /// <summary> A unit holds more than zero of the base unit, the base unit holds exactly 1, an item has a unit once and one base unit. </summary>
    public static async Task<TraceRefusal?> CheckAsync(§CTX context, §T row)
    {
        decimal quantity = (decimal)row.§Q;
        if (quantity <= 0)
            return new TraceRefusal(400, "§W_QTYPE", "§W_QTITLE", "§W_Q");
§BASEQUANTITY        if (await context.Set<§T>().AsNoTracking().AnyAsync(x => x.§ITEM == row.§ITEM && x.§UNIT == row.§UNIT && x.§K != row.§K))
            return new TraceRefusal(409, "§W_TTYPE", "§W_TTITLE", "§W_T");
§BASETAKEN§GTINCHECK        return null;
    }

    /// <summary> What a quantity of an item in one unit is in another unit: the quantity of the base unit it holds, divided by what the other unit holds. </summary>
    public static async Task<(ConvertAnswer? Answer, TraceRefusal? Refusal)> ConvertAsync(§CTX context, §IT item, string fromUnit, string toUnit, decimal quantity)
    {
        string wantedFrom = fromUnit.Trim().ToLower(), wantedTo = toUnit.Trim().ToLower();
        var found = await (from p in context.Set<§T>().AsNoTracking()
                           join u in context.Set<§U>().AsNoTracking() on p.§UNIT equals u.§UK
                           where p.§ITEM == item && (u.§UC.ToLower() == wantedFrom || u.§UC.ToLower() == wantedTo)
                           select new { Code = u.§UC, Held = (decimal)p.§Q }).ToListAsync();
        var source = found.FirstOrDefault(x => x.Code.ToLower() == wantedFrom);
        var target = found.FirstOrDefault(x => x.Code.ToLower() == wantedTo);
        if (source is null || target is null || target.Held <= 0)
            return (null, new TraceRefusal(404, "§W_UTYPE", "§W_UTITLE", "§W_U"));
        decimal result = quantity * source.Held / target.Held;
§FRACTION§PRICE        string Show(decimal value) => value.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);
        return (new ConvertAnswer(Convert.ToInt64(item), source.Code, target.Code, quantity, result, basePrice is null ? null : Math.Round(basePrice.Value * source.Held, 4), basePrice is null ? null : Math.Round(basePrice.Value * target.Held, 4), $"{Show(quantity)} {source.Code} = {Show(result)} {target.Code}"), null);
    }
}

""", ("§CTX", contextType), ("§NAME", UnitsClass(s)), ("§T", s.Table.TableName), ("§Q", s.Quantity.CSharpName()), ("§ITEM", s.Item.CSharpName()), ("§UNIT", s.Unit.CSharpName()), ("§K", s.Key.CSharpName()),
            ("§IT", s.Item.CSharpBase()), ("§U", s.UnitTable.TableName), ("§UK", s.UnitKey.CSharpName()), ("§UC", s.UnitCode.CSharpName()), ("§GTINCHECK", gtinCheck), ("§PRICE", price), ("§BASEQUANTITY", baseQuantity), ("§BASETAKEN", baseTaken), ("§FRACTION", fraction),
            ("§W_QTYPE", UnitWords.QuantityType), ("§W_QTITLE", UnitWords.QuantityTitle), ("§W_Q", UnitWords.Quantity), ("§W_TTYPE", UnitWords.TakenType), ("§W_TTITLE", UnitWords.TakenTitle), ("§W_T", UnitWords.Taken),
            ("§W_UTYPE", UnitWords.UnknownType), ("§W_UTITLE", UnitWords.UnknownTitle), ("§W_U", UnitWords.Unknown));
    }

    public static string LineClass(UnitLineShape s) => s.Table.TableName + "UnitLine";

    /// <summary> The lines of the API's save of a line table: the quantity in the unit becomes the quantity of the base unit before the order quantity rules read it. </summary>
    public static string LineSaveLines(UnitLineShape s) =>
        $"        if (await {LineClass(s)}.ApplyAsync(context, row) is {{ }} unitLineProblem)\n            return RowShapeProblems.Problem(unitLineProblem.Status, unitLineProblem.Type, unitLineProblem.Title, unitLineProblem.Detail);\n";

    /// <summary> How the line reaches its item: its own key, or the keys of the lines it points at (a shipment item reaches the item through its order line). </summary>
    private static (string Declaration, string Expression) ItemOf(UnitLineShape s)
    {
        if (s.Via is not { Count: > 0 } via)
            return ("", "row." + s.Item.CSharpName());
        string code = $"        var key0 = row.{via[0].Fk.CSharpName()};\n";
        for (int i = 0; i < via.Count; i++)
        {
            string next = i == via.Count - 1 ? s.Item.CSharpName() : via[i + 1].Fk.CSharpName();
            code += $"        long? key{i + 1} = await context.Set<{via[i].Target.TableName}>().AsNoTracking().Where(x => x.{via[i].TargetKey.CSharpName()} == key{i}).Select(x => (long?)x.{next}).FirstOrDefaultAsync();\n"
                + $"        if (key{i + 1} is null)\n            return new TraceRefusal(400, \"{UnitWords.UnknownType}\", \"{UnitWords.UnknownTitle}\", \"{UnitWords.Unknown}\");\n";
        }
        return (code, $"key{via.Count}.Value");
    }

    public static string Line(UnitLineShape s, string contextType)
    {
        var p = s.Pack;
        var (itemDecl, itemExpr) = ItemOf(s);
        string fractions = p.Fractions is null ? "        bool? fractions = null;\n" : TemplateText.FillAll("""
        bool? fractions = await context.Set<§I>().AsNoTracking().Where(x => x.§IK == §ITEMEXPR).Select(x => (bool?)x.§F).FirstOrDefaultAsync();

""", ("§I", p.ItemTable.TableName), ("§IK", p.ItemKey.CSharpName()), ("§ITEMEXPR", itemExpr), ("§F", p.Fractions.CSharpName()));
        return TemplateText.FillAll("""
/// <summary> The rules of UnitLineTables for §T (the same text serves the API and the desktop app): a line that names a unit and the quantity in it stores the quantity of the base unit. </summary>
public static class §NAME
{
    public static async Task<TraceRefusal?> ApplyAsync(§CTX context, §T row)
    {
        if (row.§UNIT is null)
        {
§CLEAR            return null;
        }
        if (row.§ENTERED is null)
            return new TraceRefusal(400, "§W_LTYPE", "§W_LTITLE", "§W_L");
        decimal entered = (decimal)row.§ENTERED.Value;
§ITEMDECL
        decimal? held = await context.Set<§P>().AsNoTracking().Where(x => x.§PITEM == §ITEMEXPR && x.§PUNIT == row.§UNIT.Value).Select(x => (decimal?)x.§PQ).FirstOrDefaultAsync();
        if (held is null || held <= 0)
            return new TraceRefusal(400, "§W_UTYPE", "§W_UTITLE", "§W_U");
        decimal stored = entered * held.Value;
§FRACTIONS        if (stored != decimal.Truncate(stored) && !(§FRACTIONAL && fractions != false))
            return new TraceRefusal(400, "§W_FTYPE", "§W_FTITLE", "§W_F");
        row.§Q = (§QT)stored;
§SETPRICE        return null;
    }
}

""", ("§CTX", contextType), ("§NAME", LineClass(s)), ("§T", s.Table.TableName), ("§UNIT", s.Unit.CSharpName()), ("§ENTERED", s.Entered.CSharpName()), ("§ITEMDECL", itemDecl), ("§ITEMEXPR", itemExpr), ("§P", p.Table.TableName),
            ("§CLEAR", s.PerUnit is null ? "" : $"            row.{s.PerUnit.CSharpName()} = null;\n"),
            ("§SETPRICE", s.PerUnit is null || s.Price is null ? "" : $"        row.{s.PerUnit.CSharpName()} = ({s.PerUnit.CSharpBase().TrimEnd('?')})Math.Round((decimal)row.{s.Price.CSharpName()} * held.Value, 4);\n"),
            ("§PITEM", p.Item.CSharpName()), ("§PUNIT", p.Unit.CSharpName()), ("§PQ", p.Quantity.CSharpName()), ("§FRACTIONS", fractions), ("§FRACTIONAL", s.Quantity.IsFractionalColumn ? "true" : "false"), ("§Q", s.Quantity.CSharpName()),
            ("§QT", s.Quantity.CSharpBase()), ("§W_LTYPE", UnitWords.LineType), ("§W_LTITLE", UnitWords.LineTitle), ("§W_L", UnitWords.Line), ("§W_UTYPE", UnitWords.UnknownType), ("§W_UTITLE", UnitWords.UnknownTitle),
            ("§W_U", UnitWords.Unknown), ("§W_FTYPE", UnitWords.FractionType), ("§W_FTITLE", UnitWords.FractionTitle), ("§W_F", UnitWords.Fraction));
    }
}
