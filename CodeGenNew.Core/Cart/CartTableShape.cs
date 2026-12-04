namespace CodeGenNew.Core.Cart;

/// <summary> The table is the cart of <see cref="Cart"/>, or (<see cref="IsLine"/>) its line table. </summary>
public sealed record CartTableShape(Cart.CartShape Cart, bool IsLine);
