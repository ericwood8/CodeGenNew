namespace CodeGenNew.Core.Traceability;

/// <summary> <c>RelationTables=ItemRelation</c> resolved: a table of related items (two keys to the same item table and, optionally, the kind of relation). </summary>
public sealed record RelationShape(TableModel Table, ColumnModel Key, ColumnModel Item, ColumnModel Related, ColumnModel? Type);
