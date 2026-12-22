namespace CodeGenNew.Core.Cart;

/// <summary> The Blazor quick order page (<c>QuickOrderPage=true</c>): a list kept for the browser session, one Add to Cart. </summary>
public static class CartQuickBlazor
{
    public static string Page(CartScreenPlan plan, string ns) => CartBlazorCode.Fill(CartQuickReact.Words(PageText).Replace("§UPLOADBYTES", plan.UploadBytes.ToString()), plan, ns);

    public static string Test(CartScreenPlan plan, string ns) => CartBlazorCode.Fill(CartQuickReact.Words(TestText), plan, ns);

    private const string PageText = """"
@page "/quick-order-entry"
@using System.Globalization
@using System.Text.RegularExpressions
@using §NS.Services
«STRIPS
@using §NS.Components
»STRIPS
@inject ShoppingCartClient Client
@inject Microsoft.JSInterop.IJSRuntime Js

<PageTitle>§QTITLE</PageTitle>

<h1>§QTITLE</h1>
<p>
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
<p>
    <label>§NUMBER <input aria-label="§NUMBER" @bind="number" @bind:event="oninput" /></label>
    <label>§QUANTITY <input type="number" min="0" aria-label="§QUANTITY" @bind="quantity" @bind:event="oninput" /></label>
    <button type="button" class="add-line" disabled="@(number.Trim().Length == 0)" @onclick="AddLine">§QADDLINE</button>
</p>
<fieldset>
    <legend>§QBULK</legend>
    <textarea aria-label="§QBULK" rows="5" cols="50" placeholder="§PASTEHINT" @bind="text" @bind:event="oninput"></textarea>
    <br />
    <button type="button" class="add-pasted" disabled="@(text.Trim().Length == 0)" @onclick="AddPasted">§PASTEBUTTON</button>
</fieldset>
«EXCEL
<p>
    <button type="button" class="download-template" @onclick="DownloadTemplateAsync">§QTEMPLATE</button>
    <label>§QUPLOAD <InputFile aria-label="§QUPLOAD" accept=".xlsx" OnChange="UploadAsync" /></label>
</p>
»EXCEL
<p role="status">@rows.Count §QSUMMARY: @TotalQuantity</p>
@if (rows.Count > 0)
{
    <table>
        <thead>
            <tr><th>§NUMBER</th><th>§QUANTITY</th><th></th><th></th></tr>
        </thead>
        <tbody>
            @foreach (var row in rows)
            {
                <tr @key="row.Id">
                    <td>@row.Number</td>
                    <td><input type="number" min="0" aria-label="§QUANTITY @row.Number" @bind="row.Quantity" @bind:event="oninput" /></td>
                    <td>
                        @if (row.Reason is not null)
                        {
                            <span role="status">@row.Reason</span>
                        }
                        @if (row.Choices is { Count: > 0 })
                        {
                            <ul aria-label="§QHELD">
                                @foreach (var c in row.Choices)
                                {
                                    <li>
                                        @(c.Manufacturer is null ? "" : c.Manufacturer + " ")@c.Number @c.Description
                                        <button type="button" class="select" @onclick="() => SelectAsync(row, c.Product)">§QSELECT</button>
                                    </li>
                                }
                            </ul>
                        }
                    </td>
                    <td><button type="button" @onclick="() => rows.Remove(row)">§REMOVE</button></td>
                </tr>
            }
        </tbody>
    </table>
}
<p>
    <button type="button" class="add-to-cart" disabled="@(cart is null || rows.Count == 0)" @onclick="SendAsync">§QADDTOCART</button>
    <a href="/§QPATH">§QVIEWCART</a>
</p>
@if (added.Count > 0)
{
    <table>
        <caption>§QADDED</caption>
        <thead>
            <tr><th>§NUMBER</th><th>§DESCRIPTION</th><th>§QUANTITY</th><th>§AVAILABLE</th></tr>
        </thead>
        <tbody>
            @foreach (var line in added)
            {
                <tr>
                    <td>@line.Number</td>
                    <td>@line.Description</td>
                    <td>@line.Quantity</td>
«NOAVAIL
                    <td>@(line.Available?.ToString() ?? "§QCALL")</td>
»NOAVAIL
«AVAIL
                    <td>@(line.Availability ?? "§QCALL")</td>
»AVAIL
                </tr>
            }
        </tbody>
    </table>
}
«STRIPS
<PageStrips />
»STRIPS

@code {
    private sealed class QuickRow
    {
        public int Id { get; init; }
        public string Number { get; init; } = "";
        public string Quantity { get; set; } = "";
        public string? Reason { get; set; }
        public List<ShoppingChoice>? Choices { get; set; }
    }

    // the list lasts as long as the page is open in the browser, also when the buyer visits the cart and comes back
    private static List<QuickRow> rows = [];

    private List<ShoppingCustomer> customers = [];
    private ShoppingCart? cart;
    private List<ShoppingLine> added = [];
    private string number = "", text = "", message = "", quantity = "1";

    private decimal TotalQuantity => rows.Sum(r => decimal.TryParse(r.Quantity, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal q) ? q : 0);

    protected override async Task OnInitializedAsync()
    {
        await ShoppingCustomerStore.ReadAsync(Js);
        await ActAsync(async () => customers = await Client.CustomersAsync(""));
        await LoadAsync();
    }

    private async Task ChooseAsync(ChangeEventArgs e)
    {
        await ShoppingCustomerStore.ChooseAsync(Js, e.Value?.ToString());
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        cart = null;
        if (ShoppingCartClient.Chosen is { } customer)
            await ActAsync(async () => cart = await Client.OpenAsync(customer));
    }

    /// <summary> One line each: a number, then a tab, a comma, a semicolon, a space or an x, then a quantity. A line with no quantity keeps an empty one, which the cart refuses with its reason. </summary>
    public static List<(string Number, string Quantity)> Parse(string text) =>
        text.Split('\n').Select(raw => raw.Trim()).Where(line => line.Length > 0).Select(line =>
        {
            var found = Regex.Match(line, @"^(.*?)[\s,;]+x?\s*(\d+(?:\.\d+)?)$", RegexOptions.IgnoreCase);
            return found.Success && found.Groups[1].Value.Trim().Length > 0 ? (found.Groups[1].Value.Trim(), found.Groups[2].Value) : (line, "");
        }).ToList();

    /// <summary> Forgets the list (the tests start empty). </summary>
    public static void Clear() => rows = [];

«PANEL
    /// <summary> The lines on the list, for the quick order panel of the home page. </summary>
    public static IReadOnlyList<(int Id, string Number, string Quantity)> Pending() => rows.Select(r => (r.Id, r.Number, r.Quantity)).ToList();

    /// <summary> One more line on the list, from the quick order panel of the home page. </summary>
    public static void Add(string number, string quantity) => rows.Add(new QuickRow { Id = rows.Count == 0 ? 1 : rows.Max(r => r.Id) + 1, Number = number, Quantity = quantity });

    public static void Remove(int id) => rows = rows.Where(r => r.Id != id).ToList();
»PANEL

    private void Append(IEnumerable<(string Number, string Quantity)> found)
    {
        int id = rows.Count == 0 ? 0 : rows.Max(r => r.Id);
        foreach (var (n, q) in found)
            rows.Add(new QuickRow { Id = ++id, Number = n, Quantity = q });
    }

    private void AddLine()
    {
        Append([(number.Trim(), quantity)]);
        number = "";
    }

    private void AddPasted()
    {
        Append(Parse(text));
        text = "";
    }

    // one request: the lines the cart took leave the list, the others stay with their reason (and candidates)
    private Task SendAsync() => ActAsync(async () =>
    {
        var current = rows.ToList();
        var result = await Client.QuickOrderAsync(cart!.Id, string.Join("\n", current.Select(r => r.Number + "\t" + r.Quantity)));
        var failed = result.Unmatched.ToDictionary(u => u.Line);
        rows = current.Where((r, index) => failed.ContainsKey(index + 1)).ToList();
        foreach (var (r, index) in current.Select((r, index) => (r, index)).Where(x => failed.ContainsKey(x.index + 1)))
        {
            r.Reason = failed[index + 1].Reason;
            r.Choices = failed[index + 1].Choices;
        }
        cart = result.Cart;
        added = result.Cart.Lines;
    });

«EXCEL
    private Task DownloadTemplateAsync() => ActAsync(async () =>
    {
        using var reference = new Microsoft.JSInterop.DotNetStreamReference(new MemoryStream(await Client.TemplateAsync()));
        await Js.InvokeVoidAsync("codegenSaveFile", "quick-order.xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", reference);
    });

    // the filled workbook is read like the paste box: its lines go straight to the cart, and what the cart refused is said
    private Task UploadAsync(InputFileChangeEventArgs e) => ActAsync(async () =>
    {
        try
        {
            await using var content = e.File.OpenReadStream(§UPLOADBYTES);
            var result = await Client.UploadAsync(cart!.Id, content, e.File.Name);
            cart = result.Cart;
            added = result.Cart.Lines;
            if (result.Unmatched.Count > 0)
                message = string.Join(" ", result.Unmatched.Select(u => u.Line + ". " + u.Text + ": " + u.Reason));
        }
        catch (IOException)
        {
            message = "The file is larger than the upload limit.";
        }
    });
»EXCEL

    private Task SelectAsync(QuickRow row, int product) => ActAsync(async () =>
    {
        decimal.TryParse(row.Quantity, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal asked);
        cart = await Client.SetAsync(cart!.Id, product, asked);
        added = cart.Lines;
        rows.Remove(row);
    });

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
public class QuickOrderPageTests : PageTestContext
{
    private static string Cart(int quantity) =>
        "{ \"id\": 7, \"customer\": 1, \"status\": \"open\", \"currency\": \"USD\", \"total\": " + quantity * 2 + ", \"lines\": [ { \"product\": 3, \"number\": \"A-1\", \"description\": \"Wire\", \"quantity\": " + quantity + ", \"unitPrice\": 2, \"lineTotal\": " + quantity * 2 + ", \"available\": null } ] }";

    private const string Empty = "{ \"id\": 7, \"customer\": 1, \"status\": \"open\", \"currency\": \"USD\", \"total\": 0, \"lines\": [] }";

    private IRenderedComponent<QuickOrderPage> Open()
    {
        ShoppingCartClient.Chosen = 1;
        QuickOrderPage.Clear();
        Api.Answer("/lookup", "[ { \"id\": 1, \"name\": \"Ace\" } ]");
«PERSON
        Api.Answer("/mine", "{ \"customer\": null }");
»PERSON
        Api.AnswerWrite(HttpMethod.Post, "/open", Empty);
        var page = Render<QuickOrderPage>();
        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, "Ace"));
        return page;
    }

    [TestMethod]
    public void Reads_a_number_and_a_quantity_split_by_a_comma_a_semicolon_a_space_or_an_x()
    {
        CollectionAssert.AreEqual(
            new[] { ("A-1", "5"), ("B-2", "3"), ("C-3", "4"), ("D-4", "6"), ("E-5", "") },
            QuickOrderPage.Parse("A-1, 5\nB-2;3\nC-3 4\nD-4 x 6\n\nE-5").ToArray());
    }

    [TestMethod]
    public void Keeps_the_list_in_the_browser_and_sends_it_with_one_Add_to_Cart()
    {
        Api.AnswerWrite(HttpMethod.Post, "/quick-order", "{ \"cart\": " + Cart(5) + ", \"unmatched\": [] }");
        var page = Open();
        page.Find("textarea").Input("A-1, 5\nB-2, 2");
        page.Find("button.add-pasted").Click();
        StringAssert.Contains(page.Markup, "2 §QSUMMARY: 7");
        Assert.IsFalse(Api.Requests.Any(r => r.Path.EndsWith("/quick-order")));
        page.Find("button.add-to-cart").Click();
        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, "Wire"));
        StringAssert.Contains(page.Markup, "§QCALL");
        StringAssert.Contains(page.Markup, "0 §QSUMMARY: 0");
        Assert.IsTrue(Api.Requests.Any(r => r.Method == HttpMethod.Post && r.Path.EndsWith("/7/quick-order") && r.Body.Contains("A-1")));
    }

    [TestMethod]
    public void Keeps_a_line_the_cart_refused_and_a_pick_of_its_candidates_sets_that_product()
    {
        Api.AnswerWrite(HttpMethod.Post, "/quick-order", "{ \"cart\": " + Empty + ", \"unmatched\": [ { \"line\": 1, \"text\": \"TWIN\", \"reason\": \"§MANY\", \"choices\": [ { \"product\": 5, \"number\": \"TWIN\", \"description\": \"Twin one\", \"manufacturer\": \"ACME\" } ] } ] }");
        Api.AnswerWrite(HttpMethod.Put, "/products/5", Cart(2));
        var page = Open();
        page.Find("input[aria-label='§NUMBER']").Input("TWIN");
        page.Find("input[aria-label='§QUANTITY']").Input("2");
        page.Find("button.add-line").Click();
        page.Find("button.add-to-cart").Click();
        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, "§MANY"));
        page.Find("button.select").Click();
        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, "0 §QSUMMARY: 0"));
        Assert.IsTrue(Api.Requests.Any(r => r.Method == HttpMethod.Put && r.Path.EndsWith("/7/products/5")));
    }
}
"""";
}
