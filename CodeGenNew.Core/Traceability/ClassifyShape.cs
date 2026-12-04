namespace CodeGenNew.Core.Traceability;

/// <summary> <c>ClassificationTables=ItemClassification</c> resolved: the table that puts an item in a category, the category table (its code, its name, its parent when the categories are a tree and its scheme) and the item key. </summary>
public sealed record ClassifyShape(TableModel Link, ColumnModel LinkItem, ColumnModel LinkCategory, TableModel Category, ColumnModel Key, ColumnModel Code, ColumnModel? Name, ColumnModel? Parent,
    ColumnModel? SchemeKey, TableModel? SchemeTable, ColumnModel? SchemeId, ColumnModel? SchemeCode);
