namespace CodeGenNew.Core.OrderQuantity;

/// <summary> The table holds the order rule that the line tables of <see cref="Lines"/> follow. </summary>
public sealed record OrderRuleProductShape(IReadOnlyList<OrderQuantityShape> Lines);
