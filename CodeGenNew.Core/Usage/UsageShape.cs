namespace CodeGenNew.Core.Usage;

/// <summary> A usage ledger table and the columns the routes use: <c>Tenant</c> (the tenant the event is billed to), <c>Kind</c> (what was used: <c>api_calls</c>, <c>storage_gb</c>), <c>Quantity</c> (how many units: a
/// whole number or a decimal such as 3.5 gigabytes; none: each event is one unit) and <c>Occurred</c> (when). </summary>
public sealed record UsageShape(TableModel Table, ColumnModel Key, ColumnModel Tenant, string TenantTable, ColumnModel Kind, ColumnModel? Quantity, ColumnModel Occurred)
{
    /// <summary> Whether the units are fractions (a decimal column), not whole numbers. </summary>
    public bool QuantityIsDecimal => Quantity is { IsIntegerColumn: false };

    /// <summary> The C# of the units of one event over a row <c>x</c>, as a <c>long</c> or a <c>decimal</c>. </summary>
    public string UnitsOf(string row = "x") => Quantity is null ? "1L" : QuantityIsDecimal ? $"{row}.{Quantity.CSharpName()}" : $"(long){row}.{Quantity.CSharpName()}";
}
