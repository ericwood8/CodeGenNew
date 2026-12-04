namespace CodeGenNew.Core.Payment;

/// <summary> <c>BankAccountTables=Table[:IbanColumn[:AccountColumn[:RoutingColumn]]]</c>: a save is refused unless the row holds a valid IBAN or an account number with a valid routing number. </summary>
public sealed record BankAccountShape(TableModel Table, ColumnModel Key, ColumnModel? Iban, ColumnModel? Account, ColumnModel? Routing);
