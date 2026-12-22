using CodeGenNew.Core.Shipping;

namespace CodeGenNew.Core.Cart;

/// <summary> The words, problem types and route of guest order tracking, the same in every stack. </summary>
public static class OrderTrackWords
{
    public const string Route = "order-track";
    public const string Path = "/api/" + Route;
    public const string NumberParameter = "number";
    public const string EmailParameter = "email";
    public const string UnknownType = ProblemTypes.Prefix + "order-track-unknown";
    public const string UnknownTitle = "Not found";
    public const string Unknown = "No order matches that number and email.";
    public const string InvalidType = ProblemTypes.Prefix + "order-track-invalid";
    public const string InvalidTitle = "Not a valid request";
    public const string Invalid = "Give the order number and the email.";
}

/// <summary> Guest order tracking (<c>OrderTrackEmail</c>): the order found by its number and the email of its customer, the lines of the order and its shipments.
/// <c>Shipment</c> is the shipment table of the order table (<c>ShipmentTables</c>), when there is one. </summary>
public sealed record OrderTrackShape(CartShape Cart, CartOrderShape Orders, ColumnModel Number, TableModel BuyerTable, ColumnModel BuyerKey, ColumnModel Email, ShipmentShape? Shipment, ColumnModel? Description)
{
    /// <summary> Whether a number a guest types is read as a whole number before it is compared. </summary>
    public bool NumberIsInteger => Number.IsIntegerColumn;

    public bool NumberIsText => Number.CSharpBase() == "string";
}

public static class OrderTrackPlan
{
    public static bool IsListed(ProjectSettings project) => project.OrderTrackEmail.Length > 0 || project.OrderTrackNumber.Length > 0;

    public static OrderTrackShape? For(DatabaseModel database, ProjectSettings project) =>
        IsListed(project) && CartPlan.For(database, project) is { Orders: not null } cart ? Resolve(cart, database, project, out _) : null;

    public static List<string> Problems(DatabaseModel database, ProjectSettings project)
    {
        if (!IsListed(project))
            return [];
        if (project.OrderTrackEmail.Length == 0)
            return ["OrderTrackNumber needs OrderTrackEmail."];
        if (CartPlan.For(database, project) is not { Orders: not null } cart)
            return ["OrderTrackEmail needs CartTable and the order tables (CartOrderTable)."];
        if (cart.Tenanted)
            return ["OrderTrackEmail does not work with tenants: a guest has no tenant."];
        Resolve(cart, database, project, out string? problem);
        return problem is null ? [] : [problem];
    }

    private static OrderTrackShape? Resolve(CartShape cart, DatabaseModel database, ProjectSettings project, out string? problem)
    {
        problem = null;
        var orders = cart.Orders!;
        var email = cart.BuyerTable.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(project.OrderTrackEmail));
        if (email is null || email.CSharpBase() != "string")
        {
            problem = $"OrderTrackEmail: {cart.BuyerTable.TableName} has no text column {project.OrderTrackEmail}.";
            return null;
        }
        var number = project.OrderTrackNumber.Length == 0 ? orders.Number ?? orders.Key : orders.Table.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(project.OrderTrackNumber));
        if (number is null || !(number.IsIntegerColumn || number.CSharpBase() == "string"))
        {
            problem = $"OrderTrackNumber: {orders.Table.TableName} has no whole number or text column {project.OrderTrackNumber}.";
            return null;
        }
        var shipment = ShipmentPlan.All(database, project).FirstOrDefault(s => s.OrderTable.TableName.EqualsIgnoreCase(orders.Table.TableName));
        var description = orders.Copies.Select(c => c.Target).FirstOrDefault(c => cart.Description is not null && c.Name.EqualsIgnoreCase(cart.Description.Name));
        return new OrderTrackShape(cart, orders, number, cart.BuyerTable, cart.BuyerKey, email, shipment, description);
    }
}
