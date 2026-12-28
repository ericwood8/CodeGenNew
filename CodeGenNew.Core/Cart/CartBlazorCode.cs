namespace CodeGenNew.Core.Cart;

/// <summary> The Blazor files of the cart (BLZ_Cart): the client, the shopping cart page, the "add to cart" bar of the product list and the page's tests. </summary>
public static class CartBlazorCode
{
    internal static string Fill(string text, CartScreenPlan plan, string ns)
    {
        string Block(string source, string name, bool keep)
        {
            string open = "«" + name + "\n", close = "»" + name + "\n";
            while (source.IndexOf(open, StringComparison.Ordinal) is var from and >= 0)
            {
                int to = source.IndexOf(close, from, StringComparison.Ordinal);
                string inside = source[(from + open.Length)..to];
                source = source[..from] + (keep ? inside : "") + source[(to + close.Length)..];
            }
            return source;
        }
        text = text.Replace("\r\n", "\n");
        foreach (var (name, keep) in new[]
        {
            ("NOUNITS", !plan.HasUnits), ("UNITS", plan.HasUnits), ("ORDERS", plan.HasOrders), ("NEEDS", plan.HasNeeds), ("LISTS", plan.HasLists), ("PERSON", plan.HasPerson), ("STAFF", !plan.HasPerson),
            ("VISITORS", plan.HasVisitors), ("NOCUSTOM", !plan.HasCustom), ("CUSTOM", plan.HasCustom), ("NONOTE", !plan.HasNote), ("NOTE", plan.HasNote), ("PICKS", plan.HasPicks), ("STRIPS", plan.HasPageStrips), ("COMPONENTS", plan.HasPicks || plan.HasPageStrips), ("PANEL", plan.HasPanel),("NOAVAIL", !plan.HasAvailability), ("AVAIL", plan.HasAvailability), ("ACTIONS", plan.HasActions), ("SAVE", plan.HasSave), ("EXCEL", plan.HasExcel),
        })
            text = Block(text, name, keep);
        return TemplateText.FillAll(text, [
            ("§NS", ns), ("§ROUTE", plan.Route), ("§BUYERS", plan.BuyerRoute), ("§TITLE", CartScreens.Title), ("§CUSTOMERWORD", plan.BuyerWord), ("§FIND", CartScreens.FindCustomer), ("§CHOOSE", CartScreens.Choose),
            ("§NUMBER", CartScreens.Number), ("§UNITWORD", CartScreens.Unit), ("§QUANTITY", CartScreens.Quantity), ("§ADDALL", CartScreens.AddAll), ("§ADDED", CartScreens.Added), ("§ADD", CartScreens.Add), ("§UPDATE", CartScreens.Update), ("§REMOVE", CartScreens.Remove),
            ("§PASTEHINT", CartScreens.PasteHint), ("§PASTEBUTTON", CartScreens.PasteButton), ("§PASTE", CartScreens.Paste), ("§NOTADDED", CartScreens.NotAdded), ("§ORDER", CartScreens.Order), ("§REORDER", CartScreens.Reorder),
            ("§LIST", CartScreens.SavedList), ("§CHECKOUT", CartScreens.Checkout), ("§TOTAL", CartScreens.Total), ("§EMPTY", CartScreens.Empty), ("§AVAILABLE", CartScreens.Available), ("§PRICE", CartScreens.UnitPrice),
            ("§LINETOTAL", CartScreens.LineTotal), ("§DESCRIPTION", CartScreens.Description), ("§NOMATCH", CartWords.NoMatch),
            ("§CLAIMHINT", CartScreens.ClaimHint), ("§CLAIMBUTTON", CartScreens.ClaimButton), ("§SESSION", CartWords.SessionHeader), ("§NOTEWORD", CartScreens.NoteWord), ("§NOTESAVE", CartScreens.NoteSave),
            ("§REMOVEALL", CartScreens.RemoveAll), ("§SAVELATER", CartScreens.SaveLater), ("§SORTBY", CartScreens.SortBy), ("§SORTADDED", CartScreens.SortAdded), ("§SORTPRODUCT", CartScreens.SortProduct),
            ("§COUNTLINES", CartScreens.CountLines), ("§COUNTQUANTITY", CartScreens.CountQuantity), ("§CARTPATH", CartScreens.Path), ("§COUNTKEY", CartScreens.CountKey), ("§HEADERCART", CartScreens.HeaderCart)]);
    }

    public static string Client(CartScreenPlan plan, string ns) => Fill(ClientText.Replace("§CHOICERECORD", plan.HasChoiceTypes ? "public record ShoppingChoice(int Product, string Number, string Description, string? Manufacturer);\n\n" : "").Replace("§CHOICEFIELD", plan.HasChoiceTypes ? ", List<ShoppingChoice>? Choices = null" : "").Replace("§NOTEFIELD", (plan.HasNote ? ", string? Note = null" : "") + (plan.HasAvailability ? ", string? Availability = null" : "")), plan, ns);

    public static string Page(CartScreenPlan plan, string ns) => Fill(PageText.Replace("line.Product", plan.HasCustom ? "line.Product!.Value" : "line.Product").Replace("line.Product!.Value ?? -(", "line.Product ?? -(").Replace("§LINES", (plan.HasActions ? "Sorted(" : "") + (plan.HasCustom ? "cart.Lines.Where(l => l.Product is not null)" : "cart.Lines") + (plan.HasActions ? ")" : "")).Replace("§NOTELINES", plan.HasCustom ? "next.Lines.Where(l => l.Product is not null)" : "next.Lines").Replace("§NOTEKEY", plan.HasCustom ? "held.Product!.Value" : "held.Product"), plan, ns);

    public static string Bar(CartScreenPlan plan, string ns) => Fill(BarText, plan, ns);

    /// <summary> The link to the cart in the top bar, with the count the last read cart left (<c>CartLineActions</c>). </summary>
    public static string Badge(CartScreenPlan plan, string ns) => Fill(BadgeText, plan, ns);

    public static string BadgeTest(CartScreenPlan plan, string ns) => Fill(BadgeTestText, plan, ns);

    private const string BadgeText = """"
@using System.Text.Json
@using §NS.Services
@implements IDisposable
@inject IJSRuntime Js

@* In the top bar: the link to the cart, with how many lines the cart last read holds. The count is kept in the browser's storage so a new page load still has it. *@
<NavLink href="§CARTPATH" class="cart-badge" aria-label="cart in header">§HEADERCART@(ShoppingCartClient.Count is { } count ? $" ({count.Lines})" : "")</NavLink>

@code {
    private const string Key = "§COUNTKEY";

    protected override void OnInitialized() => ShoppingCartClient.CountChanged += Changed;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender || ShoppingCartClient.Count is not null)
            return;
        try
        {
            string? saved = await Js.InvokeAsync<string?>("localStorage.getItem", Key);
            if (saved is not null && JsonSerializer.Deserialize<ShoppingCount>(saved) is { } count)
                ShoppingCartClient.SetCount(count);
        }
        catch (Exception) { }
    }

    private void Changed() => _ = InvokeAsync(async () =>
    {
        StateHasChanged();
        try
        {
            if (ShoppingCartClient.Count is { } count)
                await Js.InvokeVoidAsync("localStorage.setItem", Key, JsonSerializer.Serialize(count));
        }
        catch (Exception) { }
    });

    /// <summary> The count of one person's cart is not shown to the next person: leaving the top bar (signing out) clears it. </summary>
    public void Dispose()
    {
        ShoppingCartClient.CountChanged -= Changed;
        ShoppingCartClient.SetCount(null);
        try { _ = Js.InvokeVoidAsync("localStorage.removeItem", Key); }
        catch (Exception) { }
    }
}
"""";

    private const string BadgeTestText = """"
using Bunit;
using Bunit.JSInterop;
using §NS.Components;
using §NS.Services;

namespace §NS.Tests;

[TestClass]
public class CartBadgeTests : PageTestContext
{
    [TestMethod]
    public void Links_to_the_cart_and_shows_the_lines_of_the_last_cart_read()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        ShoppingCartClient.SetCount(null);
        var badge = Render<CartBadge>();
        Assert.AreEqual("§HEADERCART", badge.Find("a.cart-badge").TextContent);
        StringAssert.EndsWith(badge.Find("a.cart-badge").GetAttribute("href"), "§CARTPATH");
        badge.InvokeAsync(() => ShoppingCartClient.SetCount(new ShoppingCount(3, 8)));
        badge.WaitForAssertion(() => Assert.AreEqual("§HEADERCART (3)", badge.Find("a.cart-badge").TextContent));
        badge.InvokeAsync(() => ShoppingCartClient.SetCount(null));
        badge.WaitForAssertion(() => Assert.AreEqual("§HEADERCART", badge.Find("a.cart-badge").TextContent));
    }
}
"""";

    public static string RowButton(CartScreenPlan plan, string ns) => Fill(RowButtonText.Replace("§NOCUSTOMER", CartScreens.NoCustomer), plan, ns);

    public static string ListButton(CartScreenPlan plan, string ns) => Fill(ListButtonText.Replace("§NOTALL", CartScreens.NotAll), plan, ns);

    private const string RowButtonText = """"
@using §NS.Services
@inject ShoppingCartClient Client

@* On a product row: puts the product, in the quantity the bar was last given, in the chosen customer's open cart. *@
<button type="button" @onclick="AddAsync">§ADD</button>
<span role="status">@message</span>

@code {
    [Parameter] public int Product { get; set; }
    private string message = "";

    private async Task AddAsync()
    {
        if (ShoppingCartClient.Chosen is not { } customer)
        {
            message = "§NOCUSTOMER";
            return;
        }
        try
        {
            var cart = await Client.OpenAsync(customer);
«NOUNITS
            await Client.SetAsync(cart.Id, Product, ShoppingCartClient.Quantity);
»NOUNITS
«UNITS
            await Client.SetAsync(cart.Id, Product, ShoppingCartClient.Quantity, ShoppingCartClient.Unit.Trim().Length > 0 ? ShoppingCartClient.Unit.Trim() : null);
»UNITS
            message = "§ADDED";
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException)
        {
            message = ex.Message;
        }
    }
}
"""";

    private const string ListButtonText = """"
@using §NS.Services
@inject ShoppingCartClient Client

@* On a saved list row: puts every product of the list in the open cart of the list's customer. *@
<button type="button" @onclick="AddAsync">§ADDALL</button>
<span role="status">@message</span>

@code {
    [Parameter] public int List { get; set; }
    [Parameter] public int Customer { get; set; }
    private string message = "";

    private async Task AddAsync()
    {
        try
        {
            var cart = await Client.OpenAsync(Customer);
            var result = await Client.AddListAsync(cart.Id, List);
            ShoppingCartClient.Chosen = Customer;
            message = result.Unmatched.Count == 0 ? "§ADDED" : $"{result.Unmatched.Count} §NOTALL: {result.Unmatched[0].Reason}";
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException)
        {
            message = ex.Message;
        }
    }
}
"""";

    public static string Test(CartScreenPlan plan, string ns) => Fill(TestText, plan, ns);

    private const string ClientText = """"
using System.Net.Http.Json;

namespace §NS.Services;

«NOUNITS
«NOCUSTOM
public record ShoppingLine(int Product, string Number, string Description, decimal Quantity, decimal UnitPrice, decimal LineTotal, long? Available§NOTEFIELD);
»NOCUSTOM
«CUSTOM
/// <summary> A line the buyer named, with no product: the line to change or remove it by, and what the branch needs to quote it. </summary>
public record ShoppingCustom(int Line, string Name, string? Manufacturer, string? Note, string? Image);

public record ShoppingLine(int? Product, string Number, string Description, decimal Quantity, decimal UnitPrice, decimal LineTotal, long? Available, ShoppingCustom? Custom = null§NOTEFIELD);
»CUSTOM
»NOUNITS
«UNITS
public record ShoppingLine(int Product, string Number, string Description, decimal Quantity, decimal UnitPrice, decimal LineTotal, long? Available, string? Unit = null, decimal? UnitQuantity = null, decimal? PackPrice = null§NOTEFIELD);
»UNITS

public record ShoppingCart(int Id, int Customer, string Status, string? Currency, decimal Total, List<ShoppingLine> Lines);
«ACTIONS

public record ShoppingCount(int Lines, decimal Quantity);
»ACTIONS

§CHOICERECORDpublic record ShoppingUnmatched(int Line, string Text, string Reason§CHOICEFIELD);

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

public record ShoppingPlaced(int Order, string? Number = null);

/// <summary> Keeps the chosen customer in the browser, so a reload keeps the choice; where the browser refuses, it lasts as long as the page. </summary>
public static class ShoppingCustomerStore
{
    private const string Key = "cartCustomer";

    public static async Task ReadAsync(Microsoft.JSInterop.IJSRuntime js)
    {
        if (ShoppingCartClient.Chosen is not null)
            return;
        try
        {
            string? saved = await Microsoft.JSInterop.JSRuntimeExtensions.InvokeAsync<string?>(js, "localStorage.getItem", Key);
            if (int.TryParse(saved, out int id))
                ShoppingCartClient.Chosen = id;
        }
        catch (Exception) { }
    }

    public static async Task ChooseAsync(Microsoft.JSInterop.IJSRuntime js, string? value)
    {
        ShoppingCartClient.Chosen = int.TryParse(value, out int id) ? id : null;
        try
        {
            if (ShoppingCartClient.Chosen is { } chosen)
                await Microsoft.JSInterop.JSRuntimeExtensions.InvokeVoidAsync(js, "localStorage.setItem", Key, chosen.ToString());
            else
                await Microsoft.JSInterop.JSRuntimeExtensions.InvokeVoidAsync(js, "localStorage.removeItem", Key);
        }
        catch (Exception) { }
    }
}
«VISITORS

public record ShoppingOffered(int Product, string Number, string Description, decimal? Price, string? PriceText = null);

/// <summary> The cart of a visitor who has not signed in, and the session key that opens it. </summary>
public record ShoppingVisit(int Id, string Session);

public record ShoppingVisitCart(int Id, string Status, string? Currency, decimal Total, List<ShoppingLine> Lines);

public record ShoppingOpened(string Session, ShoppingVisitCart Cart);

/// <summary> Keeps the visit in the browser, so a reload does not lose the cart; where the browser refuses, it lasts as long as the page. </summary>
public static class ShoppingVisitStore
{
    public static async Task ReadAsync(Microsoft.JSInterop.IJSRuntime js)
    {
        if (ShoppingCartClient.Visit is not null)
            return;
        try
        {
            var saved = await Microsoft.JSInterop.JSRuntimeExtensions.InvokeAsync<string?>(js, "localStorage.getItem", "cartVisit");
            if (saved is { Length: > 0 })
                ShoppingCartClient.Visit = System.Text.Json.JsonSerializer.Deserialize<ShoppingVisit>(saved);
        }
        catch (Exception) { }
    }

    public static async Task WriteAsync(Microsoft.JSInterop.IJSRuntime js)
    {
        try
        {
            if (ShoppingCartClient.Visit is { } visit)
                await Microsoft.JSInterop.JSRuntimeExtensions.InvokeVoidAsync(js, "localStorage.setItem", "cartVisit", System.Text.Json.JsonSerializer.Serialize(visit));
            else
                await Microsoft.JSInterop.JSRuntimeExtensions.InvokeVoidAsync(js, "localStorage.removeItem", "cartVisit");
        }
        catch (Exception) { }
    }
}
»VISITORS

/// <summary> The cart routes. Every route that fills the cart sets a product's quantity, so a request sent twice changes nothing. A refusal is thrown as an <see cref="ApiException"/> that holds the API's sentence. </summary>
public class ShoppingCartClient(HttpClient http)
{
    private const string Url = "§ROUTE";

    /// <summary> The customer last worked with, shared by the cart page and the bar of the product list. </summary>
    public static int? Chosen { get; set; }

    /// <summary> The quantity the bar was last given, which the button of a product row adds. </summary>
    public static decimal Quantity { get; set; } = 1;
«ACTIONS

    /// <summary> What the app header shows: the lines and the quantity of the customer's cart as last read; null before a cart was read. </summary>
    public static ShoppingCount? Count { get; private set; }

    /// <summary> Raised when <see cref="Count"/> changes. </summary>
    public static event Action? CountChanged;

    /// <summary> Sets the count: the header restores the one a page load left in the browser, and clears it when the person signs out. </summary>
    public static void SetCount(ShoppingCount? count)
    {
        Count = count;
        CountChanged?.Invoke();
    }

    private static void Counted(object answer)
    {
        var cart = answer as ShoppingCart ?? (answer as ShoppingResult)?.Cart;
        if (cart is not null)
            SetCount(new ShoppingCount(cart.Lines.Count, cart.Lines.Sum(l => l.Quantity)));
    }
»ACTIONS
«UNITS

    /// <summary> The unit the bar was last given, which the button of a product row adds in; empty is the base unit. </summary>
    public static string Unit { get; set; } = "";
»UNITS
«VISITORS

    /// <summary> The cart filled before signing in; null when there is none. </summary>
    public static ShoppingVisit? Visit { get; set; }

    private async Task<T> Visiting<T>(HttpMethod method, string address, object? body = null)
    {
        using var request = new HttpRequestMessage(method, address);
        request.Headers.Add("§SESSION", Visit!.Session);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        return await Read<T>(await http.SendAsync(request));
    }

    public async Task<List<ShoppingOffered>> CatalogAsync(string search) =>
        await Read<List<ShoppingOffered>>(await http.GetAsync($"{Url}/catalog{(search.Length == 0 ? "" : "?search=" + Uri.EscapeDataString(search))}"));

    public async Task VisitOpenAsync()
    {
        var opened = await Read<ShoppingOpened>(await http.PostAsync($"{Url}/open-anonymous", null));
        Visit = new ShoppingVisit(opened.Cart.Id, opened.Session);
    }

    public Task<ShoppingVisitCart> VisitViewAsync() => Visiting<ShoppingVisitCart>(HttpMethod.Get, $"{Url}/{Visit!.Id}/view");

«NOUNITS
    public Task<ShoppingVisitCart> VisitSetAsync(int product, decimal quantity) => Visiting<ShoppingVisitCart>(HttpMethod.Put, $"{Url}/{Visit!.Id}/products/{product}", new { quantity });
»NOUNITS
«UNITS
    public Task<ShoppingVisitCart> VisitSetAsync(int product, decimal quantity, string? unit = null) => Visiting<ShoppingVisitCart>(HttpMethod.Put, $"{Url}/{Visit!.Id}/products/{product}", unit is null ? (object)new { quantity } : new { quantity, unit });
»UNITS

    public Task<ShoppingVisitCart> VisitRemoveAsync(int product) => Visiting<ShoppingVisitCart>(HttpMethod.Delete, $"{Url}/{Visit!.Id}/products/{product}");

    public Task<ShoppingResult> ClaimAsync(int customer) => Visiting<ShoppingResult>(HttpMethod.Post, $"{Url}/{Visit!.Id}/claim?customer={customer}");
»VISITORS

    private static async Task<T> Read<T>(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
            throw new ApiException((int)response.StatusCode, await ApiSupport.ProblemDetailAsync(response) ?? "The request failed.");
        var answer = (await response.Content.ReadFromJsonAsync<T>())!;
«ACTIONS
        Counted(answer);
»ACTIONS
        return answer;
    }

«STAFF
    public async Task<List<ShoppingCustomer>> CustomersAsync(string search) =>
        await Read<List<ShoppingCustomer>>(await http.GetAsync($"§BUYERS/lookup?take=100{(search.Length == 0 ? "" : "&search=" + Uri.EscapeDataString(search))}"));
»STAFF
«PERSON
    private record Own(int? Customer);

    /// <summary> A person who is a customer is offered that customer only, already chosen. </summary>
    public async Task<List<ShoppingCustomer>> CustomersAsync(string search)
    {
        var own = await Read<Own>(await http.GetAsync($"{Url}/mine"));
        if (own.Customer is { } mine)
            Chosen = mine;
        string query = own.Customer is { } only ? $"ids={only}" : "take=100" + (search.Length == 0 ? "" : "&search=" + Uri.EscapeDataString(search));
        return await Read<List<ShoppingCustomer>>(await http.GetAsync($"§BUYERS/lookup?{query}"));
    }
»PERSON

    public async Task<ShoppingCart> OpenAsync(int customer) => await Read<ShoppingCart>(await http.PostAsync($"{Url}/open?customer={customer}", null));

    public async Task<ShoppingCart> ViewAsync(int cart) => await Read<ShoppingCart>(await http.GetAsync($"{Url}/{cart}/view"));

«NOUNITS
    public async Task<ShoppingCart> SetAsync(int cart, int product, decimal quantity) => await Read<ShoppingCart>(await http.PutAsJsonAsync($"{Url}/{cart}/products/{product}", new { quantity }));
»NOUNITS
«UNITS
    /// <summary> A unit the product has (its code) says the quantity is in that unit. </summary>
    public async Task<ShoppingCart> SetAsync(int cart, int product, decimal quantity, string? unit = null) => await Read<ShoppingCart>(await http.PutAsJsonAsync($"{Url}/{cart}/products/{product}", unit is null ? (object)new { quantity } : new { quantity, unit }));
»UNITS

    public async Task<ShoppingCart> RemoveAsync(int cart, int product) => await Read<ShoppingCart>(await http.DeleteAsync($"{Url}/{cart}/products/{product}"));
«ACTIONS

    /// <summary> Remove All empties an open cart; the count is how many lines and how much quantity it holds. </summary>
    public async Task<ShoppingCart> RemoveAllAsync(int cart) => await Read<ShoppingCart>(await http.DeleteAsync($"{Url}/{cart}/products"));

    public async Task<ShoppingCount> CountAsync(int cart) => await Read<ShoppingCount>(await http.GetAsync($"{Url}/{cart}/count"));
»ACTIONS
«SAVE

    /// <summary> Moves a line into the buyer's saved list. </summary>
    public async Task<ShoppingCart> SaveForLaterAsync(int cart, int product) => await Read<ShoppingCart>(await http.PostAsync($"{Url}/{cart}/products/{product}/save-for-later", null));
»SAVE
«EXCEL

    /// <summary> The workbook to fill in. </summary>
    public async Task<byte[]> TemplateAsync()
    {
        var response = await http.GetAsync($"{Url}/quick-order/template");
        if (!response.IsSuccessStatusCode)
            throw new ApiException((int)response.StatusCode, await ApiSupport.ProblemDetailAsync(response) ?? "The request failed.");
        return await response.Content.ReadAsByteArrayAsync();
    }

    /// <summary> The filled workbook, read like the paste box. </summary>
    public async Task<ShoppingResult> UploadAsync(int cart, Stream content, string name)
    {
        using var form = new MultipartFormDataContent { { new StreamContent(content), "file", name } };
        return await Read<ShoppingResult>(await http.PostAsync($"{Url}/{cart}/quick-order/upload", form));
    }
»EXCEL
«NOTE

    /// <summary> The buyer's note on a line; an empty note clears it. </summary>
    public async Task<ShoppingCart> SetNoteAsync(int cart, int product, string note) => await Read<ShoppingCart>(await http.PutAsJsonAsync($"{Url}/{cart}/products/{product}/note", new { note }));
»NOTE

    public async Task<ShoppingResult> QuickOrderAsync(int cart, string text) => await Read<ShoppingResult>(await http.PostAsJsonAsync($"{Url}/{cart}/quick-order", new { text }));
«CUSTOM

    /// <summary> A line the buyer named, with no product: its quantity, or removal. </summary>
    public async Task<ShoppingCart> SetCustomAsync(int cart, int line, decimal quantity) => await Read<ShoppingCart>(await http.PutAsJsonAsync($"{Url}/{cart}/custom/{line}", new { quantity }));

    public async Task<ShoppingCart> RemoveCustomAsync(int cart, int line) => await Read<ShoppingCart>(await http.DeleteAsync($"{Url}/{cart}/custom/{line}"));
»CUSTOM

    public async Task<ShoppingChoices> ChoicesAsync(int customer) => await Read<ShoppingChoices>(await http.GetAsync($"{Url}/choices?customer={customer}"));
«ORDERS

    public async Task<ShoppingResult> ReorderAsync(int cart, int order) => await Read<ShoppingResult>(await http.PostAsync($"{Url}/{cart}/reorder?order={order}", null));

    public async Task<ShoppingPlaced> CheckoutAsync(int cart) => await Read<ShoppingPlaced>(await http.PostAsync($"{Url}/{cart}/checkout", null));
»ORDERS
«NEEDS

    public async Task<List<ShoppingNeed>> NeedsAsync(int cart) => await Read<List<ShoppingNeed>>(await http.GetAsync($"{Url}/{cart}/needs"));

    public async Task<List<ShoppingNeed>> SetNeedAsync(int cart, string field, int? value) => await Read<List<ShoppingNeed>>(await http.PutAsJsonAsync($"{Url}/{cart}/needs", new { field, value }));
»NEEDS
«LISTS

    public async Task<ShoppingResult> AddListAsync(int cart, int list) => await Read<ShoppingResult>(await http.PostAsync($"{Url}/{cart}/add-list?list={list}", null));
»LISTS
}
"""";

    private const string PageText = """"
@page "/shopping-cart"
@using §NS.Services
«COMPONENTS
@using §NS.Components
»COMPONENTS
@inject ShoppingCartClient Client
@inject Microsoft.JSInterop.IJSRuntime Js

<PageTitle>§TITLE</PageTitle>

<h1>§TITLE</h1>
<p>
    <label>§FIND <input type="search" value="@search" @oninput="FindAsync" /></label>
    <label>§CUSTOMERWORD
        <select aria-label="§CUSTOMERWORD" value="@(ShoppingCartClient.Chosen?.ToString() ?? "")" @onchange="ChooseAsync">
            <option value="">§CHOOSE</option>
            @foreach (var c in customers)
            {
                <option value="@c.Id">@c.Name</option>
            }
        </select>
    </label>
</p>
@if (message.Length > 0)
{
    <p role="alert">@message</p>
}
«VISITORS
@if (ShoppingCartClient.Visit is not null && cart is not null)
{
    <p role="status">§CLAIMHINT <button type="button" class="take-visit" @onclick="TakeVisitAsync">§CLAIMBUTTON</button></p>
}
»VISITORS
@if (cart is not null)
{
    @if (cart.Lines.Count == 0)
    {
        <p>§EMPTY</p>
    }
    else
    {
«ACTIONS
        <p role="status" aria-label="cart count">@(count is null ? "" : count.Lines + " §COUNTLINES, §COUNTQUANTITY " + count.Quantity)</p>
        <p>
            <label>§SORTBY
                <select aria-label="§SORTBY" value="@sort" @onchange="e => sort = e.Value?.ToString() ?? string.Empty">
                    <option value="added">§SORTADDED</option>
                    <option value="product">§SORTPRODUCT</option>
                </select>
            </label>
            <button type="button" class="remove-all" @onclick="() => ActAsync(async () => Show(await Client.RemoveAllAsync(cart.Id)))">§REMOVEALL</button>
        </p>
»ACTIONS
        <table>
            <thead>
«NONOTE
                <tr><th>§NUMBER</th><th>§DESCRIPTION</th><th>§QUANTITY</th><th>§PRICE</th><th>§LINETOTAL</th><th>§AVAILABLE</th><th></th></tr>
»NONOTE
«NOTE
                <tr><th>§NUMBER</th><th>§DESCRIPTION</th><th>§QUANTITY</th><th>§PRICE</th><th>§LINETOTAL</th><th>§AVAILABLE</th><th>§NOTEWORD</th><th></th></tr>
»NOTE
            </thead>
            <tbody>
                @foreach (var line in §LINES)
                {
                    <tr @key="line.Product">
                        <td>@line.Number</td>
                        <td>@line.Description</td>
«NOUNITS
                        <td><input type="number" min="0" aria-label="§QUANTITY @line.Number" value="@quantities[line.Product]" @onchange="e => Typed(line.Product, e)" /></td>
»NOUNITS
«UNITS
                        <td><input type="number" min="0" aria-label="§QUANTITY @line.Number" value="@quantities[line.Product]" @onchange="e => Typed(line.Product, e)" />@if (line.Unit is not null){<span title="@line.Quantity"> @line.Unit</span>}</td>
»UNITS
                        <td>@line.UnitPrice.ToString("N2")</td>
                        <td>@line.LineTotal.ToString("N2")</td>
«NOAVAIL
                        <td>@line.Available</td>
»NOAVAIL
«AVAIL
                        <td>@line.Availability</td>
»AVAIL
«NOTE
                        <td>
                            <input type="text" aria-label="§NOTEWORD @line.Number" value="@(notes.GetValueOrDefault(line.Product) ?? string.Empty)" @onchange="e => notes[line.Product] = e.Value?.ToString() ?? string.Empty" />
                            <button type="button" class="save-note" @onclick="() => ActAsync(async () => Show(await Client.SetNoteAsync(cart.Id, line.Product, (notes.GetValueOrDefault(line.Product) ?? string.Empty))))">§NOTESAVE</button>
                        </td>
»NOTE
                        <td>
«NOUNITS
                            <button type="button" class="update" @onclick="() => ActAsync(async () => Show(await Client.SetAsync(cart.Id, line.Product, quantities[line.Product])))">§UPDATE</button>
»NOUNITS
«UNITS
                            <button type="button" class="update" @onclick="() => ActAsync(async () => Show(await Client.SetAsync(cart.Id, line.Product, quantities[line.Product], line.Unit)))">§UPDATE</button>
»UNITS
                            <button type="button" @onclick="() => ActAsync(async () => Show(await Client.RemoveAsync(cart.Id, line.Product)))">§REMOVE</button>
«SAVE
                            <button type="button" class="save-later" @onclick="() => ActAsync(async () => { Show(await Client.SaveForLaterAsync(cart.Id, line.Product)); choices = await Client.ChoicesAsync(cart.Customer); })">§SAVELATER</button>
»SAVE
                        </td>
                    </tr>
                }
            </tbody>
        </table>
    }
«CUSTOM
    @if (cart.Lines.Any(l => l.Custom is not null))
    {
        <table>
            <tbody>
                @foreach (var line in cart.Lines.Where(l => l.Custom is not null))
                {
                    <tr @key="line.Custom!.Line">
                        <td>@line.Custom!.Name</td>
                        <td>@line.Custom.Manufacturer</td>
                        <td>@line.Custom.Note</td>
                        <td><input type="number" min="0" aria-label="§QUANTITY @line.Custom.Name" value="@quantities[-line.Custom.Line]" @onchange="e => Typed(-line.Custom.Line, e)" /></td>
                        <td>
                            <button type="button" class="update-custom" @onclick="() => ActAsync(async () => Show(await Client.SetCustomAsync(cart.Id, line.Custom.Line, quantities[-line.Custom.Line])))">§UPDATE</button>
                            <button type="button" @onclick="() => ActAsync(async () => Show(await Client.RemoveCustomAsync(cart.Id, line.Custom.Line)))">§REMOVE</button>
                        </td>
                    </tr>
                }
            </tbody>
        </table>
    }
»CUSTOM
    <p><strong>§TOTAL: @cart.Total.ToString("N2") @cart.Currency</strong></p>
    <p>
        <label>§NUMBER <input aria-label="§NUMBER" @bind="number" @bind:event="oninput" /></label>
        <label>§QUANTITY <input type="number" min="0" aria-label="§QUANTITY" @bind="quantity" /></label>
«UNITS
        <label>§UNITWORD <input size="6" aria-label="§UNITWORD" @bind="unit" @bind:event="oninput" /></label>
»UNITS
        <button type="button" disabled="@string.IsNullOrWhiteSpace(number)" @onclick="AddNumberAsync">§ADD</button>
    </p>
    <fieldset>
        <legend>§PASTE</legend>
        <textarea aria-label="§PASTE" rows="6" cols="50" placeholder="§PASTEHINT" @bind="text" @bind:event="oninput"></textarea>
        <br />
        <button type="button" class="add-pasted" disabled="@string.IsNullOrWhiteSpace(text)" @onclick="() => ActAsync(async () => Filled(await Client.QuickOrderAsync(cart.Id, text)))">§PASTEBUTTON</button>
    </fieldset>
    @if (unmatched.Count > 0)
    {
        <div role="status">
            <strong>§NOTADDED</strong>
            <ul>
                @foreach (var u in unmatched)
                {
                    <li>@u.Line. @u.Text: @u.Reason</li>
                }
            </ul>
        </div>
    }
«ORDERS
    <p>
        <label>§ORDER
            <select aria-label="§ORDER" @bind="order">
                <option value=""></option>
                @foreach (var o in choices.Orders)
                {
                    <option value="@o.Id">@(o.Number ?? o.Id.ToString()) @(o.PlacedOn is { } on && on.TimeOfDay != TimeSpan.Zero ? DateTime.SpecifyKind(on, DateTimeKind.Utc).ToLocalTime().ToString("yyyy-MM-dd") : o.PlacedOn?.ToString("yyyy-MM-dd")) @o.Total?.ToString("N2")</option>
                }
            </select>
        </label>
        <button type="button" disabled="@(order.Length == 0)" @onclick="() => ActAsync(async () => Filled(await Client.ReorderAsync(cart.Id, int.Parse(order))))">§REORDER</button>
    </p>
»ORDERS
«LISTS
    <p>
        <label>§LIST
            <select aria-label="§LIST" @bind="list">
                <option value=""></option>
                @foreach (var l in choices.Lists)
                {
                    <option value="@l.Id">@l.Name (@l.Lines)</option>
                }
            </select>
        </label>
        <button type="button" disabled="@(list.Length == 0)" @onclick="() => ActAsync(async () => Filled(await Client.AddListAsync(cart.Id, int.Parse(list))))">§ADDALL</button>
    </p>
»LISTS
«NEEDS
    @foreach (var need in needs)
    {
        <p>
            <label>@need.Label
                <select aria-label="@need.Label" @onchange="e => ChooseNeedAsync(need, e.Value?.ToString())">
                    <option value=""></option>
                    @foreach (var o in need.Options)
                    {
                        <option value="@o.Id" selected="@(o.Id == need.Value)">@o.Name</option>
                    }
                </select>
            </label>
        </p>
    }
»NEEDS
«ORDERS
    <button type="button" class="checkout" disabled="@(cart.Lines.Count == 0)" @onclick="CheckoutAsync">§CHECKOUT</button>
»ORDERS
}
«PICKS
<HighlightedPicks />
»PICKS
«STRIPS
<PageStrips />
»STRIPS

@code {
    private string search = "", number = "", text = "", message = "";
    private decimal quantity = 1;
«UNITS
    private string unit = "";
»UNITS
    private List<ShoppingCustomer> customers = [];
    private ShoppingCart? cart;
    private ShoppingChoices choices = new([], []);
    private List<ShoppingUnmatched> unmatched = [];
    private readonly Dictionary<int, decimal> quantities = [];
«ACTIONS
    private string sort = "added";
    private ShoppingCount? count;
»ACTIONS
«NOTE
    private readonly Dictionary<int, string> notes = [];
»NOTE
«ORDERS
    private string order = "";
»ORDERS
«NEEDS
    private List<ShoppingNeed> needs = [];
    private int? needsFor;
»NEEDS
«LISTS
    private string list = "";
»LISTS

    protected override async Task OnInitializedAsync()
    {
«VISITORS
        await ShoppingVisitStore.ReadAsync(Js);
»VISITORS
        await ShoppingCustomerStore.ReadAsync(Js);
        await ActAsync(async () => customers = await Client.CustomersAsync(""));
        await LoadAsync();
    }
«VISITORS

    // the cart filled before signing in goes to the chosen customer; one that is gone is forgotten
    private Task TakeVisitAsync() => ActAsync(async () =>
    {
        try
        {
            Filled(await Client.ClaimAsync(ShoppingCartClient.Chosen!.Value));
        }
        catch (ApiException ex) when (ex.Status == 404)
        {
            message = ex.Message;
        }
        ShoppingCartClient.Visit = null;
        await ShoppingVisitStore.WriteAsync(Js);
    });
»VISITORS

    private Task FindAsync(ChangeEventArgs e)
    {
        search = e.Value?.ToString() ?? "";
        return ActAsync(async () => customers = await Client.CustomersAsync(search));
    }

    private async Task ChooseAsync(ChangeEventArgs e)
    {
        await ShoppingCustomerStore.ChooseAsync(Js, e.Value?.ToString());
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        cart = null;
        unmatched = [];
        choices = new([], []);
«NEEDS
        needs = [];
        needsFor = null;
»NEEDS
        if (ShoppingCartClient.Chosen is not { } customer)
            return;
        await ActAsync(async () =>
        {
            Show(await Client.OpenAsync(customer));
            choices = await Client.ChoicesAsync(customer);
        });
    }

«ACTIONS
    private IEnumerable<ShoppingLine> Sorted(IEnumerable<ShoppingLine> lines) => sort == "product" ? lines.OrderBy(l => l.Number).ThenBy(l => l.Description) : lines;

    private async Task RefreshCountAsync()
    {
        try
        {
            count = await Client.CountAsync(cart!.Id);
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException)
        {
            count = null;
        }
        StateHasChanged();
    }

»ACTIONS
«NEEDS
    // the choices the order needs (the ship method) are read once for each cart
    private async Task LoadNeedsAsync(int cartId)
    {
        try
        {
            var found = await Client.NeedsAsync(cartId);
            if (cart?.Id == cartId)
                needs = found;
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException)
        {
            needs = [];
        }
        StateHasChanged();
    }

    private Task ChooseNeedAsync(ShoppingNeed need, string? value) =>
        ActAsync(async () => needs = await Client.SetNeedAsync(cart!.Id, need.Field, int.TryParse(value, out var chosen) ? chosen : null));

»NEEDS
    private void Show(ShoppingCart next)
    {
        cart = next;
«NEEDS
        if (needsFor != next.Id)
        {
            needsFor = next.Id;
            _ = LoadNeedsAsync(next.Id);
        }
»NEEDS
«ACTIONS
        _ = RefreshCountAsync();
»ACTIONS
        quantities.Clear();
        foreach (var line in next.Lines)
«NOUNITS
«NOCUSTOM
            quantities[line.Product] = line.Quantity;
»NOCUSTOM
«CUSTOM
            quantities[line.Product ?? -(line.Custom?.Line ?? 0)] = line.Quantity;
»CUSTOM
»NOUNITS
«UNITS
            quantities[line.Product] = line.Unit is null ? line.Quantity : line.UnitQuantity ?? line.Quantity;
»UNITS
«NOTE
        notes.Clear();
        foreach (var held in §NOTELINES)
            notes[§NOTEKEY] = held.Note ?? "";
»NOTE
    }

    private void Typed(int product, ChangeEventArgs e)
    {
        if (decimal.TryParse(e.Value?.ToString(), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out decimal typed))
            quantities[product] = typed;
    }

    private void Filled(ShoppingResult result)
    {
        Show(result.Cart);
        unmatched = result.Unmatched;
    }

    // every action says what went wrong, and a refused one reads the cart again (its prices may have changed)
    private async Task ActAsync(Func<Task> work)
    {
        message = "";
        try
        {
            await work();
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException)
        {
            message = ex.Message;
            if (cart is not null)
            {
                try { Show(await Client.ViewAsync(cart.Id)); }
                catch (Exception again) when (again is ApiException or HttpRequestException) { }
            }
        }
    }

    private Task AddNumberAsync() => ActAsync(async () =>
    {
«NOUNITS
        var result = await Client.QuickOrderAsync(cart!.Id, $"{number}\t{quantity.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
»NOUNITS
«UNITS
        var result = await Client.QuickOrderAsync(cart!.Id, $"{number}\t{quantity.ToString(System.Globalization.CultureInfo.InvariantCulture)}{(unit.Trim().Length > 0 ? " " + unit.Trim() : "")}");
»UNITS
        Filled(result);
        if (result.Unmatched.Count == 0)
            number = "";
    });
«ORDERS

    private Task CheckoutAsync() => ActAsync(async () =>
    {
        var placed = await Client.CheckoutAsync(cart!.Id);
        await LoadAsync();
        message = $"Order {placed.Number ?? placed.Order.ToString()} was placed.";
    });
»ORDERS
}
"""";

    private const string BarText = """"
@using §NS.Services
@inject ShoppingCartClient Client
@inject Microsoft.JSInterop.IJSRuntime Js

@* Above the product list: puts an item, by its number, in a customer's open cart. *@
<p class="add-to-cart">
    <label>§CUSTOMERWORD
        <select aria-label="§CUSTOMERWORD for the cart" value="@(ShoppingCartClient.Chosen?.ToString() ?? "")" @onchange="Choose">
            <option value="">§CHOOSE</option>
            @foreach (var c in customers)
            {
                <option value="@c.Id">@c.Name</option>
            }
        </select>
    </label>
    <label>§NUMBER <input aria-label="§NUMBER to add" @bind="number" @bind:event="oninput" /></label>
    <label>§QUANTITY <input type="number" min="0" aria-label="§QUANTITY to add" @bind="ShoppingCartClient.Quantity" /></label>
«UNITS
    <label>§UNITWORD <input size="6" aria-label="§UNITWORD to add" @bind="ShoppingCartClient.Unit" @bind:event="oninput" /></label>
»UNITS
    <button type="button" class="add-to-cart-button" disabled="@(ShoppingCartClient.Chosen is null || string.IsNullOrWhiteSpace(number))" @onclick="AddAsync">§ADD</button>
    <a href="shopping-cart">§TITLE</a>
    <span role="status">@message</span>
</p>

@code {
    private List<ShoppingCustomer> customers = [];
    private string number = "", message = "";

    protected override async Task OnInitializedAsync()
    {
        await ShoppingCustomerStore.ReadAsync(Js);
        try { customers = await Client.CustomersAsync(""); }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or System.Text.Json.JsonException) { message = ex.Message; }   // the list page works without the bar
    }

    private Task Choose(ChangeEventArgs e) => ShoppingCustomerStore.ChooseAsync(Js, e.Value?.ToString());

    private async Task AddAsync()
    {
        message = "";
        try
        {
            var cart = await Client.OpenAsync(ShoppingCartClient.Chosen!.Value);
«NOUNITS
            var result = await Client.QuickOrderAsync(cart.Id, $"{number}\t{ShoppingCartClient.Quantity.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
»NOUNITS
«UNITS
            var result = await Client.QuickOrderAsync(cart.Id, $"{number}\t{ShoppingCartClient.Quantity.ToString(System.Globalization.CultureInfo.InvariantCulture)}{(ShoppingCartClient.Unit.Trim().Length > 0 ? " " + ShoppingCartClient.Unit.Trim() : "")}");
»UNITS
            message = result.Unmatched.Count > 0 ? result.Unmatched[0].Reason : "§ADDED";
            if (result.Unmatched.Count == 0)
                number = "";
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException)
        {
            message = ex.Message;
        }
    }
}
"""";

    private const string TestText = """"
using Bunit;
using §NS.Pages;
using §NS.Services;

namespace §NS.Tests;

[TestClass]
public class ShoppingCartPageTests : PageTestContext
{
    private static string Cart(int quantity) =>
        "{ \"id\": 7, \"customer\": 1, \"status\": \"open\", \"currency\": \"USD\", \"total\": " + quantity * 2 + ", \"lines\": [ { \"product\": 3, \"number\": \"A-1\", \"description\": \"Wire\", \"quantity\": " + quantity + ", \"unitPrice\": 2, \"lineTotal\": " + quantity * 2 + ", \"available\": null } ] }";

    private IRenderedComponent<ShoppingCartPage> Open()
    {
        ShoppingCartClient.Chosen = 1;
        Api.Answer("/lookup", "[ { \"id\": 1, \"name\": \"Ace\" } ]");
«PERSON
        Api.Answer("/mine", "{ \"customer\": null }");
»PERSON
        Api.Answer("/choices", "{ \"orders\": [], \"lists\": [] }");
«NEEDS
        Api.Answer("/needs", "[ { \"field\": \"shipMethodId\", \"label\": \"Ship Method\", \"value\": null, \"options\": [ { \"id\": 2, \"name\": \"Pickup\" } ] } ]");
»NEEDS
        Api.AnswerWrite(HttpMethod.Post, "/open", Cart(5));
        var page = Render<ShoppingCartPage>();
        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, "A-1"));
        return page;
    }

«NEEDS
    [TestMethod]
    public void Saves_the_choice_the_order_needs()
    {
        Api.AnswerWrite(HttpMethod.Put, "/needs", "[ { \"field\": \"shipMethodId\", \"label\": \"Ship Method\", \"value\": 2, \"options\": [ { \"id\": 2, \"name\": \"Pickup\" } ] } ]");
        var page = Open();
        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, "Ship Method"));
        page.Find("select[aria-label='Ship Method']").Change("2");
        page.WaitForAssertion(() => Assert.IsTrue(Api.Requests.Any(r => r.Method == HttpMethod.Put && r.Path.EndsWith("/7/needs") && r.Body.Contains("\"value\":2"))));
    }

»NEEDS
    [TestMethod]
    public void Shows_the_lines_of_the_customer_and_sets_a_new_quantity()
    {
        Api.AnswerWrite(HttpMethod.Put, "/products/3", Cart(8));
        var page = Open();
        page.Find("input[aria-label='§QUANTITY A-1']").Change("8");
        page.Find("button.update").Click();
        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, "§TOTAL: 16.00 USD"));
        Assert.IsTrue(Api.Requests.Any(r => r.Method == HttpMethod.Put && r.Path.EndsWith("/7/products/3") && r.Body.Contains("8")));
    }

    [TestMethod]
    public void Says_which_pasted_lines_were_not_added_and_why()
    {
        Api.AnswerWrite(HttpMethod.Post, "/quick-order", "{ \"cart\": " + Cart(5) + ", \"unmatched\": [ { \"line\": 2, \"text\": \"NOPE,1\", \"reason\": \"§NOMATCH\" } ] }");
        var page = Open();
        page.Find("textarea").Input("A-1,5\nNOPE,1");
        page.Find("button.add-pasted").Click();
        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, "2. NOPE,1: §NOMATCH"));
    }
}
"""";
}
