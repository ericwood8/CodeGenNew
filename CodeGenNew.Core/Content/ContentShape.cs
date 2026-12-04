namespace CodeGenNew.Core.Content;

/// <summary> A table the project lists in <c>ContentTables</c>: <c>Title</c> is the text the slug is made from, <c>Slug</c> the column that holds it, <c>Status</c> the text column that holds draft, published or archived,
/// and <c>PublishedOn</c> (optional) the stamp set the first time the row is published. </summary>
public sealed record ContentShape(TableModel Table, ColumnModel Key, ColumnModel Title, ColumnModel Slug, ColumnModel Status, ColumnModel? PublishedOn)
{
    /// <summary> The columns the public routes answer (<c>ContentPublicColumns</c>), or null for every column. </summary>
    public IReadOnlyList<ColumnModel>? PublicColumns { get; init; }

    /// <summary> Whether the table is also in <c>RowApprovals</c>: publishing then asks for a second person's approval, and the row waits in the state <c>pending</c>. </summary>
    public bool NeedsApproval { get; init; }

    /// <summary> The tenant column of a tenant-owned table: the public routes read the rows of the tenant the request host names, and a slug is unique within one tenant. </summary>
    public ColumnModel? TenantColumn { get; init; }

    /// <summary> How many characters the slug column holds. </summary>
    public int SlugLength => Slug.CharacterLength > 0 ? Slug.CharacterLength : ContentWords.UnlimitedSlugLength;
}
