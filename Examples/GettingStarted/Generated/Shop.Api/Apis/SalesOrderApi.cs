namespace Shop.Api.Apis;

using System.Linq.Expressions;

/// <summary> The API of SalesOrder: the endpoints and their answers are CrudApi's (Apis/CrudApi.cs). To change how this table behaves, override a member of that base here; a normal generator run then keeps your file, unless you choose to overwrite edits. </summary>
public class SalesOrderApi : CrudApi<SalesOrder, SalesOrderRepo>
{
    protected override SalesOrderRepo NewRepo(ShopContext context) => new(context);

    protected override Expression<Func<SalesOrder, int>> Key => c => c.SalesOrderId;

    protected override Expression<Func<SalesOrder, DateTime>> NewestFirst => c => c.OrderDate;

    protected override bool CanClone => true;

    protected override Task<int> CloneAsync(SalesOrderRepo repo, int id) => repo.CloneAsync(id);
}
