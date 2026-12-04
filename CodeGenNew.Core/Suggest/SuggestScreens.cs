namespace CodeGenNew.Core.Suggest;

/// <summary> What the list screen of a product table (<c>SuggestTables</c>) adds: a search box that offers products, categories and manufacturers while the buyer types, read from <c>GET suggest</c>. Choosing a product opens it;
/// choosing a category or a manufacturer puts its text in the box. The words are here so every front end agrees. </summary>
public static class SuggestScreens
{
    public const string BoxLabel = "Search suggestions";
    public const string InputLabel = SuggestWords.Placeholder;
    public const string ListLabel = "Suggestions";
    public const string CategoryCaption = "category";
    public const string ManufacturerCaption = "manufacturer";
    public const int DebounceMilliseconds = 250;

    public const string TestAnswer = "{ products: [{ id: 1, title: 'Building Wire', code: 'NM-B-14/2', picture: null }], categories: [{ id: 2, name: 'Wire and Cable' }], manufacturers: ['Southwire'] }";
    public const string TestRowText = "NM-B-14/2 - Building Wire";

    private const string Answer = "{ products: { id: number | string; title: string | null; code: string | null; picture: string | null }[]; categories: { id: number | string; name: string | null }[]; manufacturers: string[] }";

    public static bool HasBox(TableModel table, ProjectSettings project) => SuggestPlan.IsProduct(table.TableName, project);

    /// <summary> The member of the React api module. </summary>
    public static IReadOnlyList<string> ReactApiLines(string restPath = "${apiUrl}") =>
    [
        $"  suggest: (term: string) => request<{Answer}>(`{restPath}/{SuggestWords.Route}?${{new URLSearchParams({{ {SuggestWords.TermParameter}: term }})}}`),",
    ];

    /// <summary> The state and the handlers of the React box; the term is sent after a short pause in typing. </summary>
    public static IReadOnlyList<string> ReactHandlers(string apiVar, string missing) =>
    [
        "",
        "  // a product table with SuggestTables: products, categories and manufacturers that match the typed text",
        "  const [suggestTerm, setSuggestTerm] = useState('');",
        $"  const [suggested, setSuggested] = useState<{Answer} | null>(null);",
        "  useEffect(() => {",
        "    const term = suggestTerm.trim();",
        "    if (!term) {",
        "      setSuggested(null);",
        "      return;",
        "    }",
        $"    const timer = setTimeout(() => {apiVar}.suggest(term).then(setSuggested).catch(() => setSuggested(null)), {DebounceMilliseconds});",
        "    return () => clearTimeout(timer);",
        "  }, [suggestTerm]);",
        $"  const chooseSuggested = (id: number | string) => {{ setSuggested(null); {apiVar}.getById(id as never).then(edit).catch(() => setError('{missing}')); }};",
    ];

    public static IReadOnlyList<string> ReactBox() =>
    [
        "",
        $"      <section aria-label=\"{BoxLabel}\">",
        $"        <input type=\"text\" placeholder=\"{SuggestWords.Placeholder}\" aria-label=\"{InputLabel}\" value={{suggestTerm}} onChange={{(event) => setSuggestTerm(event.target.value)}} />",
        "        {suggested && (suggested.products.length > 0 || suggested.categories.length > 0 || suggested.manufacturers.length > 0) && (",
        $"          <ul aria-label=\"{ListLabel}\">",
        "            {suggested.products.map((item) => (",
        "              <li key={`product${item.id}`}><button type=\"button\" onClick={() => chooseSuggested(item.id)}>{[item.code, item.title].filter(Boolean).join(' - ')}</button></li>",
        "            ))}",
        "            {suggested.categories.map((item) => (",
        $"              <li key={{`category${{item.id}}`}}><button type=\"button\" onClick={{() => setSuggestTerm(item.name ?? '')}}>{{item.name}} ({CategoryCaption})</button></li>",
        "            ))}",
        "            {suggested.manufacturers.map((name) => (",
        $"              <li key={{`manufacturer${{name}}`}}><button type=\"button\" onClick={{() => setSuggestTerm(name)}}>{{name}} ({ManufacturerCaption})</button></li>",
        "            ))}",
        "          </ul>",
        "        )}",
        "      </section>",
    ];

    /// <summary> The test of the box; <paramref name="routed"/> wraps the page in a router. <paramref name="gridKey"/> is the JSON name of the key, answered by the product that is opened. </summary>
    public static IReadOnlyList<string> ReactBoxTests(string apiVar, string pageName, bool routed, string gridKey) =>
    [
        "",
        "  it('offers matches while typing and opens the product that is chosen', async () => {",
        $"    const suggest = vi.spyOn({apiVar}, 'suggest').mockResolvedValue({TestAnswer} as never);",
        $"    const row = vi.spyOn({apiVar}, 'getById').mockResolvedValue({{ {gridKey}: 1 }} as never);",
        routed ? $"    render(<MemoryRouter><{pageName} /></MemoryRouter>);" : $"    render(<{pageName} />);",
        $"    fireEvent.change(await screen.findByLabelText('{InputLabel}'), {{ target: {{ value: ' wire ' }} }});",
        $"    expect(await screen.findByText('{TestRowText}')).toBeInTheDocument();",
        "    expect(suggest).toHaveBeenCalledWith('wire');",
        $"    expect(screen.getByText('Wire and Cable ({CategoryCaption})')).toBeInTheDocument();",
        $"    expect(screen.getByText('Southwire ({ManufacturerCaption})')).toBeInTheDocument();",
        $"    fireEvent.click(screen.getByText('{TestRowText}'));",
        "    await vi.waitFor(() => expect(row).toHaveBeenCalledWith(1));",
        "  });",
    ];

    private const string SuggestJson = "{ \\\"products\\\": [{ \\\"id\\\": 1, \\\"title\\\": \\\"Building Wire\\\", \\\"code\\\": \\\"NM-B-14/2\\\", \\\"picture\\\": null }], \\\"categories\\\": [{ \\\"id\\\": 2, \\\"name\\\": \\\"Wire and Cable\\\" }], \\\"manufacturers\\\": [\\\"Southwire\\\"] }";

    /// <summary> The member of the Angular service. </summary>
    public static IReadOnlyList<string> AngularServiceLines(string urlMember) =>
    [
        "",
        "    // a product table with SuggestTables: the products, categories and manufacturers that match the typed text",
        $"    suggest(term: string): Observable<{Answer}> {{",
        $"        return this.http.get<{Answer}>(`${{this.{urlMember}}}/{SuggestWords.Route}`, {{ params: {{ {SuggestWords.TermParameter}: term }} }});",
        "    }",
    ];

    public static IReadOnlyList<string> AngularBox() =>
    [
        "",
        $"    <!-- {BoxLabel} -->",
        $"    <section aria-label=\"{BoxLabel}\">",
        "        <div class=\"form-group form-group-search dept\">",
        $"            <input type=\"text\" class=\"form-control\" placeholder=\"{SuggestWords.Placeholder}\" aria-label=\"{InputLabel}\" [ngModel]=\"suggestTerm\" (ngModelChange)=\"typeSuggest($event)\" />",
        "        </div>",
        "        <ul *ngIf=\"suggested && (suggested.products.length > 0 || suggested.categories.length > 0 || suggested.manufacturers.length > 0)\" aria-label=\"" + ListLabel + "\">",
        "            <li *ngFor=\"let item of suggested.products\"><button class=\"btn btn-link\" type=\"button\" (click)=\"chooseSuggested(item.id)\">{{ suggestLabel(item) }}</button></li>",
        $"            <li *ngFor=\"let item of suggested.categories\"><button class=\"btn btn-link\" type=\"button\" (click)=\"typeSuggest(item.name ?? '')\">{{{{ item.name }}}} ({CategoryCaption})</button></li>",
        $"            <li *ngFor=\"let name of suggested.manufacturers\"><button class=\"btn btn-link\" type=\"button\" (click)=\"typeSuggest(name)\">{{{{ name }}}} ({ManufacturerCaption})</button></li>",
        "        </ul>",
        "    </section>",
    ];

    public static IReadOnlyList<string> AngularHandlers() =>
    [
        "",
        "  // a product table with SuggestTables: products, categories and manufacturers that match the typed text, offered after a short pause in typing",
        "  suggestTerm = '';",
        $"  suggested: {Answer} | null = null;",
        "  private suggestTimer: ReturnType<typeof setTimeout> | undefined;",
        "",
        "  typeSuggest(text: string): void {",
        "    this.suggestTerm = text;",
        "    clearTimeout(this.suggestTimer);",
        "    const term = text.trim();",
        "    if (!term) {",
        "      this.suggested = null;",
        "      return;",
        "    }",
        $"    this.suggestTimer = setTimeout(() => this.suggestNow(term), {DebounceMilliseconds});",
        "  }",
        "",
        "  suggestNow(term: string): void {",
        "    this.service.suggest(term).subscribe({",
        "      next: (found) => { this.suggested = found; },",
        "      error: () => { this.suggested = null; }",
        "    });",
        "  }",
        "",
        "  chooseSuggested(id: number | string): void {",
        "    this.suggested = null;",
        "    this.service.getById(id as never).subscribe({",
        "      next: (row) => this.edit(row),",
        "      error: (error) => this.showError('reading', error)",
        "    });",
        "  }",
        "",
        "  suggestLabel(item: { code: string | null; title: string | null }): string {",
        "    return [item.code, item.title].filter(Boolean).join(' - ');",
        "  }",
    ];

    public static string AngularBoxTest() =>
        "  it('offers matches while typing', () => {\n"
        + "    const http = TestBed.inject(HttpTestingController);\n"
        + "    component.suggestNow('wire');\n"
        + $"    http.expectOne((r) => r.url.endsWith('/{SuggestWords.Route}') && r.params.get('{SuggestWords.TermParameter}') === 'wire').flush({TestAnswer});\n"
        + $"    expect(component.suggestLabel(component.suggested!.products[0])).toBe('{TestRowText}');\n"
        + "    expect(component.suggested!.categories[0].name).toBe('Wire and Cable');\n"
        + "    expect(component.suggested!.manufacturers).toEqual(['Southwire']);\n"
        + "  });\n";

    public static IReadOnlyList<string> CsClientLines(string route) =>
    [
        "",
        "    // A product table with SuggestTables: the products, categories and manufacturers that match the typed text.",
        $"    public async Task<System.Text.Json.JsonElement> SuggestAsync(string term) => await (await http.GetAsync($\"{route}/{SuggestWords.Route}?{SuggestWords.TermParameter}={{Uri.EscapeDataString(term)}}\")).ReadAsync<System.Text.Json.JsonElement>();",
    ];

    public static IReadOnlyList<string> BlazorBox() =>
    [
        "",
        $"<section aria-label=\"{BoxLabel}\">",
        $"    <input type=\"text\" placeholder=\"{SuggestWords.Placeholder}\" aria-label=\"{InputLabel}\" value=\"@SuggestTerm\" @oninput=\"e => TypeSuggestAsync(e.Value?.ToString())\" />",
        "    @if (Suggested.Count > 0)",
        "    {",
        $"        <ul aria-label=\"{ListLabel}\">",
        "            @foreach (var item in Suggested)",
        "            {",
        "                <li><button type=\"button\" @onclick=\"() => ChooseSuggestedAsync(item)\">@item.Label</button></li>",
        "            }",
        "        </ul>",
        "    }",
        "</section>",
    ];

    /// <param name="keyType"> The C# type of the key. </param>
    /// <param name="awaitEdit"> True when the page's Edit is a Task (a page with child grids). </param>
    /// <param name="gone"> The sentence when the chosen product no longer exists. </param>
    public static IReadOnlyList<string> BlazorHandlers(string client, string keyType, bool awaitEdit, string gone) =>
    [
        "",
        "    // A product table with SuggestTables: products, categories and manufacturers that match the typed text, offered after a short pause in typing.",
        "    private sealed record SuggestItem(string Kind, string Key, string Text, string Label);",
        "",
        "    private string? SuggestTerm;",
        "    private List<SuggestItem> Suggested = [];",
        "    private CancellationTokenSource? suggestPause;",
        "",
        "    private async Task TypeSuggestAsync(string? text)",
        "    {",
        "        SuggestTerm = text;",
        "        suggestPause?.Cancel();",
        "        string term = (text ?? \"\").Trim();",
        "        if (term.Length == 0)",
        "        {",
        "            Suggested = [];",
        "            return;",
        "        }",
        "        var pause = suggestPause = new CancellationTokenSource();",
        "        try",
        "        {",
        $"            await Task.Delay({DebounceMilliseconds}, pause.Token);",
        $"            var found = await {client}.SuggestAsync(term);",
        "            var list = new List<SuggestItem>();",
        "            foreach (var product in found.GetProperty(\"products\").EnumerateArray())",
        "            {",
        "                string label = string.Join(\" - \", new[] { product.GetProperty(\"code\"), product.GetProperty(\"title\") }.Where(p => p.ValueKind == System.Text.Json.JsonValueKind.String).Select(p => p.GetString()));",
        "                list.Add(new SuggestItem(\"product\", product.GetProperty(\"id\").GetRawText(), \"\", label));",
        "            }",
        "            foreach (var category in found.GetProperty(\"categories\").EnumerateArray())",
        "            {",
        "                string name = category.GetProperty(\"name\").GetString() ?? \"\";",
        $"                list.Add(new SuggestItem(\"category\", \"\", name, name + \" ({CategoryCaption})\"));",
        "            }",
        "            foreach (var maker in found.GetProperty(\"manufacturers\").EnumerateArray())",
        "            {",
        "                string name = maker.GetString() ?? \"\";",
        $"                list.Add(new SuggestItem(\"manufacturer\", \"\", name, name + \" ({ManufacturerCaption})\"));",
        "            }",
        "            if (!pause.IsCancellationRequested)",
        "                Suggested = list;",
        "        }",
        "        catch (TaskCanceledException) { }",
        "        catch (Exception ex) when (ex is ApiException or HttpRequestException) { Suggested = []; }",
        "    }",
        "",
        "    private async Task ChooseSuggestedAsync(SuggestItem item)",
        "    {",
        "        Suggested = [];",
        "        if (item.Kind != \"product\")",
        "        {",
        "            await TypeSuggestAsync(item.Text);",
        "            return;",
        "        }",
        "        try",
        "        {",
        $"            {(awaitEdit ? "await " : "")}Edit(await {client}.GetAsync(System.Text.Json.JsonSerializer.Deserialize<{keyType}>(item.Key)!));",
        "        }",
        $"        catch (Exception ex) when (ex is ApiException or HttpRequestException) {{ message = \"{gone}\"; }}",
        "    }",
    ];

    public static string BlazorBoxTest() =>
        "\n"
        + "    [TestMethod]\n"
        + "    public void Offers_matches_while_typing()\n"
        + "    {\n"
        + $"        Api.Answer(\"/{SuggestWords.Route}\", \"{SuggestJson}\");\n"
        + "        var page = Open();\n"
        + $"        page.Find(\"[aria-label=\\\"{InputLabel}\\\"]\").Input(\"wire\");\n"
        + $"        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, \"{TestRowText}\"));\n"
        + $"        StringAssert.Contains(page.Markup, \"Wire and Cable ({CategoryCaption})\");\n"
        + $"        Assert.IsTrue(Api.Requests.Any(r => r.Path.Contains(\"/{SuggestWords.Route}?{SuggestWords.TermParameter}=wire\")));\n"
        + "    }\n"
        + "\n";
}
