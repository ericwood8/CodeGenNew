namespace CodeGenNew.Core.Packing;

/// <summary> The packing bar on the list page of a unit table (<c>PackingTables</c>): a unit box with <c>Roll-up</c> (weight, volume, contents and storage temperatures of the unit with everything inside it), a shipment box with
/// <c>Packing list</c> (the page to print, for the unit when one is given) and, when the contents point at shipment items, <c>Check packing</c> (what the shipment ships against what the units hold). The web front ends and Uno call the
/// table's routes; WinUI3 calls the same <c>&lt;Unit&gt;Packing</c> class of its own context that the API calls. </summary>
public static class PackingScreens
{
    public const string UnitHint = "Unit";
    public const string UnitLabel = "Packing unit";
    public const string ShipmentHint = "Shipment";
    public const string ShipmentLabel = "Packing shipment";
    public const string RollupCaption = "Roll-up";
    public const string ListCaption = "Packing list";
    public const string CheckCaption = "Check packing";
    public const string ResultLabel = "Packing";
    public const string DesktopCaption = "Packing";
    public const string NeedsUnit = "Give the unit number.";
    public const string NeedsEither = "Give the unit or the shipment number.";
    public const string NeedsUnitOnly = "Give the unit number.";
    public const string NeedsShipment = "Give the shipment number.";
    public const string NoUnit = "There is no such unit.";
    public const string NoShipment = "There is no such shipment.";

    private const string RollupType = "{ unit: number; code: string | null; weight: number; ownWeight: number; volume: number | null; containedVolume: number; fits: boolean; units: number; rows: number; quantity: number; hazardous: boolean; temperatureMin: number | null; temperatureMax: number | null; temperatureClash: boolean }";
    private const string CheckType = "{ shipment: number; complete: boolean; items: { item: number; shipped: number; packed: number; difference: number; status: string }[] }";

    private const string RollupTs = "`Unit ${row.code ?? row.unit}: ${row.weight} kg, ${row.units} unit(s), ${row.quantity} item(s)${row.volume != null ? `, ${Number(row.volume).toFixed(3)} m3 (${row.fits ? 'contents fit' : 'contents too big'})` : ''}${row.hazardous ? ', hazardous' : ''}${row.temperatureClash ? ', storage temperatures clash' : row.temperatureMin != null || row.temperatureMax != null ? `, store at ${row.temperatureMin ?? '?'} to ${row.temperatureMax ?? '?'} C` : ''}`";
    private const string CheckTs = "`Shipment ${row.shipment}: ${row.complete ? 'everything is packed' : row.items.filter((i) => i.status !== 'packed').map((i) => `item ${i.item} ${i.status} by ${Math.abs(i.difference)}`).join(', ')}`";

    public static bool HasBox(TableModel table, ProjectSettings project) => PackingPlan.IsUnit(table.TableName, project) && PackingPlan.ForUnit(table, project) is not null;

    private static bool CanList(PackingShape s) => s.Shipment is not null;

    // React

    public static IReadOnlyList<string> ReactApiLines(PackingShape s, string restPath = "${apiUrl}")
    {
        var lines = new List<string>
        {
            $"  packingRollup: (id: string) => request<{RollupType}>(`{restPath}/${{encodeURIComponent(id)}}/{PackingPlan.RollupRoute}`),",
            $"  packingList: (kind: 'unit' | 'shipment', id: string) => fetchBlob(`{restPath}/{PackingPlan.ListRoute}?${{kind}}=${{encodeURIComponent(id)}}`),",
        };
        if (s.Shipped is not null)
            lines.Add($"  packingCheck: (shipment: string) => request<{CheckType}>(`{restPath}/{PackingPlan.CheckRoute}?shipment=${{encodeURIComponent(shipment)}}`),");
        return lines;
    }

    public static IReadOnlyList<string> ReactHandlers(PackingShape s, string apiVar)
    {
        var lines = new List<string>
        {
            "",
            "  // packing (PackingTables): the roll-up of a unit, the packing list and the check of what a shipment ships against what is packed",
            "  const [packUnit, setPackUnit] = useState('');",
            "  const [packShipment, setPackShipment] = useState('');",
            "  const [packText, setPackText] = useState('');",
            "  const showRollup = () => {",
            "    const id = packUnit.trim();",
            $"    if (!id) {{ setPackText('{NeedsUnit}'); return; }}",
            $"    {apiVar}.packingRollup(id)",
            $"      .then((row) => setPackText({RollupTs}))",
            $"      .catch(() => setPackText('{NoUnit}'));",
            "  };",
            "  const showPackingList = () => {",
            "    const unit = packUnit.trim();",
            "    const shipment = packShipment.trim();",
            $"    if (!unit && !shipment) {{ setPackText('{(CanList(s) ? NeedsEither : NeedsUnitOnly)}'); return; }}",
            $"    {apiVar}.packingList(unit ? 'unit' : 'shipment', unit || shipment)",
            "      .then((page) => { window.open(URL.createObjectURL(page), '_blank'); setPackText(''); })",
            $"      .catch(() => setPackText('{(unitOrShipment(s))}'));",
            "  };",
        };
        if (s.Shipped is not null)
            lines.AddRange(
            [
                "  const checkPacking = () => {",
                "    const id = packShipment.trim();",
                $"    if (!id) {{ setPackText('{NeedsShipment}'); return; }}",
                $"    {apiVar}.packingCheck(id)",
                $"      .then((row) => setPackText({CheckTs}))",
                $"      .catch(() => setPackText('{NoShipment}'));",
                "  };",
            ]);
        return lines;
    }

    private static string unitOrShipment(PackingShape s) => CanList(s) ? "There is no such unit or shipment." : NoUnit;

    private static string ReactInput(string hint, string label, string value, string setter) =>
        $"        <input type=\"text\" placeholder=\"{hint}\" aria-label=\"{label}\" value={{{value}}} onChange={{(e) => {setter}(e.target.value)}} />";

    private static string ReactButton(string caption, string call) => $"        <button type=\"button\" onClick={{{call}}}>{caption}</button>";

    public static IReadOnlyList<string> ReactBox(PackingShape s)
    {
        var lines = new List<string> { "      <div className=\"search\">", ReactInput(UnitHint, UnitLabel, "packUnit", "setPackUnit"), ReactButton(RollupCaption, "showRollup") };
        if (CanList(s))
            lines.Add(ReactInput(ShipmentHint, ShipmentLabel, "packShipment", "setPackShipment"));
        lines.Add(ReactButton(ListCaption, "showPackingList"));
        if (s.Shipped is not null)
        {
            if (!CanList(s))
                lines.Add(ReactInput(ShipmentHint, ShipmentLabel, "packShipment", "setPackShipment"));
            lines.Add(ReactButton(CheckCaption, "checkPacking"));
        }
        lines.Add($"        <span role=\"status\" aria-label=\"{ResultLabel}\">{{packText}}</span>");
        lines.Add("      </div>");
        return lines;
    }

    // Angular

    public static IReadOnlyList<string> AngularServiceLines(PackingShape s, string urlMember)
    {
        var lines = new List<string>
        {
            "",
            "    // packing (PackingTables): the roll-up of a unit, the packing list and the check of what a shipment ships against what is packed",
            $"    packingRollup(id: string): Observable<{RollupType}> {{",
            $"        return this.http.get<{RollupType}>(`${{this.{urlMember}}}/${{encodeURIComponent(id)}}/{PackingPlan.RollupRoute}`);",
            "    }",
            "",
            "    packingList(kind: 'unit' | 'shipment', id: string): Observable<Blob> {",
            $"        return this.http.get(`${{this.{urlMember}}}/{PackingPlan.ListRoute}?${{kind}}=${{encodeURIComponent(id)}}`, {{ responseType: 'blob' }});",
            "    }",
        };
        if (s.Shipped is not null)
            lines.AddRange(
            [
                "",
                $"    packingCheck(shipment: string): Observable<{CheckType}> {{",
                $"        return this.http.get<{CheckType}>(`${{this.{urlMember}}}/{PackingPlan.CheckRoute}?shipment=${{encodeURIComponent(shipment)}}`);",
                "    }",
            ]);
        return lines;
    }

    private static string AngularInput(string hint, string label, string model) =>
        $"        <input type=\"text\" class=\"form-control\" placeholder=\"{hint}\" aria-label=\"{label}\" [(ngModel)]=\"{model}\" />";

    private static string AngularButton(string caption, string call) => $"        <button class=\"btn btn-outline-secondary\" type=\"button\" (click)=\"{call}()\"> {caption} </button>";

    public static IReadOnlyList<string> AngularBox(PackingShape s)
    {
        var lines = new List<string> { "", $"    <!-- {ResultLabel} -->", "    <div class=\"form-group form-group-search dept\">", AngularInput(UnitHint, UnitLabel, "packUnit"), AngularButton(RollupCaption, "showRollup") };
        if (CanList(s))
            lines.Add(AngularInput(ShipmentHint, ShipmentLabel, "packShipment"));
        lines.Add(AngularButton(ListCaption, "showPackingList"));
        if (s.Shipped is not null)
        {
            if (!CanList(s))
                lines.Add(AngularInput(ShipmentHint, ShipmentLabel, "packShipment"));
            lines.Add(AngularButton(CheckCaption, "checkPacking"));
        }
        lines.Add($"        <span role=\"status\" aria-label=\"{ResultLabel}\">{{{{ packText }}}}</span>");
        lines.Add("    </div>");
        return lines;
    }

    public static IReadOnlyList<string> AngularHandlers(PackingShape s, string service)
    {
        var lines = new List<string>
        {
            "",
            "  // packing (PackingTables): the roll-up of a unit, the packing list and the check of what a shipment ships against what is packed",
            "  packUnit = '';",
            "  packShipment = '';",
            "  packText = '';",
            "",
            "  showRollup(): void {",
            "    const id = this.packUnit.trim();",
            $"    if (!id) {{ this.packText = '{NeedsUnit}'; return; }}",
            $"    this.{service}.packingRollup(id).subscribe({{ next: (row) => (this.packText = {RollupTs}), error: () => (this.packText = '{NoUnit}') }});",
            "  }",
            "",
            "  showPackingList(): void {",
            "    const unit = this.packUnit.trim();",
            "    const shipment = this.packShipment.trim();",
            $"    if (!unit && !shipment) {{ this.packText = '{(CanList(s) ? NeedsEither : NeedsUnitOnly)}'; return; }}",
            $"    this.{service}.packingList(unit ? 'unit' : 'shipment', unit || shipment).subscribe({{ next: (page) => {{ window.open(URL.createObjectURL(page), '_blank'); this.packText = ''; }}, error: () => (this.packText = '{unitOrShipment(s)}') }});",
            "  }",
        };
        if (s.Shipped is not null)
            lines.AddRange(
            [
                "",
                "  checkPacking(): void {",
                "    const id = this.packShipment.trim();",
                $"    if (!id) {{ this.packText = '{NeedsShipment}'; return; }}",
                $"    this.{service}.packingCheck(id).subscribe({{ next: (row) => (this.packText = {CheckTs}), error: () => (this.packText = '{NoShipment}') }});",
                "  }",
            ]);
        return lines;
    }

    // Blazor and the C# client of Uno

    public static IReadOnlyList<string> CsClientLines(PackingShape s, string route)
    {
        var lines = new List<string>
        {
            "",
            "    // Packing (PackingTables): the roll-up of a unit, the packing list and the check of what a shipment ships against what is packed.",
            $"    public async Task<System.Text.Json.JsonElement> PackingRollupAsync(string id) => await (await http.GetAsync($\"{route}/{{Uri.EscapeDataString(id)}}/{PackingPlan.RollupRoute}\")).ReadAsync<System.Text.Json.JsonElement>();",
            "",
            "    public async Task<string> PackingListAsync(string? unit, string? shipment)",
            "    {",
            "        string query = !string.IsNullOrWhiteSpace(unit) ? \"unit=\" + Uri.EscapeDataString(unit) : \"shipment=\" + Uri.EscapeDataString(shipment ?? \"\");",
            $"        var answer = await http.GetAsync($\"{route}/{PackingPlan.ListRoute}?{{query}}\");",
            "        answer.EnsureSuccessStatusCode();",
            "        return await answer.Content.ReadAsStringAsync();",
            "    }",
        };
        if (s.Shipped is not null)
            lines.AddRange(
            [
                "",
                $"    public async Task<System.Text.Json.JsonElement> PackingCheckAsync(string shipment) => await (await http.GetAsync($\"{route}/{PackingPlan.CheckRoute}?shipment={{Uri.EscapeDataString(shipment)}}\")).ReadAsync<System.Text.Json.JsonElement>();",
                "",
                "    /// <summary> The sentence the packing bar shows for a check answer. </summary>",
                "    public string PackingCheckText(System.Text.Json.JsonElement row)",
                "    {",
                "        var open = row.GetProperty(\"items\").EnumerateArray().Where(i => i.GetProperty(\"status\").GetString() != \"packed\")",
                "            .Select(i => $\"item {i.GetProperty(\"item\")} {i.GetProperty(\"status\").GetString()} by {Math.Abs(i.GetProperty(\"difference\").GetInt64())}\").ToList();",
                "        return $\"Shipment {row.GetProperty(\"shipment\")}: {(row.GetProperty(\"complete\").GetBoolean() ? \"everything is packed\" : string.Join(\", \", open))}\";",
                "    }",
            ]);
        lines.AddRange(
        [
            "",
            "    /// <summary> The sentence the packing bar shows for a roll-up answer. </summary>",
            "    public string PackingRollupText(System.Text.Json.JsonElement row)",
            "    {",
            "        bool Has(string name) => row.GetProperty(name).ValueKind == System.Text.Json.JsonValueKind.Number;",
            "        string Number(string name) => row.GetProperty(name).GetDecimal().ToString(\"0.###\", System.Globalization.CultureInfo.InvariantCulture);",
            "        string code = row.GetProperty(\"code\").ValueKind == System.Text.Json.JsonValueKind.String ? row.GetProperty(\"code\").GetString()! : row.GetProperty(\"unit\").ToString();",
            "        string text = $\"Unit {code}: {Number(\"weight\")} kg, {row.GetProperty(\"units\")} unit(s), {row.GetProperty(\"quantity\")} item(s)\";",
            "        if (Has(\"volume\"))",
            "            text += $\", {row.GetProperty(\"volume\").GetDecimal():0.000} m3 ({(row.GetProperty(\"fits\").GetBoolean() ? \"contents fit\" : \"contents too big\")})\";",
            "        if (row.GetProperty(\"hazardous\").GetBoolean())",
            "            text += \", hazardous\";",
            "        if (row.GetProperty(\"temperatureClash\").GetBoolean())",
            "            text += \", storage temperatures clash\";",
            "        else if (Has(\"temperatureMin\") || Has(\"temperatureMax\"))",
            "            text += $\", store at {(Has(\"temperatureMin\") ? Number(\"temperatureMin\") : \"?\")} to {(Has(\"temperatureMax\") ? Number(\"temperatureMax\") : \"?\")} C\";",
            "        return text;",
            "    }",
        ]);
        return lines;
    }

    private static string BlazorInput(string hint, string label, string model) => $"    <input type=\"text\" placeholder=\"{hint}\" aria-label=\"{label}\" @bind=\"{model}\" @bind:event=\"oninput\" />";

    private static string BlazorButton(string caption, string call) => $"    <button type=\"button\" @onclick=\"{call}\">{caption}</button>";

    public static IReadOnlyList<string> BlazorBox(PackingShape s)
    {
        var lines = new List<string> { "", "<div class=\"search\">", BlazorInput(UnitHint, UnitLabel, "PackUnit"), BlazorButton(RollupCaption, "ShowRollupAsync") };
        if (CanList(s))
            lines.Add(BlazorInput(ShipmentHint, ShipmentLabel, "PackShipment"));
        lines.Add(BlazorButton(ListCaption, "ShowPackingListAsync"));
        if (s.Shipped is not null)
        {
            if (!CanList(s))
                lines.Add(BlazorInput(ShipmentHint, ShipmentLabel, "PackShipment"));
            lines.Add(BlazorButton(CheckCaption, "CheckPackingAsync"));
        }
        lines.Add($"    <span role=\"status\" aria-label=\"{ResultLabel}\">@PackText</span>");
        lines.Add("</div>");
        return lines;
    }

    public static IReadOnlyList<string> BlazorHandlers(PackingShape s, string client)
    {
        var lines = new List<string>
        {
            "",
            "    // Packing (PackingTables): the roll-up of a unit, the packing list and the check of what a shipment ships against what is packed.",
            "    private string? PackUnit;",
            "    private string? PackShipment;",
            "    private string? PackText;",
            "",
            "    private async Task ShowRollupAsync()",
            "    {",
            "        string id = (PackUnit ?? \"\").Trim();",
            $"        if (id.Length == 0) {{ PackText = \"{NeedsUnit}\"; return; }}",
            "        try",
            "        {",
            $"            PackText = {client}.PackingRollupText(await {client}.PackingRollupAsync(id));",
            "        }",
            $"        catch (Exception ex) when (ex is ApiException or HttpRequestException) {{ PackText = \"{NoUnit}\"; }}",
            "    }",
            "",
            "    private async Task ShowPackingListAsync()",
            "    {",
            "        string unit = (PackUnit ?? \"\").Trim(), shipment = (PackShipment ?? \"\").Trim();",
            $"        if (unit.Length == 0 && shipment.Length == 0) {{ PackText = \"{(CanList(s) ? NeedsEither : NeedsUnitOnly)}\"; return; }}",
            "        try",
            "        {",
            $"            await Js.InvokeVoidAsync(\"codegenOpenPage\", await {client}.PackingListAsync(unit, shipment));",
            "            PackText = \"\";",
            "        }",
            $"        catch (Exception ex) when (ex is ApiException or HttpRequestException) {{ PackText = \"{unitOrShipment(s)}\"; }}",
            "    }",
        };
        if (s.Shipped is not null)
            lines.AddRange(
            [
                "",
                "    private async Task CheckPackingAsync()",
                "    {",
                "        string id = (PackShipment ?? \"\").Trim();",
                $"        if (id.Length == 0) {{ PackText = \"{NeedsShipment}\"; return; }}",
                "        try",
                "        {",
                $"            PackText = {client}.PackingCheckText(await {client}.PackingCheckAsync(id));",
                "        }",
                $"        catch (Exception ex) when (ex is ApiException or HttpRequestException) {{ PackText = \"{NoShipment}\"; }}",
                "    }",
            ]);
        return lines;
    }

    // WinUI3 and Uno

    private static string DesktopInput(string hint, string label, string property) =>
        $"                <TextBox PlaceholderText=\"{hint}\" AutomationProperties.Name=\"{label}\" Text=\"{{x:Bind ViewModel.{property}, Mode=TwoWay}}\" />\n";

    private static string DesktopButton(string caption, string handler) =>
        $"                <Button Content=\"{caption}\" FontWeight=\"Bold\" Background=\"{{ThemeResource SystemControlBackgroundBaseLowBrush}}\" Click=\"{handler}\" />\n";

    // the bar of a desktop list is one row, so the boxes of the packing bar open from one button of it
    public static string DesktopBox(PackingShape s) =>
        $"                <Button Content=\"{DesktopCaption}\" FontWeight=\"Bold\" Background=\"{{ThemeResource SystemControlBackgroundBaseLowBrush}}\">\n"
        + "                    <Button.Flyout>\n                        <Flyout>\n                            <StackPanel Spacing=\"8\" Width=\"260\">\n"
        + DesktopInput(UnitHint, UnitLabel, "PackUnit") + DesktopButton(RollupCaption, "OnPackRollupClick")
        + (CanList(s) || s.Shipped is not null ? DesktopInput(ShipmentHint, ShipmentLabel, "PackShipment") : "") + DesktopButton(ListCaption, "OnPackListClick")
        + (s.Shipped is not null ? DesktopButton(CheckCaption, "OnPackCheckClick") : "")
        + "                <TextBlock TextWrapping=\"Wrap\" Text=\"{x:Bind ViewModel.PackText, Mode=OneWay}\" />\n"
        + "                            </StackPanel>\n                        </Flyout>\n                    </Button.Flyout>\n                </Button>\n";

    public static string DesktopHandlers(PackingShape s) =>
        "    private async void OnPackRollupClick(object sender, RoutedEventArgs e) => await ViewModel.ShowRollupAsync();\n"
        + "    private async void OnPackListClick(object sender, RoutedEventArgs e) => await ViewModel.ShowPackingListAsync();\n"
        + (s.Shipped is not null ? "    private async void OnPackCheckClick(object sender, RoutedEventArgs e) => await ViewModel.CheckPackingAsync();\n" : "");

    private static string DesktopFields() =>
        "    /// <summary> The boxes and the answer of the packing bar (PackingTables). </summary>\n"
        + string.Concat(new[] { "_packUnit", "_packShipment", "_packText" }.Select(f => $"    [ObservableProperty]\n    private string? {f};\n\n"));

    // the page is written to a file of its own and opened in the browser, which prints it
    private const string OpenPage = """
            var file = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "packing-list.html");
            await System.IO.File.WriteAllTextAsync(file, page);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(file) { UseShellExecute = true });
            PackText = "";
""";

    public static string WinUI3Members(PackingShape s, string context)
    {
        string name = PackingWriter.ClassOf(s), keyType = s.Key.CSharpBase(), shipmentType = s.Shipment?.CSharpBase() ?? s.Shipped?.Shape.Key.CSharpBase() ?? "int";
        string listCall = s.Shipment is null ? $"{name}.ListAsync({context}, null, unit)" : $"{name}.ListAsync({context}, shipment, unit)";
        string check = s.Shipped is null ? "" : TemplateText.FillAll("""
    public async Task CheckPackingAsync()
    {
        if (!§SKT.TryParse((PackShipment ?? "").Trim(), out §SKT id)) { PackText = "§NEEDS_SHIPMENT"; return; }
        var row = await §NAME.CheckAsync(§CTX, id);
        var open = row.Items.Where(i => i.Status != "packed").Select(i => $"item {i.Item} {i.Status} by {Math.Abs(i.Difference)}").ToList();
        PackText = $"Shipment {row.Shipment}: {(row.Complete ? "everything is packed" : string.Join(", ", open))}";
    }

""", ("§SKT", s.Shipped.Shape.Key.CSharpBase()), ("§NAME", name), ("§CTX", context), ("§NEEDS_SHIPMENT", NeedsShipment));
        return DesktopFields() + TemplateText.FillAll("""
    public async Task ShowRollupAsync()
    {
        if (!§KT.TryParse((PackUnit ?? "").Trim(), out §KT id)) { PackText = "§NEEDS_UNIT"; return; }
        if (await §NAME.RollupAsync(§CTX, id) is not { } row) { PackText = "§NO_UNIT"; return; }
        string text = $"Unit {row.Code ?? row.Unit.ToString()}: {row.Weight:0.###} kg, {row.Units} unit(s), {row.Quantity} item(s)";
        if (row.Volume is { } volume)
            text += $", {volume:0.000} m3 ({(row.Fits ? "contents fit" : "contents too big")})";
        if (row.Hazardous)
            text += ", hazardous";
        if (row.TemperatureClash)
            text += ", storage temperatures clash";
        else if (row.TemperatureMin is not null || row.TemperatureMax is not null)
            text += $", store at {(row.TemperatureMin is { } low ? low.ToString("0.###") : "?")} to {(row.TemperatureMax is { } high ? high.ToString("0.###") : "?")} C";
        PackText = text;
    }

    public async Task ShowPackingListAsync()
    {
        §KT? unit = §KT.TryParse((PackUnit ?? "").Trim(), out §KT one) ? one : null;
        §SHIPT? shipment = §SHIPT.TryParse((PackShipment ?? "").Trim(), out §SHIPT ship) ? ship : null;
        if (unit is null && shipment is null) { PackText = "§NEEDS_EITHER"; return; }
        try
        {
            if (await §LIST is not { } page) { PackText = "§NEEDS_EITHER"; return; }
§OPEN_PAGE        }
        catch (Exception ex) { PackText = ex.Message; }
    }

§CHECK
""".Replace("\r\n", "\n"),
        [
            ("§KT", keyType), ("§SHIPT", shipmentType), ("§NAME", name), ("§CTX", context), ("§LIST", listCall), ("§CHECK", check), ("§OPEN_PAGE", OpenPage.Replace("\r\n", "\n") + "\n"),
            ("§NEEDS_UNIT", NeedsUnit), ("§NO_UNIT", NoUnit), ("§NEEDS_EITHER", CanList(s) ? NeedsEither : NeedsUnitOnly),
        ]);
    }

    public static string UnoMembers(PackingShape s)
    {
        string check = s.Shipped is null ? "" : TemplateText.FillAll("""
    public async Task CheckPackingAsync()
    {
        if (string.IsNullOrWhiteSpace(PackShipment)) { PackText = "§NEEDS_SHIPMENT"; return; }
        try
        {
            PackText = §CLIENT.PackingCheckText(await Client.PackingCheckAsync(PackShipment.Trim()));
        }
        catch (Exception) { PackText = "§NO_SHIPMENT"; }
    }

""", ("§CLIENT", "Client"), ("§NEEDS_SHIPMENT", NeedsShipment), ("§NO_SHIPMENT", NoShipment));
        return DesktopFields() + TemplateText.FillAll("""
    public async Task ShowRollupAsync()
    {
        if (string.IsNullOrWhiteSpace(PackUnit)) { PackText = "§NEEDS_UNIT"; return; }
        try
        {
            PackText = §CLIENT.PackingRollupText(await Client.PackingRollupAsync(PackUnit.Trim()));
        }
        catch (Exception) { PackText = "§NO_UNIT"; }
    }

    public async Task ShowPackingListAsync()
    {
        if (string.IsNullOrWhiteSpace(PackUnit) && string.IsNullOrWhiteSpace(PackShipment)) { PackText = "§NEEDS_EITHER"; return; }
        try
        {
            var page = await Client.PackingListAsync(PackUnit, PackShipment);
§OPEN_PAGE        }
        catch (Exception) { PackText = "§NO_ONE"; }
    }

§CHECK
""".Replace("\r\n", "\n"),
        [
            ("§CLIENT", "Client"), ("§CHECK", check), ("§OPEN_PAGE", OpenPage.Replace("\r\n", "\n") + "\n"),
            ("§NEEDS_UNIT", NeedsUnit), ("§NO_UNIT", NoUnit), ("§NEEDS_EITHER", CanList(s) ? NeedsEither : NeedsUnitOnly), ("§NO_ONE", unitOrShipment(s)),
        ]);
    }
}
