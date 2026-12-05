namespace CodeGenNew.Core.Catalog;

/// <summary> What <c>AvailabilityBadges</c> adds to the lists of the catalog box: the <c>availability</c> sentence of a product row after its label, in React, Angular, Blazor, WinUI3 and Uno. Each front end's text is first written without it, and these changes are made on that text, so a project without the setting keeps its output. </summary>
public static class CatalogAvailabilityScreens
{
    private const string TypeFrom = "detail: string | null }[]";
    private const string TypeTo = "detail: string | null; availability?: string | null }[]";

    /// <summary> The row type of the page of products, in the lines of the API module, the service and the handlers. </summary>
    public static IReadOnlyList<string> Types(IReadOnlyList<string> lines, CatalogListControls? list) =>
        list is { Availability: true } ? lines.Select(l => l.Replace(TypeFrom, TypeTo)).ToList() : lines;

    public static IReadOnlyList<string> ReactBox(IReadOnlyList<string> lines, CatalogListControls? list) =>
        list is { Availability: true } ? lines.Select(l => l.Contains("key={item.id}>") ? EndRow(l, "{item.availability && <span> ({item.availability})</span>}") : l).ToList() : lines;

    public static IReadOnlyList<string> AngularBox(IReadOnlyList<string> lines, CatalogListControls? list) =>
        list is { Availability: true } ? lines.Select(l => l.Contains("let item of facetRows.items") ? EndRow(l, " <span *ngIf=\"item.availability\"> ({{ item.availability }})</span>") : l).ToList() : lines;

    private static string EndRow(string line, string text)
    {
        int at = line.LastIndexOf("</li>", StringComparison.Ordinal);
        return at < 0 ? line : line[..at] + text + line[at..];
    }

    /// <summary> The label of a product in the Blazor list, from the JSON of the page: the code and title, then the availability in brackets. </summary>
    public const string JsonLabel = "string.Join(\" - \", new[] { i.GetProperty(\"code\"), i.GetProperty(\"title\") }.Where(p => p.ValueKind == System.Text.Json.JsonValueKind.String).Select(p => p.GetString()!))";
    private const string JsonSuffix = " + (i.TryGetProperty(\"availability\", out var shown) && shown.ValueKind == System.Text.Json.JsonValueKind.String ? \" (\" + shown.GetString() + \")\" : \"\")";

    public static IReadOnlyList<string> BlazorHandlers(IReadOnlyList<string> lines, CatalogListControls? list) =>
        list is { Availability: true } ? lines.Select(JsonText).ToList() : lines;

    /// <summary> The text of an Uno list: the labels read from the JSON of the page. </summary>
    public static string JsonText(string text) => text.Replace(JsonLabel, JsonLabel + JsonSuffix);

    /// <summary> The text of a WinUI3 list: the labels made of the rows of the engine's page. </summary>
    public static string EngineText(string text) => text.Replace(EngineLabel, EngineLabel + EngineSuffix);

    private const string EngineLabel = "string.Join(\" - \", new[] { i.Code, i.Title }.Where(p => !string.IsNullOrEmpty(p)))";
    private const string EngineSuffix = " + (string.IsNullOrEmpty(i.Availability) ? \"\" : \" (\" + i.Availability + \")\")";
}
