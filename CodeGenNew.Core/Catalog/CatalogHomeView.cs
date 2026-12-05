using CodeGenNew.Core.Naming;

namespace CodeGenNew.Core.Catalog;

/// <summary> The home of the shop in a web front end (<c>StorefrontHome</c>): the screen of the product table the routes belong to, what the home reads (<see cref="CatalogHome"/>) and the product page the tiles open. </summary>
public sealed record CatalogHomeView(TableModel Table, string Route, CatalogHome Home, CatalogViewPlan? View, bool MakerFacet = false)
{
    public const string HomePath = "storefront";
    public const string ManufacturersPath = "storefront-manufacturers";
    public const string HomeLabel = "Home";
    public const string ManufacturersLabel = "Manufacturers";
    public const string MenuLabel = "Products";
    public const string ViewAllCaption = "View All";
    public const string FeaturedLabel = "Featured Products";
    public const string PopularLabel = "Popular Products";
    public const string CategoriesLabel = "Featured Categories";
    public const string PicksLabel = "Highlighted Picks";
    public const string PanelLabel = "Quick Order";
    public const string PanelNumber = "Catalog number";
    public const string PanelQuantity = "Quantity";
    public const string PanelAdd = "Add";
    public const string PanelRemove = "Remove";
    public const string AdvancedLabel = "Advanced Quick Order Options";
    public const string PreviousWord = "Previous";
    public const string NextWord = "Next";
    public const int CarouselWindow = 4;
    public const string SearchLabel = "Search manufacturers";
    public const string LettersLabel = "Letters";
    public const string AllLetters = "All";
    public const string FailedText = "The home page could not be read.";
    public const string NoneText = "No manufacturer matches.";

    public const string TestMenu = "{ categories: [{ id: 2, name: 'Conduit', count: 2, children: [{ id: 6, name: 'Steel Conduit', count: 2 }] }] }";
    public const string TestMakers = "{ letters: ['A', 'S'], items: [{ name: 'Allied Tube', count: 2 }, { name: 'Southwire', count: 3 }] }";
    public const string TestFeatured = "{ products: [{ id: 2, title: 'Romex 12-2', code: 'NM-B-12/2', maker: 'Southwire', picture: null }], popular: [{ id: 5, title: 'EMT 3/4', code: 'EMT-3/4', maker: 'Allied Tube', picture: null }], categories: [{ id: 2, name: 'Conduit' }] }";

    internal const string MenuAnswer = "{ categories: { id: number | string; name: string | null; count: number; children: { id: number | string; name: string | null; count: number }[] }[] }";
    internal const string MakersAnswer = "{ letters: string[]; items: { name: string; count: number }[] }";
    internal const string Tile = "{ id: number | string; title: string | null; code: string | null; maker: string | null; picture: string | null }";
    internal const string FeaturedAnswer = "{ products: " + Tile + "[]; popular: " + Tile + "[]; categories: { id: number | string; name: string | null }[] }";

    /// <summary> The tile type, with the availability sentence when the home has it. </summary>
    internal static string TileOf(bool availability) => availability ? Tile.Replace("picture: string | null }", "picture: string | null; availability?: string | null }") : Tile;

    internal static string FeaturedOf(bool availability, bool named = false)
    {
        string answer = availability ? "{ products: " + TileOf(true) + "[]; popular: " + TileOf(true) + "[]; categories: { id: number | string; name: string | null }[] }" : FeaturedAnswer;
        return named ? answer[..^2] + "; strips: { name: string; products: " + TileOf(availability) + "[] }[] }" : answer;
    }

    /// <summary> The heading the first strip of the home has: the first named strip, or the featured products. </summary>
    public string FirstStripLabel => Home.HasNamed ? Home.Named![0].Heading : FeaturedLabel;

    /// <summary> The answer the tests give the home: the two fixed strips, and a copy of the featured tile in each named strip. </summary>
    public string TestFeaturedOf() => Home.HasNamed
        ? TestFeatured[..^2] + ", strips: [" + string.Join(", ", Home.Named!.Select((s, i) => "{ name: '" + s.Heading.Replace("'", "") + "', products: [" + (i == 0 ? "{ id: 2, title: 'Romex 12-2', code: 'NM-B-12/2', maker: 'Southwire', picture: null }" : "") + "] }")) + "] }"
        : TestFeatured;

    public bool Menu => Home.Menu;

    public bool Manufacturers => Home.Manufacturers;

    public bool Strips => Home.Strips;

    public bool Availability => Home.Availability;

    public bool Carousel => Home.Carousel;

    public bool Picks => Home.Picks;

    public bool QuickPanel => Home.QuickPanel;

    public bool PageStrips => Home.PageStrips;

    /// <summary> Whether the home has a page of its own (the strips, or the manufacturers to link to). </summary>
    public bool HasHome => Strips || Manufacturers;

    public string ListAddress => $"/{Route}";

    /// <summary> The start of the address of the product list for one manufacturer: the Manufacturer facet when the list has it, else a keyword search; the name is added after it, escaped. </summary>
    public string MakerAddress => MakerFacet ? $"{ListAddress}?facet={Uri.EscapeDataString(CatalogMakerWriter.Name + ":")}" : $"{ListAddress}?find=";

    /// <summary> The home of a stack for the templates that do not see the tables (the shell): the database the generator remembered, read for the screens of the stack. </summary>
    public static CatalogHomeView? For(ProjectSettings project, string stack) =>
        project.StorefrontHome && Rate.RatePlan.Remembered(project) is { } database ? For(database.ScreenTables(project, stack), project) : null;

    /// <summary> The first screen with a home; null when there is none. </summary>
    public static CatalogHomeView? For(IEnumerable<TableModel> screens, ProjectSettings project)
    {
        foreach (var table in screens)
            if (CatalogPlan.ForProduct(table, project) is { Home: { } home } shape)
                return new CatalogHomeView(table, ScreenNames.Route(table.TableName), home, CatalogViewPlan.For(table, project), shape.Controls && shape.Maker is not null);
        return null;
    }
}
