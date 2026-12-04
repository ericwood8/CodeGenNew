namespace CodeGenNew.Core.Cart;

/// <summary> The table is a saved list table, or (<see cref="IsItem"/>) its item table. </summary>
public sealed record SavedListTableShape(Cart.SavedListShape Lists, bool IsItem);
