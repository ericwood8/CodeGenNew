using CodeGenNew.Core.Naming;

namespace CodeGenNew.Core.Manufacturer;

/// <summary> What the screens of a product table of <c>ManufacturerNumberTables</c> add: a box that finds products by any of their numbers, and (React, Angular, Blazor) an address that takes the manufacturer
/// code and the catalog number, opening that product and moving an old or alternate number's address to the current pair. The words are here so every front end agrees. </summary>
public static class ManufacturerNumberScreens
{
    public const string MakerLabel = "Manufacturer code";
    public const string NumberLabel = "Find by number";
    public const string FindCaption = "Find number";
    public const string AllCaption = "Show all products";
    public const string FailedText = "Problem while looking for the number!";

    /// <summary> The client method of the TypeScript apps. </summary>
    public const string Method = "byNumber";

    /// <summary> The client method of the C# apps. </summary>
    public const string CsMethod = "ByNumberAsync";

    /// <summary> The path of a screen's address, under the screen's own route: <c>by/{manufacturer}/{number}</c>. </summary>
    public const string AddressSegment = "by";

    public static bool HasBox(TableModel table, ProjectSettings project) => ManufacturerNumberPlan.IsProductTable(table.TableName, project);

    private static ManufacturerNumberShape? Shape(TableModel table, ProjectSettings project) => ManufacturerNumberPlan.For(table, project);

    private static string Json(ColumnModel column) => JsonNames.Camel(column.Name);

    private static string Query(string value) => $"?value=${{encodeURIComponent({value})}}&manufacturer=${{encodeURIComponent(manufacturer)}}";

    // ---------------- React ----------------

    public static string ReactApiLine(string rowType) =>
        $"  {Method}: (value: string, manufacturer = '') => request<{rowType}[]>(`${{apiUrl}}/{ManufacturerNumberPlan.FindRoute}{Query("value")}`),";

    public static string ReactODataApiLine(string rowType, string restPath) =>
        $"  {Method}: (value: string, manufacturer = '') => request<{rowType}[]>(`{restPath}/{ManufacturerNumberPlan.FindRoute}{Query("value")}`),";

    /// <summary> The state and the handlers of the React page. </summary>
    public static IReadOnlyList<string> ReactHandlers(string apiVar, string setList, bool paged) =>
    [
        "",
        "  // a product table (ManufacturerNumberTables): find by any number of a product, whatever manufacturer unless one is typed",
        "  const [makerText, setMakerText] = useState('');",
        "  const [numberText, setNumberText] = useState('');",
        "  const findByNumber = () => {",
        "    const value = numberText.trim();",
        "    if (!value) { load(); return; }",
        $"    {apiVar}.{Method}(value, makerText.trim()).then((rows) => {{",
        $"      {setList}(rows);",
        .. paged ? new[] { "      setPage(1);", "      setTotalPages(1);" } : [],
        $"    }}).catch(() => setError('{FailedText}'));",
        "  };",
        "  const showAllProducts = () => {",
        "    setMakerText('');",
        "    setNumberText('');",
        "    load();",
        "  };",
        "  // the address of a product: <screen>/by/<manufacturer code>/<catalog number>",
        "  const { manufacturer: addressMaker, '*': addressNumber } = useParams();",
    ];

    public static IReadOnlyList<string> ReactBox() =>
    [
        "",
        "      <div>",
        $"        <input type=\"text\" placeholder=\"{MakerLabel}\" aria-label=\"{MakerLabel}\" value={{makerText}} onChange={{(event) => setMakerText(event.target.value)}} />",
        $"        <input type=\"text\" placeholder=\"{NumberLabel}\" aria-label=\"{NumberLabel}\" value={{numberText}} onChange={{(event) => setNumberText(event.target.value)}} onKeyUp={{(event) => {{ if (event.key === 'Enter') findByNumber(); }}}} />",
        $"        <button type=\"button\" onClick={{findByNumber}}>{FindCaption}</button>",
        $"        <button type=\"button\" onClick={{showAllProducts}}>{AllCaption}</button>",
        "      </div>",
    ];

    /// <summary> The effect that opens the product the address names; it goes beside the effect that opens <c>?edit=</c>. </summary>
    public static IReadOnlyList<string> ReactAddressEffect(TableModel table, ProjectSettings project, string apiVar, string screenRoute, string edit, string words)
    {
        if (Shape(table, project) is not { } shape)
            return [];
        string maker = Json(shape.Maker), number = Json(shape.Number);
        return
        [
            "  useEffect(() => {",
            "    if (!addressMaker || !addressNumber) return;",
            $"    {apiVar}.{Method}(addressNumber, addressMaker).then((rows) => {{",
            "      const same = (a: string, b: string) => a.toLowerCase() === b.toLowerCase();",
            $"      const found = rows.find((row) => same(row.{maker}, addressMaker) && same(row.{number}, addressNumber)) ?? (rows.length === 1 ? rows[0] : undefined);",
            $"      if (!found) {{ setError('{ManufacturerWords.Unknown}'); return; }}",
            $"      if (found.{maker} !== addressMaker || found.{number} !== addressNumber) navigate(`/{screenRoute}/{AddressSegment}/${{encodeURIComponent(found.{maker})}}/${{encodeURIComponent(found.{number})}}`, {{ replace: true }});",
            $"      {edit}(found);",
            $"    }}).catch(() => setError('{FailedText}'));",
            "  }, [addressMaker, addressNumber]);",
        ];
    }

    public static IReadOnlyList<string> ReactBoxTests(string apiVar, string pageName) =>
    [
        "",
        "  it('finds products by number, asking for the typed values trimmed', async () => {",
        $"    const found = vi.spyOn({apiVar}, '{Method}').mockResolvedValue([]);",
        $"    render(<MemoryRouter><{pageName} /></MemoryRouter>);",
        $"    fireEvent.change(await screen.findByLabelText('{MakerLabel}'), {{ target: {{ value: ' SQD ' }} }});",
        $"    fireEvent.change(screen.getByLabelText('{NumberLabel}'), {{ target: {{ value: '  QO120  ' }} }});",
        $"    fireEvent.click(screen.getByText('{FindCaption}'));",
        "    expect(found).toHaveBeenCalledWith('QO120', 'SQD');",
        "  });",
    ];

    // ---------------- Angular ----------------

    public static IReadOnlyList<string> AngularServiceLines(string rowType, string urlProperty) =>
    [
        "",
        "    // a product table (ManufacturerNumberTables): the products that have this number",
        $"    {Method}(value: string, manufacturer = ''): Observable<{rowType}[]> {{",
        $"        return this.http.get<{rowType}[]>(`${{this.{urlProperty}}}/{ManufacturerNumberPlan.FindRoute}{Query("value")}`);",
        "    }",
    ];

    public static IReadOnlyList<string> AngularBox() =>
    [
        "",
        $"    <!-- {NumberLabel} -->",
        "    <div class=\"form-group form-group-search dept\">",
        $"        <input type=\"text\" class=\"form-control\" placeholder=\"{MakerLabel}\" aria-label=\"{MakerLabel}\" [(ngModel)]=\"makerText\" />",
        $"        <input type=\"text\" class=\"form-control\" placeholder=\"{NumberLabel}\" aria-label=\"{NumberLabel}\" [(ngModel)]=\"numberText\" (keyup.enter)=\"findByNumber()\" />",
        $"        <button class=\"btn btn-outline-secondary\" type=\"button\" (click)=\"findByNumber()\"> {FindCaption} </button>",
        $"        <button class=\"btn btn-outline-secondary\" type=\"button\" (click)=\"showAllProducts()\"> {AllCaption} </button>",
        "    </div>",
    ];

    /// <summary> The imports the screen adds for its address (the <c>Location</c> service moves the address without opening the screen again). </summary>
    public static IReadOnlyList<string> AngularImports =>
    [
        "import { Location } from '@angular/common';",
        "import { ActivatedRoute } from '@angular/router';",
    ];

    public static IReadOnlyList<string> AngularHandlers(TableModel table, ProjectSettings project, string screenRoute, bool paged)
    {
        if (Shape(table, project) is not { } shape)
            return [];
        string maker = Json(shape.Maker), number = Json(shape.Number);
        return
        [
            "",
            "  // a product table (ManufacturerNumberTables): find by any number of a product; the address <screen>/by/<manufacturer code>/<catalog number> opens it",
            "  makerText = '';",
            "  numberText = '';",
            "  private readonly addressRoute = inject(ActivatedRoute);",
            "  private readonly addressBar = inject(Location);",
            "",
            "  override ngOnInit(): void {",
            "    super.ngOnInit();",
            "    const params = this.addressRoute.snapshot.paramMap;",
            "    const manufacturer = params?.get('manufacturer');",
            "    const value = params?.get('number');",
            "    if (manufacturer && value) this.openAddress(manufacturer, value);",
            "  }",
            "",
            "  private openAddress(manufacturer: string, value: string): void {",
            $"    this.service.{Method}(value, manufacturer).subscribe({{",
            "      next: (rows) => {",
            "        const same = (a: string, b: string) => a.toLowerCase() === b.toLowerCase();",
            $"        const found = rows.find((row) => same(row.{maker}, manufacturer) && same(row.{number}, value)) ?? (rows.length === 1 ? rows[0] : undefined);",
            $"        if (!found) {{ this.notifier.error('{ManufacturerWords.Unknown}'); return; }}",
            $"        if (found.{maker} !== manufacturer || found.{number} !== value) this.addressBar.replaceState(`/{screenRoute}/{AddressSegment}/${{encodeURIComponent(found.{maker})}}/${{encodeURIComponent(found.{number})}}`);",
            "        this.edit(found);",
            "      },",
            "      error: (error) => this.showError('looking for the number', error)",
            "    });",
            "  }",
            "",
            "  findByNumber(): void {",
            "    const value = this.numberText.trim();",
            "    if (!value) { this.load(); return; }",
            $"    this.service.{Method}(value, this.makerText.trim()).subscribe({{",
            "      next: (rows) => { this.rows = rows; " + (paged ? "this.pageIndex = 0; this.totalCount = rows.length; " : "") + "},",
            "      error: (error) => this.showError('looking for the number', error)",
            "    });",
            "  }",
            "",
            "  showAllProducts(): void {",
            "    this.makerText = '';",
            "    this.numberText = '';",
            "    this.load();",
            "  }",
        ];
    }

    public static string AngularBoxTest() =>
        "  it('finds products by number, asking for the typed values trimmed', () => {\n"
        + "    const http = TestBed.inject(HttpTestingController);\n"
        + "    component.makerText = ' SQD ';\n"
        + "    component.numberText = '  QO120  ';\n"
        + "    component.findByNumber();\n"
        + $"    const request = http.expectOne((r) => r.urlWithParams.endsWith('/{ManufacturerNumberPlan.FindRoute}?value=QO120&manufacturer=SQD'));\n"
        + "    request.flush([]);\n"
        + "    expect(component.rows.length).toBe(0);\n"
        + "  });\n";

    // ---------------- C# clients and Blazor ----------------

    private static string CsQuery(string route) => $"$\"{route}/{ManufacturerNumberPlan.FindRoute}?value={{Uri.EscapeDataString(value)}}&manufacturer={{Uri.EscapeDataString(manufacturer ?? \"\")}}\"";

    public static IReadOnlyList<string> CsClientLines(string rowType, string route) =>
    [
        "",
        "    // A product table (ManufacturerNumberTables): the products that have this number.",
        $"    public async Task<List<{rowType}>> {CsMethod}(string value, string? manufacturer) => await (await http.GetAsync({CsQuery(route)})).ReadAsync<List<{rowType}>>();",
    ];

    public static IReadOnlyList<string> BlazorBox() =>
    [
        "",
        "<div class=\"search\">",
        $"    <input type=\"text\" placeholder=\"{MakerLabel}\" aria-label=\"{MakerLabel}\" @bind=\"makerText\" @bind:event=\"oninput\" />",
        $"    <input type=\"text\" placeholder=\"{NumberLabel}\" aria-label=\"{NumberLabel}\" @bind=\"numberText\" @bind:event=\"oninput\" />",
        $"    <button type=\"button\" @onclick=\"FindByNumberAsync\">{FindCaption}</button>",
        $"    <button type=\"button\" @onclick=\"ShowAllProductsAsync\">{AllCaption}</button>",
        "</div>",
    ];

    public static string BlazorAddressDirective(string screenRoute) => $"@page \"/{screenRoute}/{AddressSegment}/{{Manufacturer}}/{{*Number}}\"";

    /// <summary> The fields, parameters and methods of the Blazor page; <paramref name="open"/> is the statement that opens the row <c>found</c>. </summary>
    public static IReadOnlyList<string> BlazorHandlers(TableModel table, ProjectSettings project, string client, string screenRoute, string open, bool paged)
    {
        if (Shape(table, project) is not { } shape)
            return [];
        string maker = shape.Maker.CSharpName(), number = shape.Number.CSharpName();
        return
        [
            "",
            "    // A product table (ManufacturerNumberTables): find by any number of a product; the address <screen>/by/<manufacturer code>/<catalog number> opens it.",
            "    [Parameter] public string? Manufacturer { get; set; }",
            "    [Parameter] public string? Number { get; set; }",
            "",
            "    private string? makerText;",
            "    private string? numberText;",
            "",
            "    private async Task OpenAddressAsync()",
            "    {",
            "        if (Manufacturer is null || Number is null) return;",
            "        try",
            "        {",
            $"            var rows = await {client}.{CsMethod}(Number, Manufacturer);",
            $"            var found = rows.FirstOrDefault(r => string.Equals(r.{maker}, Manufacturer, StringComparison.OrdinalIgnoreCase) && string.Equals(r.{number}, Number, StringComparison.OrdinalIgnoreCase))",
            "                ?? (rows.Count == 1 ? rows[0] : null);",
            $"            if (found is null) {{ message = \"{ManufacturerWords.Unknown}\"; return; }}",
            $"            if (found.{maker} != Manufacturer || found.{number} != Number)",
            $"                Navigation.NavigateTo($\"/{screenRoute}/{AddressSegment}/{{Uri.EscapeDataString(found.{maker})}}/{{Uri.EscapeDataString(found.{number})}}\", replace: true);",
            $"            {open}",
            "        }",
            $"        catch (Exception ex) when (ex is ApiException or HttpRequestException) {{ message = \"{FailedText}\"; }}",
            "    }",
            "",
            "    private async Task FindByNumberAsync()",
            "    {",
            "        if (string.IsNullOrWhiteSpace(numberText)) { await LoadAsync(); return; }",
            "        try",
            "        {",
            $"            items = await {client}.{CsMethod}(numberText.Trim(), makerText?.Trim());",
            .. paged ? new[] { "            pageNumber = 1;", "            totalPages = 1;" } : [],
            "            message = null;",
            "        }",
            $"        catch (Exception ex) when (ex is ApiException or HttpRequestException) {{ message = \"{FailedText}\"; }}",
            "    }",
            "",
            "    private async Task ShowAllProductsAsync()",
            "    {",
            "        makerText = null;",
            "        numberText = null;",
            "        await LoadAsync();",
            "    }",
        ];
    }

    public static string BlazorBoxTest() =>
        "\n"
        + "    [TestMethod]\n"
        + "    public void Finds_products_by_number_asking_for_the_typed_values_trimmed()\n"
        + "    {\n"
        + "        var page = Open();\n"
        + "        Api.Answer(\"/by-number?value=QO120&manufacturer=SQD\", \"[]\");\n"
        + $"        page.Find(\"[aria-label=\\\"{MakerLabel}\\\"]\").Input(\" SQD \");\n"
        + $"        page.Find(\"[aria-label=\\\"{NumberLabel}\\\"]\").Input(\"  QO120  \");\n"
        + $"        page.FindAll(\"button\").First(b => b.TextContent.Trim() == \"{FindCaption}\").Click();\n"
        + "        page.WaitForAssertion(() => Assert.IsTrue(Api.Requests.Any(r => r.Path.EndsWith(\"/by-number?value=QO120&manufacturer=SQD\"))));\n"
        + "    }\n"
        + "\n";

    // ---------------- WinUI3 and Uno ----------------

    /// <summary> The view-model property of a desktop list that says the grid lists the products found instead of the table's pages. </summary>
    public const string DesktopView = "FindingNumber";

    public const string DesktopRows = "ProductsFoundAsync";

    public static string DesktopBox() =>
        $"                <TextBox Width=\"120\" PlaceholderText=\"{MakerLabel}\" AutomationProperties.Name=\"{MakerLabel}\" Text=\"{{x:Bind ViewModel.MakerText, Mode=TwoWay}}\" />\n"
        + $"                <TextBox Width=\"170\" PlaceholderText=\"{NumberLabel}\" AutomationProperties.Name=\"{NumberLabel}\" Text=\"{{x:Bind ViewModel.NumberText, Mode=TwoWay}}\" />\n"
        + $"                <Button Content=\"{FindCaption}\" FontWeight=\"Bold\" Background=\"{{ThemeResource SystemControlBackgroundBaseLowBrush}}\" Click=\"OnFindByNumberClick\" />\n"
        + $"                <Button Content=\"{AllCaption}\" FontWeight=\"Bold\" Background=\"{{ThemeResource SystemControlBackgroundBaseLowBrush}}\" Click=\"OnShowAllProductsClick\" />\n";

    public static string DesktopHandlers() =>
        "    private async void OnFindByNumberClick(object sender, RoutedEventArgs e) => await ViewModel.FindByNumberAsync();\n\n"
        + "    private async void OnShowAllProductsClick(object sender, RoutedEventArgs e) => await ViewModel.ShowAllProductsAsync();\n\n";

    public static string DesktopMembers() =>
        "    /// <summary> The text of the manufacturer and number boxes (ManufacturerNumberTables). </summary>\n"
        + "    [ObservableProperty]\n"
        + "    private string? _makerText;\n\n"
        + "    [ObservableProperty]\n"
        + "    private string? _numberText;\n\n"
        + "    private string? _numberSought;\n\n"
        + "    private string? _makerSought;\n\n"
        + "    /// <summary> The grid lists the products found by the number that was looked for instead of the table's rows. </summary>\n"
        + $"    public bool {DesktopView} => _numberSought is not null;\n\n"
        + "    public Task FindByNumberAsync()\n"
        + "    {\n"
        + "        _numberSought = string.IsNullOrWhiteSpace(NumberText) ? null : NumberText.Trim();\n"
        + "        _makerSought = string.IsNullOrWhiteSpace(MakerText) ? null : MakerText.Trim();\n"
        + "        PageNumber = 1;\n"
        + "        return LoadAsync();\n"
        + "    }\n\n"
        + "    public Task ShowAllProductsAsync()\n"
        + "    {\n"
        + "        NumberText = null;\n"
        + "        MakerText = null;\n"
        + "        _numberSought = null;\n"
        + "        _makerSought = null;\n"
        + "        PageNumber = 1;\n"
        + "        return LoadAsync();\n"
        + "    }\n\n";

    public static string UnoRows(string rowType) =>
        $"    private async Task<List<{rowType}>> {DesktopRows}() => await Client.{CsMethod}(_numberSought!, _makerSought);\n\n";

    /// <summary> The method of a WinUI3 list, which reads the database itself: the same query as the API's route. </summary>
    public static string WinUI3Rows(TableModel table, ProjectSettings project, string context)
    {
        if (Shape(table, project) is not { } shape)
            return "";
        string key = shape.Key.CSharpName(), maker = shape.Maker.CSharpName(), number = shape.Number.CSharpName();
        var any = new List<string> { $"p.{number}.ToLower() == wanted" };
        any.AddRange(shape.Others.Select(c => c.IsNullable ? $"(p.{c.CSharpName()} != null && p.{c.CSharpName()}.ToLower() == wanted)" : $"p.{c.CSharpName()}.ToLower() == wanted"));
        string alternates = "";
        if (shape.Numbers is not null)
        {
            alternates = $"        var alternates = {context}.Set<{shape.Numbers.TableName}>().AsNoTracking().Where(n => n.{shape.Value!.CSharpName()}.ToLower() == wanted);\n";
            any.Add($"alternates.Any(n => n.{shape.Link!.CSharpName()} == p.{key})");
        }
        return $"    private async Task<List<{table.TableName}>> {DesktopRows}()\n"
            + "    {\n"
            + "        string wanted = _numberSought!.ToLower();\n"
            + $"        var products = {context}.Set<{table.TableName}>().AsNoTracking();\n"
            + "        if (_makerSought is { } sought)\n"
            + "        {\n"
            + "            string maker = sought.ToLower();\n"
            + $"            products = products.Where(p => p.{maker}.ToLower() == maker);\n"
            + "        }\n"
            + alternates
            + $"        return await products.Where(p => {string.Join(" || ", any)}).OrderBy(p => p.{maker}).ThenBy(p => p.{number}).Take({ManufacturerWords.FindLimit}).ToListAsync();\n"
            + "    }\n\n";
    }

    // the dialog's check drops the query filters, so a tenant-owned table asks for the tenant the person works in
    private static string SameTenant(ManufacturerNumberShape shape, string context) => shape.Tenant is null ? "" : $"x.{shape.Tenant.CSharpName()} == {context}.CurrentTenantId && ";

    /// <summary> The lines a WinUI3 dialog of the product table runs before it saves: the pair is trimmed, and a pair another product holds is the dialog's error. </summary>
    public static string CheckLines(ProjectSettings project, TableModel table, string context)
    {
        if (Shape(table, project) is not { } shape)
            return "";
        string maker = shape.Maker.CSharpName(), number = shape.Number.CSharpName(), key = shape.Key.CSharpName();
        return $"        entity.{maker} = (entity.{maker} ?? \"\").Trim();\n"
            + $"        entity.{number} = (entity.{number} ?? \"\").Trim();\n"
            + $"        string heldMaker = entity.{maker}.ToLower(), heldNumber = entity.{number}.ToLower();\n"
            + $"        if (await {context}.Set<{table.TableName}>().AsNoTracking().IgnoreQueryFilters().AnyAsync(x => {SameTenant(shape, context)}x.{key} != entity.{key} && x.{maker}.ToLower() == heldMaker && x.{number}.ToLower() == heldNumber))\n"
            + "        {\n"
            + $"            ErrorMessage = \"{ManufacturerWords.Taken}\";\n"
            + "            if (_editing is not null)\n"
            + $"                await {context}.Entry(entity).ReloadAsync();   // the refused values are not kept in the tracked row\n"
            + "            return false;\n"
            + "        }\n\n";
    }

    /// <summary> What the dialog does when the save itself is refused because another writer took the pair between the check and the save. Runs after <see cref="CheckLines"/>. </summary>
    public static string RaceLines(ProjectSettings project, TableModel table, string context)
    {
        if (Shape(table, project) is not { } shape)
            return "";
        string maker = shape.Maker.CSharpName(), number = shape.Number.CSharpName(), key = shape.Key.CSharpName();
        return "            if (_editing is null)\n"
            + $"                {context}.Entry(entity).State = Microsoft.EntityFrameworkCore.EntityState.Detached;\n"
            + "            else\n"
            + $"                await {context}.Entry(entity).ReloadAsync();\n"
            + $"            if (await {context}.Set<{table.TableName}>().AsNoTracking().IgnoreQueryFilters().AnyAsync(x => {SameTenant(shape, context)}x.{key} != entity.{key} && x.{maker}.ToLower() == heldMaker && x.{number}.ToLower() == heldNumber))\n"
            + "            {\n"
            + $"                ErrorMessage = \"{ManufacturerWords.Taken}\";\n"
            + "                return false;\n"
            + "            }\n";
    }
}
