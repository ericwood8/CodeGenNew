namespace CodeGenNew.Core;

/// <summary> A session or token table and the columns the routes use. <c>Ends</c> are the flags and stamps that say a token was used or revoked (a row is active when none is set); without any, ending a token sets its
/// expiry to now. <c>Person</c> is the foreign key to the project's user table, which the sign-out-everywhere route needs. <c>Family</c> groups the tokens of one sign-in, so a token that is used a second time ends
/// the whole family. <c>Anonymous</c> lets the spend route be called without a sign-in. </summary>
public sealed record TokenShape(TableModel Table, ColumnModel Key, ColumnModel Hash, ColumnModel Expiry, IReadOnlyList<ColumnModel> Ends, ColumnModel? Family, ColumnModel? Person, string? PersonTable, string? PersonKey, bool Anonymous)
{
    /// <summary> The column a revoke sets: the one named Revoked..., else the first. </summary>
    public ColumnModel? Revoked => Ends.FirstOrDefault(c => c.Name.StartsWith("Revoked", StringComparison.OrdinalIgnoreCase)) ?? Ends.FirstOrDefault();

    /// <summary> The column a spend sets: the one named Used..., Spent... or Consumed..., else the revoke column. </summary>
    public ColumnModel? Spent => Ends.FirstOrDefault(c => !c.Name.StartsWith("Revoked", StringComparison.OrdinalIgnoreCase)) ?? Revoked;

    public bool RevokedIsFlag => Revoked is { IsBooleanColumn: true };

    public bool SpentIsFlag => Spent is { IsBooleanColumn: true };

    public bool FamilyIsText => Family is { IsStringColumn: true };

    /// <summary> Every column but the hash: what a list may show. </summary>
    public IReadOnlyList<ColumnModel> Shown => Table.Columns.Where(c => c.Name != Hash.Name).ToList();
}
