namespace CodeGenNew.Core.Catalog;

/// <summary> What <c>ProductPage</c> adds to the catalog box of a product list: a Details button on each product that opens the page of the product (a breadcrumb along the category path, the title, the manufacturer, the UPC and the catalog number,
/// the detail text and a Specifications table of the attributes), read from <c>GET {id}/page</c>, and a Recently Viewed strip of the products opened last. React and Angular keep the strip in the browser's storage;
/// Blazor keeps it while the page is open. Each front end's lines are first written without them, and these changes are made on those lines, so a project without the setting keeps its output. </summary>
public static class CatalogPageScreens
{
    public const string DetailsCaption = "Details";
    public const string PageLabel = "Product page";
    public const string BreadcrumbLabel = "Breadcrumb";
    public const string SpecificationsLabel = "Specifications";
    public const string RecentlyViewedLabel = "Recently Viewed";
    public const string ManufacturerLabel = "Manufacturer";
    public const string CodeLabel = "Catalog number";
    public const string UpcLabel = "UPC";
    public const string CloseCaption = "Close";
    public const string OpenCaption = "Open the page";
    public const string FailedText = "The product could not be shown.";

    public const string TestAnswer = "{ product: { id: 1, title: 'Building Wire', code: 'NM-B-14/2', maker: 'Southwire', upc: '012345678905', picture: null, detail: 'Solid copper conductor' }, trail: [{ id: 1, name: 'Wire' }, { id: 2, name: 'Building Wire Cable' }], documents: [], attributes: [{ name: 'Gauge', values: ['14 AWG'] }] }";
    public const string TestDetail = "Solid copper conductor";
    public const string TestTrail = "Wire / Building Wire Cable";
    public const string TestValue = "14 AWG";
    public const string TestLabel = "NM-B-14/2 - Building Wire";

    internal const string Answer = "{ product: { id: number | string; title: string | null; code: string | null; maker: string | null; upc: string | null; picture: string | null; detail: string | null }; trail: { id: number | string; name: string | null }[]; documents: { id: number | string; name: string | null; kind: string | null; url: string | null }[]; attributes: { name: string; values: string[] }[] }";

    private static List<string> After(IReadOnlyList<string> lines, string anchor, params string[] extra)
    {
        var result = lines.ToList();
        int index = result.FindIndex(l => l.Contains(anchor));
        if (index < 0)
            throw new InvalidOperationException($"The catalog lines have no \"{anchor}\" to follow for the product page.");
        result.InsertRange(index + 1, extra);
        return result;
    }

    private static IReadOnlyList<string> Link(IReadOnlyList<string> lines, string anchor, string line)
    {
        var result = lines.ToList();
        int index = result.FindIndex(l => l.Contains(anchor));
        if (index < 0)
            throw new InvalidOperationException($"The catalog lines have no \"{anchor}\" to precede for the product page.");
        result.Insert(index, line);
        return result;
    }

    private static List<string> Swap(IReadOnlyList<string> lines, string anchor, string from, string to)
    {
        var result = lines.ToList();
        int index = result.FindIndex(l => l.Contains(anchor));
        if (index < 0 || !result[index].Contains(from))
            throw new InvalidOperationException($"The catalog lines have no \"{anchor}\" with \"{from}\" to change for the product page.");
        result[index] = result[index].Replace(from, to);
        return result;
    }

    public static IReadOnlyList<string> ReactApi(IReadOnlyList<string> lines, string restPath) =>
        [.. lines, $"  catalogPage: (id: number | string) => request<{Answer}>(`{restPath}/${{encodeURIComponent(String(id))}}/{CatalogPlan.PageRoute}`),"];

    public static IReadOnlyList<string> ReactHandlers(IReadOnlyList<string> lines, string apiVar) =>
    [
        .. lines,
        "",
        "  // the page of one product (ProductPage): its fields, the category path and the attributes, and the products opened last (kept in the browser)",
        "  const viewedKey = 'recentlyViewed:' + window.location.pathname;",
        "  const readViewed = (): { id: number | string; label: string }[] => { try { return JSON.parse(window.localStorage.getItem(viewedKey) ?? '[]'); } catch { return []; } };",
        $"  const [productPage, setProductPage] = useState<{Answer} | null>(null);",
        "  const [recentlyViewed, setRecentlyViewed] = useState(readViewed);",
        "  const [pageText, setPageText] = useState('');",
        $"  const openPage = (id: number | string) => {apiVar}.catalogPage(id).then((answer) => {{",
        "    setProductPage(answer);",
        "    setPageText('');",
        "    const label = [answer.product.code, answer.product.title].filter(Boolean).join(' - ');",
        "    const next = [{ id, label }, ...recentlyViewed.filter((entry) => entry.id !== id)].slice(0, 8);",
        "    setRecentlyViewed(next);",
        "    try { window.localStorage.setItem(viewedKey, JSON.stringify(next)); } catch { /* storage is not available */ }",
        $"  }}).catch(() => setPageText('{FailedText}'));",
    ];

    public static IReadOnlyList<string> ReactBox(IReadOnlyList<string> lines, CatalogViewPlan? view)
    {
        string link = view is null ? "" : $"            <a href={{{ReactAddress(view)}}}>{OpenCaption}</a>{{' '}}";
        string button = $" <button type=\"button\" aria-label={{`{DetailsCaption} ${{[item.code, item.title].filter(Boolean).join(' - ')}}`}} onClick={{() => openPage(item.id)}}>{DetailsCaption}</button></li>";
        var page = After(Swap(lines, "{item.id}>", "</li>", button), "{facetText && <span",
            "        {pageText && <span role=\"alert\">{pageText}</span>}",
            "        {productPage && (",
            $"          <article aria-label=\"{PageLabel}\">",
            $"            <nav aria-label=\"{BreadcrumbLabel}\">{{productPage.trail.map((step) => step.name).join(' / ')}}</nav>",
            "            <h3>{productPage.product.title}</h3>",
            "            {productPage.product.picture && <img src={productPage.product.picture} alt={productPage.product.title ?? ''} />}",
            "            <dl>",
            $"              {{productPage.product.maker && <><dt>{ManufacturerLabel}</dt><dd>{{productPage.product.maker}}</dd></>}}",
            $"              {{productPage.product.code && <><dt>{CodeLabel}</dt><dd>{{productPage.product.code}}</dd></>}}",
            $"              {{productPage.product.upc && <><dt>{UpcLabel}</dt><dd>{{productPage.product.upc}}</dd></>}}",
            "            </dl>",
            "            {productPage.product.detail && <p>{productPage.product.detail}</p>}",
            "            {productPage.attributes.length > 0 && (",
            $"              <table aria-label=\"{SpecificationsLabel}\">",
            "                <tbody>",
            "                  {productPage.attributes.map((spec) => <tr key={spec.name}><th scope=\"row\">{spec.name}</th><td>{spec.values.join(', ')}</td></tr>)}",
            "                </tbody>",
            "              </table>",
            "            )}",
            $"            <button type=\"button\" onClick={{() => setProductPage(null)}}>{CloseCaption}</button>",
            "          </article>",
            "        )}");
        return view is null ? page : Link(page, "setProductPage(null)", $"            <a href={{{ReactAddress(view)}}}>{OpenCaption}</a>{{' '}}");
    }

    /// <summary> The Recently Viewed strip, written under the paging bar and the Rows per page box of the page, not inside the Narrow by section. </summary>
    public static IReadOnlyList<string> ReactRecentlyViewed() =>
    [
        "      {recentlyViewed.length > 0 && (",
        $"        <section aria-label=\"{RecentlyViewedLabel}\">",
        $"          <h4>{RecentlyViewedLabel}</h4>",
        "          <ul>",
        "            {recentlyViewed.map((entry) => <li key={entry.id}><button type=\"button\" onClick={() => openPage(entry.id)}>{entry.label}</button></li>)}",
        "          </ul>",
        "        </section>",
        "      )}",
    ];

    public static IReadOnlyList<string> ReactTests(IReadOnlyList<string> lines, string apiVar, string pageName, bool routed, string? gridKey) =>
    [
        .. lines,
        "",
        "  it('opens the page of a product and remembers it', async () => {",
        "    window.localStorage.clear();",
        $"    vi.spyOn({apiVar}, 'catalogFacets').mockResolvedValue({CatalogScreens.TestFacets} as never);",
        $"    vi.spyOn({apiVar}, 'catalogNarrow').mockResolvedValue({CatalogScreens.TestPage} as never);",
        $"    const opened = vi.spyOn({apiVar}, 'catalogPage').mockResolvedValue({TestAnswer} as never);",
        .. gridKey is null ? Array.Empty<string>() : [$"    vi.spyOn({apiVar}, 'getById').mockResolvedValue({{ {gridKey}: 1 }} as never);"],
        routed ? $"    render(<MemoryRouter><{pageName} /></MemoryRouter>);" : $"    render(<{pageName} />);",
        $"    fireEvent.click(await screen.findByText('{CatalogScreens.FindCaption}'));",
        $"    fireEvent.click(await screen.findByLabelText('{DetailsCaption} {TestLabel}'));",
        "    expect(opened).toHaveBeenCalledWith(1);",
        $"    expect(await screen.findByText('{TestDetail}')).toBeInTheDocument();",
        $"    expect(screen.getByText('{TestValue}')).toBeInTheDocument();",
        $"    expect(screen.getByLabelText('{BreadcrumbLabel}')).toHaveTextContent('{TestTrail}');",
        $"    expect(screen.getByLabelText('{RecentlyViewedLabel}')).toBeInTheDocument();",
        "    window.localStorage.clear();",
        "  });",
    ];

    public static IReadOnlyList<string> AngularService(IReadOnlyList<string> lines, string urlMember) =>
    [
        .. lines,
        "",
        $"    catalogPage(id: number | string): Observable<{Answer}> {{",
        $"        return this.http.get<{Answer}>(`${{this.{urlMember}}}/${{encodeURIComponent(String(id))}}/{CatalogPlan.PageRoute}`);",
        "    }",
    ];

    public static IReadOnlyList<string> AngularHandlers(IReadOnlyList<string> lines, CatalogViewPlan? view) =>
    [
        .. lines,
        .. view is null ? Array.Empty<string>() : AngularAddress(view),
        "",
        "  // the page of one product (ProductPage): its fields, the category path and the attributes, and the products opened last (kept in the browser)",
        $"  productPage: {Answer} | null = null;",
        "  pageText = '';",
        "  recentlyViewed: { id: number | string; label: string }[] = this.readViewed();",
        "",
        "  private viewedKey(): string {",
        "    return 'recentlyViewed:' + window.location.pathname;",
        "  }",
        "",
        "  private readViewed(): { id: number | string; label: string }[] {",
        "    try { return JSON.parse(window.localStorage.getItem(this.viewedKey()) ?? '[]'); } catch { return []; }",
        "  }",
        "",
        "  breadcrumb(): string {",
        "    return this.productPage?.trail.map((step) => step.name).join(' / ') ?? '';",
        "  }",
        "",
        "  openPage(id: number | string): void {",
        "    this.service.catalogPage(id).subscribe({",
        "      next: (answer) => {",
        "        this.productPage = answer;",
        "        this.pageText = '';",
        "        const label = [answer.product.code, answer.product.title].filter(Boolean).join(' - ');",
        "        this.recentlyViewed = [{ id, label }, ...this.recentlyViewed.filter((entry) => entry.id !== id)].slice(0, 8);",
        "        try { window.localStorage.setItem(this.viewedKey(), JSON.stringify(this.recentlyViewed)); } catch { /* storage is not available */ }",
        "      },",
        $"      error: () => {{ this.pageText = '{FailedText}'; }}",
        "    });",
        "  }",
        "",
        "  closePage(): void {",
        "    this.productPage = null;",
        "  }",
    ];

    public static IReadOnlyList<string> AngularBox(IReadOnlyList<string> lines, CatalogViewPlan? view)
    {
        string button = $" <button class=\"btn btn-outline-secondary\" type=\"button\" [attr.aria-label]=\"'{DetailsCaption} ' + productLabel(item)\" (click)=\"openPage(item.id)\"> {DetailsCaption} </button></li>";
        var page = After(Swap(lines, "let item of facetRows.items", "</li>", button), "(click)=\"nextProducts()\"",
            "            <span role=\"alert\" *ngIf=\"pageText\">{{ pageText }}</span>",
            $"            <article *ngIf=\"productPage\" aria-label=\"{PageLabel}\">",
            $"                <nav aria-label=\"{BreadcrumbLabel}\">{{{{ breadcrumb() }}}}</nav>",
            "                <h3>{{ productPage.product.title }}</h3>",
            "                <ng-container *ngIf=\"productPage.product.picture\"><img [src]=\"productPage.product.picture\" [alt]=\"productPage.product.title ?? ''\" /></ng-container>",
            "                <dl>",
            $"                    <ng-container *ngIf=\"productPage.product.maker\"><dt>{ManufacturerLabel}</dt><dd>{{{{ productPage.product.maker }}}}</dd></ng-container>",
            $"                    <ng-container *ngIf=\"productPage.product.code\"><dt>{CodeLabel}</dt><dd>{{{{ productPage.product.code }}}}</dd></ng-container>",
            $"                    <ng-container *ngIf=\"productPage.product.upc\"><dt>{UpcLabel}</dt><dd>{{{{ productPage.product.upc }}}}</dd></ng-container>",
            "                </dl>",
            "                <p *ngIf=\"productPage.product.detail\">{{ productPage.product.detail }}</p>",
            $"                <table *ngIf=\"productPage.attributes.length > 0\" aria-label=\"{SpecificationsLabel}\">",
            "                    <tbody>",
            "                        <tr *ngFor=\"let spec of productPage.attributes\"><th scope=\"row\">{{ spec.name }}</th><td>{{ spec.values.join(', ') }}</td></tr>",
            "                    </tbody>",
            "                </table>",
            $"                <button class=\"btn btn-outline-secondary\" type=\"button\" (click)=\"closePage()\"> {CloseCaption} </button>",
            "            </article>",
            $"            <section *ngIf=\"recentlyViewed.length > 0\" aria-label=\"{RecentlyViewedLabel}\">",
            $"                <h4>{RecentlyViewedLabel}</h4>",
            "                <ul><li *ngFor=\"let entry of recentlyViewed\"><button class=\"btn btn-outline-secondary\" type=\"button\" (click)=\"openPage(entry.id)\">{{ entry.label }}</button></li></ul>",
            "            </section>");
        return view is null ? page : Link(page, "(click)=\"closePage()\"", $"                <a [href]=\"pageAddress()\">{OpenCaption}</a>");
    }

    public static string AngularTest() =>
        "\n"
        + "  it('opens the page of a product and remembers it', () => {\n"
        + "    const http = TestBed.inject(HttpTestingController);\n"
        + "    window.localStorage.clear();\n"
        + "    component.openPage(1);\n"
        + $"    http.expectOne((r) => r.url.endsWith('/1/{CatalogPlan.PageRoute}')).flush({TestAnswer});\n"
        + "    expect(component.productPage?.product.title).toBe('Building Wire');\n"
        + $"    expect(component.breadcrumb()).toBe('{TestTrail}');\n"
        + $"    expect(component.productPage?.attributes[0].values).toEqual(['{TestValue}']);\n"
        + $"    expect(component.recentlyViewed.map((entry) => entry.label)).toEqual(['{TestLabel}']);\n"
        + "    window.localStorage.clear();\n"
        + "  });\n";

    public static IReadOnlyList<string> Client(IReadOnlyList<string> lines, string route) =>
    [
        .. lines,
        "",
        $"    public async Task<System.Text.Json.JsonElement> CatalogPageAsync(string key) => await (await http.GetAsync($\"{route}/{{Uri.EscapeDataString(key)}}/{CatalogPlan.PageRoute}\")).ReadAsync<System.Text.Json.JsonElement>();",
    ];

    /// <param name="compare"> True when the Compare check boxes already keep the key of each product of the page. </param>
    public static IReadOnlyList<string> BlazorBox(IReadOnlyList<string> lines, bool compare, CatalogViewPlan? view)
    {
        var result = lines.ToList();
        string button = $"<button type=\"button\" aria-label=\"@($\"{DetailsCaption} {{FacetLabels[index]}}\")\" @onclick=\"() => OpenPageAsync(FacetKeys[index])\">{DetailsCaption}</button>";
        if (compare)
        {
            int at = result.FindIndex(l => l.Contains("</label></li>"));
            if (at < 0)
                throw new InvalidOperationException("The catalog lines have no product row to change for the product page.");
            result[at] = result[at].Replace("</label></li>", "</label> " + button + "</li>");
        }
        else
        {
            int at = result.FindIndex(l => l.Contains("@foreach (var label in FacetLabels)"));
            if (at < 0 || at + 3 >= result.Count)
                throw new InvalidOperationException("The catalog lines have no product list to change for the product page.");
            result.RemoveRange(at, 4);
            result.InsertRange(at,
            [
                "            @for (int at = 0; at < FacetLabels.Count; at++)",
                "            {",
                "                var index = at;",
                "                <li>@FacetLabels[index] " + button + "</li>",
                "            }",
            ]);
        }
        var page = After(result, "NextProductsAsync",
            "        @if (PageText is not null)",
            "        {",
            "            <span role=\"alert\">@PageText</span>",
            "        }",
            "        @if (PageShown)",
            "        {",
            $"            <article aria-label=\"{PageLabel}\">",
            $"                <nav aria-label=\"{BreadcrumbLabel}\">@string.Join(\" / \", PageTrail)</nav>",
            "                <h3>@PageTitle</h3>",
            "                @if (!string.IsNullOrEmpty(PagePicture))",
            "                {",
            "                    <img src=\"@PagePicture\" alt=\"@PageTitle\" />",
            "                }",
            "                <dl>",
            $"                    @if (!string.IsNullOrEmpty(PageMaker)) {{ <dt>{ManufacturerLabel}</dt><dd>@PageMaker</dd> }}",
            $"                    @if (!string.IsNullOrEmpty(PageCode)) {{ <dt>{CodeLabel}</dt><dd>@PageCode</dd> }}",
            $"                    @if (!string.IsNullOrEmpty(PageUpc)) {{ <dt>{UpcLabel}</dt><dd>@PageUpc</dd> }}",
            "                </dl>",
            "                @if (!string.IsNullOrEmpty(PageDetail))",
            "                {",
            "                    <p>@PageDetail</p>",
            "                }",
            "                @if (PageRows.Count > 0)",
            "                {",
            $"                    <table aria-label=\"{SpecificationsLabel}\"><tbody>@foreach (var spec in PageRows) {{ <tr><th scope=\"row\">@spec.Name</th><td>@spec.Values</td></tr> }}</tbody></table>",
            "                }",
            $"                <button type=\"button\" @onclick=\"ClosePage\">{CloseCaption}</button>",
            "            </article>",
            "        }",
            "        @if (Viewed.Count > 0)",
            "        {",
            $"            <section aria-label=\"{RecentlyViewedLabel}\">",
            $"                <h4>{RecentlyViewedLabel}</h4>",
            "                <ul>@foreach (var entry in Viewed) { <li><button type=\"button\" @onclick=\"() => OpenPageAsync(entry.Key)\">@entry.Label</button></li> }</ul>",
            "            </section>",
            "        }");
        return view is null ? page : Link(page, "@onclick=\"ClosePage\"", $"                <a href=\"@PageAddress()\">{OpenCaption}</a>");
    }

    public static IReadOnlyList<string> BlazorHandlers(IReadOnlyList<string> lines, string client, bool compare, CatalogViewPlan? view)
    {
        var result = lines;
        if (!compare)
            result = After(After(result, "    private string? FacetText;", "    private List<string> FacetKeys = [];"), "            FacetLabels = rows.GetProperty", CatalogCompareScreens.BlazorKeysLine);
        return
        [
            .. result,
            "",
            "    // The page of one product (ProductPage): its fields, the category path and the attributes, and the products opened last (kept while the page is open).",
            "    private string? PageTitle, PageCode, PageMaker, PageUpc, PagePicture, PageDetail;",
            "    private List<string> PageTrail = [];",
            "    private List<(string Name, string Values)> PageRows = [];",
            "    private bool PageShown;",
            "    private string? PageText;",
            "    private readonly List<(string Key, string Label)> Viewed = [];",
            "",
            "    private void ClosePage() => PageShown = false;",
            .. view is null ? Array.Empty<string>() : BlazorAddress(view),
            "",
            "    private async Task OpenPageAsync(string key)",
            "    {",
            "        try",
            "        {",
            $"            var answer = await {client}.CatalogPageAsync(key);",
            "            var product = answer.GetProperty(\"product\");",
            "            string? Field(string name) => product.TryGetProperty(name, out var value) && value.ValueKind == System.Text.Json.JsonValueKind.String ? value.GetString() : null;",
            "            PageTitle = Field(\"title\");",
            "            PageCode = Field(\"code\");",
            "            PageMaker = Field(\"maker\");",
            "            PageUpc = Field(\"upc\");",
            "            PagePicture = Field(\"picture\");",
            "            PageDetail = Field(\"detail\");",
            "            PageTrail = answer.GetProperty(\"trail\").EnumerateArray().Select(s => s.TryGetProperty(\"name\", out var name) && name.ValueKind == System.Text.Json.JsonValueKind.String ? name.GetString()! : \"\").ToList();",
            "            PageRows = answer.GetProperty(\"attributes\").EnumerateArray().Select(a => (a.GetProperty(\"name\").GetString() ?? \"\", string.Join(\", \", a.GetProperty(\"values\").EnumerateArray().Select(v => v.GetString())))).ToList();",
            "            PageShown = true;",
            "            PageText = null;",
            "            string label = string.Join(\" - \", new[] { PageCode, PageTitle }.Where(p => !string.IsNullOrEmpty(p)));",
            "            PageKey = key;",
            "            Viewed.RemoveAll(v => v.Key == key);",
            "            Viewed.Insert(0, (key, label));",
            "            if (Viewed.Count > 8)",
            "                Viewed.RemoveAt(8);",
            "        }",
            $"        catch (Exception ex) when (ex is ApiException or HttpRequestException) {{ PageText = \"{FailedText}\"; }}",
            "    }",
        ];
    }

    private static string ReactAddress(CatalogViewPlan view)
    {
        string basePath = $"/{view.Route}/{CatalogViewPlan.Segment}";
        return view.ByNumber
            ? $"productPage.product.maker && productPage.product.code ? `{basePath}/${{encodeURIComponent(productPage.product.maker)}}/${{encodeURIComponent(productPage.product.code)}}` : `{basePath}/${{productPage.product.id}}`"
            : $"`{basePath}/${{productPage.product.id}}`";
    }

    private static string[] AngularAddress(CatalogViewPlan view)
    {
        string basePath = $"/{view.Route}/{CatalogViewPlan.Segment}";
        return
        [
            "",
            "  pageAddress(): string {",
            "    const product = this.productPage?.product;",
            "    if (!product) { return ''; }",
            view.ByNumber
                ? $"    return product.maker && product.code ? `{basePath}/${{encodeURIComponent(product.maker)}}/${{encodeURIComponent(product.code)}}` : `{basePath}/${{product.id}}`;"
                : $"    return `{basePath}/${{product.id}}`;",
            "  }",
        ];
    }

    private static string[] BlazorAddress(CatalogViewPlan view)
    {
        string basePath = $"/{view.Route}/{CatalogViewPlan.Segment}";
        return
        [
            "",
            "    private string? PageKey;",
            "",
            "    private string PageAddress() =>",
            view.ByNumber
                ? $"        !string.IsNullOrEmpty(PageMaker) && !string.IsNullOrEmpty(PageCode) ? $\"{basePath}/{{Uri.EscapeDataString(PageMaker)}}/{{Uri.EscapeDataString(PageCode)}}\" : $\"{basePath}/{{PageKey}}\";"
                : $"        $\"{basePath}/{{PageKey}}\";",
        ];
    }

    private static string Escaped(string json) => json.Replace("\"", "\\\"");

    private const string BlazorAnswer = "{ \"product\": { \"id\": 1, \"title\": \"Building Wire\", \"code\": \"NM-B-14/2\", \"maker\": \"Southwire\", \"upc\": \"012345678905\", \"picture\": null, \"detail\": \"Solid copper conductor\" }, \"trail\": [{ \"id\": 1, \"name\": \"Wire\" }, { \"id\": 2, \"name\": \"Building Wire Cable\" }], \"attributes\": [{ \"name\": \"Gauge\", \"values\": [\"14 AWG\"] }] }";

    public static string BlazorTest(string row) =>
        "\n"
        + "    [TestMethod]\n"
        + "    public void Opens_the_page_of_a_product_and_remembers_it()\n"
        + "    {\n"
        + $"        Api.Answer(\"/{CatalogPlan.FacetsRoute}\", \"{CatalogScreens.FacetsJson}\");\n"
        + $"        Api.Answer(\"/{CatalogPlan.NarrowRoute}\", \"{CatalogScreens.PageJson}\");\n"
        + $"        Api.Answer(\"/1/{CatalogPlan.PageRoute}\", \"{Escaped(BlazorAnswer)}\");\n"
        + $"        Api.Answer(\"/1\", {row});\n"
        + "        var page = Open();\n"
        + $"        page.FindAll(\"button\").First(b => b.TextContent.Trim() == \"{CatalogScreens.FindCaption}\").Click();\n"
        + $"        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, \"{TestLabel}\"));\n"
        + $"        page.Find(\"[aria-label=\\\"{DetailsCaption} {TestLabel}\\\"]\").Click();\n"
        + $"        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, \"{TestValue}\"));\n"
        + $"        StringAssert.Contains(page.Markup, \"{TestTrail}\");\n"
        + $"        StringAssert.Contains(page.Markup, \"{RecentlyViewedLabel}\");\n"
        + "    }\n"
        + "\n";
}
