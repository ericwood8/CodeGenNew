using CodeGenNew.Core.Naming;

namespace CodeGenNew.Core.OrderQuantity;

/// <summary> What the form of a line table of <c>OrderQuantityTables</c> adds: the rule of the picked product under the quantity box, the box stepping by the multiple, and the first allowed quantity in a new
/// line. A saved quantity the rule no longer allows is not held to the box's step, so its other fields can still be saved. </summary>
public static class OrderQuantityScreens
{
    /// <summary> The client method of the TypeScript apps. </summary>
    public const string Method = "orderRule";

    /// <summary> The client method of the C# apps. </summary>
    public const string CsMethod = "OrderRuleAsync";

    public const string TsType = "{ minimum?: number | null; multiple?: number | null; first?: number | null; text: string }";

    public static bool HasBox(TableModel table, ProjectSettings project) => OrderQuantityPlan.For(table, project) is not null;

    public static OrderQuantityShape? Shape(TableModel table, ProjectSettings project) => OrderQuantityPlan.For(table, project);

    public static bool IsQuantity(TableModel table, ColumnModel column, ProjectSettings project) => Shape(table, project) is { } s && s.Shown.Name.EqualsIgnoreCase(column.Name);

    private static string Json(ColumnModel column) => JsonNames.Camel(column.Name);

    /// <summary> Whether a refusal is this rule's, from the sentence the API answers. </summary>
    private static string IsOurs(string text) => $"{text}?.startsWith('{OrderQuantityWords.Refused}')";

    // ---------------- React ----------------

    // the other value the rule is read with when price rows carry one: the key of the order, or the line's currency
    private static string TsParameter(OrderQuantityShape? s) => s?.Prices is { } p ? $", {p.Query}?: {(p.Parent is null ? "string" : "number")} | null" : "";

    private static string TsQuery(OrderQuantityShape? s) => s?.Prices is { } p ? $"${{{p.Query} ? `&{p.Query}=${{encodeURIComponent({p.Query})}}` : ''}}" : "";

    private static string ContextOf(OrderQuantityShape s, string row) => s.Prices is { } p ? $", {row}.{Json(p.Context)}" : "";

    public static string ReactApiLine(TableModel table, ProjectSettings project, string urlExpression)
    {
        var s = Shape(table, project);
        return $"  {Method}: (product: number{TsParameter(s)}) => request<{TsType}>(`{urlExpression}/{OrderQuantityPlan.RuleRoute}?{OrderQuantityPlan.ProductQuery}=${{product}}{TsQuery(s)}`),";
    }

    /// <summary> The state and the effect of the React page. </summary>
    public static IReadOnlyList<string> ReactHandlers(TableModel table, ProjectSettings project, string apiVar)
    {
        var s = Shape(table, project)!;
        string link = Json(s.Link), quantity = Json(s.Shown), key = Json(s.Key), none = s.Shown.IsNullable ? "undefined" : "0";
        return
        [
            "",
            "  // a line table (OrderQuantityTables): the order rule of the product the line names; the quantity box steps by it",
            $"  const [orderRule, setOrderRule] = useState<{TsType} | null>(null);",
            "  const [ruleBinds, setRuleBinds] = useState(false); // true for a new line, and for a saved quantity the rule allows",
            "  const givenQuantity = useRef<number | null>(null); // the quantity the rule put in the box, replaced when another product is picked",
            $"  const ruleProduct = selectedRow?.{link};",
            $"  const ruleLine = selectedRow?.{key};",
            .. s.Prices is { } source ? new[] { $"  const ruleContext = selectedRow?.{Json(source.Context)};" } : [],
            "  useEffect(() => {",
            "    setOrderRule(null);",
            "    setRuleBinds(false);",
            "    if (!ruleProduct) return;",
            "    let stale = false;",
            $"    const typed = Number(selectedRow?.{quantity});",
            $"    {apiVar}.{Method}(Number(ruleProduct){(s.Prices is null ? "" : ", ruleContext")}).then((rule) => {{",
            "      if (stale) return;",
            "      setOrderRule(rule);",
            "      setRuleBinds(!ruleLine || ((rule.minimum == null || typed >= rule.minimum) && (rule.multiple == null || Math.abs(typed / rule.multiple - Math.round(typed / rule.multiple)) < 1e-9)));",
            "      if (ruleLine) return;",
            "      setSelectedRow((row) => {",
            $"        if (!row || (row.{quantity} && row.{quantity} !== givenQuantity.current)) return row;",
            "        givenQuantity.current = rule.first ?? null;",
            $"        return {{ ...row, {quantity}: rule.first ?? {none} }};",
            "      });",
            "    }).catch(() => {});",
            "    return () => { stale = true; };",
            $"  }}, [ruleProduct, ruleLine{(s.Prices is null ? "" : ", ruleContext")}]);",
        ];
    }

    /// <summary> The step and smallest value of the quantity input; <paramref name="step"/> and <paramref name="min"/> are the column's own limits, used when the rule does not bind. </summary>
    public static IReadOnlyList<string> ReactInputAttributes(string? step, string? min) =>
    [
        $"              step={{ruleBinds && orderRule?.multiple ? orderRule.multiple : {Literal(step)}}}",
        $"              min={{ruleBinds && orderRule?.first ? orderRule.first : {Literal(min)}}}",
    ];

    private static string Literal(string? value) => value is null ? "undefined" : $"'{value}'";

    public const string ReactHint = "            {orderRule?.text && <small className=\"order-rule\">{orderRule.text}</small>}";

    /// <summary> The 400 line of <c>showError</c>: the rule's own sentence when it is the rule that refused. </summary>
    public static string ShowRefusal(string problemCall, string otherwise) => $"{{ const said = {problemCall}(err); setError({IsOurs("said")} ? said! : {otherwise}); }}";

    // ---------------- Angular ----------------

    public static IReadOnlyList<string> AngularServiceLines(TableModel table, ProjectSettings project, string urlProperty)
    {
        var s = Shape(table, project);
        return
        [
            "",
            "    // a line table (OrderQuantityTables): the order rule of a product",
            $"    {Method}(product: number{TsParameter(s)}): Observable<{TsType}> {{",
            $"        return this.http.get<{TsType}>(`${{this.{urlProperty}}}/{OrderQuantityPlan.RuleRoute}?{OrderQuantityPlan.ProductQuery}=${{product}}{TsQuery(s)}`);",
            "    }",
        ];
    }

    public static IReadOnlyList<string> AngularHandlers(TableModel table, ProjectSettings project)
    {
        var s = Shape(table, project)!;
        string link = Json(s.Link), quantity = Json(s.Shown), key = Json(s.Key), none = s.Shown.IsNullable ? "undefined" : "0";
        return
        [
            "",
            "  // a line table (OrderQuantityTables): the order rule of the product the line names; the quantity box steps by it",
            $"  orderRule: {TsType} | null = null;",
            "  ruleBinds = false; // true for a new line, and for a saved quantity the rule allows",
            "  private ruleAsked = '';",
            "  private givenQuantity: number | null = null; // the quantity the rule put in the box, replaced when another product is picked",
            "",
            "  ngDoCheck(): void {",
            "    const row = this.selectedRow;",
            $"    const asked = row?.{link} ? `${{row.{key} ?? 0}}:${{row.{link}}}{(s.Prices is { } source ? $":${{row.{Json(source.Context)} ?? ''}}" : "")}` : '';",
            "    if (asked === this.ruleAsked) return;",
            "    this.ruleAsked = asked;",
            "    this.orderRule = null;",
            "    this.ruleBinds = false;",
            "    if (!asked || !row) return;",
            $"    const typed = Number(row.{quantity});",
            $"    this.service.{Method}(Number(row.{link}){ContextOf(s, "row")}).subscribe({{",
            "      next: (rule) => {",
            "        if (this.ruleAsked !== asked || !this.selectedRow) return;",
            "        this.orderRule = rule;",
            $"        this.ruleBinds = !this.selectedRow.{key} || ((rule.minimum == null || typed >= rule.minimum) && (rule.multiple == null || Math.abs(typed / rule.multiple - Math.round(typed / rule.multiple)) < 1e-9));",
            $"        if (!this.selectedRow.{key} && (!this.selectedRow.{quantity} || this.selectedRow.{quantity} === this.givenQuantity)) {{",
            "          this.givenQuantity = rule.first ?? null;",
            $"          this.selectedRow.{quantity} = rule.first ?? {none};",
            "        }",
            "      },",
            "      error: () => {}",
            "    });",
            "  }",
        ];
    }

    public static string AngularInputAttributes(string? step, string? min) =>
        $" [attr.step]=\"ruleBinds && orderRule?.multiple ? orderRule?.multiple : {Literal(step)}\" [attr.min]=\"ruleBinds && orderRule?.first ? orderRule?.first : {Literal(min)}\"";

    public const string AngularHint = "                <small class=\"order-rule\" *ngIf=\"orderRule?.text\">{{ orderRule?.text }}</small>";

    // ---------------- C# clients and Blazor ----------------

    private static string CsContextType(OrderPriceSource p) => p.Parent is null ? "string?" : "int?";

    public static IReadOnlyList<string> CsClientLines(TableModel table, ProjectSettings project, string route)
    {
        var source = Shape(table, project)?.Prices;
        string parameter = source is null ? "" : $", {CsContextType(source)} {source.Query} = null";
        string query = source is null ? "" : source.Parent is null
            ? $"{{(string.IsNullOrEmpty({source.Query}) ? \"\" : \"&{source.Query}=\" + Uri.EscapeDataString({source.Query}))}}"
            : $"{{({source.Query} is null or 0 ? \"\" : \"&{source.Query}=\" + {source.Query})}}";
        return
        [
        "",
        "    // A line table (OrderQuantityTables): the order rule of a product.",
        "    public sealed record OrderRule(decimal? Minimum, decimal? Multiple, decimal? First, string Text)",
        "    {",
        "        public bool Allows(decimal quantity) => (Minimum is not { } least || quantity >= least) && (Multiple is not { } step || quantity % step == 0);",
        "    }",
        "",
        $"    public async Task<OrderRule> {CsMethod}(int product{parameter}) => await (await http.GetAsync($\"{route}/{OrderQuantityPlan.RuleRoute}?{OrderQuantityPlan.ProductQuery}={{product}}{query}\")).ReadAsync<OrderRule>();",
        ];
    }

    /// <summary> The fields and the lifecycle method of the Blazor page. </summary>
    public static IReadOnlyList<string> BlazorHandlers(TableModel table, ProjectSettings project, string client, string clientType)
    {
        var s = Shape(table, project)!;
        string link = s.Link.CSharpName(), quantity = s.Shown.CSharpName(), key = s.Key.CSharpName(), type = s.Shown.CSharpBase();
        string productOf = s.Link.IsNullable ? $"row?.{link}" : $"row is null || row.{link} == 0 ? (int?)null : row.{link}";
        string current = s.Shown.IsNullable ? $"(line.{quantity} ?? 0)" : $"line.{quantity}";
        string set = s.Shown.IsNullable ? $"({type}?)rule.First" : $"({type})(rule.First ?? 0)";
        return
        [
            "",
            "    // A line table (OrderQuantityTables): the order rule of the product the line names; the quantity box steps by it.",
            $"    private {clientType}.OrderRule? orderRule;",
            "    private bool ruleBinds;   // true for a new line, and for a saved quantity the rule allows",
            "    private string? ruleAsked;",
            "    private decimal givenQuantity;   // the quantity the rule put in the box, replaced when another product is picked",
            "",
            "    protected override async Task OnAfterRenderAsync(bool firstRender)",
            "    {",
            $"        int? product = {productOf};",
            $"        string? asked = product is null ? null : $\"{{row!.{key}}}:{{product}}{(s.Prices is { } source ? $":{{row!.{source.Context.CSharpName()}}}" : "")}\";",
            "        if (asked == ruleAsked) return;",
            "        ruleAsked = asked;",
            "        orderRule = null;",
            "        ruleBinds = false;",
            "        if (asked is not null && row is { } line)",
            "        {",
            "            try",
            "            {",
            $"                var rule = await {client}.{CsMethod}(product!.Value{(s.Prices is { } passed ? $", line.{passed.Context.CSharpName()}" : "")});",
            "                if (ruleAsked != asked || !ReferenceEquals(line, row)) return;",
            "                orderRule = rule;",
            $"                if (isNew && ({current} == 0 || (decimal){current} == givenQuantity))",
            "                {",
            "                    givenQuantity = rule.First ?? 0;",
            $"                    line.{quantity} = {set};",
            "                }",
            $"                ruleBinds = isNew || rule.Allows((decimal){current});",
            "            }",
            "            catch (Exception ex) when (ex is ApiException or HttpRequestException or System.Text.Json.JsonException) { }   // the form still works without the hint; the API judges the save",
            "        }",
            "        StateHasChanged();",
            "    }",
        ];
    }

    /// <summary> The attributes of the quantity's <c>InputNumber</c>: the rule's step and smallest value while it binds, else the column's own (<see cref="NumberBox.Razor"/>). </summary>
    public static string BlazorInputAttributes(NumberBox box, string changed)
    {
        string step = box.Step is null ? "null" : $"\"{box.Step}\"";
        string min = box.Min is null ? "null" : $"({changed} ? \"{box.Min}\" : null)";
        return $" step=\"@(ruleBinds && orderRule?.Multiple is {{ }} each ? each.ToString(System.Globalization.CultureInfo.InvariantCulture) : {step})\""
            + $" min=\"@(ruleBinds && orderRule?.First is {{ }} least ? least.ToString(System.Globalization.CultureInfo.InvariantCulture) : {min})\""
            + (box.Max is { } max ? $" max=\"@({changed} ? \"{max}\" : null)\"" : "") + (box.Characters is { } width ? $" style=\"width: {width}ch\"" : "");
    }

    public const string BlazorHint = "@if (orderRule is { Text.Length: > 0 }) { <small class=\"order-rule\">@orderRule.Text</small> }";

    // ---------------- rows edited inside a parent's form ----------------

    /// <summary> The quantity box of a React grid row: it reads the rule of its own row, so it is a component. </summary>
    public static IReadOnlyList<string> ReactRowComponent() =>
    [
        "// the quantity box of a line edited in a grid (OrderQuantityTables): the rule of the row's product is read, written under the box and stepped by",
        $"type RowOrderRule = {TsType};",
        "type OrderRuledInputProps = Omit<React.InputHTMLAttributes<HTMLInputElement>, 'value' | 'onChange' | 'type'> & { url: string; saved: boolean; value: number | null | undefined; onValue: (value: number | null) => void };",
        "function OrderRuledInput({ url, saved, value, onValue, step, min, ...box }: OrderRuledInputProps) {",
        "  const [rule, setRule] = useState<RowOrderRule | null>(null);",
        "  const given = useRef<number | null>(null); // the quantity the rule put in the box",
        "  const opened = useRef(value); // a saved quantity the rule no longer allows is not held to the step",
        "  const apply = useRef(onValue);",
        "  apply.current = onValue;",
        "  const typed = useRef(value);",
        "  typed.current = value;",
        "  useEffect(() => {",
        "    setRule(null);",
        "    if (!url) return;",
        "    let stale = false;",
        "    request<RowOrderRule>(url).then((next) => {",
        "      if (stale) return;",
        "      setRule(next);",
        "      if (!saved && next.first && (!typed.current || typed.current === given.current)) {",
        "        given.current = next.first;",
        "        apply.current(next.first);",
        "      }",
        "    }).catch(() => {});",
        "    return () => { stale = true; };",
        "  }, [url]);",
        "  const start = Number(opened.current);",
        "  const binds = !!rule && (!saved || ((rule.minimum == null || start >= rule.minimum) && (rule.multiple == null || Math.abs(start / rule.multiple - Math.round(start / rule.multiple)) < 1e-9)));",
        "  return (",
        "    <>",
        "      <input type=\"number\" {...box} value={value ?? ''} onChange={(event) => onValue(event.target.value === '' ? null : Number(event.target.value))}",
        "        step={binds && rule?.multiple ? rule.multiple : step} min={binds && rule?.first ? rule.first : min} />",
        "      {rule?.text && <small className=\"order-rule\">{rule.text}</small>}",
        "    </>",
        "  );",
        "}",
        "",
    ];

    /// <summary> The cell's element. <paramref name="change"/> makes the statement that puts a value in the row; <paramref name="limits"/> are the column's own JSX attributes. </summary>
    public static string ReactRowInput(OrderRuleRows rows, string route, string parentKey, string aria, Func<string, string> change, string limits, string required)
    {
        string url = $"row.{rows.LinkJson} ? `{route}/{OrderQuantityPlan.RuleRoute}?{OrderQuantityPlan.ProductQuery}=${{row.{rows.LinkJson}}}{rows.TsContextQuery("row", $"selectedRow?.{parentKey}")}` : ''";
        return $"<OrderRuledInput {aria} url={{{url}}} saved={{!!row.{rows.KeyJson}}} value={{row.{rows.QuantityJson}}} onValue={{(value) => {change("value")}}}{limits}{required} />";
    }

    /// <summary> The method of the Angular component that answers the rule of one grid row, reading it when the row's product or context changes. </summary>
    public static IReadOnlyList<string> AngularRowMethod(OrderRuleRows rows, string childName, string route, string parentKey) =>
    [
        "",
        $"  // the order rule of a row of the {childName} grid (OrderQuantityTables), read again when its product changes",
        $"  private readonly rules{childName} = new WeakMap<object, {{ url: string; rule: {TsType} | null }}>();",
        $"  ruleOf{childName}(row: any): {TsType} | null {{",
        $"    const url = row.{rows.LinkJson} ? `{route}/{OrderQuantityPlan.RuleRoute}?{OrderQuantityPlan.ProductQuery}=${{row.{rows.LinkJson}}}{rows.TsContextQuery("row", $"this.selectedRow?.{parentKey}")}` : '';",
        $"    let held = this.rules{childName}.get(row);",
        "    if (!held || held.url !== url) {",
        "      const given = held?.rule?.first;",
        $"      const next: {{ url: string; rule: {TsType} | null }} = {{ url, rule: null }};",
        $"      this.rules{childName}.set(row, (held = next));",
        "      if (url) {",
        $"        this.http.get<{TsType}>(url).subscribe({{",
        "          next: (rule) => {",
        "            next.rule = rule;",
        $"            if (!row.{rows.KeyJson} && rule.first && (!row.{rows.QuantityJson} || row.{rows.QuantityJson} === given)) row.{rows.QuantityJson} = rule.first;",
        "          },",
        "          error: () => {}",
        "        });",
        "      }",
        "    }",
        "    return held.rule;",
        "  }",
    ];

    /// <summary> The attributes and the words that go with the number box of an Angular grid row. </summary>
    public static string AngularRowInput(OrderRuleRows rows, string childName, string input) =>
        input.Replace("<input type=\"number\" ", $"<input type=\"number\" [attr.step]=\"ruleOf{childName}(row)?.multiple\" ")
        + $"<small class=\"order-rule\" *ngIf=\"ruleOf{childName}(row)?.text\">{{{{ ruleOf{childName}(row)?.text }}}}</small>";

    /// <summary> The cache and the reading of the Blazor grid rows, one block for each ruled grid; called from one <c>OnAfterRenderAsync</c>. </summary>
    public static IReadOnlyList<string> BlazorRowMembers(IReadOnlyList<(OrderRuleRows Rows, string Var, string ClientType, string ParentKey)> grids)
    {
        var o = new List<string>
        {
            "",
            "    // Grid rows that follow an order rule (OrderQuantityTables): the rule of each row's product, read after the row is drawn and again when the product changes.",
        };
        foreach (var (rows, name, clientType, _) in grids)
            o.Add($"    private readonly Dictionary<object, (string Asked, {clientType}.OrderRule? Rule)> {name}Rules = [];");
        o.Add("");
        o.Add("    protected override async Task OnAfterRenderAsync(bool firstRender)");
        o.Add("    {");
        o.Add("        bool read = false;");
        foreach (var (rows, name, _, parentKey) in grids)
        {
            var s = rows.Shape;
            string product = s.Link.IsNullable ? $"line.{s.Link.CSharpName()} ?? 0" : $"line.{s.Link.CSharpName()}";
            string context = s.Prices is null ? "" : rows.FromParent ? $"isNew ? null : row?.{parentKey}" : $"line.{s.Prices.Context.CSharpName()}";
            string quantity = s.Shown.IsNullable ? $"(line.{s.Shown.CSharpName()} ?? 0)" : $"line.{s.Shown.CSharpName()}";
            string set = s.Shown.IsNullable ? $"({s.Shown.CSharpBase()}?)first" : $"({s.Shown.CSharpBase()})first";
            o.Add($"        foreach (var line in {name}Edit.ToList())");
            o.Add("        {");
            o.Add($"            int product = {product};");
            if (context.Length > 0)
                o.Add($"            var context = {context};");
            o.Add($"            string asked = $\"{{product}}{(context.Length > 0 ? ":{context}" : "")}\";");
            o.Add($"            if ({name}Rules.TryGetValue(line, out var held) && held.Asked == asked)");
            o.Add("                continue;");
            o.Add($"            {name}Rules[line] = (asked, null);");
            o.Add("            if (product == 0)");
            o.Add("                continue;");
            o.Add("            try");
            o.Add("            {");
            o.Add($"                var rule = await {name}Client.{CsMethod}(product{(context.Length > 0 ? ", context" : "")});");
            o.Add($"                {name}Rules[line] = (asked, rule);");
            o.Add($"                if (line.{s.Key.CSharpName()} == 0 && rule.First is {{ }} first && ({quantity} == 0 || (decimal){quantity} == held.Rule?.First))");
            o.Add($"                    line.{s.Shown.CSharpName()} = {set};");
            o.Add("                read = true;");
            o.Add("            }");
            o.Add("            catch (Exception ex) when (ex is ApiException or HttpRequestException or System.Text.Json.JsonException) { }");
            o.Add("        }");
        }
        o.Add("        if (read)");
        o.Add("            StateHasChanged();");
        o.Add("    }");
        foreach (var (_, name, clientType, _) in grids)
        {
            o.Add("");
            o.Add($"    private {clientType}.OrderRule? {name}RuleOf(object line) => {name}Rules.TryGetValue(line, out var held) ? held.Rule : null;");
        }
        return o;
    }

    public static string BlazorRowInput(string childName, string input) =>
        input.Replace("<InputNumber ", $"<InputNumber step=\"@({childName}RuleOf(line)?.Multiple?.ToString(System.Globalization.CultureInfo.InvariantCulture))\" ")
        + $"@if ({childName}RuleOf(line) is {{ Text.Length: > 0 }} {childName}Words) {{ <small class=\"order-rule\">@{childName}Words.Text</small> }}";

    // ---------------- the generated screen tests ----------------

    private const string SampleRule = "{ minimum: 250, multiple: 250, first: 250, text: 'Min 250, multiples of 250' }";

    private const string SampleWords = "Min 250, multiples of 250";

    public static IReadOnlyList<string> ReactBoxTests(TableModel table, ProjectSettings project, string apiVar, string pageName, string quantityLabel, string? writeRole = null)
    {
        var s = Shape(table, project)!;
        // the other values a line must have, so the grid cells (dates, text) and the money boxes of the form have a value to show
        string key = Json(s.Key), link = Json(s.Link), shown = Json(s.Shown);
        var members = new List<string> { $"{key}: 1" };
        foreach (string member in FormModel.For(table, project).NewRowTypeScript.Where(m => !m.StartsWith(key + ":", StringComparison.Ordinal)))
            members.Add(member.StartsWith(link + ":", StringComparison.Ordinal) ? $"{link}: 1" : member.StartsWith(shown + ":", StringComparison.Ordinal) ? $"{shown}: 500" : member);
        if (!members.Any(m => m.StartsWith(link + ":", StringComparison.Ordinal)))
            members.Add($"{link}: 1");
        if (!members.Any(m => m.StartsWith(shown + ":", StringComparison.Ordinal)))
            members.Add($"{shown}: 500");
        return
        [
            "",
            "  it('writes the order rule under the quantity box and steps by it', async () => {",
            "    HTMLDialogElement.prototype.showModal = function () { this.setAttribute('open', ''); };",
            .. writeRole is null ? Array.Empty<string>() : [$"    setSession({{ token: 'abc', user: {{ name: 'Pat', role: '{writeRole}' }} }});"],
            $"    const line = {{ {string.Join(", ", members)} }};",
            $"    vi.spyOn({apiVar}, 'getPage').mockResolvedValue({{ items: [line as never], page: 1, pageSize: 20, totalCount: 1, totalPages: 1 }});",
            $"    const asked = vi.spyOn({apiVar}, '{Method}').mockResolvedValue({SampleRule});",
            $"    render(<MemoryRouter><{pageName} /></MemoryRouter>);",
            "    fireEvent.click(await screen.findByText('Edit'));",
            $"    expect(await screen.findByText('{SampleWords}')).toBeInTheDocument();",
            "    expect(asked.mock.calls[0][0]).toBe(1);",
            $"    expect(screen.getByRole('spinbutton', {{ name: '{quantityLabel}' }})).toHaveAttribute('step', '250');",
            "  });",
        ];
    }

    public static string AngularBoxTest(TableModel table, ProjectSettings project)
    {
        var s = Shape(table, project)!;
        return "  it('puts the first quantity the order rule allows in a new line', () => {\n"
            + "    const http = TestBed.inject(HttpTestingController);\n"
            + $"    const line = {{ {Json(s.Link)}: 1, {Json(s.Shown)}: 0 }};\n"
            + "    component.selectedRow = line as never;\n"
            + "    component.ngDoCheck();\n"
            + $"    const request = http.expectOne((r) => r.urlWithParams.endsWith('/{OrderQuantityPlan.RuleRoute}?{OrderQuantityPlan.ProductQuery}=1'));\n"
            + $"    request.flush({SampleRule});\n"
            + $"    expect(line.{Json(s.Shown)}).toBe(250);\n"
            + $"    expect(component.orderRule?.text).toBe('{SampleWords}');\n"
            + "    component.selectedRow = null;\n"
            + "  });\n";
    }

    /// <summary> Written when the test class has a sample <c>Row</c> whose product is not set yet. </summary>
    public static string BlazorBoxTest(TableModel table, ProjectSettings project)
    {
        var s = Shape(table, project)!;
        return "\n"
            + "    [TestMethod]\n"
            + "    public void Writes_the_order_rule_of_the_lines_product_under_the_quantity_box()\n"
            + "    {\n"
            + $"        Api.Answer(\"/{OrderQuantityPlan.RuleRoute}\", \"{{\\\"minimum\\\":250,\\\"multiple\\\":250,\\\"first\\\":250,\\\"text\\\":\\\"{SampleWords}\\\"}}\");\n"
            + $"        var page = Open(FakeApi.Page(Row.Replace(\"\\\"{Json(s.Link)}\\\": 0\", \"\\\"{Json(s.Link)}\\\": 1\"), 1));\n"
            + "        page.WaitForAssertion(() => page.FindAll(\"button\").First(b => b.TextContent.Trim() == \"Edit\"));\n"
            + "        page.FindAll(\"button\").First(b => b.TextContent.Trim() == \"Edit\").Click();\n"
            + $"        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, \"{SampleWords}\"));\n"
            + "    }\n";
    }
}
