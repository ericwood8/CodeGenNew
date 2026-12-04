namespace CodeGenNew.Core.Catalog;

/// <summary> What the category chips (<see cref="CatalogShape.Category"/>) add to the catalog box, on top of the list controls: a row of buttons with the categories under the chosen one (each with the number of products under it)
/// and the ones above it, read from <c>GET categories</c>; choosing one sends <c>category=</c> to <c>facets</c> and <c>narrow</c>. These changes are made on the lines the list controls already changed. </summary>
public static class CatalogCategoryScreens
{
    public const string BoxLabel = "Categories";
    public const string AllCaption = "All";
    public const string ShareName = "category";
    public const string TestTop = "{ trail: [], children: [{ id: 1, name: 'Wire and Cable', count: 4 }, { id: 2, name: 'Conduit', count: 2 }] }";
    public const string TestUnder = "{ trail: [{ id: 1, name: 'Wire and Cable' }], children: [{ id: 3, name: 'Building Wire', count: 3 }] }";

    private const string Answer = "{ trail: { id: number | string; name: string | null }[]; children: { id: number | string; name: string | null; count: number }[] }";

    private static List<string> Swap(IReadOnlyList<string> lines, params (string From, string To)[] changes)
    {
        var result = lines.ToList();
        foreach (var (from, to) in changes)
        {
            int index = result.FindIndex(l => l.Contains(from));
            if (index < 0)
                throw new InvalidOperationException($"The catalog lines have no \"{from}\" to change for the categories.");
            result[index] = result[index].Replace(from, to);
        }
        return result;
    }

    private static List<string> SwapAll(IReadOnlyList<string> lines, params (string From, string To)[] changes) =>
        lines.Select(l => changes.Aggregate(l, (text, change) => text.Replace(change.From, change.To))).ToList();

    private static List<string> After(IReadOnlyList<string> lines, string anchor, params string[] extra)
    {
        var result = lines.ToList();
        int index = result.FindIndex(l => l.Contains(anchor));
        if (index < 0)
            throw new InvalidOperationException($"The catalog lines have no \"{anchor}\" to follow for the categories.");
        result.InsertRange(index + 1, extra);
        return result;
    }

    private static List<string> Before(IReadOnlyList<string> lines, string anchor, params string[] extra)
    {
        var result = lines.ToList();
        int index = result.FindIndex(l => l.Contains(anchor));
        if (index < 0)
            throw new InvalidOperationException($"The catalog lines have no \"{anchor}\" to precede for the categories.");
        result.InsertRange(index, extra);
        return result;
    }

    public static IReadOnlyList<string> ReactApi(IReadOnlyList<string> lines, string restPath)
    {
        var result = Swap(lines, ("all: string[] = [], search = '') =>", "all: string[] = [], search = '', category = '') =>"),
            ("...(search ? [['facetSearch', search]] : [])", "...(search ? [['facetSearch', search]] : []), ...(category ? [['category', category]] : [])"),
            ("sort = '', size = 25) =>", "sort = '', size = 25, category = '') =>"),
            ("...(sort ? [['sort', sort]] : [])", "...(sort ? [['sort', sort]] : []), ...(category ? [['category', category]] : [])"));
        result.Add($"  catalogCategories: (parent?: number | string) => request<{Answer}>(`{restPath}/{CatalogPlan.CategoriesRoute}${{parent === undefined ? '' : `?parent=${{parent}}`}}`),");
        return result;
    }

    public static IReadOnlyList<string> ReactHandlers(IReadOnlyList<string> lines, string apiVar)
    {
        var result = Swap(lines, ("search = facetSearch, given?: string[]) => {", "search = facetSearch, given?: string[], category = facetCategory) => {"),
            ("catalogFacets(query, filters, ranges, all, search)", "catalogFacets(query, filters, ranges, all, search, category)"),
            ("catalogNarrow(query, filters, pageNumber, ranges, sort, size)", "catalogNarrow(query, filters, pageNumber, ranges, sort, size, category)"),
            ("const clearFacets = () => { setFacetFilters([]);", "const clearFacets = () => { setFacetFilters([]); setFacetCategory(''); loadCategories();"),
            ("...(facetSize !== 25 ? [['size', String(facetSize)]] : [])", "...(facetSize !== 25 ? [['size', String(facetSize)]] : []), ...(facetCategory ? [['category', facetCategory]] : [])"),
            ("if (!query && filters.length === 0 && ranges.length === 0 && !sort && !given.get('size')) return;", "if (!query && filters.length === 0 && ranges.length === 0 && !sort && !given.get('size') && !given.get('category')) return;"),
            ("narrowBy(query, filters, 1, sort, size, [], '', ranges);", "setFacetCategory(given.get('category') ?? '');\n    narrowBy(query, filters, 1, sort, size, [], '', ranges, given.get('category') ?? '');"));
        result = After(result, "const [facetSearch, setFacetSearch] = useState('');",
            "  const [facetCategory, setFacetCategory] = useState('');",
            $"  const [categoryTrail, setCategoryTrail] = useState<{Answer}['trail']>([]);",
            $"  const [categoryChips, setCategoryChips] = useState<{Answer}['children']>([]);");
        return After(result, "const findProducts = () =>",
            $"  const loadCategories = (parent?: number | string) => {apiVar}.catalogCategories(parent).then((answer) => {{ setCategoryTrail(answer.trail); setCategoryChips(answer.children); }}).catch(() => setFacetText('{CatalogScreens.FailedText}'));",
            "  const chooseCategory = (id?: number | string) => { const next = id === undefined ? '' : String(id); setFacetCategory(next); loadCategories(id); narrowBy(facetQuery.trim(), facetFilters, 1, facetSort, facetSize, facetAll, facetSearch, undefined, next); };",
            "  useEffect(() => { const given = new URLSearchParams(window.location.search).get('category'); loadCategories(given || undefined); }, []);");
    }

    public static IReadOnlyList<string> ReactBox(IReadOnlyList<string> lines) =>
        After(lines, "onClick={clearFacets}",
            $"        <nav aria-label=\"{BoxLabel}\">",
            $"          <button type=\"button\" onClick={{() => chooseCategory()}}>{AllCaption}</button>",
            "          {categoryTrail.map((step) => <button type=\"button\" key={`trail${step.id}`} onClick={() => chooseCategory(step.id)}>{step.name}</button>)}",
            "          {categoryChips.map((chip) => <button type=\"button\" key={chip.id} onClick={() => chooseCategory(chip.id)}>{chip.name} ({chip.count})</button>)}",
            "        </nav>");

    public static IReadOnlyList<string> ReactTests(IReadOnlyList<string> lines, string apiVar, string pageName, bool routed, string? gridKey)
    {
        var result = SwapAll(lines, (", 25)", ", 25, '')"), (", 50)", ", 50, '')"), ("[], '');", "[], '', '');"), ("'Material:cop');", "'Material:cop', '');"));
        string render = routed ? $"    render(<MemoryRouter><{pageName} /></MemoryRouter>);" : $"    render(<{pageName} />);";
        string[] getById = gridKey is null ? [] : [$"    vi.spyOn({apiVar}, 'getById').mockResolvedValue({{ {gridKey}: 1 }} as never);"];
        result.AddRange(
        [
            "",
            "  it('narrows by the categories under the chosen one', async () => {",
            $"    vi.spyOn({apiVar}, 'catalogFacets').mockResolvedValue({CatalogScreens.TestFacets} as never);",
            $"    const narrow = vi.spyOn({apiVar}, 'catalogNarrow').mockResolvedValue({CatalogScreens.TestPage} as never);",
            .. getById,
            $"    const categories = vi.spyOn({apiVar}, 'catalogCategories').mockImplementation((parent) => Promise.resolve((parent === undefined ? {TestTop} : {TestUnder}) as never));",
            render,
            "    fireEvent.click(await screen.findByText('Wire and Cable (4)'));",
            "    expect(categories).toHaveBeenLastCalledWith(1);",
            "    expect(narrow).toHaveBeenLastCalledWith('', [], 1, [], '', 25, '1');",
            "    fireEvent.click(await screen.findByText('Building Wire (3)'));",
            "    expect(narrow).toHaveBeenLastCalledWith('', [], 1, [], '', 25, '3');",
            $"    fireEvent.click(screen.getByText('{AllCaption}'));",
            "    expect(narrow).toHaveBeenLastCalledWith('', [], 1, [], '', 25, '');",
            "  });",
        ]);
        return result;
    }

    public static IReadOnlyList<string> AngularService(IReadOnlyList<string> lines, string urlMember)
    {
        var result = Swap(lines, ("all: string[] = [], search = ''): Observable<", "all: string[] = [], search = '', category = ''): Observable<"),
            ("...(search ? { facetSearch: search } : {}) }", "...(search ? { facetSearch: search } : {}), ...(category ? { category } : {}) }"),
            ("sort = '', size = 25): Observable<", "sort = '', size = 25, category = ''): Observable<"),
            ("...(sort ? { sort } : {}) }", "...(sort ? { sort } : {}), ...(category ? { category } : {}) }"));
        result.AddRange(
        [
            "",
            $"    catalogCategories(parent?: number | string): Observable<{Answer}> {{",
            $"        return this.http.get<{Answer}>(`${{this.{urlMember}}}/{CatalogPlan.CategoriesRoute}`, {{ params: parent === undefined ? {{}} : {{ parent: String(parent) }} }});",
            "    }",
        ]);
        return result;
    }

    public static IReadOnlyList<string> AngularHandlers(IReadOnlyList<string> lines)
    {
        var result = Swap(lines, ("this.service.catalogFacets(query, this.facetFilters, ranges, this.facetAll, this.facetSearch)", "this.service.catalogFacets(query, this.facetFilters, ranges, this.facetAll, this.facetSearch, this.facetCategory)"),
            ("this.service.catalogNarrow(query, this.facetFilters, pageNumber, ranges, this.facetSort, this.facetSize)", "this.service.catalogNarrow(query, this.facetFilters, pageNumber, ranges, this.facetSort, this.facetSize, this.facetCategory)"),
            ("this.facetSearch = '';", "this.facetSearch = '';\n    this.facetCategory = '';\n    this.loadCategories();"),
            ("if (this.facetSize !== 25) { params.append('size', String(this.facetSize)); }", "if (this.facetSize !== 25) { params.append('size', String(this.facetSize)); }\n    if (this.facetCategory) { params.append('category', this.facetCategory); }"),
            ("&& !given.get('size')) { return; }", "&& !given.get('size') && !given.get('category')) { return; }"),
            ("this.facetSize = Number(given.get('size')) || 25;", "this.facetSize = Number(given.get('size')) || 25;\n    this.facetCategory = given.get('category') ?? '';"),
            ("queueMicrotask(() => this.restoreFromAddress());", "queueMicrotask(() => { this.loadCategories(new URLSearchParams(window.location.search).get('category') || undefined); this.restoreFromAddress(); });"));
        result = After(result, "  facetSearch = '';",
            "  facetCategory = '';",
            $"  categoryTrail: {Answer}['trail'] = [];",
            $"  categoryChips: {Answer}['children'] = [];");
        return Before(result, "  findProducts(): void {",
            "  loadCategories(parent?: number | string): void {",
            "    this.service.catalogCategories(parent).subscribe({",
            "      next: (answer) => { this.categoryTrail = answer.trail; this.categoryChips = answer.children; },",
            "      error: () => { this.categoryTrail = []; this.categoryChips = []; }",
            "    });",
            "  }",
            "",
            "  chooseCategory(id?: number | string): void {",
            "    this.facetCategory = id === undefined ? '' : String(id);",
            "    this.loadCategories(id);",
            "    this.narrowBy(1);",
            "  }",
            "");
    }

    public static IReadOnlyList<string> AngularBox(IReadOnlyList<string> lines) =>
        After(lines, "(click)=\"clearFacets()\"",
            $"            <nav aria-label=\"{BoxLabel}\">",
            $"                <button class=\"btn btn-outline-secondary\" type=\"button\" (click)=\"chooseCategory()\"> {AllCaption} </button>",
            "                <button class=\"btn btn-outline-secondary\" type=\"button\" *ngFor=\"let step of categoryTrail\" (click)=\"chooseCategory(step.id)\">{{ step.name }}</button>",
            "                <button class=\"btn btn-outline-primary\" type=\"button\" *ngFor=\"let chip of categoryChips\" (click)=\"chooseCategory(chip.id)\">{{ chip.name }} ({{ chip.count }})</button>",
            "            </nav>");

    public static string AngularTest(string keyProp) =>
        "\n  it('narrows by the categories under the chosen one', () => {\n"
        + "    const http = TestBed.inject(HttpTestingController);\n"
        + "    const top = http.match((r) => r.url.endsWith('/" + CatalogPlan.CategoriesRoute + "') && !r.params.has('parent'));\n"
        + "    if (top.length === 0) { component.loadCategories(); }\n"
        + "    (top.length === 0 ? [http.expectOne((r) => r.url.endsWith('/" + CatalogPlan.CategoriesRoute + "') && !r.params.has('parent'))] : top).forEach((request) => request.flush(" + TestTop + "));\n"
        + "    expect(component.categoryChips.length).toBe(2);\n"
        + "    component.chooseCategory(1);\n"
        + "    http.expectOne((r) => r.url.endsWith('/" + CatalogPlan.CategoriesRoute + "') && r.params.get('parent') === '1').flush(" + TestUnder + ");\n"
        + $"    http.expectOne((r) => r.url.endsWith('/{CatalogPlan.FacetsRoute}') && r.params.get('category') === '1').flush({CatalogScreens.TestFacets});\n"
        + $"    http.expectOne((r) => r.url.endsWith('/{CatalogPlan.NarrowRoute}') && r.params.get('category') === '1').flush({CatalogScreens.TestPage});\n"
        + $"    http.expectOne((r) => r.url.endsWith('/1') || r.url.endsWith('(1)')).flush({{ {keyProp}: 1 }});\n"
        + "    expect(component.categoryTrail[0].name).toBe('Wire and Cable');\n"
        + "    expect(component.shareAddress()).toContain('category=1');\n"
        + "  });\n";

    public static IReadOnlyList<string> Client(IReadOnlyList<string> lines, string route)
    {
        var result = Swap(lines, ("IEnumerable<string>? all = null, string? search = null) =>", "IEnumerable<string>? all = null, string? search = null, string? category = null) =>"),
            ("CatalogQuery(query, filters, ranges, null, all, search)", "CatalogQuery(query, filters, ranges, null, all, search, category)"),
            ("int? pageSize = null, string? sort = null)", "int? pageSize = null, string? sort = null, string? category = null)"),
            ("CatalogQuery(query, filters, ranges, page)", "CatalogQuery(query, filters, ranges, page, null, null, category)"),
            ("int? page = null, IEnumerable<string>? all = null, string? search = null)", "int? page = null, IEnumerable<string>? all = null, string? search = null, string? category = null)"));
        result = After(result, "parts.Add(\"facetSearch=\" + Uri.EscapeDataString(search));", "        if (!string.IsNullOrEmpty(category))", "            parts.Add(\"category=\" + Uri.EscapeDataString(category));");
        result.AddRange(
        [
            "",
            $"    public async Task<System.Text.Json.JsonElement> CatalogCategoriesAsync(string? parent = null) => await (await http.GetAsync($\"{route}/{CatalogPlan.CategoriesRoute}{{(string.IsNullOrEmpty(parent) ? \"\" : \"?parent=\" + Uri.EscapeDataString(parent))}}\")).ReadAsync<System.Text.Json.JsonElement>();",
        ]);
        return result;
    }

    public static IReadOnlyList<string> BlazorHandlers(IReadOnlyList<string> lines)
    {
        var result = Swap(lines, ("CatalogFacetsAsync(query, FacetFilters, ranges, FacetAll, FacetSearch)", "CatalogFacetsAsync(query, FacetFilters, ranges, FacetAll, FacetSearch, FacetCategory)"),
            ("CatalogNarrowAsync(query, FacetFilters, target, ranges, FacetSize, FacetSort)", "CatalogNarrowAsync(query, FacetFilters, target, ranges, FacetSize, FacetSort, FacetCategory)"),
            ("FacetAll.Clear();", "FacetAll.Clear();\n        FacetCategory = \"\";\n        _ = LoadCategoriesAsync(null);"),
            ("parts.Add(\"size=\" + FacetSize);", "parts.Add(\"size=\" + FacetSize);\n        if (FacetCategory.Length > 0)\n            parts.Add(\"category=\" + Uri.EscapeDataString(FacetCategory));"),
            ("var given = System.Web.HttpUtility.ParseQueryString(Navigation.ToAbsoluteUri(Navigation.Uri).Query);", "var given = System.Web.HttpUtility.ParseQueryString(Navigation.ToAbsoluteUri(Navigation.Uri).Query);\n        FacetCategory = given[\"category\"] ?? \"\";\n        await LoadCategoriesAsync(FacetCategory.Length == 0 ? null : FacetCategory);"),
            ("&& string.IsNullOrEmpty(given[\"size\"]))", "&& string.IsNullOrEmpty(given[\"size\"]) && FacetCategory.Length == 0)"));
        result = After(result, "private readonly List<string> FacetAll = [];",
            "    private string FacetCategory = \"\";",
            "    private sealed record CategoryStep(string Id, string Name);",
            "    private sealed record CategoryChip(string Id, string Name, int Count);",
            "    private List<CategoryStep> CategoryTrail = [];",
            "    private List<CategoryChip> CategoryChips = [];");
        return After(result, "private Task FindProductsAsync() => NarrowByAsync(1);",
            "",
            "    private async Task LoadCategoriesAsync(string? parent)",
            "    {",
            "        try",
            "        {",
            "            var answer = await Client.CatalogCategoriesAsync(parent);",
            "            CategoryTrail = answer.GetProperty(\"trail\").EnumerateArray().Select(s => new CategoryStep(s.GetProperty(\"id\").ToString(), s.GetProperty(\"name\").GetString() ?? \"\")).ToList();",
            "            CategoryChips = answer.GetProperty(\"children\").EnumerateArray().Select(c => new CategoryChip(c.GetProperty(\"id\").ToString(), c.GetProperty(\"name\").GetString() ?? \"\", c.GetProperty(\"count\").GetInt32())).ToList();",
            "        }",
            "        catch (Exception ex) when (ex is ApiException or HttpRequestException or InvalidOperationException or KeyNotFoundException)",
            "        {",
            "            CategoryTrail = [];",
            "            CategoryChips = [];",
            "        }",
            "    }",
            "",
            "    private async Task ChooseCategoryAsync(string? id)",
            "    {",
            "        FacetCategory = id ?? \"\";",
            "        await LoadCategoriesAsync(id);",
            "        await NarrowByAsync(1);",
            "    }");
    }

    public static IReadOnlyList<string> BlazorBox(IReadOnlyList<string> lines) =>
        After(lines, "@onclick=\"ClearFacets\"",
            $"    <nav aria-label=\"{BoxLabel}\">",
            $"        <button type=\"button\" @onclick=\"() => ChooseCategoryAsync(null)\">{AllCaption}</button>",
            "        @foreach (var step in CategoryTrail)",
            "        {",
            "            var stepId = step.Id;",
            "            <button type=\"button\" @onclick=\"() => ChooseCategoryAsync(stepId)\">@step.Name</button>",
            "        }",
            "        @foreach (var chip in CategoryChips)",
            "        {",
            "            var chipId = chip.Id;",
            "            <button type=\"button\" @onclick=\"() => ChooseCategoryAsync(chipId)\">@chip.Name (@chip.Count)</button>",
            "        }",
            "    </nav>");

    private const string TopJson = "{ \\\"trail\\\": [], \\\"children\\\": [{ \\\"id\\\": 1, \\\"name\\\": \\\"Wire and Cable\\\", \\\"count\\\": 4 }, { \\\"id\\\": 2, \\\"name\\\": \\\"Conduit\\\", \\\"count\\\": 2 }] }";

    public static string BlazorTest(string row) =>
        "\n"
        + "    [TestMethod]\n"
        + "    public void Narrows_by_the_categories_under_the_chosen_one()\n"
        + "    {\n"
        + $"        Api.Answer(\"/{CatalogPlan.FacetsRoute}\", \"{CatalogScreens.FacetsJson}\");\n"
        + $"        Api.Answer(\"/{CatalogPlan.NarrowRoute}\", \"{CatalogScreens.PageJson}\");\n"
        + $"        Api.Answer(\"/{CatalogPlan.CategoriesRoute}\", \"{TopJson}\");\n"
        + $"        Api.Answer(\"/1\", {row});\n"
        + "        var page = Open();\n"
        + "        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, \"Wire and Cable (4)\"));\n"
        + "        page.FindAll(\"button\").First(b => b.TextContent.Trim() == \"Wire and Cable (4)\").Click();\n"
        + "        page.WaitForAssertion(() => Assert.IsTrue(Api.Requests.Any(r => r.Path.Contains(\"categories?parent=1\")) && Api.Requests.Any(r => r.Path.Contains(\"narrow?\") && r.Path.Contains(\"category=1\"))));\n"
        + "    }\n"
        + "\n";
}
