using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Api;
using CodeGenNew.Core.Manufacturer;

namespace CodeGenNew.Tests.Shapes;

/// <summary> ManufacturerNumberTables: a product addressed by manufacturer code and catalog number. </summary>
[TestClass]
public class ManufacturerNumberTests
{
    private static TableModel Product(bool nullableNumber = false) => Sample.Table("ManufacturerProduct",
    [
        Sample.Column("ManufacturerProductId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("ManufacturerCode", SqlDbType.VarChar, characters: 10, ordinal: 2),
        Sample.Column("CatalogNumber", SqlDbType.VarChar, characters: 40, nullable: nullableNumber, ordinal: 3),
        Sample.Column("ItemNumber", SqlDbType.VarChar, characters: 30, nullable: true, ordinal: 4),
        Sample.Column("Upc", SqlDbType.VarChar, characters: 14, nullable: true, ordinal: 5),
    ], []);

    private static TableModel Numbers() => Sample.Table("ManufacturerProductNumber",
    [
        Sample.Column("ManufacturerProductNumberId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("ManufacturerProductId", SqlDbType.Int, ordinal: 2),
        Sample.Column("NumberType", SqlDbType.VarChar, characters: 20, ordinal: 3),
        Sample.Column("NumberValue", SqlDbType.VarChar, characters: 40, ordinal: 4),
    ], [Sample.ForeignKey("ManufacturerProductId", "ManufacturerProduct", "ManufacturerProductId")]);

    private static DatabaseModel Database(TableModel? product = null) => new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [product ?? Product(), Numbers()] };

    private static ProjectSettings Project(string setting = "ManufacturerProduct") =>
        ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop", ["ManufacturerNumberTables"] = setting, ["AccessMode"] = "Ef" });

    [TestMethod]
    public void The_table_name_is_enough_when_the_columns_have_their_usual_names()
    {
        var database = Database();
        var shape = ManufacturerNumberPlan.For(database.Tables[0], Project(), database)!;
        Assert.AreEqual("ManufacturerCode", shape.Maker.Name);
        Assert.AreEqual("CatalogNumber", shape.Number.Name);
        CollectionAssert.AreEqual(new[] { "ItemNumber", "Upc" }, shape.Others.Select(c => c.Name).ToArray());
        Assert.AreEqual("ManufacturerProductNumber", shape.Numbers!.TableName);
        Assert.AreEqual("NumberValue", shape.Value!.Name);
        Assert.HasCount(0, RowShapePlan.Problems(database, Project()));
        Assert.IsTrue(RowShapePlan.Has(database.Tables[0], Project()));
        Assert.IsNotNull(TableShapes.For(database.Tables[0], Project(), database).ManufacturerNumbers);
        Assert.IsNotNull(TableShapes.For(database.Tables[1], Project(), database).ManufacturerNumberList);
    }

    [TestMethod]
    public void The_test_flags_bring_the_tests_of_the_rule()
    {
        var values = new Dictionary<string, string> { ["ProjectName"] = "Shop", ["ManufacturerNumberTables"] = "ManufacturerProduct", ["PythonTests"] = "true", ["RustTests"] = "true" };
        var names = ProjectSettings.FromValues(values).ImpliedPlanTemplates.ToList();
        CollectionAssert.Contains(names, "PY_TestManufacturerNumbers");
        CollectionAssert.Contains(names, "RS_TestManufacturerNumbers");
        var plan = ManufacturerTestPlan.For(Database(), Project())!;
        Expect.Contains(plan.ProductBody, "\"catalogNumber\": \"\"");
        Expect.Contains(plan.NumberBody!, "\"numberValue\": \"\"");
    }

    [TestMethod]
    [DataRow("Missing", "is not a table of the database")]
    [DataRow("ManufacturerProduct:Description", "two different text columns")]
    [DataRow("ManufacturerProduct:CatalogNumber:CatalogNumber", "two different text columns")]
    [DataRow("ManufacturerProduct:ManufacturerCode:CatalogNumber:Missing", "Missing is not a table of the database")]
    [DataRow("ManufacturerProduct:ManufacturerCode:CatalogNumber:ManufacturerProductNumber:Missing", "needs a text column")]
    public void A_setting_that_cannot_work_is_reported(string setting, string expected)
    {
        var problems = RowShapePlan.Problems(Database(), Project(setting));
        Assert.IsTrue(problems.Any(p => p.Contains(expected)), string.Join(" | ", problems));
    }

    [TestMethod]
    public void A_catalog_number_that_allows_null_is_reported() =>
        Assert.IsTrue(RowShapePlan.Problems(Database(Product(nullableNumber: true)), Project()).Any(p => p.Contains("cannot be NULL")));

    [TestMethod]
    public void The_api_keeps_the_pair_unique_finds_by_any_number_and_redirects()
    {
        string code = RowShapeWriter.File(Database(), Project(), "ShopContext", []);
        Expect.Contains(code, "if (await CheckManufacturerNumberAsync(context, row) is { } makerNumberProblem)");
        Expect.Contains(code, ManufacturerWords.TakenType);
        Expect.Contains(code, "/by-number\", ([FromServices] ShopContext context, [FromQuery] string? value, [FromQuery] string? manufacturer)");
        Expect.Contains(code, "/by-manufacturer/{manufacturer}/{**number}\"");
        Expect.Contains(code, "alternates.Any(n => n.ManufacturerProductId == p.ManufacturerProductId)");
        Expect.Contains(code, "preserveMethod: true");
        Assert.IsTrue(RowShapeWriter.HasSaveCheck(Product(), Project()));
        Assert.IsFalse(CloneShape.CanClone(Product(), Project()));
    }

    [TestMethod]
    public void The_detector_suggests_the_setting_until_it_is_made()
    {
        var database = Database();
        var found = DatabaseShapeDetector.Of(database, ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop" }))
            .Where(d => d.Suggestion.Setting == "ManufacturerNumberTables").ToList();
        Assert.HasCount(1, found);
        Assert.AreEqual("ManufacturerProduct", found[0].Suggestion.Item);
        Assert.IsFalse(DatabaseShapeDetector.Of(database, Project()).Any(d => d.Suggestion.Setting == "ManufacturerNumberTables"));
    }

    [TestMethod]
    public void A_desktop_dialog_runs_the_rule_before_it_saves()
    {
        var database = Database();
        var project = Project();
        ManufacturerNumberPlan.Remember(database, project);
        Expect.Contains(ManufacturerNumberScreens.CheckLines(project, database.Tables[0], "_context"), ManufacturerWords.Taken);
        Expect.Contains(ManufacturerNumberScreens.WinUI3Rows(database.Tables[0], project, "_context"), "ProductsFoundAsync");
    }

    private static TableModel Owned(string name, params IndexModel[] indexes)
    {
        var plain = name == "ManufacturerProduct" ? Product() : Numbers();
        return Sample.Table(name, [.. plain.Columns, Sample.Column("TenantId", SqlDbType.Int, ordinal: 9)],
            [.. plain.ForeignKeys, Sample.ForeignKey("TenantId", "Tenant", "TenantId")], indexes: [.. indexes]);
    }

    private static ProjectSettings TenantProject() => ProjectSettings.FromValues(new Dictionary<string, string>
        { ["ProjectName"] = "Shop", ["ManufacturerNumberTables"] = "ManufacturerProduct", ["AccessMode"] = "Ef", ["ApiAuth"] = "true", ["AuthProvider"] = "Local", ["TenantTable"] = "Tenant" });

    [TestMethod]
    public void A_tenant_owned_pair_is_held_within_its_tenant()
    {
        var database = new DatabaseModel { DatabaseName = "Shop", SchemaName = "dbo", Tables = [Owned("ManufacturerProduct", new IndexModel("UX_Pair", true, ["ManufacturerCode", "CatalogNumber"])), Owned("ManufacturerProductNumber")] };
        var project = TenantProject();
        var shape = ManufacturerNumberPlan.For(database.Tables[0], project, database)!;
        Assert.AreEqual("TenantId", shape.Tenant!.Name);
        Assert.AreEqual("TenantId", shape.NumberTenant!.Name);
        Expect.Contains(ManufacturerNumberPlan.MissingIndexes(database, project).Single(), "three columns");
        Expect.Contains(ManufacturerNumberWriter.Code(shape, "ShopContext", "/api/manufacturerproducts"), "x.TenantId == context.CurrentTenantId && ");
        ManufacturerNumberPlan.Remember(database, project);
        Expect.Contains(ManufacturerNumberScreens.CheckLines(project, database.Tables[0], "_context"), "x.TenantId == _context.CurrentTenantId && ");
        var indexed = new DatabaseModel { DatabaseName = "Shop", SchemaName = "dbo", Tables = [Owned("ManufacturerProduct", new IndexModel("UX_Pair", true, ["TenantId", "ManufacturerCode", "CatalogNumber"])), Owned("ManufacturerProductNumber")] };
        Assert.HasCount(0, ManufacturerNumberPlan.MissingIndexes(indexed, project));
    }

    [TestMethod]
    public void A_numbers_table_outside_the_tenant_is_refused()
    {
        var database = new DatabaseModel { DatabaseName = "Shop", SchemaName = "dbo", Tables = [Owned("ManufacturerProduct"), Numbers()] };
        Expect.Contains(ManufacturerNumberPlan.Problems(database, TenantProject()).Single(), "are not limited alike");
    }
}
