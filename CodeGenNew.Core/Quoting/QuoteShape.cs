namespace CodeGenNew.Core.Quoting;

/// <summary> A quote (seller side, <c>QuoteTables</c>) or a quotation of a request for quotation (buyer side, <c>RfqTables</c>): a party, a revision number, a status, a validity date, lines with a price, and the order it becomes when it is accepted.
/// <see cref="Buyer"/> says which side. A seller's lines name an item and a quantity; a buyer's lines name the request line they price. </summary>
public sealed record QuoteShape(bool Buyer, TableModel Table, ColumnModel Key, ColumnModel Party, TableModel PartyTable, ColumnModel PartyKey, ColumnModel? PartyName, ColumnModel Revision, ColumnModel Status,
    ColumnModel? ValidUntil, ColumnModel? AcceptedOn, ColumnModel? Currency, ColumnModel? Previous, ColumnModel? OrderLink,
    TableModel Line, ColumnModel LineKey, ColumnModel LineQuote, ColumnModel LinePrice, ColumnModel? LineItem, ColumnModel? LineQuantity, ColumnModel? LineRequest,
    TableModel ItemTable, ColumnModel ItemKey, QuoteOrderShape Order, QuoteRequestShape? Request)
{
    /// <summary> Which side of the trade the entry is. </summary>
    public string Side => Buyer ? "buyer" : "seller";

    /// <summary> The customer of a seller quote may be left empty, as it is on a request a visitor made, until a person chooses one. </summary>
    public bool PartyOptional => Party.IsNullable;
}
