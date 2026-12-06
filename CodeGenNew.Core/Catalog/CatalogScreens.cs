namespace CodeGenNew.Core.Catalog;

/// <summary> What the list screen of a product table (<c>FacetTables</c>) adds: a "narrow by" box with a keyword, the facets (each attribute with its values and the number of products, a check box for each value) and the page of products that match,
/// read from <c>GET facets</c> and <c>GET narrow</c>. The words are here so every front end agrees. </summary>
public static class CatalogScreens
{
    public const string KeywordHint = "Keyword";
    public const string KeywordLabel = "Catalog keyword";
    public const string FindCaption = "Find products";
    public const string ClearCaption = "Clear filters";
    public const string ApplyCaption = "Apply ranges";
    public const string PreviousCaption = "Previous products";
    public const string NextCaption = "Next products";
    public const string BoxLabel = "Narrow by";
    public const string ResultLabel = "Catalog result";
    public const string ListLabel = "Matching products";
    public const string FailedText = "The catalog could not be read.";

    private const string Answer = "{ total: number; facets: { name: string; values: { value: string; count: number; selected: boolean }[]; min: number | null; max: number | null; selectedMin: number | null; selectedMax: number | null }[] }";
    private const string Page = "{ total: number; page: number; pageSize: number; items: { id: number | string; title: string | null; code: string | null; detail: string | null }[] }";

    public const string TestFacets = "{ total: 3, facets: [{ name: 'Material', values: [{ value: 'Copper', count: 3, selected: false }, { value: 'Steel', count: 1, selected: false }], min: null, max: null, selectedMin: null, selectedMax: null }, { name: 'Voltage', values: [{ value: '600 V', count: 3, selected: false }], min: 120, max: 600, selectedMin: null, selectedMax: null }] }";
    public const string TestPage = "{ total: 3, page: 1, pageSize: 25, items: [{ id: 1, title: 'Building Wire', code: 'NM-B-14/2', detail: null }] }";
    public const string TestCountText = "3 products";
    public const string TestRowText = "NM-B-14/2 - Building Wire";

    public static bool HasBox(TableModel table, ProjectSettings project) => CatalogPlan.IsProduct(table, project);

    /// <summary> <c>PageStrips</c>: the product list ends with the named strips of the home. </summary>
    public static bool ListStrips(TableModel table, ProjectSettings project) => HasBox(table, project) && Controls(table, project) is { Home.PageStrips: true };

    /// <summary> The sort choice and the page size of the box when <c>FacetListControls</c> is on; null otherwise. </summary>
    public static CatalogListControls? Controls(TableModel table, ProjectSettings project)
    {
        var shape = CatalogPlan.ForProduct(table, project);
        var list = CatalogListScreens.For(shape);
        if (shape?.Page is not null)
            list = (list ?? new CatalogListControls(false, false, false, Controls: false)) with { Page = true, View = CatalogViewPlan.For(table, project) };
        if (shape?.Home is { } home)
            list = (list ?? new CatalogListControls(false, false, false, Controls: false)) with { Home = home };
        return list;
    }

    private static bool Listed(CatalogListControls? list) => list is { Controls: true };

    private static bool Paged(CatalogListControls? list) => list is { Page: true };

    private static bool Homed(CatalogListControls? list) => list is { Home: not null };

    public static IReadOnlyList<string> ReactApiLines(string restPath = "${apiUrl}", bool compare = false, CatalogListControls? list = null)
    {
        IReadOnlyList<string> lines = ReactApiLinesBase(restPath, compare);
        if (Listed(list))
            lines = list!.Categories ? CatalogCategoryScreens.ReactApi(CatalogListScreens.ReactApi(lines), restPath) : CatalogListScreens.ReactApi(lines);
        lines = Paged(list) ? CatalogPageScreens.ReactApi(lines, restPath) : lines;
        return CatalogAvailabilityScreens.Types(Homed(list) ? CatalogHomeScreens.ReactApi(lines, restPath, list!.Home!) : lines, list);
    }

    public static IReadOnlyList<string> ReactHandlers(string apiVar, string? setList = null, bool compare = false, CatalogListControls? list = null)
    {
        IReadOnlyList<string> lines = ReactHandlersBase(apiVar, setList, compare);
        if (Listed(list))
            lines = list!.Categories ? CatalogCategoryScreens.ReactHandlers(CatalogListScreens.ReactHandlers(lines), apiVar) : CatalogListScreens.ReactHandlers(lines);
        return CatalogAvailabilityScreens.Types(Paged(list) ? CatalogPageScreens.ReactHandlers(lines, apiVar) : lines, list);
    }

    /// <param name="addNew"> The Add New button (with its write-role gate) when it sits on the row of the Find products button, null when the page's heading holds it. </param>
    public static IReadOnlyList<string> ReactBox(bool compare = false, CatalogListControls? list = null, string? addNew = null)
    {
        IReadOnlyList<string> lines = ReactBoxBase(compare, addNew);
        if (Listed(list))
            lines = list!.Categories ? CatalogCategoryScreens.ReactBox(CatalogListScreens.ReactBox(lines, list)) : CatalogListScreens.ReactBox(lines, list);
        return CatalogAvailabilityScreens.ReactBox(Paged(list) ? CatalogPageScreens.ReactBox(lines, list!.View) : lines, list);
    }

    /// <summary> The Recently Viewed strip of the product page setting, for the page to write after its Rows per page box; empty without the page. </summary>
    public static IReadOnlyList<string> ReactRecentlyViewed(CatalogListControls? list) => Paged(list) ? CatalogPageScreens.ReactRecentlyViewed() : Array.Empty<string>();

    public static IReadOnlyList<string> ReactBoxTests(string apiVar, string pageName, bool routed = false, string? gridKey = null, bool compare = false, CatalogListControls? list = null)
    {
        IReadOnlyList<string> lines = ReactBoxTestsBase(apiVar, pageName, routed, gridKey, compare);
        if (Listed(list))
        {
            lines = CatalogListScreens.ReactTests(lines, apiVar, pageName, routed, gridKey);
            if (list!.Categories)
                lines = CatalogCategoryScreens.ReactTests(lines, apiVar, pageName, routed, gridKey);
        }
        return Paged(list) ? CatalogPageScreens.ReactTests(lines, apiVar, pageName, routed, gridKey) : lines;
    }

    public static IReadOnlyList<string> AngularServiceLines(string urlMember, bool compare = false, CatalogListControls? list = null)
    {
        IReadOnlyList<string> lines = AngularServiceLinesBase(urlMember, compare);
        if (Listed(list))
            lines = list!.Categories ? CatalogCategoryScreens.AngularService(CatalogListScreens.AngularService(lines), urlMember) : CatalogListScreens.AngularService(lines);
        lines = Paged(list) ? CatalogPageScreens.AngularService(lines, urlMember) : lines;
        return CatalogAvailabilityScreens.Types(Homed(list) ? CatalogHomeScreens.AngularService(lines, urlMember, list!.Home!) : lines, list);
    }

    public static IReadOnlyList<string> AngularBox(bool compare = false, CatalogListControls? list = null)
    {
        IReadOnlyList<string> lines = AngularBoxBase(compare);
        if (Listed(list))
            lines = list!.Categories ? CatalogCategoryScreens.AngularBox(CatalogListScreens.AngularBox(lines, list)) : CatalogListScreens.AngularBox(lines, list);
        return CatalogAvailabilityScreens.AngularBox(Paged(list) ? CatalogPageScreens.AngularBox(lines, list!.View) : lines, list);
    }

    public static IReadOnlyList<string> AngularHandlers(bool paged = true, bool compare = false, CatalogListControls? list = null)
    {
        IReadOnlyList<string> lines = AngularHandlersBase(paged, compare);
        if (Listed(list))
            lines = list!.Categories ? CatalogCategoryScreens.AngularHandlers(CatalogListScreens.AngularHandlers(lines)) : CatalogListScreens.AngularHandlers(lines);
        return CatalogAvailabilityScreens.Types(Paged(list) ? CatalogPageScreens.AngularHandlers(lines, list!.View) : lines, list);
    }

    public static string AngularBoxTest(string keyProp, bool compare = false, CatalogListControls? list = null) =>
        AngularBoxTestBase(keyProp, compare) + (Listed(list) ? CatalogListScreens.AngularTest(keyProp) + (list!.Categories ? CatalogCategoryScreens.AngularTest(keyProp) : "") : "") + (Paged(list) ? CatalogPageScreens.AngularTest() : "");

    public static IReadOnlyList<string> CsClientLines(string route, bool compare = false, CatalogListControls? list = null)
    {
        IReadOnlyList<string> lines = CsClientLinesBase(route, compare);
        if (Listed(list))
            lines = list!.Categories ? CatalogCategoryScreens.Client(CatalogListScreens.Client(lines), route) : CatalogListScreens.Client(lines);
        lines = Paged(list) ? CatalogPageScreens.Client(lines, route) : lines;
        return Homed(list) ? CatalogHomeScreens.Client(lines, route, list!.Home!) : lines;
    }

    public static IReadOnlyList<string> BlazorBox(bool compare = false, CatalogListControls? list = null)
    {
        IReadOnlyList<string> lines = BlazorBoxBase(compare);
        if (Listed(list))
            lines = list!.Categories ? CatalogCategoryScreens.BlazorBox(CatalogListScreens.BlazorBox(lines, list)) : CatalogListScreens.BlazorBox(lines, list);
        return Paged(list) ? CatalogPageScreens.BlazorBox(lines, compare, list!.View) : lines;
    }

    public static IReadOnlyList<string> BlazorHandlers(string client, string keyType, bool named, bool compare = false, CatalogListControls? list = null)
    {
        IReadOnlyList<string> lines = BlazorHandlersBase(client, keyType, named, compare);
        if (Listed(list))
            lines = list!.Categories ? CatalogCategoryScreens.BlazorHandlers(CatalogListScreens.BlazorHandlers(lines)) : CatalogListScreens.BlazorHandlers(lines);
        return CatalogAvailabilityScreens.BlazorHandlers(Paged(list) ? CatalogPageScreens.BlazorHandlers(lines, client, compare, list!.View) : lines, list);
    }

    public static string BlazorBoxTest(string row, bool compare = false, CatalogListControls? list = null, string route = "") =>
        BlazorBoxTestBase(row, compare) + (Listed(list) ? CatalogListScreens.BlazorTest(row, route) + (list!.Categories ? CatalogCategoryScreens.BlazorTest(row) : "") : "") + (Paged(list) ? CatalogPageScreens.BlazorTest(row) : "");

    /// <summary> The members of the React api module. </summary>
    private static IReadOnlyList<string> ReactApiLinesBase(string restPath = "${apiUrl}", bool compare = false) =>
    [
        $"  catalogFacets: (query: string, filters: string[], ranges: string[]) => request<{Answer}>(`{restPath}/{CatalogPlan.FacetsRoute}?${{new URLSearchParams([...(query ? [['q', query]] : []), ...filters.map((f) => ['filter', f]), ...ranges.map((r) => ['range', r])])}}`),",
        $"  catalogNarrow: (query: string, filters: string[], page: number, ranges: string[]) => request<{Page}>(`{restPath}/{CatalogPlan.NarrowRoute}?${{new URLSearchParams([...(query ? [['q', query]] : []), ...filters.map((f) => ['filter', f]), ...ranges.map((r) => ['range', r]), ['page', String(page)]])}}`),",
        .. compare ? CatalogCompareScreens.ReactApiLines(restPath) : Array.Empty<string>(),
    ];

    /// <summary> The state and the handlers of the React box. <paramref name="setList"/> is the setter of the grid's rows (a page over the REST routes): the matching products are then also the rows of the grid, read by key; null leaves the grid alone (the OData page). </summary>
    private static IReadOnlyList<string> ReactHandlersBase(string apiVar, string? setList = null, bool compare = false) =>
    [
        "",
        "  // a product table with attributes (FacetTables): a keyword, the facets (each attribute with its values and counts, and a range for a numeric one) and the page of products that match",
        "  const [facetQuery, setFacetQuery] = useState('');",
        "  const [facetFilters, setFacetFilters] = useState<string[]>([]);",
        "  const [facetRanges, setFacetRanges] = useState<Record<string, { min: string; max: string }>>({});",
        $"  const [facetData, setFacetData] = useState<{Answer} | null>(null);",
        $"  const [facetRows, setFacetRows] = useState<{Page} | null>(null);",
        "  const [facetText, setFacetText] = useState('');",
        "  const rangeParams = () => Object.entries(facetRanges).filter(([, r]) => r.min || r.max).map(([name, r]) => `${name}:${r.min}:${r.max}`);",
        "  const narrowBy = (query: string, filters: string[], pageNumber: number) => {",
        "    const ranges = rangeParams();",
        $"    Promise.all([{apiVar}.catalogFacets(query, filters, ranges), {apiVar}.catalogNarrow(query, filters, pageNumber, ranges)])",
        "      .then(([facets, rows]) => {",
        "        setFacetData(facets);",
        "        setFacetRows(rows);",
        "        setFacetText('');",
        .. setList is null ? Array.Empty<string>() :
        [
            $"        Promise.all(rows.items.map((item) => {apiVar}.getById(item.id as never)))",
            $"          .then((found) => {{ {setList}(found); setPage(1); setTotalPages(1); }})",
            $"          .catch(() => setFacetText('{FailedText}'));",
        ],
        "      })",
        $"      .catch(() => setFacetText('{FailedText}'));",
        "  };",
        "  const findProducts = () => narrowBy(facetQuery.trim(), facetFilters, 1);",
        "  const toggleFacet = (name: string, value: string) => {",
        "    const chosen = `${name}:${value}`;",
        "    const next = facetFilters.includes(chosen) ? facetFilters.filter((f) => f !== chosen) : [...facetFilters, chosen];",
        "    setFacetFilters(next);",
        "    narrowBy(facetQuery.trim(), next, 1);",
        "  };",
        "  const changeRange = (name: string, edge: 'min' | 'max', value: string) => setFacetRanges({ ...facetRanges, [name]: { ...(facetRanges[name] ?? { min: '', max: '' }), [edge]: value } });",
        $"  const clearFacets = () => {{ setFacetFilters([]); setFacetRanges({{}}); setFacetQuery(''); setFacetData(null); setFacetRows(null); setFacetText(''); {(setList is null ? "" : "load(); ")}}};",
        .. compare ? CatalogCompareScreens.ReactHandlers(apiVar) : Array.Empty<string>(),
    ];

    private static IReadOnlyList<string> ReactBoxBase(bool compare = false, string? addNew = null) =>
    [
        "",
        $"      <section aria-label=\"{BoxLabel}\">",
        $"        <input type=\"text\" placeholder=\"{KeywordHint}\" aria-label=\"{KeywordLabel}\" value={{facetQuery}} onChange={{(event) => setFacetQuery(event.target.value)}} />",
        $"        <button type=\"button\" onClick={{findProducts}}>{FindCaption}</button>",
        $"        <button type=\"button\" onClick={{findProducts}}>{ApplyCaption}</button>",
        $"        <button type=\"button\" onClick={{clearFacets}}>{ClearCaption}</button>",
        .. addNew is null ? Array.Empty<string>() : [$"        {addNew}"],
        "        {facetText && <span role=\"alert\">{facetText}</span>}",
        "        {facetData && (",
        "          <div>",
        $"            <p role=\"status\" aria-label=\"{ResultLabel}\">{{facetData.total}} products</p>",
        "            {facetData.facets.map((group) => (",
        "              <fieldset key={group.name}>",
        "                <legend>{group.name}</legend>",
        "                {group.values.map((v) => (",
        "                  <label key={v.value}>",
        "                    <input type=\"checkbox\" aria-label={`${group.name}: ${v.value}`} checked={v.selected} onChange={() => toggleFacet(group.name, v.value)} />",
        "                    {' '}{v.value} ({v.count})",
        "                  </label>",
        "                ))}",
        "                {group.min !== null && group.max !== null && (",
        "                  <span>",
        "                    <input type=\"number\" aria-label={`${group.name} from`} placeholder={String(group.min)} value={facetRanges[group.name]?.min ?? ''} onChange={(event) => changeRange(group.name, 'min', event.target.value)} />",
        "                    <input type=\"number\" aria-label={`${group.name} to`} placeholder={String(group.max)} value={facetRanges[group.name]?.max ?? ''} onChange={(event) => changeRange(group.name, 'max', event.target.value)} />",
        "                  </span>",
        "                )}",
        "              </fieldset>",
        "            ))}",
        "          </div>",
        "        )}",
        "        {facetRows && (",
        "          <div>",
        $"            <ul aria-label=\"{ListLabel}\">",
        "              {facetRows.items.map((item) => (",
        compare ? CatalogCompareScreens.ReactRow : "                <li key={item.id}>{[item.code, item.title].filter(Boolean).join(' - ')}</li>",
        "              ))}",
        "            </ul>",
        $"            <button type=\"button\" disabled={{facetRows.page <= 1}} onClick={{() => narrowBy(facetQuery.trim(), facetFilters, facetRows.page - 1)}}>{PreviousCaption}</button>",
        $"            <button type=\"button\" disabled={{facetRows.page * facetRows.pageSize >= facetRows.total}} onClick={{() => narrowBy(facetQuery.trim(), facetFilters, facetRows.page + 1)}}>{NextCaption}</button>",
        .. compare ? CatalogCompareScreens.ReactPanel() : Array.Empty<string>(),
        "          </div>",
        "        )}",
        "      </section>",
    ];

    /// <summary> The test of the box; <paramref name="routed"/> wraps the page in a router (the master-detail page links to its detail pages). </summary>
    /// <param name="gridKey"> The JSON name of the key when the grid takes the filters: the test then answers the row of a product by key. </param>
    private static IReadOnlyList<string> ReactBoxTestsBase(string apiVar, string pageName, bool routed = false, string? gridKey = null, bool compare = false) =>
    [
        "",
        "  it('narrows the catalog by facets', async () => {",
        $"    const facets = vi.spyOn({apiVar}, 'catalogFacets').mockResolvedValue({TestFacets} as never);",
        $"    const narrow = vi.spyOn({apiVar}, 'catalogNarrow').mockResolvedValue({TestPage} as never);",
        .. gridKey is null ? Array.Empty<string>() : [$"    const row = vi.spyOn({apiVar}, 'getById').mockResolvedValue({{ {gridKey}: 1 }} as never);"],
        routed ? $"    render(<MemoryRouter><{pageName} /></MemoryRouter>);" : $"    render(<{pageName} />);",
        $"    fireEvent.change(await screen.findByLabelText('{KeywordLabel}'), {{ target: {{ value: ' romex ' }} }});",
        $"    fireEvent.click(screen.getByText('{FindCaption}'));",
        "    expect(facets).toHaveBeenCalledWith('romex', [], []);",
        $"    expect(await screen.findByText('{TestCountText}')).toBeInTheDocument();",
        $"    expect(await screen.findByText('{TestRowText}')).toBeInTheDocument();",
        "    fireEvent.click(await screen.findByLabelText('Material: Copper'));",
        "    expect(narrow).toHaveBeenLastCalledWith('romex', ['Material:Copper'], 1, []);",
        "    fireEvent.change(await screen.findByLabelText('Voltage from'), { target: { value: '100' } });",
        "    fireEvent.change(screen.getByLabelText('Voltage to'), { target: { value: '300' } });",
        $"    fireEvent.click(screen.getByText('{ApplyCaption}'));",
        "    expect(narrow).toHaveBeenLastCalledWith('romex', ['Material:Copper'], 1, ['Voltage:100:300']);",
        .. gridKey is null ? Array.Empty<string>() : [$"    await vi.waitFor(() => expect(row).toHaveBeenCalledWith(1));"],
        "  });",
        .. compare ? CatalogCompareScreens.ReactBoxTests(apiVar, pageName, routed, gridKey) : Array.Empty<string>(),
    ];

    public const string NarrowByCaption = "Narrow by";
    public const string ProductsCaption = "products";
    internal const string FacetsJson = "{ \\\"total\\\": 3, \\\"facets\\\": [{ \\\"name\\\": \\\"Voltage\\\", \\\"min\\\": 120, \\\"max\\\": 600, \\\"values\\\": [{ \\\"value\\\": \\\"600 V\\\", \\\"count\\\": 3, \\\"selected\\\": false }] }, { \\\"name\\\": \\\"Gauge\\\", \\\"values\\\": [] }, { \\\"name\\\": \\\"Material\\\", \\\"values\\\": [{ \\\"value\\\": \\\"Copper\\\", \\\"count\\\": 3, \\\"selected\\\": false }, { \\\"value\\\": \\\"Steel\\\", \\\"count\\\": 1, \\\"selected\\\": false }] }] }";
    internal const string PageJson = "{ \\\"total\\\": 3, \\\"page\\\": 1, \\\"pageSize\\\": 25, \\\"items\\\": [{ \\\"id\\\": 1, \\\"title\\\": \\\"Building Wire\\\", \\\"code\\\": \\\"NM-B-14/2\\\", \\\"detail\\\": null }] }";

    private static IReadOnlyList<string> AngularServiceLinesBase(string urlMember, bool compare = false) =>
    [
        "",
        "    // a product table with attributes (FacetTables): the facets and the page of products that match",
        $"    catalogFacets(query: string, filters: string[], ranges: string[] = []): Observable<{Answer}> {{",
        $"        return this.http.get<{Answer}>(`${{this.{urlMember}}}/{CatalogPlan.FacetsRoute}`, {{ params: {{ ...(query ? {{ q: query }} : {{}}), filter: filters, range: ranges }} }});",
        "    }",
        "",
        $"    catalogNarrow(query: string, filters: string[], page: number, ranges: string[] = []): Observable<{Page}> {{",
        $"        return this.http.get<{Page}>(`${{this.{urlMember}}}/{CatalogPlan.NarrowRoute}`, {{ params: {{ ...(query ? {{ q: query }} : {{}}), filter: filters, range: ranges, page: String(page) }} }});",
        "    }",
        .. compare ? CatalogCompareScreens.AngularServiceLines(urlMember) : Array.Empty<string>(),
    ];

    private static IReadOnlyList<string> AngularBoxBase(bool compare = false) =>
    [
        "",
        $"    <!-- {BoxLabel} -->",
        $"    <section aria-label=\"{BoxLabel}\">",
        "        <div class=\"form-group form-group-search dept\">",
        $"            <input type=\"text\" class=\"form-control\" placeholder=\"{KeywordHint}\" aria-label=\"{KeywordLabel}\" [(ngModel)]=\"facetQuery\" />",
        $"            <button class=\"btn btn-outline-secondary\" type=\"button\" (click)=\"findProducts()\"> {FindCaption} </button>",
        $"            <button class=\"btn btn-outline-secondary\" type=\"button\" (click)=\"findProducts()\"> {ApplyCaption} </button>",
        $"            <button class=\"btn btn-outline-secondary\" type=\"button\" (click)=\"clearFacets()\"> {ClearCaption} </button>",
        "            <span role=\"alert\" *ngIf=\"facetText\">{{ facetText }}</span>",
        "        </div>",
        "        <div *ngIf=\"facetData\">",
        $"            <p role=\"status\" aria-label=\"{ResultLabel}\">{{{{ facetData.total }}}} {ProductsCaption}</p>",
        "            <fieldset *ngFor=\"let group of facetData.facets\">",
        "                <legend>{{ group.name }}</legend>",
        "                <label *ngFor=\"let v of group.values\">",
        "                    <input type=\"checkbox\" [attr.aria-label]=\"group.name + ': ' + v.value\" [checked]=\"v.selected\" (change)=\"toggleFacet(group.name, v.value)\" />",
        "                    {{ v.value }} ({{ v.count }})",
        "                </label>",
        "                <span *ngIf=\"group.min !== null && group.max !== null\">",
        "                    <input type=\"number\" class=\"form-control\" [attr.aria-label]=\"group.name + ' from'\" [placeholder]=\"'' + group.min\" [ngModel]=\"facetRanges[group.name]?.min ?? ''\" (ngModelChange)=\"changeRange(group.name, 'min', $event)\" />",
        "                    <input type=\"number\" class=\"form-control\" [attr.aria-label]=\"group.name + ' to'\" [placeholder]=\"'' + group.max\" [ngModel]=\"facetRanges[group.name]?.max ?? ''\" (ngModelChange)=\"changeRange(group.name, 'max', $event)\" />",
        "                </span>",
        "            </fieldset>",
        "        </div>",
        "        <div *ngIf=\"facetRows\">",
        $"            <ul aria-label=\"{ListLabel}\">",
        compare ? CatalogCompareScreens.AngularRow : "                <li *ngFor=\"let item of facetRows.items\">{{ productLabel(item) }}</li>",
        "            </ul>",
        $"            <button class=\"btn btn-outline-secondary\" type=\"button\" [disabled]=\"facetRows.page <= 1\" (click)=\"previousProducts()\"> {PreviousCaption} </button>",
        $"            <button class=\"btn btn-outline-secondary\" type=\"button\" [disabled]=\"facetRows.page * facetRows.pageSize >= facetRows.total\" (click)=\"nextProducts()\"> {NextCaption} </button>",
        .. compare ? CatalogCompareScreens.AngularPanel() : Array.Empty<string>(),
        "        </div>",
        "    </section>",
    ];

    /// <param name="paged"> True for a paged screen: the grid then takes the matching products (read by key) and the paginator shows their count. </param>
    private static IReadOnlyList<string> AngularHandlersBase(bool paged = true, bool compare = false) =>
    [
        "",
        "  // a product table with attributes (FacetTables): a keyword, the facets (each attribute with its values and counts, and a range for a numeric one) and the page of products that match; the grid shows those products",
        "  facetQuery = '';",
        "  facetFilters: string[] = [];",
        "  facetRanges: Record<string, { min: string; max: string }> = {};",
        $"  facetData: {Answer} | null = null;",
        $"  facetRows: {Page} | null = null;",
        "  facetText = '';",
        "",
        "  private rangeParams(): string[] {",
        "    return Object.entries(this.facetRanges).filter(([, r]) => r.min || r.max).map(([name, r]) => `${name}:${r.min}:${r.max}`);",
        "  }",
        "",
        "  narrowBy(pageNumber: number): void {",
        "    const query = this.facetQuery.trim();",
        "    const ranges = this.rangeParams();",
        "    this.service.catalogFacets(query, this.facetFilters, ranges).subscribe({",
        "      next: (facets) => { this.facetData = facets; this.facetText = ''; },",
        $"      error: () => {{ this.facetText = '{FailedText}'; }}",
        "    });",
        "    this.service.catalogNarrow(query, this.facetFilters, pageNumber, ranges).subscribe({",
        "      next: (rows) => { this.facetRows = rows; this.showMatching(rows.items.map((item) => item.id)); },",
        $"      error: () => {{ this.facetText = '{FailedText}'; }}",
        "    });",
        "  }",
        "",
        "  /** The grid shows the matching products: each is read by its key. */",
        "  private showMatching(ids: (number | string)[]): void {",
        "    if (ids.length === 0) {",
        "      this.rows = [];",
        .. paged ? ["        this.totalCount = 0;", "        this.pageIndex = 0;"] : Array.Empty<string>(),
        "      return;",
        "    }",
        "    forkJoin(ids.map((id) => this.service.getById(id as never))).subscribe({",
        "      next: (found) => {",
        "        this.rows = found;",
        .. paged ? ["        this.totalCount = found.length;", "        this.pageIndex = 0;"] : Array.Empty<string>(),
        "      },",
        $"      error: () => {{ this.facetText = '{FailedText}'; }}",
        "    });",
        "  }",
        "",
        "  findProducts(): void {",
        "    this.narrowBy(1);",
        "  }",
        "",
        "  toggleFacet(name: string, value: string): void {",
        "    const chosen = `${name}:${value}`;",
        "    this.facetFilters = this.facetFilters.includes(chosen) ? this.facetFilters.filter((f) => f !== chosen) : [...this.facetFilters, chosen];",
        "    this.narrowBy(1);",
        "  }",
        "",
        "  changeRange(name: string, edge: 'min' | 'max', value: string | number | null): void {",
        "    this.facetRanges = { ...this.facetRanges, [name]: { ...(this.facetRanges[name] ?? { min: '', max: '' }), [edge]: value === null ? '' : String(value) } };",
        "  }",
        "",
        "  clearFacets(): void {",
        "    this.facetFilters = [];",
        "    this.facetRanges = {};",
        "    this.facetQuery = '';",
        "    this.facetData = null;",
        "    this.facetRows = null;",
        "    this.facetText = '';",
        .. paged ? ["    this.pageIndex = 0;"] : Array.Empty<string>(),
        "    this.load();",
        "  }",
        "",
        "  previousProducts(): void {",
        "    if (this.facetRows) { this.narrowBy(this.facetRows.page - 1); }",
        "  }",
        "",
        "  nextProducts(): void {",
        "    if (this.facetRows) { this.narrowBy(this.facetRows.page + 1); }",
        "  }",
        "",
        "  productLabel(item: { code: string | null; title: string | null }): string {",
        "    return [item.code, item.title].filter(Boolean).join(' - ');",
        "  }",
        .. compare ? CatalogCompareScreens.AngularHandlers() : Array.Empty<string>(),
    ];

    /// <summary> The imports the handlers need. </summary>
    public const string AngularImport = "import { forkJoin } from 'rxjs';";

    /// <param name="keyProp"> The property that holds the key of a row: the grid reads each matching product by it. </param>
    private static string AngularBoxTestBase(string keyProp, bool compare = false) =>
        "  it('narrows the catalog by facets', () => {\n"
        + "    const http = TestBed.inject(HttpTestingController);\n"
        + $"    const answer = (route: string, check: (r: {{ params: {{ get(name: string): string | null; getAll(name: string): string[] | null }} }}) => boolean, body: object) => http.expectOne((r) => r.url.endsWith('/' + route) && check(r)).flush(body);\n"
        + $"    const row = () => http.expectOne((r) => r.url.endsWith('/1') || r.url.endsWith('(1)')).flush({{ {keyProp}: 1 }});\n"
        + "    component.facetQuery = ' romex ';\n"
        + "    component.findProducts();\n"
        + $"    answer('{CatalogPlan.FacetsRoute}', (r) => r.params.get('q') === 'romex', {TestFacets});\n"
        + $"    answer('{CatalogPlan.NarrowRoute}', (r) => r.params.get('page') === '1', {TestPage});\n"
        + "    row();\n"
        + "    expect(component.facetData?.total).toBe(3);\n"
        + $"    expect(component.productLabel(component.facetRows!.items[0])).toBe('{TestRowText}');\n"
        + "    expect(component.rows.length).toBe(1);\n"
        + "    component.toggleFacet('Material', 'Copper');\n"
        + $"    answer('{CatalogPlan.FacetsRoute}', (r) => r.params.getAll('filter')?.[0] === 'Material:Copper', {TestFacets});\n"
        + $"    answer('{CatalogPlan.NarrowRoute}', (r) => r.params.getAll('filter')?.[0] === 'Material:Copper', {TestPage});\n"
        + "    row();\n"
        + "    expect(component.facetFilters).toEqual(['Material:Copper']);\n"
        + "    component.changeRange('Voltage', 'min', '100');\n"
        + "    component.changeRange('Voltage', 'max', 300);\n"
        + "    component.findProducts();\n"
        + $"    answer('{CatalogPlan.FacetsRoute}', (r) => r.params.getAll('range')?.[0] === 'Voltage:100:300', {TestFacets});\n"
        + $"    answer('{CatalogPlan.NarrowRoute}', (r) => r.params.getAll('range')?.[0] === 'Voltage:100:300', {TestPage});\n"
        + "    row();\n"
        + "  });\n"
        + (compare ? "\n" + CatalogCompareScreens.AngularBoxTest() : "");

    private static IReadOnlyList<string> CsClientLinesBase(string route, bool compare = false) =>
    [
        "",
        "    // A product table with attributes (FacetTables): the facets and the page of products that match.",
        "    private static string CatalogQuery(string query, IEnumerable<string> filters, IEnumerable<string>? ranges, int? page = null)",
        "    {",
        "        var parts = new List<string>();",
        "        if (!string.IsNullOrEmpty(query))",
        "            parts.Add(\"q=\" + Uri.EscapeDataString(query));",
        "        parts.AddRange(filters.Select(f => \"filter=\" + Uri.EscapeDataString(f)));",
        "        parts.AddRange((ranges ?? []).Select(r => \"range=\" + Uri.EscapeDataString(r)));",
        "        if (page is not null)",
        "            parts.Add(\"page=\" + page);",
        "        return parts.Count == 0 ? \"\" : \"?\" + string.Join(\"&\", parts);",
        "    }",
        "",
        $"    public async Task<System.Text.Json.JsonElement> CatalogFacetsAsync(string query, IEnumerable<string> filters, IEnumerable<string>? ranges = null) => await (await http.GetAsync($\"{route}/{CatalogPlan.FacetsRoute}{{CatalogQuery(query, filters, ranges)}}\")).ReadAsync<System.Text.Json.JsonElement>();",
        "",
        $"    public async Task<System.Text.Json.JsonElement> CatalogNarrowAsync(string query, IEnumerable<string> filters, int page, IEnumerable<string>? ranges = null, int? pageSize = null) => await (await http.GetAsync($\"{route}/{CatalogPlan.NarrowRoute}{{CatalogQuery(query, filters, ranges, page)}}{{(pageSize is null ? \"\" : \"&pageSize=\" + pageSize)}}\")).ReadAsync<System.Text.Json.JsonElement>();",
        .. compare ? CatalogCompareScreens.CsClientLines(route) : Array.Empty<string>(),
    ];

    private const string ChoicesCs = "{0}.GetProperty(\"facets\").EnumerateArray().SelectMany(g => g.GetProperty(\"values\").EnumerateArray().Select(v => new CatalogChoice(g.GetProperty(\"name\").GetString()!, v.GetProperty(\"value\").GetString()!, v.GetProperty(\"count\").GetInt32(), v.GetProperty(\"selected\").GetBoolean()))).ToList()";
    private const string LabelsCs = "{0}.GetProperty(\"items\").EnumerateArray().Select(i => string.Join(\" - \", new[] { i.GetProperty(\"code\"), i.GetProperty(\"title\") }.Where(p => p.ValueKind == System.Text.Json.JsonValueKind.String).Select(p => p.GetString()!))).ToList()";

    private static IReadOnlyList<string> BlazorBoxBase(bool compare = false) =>
    [
        "",
        $"<section aria-label=\"{BoxLabel}\">",
        $"    <input type=\"text\" placeholder=\"{KeywordHint}\" aria-label=\"{KeywordLabel}\" @bind=\"FacetQuery\" @bind:event=\"oninput\" />",
        $"    <button type=\"button\" @onclick=\"FindProductsAsync\">{FindCaption}</button>",
        $"    <button type=\"button\" @onclick=\"FindProductsAsync\">{ApplyCaption}</button>",
        $"    <button type=\"button\" @onclick=\"ClearFacets\">{ClearCaption}</button>",
        "    @if (FacetText is not null)",
        "    {",
        "        <span role=\"alert\">@FacetText</span>",
        "    }",
        "    @if (FacetShown)",
        "    {",
        $"        <p role=\"status\" aria-label=\"{ResultLabel}\">@FacetTotal {ProductsCaption}</p>",
        "        @foreach (var group in FacetChoices.GroupBy(c => c.Name))",
        "        {",
        "            <fieldset>",
        "                <legend>@group.Key</legend>",
        "                @if (FacetNumbers.FirstOrDefault(n => n.Name == group.Key) is { } numbers)",
        "                {",
        "                    <input type=\"number\" aria-label=\"@($\"{group.Key} from\")\" placeholder=\"@numbers.Min\" value=\"@RangeOf(group.Key).Min\" @onchange=\"e => ChangeRange(group.Key, true, e.Value?.ToString())\" />",
        "                    <input type=\"number\" aria-label=\"@($\"{group.Key} to\")\" placeholder=\"@numbers.Max\" value=\"@RangeOf(group.Key).Max\" @onchange=\"e => ChangeRange(group.Key, false, e.Value?.ToString())\" />",
        "                }",
        "                @foreach (var choice in group)",
        "                {",
        "                    <label><input type=\"checkbox\" aria-label=\"@($\"{choice.Name}: {choice.Value}\")\" checked=\"@choice.Selected\" @onchange=\"() => ToggleFacetAsync(choice.Name, choice.Value)\" /> @(choice.Value) (@(choice.Count))</label>",
        "                }",
        "            </fieldset>",
        "        }",
        $"        <ul aria-label=\"{ListLabel}\">",
        .. compare ? CatalogCompareScreens.BlazorRows : new[]
        {
        "            @foreach (var label in FacetLabels)",
        "            {",
        "                <li>@label</li>",
        "            }",
        },
        "        </ul>",
        $"        <button type=\"button\" disabled=\"@(FacetPage <= 1)\" @onclick=\"PreviousProductsAsync\">{PreviousCaption}</button>",
        $"        <button type=\"button\" disabled=\"@(FacetPage * FacetPageSize >= FacetTotal)\" @onclick=\"NextProductsAsync\">{NextCaption}</button>",
        .. compare ? CatalogCompareScreens.BlazorPanel() : Array.Empty<string>(),
        "    }",
        "</section>",
    ];

    /// <param name="keyType"> The C# type of the key: the grid reads each matching product by it. </param>
    /// <param name="named"> True when the page looks up the names of parents for the rows of its grid. </param>
    private static IReadOnlyList<string> BlazorHandlersBase(string client, string keyType, bool named, bool compare = false) =>
    [
        "",
        "    // A product table with attributes (FacetTables): a keyword, the facets (each attribute with its values and counts) and the page of products that match; the grid shows those products.",
        "    private sealed record CatalogChoice(string Name, string Value, int Count, bool Selected);",
        "    private sealed record CatalogNumber(string Name, string Min, string Max);",
        "",
        "    private string? FacetQuery;",
        "    private readonly List<string> FacetFilters = [];",
        "    private List<CatalogChoice> FacetChoices = [];",
        "    private List<string> FacetLabels = [];",
        "    private List<CatalogNumber> FacetNumbers = [];",
        "    private readonly Dictionary<string, (string Min, string Max)> FacetRanges = [];",
        "    private bool FacetShown;",
        "    private int FacetTotal;",
        "    private int FacetPage = 1;",
        "    private int FacetPageSize = 1;",
        "    private string? FacetText;",
        "",
        "    private (string Min, string Max) RangeOf(string name) => FacetRanges.TryGetValue(name, out var range) ? range : (\"\", \"\");",
        "",
        "    private void ChangeRange(string name, bool low, string? value)",
        "    {",
        "        var range = RangeOf(name);",
        "        FacetRanges[name] = low ? (value ?? \"\", range.Max) : (range.Min, value ?? \"\");",
        "    }",
        "",
        "    private async Task NarrowByAsync(int target)",
        "    {",
        "        try",
        "        {",
        "            string query = (FacetQuery ?? \"\").Trim();",
        "            var ranges = FacetRanges.Where(r => r.Value.Min.Length > 0 || r.Value.Max.Length > 0).Select(r => $\"{r.Key}:{r.Value.Min}:{r.Value.Max}\").ToList();",
        $"            var facets = await {client}.CatalogFacetsAsync(query, FacetFilters, ranges);",
        $"            var rows = await {client}.CatalogNarrowAsync(query, FacetFilters, target, ranges);",
        "            FacetChoices = " + ChoicesCs.Replace("{0}", "facets") + ";",
        "            FacetLabels = " + LabelsCs.Replace("{0}", "rows") + ";",
        .. compare ? [CatalogCompareScreens.BlazorKeysLine] : Array.Empty<string>(),
        "            FacetTotal = rows.GetProperty(\"total\").GetInt32();",
        "            FacetPage = rows.GetProperty(\"page\").GetInt32();",
        "            FacetPageSize = rows.GetProperty(\"pageSize\").GetInt32();",
        "            FacetNumbers = facets.GetProperty(\"facets\").EnumerateArray().Where(g => g.TryGetProperty(\"min\", out var low) && low.ValueKind == System.Text.Json.JsonValueKind.Number).Select(g => new CatalogNumber(g.GetProperty(\"name\").GetString()!, g.GetProperty(\"min\").GetRawText(), g.GetProperty(\"max\").GetRawText())).ToList();",
        "            var found = new List<§T>();   // the grid shows the matching products, each read by its key",
        "            foreach (var match in rows.GetProperty(\"items\").EnumerateArray())",
        $"                found.Add(await {client}.GetAsync(System.Text.Json.JsonSerializer.Deserialize<{keyType}>(match.GetProperty(\"id\").GetRawText())!));",
        "            items = found;",
        .. named ? ["            await KnowNamesAsync(items);"] : Array.Empty<string>(),
        "            pageNumber = 1;",
        "            totalPages = 1;",
        "            FacetShown = true;",
        "            FacetText = null;",
        "        }",
        $"        catch (Exception ex) when (ex is ApiException or HttpRequestException) {{ FacetText = \"{FailedText}\"; }}",
        "    }",
        "",
        "    private Task FindProductsAsync() => NarrowByAsync(1);",
        "",
        "    private Task PreviousProductsAsync() => NarrowByAsync(FacetPage - 1);",
        "",
        "    private Task NextProductsAsync() => NarrowByAsync(FacetPage + 1);",
        "",
        "    private async Task ToggleFacetAsync(string name, string value)",
        "    {",
        "        string chosen = name + \":\" + value;",
        "        if (!FacetFilters.Remove(chosen))",
        "            FacetFilters.Add(chosen);",
        "        await NarrowByAsync(1);",
        "    }",
        "",
        "    private Task ClearFacets()",
        "    {",
        "        FacetFilters.Clear();",
        "        FacetRanges.Clear();",
        "        FacetNumbers = [];",
        "        FacetQuery = null;",
        "        FacetChoices = [];",
        "        FacetLabels = [];",
        "        FacetShown = false;",
        "        FacetText = null;",
        "        return LoadAsync();",
        "    }",
        .. compare ? CatalogCompareScreens.BlazorHandlers(client) : Array.Empty<string>(),
    ];

    /// <param name="row"> The expression of the JSON of one row in the generated test class: the grid reads each matching product by its key. </param>
    private static string BlazorBoxTestBase(string row, bool compare = false) =>
        "\n"
        + "    [TestMethod]\n"
        + "    public void Narrows_the_catalog_by_facets()\n"
        + "    {\n"
        + $"        Api.Answer(\"/{CatalogPlan.FacetsRoute}\", \"{FacetsJson}\");\n"
        + $"        Api.Answer(\"/{CatalogPlan.NarrowRoute}\", \"{PageJson}\");\n"
        + $"        Api.Answer(\"/1\", {row});\n"
        + "        var page = Open();\n"
        + $"        page.Find(\"[aria-label=\\\"{KeywordLabel}\\\"]\").Input(\" romex \");\n"
        + $"        page.FindAll(\"button\").First(b => b.TextContent.Trim() == \"{FindCaption}\").Click();\n"
        + $"        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, \"{TestCountText}\"));\n"
        + $"        StringAssert.Contains(page.Markup, \"{TestRowText}\");\n"
        + $"        Assert.IsTrue(Api.Requests.Any(r => r.Path.Contains(\"/{CatalogPlan.FacetsRoute}?q=romex\")));\n"
        + "        page.Find(\"[aria-label=\\\"Material: Copper\\\"]\").Change(true);\n"
        + "        page.WaitForAssertion(() => Assert.IsTrue(Api.Requests.Any(r => r.Path.Contains(\"filter=Material%3ACopper\"))));\n"
        + "        page.Find(\"[aria-label=\\\"Voltage from\\\"]\").Change(\"100\");\n"
        + "        page.Find(\"[aria-label=\\\"Voltage to\\\"]\").Change(\"300\");\n"
        + $"        page.FindAll(\"button\").First(b => b.TextContent.Trim() == \"{ApplyCaption}\").Click();\n"
        + "        page.WaitForAssertion(() => Assert.IsTrue(Api.Requests.Any(r => r.Path.Contains(\"range=Voltage%3A100%3A300\"))));\n"
        + "    }\n"
        + (compare ? CatalogCompareScreens.BlazorBoxTest(row) : "")
        + "\n";

    /// <summary> The keyword box and the buttons in the top bar of a WinUI3 or Uno list (sixteen spaces in); the facets open as a menu of the "Narrow by" button. </summary>
    public static string DesktopBox(CatalogDesktopOptions? options = null) => DesktopBoxBase() + (options is { Any: true } ? CatalogDesktopScreens.Box(options) : "");

    private static string DesktopBoxBase() =>
        $"                <TextBox Width=\"140\" PlaceholderText=\"{KeywordHint}\" AutomationProperties.Name=\"{KeywordLabel}\" Text=\"{{x:Bind ViewModel.CatalogQuery, Mode=TwoWay}}\" />\n"
        + $"                <Button Content=\"{FindCaption}\" FontWeight=\"Bold\" Background=\"{{ThemeResource SystemControlBackgroundBaseLowBrush}}\" Click=\"OnFindProductsClick\" />\n"
        + $"                <Button Content=\"{NarrowByCaption}\" FontWeight=\"Bold\" Background=\"{{ThemeResource SystemControlBackgroundBaseLowBrush}}\" Click=\"OnNarrowByClick\" />\n"
        + $"                <Button Content=\"{RangesCaption}\" FontWeight=\"Bold\" Background=\"{{ThemeResource SystemControlBackgroundBaseLowBrush}}\" Click=\"OnRangesClick\" />\n"
        + $"                <Button Content=\"{ClearCaption}\" FontWeight=\"Bold\" Background=\"{{ThemeResource SystemControlBackgroundBaseLowBrush}}\" Click=\"OnClearFacetsClick\" />\n"
        + $"                <TextBlock VerticalAlignment=\"Center\" Text=\"{{x:Bind ViewModel.CatalogText, Mode=OneWay}}\" />\n";

    public static string DesktopHandlers(CatalogDesktopOptions? options = null) => options is { Any: true } ? CatalogDesktopScreens.Handlers(DesktopHandlersBase(), options) : DesktopHandlersBase();

    private static string DesktopHandlersBase() =>
        "    private async void OnFindProductsClick(object sender, RoutedEventArgs e) => await ViewModel.FindProductsAsync();\n"
        + "    private async void OnClearFacetsClick(object sender, RoutedEventArgs e) => await ViewModel.ClearFacetsAsync();\n"
        + RangesHandler
        + "    private void OnNarrowByClick(object sender, RoutedEventArgs e)\n"
        + "    {\n"
        + "        var menu = new MenuFlyout();\n"
        + "        string? last = null;\n"
        + "        foreach (var choice in ViewModel.CatalogChoices)\n"
        + "        {\n"
        + "            if (last is not null && last != choice.Name)\n"
        + "                menu.Items.Add(new MenuFlyoutSeparator());\n"
        + "            last = choice.Name;\n"
        + "            var item = new ToggleMenuFlyoutItem { Text = choice.Text, IsChecked = choice.Selected };\n"
        + "            string name = choice.Name, value = choice.Value;\n"
        + "            item.Click += async (_, _) => await ViewModel.ToggleFacetAsync(name, value);\n"
        + "            menu.Items.Add(item);\n"
        + "        }\n"
        + $"        if (menu.Items.Count == 0)\n            menu.Items.Add(new MenuFlyoutItem {{ Text = \"{FindFirstText}\", IsEnabled = false }});\n"
        + "        menu.ShowAt((FrameworkElement)sender);\n"
        + "    }\n";

    public const string FindFirstText = "Find products first";

    public const string RangesCaption = "Ranges";

    /// <summary> The "Ranges" button: a From and a To box for each numeric attribute of the last answer. </summary>
    private const string RangesHandler = """
    private void OnRangesClick(object sender, RoutedEventArgs e)
    {
        var panel = new StackPanel { Spacing = 8 };
        var flyout = new Flyout { Content = panel };
        var boxes = new List<(string Name, TextBox From, TextBox To)>();
        foreach (var numbers in ViewModel.CatalogNumbers)
        {
            var chosen = ViewModel.RangeOf(numbers.Name);
            var from = new TextBox { Header = numbers.Name + " from", PlaceholderText = numbers.Min, Text = chosen.Min, Width = 140 };
            var to = new TextBox { Header = numbers.Name + " to", PlaceholderText = numbers.Max, Text = chosen.Max, Width = 140 };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(from, numbers.Name + " from");
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(to, numbers.Name + " to");
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            row.Children.Add(from);
            row.Children.Add(to);
            panel.Children.Add(row);
            boxes.Add((numbers.Name, from, to));
        }
        if (boxes.Count == 0)
            panel.Children.Add(new TextBlock { Text = "Find products first" });
        else
        {
            var apply = new Button { Content = "Apply ranges" };
            apply.Click += async (_, _) =>
            {
                foreach (var box in boxes)
                    ViewModel.SetRange(box.Name, box.From.Text, box.To.Text);
                flyout.Hide();
                await ViewModel.FindProductsAsync();
            };
            panel.Children.Add(apply);
        }
        flyout.ShowAt((FrameworkElement)sender);
    }

""";

    private static string DesktopState() => $$"""
    /// <summary> One value of an attribute in the "Narrow by" menu (FacetTables). </summary>
    public sealed record CatalogChoice(string Name, string Value, int Count, bool Selected)
    {
        public string Text => $"{Name}: {Value} ({Count})";
    }

    [ObservableProperty]
    private string? _catalogQuery;

    [ObservableProperty]
    private string? _catalogText;

    public List<string> CatalogFilters { get; } = [];

    public List<CatalogChoice> CatalogChoices { get; private set; } = [];

    /// <summary> A numeric attribute of the last answer: its lowest and highest number. </summary>
    public sealed record CatalogNumber(string Name, string Min, string Max);

    public List<CatalogNumber> CatalogNumbers { get; private set; } = [];

    private readonly Dictionary<string, (string Min, string Max)> _catalogRanges = [];

    /// <summary> The grid lists the matching products instead of the rows of its own search. </summary>
    private bool CatalogShown { get; set; }

    public (string Min, string Max) RangeOf(string name) => _catalogRanges.TryGetValue(name, out var range) ? range : ("", "");

    public void SetRange(string name, string min, string max) => _catalogRanges[name] = (min.Trim(), max.Trim());

    /// <summary> The chosen ranges that are numbers; a box that is empty or not a number is no limit. </summary>
    private List<(string Name, decimal? Min, decimal? Max)> ChosenRanges()
    {
        static decimal? Number(string text) => decimal.TryParse(text, out decimal value) ? value : null;
        return _catalogRanges.Select(r => (Name: r.Key, Min: Number(r.Value.Min), Max: Number(r.Value.Max))).Where(r => r.Min is not null || r.Max is not null).ToList();
    }

    public async Task ToggleFacetAsync(string name, string value)
    {
        string chosen = name + ":" + value;
        if (!CatalogFilters.Remove(chosen))
            CatalogFilters.Add(chosen);
        await FindProductsAsync();
    }

    public async Task ClearFacetsAsync()
    {
        CatalogFilters.Clear();
        _catalogRanges.Clear();
        CatalogChoices = [];
        CatalogNumbers = [];
        CatalogQuery = null;
        CatalogText = null;
        CatalogShown = false;
        PageNumber = 1;
        await LoadAsync();
    }

    private async Task ShowMatchingAsync()
    {
        CatalogShown = true;
        PageNumber = 1;
        await LoadAsync();
    }


""";

    private const string SummaryCs = "$\"{total} " + ProductsCaption + "\" + (labels.Count == 0 ? \"\" : \": \" + string.Join(\"; \", labels.Take(5)) + (total > 5 ? \"; ...\" : \"\"))";

    /// <summary> The members of the Uno list's view model: the keyword, the facets and the answer, read through the API client. </summary>
    /// <param name="entity"> The type of one row of the list. </param>
    private static string Availed(string text, CatalogDesktopOptions options, Func<string, string> labels) => options.List is { Availability: true } ? labels(text) : text;

    public static string UnoMembers(string entity, string keyType, CatalogDesktopOptions? options = null)
    {
        bool more = options is { Any: true };
        string text = (more ? CatalogDesktopScreens.State(DesktopState(), options!) : DesktopState()) + UnoBody(entity, keyType);
        return more ? Availed(CatalogDesktopScreens.Uno(text, options!), options!, CatalogAvailabilityScreens.JsonText) : text;
    }

    private static string UnoBody(string entity, string keyType) => $$"""
    private IEnumerable<string> RangeTexts() =>
        ChosenRanges().Select(r => FormattableString.Invariant($"{r.Name}:{r.Min}:{r.Max}"));

    private async Task<(List<{{entity}}> Rows, int Total)> CatalogRowsAsync()
    {
        var answer = await Client.CatalogNarrowAsync((CatalogQuery ?? "").Trim(), CatalogFilters, PageNumber, RangeTexts(), PageSize);
        var rows = new List<{{entity}}>();
        foreach (var match in answer.GetProperty("items").EnumerateArray())
            rows.Add(await Client.GetAsync(System.Text.Json.JsonSerializer.Deserialize<{{keyType}}>(match.GetProperty("id").GetRawText())!));
        return (rows, answer.GetProperty("total").GetInt32());
    }

    public async Task FindProductsAsync()
    {
        try
        {
            string query = (CatalogQuery ?? "").Trim();
            var facets = await Client.CatalogFacetsAsync(query, CatalogFilters, RangeTexts());
            var rows = await Client.CatalogNarrowAsync(query, CatalogFilters, 1, RangeTexts());
            CatalogNumbers = facets.GetProperty("facets").EnumerateArray().Where(g => g.TryGetProperty("min", out var low) && low.ValueKind == System.Text.Json.JsonValueKind.Number)
                .Select(g => new CatalogNumber(g.GetProperty("name").GetString()!, g.GetProperty("min").GetRawText(), g.GetProperty("max").GetRawText())).ToList();
            CatalogChoices = {{ChoicesCs.Replace("{0}", "facets")}};
            var labels = {{LabelsCs.Replace("{0}", "rows")}};
            int total = rows.GetProperty("total").GetInt32();
            CatalogText = {{SummaryCs}};
            await ShowMatchingAsync();
        }
        catch (Exception) { CatalogText = "{{FailedText}}"; }
    }


""";

    /// <summary> The members of the WinUI3 list's view model: the same reads as the API (<see cref="CatalogWriter.Engine"/>) through the list's own context. </summary>
    public static string WinUI3Members(CatalogShape s, string context, string contextType, string entity, CatalogDesktopOptions? options = null)
    {
        bool more = options is { Any: true };
        string text = (more ? CatalogDesktopScreens.State(DesktopState(), options!) : DesktopState()) + CatalogWriter.Engine(s, contextType) + WinUI3Body(s, context, entity);
        return more ? Availed(CatalogDesktopScreens.WinUI3(text, s, context, contextType, options!), options!, CatalogAvailabilityScreens.EngineText) : text;
    }

    private static string WinUI3Body(CatalogShape s, string context, string entity) => $$"""
    private List<(string Name, string[] Values)> ChosenFacets() =>
        CatalogFilters.Select(f => f.Split(':', 2)).GroupBy(p => p[0], StringComparer.OrdinalIgnoreCase).Select(g => (g.Key, g.Select(p => p[1]).ToArray())).ToList();

    private async Task<(List<{{entity}}> Rows, int Total)> CatalogRowsAsync()
    {
        var (total, items) = await NarrowCoreAsync({{context}}, (CatalogQuery ?? "").Trim(), ChosenFacets(), ChosenRanges(), PageNumber, PageSize);
        var keys = items.Select(i => i.Id).ToList();
        var rows = await {{context}}.Set<{{entity}}>().AsNoTracking().Where(r => keys.Contains(r.{{s.Key.CSharpName()}})).ToListAsync();
        return (rows.OrderBy(r => keys.IndexOf(r.{{s.Key.CSharpName()}})).ToList(), total);
    }

    public async Task FindProductsAsync()
    {
        try
        {
            string query = (CatalogQuery ?? "").Trim();
            var filters = ChosenFacets();
            var ranges = ChosenRanges();
            var (_, groups) = await FacetsCoreAsync({{context}}, query, filters, ranges, {{CatalogPlan.MaxFacets}}, {{CatalogPlan.MaxValues}});
            var (total, items) = await NarrowCoreAsync({{context}}, query, filters, ranges, 1, {{CatalogPlan.DefaultPageSize}});
            CatalogNumbers = groups.Where(g => g.Min is not null).Select(g => new CatalogNumber(g.Name, g.Min!.Value.ToString("0.####"), g.Max!.Value.ToString("0.####"))).ToList();
            CatalogChoices = groups.SelectMany(g => g.Values.Select(v => new CatalogChoice(g.Name, v.Value, v.Count, v.Selected))).ToList();
            var labels = items.Select(i => string.Join(" - ", new[] { i.Code, i.Title }.Where(p => !string.IsNullOrEmpty(p)))).ToList();
            CatalogText = {{SummaryCs}};
            await ShowMatchingAsync();
        }
        catch (Exception) { CatalogText = "{{FailedText}}"; }
    }


""";
}
