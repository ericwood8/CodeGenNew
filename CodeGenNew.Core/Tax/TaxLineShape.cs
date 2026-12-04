namespace CodeGenNew.Core.Tax;

/// <summary> A document line that carries the tax rate of its category (<c>TaxLines=InvoiceLine:TaxCategoryId:TaxRate:LineTotal:TaxAmount:TaxCategory:Rate</c>): <c>Category</c> is the key of the category
/// row, <c>Rate</c> the rate copied onto the line (a fraction: 0.08 is 8 percent), <c>Taxable</c> the amount the tax is worked out on and <c>Tax</c> the tax amount. <c>CategoryTable</c> holds the categories, <c>CategoryRate</c>
/// is its rate column (a fraction, so the tax is the taxable amount times it). </summary>
public sealed record TaxLineShape(TableModel Table, ColumnModel Key, ColumnModel Category, ColumnModel Rate, ColumnModel Taxable, ColumnModel Tax, TableModel CategoryTable, ColumnModel CategoryKey, ColumnModel CategoryRate,
    ColumnModel? ValidFrom, ColumnModel? ValidTo, ColumnModel? Day, ColumnModel? Document, ColumnModel? Label, IReadOnlyList<ColumnModel> Groups);
