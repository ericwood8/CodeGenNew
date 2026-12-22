using CodeGenNew.Core.Api;
using CodeGenNew.Core.Naming;

namespace CodeGenNew.Core.Cart;

/// <summary> What a front end needs to know to draw the cart: the routes, the buyer table and the product table whose list gets the "add to cart" bar. </summary>
public sealed record CartScreenPlan(CartShape Shape, string Route, string BuyerRoute, string BuyerWord)
{
    public bool HasOrders => Shape.Orders is not null;
    public bool HasLists => Shape.Lists is not null;
    /// <summary> The cart has a choice the buyer makes before checkout (the ship method): the page shows a drop-down for it. </summary>
    public bool HasNeeds => Shape.Orders is { Needs.Count: > 0 };
    /// <summary> A product is put in the cart in one of its units (<c>UnitLineTables</c> names the cart item table): the cart lines state the unit and the quantity in it. </summary>
    public bool HasUnits => Shape.Units is not null;
    /// <summary> Signed-in people can be buyers (CartUserBuyerColumn): their picker offers only themselves. </summary>
    public bool HasPerson => Shape.Person is not null;
    /// <summary> The web front ends have a signed-out shop page. </summary>
    public bool HasVisitors { get; init; }
    /// <summary> <c>QuickOrderPage</c>: the quick order page is generated. </summary>
    public bool HasQuickPage { get; init; }
    /// <summary> <c>HomeQuickOrder</c>: the quick order page lets the home page's panel add to its list. </summary>
    public bool HasPanel { get; init; }
    /// <summary> <c>QuickOrderCustomLines</c>: a cart line may have no product. </summary>
    public bool HasCustom => Shape.Custom is not null;
    /// <summary> <c>CartItemNoteColumn</c>: a cart line has a note the buyer writes. </summary>
    public bool HasNote => Shape.Note is not null;
    /// <summary> <c>AvailabilityBadges</c>: a cart line has the availability sentence of the catalog. </summary>
    public bool HasAvailability => Shape.Availability;
    /// <summary> <c>HighlightedPicks</c>: the cart page has a strip of the featured products. </summary>
    public bool HasPicks => Shape.Picks;

    /// <summary> <c>PageStrips</c>: the cart page ends with the named strips of the home. </summary>
    public bool HasPageStrips => Shape.PageStrips;

    /// <summary> <c>HomeCarousel</c>: the Highlighted Picks show a few products at a time. </summary>
    public bool HasCarousel => Shape.Carousel;
    /// <summary> The answer of a quick order may carry candidates (<c>QuickOrderChoices</c>), which the quick order page shows. </summary>
    public bool HasChoiceTypes { get; init; }
    /// <summary> <c>CartLineActions</c>: Remove All, the cart count, the product sort and the notice with View Cart. </summary>
    public bool HasActions { get; init; }
    /// <summary> <c>CartSaveForLater</c>: a line has a Save for Later button. </summary>
    public bool HasSave { get; init; }
    /// <summary> <c>QuickOrderExcel</c>: the quick order page downloads the template and uploads the filled one. </summary>
    public bool HasExcel { get; init; }
    /// <summary> The largest <c>QuickOrderExcel</c> upload in bytes. </summary>
    public int UploadBytes { get; init; }
    public string ProductTable => Shape.Product.TableName;
}

/// <summary> The button every row of a list gets: on the product list it adds the product, on the saved list it adds the whole list to the cart of the row's buyer. </summary>
public sealed record CartRowButton(bool IsList, ColumnModel? Buyer);

/// <summary> The words and names of the cart screen, the same in every front end. The page is named "shopping cart", and the quick order page "quick order entry", so neither collides with the screens of a table named Cart or QuickOrder. </summary>
public static class CartScreens
{
    public const string Title = "Shopping Cart";
    public const string Path = "shopping-cart";
    /// <summary> The browser storage key and window event that carry the cart count to the header. </summary>
    public const string CountKey = "cartCount";
    /// <summary> The text of the cart link in the app header, before its count. </summary>
    public const string HeaderCart = "Cart";
    public const string Customer = "Customer";
    public const string FindCustomer = "Find customer";
    public const string Choose = "Choose a customer";
    public const string Number = "Item number";
    public const string Quantity = "Quantity";
    public const string Unit = "Unit";
    public const string Add = "Add to cart";
    public const string Update = "Update";
    public const string Remove = "Remove";
    public const string Paste = "Quick order";
    public const string PasteHint = "One line each: number, quantity (a tab, a comma or an x between them)";
    public const string PasteButton = "Add these";
    public const string NotAdded = "Not added";
    public const string Order = "Earlier order";
    public const string Reorder = "Reorder";
    public const string SavedList = "Saved list";
    public const string AddAll = "Add all to cart";
    public const string Checkout = "Check out";
    public const string Total = "Total";
    public const string Empty = "The cart is empty.";
    public const string Available = "Available";
    public const string UnitPrice = "Unit price";
    public const string LineTotal = "Line total";
    public const string Description = "Description";
    public const string Added = "Added to the cart.";
    public const string NotAll = "could not be added";
    public const string NoCustomer = "Choose a customer first.";
    public const string Checked = "Order {0} was placed.";
    public const string RemoveAll = "Remove All";
    public const string SaveLater = "Save for Later";
    public const string SortBy = "Sort by";
    public const string SortAdded = "Added";
    public const string SortProduct = "Product";
    public const string CountLines = "lines";
    public const string CountQuantity = "quantity";
    public const string LogInToProceed = "Log in to proceed with order";
    public const string QuickTemplate = "Download template";
    public const string QuickUpload = "Upload file";
    public const string NoteWord = "Note";
    public const string NoteSave = "Save note";
    public const string QuickTitle = "Quick order";
    public const string QuickPath = "quick-order-entry";
    public const string QuickAddToCart = "Add to Cart";
    public const string QuickSummary = "lines, total quantity";
    public const string QuickSelect = "Select";
    public const string QuickAddLine = "Add line";
    public const string QuickBulk = "Paste lines";
    public const string QuickViewCart = "View Cart";
    public const string QuickCall = "Call";
    public const string QuickHeld = "Pick one of these";
    public const string ShopTitle = "Shop";
    public const string ShopPath = "shop";
    public const string ShopSearch = "Search products";
    public const string ShopNone = "No products found.";
    public const string ShopSignIn = "Sign in to check out";
    public const string ShopBrowse = "Browse products without signing in";
    public const string ClaimHint = "You have a cart from before you signed in.";
    public const string ClaimButton = "Add it to this cart";

    /// <summary> The plan of the cart screen; null when the project has no cart or the cart cannot be served. </summary>
    public static CartScreenPlan? For(DatabaseModel database, ProjectSettings project) =>
        CartPlan.For(database, project) is { } shape
            ? new CartScreenPlan(shape, ApiRequests.Route(shape.Cart), ApiRequests.Route(shape.BuyerTable), CustomerWord(shape)) { HasVisitors = project.WantsVisitorShop && shape.Session is not null, HasQuickPage = project.QuickOrderPage, HasPanel = project.HomeQuickOrder, HasActions = project.CartLineActions, HasSave = project.CartSaveForLater && shape.Lists is not null, HasExcel = project.QuickOrderExcel, UploadBytes = project.QuickOrderUploadBytes, HasChoiceTypes = project.QuickOrderChoices || project.QuickOrderPage }
            : null;

    /// <summary> Whether the app header shows the cart link with its count: a cart with <c>CartLineActions</c>. A run that has read the database (<see cref="Remember"/>) checks the cart against it; the shell is written by a command that reads no database, so there the settings decide. </summary>
    public static bool HasHeader(ProjectSettings project) =>
        Known.TryGetValue(project, out var database) ? For(database, project) is { HasActions: true } : project.CartTable.Length > 0 && project.CartLineActions;

    private static string CustomerWord(CartShape shape) => ScreenNames.Label(shape.BuyerTable.TableName);

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ProjectSettings, DatabaseModel> Known = new();

    /// <summary> Keeps the database of a run for the templates that see one table at a time (the product list pages). </summary>
    public static void Remember(DatabaseModel database, ProjectSettings project)
    {
        if (project.CartTable.Length == 0)
            return;
        Known.Remove(project);
        Known.Add(project, database);
    }

    /// <summary> Whether the table is the cart's product table, whose list gets the "add to cart" bar. </summary>
    public static bool IsProductTable(ProjectSettings project, string table) =>
        Known.TryGetValue(project, out var database) && For(database, project) is { } plan && plan.ProductTable.EqualsIgnoreCase(table);

    /// <summary> The button the rows of the table's list get; null for a table that is neither the products nor the saved lists. </summary>
    public static CartRowButton? RowButton(ProjectSettings project, string table)
    {
        if (!Known.TryGetValue(project, out var database) || For(database, project) is not { } plan)
            return null;
        if (plan.ProductTable.EqualsIgnoreCase(table))
            return new CartRowButton(false, null);
        return plan.Shape.Lists is { } lists && lists.List.TableName.EqualsIgnoreCase(table) ? new CartRowButton(true, lists.Buyer) : null;
    }
}
