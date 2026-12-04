namespace CodeGenNew.Core.Manufacturer;

/// <summary> A product addressed by two text columns, the manufacturer code and the manufacturer's catalog number. <c>Others</c> are the product's other numbers (item number, UPC, alternate part number);
/// <c>Numbers</c> is the optional table of old and alternate numbers, whose <c>Link</c> points at the product and whose <c>Value</c> holds the number. <c>Tenant</c> is the tenant column of a tenant-owned product
/// table (the pair is then held once within a tenant), and <c>NumberTenant</c> that of its numbers table. </summary>
public sealed record ManufacturerNumberShape(TableModel Product, ColumnModel Key, ColumnModel Maker, ColumnModel Number, IReadOnlyList<ColumnModel> Others,
    TableModel? Numbers, ColumnModel? Link, ColumnModel? Value, ColumnModel? Tenant = null, ColumnModel? NumberTenant = null);
