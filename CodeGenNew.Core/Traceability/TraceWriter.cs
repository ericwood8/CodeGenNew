using System.Text;

namespace CodeGenNew.Core.Traceability;

/// <summary> The C# of <c>LotTables</c> and <c>IdentifierTables</c>. <see cref="Context"/> writes the rules once into the context file (the data project that the ASP.NET API and the WinUI3 app both use): a
/// <c>&lt;Lot&gt;Trace</c> class with the trace of a lot, the pick of lots by best-before date and the check of a serial, an <c>&lt;Identifier&gt;Lookup</c> class with the lookup and the check of an identifier, and a
/// <c>Tracing</c> class that every save of the context runs on its changed rows. <see cref="LotCode"/> and <see cref="IdentifierCode"/> are the thin members of the API's <c>&lt;Table&gt;Shape</c> classes that turn those answers
/// into problem details, and the map lines the routes. </summary>
public static class TraceWriter
{
    /// <summary> Whether the DbContext of the database holds the rules that refuse a save with a <see cref="TraceRuleException"/> (a serial, an identifier, a relation, a unit pack level or a line in a unit). </summary>
    public static bool Refuses(DatabaseModel database, ProjectSettings project) =>
        TracePlan.All(database, project).Any(l => l.Serial is not null)
        || database.Tables.Any(t => TracePlan.ForIdentifier(t, project, database) is not null || ClassifyPlan.ForRelation(t, project, database) is not null)
        || Units.UnitPlan.All(database, project).Any()
        || Units.UnitPlan.AllLines(database, project).Any();

    public static string LotClass(LotShape s) => s.Lot.TableName + "Trace";

    public static string IdentifierClass(IdentifierShape s) => s.Table.TableName + "Lookup";

    public static string LotMapLines(LotShape s, string contextType)
    {
        string key = s.Key.CSharpBase(), item = s.Item.CSharpBase();
        return $"        app.MapGet(\"§R/{{id}}/{TracePlan.TraceRoute}\", ([FromServices] {contextType} context, {key} id) => TraceLotAsync(context, id))§AUTH;\n"
            + $"        app.MapGet(\"§R/{TracePlan.PickRoute}\", ([FromServices] {contextType} context, [FromQuery(Name = \"item\")] {item}? item, [FromQuery(Name = \"quantity\")] long? quantity) => PickLotsAsync(context, item, quantity))§AUTH;\n";
    }

    public static string IdentifierMapLines(string contextType) =>
        $"        app.MapGet(\"§R/{TracePlan.LookupRoute}\", ([FromServices] {contextType} context, [FromQuery(Name = \"value\")] string? value, [FromQuery(Name = \"scheme\")] string? scheme) => LookupIdentifierAsync(context, value, scheme))§AUTH;\n";

    /// <summary> The members of the lot table's <c>&lt;Table&gt;Shape</c> class. </summary>
    public static string LotCode(LotShape s, string contextType) => TemplateText.FillAll("""
    /// <summary> Every ledger line that moved the lot and every serial of it, with what is on hand (the trace of a recall). </summary>
    public static async Task<IResult> TraceLotAsync(§CTX context, §KT id) =>
        await §NAME.TraceAsync(context, id) is { } found ? Results.Ok(found) : RowShapeProblems.Problem(404, "§W_TYPE", "§W_TITLE", "§W_NOLOT");

    /// <summary> The lots to take a quantity of an item from: the first to expire first, none that has expired or is empty. </summary>
    public static async Task<IResult> PickLotsAsync(§CTX context, §IT? item, long? quantity) =>
        item is not { } wanted || quantity is not > 0 ? RowShapeProblems.Problem(400, "§W_TYPE", "§W_TITLE", "§W_NEEDS") : Results.Ok(await §NAME.PickAsync(context, wanted, quantity.Value, DateOnly.FromDateTime(DateTime.Now)));


""", ("§CTX", contextType), ("§KT", s.Key.CSharpBase()), ("§IT", s.Item.CSharpBase()), ("§NAME", LotClass(s)), ("§W_TYPE", TraceWords.InvalidType), ("§W_TITLE", TraceWords.InvalidTitle),
        ("§W_NOLOT", TraceWords.NoLot), ("§W_NEEDS", TraceWords.NeedsPick));

    /// <summary> The members of the identifier table's <c>&lt;Table&gt;Shape</c> class. </summary>
    public static string IdentifierCode(IdentifierShape s, string contextType) => TemplateText.FillAll("""
    /// <summary> The item that has an identifier, by its value and, when it is known, its scheme. </summary>
    public static async Task<IResult> LookupIdentifierAsync(§CTX context, string? value, string? scheme) =>
        string.IsNullOrWhiteSpace(value) ? RowShapeProblems.Problem(400, "§W_TYPE", "§W_TITLE", "§W_NEEDS")
            : await §NAME.LookupAsync(context, value, string.IsNullOrWhiteSpace(scheme) ? null : scheme.Trim()) is { } found ? Results.Ok(found) : RowShapeProblems.Problem(404, "§W_TYPE", "§W_TITLE", "§W_NONE");


""", ("§CTX", contextType), ("§NAME", IdentifierClass(s)), ("§W_TYPE", TraceWords.InvalidType), ("§W_TITLE", TraceWords.InvalidTitle), ("§W_NEEDS", TraceWords.NeedsLookup), ("§W_NONE", TraceWords.NoIdentifier));

    /// <summary> The rules, written once into the context file. </summary>
    public static string Context(IReadOnlyList<LotShape> lots, IReadOnlyList<IdentifierShape> identifiers, IReadOnlyList<RelationShape> relations, IReadOnlyList<ClassifyShape> classifies, string contextType, IReadOnlyList<Units.UnitShape>? units = null, IReadOnlyList<Units.UnitLineShape>? unitLines = null)
    {
        var o = new StringBuilder();
        o.Append("""

/// <summary> A write that the rules of LotTables or IdentifierTables refuse. </summary>
public sealed class TraceRuleException(int status, string type, string title, string message) : Exception(message)
{
    public int Status { get; } = status;

    public string Type { get; } = type;

    public string Title { get; } = title;
}

/// <summary> What a refused lot or identifier write says: the status, the problem type and title and the sentence. </summary>
public sealed record TraceRefusal(int Status, string Type, string Title, string Detail);

""");
        foreach (var s in lots)
            o.Append(LotRules(s, contextType));
        foreach (var s in identifiers)
            o.Append(IdentifierRules(s, contextType));
        foreach (var s in relations)
            o.Append(ClassifyWriter.Relation(s, contextType));
        foreach (var s in unitLines ?? [])
            o.Append(Units.UnitWriter.Line(s, contextType));
        foreach (var s in units ?? [])
            o.Append(Units.UnitWriter.Rules(s, contextType));
        foreach (var s in classifies)
            o.Append(ClassifyWriter.Classified(s, contextType));
        o.Append($$"""
/// <summary> LotTables and IdentifierTables: every save runs the rules on the serials and identifiers it changes, before anything is written; a refused save leaves nothing tracked. </summary>
public static class Tracing
{
    public static async Task CheckAsync({{contextType}} context, CancellationToken cancellationToken)
    {
        try
        {

""");
        foreach (var s in unitLines ?? [])
            o.Append($$"""
            foreach (var entry in context.ChangeTracker.Entries<{{s.Table.TableName}}>().Where(e => e.State is EntityState.Added or EntityState.Modified).ToList())
                if (await {{Units.UnitWriter.LineClass(s)}}.ApplyAsync(context, entry.Entity) is { } refusedLine)
                    throw new TraceRuleException(refusedLine.Status, refusedLine.Type, refusedLine.Title, refusedLine.Detail);

""");
        foreach (var s in lots.Where(l => l.Serial is not null))
            o.Append($$"""
            foreach (var entry in context.ChangeTracker.Entries<{{s.Serial!.Table.TableName}}>().Where(e => e.State is EntityState.Added or EntityState.Modified).ToList())
                if (await {{LotClass(s)}}.CheckSerialAsync(context, entry.Entity) is { } refusedSerial)
                    throw new TraceRuleException(refusedSerial.Status, refusedSerial.Type, refusedSerial.Title, refusedSerial.Detail);

""");
        foreach (var s in identifiers)
            o.Append($$"""
            foreach (var entry in context.ChangeTracker.Entries<{{s.Table.TableName}}>().Where(e => e.State is EntityState.Added or EntityState.Modified).ToList())
                if (await {{IdentifierClass(s)}}.CheckAsync(context, entry.Entity) is { } refusedIdentifier)
                    throw new TraceRuleException(refusedIdentifier.Status, refusedIdentifier.Type, refusedIdentifier.Title, refusedIdentifier.Detail);

""");
        foreach (var s in relations)
            o.Append($$"""
            foreach (var entry in context.ChangeTracker.Entries<{{s.Table.TableName}}>().Where(e => e.State is EntityState.Added or EntityState.Modified).ToList())
                if (await {{ClassifyWriter.RulesClass(s)}}.CheckAsync(context, entry.Entity) is { } refusedRelation)
                    throw new TraceRuleException(refusedRelation.Status, refusedRelation.Type, refusedRelation.Title, refusedRelation.Detail);

""");
        foreach (var s in units ?? [])
            o.Append($$"""
            foreach (var entry in context.ChangeTracker.Entries<{{s.Table.TableName}}>().Where(e => e.State is EntityState.Added or EntityState.Modified).ToList())
                if (await {{Units.UnitWriter.UnitsClass(s)}}.CheckAsync(context, entry.Entity) is { } refusedUnit)
                    throw new TraceRuleException(refusedUnit.Status, refusedUnit.Type, refusedUnit.Title, refusedUnit.Detail);

""");
        o.Append("""
        }
        catch (TraceRuleException)
        {
            context.ChangeTracker.Clear();
            throw;
        }
    }

""");
        o.Append($"    public static void Check({contextType} context) => CheckAsync(context, default).GetAwaiter().GetResult();\n}}\n");
        return o.ToString();
    }

    private static string IdentifierRules(IdentifierShape s, string contextType) => TemplateText.FillAll("""
/// <summary> The rules of IdentifierTables for §T (the same text serves the API and the desktop app). </summary>
public static class §NAME
{
    public sealed record IdentifierAnswer(long Identifier, long Item, string Scheme, string Value, int Matches, string Summary);

    /// <summary> The row that holds a value (of a scheme, when it is given), with how many rows match; null when none does. </summary>
    public static async Task<IdentifierAnswer?> LookupAsync(§CTX context, string value, string? scheme)
    {
        value = value.Trim();
        var rows = await context.Set<§T>().AsNoTracking().Where(x => x.§V == value && (scheme == null || x.§S == scheme)).OrderBy(x => x.§K)
            .Select(x => new { Id = (long)x.§K, Item = (long)x.§IC, Scheme = x.§S, Value = x.§V }).ToListAsync();
        if (rows.Count == 0)
            return null;
        var first = rows[0];
        string more = rows.Count > 1 ? $" ({rows.Count} rows match, the first is shown)" : "";
        return new IdentifierAnswer(first.Id, first.Item, first.Scheme, first.Value, rows.Count, $"{first.Scheme} {first.Value} belongs to item {first.Item}{more}");
    }

    /// <summary> A scheme and a value belong to one row. </summary>
    public static async Task<TraceRefusal?> CheckAsync(§CTX context, §T row)
    {
        var scheme = row.§S;
        var value = row.§V;
        bool taken = await context.Set<§T>().AsNoTracking().AnyAsync(x => x.§S == scheme && x.§V == value && x.§K != row.§K);
        return taken ? new TraceRefusal(409, "§W_TYPE", "§W_TITLE", "§W_TEXT") : null;
    }
}

""", ("§CTX", contextType), ("§NAME", IdentifierClass(s)), ("§T", s.Table.TableName), ("§K", s.Key.CSharpName()), ("§IC", s.Item.CSharpName()), ("§S", s.Scheme.CSharpName()), ("§V", s.Value.CSharpName()),
        ("§W_TYPE", TraceWords.TakenType), ("§W_TITLE", TraceWords.TakenTitle), ("§W_TEXT", TraceWords.Taken));

    private static string LotRules(LotShape s, string contextType)
    {
        string onHand = string.Join(", ", TracePlan.OnHandKinds.Select(k => "\"" + k + "\""));
        string best = s.BestBefore is null ? "(object?)null" : $"(object?)x.{s.BestBefore.CSharpName()}";
        var ledgers = new StringBuilder();
        var pickLedgers = new StringBuilder();
        foreach (var l in s.Ledgers)
        {
            string at = l.Stamp is null ? "(object?)null" : $"(object?)x.{l.Stamp.CSharpName()}";
            string reference = l.Reference is null ? "(string?)null" : $"x.{l.Reference.CSharpName()}";
            ledgers.Append($$"""
        lines.AddRange((await context.Set<{{l.Table.TableName}}>().AsNoTracking().Where(x => x.{{l.Lot.CSharpName()}} == id)
            .Select(x => new { Id = (long)x.{{l.Key.CSharpName()}}, Kind = x.{{l.Kind.CSharpName()}}, Quantity = (long)x.{{l.Quantity.CSharpName()}}, At = {{at}}, Reference = {{reference}} }).ToListAsync())
            .Select(x => new TraceLine("{{l.Table.TableName}}", x.Id, x.Kind, x.Quantity, Day(x.At), x.Reference)));

""");
            pickLedgers.Append($$"""
        moved.AddRange((await context.Set<{{l.Table.TableName}}>().AsNoTracking().Where(x => x.{{l.Item.CSharpName()}} == item && Kinds.Contains(x.{{l.Kind.CSharpName()}}))
            .Select(x => new { Lot = (long?)x.{{l.Lot.CSharpName()}}, Quantity = (long)x.{{l.Quantity.CSharpName()}} }).ToListAsync()).Where(x => x.Lot is not null).Select(x => (x.Lot!.Value, x.Quantity)));

""");
        }
        string serials = "var serials = new List<TraceSerial>();";
        string serialCheck = "";
        if (s.Serial is { } serial)
        {
            string status = serial.Status is null ? "(string?)null" : $"x.{serial.Status.CSharpName()}";
            string sale = serial.SaleLine is null ? "(long?)null" : $"(long?)x.{serial.SaleLine.CSharpName()}";
            serials = $$"""
var serials = (await context.Set<{{serial.Table.TableName}}>().AsNoTracking().Where(x => x.{{serial.Lot.CSharpName()}} == id).OrderBy(x => x.{{serial.Key.CSharpName()}})
            .Select(x => new { Id = (long)x.{{serial.Key.CSharpName()}}, Serial = x.{{serial.Serial.CSharpName()}}, Status = {{status}}, Sale = {{sale}} }).ToListAsync())
            .Select(x => new TraceSerial(x.Id, x.Serial, x.Status, x.Sale)).ToList();
""";
            string lotOf = serial.Lot.IsNullable ? $"row.{serial.Lot.CSharpName()} is not {{ }} lotId" : $"false";
            string lotRead = serial.Lot.IsNullable ? "" : $"        var lotId = row.{serial.Lot.CSharpName()};\n";
            string guard = serial.Lot.IsNullable ? $"        if ({lotOf})\n            return null;\n" : lotRead;
            serialCheck = $$"""
    /// <summary> A serial that names a lot names a lot of its own item (400). </summary>
    public static async Task<TraceRefusal?> CheckSerialAsync({{contextType}} context, {{serial.Table.TableName}} row)
    {
{{guard}}        var itemOf = row.{{serial.Item.CSharpName()}};
        bool fits = await context.Set<{{s.Lot.TableName}}>().AsNoTracking().AnyAsync(x => x.{{s.Key.CSharpName()}} == lotId && x.{{s.Item.CSharpName()}} == itemOf);
        return fits ? null : new TraceRefusal(400, "{{TraceWords.WrongLotType}}", "{{TraceWords.WrongLotTitle}}", "{{TraceWords.WrongLot}}");
    }


""";
        }
        return TemplateText.FillAll(LotText, ("§CTX", contextType), ("§NAME", LotClass(s)), ("§L", s.Lot.TableName), ("§K", s.Key.CSharpName()), ("§KT", s.Key.CSharpBase()), ("§IC", s.Item.CSharpName()),
            ("§IT", s.Item.CSharpBase()), ("§NUM", s.Number.CSharpName()), ("§BEST", best), ("§KINDS", onHand), ("§LEDGERS", ledgers.ToString()), ("§PICKLEDGERS", pickLedgers.ToString()),
            ("§SERIALS", serials), ("§SERIALCHECK", serialCheck), ("§W_UNKNOWN", TraceWords.UnknownLot));
    }

    private const string LotText = """
/// <summary> The rules of LotTables for §L (the same text serves the API and the desktop app): the trace of a lot, the pick of lots by best-before date and the check of a serial. </summary>
public static class §NAME
{
    public sealed record TraceLine(string Ledger, long Id, string Kind, long Quantity, string? At, string? Reference);

    public sealed record TraceSerial(long Id, string Serial, string? Status, long? SaleLine);

    public sealed record TraceAnswer(long Lot, string LotNumber, long Item, string? BestBefore, bool Expired, long OnHand, int Moved, int Serials, int Sold, List<TraceLine> Lines, List<TraceSerial> SerialRows, string Summary);

    public sealed record TraceTake(long Lot, string LotNumber, string? BestBefore, long OnHand, long Take);

    public sealed record PickAnswer(long Item, long Quantity, bool Enough, long Short, List<TraceTake> Lots, string Summary);

    private static string? Day(object? value) => value switch
    {
        null => null,
        DateOnly day => day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
        DateTime stamp => stamp.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
        _ => Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture),
    };

    private static bool Past(object? value, DateOnly today) => value switch
    {
        DateOnly day => day < today,
        DateTime stamp => DateOnly.FromDateTime(stamp) < today,
        _ => false,
    };

    private static readonly string[] Kinds = [§KINDS];

    /// <summary> Every ledger line that moved the lot, every serial of it and what is on hand; null when the lot does not exist. </summary>
    public static async Task<TraceAnswer?> TraceAsync(§CTX context, §KT id)
    {
        var lot = await context.Set<§L>().AsNoTracking().Where(x => x.§K == id).Select(x => new { Number = x.§NUM, Item = (long)x.§IC, Best = §BEST }).FirstOrDefaultAsync();
        if (lot is null)
            return null;
        var lines = new List<TraceLine>();
§LEDGERS        lines = lines.OrderBy(x => x.At, StringComparer.Ordinal).ThenBy(x => x.Id).ToList();
        §SERIALS
        long onHand = lines.Where(x => Kinds.Contains(x.Kind)).Sum(x => x.Quantity);
        int sold = serials.Count(x => x.SaleLine is not null || x.Status == "sold");
        bool expired = Past(lot.Best, DateOnly.FromDateTime(DateTime.Now));
        string? best = Day(lot.Best);
        string date = best is null ? "" : expired ? $", expired {best}" : $", best before {best}";
        string summary = $"Lot {lot.Number} of item {lot.Item}: {onHand} on hand, {lines.Count} ledger line(s), {serials.Count} serial(s) ({sold} sold){date}";
        return new TraceAnswer(id, lot.Number, lot.Item, best, expired, onHand, lines.Count, serials.Count, sold, lines, serials, summary);
    }

    /// <summary> The lots to take a quantity of an item from: the first to expire first, none that has expired or holds nothing. </summary>
    public static async Task<PickAnswer> PickAsync(§CTX context, §IT item, long quantity, DateOnly today)
    {
        var lots = await context.Set<§L>().AsNoTracking().Where(x => x.§IC == item).Select(x => new { Id = x.§K, Number = x.§NUM, Best = §BEST }).ToListAsync();
        var moved = new List<(long Lot, long Quantity)>();
§PICKLEDGERS        var held = moved.GroupBy(x => x.Lot).ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));
        long left = quantity;
        var take = new List<TraceTake>();
        foreach (var lot in lots.Where(x => !Past(x.Best, today)).OrderBy(x => x.Best is null).ThenBy(x => Day(x.Best), StringComparer.Ordinal).ThenBy(x => x.Id))
        {
            long onHand = held.TryGetValue(Convert.ToInt64(lot.Id), out long found) ? found : 0;
            if (onHand <= 0 || left <= 0)
                continue;
            long taken = Math.Min(onHand, left);
            take.Add(new TraceTake(Convert.ToInt64(lot.Id), lot.Number, Day(lot.Best), onHand, taken));
            left -= taken;
        }
        string list = take.Count == 0 ? "no lot has stock" : string.Join(", ", take.Select(x => $"{x.Take} from lot {x.LotNumber}" + (x.BestBefore is null ? "" : $" (best before {x.BestBefore})")));
        string summary = $"Item {item}: {(left == 0 ? "take " + list : $"short by {left}, " + list)}";
        return new PickAnswer(Convert.ToInt64(item), quantity, left == 0, left, take, summary);
    }

§SERIALCHECK}

""";
}
