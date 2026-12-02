using System.Text;

namespace CodeGenNew.Core.Packing;

/// <summary> The C# of <c>PackingTables</c>. <see cref="Context"/> writes the rules once into the context file (the data project that the ASP.NET API and the WinUI3 app both use): a <c>&lt;Unit&gt;Packing</c> class with the walk up the
/// units, the checks of a unit and a content save, the roll-up, the check against the shipment and the packing list, and a <c>Packing</c> class that every save of the context runs on its changed rows. <see cref="UnitCode"/> and
/// <see cref="ContentCode"/> are the thin members of the API's <c>&lt;Table&gt;Shape</c> classes that turn those answers into problem details, and <see cref="MapLines"/> the three routes. Sums are added in memory as decimals,
/// so a SQLite database (which holds a decimal as text) answers as the others do. </summary>
public static class PackingWriter
{
    public const string UnitSaveLines = "        if (await CheckPackingUnitAsync(context, row, isNew) is { } packingProblem)\n            return packingProblem;\n";

    public const string ContentSaveLines = "        if (await CheckPackingContentAsync(context, row, isNew) is { } packingProblem)\n            return packingProblem;\n";

    public const string ItemSaveLines = "        if (await CheckPackingItemAsync(context, row, isNew) is { } packingProblem)\n            return packingProblem;\n";

    /// <summary> The check of a shipment item save, in the item table's <c>&lt;Table&gt;Shape</c> class. </summary>
    public static string ItemCode(PackingShape s, string contextType) => TemplateText.FillAll("""
    /// <summary> A shipment item cannot ship less than is already packed of it (400). </summary>
    public static async Task<IResult?> CheckPackingItemAsync(§CTX context, §I row, bool isNew) =>
        await §NAME.CheckItemAsync(context, row) is { } refused ? RowShapeProblems.Problem(400, refused.Type, refused.Title, refused.Detail) : null;


""", ("§CTX", contextType), ("§I", s.Shipped!.Shape.Item.TableName), ("§NAME", ClassOf(s)));

    public static string ClassOf(PackingShape s) => s.Unit.TableName + "Packing";

    public static string MapLines(PackingShape s, string contextType)
    {
        string key = s.Key.CSharpBase();
        string lines = $"        app.MapGet(\"§R/{{id}}/{PackingPlan.RollupRoute}\", ([FromServices] {contextType} context, {key} id) => PackingRollupAsync(context, id))§AUTH;\n";
        string unit = s.Shipment is null ? "" : $", [FromQuery(Name = \"shipment\")] {s.Shipment.CSharpBase()}? shipment";
        string pass = s.Shipment is null ? "null" : "shipment";
        lines += $"        app.MapGet(\"§R/{PackingPlan.ListRoute}\", ([FromServices] {contextType} context{unit}, [FromQuery(Name = \"unit\")] {key}? unit) => PackingListAsync(context, {pass}, unit))§AUTH;\n";
        if (s.Shipped is { } shipped)
            lines += $"        app.MapGet(\"§R/{PackingPlan.CheckRoute}\", ([FromServices] {contextType} context, [FromQuery(Name = \"shipment\")] {shipped.Shape.Key.CSharpBase()}? shipment) => PackingCheckAsync(context, shipment))§AUTH;\n";
        return lines;
    }

    /// <summary> The members of the unit's <c>&lt;Table&gt;Shape</c> class. </summary>
    public static string UnitCode(PackingShape s, string contextType)
    {
        string name = ClassOf(s), key = s.Key.CSharpBase();
        string check = s.Shipped is null ? "" : TemplateText.FillAll("""
    public static async Task<IResult> PackingCheckAsync(§CTX context, §SK? shipment) =>
        shipment is not { } id ? RowShapeProblems.Problem(400, "§W_INVALIDTYPE", "§W_INVALIDTITLE", "§W_NEEDSONLY") : Results.Ok(await §NAME.CheckAsync(context, id));

""", ("§CTX", contextType), ("§SK", s.Shipped.Shape.Key.CSharpBase()), ("§NAME", name), ("§W_INVALIDTYPE", PackingWords.InvalidType), ("§W_INVALIDTITLE", PackingWords.InvalidTitle), ("§W_NEEDSONLY", PackingWords.NeedsShipmentOnly));
        return TemplateText.FillAll("""
    /// <summary> A unit that holds hazardous goods, directly or in a unit inside it, cannot be marked not for hazardous goods or moved into a unit that is (400). </summary>
    public static async Task<IResult?> CheckPackingUnitAsync(§CTX context, §U row, bool isNew) =>
        await §NAME.CheckUnitAsync(context, row, isNew) is { } refused ? RowShapeProblems.Problem(400, refused.Type, refused.Title, refused.Detail) : null;

    /// <summary> What a unit holds with everything inside it: the weight, the volume, the counts, whether anything is hazardous and the storage temperatures all the goods allow. </summary>
    public static async Task<IResult> PackingRollupAsync(§CTX context, §KT id) =>
        await §NAME.RollupAsync(context, id) is { } rolled ? Results.Ok(rolled) : RowShapeProblems.Problem(404, "§W_INVALIDTYPE", "§W_INVALIDTITLE", "§W_MISSING");

    /// <summary> A page to print: the units of a shipment (or the unit and what is inside it), each with its seal and weight and what it holds. </summary>
    public static async Task<IResult> PackingListAsync(§CTX context, §SHIPTYPE? shipment§UNITPARAM)
    {
        var page = await §NAME.ListAsync(context, shipment, unit);
        return page is null ? RowShapeProblems.Problem(400, "§W_INVALIDTYPE", "§W_INVALIDTITLE", "§W_NEEDS") : Results.Content(page, "text/html; charset=utf-8");
    }

§CHECK
""", ("§CTX", contextType), ("§U", s.Unit.TableName), ("§NAME", name), ("§KT", key), ("§SHIPTYPE", s.Shipment?.CSharpBase() ?? "int"), ("§UNITPARAM", $", {key}? unit"), ("§CHECK", check),
            ("§W_INVALIDTYPE", PackingWords.InvalidType), ("§W_INVALIDTITLE", PackingWords.InvalidTitle), ("§W_NEEDS", PackingWords.NeedsShipment), ("§W_MISSING", PackingWords.UnitMissing));
    }

    /// <summary> The check of a content save, in the content table's <c>&lt;Table&gt;Shape</c> class. </summary>
    public static string ContentCode(PackingShape s, string contextType) => TemplateText.FillAll("""
    /// <summary> A hazardous item is refused in a unit marked not for hazardous goods (or inside one), and the quantity packed of a shipment item is never more than the shipment ships (400). </summary>
    public static async Task<IResult?> CheckPackingContentAsync(§CTX context, §C row, bool isNew) =>
        await §NAME.CheckContentAsync(context, row) is { } refused ? RowShapeProblems.Problem(400, refused.Type, refused.Title, refused.Detail) : null;


""", ("§CTX", contextType), ("§C", s.Content.TableName), ("§NAME", ClassOf(s)));

    /// <summary> The rules, written once into the context file. </summary>
    public static string Context(IEnumerable<PackingShape> shapes, string contextType)
    {
        var list = shapes.ToList();
        if (list.Count == 0)
            return "";
        var o = new StringBuilder();
        o.Append("""

/// <summary> A write that the rules of PackingTables refuse. </summary>
public sealed class PackingRuleException(string type, string title, string message) : Exception(message)
{
    public string Type { get; } = type;

    public string Title { get; } = title;
}

/// <summary> What a refused packing write says: the problem type and title and the sentence. </summary>
public sealed record PackRefusal(string Type, string Title, string Detail);

""");
        foreach (var s in list)
            o.Append(Rules(s, contextType));
        o.Append($$"""
/// <summary> PackingTables: every save runs the packing rules on the units and the contents it changes, before anything is written; a refused save leaves nothing tracked. </summary>
public static class Packing
{
    public static async Task CheckAsync({{contextType}} context, CancellationToken cancellationToken)
    {
        try
        {

""");
        foreach (var s in list)
        {
            o.Append($$"""
            foreach (var entry in context.ChangeTracker.Entries<{{s.Unit.TableName}}>().Where(e => e.State is EntityState.Added or EntityState.Modified).ToList())
                if (await {{ClassOf(s)}}.CheckUnitAsync(context, entry.Entity, entry.State == EntityState.Added) is { } refusedUnit)
                    throw new PackingRuleException(refusedUnit.Type, refusedUnit.Title, refusedUnit.Detail);
            foreach (var entry in context.ChangeTracker.Entries<{{s.Content.TableName}}>().Where(e => e.State is EntityState.Added or EntityState.Modified).ToList())
                if (await {{ClassOf(s)}}.CheckContentAsync(context, entry.Entity) is { } refusedContent)
                    throw new PackingRuleException(refusedContent.Type, refusedContent.Title, refusedContent.Detail);
""");
            if (s.Shipped is { } shipped)
                o.Append($$"""
            foreach (var entry in context.ChangeTracker.Entries<{{shipped.Shape.Item.TableName}}>().Where(e => e.State == EntityState.Modified).ToList())
                if (await {{ClassOf(s)}}.CheckItemAsync(context, entry.Entity) is { } refusedItem)
                    throw new PackingRuleException(refusedItem.Type, refusedItem.Title, refusedItem.Detail);

""");
            o.Append("\n");
        }
        o.Append("""
        }
        catch (PackingRuleException)
        {
            context.ChangeTracker.Clear();
            throw;
        }
    }

""");
        o.Append($"    public static void Check({contextType} context) => CheckAsync(context, default).GetAwaiter().GetResult();\n}}\n");
        return o.ToString();
    }

    private static string Rules(PackingShape s, string contextType)
    {
        string unit = s.Unit.TableName, content = s.Content.TableName, key = s.Key.CSharpName(), keyType = s.Key.CSharpBase(), parent = s.Parent.CSharpName();
        string contentUnit = s.ContentUnit.CSharpName(), quantity = s.Quantity.CSharpName();
        string Opt(ColumnModel? c, string cast = "") => c is null ? "null" : $"{cast}x.{c.CSharpName()}";
        string forbidsX = s.Flag is null ? "false" : s.Forbids ? $"x.{s.Flag.CSharpName()}" : $"!x.{s.Flag.CSharpName()}";
        string forbidsRow = s.Flag is null ? "false" : s.Forbids ? $"row.{s.Flag.CSharpName()}" : $"!row.{s.Flag.CSharpName()}";
        string volume = s.HasVolume ? $"(decimal?)x.{s.Length!.CSharpName()}, (decimal?)x.{s.Width!.CSharpName()}, (decimal?)x.{s.Height!.CSharpName()}" : "null, null, null";
        string hazard = s.Hazardous is null ? "false" : $"c.{s.Hazardous.CSharpName()}";
        string temps = s.TempMin is null || s.TempMax is null ? "null, null" : $"(decimal?)c.{s.TempMin.CSharpName()}, (decimal?)c.{s.TempMax.CSharpName()}";
        string shipmentOfUnit = s.Shipment is null ? "null" : $"x.{s.Shipment.CSharpName()}";
        string shipmentType = s.Shipment?.CSharpBase() ?? "int";
        string itemOf = s.ShipmentItem is { } link ? $"(long?)c.{link.CSharpName()}" : "null";
        bool hazards = s.Flag is not null && s.Hazardous is not null;
        string text = TemplateText.FillAll(RulesText, ("§CTX", contextType), ("§U", unit), ("§C", content), ("§K", key), ("§KT", keyType), ("§P", parent), ("§CU", contentUnit), ("§Q", quantity),
            ("§NAME", ClassOf(s)), ("§FORBIDSX", forbidsX), ("§CODE", Opt(s.Code)), ("§TYPE", Opt(s.UnitType)), ("§SEAL", Opt(s.Seal)), ("§WEIGHT", Opt(s.Weight, "(decimal?)")), ("§VOLUME", volume),
            ("§SHIPMENTOF", shipmentOfUnit), ("§DIVISOR", s.DimensionDivisor.ToString(System.Globalization.CultureInfo.InvariantCulture) + "m"), ("§HAZARD", hazard), ("§TEMPS", temps),
            ("§SHIPTYPE", shipmentType), ("§ITEMOF", itemOf),
            ("§FORBIDS_FUNCTION", hazards ? ForbidsFunction : ""), ("§HAZARD_UNIT", hazards ? HazardUnit(s, forbidsRow) : "        return null;\n"), ("§HAZARD_CONTENT", hazards ? HazardContent(s) : ""),
            ("§OVER_CONTENT", OverContent(s)), ("§ROOTS", Roots(s)), ("§LABELS", Labels(s)), ("§CHECK", s.Shipped is null ? "" : CheckFunction(s, contextType)), ("§SHIPMENT_FUNCTIONS", ShipmentFunctions(s, contextType)),
            ("§W_HAZARDTYPE", PackingWords.HazardType), ("§W_HAZARDTITLE", PackingWords.HazardTitle), ("§W_LIST", PackingWords.Untitled));
        return text;
    }

    private const string ForbidsFunction = """
    /// <summary> Whether the unit, or a unit it sits inside, is marked not for hazardous goods. </summary>
    public static async Task<bool> ForbidsAsync(§CTX context, §KT? unit)
    {
        for (int step = 0; unit is { } id && step < 1000; step++)
        {
            var found = await context.Set<§U>().AsNoTracking().Where(x => x.§K == id).Select(x => new { Forbids = §FORBIDSX, x.§P }).FirstOrDefaultAsync();
            if (found is null)
                return false;
            if (found.Forbids)
                return true;
            unit = found.§P;
        }
        return false;
    }

""";

    private static string HazardUnit(PackingShape s, string forbidsRow) => TemplateText.FillAll("""
        if (isNew)
            return null;
        if (!(§FORBIDSROW) && !await ForbidsAsync(context, row.§P))
            return null;
        // the unit and everything inside it: a hazardous item among them breaks the rule of the unit it would now sit in
        var inside = new List<§KT> { row.§K };
        var level = new List<§KT> { row.§K };
        for (int step = 0; step < 1000 && level.Count > 0; step++)
        {
            level = await context.Set<§U>().AsNoTracking().Where(x => x.§P != null && level.Contains(x.§P.Value)).Select(x => x.§K).ToListAsync();
            level = level.Where(id => !inside.Contains(id)).ToList();
            inside.AddRange(level);
        }
        return await context.Set<§C>().AsNoTracking().AnyAsync(c => inside.Contains(c.§CU) && c.§HAZ)
            ? new PackRefusal("§W_HAZARDTYPE", "§W_HAZARDTITLE", "§W_HAZARDINSIDE")
            : null;

""", ("§FORBIDSROW", forbidsRow), ("§P", s.Parent.CSharpName()), ("§KT", s.Key.CSharpBase()), ("§K", s.Key.CSharpName()), ("§U", s.Unit.TableName), ("§C", s.Content.TableName),
        ("§CU", s.ContentUnit.CSharpName()), ("§HAZ", s.Hazardous!.CSharpName()), ("§W_HAZARDTYPE", PackingWords.HazardType), ("§W_HAZARDTITLE", PackingWords.HazardTitle), ("§W_HAZARDINSIDE", PackingWords.HazardInside));

    private static string HazardContent(PackingShape s) => $$"""
        if (row.{{s.Hazardous!.CSharpName()}} && await ForbidsAsync(context, row.{{s.ContentUnit.CSharpName()}}))
            return new PackRefusal("{{PackingWords.HazardType}}", "{{PackingWords.HazardTitle}}", "{{PackingWords.Hazard}}");

""";

    private static string OverContent(PackingShape s)
    {
        if (s.Shipped is not { } shipped || s.ShipmentItem is not { } link)
            return "";
        var shape = shipped.Shape;
        string linkName = link.CSharpName(), key = s.ContentKey.CSharpName(), quantity = s.Quantity.CSharpName();
        string wrong = "";
        if (s.Shipment is { } unitShipment)
            wrong = $$"""
        if (await ShipmentOfUnitAsync(context, row.{{s.ContentUnit.CSharpName()}}) is { } unitSide
            && await context.Set<{{shape.Item.TableName}}>().AsNoTracking().Where(x => x.{{shape.ItemKey.CSharpName()}} == shipmentItem).Select(x => (long?)x.{{shape.ItemShipment.CSharpName()}}).FirstOrDefaultAsync() is { } itemSide
            && itemSide != Convert.ToInt64(unitSide))
            return new PackRefusal("{{PackingWords.WrongShipmentType}}", "{{PackingWords.WrongShipmentTitle}}", "{{PackingWords.WrongShipment}}");

""";
        string guard = link.IsNullable ? $"        if (row.{linkName} is not {{ }} shipmentItem)\n            return null;\n" : $"        var shipmentItem = row.{linkName};\n";
        return $$"""
{{guard}}{{wrong}}        var limit = await context.Set<{{shape.Item.TableName}}>().AsNoTracking().Where(x => x.{{shape.ItemKey.CSharpName()}} == shipmentItem).Select(x => (long?)x.{{shape.Quantity.CSharpName()}}).FirstOrDefaultAsync();
        if (limit is { } shipped)
        {
            var others = await context.Set<{{s.Content.TableName}}>().AsNoTracking().Where(x => x.{{linkName}} == shipmentItem && x.{{key}} != row.{{key}}).Select(x => (long)x.{{quantity}}).ToListAsync();
            if (others.Sum() + (long)row.{{quantity}} > shipped)
                return new PackRefusal("{{PackingWords.OverType}}", "{{PackingWords.OverTitle}}", "{{PackingWords.Over}}");
        }

""";
    }

    private static string Roots(PackingShape s)
    {
        if (s.Shipment is null)
            return "return new List<" + s.Key.CSharpBase() + ">();";
        return TemplateText.FillAll("""
var of = await context.Set<§U>().AsNoTracking().Where(x => x.§SH == shipment).Select(x => new { x.§K, x.§P }).ToListAsync();
        var keys = of.Select(x => x.§K).ToHashSet();
        return of.Where(x => x.§P is not { } up || !keys.Contains(up)).Select(x => x.§K).ToList();
""", ("§U", s.Unit.TableName), ("§SH", s.Shipment.CSharpName()), ("§K", s.Key.CSharpName()), ("§P", s.Parent.CSharpName()));
    }

    private static string Labels(PackingShape s)
    {
        if (s.Shipped is not { } shipped)
            return "return new Dictionary<long, string>();";
        var shape = shipped.Shape;
        string describe = shape.Description is null ? "\"shipment item #\" + x.Key" : "texts.TryGetValue(x.Line, out var text) ? text : \"shipment item #\" + x.Key";
        string texts = shape.Description is null ? "var texts = new Dictionary<" + shape.ItemLine.CSharpBase() + ", string>();" : TemplateText.FillAll("""
var texts = (await context.Set<§L>().AsNoTracking().Where(l => lines.Contains(l.§LK)).Select(l => new { l.§LK, Text = l.§D }).ToListAsync()).ToDictionary(l => l.§LK, l => l.Text ?? "");
""", ("§L", shape.Line.TableName), ("§LK", shape.LineKey.CSharpName()), ("§D", shape.Description.CSharpName()));
        return TemplateText.FillAll("""
var ids = rows.Where(r => r.Item is not null).Select(r => r.Item!.Value).Distinct().ToList();
        var items = await context.Set<§I>().AsNoTracking().Where(x => ids.Contains((long)x.§IK)).Select(x => new { Key = (long)x.§IK, Line = x.§IL }).ToListAsync();
        var lines = items.Select(x => x.Line).ToList();
        §TEXTS
        return items.ToDictionary(x => x.Key, x => §DESCRIBE);
""", ("§I", shape.Item.TableName), ("§IK", shape.ItemKey.CSharpName()), ("§IL", shape.ItemLine.CSharpName()), ("§TEXTS", texts), ("§DESCRIBE", describe));
    }

    private static string ShipmentFunctions(PackingShape s, string contextType)
    {
        if (s.Shipped is not { } shipped || s.ShipmentItem is not { } link)
            return "";
        var shape = shipped.Shape;
        string unitPart = s.Shipment is null ? "" : TemplateText.FillAll("""
    /// <summary> The shipment of a unit: its own, else that of the nearest unit above it that has one. </summary>
    public static async Task<§SHT?> ShipmentOfUnitAsync(§CTX context, §KT? unit)
    {
        for (int step = 0; unit is { } id && step < 1000; step++)
        {
            var found = await context.Set<§U>().AsNoTracking().Where(x => x.§K == id).Select(x => new { x.§SH, x.§P }).FirstOrDefaultAsync();
            if (found is null)
                return null;
            if (found.§SH is { } shipment)
                return shipment;
            unit = found.§P;
        }
        return null;
    }


""", ("§SHT", s.Shipment.CSharpBase()), ("§CTX", contextType), ("§KT", s.Key.CSharpBase()), ("§U", s.Unit.TableName), ("§K", s.Key.CSharpName()), ("§SH", s.Shipment.CSharpName()), ("§P", s.Parent.CSharpName()));
        string linkCompare = link.IsNullable ? $"x.{link.CSharpName()} == row.{shape.ItemKey.CSharpName()}" : $"x.{link.CSharpName()} == row.{shape.ItemKey.CSharpName()}";
        string itemPart = TemplateText.FillAll("""
    /// <summary> A shipment item cannot ship less than is already packed of it. </summary>
    public static async Task<PackRefusal?> CheckItemAsync(§CTX context, §I row)
    {
        var packed = await context.Set<§C>().AsNoTracking().Where(x => §SAME).Select(x => (long)x.§Q).ToListAsync();
        return packed.Sum() > (long)row.§SQ ? new PackRefusal("§BT", "§BTITLE", "§BTEXT") : null;
    }


""", ("§I", shape.Item.TableName), ("§C", s.Content.TableName), ("§SAME", linkCompare), ("§Q", s.Quantity.CSharpName()), ("§SQ", shape.Quantity.CSharpName()),
            ("§BT", PackingWords.BelowType), ("§BTITLE", PackingWords.BelowTitle), ("§BTEXT", PackingWords.Below), ("§CTX", contextType));
        return (s.Shipment is null ? "" : unitPart) + itemPart;
    }

    private static string CheckFunction(PackingShape s, string contextType)
    {
        var shape = s.Shipped!.Shape;
        string link = s.ShipmentItem!.CSharpName();
        return TemplateText.FillAll("""
    /// <summary> What each item of a shipment ships against what the units hold of it: the shipped quantity, the packed quantity and the difference; the shipment is complete when every item is packed in full. </summary>
    public static async Task<PackCheck> CheckAsync(§CTX context, §SK shipment)
    {
        var items = await context.Set<§I>().AsNoTracking().Where(x => x.§IS == shipment).Select(x => new { Item = x.§IK, Shipped = (long)x.§SQ }).ToListAsync();
        var ids = items.Select(x => x.Item).ToList();
        var packed = await context.Set<§C>().AsNoTracking().Where(c => §HAS).Select(c => new { Item = c.§L§VALUE, Quantity = (long)c.§Q }).ToListAsync();
        var rows = items.Select(x =>
        {
            long held = packed.Where(p => p.Item.Equals(x.Item)).Sum(p => p.Quantity);
            return new PackCheckItem(x.Item, x.Shipped, held, x.Shipped - held, held == x.Shipped ? "packed" : held < x.Shipped ? "short" : "over");
        }).ToList();
        return new PackCheck(shipment, rows.All(r => r.Status == "packed"), rows);
    }

    public sealed record PackCheckItem(§IKT Item, long Shipped, long Packed, long Difference, string Status);

    public sealed record PackCheck(§SK Shipment, bool Complete, List<PackCheckItem> Items);

""", ("§CTX", contextType), ("§SK", shape.Key.CSharpBase()), ("§I", shape.Item.TableName), ("§IS", shape.ItemShipment.CSharpName()), ("§IK", shape.ItemKey.CSharpName()), ("§IKT", shape.ItemKey.CSharpBase()),
            ("§SQ", shape.Quantity.CSharpName()), ("§C", s.Content.TableName), ("§L", link), ("§Q", s.Quantity.CSharpName()),
            ("§HAS", s.ShipmentItem!.IsNullable ? $"c.{link} != null && ids.Contains(c.{link}.Value)" : $"ids.Contains(c.{link})"), ("§VALUE", s.ShipmentItem!.IsNullable ? "!.Value" : ""));
    }

    private const string RulesText = """
/// <summary> The rules of PackingTables for §U and §C (the same text serves the API and the desktop app). </summary>
public static class §NAME
{
§FORBIDS_FUNCTION    /// <summary> A unit that holds hazardous goods, directly or in a unit inside it, cannot be marked not for hazardous goods or moved into a unit that is. </summary>
    public static async Task<PackRefusal?> CheckUnitAsync(§CTX context, §U row, bool isNew)
    {
§HAZARD_UNIT    }

    /// <summary> A hazardous item is refused in a unit marked not for hazardous goods (or inside one), and the quantity packed of a shipment item is never more than the shipment ships. </summary>
    public static async Task<PackRefusal?> CheckContentAsync(§CTX context, §C row)
    {
§HAZARD_CONTENT§OVER_CONTENT        return null;
    }

§SHIPMENT_FUNCTIONS    /// <summary> One unit of the packing: what it is, what it weighs, how big it is and where it sits. </summary>
    public sealed record PackNode(§KT Key, §KT? Parent, string? Code, string? Type, string? Seal, decimal? Weight, decimal? Length, decimal? Width, decimal? Height, §SHIPTYPE? Shipment);

    public sealed record PackContent(§KT Unit, long Quantity, bool Hazardous, decimal? TempMin, decimal? TempMax, long? Item);

    // the unit and every unit inside it, level by level
    public static async Task<List<PackNode>> TreeAsync(§CTX context, List<§KT> roots)
    {
        var all = new List<PackNode>();
        var level = roots;
        for (int step = 0; step < 1000 && level.Count > 0; step++)
        {
            var found = await context.Set<§U>().AsNoTracking().Where(x => level.Contains(x.§K))
                .Select(x => new PackNode(x.§K, x.§P, §CODE, §TYPE, §SEAL, §WEIGHT, §VOLUME, §SHIPMENTOF)).ToListAsync();
            all.AddRange(found);
            var known = all.Select(n => n.Key).ToHashSet();
            level = await context.Set<§U>().AsNoTracking().Where(x => x.§P != null && level.Contains(x.§P.Value)).Select(x => x.§K).ToListAsync();
            level = level.Where(id => !known.Contains(id)).ToList();
        }
        return all;
    }

    public static async Task<List<PackContent>> ContentsAsync(§CTX context, List<§KT> units) =>
        await context.Set<§C>().AsNoTracking().Where(c => units.Contains(c.§CU))
            .Select(c => new PackContent(c.§CU, (long)c.§Q, §HAZARD, §TEMPS, §ITEMOF)).ToListAsync();

    private static decimal? Volume(PackNode n) => n.Length is { } l && n.Width is { } w && n.Height is { } h ? l * w * h / §DIVISOR : null;

    /// <summary> What a unit holds with everything inside it. </summary>
    public sealed record PackRollup(§KT Unit, string? Code, decimal Weight, decimal OwnWeight, decimal? Volume, decimal ContainedVolume, bool Fits, int Units, int Rows, long Quantity, bool Hazardous,
        decimal? TemperatureMin, decimal? TemperatureMax, bool TemperatureClash);

    /// <summary> The weight (its own and that of every unit inside), the volume of the unit and what the units directly inside it take up, how many units and rows and what quantity, whether anything is hazardous and the storage
    /// temperatures all the goods allow together (the highest minimum and the lowest maximum, and whether they clash); null when the unit does not exist. </summary>
    public static async Task<PackRollup?> RollupAsync(§CTX context, §KT id)
    {
        var nodes = await TreeAsync(context, [id]);
        if (nodes.Count == 0)
            return null;
        var rows = await ContentsAsync(context, nodes.Select(n => n.Key).ToList());
        var root = nodes.First(n => n.Key.Equals(id));
        decimal weight = nodes.Sum(n => n.Weight ?? 0m);
        decimal? volume = Volume(root);
        decimal contained = nodes.Where(n => n.Parent is { } p && p.Equals(id)).Sum(n => Volume(n) ?? 0m);
        decimal? low = rows.Where(r => r.TempMin is not null).Select(r => r.TempMin).DefaultIfEmpty(null).Max();
        decimal? high = rows.Where(r => r.TempMax is not null).Select(r => r.TempMax).DefaultIfEmpty(null).Min();
        return new PackRollup(id, root.Code, weight, root.Weight ?? 0m, volume, contained, volume is not { } v || contained <= v, nodes.Count, rows.Count, rows.Sum(r => r.Quantity), rows.Any(r => r.Hazardous),
            low, high, low is { } a && high is { } b && a > b);
    }

    private static string Text(object? value) => System.Net.WebUtility.HtmlEncode(Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? "");

    private static async Task<List<§KT>> RootsAsync(§CTX context, §SHIPTYPE shipment)
    {
        §ROOTS
    }

    private static async Task<Dictionary<long, string>> LabelsAsync(§CTX context, List<PackContent> rows)
    {
        §LABELS
    }

    /// <summary> A page to print: the units of a shipment (or one unit and what is inside it), each with its seal and weight and what it holds; null when neither is given. </summary>
    public static async Task<string?> ListAsync(§CTX context, §SHIPTYPE? shipment, §KT? unit)
    {
        List<§KT> roots;
        if (unit is { } one)
            roots = [one];
        else if (shipment is { } ship)
            roots = await RootsAsync(context, ship);
        else
            return null;
        var nodes = await TreeAsync(context, roots);
        var rows = await ContentsAsync(context, nodes.Select(n => n.Key).ToList());
        var labels = await LabelsAsync(context, rows);
        var html = new System.Text.StringBuilder("<!doctype html><html><head><meta charset=\"utf-8\"><title>§W_LIST</title>"
            + "<style>body{font-family:sans-serif;margin:24px}ul{list-style:none;padding-left:22px}li{margin:4px 0}.u{font-weight:bold}.h{color:#b00020}</style></head><body><h1>§W_LIST</h1>");
        void Write(§KT key, HashSet<§KT> seen)
        {
            if (!seen.Add(key) || nodes.FirstOrDefault(n => n.Key.Equals(key)) is not { } n)
                return;
            html.Append("<li><span class=\"u\">").Append(Text(n.Code ?? ("#" + key))).Append("</span>");
            if (n.Type is not null) html.Append(' ').Append(Text(n.Type));
            if (n.Seal is not null && n.Seal.Length > 0) html.Append(", seal ").Append(Text(n.Seal));
            if (n.Weight is { } w) html.Append(", ").Append(Text(w)).Append(" kg");
            var held = rows.Where(r => r.Unit.Equals(key)).ToList();
            var children = nodes.Where(c => c.Parent is { } p && p.Equals(key)).ToList();
            if (held.Count > 0 || children.Count > 0)
            {
                html.Append("<ul>");
                foreach (var r in held)
                    html.Append("<li>").Append(Text(r.Quantity)).Append(" × ").Append(Text(r.Item is { } item && labels.TryGetValue(item, out var label) ? label : "item")).Append(r.Hazardous ? " <span class=\"h\">(hazardous)</span>" : "").Append("</li>");
                foreach (var c in children)
                    Write(c.Key, seen);
                html.Append("</ul>");
            }
            html.Append("</li>");
        }
        html.Append("<ul>");
        var written = new HashSet<§KT>();
        foreach (var root in roots)
            Write(root, written);
        html.Append("</ul></body></html>");
        return html.ToString();
    }

§CHECK}

""";
}
