using CodeGenNew.Core.Naming;
using CodeGenNew.Core.Quoting;

namespace CodeGenNew.Core.Catalog;

/// <summary> The Blazor own screen of a product (<see cref="CatalogViewPlan"/>): the same page as <see cref="CatalogViewReact"/>, routed at <c>/&lt;screen&gt;/p/...</c>. The Recently Viewed strip is kept for the life of the app. </summary>
public static class CatalogViewBlazor
{
    public static string PageClass(CatalogViewPlan plan) => ScreenNames.BaseName(plan.Table.TableName) + "View";

    public static string Page(CatalogViewPlan plan, string ns, bool auth, IReadOnlyList<string> roles)
    {
        string type = ScreenNames.BaseName(plan.Table.TableName);
        var o = new List<string>();
        if (plan.ByNumber)
            o.Add($"@page \"/{plan.Route}/{CatalogViewPlan.Segment}/{{Manufacturer}}/{{*Number}}\"");
        o.Add($"@page \"/{plan.Route}/{CatalogViewPlan.Segment}/{{Key}}\"");
        o.Add($"@using {ns}.Models");
        o.Add($"@using {ns}.Services");
        if (plan.Cart || plan.Picks || plan.PageStrips || plan.QuotePath is not null)
            o.Add($"@using {ns}.Components");
        o.Add("@using System.Text.Json");
        if (auth)
            o.Add(roles.Count > 0 ? $"@attribute [Authorize(Roles = \"{string.Join(",", roles)}\")]" : "@attribute [Authorize]");
        o.Add($"@inject {type}Client Client");
        if (plan.Price is { } price)
            o.Add($"@inject {price.ClientType} Prices");
        o.Add("");
        o.Add($"<section aria-label=\"{CatalogPageScreens.PageLabel}\">");
        o.Add("    @if (Message is not null)");
        o.Add("    {");
        o.Add("        <p role=\"alert\">@Message</p>");
        o.Add("    }");
        o.Add("    @if (Shown)");
        o.Add("    {");
        o.Add("        <article>");
        o.Add($"            <nav aria-label=\"{CatalogPageScreens.BreadcrumbLabel}\">@string.Join(\" / \", Trail)</nav>");
        o.Add("            <h2>@Title</h2>");
        o.Add("            @if (!string.IsNullOrEmpty(Picture))");
        o.Add("            {");
        o.Add("                <img src=\"@Picture\" alt=\"@Title\" />");
        o.Add("            }");
        o.Add("            <dl>");
        o.Add($"                @if (!string.IsNullOrEmpty(Maker)) {{ <dt>{CatalogPageScreens.ManufacturerLabel}</dt><dd>@Maker</dd> }}");
        o.Add($"                @if (!string.IsNullOrEmpty(Code)) {{ <dt>{CatalogPageScreens.CodeLabel}</dt><dd>@Code</dd> }}");
        o.Add($"                @if (!string.IsNullOrEmpty(Upc)) {{ <dt>{CatalogPageScreens.UpcLabel}</dt><dd>@Upc</dd> }}");
        o.Add("            </dl>");
        o.Add("            @if (!string.IsNullOrEmpty(Detail))");
        o.Add("            {");
        o.Add("                <p>@Detail</p>");
        o.Add("            }");
        if (plan.Cart)
        {
            o.Add("            <p>");
            o.Add($"                <label>{CatalogViewReact.QuantityLabel} <input type=\"number\" min=\"1\" value=\"@ShoppingCartClient.Quantity\" @onchange=\"ChangeQuantity\" /></label>");
            o.Add("                <AddToCartButton Product=\"@ProductKey\" />");
            o.Add("            </p>");
        }
        if (plan.Price is not null)
            o.Add($"            <p role=\"status\" aria-label=\"{CatalogViewReact.PriceLabel}\">@Price</p>");
        if (plan.QuotePath is not null)
            o.Add($"            <{QuoteRequestScreens.BlazorClass} @key=\"QuoteKey\" Product=\"@QuoteText\" ProductKey=\"@QuoteKey\" />");
        o.Add("            @if (Documents.Count > 0)");
        o.Add("            {");
        o.Add($"                <section aria-label=\"{CatalogViewReact.DocumentsLabel}\">");
        o.Add($"                    <h3>{CatalogViewReact.DocumentsHeading}</h3>");
        o.Add("                    <ul>");
        o.Add("                        @foreach (var document in Documents)");
        o.Add("                        {");
        o.Add("                            <li>@if (SafeLink(document.Url) is { } link) { <a href=\"@link\" target=\"_blank\" rel=\"noreferrer\">@document.Text</a> } else { @document.Text }</li>");
        o.Add("                        }");
        o.Add("                    </ul>");
        o.Add("                </section>");
        o.Add("            }");
        o.Add("            @if (Specs.Count > 0)");
        o.Add("            {");
        o.Add($"                <table aria-label=\"{CatalogPageScreens.SpecificationsLabel}\"><tbody>@foreach (var spec in Specs) {{ <tr><th scope=\"row\">@spec.Name</th><td>@spec.Values</td></tr> }}</tbody></table>");
        o.Add("            }");
        o.Add("        </article>");
        o.Add("    }");
        o.Add("    @if (Viewed.Count > 0)");
        o.Add("    {");
        o.Add($"        <section aria-label=\"{CatalogPageScreens.RecentlyViewedLabel}\">");
        o.Add($"            <h3>{CatalogPageScreens.RecentlyViewedLabel}</h3>");
        o.Add("            <ul>@foreach (var entry in Viewed) { <li><button type=\"button\" @onclick=\"() => OpenAsync(entry.Key)\">@entry.Label</button></li> }</ul>");
        o.Add("        </section>");
        o.Add("    }");
        if (plan.Picks)
            o.Add("    <HighlightedPicks />");
        if (plan.PageStrips)
            o.Add("    <PageStrips />");
        o.Add("</section>");
        o.Add("");
        o.Add("@code {");
        o.Add("    [Parameter] public string? Manufacturer { get; set; }");
        o.Add("    [Parameter] public string? Number { get; set; }");
        o.Add("    [Parameter] public string? Key { get; set; }");
        o.Add("");
        o.Add("    private sealed record ViewDocument(string? Url, string Text);");
        o.Add("    private sealed record ViewSpec(string Name, string Values);");
        o.Add("");
        o.Add("    private static readonly List<(string Key, string Label)> Viewed = [];");
        o.Add("    private string? Title, Code, Maker, Upc, Picture, Detail, Message;");
        o.Add("    private List<string> Trail = [];");
        o.Add("    private List<ViewDocument> Documents = [];");
        o.Add("    private List<ViewSpec> Specs = [];");
        o.Add("    private bool Shown;");
        if (plan.QuotePath is not null)
        {
            o.Add("    private string QuoteKey = \"\";");
            o.Add("    private string QuoteText => string.Join(\" - \", new[] { Code, Title }.Where(p => !string.IsNullOrEmpty(p)));");
        }
        if (plan.Price is not null)
            o.Add("    private string Price = \"\";");
        if (plan.Cart)
        {
            o.Add("    private int ProductKey;");
            o.Add("");
            o.Add(plan.Price is null ? "    private static void ChangeQuantity(ChangeEventArgs e)" : "    private async Task ChangeQuantity(ChangeEventArgs e)");
            o.Add("    {");
            o.Add("        if (decimal.TryParse(e.Value?.ToString(), out var typed) && typed > 0)");
            o.Add("            ShoppingCartClient.Quantity = typed;");
            if (plan.Price is not null)
            {
                o.Add("        if (Shown)");
                o.Add("            await LoadPriceAsync();");
            }
            o.Add("    }");
        }
        o.Add("");
        o.Add("    /// <summary> A link to a document is shown only when it is a web address or a path on this site. </summary>");
        o.Add("    private static string? SafeLink(string? url) => url is not null && (url.StartsWith(\"http://\", StringComparison.OrdinalIgnoreCase) || url.StartsWith(\"https://\", StringComparison.OrdinalIgnoreCase) || url.StartsWith('/')) ? url : null;");
        o.Add("");
        o.Add("    protected override async Task OnParametersSetAsync()");
        o.Add("    {");
        if (plan.ByNumber)
        {
            o.Add("        if (!string.IsNullOrEmpty(Manufacturer) && !string.IsNullOrEmpty(Number))");
            o.Add("        {");
            o.Add("            try");
            o.Add("            {");
            o.Add($"                var rows = await Client.{Manufacturer.ManufacturerNumberScreens.CsMethod}(Number, Manufacturer);");
            o.Add($"                var found = rows.FirstOrDefault(r => string.Equals(r.{plan.MakerCs}, Manufacturer, StringComparison.OrdinalIgnoreCase) && string.Equals(r.{plan.NumberCs}, Number, StringComparison.OrdinalIgnoreCase)) ?? (rows.Count == 1 ? rows[0] : null);");
            o.Add("                if (found is null)");
            o.Add("                {");
            o.Add($"                    Message = \"{CatalogViewReact.UnknownText}\";");
            o.Add("                    return;");
            o.Add("                }");
            o.Add($"                await OpenAsync(found.{plan.KeyCs}.ToString()!);");
            o.Add("            }");
            o.Add($"            catch (Exception ex) when (ex is ApiException or HttpRequestException) {{ Message = \"{CatalogPageScreens.FailedText}\"; }}");
            o.Add("        }");
            o.Add("        else if (!string.IsNullOrEmpty(Key))");
            o.Add("            await OpenAsync(Key);");
        }
        else
        {
            o.Add("        if (!string.IsNullOrEmpty(Key))");
            o.Add("            await OpenAsync(Key);");
        }
        o.Add("    }");
        o.Add("");
        o.Add("    private async Task OpenAsync(string key)");
        o.Add("    {");
        o.Add("        try");
        o.Add("        {");
        o.Add("            var answer = await Client.CatalogPageAsync(key);");
        o.Add("            var product = answer.GetProperty(\"product\");");
        o.Add("            string? Field(string name) => product.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;");
        o.Add("            Title = Field(\"title\");");
        o.Add("            Code = Field(\"code\");");
        o.Add("            Maker = Field(\"maker\");");
        o.Add("            Upc = Field(\"upc\");");
        o.Add("            Picture = Field(\"picture\");");
        o.Add("            Detail = Field(\"detail\");");
        o.Add("            Trail = answer.GetProperty(\"trail\").EnumerateArray().Select(s => s.TryGetProperty(\"name\", out var name) && name.ValueKind == JsonValueKind.String ? name.GetString()! : \"\").ToList();");
        o.Add("            Documents = answer.GetProperty(\"documents\").EnumerateArray().Select(d =>");
        o.Add("            {");
        o.Add("                string? Text(string name) => d.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;");
        o.Add("                return new ViewDocument(Text(\"url\"), string.Join(\": \", new[] { Text(\"kind\"), Text(\"name\") }.Where(p => !string.IsNullOrEmpty(p))));");
        o.Add("            }).ToList();");
        o.Add("            Specs = answer.GetProperty(\"attributes\").EnumerateArray().Select(a => new ViewSpec(a.GetProperty(\"name\").GetString() ?? \"\", string.Join(\", \", a.GetProperty(\"values\").EnumerateArray().Select(v => v.GetString())))).ToList();");
        if (plan.Cart)
            o.Add("            ProductKey = product.GetProperty(\"id\").GetInt32();");
        if (plan.QuotePath is not null)
            o.Add("            QuoteKey = product.GetProperty(\"id\").ToString();");
        o.Add("            Shown = true;");
        o.Add("            Message = null;");
        if (plan.Price is not null)
            o.Add(plan.Cart ? "            await LoadPriceAsync();" : "            await LoadPriceAsync(product.GetProperty(\"id\").ToString());");
        o.Add("            string label = string.Join(\" - \", new[] { Code, Title }.Where(p => !string.IsNullOrEmpty(p)));");
        o.Add("            Viewed.RemoveAll(v => v.Key == key);");
        o.Add("            Viewed.Insert(0, (key, label));");
        o.Add("            if (Viewed.Count > 8)");
        o.Add("                Viewed.RemoveAt(8);");
        o.Add("        }");
        o.Add($"        catch (Exception ex) when (ex is ApiException or HttpRequestException) {{ Message = \"{CatalogPageScreens.FailedText}\"; }}");
        o.Add("    }");
        if (plan.Price is { } cost)
        {
            o.Add("");
            o.Add("    /// <summary> The price in force for the quantity in the box; it is read again when the quantity changes. </summary>");
            o.Add(plan.Cart ? "    private async Task LoadPriceAsync()" : "    private async Task LoadPriceAsync(string key)");
            o.Add("    {");
            o.Add("        try");
            o.Add("        {");
            o.Add($"            var row = await Prices.{Price.PriceScreens.CsMethod}({(plan.Cart ? "ProductKey.ToString()" : "key")}, \"{cost.Currency}\", {(plan.Cart ? "ShoppingCartClient.Quantity.ToString(System.Globalization.CultureInfo.InvariantCulture)" : "\"1\"")});");
            o.Add($"            Price = row.{cost.PriceCs} + \" {cost.Currency}\";");
            o.Add("        }");
            o.Add($"        catch (Exception ex) when (ex is ApiException or HttpRequestException or JsonException) {{ Price = \"{cost.Text}\"; }}");
            o.Add("    }");
        }
        o.Add("}");
        return string.Join("\n", o) + "\n";
    }

    private const string Answer = "{ \\\"product\\\": { \\\"id\\\": 1, \\\"title\\\": \\\"Building Wire\\\", \\\"code\\\": \\\"NM-B-14/2\\\", \\\"maker\\\": \\\"SWR\\\", \\\"upc\\\": \\\"012345678905\\\", \\\"picture\\\": null, \\\"detail\\\": \\\"Solid copper conductor\\\" }, \\\"trail\\\": [{ \\\"id\\\": 1, \\\"name\\\": \\\"Wire\\\" }, { \\\"id\\\": 2, \\\"name\\\": \\\"Building Wire Cable\\\" }], \\\"documents\\\": [{ \\\"id\\\": 1, \\\"name\\\": \\\"Data sheet\\\", \\\"kind\\\": \\\"Spec Sheet\\\", \\\"url\\\": \\\"https://example.test/nm14.pdf\\\" }, { \\\"id\\\": 2, \\\"name\\\": \\\"Bad link\\\", \\\"kind\\\": null, \\\"url\\\": \\\"javascript:alert(1)\\\" }], \\\"attributes\\\": [{ \\\"name\\\": \\\"Gauge\\\", \\\"values\\\": [\\\"14 AWG\\\"] }] }";

    public static string Test(CatalogViewPlan plan, string ns)
    {
        string type = ScreenNames.BaseName(plan.Table.TableName), page = PageClass(plan);
        const string parameters = "p => p.Add(x => x.Key, \"1\")";
        string priceAnswer = plan.Price is { } price ? "\n        Api.Answer(\"/" + global::CodeGenNew.Core.Price.PriceScreens.RouteName + "\", \"{ \\\"" + price.PriceJson + "\\\": 4.5 }\");" : "";
        string priceCheck = plan.Price is { } shown ? "\n        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, \"4.5 " + shown.Currency + "\"));" : "";
        string quoteCheck = plan.QuotePath is not null ? "\n        StringAssert.Contains(page.Markup, \"" + QuoteRequestWords.Title + "\");" : "";
        return $$"""
using Bunit;
using {{ns}}.Pages;
using {{ns}}.Services;

namespace {{ns}}.Tests;

[TestClass]
public class {{page}}Tests : PageTestContext
{
    [TestMethod]
    public void Shows_the_page_of_the_product_the_address_names()
    {
        Api.Answer("/1/{{CatalogPlan.PageRoute}}", "{{Answer}}");{{priceAnswer}}
        var page = Render<{{page}}>({{parameters}});
        page.WaitForAssertion(() => StringAssert.Contains(page.Markup, "{{CatalogPageScreens.TestDetail}}"));
        StringAssert.Contains(page.Markup, "{{CatalogPageScreens.TestValue}}");
        StringAssert.Contains(page.Markup, "{{CatalogPageScreens.TestTrail}}");
        StringAssert.Contains(page.Markup, "Spec Sheet: Data sheet");
        Assert.AreEqual(1, page.FindAll("a").Count(a => a.GetAttribute("href") is { } h && h.StartsWith("https://")), "only the safe link is a link");
        StringAssert.Contains(page.Markup, "{{CatalogPageScreens.RecentlyViewedLabel}}");{{priceCheck}}{{quoteCheck}}
    }
}

""";
    }
}
