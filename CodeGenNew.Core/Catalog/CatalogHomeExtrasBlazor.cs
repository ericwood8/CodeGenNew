using CodeGenNew.Core.Cart;
using CodeGenNew.Core.Naming;
using CodeGenNew.Core.Web;

namespace CodeGenNew.Core.Catalog;

/// <summary> The Blazor parts the extras of the home add (<c>HomeCarousel</c>, <c>HighlightedPicks</c>, <c>HomeQuickOrder</c>): the members of a page that shows a few tiles of each strip at a time, the Highlighted Picks component of the cart and the product page, and the quick order panel of the home page.
/// The components are written to the Components folder; a page that uses one says <c>@using</c> for the folder's namespace. </summary>
public static class CatalogHomeExtrasBlazor
{
    public const string PicksClass = "HighlightedPicks";
    public const string PanelClass = "QuickOrderPanel";

    /// <summary> The line a page puts after its other <c>@using</c> lines to use the components. </summary>
    public static string UsingLine(string ns) => $"@using {ns}.Components";

    public static string HomeMembers => $$"""


    private const int Window = {{CatalogHomeView.CarouselWindow}};
    private readonly Dictionary<string, int> starts = new();

    private int Start(string key) => starts.GetValueOrDefault(key);

    private IEnumerable<HomeTile> Shown(string key, List<HomeTile> tiles) => tiles.Skip(Start(key)).Take(Window);

    private bool HasMore(string key, int count) => Start(key) + Window < count;

    private void Move(string key, int count, int step) => starts[key] = Math.Max(0, Math.Min(Start(key) + step * Window, Math.Max(0, count - 1)));
""";

    private static string Client(CatalogHomeView v) => ScreenNames.BaseName(v.Table.TableName) + "Client";

    public static string Picks(CatalogHomeView v, string ns)
    {
        string source = v.Carousel ? "Shown()" : "tiles";
        string before = v.Carousel ? $"<div class=\"carousel\"><button type=\"button\" aria-label=\"{CatalogHomeView.PreviousWord} {CatalogHomeView.PicksLabel}\" disabled=\"@(start == 0)\" @onclick=\"() => start = Math.Max(0, start - Window)\">&lsaquo;</button>" : "";
        string after = v.Carousel ? $"<button type=\"button\" aria-label=\"{CatalogHomeView.NextWord} {CatalogHomeView.PicksLabel}\" disabled=\"@(start + Window >= tiles.Count)\" @onclick=\"() => start += Window\">&rsaquo;</button></div>" : "";
        string availability = v.Availability ? "@if (!string.IsNullOrEmpty(tile.Availability)) { <span> (@tile.Availability)</span> }" : "";
        return $$"""
@using {{ns}}.Services
@using System.Text.Json
@inject {{Client(v)}} Client

@if (tiles.Count > 0)
{
    <section aria-label="{{CatalogHomeView.PicksLabel}}"><h2>{{CatalogHomeView.PicksLabel}}</h2>{{before}}<ul class="strip">@foreach (var tile in {{source}}) { <li>@if (SafeLink(tile.Picture) is { } picture) { <img src="@picture" alt="@tile.Title" width="64" /> }<a href="@Address(tile)">@(tile.Title ?? tile.Code)</a>@if (!string.IsNullOrEmpty(tile.Maker)) { <span> @tile.Maker</span> }{{availability}}</li> }</ul>{{after}}</section>
}

@code {
    private sealed record Tile(string Id, string? Title, string? Code, string? Maker, string? Picture{{(v.Availability ? ", string? Availability = null" : "")}});

    private List<Tile> tiles = [];{{(v.Carousel ? $"\n    private const int Window = {CatalogHomeView.CarouselWindow};\n    private int start;\n\n    private IEnumerable<Tile> Shown() => tiles.Skip(start).Take(Window);" : "")}}

    /// <summary> A picture is shown only when its link is a web address or a path on this site. </summary>
    private static string? SafeLink(string? url) => url is not null && (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || url.StartsWith('/')) ? url : null;

    private static string Address(Tile tile) =>
        {{CatalogHomeBlazor.Address(v)}};

    protected override async Task OnInitializedAsync()
    {
        try
        {
            var answer = await Client.CatalogFeaturedAsync();
            tiles = answer.GetProperty("products").EnumerateArray().Select(t =>
            {
                string? Text(string field) => t.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
                return new Tile(t.GetProperty("id").ToString(), Text("title"), Text("code"), Text("maker"), Text("picture"){{(v.Availability ? ", Text(\"availability\")" : "")}});
            }).ToList();
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or JsonException or InvalidOperationException) { tiles = []; }
    }
}

""";
    }

    public static string PicksTest(CatalogHomeView v, string ns) => $$"""
using Bunit;
using {{ns}}.Components;
using {{ns}}.Services;

namespace {{ns}}.Tests;

[TestClass]
public class {{PicksClass}}Tests : PageTestContext
{
    [TestMethod]
    public void Shows_the_featured_products_under_its_heading()
    {
        Api.Answer("/{{CatalogHomeWords.FeaturedRoute}}", "{{CatalogHomeBlazor.CsJson(CatalogHomeBlazor.FeaturedJsonOf(v))}}");
        var picks = Render<{{PicksClass}}>();
        picks.WaitForAssertion(() => StringAssert.Contains(picks.Markup, "Romex 12-2"));
        StringAssert.Contains(picks.Markup, "{{CatalogHomeView.PicksLabel}}");
    }
}

""";

    public const string StripsClass = "PageStrips";

    /// <summary> The named strips of the home (<c>HomeStrips</c>) as a block of the cart page and the product page. </summary>
    public static string Strips(CatalogHomeView v, string ns)
    {
        string before = v.Carousel ? $"<div class=\"carousel\"><button type=\"button\" aria-label=\"{CatalogHomeView.PreviousWord} @strip.Name\" disabled=\"@(Start(strip.Name) == 0)\" @onclick=\"() => Move(strip, -1)\">&lsaquo;</button>" : "";
        string after = v.Carousel ? $"<button type=\"button\" aria-label=\"{CatalogHomeView.NextWord} @strip.Name\" disabled=\"@(Start(strip.Name) + Window >= strip.Tiles.Count)\" @onclick=\"() => Move(strip, 1)\">&rsaquo;</button></div>" : "";
        string source = v.Carousel ? "strip.Tiles.Skip(Start(strip.Name)).Take(Window)" : "strip.Tiles";
        string availability = v.Availability ? "@if (!string.IsNullOrEmpty(tile.Availability)) { <span> (@tile.Availability)</span> }" : "";
        return $$"""
@using {{ns}}.Services
@using System.Text.Json
@inject {{Client(v)}} Client

@foreach (var strip in strips.Where(s => s.Tiles.Count > 0))
{
    <section aria-label="@strip.Name"><h2>@strip.Name</h2>{{before}}<ul class="strip">@foreach (var tile in {{source}}) { <li>@if (SafeLink(tile.Picture) is { } picture) { <img src="@picture" alt="@tile.Title" width="64" /> }<a href="@Address(tile)">@(tile.Title ?? tile.Code)</a>@if (!string.IsNullOrEmpty(tile.Maker)) { <span> @tile.Maker</span> }{{availability}}</li> }</ul>{{after}}</section>
}

@code {
    private sealed record Tile(string Id, string? Title, string? Code, string? Maker, string? Picture{{(v.Availability ? ", string? Availability = null" : "")}});

    private sealed record Strip(string Name, List<Tile> Tiles);

    private List<Strip> strips = [];{{(v.Carousel ? $"\n    private const int Window = {CatalogHomeView.CarouselWindow};\n    private readonly Dictionary<string, int> starts = new();\n\n    private int Start(string name) => starts.GetValueOrDefault(name);\n\n    private void Move(Strip strip, int step) => starts[strip.Name] = Math.Max(0, Math.Min(Start(strip.Name) + step * Window, Math.Max(0, strip.Tiles.Count - 1)));" : "")}}

    /// <summary> A picture is shown only when its link is a web address or a path on this site. </summary>
    private static string? SafeLink(string? url) => url is not null && (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || url.StartsWith('/')) ? url : null;

    private static string Address(Tile tile) =>
        {{CatalogHomeBlazor.Address(v)}};

    protected override async Task OnInitializedAsync()
    {
        try
        {
            var answer = await Client.CatalogFeaturedAsync();
            strips = answer.GetProperty("strips").EnumerateArray().Select(s => new Strip(s.GetProperty("name").GetString() ?? "", s.GetProperty("products").EnumerateArray().Select(t =>
            {
                string? Text(string field) => t.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
                return new Tile(t.GetProperty("id").ToString(), Text("title"), Text("code"), Text("maker"), Text("picture"){{(v.Availability ? ", Text(\"availability\")" : "")}});
            }).ToList())).ToList();
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or JsonException or InvalidOperationException) { strips = []; }
    }
}

""";
    }

    public static string StripsTest(CatalogHomeView v, string ns) => $$"""
using Bunit;
using {{ns}}.Components;
using {{ns}}.Services;

namespace {{ns}}.Tests;

[TestClass]
public class {{StripsClass}}Tests : PageTestContext
{
    [TestMethod]
    public void Shows_the_named_strips_of_the_home()
    {
        Api.Answer("/{{CatalogHomeWords.FeaturedRoute}}", "{{CatalogHomeBlazor.CsJson(CatalogHomeBlazor.FeaturedJsonOf(v))}}");
        var strips = Render<{{StripsClass}}>();
        strips.WaitForAssertion(() => StringAssert.Contains(strips.Markup, "Romex 12-2"));
        StringAssert.Contains(strips.Markup, "{{v.FirstStripLabel}}");
    }
}

""";

    /// <summary> The quick order panel; with availability on the home, each line says whether its product is in stock, from the product list the shop already answers. </summary>
    public static string Panel(string ns, CatalogHomeView? v = null)
    {
        bool says = v is { Availability: true };
        return $$"""
@using {{ns}}.Pages
{{(says ? $"@using {ns}.Services\n@using System.Text.Json\n@inject {Client(v!)} Client\n" : "")}}
<section aria-label="{{CatalogHomeView.PanelLabel}}">
    <h2>{{CatalogHomeView.PanelLabel}}</h2>
    <p>
        <label>{{CatalogHomeView.PanelNumber}} <input @bind="number" @bind:event="oninput" /></label>
        <label>{{CatalogHomeView.PanelQuantity}} <input type="number" min="0" @bind="quantity" @bind:event="oninput" /></label>
        <button type="button" disabled="@string.IsNullOrWhiteSpace(number)" @onclick="AddLine">{{CatalogHomeView.PanelAdd}}</button>
    </p>
    <ul>
        @foreach (var row in QuickOrderPage.Pending())
        {
            <li>@row.Number x @row.Quantity{{(says ? " @if (answers.GetValueOrDefault(row.Number.ToLowerInvariant()) is { Length: > 0 } says) { <span> (@says)</span> }" : "")}} <button type="button" aria-label="{{CatalogHomeView.PanelRemove}} @row.Number" @onclick="() => QuickOrderPage.Remove(row.Id)">{{CatalogHomeView.PanelRemove}}</button></li>
        }
    </ul>
    <p><a href="/{{CartScreens.QuickPath}}">{{CatalogHomeView.AdvancedLabel}}</a></p>
</section>

@code {
    private string number = "", quantity = "1";{{(says ? SaysMembers : "")}}

    private {{(says ? "async Task" : "void")}} AddLine()
    {
        QuickOrderPage.Add(number.Trim(), quantity);
        number = "";
        quantity = "1";{{(says ? "\n        await LookAsync();" : "")}}
    }
}

""";
    }

    private const string SaysMembers = """


    private readonly Dictionary<string, string> answers = new();

    protected override async Task OnInitializedAsync() => await LookAsync();

    private async Task LookAsync()
    {
        foreach (var row in QuickOrderPage.Pending())
        {
            string key = row.Number.ToLowerInvariant();
            if (answers.ContainsKey(key))
                continue;
            answers[key] = "";
            try
            {
                var page = await Client.CatalogNarrowAsync(row.Number, [], 1);
                foreach (var item in page.GetProperty("items").EnumerateArray())
                    if (item.TryGetProperty("code", out var code) && code.ValueKind == JsonValueKind.String && string.Equals(code.GetString(), row.Number, StringComparison.OrdinalIgnoreCase)
                        && item.TryGetProperty("availability", out var says) && says.ValueKind == JsonValueKind.String)
                        answers[key] = says.GetString() ?? "";
            }
            catch (Exception ex) when (ex is ApiException or HttpRequestException or JsonException or InvalidOperationException) { }
        }
    }
""";

    private const string SaysTest = """


    [TestMethod]
    public void Says_whether_the_product_of_a_line_is_in_stock()
    {
        var panel = Render<QuickOrderPanel>();
        panel.FindAll("input")[0].Input("nm-b-12/2");
        panel.Find("button").Click();
        panel.WaitForAssertion(() => StringAssert.Contains(panel.Markup, "(In Stock)"));
        Assert.IsFalse(panel.Markup.Contains("Call for Availability"));
    }
""";

    public static string PanelTest(string ns, CatalogHomeView? v = null) => $$"""
using Bunit;
using {{ns}}.Components;
using {{ns}}.Pages;

namespace {{ns}}.Tests;

[TestClass]
public class {{PanelClass}}Tests : PageTestContext
{
    [TestInitialize]
    public void Start()
    {
        QuickOrderPage.Clear();{{(v is { Availability: true } ? "\n        Api.Answer(\"/" + CatalogPlan.NarrowRoute + "\", \"{\\\"items\\\":[{\\\"code\\\":\\\"NM-B-12/2\\\",\\\"availability\\\":\\\"In Stock\\\"},{\\\"code\\\":\\\"NM-B-12/22\\\",\\\"availability\\\":\\\"Call for Availability\\\"}]}\");" : "")}}
    }{{(v is { Availability: true } ? SaysTest : "")}}

    [TestMethod]
    public void Adds_a_line_to_the_list_of_the_quick_order_page_and_removes_it_again()
    {
        var panel = Render<{{PanelClass}}>();
        panel.FindAll("input")[0].Input("NM-B-12/2");
        panel.FindAll("input")[1].Input("3");
        panel.Find("button").Click();
        StringAssert.Contains(panel.Markup, "NM-B-12/2 x 3");
        Assert.AreEqual("NM-B-12/2", QuickOrderPage.Pending()[0].Number);
        panel.Find("li button").Click();
        Assert.AreEqual(0, QuickOrderPage.Pending().Count);
    }

    [TestMethod]
    public void Links_to_the_quick_order_page()
    {
        var panel = Render<{{PanelClass}}>();
        StringAssert.Contains(panel.Markup, "href=\"/{{CartScreens.QuickPath}}\"");
    }
}

""";
}
