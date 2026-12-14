namespace CodeGenNew.Core.Catalog;

/// <summary> What the WinUI3 and Uno list of a product table gets of <c>SuggestTables</c>, <c>FacetCompare</c> and <c>FacetListControls</c> on top of the "Narrow by" menu: a suggest box, a Sort by menu, a Categories menu (the chips),
/// a Compare button, and in the "Narrow by" menu a Show all and a search for each facet. The Stock Indicator is a facet like the others and needs nothing. The page size is the choice of the pager under the grid, and Share copies the keyword, the chosen values, the sort and the page size of the list as text to the clipboard (a desktop list has no address). </summary>
/// <param name="Cart"> The product table has the add to cart button: the Details flyout then has a quantity box and Add to cart. </param>
/// <param name="CartService"> The code that makes the cart service of the screen, set by the template that knows its stack. </param>
/// <param name="Price"> The price of the product in the base currency (<c>PriceListTables</c> and <c>BaseCurrency</c>, a product with a whole number key): the text of the Details flyout then has a price line. </param>
/// <param name="QuoteService"> The code that makes the Request a Quote service of the screen (<c>QuoteRequestTable</c>), set by the template that knows its stack and set only when the stack has one: the Details flyout then has a Request a Quote button. </param>
public sealed record CatalogDesktopOptions(bool Compare, CatalogListControls? List, bool Suggest, bool Page = false, bool Cart = false, string? CartService = null, string? QuoteService = null, PriceView? Price = null)
{
    public bool Any => Compare || List is not null || Suggest || Page;

    /// <summary> Whether the view model keeps the products of the last answer (the Compare and Details lists use them). </summary>
    public bool Matches => Compare || Page;
}

public static class CatalogDesktopScreens
{
    public const string SuggestCaption = "Search products";
    public const string SortCaption = "Sort by";
    public const string CategoriesCaption = "Categories";
    public const string CompareCaption = "Compare";
    public const string ShareKeyword = "Keyword";
    public const string CompareNeeds = "Choose two to six products.";
    public const string CategoryWord = "category";
    public const string ManufacturerWord = "manufacturer";

    public static CatalogDesktopOptions DesktopOptions(TableModel table, ProjectSettings project) =>
        CatalogPlan.ForProduct(table, project) is { } shape
            ? DesktopOptions(shape) with { Cart = shape.Page is not null && Cart.CartScreens.RowButton(project, table.TableName) is { IsList: false }, Price = shape.Page is not null && shape.Key.IsIntegerColumn ? CatalogViewPlan.For(table, project)?.Price : null }
            : new CatalogDesktopOptions(false, null, false);

    public static CatalogDesktopOptions DesktopOptions(CatalogShape shape) => new(shape.Compare, CatalogListScreens.For(shape), shape.Suggest is not null, shape.Page is not null);

    public const string PickFirst = "Choose a product first.";

    /// <summary> The price line of the page text of the WinUI3 list (twelve spaces in): the price in force for one piece today, over the view model's own context, or the text for none. </summary>
    private static string WinUI3PriceLines(CatalogDesktopOptions o, string context, string keyType) => o.Price is not { Table: { } table, Shape: { } shape } price ? "" : $$"""
            {
                long item = {{KeyParse(keyType, "key")}};
                string currency = "{{price.Currency}}";
                DateTime day = DateTime.Today;
{{(shape.Group is null ? "" : "                string? group = null;\n")}}{{Indent(Price.PriceScreens.WinUI3Best(table, shape, context))}}
                lines.Add(best is null ? "{{price.Text}}" : $"{{CatalogViewReact.PriceLabel}}: {best.{{shape.Price.CSharpName()}}} {currency}");
            }

""";

    private static string Indent(string text) => string.Join("\n", text.TrimEnd('\n').Split('\n').Select(l => "        " + l));

    /// <summary> The price line of the page text of the Uno list (twelve spaces in): what the price route answers for one piece, or the text for none. </summary>
    private static string UnoPriceLines(CatalogDesktopOptions o) => o.Price is not { } price ? "" : $$"""
            try
            {
                var priced = await _api.{{Naming.ScreenNames.BaseName(price.Table!.TableName)}}.{{Price.PriceScreens.CsMethod}}(key, "{{price.Currency}}", quantity.ToString(System.Globalization.CultureInfo.InvariantCulture));
                lines.Add($"{{CatalogViewReact.PriceLabel}}: {priced.{{price.PriceCs}}} {{price.Currency}}");
            }
            catch (Exception) { lines.Add("{{price.Text}}"); }

""";

    /// <summary> The quantity box and the Add to cart button under the page of a product (eight spaces in); the product is the one whose page was opened last. </summary>
    private static string CartControls(CatalogDesktopOptions o) => o is not { Cart: true, CartService: { } service } ? "" : $$"""
        var quantity = ShoppingControls.Number("{{Cart.CartScreens.Quantity}}", "{{Cart.CartScreens.Quantity}} to add", (double)ShoppingChoice.Quantity);
        typed = () => ShoppingControls.Amount(quantity) is > 0 and var amount ? amount : 1;
        quantity.ValueChanged += async (_, _) =>
        {
            if (picked is not null)
                result.Text = await ViewModel.PageTextAsync(picked, typed());
        };
        var addToCart = new Button { Content = "{{Cart.CartScreens.Add}}" };
        addToCart.Click += async (_, _) =>
        {
            if (picked is null)
            {
                result.Text = "{{PickFirst}}";
                return;
            }
            ShoppingChoice.Quantity = ShoppingControls.Amount(quantity) is > 0 and var typed ? typed : 1;
            await ShoppingRows.AddProductAsync(XamlRoot, {{service}}, System.Convert.ToInt32(picked));
        };
        panel.Children.Add(quantity);
        panel.Children.Add(addToCart);

""";

    private static string QuoteControls(CatalogDesktopOptions o) => o is not { Page: true, QuoteService: { } service } ? "" : Quoting.QuoteRequestDesktop.Controls(service);

    private static string Flat(string text) => text.Replace("\r\n", "\n");

    private static string Once(string text, string from, string to)
    {
        int at = text.IndexOf(from, StringComparison.Ordinal);
        if (at < 0 || text.IndexOf(from, at + 1, StringComparison.Ordinal) >= 0)
            throw new InvalidOperationException($"The desktop catalog text has no single \"{from}\" to change.");
        return text.Replace(from, to);
    }

    /// <summary> The buttons and the box of the top bar, after the ones of <see cref="CatalogScreens.DesktopBox"/> (sixteen spaces in). </summary>
    public static string Box(CatalogDesktopOptions o)
    {
        string bar = "";
        string button(string caption, string click) => $"                <Button Content=\"{caption}\" FontWeight=\"Bold\" Background=\"{{ThemeResource SystemControlBackgroundBaseLowBrush}}\" Click=\"{click}\" />\n";
        if (o.Suggest)
            bar += $"                <AutoSuggestBox Width=\"180\" PlaceholderText=\"{SuggestCaption}\" AutomationProperties.Name=\"{SuggestCaption}\" TextChanged=\"OnSuggestTextChanged\" SuggestionChosen=\"OnSuggestChosen\" QuerySubmitted=\"OnSuggestSubmitted\" />\n";
        if (o.List is not null)
            bar += button(CatalogListScreens.SortLabel, "OnSortClick") + button(CatalogListScreens.ShareCaption, "OnShareClick");
        if (o.List is { Categories: true })
            bar += button(CategoriesCaption, "OnCategoriesClick");
        if (o.Compare)
            bar += button(CompareCaption, "OnCompareClick");
        if (o.Page)
            bar += button(CatalogPageScreens.DetailsCaption, "OnPageClick");
        return bar;
    }

    /// <summary> The handlers of the page, after the ones of <see cref="CatalogScreens.DesktopHandlers"/>; the "Narrow by" menu also gets the Show all and the search of each facet. </summary>
    public static string Handlers(string handlers, CatalogDesktopOptions o)
    {
        handlers = Flat(handlers);
        if (o.List is not null)
            handlers = Once(handlers, "        if (menu.Items.Count == 0)", $$"""
        var names = ViewModel.CatalogChoices.Select(c => c.Name).Distinct().ToList();
        if (names.Count > 0)
            menu.Items.Add(new MenuFlyoutSeparator());
        foreach (string facet in names)
        {
            string chosenFacet = facet;
            var showAll = new MenuFlyoutItem { Text = $"{{CatalogListScreens.ShowAllCaption}}: {chosenFacet}" };
            showAll.Click += async (_, _) => await ViewModel.ShowAllAsync(chosenFacet);
            menu.Items.Add(showAll);
            var search = new MenuFlyoutItem { Text = $"{{CatalogListScreens.SearchLabel}}: {chosenFacet}..." };
            search.Click += (_, _) => AskFacetSearch((FrameworkElement)sender, chosenFacet);
            menu.Items.Add(search);
        }
        if (menu.Items.Count == 0)
""");
        var text = new System.Text.StringBuilder(handlers);
        if (o.List is not null)
            text.Append("""

    private void AskFacetSearch(FrameworkElement anchor, string facet)
    {
        var box = new TextBox { Width = 200, Header = facet, Text = ViewModel.CatalogSearch.StartsWith(facet + ":") ? ViewModel.CatalogSearch[(facet.Length + 1)..] : "" };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(box, "Search " + facet);
        var flyout = new Flyout { Content = box };
        box.KeyDown += async (_, args) =>
        {
            if (args.Key != Windows.System.VirtualKey.Enter)
                return;
            flyout.Hide();
            await ViewModel.SearchFacetAsync(facet, box.Text);
        };
        flyout.ShowAt(anchor);
    }

""");
        if (o.List is not null)
            text.Append("""

    private void OnShareClick(object sender, RoutedEventArgs e)
    {
        var package = new Windows.ApplicationModel.DataTransfer.DataPackage();
        package.SetText(ViewModel.ShareText());
        Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(package);
    }

""");
        if (o.List is { } list)
        {
            var entries = new List<string> { $"(\"{CatalogListScreens.RelevanceCaption}\", \"\")" };
            if (list.Name) entries.AddRange([$"(\"{CatalogListScreens.NameCaption}\", \"name\")", $"(\"{CatalogListScreens.NameCaption}{CatalogListScreens.ReverseCaption}\", \"-name\")"]);
            if (list.Code) entries.AddRange([$"(\"{CatalogListScreens.CodeCaption}\", \"code\")", $"(\"{CatalogListScreens.CodeCaption}{CatalogListScreens.ReverseCaption}\", \"-code\")"]);
            if (list.Maker) entries.AddRange([$"(\"{CatalogListScreens.MakerCaption}\", \"maker\")", $"(\"{CatalogListScreens.MakerCaption}{CatalogListScreens.ReverseCaption}\", \"-maker\")"]);
            text.Append($$"""

    private void OnSortClick(object sender, RoutedEventArgs e)
    {
        var menu = new MenuFlyout();
        foreach (var (caption, value) in new[] { {{string.Join(", ", entries)}} })
        {
            string chosen = value;
            var item = new ToggleMenuFlyoutItem { Text = caption, IsChecked = ViewModel.CatalogSort == value };
            item.Click += async (_, _) => await ViewModel.ChangeSortAsync(chosen);
            menu.Items.Add(item);
        }
        menu.ShowAt((FrameworkElement)sender);
    }

""");
            if (list.Categories)
                text.Append($$"""

    private async void OnCategoriesClick(object sender, RoutedEventArgs e)
    {
        await ViewModel.LoadCategoriesAsync(ViewModel.CatalogCategory);
        var menu = new MenuFlyout();
        var all = new MenuFlyoutItem { Text = "{{CatalogCategoryScreens.AllCaption}}" };
        all.Click += async (_, _) => await ViewModel.ChooseCategoryAsync(null);
        menu.Items.Add(all);
        foreach (var step in ViewModel.CatalogTrail)
        {
            string id = step.Id;
            var item = new MenuFlyoutItem { Text = step.Name, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold };
            item.Click += async (_, _) => await ViewModel.ChooseCategoryAsync(id);
            menu.Items.Add(item);
        }
        if (ViewModel.CatalogChips.Count > 0)
            menu.Items.Add(new MenuFlyoutSeparator());
        foreach (var chip in ViewModel.CatalogChips)
        {
            string id = chip.Id;
            var item = new MenuFlyoutItem { Text = $"{chip.Name} ({chip.Count})" };
            item.Click += async (_, _) => await ViewModel.ChooseCategoryAsync(id);
            menu.Items.Add(item);
        }
        menu.ShowAt((FrameworkElement)sender);
    }

""");
        }
        if (o.Compare)
            text.Append($$"""

    private void OnCompareClick(object sender, RoutedEventArgs e)
    {
        var panel = new StackPanel { Spacing = 6, MinWidth = 280 };
        var flyout = new Flyout { Content = new ScrollViewer { Content = panel, MaxHeight = 420 } };
        var boxes = new List<(string Key, CheckBox Box)>();
        foreach (var (key, label) in ViewModel.CatalogMatches)
        {
            var box = new CheckBox { Content = label };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(box, "{{CompareCaption}} " + label);
            boxes.Add((key, box));
            panel.Children.Add(box);
        }
        if (boxes.Count == 0)
        {
            panel.Children.Add(new TextBlock { Text = "{{CatalogScreens.FindFirstText}}" });
        }
        else
        {
            var result = new TextBlock { IsTextSelectionEnabled = true, FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Consolas") };
            var go = new Button { Content = "{{CompareCaption}}" };
            go.Click += async (_, _) => result.Text = await ViewModel.CompareAsync(boxes.Where(b => b.Box.IsChecked == true).Select(b => b.Key).ToList());
            panel.Children.Add(go);
            panel.Children.Add(result);
        }
        flyout.ShowAt((FrameworkElement)sender);
    }

""");
        if (o.Page)
            text.Append($$"""

    private void OnPageClick(object sender, RoutedEventArgs e)
    {
        var panel = new StackPanel { Spacing = 6, MinWidth = 320 };
        var flyout = new Flyout { Content = new ScrollViewer { Content = panel, MaxHeight = 420 } };
        var result = new TextBlock { IsTextSelectionEnabled = true, TextWrapping = TextWrapping.Wrap };
        string? picked = null;
{{(o.Cart ? "        Func<decimal> typed = () => 1;\n" : "")}}        if (ViewModel.CatalogMatches.Count == 0)
            panel.Children.Add(new TextBlock { Text = "{{CatalogScreens.FindFirstText}}" });
        foreach (var (key, label) in ViewModel.CatalogMatches)
        {
            string chosenKey = key;
            var open = new Button { Content = label };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(open, "{{CatalogPageScreens.DetailsCaption}} " + label);
            open.Click += async (_, _) =>
            {
                picked = chosenKey;
                result.Text = await ViewModel.PageTextAsync(chosenKey{{(o.Cart ? ", typed()" : "")}});
            };
            panel.Children.Add(open);
        }
        panel.Children.Add(result);
{{CartControls(o)}}{{QuoteControls(o)}}        flyout.ShowAt((FrameworkElement)sender);
    }

""");
        if (o.Suggest)
            text.Append("""

    private async void OnSuggestTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput)
            return;
        string typed = sender.Text;
        await Task.Delay(250);
        if (sender.Text != typed)
            return;
        sender.ItemsSource = await ViewModel.SuggestAsync(typed);
    }

    private async void OnSuggestChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs args)
    {
        if (args.SelectedItem is not string shown)
            return;
        ViewModel.CatalogQuery = ViewModel.SuggestQuery(shown);
        await ViewModel.FindProductsAsync();
    }

    private async void OnSuggestSubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        if (args.ChosenSuggestion is string)
            return;
        ViewModel.CatalogQuery = args.QueryText;
        await ViewModel.FindProductsAsync();
    }

""");
        return text.ToString();
    }

    /// <summary> The state the Uno and WinUI3 list share, after <c>DesktopState</c>. </summary>
    public static string State(string state, CatalogDesktopOptions o)
    {
        state = Flat(state);
        var text = new System.Text.StringBuilder();
        if (o.List is { } list)
        {
            state = Once(state, "        CatalogFilters.Clear();\n", "        CatalogFilters.Clear();\n        CatalogAll.Clear();\n        CatalogSearch = \"\";\n        CatalogSort = \"\";\n" + (list.Categories ? "        CatalogCategory = \"\";\n" : ""));
            text.Append($$"""
    public string CatalogSort { get; set; } = "";

    public List<string> CatalogAll { get; } = [];

    public string CatalogSearch { get; set; } = "";

    /// <summary> The list as text for the clipboard: the keyword, each chosen value, the sort and the page size. </summary>
    public string ShareText()
    {
        var lines = new List<string>();
        if (!string.IsNullOrWhiteSpace(CatalogQuery))
            lines.Add("{{ShareKeyword}}: " + CatalogQuery.Trim());
        lines.AddRange(CatalogFilters.Select(f => f.Replace(":", ": ")));
        if (CatalogSort.Length > 0)
            lines.Add("{{CatalogListScreens.SortLabel}}: " + CatalogSort);
        lines.Add("{{CatalogListScreens.SizeLabel}}: " + PageSize);
        return string.Join("\n", lines);
    }

    public async Task ChangeSortAsync(string sort)
    {
        CatalogSort = sort;
        await FindProductsAsync();
    }

    public async Task ShowAllAsync(string name)
    {
        if (!CatalogAll.Contains(name))
            CatalogAll.Add(name);
        await FindProductsAsync();
    }

    public async Task SearchFacetAsync(string name, string text)
    {
        CatalogSearch = text.Trim().Length == 0 ? "" : name + ":" + text.Trim();
        await FindProductsAsync();
    }

    /// <summary> The facet and the text of the search inside a facet, or none. </summary>
    private (string? Name, string? Text) FacetSearchParts() => CatalogSearch.Split(':', 2) is [{ Length: > 0 } name, var text] ? (name, text) : (null, null);


""");
            if (list.Categories)
                text.Append("""
    public string CatalogCategory { get; set; } = "";

    /// <summary> A category of the Categories menu: the key, the name and the number of products under it. </summary>
    public sealed record CategoryChoice(string Id, string Name, int Count);

    public List<CategoryChoice> CatalogTrail { get; private set; } = [];

    public List<CategoryChoice> CatalogChips { get; private set; } = [];

    public async Task ChooseCategoryAsync(string? id)
    {
        CatalogCategory = id ?? "";
        await LoadCategoriesAsync(id);
        await FindProductsAsync();
    }


""");
        }
        if (o.Matches)
            text.Append("""
    /// <summary> The products of the last answer: the key and the label of each. </summary>
    public List<(string Key, string Label)> CatalogMatches { get; private set; } = [];

    private static string Comparison(List<string> heads, List<(string Name, List<string> Values, bool Differs)> rows) =>
        string.Join("\n", new[] { "Attribute | " + string.Join(" | ", heads) }.Concat(rows.Select(r => r.Name + " | " + string.Join(" | ", r.Values) + (r.Differs ? " | differs" : ""))));


""");
        if (o.Suggest)
            text.Append("""
    private readonly Dictionary<string, string> _suggestQueries = [];

    /// <summary> The keyword a line of the suggest box looks the products up by. </summary>
    public string SuggestQuery(string shown) => _suggestQueries.GetValueOrDefault(shown, shown);


""");
        return state + text;
    }

    private static string KeyParse(string keyType, string text) => keyType == "string" ? text : $"{keyType}.Parse({text}, System.Globalization.CultureInfo.InvariantCulture)";

    /// <summary> The members of the WinUI3 list's view model that the options add, and the changes in the ones of <see cref="CatalogScreens.WinUI3Members"/>. </summary>
    public static string WinUI3(string members, CatalogShape s, string context, string contextType, CatalogDesktopOptions o)
    {
        members = Flat(members);
        string within = s.Category is null ? "" : ", within";
        if (o.List is not null)
        {
            members = Once(members, $"NarrowCoreAsync({context}, (CatalogQuery ?? \"\").Trim(), ChosenFacets(), ChosenRanges(), PageNumber, PageSize)", $"NarrowCoreAsync({context}, (CatalogQuery ?? \"\").Trim(), ChosenFacets(), ChosenRanges(), PageNumber, PageSize, CatalogSort{(s.Category is null ? "" : ", await CatalogWithinAsync()")})");
            members = Once(members, $"            var (_, groups) = await FacetsCoreAsync({context}, query, filters, ranges, {CatalogPlan.MaxFacets}, {CatalogPlan.MaxValues});",
                $"            var (searchName, searchText) = FacetSearchParts();\n{(s.Category is null ? "" : "            var within = await CatalogWithinAsync();\n")}            var (_, groups) = await FacetsCoreAsync({context}, query, filters, ranges, {CatalogPlan.MaxFacets}, {CatalogPlan.MaxValues}, CatalogAll.ToArray(), searchName, searchText{within});");
            members = Once(members, $"NarrowCoreAsync({context}, query, filters, ranges, 1, {CatalogPlan.DefaultPageSize})", $"NarrowCoreAsync({context}, query, filters, ranges, 1, {CatalogPlan.DefaultPageSize}, CatalogSort{within})");
        }
        if (o.Matches)
            members = Once(members, "            var labels = items.Select(", "            CatalogMatches = items.Select(i => (i.Id.ToString()!, string.Join(\" - \", new[] { i.Code, i.Title }.Where(p => !string.IsNullOrEmpty(p))))).ToList();\n            var labels = items.Select(");
        var text = new System.Text.StringBuilder();
        string key = s.Key.CSharpBase();
        if (s.Category is { } category)
        {
            string categoryKey = category.Key.CSharpBase();
            text.Append(CatalogCategoryWriter.Core(s, contextType));
            text.Append($$"""
    private async Task<List<{{categoryKey}}>?> CatalogWithinAsync() => string.IsNullOrEmpty(CatalogCategory) ? null : await CategoryKeysAsync({{context}}, {{KeyParse(categoryKey, "CatalogCategory")}});

    public async Task LoadCategoriesAsync(string? parent)
    {
        try
        {
            var (trail, chips) = await CategoriesCoreAsync({{context}}, string.IsNullOrEmpty(parent) ? null : {{KeyParse(categoryKey, "parent")}});
            CatalogTrail = trail.Select(t => new CategoryChoice(t.Id.ToString()!, t.Name ?? "", 0)).ToList();
            CatalogChips = chips.Select(c => new CategoryChoice(c.Id.ToString()!, c.Name ?? "", c.Count)).ToList();
        }
        catch (Exception) { CatalogTrail = []; CatalogChips = []; }
    }


""");
        }
        if (o.Compare)
        {
            text.Append(CatalogWriter.CompareCore(s, contextType));
            text.Append($$"""
    /// <summary> The products asked for side by side, as lines of text. </summary>
    public async Task<string> CompareAsync(List<string> keys)
    {
        if (keys.Count < {{CatalogPlan.MinCompare}} || keys.Count > {{CatalogPlan.MaxCompare}})
            return "{{CompareNeeds}}";
        try
        {
            var (products, rows) = await CompareCoreAsync({{context}}, keys.Select(k => {{KeyParse(key, "k")}}).ToList());
            return Comparison(products.Select(p => string.Join(" - ", new[] { p.Code, p.Title }.Where(v => !string.IsNullOrEmpty(v)))).ToList(), rows.Select(r => (r.Name, r.Values.Select(v => v ?? "").ToList(), r.Differs)).ToList());
        }
        catch (Exception) { return "{{CatalogCompareScreens.FailedText}}"; }
    }


""");
        }
        if (o.Page)
        {
            text.Append(CatalogPageWriter.Core(s, contextType));
            text.Append($$"""
    /// <summary> The page of one product as lines of text: the category path, the fields, the detail, the documents and the attributes. </summary>
    public async Task<string> PageTextAsync(string key, decimal quantity = 1)
    {
        try
        {
            var view = await PageCoreAsync({{context}}, {{KeyParse(key, "key")}});
            if (view is null)
                return "{{CatalogPageScreens.FailedText}}";
            var p = view.Product;
            var lines = new List<string>();
            if (view.Trail.Count > 0)
                lines.Add(string.Join(" / ", view.Trail.Select(t => t.Name)));
            lines.Add(p.Title ?? "");
            foreach (var (label, value) in new[] { ("{{CatalogPageScreens.ManufacturerLabel}}", p.Maker), ("{{CatalogPageScreens.CodeLabel}}", p.Code), ("{{CatalogPageScreens.UpcLabel}}", p.Upc) })
                if (!string.IsNullOrEmpty(value))
                    lines.Add(label + ": " + value);
            if (!string.IsNullOrEmpty(p.Detail))
                lines.Add(p.Detail);
            if (view.Documents.Count > 0)
            {
                lines.Add("{{CatalogViewReact.DocumentsHeading}}");
                lines.AddRange(view.Documents.Select(d => "  " + string.Join(": ", new[] { d.Kind, d.Name }.Where(v => !string.IsNullOrEmpty(v))) + (string.IsNullOrEmpty(d.Url) ? "" : " (" + d.Url + ")")));
            }
            if (view.Attributes.Count > 0)
            {
                lines.Add("{{CatalogPageScreens.SpecificationsLabel}}");
                lines.AddRange(view.Attributes.Select(a => "  " + a.Name + ": " + string.Join(", ", a.Values)));
            }
{{WinUI3PriceLines(o, context, key)}}            return string.Join("\n", lines);
        }
        catch (Exception) { return "{{CatalogPageScreens.FailedText}}"; }
    }


""");
        }
        if (o.Suggest)
        {
            text.Append(Suggest.SuggestWriter.Core(s.Suggest!, contextType));
            text.Append($$"""
    /// <summary> The lines of the suggest box for the typed text: products, categories and manufacturers. </summary>
    public async Task<List<string>> SuggestAsync(string term)
    {
        string typed = term.Trim().ToLower();
        _suggestQueries.Clear();
        if (typed.Length == 0)
            return [];
        try
        {
            var (products, categories, manufacturers) = await SuggestCoreAsync({{context}}, typed, {{Suggest.SuggestWords.DefaultLimit}});
            var lines = new List<string>();
            void Add(string shown, string query)
            {
                if (_suggestQueries.TryAdd(shown, query))
                    lines.Add(shown);
            }
            foreach (var p in products)
                Add(string.Join(" - ", new[] { p.Code, p.Title }.Where(v => !string.IsNullOrEmpty(v))), p.Code ?? p.Title ?? "");
            foreach (var c in categories)
                Add($"{c.Name} ({{CategoryWord}})", c.Name ?? "");
            foreach (var m in manufacturers)
                Add($"{m} ({{ManufacturerWord}})", m);
            return lines;
        }
        catch (Exception) { return []; }
    }


""");
        }
        return members + text;
    }

    /// <summary> The members of the Uno list's view model that the options add, and the changes in the ones of <see cref="CatalogScreens.UnoMembers"/>. </summary>
    public static string Uno(string members, CatalogDesktopOptions o)
    {
        members = Flat(members);
        string category = o.List is { Categories: true } ? ", CatalogCategory" : "";
        if (o.List is not null)
        {
            members = Once(members, "Client.CatalogNarrowAsync((CatalogQuery ?? \"\").Trim(), CatalogFilters, PageNumber, RangeTexts(), PageSize)", $"Client.CatalogNarrowAsync((CatalogQuery ?? \"\").Trim(), CatalogFilters, PageNumber, RangeTexts(), PageSize, CatalogSort{category})");
            members = Once(members, "Client.CatalogFacetsAsync(query, CatalogFilters, RangeTexts())", $"Client.CatalogFacetsAsync(query, CatalogFilters, RangeTexts(), CatalogAll, CatalogSearch{category})");
            members = Once(members, "Client.CatalogNarrowAsync(query, CatalogFilters, 1, RangeTexts())", $"Client.CatalogNarrowAsync(query, CatalogFilters, 1, RangeTexts(), null, CatalogSort{category})");
        }
        if (o.Matches)
            members = Once(members, "            int total = rows.GetProperty(\"total\").GetInt32();", "            CatalogMatches = rows.GetProperty(\"items\").EnumerateArray().Select(i => (i.GetProperty(\"id\").ToString(), string.Join(\" - \", new[] { i.GetProperty(\"code\"), i.GetProperty(\"title\") }.Where(p => p.ValueKind == System.Text.Json.JsonValueKind.String).Select(p => p.GetString()!)))).ToList();\n            int total = rows.GetProperty(\"total\").GetInt32();");
        var text = new System.Text.StringBuilder();
        if (o.List is { Categories: true })
            text.Append("""
    public async Task LoadCategoriesAsync(string? parent)
    {
        try
        {
            var answer = await Client.CatalogCategoriesAsync(parent);
            CatalogTrail = answer.GetProperty("trail").EnumerateArray().Select(t => new CategoryChoice(t.GetProperty("id").ToString(), t.GetProperty("name").GetString() ?? "", 0)).ToList();
            CatalogChips = answer.GetProperty("children").EnumerateArray().Select(c => new CategoryChoice(c.GetProperty("id").ToString(), c.GetProperty("name").GetString() ?? "", c.GetProperty("count").GetInt32())).ToList();
        }
        catch (Exception) { CatalogTrail = []; CatalogChips = []; }
    }


""");
        if (o.Page)
            text.Append($$"""
    /// <summary> The page of one product as lines of text: the category path, the fields, the detail, the documents and the attributes. </summary>
    public async Task<string> PageTextAsync(string key, decimal quantity = 1)
    {
        try
        {
            var answer = await Client.CatalogPageAsync(key);
            var product = answer.GetProperty("product");
            string Field(System.Text.Json.JsonElement from, string name) => from.TryGetProperty(name, out var value) && value.ValueKind == System.Text.Json.JsonValueKind.String ? value.GetString() ?? "" : "";
            var lines = new List<string>();
            var trail = answer.GetProperty("trail").EnumerateArray().Select(t => Field(t, "name")).ToList();
            if (trail.Count > 0)
                lines.Add(string.Join(" / ", trail));
            lines.Add(Field(product, "title"));
            foreach (var (label, name) in new[] { ("{{CatalogPageScreens.ManufacturerLabel}}", "maker"), ("{{CatalogPageScreens.CodeLabel}}", "code"), ("{{CatalogPageScreens.UpcLabel}}", "upc") })
                if (Field(product, name).Length > 0)
                    lines.Add(label + ": " + Field(product, name));
            if (Field(product, "detail").Length > 0)
                lines.Add(Field(product, "detail"));
            var documents = answer.GetProperty("documents").EnumerateArray().ToList();
            if (documents.Count > 0)
            {
                lines.Add("{{CatalogViewReact.DocumentsHeading}}");
                lines.AddRange(documents.Select(d => "  " + string.Join(": ", new[] { Field(d, "kind"), Field(d, "name") }.Where(v => v.Length > 0)) + (Field(d, "url").Length == 0 ? "" : " (" + Field(d, "url") + ")")));
            }
            var attributes = answer.GetProperty("attributes").EnumerateArray().ToList();
            if (attributes.Count > 0)
            {
                lines.Add("{{CatalogPageScreens.SpecificationsLabel}}");
                lines.AddRange(attributes.Select(a => "  " + Field(a, "name") + ": " + string.Join(", ", a.GetProperty("values").EnumerateArray().Select(v => v.GetString()))));
            }
{{UnoPriceLines(o)}}            return string.Join("\n", lines);
        }
        catch (Exception) { return "{{CatalogPageScreens.FailedText}}"; }
    }


""");
        if (o.Compare)
            text.Append($$"""
    /// <summary> The products asked for side by side, as lines of text. </summary>
    public async Task<string> CompareAsync(List<string> keys)
    {
        if (keys.Count < {{CatalogPlan.MinCompare}} || keys.Count > {{CatalogPlan.MaxCompare}})
            return "{{CompareNeeds}}";
        try
        {
            var answer = await Client.CatalogCompareAsync(keys);
            var heads = answer.GetProperty("products").EnumerateArray().Select(p => string.Join(" - ", new[] { p.GetProperty("code"), p.GetProperty("title") }.Where(v => v.ValueKind == System.Text.Json.JsonValueKind.String).Select(v => v.GetString()!))).ToList();
            var rows = answer.GetProperty("attributes").EnumerateArray().Select(a => (a.GetProperty("name").GetString() ?? "", a.GetProperty("values").EnumerateArray().Select(v => v.ValueKind == System.Text.Json.JsonValueKind.String ? v.GetString()! : "").ToList(), a.GetProperty("differs").GetBoolean())).ToList();
            return Comparison(heads, rows);
        }
        catch (Exception) { return "{{CatalogCompareScreens.FailedText}}"; }
    }


""");
        if (o.Suggest)
            text.Append($$"""
    /// <summary> The lines of the suggest box for the typed text: products, categories and manufacturers. </summary>
    public async Task<List<string>> SuggestAsync(string term)
    {
        string typed = term.Trim();
        _suggestQueries.Clear();
        if (typed.Length == 0)
            return [];
        try
        {
            var found = await Client.SuggestAsync(typed);
            var lines = new List<string>();
            void Add(string shown, string query)
            {
                if (_suggestQueries.TryAdd(shown, query))
                    lines.Add(shown);
            }
            foreach (var p in found.GetProperty("products").EnumerateArray())
            {
                string? code = p.GetProperty("code").GetString(), title = p.GetProperty("title").GetString();
                Add(string.Join(" - ", new[] { code, title }.Where(v => !string.IsNullOrEmpty(v))), code ?? title ?? "");
            }
            foreach (var c in found.GetProperty("categories").EnumerateArray())
                Add($"{c.GetProperty("name").GetString()} ({{CategoryWord}})", c.GetProperty("name").GetString() ?? "");
            foreach (var m in found.GetProperty("manufacturers").EnumerateArray())
                Add($"{m.GetString()} ({{ManufacturerWord}})", m.GetString() ?? "");
            return lines;
        }
        catch (Exception) { return []; }
    }


""");
        return members + text;
    }
}
