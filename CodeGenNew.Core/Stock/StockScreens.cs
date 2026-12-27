using CodeGenNew.Core.Settings;

namespace CodeGenNew.Core.Stock;

/// <summary> The stock box on the list page of a stock ledger table (<c>StockTables</c>): an item box and a counted box with three buttons, <c>Show stock</c> (what the item has: available, on hand, reserved, and whether it is low), <c>Stock-take</c> (the counted quantity
/// becomes what is on hand, written as an adjustment row of the ledger: the level is never edited) and <c>Low stock</c> (the items at or under their reorder level), over the table's <c>available</c>, <c>adjust</c> and <c>low</c> routes.
/// The WinUI3 list reads and writes through its own context with the same guarded update as the API. </summary>
public static class StockScreens
{
    public const string ItemHint = "Item";
    public const string CountedHint = "Counted";
    public const string ItemLabel = "Stock item";
    public const string CountedLabel = "Stock counted";
    public const string ShowCaption = "Show stock";
    public const string TakeCaption = "Stock-take";
    public const string LowCaption = "Low stock";
    public const string ResultLabel = "Stock";
    public const string NeedsItem = "Give the item number.";
    public const string NeedsCount = "Give the counted quantity.";
    public const string NoneText = "There is no such item.";
    public const string RefusedText = "The count was refused: it may be below what is reserved.";
    public const string LowFailedText = "The low stock list could not be read.";
    public const string NothingLow = "Nothing is low.";

    private const string Level = "{ item: number; onHand: number; reserved: number; available: number; reorderLevel: number; low: boolean }";
    private const string Taken = "{ item: number; counted: number; difference: number; level: " + Level + " }";
    private const string LowRow = "{ item: number; onHand: number; reserved: number; available: number; reorderLevel: number }";

    private const string LevelAnswer = "{ item: 7, onHand: 10, reserved: 4, available: 6, reorderLevel: 8, low: true }";
    private const string TakenAnswer = "{ item: 7, counted: 9, difference: -1, level: { item: 7, onHand: 9, reserved: 1, available: 8, reorderLevel: 8, low: false } }";
    private const string LowAnswer = "[{ item: 7, onHand: 5, reserved: 0, available: 5, reorderLevel: 8 }]";
    public const string ShownTest = "6 available (10 on hand, 4 reserved), low";
    public const string TakenTest = "Counted 9 (-1), 8 available";
    public const string LowTest = "Low: 7 (5)";

    private const string LevelJson = "{ \\\"item\\\": 7, \\\"onHand\\\": 10, \\\"reserved\\\": 4, \\\"available\\\": 6, \\\"reorderLevel\\\": 8, \\\"low\\\": true }";
    private const string TakenJson = "{ \\\"item\\\": 7, \\\"counted\\\": 9, \\\"difference\\\": -1, \\\"level\\\": { \\\"item\\\": 7, \\\"onHand\\\": 9, \\\"reserved\\\": 1, \\\"available\\\": 8, \\\"reorderLevel\\\": 8, \\\"low\\\": false } }";
    private const string LowJson = "[{ \\\"item\\\": 7, \\\"onHand\\\": 5, \\\"reserved\\\": 0, \\\"available\\\": 5, \\\"reorderLevel\\\": 8 }]";

    private const string ShownTs = "`${row.available} available (${row.onHand} on hand, ${row.reserved} reserved)${row.low ? ', low' : ''}`";
    private const string TakenTs = "`Counted ${row.counted} (${row.difference >= 0 ? '+' : ''}${row.difference}), ${row.level.available} available`";
    private const string LowTs = "rows.length === 0 ? '" + NothingLow + "' : 'Low: ' + rows.map((r) => `${r.item} (${r.available})`).join(', ')";

    public static bool HasBox(TableModel table, ProjectSettings project) => StockPlan.IsLedger(table.TableName, project);

    /// <summary> Whether the box of this table also asks for a location and moves stock between two (<c>StockLocationTables</c>). </summary>
    public static bool Placed(TableModel table, ProjectSettings project) => StockPlan.IsPlaced(table.TableName, project);

    // stock per location: more boxes, a Transfer button and the location in every call
    public const string LocationHint = "Location";
    public const string LocationLabel = "Stock location";
    public const string ToHint = "To";
    public const string ToLabel = "Stock to location";
    public const string MoveHint = "Quantity";
    public const string MoveLabel = "Stock quantity";
    public const string TransferCaption = "Transfer";
    public const string NeedsLocation = "Give the location number.";
    public const string NeedsMove = "Give the location to move to and the quantity.";
    public const string MoveRefused = "The transfer was refused: there may not be that much available.";

    private const string Moved = "{ item: number; quantity: number; from: " + Level + "; to: " + Level + " }";
    private const string MovedAnswer = "{ item: 7, quantity: 2, from: { item: 7, available: 4 }, to: { item: 7, available: 2 } }";
    private const string MovedJson = "{ \\\"item\\\": 7, \\\"quantity\\\": 2, \\\"from\\\": { \\\"available\\\": 4 }, \\\"to\\\": { \\\"available\\\": 2 } }";
    public const string MovedTest = "Moved 2: 4 left, 2 there";
    private const string MovedTs = "`Moved ${row.quantity}: ${row.from.available} left, ${row.to.available} there`";
    private const string MovedCs = "$\"Moved {row.GetProperty(\"quantity\")}: {row.GetProperty(\"from\").GetProperty(\"available\")} left, {row.GetProperty(\"to\").GetProperty(\"available\")} there\"";

    public static IReadOnlyList<string> ReactApiLines(string restPath = "${apiUrl}", bool placed = false) => placed
        ?
        [
            $"  stockAvailable: (item: string, location: string) => request<{Level}>(`{restPath}/{StockPlan.AvailableRoute}?item=${{encodeURIComponent(item)}}&location=${{encodeURIComponent(location)}}`),",
            $"  stockAdjust: (item: string, location: string, counted: string) => request<{Taken}>(`{restPath}/{StockPlan.AdjustRoute}`, {{ method: 'POST', body: JSON.stringify({{ item: Number(item), location: Number(location), counted: Number(counted) }}) }}),",
            $"  stockLow: (location: string) => request<{LowRow}[]>(`{restPath}/{StockPlan.LowRoute}${{location ? `?location=${{encodeURIComponent(location)}}` : ''}}`),",
            $"  stockTransfer: (item: string, location: string, to: string, quantity: string) => request<{Moved}>(`{restPath}/{StockPlan.TransferRoute}`, {{ method: 'POST', body: JSON.stringify({{ item: Number(item), location: Number(location), to: Number(to), quantity: Number(quantity) }}) }}),",
        ]
        :
    [
        $"  stockAvailable: (item: string) => request<{Level}>(`{restPath}/{StockPlan.AvailableRoute}?item=${{encodeURIComponent(item)}}`),",
        $"  stockAdjust: (item: string, counted: string) => request<{Taken}>(`{restPath}/{StockPlan.AdjustRoute}`, {{ method: 'POST', body: JSON.stringify({{ item: Number(item), counted: Number(counted) }}) }}),",
        $"  stockLow: () => request<{LowRow}[]>(`{restPath}/{StockPlan.LowRoute}`),",
    ];

    public static IReadOnlyList<string> ReactHandlers(string apiVar, bool placed = false) => placed ? PlacedReactHandlers(apiVar) :
    [
        "",
        "  // a stock table (StockTables): the stock of an item, a stock-take that writes an adjustment row, and the items at or under their reorder level",
        "  const [stockItem, setStockItem] = useState('');",
        "  const [stockCounted, setStockCounted] = useState('');",
        "  const [stockText, setStockText] = useState('');",
        "  const showStock = () => {",
        "    const item = stockItem.trim();",
        $"    if (!item) {{ setStockText('{NeedsItem}'); return; }}",
        $"    {apiVar}.stockAvailable(item)",
        $"      .then((row) => setStockText({ShownTs}))",
        $"      .catch(() => setStockText('{NoneText}'));",
        "  };",
        "  const takeStock = () => {",
        "    const item = stockItem.trim();",
        "    const counted = stockCounted.trim();",
        $"    if (!item) {{ setStockText('{NeedsItem}'); return; }}",
        $"    if (!counted) {{ setStockText('{NeedsCount}'); return; }}",
        $"    {apiVar}.stockAdjust(item, counted)",
        $"      .then((row) => {{ setStockText({TakenTs}); load(page); }})",
        $"      .catch(() => setStockText('{RefusedText}'));",
        "  };",
        "  const showLow = () => {",
        $"    {apiVar}.stockLow()",
        $"      .then((rows) => setStockText({LowTs}))",
        $"      .catch(() => setStockText('{LowFailedText}'));",
        "  };",
    ];

    private static IReadOnlyList<string> PlacedReactHandlers(string apiVar) =>
    [
        "",
        "  // stock per location (StockLocationTables): the stock of an item at a location, a stock-take, the low stock list and a transfer between two locations",
        "  const [stockItem, setStockItem] = useState('');",
        "  const [stockLocation, setStockLocation] = useState('');",
        "  const [stockCounted, setStockCounted] = useState('');",
        "  const [stockTo, setStockTo] = useState('');",
        "  const [stockQuantity, setStockQuantity] = useState('');",
        "  const [stockText, setStockText] = useState('');",
        "  const stockWhere = (): { item: string; location: string } | null => {",
        "    const item = stockItem.trim();",
        "    const location = stockLocation.trim();",
        $"    if (!item) {{ setStockText('{NeedsItem}'); return null; }}",
        $"    if (!location) {{ setStockText('{NeedsLocation}'); return null; }}",
        "    return { item, location };",
        "  };",
        "  const showStock = () => {",
        "    const at = stockWhere();",
        "    if (!at) return;",
        $"    {apiVar}.stockAvailable(at.item, at.location)",
        $"      .then((row) => setStockText({ShownTs}))",
        $"      .catch(() => setStockText('{NoneText}'));",
        "  };",
        "  const takeStock = () => {",
        "    const at = stockWhere();",
        "    const counted = stockCounted.trim();",
        "    if (!at) return;",
        $"    if (!counted) {{ setStockText('{NeedsCount}'); return; }}",
        $"    {apiVar}.stockAdjust(at.item, at.location, counted)",
        $"      .then((row) => {{ setStockText({TakenTs}); load(page); }})",
        $"      .catch(() => setStockText('{RefusedText}'));",
        "  };",
        "  const showLow = () => {",
        $"    {apiVar}.stockLow(stockLocation.trim())",
        $"      .then((rows) => setStockText({LowTs}))",
        $"      .catch(() => setStockText('{LowFailedText}'));",
        "  };",
        "  const moveStock = () => {",
        "    const at = stockWhere();",
        "    const to = stockTo.trim();",
        "    const quantity = stockQuantity.trim();",
        "    if (!at) return;",
        $"    if (!to || !quantity) {{ setStockText('{NeedsMove}'); return; }}",
        $"    {apiVar}.stockTransfer(at.item, at.location, to, quantity)",
        $"      .then((row) => {{ setStockText({MovedTs}); load(page); }})",
        $"      .catch(() => setStockText('{MoveRefused}'));",
        "  };",
    ];

    private static string ReactInput(string hint, string label, string value, string set) =>
        $"        <input type=\"text\" placeholder=\"{hint}\" aria-label=\"{label}\" value={{{value}}} onChange={{(event) => {set}(event.target.value)}} />";

    public static IReadOnlyList<string> ReactBox(bool placed = false) => placed
        ?
        [
            "",
            "      <div>",
            ReactInput(ItemHint, ItemLabel, "stockItem", "setStockItem"),
            ReactInput(LocationHint, LocationLabel, "stockLocation", "setStockLocation"),
            ReactInput(CountedHint, CountedLabel, "stockCounted", "setStockCounted"),
            $"        <button type=\"button\" onClick={{showStock}}>{ShowCaption}</button>",
            $"        <button type=\"button\" onClick={{takeStock}}>{TakeCaption}</button>",
            $"        <button type=\"button\" onClick={{showLow}}>{LowCaption}</button>",
            ReactInput(ToHint, ToLabel, "stockTo", "setStockTo"),
            ReactInput(MoveHint, MoveLabel, "stockQuantity", "setStockQuantity"),
            $"        <button type=\"button\" onClick={{moveStock}}>{TransferCaption}</button>",
            $"        <span role=\"status\" aria-label=\"{ResultLabel}\">{{stockText}}</span>",
            "      </div>",
        ]
        :
    [
        "",
        "      <div>",
        $"        <input type=\"text\" placeholder=\"{ItemHint}\" aria-label=\"{ItemLabel}\" value={{stockItem}} onChange={{(event) => setStockItem(event.target.value)}} />",
        $"        <input type=\"text\" placeholder=\"{CountedHint}\" aria-label=\"{CountedLabel}\" value={{stockCounted}} onChange={{(event) => setStockCounted(event.target.value)}} />",
        $"        <button type=\"button\" onClick={{showStock}}>{ShowCaption}</button>",
        $"        <button type=\"button\" onClick={{takeStock}}>{TakeCaption}</button>",
        $"        <button type=\"button\" onClick={{showLow}}>{LowCaption}</button>",
        $"        <span role=\"status\" aria-label=\"{ResultLabel}\">{{stockText}}</span>",
        "      </div>",
    ];

    public static IReadOnlyList<string> ReactBoxTests(string apiVar, string pageName, bool placed = false) => placed
        ?
        [
            "",
            "  it('shows the stock of an item at a location, takes stock, lists what is low and moves stock', async () => {",
            $"    const shown = vi.spyOn({apiVar}, 'stockAvailable').mockResolvedValueOnce({LevelAnswer} as never).mockRejectedValueOnce(new Error('none'));",
            $"    const taken = vi.spyOn({apiVar}, 'stockAdjust').mockResolvedValueOnce({TakenAnswer} as never);",
            $"    const low = vi.spyOn({apiVar}, 'stockLow').mockResolvedValueOnce({LowAnswer} as never);",
            $"    const moved = vi.spyOn({apiVar}, 'stockTransfer').mockResolvedValueOnce({MovedAnswer} as never);",
            $"    render(<{pageName} />);",
            $"    fireEvent.change(await screen.findByLabelText('{ItemLabel}'), {{ target: {{ value: ' 7 ' }} }});",
            $"    fireEvent.click(screen.getByText('{ShowCaption}'));",
            $"    expect(await screen.findByText('{NeedsLocation}')).toBeInTheDocument();",
            $"    fireEvent.change(screen.getByLabelText('{LocationLabel}'), {{ target: {{ value: '3' }} }});",
            $"    fireEvent.click(screen.getByText('{ShowCaption}'));",
            "    expect(shown).toHaveBeenCalledWith('7', '3');",
            $"    expect(await screen.findByText('{ShownTest}')).toBeInTheDocument();",
            $"    fireEvent.click(screen.getByText('{ShowCaption}'));",
            $"    expect(await screen.findByText('{NoneText}')).toBeInTheDocument();",
            $"    fireEvent.change(screen.getByLabelText('{CountedLabel}'), {{ target: {{ value: '9' }} }});",
            $"    fireEvent.click(screen.getByText('{TakeCaption}'));",
            "    expect(taken).toHaveBeenCalledWith('7', '3', '9');",
            $"    expect(await screen.findByText('{TakenTest}')).toBeInTheDocument();",
            $"    fireEvent.click(screen.getByText('{LowCaption}'));",
            "    expect(low).toHaveBeenCalledWith('3');",
            $"    expect(await screen.findByText('{LowTest}')).toBeInTheDocument();",
            $"    fireEvent.change(screen.getByLabelText('{ToLabel}'), {{ target: {{ value: '4' }} }});",
            $"    fireEvent.change(screen.getByLabelText('{MoveLabel}'), {{ target: {{ value: '2' }} }});",
            $"    fireEvent.click(screen.getByText('{TransferCaption}'));",
            "    expect(moved).toHaveBeenCalledWith('7', '3', '4', '2');",
            $"    expect(await screen.findByText('{MovedTest}')).toBeInTheDocument();",
            "  });",
        ]
        :
    [
        "",
        "  it('shows the stock of an item, takes stock and lists what is low', async () => {",
        $"    const shown = vi.spyOn({apiVar}, 'stockAvailable').mockResolvedValueOnce({LevelAnswer} as never).mockRejectedValueOnce(new Error('none'));",
        $"    const taken = vi.spyOn({apiVar}, 'stockAdjust').mockResolvedValueOnce({TakenAnswer} as never);",
        $"    vi.spyOn({apiVar}, 'stockLow').mockResolvedValueOnce({LowAnswer} as never);",
        $"    render(<{pageName} />);",
        $"    fireEvent.change(await screen.findByLabelText('{ItemLabel}'), {{ target: {{ value: ' 7 ' }} }});",
        $"    fireEvent.click(screen.getByText('{ShowCaption}'));",
        "    expect(shown).toHaveBeenCalledWith('7');",
        $"    expect(await screen.findByText('{ShownTest}')).toBeInTheDocument();",
        $"    fireEvent.click(screen.getByText('{ShowCaption}'));",
        $"    expect(await screen.findByText('{NoneText}')).toBeInTheDocument();",
        $"    fireEvent.change(screen.getByLabelText('{CountedLabel}'), {{ target: {{ value: '9' }} }});",
        $"    fireEvent.click(screen.getByText('{TakeCaption}'));",
        "    expect(taken).toHaveBeenCalledWith('7', '9');",
        $"    expect(await screen.findByText('{TakenTest}')).toBeInTheDocument();",
        $"    fireEvent.click(screen.getByText('{LowCaption}'));",
        $"    expect(await screen.findByText('{LowTest}')).toBeInTheDocument();",
        "  });",
    ];

    public static IReadOnlyList<string> AngularServiceLines(string urlMember, bool placed = false) => placed
        ?
        [
            "",
            "    // stock per location (StockLocationTables): the stock of an item at a location, a stock-take, the low stock list and a transfer between two locations",
            $"    stockAvailable(item: string, location: string): Observable<{Level}> {{",
            $"        return this.http.get<{Level}>(`${{this.{urlMember}}}/{StockPlan.AvailableRoute}?item=${{encodeURIComponent(item)}}&location=${{encodeURIComponent(location)}}`);",
            "    }",
            "",
            $"    stockAdjust(item: string, location: string, counted: string): Observable<{Taken}> {{",
            $"        return this.http.post<{Taken}>(`${{this.{urlMember}}}/{StockPlan.AdjustRoute}`, {{ item: Number(item), location: Number(location), counted: Number(counted) }});",
            "    }",
            "",
            $"    stockLow(location: string): Observable<{LowRow}[]> {{",
            $"        return this.http.get<{LowRow}[]>(`${{this.{urlMember}}}/{StockPlan.LowRoute}${{location ? `?location=${{encodeURIComponent(location)}}` : ''}}`);",
            "    }",
            "",
            $"    stockTransfer(item: string, location: string, to: string, quantity: string): Observable<{Moved}> {{",
            $"        return this.http.post<{Moved}>(`${{this.{urlMember}}}/{StockPlan.TransferRoute}`, {{ item: Number(item), location: Number(location), to: Number(to), quantity: Number(quantity) }});",
            "    }",
        ]
        :
    [
        "",
        "    // a stock table (StockTables): the stock of an item, a stock-take that writes an adjustment row, and the items at or under their reorder level",
        $"    stockAvailable(item: string): Observable<{Level}> {{",
        $"        return this.http.get<{Level}>(`${{this.{urlMember}}}/{StockPlan.AvailableRoute}?item=${{encodeURIComponent(item)}}`);",
        "    }",
        "",
        $"    stockAdjust(item: string, counted: string): Observable<{Taken}> {{",
        $"        return this.http.post<{Taken}>(`${{this.{urlMember}}}/{StockPlan.AdjustRoute}`, {{ item: Number(item), counted: Number(counted) }});",
        "    }",
        "",
        $"    stockLow(): Observable<{LowRow}[]> {{",
        $"        return this.http.get<{LowRow}[]>(`${{this.{urlMember}}}/{StockPlan.LowRoute}`);",
        "    }",
    ];

    private static string AngularInput(string hint, string label, string model) =>
        $"        <input type=\"text\" class=\"form-control\" placeholder=\"{hint}\" aria-label=\"{label}\" [(ngModel)]=\"{model}\" />";

    private static string AngularButton(string caption, string call) => $"        <button class=\"btn btn-outline-secondary\" type=\"button\" (click)=\"{call}()\"> {caption} </button>";

    public static IReadOnlyList<string> AngularBox(bool placed = false) => placed
        ?
        [
            "",
            $"    <!-- {ItemLabel} -->",
            "    <div class=\"form-group form-group-search dept\">",
            AngularInput(ItemHint, ItemLabel, "stockItem"),
            AngularInput(LocationHint, LocationLabel, "stockLocation"),
            AngularInput(CountedHint, CountedLabel, "stockCounted"),
            AngularButton(ShowCaption, "showStock"),
            AngularButton(TakeCaption, "takeStock"),
            AngularButton(LowCaption, "showLow"),
            AngularInput(ToHint, ToLabel, "stockTo"),
            AngularInput(MoveHint, MoveLabel, "stockQuantity"),
            AngularButton(TransferCaption, "moveStock"),
            $"        <span role=\"status\" aria-label=\"{ResultLabel}\">{{{{ stockText }}}}</span>",
            "    </div>",
        ]
        :
    [
        "",
        $"    <!-- {ItemLabel} -->",
        "    <div class=\"form-group form-group-search dept\">",
        $"        <input type=\"text\" class=\"form-control\" placeholder=\"{ItemHint}\" aria-label=\"{ItemLabel}\" [(ngModel)]=\"stockItem\" />",
        $"        <input type=\"text\" class=\"form-control\" placeholder=\"{CountedHint}\" aria-label=\"{CountedLabel}\" [(ngModel)]=\"stockCounted\" />",
        $"        <button class=\"btn btn-outline-secondary\" type=\"button\" (click)=\"showStock()\"> {ShowCaption} </button>",
        $"        <button class=\"btn btn-outline-secondary\" type=\"button\" (click)=\"takeStock()\"> {TakeCaption} </button>",
        $"        <button class=\"btn btn-outline-secondary\" type=\"button\" (click)=\"showLow()\"> {LowCaption} </button>",
        $"        <span role=\"status\" aria-label=\"{ResultLabel}\">{{{{ stockText }}}}</span>",
        "    </div>",
    ];

    private static IReadOnlyList<string> PlacedAngularHandlers() =>
    [
        "",
        "  // stock per location (StockLocationTables): the stock of an item at a location, a stock-take, the low stock list and a transfer between two locations",
        "  stockItem = '';",
        "  stockLocation = '';",
        "  stockCounted = '';",
        "  stockTo = '';",
        "  stockQuantity = '';",
        "  stockText = '';",
        "",
        "  private stockWhere(): { item: string; location: string } | null {",
        "    const item = this.stockItem.trim();",
        "    const location = this.stockLocation.trim();",
        $"    if (!item) {{ this.stockText = '{NeedsItem}'; return null; }}",
        $"    if (!location) {{ this.stockText = '{NeedsLocation}'; return null; }}",
        "    return { item, location };",
        "  }",
        "",
        "  showStock(): void {",
        "    const at = this.stockWhere();",
        "    if (!at) return;",
        "    this.service.stockAvailable(at.item, at.location).subscribe({",
        $"      next: (row) => {{ this.stockText = {ShownTs}; }},",
        $"      error: () => {{ this.stockText = '{NoneText}'; }}",
        "    });",
        "  }",
        "",
        "  takeStock(): void {",
        "    const at = this.stockWhere();",
        "    const counted = this.stockCounted.trim();",
        "    if (!at) return;",
        $"    if (!counted) {{ this.stockText = '{NeedsCount}'; return; }}",
        "    this.service.stockAdjust(at.item, at.location, counted).subscribe({",
        $"      next: (row) => {{ this.stockText = {TakenTs}; this.load(); }},",
        $"      error: () => {{ this.stockText = '{RefusedText}'; }}",
        "    });",
        "  }",
        "",
        "  showLow(): void {",
        "    this.service.stockLow(this.stockLocation.trim()).subscribe({",
        $"      next: (rows) => {{ this.stockText = {LowTs}; }},",
        $"      error: () => {{ this.stockText = '{LowFailedText}'; }}",
        "    });",
        "  }",
        "",
        "  moveStock(): void {",
        "    const at = this.stockWhere();",
        "    const to = this.stockTo.trim();",
        "    const quantity = this.stockQuantity.trim();",
        "    if (!at) return;",
        $"    if (!to || !quantity) {{ this.stockText = '{NeedsMove}'; return; }}",
        "    this.service.stockTransfer(at.item, at.location, to, quantity).subscribe({",
        $"      next: (row) => {{ this.stockText = {MovedTs}; this.load(); }},",
        $"      error: () => {{ this.stockText = '{MoveRefused}'; }}",
        "    });",
        "  }",
    ];

    public static IReadOnlyList<string> AngularHandlers(bool placed = false) => placed ? PlacedAngularHandlers() :
    [
        "",
        "  // a stock table (StockTables): the stock of an item, a stock-take that writes an adjustment row, and the items at or under their reorder level",
        "  stockItem = '';",
        "  stockCounted = '';",
        "  stockText = '';",
        "",
        "  showStock(): void {",
        "    const item = this.stockItem.trim();",
        $"    if (!item) {{ this.stockText = '{NeedsItem}'; return; }}",
        "    this.service.stockAvailable(item).subscribe({",
        $"      next: (row) => {{ this.stockText = {ShownTs}; }},",
        $"      error: () => {{ this.stockText = '{NoneText}'; }}",
        "    });",
        "  }",
        "",
        "  takeStock(): void {",
        "    const item = this.stockItem.trim();",
        "    const counted = this.stockCounted.trim();",
        $"    if (!item) {{ this.stockText = '{NeedsItem}'; return; }}",
        $"    if (!counted) {{ this.stockText = '{NeedsCount}'; return; }}",
        "    this.service.stockAdjust(item, counted).subscribe({",
        $"      next: (row) => {{ this.stockText = {TakenTs}; this.load(); }},",
        $"      error: () => {{ this.stockText = '{RefusedText}'; }}",
        "    });",
        "  }",
        "",
        "  showLow(): void {",
        "    this.service.stockLow().subscribe({",
        $"      next: (rows) => {{ this.stockText = {LowTs}; }},",
        $"      error: () => {{ this.stockText = '{LowFailedText}'; }}",
        "    });",
        "  }",
    ];

    public static IReadOnlyList<string> CsClientLines(string route, bool placed = false) => placed
        ?
        [
            "",
            "    // Stock per location (StockLocationTables): the stock of an item at a location, a stock-take, the low stock list and a transfer between two locations.",
            $"    public async Task<System.Text.Json.JsonElement> StockAvailableAsync(string item, string location) => await (await http.GetAsync($\"{route}/{StockPlan.AvailableRoute}?item={{Uri.EscapeDataString(item)}}&location={{Uri.EscapeDataString(location)}}\")).ReadAsync<System.Text.Json.JsonElement>();",
            "",
            $"    public async Task<System.Text.Json.JsonElement> StockAdjustAsync(string item, string location, string counted) => await (await http.PostAsJsonAsync($\"{route}/{StockPlan.AdjustRoute}\", new {{ item = long.Parse(item), location = long.Parse(location), counted = long.Parse(counted) }})).ReadAsync<System.Text.Json.JsonElement>();",
            "",
            $"    public async Task<System.Text.Json.JsonElement> StockLowAsync(string location) => await (await http.GetAsync($\"{route}/{StockPlan.LowRoute}\" + (location.Length == 0 ? \"\" : \"?location=\" + Uri.EscapeDataString(location)))).ReadAsync<System.Text.Json.JsonElement>();",
            "",
            $"    public async Task<System.Text.Json.JsonElement> StockTransferAsync(string item, string location, string to, string quantity) => await (await http.PostAsJsonAsync($\"{route}/{StockPlan.TransferRoute}\", new {{ item = long.Parse(item), location = long.Parse(location), to = long.Parse(to), quantity = long.Parse(quantity) }})).ReadAsync<System.Text.Json.JsonElement>();",
        ]
        :
    [
        "",
        "    // A stock table (StockTables): the stock of an item, a stock-take that writes an adjustment row, and the items at or under their reorder level.",
        $"    public async Task<System.Text.Json.JsonElement> StockAvailableAsync(string item) => await (await http.GetAsync($\"{route}/{StockPlan.AvailableRoute}?item={{Uri.EscapeDataString(item)}}\")).ReadAsync<System.Text.Json.JsonElement>();",
        "",
        $"    public async Task<System.Text.Json.JsonElement> StockAdjustAsync(string item, string counted) => await (await http.PostAsJsonAsync($\"{route}/{StockPlan.AdjustRoute}\", new {{ item = long.Parse(item), counted = long.Parse(counted) }})).ReadAsync<System.Text.Json.JsonElement>();",
        "",
        $"    public async Task<System.Text.Json.JsonElement> StockLowAsync() => await (await http.GetAsync($\"{route}/{StockPlan.LowRoute}\")).ReadAsync<System.Text.Json.JsonElement>();",
    ];

    private const string ShownCs = "$\"{row.GetProperty(\"available\")} available ({row.GetProperty(\"onHand\")} on hand, {row.GetProperty(\"reserved\")} reserved){(row.GetProperty(\"low\").GetBoolean() ? \", low\" : \"\")}\"";
    private const string TakenCs = "$\"Counted {row.GetProperty(\"counted\")} ({(row.GetProperty(\"difference\").GetInt64() >= 0 ? \"+\" : \"\")}{row.GetProperty(\"difference\")}), {row.GetProperty(\"level\").GetProperty(\"available\")} available\"";
    private const string LowCs = "row.GetArrayLength() == 0 ? \"" + NothingLow + "\" : \"Low: \" + string.Join(\", \", row.EnumerateArray().Select(r => $\"{r.GetProperty(\"item\")} ({r.GetProperty(\"available\")})\"))";

    private static string BlazorInput(string hint, string label, string model) => $"    <input type=\"text\" placeholder=\"{hint}\" aria-label=\"{label}\" @bind=\"{model}\" @bind:event=\"oninput\" />";

    private static string BlazorButton(string caption, string call) => $"    <button type=\"button\" @onclick=\"{call}\">{caption}</button>";

    public static IReadOnlyList<string> BlazorBox(bool placed = false) => placed
        ?
        [
            "",
            "<div class=\"search\">",
            BlazorInput(ItemHint, ItemLabel, "StockItem"),
            BlazorInput(LocationHint, LocationLabel, "StockLocation"),
            BlazorInput(CountedHint, CountedLabel, "StockCounted"),
            BlazorButton(ShowCaption, "ShowStockAsync"),
            BlazorButton(TakeCaption, "TakeStockAsync"),
            BlazorButton(LowCaption, "ShowLowAsync"),
            BlazorInput(ToHint, ToLabel, "StockTo"),
            BlazorInput(MoveHint, MoveLabel, "StockQuantity"),
            BlazorButton(TransferCaption, "MoveStockAsync"),
            $"    <span role=\"status\" aria-label=\"{ResultLabel}\">@StockText</span>",
            "</div>",
        ]
        :
    [
        "",
        "<div class=\"search\">",
        $"    <input type=\"text\" placeholder=\"{ItemHint}\" aria-label=\"{ItemLabel}\" @bind=\"StockItem\" @bind:event=\"oninput\" />",
        $"    <input type=\"text\" placeholder=\"{CountedHint}\" aria-label=\"{CountedLabel}\" @bind=\"StockCounted\" @bind:event=\"oninput\" />",
        $"    <button type=\"button\" @onclick=\"ShowStockAsync\">{ShowCaption}</button>",
        $"    <button type=\"button\" @onclick=\"TakeStockAsync\">{TakeCaption}</button>",
        $"    <button type=\"button\" @onclick=\"ShowLowAsync\">{LowCaption}</button>",
        $"    <span role=\"status\" aria-label=\"{ResultLabel}\">@StockText</span>",
        "</div>",
    ];

    private static IReadOnlyList<string> PlacedBlazorHandlers(string client) =>
    [
        "",
        "    // Stock per location (StockLocationTables): the stock of an item at a location, a stock-take, the low stock list and a transfer between two locations.",
        "    private string? StockItem;",
        "    private string? StockLocation;",
        "    private string? StockCounted;",
        "    private string? StockTo;",
        "    private string? StockQuantity;",
        "    private string? StockText;",
        "",
        "    private (string Item, string Location)? StockWhere()",
        "    {",
        "        string item = (StockItem ?? \"\").Trim(), location = (StockLocation ?? \"\").Trim();",
        $"        if (item.Length == 0) {{ StockText = \"{NeedsItem}\"; return null; }}",
        $"        if (location.Length == 0) {{ StockText = \"{NeedsLocation}\"; return null; }}",
        "        return (item, location);",
        "    }",
        "",
        "    private async Task ShowStockAsync()",
        "    {",
        "        if (StockWhere() is not { } at) return;",
        "        try",
        "        {",
        $"            var row = await {client}.StockAvailableAsync(at.Item, at.Location);",
        $"            StockText = {ShownCs};",
        "        }",
        $"        catch (Exception ex) when (ex is ApiException or HttpRequestException) {{ StockText = \"{NoneText}\"; }}",
        "    }",
        "",
        "    private async Task TakeStockAsync()",
        "    {",
        "        if (StockWhere() is not { } at) return;",
        "        string counted = (StockCounted ?? \"\").Trim();",
        $"        if (counted.Length == 0) {{ StockText = \"{NeedsCount}\"; return; }}",
        "        try",
        "        {",
        $"            var row = await {client}.StockAdjustAsync(at.Item, at.Location, counted);",
        $"            StockText = {TakenCs};",
        "            await LoadAsync(pageNumber);",
        "        }",
        $"        catch (Exception ex) when (ex is ApiException or HttpRequestException or FormatException) {{ StockText = \"{RefusedText}\"; }}",
        "    }",
        "",
        "    private async Task ShowLowAsync()",
        "    {",
        "        try",
        "        {",
        $"            var row = await {client}.StockLowAsync((StockLocation ?? \"\").Trim());",
        $"            StockText = {LowCs};",
        "        }",
        $"        catch (Exception ex) when (ex is ApiException or HttpRequestException) {{ StockText = \"{LowFailedText}\"; }}",
        "    }",
        "",
        "    private async Task MoveStockAsync()",
        "    {",
        "        if (StockWhere() is not { } at) return;",
        "        string to = (StockTo ?? \"\").Trim(), quantity = (StockQuantity ?? \"\").Trim();",
        $"        if (to.Length == 0 || quantity.Length == 0) {{ StockText = \"{NeedsMove}\"; return; }}",
        "        try",
        "        {",
        $"            var row = await {client}.StockTransferAsync(at.Item, at.Location, to, quantity);",
        $"            StockText = {MovedCs};",
        "            await LoadAsync(pageNumber);",
        "        }",
        $"        catch (Exception ex) when (ex is ApiException or HttpRequestException or FormatException) {{ StockText = \"{MoveRefused}\"; }}",
        "    }",
    ];

    public static IReadOnlyList<string> BlazorHandlers(string client, bool placed = false) => placed ? PlacedBlazorHandlers(client) :
    [
        "",
        "    // A stock table (StockTables): the stock of an item, a stock-take that writes an adjustment row, and the items at or under their reorder level.",
        "    private string? StockItem;",
        "    private string? StockCounted;",
        "    private string? StockText;",
        "",
        "    private async Task ShowStockAsync()",
        "    {",
        "        string item = (StockItem ?? \"\").Trim();",
        $"        if (item.Length == 0) {{ StockText = \"{NeedsItem}\"; return; }}",
        "        try",
        "        {",
        $"            var row = await {client}.StockAvailableAsync(item);",
        $"            StockText = {ShownCs};",
        "        }",
        $"        catch (Exception ex) when (ex is ApiException or HttpRequestException) {{ StockText = \"{NoneText}\"; }}",
        "    }",
        "",
        "    private async Task TakeStockAsync()",
        "    {",
        "        string item = (StockItem ?? \"\").Trim(), counted = (StockCounted ?? \"\").Trim();",
        $"        if (item.Length == 0) {{ StockText = \"{NeedsItem}\"; return; }}",
        $"        if (counted.Length == 0) {{ StockText = \"{NeedsCount}\"; return; }}",
        "        try",
        "        {",
        $"            var row = await {client}.StockAdjustAsync(item, counted);",
        $"            StockText = {TakenCs};",
        "            await LoadAsync(pageNumber);",
        "        }",
        $"        catch (Exception ex) when (ex is ApiException or HttpRequestException or FormatException) {{ StockText = \"{RefusedText}\"; }}",
        "    }",
        "",
        "    private async Task ShowLowAsync()",
        "    {",
        "        try",
        "        {",
        $"            var row = await {client}.StockLowAsync();",
        $"            StockText = {LowCs};",
        "        }",
        $"        catch (Exception ex) when (ex is ApiException or HttpRequestException) {{ StockText = \"{LowFailedText}\"; }}",
        "    }",
    ];

    private static string BlazorPlacedTest() =>
        "\n"
        + "    [TestMethod]\n"
        + "    public void Shows_the_stock_of_an_item_at_a_location_and_moves_it_to_another()\n"
        + "    {\n"
        + $"        Api.Answer(\"/{StockPlan.AvailableRoute}\", \"{LevelJson}\");\n"
        + $"        Api.AnswerWrite(HttpMethod.Post, \"/{StockPlan.TransferRoute}\", \"{MovedJson}\");\n"
        + "        var page = Open();\n"
        + $"        page.Find(\"[aria-label=\\\"{ItemLabel}\\\"]\").Input(\" 7 \");\n"
        + $"        page.Find(\"[aria-label=\\\"{LocationLabel}\\\"]\").Input(\"3\");\n"
        + $"        page.FindAll(\"button\").First(b => b.TextContent.Trim() == \"{ShowCaption}\").Click();\n"
        + $"        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, \"{ShownTest}\"));\n"
        + $"        Assert.IsTrue(Api.Requests.Any(r => r.Path.EndsWith(\"/{StockPlan.AvailableRoute}?item=7&location=3\")));\n"
        + $"        page.Find(\"[aria-label=\\\"{ToLabel}\\\"]\").Input(\"4\");\n"
        + $"        page.Find(\"[aria-label=\\\"{MoveLabel}\\\"]\").Input(\"2\");\n"
        + $"        page.FindAll(\"button\").First(b => b.TextContent.Trim() == \"{TransferCaption}\").Click();\n"
        + $"        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, \"{MovedTest}\"));\n"
        + "    }\n"
        + "\n";

    public static string BlazorBoxTest(bool placed = false) => placed ? BlazorPlacedTest() :
        "\n"
        + "    [TestMethod]\n"
        + "    public void Shows_the_stock_of_an_item_takes_stock_and_lists_what_is_low()\n"
        + "    {\n"
        + $"        Api.Answer(\"/{StockPlan.AvailableRoute}\", \"{LevelJson}\");\n"
        + $"        Api.Answer(\"/{StockPlan.LowRoute}\", \"{LowJson}\");\n"
        + $"        Api.AnswerWrite(HttpMethod.Post, \"/{StockPlan.AdjustRoute}\", \"{TakenJson}\");\n"
        + "        var page = Open();\n"
        + $"        page.Find(\"[aria-label=\\\"{ItemLabel}\\\"]\").Input(\" 7 \");\n"
        + $"        page.FindAll(\"button\").First(b => b.TextContent.Trim() == \"{ShowCaption}\").Click();\n"
        + $"        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, \"{ShownTest}\"));\n"
        + $"        Assert.IsTrue(Api.Requests.Any(r => r.Path.EndsWith(\"/{StockPlan.AvailableRoute}?item=7\")));\n"
        + $"        page.Find(\"[aria-label=\\\"{CountedLabel}\\\"]\").Input(\"9\");\n"
        + $"        page.FindAll(\"button\").First(b => b.TextContent.Trim() == \"{TakeCaption}\").Click();\n"
        + $"        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, \"{TakenTest}\"));\n"
        + $"        page.FindAll(\"button\").First(b => b.TextContent.Trim() == \"{LowCaption}\").Click();\n"
        + $"        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, \"{LowTest}\"));\n"
        + "    }\n"
        + "\n";

    /// <summary> The boxes, the buttons and the answer in the top bar of a WinUI3 or Uno list (sixteen spaces in). </summary>
    private static string DesktopInput(string hint, string label, string property) =>
        $"                <TextBox Width=\"90\" PlaceholderText=\"{hint}\" AutomationProperties.Name=\"{label}\" Text=\"{{x:Bind ViewModel.{property}, Mode=TwoWay}}\" />\n";

    private static string DesktopButton(string caption, string handler) =>
        $"                <Button Content=\"{caption}\" FontWeight=\"Bold\" Background=\"{{ThemeResource SystemControlBackgroundBaseLowBrush}}\" Click=\"{handler}\" />\n";

    public static string DesktopBox(bool placed = false) => placed
        ? DesktopInput(ItemHint, ItemLabel, "StockItem") + DesktopInput(LocationHint, LocationLabel, "StockLocation") + DesktopInput(CountedHint, CountedLabel, "StockCounted")
          + DesktopButton(ShowCaption, "OnShowStockClick") + DesktopButton(TakeCaption, "OnTakeStockClick") + DesktopButton(LowCaption, "OnShowLowClick")
          + DesktopInput(ToHint, ToLabel, "StockTo") + DesktopInput(MoveHint, MoveLabel, "StockQuantity") + DesktopButton(TransferCaption, "OnMoveStockClick")
          + "                <TextBlock VerticalAlignment=\"Center\" Text=\"{x:Bind ViewModel.StockText, Mode=OneWay}\" />\n"
        :
        $"                <TextBox Width=\"90\" PlaceholderText=\"{ItemHint}\" AutomationProperties.Name=\"{ItemLabel}\" Text=\"{{x:Bind ViewModel.StockItem, Mode=TwoWay}}\" />\n"
        + $"                <TextBox Width=\"90\" PlaceholderText=\"{CountedHint}\" AutomationProperties.Name=\"{CountedLabel}\" Text=\"{{x:Bind ViewModel.StockCounted, Mode=TwoWay}}\" />\n"
        + $"                <Button Content=\"{ShowCaption}\" FontWeight=\"Bold\" Background=\"{{ThemeResource SystemControlBackgroundBaseLowBrush}}\" Click=\"OnShowStockClick\" />\n"
        + $"                <Button Content=\"{TakeCaption}\" FontWeight=\"Bold\" Background=\"{{ThemeResource SystemControlBackgroundBaseLowBrush}}\" Click=\"OnTakeStockClick\" />\n"
        + $"                <Button Content=\"{LowCaption}\" FontWeight=\"Bold\" Background=\"{{ThemeResource SystemControlBackgroundBaseLowBrush}}\" Click=\"OnShowLowClick\" />\n"
        + $"                <TextBlock VerticalAlignment=\"Center\" Text=\"{{x:Bind ViewModel.StockText, Mode=OneWay}}\" />\n";

    public static string DesktopHandlers(bool placed = false) =>
        (placed ? "    private async void OnMoveStockClick(object sender, RoutedEventArgs e) => await ViewModel.MoveStockAsync();\n" : "")
        + "    private async void OnShowStockClick(object sender, RoutedEventArgs e) => await ViewModel.ShowStockAsync();\n"
        + "    private async void OnTakeStockClick(object sender, RoutedEventArgs e) => await ViewModel.TakeStockAsync();\n"
        + "    private async void OnShowLowClick(object sender, RoutedEventArgs e) => await ViewModel.ShowLowAsync();\n";

    /// <summary> The members of the Uno list's view model: the three boxes of the bar, read and written through the API client. </summary>
    private static string DesktopFields() =>
        string.Concat(new[] { ("_stockItem", "item"), ("_stockLocation", "location"), ("_stockCounted", "counted"), ("_stockTo", "to"), ("_stockQuantity", "quantity"), ("_stockText", "answer") }
            .Select(f => $"    [ObservableProperty]\n    private string? {f.Item1};\n\n"));

    private static string PlacedUnoMembers() =>
        "    /// <summary> The boxes and the answer of the stock bar (StockLocationTables). </summary>\n" + DesktopFields()
        + "    private bool StockWhere(out string item, out string location)\n    {\n"
        + "        item = (StockItem ?? \"\").Trim();\n        location = (StockLocation ?? \"\").Trim();\n"
        + $"        if (item.Length == 0) {{ StockText = \"{NeedsItem}\"; return false; }}\n"
        + $"        if (location.Length == 0) {{ StockText = \"{NeedsLocation}\"; return false; }}\n"
        + "        return true;\n    }\n\n"
        + "    public async Task ShowStockAsync()\n    {\n        if (!StockWhere(out string item, out string location)) return;\n"
        + "        try\n        {\n            var row = await Client.StockAvailableAsync(item, location);\n"
        + $"            StockText = {ShownCs};\n        }}\n"
        + $"        catch (Exception) {{ StockText = \"{NoneText}\"; }}\n    }}\n\n"
        + "    public async Task TakeStockAsync()\n    {\n        if (!StockWhere(out string item, out string location)) return;\n"
        + $"        if (string.IsNullOrWhiteSpace(StockCounted)) {{ StockText = \"{NeedsCount}\"; return; }}\n"
        + "        try\n        {\n            var row = await Client.StockAdjustAsync(item, location, StockCounted.Trim());\n"
        + $"            StockText = {TakenCs};\n            await LoadAsync();\n        }}\n"
        + $"        catch (Exception) {{ StockText = \"{RefusedText}\"; }}\n    }}\n\n"
        + "    public async Task ShowLowAsync()\n    {\n"
        + "        try\n        {\n            var row = await Client.StockLowAsync((StockLocation ?? \"\").Trim());\n"
        + $"            StockText = {LowCs};\n        }}\n"
        + $"        catch (Exception) {{ StockText = \"{LowFailedText}\"; }}\n    }}\n\n"
        + "    public async Task MoveStockAsync()\n    {\n        if (!StockWhere(out string item, out string location)) return;\n"
        + $"        if (string.IsNullOrWhiteSpace(StockTo) || string.IsNullOrWhiteSpace(StockQuantity)) {{ StockText = \"{NeedsMove}\"; return; }}\n"
        + "        try\n        {\n            var row = await Client.StockTransferAsync(item, location, StockTo.Trim(), StockQuantity.Trim());\n"
        + $"            StockText = {MovedCs};\n            await LoadAsync();\n        }}\n"
        + $"        catch (Exception) {{ StockText = \"{MoveRefused}\"; }}\n    }}\n\n";

    public static string UnoMembers(bool placed = false) => placed ? PlacedUnoMembers() :
        "    /// <summary> The boxes and the answer of the stock bar (StockTables). </summary>\n"
        + "    [ObservableProperty]\n    private string? _stockItem;\n\n"
        + "    [ObservableProperty]\n    private string? _stockCounted;\n\n"
        + "    [ObservableProperty]\n    private string? _stockText;\n\n"
        + "    public async Task ShowStockAsync()\n    {\n"
        + $"        if (string.IsNullOrWhiteSpace(StockItem)) {{ StockText = \"{NeedsItem}\"; return; }}\n"
        + "        try\n        {\n"
        + "            var row = await Client.StockAvailableAsync(StockItem.Trim());\n"
        + $"            StockText = {ShownCs};\n"
        + "        }\n"
        + $"        catch (Exception) {{ StockText = \"{NoneText}\"; }}\n"
        + "    }\n\n"
        + "    public async Task TakeStockAsync()\n    {\n"
        + $"        if (string.IsNullOrWhiteSpace(StockItem)) {{ StockText = \"{NeedsItem}\"; return; }}\n"
        + $"        if (string.IsNullOrWhiteSpace(StockCounted)) {{ StockText = \"{NeedsCount}\"; return; }}\n"
        + "        try\n        {\n"
        + "            var row = await Client.StockAdjustAsync(StockItem.Trim(), StockCounted.Trim());\n"
        + $"            StockText = {TakenCs};\n"
        + "            await LoadAsync();\n"
        + "        }\n"
        + $"        catch (Exception) {{ StockText = \"{RefusedText}\"; }}\n"
        + "    }\n\n"
        + "    public async Task ShowLowAsync()\n    {\n"
        + "        try\n        {\n"
        + "            var row = await Client.StockLowAsync();\n"
        + $"            StockText = {LowCs};\n"
        + "        }\n"
        + $"        catch (Exception) {{ StockText = \"{LowFailedText}\"; }}\n"
        + "    }\n\n";

    /// <summary> The members of the WinUI3 list's view model: the three boxes of the bar, read and written through the list's own context with the guarded update of the API. </summary>
    public static string WinUI3Members(StockShape s, string context)
    {
        if (s.Place is not null)
            return PlacedWinUI3Members(s, context);
        string level = s.Level.TableName, ledger = s.Ledger.Table.TableName, items = s.ItemTable.TableName;
        string itemType = s.Item.CSharpBase(), q = s.QuantityType;
        string lvItem = s.Item.CSharpName(), lvOn = s.OnHand.CSharpName(), lvRes = s.Reserved.CSharpName(), itemKey = s.ItemKey.CSharpName();
        string reorder = s.Reorder is null ? "0" : "x." + s.Reorder.CSharpName();
        string reorderPick = s.Reorder is null ? "Reorder = 0" : "Reorder = x." + s.Reorder.CSharpName();
        var l = s.Ledger;
        string ledgerRef = l.Reference is null ? "" : $", {l.Reference.CSharpName()} = \"stock-take\"";
        return $$"""
    /// <summary> The boxes and the answer of the stock bar (StockTables). </summary>
    [ObservableProperty]
    private string? _stockItem;

    [ObservableProperty]
    private string? _stockCounted;

    [ObservableProperty]
    private string? _stockText;

    public async Task ShowStockAsync()
    {
        if (!{{itemType}}.TryParse((StockItem ?? "").Trim(), out {{itemType}} item)) { StockText = "{{NeedsItem}}"; return; }
        if (!await {{context}}.Set<{{items}}>().AsNoTracking().AnyAsync(x => x.{{itemKey}} == item)) { StockText = "{{NoneText}}"; return; }
        var row = await {{context}}.Set<{{level}}>().AsNoTracking().Where(x => x.{{lvItem}} == item).Select(x => new { x.{{lvOn}}, x.{{lvRes}}, {{reorderPick}} }).FirstOrDefaultAsync();
        long onHand = row is null ? 0 : row.{{lvOn}}, reserved = row is null ? 0 : row.{{lvRes}}, reorder = row is null ? 0 : {{(s.Reorder is null ? "0" : "row.Reorder")}};
        StockText = $"{onHand - reserved} available ({onHand} on hand, {reserved} reserved){(onHand - reserved <= reorder ? ", low" : "")}";
    }

    public async Task TakeStockAsync()
    {
        if (!{{itemType}}.TryParse((StockItem ?? "").Trim(), out {{itemType}} item)) { StockText = "{{NeedsItem}}"; return; }
        if (!{{q}}.TryParse((StockCounted ?? "").Trim(), out {{q}} counted) || counted < 0) { StockText = "{{NeedsCount}}"; return; }
        if (!await {{context}}.Set<{{items}}>().AsNoTracking().AnyAsync(x => x.{{itemKey}} == item)) { StockText = "{{NoneText}}"; return; }
        var stored = await {{context}}.Set<{{level}}>().AsNoTracking().Where(x => x.{{lvItem}} == item).Select(x => new { x.{{lvOn}}, x.{{lvRes}} }).FirstOrDefaultAsync();
        {{q}} onHand = stored is null ? 0 : stored.{{lvOn}}, reserved = stored is null ? 0 : stored.{{lvRes}};
        if (counted < reserved) { StockText = "{{RefusedText}}"; return; }
        await using var transaction = await {{context}}.Database.BeginTransactionAsync();
        try
        {
            if (stored is null)
                {{context}}.Set<{{level}}>().Add(new {{level}} { {{lvItem}} = item, {{lvOn}} = counted });
            else if (await {{context}}.Set<{{level}}>().Where(x => x.{{lvItem}} == item && x.{{lvOn}} == onHand && x.{{lvRes}} == reserved).ExecuteUpdateAsync(s => s.SetProperty(x => x.{{lvOn}}, counted)) == 0)
            {
                StockText = "{{StockWords.Conflict}}";
                return;
            }
            {{context}}.Set<{{ledger}}>().Add(new {{ledger}} { {{l.Item.CSharpName()}} = item, {{l.Kind.CSharpName()}} = "{{StockPlan.Adjustment}}", {{l.Quantity.CSharpName()}} = ({{q}})(counted - onHand), {{l.Stamp.CSharpName()}} = {{StampTime.CSharp(l.Stamp)}}{{ledgerRef}} });
            await {{context}}.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException)
        {
            StockText = "{{StockWords.Conflict}}";
            return;
        }
        StockText = $"Counted {counted} ({(counted - onHand >= 0 ? "+" : "")}{counted - onHand}), {counted - reserved} available";
        await LoadAsync();
    }

    public async Task ShowLowAsync()
    {
        var rows = await {{context}}.Set<{{level}}>().AsNoTracking().Where(x => x.{{lvOn}} - x.{{lvRes}} <= {{reorder}}).OrderBy(x => x.{{lvOn}} - x.{{lvRes}}).ThenBy(x => x.{{lvItem}}).Select(x => new { Item = x.{{lvItem}}, Available = x.{{lvOn}} - x.{{lvRes}} }).ToListAsync();
        StockText = rows.Count == 0 ? "{{NothingLow}}" : "Low: " + string.Join(", ", rows.Select(r => $"{r.Item} ({r.Available})"));
    }


""";
    }

    private static string PlacedWinUI3Members(StockShape s, string context)
    {
        var p = s.Place!;
        var l = s.Ledger;
        string level = s.Level.TableName, ledger = l.Table.TableName, items = s.ItemTable.TableName, places = p.Table.TableName;
        string itemType = s.Item.CSharpBase(), placeType = p.Level.CSharpBase(), q = s.QuantityType;
        string lvItem = s.Item.CSharpName(), lvAt = p.Level.CSharpName(), lvOn = s.OnHand.CSharpName(), lvRes = s.Reserved.CSharpName(), itemKey = s.ItemKey.CSharpName(), placeKey = p.Key.CSharpName();
        string lgItem = l.Item.CSharpName(), lgAt = p.Ledger.CSharpName(), lgKind = l.Kind.CSharpName(), lgQty = l.Quantity.CSharpName(), lgStamp = l.Stamp.CSharpName();
        string reorder = s.Reorder is null ? "0" : "x." + s.Reorder.CSharpName();
        string reorderPick = s.Reorder is null ? "Reorder = 0" : "Reorder = x." + s.Reorder.CSharpName();
        string reorderValue = s.Reorder is null ? "0" : "row.Reorder";
        string stockTake = l.Reference is null ? "" : $", {l.Reference.CSharpName()} = \"stock-take\"";
        string transferNote = l.Reference is null ? "" : $", {l.Reference.CSharpName()} = \"transfer\"";
        string group = p.TransferGroup is null ? "" : p.TransferGroup.CSharpBase() == "Guid" ? "        var group = Guid.NewGuid();\n"
            : $"        var group = Guid.NewGuid().ToString(){(p.TransferGroup.CharacterLength is > 0 and < 36 ? $"[..{p.TransferGroup.CharacterLength}]" : "")};\n";
        string groupSet = p.TransferGroup is null ? "" : $", {p.TransferGroup.CSharpName()} = group";
        return "    /// <summary> The boxes and the answer of the stock bar (StockLocationTables). </summary>\n" + DesktopFields() + $$"""
    private bool StockWhere(out {{itemType}} item, out {{placeType}} location)
    {
        location = default;
        if (!{{itemType}}.TryParse((StockItem ?? "").Trim(), out item)) { StockText = "{{NeedsItem}}"; return false; }
        if (!{{placeType}}.TryParse((StockLocation ?? "").Trim(), out location)) { StockText = "{{NeedsLocation}}"; return false; }
        return true;
    }

    private async Task<bool> StockExistsAsync({{itemType}} item, {{placeType}} location) =>
        await {{context}}.Set<{{items}}>().AsNoTracking().AnyAsync(x => x.{{itemKey}} == item) && await {{context}}.Set<{{places}}>().AsNoTracking().AnyAsync(x => x.{{placeKey}} == location);

    private async Task<(long OnHand, long Reserved, long Minimum)> StockAtAsync({{itemType}} item, {{placeType}} location)
    {
        var row = await {{context}}.Set<{{level}}>().AsNoTracking().Where(x => x.{{lvItem}} == item && x.{{lvAt}} == location).Select(x => new { x.{{lvOn}}, x.{{lvRes}}, {{reorderPick}} }).FirstOrDefaultAsync();
        return row is null ? (0, 0, 0) : (row.{{lvOn}}, row.{{lvRes}}, {{reorderValue}});
    }

    public async Task ShowStockAsync()
    {
        if (!StockWhere(out var item, out var location)) return;
        if (!await StockExistsAsync(item, location)) { StockText = "{{NoneText}}"; return; }
        var (onHand, reserved, minimum) = await StockAtAsync(item, location);
        StockText = $"{onHand - reserved} available ({onHand} on hand, {reserved} reserved){(onHand - reserved <= minimum ? ", low" : "")}";
    }

    public async Task TakeStockAsync()
    {
        if (!StockWhere(out var item, out var location)) return;
        if (!{{q}}.TryParse((StockCounted ?? "").Trim(), out {{q}} counted) || counted < 0) { StockText = "{{NeedsCount}}"; return; }
        if (!await StockExistsAsync(item, location)) { StockText = "{{NoneText}}"; return; }
        var stored = await {{context}}.Set<{{level}}>().AsNoTracking().Where(x => x.{{lvItem}} == item && x.{{lvAt}} == location).Select(x => new { x.{{lvOn}}, x.{{lvRes}} }).FirstOrDefaultAsync();
        {{q}} onHand = stored is null ? 0 : stored.{{lvOn}}, reserved = stored is null ? 0 : stored.{{lvRes}};
        if (counted < reserved) { StockText = "{{RefusedText}}"; return; }
        await using var transaction = await {{context}}.Database.BeginTransactionAsync();
        try
        {
            if (stored is null)
                {{context}}.Set<{{level}}>().Add(new {{level}} { {{lvItem}} = item, {{lvAt}} = location, {{lvOn}} = counted });
            else if (await {{context}}.Set<{{level}}>().Where(x => x.{{lvItem}} == item && x.{{lvAt}} == location && x.{{lvOn}} == onHand && x.{{lvRes}} == reserved).ExecuteUpdateAsync(s => s.SetProperty(x => x.{{lvOn}}, counted)) == 0)
            {
                StockText = "{{StockWords.Conflict}}";
                return;
            }
            {{context}}.Set<{{ledger}}>().Add(new {{ledger}} { {{lgItem}} = item, {{lgAt}} = location, {{lgKind}} = "{{StockPlan.Adjustment}}", {{lgQty}} = ({{q}})(counted - onHand), {{lgStamp}} = {{StampTime.CSharp(l.Stamp)}}{{stockTake}} });
            await {{context}}.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException)
        {
            StockText = "{{StockWords.Conflict}}";
            return;
        }
        StockText = $"Counted {counted} ({(counted - onHand >= 0 ? "+" : "")}{counted - onHand}), {counted - reserved} available";
        await LoadAsync();
    }

    public async Task ShowLowAsync()
    {
        {{placeType}}? only = {{placeType}}.TryParse((StockLocation ?? "").Trim(), out var chosen) ? chosen : null;
        var rows = await {{context}}.Set<{{level}}>().AsNoTracking().Where(x => (only == null || x.{{lvAt}} == only) && x.{{lvOn}} - x.{{lvRes}} <= {{reorder}}).OrderBy(x => x.{{lvAt}}).ThenBy(x => x.{{lvOn}} - x.{{lvRes}}).ThenBy(x => x.{{lvItem}}).Select(x => new { Item = x.{{lvItem}}, Available = x.{{lvOn}} - x.{{lvRes}} }).ToListAsync();
        StockText = rows.Count == 0 ? "{{NothingLow}}" : "Low: " + string.Join(", ", rows.Select(r => $"{r.Item} ({r.Available})"));
    }

    /// <summary> Moves stock between two locations, with the guarded update and the two ledger rows of the API's transfer. </summary>
    public async Task MoveStockAsync()
    {
        if (!StockWhere(out var item, out var location)) return;
        if (!{{placeType}}.TryParse((StockTo ?? "").Trim(), out var to) || to == location || !{{q}}.TryParse((StockQuantity ?? "").Trim(), out {{q}} quantity) || quantity <= 0) { StockText = "{{NeedsMove}}"; return; }
        if (!await StockExistsAsync(item, location) || !await StockExistsAsync(item, to)) { StockText = "{{NoneText}}"; return; }
        var now = DateTime.Now;
{{group}}        await using var transaction = await {{context}}.Database.BeginTransactionAsync();
        try
        {
            if (await {{context}}.Set<{{level}}>().Where(x => x.{{lvItem}} == item && x.{{lvAt}} == location && x.{{lvOn}} - x.{{lvRes}} >= quantity).ExecuteUpdateAsync(s => s.SetProperty(x => x.{{lvOn}}, x => x.{{lvOn}} - quantity)) == 0)
            {
                StockText = "{{MoveRefused}}";
                return;
            }
            if (await {{context}}.Set<{{level}}>().Where(x => x.{{lvItem}} == item && x.{{lvAt}} == to).ExecuteUpdateAsync(s => s.SetProperty(x => x.{{lvOn}}, x => x.{{lvOn}} + quantity)) == 0)
                {{context}}.Set<{{level}}>().Add(new {{level}} { {{lvItem}} = item, {{lvAt}} = to, {{lvOn}} = quantity });
            {{context}}.Set<{{ledger}}>().Add(new {{ledger}} { {{lgItem}} = item, {{lgAt}} = location, {{lgKind}} = "{{StockPlan.TransferOut}}", {{lgQty}} = -quantity, {{lgStamp}} = {{(l.Stamp.IsAuditDateColumn ? StampTime.CSharp(l.Stamp) : "now")}}{{transferNote}}{{groupSet}} });
            {{context}}.Set<{{ledger}}>().Add(new {{ledger}} { {{lgItem}} = item, {{lgAt}} = to, {{lgKind}} = "{{StockPlan.TransferIn}}", {{lgQty}} = quantity, {{lgStamp}} = {{(l.Stamp.IsAuditDateColumn ? StampTime.CSharp(l.Stamp) : "now")}}{{transferNote}}{{groupSet}} });
            await {{context}}.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException)
        {
            StockText = "{{StockWords.Conflict}}";
            return;
        }
        {{context}}.ChangeTracker.Clear();
        var (left, held, _) = await StockAtAsync(item, location);
        var (there, thereHeld, _) = await StockAtAsync(item, to);
        StockText = $"Moved {quantity}: {left - held} left, {there - thereHeld} there";
        await LoadAsync();
    }


""";
    }
}
