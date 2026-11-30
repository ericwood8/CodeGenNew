using CodeGenNew.Core.Settings;

namespace CodeGenNew.Core.Shipping;

/// <summary> The shipping bar on the list page of a shipment table (<c>ShipmentTables</c>): order, carrier, tracking number and shipment boxes with four buttons, <c>Open lines</c> (what of the order is on no shipment yet),
/// <c>Ship open lines</c> (a shipment of all of it), <c>Packing slip</c> (the page to print) and <c>Track</c> (the carrier's tracking page). The web front ends call the table's routes; WinUI3 calls the same class
/// of its own context that the API calls. </summary>
public static class ShipmentScreens
{
    public const string OrderHint = "Order";
    public const string OrderLabel = "Shipping order";
    public const string CarrierHint = "Carrier";
    public const string CarrierLabel = "Shipping carrier";
    public const string TrackingHint = "Tracking #";
    public const string TrackingLabel = "Shipping tracking number";
    public const string ShipmentHint = "Shipment";
    public const string ShipmentLabel = "Shipping shipment";
    public const string OpenCaption = "Open lines";
    public const string ShipCaption = "Ship open lines";
    public const string SlipCaption = "Packing slip";
    public const string TrackCaption = "Track";
    public const string ResultLabel = "Shipping";
    public const string NeedsOrder = "Give the order number.";
    public const string NeedsShipment = "Give the shipment number.";
    public const string NoOrder = "There is no such order.";
    public const string NoShipment = "There is no such shipment.";
    public const string Refused = "Refused: the order may not be placed, nothing may be left to ship, or the carrier is missing.";
    public const string NoPage = "No tracking page is known for it.";

    private const string OrderAnswerType = "{ order: number; status: string; lines: { line: number; description: string | null; open: number }[] }";
    private const string MadeType = "{ shipment: number }";
    private const string TrackType = "{ url: string | null }";

    private const string OpenTs = "`Order ${row.order} (${row.status}): ${row.lines.filter((l) => l.open > 0).map((l) => `${l.description ?? l.line} ${l.open}`).join(', ') || 'nothing left to ship'}`";
    private const string MadeTs = "`Shipment ${row.shipment} made`";
    private const string OpenCs = "$\"Order {row.GetProperty(\"order\")} ({row.GetProperty(\"status\").GetString()}): \" + (string.Join(\", \", row.GetProperty(\"lines\").EnumerateArray().Where(l => l.GetProperty(\"open\").GetInt64() > 0).Select(l => $\"{(l.GetProperty(\"description\").ValueKind == System.Text.Json.JsonValueKind.String ? l.GetProperty(\"description\").GetString() : l.GetProperty(\"line\").ToString())} {l.GetProperty(\"open\")}\")) is { Length: > 0 } left ? left : \"nothing left to ship\")";

    public static bool HasBox(TableModel table, ProjectSettings project) => ShipmentPlan.IsShipment(table.TableName, project) && ShipmentPlan.ForShipment(table, project) is not null;

    // React

    public static IReadOnlyList<string> ReactApiLines(string restPath = "${apiUrl}") =>
    [
        $"  shipmentOpen: (order: string) => request<{OrderAnswerType}>(`{restPath}/{ShipmentPlan.OpenRoute}?order=${{encodeURIComponent(order)}}`),",
        $"  shipmentShipOpen: (order: string, carrier: string, trackingNumber: string) => request<{MadeType}>(`{restPath}/{ShipmentPlan.ShipOpenRoute}?${{new URLSearchParams({{ order, carrier, trackingNumber }})}}`, {{ method: 'POST' }}),",
        $"  shipmentSlip: (id: string) => fetchBlob(`{restPath}/${{encodeURIComponent(id)}}/{ShipmentPlan.SlipRoute}`),",
        $"  shipmentTracking: (id: string) => request<{TrackType}>(`{restPath}/${{encodeURIComponent(id)}}/{ShipmentPlan.TrackingRoute}`),",
    ];

    public static IReadOnlyList<string> ReactHandlers(string apiVar) =>
    [
        "",
        "  // shipments (ShipmentTables): what is left of an order, a shipment of all of it, the packing slip and the carrier's tracking page",
        "  const [shipOrder, setShipOrder] = useState('');",
        "  const [shipCarrier, setShipCarrier] = useState('');",
        "  const [shipTracking, setShipTracking] = useState('');",
        "  const [shipNumber, setShipNumber] = useState('');",
        "  const [shipText, setShipText] = useState('');",
        "  const showOpenLines = () => {",
        "    const order = shipOrder.trim();",
        $"    if (!order) {{ setShipText('{NeedsOrder}'); return; }}",
        $"    {apiVar}.shipmentOpen(order)",
        $"      .then((row) => setShipText({OpenTs}))",
        $"      .catch(() => setShipText('{NoOrder}'));",
        "  };",
        "  const shipOpenLines = () => {",
        "    const order = shipOrder.trim();",
        $"    if (!order) {{ setShipText('{NeedsOrder}'); return; }}",
        $"    {apiVar}.shipmentShipOpen(order, shipCarrier.trim(), shipTracking.trim())",
        $"      .then((row) => {{ setShipText({MadeTs}); setShipNumber(String(row.shipment)); load(page); }})",
        $"      .catch(() => setShipText(\"{Refused}\"));",
        "  };",
        "  const showSlip = () => {",
        "    const id = shipNumber.trim();",
        $"    if (!id) {{ setShipText('{NeedsShipment}'); return; }}",
        $"    {apiVar}.shipmentSlip(id)",
        "      .then((slip) => { window.open(URL.createObjectURL(slip), '_blank'); setShipText(''); })",
        $"      .catch(() => setShipText('{NoShipment}'));",
        "  };",
        "  const trackShipment = () => {",
        "    const id = shipNumber.trim();",
        $"    if (!id) {{ setShipText('{NeedsShipment}'); return; }}",
        $"    {apiVar}.shipmentTracking(id)",
        $"      .then((row) => {{ if (row.url) {{ window.open(row.url, '_blank', 'noopener'); setShipText(''); }} else setShipText('{NoPage}'); }})",
        $"      .catch(() => setShipText('{NoShipment}'));",
        "  };",
    ];

    private static string ReactInput(string hint, string label, string value, string setter) =>
        $"        <input type=\"text\" placeholder=\"{hint}\" aria-label=\"{label}\" value={{{value}}} onChange={{(e) => {setter}(e.target.value)}} />";

    private static string ReactButton(string caption, string call) => $"        <button type=\"button\" onClick={{{call}}}>{caption}</button>";

    public static IReadOnlyList<string> ReactBox() =>
    [
        "      <div className=\"search\">",
        ReactInput(OrderHint, OrderLabel, "shipOrder", "setShipOrder"),
        ReactInput(CarrierHint, CarrierLabel, "shipCarrier", "setShipCarrier"),
        ReactInput(TrackingHint, TrackingLabel, "shipTracking", "setShipTracking"),
        ReactButton(OpenCaption, "showOpenLines"),
        ReactButton(ShipCaption, "shipOpenLines"),
        ReactInput(ShipmentHint, ShipmentLabel, "shipNumber", "setShipNumber"),
        ReactButton(SlipCaption, "showSlip"),
        ReactButton(TrackCaption, "trackShipment"),
        $"        <span role=\"status\" aria-label=\"{ResultLabel}\">{{shipText}}</span>",
        "      </div>",
    ];

    // Angular

    public static IReadOnlyList<string> AngularServiceLines(string urlMember) =>
    [
        "",
        "    // shipments (ShipmentTables): what is left of an order, a shipment of all of it, the packing slip and the carrier's tracking page",
        $"    shipmentOpen(order: string): Observable<{OrderAnswerType}> {{",
        $"        return this.http.get<{OrderAnswerType}>(`${{this.{urlMember}}}/{ShipmentPlan.OpenRoute}?order=${{encodeURIComponent(order)}}`);",
        "    }",
        "",
        $"    shipmentShipOpen(order: string, carrier: string, trackingNumber: string): Observable<{MadeType}> {{",
        $"        return this.http.post<{MadeType}>(`${{this.{urlMember}}}/{ShipmentPlan.ShipOpenRoute}?${{new URLSearchParams({{ order, carrier, trackingNumber }})}}`, null);",
        "    }",
        "",
        "    shipmentSlip(id: string): Observable<Blob> {",
        $"        return this.http.get(`${{this.{urlMember}}}/${{encodeURIComponent(id)}}/{ShipmentPlan.SlipRoute}`, {{ responseType: 'blob' }});",
        "    }",
        "",
        $"    shipmentTracking(id: string): Observable<{TrackType}> {{",
        $"        return this.http.get<{TrackType}>(`${{this.{urlMember}}}/${{encodeURIComponent(id)}}/{ShipmentPlan.TrackingRoute}`);",
        "    }",
    ];

    private static string AngularInput(string hint, string label, string model) =>
        $"        <input type=\"text\" class=\"form-control\" placeholder=\"{hint}\" aria-label=\"{label}\" [(ngModel)]=\"{model}\" />";

    private static string AngularButton(string caption, string call) => $"        <button class=\"btn btn-outline-secondary\" type=\"button\" (click)=\"{call}()\"> {caption} </button>";

    public static IReadOnlyList<string> AngularBox() =>
    [
        "",
        $"    <!-- {ResultLabel} -->",
        "    <div class=\"form-group form-group-search dept\">",
        AngularInput(OrderHint, OrderLabel, "shipOrder"),
        AngularInput(CarrierHint, CarrierLabel, "shipCarrier"),
        AngularInput(TrackingHint, TrackingLabel, "shipTracking"),
        AngularButton(OpenCaption, "showOpenLines"),
        AngularButton(ShipCaption, "shipOpenLines"),
        AngularInput(ShipmentHint, ShipmentLabel, "shipNumber"),
        AngularButton(SlipCaption, "showSlip"),
        AngularButton(TrackCaption, "trackShipment"),
        $"        <span role=\"status\" aria-label=\"{ResultLabel}\">{{{{ shipText }}}}</span>",
        "    </div>",
    ];

    public static IReadOnlyList<string> AngularHandlers(string service) =>
    [
        "",
        "  // shipments (ShipmentTables): what is left of an order, a shipment of all of it, the packing slip and the carrier's tracking page",
        "  shipOrder = '';",
        "  shipCarrier = '';",
        "  shipTracking = '';",
        "  shipNumber = '';",
        "  shipText = '';",
        "",
        "  private shipSay(text: string): void {",
        "    this.shipText = text;",
        "  }",
        "",
        "  showOpenLines(): void {",
        "    const order = this.shipOrder.trim();",
        $"    if (!order) {{ this.shipSay('{NeedsOrder}'); return; }}",
        $"    this.{service}.shipmentOpen(order).subscribe({{ next: (row) => this.shipSay({OpenTs}), error: () => this.shipSay('{NoOrder}') }});",
        "  }",
        "",
        "  shipOpenLines(): void {",
        "    const order = this.shipOrder.trim();",
        $"    if (!order) {{ this.shipSay('{NeedsOrder}'); return; }}",
        $"    this.{service}.shipmentShipOpen(order, this.shipCarrier.trim(), this.shipTracking.trim()).subscribe({{",
        $"      next: (row) => {{ this.shipNumber = String(row.shipment); this.shipSay({MadeTs}); this.load(); }},",
        $"      error: () => this.shipSay(\"{Refused}\"),",
        "    });",
        "  }",
        "",
        "  showSlip(): void {",
        "    const id = this.shipNumber.trim();",
        $"    if (!id) {{ this.shipSay('{NeedsShipment}'); return; }}",
        $"    this.{service}.shipmentSlip(id).subscribe({{ next: (slip) => {{ window.open(URL.createObjectURL(slip), '_blank'); this.shipSay(''); }}, error: () => this.shipSay('{NoShipment}') }});",
        "  }",
        "",
        "  trackShipment(): void {",
        "    const id = this.shipNumber.trim();",
        $"    if (!id) {{ this.shipSay('{NeedsShipment}'); return; }}",
        $"    this.{service}.shipmentTracking(id).subscribe({{",
        $"      next: (row) => {{ if (row.url) {{ window.open(row.url, '_blank', 'noopener'); this.shipSay(''); }} else this.shipSay('{NoPage}'); }},",
        $"      error: () => this.shipSay('{NoShipment}'),",
        "    });",
        "  }",
    ];

    // Blazor and the C# client of Uno

    public static IReadOnlyList<string> CsClientLines(string route) =>
    [
        "",
        "    // Shipments (ShipmentTables): what is left of an order, a shipment of all of it, the packing slip and the carrier's tracking page.",
        $"    public async Task<System.Text.Json.JsonElement> ShipmentOpenAsync(string order) => await (await http.GetAsync($\"{route}/{ShipmentPlan.OpenRoute}?order={{Uri.EscapeDataString(order)}}\")).ReadAsync<System.Text.Json.JsonElement>();",
        "",
        $"    public async Task<System.Text.Json.JsonElement> ShipmentShipOpenAsync(string order, string carrier, string trackingNumber) => await (await http.PostAsync($\"{route}/{ShipmentPlan.ShipOpenRoute}?order={{Uri.EscapeDataString(order)}}&carrier={{Uri.EscapeDataString(carrier)}}&trackingNumber={{Uri.EscapeDataString(trackingNumber)}}\", null)).ReadAsync<System.Text.Json.JsonElement>();",
        "",
        "    public async Task<string> ShipmentSlipAsync(string id)",
        "    {",
        $"        var answer = await http.GetAsync($\"{route}/{{Uri.EscapeDataString(id)}}/{ShipmentPlan.SlipRoute}\");",
        "        answer.EnsureSuccessStatusCode();",
        "        return await answer.Content.ReadAsStringAsync();",
        "    }",
        "",
        $"    public async Task<System.Text.Json.JsonElement> ShipmentTrackingAsync(string id) => await (await http.GetAsync($\"{route}/{{Uri.EscapeDataString(id)}}/{ShipmentPlan.TrackingRoute}\")).ReadAsync<System.Text.Json.JsonElement>();",
    ];

    private static string BlazorInput(string hint, string label, string model) => $"    <input type=\"text\" placeholder=\"{hint}\" aria-label=\"{label}\" @bind=\"{model}\" @bind:event=\"oninput\" />";

    private static string BlazorButton(string caption, string call) => $"    <button type=\"button\" @onclick=\"{call}\">{caption}</button>";

    public static IReadOnlyList<string> BlazorBox() =>
    [
        "",
        "<div class=\"search\">",
        BlazorInput(OrderHint, OrderLabel, "ShipOrder"),
        BlazorInput(CarrierHint, CarrierLabel, "ShipCarrier"),
        BlazorInput(TrackingHint, TrackingLabel, "ShipTracking"),
        BlazorButton(OpenCaption, "ShowOpenLinesAsync"),
        BlazorButton(ShipCaption, "ShipOpenLinesAsync"),
        BlazorInput(ShipmentHint, ShipmentLabel, "ShipNumber"),
        BlazorButton(SlipCaption, "ShowSlipAsync"),
        BlazorButton(TrackCaption, "TrackShipmentAsync"),
        $"    <span role=\"status\" aria-label=\"{ResultLabel}\">@ShipText</span>",
        "</div>",
    ];

    public static IReadOnlyList<string> BlazorHandlers(string client) =>
    [
        "",
        "    // Shipments (ShipmentTables): what is left of an order, a shipment of all of it, the packing slip and the carrier's tracking page.",
        "    private string? ShipOrder;",
        "    private string? ShipCarrier;",
        "    private string? ShipTracking;",
        "    private string? ShipNumber;",
        "    private string? ShipText;",
        "",
        "    private async Task ShowOpenLinesAsync()",
        "    {",
        "        string order = (ShipOrder ?? \"\").Trim();",
        $"        if (order.Length == 0) {{ ShipText = \"{NeedsOrder}\"; return; }}",
        "        try",
        "        {",
        $"            var row = await {client}.ShipmentOpenAsync(order);",
        $"            ShipText = {OpenCs};",
        "        }",
        $"        catch (Exception ex) when (ex is ApiException or HttpRequestException) {{ ShipText = \"{NoOrder}\"; }}",
        "    }",
        "",
        "    private async Task ShipOpenLinesAsync()",
        "    {",
        "        string order = (ShipOrder ?? \"\").Trim();",
        $"        if (order.Length == 0) {{ ShipText = \"{NeedsOrder}\"; return; }}",
        "        try",
        "        {",
        $"            var row = await {client}.ShipmentShipOpenAsync(order, (ShipCarrier ?? \"\").Trim(), (ShipTracking ?? \"\").Trim());",
        "            ShipNumber = row.GetProperty(\"shipment\").ToString();",
        "            ShipText = $\"Shipment {ShipNumber} made\";",
        "            await LoadAsync();",
        "        }",
        $"        catch (Exception ex) when (ex is ApiException or HttpRequestException) {{ ShipText = \"{Refused}\"; }}",
        "    }",
        "",
        "    private async Task ShowSlipAsync()",
        "    {",
        "        string id = (ShipNumber ?? \"\").Trim();",
        $"        if (id.Length == 0) {{ ShipText = \"{NeedsShipment}\"; return; }}",
        "        try",
        "        {",
        $"            await Js.InvokeVoidAsync(\"codegenOpenPage\", await {client}.ShipmentSlipAsync(id));",
        "            ShipText = \"\";",
        "        }",
        $"        catch (Exception ex) when (ex is ApiException or HttpRequestException) {{ ShipText = \"{NoShipment}\"; }}",
        "    }",
        "",
        "    private async Task TrackShipmentAsync()",
        "    {",
        "        string id = (ShipNumber ?? \"\").Trim();",
        $"        if (id.Length == 0) {{ ShipText = \"{NeedsShipment}\"; return; }}",
        "        try",
        "        {",
        $"            var row = await {client}.ShipmentTrackingAsync(id);",
        "            if (row.GetProperty(\"url\").GetString() is { } url)",
        "                await Js.InvokeVoidAsync(\"open\", url, \"_blank\", \"noopener\");",
        $"            ShipText = row.GetProperty(\"url\").GetString() is null ? \"{NoPage}\" : \"\";",
        "        }",
        $"        catch (Exception ex) when (ex is ApiException or HttpRequestException) {{ ShipText = \"{NoShipment}\"; }}",
        "    }",
    ];

    // WinUI3 and Uno

    private static string DesktopInput(string hint, string label, string property) =>
        $"                <TextBox PlaceholderText=\"{hint}\" AutomationProperties.Name=\"{label}\" Text=\"{{x:Bind ViewModel.{property}, Mode=TwoWay}}\" />\n";

    private static string DesktopButton(string caption, string handler) =>
        $"                <Button Content=\"{caption}\" FontWeight=\"Bold\" Background=\"{{ThemeResource SystemControlBackgroundBaseLowBrush}}\" Click=\"{handler}\" />\n";

    public const string DesktopCaption = "Shipping";

    // the bar of a desktop list is one row, so the boxes of the shipping bar open from one button of it
    public static string DesktopBox() =>
        $"                <Button Content=\"{DesktopCaption}\" FontWeight=\"Bold\" Background=\"{{ThemeResource SystemControlBackgroundBaseLowBrush}}\">\n"
        + "                    <Button.Flyout>\n                        <Flyout>\n                            <StackPanel Spacing=\"8\" Width=\"260\">\n"
        + DesktopInput(OrderHint, OrderLabel, "ShipOrder") + DesktopInput(CarrierHint, CarrierLabel, "ShipCarrier") + DesktopInput(TrackingHint, TrackingLabel, "ShipTracking")
        + DesktopButton(OpenCaption, "OnShowOpenLinesClick") + DesktopButton(ShipCaption, "OnShipOpenLinesClick")
        + DesktopInput(ShipmentHint, ShipmentLabel, "ShipNumber") + DesktopButton(SlipCaption, "OnShowSlipClick") + DesktopButton(TrackCaption, "OnTrackShipmentClick")
        + "                <TextBlock TextWrapping=\"Wrap\" Text=\"{x:Bind ViewModel.ShipText, Mode=OneWay}\" />\n"
        + "                            </StackPanel>\n                        </Flyout>\n                    </Button.Flyout>\n                </Button>\n";

    public static string DesktopHandlers() =>
        "    private async void OnShowOpenLinesClick(object sender, RoutedEventArgs e) => await ViewModel.ShowOpenLinesAsync();\n"
        + "    private async void OnShipOpenLinesClick(object sender, RoutedEventArgs e) => await ViewModel.ShipOpenLinesAsync();\n"
        + "    private async void OnShowSlipClick(object sender, RoutedEventArgs e) => await ViewModel.ShowSlipAsync();\n"
        + "    private async void OnTrackShipmentClick(object sender, RoutedEventArgs e) => await ViewModel.TrackShipmentAsync();\n";

    private static string DesktopFields() =>
        "    /// <summary> The boxes and the answer of the shipping bar (ShipmentTables). </summary>\n"
        + string.Concat(new[] { "_shipOrder", "_shipCarrier", "_shipTracking", "_shipNumber", "_shipText" }.Select(f => $"    [ObservableProperty]\n    private string? {f};\n\n"));

    // the slip is written to a file of its own and opened in the browser, which prints it
    private const string OpenSlip = """
            var file = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"packing-slip-{ShipNumber!.Trim()}.html");
            await System.IO.File.WriteAllTextAsync(file, page);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(file) { UseShellExecute = true });
            ShipText = "";
""";

    private const string OpenAddress = "System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });";

    private const string OpenAddressUno = "await Windows.System.Launcher.LaunchUriAsync(new Uri(url));";

    public static string WinUI3Members(ShipmentShape s, string context)
    {
        string name = ShipmentWriter.ClassOf(s), orderType = s.OrderKey.CSharpBase(), keyType = s.Key.CSharpBase();
        string carrier = s.Carrier is null ? "(string?)null" : "x." + s.Carrier.CSharpName(), tracking = s.Tracking is null ? "(string?)null" : "x." + s.Tracking.CSharpName();
        return DesktopFields() + TemplateText.FillAll("""
    public async Task ShowOpenLinesAsync()
    {
        if (!§OKT.TryParse((ShipOrder ?? "").Trim(), out §OKT order)) { ShipText = "§NEEDS_ORDER"; return; }
        if (await §NAME.OrderAsync(§CTX, order) is not { } found) { ShipText = "§NO_ORDER"; return; }
        var left = string.Join(", ", found.Lines.Where(x => x.Open > 0).Select(x => $"{x.Description ?? x.Line.ToString()} {x.Open}"));
        ShipText = $"Order {found.Order} ({found.Status}): {(left.Length > 0 ? left : "nothing left to ship")}";
    }

    public async Task ShipOpenLinesAsync()
    {
        if (!§OKT.TryParse((ShipOrder ?? "").Trim(), out §OKT order)) { ShipText = "§NEEDS_ORDER"; return; }
        try
        {
            var shipment = await §NAME.ShipOpenAsync(§CTX, order, ShipCarrier, ShipTracking);
            ShipNumber = shipment.ToString();
            ShipText = $"Shipment {shipment} made";
            await LoadAsync();
        }
        catch (ShipmentRuleException refused) { ShipText = refused.Message; }
    }

    public async Task ShowSlipAsync()
    {
        if (!§SKT.TryParse((ShipNumber ?? "").Trim(), out §SKT id)) { ShipText = "§NEEDS_SHIPMENT"; return; }
        if (await §NAME.SlipAsync(§CTX, id) is not { } page) { ShipText = "§NO_SHIPMENT"; return; }
        try
        {
§OPEN_SLIP        }
        catch (Exception ex) { ShipText = ex.Message; }
    }

    public async Task TrackShipmentAsync()
    {
        if (!§SKT.TryParse((ShipNumber ?? "").Trim(), out §SKT id)) { ShipText = "§NEEDS_SHIPMENT"; return; }
        var row = await §CTX.Set<§T>().AsNoTracking().Where(x => x.§KEY == id).Select(x => new { Carrier = §CARRIER, Number = §TRACKING }).FirstOrDefaultAsync();
        if (row is null) { ShipText = "§NO_SHIPMENT"; return; }
        if (§NAME.TrackingUrl(row.Carrier, row.Number) is not { } url) { ShipText = "§NO_PAGE"; return; }
        §OPEN_ADDRESS
        ShipText = "";
    }


""".Replace("\r\n", "\n"),
        [
            ("§OKT", orderType), ("§SKT", keyType), ("§NAME", name), ("§CTX", context), ("§T", s.Shipment.TableName), ("§KEY", s.Key.CSharpName()), ("§CARRIER", carrier), ("§TRACKING", tracking),
            ("§NEEDS_ORDER", NeedsOrder), ("§NO_ORDER", NoOrder), ("§NEEDS_SHIPMENT", NeedsShipment), ("§NO_SHIPMENT", NoShipment), ("§NO_PAGE", NoPage),
            ("§OPEN_SLIP", OpenSlip.Replace("\r\n", "\n") + "\n"), ("§OPEN_ADDRESS", OpenAddress),
        ]);
    }

    public static string UnoMembers() => DesktopFields() + TemplateText.FillAll("""
    public async Task ShowOpenLinesAsync()
    {
        var order = (ShipOrder ?? "").Trim();
        if (order.Length == 0) { ShipText = "§NEEDS_ORDER"; return; }
        try
        {
            var row = await Client.ShipmentOpenAsync(order);
            ShipText = §OPEN;
        }
        catch (Exception) { ShipText = "§NO_ORDER"; }
    }

    public async Task ShipOpenLinesAsync()
    {
        var order = (ShipOrder ?? "").Trim();
        if (order.Length == 0) { ShipText = "§NEEDS_ORDER"; return; }
        try
        {
            var row = await Client.ShipmentShipOpenAsync(order, (ShipCarrier ?? "").Trim(), (ShipTracking ?? "").Trim());
            ShipNumber = row.GetProperty("shipment").ToString();
            ShipText = $"Shipment {ShipNumber} made";
            await LoadAsync();
        }
        catch (Exception) { ShipText = "§REFUSED"; }
    }

    public async Task ShowSlipAsync()
    {
        if (string.IsNullOrWhiteSpace(ShipNumber)) { ShipText = "§NEEDS_SHIPMENT"; return; }
        try
        {
            var page = await Client.ShipmentSlipAsync(ShipNumber.Trim());
§OPEN_SLIP        }
        catch (Exception) { ShipText = "§NO_SHIPMENT"; }
    }

    public async Task TrackShipmentAsync()
    {
        if (string.IsNullOrWhiteSpace(ShipNumber)) { ShipText = "§NEEDS_SHIPMENT"; return; }
        try
        {
            var row = await Client.ShipmentTrackingAsync(ShipNumber.Trim());
            if (row.GetProperty("url").GetString() is not { } url) { ShipText = "§NO_PAGE"; return; }
            §OPEN_ADDRESS
            ShipText = "";
        }
        catch (Exception) { ShipText = "§NO_SHIPMENT"; }
    }


""".Replace("\r\n", "\n"),
    [
        ("§OPEN_SLIP", OpenSlip.Replace("\r\n", "\n") + "\n"), ("§OPEN_ADDRESS", OpenAddressUno), ("§OPEN", OpenCs),
        ("§NEEDS_ORDER", NeedsOrder), ("§NO_ORDER", NoOrder), ("§NEEDS_SHIPMENT", NeedsShipment), ("§NO_SHIPMENT", NoShipment), ("§NO_PAGE", NoPage), ("§REFUSED", Refused),
    ]);
}
