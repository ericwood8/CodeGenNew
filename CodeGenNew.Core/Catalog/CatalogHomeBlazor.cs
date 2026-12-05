using CodeGenNew.Core.Naming;
using CodeGenNew.Core.Web;

namespace CodeGenNew.Core.Catalog;

/// <summary> The Blazor pieces of the home of the shop (<see cref="CatalogHomeView"/>): the Products menu component of the navigation, the home page with its strips and the manufacturers page. </summary>
public static class CatalogHomeBlazor
{
    public const string MenuClass = "StorefrontMenu";
    public const string HomeClass = "StorefrontHome";
    public const string ManufacturersClass = "StorefrontManufacturers";

    private static string Client(CatalogHomeView v) => ScreenNames.BaseName(v.Table.TableName) + "Client";

    internal static string CsJson(string json) => json.Replace("'", "\\\"");

    private const string MenuJson = "{ 'categories': [{ 'id': 2, 'name': 'Conduit', 'count': 2, 'children': [{ 'id': 6, 'name': 'Steel Conduit', 'count': 2 }] }] }";
    private const string MakersJson = "{ 'letters': ['A', 'S'], 'items': [{ 'name': 'Allied Tube', 'count': 2 }, { 'name': 'Southwire', 'count': 3 }] }";
    internal static string FeaturedJsonOf(CatalogHomeView v) => v.Home.HasNamed
        ? FeaturedJson[..^2] + ", 'strips': [" + string.Join(", ", v.Home.Named!.Select((s, i) => "{ 'name': '" + s.Heading.Replace("'", "") + "', 'products': [" + (i == 0 ? "{ 'id': 2, 'title': 'Romex 12-2', 'code': 'NM-B-12/2', 'maker': 'Southwire', 'picture': null }" : "") + "] }")) + "] }"
        : FeaturedJson;

    private const string FeaturedJson = "{ 'products': [{ 'id': 2, 'title': 'Romex 12-2', 'code': 'NM-B-12/2', 'maker': 'Southwire', 'picture': null }], 'popular': [{ 'id': 5, 'title': 'EMT 3/4', 'code': 'EMT-3/4', 'maker': 'Allied Tube', 'picture': null }], 'categories': [{ 'id': 2, 'name': 'Conduit' }] }";

    private static string Head(string ns, bool auth, IReadOnlyList<string> roles, string page, string route)
    {
        var o = new List<string>();
        if (route.Length > 0)
            o.Add($"@page \"/{route}\"");
        o.Add($"@using {ns}.Models");
        o.Add($"@using {ns}.Services");
        o.Add("@using System.Text.Json");
        if (auth && route.Length > 0)
            o.Add(roles.Count > 0 ? $"@attribute [Authorize(Roles = \"{string.Join(",", roles)}\")]" : "@attribute [Authorize]");
        return string.Join("\n", o) + "\n";
    }

    public static string Menu(CatalogHomeView v, string ns)
    {
        string list = v.ListAddress;
        return Head(ns, false, [], MenuClass, "") + $$"""
@inject {{Client(v)}} Client

@if (Entries.Count > 0)
{
    <div class="storefront-menu">
        <button type="button" aria-expanded="@(Open ? "true" : "false")" @onclick="() => Open = !Open">{{CatalogHomeView.MenuLabel}}</button>
        @if (Open)
        {
            <ul aria-label="{{CatalogHomeView.MenuLabel}} menu">
                @foreach (var entry in Entries)
                {
                    <li>
                        <a href="{{list}}?category=@entry.Id">@entry.Name (@entry.Count)</a>
                        <ul>
                            @foreach (var child in entry.Children)
                            {
                                <li><a href="{{list}}?category=@child.Id">@child.Name (@child.Count)</a></li>
                            }
                            <li><a href="{{list}}?category=@entry.Id" aria-label="{{CatalogHomeView.ViewAllCaption}} @entry.Name">{{CatalogHomeView.ViewAllCaption}}</a></li>
                        </ul>
                    </li>
                }
            </ul>
        }
    </div>
}

@code {
    private sealed record MenuChild(string Id, string Name, int Count);
    private sealed record MenuEntry(string Id, string Name, int Count, List<MenuChild> Children);

    private List<MenuEntry> Entries = [];
    private bool Open;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            var answer = await Client.CatalogMenuAsync();
            MenuChild Child(JsonElement c) => new(c.GetProperty("id").ToString(), c.GetProperty("name").GetString() ?? "", c.GetProperty("count").GetInt32());
            Entries = answer.GetProperty("categories").EnumerateArray()
                .Select(c => new MenuEntry(c.GetProperty("id").ToString(), c.GetProperty("name").GetString() ?? "", c.GetProperty("count").GetInt32(), c.GetProperty("children").EnumerateArray().Select(Child).ToList())).ToList();
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or JsonException or InvalidOperationException) { Entries = []; }
    }
}

""";
    }

    public static string MenuTest(CatalogHomeView v, string ns) => $$"""
using Bunit;
using {{ns}}.Components;
using {{ns}}.Services;

namespace {{ns}}.Tests;

[TestClass]
public class {{MenuClass}}Tests : PageTestContext
{
    [TestMethod]
    public void Opens_the_two_levels_and_links_View_All_to_the_list_of_the_category()
    {
        Api.Answer("/{{CatalogPlan.CategoriesRoute}}/{{CatalogHomeWords.MenuRoute}}", "{{CsJson(MenuJson)}}");
        var menu = Render<{{MenuClass}}>();
        menu.WaitForAssertion(() => Assert.IsTrue(menu.FindAll("button").Count > 0));
        menu.Find("button").Click();
        StringAssert.Contains(menu.Markup, "Steel Conduit (2)");
        StringAssert.Contains(menu.Markup, "href=\"{{v.ListAddress}}?category=2\"");
    }
}

""";

    internal static string Address(CatalogHomeView v)
    {
        if (v.View is { } view)
        {
            string basePath = $"/{view.Route}/{CatalogViewPlan.Segment}";
            return view.ByNumber
                ? $"!string.IsNullOrEmpty(tile.Maker) && !string.IsNullOrEmpty(tile.Code) ? $\"{basePath}/{{Uri.EscapeDataString(tile.Maker)}}/{{Uri.EscapeDataString(tile.Code)}}\" : $\"{basePath}/{{tile.Id}}\""
                : $"$\"{basePath}/{{tile.Id}}\"";
        }
        return $"$\"{v.ListAddress}?find={{Uri.EscapeDataString(tile.Code ?? tile.Title ?? \"\")}}\"";
    }

    public static string Home(CatalogHomeView v, string ns, bool auth, IReadOnlyList<string> roles)
    {
        var h = v.Home;
        var sections = new List<string>();
        if (h.FeaturedCategory is not null)
            sections.Add($"    @if (Categories.Count > 0)\n    {{\n        <section aria-label=\"{CatalogHomeView.CategoriesLabel}\"><h2>{CatalogHomeView.CategoriesLabel}</h2><ul class=\"strip\">@foreach (var category in Categories) {{ <li><a href=\"{v.ListAddress}?category=@category.Id\">@category.Name</a></li> }}</ul></section>\n    }}");
        string Strip(string label, string list, string? key = null)
        {
            key ??= "\"" + label + "\"";
            string source = v.Carousel ? $"Shown({key}, {list})" : list;
            string before = v.Carousel ? $"<div class=\"carousel\"><button type=\"button\" aria-label=\"{CatalogHomeView.PreviousWord} {label}\" disabled=\"@(Start({key}) == 0)\" @onclick=\"() => Move({key}, {list}.Count, -1)\">&lsaquo;</button>" : "";
            string after = v.Carousel ? $"<button type=\"button\" aria-label=\"{CatalogHomeView.NextWord} {label}\" disabled=\"@(!HasMore({key}, {list}.Count))\" @onclick=\"() => Move({key}, {list}.Count, 1)\">&rsaquo;</button></div>" : "";
            return $"    @if ({list}.Count > 0)\n    {{\n        <section aria-label=\"{label}\"><h2>{label}</h2>{before}<ul class=\"strip\">@foreach (var tile in {source}) {{ <li>@if (SafeLink(tile.Picture) is {{ }} picture) {{ <img src=\"@picture\" alt=\"@tile.Title\" width=\"64\" /> }}<a href=\"@Address(tile)\">@(tile.Title ?? tile.Code)</a>@if (!string.IsNullOrEmpty(tile.Maker)) {{ <span> @tile.Maker</span> }}{(v.Availability ? "@if (!string.IsNullOrEmpty(tile.Availability)) {{ <span> (@tile.Availability)</span> }}" : "")}</li> }}</ul>{after}</section>\n    }}";
        }
        if (h.HasNamed)
            sections.Add("    @foreach (var strip in Named)\n    {\n" + Strip("@strip.Name", "strip.Tiles", "strip.Name") + "\n    }");
        if (h.FeaturedProduct is not null && !h.HasNamed)
            sections.Add(Strip(CatalogHomeView.FeaturedLabel, "Products"));
        if (h.Popular is not null && !h.HasNamed)
            sections.Add(Strip(CatalogHomeView.PopularLabel, "Popular"));
        string manufacturers = (v.QuickPanel ? $"    <{CatalogHomeExtrasBlazor.PanelClass} />\n" : "") + (v.Manufacturers ? $"    <p><a href=\"/{CatalogHomeView.ManufacturersPath}\">{CatalogHomeView.ManufacturersLabel}</a></p>\n" : "");
        return Head(ns, auth, roles, HomeClass, CatalogHomeView.HomePath) + (v.QuickPanel ? $"@using {ns}.Components\n" : "") + $$"""
@inject {{Client(v)}} Client

<section aria-label="{{CatalogHomeView.HomeLabel}}">
    <h1>{{CatalogHomeView.HomeLabel}}</h1>
    @if (Message is not null)
    {
        <p role="alert">@Message</p>
    }
{{manufacturers}}{{string.Join("\n", sections)}}
</section>

@code {
    private sealed record HomeTile(string Id, string? Title, string? Code, string? Maker, string? Picture{{(v.Availability ? ", string? Availability = null" : "")}});
    private sealed record HomeCategory(string Id, string Name);

    private List<HomeCategory> Categories = [];
    private List<HomeTile> Products = [], Popular = [];{{(h.HasNamed ? "\n    private List<(string Name, List<HomeTile> Tiles)> Named = [];" : "")}}
    private string? Message;{{(v.Carousel ? CatalogHomeExtrasBlazor.HomeMembers : "")}}

    /// <summary> A picture is shown only when its link is a web address or a path on this site. </summary>
    private static string? SafeLink(string? url) => url is not null && (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || url.StartsWith('/')) ? url : null;

    private static string Address(HomeTile tile) =>
        {{Address(v)}};

    private static List<HomeTile> Tiles(JsonElement answer, string name) => answer.GetProperty(name).EnumerateArray().Select(t =>
    {
        string? Text(string field) => t.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        return new HomeTile(t.GetProperty("id").ToString(), Text("title"), Text("code"), Text("maker"), Text("picture"){{(v.Availability ? ", Text(\"availability\")" : "")}});
    }).ToList();

    protected override async Task OnInitializedAsync()
    {
        try
        {
            var answer = await Client.CatalogFeaturedAsync();
            Products = Tiles(answer, "products");
            Popular = Tiles(answer, "popular");{{(h.HasNamed ? "\n            Named = answer.GetProperty(\"strips\").EnumerateArray().Select(s => (s.GetProperty(\"name\").GetString() ?? \"\", Tiles(s, \"products\"))).ToList();" : "")}}
            Categories = answer.GetProperty("categories").EnumerateArray().Select(c => new HomeCategory(c.GetProperty("id").ToString(), c.GetProperty("name").GetString() ?? "")).ToList();
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or JsonException or InvalidOperationException) { Message = "{{CatalogHomeView.FailedText}}"; }
    }
}

""";
    }

    public static string HomeTest(CatalogHomeView v, string ns)
    {
        var h = v.Home;
        var checks = new List<string>();
        if (h.FeaturedCategory is not null)
            checks.Add($"        StringAssert.Contains(page.Markup, \"href=\\\"{v.ListAddress}?category=2\\\"\");");
        if (h.FeaturedProduct is not null || h.HasNamed)
            checks.Add($"        StringAssert.Contains(page.Markup, \"{v.FirstStripLabel}\");");
        if (h.Popular is not null && !h.HasNamed)
            checks.Add($"        StringAssert.Contains(page.Markup, \"EMT 3/4\");");
        string address = v.View is { ByNumber: true } view ? $"/{view.Route}/{CatalogViewPlan.Segment}/Southwire/NM-B-12%2F2" : v.View is { } plain ? $"/{plain.Route}/{CatalogViewPlan.Segment}/2" : $"{v.ListAddress}?find=NM-B-12%2F2";
        if (h.FeaturedProduct is not null || h.HasNamed)
            checks.Add($"        StringAssert.Contains(page.Markup, \"href=\\\"{address}\\\"\");");
        return $$"""
using Bunit;
using {{ns}}.Pages;
using {{ns}}.Services;

namespace {{ns}}.Tests;

[TestClass]
public class {{HomeClass}}Tests : PageTestContext
{
    [TestMethod]
    public void Shows_the_strips_and_links_each_tile_to_its_product()
    {
        Api.Answer("/{{CatalogHomeWords.FeaturedRoute}}", "{{CsJson(FeaturedJsonOf(v))}}");
        var page = Render<{{HomeClass}}>();
        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, "Romex 12-2"));
{{string.Join("\n", checks)}}
    }
}

""";
    }

    public static string Manufacturers(CatalogHomeView v, string ns, bool auth, IReadOnlyList<string> roles) => Head(ns, auth, roles, ManufacturersClass, CatalogHomeView.ManufacturersPath) + $$"""
@inject {{Client(v)}} Client

<section aria-label="{{CatalogHomeView.ManufacturersLabel}}">
    <h1>{{CatalogHomeView.ManufacturersLabel}}</h1>
    <input type="search" aria-label="{{CatalogHomeView.SearchLabel}}" placeholder="{{CatalogHomeView.SearchLabel}}" value="@Text" @onchange="ChangeTextAsync" />
    <nav aria-label="{{CatalogHomeView.LettersLabel}}">
        <button type="button" aria-pressed="@(Letter == "" ? "true" : "false")" @onclick="() => ChooseAsync(string.Empty)">{{CatalogHomeView.AllLetters}}</button>
        @foreach (var each in Letters)
        {
            var shown = each;
            <button type="button" aria-pressed="@(Letter == shown ? "true" : "false")" @onclick="() => ChooseAsync(shown)">@each</button>
        }
    </nav>
    @if (Message is not null)
    {
        <p role="alert">@Message</p>
    }
    else if (Items.Count == 0)
    {
        <p>{{CatalogHomeView.NoneText}}</p>
    }
    <ul>
        @foreach (var maker in Items)
        {
            <li><a href="@("{{v.MakerAddress}}" + Uri.EscapeDataString(maker.Name))">@maker.Name</a> (@maker.Count)</li>
        }
    </ul>
</section>

@code {
    private sealed record Maker(string Name, int Count);

    private List<string> Letters = [];
    private List<Maker> Items = [];
    private string Letter = "", Text = "";
    private string? Message;

    protected override Task OnInitializedAsync() => LoadAsync();

    private Task ChooseAsync(string letter)
    {
        Letter = letter;
        return LoadAsync();
    }

    private Task ChangeTextAsync(ChangeEventArgs e)
    {
        Text = e.Value?.ToString() ?? "";
        return LoadAsync();
    }

    private async Task LoadAsync()
    {
        try
        {
            var answer = await Client.CatalogManufacturersAsync(Text.Trim(), Letter);
            Letters = answer.GetProperty("letters").EnumerateArray().Select(l => l.GetString() ?? "").ToList();
            Items = answer.GetProperty("items").EnumerateArray().Select(i => new Maker(i.GetProperty("name").GetString() ?? "", i.GetProperty("count").GetInt32())).ToList();
            Message = null;
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or JsonException or InvalidOperationException) { Message = "{{CatalogHomeView.FailedText}}"; }
    }
}

""";

    public static string ManufacturersTest(CatalogHomeView v, string ns) => $$"""
using Bunit;
using {{ns}}.Pages;
using {{ns}}.Services;

namespace {{ns}}.Tests;

[TestClass]
public class {{ManufacturersClass}}Tests : PageTestContext
{
    [TestMethod]
    public void Lists_the_manufacturers_and_links_each_to_its_products()
    {
        Api.Answer("/{{CatalogHomeWords.ManufacturersRoute}}", "{{CsJson(MakersJson)}}");
        var page = Render<{{ManufacturersClass}}>();
        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, "Southwire"));
        StringAssert.Contains(page.Markup, "href=\"{{v.MakerAddress}}Southwire\"");
        Assert.IsTrue(page.FindAll("button").Any(b => b.TextContent.Trim() == "A"));
    }
}

""";
}
