using CodeGenNew.Core.Manufacturer;
using CodeGenNew.Core.Naming;
using CodeGenNew.Core.Web;

namespace CodeGenNew.Core.Catalog;

/// <summary> The own screen of a product (<c>ProductPage</c>), at <c>&lt;screen&gt;/p/&lt;manufacturer&gt;/&lt;catalog number&gt;</c> when the product table has <c>ManufacturerNumberTables</c> and at <c>&lt;screen&gt;/p/&lt;key&gt;</c> otherwise:
/// the names every front end needs. <c>Cart</c> is true when the product table gets the add to cart button. </summary>
/// <summary> The price the page shows (<c>PriceListTables</c> and <c>BaseCurrency</c>): the price table's own api module, service and client, the name of its price and the text shown when there is none to show. </summary>
public sealed record PriceView(string ApiVar, string ApiFile, string ServiceClass, string ServiceFile, string ClientType, string PriceJson, string PriceCs, string Currency, string Text, TableModel? Table = null, global::CodeGenNew.Core.Price.PriceListShape? Shape = null);

public sealed record CatalogViewPlan(TableModel Table, string Route, string KeyJson, string? MakerJson, string? NumberJson, bool Cart, bool Documents, string KeyCs = "", string? MakerCs = null, string? NumberCs = null, PriceView? Price = null, bool Picks = false, bool PageStrips = false, string? QuotePath = null)
{
    public const string Segment = "p";
    public const string Title = "Product page";

    public bool ByNumber => MakerJson is not null && NumberJson is not null;

    /// <summary> The address of a product: the manufacturer and the number, or the key. </summary>
    public string Address(string maker, string number, string key) => ByNumber ? $"/{Route}/{Segment}/{maker}/{number}" : $"/{Route}/{Segment}/{key}";

    public static CatalogViewPlan? For(TableModel table, ProjectSettings project)
    {
        if (CatalogPlan.ForProduct(table, project) is not { Page: { } page } shape)
            return null;
        var number = ManufacturerNumberPlan.For(table, project);
        return new CatalogViewPlan(table, ScreenNames.Route(table.TableName), JsonNames.Camel(shape.Key.Name), number is null ? null : JsonNames.Camel(number.Maker.Name), number is null ? null : JsonNames.Camel(number.Number.Name),
            global::CodeGenNew.Core.Cart.CartScreens.RowButton(project, table.TableName) is { IsList: false }, page.Documents is not null,
            shape.Key.CSharpName(), number?.Maker.CSharpName(), number?.Number.CSharpName(), PriceOf(table, project), shape.Home is { Picks: true }, shape.Home is { PageStrips: true }, Quoting.QuoteRequestPlan.For(project)?.Path);
    }

    private static PriceView? PriceOf(TableModel product, ProjectSettings project)
    {
        if (project.BaseCurrency.Length == 0 || Rate.RatePlan.Remembered(project) is not { } database)
            return null;
        foreach (var entry in global::CodeGenNew.Core.Price.PriceListPlan.Entries(project))
        {
            if (database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(entry.Table)) is not { } prices || global::CodeGenNew.Core.Price.PriceListPlan.For(prices, project, database) is not { } shape)
                continue;
            if (!prices.ForeignKeys.Any(f => f.ReferencingColumns.Count == 1 && f.ReferencingColumns[0].EqualsIgnoreCase(shape.Item.Name) && f.ReferencedTable.EqualsIgnoreCase(product.TableName)))
                continue;
            string name = prices.TableName;
            return new PriceView(ReactNames.ApiVar(name), ReactNames.ApiFile(name), AngularNames.ServiceClass(name), AngularNames.ServiceFile(name), ScreenNames.BaseName(name) + "Client",
                JsonNames.Camel(shape.Price.Name), shape.Price.CSharpName(), project.BaseCurrency, project.HiddenPriceText.Length > 0 ? project.HiddenPriceText : global::CodeGenNew.Core.Price.PriceScreens.NoneText, prices, shape);
        }
        return null;
    }

    /// <summary> The product tables of the screens of a stack that have an own screen. </summary>
    public static IEnumerable<CatalogViewPlan> All(IEnumerable<TableModel> screens, ProjectSettings project) =>
        screens.Select(t => For(t, project)).OfType<CatalogViewPlan>();
}
