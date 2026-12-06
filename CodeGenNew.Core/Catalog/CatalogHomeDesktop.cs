using CodeGenNew.Core.Api;
using CodeGenNew.Core.Cart;

namespace CodeGenNew.Core.Catalog;

/// <summary> What the home page of the desktop apps shows (<c>StorefrontHome</c>): the strips of the product table, an Add to cart button on each tile when the product table is the cart's,
/// and the quick order panel when <c>HomeQuickOrder</c> is on. The desktop apps have no menu or manufacturers page, and the product page is the Details flyout of the product list. </summary>
public sealed record DesktopHomePlan(CatalogShape Shape, CartScreenPlan? Cart)
{
    public CatalogHome Home => Shape.Home!;

    public bool HasCart => Cart is not null;

    public bool HasPanel => Cart is { HasQuickPage: true } && Home.QuickPanel;

    /// <summary> The menu of categories: a page with the two levels, and the products of the category chosen. Needs a whole-number key of the category. </summary>
    public bool HasMenu => Home.Menu && Shape.Category is { } c && c.Key.CSharpBase() == "int" && Shape.Controls;

    /// <summary> The manufacturers page: the letters, the names with their counts, and the products of the manufacturer chosen. </summary>
    public bool HasMakers => Home.Manufacturers && Shape.Maker is not null;

    /// <summary> The Details button of a tile: the product page of <c>ProductPage</c> in a dialog. </summary>
    public bool HasDetails => Shape.Page is not null;

    /// <summary> The manufacturer facet narrows the products of a manufacturer exactly; without it the name is a keyword. </summary>
    public bool MakerFacet => Shape.Controls && Shape.Maker is not null;
}

public static class CatalogHomeDesktop
{
    public const string PageName = "StorefrontHomePage";
    public const string Tag = "StorefrontHome";
    public const string ReadsName = "StorefrontHomeReads";
    public const string ServiceName = "StorefrontHomeService";
    public const string ClientName = "StorefrontHomeClient";
    public const string FailedText = "The home page could not be read.";
    public const string CategoriesPageName = "StorefrontCategoriesPage";
    public const string CategoriesTag = "StorefrontCategories";
    public const string CategoriesLabel = "Categories";
    public const string MakersPageName = "StorefrontMakersPage";
    public const string MakersTag = "StorefrontMakers";
    public const string MakersLabel = CatalogHomeView.ManufacturersLabel;
    public const string DetailsCaption = "Details";
    public const string NoDetailsText = "The product page could not be read.";
    public const string NoProductsText = "No product.";
    public const int ProductsShown = 60;

    /// <summary> The home of the first product table that has strips and a whole-number key; null when there is none. </summary>
    public static DesktopHomePlan? For(DatabaseModel database, ProjectSettings project, string stack)
    {
        if (!project.StorefrontHome)
            return null;
        var cart = CartScreens.For(database, project);
        foreach (var table in database.ScreenTables(project, stack))
            if (CatalogPlan.ForProduct(table, project, database) is { Home.Strips: true } shape && shape.Key.CSharpBase() == "int")
                return new DesktopHomePlan(shape, cart is not null && cart.ProductTable.EqualsIgnoreCase(table.TableName) ? cart : null);
        return null;
    }

    private static string Fill(string text, DesktopHomePlan plan, params (string Token, string Value)[] more) => TemplateText.FillAll(TemplateText.Blocks(text,
        ("CART", plan.HasCart), ("NOCART", !plan.HasCart), ("PANEL", plan.HasPanel), ("CAROUSEL", plan.Home.Carousel), ("NOCAROUSEL", !plan.Home.Carousel),
        ("NAMED", plan.Home.HasNamed), ("FIXED", !plan.Home.HasNamed), ("MENU", plan.HasMenu), ("MAKERS", plan.HasMakers), ("DETAILS", plan.HasDetails), ("MAKERFACET", plan.MakerFacet), ("NOMAKERFACET", !plan.MakerFacet), ("AVAILABLE", plan.Shape.Availability), ("NOAVAILABLE", !plan.Shape.Availability)), [.. more,
        ("§CARTPARAM", plan.HasCart ? ", IShoppingCart cart" : ""), ("§CARTARG", plan.HasCart ? ", _cart" : ""), ("§SHAREDUSINGS", UsingsText.TrimEnd('\n')), ("§DETAILS", DetailsCaption), ("§NODETAILS", NoDetailsText), ("§NOPRODUCTS", NoProductsText),
        ("§CATEGORIESLABEL", CategoriesLabel), ("§MAKERSLABEL", MakersLabel), ("§ALLLETTERS", CatalogHomeView.AllLetters), ("§SEARCHLABEL", CatalogHomeView.SearchLabel), ("§SHOWN", ProductsShown.ToString()), ("§HOMELABEL", CatalogHomeView.HomeLabel), ("§FAILED", FailedText), ("§NOCUSTOMER", CartScreens.NoCustomer), ("§ADDED", CartScreens.Added),
        ("§PANELLABEL", CatalogHomeView.PanelLabel), ("§PANELNUMBER", CatalogHomeView.PanelNumber), ("§PANELADD", CatalogHomeView.PanelAdd), ("§ADVANCED", CatalogHomeView.AdvancedLabel),
        ("§QUANTITY", CatalogHomeView.PanelQuantity), ("§QTITLE", CartScreens.QuickTitle), ("§ADD", CartScreens.Add), ("§PREVIOUS", CatalogHomeView.PreviousWord), ("§NEXT", CatalogHomeView.NextWord),
        ("§WINDOW", CatalogHomeView.CarouselWindow.ToString()), ("§FEATUREDLABEL", CatalogHomeView.FeaturedLabel), ("§POPULARLABEL", CatalogHomeView.PopularLabel)]);

    public static string Contract(DesktopHomePlan plan, string ns) => Fill(ContractText, plan, ("§NS", ns));

    public static string TileRow(DesktopHomePlan plan, string ns, string servicesUsing) => Fill(TileRowText, plan, ("§NS", ns), ("§USING", servicesUsing));

    public static string CategoriesPage(DesktopHomePlan plan, string ns, string servicesUsing) => Fill(CategoriesText, plan, ("§NS", ns), ("§USING", servicesUsing));

    public static string MakersPage(DesktopHomePlan plan, string ns, string servicesUsing) => Fill(MakersText, plan, ("§NS", ns), ("§USING", servicesUsing));

    public static string Page(DesktopHomePlan plan, string ns, string servicesUsing) => Fill(PageText, plan, ("§NS", ns), ("§USING", servicesUsing));

    /// <summary> The WinUI3 service and the reads it shares with the API's home routes: the strips are read from the app's context. </summary>
    public static string Reads(DesktopHomePlan plan, string ns, string contextType, string[] usings)
    {
        var shape = plan.Shape with { Home = plan.Home with { Menu = plan.HasMenu, Manufacturers = plan.HasMakers } };
        string availability = shape.Availability ? CatalogAvailability.CSharp(shape.ShowQuantity) + "\n\n" + CatalogAvailability.CSharpByKey(shape, contextType) + "\n" : "";
        string imports = string.Concat(usings.Distinct().Select(u => $"using {u};\n"));
        return Fill(ReadsText, plan, ("§NS", ns), ("§USINGS", imports), ("§CORE", CatalogHomeWriter.Core(shape, contextType).TrimEnd('\n') + "\n" + Extras(plan, shape, contextType) + (availability.Length > 0 ? "\n" + availability.TrimEnd('\n') : "")));
    }

    /// <summary> The reads the home pages add to the API's: the products of a category and of a manufacturer, the category chip the menu names, and the product page. </summary>
    private static string Extras(DesktopHomePlan plan, CatalogShape s, string contextType)
    {
        string product = s.Product.TableName, key = s.Key.CSharpName();
        string sentences = s.Availability ? "        return await WithAvailabilityAsync(context, tiles);\n" : "        return tiles;\n";
        string text = "";
        if (plan.HasMenu)
        {
            var c = s.Category!;
            string tree = c.Table.TableName, id = c.Key.CSharpName(), parent = c.Parent.CSharpName(), fk = c.ProductColumn.CSharpName();
            string within = c.ProductColumn.IsNullable ? $"x.{fk} != null && within.Contains(x.{fk}.Value)" : $"within.Contains(x.{fk})";
            text += $$"""

    /// <summary> One category under another, with the number of products under it. </summary>
    public sealed record CategoryChip(int Id, string? Name, int Count);

    /// <summary> The products of a category and of every category under it. </summary>
    public static async Task<List<HomeTile>> CategoryTilesAsync({{contextType}} context, int category)
    {
        var rows = await context.Set<{{tree}}>().AsNoTracking().Select(c => new { Id = c.{{id}}, Parent = c.{{parent}} }).ToListAsync();
        var within = new HashSet<int> { category };
        for (bool grew = true; grew;)
        {
            grew = false;
            foreach (var row in rows)
                if (row.Parent is { } up && within.Contains(up) && within.Add(row.Id))
                    grew = true;
        }
        var tiles = await HomeTiles(context.Set<{{product}}>().AsNoTracking().Where(x => {{within}}).OrderBy(x => x.{{key}}).Take({{ProductsShown}})).ToListAsync();
{{sentences}}    }

""";
        }
        if (plan.HasMakers)
        {
            string maker = s.Maker!.CSharpName();
            text += $$"""

    /// <summary> The products of one manufacturer. </summary>
    public static async Task<List<HomeTile>> MakerTilesAsync({{contextType}} context, string name)
    {
        var tiles = await HomeTiles(context.Set<{{product}}>().AsNoTracking().Where(x => x.{{maker}} == name).OrderBy(x => x.{{key}}).Take({{ProductsShown}})).ToListAsync();
{{sentences}}    }

""";
        }
        if (plan.HasDetails)
            text += "\n" + CatalogPageWriter.Core(s, contextType).TrimEnd('\n') + "\n";
        return text;
    }

    public static string Service(DesktopHomePlan plan, string ns, string contextType) =>
        Fill(ServiceText, plan, ("§NS", ns), ("§CONTEXT", contextType), ("§AVAILABILITY", plan.Shape.Availability ? "t.Availability" : "null"));

    public static string Client(DesktopHomePlan plan, string ns) =>
        Fill(ClientText, plan, ("§NS", ns), ("§ROUTE", ApiRequests.Route(plan.Shape.Product)));

    private const string UsingsText = """
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
""";

    private const string TileRowText = """
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
§USING
namespace §NS;

/// <summary> One product of a strip or a list of the shop pages: its text, the Details button and the Add to cart button. </summary>
internal static class StorefrontTileRow
{
    public static StackPanel Row(params UIElement[] children)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        foreach (var child in children)
            row.Children.Add(child);
        return row;
    }

    public static Button Act(string text, Func<Task> work, string name)
    {
        var button = new Button { Content = text, VerticalAlignment = VerticalAlignment.Bottom };
        AutomationProperties.SetName(button, name);
        button.Click += async (_, _) => await work();
        return button;
    }

    public static UIElement Of(StorefrontTile tile, XamlRoot root, IStorefrontHome home§CARTPARAM)
    {
        string text = $"{tile.Code}  {tile.Title}" + (string.IsNullOrEmpty(tile.Maker) ? "" : $"  {tile.Maker}") + (tile.Availability is { } says ? $"  ({says})" : "");
        var label = new TextBlock { Text = text, Width = 520, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(label, text);
        var parts = new List<UIElement> { label };
«DETAILS
        parts.Add(Act("§DETAILS", () => ShowDetailsAsync(root, home, tile), "§DETAILS " + tile.Code));
»DETAILS
«CART
        parts.Add(Act("§ADD", () => ShoppingRows.AddProductAsync(root, cart, tile.Product), "§ADD " + tile.Code));
»CART
        return Row(parts.ToArray());
    }
«DETAILS

    private static async Task ShowDetailsAsync(XamlRoot root, IStorefrontHome home, StorefrontTile tile)
    {
        string text;
        try
        {
            text = await home.DetailsAsync(tile.Product) is { } details ? details.Describe() : "§NODETAILS";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            text = "§NODETAILS";
        }
        var body = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };
        AutomationProperties.SetName(body, text);
        await new ContentDialog { Title = tile.Title, Content = new ScrollViewer { Content = body }, CloseButtonText = "OK", XamlRoot = root }.ShowAsync();
    }
»DETAILS
}
""";

    private const string CategoriesText = """
§SHAREDUSINGS
§USING
namespace §NS;

/// <summary> The menu of categories: the top categories and the ones under them, and the products of the category chosen. </summary>
public sealed class StorefrontCategoriesPage : UserControl
{
    private readonly IStorefrontHome _home;
«CART
    private readonly IShoppingCart _cart;
»CART
    private readonly StackPanel _tree = new() { Spacing = 2 };
    private readonly TextBlock _heading = new() { Style = (Style)Application.Current.Resources["SubtitleTextBlockStyle"] };
    private readonly StackPanel _products = new() { Spacing = 4 };
    private readonly TextBlock _message = new() { TextWrapping = TextWrapping.Wrap };

    public StorefrontCategoriesPage(IStorefrontHome home§CARTPARAM)
    {
        _home = home;
«CART
        _cart = cart;
»CART
        var page = new StackPanel { Spacing = 12, Padding = new Thickness(16) };
        page.Children.Add(new TextBlock { Text = "§CATEGORIESLABEL", Style = (Style)Application.Current.Resources["TitleTextBlockStyle"] });
        AutomationProperties.SetName(_message, "Categories message");
        page.Children.Add(_message);
        page.Children.Add(_tree);
        page.Children.Add(_heading);
        page.Children.Add(_products);
        Content = new ScrollViewer { Content = page };
        Loaded += async (_, _) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        _message.Text = "";
        _tree.Children.Clear();
        try
        {
            foreach (var top in await _home.CategoriesAsync())
            {
                _tree.Children.Add(StorefrontTileRow.Act($"{top.Name} ({top.Count})", () => ChooseAsync(top.Id, top.Name), top.Name));
                foreach (var child in top.Children)
                {
                    var button = StorefrontTileRow.Act($"{child.Name} ({child.Count})", () => ChooseAsync(child.Id, child.Name), top.Name + " > " + child.Name);
                    button.Margin = new Thickness(24, 0, 0, 0);
                    _tree.Children.Add(button);
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _message.Text = "§FAILED";
        }
    }

    private async Task ChooseAsync(int category, string name)
    {
        _heading.Text = name;
        _products.Children.Clear();
        try
        {
            var tiles = await _home.CategoryProductsAsync(category);
            if (tiles.Count == 0)
                _products.Children.Add(new TextBlock { Text = "§NOPRODUCTS" });
            foreach (var tile in tiles)
                _products.Children.Add(StorefrontTileRow.Of(tile, XamlRoot, _home§CARTARG));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _message.Text = "§FAILED";
        }
    }
}
""";

    private const string MakersText = """
§SHAREDUSINGS
§USING
namespace §NS;

/// <summary> The manufacturers: a letter bar, a search of the names, the names with their counts, and the products of the manufacturer chosen. </summary>
public sealed class StorefrontMakersPage : UserControl
{
    private readonly IStorefrontHome _home;
«CART
    private readonly IShoppingCart _cart;
»CART
    private readonly StackPanel _letters = new() { Orientation = Orientation.Horizontal, Spacing = 4 };
    private readonly TextBox _search = new() { Header = "§SEARCHLABEL", Width = 240 };
    private readonly StackPanel _names = new() { Spacing = 2 };
    private readonly TextBlock _heading = new() { Style = (Style)Application.Current.Resources["SubtitleTextBlockStyle"] };
    private readonly StackPanel _products = new() { Spacing = 4 };
    private readonly TextBlock _message = new() { TextWrapping = TextWrapping.Wrap };
    private string? _letter;

    public StorefrontMakersPage(IStorefrontHome home§CARTPARAM)
    {
        _home = home;
«CART
        _cart = cart;
»CART
        var page = new StackPanel { Spacing = 12, Padding = new Thickness(16) };
        page.Children.Add(new TextBlock { Text = "§MAKERSLABEL", Style = (Style)Application.Current.Resources["TitleTextBlockStyle"] });
        AutomationProperties.SetName(_search, "§SEARCHLABEL");
        AutomationProperties.SetName(_message, "Manufacturers message");
        page.Children.Add(_message);
        page.Children.Add(_search);
        page.Children.Add(_letters);
        page.Children.Add(_names);
        page.Children.Add(_heading);
        page.Children.Add(_products);
        Content = new ScrollViewer { Content = page };
        _search.TextChanged += async (_, _) => await LoadAsync();
        Loaded += async (_, _) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        _message.Text = "";
        try
        {
            var found = await _home.MakersAsync(_search.Text.Trim(), _letter);
            _letters.Children.Clear();
            _letters.Children.Add(StorefrontTileRow.Act("§ALLLETTERS", () => PickLetterAsync(null), "§ALLLETTERS"));
            foreach (string letter in found.Letters)
                _letters.Children.Add(StorefrontTileRow.Act(letter, () => PickLetterAsync(letter), letter));
            _names.Children.Clear();
            foreach (var maker in found.Items)
                _names.Children.Add(StorefrontTileRow.Act($"{maker.Name} ({maker.Count})", () => ChooseAsync(maker.Name), maker.Name));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _message.Text = "§FAILED";
        }
    }

    private Task PickLetterAsync(string? letter)
    {
        _letter = letter;
        return LoadAsync();
    }

    private async Task ChooseAsync(string name)
    {
        _heading.Text = name;
        _products.Children.Clear();
        try
        {
            var tiles = await _home.MakerProductsAsync(name);
            if (tiles.Count == 0)
                _products.Children.Add(new TextBlock { Text = "§NOPRODUCTS" });
            foreach (var tile in tiles)
                _products.Children.Add(StorefrontTileRow.Of(tile, XamlRoot, _home§CARTARG));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _message.Text = "§FAILED";
        }
    }
}
""";

    private const string ContractText = """
using System.Collections.Generic;
using System.Threading.Tasks;

namespace §NS;

/// <summary> A product of a strip of the home page; the availability sentence is there when the shop has them. </summary>
public record StorefrontTile(int Product, string Title, string Code, string? Maker, string? Availability);

public record StorefrontStrip(string Name, List<StorefrontTile> Tiles);

«MENU
/// <summary> A category of the menu with its count and the categories directly under it. </summary>
public record StorefrontCategory(int Id, string Name, int Count, List<StorefrontCategory> Children);

»MENU
«MAKERS
public record StorefrontMaker(string Name, int Count);

public record StorefrontMakers(List<string> Letters, List<StorefrontMaker> Items);

»MAKERS
«DETAILS
public record StorefrontAttribute(string Name, List<string> Values);

public record StorefrontDocument(string Name, string? Kind, string? Url);

/// <summary> The page of a product: its fields, the categories from the top, its attributes and its documents. </summary>
public record StorefrontDetails(string Title, string? Code, string? Maker, string? Upc, string? Detail, List<string> Trail, List<StorefrontAttribute> Attributes, List<StorefrontDocument> Documents)
{
    public string Describe()
    {
        var lines = new List<string>();
        if (!string.IsNullOrEmpty(Code))
            lines.Add(Code);
        if (!string.IsNullOrEmpty(Maker))
            lines.Add(Maker);
        if (!string.IsNullOrEmpty(Upc))
            lines.Add("UPC " + Upc);
        if (Trail.Count > 0)
            lines.Add(string.Join(" > ", Trail));
        if (!string.IsNullOrEmpty(Detail))
            lines.Add(Detail);
        foreach (var attribute in Attributes)
            lines.Add(attribute.Name + ": " + string.Join(", ", attribute.Values));
        foreach (var document in Documents)
            lines.Add(document.Name + (string.IsNullOrEmpty(document.Kind) ? "" : " (" + document.Kind + ")") + (string.IsNullOrEmpty(document.Url) ? "" : " " + document.Url));
        return string.Join("\n", lines);
    }
}

»DETAILS
/// <summary> The strips of the home page: the named ones, or the featured and the popular products. </summary>
public interface IStorefrontHome
{
    Task<List<StorefrontStrip>> StripsAsync();
«MENU
    Task<List<StorefrontCategory>> CategoriesAsync();
    Task<List<StorefrontTile>> CategoryProductsAsync(int category);
»MENU
«MAKERS
    Task<StorefrontMakers> MakersAsync(string? q, string? letter);
    Task<List<StorefrontTile>> MakerProductsAsync(string name);
»MAKERS
«DETAILS
    Task<StorefrontDetails?> DetailsAsync(int product);
»DETAILS
}
""";

    private const string PageText = """
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
§USING
namespace §NS;

/// <summary> The home page of the shop: its strips, with Add to cart on each product and a few at a time when there is a carousel, and the quick order panel. </summary>
public sealed class StorefrontHomePage : UserControl
{
    private readonly IStorefrontHome _home;
«CART
    private readonly IShoppingCart _cart;
»CART
    private readonly StackPanel _strips = new() { Spacing = 12 };
    private readonly TextBlock _message = new() { TextWrapping = TextWrapping.Wrap };
    private List<StorefrontStrip> _list = [];
«CAROUSEL
    private readonly Dictionary<string, int> _starts = new();
»CAROUSEL
«PANEL
    private readonly TextBox _number = new() { Header = "§PANELNUMBER", Width = 200 };
    private readonly NumberBox _quantity = new() { Header = "§QUANTITY", Value = 1, Minimum = 0, Width = 120 };
»PANEL

    public StorefrontHomePage(IStorefrontHome home§CARTPARAM)
    {
        _home = home;
«CART
        _cart = cart;
»CART
        var page = new StackPanel { Spacing = 12, Padding = new Thickness(16) };
        page.Children.Add(new TextBlock { Text = "§HOMELABEL", Style = (Style)Application.Current.Resources["TitleTextBlockStyle"] });
        AutomationProperties.SetName(_message, "Home message");
        page.Children.Add(_message);
«PANEL
        page.Children.Add(PanelView());
»PANEL
        page.Children.Add(_strips);
        Content = new ScrollViewer { Content = page };
        Loaded += async (_, _) => await LoadAsync();
    }

    private static StackPanel Row(params UIElement[] children)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        foreach (var child in children)
            row.Children.Add(child);
        return row;
    }

    private static Button Act(string text, Func<Task> work, string name)
    {
        var button = new Button { Content = text, VerticalAlignment = VerticalAlignment.Bottom };
        AutomationProperties.SetName(button, name);
        button.Click += async (_, _) => await work();
        return button;
    }

    private async Task LoadAsync()
    {
        _message.Text = "";
        try
        {
            _list = await _home.StripsAsync();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _list = [];
            _message.Text = "§FAILED";
        }
        Show();
    }

    private void Show()
    {
        _strips.Children.Clear();
        foreach (var strip in _list.Where(s => s.Tiles.Count > 0))
        {
            var panel = new StackPanel { Spacing = 4 };
            panel.Children.Add(new TextBlock { Text = strip.Name, Style = (Style)Application.Current.Resources["SubtitleTextBlockStyle"] });
«CAROUSEL
            int start = _starts.GetValueOrDefault(strip.Name);
            var shown = strip.Tiles.Skip(start).Take(§WINDOW).ToList();
            var previous = Act("§PREVIOUS", () => { _starts[strip.Name] = Math.Max(0, start - §WINDOW); Show(); return Task.CompletedTask; }, "§PREVIOUS " + strip.Name);
            previous.IsEnabled = start > 0;
            var next = Act("§NEXT", () => { _starts[strip.Name] = start + §WINDOW; Show(); return Task.CompletedTask; }, "§NEXT " + strip.Name);
            next.IsEnabled = start + §WINDOW < strip.Tiles.Count;
            panel.Children.Add(Row(previous, next));
»CAROUSEL
«NOCAROUSEL
            var shown = strip.Tiles;
»NOCAROUSEL
            foreach (var tile in shown)
            {
                panel.Children.Add(StorefrontTileRow.Of(tile, XamlRoot, _home§CARTARG));
            }
            _strips.Children.Add(panel);
        }
    }
«PANEL

    private StackPanel PanelView()
    {
        var panel = new StackPanel { Spacing = 4 };
        panel.Children.Add(new TextBlock { Text = "§PANELLABEL", Style = (Style)Application.Current.Resources["SubtitleTextBlockStyle"] });
        AutomationProperties.SetName(_number, "§PANELNUMBER");
        AutomationProperties.SetName(_quantity, "§QUANTITY");
        panel.Children.Add(Row(_number, _quantity, Act("§PANELADD", AddLineAsync, "§PANELADD")));
        panel.Children.Add(Act("§ADVANCED", OpenQuickAsync, "§ADVANCED"));
        return panel;
    }

    private async Task AddLineAsync()
    {
        if (string.IsNullOrWhiteSpace(_number.Text))
            return;
        _message.Text = "";
        try
        {
            if (ShoppingChoice.Customer is not { } customer)
                _message.Text = "§NOCUSTOMER";
            else
            {
                var cart = await _cart.OpenAsync(customer);
                decimal quantity = double.IsNaN(_quantity.Value) ? 0 : (decimal)_quantity.Value;
                var result = await _cart.QuickOrderAsync(cart.Id, _number.Text.Trim() + "\t" + quantity.ToString(CultureInfo.InvariantCulture));
                _message.Text = result.Unmatched.Count == 0 ? "§ADDED" : string.Join("\n", result.Unmatched.Select(u => $"{u.Text}: {u.Reason}"));
                if (result.Unmatched.Count == 0)
                    _number.Text = "";
            }
        }
        catch (Exception ex)
        {
            _message.Text = ex.Message;
        }
        AutomationProperties.SetName(_message, _message.Text);
    }

    private async Task OpenQuickAsync()
    {
        try
        {
            if (ShoppingChoice.Customer is not { } customer)
            {
                _message.Text = "§NOCUSTOMER";
                return;
            }
            var cart = await _cart.OpenAsync(customer);
            var dialog = new ContentDialog { Title = "§QTITLE", Content = new QuickOrderPanel(_cart, cart, _ => { }), CloseButtonText = "OK", XamlRoot = XamlRoot };
            dialog.Resources["ContentDialogMaxWidth"] = 760d;
            await dialog.ShowAsync();
        }
        catch (Exception ex)
        {
            _message.Text = ex.Message;
        }
    }
»PANEL
}
""";

    private const string ReadsText = """
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
§USINGS
namespace §NS;

/// <summary> The reads of the home page, the same as the API's: the featured products, the popular products and the named strips. </summary>
public static class StorefrontHomeReads
{
§CORE
}
""";

    private const string ServiceText = """
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace §NS;

/// <summary> The strips of the home page, read from the app's context. </summary>
public sealed class StorefrontHomeService(§CONTEXT context) : IStorefrontHome
{
    private static StorefrontTile Tile(StorefrontHomeReads.HomeTile t) => new(Convert.ToInt32(t.Id), t.Title ?? "", t.Code ?? "", t.Maker, §AVAILABILITY);

    public async Task<List<StorefrontStrip>> StripsAsync()
    {
        var strips = new List<StorefrontStrip>();
«NAMED
        foreach (var strip in await StorefrontHomeReads.StripsCoreAsync(context))
            strips.Add(new StorefrontStrip(strip.Name, strip.Products.Select(Tile).ToList()));
»NAMED
«FIXED
        var (featured, popular, _) = await StorefrontHomeReads.FeaturedCoreAsync(context);
        strips.Add(new StorefrontStrip("§FEATUREDLABEL", featured.Select(Tile).ToList()));
        strips.Add(new StorefrontStrip("§POPULARLABEL", popular.Select(Tile).ToList()));
»FIXED
        return strips;
    }
«MENU

    public async Task<List<StorefrontCategory>> CategoriesAsync() => (await StorefrontHomeReads.MenuCoreAsync(context)).Select(m => new StorefrontCategory(Convert.ToInt32(m.Id), m.Name ?? "", m.Count,
        m.Children.Select(c => new StorefrontCategory(Convert.ToInt32(c.Id), c.Name ?? "", c.Count, [])).ToList())).ToList();

    public async Task<List<StorefrontTile>> CategoryProductsAsync(int category) => (await StorefrontHomeReads.CategoryTilesAsync(context, category)).Select(Tile).ToList();
»MENU
«MAKERS

    public async Task<StorefrontMakers> MakersAsync(string? q, string? letter)
    {
        var (letters, items) = await StorefrontHomeReads.ManufacturersCoreAsync(context, q, letter);
        return new StorefrontMakers(letters, items.Select(m => new StorefrontMaker(m.Name, m.Count)).ToList());
    }

    public async Task<List<StorefrontTile>> MakerProductsAsync(string name) => (await StorefrontHomeReads.MakerTilesAsync(context, name)).Select(Tile).ToList();
»MAKERS
«DETAILS

    public async Task<StorefrontDetails?> DetailsAsync(int product)
    {
        var view = await StorefrontHomeReads.PageCoreAsync(context, product);
        return view is null ? null : new StorefrontDetails(view.Product.Title ?? "", view.Product.Code, view.Product.Maker, view.Product.Upc, view.Product.Detail, view.Trail.Select(t => t.Name ?? "").ToList(),
            view.Attributes.Select(a => new StorefrontAttribute(a.Name, a.Values)).ToList(), view.Documents.Select(d => new StorefrontDocument(d.Name ?? "", d.Kind, d.Url)).ToList());
    }
»DETAILS
}
""";

    private const string ClientText = """
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;

namespace §NS;

/// <summary> The strips of the home page, read from the API. </summary>
public sealed class StorefrontHomeClient(HttpClient http) : IStorefrontHome
{
    private static List<StorefrontTile> Tiles(JsonElement list) => list.EnumerateArray().Select(t =>
    {
        string? Text(string field) => t.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        return new StorefrontTile(t.GetProperty("id").GetInt32(), Text("title") ?? "", Text("code") ?? "", Text("maker"), Text("availability"));
    }).ToList();

    private async Task<JsonElement> GetAsync(string address)
    {
        var response = await http.GetAsync(address);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static List<StorefrontTile> Rows(JsonElement page) => page.GetProperty("items").EnumerateArray().Select(t =>
    {
        string? Text(string field) => t.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        return new StorefrontTile(t.GetProperty("id").GetInt32(), Text("title") ?? "", Text("code") ?? "", null, Text("availability"));
    }).ToList();

    public async Task<List<StorefrontStrip>> StripsAsync()
    {
        var answer = await GetAsync("§ROUTE/featured");
        var strips = new List<StorefrontStrip>();
«NAMED
        foreach (var strip in answer.GetProperty("strips").EnumerateArray())
            strips.Add(new StorefrontStrip(strip.GetProperty("name").GetString() ?? "", Tiles(strip.GetProperty("products"))));
»NAMED
«FIXED
        strips.Add(new StorefrontStrip("§FEATUREDLABEL", Tiles(answer.GetProperty("products"))));
        strips.Add(new StorefrontStrip("§POPULARLABEL", Tiles(answer.GetProperty("popular"))));
»FIXED
        return strips;
    }
«MENU

    public async Task<List<StorefrontCategory>> CategoriesAsync()
    {
        var answer = await GetAsync("§ROUTE/categories/menu");
        return answer.GetProperty("categories").EnumerateArray().Select(c => new StorefrontCategory(c.GetProperty("id").GetInt32(), c.GetProperty("name").GetString() ?? "", c.GetProperty("count").GetInt32(),
            c.GetProperty("children").EnumerateArray().Select(k => new StorefrontCategory(k.GetProperty("id").GetInt32(), k.GetProperty("name").GetString() ?? "", k.GetProperty("count").GetInt32(), [])).ToList())).ToList();
    }

    public async Task<List<StorefrontTile>> CategoryProductsAsync(int category) => Rows(await GetAsync($"§ROUTE/narrow?category={category}&pageSize=§SHOWN"));
»MENU
«MAKERS

    public async Task<StorefrontMakers> MakersAsync(string? q, string? letter)
    {
        var answer = await GetAsync($"§ROUTE/manufacturers?q={Uri.EscapeDataString(q ?? "")}&letter={Uri.EscapeDataString(letter ?? "")}");
        return new StorefrontMakers(answer.GetProperty("letters").EnumerateArray().Select(l => l.GetString() ?? "").ToList(),
            answer.GetProperty("items").EnumerateArray().Select(m => new StorefrontMaker(m.GetProperty("name").GetString() ?? "", m.GetProperty("count").GetInt32())).ToList());
    }
«MAKERFACET

    public async Task<List<StorefrontTile>> MakerProductsAsync(string name) => Rows(await GetAsync($"§ROUTE/narrow?filter=" + Uri.EscapeDataString("Manufacturer:" + name) + "&pageSize=§SHOWN"));
»MAKERFACET
«NOMAKERFACET

    public async Task<List<StorefrontTile>> MakerProductsAsync(string name) => Rows(await GetAsync($"§ROUTE/narrow?q={Uri.EscapeDataString(name)}&pageSize=§SHOWN"));
»NOMAKERFACET
»MAKERS
«DETAILS

    public async Task<StorefrontDetails?> DetailsAsync(int product)
    {
        var response = await http.GetAsync($"§ROUTE/{product}/page");
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            return null;
        response.EnsureSuccessStatusCode();
        var view = await response.Content.ReadFromJsonAsync<JsonElement>();
        var item = view.GetProperty("product");
        string? Text(JsonElement from, string field) => from.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        return new StorefrontDetails(Text(item, "title") ?? "", Text(item, "code"), Text(item, "maker"), Text(item, "upc"), Text(item, "detail"),
            view.GetProperty("trail").EnumerateArray().Select(t => Text(t, "name") ?? "").ToList(),
            view.GetProperty("attributes").EnumerateArray().Select(a => new StorefrontAttribute(Text(a, "name") ?? "", a.GetProperty("values").EnumerateArray().Select(v => v.GetString() ?? "").ToList())).ToList(),
            view.GetProperty("documents").EnumerateArray().Select(d => new StorefrontDocument(Text(d, "name") ?? "", Text(d, "kind"), Text(d, "url"))).ToList());
    }
»DETAILS
}
""";
}
