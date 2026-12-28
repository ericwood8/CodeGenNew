using System.Text;
using CodeGenNew.Core.OrderQuantity;
using CodeGenNew.Core.Price;

namespace CodeGenNew.Core.Cart;

/// <summary> The files of the cart in the desktop apps. The page and the "add to cart" bar are the same in WinUI3 and Uno; each has its own <c>IShoppingCart</c>: the WinUI3 one reads and writes through the
/// app's context with the rules of the API, the Uno one calls the API. </summary>
public static class CartDesktopCode
{
    private static string Blocks(string source, CartScreenPlan plan)
    {
        string Block(string text, string name, bool keep)
        {
            string open = "«" + name + "\n", close = "»" + name + "\n";
            while (text.IndexOf(open, StringComparison.Ordinal) is var from and >= 0)
            {
                int to = text.IndexOf(close, from, StringComparison.Ordinal);
                string inside = text[(from + open.Length)..to];
                text = text[..from] + (keep ? inside : "") + text[(to + close.Length)..];
            }
            return text;
        }
        string text = source.Replace("\r\n", "\n");
        foreach (var (name, keep) in new[]
        {
            ("NOUNITS", !plan.HasUnits), ("UNITS", plan.HasUnits), ("ORDERS", plan.HasOrders), ("NEEDS", plan.HasNeeds), ("LISTS", plan.HasLists), ("PERSON", plan.HasPerson), ("STAFF", !plan.HasPerson),
            ("NOCHOICES", !plan.HasChoiceTypes), ("CHOICES", plan.HasChoiceTypes), ("QUICK", plan.HasQuickPage), ("NOTE", plan.HasNote), ("ACTIONS", plan.HasActions), ("SAVE", plan.HasSave),
            ("PICKS", plan.HasPicks), ("STRIPS", plan.HasPageStrips), ("ADDONE", plan.HasPicks || plan.HasPageStrips), ("CAROUSEL", plan.HasCarousel), ("NOCAROUSEL", !plan.HasCarousel),
        })
            text = Block(text, name, keep);
        return text;
    }

    private static string Fill(string text, CartScreenPlan plan, params (string Token, string Value)[] more) => TemplateText.FillAll(Blocks(CartQuickReact.Words(text), plan), [.. more,
        ("§TITLE", CartScreens.Title), ("§CUSTOMERWORD", plan.BuyerWord), ("§FIND", CartScreens.FindCustomer), ("§CHOOSE", CartScreens.Choose),
        ("§NUMBER", CartScreens.Number), ("§UNITWORD", CartScreens.Unit), ("§QUANTITY", CartScreens.Quantity), ("§ADDALL", CartScreens.AddAll), ("§ADDED", CartScreens.Added), ("§NOTALL", CartScreens.NotAll), ("§NOCUSTOMER", CartScreens.NoCustomer), ("§ADD", CartScreens.Add), ("§UPDATE", CartScreens.Update), ("§REMOVE", CartScreens.Remove),
        ("§PASTEHINT", CartScreens.PasteHint), ("§PASTEBUTTON", CartScreens.PasteButton), ("§PASTE", CartScreens.Paste), ("§NOTADDED", CartScreens.NotAdded), ("§ORDER", CartScreens.Order), ("§REORDER", CartScreens.Reorder),
        ("§LIST", CartScreens.SavedList), ("§CHECKOUT", CartScreens.Checkout), ("§TOTAL", CartScreens.Total), ("§EMPTY", CartScreens.Empty), ("§AVAILABLE", CartScreens.Available), ("§PRICE", CartScreens.UnitPrice),
        ("§NOTEWORD", CartScreens.NoteWord), ("§NOTESAVE", CartScreens.NoteSave), ("§REMOVEALL", CartScreens.RemoveAll), ("§SAVELATER", CartScreens.SaveLater),
        ("§SORTBY", CartScreens.SortBy), ("§SORTADDED", CartScreens.SortAdded), ("§SORTPRODUCT", CartScreens.SortProduct), ("§COUNTLINES", CartScreens.CountLines), ("§COUNTQUANTITY", CartScreens.CountQuantity), ("§NOTEFIELD", (plan.HasNote ? ", string? Note = null" : "") + (plan.HasAvailability ? ", string? Availability = null" : "")), ("§SHOWAVAILABLE", plan.HasAvailability ? "(line.Availability is { } says ? $\"  " + CartScreens.Available + " {says}\" : \"\")" : "(line.Available is { } on ? $\"  " + CartScreens.Available + " {on}\" : \"\")"), ("§SHOWQUICK", plan.HasAvailability ? "(line.Availability ?? \"" + CartScreens.QuickCall + "\")" : "(line.Available is { } on ? on.ToString(CultureInfo.CurrentCulture) : \"" + CartScreens.QuickCall + "\")"),
        ("§HOMEPARAM", plan.HasPageStrips ? ", IStorefrontHome home" : ""), ("§PICKSTITLE", Catalog.CatalogHomeView.PicksLabel), ("§PREVIOUS", Catalog.CatalogHomeView.PreviousWord), ("§NEXT", Catalog.CatalogHomeView.NextWord), ("§WINDOW", Catalog.CatalogHomeView.CarouselWindow.ToString()),
        ("§FEATURED", Api.ApiRequests.Route(plan.Shape.Product) + "/" + Catalog.CatalogHomeWords.FeaturedRoute),
        ("§BUYERS", plan.BuyerRoute), ("§ROUTE", plan.Route)]);

    /// <summary> The rows of the screen and the service the page and the bar call. </summary>
    public static string Contract(CartScreenPlan plan, string ns) => Fill(ContractText, plan, ("§NS", ns));

    public static string Page(CartScreenPlan plan, string ns, string servicesUsing) => Fill(PageText.Replace("§SHOWN", plan.HasActions ? "(_sort.SelectedIndex == 1 ? cart.Lines.OrderBy(l => l.Number).ThenBy(l => l.Description).ToList() : cart.Lines)" : "cart.Lines"), plan, ("§NS", ns), ("§USING", servicesUsing));

    public static string UnoService(CartScreenPlan plan, string ns, string viewNamespace) => Fill(UnoServiceText, plan, ("§NS", ns), ("§CHOICE", "ShoppingChoice"),
        ("§LISTROUTE", plan.Shape.Lists is { } lists ? Api.ApiRequests.Route(lists.List) : ""), ("§LISTBUYER", plan.Shape.Lists is { } named ? Naming.JsonNames.Camel(named.Buyer.Name) : ""));

    private const string ContractText = """
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace §NS;

«NOUNITS
public record ShoppingLine(int Product, string Number, string Description, decimal Quantity, decimal UnitPrice, decimal LineTotal, long? Available§NOTEFIELD);
»NOUNITS
«UNITS
public record ShoppingLine(int Product, string Number, string Description, decimal Quantity, decimal UnitPrice, decimal LineTotal, long? Available, string? Unit = null, decimal? UnitQuantity = null, decimal? PackPrice = null§NOTEFIELD);
»UNITS

public record ShoppingCart(int Id, int Customer, string Status, string? Currency, decimal Total, List<ShoppingLine> Lines);

«PICKS
/// <summary> A featured product of the Highlighted Picks, with the availability sentence when the shop has them. </summary>
public record ShoppingPick(int Product, string Number, string Description, string? Availability);

»PICKS

«NOCHOICES
public record ShoppingUnmatched(int Line, string Text, string Reason);
»NOCHOICES
«CHOICES
/// <summary> A product a pasted number names, for the buyer to pick when it names more than one. </summary>
public record ShoppingCandidate(int Product, string Number, string Description, string? Manufacturer);

public record ShoppingUnmatched(int Line, string Text, string Reason, List<ShoppingCandidate>? Choices = null);
»CHOICES

public record ShoppingResult(ShoppingCart Cart, List<ShoppingUnmatched> Unmatched);

public record ShoppingOrder(int Id, DateTime? PlacedOn, decimal? Total, string? Number = null);

public record ShoppingList(int Id, string Name, int Lines);

public record ShoppingChoices(List<ShoppingOrder> Orders, List<ShoppingList> Lists);
«NEEDS

public record ShoppingOption(int Id, string Name);

/// <summary> What the buyer chooses on the cart before checkout (the ship method): the chosen key and the keys to choose from. </summary>
public record ShoppingNeed(string Field, string Label, int? Value, List<ShoppingOption> Options);
»NEEDS

public record ShoppingCustomer(int Id, string Name);

/// <summary> A refusal of the cart, with the sentence the screen writes. </summary>
public class ShoppingCartException(string message) : Exception(message);

/// <summary> The customer last worked with, shared by the shopping cart page and the bar of the product list. </summary>
public static class ShoppingChoice
{
    public static int? Customer { get; set; }
    /// <summary> The quantity the bar was last given, which the button of a product row adds. </summary>
    public static decimal Quantity { get; set; } = 1;
«ACTIONS
    /// <summary> How many lines the cart last read holds, for the count in the menu. </summary>
    public static int Lines { get; private set; }
    /// <summary> Called when <see cref="Lines"/> changes; the menu entry of the cart sets it. </summary>
    public static Action? LinesChanged { get; set; }
    public static void Seen(ShoppingCart cart)
    {
        Lines = cart.Lines.Count;
        LinesChanged?.Invoke();
    }
»ACTIONS
«UNITS
    /// <summary> The unit the bar was last given, which the button of a product row adds in; empty is the base unit. </summary>
    public static string Unit { get; set; } = "";
»UNITS
}

/// <summary> What the shopping cart page does. Every call that fills the cart sets a product's quantity, so a call made twice changes nothing. </summary>
public interface IShoppingCart
{
    Task<List<ShoppingCustomer>> CustomersAsync(string search);
    Task<ShoppingCart> OpenAsync(int customer);
    Task<ShoppingCart> ViewAsync(int cart);
«NOUNITS
    Task<ShoppingCart> SetAsync(int cart, int product, decimal quantity);
»NOUNITS
«UNITS
    /// <summary> A unit the product has (its code) says the quantity is in that unit. </summary>
    Task<ShoppingCart> SetAsync(int cart, int product, decimal quantity, string? unit = null);
»UNITS
    Task<ShoppingCart> RemoveAsync(int cart, int product);
«ACTIONS
    /// <summary> Remove All empties an open cart. </summary>
    Task<ShoppingCart> RemoveAllAsync(int cart);
»ACTIONS
«SAVE
    /// <summary> Moves a line into the buyer's saved list. </summary>
    Task<ShoppingCart> SaveForLaterAsync(int cart, int product);
»SAVE
«NOTE
    /// <summary> The buyer's note on a line; an empty note clears it. </summary>
    Task<ShoppingCart> SetNoteAsync(int cart, int product, string note);
»NOTE
    Task<ShoppingResult> QuickOrderAsync(int cart, string text);
    Task<ShoppingChoices> ChoicesAsync(int customer);
«PICKS
    /// <summary> The featured products of the Highlighted Picks. </summary>
    Task<List<ShoppingPick>> PicksAsync();
»PICKS
«ORDERS
    Task<ShoppingResult> ReorderAsync(int cart, int order);
    /// <summary> Turns the cart into an order and answers its key. </summary>
    /// <summary> Places the order; answers the number the buyer knows it by. </summary>
    Task<string> CheckoutAsync(int cart);
»ORDERS
«NEEDS
    /// <summary> The choices the order needs from the buyer (the ship method), with the keys to choose from. </summary>
    Task<List<ShoppingNeed>> NeedsAsync(int cart);
    Task<List<ShoppingNeed>> SetNeedAsync(int cart, string field, int? value);
»NEEDS
«LISTS
    Task<ShoppingResult> AddListAsync(int cart, int list);
    /// <summary> The customer a saved list belongs to. </summary>
    Task<int> ListCustomerAsync(int list);
»LISTS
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

/// <summary> The buttons of the product rows and of the saved list rows; each says what happened in a dialog. </summary>
public static class ShoppingRows
{
    public static Task AddProductAsync(XamlRoot root, IShoppingCart service, int product) => RunAsync(root, async () =>
    {
        if (ShoppingChoice.Customer is not { } customer)
            return "§NOCUSTOMER";
        var cart = await service.OpenAsync(customer);
«NOUNITS
        await service.SetAsync(cart.Id, product, ShoppingChoice.Quantity);
»NOUNITS
«UNITS
        await service.SetAsync(cart.Id, product, ShoppingChoice.Quantity, ShoppingChoice.Unit.Trim().Length > 0 ? ShoppingChoice.Unit.Trim() : null);
»UNITS
«ACTIONS
        ShoppingChoice.Seen(await service.ViewAsync(cart.Id));
»ACTIONS
        return "§ADDED";
    });
«ACTIONS

    /// <summary> Keeps the line count of the cart last read in the label of its menu entry. </summary>
    public static void WatchCart(NavigationViewItem item)
    {
        string label = item.Content?.ToString() ?? "";
        void Write() => item.Content = ShoppingChoice.Lines > 0 ? $"{label} ({ShoppingChoice.Lines})" : label;
        ShoppingChoice.LinesChanged = Write;
        Write();
    }
»ACTIONS
«LISTS

    public static Task AddListAsync(XamlRoot root, IShoppingCart service, int list) => RunAsync(root, async () =>
    {
        int customer = await service.ListCustomerAsync(list);
        var cart = await service.OpenAsync(customer);
        var result = await service.AddListAsync(cart.Id, list);
        ShoppingChoice.Customer = customer;
«ACTIONS
        ShoppingChoice.Seen(result.Cart);
»ACTIONS
        return result.Unmatched.Count == 0 ? "§ADDED" : $"{result.Unmatched.Count} §NOTALL: {result.Unmatched[0].Reason}";
    });
»LISTS

    private static async Task RunAsync(XamlRoot root, Func<Task<string>> work)
    {
        string text;
        try
        {
            text = await work();
        }
        catch (Exception ex)
        {
            text = ex.Message;
        }
        await new ContentDialog { Title = "§TITLE", Content = text, CloseButtonText = "OK", XamlRoot = root }.ShowAsync();
    }
}

internal static class ShoppingControls
{
    public static T Named<T>(this T control, string name) where T : FrameworkElement
    {
        AutomationProperties.SetName(control, name);
        return control;
    }

    public static StackPanel Row(params UIElement[] children)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        foreach (var child in children)
            row.Children.Add(child);
        return row;
    }

    public static Button Action(string text, Func<Task> work, string? name = null)
    {
        var button = new Button { Content = text, VerticalAlignment = VerticalAlignment.Bottom }.Named(name ?? text);
        button.Click += async (_, _) => await work();
        return button;
    }

    public static ComboBox Choice(string header, string name) => new ComboBox { Header = header, MinWidth = 220, PlaceholderText = header }.Named(name);

    public static void Fill(ComboBox box, IEnumerable<(int Id, string Text)> rows)
    {
        box.Items.Clear();
        foreach (var (id, text) in rows)
            box.Items.Add(new ComboBoxItem { Content = text, Tag = id });
    }

    public static int? Picked(ComboBox box) => (box.SelectedItem as ComboBoxItem)?.Tag as int?;

    public static NumberBox Number(string header, string name, double value) => new NumberBox { Header = header, Value = value, Minimum = 0, Width = 120 }.Named(name);

    public static decimal Amount(NumberBox box) => double.IsNaN(box.Value) ? 0 : (decimal)box.Value;

    public static string Money(decimal value) => value.ToString("N2", CultureInfo.CurrentCulture);
}

/// <summary> The shopping cart of a customer: its lines, add by number, a pasted quick order, reorder, saved lists and check out. </summary>
public sealed class ShoppingCartPage : UserControl
{
    private readonly IShoppingCart _service;
    private readonly ComboBox _customer = ShoppingControls.Choice("§CUSTOMERWORD", "§CUSTOMERWORD");
    private readonly TextBox _search = new TextBox { Header = "§FIND", Width = 200 }.Named("§FIND");
    private readonly TextBlock _message = new TextBlock { TextWrapping = TextWrapping.Wrap }.Named("Cart message");
    private readonly StackPanel _lines = new() { Spacing = 4 };
    private readonly TextBlock _total = new TextBlock { FontWeight = Microsoft.UI.Text.FontWeights.SemiBold }.Named("§TOTAL");
    private readonly TextBox _number = new TextBox { Header = "§NUMBER", Width = 200 }.Named("§NUMBER");
    private readonly NumberBox _quantity = ShoppingControls.Number("§QUANTITY", "§QUANTITY", 1);
«UNITS
    private readonly TextBox _unit = new TextBox { Header = "§UNITWORD", Width = 90 }.Named("§UNITWORD");
»UNITS
    private readonly TextBox _paste = new TextBox { Header = "§PASTE", PlaceholderText = "§PASTEHINT", AcceptsReturn = true, Height = 130, Width = 520, HorizontalAlignment = HorizontalAlignment.Left }.Named("§PASTE");
    private readonly TextBlock _unmatched = new TextBlock { TextWrapping = TextWrapping.Wrap }.Named("§NOTADDED");
    private readonly StackPanel _body = new() { Spacing = 12, Visibility = Visibility.Collapsed };
«ORDERS
    private readonly ComboBox _order = ShoppingControls.Choice("§ORDER", "§ORDER");
»ORDERS
«NEEDS
    private readonly StackPanel _needs = new() { Spacing = 8 };
    private int? _needsFor;
    private bool _drawingNeeds;
»NEEDS
«LISTS
    private readonly ComboBox _list = ShoppingControls.Choice("§LIST", "§LIST");
»LISTS
«ACTIONS
    private readonly ComboBox _sort = ShoppingControls.Choice("§SORTBY", "§SORTBY");
    private readonly TextBlock _count = new TextBlock().Named("cart count");
»ACTIONS
    private ShoppingCart? _cart;
    private bool _filling;
«PICKS
    private readonly StackPanel _picks = new() { Spacing = 4 };
    private List<ShoppingPick> _pickList = [];
«CAROUSEL
    private int _pickStart;
»CAROUSEL
»PICKS
«STRIPS
    private readonly IStorefrontHome _home;
    private readonly StackPanel _stripPanel = new() { Spacing = 4 };
    private List<StorefrontStrip> _stripList = [];
«CAROUSEL
    private readonly Dictionary<string, int> _stripStarts = new();
»CAROUSEL
»STRIPS

    public ShoppingCartPage(IShoppingCart service§HOMEPARAM)
    {
        _service = service;
«STRIPS
        _home = home;
»STRIPS
        var page = new StackPanel { Spacing = 12, Padding = new Thickness(16) };
        page.Children.Add(new TextBlock { Text = "§TITLE", Style = (Style)Application.Current.Resources["TitleTextBlockStyle"] });
        page.Children.Add(ShoppingControls.Row(_search, _customer));
        page.Children.Add(_message);
«ACTIONS
        _sort.Items.Add(new ComboBoxItem { Content = "§SORTADDED", Tag = 0 });
        _sort.Items.Add(new ComboBoxItem { Content = "§SORTPRODUCT", Tag = 1 });
        _sort.SelectedIndex = 0;
        _sort.SelectionChanged += (_, _) =>
        {
            if (_cart is { } shown)
                Show(shown);
        };
        _body.Children.Add(_count);
        _body.Children.Add(ShoppingControls.Row(_sort, ShoppingControls.Action("§REMOVEALL", () => ActAsync(async cart => Show(await _service.RemoveAllAsync(cart.Id))))));
»ACTIONS
        _body.Children.Add(_lines);
        _body.Children.Add(_total);
«NOUNITS
        _body.Children.Add(ShoppingControls.Row(_number, _quantity, ShoppingControls.Action("§ADD", AddNumberAsync)));
»NOUNITS
«UNITS
        _body.Children.Add(ShoppingControls.Row(_number, _quantity, _unit, ShoppingControls.Action("§ADD", AddNumberAsync)));
»UNITS
        _body.Children.Add(_paste);
        _body.Children.Add(ShoppingControls.Action("§PASTEBUTTON", () => ActAsync(async cart => Filled(await _service.QuickOrderAsync(cart.Id, _paste.Text.Replace('\r', '\n'))))));
        _body.Children.Add(_unmatched);
«QUICK
        _body.Children.Add(ShoppingControls.Action("§QTITLE", OpenQuickAsync));
»QUICK
«ORDERS
        _body.Children.Add(ShoppingControls.Row(_order, ShoppingControls.Action("§REORDER", () => ShoppingControls.Picked(_order) is { } order ? ActAsync(async cart => Filled(await _service.ReorderAsync(cart.Id, order))) : Task.CompletedTask)));
»ORDERS
«LISTS
        _body.Children.Add(ShoppingControls.Row(_list, ShoppingControls.Action("§ADDALL", () => ShoppingControls.Picked(_list) is { } list ? ActAsync(async cart => Filled(await _service.AddListAsync(cart.Id, list))) : Task.CompletedTask)));
»LISTS
«NEEDS
        _body.Children.Add(_needs);
»NEEDS
«ORDERS
        _body.Children.Add(ShoppingControls.Action("§CHECKOUT", CheckoutAsync));
»ORDERS
«PICKS
        _body.Children.Add(new TextBlock { Text = "§PICKSTITLE", Style = (Style)Application.Current.Resources["SubtitleTextBlockStyle"] });
        _body.Children.Add(_picks);
»PICKS
«STRIPS
        _body.Children.Add(_stripPanel);
»STRIPS
        page.Children.Add(_body);
        Content = new ScrollViewer { Content = page };

        _search.TextChanged += async (_, _) => await FindAsync();
        _customer.SelectionChanged += async (_, _) =>
        {
            if (_filling || ShoppingControls.Picked(_customer) is not { } picked)
                return;
            ShoppingChoice.Customer = picked;
            await LoadAsync();
        };
        Loaded += async (_, _) =>
        {
            await FindAsync();
            await LoadAsync();
        };
    }

    private async Task<bool> TryAsync(Func<Task> work)
    {
        _message.Text = "";
        try
        {
            await work();
            return true;
        }
        catch (Exception ex)
        {
            _message.Text = ex.Message;
            return false;
        }
    }

    private async Task FindAsync() => await TryAsync(async () =>
    {
        var found = await _service.CustomersAsync(_search.Text.Trim());
        _filling = true;
        ShoppingControls.Fill(_customer, found.Select(c => (c.Id, c.Name)));
        _customer.SelectedItem = _customer.Items.Cast<ComboBoxItem>().FirstOrDefault(i => i.Tag is int id && id == ShoppingChoice.Customer);
        _filling = false;
    });

    private async Task LoadAsync()
    {
        _body.Visibility = Visibility.Collapsed;
        _cart = null;
        _unmatched.Text = "";
        if (ShoppingChoice.Customer is not { } customer)
            return;
        await TryAsync(async () =>
        {
            Show(await _service.OpenAsync(customer));
«PICKS
            await ShowPicksAsync();
»PICKS
«STRIPS
            await ShowStripsAsync();
»STRIPS
            var choices = await _service.ChoicesAsync(customer);
«ORDERS
            ShoppingControls.Fill(_order, choices.Orders.Select(o => (o.Id, (o.Number ?? o.Id.ToString()) + (o.PlacedOn is { } on ? " " + (on.TimeOfDay != TimeSpan.Zero ? DateTime.SpecifyKind(on, DateTimeKind.Utc).ToLocalTime() : on).ToString("d", CultureInfo.CurrentCulture) : "") + (o.Total is { } total ? " " + ShoppingControls.Money(total) : ""))));
»ORDERS
«LISTS
            ShoppingControls.Fill(_list, choices.Lists.Select(l => (l.Id, l.Name + " (" + l.Lines + ")")));
»LISTS
        });
    }

«NEEDS
    private async Task ShowNeedsAsync(int cart)
    {
        try
        {
            DrawNeeds(await _service.NeedsAsync(cart));
        }
        catch (Exception ex)
        {
            _message.Text = ex.Message;
        }
    }

    // a drop-down for each choice the order needs (the ship method); choosing one saves it on the cart
    private void DrawNeeds(List<ShoppingNeed> found)
    {
        _drawingNeeds = true;
        _needs.Children.Clear();
        foreach (var need in found)
        {
            var box = ShoppingControls.Choice(need.Label, need.Label);
            ShoppingControls.Fill(box, need.Options.Select(o => (o.Id, o.Name)));
            box.SelectedItem = box.Items.Cast<ComboBoxItem>().FirstOrDefault(i => i.Tag is int id && id == need.Value);
            box.SelectionChanged += (_, _) =>
            {
                if (!_drawingNeeds)
                    _ = ActAsync(async cart => DrawNeeds(await _service.SetNeedAsync(cart.Id, need.Field, ShoppingControls.Picked(box))));
            };
            _needs.Children.Add(box);
        }
        _drawingNeeds = false;
    }

»NEEDS
    private void Show(ShoppingCart cart)
    {
        _cart = cart;
«NEEDS
        if (_needsFor != cart.Id)
        {
            _needsFor = cart.Id;
            _ = ShowNeedsAsync(cart.Id);
        }
»NEEDS
«ACTIONS
        ShoppingChoice.Seen(cart);
»ACTIONS
        _body.Visibility = Visibility.Visible;
        _lines.Children.Clear();
        if (cart.Lines.Count == 0)
            _lines.Children.Add(new TextBlock { Text = "§EMPTY" });
«ACTIONS
        _count.Text = $"{cart.Lines.Count} §COUNTLINES, §COUNTQUANTITY {cart.Lines.Sum(l => l.Quantity).ToString(CultureInfo.CurrentCulture)}";
        AutomationProperties.SetName(_count, _count.Text);
»ACTIONS
        foreach (var line in §SHOWN)
        {
«NOUNITS
            var quantity = new NumberBox { Value = (double)line.Quantity, Minimum = 0, Width = 120 }.Named("§QUANTITY " + line.Number);
            string text = $"{line.Number}  {line.Description}  {ShoppingControls.Money(line.UnitPrice)} = {ShoppingControls.Money(line.LineTotal)}" + §SHOWAVAILABLE;
»NOUNITS
«UNITS
            var quantity = new NumberBox { Value = (double)(line.Unit is null ? line.Quantity : line.UnitQuantity ?? line.Quantity), Minimum = 0, Width = 120 }.Named("§QUANTITY " + line.Number);
            string text = $"{line.Number}  {line.Description}  {ShoppingControls.Money(line.UnitPrice)} = {ShoppingControls.Money(line.LineTotal)}" + (line.Unit is { } unit ? $"  {unit}" : "") + §SHOWAVAILABLE;
»UNITS
            _lines.Children.Add(ShoppingControls.Row(
                new TextBlock { Text = text, Width = 420, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center }.Named(text),
                quantity,
«NOUNITS
                ShoppingControls.Action("§UPDATE", () => ActAsync(async c => Show(await _service.SetAsync(c.Id, line.Product, ShoppingControls.Amount(quantity)))), "§UPDATE " + line.Number),
»NOUNITS
«UNITS
                ShoppingControls.Action("§UPDATE", () => ActAsync(async c => Show(await _service.SetAsync(c.Id, line.Product, ShoppingControls.Amount(quantity), line.Unit))), "§UPDATE " + line.Number),
»UNITS
                ShoppingControls.Action("§REMOVE", () => ActAsync(async c => Show(await _service.RemoveAsync(c.Id, line.Product))), "§REMOVE " + line.Number)));
«SAVE
            _lines.Children.Add(ShoppingControls.Row(ShoppingControls.Action("§SAVELATER", () => ActAsync(async c => Show(await _service.SaveForLaterAsync(c.Id, line.Product))), "§SAVELATER " + line.Number)));
»SAVE
«NOTE
            var note = new TextBox { Text = line.Note ?? "", Width = 260, PlaceholderText = "§NOTEWORD" }.Named("§NOTEWORD " + line.Number);
            _lines.Children.Add(ShoppingControls.Row(note, ShoppingControls.Action("§NOTESAVE", () => ActAsync(async c => Show(await _service.SetNoteAsync(c.Id, line.Product, note.Text))), "§NOTESAVE " + line.Number)));
»NOTE
        }
        _total.Text = $"§TOTAL: {ShoppingControls.Money(cart.Total)} {cart.Currency}";
        AutomationProperties.SetName(_total, _total.Text);
    }

    private void Filled(ShoppingResult result)
    {
        Show(result.Cart);
        _unmatched.Text = result.Unmatched.Count == 0 ? "" : "§NOTADDED\n" + string.Join("\n", result.Unmatched.Select(u => $"{u.Line}. {u.Text}: {u.Reason}"));
        AutomationProperties.SetName(_unmatched, _unmatched.Text);
    }

    // a refused action reads the cart again: its prices may have changed
    private async Task ActAsync(Func<ShoppingCart, Task> work)
    {
        if (_cart is not { } cart || await TryAsync(() => work(cart)))
            return;
        string refused = _message.Text;
        await TryAsync(async () => Show(await _service.ViewAsync(cart.Id)));
        _message.Text = refused;
        AutomationProperties.SetName(_message, refused);
    }

«PICKS
    private async Task ShowPicksAsync()
    {
        try
        {
            _pickList = await _service.PicksAsync();
        }
        catch (Exception ex) when (ex is ShoppingCartException or System.Net.Http.HttpRequestException)
        {
            _pickList = [];
        }
«CAROUSEL
        _pickStart = 0;
»CAROUSEL
        ShowPicks();
    }

    private void ShowPicks()
    {
        _picks.Children.Clear();
«CAROUSEL
        var shown = _pickList.Skip(_pickStart).Take(§WINDOW).ToList();
        if (_pickList.Count > 0)
        {
            var previous = ShoppingControls.Action("§PREVIOUS", () => { _pickStart = Math.Max(0, _pickStart - §WINDOW); ShowPicks(); return Task.CompletedTask; }, "§PREVIOUS §PICKSTITLE");
            previous.IsEnabled = _pickStart > 0;
            var next = ShoppingControls.Action("§NEXT", () => { _pickStart += §WINDOW; ShowPicks(); return Task.CompletedTask; }, "§NEXT §PICKSTITLE");
            next.IsEnabled = _pickStart + §WINDOW < _pickList.Count;
            _picks.Children.Add(ShoppingControls.Row(previous, next));
        }
»CAROUSEL
«NOCAROUSEL
        var shown = _pickList;
»NOCAROUSEL
        foreach (var pick in shown)
        {
            string text = $"{pick.Number}  {pick.Description}" + (pick.Availability is { } says ? $"  ({says})" : "");
            _picks.Children.Add(ShoppingControls.Row(
                new TextBlock { Text = text, Width = 420, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center }.Named(text),
                ShoppingControls.Action("§ADD", () => AddOneAsync(pick.Product), "§ADD " + pick.Number)));
        }
    }

»PICKS
«ADDONE
    // one more of a product: a line already in the cart keeps its unit
    private Task AddOneAsync(int product) => ActAsync(async c =>
    {
        var held = c.Lines.FirstOrDefault(l => l.Product == product);
«NOUNITS
        Show(await _service.SetAsync(c.Id, product, (held?.Quantity ?? 0) + 1));
»NOUNITS
«UNITS
        Show(await _service.SetAsync(c.Id, product, (held is null ? 0 : held.Unit is null ? held.Quantity : held.UnitQuantity ?? held.Quantity) + 1, held?.Unit));
»UNITS
    });

»ADDONE
«STRIPS
    private async Task ShowStripsAsync()
    {
        try
        {
            _stripList = (await _home.StripsAsync()).Where(s => s.Tiles.Count > 0).ToList();
        }
        catch (Exception ex) when (ex is ShoppingCartException or System.Net.Http.HttpRequestException)
        {
            _stripList = [];
        }
        ShowStrips();
    }

    private void ShowStrips()
    {
        _stripPanel.Children.Clear();
        foreach (var strip in _stripList)
        {
            _stripPanel.Children.Add(new TextBlock { Text = strip.Name, Style = (Style)Application.Current.Resources["SubtitleTextBlockStyle"] });
«CAROUSEL
            int start = _stripStarts.GetValueOrDefault(strip.Name);
            var shown = strip.Tiles.Skip(start).Take(§WINDOW).ToList();
            var previous = ShoppingControls.Action("§PREVIOUS", () => { _stripStarts[strip.Name] = Math.Max(0, start - §WINDOW); ShowStrips(); return Task.CompletedTask; }, "§PREVIOUS " + strip.Name);
            previous.IsEnabled = start > 0;
            var next = ShoppingControls.Action("§NEXT", () => { _stripStarts[strip.Name] = start + §WINDOW; ShowStrips(); return Task.CompletedTask; }, "§NEXT " + strip.Name);
            next.IsEnabled = start + §WINDOW < strip.Tiles.Count;
            _stripPanel.Children.Add(ShoppingControls.Row(previous, next));
»CAROUSEL
«NOCAROUSEL
            var shown = strip.Tiles;
»NOCAROUSEL
            foreach (var tile in shown)
            {
                string text = $"{tile.Code}  {tile.Title}" + (string.IsNullOrEmpty(tile.Maker) ? "" : $"  {tile.Maker}") + (tile.Availability is { } says ? $"  ({says})" : "");
                _stripPanel.Children.Add(ShoppingControls.Row(
                    new TextBlock { Text = text, Width = 420, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center }.Named(text),
                    ShoppingControls.Action("§ADD", () => AddOneAsync(tile.Product), "§ADD " + tile.Code)));
            }
        }
    }

»STRIPS
    private Task AddNumberAsync() => ActAsync(async cart =>
    {
«NOUNITS
        var result = await _service.QuickOrderAsync(cart.Id, _number.Text + "\t" + ShoppingControls.Amount(_quantity).ToString(CultureInfo.InvariantCulture));
»NOUNITS
«UNITS
        var result = await _service.QuickOrderAsync(cart.Id, _number.Text + "\t" + ShoppingControls.Amount(_quantity).ToString(CultureInfo.InvariantCulture) + (_unit.Text.Trim().Length > 0 ? " " + _unit.Text.Trim() : ""));
»UNITS
        Filled(result);
        if (result.Unmatched.Count == 0)
            _number.Text = "";
    });
«QUICK

    private async Task OpenQuickAsync()
    {
        if (_cart is not { } cart)
            return;
        var dialog = new ContentDialog { Title = "§QTITLE", Content = new QuickOrderPanel(_service, cart, Show), CloseButtonText = "OK", XamlRoot = XamlRoot };
        dialog.Resources["ContentDialogMaxWidth"] = 760d;
        await dialog.ShowAsync();
    }
»QUICK
«ORDERS

    private Task CheckoutAsync() => ActAsync(async cart =>
    {
        string order = await _service.CheckoutAsync(cart.Id);
        await LoadAsync();
        _message.Text = $"Order {order} was placed.";
        AutomationProperties.SetName(_message, _message.Text);
    });
»ORDERS
}

«QUICK
/// <summary> The quick order of an open cart: a list kept until Add to Cart, sent as one request; a line the cart refused stays with its reason, and a held line with the products to pick from. </summary>
public sealed class QuickOrderPanel : UserControl
{
    private sealed class QuickRow
    {
        public string Number { get; init; } = "";
        public string Quantity { get; set; } = "";
        public string? Reason { get; set; }
        public List<ShoppingCandidate>? Choices { get; set; }
    }

    // the list lasts as long as the app is open, also when the dialog is closed and opened again
    private static List<QuickRow> _rows = [];

    private readonly IShoppingCart _service;
    private readonly Action<ShoppingCart> _shown;
    private ShoppingCart _cart;
    private readonly TextBox _number = new TextBox { Header = "§NUMBER", Width = 200 }.Named("§NUMBER");
    private readonly NumberBox _quantity = ShoppingControls.Number("§QUANTITY", "§QUANTITY", 1);
    private readonly TextBox _bulk = new TextBox { Header = "§QBULK", PlaceholderText = "§PASTEHINT", AcceptsReturn = true, Height = 110, Width = 520, HorizontalAlignment = HorizontalAlignment.Left }.Named("§QBULK");
    private readonly TextBlock _summary = new TextBlock { FontWeight = Microsoft.UI.Text.FontWeights.SemiBold }.Named("§QSUMMARY");
    private readonly TextBlock _message = new TextBlock { TextWrapping = TextWrapping.Wrap }.Named("Quick order message");
    private readonly StackPanel _list = new() { Spacing = 8 };
    private readonly StackPanel _added = new() { Spacing = 2 };

    public QuickOrderPanel(IShoppingCart service, ShoppingCart cart, Action<ShoppingCart> shown)
    {
        _service = service;
        _cart = cart;
        _shown = shown;
        var page = new StackPanel { Spacing = 12, MinWidth = 600 };
        page.Children.Add(ShoppingControls.Row(_number, _quantity, ShoppingControls.Action("§QADDLINE", () =>
        {
            Append([(_number.Text.Trim(), ShoppingControls.Amount(_quantity).ToString(CultureInfo.InvariantCulture))]);
            _number.Text = "";
            return Task.CompletedTask;
        })));
        page.Children.Add(_bulk);
        page.Children.Add(ShoppingControls.Action("§PASTEBUTTON", () =>
        {
            Append(Parse(_bulk.Text.Replace('\r', '\n')));
            _bulk.Text = "";
            return Task.CompletedTask;
        }, "§QBULK add"));
        page.Children.Add(_summary);
        page.Children.Add(_message);
        page.Children.Add(_list);
        page.Children.Add(ShoppingControls.Action("§QADDTOCART", SendAsync));
        page.Children.Add(_added);
        Content = new ScrollViewer { Content = page, MaxHeight = 520 };
        Render();
    }

    /// <summary> One line each: a number, then a tab, a comma, a semicolon, a space or an x, then a quantity. A line with no quantity keeps an empty one, which the cart refuses with its reason. </summary>
    public static List<(string Number, string Quantity)> Parse(string text) =>
        text.Split('\n').Select(raw => raw.Trim()).Where(line => line.Length > 0).Select(line =>
        {
            var found = System.Text.RegularExpressions.Regex.Match(line, @"^(.*?)[\s,;]+x?\s*(\d+(?:\.\d+)?)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            return found.Success && found.Groups[1].Value.Trim().Length > 0 ? (found.Groups[1].Value.Trim(), found.Groups[2].Value) : (line, "");
        }).ToList();

    /// <summary> Forgets the list. </summary>
    public static void Clear() => _rows = [];

    private void Append(IEnumerable<(string Number, string Quantity)> found)
    {
        foreach (var (number, quantity) in found.Where(x => x.Number.Length > 0))
            _rows.Add(new QuickRow { Number = number, Quantity = quantity });
        Render();
    }

    private decimal TotalQuantity => _rows.Sum(r => decimal.TryParse(r.Quantity, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal q) ? q : 0);

    private void Summarize()
    {
        _summary.Text = $"{_rows.Count} §QSUMMARY: {TotalQuantity.ToString(CultureInfo.CurrentCulture)}";
        AutomationProperties.SetName(_summary, _summary.Text);
    }

    private void Render()
    {
        Summarize();
        _list.Children.Clear();
        foreach (var row in _rows)
        {
            var quantity = new TextBox { Text = row.Quantity, Width = 90 }.Named("§QUANTITY " + row.Number);
            quantity.TextChanged += (_, _) =>
            {
                row.Quantity = quantity.Text;
                Summarize();
            };
            var one = new StackPanel { Spacing = 4 };
            one.Children.Add(ShoppingControls.Row(
                new TextBlock { Text = row.Number, Width = 220, VerticalAlignment = VerticalAlignment.Center }.Named(row.Number), quantity,
                ShoppingControls.Action("§REMOVE", () =>
                {
                    _rows.Remove(row);
                    Render();
                    return Task.CompletedTask;
                }, "§REMOVE " + row.Number)));
            if (row.Reason is not null)
                one.Children.Add(new TextBlock { Text = row.Reason, TextWrapping = TextWrapping.Wrap }.Named(row.Number + ": " + row.Reason));
            if (row.Choices is { Count: > 0 })
            {
                one.Children.Add(new TextBlock { Text = "§QHELD" }.Named("§QHELD"));
                foreach (var candidate in row.Choices)
                {
                    string text = (candidate.Manufacturer is null ? "" : candidate.Manufacturer + " ") + candidate.Number + " " + candidate.Description;
                    one.Children.Add(ShoppingControls.Row(
                        new TextBlock { Text = text, Width = 420, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center }.Named(text),
                        ShoppingControls.Action("§QSELECT", () => SelectAsync(row, candidate.Product), "§QSELECT " + candidate.Number)));
                }
            }
            _list.Children.Add(one);
        }
    }

    private void ShowAdded(ShoppingCart cart)
    {
        _added.Children.Clear();
        if (cart.Lines.Count > 0)
            _added.Children.Add(new TextBlock { Text = "§QADDED", FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        foreach (var line in cart.Lines)
        {
            string text = $"{line.Number}  {line.Description}  {line.Quantity.ToString(CultureInfo.CurrentCulture)}  §AVAILABLE: {§SHOWQUICK}";
            _added.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap }.Named(text));
        }
    }

    private async Task TryAsync(Func<Task> work)
    {
        _message.Text = "";
        try
        {
            await work();
        }
        catch (Exception ex)
        {
            _message.Text = ex.Message;
        }
        AutomationProperties.SetName(_message, _message.Text);
    }

    // one request: the lines the cart took leave the list, the others stay with their reason and candidates
    private Task SendAsync() => TryAsync(async () =>
    {
        if (_rows.Count == 0)
            return;
        var current = _rows.ToList();
        var result = await _service.QuickOrderAsync(_cart.Id, string.Join("\n", current.Select(r => r.Number + "\t" + r.Quantity)));
        var failed = result.Unmatched.GroupBy(u => u.Line).ToDictionary(g => g.Key, g => g.First());
        _rows = current.Where((r, index) => failed.ContainsKey(index + 1)).ToList();
        foreach (var (row, index) in current.Select((r, index) => (r, index)).Where(x => failed.ContainsKey(x.index + 1)))
        {
            row.Reason = failed[index + 1].Reason;
            row.Choices = failed[index + 1].Choices;
        }
        _cart = result.Cart;
        _shown(_cart);
        ShowAdded(_cart);
        Render();
    });

    private Task SelectAsync(QuickRow row, int product) => TryAsync(async () =>
    {
        decimal.TryParse(row.Quantity, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal asked);
        _cart = await _service.SetAsync(_cart.Id, product, asked);
        _shown(_cart);
        _rows.Remove(row);
        ShowAdded(_cart);
        Render();
    });
}

»QUICK
/// <summary> Above the product list: puts an item, by its number, in a customer's open cart. </summary>
public sealed class AddToCartBar : UserControl
{
    public AddToCartBar(IShoppingCart service)
    {
        var customer = ShoppingControls.Choice("§CUSTOMERWORD", "§CUSTOMERWORD for the cart");
        var number = new TextBox { Header = "§NUMBER", Width = 180 }.Named("§NUMBER to add");
        var quantity = ShoppingControls.Number("§QUANTITY", "§QUANTITY to add", (double)ShoppingChoice.Quantity);
        quantity.ValueChanged += (_, _) => ShoppingChoice.Quantity = ShoppingControls.Amount(quantity) is > 0 and var typed ? typed : 1;
«UNITS
        var unit = new TextBox { Header = "§UNITWORD", Width = 90, Text = ShoppingChoice.Unit }.Named("§UNITWORD to add");
        unit.TextChanged += (_, _) => ShoppingChoice.Unit = unit.Text;
»UNITS
        var message = new TextBlock { VerticalAlignment = VerticalAlignment.Bottom, TextWrapping = TextWrapping.Wrap }.Named("Add to cart message");
        string? noCustomers = null;   // why none could be listed: there is nothing to choose then
        var add = ShoppingControls.Action("§ADD", async () =>
        {
            try
            {
                if (ShoppingControls.Picked(customer) is not { } picked)
                    message.Text = noCustomers ?? "§CHOOSE";
                else
                {
                    var cart = await service.OpenAsync(picked);
«NOUNITS
                    var result = await service.QuickOrderAsync(cart.Id, number.Text + "\t" + ShoppingControls.Amount(quantity).ToString(CultureInfo.InvariantCulture));
»NOUNITS
«UNITS
                    var result = await service.QuickOrderAsync(cart.Id, number.Text + "\t" + ShoppingControls.Amount(quantity).ToString(CultureInfo.InvariantCulture) + (unit.Text.Trim().Length > 0 ? " " + unit.Text.Trim() : ""));
»UNITS
                    message.Text = result.Unmatched.Count > 0 ? result.Unmatched[0].Reason : "§ADDED";
                    if (result.Unmatched.Count == 0)
                        number.Text = "";
                }
            }
            catch (Exception ex)
            {
                message.Text = ex.Message;
            }
            AutomationProperties.SetName(message, message.Text);
        });
        customer.SelectionChanged += (_, _) => ShoppingChoice.Customer = ShoppingControls.Picked(customer) ?? ShoppingChoice.Customer;
«NOUNITS
        var row = ShoppingControls.Row(customer, number, quantity, add, message);
»NOUNITS
«UNITS
        var row = ShoppingControls.Row(customer, number, quantity, unit, add, message);
»UNITS
        row.Padding = new Thickness(16, 8, 16, 0);
        Content = row;
        Loaded += async (_, _) =>
        {
            try
            {
                ShoppingControls.Fill(customer, (await service.CustomersAsync("")).Select(c => (c.Id, c.Name)));
                customer.SelectedItem = customer.Items.Cast<ComboBoxItem>().FirstOrDefault(i => i.Tag is int id && id == ShoppingChoice.Customer);
            }
            catch (Exception ex)
            {
                message.Text = noCustomers = ex.Message;   // the list page works without the bar
            }
        };
    }
}
""";

    private const string UnoServiceText = """
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;

namespace §NS;

/// <summary> The cart over the API's routes. </summary>
public class ShoppingCartClient(HttpClient http) : IShoppingCart
{
    private const string Url = "§ROUTE";
«LISTS

    public async Task<int> ListCustomerAsync(int list) =>
        (await Read<JsonElement>(http.GetAsync($"§LISTROUTE/{list}"))).GetProperty("§LISTBUYER").GetInt32();
»LISTS

    private record Placed(int Order, string? Number = null);

    private static async Task<T> Read<T>(Task<HttpResponseMessage> call)
    {
        var response = await call;
        if (!response.IsSuccessStatusCode)
        {
            string sentence = "The request failed.";
            try
            {
                using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                if (document.RootElement.TryGetProperty("detail", out var detail) && detail.GetString() is { Length: > 0 } text)
                    sentence = text;
            }
            catch (JsonException) { }
            throw new ShoppingCartException(sentence);
        }
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

«STAFF
    public Task<List<ShoppingCustomer>> CustomersAsync(string search) =>
        Read<List<ShoppingCustomer>>(http.GetAsync($"§BUYERS/lookup?take=100{(search.Length == 0 ? "" : "&search=" + Uri.EscapeDataString(search))}"));
»STAFF
«PERSON
    // a person who is a customer is offered that customer only, already chosen
    public async Task<List<ShoppingCustomer>> CustomersAsync(string search)
    {
        var own = (await Read<JsonElement>(http.GetAsync($"{Url}/mine"))).GetProperty("customer");
        if (own.ValueKind == JsonValueKind.Number)
            §CHOICE.Customer = own.GetInt32();
        string query = own.ValueKind == JsonValueKind.Number ? $"ids={own.GetInt32()}" : "take=100" + (search.Length == 0 ? "" : "&search=" + Uri.EscapeDataString(search));
        return await Read<List<ShoppingCustomer>>(http.GetAsync($"§BUYERS/lookup?{query}"));
    }
»PERSON

    public Task<ShoppingCart> OpenAsync(int customer) => Read<ShoppingCart>(http.PostAsync($"{Url}/open?customer={customer}", null));

    public Task<ShoppingCart> ViewAsync(int cart) => Read<ShoppingCart>(http.GetAsync($"{Url}/{cart}/view"));

«NOUNITS
    public Task<ShoppingCart> SetAsync(int cart, int product, decimal quantity) => Read<ShoppingCart>(http.PutAsJsonAsync($"{Url}/{cart}/products/{product}", new { quantity }));
»NOUNITS
«UNITS
    public Task<ShoppingCart> SetAsync(int cart, int product, decimal quantity, string? unit = null) => Read<ShoppingCart>(http.PutAsJsonAsync($"{Url}/{cart}/products/{product}", unit is null ? (object)new { quantity } : new { quantity, unit }));
»UNITS

    public Task<ShoppingCart> RemoveAsync(int cart, int product) => Read<ShoppingCart>(http.DeleteAsync($"{Url}/{cart}/products/{product}"));
«ACTIONS

    public Task<ShoppingCart> RemoveAllAsync(int cart) => Read<ShoppingCart>(http.DeleteAsync($"{Url}/{cart}/products"));
»ACTIONS
«SAVE

    public Task<ShoppingCart> SaveForLaterAsync(int cart, int product) => Read<ShoppingCart>(http.PostAsync($"{Url}/{cart}/products/{product}/save-for-later", null));
»SAVE
«NOTE

    public Task<ShoppingCart> SetNoteAsync(int cart, int product, string note) => Read<ShoppingCart>(http.PutAsJsonAsync($"{Url}/{cart}/products/{product}/note", new { note }));
»NOTE

    public Task<ShoppingResult> QuickOrderAsync(int cart, string text) => Read<ShoppingResult>(http.PostAsJsonAsync($"{Url}/{cart}/quick-order", new { text }));

    public Task<ShoppingChoices> ChoicesAsync(int customer) => Read<ShoppingChoices>(http.GetAsync($"{Url}/choices?customer={customer}"));
«PICKS

    public async Task<List<ShoppingPick>> PicksAsync()
    {
        var answer = await Read<JsonElement>(http.GetAsync("§FEATURED"));
        return answer.GetProperty("products").EnumerateArray().Select(t =>
        {
            string? Text(string field) => t.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
            return new ShoppingPick(t.GetProperty("id").GetInt32(), Text("code") ?? "", Text("title") ?? "", Text("availability"));
        }).ToList();
    }
»PICKS
«ORDERS

    public Task<ShoppingResult> ReorderAsync(int cart, int order) => Read<ShoppingResult>(http.PostAsync($"{Url}/{cart}/reorder?order={order}", null));

    public async Task<string> CheckoutAsync(int cart) { var placed = await Read<Placed>(http.PostAsync($"{Url}/{cart}/checkout", null)); return placed.Number ?? placed.Order.ToString(); }
»ORDERS
«NEEDS

    public Task<List<ShoppingNeed>> NeedsAsync(int cart) => Read<List<ShoppingNeed>>(http.GetAsync($"{Url}/{cart}/needs"));

    public Task<List<ShoppingNeed>> SetNeedAsync(int cart, string field, int? value) => Read<List<ShoppingNeed>>(http.PutAsJsonAsync($"{Url}/{cart}/needs", new { field, value }));
»NEEDS
«LISTS

    public Task<ShoppingResult> AddListAsync(int cart, int list) => Read<ShoppingResult>(http.PostAsync($"{Url}/{cart}/add-list?list={list}", null));
»LISTS
}
""";

    /// <summary> The WinUI3 service: the rules of the API over the app's context, one call at a time. </summary>
    public static string WinUI3Service(DatabaseModel database, ProjectSettings project, string ns, string contextType, string[] usings, string viewModelNamespace)
    {
        var s = CartPlan.For(database, project)!;
        var plan = CartScreens.For(database, project)!;
        var o = s.Orders;
        var lists = s.Lists;
        // UnitLineTables names the cart item table: a product is put in the cart in one of its units
        var units = s.Units;
        string NullableType(string type) => type.EndsWith('?') ? type : type + "?";
        string cart = s.Cart.TableName, item = s.Item.TableName, product = s.Product.TableName;
        string defaultCurrency = project.CurrencyCode ?? "USD";
        string N(ColumnModel c) => c.CSharpName();
        // the status words: text, or the key of the word in the lookup table (StatusId and StatusWord read it once)
        string StatusIs(string word) => s.StatusKey is null ? $"\"{word}\"" : $"StatusId(\"{word}\")";
        string Now(ColumnModel c) => StampTime.CSharp(c);
        string Nullable(ColumnModel c) => c.IsNullable ? $".GetValueOrDefault()" : "";
        string Text(ColumnModel? c, string row) => c is null ? "\"\"" : c.IsNullable ? $"{row}.{N(c)} ?? \"\"" : $"{row}.{N(c)}";
        string Equals(ColumnModel c, string row) => c.IsNullable ? $"({row}.{N(c)} != null && {row}.{N(c)}!.ToLower() == wanted)" : $"{row}.{N(c)}.ToLower() == wanted";
        var b = new StringBuilder();
        void L(string text = "") => b.Append(text).Append('\n');

        foreach (string u in new[] { "System", "System.Collections.Generic", "System.Linq", "System.Threading.Tasks", "Microsoft.EntityFrameworkCore", viewModelNamespace }.Concat(usings).Distinct())
            L($"using {u};");
        L();
        L($"namespace {ns};");
        L();
        L($"/// <summary> The cart over the app's own context: the rules of the API's cart routes. Generated by WinUI3_Cart. </summary>");
        L($"public class ShoppingCartService({contextType} context) : IShoppingCart");
        L("{");
        L($"    private readonly {contextType} _context = context;");
        L();
        L("    // the app's one context takes one call at a time, and keeps nothing of it");
        L("    private Task<T> InTurn<T>(Func<Task<T>> work) => ViewModelBase.InTurnAsync(async () =>");
        L("    {");
        L("        try { return await work(); }");
        L("        finally { _context.ChangeTracker.Clear(); }");
        L("    });");
        L();
        L($"    private static ShoppingCartException Refuse(string sentence) => new(sentence);");
        L();
        // what the signed-in person reaches: their owners' rows (OwnedTables) and, as a buyer (CartUserBuyerColumn), their own
        bool signsIn = Tenant.TenantPlan.HasDesktopSignIn(project);
        var person = signsIn ? s.Person : null;
        // HiddenPriceText and PriceGroupColumn: the app has no visitors, so only a person without a role of PriceViewRoles is refused; a buyer is priced by their group
        var access = PriceAccessPlan.For(database, project);
        bool refusesPrices = signsIn && access is { Hides: true } && access.Roles.Count > 0;
        string needPrices = refusesPrices ? "        await NeedPricesAsync();" : "";
        var prices_ = s.Prices;
        bool owned = signsIn && (s.Owner is not null || o?.Owner is not null || lists?.Owner is not null || s.ProductOwner is not null || prices_ is { Owner: not null } or { ListOwner: not null }
            || s.OwnerThrough is not null || o?.Through is not null || lists?.Through is not null || s.ProductThrough is not null);
        if (owned)
        {
            L("    // the owners the signed-in person may see: every one for the administrator, else their own");
            L($"    private static int[]? Visible() => DesktopSession.HasRole([{CSharpText.Quote(project.AuthAdminRole)}]) ? null : DesktopSession.User?.OwnerId is {{ }} own ? [own] : [];");
            L();
        }
        // a table's rows as the person may see them
        string Rows(string table, ColumnModel? owner, string name, CartThrough? via = null)
        {
            if (!owned || owner is null && via is null)
                return $"_context.Set<{table}>()";
            L($"    private IQueryable<{table}> {name}()");
            L("    {");
            L("        var visible = Visible();");
            L(owner is not null ? $"        return _context.Set<{table}>().Where(x => visible == null || visible.Contains(x.{N(owner)}));"
                : $"        return _context.Set<{table}>().Where(x => visible == null || _context.Set<{via!.Parent.TableName}>().Any(p => p.{N(via.Key)} == x.{N(via.Link)} && visible.Contains(p.{N(via.Owner)})));");
            L("    }");
            L();
            return name + "()";
        }
        string carts = Rows(cart, s.Owner, "Carts", s.OwnerThrough);
        string products = Rows(product, s.ProductOwner, "Products", s.ProductThrough);
        string orders = o is null ? "" : Rows(o.Table.TableName, o.Owner, "Orders", o.Through);
        string savedLists = lists is null ? "" : Rows(lists.List.TableName, lists.Owner, "SavedLists", lists.Through);
        string ownBuyers = s.OwnerThrough is null ? "" : Rows(s.BuyerTable.TableName, s.OwnerThrough.Owner, "OwnedBuyers");
        if (person is not null)
        {
            L("    // the customer the signed-in person is; null for a person who may act for any customer");
            L("    private async Task<int?> MineAsync()");
            L("    {");
            L("        string name = DesktopSession.User?.Name ?? \"\";");
            L($"        return await _context.Set<{person.Table.TableName}>().AsNoTracking().Where(x => x.{N(person.Name)} == name).Select(x => (int?)x.{N(person.Buyer)}).FirstOrDefaultAsync();");
            L("    }");
            L();
            L("    private async Task OnlyMineAsync(int customer)");
            L("    {");
            L($"        if (await MineAsync() is {{ }} mine && customer != mine)\n            throw Refuse(\"{CartWords.NoBuyer}\");");
            L("    }");
            L();
        }
        if (refusesPrices)
        {
            L("    // HiddenPriceText: a buyer sees their own prices, anyone else needs a role of PriceViewRoles");
            L(person is null ? "    private static Task NeedPricesAsync()" : "    private async Task NeedPricesAsync()");
            L("    {");
            // with tenants the context shows only the one signed in to, so a buyer of another tenant is none here
            string noBuyer = person is null ? "" : access!.InTenant is { } rows ? $" && !(await MineAsync() is {{ }} mine && await _context.Set<{rows.Table.TableName}>().AnyAsync(x => x.{N(rows.Key)} == mine))" : " && await MineAsync() is null";
            L($"        if (!DesktopSession.HasRole([{WriteRolePlan.Literal(access!.Roles)}]){noBuyer})");
            L($"            throw Refuse({CSharpText.Quote(access.HiddenText!)});");
            if (person is null)
                L("        return Task.CompletedTask;");
            L("    }");
            L();
        }
        string buyerName = s.BuyerName is null ? $"x.{N(s.BuyerKey)}.ToString()" : Text(s.BuyerName, "x");
        L("    public Task<List<ShoppingCustomer>> CustomersAsync(string search) => InTurn(async () =>");
        L("    {");
        L($"        var query = _context.Set<{s.BuyerTable.TableName}>().AsNoTracking();");
        if (s.Settles)
            L("        await SettleAsync();");
        if (person is not null)
        {
            L("        // a person who is a customer is offered that customer only, already chosen");
            L("        if (await MineAsync() is { } mine)");
            L("        {");
            L($"            query = query.Where(x => x.{N(s.BuyerKey)} == mine);");
            L("            ShoppingChoice.Customer = mine;");
            L("        }");
        }
        if (s.BuyerName is not null)
        {
            L("        if (search.Length > 0)");
            L($"            query = query.Where(x => x.{N(s.BuyerName)} != null && x.{N(s.BuyerName)}!.Contains(search));");
        }
        L($"        return await query.OrderBy(x => x.{N(s.BuyerName ?? s.BuyerKey)}).Take(100).Select(x => new ShoppingCustomer(x.{N(s.BuyerKey)}, {buyerName})).ToListAsync();");
        L("    });");
        L();
        if (s.StatusKey is { } k)
        {
            string keyType = k.Key.CSharpBase();
            L($"    private Dictionary<{keyType}, string>? _statusWords;");
            L();
            L($"    /// <summary> The status words of {cart} as the keys of {k.Lookup.TableName}, matched to its {k.Code.Name} without regard to case and read once. </summary>");
            L($"    private Dictionary<{keyType}, string> StatusWords => _statusWords ??= _context.Set<{k.Lookup.TableName}>().AsNoTracking().Select(x => new {{ Id = x.{N(k.Key)}, Code = x.{N(k.Code)} }}).ToList().ToDictionary(x => x.Id, x => (x.Code ?? \"\").Trim().ToLowerInvariant());");
            L();
            L($"    private {keyType} StatusId(string word)");
            L("    {");
            L("        foreach (var (id, text) in StatusWords)");
            L("            if (text == word)\n                return id;");
            L($"        throw new InvalidOperationException($\"The status '{{word}}' is not in {k.Lookup.TableName}: add a row whose {k.Code.Name} is {{word.ToUpperInvariant()}}.\");");
            L("    }");
            L();
            L($"    private string StatusWord({keyType} id) => StatusWords.TryGetValue(id, out var word) ? word : \"\";");
            L();
        }
        L($"    private async Task<{cart}> FindAsync(int id, bool needOpen)");
        L("    {");
        if (refusesPrices)
            L(needPrices);
        L($"        var cart = await {carts}.AsNoTracking().FirstOrDefaultAsync(x => x.{N(s.Key)} == id) ?? throw Refuse(\"{CartWords.NoCart}\");");
        if (person is not null)
            L($"        if (await MineAsync() is {{ }} mine && cart.{N(s.Buyer)} != mine)\n            throw Refuse(\"{CartWords.NoCart}\");");
        L($"        if (needOpen && {(s.StatusKey is null ? $"!string.Equals(cart.{N(s.Status)}?.Trim(), \"{CartWords.Open}\", StringComparison.OrdinalIgnoreCase)" : $"cart.{N(s.Status)} != {StatusIs(CartWords.Open)}")})");
        L($"            throw Refuse(\"{CartWords.Closed}\");");
        L("        return cart;");
        L("    }");
        L();
        L($"    private async Task TouchAsync(int id)");
        L("    {");
        if (s.Touched is { } touched)
        {
            L($"        var now = {Now(touched)};");
            L($"        await _context.Set<{cart}>().Where(x => x.{N(s.Key)} == id).ExecuteUpdateAsync(set => set.SetProperty(x => x.{N(touched)}, now));");
        }
        else
            L("        await Task.CompletedTask;");
        L("    }");
        L();

        // ---- price ----
        string currency = s.Currency is null ? $"\"{defaultCurrency}\"" : $"(cart.{N(s.Currency)} ?? \"{defaultCurrency}\")";
        L($"    private async Task<decimal?> PriceAsync({cart} cart, int product, decimal quantity)");
        L("    {");
        if (s.Prices is { } p)
        {
            L($"        string asked = {currency}.Trim().ToUpperInvariant();");
            L("        var day = DateTime.Today;");
            string noGroup = p.Group is null ? "" : $" && l.{N(p.Group)} == null";
            string limited = owned && (p.Owner is not null || p.ListOwner is not null) ? "        var seen = Visible();\n" : "";
            if (limited.Length > 0)
                L(limited.TrimEnd('\n'));
            string listOwned = owned && p.ListOwner is { } listOwner ? $" && (seen == null || seen.Contains(l.{N(listOwner)}))" : "";
            string rowOwned = owned && p.Owner is { } rowOwner ? $" && (seen == null || seen.Contains(x.{N(rowOwner)}))" : "";
            // PriceGroupColumn: the lists of the buyer's group first, then the lists with no group
            bool grouped = access?.Group is not null && p.Group is not null;
            if (grouped)
            {
                var g = access!.Group!;
                L($"        var buyerGroup = await _context.Set<{g.Table.TableName}>().AsNoTracking().Where(x => x.{N(g.Key)} == cart.{N(s.Buyer)}).Select(x => x.{N(g.Column)}).FirstOrDefaultAsync();");
                L("        string? held = string.IsNullOrWhiteSpace(buyerGroup) ? null : buyerGroup.Trim().ToUpperInvariant();");
                L("        foreach (string? wanted in held is null ? new string?[] { null } : new string?[] { held, null })");
                L("        {");
                noGroup = $" && (wanted == null ? l.{N(p.Group!)} == null : l.{N(p.Group!)} != null && l.{N(p.Group!)}!.ToUpper() == wanted)";
            }
            string pad = grouped ? "    " : "";
            L($"{pad}        var lists = _context.Set<{p.ListTable.TableName}>().AsNoTracking().Where(l => l.{N(p.Currency)}.ToUpper() == asked && l.{N(p.ValidFrom)} <= day && (l.{N(p.ValidTo)} == null || l.{N(p.ValidTo)} >= day){noGroup}{listOwned}).Select(l => l.{N(p.ListKey)});");
            L($"{pad}        var rows = await _context.Set<{p.Table.TableName}>().AsNoTracking().Where(x => x.{N(p.Item)} == product && lists.Contains(x.{N(p.List)}){rowOwned}).ToListAsync();");
            L($"{pad}        if (rows.Where(x => (decimal)x.{N(p.MinQuantity)} <= quantity).OrderByDescending(x => (decimal)x.{N(p.MinQuantity)}).ThenByDescending(x => x.{N(p.Key)}).FirstOrDefault() is {{ }} row)");
            L($"{pad}            return (decimal)row.{N(p.Price)};");
            if (grouped)
                L("        }");
        }
        L(s.Price is null ? "        return null;" : $"        return await {products}.AsNoTracking().Where(x => x.{N(s.ProductKey)} == product).Select(x => (decimal?)x.{N(s.Price)}).FirstOrDefaultAsync();");
        L("    }");
        L();

        // ---- the order rule of a line ----
        void RuleMethod(string name, TableModel table)
        {
            string check = OrderQuantityDesktop.CheckLines(project, table, "_context");
            if (check.Length == 0)
                return;
            L($"    private async Task<string?> {name}({table.TableName} entity, bool isNew)");
            L("    {");
            L("        string ErrorMessage = \"\";");
            L($"        {table.TableName}? _editing = isNew ? null : entity;");
            L("        var _ruleTask = Task.CompletedTask;");
            L("        async Task<bool> Judge()");
            L("        {");
            foreach (string line in check.TrimEnd().Split('\n'))
                L(line.Length == 0 ? "" : "    " + line);
            L("            return true;");
            L("        }");
            L("        return await Judge() ? null : ErrorMessage;");
            L("    }");
            L();
        }
        bool itemRule = OrderQuantityDesktop.CheckLines(project, s.Item, "_context").Length > 0;
        bool lineRule = o is not null && OrderQuantityDesktop.CheckLines(project, o.Line, "_context").Length > 0;
        if (itemRule)
            RuleMethod("CartRuleAsync", s.Item);
        if (lineRule)
            RuleMethod("LineRuleAsync", o!.Line);

        // ---- put ----
        if (units is not null)
        {
            L("    // the unit of a product that a code names: one of the product's own pack levels");
            L($"    private async Task<{NullableType(units.Unit.CSharpBase())}> UnitOfAsync(int product, string code)");
            L("    {");
            L("        string wanted = code.Trim().ToLower();");
            L($"        return await (from p in _context.Set<{units.Pack.Table.TableName}>().AsNoTracking()");
            L($"                      join u in _context.Set<{units.Pack.UnitTable.TableName}>().AsNoTracking() on p.{N(units.Pack.Unit)} equals u.{N(units.Pack.UnitKey)}");
            L($"                      where p.{N(units.Pack.Item)} == product && u.{N(units.Pack.UnitCode)}.ToLower() == wanted");
            L($"                      select ({NullableType(units.Unit.CSharpBase())})u.{N(units.Pack.UnitKey)}).FirstOrDefaultAsync();");
            L("    }");
            L();
        }
        L($"    private async Task<string?> PutAsync({cart} cart, int product, decimal quantity{(units is null ? "" : ", string? unit = null")})");
        L("    {");
        L($"        if (quantity <= 0)\n            return \"{CartWords.QuantityPositive}\";");
        if (s.WholeQuantities)
            L($"        if ({(units is null ? "quantity != decimal.Truncate(quantity)" : "(string.IsNullOrWhiteSpace(unit) && quantity != decimal.Truncate(quantity))")} || quantity > int.MaxValue)\n            return \"{CartWords.QuantityWhole}\";");
        L($"        if (!await {products}.AnyAsync(x => x.{N(s.ProductKey)} == product))\n            return \"{CartWords.NoProduct}\";");
        if (units is not null)
        {
            // a unit the product has gives the quantity of the base unit, which is what is priced
            string unitType = NullableType(units.Unit.CSharpBase()), enteredType = NullableType(units.Entered.CSharpBase());
            L($"        {unitType} unitId = null;");
            L("        decimal entered = quantity;");
            L("        if (!string.IsNullOrWhiteSpace(unit))");
            L("        {");
            L("            unitId = await UnitOfAsync(product, unit);");
            L("            if (unitId is null)");
            L($"                return \"{Units.UnitWords.Unknown}\";");
            L($"            var probe = new {item} {{ {N(s.ItemProduct)} = product, {N(units.Unit)} = unitId, {N(units.Entered)} = ({enteredType})entered }};");
            L($"            if (await {Units.UnitWriter.LineClass(units)}.ApplyAsync(_context, probe) is {{ }} refusedUnit)");
            L("                return refusedUnit.Detail;");
            L($"            quantity = (decimal)probe.{N(s.Quantity)};");
            L("        }");
        }
        L($"        if (await PriceAsync(cart, product, quantity) is not {{ }} price)\n            return \"{CartWords.NoPrice}\";");
        L($"        var line = await _context.Set<{item}>().FirstOrDefaultAsync(x => x.{N(s.ItemCart)} == cart.{N(s.Key)} && x.{N(s.ItemProduct)} == product);");
        L("        bool isNew = line is null;");
        L($"        line ??= new {item} {{ {N(s.ItemCart)} = cart.{N(s.Key)}, {N(s.ItemProduct)} = product{(s.Added is null ? "" : $", {N(s.Added)} = {Now(s.Added)}")} }};");
        L($"        line.{N(s.Quantity)} = ({s.Quantity.CSharpBase()})quantity;");
        if (units is not null)
        {
            L($"        line.{N(units.Unit)} = unitId;");
            L($"        line.{N(units.Entered)} = unitId is null ? null : ({NullableType(units.Entered.CSharpBase())})entered;");
        }
        L($"        line.{N(s.UnitPrice)} = ({s.UnitPrice.CSharpBase()})price;");
        if (itemRule)
            L("        if (await CartRuleAsync(line, isNew) is { } why)\n            return why;");
        L($"        if (isNew)\n            _context.Set<{item}>().Add(line);");
        L("        await _context.SaveChangesAsync();");
        L($"        await TouchAsync(cart.{N(s.Key)});");
        L("        return null;");
        L("    }");
        L();

        // ---- view ----
        L($"    private async Task<ShoppingCart> ShowAsync(int id)");
        L("    {");
        L("        _context.ChangeTracker.Clear();");
        L("        var cart = await FindAsync(id, false);");
        // a custom line has no product to show here: the web cart names it, and a checkout of it is refused on the desktop
        string productsOnly = s.Custom is null ? "" : $".Where(x => x.{N(s.ItemProduct)} != null)";
        L($"        var lines = await _context.Set<{item}>().AsNoTracking().Where(x => x.{N(s.ItemCart)} == id){productsOnly}.OrderBy(x => x.{N(s.ItemKey)}).ToListAsync();");
        L($"        var ids = lines.Select(x => x.{N(s.ItemProduct)}).ToList();");
        L($"        var products = await _context.Set<{product}>().AsNoTracking().Where(x => ids.Contains(x.{N(s.ProductKey)})).Select(x => new {{ Id = x.{N(s.ProductKey)}, Number = {Text(s.Number, "x")}, Description = {Text(s.Description, "x")} }}).ToDictionaryAsync(x => x.Id);");
        string sentenceValue = "";
        Catalog.CatalogShape? catalog = s.Availability ? Catalog.CatalogPlan.ForProduct(s.Product, project, database) : null;
        if (catalog is not null)
        {
            L($"        var sentences = (await _context.Set<{product}>().AsNoTracking().Where(x => ids.Contains(x.{N(s.ProductKey)})).Select(x => new {{ Id = x.{N(s.ProductKey)}, {Catalog.CatalogAvailability.CSharpColumns(catalog).Replace("context.Set", "_context.Set")} }}).ToListAsync()).ToDictionary(r => r.Id, r => AvailabilityText(r.Available, r.Lead, r.Minimum));");
            sentenceValue = $", sentences.GetValueOrDefault(line.{N(s.ItemProduct)}{Nullable(s.ItemProduct)})";
        }
        string available = "(long?)null";
        if (s.Stock is { } stock)
        {
            L($"        var stock = await _context.Set<{stock.Level.TableName}>().AsNoTracking().Where(x => ids.Contains(x.{N(stock.Item)})).Select(x => new {{ x.{N(stock.Item)}, x.{N(stock.OnHand)}, x.{N(stock.Reserved)} }}).ToListAsync();");
            available = stock.Place is null
                ? $"stock.Where(x => x.{N(stock.Item)} == line.{N(s.ItemProduct)}).Select(x => (long?)(x.{N(stock.OnHand)} - x.{N(stock.Reserved)})).FirstOrDefault()"
                : $"stock.Any(x => x.{N(stock.Item)} == line.{N(s.ItemProduct)}) ? stock.Where(x => x.{N(stock.Item)} == line.{N(s.ItemProduct)}).Sum(x => (long)(x.{N(stock.OnHand)} - x.{N(stock.Reserved)})) : (long?)null";
        }
        string unitValues = "";
        if (units is not null)
        {
            L($"        var unitIds = lines.Where(x => x.{N(units.Unit)} != null).Select(x => x.{N(units.Unit)}!.Value).Distinct().ToList();");
            L($"        var unitCodes = await _context.Set<{units.Pack.UnitTable.TableName}>().AsNoTracking().Where(x => unitIds.Contains(x.{N(units.Pack.UnitKey)})).Select(x => new {{ Id = x.{N(units.Pack.UnitKey)}, Code = x.{N(units.Pack.UnitCode)} }}).ToDictionaryAsync(x => x.Id, x => x.Code);");
            unitValues = $", line.{N(units.Unit)} is {{ }} unitId ? unitCodes.GetValueOrDefault(unitId) : null, (decimal?)line.{N(units.Entered)}, {(units.PerUnit is null ? "null" : $"(decimal?)line.{N(units.PerUnit)}")}";
        }
        L("        var views = lines.Select(line =>");
        L("        {");
        L($"            decimal quantity = (decimal)line.{N(s.Quantity)}, price = (decimal)line.{N(s.UnitPrice)};");
        L($"            products.TryGetValue(line.{N(s.ItemProduct)}{Nullable(s.ItemProduct)}, out var named);");
        L($"            return new ShoppingLine(line.{N(s.ItemProduct)}{Nullable(s.ItemProduct)}, named?.Number ?? \"\", named?.Description ?? \"\", quantity, price, quantity * price, {available}{unitValues}{(s.Note is null ? "" : $", line.{N(s.Note)}")}{sentenceValue});");
        L("        }).ToList();");
        L($"        return new ShoppingCart(id, cart.{N(s.Buyer)}{Nullable(s.Buyer)}, {(s.StatusKey is null ? $"(cart.{N(s.Status)} ?? \"\").Trim()" : $"StatusWord(cart.{N(s.Status)})")}, {(s.Currency is null ? "null" : $"cart.{N(s.Currency)}?.Trim()")}, views.Sum(x => x.LineTotal), views);");
        L("    }");
        L();
        if (catalog is not null)
        {
            L(Catalog.CatalogAvailability.CSharp(catalog.ShowQuantity));
            L();
        }

        L("    public Task<ShoppingCart> OpenAsync(int customer) => InTurn(async () =>");
        L("    {");
        if (refusesPrices)
            L(needPrices);
        if (person is not null)
            L("        await OnlyMineAsync(customer);");
        if (owned && s.OwnerThrough is not null)
            L($"        if (!await {ownBuyers}.AnyAsync(x => x.{N(s.BuyerKey)} == customer))\n            throw Refuse(\"{CartWords.NoBuyer}\");");
        L($"        var found = await {carts}.AsNoTracking().Where(x => x.{N(s.Buyer)} == customer && x.{N(s.Status)} == {StatusIs(CartWords.Open)}).OrderByDescending(x => x.{N(s.Key)}).FirstOrDefaultAsync();");
        L("        if (found is null)");
        L("        {");
        var set = new List<string> { $"{N(s.Buyer)} = customer", $"{N(s.Status)} = {StatusIs(CartWords.Open)}" };
        if (s.Currency is not null)
            set.Add($"{N(s.Currency)} = \"{defaultCurrency}\"");
        if (s.Created is not null)
            set.Add($"{N(s.Created)} = {Now(s.Created)}");
        if (s.Touched is not null && s.Touched != s.Created)
            set.Add($"{N(s.Touched)} = {Now(s.Touched)}");
        if (owned && s.Owner is not null)
        {
            L("            if (DesktopSession.User?.OwnerId is not { } owner)\n                throw Refuse(\"Your sign-in names no owner.\");");
            set.Add($"{N(s.Owner)} = owner");
        }
        L($"            found = new {cart} {{ {string.Join(", ", set)} }};");
        L($"            _context.Set<{cart}>().Add(found);");
        L("            await _context.SaveChangesAsync();");
        L("        }");
        L($"        return await ShowAsync(found.{N(s.Key)});");
        L("    });");
        L();
        L("    public Task<ShoppingCart> ViewAsync(int cart) => InTurn(() => ShowAsync(cart));");
        L();
        L($"    public Task<ShoppingCart> SetAsync(int cart, int product, decimal quantity{(units is null ? "" : ", string? unit = null")}) => InTurn(async () =>");
        L("    {");
        L($"        if (await PutAsync(await FindAsync(cart, true), product, quantity{(units is null ? "" : ", unit")}) is {{ }} why)");
        L("            throw Refuse(why);");
        L("        return await ShowAsync(cart);");
        L("    });");
        L();
        if (project.CartLineActions)
        {
            L("    public Task<ShoppingCart> RemoveAllAsync(int cart) => InTurn(async () =>");
            L("    {");
            L("        await FindAsync(cart, true);");
            L($"        await _context.Set<{item}>().Where(x => x.{N(s.ItemCart)} == cart).ExecuteDeleteAsync();");
            L("        await TouchAsync(cart);");
            L("        return await ShowAsync(cart);");
            L("    });");
            L();
        }
        if (project.CartSaveForLater && lists is not null)
        {
            string listName = CartCustomColumns.Limit(lists.Name) is > 0 and var nameLimit && nameLimit < CartWords.SavedListName.Length ? CartWords.SavedListName[..nameLimit] : CartWords.SavedListName;
            string listType = lists.List.TableName, listItemType = lists.Item.TableName;
            L("    public Task<ShoppingCart> SaveForLaterAsync(int cart, int product) => InTurn(async () =>");
            L("    {");
            L("        var target = await FindAsync(cart, true);");
            L($"        if (target.{N(s.Buyer)} is not {{ }} buyer)");
            L($"            throw Refuse(\"{CartWords.NeedsSignIn}\");");
            L($"        var line = await _context.Set<{item}>().FirstOrDefaultAsync(x => x.{N(s.ItemCart)} == cart && x.{N(s.ItemProduct)} == product);");
            L("        if (line is null)");
            L($"            throw Refuse(\"{CartWords.NotInCart}\");");
            L("        await using var transaction = await _context.Database.BeginTransactionAsync();");
            L($"        var list = await _context.Set<{listType}>().FirstOrDefaultAsync(x => x.{N(lists.Buyer)} == buyer && x.{N(lists.Name)} == \"{listName}\");");
            L("        if (list is null)");
            L("        {");
            L($"            list = new {listType} {{ {N(lists.Buyer)} = buyer, {N(lists.Name)} = \"{listName}\" }};");
            L($"            _context.Set<{listType}>().Add(list);");
            L("            await _context.SaveChangesAsync();");
            L("        }");
            L($"        var held = await _context.Set<{listItemType}>().FirstOrDefaultAsync(x => x.{N(lists.ItemList)} == list.{N(lists.Key)} && x.{N(lists.ItemProduct)} == product);");
            L("        if (held is null)");
            L($"            _context.Set<{listItemType}>().Add(new {listItemType} {{ {N(lists.ItemList)} = list.{N(lists.Key)}, {N(lists.ItemProduct)} = product, {N(lists.Quantity)} = ({lists.Quantity.CSharpBase()})(decimal)line.{N(s.Quantity)} }});");
            L("        else");
            L($"            held.{N(lists.Quantity)} = ({lists.Quantity.CSharpBase()})((decimal)held.{N(lists.Quantity)} + (decimal)line.{N(s.Quantity)});");
            L("        _context.Set<" + item + ">().Remove(line);");
            L("        await _context.SaveChangesAsync();");
            L("        await transaction.CommitAsync();");
            L("        await TouchAsync(cart);");
            L("        return await ShowAsync(cart);");
            L("    });");
            L();
        }
        if (s.Note is { } noteColumn)
        {
            int noteMax = CartCustomColumns.Limit(noteColumn);
            L("    private static string? CutNote(string? text)");
            L("    {");
            L("        text = text?.Trim();");
            L("        if (string.IsNullOrEmpty(text))");
            L("            return null;");
            L(noteMax > 0 ? $"        return text.Length > {noteMax} ? text[..{noteMax}].TrimEnd() : text;" : "        return text;");
            L("    }");
            L();
            L("    public Task<ShoppingCart> SetNoteAsync(int cart, int product, string note) => InTurn(async () =>");
            L("    {");
            L("        await FindAsync(cart, true);");
            L($"        var line = await _context.Set<{item}>().FirstOrDefaultAsync(x => x.{N(s.ItemCart)} == cart && x.{N(s.ItemProduct)} == product);");
            L("        if (line is null)");
            L($"            throw Refuse(\"{CartWords.NotInCart}\");");
            L($"        line.{N(noteColumn)} = CutNote(note);");
            L("        await _context.SaveChangesAsync();");
            L("        await TouchAsync(cart);");
            L("        return await ShowAsync(cart);");
            L("    });");
            L();
        }
        L("    public Task<ShoppingCart> RemoveAsync(int cart, int product) => InTurn(async () =>");
        L("    {");
        L("        await FindAsync(cart, true);");
        L($"        if (await _context.Set<{item}>().Where(x => x.{N(s.ItemCart)} == cart && x.{N(s.ItemProduct)} == product).ExecuteDeleteAsync() > 0)");
        L("            await TouchAsync(cart);");
        L("        return await ShowAsync(cart);");
        L("    });");
        L();

        // ---- numbers ----
        var main = s.Number is not null && s.MatchColumns.Contains(s.Number) ? s.Number : s.MatchColumns[0];
        var others = s.MatchColumns.Where(c => c != main).ToList();
        // a held line lists the products it may be, as the API does
        string take = project.QuickOrderChoices ? CartWords.ChoiceLimit.ToString() : "2";
        L("    private async Task<List<int>> MatchAsync(string number)");
        L("    {");
        L("        string wanted = number.Trim().ToLower();");
        L($"        var found = await {products}.AsNoTracking().Where(x => {Equals(main, "x")}).Select(x => x.{N(s.ProductKey)}).Take({take}).ToListAsync();");
        if (others.Count > 0)
            L($"        if (found.Count == 0)\n            found = await {products}.AsNoTracking().Where(x => {string.Join(" || ", others.Select(c => Equals(c, "x")))}).Select(x => x.{N(s.ProductKey)}).Take({take}).ToListAsync();");
        if (s.Numbers is { } numbers)
        {
            string searched = numbers.Type is null ? "" : $" && _context.Set<{numbers.TypeTable!.TableName}>().Any(t => t.{N(numbers.TypeKey!)} == x.{N(numbers.Type)} && t.{N(numbers.Searched!)} == true)";
            L($"        if (found.Count == 0)\n            found = await _context.Set<{numbers.Table.TableName}>().AsNoTracking().Where(x => x.{N(numbers.Value)}.ToLower() == wanted{searched} && {products}.Any(p => p.{N(s.ProductKey)} == x.{N(numbers.Link)})).Select(x => x.{N(numbers.Link)}).Distinct().Take({take}).ToListAsync();");
        }
        L("        return found;");
        L("    }");
        L();
        if (project.QuickOrderChoices)
        {
            string makerSelect = s.Makers is { } mk ? (mk.Maker.IsNullable ? $"x.{N(mk.Maker)}" : $"(string?)x.{N(mk.Maker)}") : "(string?)null";
            L("    private async Task<List<ShoppingCandidate>> HeldAsync(List<int> ids)");
            L("    {");
            L($"        var rows = await {products}.AsNoTracking().Where(x => ids.Contains(x.{N(s.ProductKey)})).OrderBy(x => x.{N(s.ProductKey)}).Select(x => new {{ Id = x.{N(s.ProductKey)}, Number = {Text(s.Number, "x")}, Description = {Text(s.Description, "x")}, Manufacturer = {makerSelect} }}).ToListAsync();");
            L("        return rows.Select(x => new ShoppingCandidate(x.Id, x.Number, x.Description, x.Manufacturer)).ToList();");
            L("    }");
            L();
        }
        L(TemplateText.FillAll(Blocks(ParseText, plan), ("§W_MIXED", CartWords.MixedUnits), ("§W_NOQUANTITY", CartWords.NoQuantity), ("§W_NOMATCH", CartWords.NoMatch), ("§W_MANY", CartWords.ManyMatches), ("§W_TOOMANY", CartWords.TooMany), ("§LIMIT", CartWords.PasteLimit.ToString()), ("§CARTTYPE", cart), ("§CARTKEY", N(s.Key)), ("§HELD", project.QuickOrderChoices ? "await HeldAsync(found)" : "null")).TrimEnd('\n'));
        L();

        // ---- choices ----
        L("    public Task<ShoppingChoices> ChoicesAsync(int customer) => InTurn(async () =>");
        L("    {");
        if (refusesPrices)
            L(needPrices);
        if (person is not null)
            L("        await OnlyMineAsync(customer);");
        if (o is not null)
        {
            string placed = o.PlacedOn is null ? "(DateTime?)null" : o.PlacedOn.CSharpBase() == "DateTime" ? $"(DateTime?)x.{N(o.PlacedOn)}" : "(DateTime?)null";
            string total = o.Total is null ? "(decimal?)null" : $"(decimal?)x.{N(o.Total)}";
            L($"        var orders = await {orders}.AsNoTracking().Where(x => x.{N(o.Buyer)} == customer).OrderByDescending(x => x.{N(o.Key)}).Take(50).Select(x => new ShoppingOrder(x.{N(o.Key)}, {placed}, {total}{(o.Number is null ? "" : $", x.{N(o.Number)}")})).ToListAsync();");
        }
        else
            L("        var orders = new List<ShoppingOrder>();");
        if (lists is not null)
            L($"        var lists = await {savedLists}.AsNoTracking().Where(x => x.{N(lists.Buyer)} == customer).OrderBy(x => x.{N(lists.Name)}).Select(x => new ShoppingList(x.{N(lists.Key)}, {Text(lists.Name, "x")}, _context.Set<{lists.Item.TableName}>().Count(i => i.{N(lists.ItemList)} == x.{N(lists.Key)}))).ToListAsync();");
        else
            L("        var lists = new List<ShoppingList>();");
        L("        return new ShoppingChoices(orders, lists);");
        L("    });");
        L();

        if (s.Picks && Catalog.CatalogPlan.ForProduct(s.Product, project, database) is { Home.FeaturedProduct: { } featured })
        {
            string flagged = featured.IsNullable ? $"x.{N(featured)} == true" : $"x.{N(featured)}";
            string columns = catalog is null ? "" : ", " + Catalog.CatalogAvailability.CSharpColumns(catalog).Replace("context.Set", "_context.Set");
            L("    public Task<List<ShoppingPick>> PicksAsync() => InTurn(async () =>");
            L("    {");
            L($"        var rows = await {products}.AsNoTracking().Where(x => {flagged}).OrderBy(x => x.{N(s.ProductKey)}).Take({Catalog.CatalogHomeWords.StripSize}).Select(x => new {{ Id = x.{N(s.ProductKey)}, Number = {Text(s.Number, "x")}, Description = {Text(s.Description, "x")}{columns} }}).ToListAsync();");
            L($"        return rows.Select(x => new ShoppingPick(x.Id, x.Number, x.Description, {(catalog is null ? "null" : "AvailabilityText(x.Available, x.Lead, x.Minimum)")})).ToList();");
            L("    });");
            L();
        }

        void CopyFrom(string method, string head, ColumnModel headKey, ColumnModel headBuyer, string missing, TableModel rows, ColumnModel link, ColumnModel productColumn, ColumnModel quantity, ColumnModel key, Units.UnitLineShape? lineUnits = null)
        {
            bool withUnits = units is not null && lineUnits is not null;
            L($"    public Task<ShoppingResult> {method}(int cart, int from) => InTurn(async () =>");
            L("    {");
            L("        var target = await FindAsync(cart, true);");
            L($"        if (!await {head}.AnyAsync(x => x.{N(headKey)} == from && x.{N(headBuyer)} == target.{N(s.Buyer)}))");
            L($"            throw Refuse(\"{missing}\");");
            L($"        var rows = await _context.Set<{rows.TableName}>().AsNoTracking().Where(x => x.{N(link)} == from).OrderBy(x => x.{N(key)}).Select(x => new {{ x.{N(productColumn)}, x.{N(quantity)}{(withUnits ? $", x.{N(lineUnits!.Unit)}, x.{N(lineUnits.Entered)}" : "")} }}).ToListAsync();");
            L($"        var ids = rows.Select(x => x.{N(productColumn)}).ToList();");
            L($"        var names = await _context.Set<{product}>().AsNoTracking().Where(x => ids.Contains(x.{N(s.ProductKey)})).Select(x => new {{ Id = x.{N(s.ProductKey)}, Number = {Text(s.Number, "x")} }}).ToDictionaryAsync(x => x.Id, x => x.Number);");
            if (withUnits)
            {
                L($"        var unitIds = rows.Where(x => x.{N(lineUnits!.Unit)} != null).Select(x => x.{N(lineUnits.Unit)}!.Value).Distinct().ToList();");
                L($"        var unitCodes = await _context.Set<{units!.Pack.UnitTable.TableName}>().AsNoTracking().Where(x => unitIds.Contains(x.{N(units.Pack.UnitKey)})).Select(x => new {{ Id = x.{N(units.Pack.UnitKey)}, Code = x.{N(units.Pack.UnitCode)} }}).ToDictionaryAsync(x => x.Id, x => x.Code);");
                L($"        var wanted = rows.Select((x, i) => (Line: i + 1, Text: names.GetValueOrDefault(x.{N(productColumn)}{Nullable(productColumn)}) ?? \"\", Product: x.{N(productColumn)}{Nullable(productColumn)}, Quantity: x.{N(lineUnits.Unit)} != null && x.{N(lineUnits.Entered)} != null ? (decimal)x.{N(lineUnits.Entered)}!.Value : (decimal)x.{N(quantity)}, Unit: x.{N(lineUnits.Unit)} is {{ }} unit ? unitCodes.GetValueOrDefault(unit) : null)).ToList();");
            }
            else
                L($"        var wanted = rows.Select((x, i) => (Line: i + 1, Text: names.GetValueOrDefault(x.{N(productColumn)}{Nullable(productColumn)}) ?? \"\", Product: x.{N(productColumn)}{Nullable(productColumn)}, Quantity: (decimal)x.{N(quantity)}{(units is null ? "" : ", Unit: (string?)null")})).ToList();");
            L("        return await PutAllAsync(target, wanted, []);");
            L("    });");
            L();
        }
        if (o is not null)
            CopyFrom("ReorderAsync", orders, o.Key, o.Buyer, CartWords.NoOrder, o.Line, o.LineOrder, o.LineProduct, o.LineQuantity, o.LineKey, o.Units);
        if (lists is not null)
        {
            CopyFrom("AddListAsync", savedLists, lists.Key, lists.Buyer, CartWords.NoList, lists.Item, lists.ItemList, lists.ItemProduct, lists.Quantity, lists.ItemKey, lists.Units);
            L($"    public Task<int> ListCustomerAsync(int list) => InTurn(async () =>");
            L("    {");
            L($"        int customer = await {savedLists}.AsNoTracking().Where(x => x.{N(lists.Key)} == list).Select(x => (int?)x.{N(lists.Buyer)}).FirstOrDefaultAsync() ?? throw Refuse(\"{CartWords.NoList}\");");
            if (person is not null)
                L("        await OnlyMineAsync(customer);");
            L("        return customer;");
            L("    });");
            L();
        }

        if (o is not null)
        {
            var header = new List<string> { $"{N(o.Buyer)} = cart.{N(s.Buyer)}{(s.Buyer.IsNullable && !o.Buyer.IsNullable ? ".GetValueOrDefault()" : "")}" };
            if (o.Status is not null)
                header.Add($"{N(o.Status)} = \"{o.PlacedStatus}\"");
            if (o.Currency is not null)
                header.Add($"{N(o.Currency)} = {currency}");
            if (o.PlacedOn is not null)
                header.Add($"{N(o.PlacedOn)} = {Now(o.PlacedOn)}");
            if (o.Total is not null)
                header.Add($"{N(o.Total)} = ({o.Total.CSharpBase()})lines.Sum(x => (decimal)x.{N(s.Quantity)} * (decimal)x.{N(s.UnitPrice)})");
            if (o.Owner is not null && s.Owner is not null)
                header.Add($"{N(o.Owner)} = cart.{N(s.Owner)}");
            var columns = new List<string>
            {
                $"{N(o.LineOrder)} = order.{N(o.Key)}", $"{N(o.LineProduct)} = line.{N(s.ItemProduct)}",
                $"{N(o.LineQuantity)} = ({o.LineQuantity.CSharpBase()})line.{N(s.Quantity)}", $"{N(o.LinePrice)} = ({o.LinePrice.CSharpBase()})line.{N(s.UnitPrice)}"
            };
            if (units is not null && o.Units is { } orderUnits)
            {
                columns.Add($"{N(orderUnits.Unit)} = ({NullableType(orderUnits.Unit.CSharpBase())})line.{N(units.Unit)}");
                columns.Add($"{N(orderUnits.Entered)} = ({NullableType(orderUnits.Entered.CSharpBase())})line.{N(units.Entered)}");
            }
            columns.AddRange(o.Copies.Select(c => $"{N(c.Target)} = source.{N(c.Source)}{(c.Source.IsNullable && !c.Target.IsNullable && c.Target.IsStringColumn ? " ?? \"\"" : "")}"));
            var snapshot = SnapshotPlan.For(o.Line, project, database);
            if (snapshot?.Total is { } lineTotal)
                columns.Add($"{N(lineTotal.Target)} = ({lineTotal.Target.CSharpBase()})((decimal)line.{N(s.Quantity)} * (decimal)line.{N(s.UnitPrice)})");
            if (s.Note is { } cartNote && s.NoteOrder is { } orderNote)
                columns.Add($"{N(orderNote)} = line.{N(cartNote)}{(orderNote.IsNullable ? "" : " ?? \"\"")}");
            if (o.Needs.Count > 0)
            {
                string Field(ColumnModel c) => char.ToLowerInvariant(c.Name[0]) + c.Name[1..];
                string Label(ColumnModel c) => System.Text.RegularExpressions.Regex.Replace(c.Name.EndsWith("Id", StringComparison.Ordinal) ? c.Name[..^2] : c.Name, "(?<=[a-z])(?=[A-Z])", " ");
                L("    private async Task<List<ShoppingNeed>> NeedViewsAsync(" + cart + " cart)");
                L("    {");
                L("        var list = new List<ShoppingNeed>();");
                foreach (var n in o.Needs)
                    L($"        list.Add(new ShoppingNeed(\"{Field(n.Column)}\", \"{Label(n.Column)}\", (int?)cart.{N(n.Column)}, await _context.Set<{n.Lookup.TableName}>().AsNoTracking().OrderBy(x => x.{N(n.Text)}).Select(x => new ShoppingOption((int)x.{N(n.Key)}, x.{N(n.Text)} ?? \"\")).ToListAsync()));");
                L("        return list;");
                L("    }");
                L();
                L("    public Task<List<ShoppingNeed>> NeedsAsync(int id) => InTurn(async () => await NeedViewsAsync(await FindAsync(id, false)));");
                L();
                L("    public Task<List<ShoppingNeed>> SetNeedAsync(int id, string field, int? value) => InTurn(async () =>");
                L("    {");
                L("        var cart = await FindAsync(id, true);");
                L("        switch (field)");
                L("        {");
                foreach (var n in o.Needs)
                {
                    string type = n.Column.CSharpBase();
                    L($"            case \"{Field(n.Column)}\":");
                    L($"                if (value is {{ }} chosen && !await _context.Set<{n.Lookup.TableName}>().AnyAsync(x => x.{N(n.Key)} == ({n.Key.CSharpBase()})chosen))");
                    L($"                    throw Refuse(\"{CartWords.NoChoice}\");");
                    L($"                await {carts}.Where(x => x.{N(s.Key)} == id).ExecuteUpdateAsync(set => set.SetProperty(x => x.{N(n.Column)}, value == null ? ({type}?)null : ({type})value.Value));");
                    L("                break;");
                }
                L("            default:");
                L($"                throw Refuse(\"{CartWords.NoChoice}\");");
                L("        }");
                L("        await TouchAsync(id);");
                L("        return await NeedViewsAsync(await FindAsync(id, false));");
                L("    });");
                L();
            }
            L("    public Task<string> CheckoutAsync(int id) => InTurn(async () =>");
            L("    {");
            L("        var cart = await FindAsync(id, true);");
            L($"        var lines = await _context.Set<{item}>().Where(x => x.{N(s.ItemCart)} == id).OrderBy(x => x.{N(s.ItemKey)}).ToListAsync();");
            L($"        if (lines.Count == 0)\n            throw Refuse(\"{CartWords.Empty}\");");
            L("        bool changed = false;");
            L("        foreach (var line in lines)");
            L("        {");
            if (owned && (s.ProductOwner is not null || s.ProductThrough is not null))
                L($"            if (!await {products}.AnyAsync(x => x.{N(s.ProductKey)} == line.{N(s.ItemProduct)}))\n                throw Refuse(\"{CartWords.NoProduct}\");");
            L($"            if (await PriceAsync(cart, line.{N(s.ItemProduct)}{Nullable(s.ItemProduct)}, (decimal)line.{N(s.Quantity)}) is not {{ }} price)\n                throw Refuse(\"{CartWords.NoPrice}\");");
            L($"            if ((decimal)line.{N(s.UnitPrice)} != price)");
            L("            {");
            L($"                line.{N(s.UnitPrice)} = ({s.UnitPrice.CSharpBase()})price;");
            L("                changed = true;");
            L("            }");
            L("        }");
            L("        if (changed)");
            L("        {");
            L("            await _context.SaveChangesAsync();");
            L("            await TouchAsync(id);");
            L($"            throw Refuse(\"{CartWords.PriceChanged}\");");
            L("        }");
            if (itemRule)
            {
                L("        foreach (var line in lines)");
                L("        {");
                L("            if (await CartRuleAsync(line, true) is { } why)\n                throw Refuse(why);");
                L("        }");
            }
            L("        await using var transaction = await _context.Database.BeginTransactionAsync();");
            L("        // the guarded update comes first, so two checkouts of one cart make one order");
            L($"        if (await _context.Set<{cart}>().Where(x => x.{N(s.Key)} == id && x.{N(s.Status)} == {StatusIs(CartWords.Open)}).ExecuteUpdateAsync(set => set.SetProperty(x => x.{N(s.Status)}, {StatusIs(CartWords.Converted)})) == 0)");
            L($"            throw Refuse(\"{CartWords.Closed}\");");
            L($"        var order = new {o.Table.TableName} {{ {string.Join(", ", header)} }};");
            L($"        _context.Set<{o.Table.TableName}>().Add(order);");
            L("        await _context.SaveChangesAsync();");
            L("        foreach (var line in lines)");
            L("        {");
            if (o.Copies.Count > 0)
                L($"            var source = await _context.Set<{product}>().AsNoTracking().FirstAsync(x => x.{N(s.ProductKey)} == line.{N(s.ItemProduct)});");
            L($"            var row = new {o.Line.TableName} {{ {string.Join(", ", columns)} }};");
            if (lineRule)
                L("            if (await LineRuleAsync(row, true) is { } why)\n                throw Refuse(why);");
            L($"            _context.Set<{o.Line.TableName}>().Add(row);");
            L("            await _context.SaveChangesAsync();");
            L("        }");
            if (s.Order is not null)
                L($"        await _context.Set<{cart}>().Where(x => x.{N(s.Key)} == id).ExecuteUpdateAsync(set => set.SetProperty(x => x.{N(s.Order)}, order.{N(o.Key)}));");
            if (s.HoldsStock)
                HoldStock();
            L("        await transaction.CommitAsync();");
            L(o.Number is null ? $"        return order.{N(o.Key)}.ToString();" : $"        return order.{N(o.Number)} ?? order.{N(o.Key)}.ToString();");
            L("    });");
        }
        if (s.Settles)
            Settle();
        L("}");
        return b.ToString();

        // the holds of an order whose status now says so are committed or released, in a context of its own so a screen's edits are left alone
        void Settle()
        {
            var held = s.Stock!;
            var l = held.Ledger;
            var h = held.Reservation;
            string hold = h.Table.TableName, level = held.Level.TableName, ledger = l.Table.TableName;
            string orderKey = o!.Key.CSharpBase();
            L();
            L($"    /// <summary> Commits the stock held for an order whose status says {s.CommitStatus ?? "-"}, and releases it when it says {s.ReleaseStatus ?? "-"}. A hold that has run out is left to the stock screens. </summary>");
            L("    public static async Task SettleAsync()");
            L("    {");
            L($"        using var context = new {contextType}();");
            L("        var now = DateTime.Now;");
            L($"        var holds = await context.Set<{hold}>().AsNoTracking().Where(x => x.{N(h.Status)} == \"{Stock.StockPlan.Held}\" && x.{N(h.Expires)} > now && x.{N(h.Reference!)} != null && x.{N(h.Reference!)}!.StartsWith(\"{CartWords.HoldReference}\")).ToListAsync();");
            L("        foreach (var held in holds)");
            L("        {");
            L($"            if (!{orderKey}.TryParse(held.{N(h.Reference!)}!.AsSpan({CartWords.HoldReference.Length}), out var number))\n                continue;");
            L($"            var status = (await context.Set<{o.Table.TableName}>().AsNoTracking().Where(x => x.{N(o.Key)} == number).Select(x => x.{N(o.Status!)}).FirstOrDefaultAsync() ?? \"\").Trim().ToLowerInvariant();");
            L($"            bool sell = {(s.CommitStatus is null ? "false" : $"status == \"{s.CommitStatus.ToLowerInvariant()}\"")};");
            if (s.ReleaseStatus is null)
                L("            if (!sell)\n                continue;");
            else
                L($"            if (!sell && status != \"{s.ReleaseStatus.ToLowerInvariant()}\")\n                continue;");
            L($"            var item = held.{N(h.Item)};");
            L($"            var quantity = held.{N(h.Quantity)};");
            L($"            var key = held.{N(h.Key)};");
            string atHold = held.Place is { } where ? $" && x.{N(where.Level)} == location" : "";
            if (held.Place is { } holdPlace)
                L($"            var location = held.{N(holdPlace.Hold)};");
            L("            await using var transaction = await context.Database.BeginTransactionAsync();");
            L($"            string state = sell ? \"{Stock.StockPlan.Committed}\" : \"{Stock.StockPlan.Released}\";");
            string resolved = h.Resolved is null ? "" : $".SetProperty(x => x.{N(h.Resolved)}, (DateTime?)now)";
            L($"            if (await context.Set<{hold}>().Where(x => x.{N(h.Key)} == key && x.{N(h.Status)} == \"{Stock.StockPlan.Held}\").ExecuteUpdateAsync(set => set.SetProperty(x => x.{N(h.Status)}, state){resolved}) == 0)\n                continue;");
            L("            int moved = sell");
            L($"                ? await context.Set<{level}>().Where(x => x.{N(held.Item)} == item{atHold} && x.{N(held.Reserved)} >= quantity && x.{N(held.OnHand)} >= quantity).ExecuteUpdateAsync(set => set.SetProperty(x => x.{N(held.OnHand)}, x => x.{N(held.OnHand)} - quantity).SetProperty(x => x.{N(held.Reserved)}, x => x.{N(held.Reserved)} - quantity))");
            L($"                : await context.Set<{level}>().Where(x => x.{N(held.Item)} == item{atHold} && x.{N(held.Reserved)} >= quantity).ExecuteUpdateAsync(set => set.SetProperty(x => x.{N(held.Reserved)}, x => x.{N(held.Reserved)} - quantity));");
            L("            if (moved == 0)\n                continue;");
            string note = (held.Place is { } noted ? $", {N(noted.Ledger)} = location" : "") + (l.Reference is null ? "" : $", {N(l.Reference)} = held.{N(h.Reference!)}");
            L($"            context.Set<{ledger}>().Add(new {ledger} {{ {N(l.Item)} = item, {N(l.Kind)} = \"{Stock.StockPlan.Release}\", {N(l.Quantity)} = -quantity, {N(l.Stamp)} = now{note} }});");
            L("            if (sell)");
            L($"                context.Set<{ledger}>().Add(new {ledger} {{ {N(l.Item)} = item, {N(l.Kind)} = \"{Stock.StockPlan.Sale}\", {N(l.Quantity)} = -quantity, {N(l.Stamp)} = now{note} }});");
            L("            await context.SaveChangesAsync();");
            L("            await transaction.CommitAsync();");
            L("        }");
            L("    }");
            L();
            L($"    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<{contextType}, object> Watched = new();");
            L();
            L("    /// <summary> Settles the holds after the app saves an order. </summary>");
            L($"    public static void Watch({contextType} context)");
            L("    {");
            L("        if (!Watched.TryAdd(context, context))\n            return;");
            L("        bool order = false;");
            L($"        context.SavingChanges += (_, _) => order = context.ChangeTracker.Entries<{o.Table.TableName}>().Any(e => e.State is EntityState.Added or EntityState.Modified);");
            L("        context.SavedChanges += async (_, _) =>");
            L("        {");
            L("            if (!order)\n                return;");
            L("            order = false;");
            L("            await Task.Yield();   // after the screen's own save has returned");
            L("            try { await SettleAsync(); }");
            L("            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(\"The stock holds were not settled; the shopping cart page tries again: \" + ex.Message); }");
            L("        };");
            L("    }");
        }

        // the stock of each product is held for the order, as the API's checkout does; a short product undoes the order
        void HoldStock()
        {
            var held = s.Stock!;
            var l = held.Ledger;
            var h = held.Reservation;
            int refMax = new[] { l.Reference?.CharacterLength ?? 0, h.Reference?.CharacterLength ?? 0 }.Where(n => n > 0).DefaultIfEmpty(0).Min();
            L($"        var now = DateTime.Now;");
            L($"        var expires = now.AddDays({project.CartHoldDays});");
            L(refMax > 0 && refMax < 18 ? $"        string reference = order.{N(o!.Key)}.ToString();" : $"        string reference = \"{CartWords.HoldReference}\" + order.{N(o!.Key)};");
            L("        var missing = new List<int>();");
            L($"        foreach (var wanted in lines.GroupBy(x => x.{N(s.ItemProduct)}{Nullable(s.ItemProduct)}).OrderBy(g => g.Key))");
            L("        {");
            L($"            var item = ({held.Item.CSharpBase()})wanted.Key;");
            L($"            var quantity = ({held.QuantityType})Math.Ceiling(wanted.Sum(x => (decimal)x.{N(s.Quantity)}));");
            if (held.Place is { } place)
            {
                // from the location with the most available, and the next when one is not enough
                string free = $"x.{N(held.OnHand)} - x.{N(held.Reserved)}";
                string reference = h.Reference is null ? "" : $", {N(h.Reference)} = reference";
                string ledgerNote = (l.Reference is null ? "" : $", {N(l.Reference)} = reference") + (l.Expires is null ? "" : $", {N(l.Expires)} = expires");
                L("            var left = quantity;");
                L("            for (int attempt = 0; left > 0 && attempt < 100; attempt++)");
                L("            {");
                L($"                var best = await _context.Set<{held.Level.TableName}>().AsNoTracking().Where(x => x.{N(held.Item)} == item && {free} > 0).OrderByDescending(x => {free}).ThenBy(x => x.{N(place.Level)}).Select(x => new {{ Location = x.{N(place.Level)}, Available = {free} }}).FirstOrDefaultAsync();");
                L("                if (best is null)\n                    break;");
                L("                var location = best.Location;");
                L("                var take = Math.Min(left, best.Available);");
                L($"                if (await _context.Set<{held.Level.TableName}>().Where(x => x.{N(held.Item)} == item && x.{N(place.Level)} == location && {free} >= take).ExecuteUpdateAsync(set => set.SetProperty(x => x.{N(held.Reserved)}, x => x.{N(held.Reserved)} + take)) == 0)\n                    continue;");
                L($"                _context.Set<{h.Table.TableName}>().Add(new {h.Table.TableName} {{ {N(h.Item)} = item, {N(place.Hold)} = location, {N(h.Quantity)} = take, {N(h.Status)} = \"{Stock.StockPlan.Held}\", {N(h.Created)} = now, {N(h.Expires)} = expires{reference} }});");
                L($"                _context.Set<{l.Table.TableName}>().Add(new {l.Table.TableName} {{ {N(l.Item)} = item, {N(place.Ledger)} = location, {N(l.Kind)} = \"{Stock.StockPlan.Reservation}\", {N(l.Quantity)} = take, {N(l.Stamp)} = now{ledgerNote} }});");
                L("                left -= take;");
                L("            }");
                L("            if (left > 0)\n                missing.Add(wanted.Key);");
                L("        }");
                Finish();
                return;
            }
            L($"            if (await _context.Set<{held.Level.TableName}>().Where(x => x.{N(held.Item)} == item && x.{N(held.OnHand)} - x.{N(held.Reserved)} >= quantity).ExecuteUpdateAsync(set => set.SetProperty(x => x.{N(held.Reserved)}, x => x.{N(held.Reserved)} + quantity)) == 0)");
            L("            {");
            L("                missing.Add(wanted.Key);");
            L("                continue;");
            L("            }");
            L($"            _context.Set<{h.Table.TableName}>().Add(new {h.Table.TableName} {{ {N(h.Item)} = item, {N(h.Quantity)} = quantity, {N(h.Status)} = \"{Stock.StockPlan.Held}\", {N(h.Created)} = now, {N(h.Expires)} = expires{(h.Reference is null ? "" : $", {N(h.Reference)} = reference")} }});");
            L($"            _context.Set<{l.Table.TableName}>().Add(new {l.Table.TableName} {{ {N(l.Item)} = item, {N(l.Kind)} = \"{Stock.StockPlan.Reservation}\", {N(l.Quantity)} = quantity, {N(l.Stamp)} = now{(l.Reference is null ? "" : $", {N(l.Reference)} = reference")}{(l.Expires is null ? "" : $", {N(l.Expires)} = expires")} }});");
            L("        }");
            Finish();

            // a product that could not be held undoes the order
            void Finish()
            {
                string numbers = s.Number is null ? "missing.Select(x => x.ToString())" : $"await _context.Set<{product}>().Where(x => missing.Contains(x.{N(s.ProductKey)})).Select(x => {Text(s.Number, "x")}).ToListAsync()";
                L("        if (missing.Count > 0)");
                L($"            throw Refuse(\"{CartWords.ShortStock}\" + string.Join(\", \", {numbers}) + \".\");");
                L("        await _context.SaveChangesAsync();");
            }
        }
    }

    private const string ParseText = """
«NOUNITS
    // one line each: a number, then a tab, a comma or an x, then a quantity
    private static List<(int Line, string Text, string Number, decimal? Quantity)> Parse(string text)
    {
        var lines = new List<(int, string, string, decimal?)>();
»NOUNITS
«UNITS
    // one line each: a number, then a tab, a comma or an x, then a quantity and, for a product with units, the code of the unit
    private static List<(int Line, string Text, string Number, decimal? Quantity, string? Unit)> Parse(string text)
    {
        var lines = new List<(int, string, string, decimal?, string?)>();
»UNITS
        string[] all = text.Split('\n');
        for (int i = 0; i < all.Length; i++)
        {
            string line = all[i].Trim();
            if (line.Length == 0)
                continue;
            int at = Math.Max(line.LastIndexOf('\t'), line.LastIndexOf(','));
            if (at < 0)
            {
                for (int x = line.Length - 2; x > 0; x--)
                {
                    if (line[x] is 'x' or 'X' && char.IsWhiteSpace(line[x - 1]) && line[(x + 1)..].TrimStart() is { Length: > 0 } rest && char.IsAsciiDigit(rest[0]))
                    {
                        at = x;
                        break;
                    }
                }
            }
            string number = at < 0 ? line : line[..at].Trim();
«NOUNITS
            decimal? quantity = at >= 0 && decimal.TryParse(line[(at + 1)..].Trim(), System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out decimal q) ? q : null;
            lines.Add((i + 1, line, number, number.Length == 0 ? null : quantity));
»NOUNITS
«UNITS
            string tail = at < 0 ? "" : line[(at + 1)..].Trim();
            string? unit = null;
            int cut = 0;
            while (cut < tail.Length && (char.IsAsciiDigit(tail[cut]) || tail[cut] == '.'))
                cut++;
            if (cut > 0 && cut < tail.Length)
            {
                unit = tail[cut..].Trim();
                tail = tail[..cut];
            }
            decimal? quantity = at >= 0 && decimal.TryParse(tail, System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out decimal q) ? q : null;
            lines.Add((i + 1, line, number, number.Length == 0 ? null : quantity, quantity is null ? null : unit));
»UNITS
        }
        return lines;
    }

    public Task<ShoppingResult> QuickOrderAsync(int cart, string text) => InTurn(async () =>
    {
        var target = await FindAsync(cart, true);
        var lines = Parse(text);
        if (lines.Count > §LIMIT)
            throw Refuse("§W_TOOMANY");
        var unmatched = new List<ShoppingUnmatched>();
«NOUNITS
        var wanted = new List<(int Line, string Text, int Product, decimal Quantity)>();
        foreach (var (line, typed, number, quantity) in lines)
»NOUNITS
«UNITS
        var wanted = new List<(int Line, string Text, int Product, decimal Quantity, string? Unit)>();
        foreach (var (line, typed, number, quantity, unit) in lines)
»UNITS
        {
            if (quantity is not { } asked)
            {
                unmatched.Add(new(line, typed, "§W_NOQUANTITY"));
                continue;
            }
            var found = await MatchAsync(number);
«NOCHOICES
            if (found.Count != 1)
                unmatched.Add(new(line, typed, found.Count == 0 ? "§W_NOMATCH" : "§W_MANY"));
»NOCHOICES
«CHOICES
            if (found.Count != 1)
                unmatched.Add(found.Count == 0 ? new ShoppingUnmatched(line, typed, "§W_NOMATCH") : new ShoppingUnmatched(line, typed, "§W_MANY", §HELD));
»CHOICES
            else
«NOUNITS
                wanted.Add((line, typed, found[0], asked));
»NOUNITS
«UNITS
                wanted.Add((line, typed, found[0], asked, unit));
»UNITS
        }
        return await PutAllAsync(target, wanted, unmatched);
    });

    // lines of one product are added together, then the product is set once
«NOUNITS
    private async Task<ShoppingResult> PutAllAsync(§CARTTYPE cart, List<(int Line, string Text, int Product, decimal Quantity)> wanted, List<ShoppingUnmatched> unmatched)
    {
        foreach (var group in wanted.GroupBy(x => x.Product))
        {
            _context.ChangeTracker.Clear();
            if (await PutAsync(cart, group.Key, group.Sum(x => x.Quantity)) is { } why)
                unmatched.AddRange(group.Select(x => new ShoppingUnmatched(x.Line, x.Text, why)));
        }
»NOUNITS
«UNITS
    private async Task<ShoppingResult> PutAllAsync(§CARTTYPE cart, List<(int Line, string Text, int Product, decimal Quantity, string? Unit)> wanted, List<ShoppingUnmatched> unmatched)
    {
        foreach (var group in wanted.GroupBy(x => x.Product))
        {
            _context.ChangeTracker.Clear();
            if (group.Select(x => x.Unit?.Trim().ToLower()).Distinct().Count() > 1)
            {
                unmatched.AddRange(group.Select(x => new ShoppingUnmatched(x.Line, x.Text, "§W_MIXED")));
                continue;
            }
            if (await PutAsync(cart, group.Key, group.Sum(x => x.Quantity), group.First().Unit) is { } why)
                unmatched.AddRange(group.Select(x => new ShoppingUnmatched(x.Line, x.Text, why)));
        }
»UNITS
        return new ShoppingResult(await ShowAsync(cart.§CARTKEY), unmatched.OrderBy(x => x.Line).ToList());
    }
""";
}
