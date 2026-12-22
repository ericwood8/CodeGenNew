using System.Data;
using CodeGenNew.Core;

namespace CodeGenNew.Tests.Shapes;

/// <summary> A name / active table with many columns of its own (a product) gets a screen by default in React; a short one (a status) does not. </summary>
[TestClass]
public class BusinessNameActiveScreensTests
{
    private static ColumnModel Key(string name) => Sample.Column(name, SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1);

    private static DatabaseModel Shop()
    {
        var product = Sample.Table("Product", [Key("ProductId"),
            Sample.Column("Name", SqlDbType.NVarChar, characters: 100, ordinal: 2), Sample.Column("IsActive", SqlDbType.Bit, ordinal: 3),
            Sample.Column("Sku", SqlDbType.VarChar, characters: 30, ordinal: 4), Sample.Column("Description", SqlDbType.NVarChar, characters: 200, nullable: true, ordinal: 5),
            Sample.Column("ListPrice", SqlDbType.Decimal, nullable: true, ordinal: 6), Sample.Column("Weight", SqlDbType.Decimal, nullable: true, ordinal: 7),
            Sample.Column("Notes", SqlDbType.NVarChar, characters: 200, nullable: true, ordinal: 8)], []);
        var status = Sample.Table("ProductStatus", [Key("ProductStatusId"),
            Sample.Column("Name", SqlDbType.NVarChar, characters: 50, ordinal: 2), Sample.Column("IsActive", SqlDbType.Bit, ordinal: 3)], []);
        var plain = Sample.Table("Warehouse", [Key("WarehouseId"), Sample.Column("City", SqlDbType.NVarChar, characters: 50, ordinal: 2), Sample.Column("Region", SqlDbType.NVarChar, characters: 50, ordinal: 3)], []);
        return new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [product, status, plain] };
    }

    private static ProjectSettings Project(params (string Key, string Value)[] more)
    {
        var values = new Dictionary<string, string> { ["ProjectName"] = "Shop", ["AccessMode"] = "Ef" };
        foreach (var (key, value) in more)
            values[key] = value;
        return ProjectSettings.FromValues(values);
    }

    [TestMethod]
    public void A_wide_name_and_active_table_has_a_react_screen_and_a_short_one_does_not()
    {
        var names = Shop().ScreenTables(Project(), "React").Select(t => t.TableName).ToList();
        CollectionAssert.AreEquivalent(new[] { "Product", "Warehouse" }, names);
    }

    [TestMethod]
    public void Other_stacks_and_a_Screens_list_are_left_as_they_were()
    {
        CollectionAssert.AreEquivalent(new[] { "Warehouse" }, Shop().ScreenTables(Project(), "Angular").Select(t => t.TableName).ToList());
        CollectionAssert.AreEquivalent(new[] { "Warehouse" }, Shop().ScreenTables(Project()).Select(t => t.TableName).ToList());
        CollectionAssert.AreEquivalent(new[] { "ProductStatus" }, Shop().ScreenTables(Project(("Screens", "ProductStatus")), "React").Select(t => t.TableName).Where(n => n == "ProductStatus").ToList());
    }
}
