using CodeGenNew.Core.Rate;

namespace CodeGenNew.Core.Traceability;

/// <summary> The bar of a lot list (<c>LotTables</c>): <c>Trace lot</c> (every ledger line and serial that moved a lot, and what is on hand) and <c>Pick lots</c> (the lots to take a quantity of an item from, the first to expire
/// first), and the bar of an identifier list (<c>IdentifierTables</c>): <c>Find item</c> by a value and, when it is known, its scheme. Each answer is one sentence that the API writes (<c>summary</c>) and the screen shows. The web
/// front ends and Uno call the table's routes; WinUI3 calls the same <c>&lt;Lot&gt;Trace</c> and <c>&lt;Identifier&gt;Lookup</c> classes of its own context that the API calls. </summary>
public static class TraceScreens
{
    public const string ResultLabel = "Lots";
    public const string TraceCaption = "Trace lot";
    public const string PickCaption = "Pick lots";
    public const string FindCaption = "Find item";
    public const string LotDesktopCaption = "Lots";
    public const string IdentifierDesktopCaption = "Find item";
    public const string NeedsLot = "Give the lot number.";
    public const string NeedsPick = "Give the item and a quantity above zero.";
    public const string NeedsValue = "Give the identifier value.";
    public const string NoLot = "There is no such lot.";
    public const string NoIdentifier = "No item has that identifier.";
    public const string ItemsCaption = "Find items";
    public const string NeedsCode = "Give the commodity code.";
    public const string NoCode = "No category has that code.";
    public const string ConvertCaption = "Convert";
    public const string ConvertDesktopCaption = "Convert units";
    public const string NeedsConvert = "Give the item, the two units and a quantity.";
    public const string NoConvert = "That conversion is not possible for the item: check the units, and a whole number for an item not sold in fractions.";

    /// <summary> The table seen as the lot list or the identifier list: exactly one of the two is set. </summary>
    public sealed record Box(LotShape? Lot, IdentifierShape? Identifier, ClassifyShape? Category = null, Units.UnitShape? Unit = null);

    private sealed record Field(string State, string Hint, string Label, bool Required);

    private sealed record Step(string Id, string Caption, string Method, Field[] Fields, string Needs, string Missing);

    public static Box? Of(TableModel table, ProjectSettings project)
    {
        if (RatePlan.Remembered(project) is not { } database)
            return null;
        if (TracePlan.IsLot(table.TableName, project) && TracePlan.ForLot(table, project, database) is { } lot)
            return new Box(lot, null);
        if (TracePlan.IsIdentifier(table.TableName, project) && TracePlan.ForIdentifier(table, project, database) is { } identifier)
            return new Box(null, identifier);
        if (ClassifyPlan.ForCategory(table, project, database) is { } category)
            return new Box(null, null, category);
        if (Units.UnitPlan.For(table, project, database) is { } unit)
            return new Box(null, null, null, unit);
        return null;
    }

    public static bool HasBox(TableModel table, ProjectSettings project) => Of(table, project) is not null;

    private static IReadOnlyList<Step> Steps(Box box) => box.Lot is not null
        ?
        [
            new Step("Trace", TraceCaption, "traceLot", [new Field("Lot", "Lot", "Trace lot number", true)], NeedsLot, NoLot),
            new Step("Pick", PickCaption, "pickLots", [new Field("Item", "Item", "Pick item", true), new Field("Quantity", "Quantity", "Pick quantity", true)], NeedsPick, NeedsPick),
        ]
        : box.Unit is not null
        ?
        [
            new Step("Convert", ConvertCaption, "convertUnits", [new Field("Item", "Item", "Convert item", true), new Field("FromUnit", "From unit", "Convert from unit", true), new Field("ToUnit", "To unit", "Convert to unit", true), new Field("Quantity", "Quantity", "Convert quantity", true)], NeedsConvert, NoConvert),
        ]
        : box.Category is not null
        ?
        [
            new Step("Items", ItemsCaption, "classifiedItems", [new Field("Code", "Code", "Commodity code", true), new Field("Scheme", "Scheme", "Classification scheme", false)], NeedsCode, NoCode),
        ]
        :
        [
            new Step("Find", FindCaption, "findIdentifier", [new Field("Value", "Value", "Identifier value", true), new Field("Scheme", "Scheme", "Identifier scheme", false)], NeedsValue, NoIdentifier),
        ];

    private static string Camel(string state) => char.ToLowerInvariant(state[0]) + state[1..];

    private static string Pascal(string name) => char.ToUpperInvariant(name[0]) + name[1..];

    // React

    private static string ReactParameters(Step step) => string.Join(", ", step.Fields.Select(f => Camel(f.State) + ": string"));

    private static string TsUrl(Step step, string baseUrl)
    {
        string E(Field f) => $"${{encodeURIComponent({Camel(f.State)})}}";
        return step.Id switch
        {
            "Trace" => $"`{baseUrl}/{E(step.Fields[0])}/trace`",
            "Pick" => $"`{baseUrl}/pick?item={E(step.Fields[0])}&quantity={E(step.Fields[1])}`",
            "Convert" => $"`{baseUrl}/convert?item={E(step.Fields[0])}&from={E(step.Fields[1])}&to={E(step.Fields[2])}&quantity={E(step.Fields[3])}`",
            "Items" => $"`{baseUrl}/classified?code={E(step.Fields[0])}${{{Camel(step.Fields[1].State)} ? `&scheme=${{encodeURIComponent({Camel(step.Fields[1].State)})}}` : ''}}`",
            _ => $"`{baseUrl}/identify?value={E(step.Fields[0])}${{{Camel(step.Fields[1].State)} ? `&scheme=${{encodeURIComponent({Camel(step.Fields[1].State)})}}` : ''}}`",
        };
    }

    public static IReadOnlyList<string> ReactApiLines(Box box, string restPath = "${apiUrl}") =>
        Steps(box).Select(step => $"  {step.Method}: ({ReactParameters(step)}) => request<{{ summary: string }}>({TsUrl(step, restPath)}),").ToList();

    private static string Locals(Step step, Func<Field, string> read) => string.Join(" ", step.Fields.Select(f => $"const {Camel(f.State)} = {read(f)}.trim();"));

    private static string Missing(Step step) => string.Join(" || ", step.Fields.Where(f => f.Required).Select(f => "!" + Camel(f.State)));

    private static string State(Field f) => "trace" + f.State;

    private static string Prop(Field f) => Pascal(State(f));

    public static IReadOnlyList<string> ReactHandlers(Box box, string apiVar)
    {
        var steps = Steps(box);
        var lines = new List<string> { "", "  // lots and identifiers (LotTables, IdentifierTables): one sentence from the API for each box" };
        foreach (var f in steps.SelectMany(s => s.Fields).DistinctBy(f => f.State))
            lines.Add($"  const [{State(f)}, set{Pascal(State(f))}] = useState('');");
        lines.Add("  const [traceText, setTraceText] = useState('');");
        foreach (var step in steps)
        {
            lines.Add($"  const show{step.Id} = () => {{");
            lines.Add("    " + Locals(step, f => State(f)));
            lines.Add($"    if ({Missing(step)}) {{ setTraceText('{step.Needs}'); return; }}");
            lines.Add($"    {apiVar}.{step.Method}({string.Join(", ", step.Fields.Select(f => Camel(f.State)))})");
            lines.Add("      .then((row) => setTraceText(row.summary))");
            lines.Add($"      .catch(() => setTraceText('{step.Missing}'));");
            lines.Add("  };");
        }
        return lines;
    }

    public static IReadOnlyList<string> ReactBox(Box box)
    {
        var lines = new List<string> { "      <div className=\"search\">" };
        foreach (var step in Steps(box))
        {
            foreach (var f in step.Fields)
                lines.Add($"        <input type=\"text\" placeholder=\"{f.Hint}\" aria-label=\"{f.Label}\" value={{{State(f)}}} onChange={{(e) => set{Pascal(State(f))}(e.target.value)}} />");
            lines.Add($"        <button type=\"button\" onClick={{show{step.Id}}}>{step.Caption}</button>");
        }
        lines.Add($"        <span role=\"status\" aria-label=\"{ResultLabel}\">{{traceText}}</span>");
        lines.Add("      </div>");
        return lines;
    }

    // Angular

    public static IReadOnlyList<string> AngularServiceLines(Box box, string urlMember)
    {
        var lines = new List<string> { "", "    // lots and identifiers (LotTables, IdentifierTables): one sentence from the API for each box" };
        foreach (var step in Steps(box))
        {
            lines.Add($"    {step.Method}({ReactParameters(step)}): Observable<{{ summary: string }}> {{");
            lines.Add($"        return this.http.get<{{ summary: string }}>({TsUrl(step, "${this." + urlMember + "}")});");
            lines.Add("    }");
            lines.Add("");
        }
        lines.RemoveAt(lines.Count - 1);
        return lines;
    }

    public static IReadOnlyList<string> AngularBox(Box box)
    {
        var lines = new List<string> { "", $"    <!-- {ResultLabel} -->", "    <div class=\"form-group form-group-search dept\">" };
        foreach (var step in Steps(box))
        {
            foreach (var f in step.Fields)
                lines.Add($"        <input type=\"text\" class=\"form-control\" placeholder=\"{f.Hint}\" aria-label=\"{f.Label}\" [(ngModel)]=\"{State(f)}\" />");
            lines.Add($"        <button class=\"btn btn-outline-secondary\" type=\"button\" (click)=\"show{step.Id}()\"> {step.Caption} </button>");
        }
        lines.Add($"        <span role=\"status\" aria-label=\"{ResultLabel}\">{{{{ traceText }}}}</span>");
        lines.Add("    </div>");
        return lines;
    }

    public static IReadOnlyList<string> AngularHandlers(Box box, string service)
    {
        var steps = Steps(box);
        var lines = new List<string> { "", "  // lots and identifiers (LotTables, IdentifierTables): one sentence from the API for each box" };
        foreach (var f in steps.SelectMany(s => s.Fields).DistinctBy(f => f.State))
            lines.Add($"  {State(f)} = '';");
        lines.Add("  traceText = '';");
        foreach (var step in steps)
        {
            lines.Add("");
            lines.Add($"  show{step.Id}(): void {{");
            lines.Add("    " + Locals(step, f => "this." + State(f)));
            lines.Add($"    if ({Missing(step)}) {{ this.traceText = '{step.Needs}'; return; }}");
            lines.Add($"    this.{service}.{step.Method}({string.Join(", ", step.Fields.Select(f => Camel(f.State)))}).subscribe({{ next: (row) => (this.traceText = row.summary), error: () => (this.traceText = '{step.Missing}') }});");
            lines.Add("  }");
        }
        return lines;
    }

    // Blazor and the C# client of Uno

    private static string CsParameters(Step step) => string.Join(", ", step.Fields.Select(f => (f.Required ? "string " : "string? ") + Camel(f.State)));

    private static string CsUrl(Step step, string route)
    {
        string E(Field f) => $"{{Uri.EscapeDataString({Camel(f.State)})}}";
        return step.Id switch
        {
            "Trace" => $"$\"{route}/{E(step.Fields[0])}/trace\"",
            "Pick" => $"$\"{route}/pick?item={E(step.Fields[0])}&quantity={E(step.Fields[1])}\"",
            "Convert" => $"$\"{route}/convert?item={E(step.Fields[0])}&from={E(step.Fields[1])}&to={E(step.Fields[2])}&quantity={E(step.Fields[3])}\"",
            "Items" => $"$\"{route}/classified?code={E(step.Fields[0])}{{(string.IsNullOrWhiteSpace({Camel(step.Fields[1].State)}) ? \"\" : \"&scheme=\" + Uri.EscapeDataString({Camel(step.Fields[1].State)}))}}\"",
            _ => $"$\"{route}/identify?value={E(step.Fields[0])}{{(string.IsNullOrWhiteSpace({Camel(step.Fields[1].State)}) ? \"\" : \"&scheme=\" + Uri.EscapeDataString({Camel(step.Fields[1].State)}))}}\"",
        };
    }

    public static IReadOnlyList<string> CsClientLines(Box box, string route)
    {
        var lines = new List<string> { "", "    // Lots and identifiers (LotTables, IdentifierTables): the sentence the API writes for each box." };
        foreach (var step in Steps(box))
        {
            lines.Add($"    public async Task<string> {Pascal(step.Method)}Async({CsParameters(step)}) =>");
            lines.Add($"        (await (await http.GetAsync({CsUrl(step, route)})).ReadAsync<System.Text.Json.JsonElement>()).GetProperty(\"summary\").GetString() ?? \"\";");
            lines.Add("");
        }
        lines.RemoveAt(lines.Count - 1);
        return lines;
    }

    public static IReadOnlyList<string> BlazorBox(Box box)
    {
        var lines = new List<string> { "", "<div class=\"search\">" };
        foreach (var step in Steps(box))
        {
            foreach (var f in step.Fields)
                lines.Add($"    <input type=\"text\" placeholder=\"{f.Hint}\" aria-label=\"{f.Label}\" @bind=\"{Prop(f)}\" @bind:event=\"oninput\" />");
            lines.Add($"    <button type=\"button\" @onclick=\"Show{step.Id}Async\">{step.Caption}</button>");
        }
        lines.Add($"    <span role=\"status\" aria-label=\"{ResultLabel}\">@TraceText</span>");
        lines.Add("</div>");
        return lines;
    }

    public static IReadOnlyList<string> BlazorHandlers(Box box, string client)
    {
        var steps = Steps(box);
        var lines = new List<string> { "", "    // Lots and identifiers (LotTables, IdentifierTables): the sentence the API writes for each box." };
        foreach (var f in steps.SelectMany(s => s.Fields).DistinctBy(f => f.State))
            lines.Add($"    private string? {Prop(f)};");
        lines.Add("    private string? TraceText;");
        foreach (var step in steps)
        {
            lines.Add("");
            lines.Add($"    private async Task Show{step.Id}Async()");
            lines.Add("    {");
            foreach (var f in step.Fields)
                lines.Add($"        string {Camel(f.State)} = ({Prop(f)} ?? \"\").Trim();");
            lines.Add($"        if ({string.Join(" || ", step.Fields.Where(f => f.Required).Select(f => Camel(f.State) + ".Length == 0"))}) {{ TraceText = \"{step.Needs}\"; return; }}");
            lines.Add("        try");
            lines.Add("        {");
            lines.Add($"            TraceText = await {client}.{Pascal(step.Method)}Async({string.Join(", ", step.Fields.Select(f => Camel(f.State)))});");
            lines.Add("        }");
            lines.Add($"        catch (Exception ex) when (ex is ApiException or HttpRequestException) {{ TraceText = \"{step.Missing}\"; }}");
            lines.Add("    }");
        }
        return lines;
    }

    // WinUI3 and Uno

    private static string DesktopCaption(Box box) => box.Lot is not null ? LotDesktopCaption : box.Category is not null ? ItemsCaption : box.Unit is not null ? ConvertDesktopCaption : IdentifierDesktopCaption;

    public static string DesktopBox(Box box)
    {
        string text = $"                <Button Content=\"{DesktopCaption(box)}\" FontWeight=\"Bold\" Background=\"{{ThemeResource SystemControlBackgroundBaseLowBrush}}\">\n"
            + "                    <Button.Flyout>\n                        <Flyout>\n                            <StackPanel Spacing=\"8\" Width=\"260\">\n";
        foreach (var step in Steps(box))
        {
            foreach (var f in step.Fields)
                text += $"                <TextBox PlaceholderText=\"{f.Hint}\" AutomationProperties.Name=\"{f.Label}\" Text=\"{{x:Bind ViewModel.{Prop(f)}, Mode=TwoWay}}\" />\n";
            text += $"                <Button Content=\"{step.Caption}\" FontWeight=\"Bold\" Background=\"{{ThemeResource SystemControlBackgroundBaseLowBrush}}\" Click=\"OnTrace{step.Id}Click\" />\n";
        }
        return text + "                <TextBlock TextWrapping=\"Wrap\" Text=\"{x:Bind ViewModel.TraceText, Mode=OneWay}\" />\n"
            + "                            </StackPanel>\n                        </Flyout>\n                    </Button.Flyout>\n                </Button>\n";
    }

    public static string DesktopHandlers(Box box) =>
        string.Concat(Steps(box).Select(step => $"    private async void OnTrace{step.Id}Click(object sender, RoutedEventArgs e) => await ViewModel.Show{step.Id}Async();\n"));

    private static string DesktopFields(Box box) =>
        "    /// <summary> The boxes and the answer of the lot or identifier bar (LotTables, IdentifierTables). </summary>\n"
        + string.Concat(Steps(box).SelectMany(s => s.Fields).DistinctBy(f => f.State).Select(f => $"    [ObservableProperty]\n    private string? _{Camel(State(f))};\n\n"))
        + "    [ObservableProperty]\n    private string? _traceText;\n\n";

    public static string UnoMembers(Box box) => DesktopFields(box) + string.Concat(Steps(box).Select(step =>
    {
        string args = string.Join(", ", step.Fields.Select(f => f.Required ? $"{Prop(f)}!.Trim()" : $"{Prop(f)}?.Trim()"));
        string required = string.Join(" || ", step.Fields.Where(f => f.Required).Select(f => $"string.IsNullOrWhiteSpace({Prop(f)})"));
        return $$"""
    public async Task Show{{step.Id}}Async()
    {
        if ({{required}}) { TraceText = "{{step.Needs}}"; return; }
        try
        {
            TraceText = await Client.{{Pascal(step.Method)}}Async({{args}});
        }
        catch (Exception) { TraceText = "{{step.Missing}}"; }
    }


""".Replace("\r\n", "\n");
    }));

    public static string WinUI3Members(Box box, string context)
    {
        var steps = Steps(box);
        string members = DesktopFields(box);
        foreach (var step in steps)
        {
            members += step.Id switch
            {
                "Trace" => TemplateText.FillAll("""
    public async Task ShowTraceAsync()
    {
        if (!§KT.TryParse((TraceLot ?? "").Trim(), out §KT id)) { TraceText = "§NEEDS"; return; }
        TraceText = (await §NAME.TraceAsync(§CTX, id))?.Summary ?? "§MISSING";
    }


""".Replace("\r\n", "\n"), ("§KT", box.Lot!.Key.CSharpBase()), ("§NAME", TraceWriter.LotClass(box.Lot)), ("§CTX", context), ("§NEEDS", step.Needs), ("§MISSING", step.Missing)),
                "Pick" => TemplateText.FillAll("""
    public async Task ShowPickAsync()
    {
        if (!§IT.TryParse((TraceItem ?? "").Trim(), out §IT item) || !long.TryParse((TraceQuantity ?? "").Trim(), out long quantity) || quantity <= 0) { TraceText = "§NEEDS"; return; }
        TraceText = (await §NAME.PickAsync(§CTX, item, quantity, DateOnly.FromDateTime(DateTime.Now))).Summary;
    }


""".Replace("\r\n", "\n"), ("§IT", box.Lot!.Item.CSharpBase()), ("§NAME", TraceWriter.LotClass(box.Lot)), ("§CTX", context), ("§NEEDS", step.Needs)),
                "Convert" => TemplateText.FillAll("""
    public async Task ShowConvertAsync()
    {
        if (!§IT.TryParse((TraceItem ?? "").Trim(), out §IT item) || string.IsNullOrWhiteSpace(TraceFromUnit) || string.IsNullOrWhiteSpace(TraceToUnit)
            || !decimal.TryParse((TraceQuantity ?? "").Trim(), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out decimal quantity)) { TraceText = "§NEEDS"; return; }
        var (answer, refusal) = await §NAME.ConvertAsync(§CTX, item, TraceFromUnit.Trim(), TraceToUnit.Trim(), quantity);
        TraceText = answer?.Summary ?? refusal?.Detail ?? "§MISSING";
    }


""".Replace("\r\n", "\n"), ("§IT", box.Unit!.Item.CSharpBase()), ("§NAME", Units.UnitWriter.UnitsClass(box.Unit)), ("§CTX", context), ("§NEEDS", step.Needs), ("§MISSING", step.Missing)),
                "Items" => TemplateText.FillAll("""
    public async Task ShowItemsAsync()
    {
        if (string.IsNullOrWhiteSpace(TraceCode)) { TraceText = "§NEEDS"; return; }
        string? scheme = string.IsNullOrWhiteSpace(TraceScheme) ? null : TraceScheme.Trim();
        TraceText = (await §NAME.ClassifiedAsync(§CTX, TraceCode, scheme))?.Summary ?? "§MISSING";
    }


""".Replace("\r\n", "\n"), ("§NAME", ClassifyWriter.ClassifiedClass(box.Category!)), ("§CTX", context), ("§NEEDS", step.Needs), ("§MISSING", step.Missing)),
                _ => TemplateText.FillAll("""
    public async Task ShowFindAsync()
    {
        if (string.IsNullOrWhiteSpace(TraceValue)) { TraceText = "§NEEDS"; return; }
        string? scheme = string.IsNullOrWhiteSpace(TraceScheme) ? null : TraceScheme.Trim();
        TraceText = (await §NAME.LookupAsync(§CTX, TraceValue, scheme))?.Summary ?? "§MISSING";
    }


""".Replace("\r\n", "\n"), ("§NAME", TraceWriter.IdentifierClass(box.Identifier!)), ("§CTX", context), ("§NEEDS", step.Needs), ("§MISSING", step.Missing)),
            };
        }
        return members;
    }
}
