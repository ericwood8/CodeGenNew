namespace CodeGenNew.Core.Catalog;

/// <summary> Which sorts the catalog box offers: the key order ("Most relevant") and the name, and the catalog number and the manufacturer when the product table has them. </summary>
public sealed record CatalogListControls(bool Name, bool Code, bool Maker, bool Categories = false, bool Controls = true, bool Page = false, CatalogViewPlan? View = null, CatalogHome? Home = null, bool Availability = false);

/// <summary> What <c>FacetListControls</c> adds to the catalog box of a product list: a Sort by choice and a page size of 25 or 50, sent to <c>GET narrow</c> as <c>sort=</c> and <c>pageSize=</c>, and in each facet a search box
/// and a Show all button, sent to <c>GET facets</c> as <c>facetSearch=Name:text</c> and <c>all=Name</c>.
/// Each front end's lines are first written without them, and these changes are made on those lines, so a project without the setting keeps its output. </summary>
public static class CatalogListScreens
{
    public const string SortLabel = "Sort by";
    public const string SizeLabel = "Page size";
    public const string SearchLabel = "Search";
    public const string ShowAllCaption = "Show all";
    public const string ShareCaption = "Share";
    public const string RelevanceCaption = "Most relevant";
    public const string NameCaption = "Name";
    public const string CodeCaption = "Catalog number";
    public const string MakerCaption = "Manufacturer";
    public const string ReverseCaption = " (Z to A)";
    public static readonly string[] Sizes = ["25", "50"];

    public static CatalogListControls? For(CatalogShape? shape) =>
        shape is { Controls: true } ? new CatalogListControls(shape.Title is not null, shape.Code is not null, shape.Maker is not null, shape.Category is not null, Availability: shape.Availability) : null;

    private static string Options(CatalogListControls list, string open, string close) =>
        open + RelevanceCaption + close
        + (list.Name ? $"{open.Replace("\"\"", "\"name\"")}{NameCaption}{close}{open.Replace("\"\"", "\"-name\"")}{NameCaption}{ReverseCaption}{close}" : "")
        + (list.Code ? $"{open.Replace("\"\"", "\"code\"")}{CodeCaption}{close}{open.Replace("\"\"", "\"-code\"")}{CodeCaption}{ReverseCaption}{close}" : "")
        + (list.Maker ? $"{open.Replace("\"\"", "\"maker\"")}{MakerCaption}{close}{open.Replace("\"\"", "\"-maker\"")}{MakerCaption}{ReverseCaption}{close}" : "");

    private static List<string> Swap(IReadOnlyList<string> lines, params (string From, string To)[] changes)
    {
        var result = lines.ToList();
        foreach (var (from, to) in changes)
        {
            int index = result.FindIndex(l => l.Contains(from));
            if (index < 0)
                throw new InvalidOperationException($"The catalog lines have no \"{from}\" to change for the list controls.");
            result[index] = result[index].Replace(from, to);
        }
        return result;
    }

    private static List<string> After(IReadOnlyList<string> lines, string anchor, params string[] extra)
    {
        var result = lines.ToList();
        int index = result.FindIndex(l => l.Contains(anchor));
        if (index < 0)
            throw new InvalidOperationException($"The catalog lines have no \"{anchor}\" to follow for the list controls.");
        result.InsertRange(index + 1, extra);
        return result;
    }

    private static List<string> Before(IReadOnlyList<string> lines, string anchor, params string[] extra)
    {
        var result = lines.ToList();
        int index = result.FindIndex(l => l.Contains(anchor));
        if (index < 0)
            throw new InvalidOperationException($"The catalog lines have no \"{anchor}\" to precede for the list controls.");
        result.InsertRange(index, extra);
        return result;
    }

    public static IReadOnlyList<string> ReactApi(IReadOnlyList<string> lines) =>
        Swap(lines, ("page: number, ranges: string[]) =>", "page: number, ranges: string[], sort = '', size = 25) =>"),
            ("['page', String(page)]])", "['page', String(page)], ['pageSize', String(size)], ...(sort ? [['sort', sort]] : [])])"),
            ("filters: string[], ranges: string[]) =>", "filters: string[], ranges: string[], all: string[] = [], search = '') =>"),
            ("...ranges.map((r) => ['range', r])])", "...ranges.map((r) => ['range', r]), ...all.map((a) => ['all', a]), ...(search ? [['facetSearch', search]] : [])])"));

    public static IReadOnlyList<string> ReactHandlers(IReadOnlyList<string> lines)
    {
        var result = Swap(lines, ("const narrowBy = (query: string, filters: string[], pageNumber: number) => {", "const narrowBy = (query: string, filters: string[], pageNumber: number, sort = facetSort, size = facetSize, all = facetAll, search = facetSearch, given?: string[]) => {"),
            ("const ranges = rangeParams();", "const ranges = given ?? rangeParams();"),
            ("catalogFacets(query, filters, ranges)", "catalogFacets(query, filters, ranges, all, search)"),
            ("catalogNarrow(query, filters, pageNumber, ranges)])", "catalogNarrow(query, filters, pageNumber, ranges, sort, size)])"),
            ("const clearFacets = () => { setFacetFilters([]);", "const clearFacets = () => { setFacetFilters([]); setFacetAll([]); setFacetSearch('');"));
        result = After(result, "const [facetText, setFacetText] = useState('');", "  const [facetSort, setFacetSort] = useState('');", "  const [facetSize, setFacetSize] = useState(25);", "  const [facetAll, setFacetAll] = useState<string[]>([]);", "  const [facetSearch, setFacetSearch] = useState('');");
        return After(result, "const findProducts = () =>",
            "  const changeSort = (value: string) => { setFacetSort(value); narrowBy(facetQuery.trim(), facetFilters, 1, value, facetSize); };",
            "  const changeSize = (value: string) => { setFacetSize(Number(value)); narrowBy(facetQuery.trim(), facetFilters, 1, facetSort, Number(value)); };",
            "  const showAll = (name: string) => { const next = [...facetAll, name]; setFacetAll(next); narrowBy(facetQuery.trim(), facetFilters, 1, facetSort, facetSize, next, facetSearch); };",
            "  const searchFacet = (name: string, text: string) => { const next = text ? `${name}:${text}` : ''; setFacetSearch(next); narrowBy(facetQuery.trim(), facetFilters, 1, facetSort, facetSize, facetAll, next); };",
            "  const shareAddress = () => {",
            "    const params = new URLSearchParams([...(facetQuery.trim() ? [['find', facetQuery.trim()]] : []), ...facetFilters.map((f) => ['facet', f]), ...rangeParams().map((r) => ['range', r]), ...(facetSort ? [['sort', facetSort]] : []), ...(facetSize !== 25 ? [['size', String(facetSize)]] : [])]);",
            "    return `${window.location.origin}${window.location.pathname}${params.toString() ? '?' + params.toString() : ''}`;",
            "  };",
            "  const share = () => { navigator.clipboard?.writeText(shareAddress()); };",
            "  // an address that was shared opens with its keyword, values, ranges, sort and page size already chosen",
            "  useEffect(() => {",
            "    const given = new URLSearchParams(window.location.search);",
            "    const query = given.get('find') ?? '';",
            "    const filters = given.getAll('facet');",
            "    const ranges = given.getAll('range');",
            "    const sort = given.get('sort') ?? '';",
            "    const size = Number(given.get('size')) || 25;",
            "    if (!query && filters.length === 0 && ranges.length === 0 && !sort && !given.get('size')) return;",
            "    setFacetQuery(query);",
            "    setFacetFilters(filters);",
            "    setFacetRanges(Object.fromEntries(ranges.map((r) => { const parts = r.split(':'); const max = parts.pop() ?? ''; const min = parts.pop() ?? ''; return [parts.join(':'), { min, max }]; })));",
            "    setFacetSort(sort);",
            "    setFacetSize(size);",
            "    narrowBy(query, filters, 1, sort, size, [], '', ranges);",
            "  }, []);");
    }

    public static IReadOnlyList<string> ReactBox(IReadOnlyList<string> lines, CatalogListControls list)
    {
        var result = After(lines, "onClick={clearFacets}",
            $"        <button type=\"button\" onClick={{share}}>{ShareCaption}</button>",
            $"        <label>{SortLabel} <select aria-label=\"{SortLabel}\" value={{facetSort}} onChange={{(event) => changeSort(event.target.value)}}>{Options(list, "<option value=\"\">", "</option>")}</select></label>",
            $"        <label>{SizeLabel} <select aria-label=\"{SizeLabel}\" value={{facetSize}} onChange={{(event) => changeSize(event.target.value)}}>{string.Concat(Sizes.Select(s => $"<option value=\"{s}\">{s}</option>"))}</select></label>");
        return After(result, "<legend>{group.name}</legend>",
            $"                <input type=\"text\" aria-label={{`{SearchLabel} ${{group.name}}`}} placeholder=\"{SearchLabel}\" value={{facetSearch.startsWith(`${{group.name}}:`) ? facetSearch.slice(group.name.length + 1) : ''}} onChange={{(event) => searchFacet(group.name, event.target.value)}} />",
            $"                {{!facetAll.includes(group.name) && <button type=\"button\" onClick={{() => showAll(group.name)}}>{ShowAllCaption}</button>}}");
    }

    public static IReadOnlyList<string> ReactTests(IReadOnlyList<string> lines, string apiVar, string pageName, bool routed, string? gridKey)
    {
        var result = Swap(lines, ("toHaveBeenCalledWith('romex', [], []);", "toHaveBeenCalledWith('romex', [], [], [], '');"),
            ("toHaveBeenLastCalledWith('romex', ['Material:Copper'], 1, []);", "toHaveBeenLastCalledWith('romex', ['Material:Copper'], 1, [], '', 25);"),
            ("toHaveBeenLastCalledWith('romex', ['Material:Copper'], 1, ['Voltage:100:300']);", "toHaveBeenLastCalledWith('romex', ['Material:Copper'], 1, ['Voltage:100:300'], '', 25);"));
        string render = routed ? $"    render(<MemoryRouter><{pageName} /></MemoryRouter>);" : $"    render(<{pageName} />);";
        string[] getById = gridKey is null ? [] : [$"    vi.spyOn({apiVar}, 'getById').mockResolvedValue({{ {gridKey}: 1 }} as never);"];
        result.AddRange(
        [
            "",
            "  it('sorts the products and changes the page size', async () => {",
            $"    vi.spyOn({apiVar}, 'catalogFacets').mockResolvedValue({CatalogScreens.TestFacets} as never);",
            $"    const narrow = vi.spyOn({apiVar}, 'catalogNarrow').mockResolvedValue({CatalogScreens.TestPage} as never);",
            .. getById,
            render,
            $"    fireEvent.change(await screen.findByLabelText('{SortLabel}'), {{ target: {{ value: 'name' }} }});",
            "    expect(narrow).toHaveBeenLastCalledWith('', [], 1, [], 'name', 25);",
            $"    fireEvent.change(screen.getByLabelText('{SizeLabel}'), {{ target: {{ value: '50' }} }});",
            "    expect(narrow).toHaveBeenLastCalledWith('', [], 1, [], 'name', 50);",
            "  });",
            "",
            "  it('searches inside a facet and shows all its values', async () => {",
            $"    const facets = vi.spyOn({apiVar}, 'catalogFacets').mockResolvedValue({CatalogScreens.TestFacets} as never);",
            $"    vi.spyOn({apiVar}, 'catalogNarrow').mockResolvedValue({CatalogScreens.TestPage} as never);",
            .. getById,
            render,
            $"    fireEvent.click(await screen.findByText('{CatalogScreens.FindCaption}'));",
            $"    fireEvent.change(await screen.findByLabelText('{SearchLabel} Material'), {{ target: {{ value: 'cop' }} }});",
            "    expect(facets).toHaveBeenLastCalledWith('', [], [], [], 'Material:cop');",
            $"    fireEvent.click(screen.getAllByText('{ShowAllCaption}')[0]);",
            "    expect(facets).toHaveBeenLastCalledWith('', [], [], ['Material'], 'Material:cop');",
            "  });",
            "",
            "  it('shares the address of the filtered list and opens an address that was shared', async () => {",
            $"    vi.spyOn({apiVar}, 'catalogFacets').mockResolvedValue({CatalogScreens.TestFacets} as never);",
            $"    const narrow = vi.spyOn({apiVar}, 'catalogNarrow').mockResolvedValue({CatalogScreens.TestPage} as never);",
            .. getById,
            "    window.history.pushState({}, '', '/?find=romex&facet=Material%3ACopper&range=Voltage%3A100%3A300&sort=name&size=50');",
            "    try {",
            render,
            "    await vi.waitFor(() => expect(narrow).toHaveBeenCalledWith('romex', ['Material:Copper'], 1, ['Voltage:100:300'], 'name', 50));",
            "    const writeText = vi.fn();",
            "    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });",
            $"    fireEvent.click(await screen.findByText('{ShareCaption}'));",
            "    const shared = writeText.mock.calls[0][0] as string;",
            "    expect(shared).toContain('find=romex');",
            "    expect(shared).toContain('facet=Material%3ACopper');",
            "    expect(shared).toContain('range=Voltage%3A100%3A300');",
            "    expect(shared).toContain('sort=name');",
            "    expect(shared).toContain('size=50');",
            "    } finally {",
            "      window.history.pushState({}, '', '/');",
            "    }",
            "  });",
        ]);
        return result;
    }

    public static IReadOnlyList<string> AngularService(IReadOnlyList<string> lines) =>
        Swap(lines, ("page: number, ranges: string[] = []): Observable<", "page: number, ranges: string[] = [], sort = '', size = 25): Observable<"),
            ("range: ranges, page: String(page) }", "range: ranges, page: String(page), pageSize: String(size), ...(sort ? { sort } : {}) }"),
            ("filters: string[], ranges: string[] = []): Observable<", "filters: string[], ranges: string[] = [], all: string[] = [], search = ''): Observable<"),
            ("filter: filters, range: ranges }", "filter: filters, range: ranges, all, ...(search ? { facetSearch: search } : {}) }"));

    public static IReadOnlyList<string> AngularHandlers(IReadOnlyList<string> lines)
    {
        var result = Swap(lines, ("this.service.catalogNarrow(query, this.facetFilters, pageNumber, ranges)", "this.service.catalogNarrow(query, this.facetFilters, pageNumber, ranges, this.facetSort, this.facetSize)"),
            ("this.service.catalogFacets(query, this.facetFilters, ranges)", "this.service.catalogFacets(query, this.facetFilters, ranges, this.facetAll, this.facetSearch)"),
            ("this.facetFilters = [];", "this.facetFilters = [];\n    this.facetAll = [];\n    this.facetSearch = '';"));
        result = After(result, "  facetText = '';", "  facetSort = '';", "  facetSize = 25;", "  facetAll: string[] = [];", "  facetSearch = '';");
        return Before(result, "  findProducts(): void {",
            "  changeSort(value: string): void {",
            "    this.facetSort = value;",
            "    this.narrowBy(1);",
            "  }",
            "",
            "  changeSize(value: string | number): void {",
            "    this.facetSize = Number(value);",
            "    this.narrowBy(1);",
            "  }",
            "",
            "  showAll(name: string): void {",
            "    this.facetAll = [...this.facetAll, name];",
            "    this.narrowBy(1);",
            "  }",
            "",
            "  searchFacet(name: string, text: string): void {",
            "    this.facetSearch = text ? `${name}:${text}` : '';",
            "    this.narrowBy(1);",
            "  }",
            "",
            "  facetSearchText(name: string): string {",
            "    return this.facetSearch.startsWith(`${name}:`) ? this.facetSearch.slice(name.length + 1) : '';",
            "  }",
            "",
            "  shareAddress(): string {",
            "    const params = new URLSearchParams();",
            "    if (this.facetQuery.trim()) { params.append('find', this.facetQuery.trim()); }",
            "    this.facetFilters.forEach((f) => params.append('facet', f));",
            "    this.rangeParams().forEach((r) => params.append('range', r));",
            "    if (this.facetSort) { params.append('sort', this.facetSort); }",
            "    if (this.facetSize !== 25) { params.append('size', String(this.facetSize)); }",
            "    const text = params.toString();",
            "    return window.location.origin + window.location.pathname + (text ? '?' + text : '');",
            "  }",
            "",
            "  share(): void {",
            "    navigator.clipboard?.writeText(this.shareAddress());",
            "  }",
            "",
            "  /** An address that was shared opens with its keyword, values, ranges, sort and page size already chosen. */",
            "  restoreFromAddress(): void {",
            "    const given = new URLSearchParams(window.location.search);",
            "    const ranges = given.getAll('range');",
            "    if (!given.get('find') && !given.has('facet') && ranges.length === 0 && !given.get('sort') && !given.get('size')) { return; }",
            "    this.facetQuery = given.get('find') ?? '';",
            "    this.facetFilters = given.getAll('facet');",
            "    this.facetRanges = Object.fromEntries(ranges.map((r) => { const parts = r.split(':'); const max = parts.pop() ?? ''; const min = parts.pop() ?? ''; return [parts.join(':'), { min, max }]; }));",
            "    this.facetSort = given.get('sort') ?? '';",
            "    this.facetSize = Number(given.get('size')) || 25;",
            "    this.narrowBy(1);",
            "  }",
            "",
            "  readonly restoreShared = (() => { queueMicrotask(() => this.restoreFromAddress()); return true; })();",
            "");
    }

    public static IReadOnlyList<string> AngularBox(IReadOnlyList<string> lines, CatalogListControls list)
    {
        var result = After(lines, "(click)=\"clearFacets()\"",
            $"            <button class=\"btn btn-outline-secondary\" type=\"button\" (click)=\"share()\"> {ShareCaption} </button>",
            $"            <select class=\"form-control\" aria-label=\"{SortLabel}\" [ngModel]=\"facetSort\" (ngModelChange)=\"changeSort($event)\">{Options(list, "<option value=\"\">", "</option>")}</select>",
            $"            <select class=\"form-control\" aria-label=\"{SizeLabel}\" [ngModel]=\"facetSize\" (ngModelChange)=\"changeSize($event)\">{string.Concat(Sizes.Select(s => $"<option [ngValue]=\"{s}\">{s}</option>"))}</select>");
        return After(result, "<legend>{{ group.name }}</legend>",
            $"                <input type=\"text\" class=\"form-control\" [attr.aria-label]=\"'{SearchLabel} ' + group.name\" placeholder=\"{SearchLabel}\" [ngModel]=\"facetSearchText(group.name)\" (ngModelChange)=\"searchFacet(group.name, $event)\" />",
            $"                <button class=\"btn btn-link\" type=\"button\" *ngIf=\"!facetAll.includes(group.name)\" (click)=\"showAll(group.name)\">{ShowAllCaption}</button>");
    }

    public static string AngularTest(string keyProp)
    {
        string answer = $"    const answer = (check: (r: {{ url: string; params: {{ get(name: string): string | null; getAll(name: string): string[] | null }} }}) => boolean, body: object) => http.expectOne((r) => check(r)).flush(body);\n";
        string row = $"    answer((r) => r.url.endsWith('/1') || r.url.endsWith('(1)'), {{ {keyProp}: 1 }});\n";
        return "\n  it('sorts the products and changes the page size', () => {\n"
            + "    const http = TestBed.inject(HttpTestingController);\n"
            + answer
            + "    component.changeSort('name');\n"
            + $"    answer((r) => r.url.endsWith('/{CatalogPlan.FacetsRoute}'), {CatalogScreens.TestFacets});\n"
            + $"    answer((r) => r.url.endsWith('/{CatalogPlan.NarrowRoute}') && r.params.get('sort') === 'name' && r.params.get('pageSize') === '25', {CatalogScreens.TestPage});\n"
            + row
            + "    component.changeSize(50);\n"
            + $"    answer((r) => r.url.endsWith('/{CatalogPlan.FacetsRoute}'), {CatalogScreens.TestFacets});\n"
            + $"    answer((r) => r.url.endsWith('/{CatalogPlan.NarrowRoute}') && r.params.get('sort') === 'name' && r.params.get('pageSize') === '50', {CatalogScreens.TestPage});\n"
            + row
            + "  });\n"
            + "\n  it('searches inside a facet and shows all its values', () => {\n"
            + "    const http = TestBed.inject(HttpTestingController);\n"
            + answer
            + "    component.searchFacet('Material', 'cop');\n"
            + $"    answer((r) => r.url.endsWith('/{CatalogPlan.FacetsRoute}') && r.params.get('facetSearch') === 'Material:cop', {CatalogScreens.TestFacets});\n"
            + $"    answer((r) => r.url.endsWith('/{CatalogPlan.NarrowRoute}'), {CatalogScreens.TestPage});\n"
            + row
            + "    expect(component.facetSearchText('Material')).toBe('cop');\n"
            + "    component.showAll('Material');\n"
            + $"    answer((r) => r.url.endsWith('/{CatalogPlan.FacetsRoute}') && r.params.getAll('all')?.[0] === 'Material' && r.params.get('facetSearch') === 'Material:cop', {CatalogScreens.TestFacets});\n"
            + $"    answer((r) => r.url.endsWith('/{CatalogPlan.NarrowRoute}'), {CatalogScreens.TestPage});\n"
            + row
            + "  });\n"
            + "\n  it('shares the address of the filtered list and opens an address that was shared', () => {\n"
            + "    const http = TestBed.inject(HttpTestingController);\n"
            + answer
            + "    window.history.pushState({}, '', '/?find=romex&facet=Material%3ACopper&range=Voltage%3A100%3A300&sort=name&size=50');\n"
            + "    component.restoreFromAddress();\n"
            + $"    answer((r) => r.url.endsWith('/{CatalogPlan.FacetsRoute}') && r.params.get('q') === 'romex' && r.params.getAll('range')?.[0] === 'Voltage:100:300', {CatalogScreens.TestFacets});\n"
            + $"    answer((r) => r.url.endsWith('/{CatalogPlan.NarrowRoute}') && r.params.get('sort') === 'name' && r.params.get('pageSize') === '50', {CatalogScreens.TestPage});\n"
            + row
            + "    const shared = component.shareAddress();\n"
            + "    expect(shared).toContain('find=romex');\n"
            + "    expect(shared).toContain('facet=Material%3ACopper');\n"
            + "    expect(shared).toContain('range=Voltage%3A100%3A300');\n"
            + "    expect(shared).toContain('sort=name');\n"
            + "    expect(shared).toContain('size=50');\n"
            + "    window.history.pushState({}, '', '/');\n"
            + "  });\n";
    }

    public static IReadOnlyList<string> Client(IReadOnlyList<string> lines)
    {
        var result = Swap(lines, ("IEnumerable<string>? ranges = null, int? pageSize = null)", "IEnumerable<string>? ranges = null, int? pageSize = null, string? sort = null)"),
            ("{(pageSize is null ? \"\" : \"&pageSize=\" + pageSize)}", "{(pageSize is null ? \"\" : \"&pageSize=\" + pageSize)}{(string.IsNullOrEmpty(sort) ? \"\" : \"&sort=\" + Uri.EscapeDataString(sort))}"),
            ("IEnumerable<string>? ranges = null) =>", "IEnumerable<string>? ranges = null, IEnumerable<string>? all = null, string? search = null) =>"),
            ("facets{CatalogQuery(query, filters, ranges)}", "facets{CatalogQuery(query, filters, ranges, null, all, search)}"),
            ("int? page = null)", "int? page = null, IEnumerable<string>? all = null, string? search = null)"));
        return After(result, "parts.Add(\"page=\" + page);",
            "        parts.AddRange((all ?? []).Select(a => \"all=\" + Uri.EscapeDataString(a)));",
            "        if (!string.IsNullOrEmpty(search))",
            "            parts.Add(\"facetSearch=\" + Uri.EscapeDataString(search));");
    }

    public static IReadOnlyList<string> BlazorHandlers(IReadOnlyList<string> lines)
    {
        var result = Swap(lines, ("CatalogNarrowAsync(query, FacetFilters, target, ranges)", "CatalogNarrowAsync(query, FacetFilters, target, ranges, FacetSize, FacetSort)"),
            ("CatalogFacetsAsync(query, FacetFilters, ranges)", "CatalogFacetsAsync(query, FacetFilters, ranges, FacetAll, FacetSearch)"),
            ("FacetFilters.Clear();", "FacetFilters.Clear();\n        FacetAll.Clear();\n        FacetSearch = \"\";"));
        result = After(result, "private string? FacetText;", "    private string FacetSort = \"\";", "    private int FacetSize = 25;", "    private readonly List<string> FacetAll = [];", "    private string FacetSearch = \"\";");
        return After(result, "private Task FindProductsAsync() => NarrowByAsync(1);",
            "",
            "    private Task ChangeSortAsync(string? value)",
            "    {",
            "        FacetSort = value ?? \"\";",
            "        return NarrowByAsync(1);",
            "    }",
            "",
            "    private Task ChangeSizeAsync(string? value)",
            "    {",
            "        FacetSize = int.TryParse(value, out int size) ? size : 25;",
            "        return NarrowByAsync(1);",
            "    }",
            "",
            "    private Task ShowAllAsync(string name)",
            "    {",
            "        if (!FacetAll.Contains(name))",
            "            FacetAll.Add(name);",
            "        return NarrowByAsync(1);",
            "    }",
            "",
            "    private Task SearchFacetAsync(string name, string? text)",
            "    {",
            "        FacetSearch = string.IsNullOrEmpty(text) ? \"\" : name + \":\" + text;",
            "        return NarrowByAsync(1);",
            "    }",
            "",
            "    private string SearchOf(string name) => FacetSearch.StartsWith(name + \":\") ? FacetSearch[(name.Length + 1)..] : \"\";",
            "",
            "    private string ShareAddress()",
            "    {",
            "        var parts = new List<string>();",
            "        if (!string.IsNullOrWhiteSpace(FacetQuery))",
            "            parts.Add(\"find=\" + Uri.EscapeDataString(FacetQuery.Trim()));",
            "        parts.AddRange(FacetFilters.Select(f => \"facet=\" + Uri.EscapeDataString(f)));",
            "        parts.AddRange(FacetRanges.Where(r => r.Value.Min.Length > 0 || r.Value.Max.Length > 0).Select(r => \"range=\" + Uri.EscapeDataString($\"{r.Key}:{r.Value.Min}:{r.Value.Max}\")));",
            "        if (FacetSort.Length > 0)",
            "            parts.Add(\"sort=\" + Uri.EscapeDataString(FacetSort));",
            "        if (FacetSize != 25)",
            "            parts.Add(\"size=\" + FacetSize);",
            "        return Navigation.ToAbsoluteUri(Navigation.Uri).GetLeftPart(UriPartial.Path) + (parts.Count == 0 ? \"\" : \"?\" + string.Join(\"&\", parts));",
            "    }",
            "",
            "    private async Task ShareAsync()",
            "    {",
            "        try { await Js.InvokeVoidAsync(\"navigator.clipboard.writeText\", ShareAddress()); }",
            "        catch (JSException) { }",
            "    }",
            "",
            "    // an address that was shared opens with its keyword, values, ranges, sort and page size already chosen",
            "    private async Task RestoreSharedAsync()",
            "    {",
            "        var given = System.Web.HttpUtility.ParseQueryString(Navigation.ToAbsoluteUri(Navigation.Uri).Query);",
            "        var filters = given.GetValues(\"facet\") ?? [];",
            "        var ranges = given.GetValues(\"range\") ?? [];",
            "        if (string.IsNullOrEmpty(given[\"find\"]) && filters.Length == 0 && ranges.Length == 0 && string.IsNullOrEmpty(given[\"sort\"]) && string.IsNullOrEmpty(given[\"size\"]))",
            "            return;",
            "        FacetQuery = given[\"find\"];",
            "        FacetFilters.Clear();",
            "        FacetFilters.AddRange(filters);",
            "        FacetRanges.Clear();",
            "        foreach (string range in ranges)",
            "        {",
            "            var pieces = range.Split(':');",
            "            if (pieces.Length >= 3)",
            "                FacetRanges[string.Join(\":\", pieces[..^2])] = (pieces[^2], pieces[^1]);",
            "        }",
            "        FacetSort = given[\"sort\"] ?? \"\";",
            "        FacetSize = int.TryParse(given[\"size\"], out int size) ? size : 25;",
            "        await NarrowByAsync(1);",
            "    }");
    }

    public static IReadOnlyList<string> BlazorBox(IReadOnlyList<string> lines, CatalogListControls list)
    {
        var result = After(lines, "@onclick=\"ClearFacets\"",
            $"    <button type=\"button\" @onclick=\"ShareAsync\">{ShareCaption}</button>",
            $"    <select aria-label=\"{SortLabel}\" @onchange=\"e => ChangeSortAsync(e.Value?.ToString())\">{Options(list, "<option value=\"\">", "</option>")}</select>",
            $"    <select aria-label=\"{SizeLabel}\" @onchange=\"e => ChangeSizeAsync(e.Value?.ToString())\">{string.Concat(Sizes.Select(s => $"<option value=\"{s}\">{s}</option>"))}</select>");
        return After(result, "<legend>@group.Key</legend>",
            $"                <input type=\"text\" aria-label=\"@($\"{SearchLabel} {{group.Key}}\")\" placeholder=\"{SearchLabel}\" value=\"@SearchOf(group.Key)\" @onchange=\"e => SearchFacetAsync(group.Key, e.Value?.ToString())\" />",
            "                @if (!FacetAll.Contains(group.Key))",
            "                {",
            $"                    <button type=\"button\" @onclick=\"() => ShowAllAsync(group.Key)\">{ShowAllCaption}</button>",
            "                }");
    }

    public static string BlazorTest(string row, string route) =>
        "\n"
        + "    [TestMethod]\n"
        + "    public void Sorts_the_products_and_changes_the_page_size()\n"
        + "    {\n"
        + $"        Api.Answer(\"/{CatalogPlan.FacetsRoute}\", \"{CatalogScreens.FacetsJson}\");\n"
        + $"        Api.Answer(\"/{CatalogPlan.NarrowRoute}\", \"{CatalogScreens.PageJson}\");\n"
        + $"        Api.Answer(\"/1\", {row});\n"
        + "        var page = Open();\n"
        + $"        page.Find(\"[aria-label=\\\"{SortLabel}\\\"]\").Change(\"name\");\n"
        + "        page.WaitForAssertion(() => Assert.IsTrue(Api.Requests.Any(r => r.Path.Contains(\"sort=name\"))));\n"
        + $"        page.Find(\"[aria-label=\\\"{SizeLabel}\\\"]\").Change(\"50\");\n"
        + "        page.WaitForAssertion(() => Assert.IsTrue(Api.Requests.Any(r => r.Path.Contains(\"pageSize=50\"))));\n"
        + "    }\n"
        + "\n"
        + "    [TestMethod]\n"
        + "    public void Searches_inside_a_facet_and_shows_all_its_values()\n"
        + "    {\n"
        + $"        Api.Answer(\"/{CatalogPlan.FacetsRoute}\", \"{CatalogScreens.FacetsJson}\");\n"
        + $"        Api.Answer(\"/{CatalogPlan.NarrowRoute}\", \"{CatalogScreens.PageJson}\");\n"
        + $"        Api.Answer(\"/1\", {row});\n"
        + "        var page = Open();\n"
        + $"        page.FindAll(\"button\").First(b => b.TextContent.Trim() == \"{CatalogScreens.FindCaption}\").Click();\n"
        + $"        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, \"{CatalogScreens.TestCountText}\"));\n"
        + $"        page.Find(\"[aria-label=\\\"{SearchLabel} Material\\\"]\").Change(\"cop\");\n"
        + "        page.WaitForAssertion(() => Assert.IsTrue(Api.Requests.Any(r => r.Path.Contains(\"facetSearch=Material%3Acop\"))));\n"
        + $"        page.FindAll(\"button\").First(b => b.TextContent.Trim() == \"{ShowAllCaption}\").Click();\n"
        + "        page.WaitForAssertion(() => Assert.IsTrue(Api.Requests.Any(r => r.Path.Contains(\"all=\"))));\n"
        + "    }\n"
        + "\n"
        + "    [TestMethod]\n"
        + "    public void Shares_the_address_of_the_filtered_list_and_opens_an_address_that_was_shared()\n"
        + "    {\n"
        + $"        Api.Answer(\"/{CatalogPlan.FacetsRoute}\", \"{CatalogScreens.FacetsJson}\");\n"
        + $"        Api.Answer(\"/{CatalogPlan.NarrowRoute}\", \"{CatalogScreens.PageJson}\");\n"
        + $"        Api.Answer(\"/1\", {row});\n"
        + $"        Services.GetRequiredService<NavigationManager>().NavigateTo(\"{route}?find=romex&facet=Material%3ACopper&sort=name&size=50\");\n"
        + "        var page = Open();\n"
        + "        page.WaitForAssertion(() => Assert.IsTrue(Api.Requests.Any(r => r.Path.Contains(\"q=romex\") && r.Path.Contains(\"filter=Material%3ACopper\") && r.Path.Contains(\"sort=name\") && r.Path.Contains(\"pageSize=50\"))));\n"
        + "        JSInterop.SetupVoid(\"navigator.clipboard.writeText\", _ => true).SetVoidResult();\n"
        + $"        page.FindAll(\"button\").First(b => b.TextContent.Trim() == \"{ShareCaption}\").Click();\n"
        + "        page.WaitForAssertion(() => Assert.HasCount(1, JSInterop.Invocations[\"navigator.clipboard.writeText\"]));\n"
        + "        string shared = (string)JSInterop.Invocations[\"navigator.clipboard.writeText\"].Single().Arguments[0]!;\n"
        + "        StringAssert.Contains(shared, \"find=romex\");\n"
        + "        StringAssert.Contains(shared, \"facet=Material%3ACopper\");\n"
        + "        StringAssert.Contains(shared, \"sort=name\");\n"
        + "        StringAssert.Contains(shared, \"size=50\");\n"
        + "    }\n"
        + "\n";
}
