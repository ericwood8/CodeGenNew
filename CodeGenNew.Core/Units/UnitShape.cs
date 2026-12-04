using CodeGenNew.Core.Traceability;

namespace CodeGenNew.Core.Units;

/// <summary> <c>UnitTables=ItemUnit</c> resolved: the table of the pack levels of an item (the item, the unit, how many of the base unit one holds and, optionally, which one is the base unit), the unit table with its text code,
/// and the item column that says whether the item can be sold in fractions. </summary>
public sealed record UnitShape(TableModel Table, ColumnModel Key, ColumnModel Item, ColumnModel Unit, TableModel ItemTable, ColumnModel ItemKey, ColumnModel? Fractions, TableModel UnitTable, ColumnModel UnitKey,
    ColumnModel UnitCode, ColumnModel? UnitName, ColumnModel Quantity, ColumnModel? Base, ColumnModel? Gtin = null, ColumnModel? Price = null, Traceability.IdentifierShape? Identifier = null);
