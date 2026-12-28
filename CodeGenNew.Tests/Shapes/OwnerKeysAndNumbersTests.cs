using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Cart;

namespace CodeGenNew.Tests.Shapes;

/// <summary> The drop-down of the owner column of a composite key, the other product numbers of a cart, and names that are unique only within a parent. </summary>
[TestClass]
public class OwnerKeysAndNumbersTests
{
    private static ColumnModel Key(string name) => Sample.Column(name, SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1);

    private static ColumnModel Number(string name, int ordinal) => Sample.Column(name, SqlDbType.Int, ordinal: ordinal);

    private static ColumnModel Words(string name, int ordinal) => Sample.Column(name, SqlDbType.VarChar, characters: 40, ordinal: ordinal);

    private static ColumnModel Flag(string name, int ordinal) => Sample.Column(name, SqlDbType.Bit, ordinal: ordinal);

    [TestMethod]
    public void The_owner_column_of_a_composite_key_offers_the_owners()
    {
        var customer = Sample.Table("Customer", [Key("Id"), Words("Name", 2)]);
        var address = Sample.Table("CustomerAddress", [Key("Id"), Number("CustomerId", 2), Words("Name", 3)], [Sample.ForeignKey("CustomerId", "Customer", "Id")]);
        var keeper = new ForeignKeyModel
        {
            ConstraintName = "FK_Shipping_Address",
            ReferencingColumns = ["CustomerId", "AddressId"],
            ReferencedSchema = "dbo",
            ReferencedTable = "CustomerAddress",
            ReferencedColumns = ["CustomerId", "Id"],
            ReferencedDisplayColumns = ["Name"],
        };
        var shipping = Sample.Table("Shipping", [Key("Id"), Number("CustomerId", 2), Number("AddressId", 3)], [keeper]);
        var project = ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop" });
        CodeGenNew.Core.Rate.RatePlan.Remember(new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [customer, address, shipping] }, project);

        var parents = FormModel.For(shipping, project).Parents;

        Assert.IsTrue(parents.Any(p => p.ForeignKey.ReferencedTable == "Customer"));
    }

    [TestMethod]
    public void A_name_unique_within_a_parent_is_not_a_name_table()
    {
        List<ColumnModel> columns = [Key("Id"), Number("BranchId", 2), Words("Name", 3), Flag("IsActive", 4)];
        List<ForeignKeyModel> keys = [Sample.ForeignKey("BranchId", "Branch", "Id")];

        Assert.IsFalse(Sample.Table("Catalog", columns, keys, indexes: [new("UQ", true, ["BranchId", "Name"])]).IsNameActiveTable);
        Assert.IsTrue(Sample.Table("Catalog", columns, keys, indexes: [new("UQ", true, ["Name"])]).IsNameActiveTable);
        Assert.IsTrue(Sample.Table("Catalog", columns, keys).IsNameActiveTable);
    }

    [TestMethod]
    public void Quick_order_looks_in_the_searched_numbers_of_the_number_table()
    {
        var type = Sample.Table("NumberType", [Key("Id"), Words("Name", 2), Flag("IsSearched", 3)]);
        var product = Sample.Table("Product", [Key("Id"), Words("ItemNumber", 2), Words("Description", 3), Sample.Column("ListPrice", SqlDbType.Decimal, ordinal: 4)]);
        var numbers = Sample.Table("ProductNumber", [Key("Id"), Number("ProductId", 2), Number("NumberTypeId", 3), Words("Value", 4)],
            [Sample.ForeignKey("ProductId", "Product", "Id"), Sample.ForeignKey("NumberTypeId", "NumberType", "Id")]);
        var customer = Sample.Table("Customer", [Key("Id"), Words("Name", 2)]);
        var cart = Sample.Table("Cart", [Key("Id"), Number("CustomerId", 2), Words("Status", 3)], [Sample.ForeignKey("CustomerId", "Customer", "Id")]);
        var line = Sample.Table("CartItem", [Key("Id"), Number("CartId", 2), Number("ProductId", 3), Number("Quantity", 4), Sample.Column("UnitPrice", SqlDbType.Decimal, ordinal: 5)],
            [Sample.ForeignKey("CartId", "Cart", "Id"), Sample.ForeignKey("ProductId", "Product", "Id")]);
        var database = new DatabaseModel { DatabaseName = "Shop", SchemaName = "dbo", Tables = [type, product, numbers, customer, cart, line] };
        var project = ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["CartTable"] = "Cart", ["CartNumberTable"] = "ProductNumber" });

        string code = CartWriter.File(database, project, "ShopContext", []);

        Expect.Contains(code, "context.Set<ProductNumber>()");
        Expect.Contains(code, "context.Set<NumberType>().Any(t => t.Id == x.NumberTypeId && t.IsSearched == true)");
    }
}
