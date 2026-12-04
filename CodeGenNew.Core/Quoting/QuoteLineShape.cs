namespace CodeGenNew.Core.Quoting;

/// <summary> The table is the line table of a quote: a write to it is refused once its quote is accepted or superseded. </summary>
public sealed record QuoteLineShape(QuoteShape Quote);
