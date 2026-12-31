using System.Data;
using CodeGenNew.Core;

namespace CodeGenNew.Tests;

/// <summary> LookupFilters: a payment's order drop-down offers only the chosen customer's orders. </summary>
[TestClass]
public class LookupFilterTests
{
    private static TableModel Payments() => Sample.Table("Payment",
    [
        Sample.Column("Id", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("CustomerId", SqlDbType.Int, ordinal: 2),
        Sample.Column("SalesOrderId", SqlDbType.Int, nullable: true, ordinal: 3)
    ], [Sample.ForeignKey("CustomerId", "Customer", "Id", "Name"), Sample.ForeignKey("SalesOrderId", "SalesOrder", "Id", "OrderNumber")]);

    [TestMethod]
    public async Task The_order_drop_down_lists_the_customers_orders_and_a_new_customer_clears_the_pick()
    {
        var project = ProjectSettings.FromValues([new("ProjectName", "Acme"), new("LookupFilters", "Payment:SalesOrderId:CustomerId")]);

        var result = await Repo.Cache.RunAsync(Repo.Template("TSX_Page_v1.tt"), Payments(), project);

        Assert.IsTrue(result.Success, string.Join(" | ", result.Errors));
        Expect.Contains(result.GeneratedText!, "salesOrderApi.getPage(1, 1000, { customerId: String(owner) })");
        Expect.Contains(result.GeneratedText!, "salesOrders.filter((p) => salesOrderIdChoices.includes(p.id) || p.id === selectedRow.salesOrderId)");
        Expect.Contains(result.GeneratedText!, "customerId: Number(event.target.value), salesOrderId: undefined");
    }

    [TestMethod]
    public async Task The_order_type_ahead_offers_only_the_customers_orders()
    {
        var project = ProjectSettings.FromValues([new("ProjectName", "Acme"), new("LookupFilters", "Payment:SalesOrderId:CustomerId"), new("TypeAheadParents", "SalesOrder")]);

        var result = await Repo.Cache.RunAsync(Repo.Template("TSX_Page_v1.tt"), Payments(), project);

        Assert.IsTrue(result.Success, string.Join(" | ", result.Errors));
        Expect.Contains(result.GeneratedText!, "find={(query) => salesOrderIdChoices.length ? salesOrderApi.getLookup({ ids: salesOrderIdChoices.slice(0, 200) as number[] })");
    }
}
