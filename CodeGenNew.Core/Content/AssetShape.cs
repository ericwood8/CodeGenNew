namespace CodeGenNew.Core.Content;

/// <summary> A table the project lists in <c>AssetTables</c>: the row describes a stored file (its key in the store, the name it had, its type and size) and never holds the bytes. <c>Url</c> (optional) holds the address
/// of the download route. </summary>
public sealed record AssetShape(TableModel Table, ColumnModel Key, ColumnModel StorageKey, ColumnModel FileName, ColumnModel MimeType, ColumnModel Size, ColumnModel? Url, bool CreatesRows = true);
