namespace CodeGenNew.Core.Rate;

/// <summary> A rate table (<c>RateTables=ExchangeRate:FromCurrency:ToCurrency:Rate:RateDate</c>): <c>From</c> and <c>To</c> are the text columns of the two currencies, <c>Rate</c> what one unit of <c>From</c> is worth in
/// <c>To</c> and <c>Day</c> the day the rate holds from. </summary>
public sealed record RateShape(TableModel Table, ColumnModel Key, ColumnModel From, ColumnModel To, ColumnModel Rate, ColumnModel Day);
