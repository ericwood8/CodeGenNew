using CodeGenNew.Core.Settings;

namespace CodeGenNew.Core.Quoting;

/// <summary> The bar on the list page of a quote table (<c>QuoteTables</c>, the seller side, and the quotation table of <c>RfqTables</c>, the buyer side): a quote number box and the buttons <c>Accept</c> (the quote becomes an order),
/// <c>Revise</c> (the next revision, a draft, and the earlier one retired) and <c>Expire due</c> (every open quote whose validity date has passed), and on the list page of a request for quotation (buyer side) a request number box and
/// <c>Compare</c> (the quotations side by side). The web front ends call the table's routes; WinUI3 calls the same class of its own context that the API calls. </summary>
public static class QuoteScreens
{
    public const string QuoteHint = "Quote";
    public const string QuoteLabel = "Quote number";
    public const string RequestHint = "Request";
    public const string RequestLabel = "Request number";
    public const string AcceptCaption = "Accept";
    public const string ReviseCaption = "Revise";
    public const string ExpireCaption = "Expire due";
    public const string CompareCaption = "Compare";
    public const string QuoteResultLabel = "Quotes";
    public const string RequestResultLabel = "Compare quotations";
    public const string NeedsQuote = "Give the quote number.";
    public const string NeedsRequest = "Give the request number.";
    public const string NoQuote = "There is no such quote.";
    public const string NoRequest = "There is no such request.";
    public const string RefusedAccept = "Refused: the quote may not be open, may have expired or have no lines, or its request may be closed.";
    public const string RefusedRevise = "Refused: an accepted or superseded quote cannot be revised.";
    public const string DesktopCaption = "Quotes";
    public const string DesktopRequestCaption = "Compare";

    /// <summary> The bar of a table: <see cref="IsRequest"/> says whether it is the request for quotation's (the compare box) or the quote's. </summary>
    public sealed record Bar(QuoteShape Shape, bool IsRequest);

    public static Bar? Of(TableModel table, ProjectSettings project) =>
        QuotePlan.ForQuote(table, project) is { } quote ? new Bar(quote, false) : QuotePlan.ForRequest(table, project) is { } request ? new Bar(request.Quote, true) : null;

    public static bool HasBar(TableModel table, ProjectSettings project) => Of(table, project) is not null;

    private const string AcceptType = "{ quote: number; order: number; status: string }";
    private const string ReviseType = "{ previous: number; quote: number; revision: number }";
    private const string ExpireType = "{ expired: number }";
    private const string CompareType = "{ request: number; status: string; lines: unknown[]; quotations: { quotation: number; supplier: number; supplierName: string | null; revision: number; complete: boolean; total: number | null }[]; best: number | null }";

    private const string AcceptTs = "`Quote ${row.quote} accepted as order ${row.order}`";
    private const string ReviseTs = "`Quote ${row.previous} revised into quote ${row.quote}, revision ${row.revision}`";
    private const string ExpireTs = "`${row.expired} quote(s) expired`";
    private const string CompareTs = "`Request ${row.request} (${row.status}): ${row.quotations.length === 0 ? 'no quotations' : row.quotations.map((q) => `quotation ${q.quotation} (${q.supplierName ?? q.supplier}, revision ${q.revision}): ${q.total === null ? 'not every line priced' : q.total.toFixed(2)}`).join('; ')}${row.best === null ? '' : `; cheapest: quotation ${row.best}`}`";

    private static string Label(Bar bar) => bar.IsRequest ? RequestResultLabel : QuoteResultLabel;

    // React

    public static IReadOnlyList<string> ReactApiLines(Bar bar, string restPath = "${apiUrl}") => bar.IsRequest
        ? [$"  quoteCompare: (id: string) => request<{CompareType}>(`{restPath}/${{encodeURIComponent(id)}}/{QuotePlan.CompareRoute}`),"]
        :
        [
            $"  quoteAccept: (id: string) => request<{AcceptType}>(`{restPath}/${{encodeURIComponent(id)}}/{QuotePlan.AcceptRoute}`, {{ method: 'POST' }}),",
            $"  quoteRevise: (id: string) => request<{ReviseType}>(`{restPath}/${{encodeURIComponent(id)}}/{QuotePlan.ReviseRoute}`, {{ method: 'POST' }}),",
            $"  quoteExpire: () => request<{ExpireType}>(`{restPath}/{QuotePlan.ExpireRoute}`, {{ method: 'POST' }}),",
        ];

    public static IReadOnlyList<string> ReactHandlers(Bar bar, string apiVar)
    {
        var lines = new List<string>
        {
            "",
            bar.IsRequest ? "  // quotations (RfqTables): the quotations of a request for quotation side by side" : "  // quotes (QuoteTables, RfqTables): accept a quote into an order, revise it into the next revision, expire the quotes whose validity has passed",
            "  const [quoteNumber, setQuoteNumber] = useState('');",
            "  const [quoteText, setQuoteText] = useState('');",
        };
        if (bar.IsRequest)
            lines.AddRange(
            [
                "  const compareQuotations = () => {",
                "    const id = quoteNumber.trim();",
                $"    if (!id) {{ setQuoteText('{NeedsRequest}'); return; }}",
                $"    {apiVar}.quoteCompare(id)",
                $"      .then((row) => setQuoteText({CompareTs}))",
                $"      .catch(() => setQuoteText('{NoRequest}'));",
                "  };",
            ]);
        else
            lines.AddRange(
            [
                "  const acceptQuote = () => {",
                "    const id = quoteNumber.trim();",
                $"    if (!id) {{ setQuoteText('{NeedsQuote}'); return; }}",
                $"    {apiVar}.quoteAccept(id)",
                $"      .then((row) => {{ setQuoteText({AcceptTs}); load(page); }})",
                $"      .catch(() => setQuoteText(\"{RefusedAccept}\"));",
                "  };",
                "  const reviseQuote = () => {",
                "    const id = quoteNumber.trim();",
                $"    if (!id) {{ setQuoteText('{NeedsQuote}'); return; }}",
                $"    {apiVar}.quoteRevise(id)",
                $"      .then((row) => {{ setQuoteText({ReviseTs}); load(page); }})",
                $"      .catch(() => setQuoteText(\"{RefusedRevise}\"));",
                "  };",
                "  const expireQuotes = () => {",
                $"    {apiVar}.quoteExpire()",
                $"      .then((row) => {{ setQuoteText({ExpireTs}); load(page); }})",
                "      .catch(() => setQuoteText('Refused.'));",
                "  };",
            ]);
        return lines;
    }

    private static string ReactInput(string hint, string label, string value, string setter) =>
        $"        <input type=\"text\" placeholder=\"{hint}\" aria-label=\"{label}\" value={{{value}}} onChange={{(e) => {setter}(e.target.value)}} />";

    private static string ReactButton(string caption, string call) => $"        <button type=\"button\" onClick={{{call}}}>{caption}</button>";

    public static IReadOnlyList<string> ReactBox(Bar bar) =>
    [
        "      <div className=\"search\">",
        ReactInput(bar.IsRequest ? RequestHint : QuoteHint, bar.IsRequest ? RequestLabel : QuoteLabel, "quoteNumber", "setQuoteNumber"),
        .. bar.IsRequest ? new[] { ReactButton(CompareCaption, "compareQuotations") } : [ReactButton(AcceptCaption, "acceptQuote"), ReactButton(ReviseCaption, "reviseQuote"), ReactButton(ExpireCaption, "expireQuotes")],
        $"        <span role=\"status\" aria-label=\"{Label(bar)}\">{{quoteText}}</span>",
        "      </div>",
    ];

    // Angular

    public static IReadOnlyList<string> AngularServiceLines(Bar bar, string urlMember) => bar.IsRequest
        ?
        [
            "",
            "    // quotations (RfqTables): the quotations of a request for quotation side by side",
            $"    quoteCompare(id: string): Observable<{CompareType}> {{",
            $"        return this.http.get<{CompareType}>(`${{this.{urlMember}}}/${{encodeURIComponent(id)}}/{QuotePlan.CompareRoute}`);",
            "    }",
        ]
        :
        [
            "",
            "    // quotes (QuoteTables, RfqTables): accept a quote into an order, revise it into the next revision, expire the quotes whose validity has passed",
            $"    quoteAccept(id: string): Observable<{AcceptType}> {{",
            $"        return this.http.post<{AcceptType}>(`${{this.{urlMember}}}/${{encodeURIComponent(id)}}/{QuotePlan.AcceptRoute}`, null);",
            "    }",
            "",
            $"    quoteRevise(id: string): Observable<{ReviseType}> {{",
            $"        return this.http.post<{ReviseType}>(`${{this.{urlMember}}}/${{encodeURIComponent(id)}}/{QuotePlan.ReviseRoute}`, null);",
            "    }",
            "",
            $"    quoteExpire(): Observable<{ExpireType}> {{",
            $"        return this.http.post<{ExpireType}>(`${{this.{urlMember}}}/{QuotePlan.ExpireRoute}`, null);",
            "    }",
        ];

    private static string AngularInput(string hint, string label, string model) =>
        $"        <input type=\"text\" class=\"form-control\" placeholder=\"{hint}\" aria-label=\"{label}\" [(ngModel)]=\"{model}\" />";

    private static string AngularButton(string caption, string call) => $"        <button class=\"btn btn-outline-secondary\" type=\"button\" (click)=\"{call}()\"> {caption} </button>";

    public static IReadOnlyList<string> AngularBox(Bar bar) =>
    [
        "",
        $"    <!-- {Label(bar)} -->",
        "    <div class=\"form-group form-group-search dept\">",
        AngularInput(bar.IsRequest ? RequestHint : QuoteHint, bar.IsRequest ? RequestLabel : QuoteLabel, "quoteNumber"),
        .. bar.IsRequest ? new[] { AngularButton(CompareCaption, "compareQuotations") } : [AngularButton(AcceptCaption, "acceptQuote"), AngularButton(ReviseCaption, "reviseQuote"), AngularButton(ExpireCaption, "expireQuotes")],
        $"        <span role=\"status\" aria-label=\"{Label(bar)}\">{{{{ quoteText }}}}</span>",
        "    </div>",
    ];

    public static IReadOnlyList<string> AngularHandlers(Bar bar, string service)
    {
        var lines = new List<string>
        {
            "",
            bar.IsRequest ? "  // quotations (RfqTables): the quotations of a request for quotation side by side" : "  // quotes (QuoteTables, RfqTables): accept a quote into an order, revise it into the next revision, expire the quotes whose validity has passed",
            "  quoteNumber = '';",
            "  quoteText = '';",
        };
        if (bar.IsRequest)
            lines.AddRange(
            [
                "",
                "  compareQuotations(): void {",
                "    const id = this.quoteNumber.trim();",
                $"    if (!id) {{ this.quoteText = '{NeedsRequest}'; return; }}",
                $"    this.{service}.quoteCompare(id).subscribe({{ next: (row) => (this.quoteText = {CompareTs}), error: () => (this.quoteText = '{NoRequest}') }});",
                "  }",
            ]);
        else
            lines.AddRange(
            [
                "",
                "  acceptQuote(): void {",
                "    const id = this.quoteNumber.trim();",
                $"    if (!id) {{ this.quoteText = '{NeedsQuote}'; return; }}",
                $"    this.{service}.quoteAccept(id).subscribe({{ next: (row) => {{ this.quoteText = {AcceptTs}; this.load(); }}, error: () => (this.quoteText = \"{RefusedAccept}\") }});",
                "  }",
                "",
                "  reviseQuote(): void {",
                "    const id = this.quoteNumber.trim();",
                $"    if (!id) {{ this.quoteText = '{NeedsQuote}'; return; }}",
                $"    this.{service}.quoteRevise(id).subscribe({{ next: (row) => {{ this.quoteText = {ReviseTs}; this.load(); }}, error: () => (this.quoteText = \"{RefusedRevise}\") }});",
                "  }",
                "",
                "  expireQuotes(): void {",
                $"    this.{service}.quoteExpire().subscribe({{ next: (row) => {{ this.quoteText = {ExpireTs}; this.load(); }}, error: () => (this.quoteText = 'Refused.') }});",
                "  }",
            ]);
        return lines;
    }

    // Blazor and the C# client of Uno

    public static IReadOnlyList<string> CsClientLines(Bar bar, string route) => bar.IsRequest
        ?
        [
            "",
            "    // Quotations (RfqTables): the quotations of a request for quotation side by side.",
            $"    public async Task<System.Text.Json.JsonElement> QuoteCompareAsync(string id) => await (await http.GetAsync($\"{route}/{{Uri.EscapeDataString(id)}}/{QuotePlan.CompareRoute}\")).ReadAsync<System.Text.Json.JsonElement>();",
        ]
        :
        [
            "",
            "    // Quotes (QuoteTables, RfqTables): accept a quote into an order, revise it into the next revision, expire the quotes whose validity has passed.",
            $"    public async Task<System.Text.Json.JsonElement> QuoteAcceptAsync(string id) => await (await http.PostAsync($\"{route}/{{Uri.EscapeDataString(id)}}/{QuotePlan.AcceptRoute}\", null)).ReadAsync<System.Text.Json.JsonElement>();",
            "",
            $"    public async Task<System.Text.Json.JsonElement> QuoteReviseAsync(string id) => await (await http.PostAsync($\"{route}/{{Uri.EscapeDataString(id)}}/{QuotePlan.ReviseRoute}\", null)).ReadAsync<System.Text.Json.JsonElement>();",
            "",
            $"    public async Task<System.Text.Json.JsonElement> QuoteExpireAsync() => await (await http.PostAsync($\"{route}/{QuotePlan.ExpireRoute}\", null)).ReadAsync<System.Text.Json.JsonElement>();",
        ];

    private static string BlazorInput(string hint, string label, string model) => $"    <input type=\"text\" placeholder=\"{hint}\" aria-label=\"{label}\" @bind=\"{model}\" @bind:event=\"oninput\" />";

    private static string BlazorButton(string caption, string call) => $"    <button type=\"button\" @onclick=\"{call}\">{caption}</button>";

    public static IReadOnlyList<string> BlazorBox(Bar bar) =>
    [
        "",
        "<div class=\"search\">",
        BlazorInput(bar.IsRequest ? RequestHint : QuoteHint, bar.IsRequest ? RequestLabel : QuoteLabel, "QuoteNumber"),
        .. bar.IsRequest ? new[] { BlazorButton(CompareCaption, "CompareQuotationsAsync") } : [BlazorButton(AcceptCaption, "AcceptQuoteAsync"), BlazorButton(ReviseCaption, "ReviseQuoteAsync"), BlazorButton(ExpireCaption, "ExpireQuotesAsync")],
        $"    <span role=\"status\" aria-label=\"{Label(bar)}\">@QuoteText</span>",
        "</div>",
    ];

    // the text of a compare answer, for the C# front ends that read it as JSON
    private const string CompareCs = """
    private static string QuoteCompareText(System.Text.Json.JsonElement row)
    {
        var parts = new System.Collections.Generic.List<string>();
        foreach (var q in row.GetProperty("quotations").EnumerateArray())
        {
            string name = q.GetProperty("supplierName").ValueKind == System.Text.Json.JsonValueKind.String ? q.GetProperty("supplierName").GetString()! : q.GetProperty("supplier").ToString();
            string total = q.GetProperty("total").ValueKind == System.Text.Json.JsonValueKind.Number ? q.GetProperty("total").GetDecimal().ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) : "not every line priced";
            parts.Add($"quotation {q.GetProperty("quotation")} ({name}, revision {q.GetProperty("revision")}): {total}");
        }
        string best = row.GetProperty("best").ValueKind == System.Text.Json.JsonValueKind.Number ? $"; cheapest: quotation {row.GetProperty("best")}" : "";
        return $"Request {row.GetProperty("request")} ({row.GetProperty("status").GetString()}): " + (parts.Count == 0 ? "no quotations" : string.Join("; ", parts)) + best;
    }
""";

    private static IReadOnlyList<string> Lines(string text) => text.Replace("\r\n", "\n").TrimEnd('\n').Split('\n');

    public static IReadOnlyList<string> BlazorHandlers(Bar bar, string client)
    {
        var lines = new List<string>
        {
            "",
            bar.IsRequest ? "    // Quotations (RfqTables): the quotations of a request for quotation side by side." : "    // Quotes (QuoteTables, RfqTables): accept a quote into an order, revise it into the next revision, expire the quotes whose validity has passed.",
            "    private string? QuoteNumber;",
            "    private string? QuoteText;",
            "",
        };
        if (bar.IsRequest)
        {
            lines.AddRange(Lines($$"""
    private async Task CompareQuotationsAsync()
    {
        string id = (QuoteNumber ?? "").Trim();
        if (id.Length == 0) { QuoteText = "{{NeedsRequest}}"; return; }
        try
        {
            QuoteText = QuoteCompareText(await {{client}}.QuoteCompareAsync(id));
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException) { QuoteText = "{{NoRequest}}"; }
    }
"""));
            lines.Add("");
            lines.AddRange(Lines(CompareCs));
            return lines;
        }
        lines.AddRange(Lines($$"""
    private async Task AcceptQuoteAsync()
    {
        string id = (QuoteNumber ?? "").Trim();
        if (id.Length == 0) { QuoteText = "{{NeedsQuote}}"; return; }
        try
        {
            var row = await {{client}}.QuoteAcceptAsync(id);
            QuoteText = $"Quote {row.GetProperty("quote")} accepted as order {row.GetProperty("order")}";
            await LoadAsync();
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException) { QuoteText = "{{RefusedAccept}}"; }
    }

    private async Task ReviseQuoteAsync()
    {
        string id = (QuoteNumber ?? "").Trim();
        if (id.Length == 0) { QuoteText = "{{NeedsQuote}}"; return; }
        try
        {
            var row = await {{client}}.QuoteReviseAsync(id);
            QuoteText = $"Quote {row.GetProperty("previous")} revised into quote {row.GetProperty("quote")}, revision {row.GetProperty("revision")}";
            await LoadAsync();
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException) { QuoteText = "{{RefusedRevise}}"; }
    }

    private async Task ExpireQuotesAsync()
    {
        try
        {
            var row = await {{client}}.QuoteExpireAsync();
            QuoteText = $"{row.GetProperty("expired")} quote(s) expired";
            await LoadAsync();
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException) { QuoteText = "Refused."; }
    }
"""));
        return lines;
    }

    // WinUI3 and Uno

    private static string DesktopInput(string hint, string label, string property) =>
        $"                <TextBox PlaceholderText=\"{hint}\" AutomationProperties.Name=\"{label}\" Text=\"{{x:Bind ViewModel.{property}, Mode=TwoWay}}\" />\n";

    private static string DesktopButton(string caption, string handler) =>
        $"                <Button Content=\"{caption}\" FontWeight=\"Bold\" Background=\"{{ThemeResource SystemControlBackgroundBaseLowBrush}}\" Click=\"{handler}\" />\n";

    // the bar of a desktop list is one row, so the boxes of the quote bar open from one button of it
    public static string DesktopBox(Bar bar) =>
        $"                <Button Content=\"{(bar.IsRequest ? DesktopRequestCaption : DesktopCaption)}\" FontWeight=\"Bold\" Background=\"{{ThemeResource SystemControlBackgroundBaseLowBrush}}\">\n"
        + "                    <Button.Flyout>\n                        <Flyout>\n                            <StackPanel Spacing=\"8\" Width=\"260\">\n"
        + DesktopInput(bar.IsRequest ? RequestHint : QuoteHint, bar.IsRequest ? RequestLabel : QuoteLabel, "QuoteNumber")
        + (bar.IsRequest ? DesktopButton(CompareCaption, "OnCompareQuotationsClick") : DesktopButton(AcceptCaption, "OnAcceptQuoteClick") + DesktopButton(ReviseCaption, "OnReviseQuoteClick") + DesktopButton(ExpireCaption, "OnExpireQuotesClick"))
        + "                <TextBlock TextWrapping=\"Wrap\" Text=\"{x:Bind ViewModel.QuoteText, Mode=OneWay}\" />\n"
        + "                            </StackPanel>\n                        </Flyout>\n                    </Button.Flyout>\n                </Button>\n";

    public static string DesktopHandlers(Bar bar) => bar.IsRequest
        ? "    private async void OnCompareQuotationsClick(object sender, RoutedEventArgs e) => await ViewModel.CompareQuotationsAsync();\n"
        : "    private async void OnAcceptQuoteClick(object sender, RoutedEventArgs e) => await ViewModel.AcceptQuoteAsync();\n"
        + "    private async void OnReviseQuoteClick(object sender, RoutedEventArgs e) => await ViewModel.ReviseQuoteAsync();\n"
        + "    private async void OnExpireQuotesClick(object sender, RoutedEventArgs e) => await ViewModel.ExpireQuotesAsync();\n";

    private static string DesktopFields() =>
        "    /// <summary> The box and the answer of the quote bar (QuoteTables, RfqTables). </summary>\n"
        + string.Concat(new[] { "_quoteNumber", "_quoteText" }.Select(f => $"    [ObservableProperty]\n    private string? {f};\n\n"));

    public static string WinUI3Members(Bar bar, string context)
    {
        var s = bar.Shape;
        string name = QuoteWriter.ClassOf(s);
        string keyType = bar.IsRequest ? s.Request!.Key.CSharpBase() : s.Key.CSharpBase();
        if (bar.IsRequest)
            return DesktopFields() + TemplateText.FillAll("""
    public async Task CompareQuotationsAsync()
    {
        if (!§KT.TryParse((QuoteNumber ?? "").Trim(), out §KT id)) { QuoteText = "§NEEDS"; return; }
        if (await §NAME.CompareAsync(§CTX, id) is not { } answer) { QuoteText = "§NO"; return; }
        QuoteText = QuoteCompareText(System.Text.Json.JsonSerializer.SerializeToElement(answer, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)));
    }

§COMPARE

""".Replace("\r\n", "\n"), [("§KT", keyType), ("§NAME", name), ("§CTX", context), ("§NEEDS", NeedsRequest), ("§NO", NoRequest), ("§COMPARE", CompareCs.Replace("\r\n", "\n"))]);
        return DesktopFields() + TemplateText.FillAll("""
    public async Task AcceptQuoteAsync()
    {
        if (!§KT.TryParse((QuoteNumber ?? "").Trim(), out §KT id)) { QuoteText = "§NEEDS"; return; }
        try
        {
            var done = await §NAME.AcceptAsync(§CTX, id);
            QuoteText = done is null ? "§NO" : $"Quote {done.Quote} accepted as order {done.Order}";
            if (done is not null)
                await LoadAsync();
        }
        catch (QuoteRuleException refused) { QuoteText = refused.Message; }
    }

    public async Task ReviseQuoteAsync()
    {
        if (!§KT.TryParse((QuoteNumber ?? "").Trim(), out §KT id)) { QuoteText = "§NEEDS"; return; }
        try
        {
            var made = await §NAME.ReviseAsync(§CTX, id);
            QuoteText = made is null ? "§NO" : $"Quote {made.Previous} revised into quote {made.Quote}, revision {made.Revision}";
            if (made is not null)
                await LoadAsync();
        }
        catch (QuoteRuleException refused) { QuoteText = refused.Message; }
    }

    public async Task ExpireQuotesAsync()
    {
        QuoteText = $"{await §NAME.ExpireDueAsync(§CTX)} quote(s) expired";
        await LoadAsync();
    }


""".Replace("\r\n", "\n"), [("§KT", keyType), ("§NAME", name), ("§CTX", context), ("§NEEDS", NeedsQuote), ("§NO", NoQuote)]);
    }

    public static string UnoMembers(Bar bar)
    {
        if (bar.IsRequest)
            return DesktopFields() + TemplateText.FillAll("""
    public async Task CompareQuotationsAsync()
    {
        var id = (QuoteNumber ?? "").Trim();
        if (id.Length == 0) { QuoteText = "§NEEDS"; return; }
        try
        {
            QuoteText = QuoteCompareText(await Client.QuoteCompareAsync(id));
        }
        catch (Exception) { QuoteText = "§NO"; }
    }

§COMPARE

""".Replace("\r\n", "\n"), [("§NEEDS", NeedsRequest), ("§NO", NoRequest), ("§COMPARE", CompareCs.Replace("\r\n", "\n"))]);
        return DesktopFields() + TemplateText.FillAll("""
    public async Task AcceptQuoteAsync()
    {
        var id = (QuoteNumber ?? "").Trim();
        if (id.Length == 0) { QuoteText = "§NEEDS"; return; }
        try
        {
            var row = await Client.QuoteAcceptAsync(id);
            QuoteText = $"Quote {row.GetProperty("quote")} accepted as order {row.GetProperty("order")}";
            await LoadAsync();
        }
        catch (Exception) { QuoteText = "§ACCEPT"; }
    }

    public async Task ReviseQuoteAsync()
    {
        var id = (QuoteNumber ?? "").Trim();
        if (id.Length == 0) { QuoteText = "§NEEDS"; return; }
        try
        {
            var row = await Client.QuoteReviseAsync(id);
            QuoteText = $"Quote {row.GetProperty("previous")} revised into quote {row.GetProperty("quote")}, revision {row.GetProperty("revision")}";
            await LoadAsync();
        }
        catch (Exception) { QuoteText = "§REVISE"; }
    }

    public async Task ExpireQuotesAsync()
    {
        try
        {
            var row = await Client.QuoteExpireAsync();
            QuoteText = $"{row.GetProperty("expired")} quote(s) expired";
            await LoadAsync();
        }
        catch (Exception) { QuoteText = "Refused."; }
    }


""".Replace("\r\n", "\n"), [("§NEEDS", NeedsQuote), ("§ACCEPT", RefusedAccept), ("§REVISE", RefusedRevise)]);
    }
}
