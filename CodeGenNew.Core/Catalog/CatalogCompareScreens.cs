namespace CodeGenNew.Core.Catalog;

/// <summary> What <c>FacetCompare</c> adds to the catalog box of a product list: a Compare check box on each product of the page, a Compare button for two to six chosen products and a table with a row for each attribute
/// (the value of each product and a mark where they differ), read from <c>GET compare</c>. </summary>
public static class CatalogCompareScreens
{
    public const string Caption = "Compare";
    public const string TableLabel = "Comparison";
    public const string AttributeHeading = "Attribute";
    public const string DiffersText = "differs";
    public const string FailedText = "The products could not be compared.";

    public const string TestPage = "{ total: 2, page: 1, pageSize: 25, items: [{ id: 1, title: 'Building Wire', code: 'NM-B-14/2', detail: null }, { id: 2, title: 'Building Wire 12', code: 'NM-B-12/2', detail: null }] }";
    public const string TestAnswer = "{ products: [{ id: 1, title: 'Building Wire', code: 'NM-B-14/2' }, { id: 2, title: 'Building Wire 12', code: 'NM-B-12/2' }], attributes: [{ name: 'Color', values: ['White', 'Yellow'], differs: true }, { name: 'Voltage', values: ['600 V', '600 V'], differs: false }] }";
    public const string TestFirst = "NM-B-14/2 - Building Wire";
    public const string TestSecond = "NM-B-12/2 - Building Wire 12";

    private const string Answer = "{ products: { id: number | string; title: string | null; code: string | null }[]; attributes: { name: string; values: (string | null)[]; differs: boolean }[] }";

    public static IReadOnlyList<string> ReactApiLines(string restPath) =>
    [
        $"  catalogCompare: (ids: (number | string)[]) => request<{Answer}>(`{restPath}/{CatalogPlan.CompareRoute}?${{new URLSearchParams({{ ids: ids.join(',') }})}}`),",
    ];

    public static IReadOnlyList<string> ReactHandlers(string apiVar) =>
    [
        "  const [compareIds, setCompareIds] = useState<(number | string)[]>([]);",
        $"  const [comparison, setComparison] = useState<{Answer} | null>(null);",
        "  const [compareText, setCompareText] = useState('');",
        "  const toggleCompare = (id: number | string) => setCompareIds(compareIds.includes(id) ? compareIds.filter((chosen) => chosen !== id) : [...compareIds, id]);",
        $"  const runCompare = () => {apiVar}.catalogCompare(compareIds).then((answer) => {{ setComparison(answer); setCompareText(''); }}).catch(() => setCompareText('{FailedText}'));",
    ];

    /// <summary> The check box and the label of one product in the list. </summary>
    public const string ReactRow = "                <li key={item.id}><label><input type=\"checkbox\" aria-label={`" + Caption + " ${[item.code, item.title].filter(Boolean).join(' - ')}`} checked={compareIds.includes(item.id)} onChange={() => toggleCompare(item.id)} /> {[item.code, item.title].filter(Boolean).join(' - ')}</label></li>";

    public static IReadOnlyList<string> ReactPanel() =>
    [
        $"            <button type=\"button\" disabled={{compareIds.length < {CatalogPlan.MinCompare} || compareIds.length > {CatalogPlan.MaxCompare}}} onClick={{runCompare}}>{Caption}</button>",
        "            {compareText && <span role=\"alert\">{compareText}</span>}",
        "            {comparison && (",
        $"              <table aria-label=\"{TableLabel}\">",
        $"                <thead><tr><th>{AttributeHeading}</th>{{comparison.products.map((p) => <th key={{p.id}}>{{[p.code, p.title].filter(Boolean).join(' - ')}}</th>)}}<th></th></tr></thead>",
        "                <tbody>",
        "                  {comparison.attributes.map((row) => (",
        $"                    <tr key={{row.name}}><th scope=\"row\">{{row.name}}</th>{{row.values.map((value, index) => <td key={{index}}>{{value ?? ''}}</td>)}}<td>{{row.differs ? '{DiffersText}' : ''}}</td></tr>",
        "                  ))}",
        "                </tbody>",
        "              </table>",
        "            )}",
    ];

    public static IReadOnlyList<string> ReactBoxTests(string apiVar, string pageName, bool routed, string? gridKey) =>
    [
        "",
        "  it('compares the chosen products', async () => {",
        $"    vi.spyOn({apiVar}, 'catalogFacets').mockResolvedValue({CatalogScreens.TestFacets} as never);",
        $"    vi.spyOn({apiVar}, 'catalogNarrow').mockResolvedValue({TestPage} as never);",
        $"    const compare = vi.spyOn({apiVar}, 'catalogCompare').mockResolvedValue({TestAnswer} as never);",
        .. gridKey is null ? Array.Empty<string>() : [$"    vi.spyOn({apiVar}, 'getById').mockResolvedValue({{ {gridKey}: 1 }} as never);"],
        routed ? $"    render(<MemoryRouter><{pageName} /></MemoryRouter>);" : $"    render(<{pageName} />);",
        $"    fireEvent.click(await screen.findByText('{CatalogScreens.FindCaption}'));",
        $"    fireEvent.click(await screen.findByLabelText('{Caption} {TestFirst}'));",
        $"    expect(screen.getByText('{Caption}')).toBeDisabled();",
        $"    fireEvent.click(screen.getByLabelText('{Caption} {TestSecond}'));",
        $"    fireEvent.click(screen.getByText('{Caption}'));",
        "    expect(compare).toHaveBeenCalledWith([1, 2]);",
        "    expect(await screen.findByText('Yellow')).toBeInTheDocument();",
        $"    expect(screen.getByText('{DiffersText}')).toBeInTheDocument();",
        "  });",
    ];

    public static IReadOnlyList<string> AngularServiceLines(string urlMember) =>
    [
        "",
        $"    catalogCompare(ids: (number | string)[]): Observable<{Answer}> {{",
        $"        return this.http.get<{Answer}>(`${{this.{urlMember}}}/{CatalogPlan.CompareRoute}`, {{ params: {{ ids: ids.join(',') }} }});",
        "    }",
    ];

    public static IReadOnlyList<string> AngularHandlers() =>
    [
        "",
        "  compareIds: (number | string)[] = [];",
        $"  comparison: {Answer} | null = null;",
        "  compareText = '';",
        "",
        "  toggleCompare(id: number | string): void {",
        "    this.compareIds = this.compareIds.includes(id) ? this.compareIds.filter((chosen) => chosen !== id) : [...this.compareIds, id];",
        "  }",
        "",
        "  runCompare(): void {",
        "    this.service.catalogCompare(this.compareIds).subscribe({",
        "      next: (answer) => { this.comparison = answer; this.compareText = ''; },",
        $"      error: () => {{ this.compareText = '{FailedText}'; }}",
        "    });",
        "  }",
    ];

    public const string AngularRow = "                <li *ngFor=\"let item of facetRows.items\"><label><input type=\"checkbox\" [attr.aria-label]=\"'" + Caption + " ' + productLabel(item)\" [checked]=\"compareIds.includes(item.id)\" (change)=\"toggleCompare(item.id)\" /> {{ productLabel(item) }}</label></li>";

    public static IReadOnlyList<string> AngularPanel() =>
    [
        $"            <button class=\"btn btn-outline-secondary\" type=\"button\" [disabled]=\"compareIds.length < {CatalogPlan.MinCompare} || compareIds.length > {CatalogPlan.MaxCompare}\" (click)=\"runCompare()\"> {Caption} </button>",
        "            <span role=\"alert\" *ngIf=\"compareText\">{{ compareText }}</span>",
        $"            <table *ngIf=\"comparison\" aria-label=\"{TableLabel}\">",
        $"                <thead><tr><th>{AttributeHeading}</th><th *ngFor=\"let p of comparison.products\">{{{{ productLabel(p) }}}}</th><th></th></tr></thead>",
        "                <tbody>",
        $"                    <tr *ngFor=\"let row of comparison.attributes\"><th scope=\"row\">{{{{ row.name }}}}</th><td *ngFor=\"let value of row.values\">{{{{ value ?? '' }}}}</td><td>{{{{ row.differs ? '{DiffersText}' : '' }}}}</td></tr>",
        "                </tbody>",
        "            </table>",
    ];

    public static string AngularBoxTest() =>
        "  it('compares the chosen products', () => {\n"
        + "    const http = TestBed.inject(HttpTestingController);\n"
        + "    component.toggleCompare(1);\n"
        + "    component.toggleCompare(2);\n"
        + "    component.toggleCompare(2);\n"
        + "    expect(component.compareIds).toEqual([1]);\n"
        + "    component.toggleCompare(2);\n"
        + "    component.runCompare();\n"
        + $"    http.expectOne((r) => r.url.endsWith('/{CatalogPlan.CompareRoute}') && r.params.get('ids') === '1,2').flush({TestAnswer});\n"
        + "    expect(component.comparison?.attributes[0].differs).toBe(true);\n"
        + "    expect(component.comparison?.attributes[1].differs).toBe(false);\n"
        + "  });\n";

    public static IReadOnlyList<string> CsClientLines(string route) =>
    [
        "",
        $"    public async Task<System.Text.Json.JsonElement> CatalogCompareAsync(IEnumerable<string> ids) => await (await http.GetAsync($\"{route}/{CatalogPlan.CompareRoute}?ids={{Uri.EscapeDataString(string.Join(\",\", ids))}}\")).ReadAsync<System.Text.Json.JsonElement>();",
    ];

    public static IReadOnlyList<string> BlazorHandlers(string client) =>
    [
        "",
        "    private List<string> FacetKeys = [];",
        "    private readonly List<string> CompareKeys = [];",
        "    private List<string> CompareHeads = [];",
        "    private List<(string Name, List<string> Values, bool Differs)> CompareRows = [];",
        "    private string? CompareText;",
        "",
        "    private void ToggleCompare(string key)",
        "    {",
        "        if (!CompareKeys.Remove(key))",
        "            CompareKeys.Add(key);",
        "    }",
        "",
        "    private async Task CompareProductsAsync()",
        "    {",
        "        try",
        "        {",
        $"            var answer = await {client}.CatalogCompareAsync(CompareKeys);",
        "            CompareHeads = answer.GetProperty(\"products\").EnumerateArray().Select(p => string.Join(\" - \", new[] { p.GetProperty(\"code\"), p.GetProperty(\"title\") }.Where(v => v.ValueKind == System.Text.Json.JsonValueKind.String).Select(v => v.GetString()))).ToList();",
        "            CompareRows = answer.GetProperty(\"attributes\").EnumerateArray().Select(a => (a.GetProperty(\"name\").GetString() ?? \"\", a.GetProperty(\"values\").EnumerateArray().Select(v => v.ValueKind == System.Text.Json.JsonValueKind.String ? v.GetString()! : \"\").ToList(), a.GetProperty(\"differs\").GetBoolean())).ToList();",
        "            CompareText = null;",
        "        }",
        $"        catch (Exception ex) when (ex is ApiException or HttpRequestException) {{ CompareText = \"{FailedText}\"; }}",
        "    }",
    ];

    /// <summary> The line of the page's narrowing that keeps the key of each product of the page. </summary>
    public const string BlazorKeysLine = "            FacetKeys = rows.GetProperty(\"items\").EnumerateArray().Select(i => i.GetProperty(\"id\").ToString()).ToList();";

    /// <summary> The products of the page, each with its check box. </summary>
    public static readonly string[] BlazorRows =
    [
        "            @for (int at = 0; at < FacetLabels.Count; at++)",
        "            {",
        "                var index = at;",
        "                <li><label><input type=\"checkbox\" aria-label=\"@($\"" + Caption + " {FacetLabels[index]}\")\" checked=\"@CompareKeys.Contains(FacetKeys[index])\" @onchange=\"() => ToggleCompare(FacetKeys[index])\" /> @FacetLabels[index]</label></li>",
        "            }",
    ];

    public static IReadOnlyList<string> BlazorPanel() =>
    [
        $"        <button type=\"button\" disabled=\"@(CompareKeys.Count < {CatalogPlan.MinCompare} || CompareKeys.Count > {CatalogPlan.MaxCompare})\" @onclick=\"CompareProductsAsync\">{Caption}</button>",
        "        @if (CompareText is not null)",
        "        {",
        "            <span role=\"alert\">@CompareText</span>",
        "        }",
        "        @if (CompareRows.Count > 0)",
        "        {",
        $"            <table aria-label=\"{TableLabel}\">",
        $"                <thead><tr><th>{AttributeHeading}</th>@foreach (var head in CompareHeads) {{ <th>@head</th> }}<th></th></tr></thead>",
        "                <tbody>",
        "                    @foreach (var row in CompareRows)",
        "                    {",
        $"                        <tr><th scope=\"row\">@row.Name</th>@foreach (var value in row.Values) {{ <td>@value</td> }}<td>@(row.Differs ? \"{DiffersText}\" : \"\")</td></tr>",
        "                    }",
        "                </tbody>",
        "            </table>",
        "        }",
    ];

    private const string CompareJson = "{ \\\"products\\\": [{ \\\"id\\\": 1, \\\"title\\\": \\\"Building Wire\\\", \\\"code\\\": \\\"NM-B-14/2\\\" }, { \\\"id\\\": 2, \\\"title\\\": \\\"Building Wire 12\\\", \\\"code\\\": \\\"NM-B-12/2\\\" }], \\\"attributes\\\": [{ \\\"name\\\": \\\"Color\\\", \\\"values\\\": [\\\"White\\\", \\\"Yellow\\\"], \\\"differs\\\": true }] }";
    private const string TwoProductsJson = "{ \\\"total\\\": 2, \\\"page\\\": 1, \\\"pageSize\\\": 25, \\\"items\\\": [{ \\\"id\\\": 1, \\\"title\\\": \\\"Building Wire\\\", \\\"code\\\": \\\"NM-B-14/2\\\", \\\"detail\\\": null }, { \\\"id\\\": 2, \\\"title\\\": \\\"Building Wire 12\\\", \\\"code\\\": \\\"NM-B-12/2\\\", \\\"detail\\\": null }] }";

    /// <param name="row"> The expression of the JSON of one row in the generated test class: the grid reads each matching product by its key. </param>
    public static string BlazorBoxTest(string row) =>
        "\n"
        + "    [TestMethod]\n"
        + "    public void Compares_the_chosen_products()\n"
        + "    {\n"
        + $"        Api.Answer(\"/{CatalogPlan.FacetsRoute}\", \"{CatalogScreens.FacetsJson}\");\n"
        + $"        Api.Answer(\"/{CatalogPlan.NarrowRoute}\", \"{TwoProductsJson}\");\n"
        + $"        Api.Answer(\"/{CatalogPlan.CompareRoute}\", \"{CompareJson}\");\n"
        + $"        Api.Answer(\"/1\", {row});\n"
        + $"        Api.Answer(\"/2\", {row});\n"
        + "        var page = Open();\n"
        + $"        page.FindAll(\"button\").First(b => b.TextContent.Trim() == \"{CatalogScreens.FindCaption}\").Click();\n"
        + $"        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, \"{TestSecond}\"));\n"
        + $"        Assert.IsTrue(page.FindAll(\"button\").First(b => b.TextContent.Trim() == \"{Caption}\").HasAttribute(\"disabled\"));\n"
        + $"        page.Find(\"[aria-label=\\\"{Caption} {TestFirst}\\\"]\").Change(true);\n"
        + $"        page.Find(\"[aria-label=\\\"{Caption} {TestSecond}\\\"]\").Change(true);\n"
        + $"        page.FindAll(\"button\").First(b => b.TextContent.Trim() == \"{Caption}\").Click();\n"
        + "        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, \"Yellow\"));\n"
        + $"        StringAssert.Contains(page.Markup, \"{DiffersText}\");\n"
        + $"        Assert.IsTrue(Api.Requests.Any(r => r.Path.Contains(\"/{CatalogPlan.CompareRoute}?ids=1%2C2\")));\n"
        + "    }\n"
        + "\n";
}
