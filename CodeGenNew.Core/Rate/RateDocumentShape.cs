namespace CodeGenNew.Core.Rate;

/// <summary> A document that keeps the exchange rate it was written with (<c>RateDocuments=SalesInvoice:CurrencyCode:ExchangeRate:Total:BaseTotal:InvoiceDate</c>): <c>Currency</c> is the currency the amount
/// is in, <c>Rate</c> what one unit of it was worth in the base currency when the row was written, <c>Amount</c> the amount and <c>BaseAmount</c> the amount converted to the base currency. <c>Day</c> is the
/// date the rate is looked up for (null: today). <c>Rates</c> is the first rate table of <c>RateTables</c>. </summary>
public sealed record RateDocumentShape(TableModel Table, ColumnModel Key, ColumnModel Currency, ColumnModel Rate, ColumnModel Amount, ColumnModel BaseAmount, ColumnModel? Day, RateShape Rates, string BaseCurrency);
