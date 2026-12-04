namespace CodeGenNew.Core.Api;

/// <summary> A table whose rows are flagged instead of removed (<c>SoftDeleteTables=Customer</c> or <c>Customer:IsRemoved</c>). <c>DeletedOn</c> and <c>DeletedBy</c> are optional and filled when the table has them. </summary>
public sealed record SoftDeleteShape(TableModel Table, ColumnModel Key, ColumnModel Flag, ColumnModel? DeletedOn, ColumnModel? DeletedBy);
