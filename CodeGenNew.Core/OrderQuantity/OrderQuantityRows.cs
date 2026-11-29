using CodeGenNew.Core.Naming;

namespace CodeGenNew.Core.OrderQuantity;

/// <summary> A child grid edited inside its parent's form whose rows follow an order rule. <c>FromParent</c> is true when the value the price rows are read with is the parent's own key, which a row does not carry
/// until it is saved. </summary>
public sealed record OrderRuleRows(OrderQuantityShape Shape, bool FromParent)
{
    private static string Json(ColumnModel column) => JsonNames.Camel(column.Name);

    /// <summary> The rows of <paramref name="child"/> under the parent they point at with <paramref name="parentColumn"/>, when the product and the quantity are boxes of the row; null otherwise. </summary>
    public static OrderRuleRows? For(ProjectSettings project, string child, string parentColumn, IEnumerable<ColumnModel> editColumns)
    {
        if (OrderQuantityPlan.Remembered(project) is not { } database || database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(child)) is not { } table
            || OrderQuantityPlan.For(table, project, database) is not { } shape)
            return null;
        var boxes = editColumns.Select(c => c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!boxes.Contains(shape.Link.Name) || !boxes.Contains(shape.Quantity.Name))
            return null;
        return new OrderRuleRows(shape, shape.Prices is { } p && p.Context.Name.EqualsIgnoreCase(parentColumn));
    }

    public string LinkJson => Json(Shape.Link);

    public string QuantityJson => Json(Shape.Quantity);

    public string KeyJson => Json(Shape.Key);

    /// <summary> The query part that carries the price context, as a TypeScript template literal piece; <paramref name="row"/> is the line and <paramref name="parentValue"/> the parent's key. </summary>
    public string TsContextQuery(string row, string parentValue)
    {
        if (Shape.Prices is not { } p)
            return "";
        string value = FromParent ? parentValue : $"{row}.{Json(p.Context)}";
        return $"${{{value} ? `&{p.Query}=${{encodeURIComponent({value})}}` : ''}}";
    }
}
