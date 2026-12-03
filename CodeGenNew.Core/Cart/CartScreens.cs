using CodeGenNew.Core.Api;
using CodeGenNew.Core.Naming;

namespace CodeGenNew.Core.Cart;

/// <summary> What a front end needs to know to draw the cart: the routes, the buyer table and the product table whose list gets the "add to cart" bar. </summary>
public sealed record CartScreenPlan(CartShape Shape, string Route, string BuyerRoute, string BuyerWord)
{
    public bool HasOrders => Shape.Orders is not null;
    public bool HasLists => Shape.Lists is not null;
    /// <summary> A product is put in the cart in one of its units (<c>UnitLineTables</c> names the cart item table): the cart lines state the unit and the quantity in it. </summary>
    public bool HasUnits => Shape.Units is not null;
    /// <summary> Signed-in people can be buyers (CartUserBuyerColumn): their picker offers only themselves. </summary>
    public bool HasPerson => Shape.Person is not null;
    /// <summary> The web front ends have a signed-out shop page. </summary>
    public bool HasVisitors { get; init; }
    public string ProductTable => Shape.Product.TableName;
}

/// <summary> The button every row of a list gets: on the product list it adds the product, on the saved list it adds the whole list to the cart of the row's buyer. </summary>
public sealed record CartRowButton(bool IsList, ColumnModel? Buyer);

/// <summary> The words and names of the cart screen, the same in every front end. The page is named "shopping cart" so it does not collide with the screens of a table named Cart. </summary>
public static class CartScreens
{
    public const string Title = "Shopping Cart";
    public const string Path = "shopping-cart";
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
            ? new CartScreenPlan(shape, ApiRequests.Route(shape.Cart), ApiRequests.Route(shape.BuyerTable), CustomerWord(shape)) { HasVisitors = project.WantsVisitorShop && shape.Session is not null }
            : null;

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
