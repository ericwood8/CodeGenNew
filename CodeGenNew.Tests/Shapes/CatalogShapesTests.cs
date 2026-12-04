using System.Data;
using CodeGenNew.Core;

namespace CodeGenNew.Tests.Shapes;

/// <summary> The tables a catalog is made of, as shape objects of <see cref="TableShapes"/>, and what the table detector suggests for the storefront. </summary>
[TestClass]
public class CatalogShapesTests
{
    private static ColumnModel Key(string name) => Sample.Column(name, SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1);

    private static ColumnModel Text(string name, int ordinal, bool nullable = false) => Sample.Column(name, SqlDbType.VarChar, nullable: nullable, characters: 80, ordinal: ordinal);

    private static DatabaseModel Shop(bool flags = true)
    {
        var category = Sample.Table("Category", [Key("CategoryId"), Text("Name", 2), Sample.Column("ParentId", SqlDbType.Int, nullable: true, ordinal: 3), .. flags ? [Sample.Column("IsFeatured", SqlDbType.Bit, ordinal: 4)] : Array.Empty<ColumnModel>()],
            [Sample.ForeignKey("ParentId", "Category", "CategoryId")]);
        var product = Sample.Table("Product", [Key("ProductId"), Text("CatalogNumber", 2), Text("Name", 3), Text("Manufacturer", 4), Sample.Column("CategoryId", SqlDbType.Int, nullable: true, ordinal: 5), .. flags ? [Sample.Column("IsFeatured", SqlDbType.Bit, ordinal: 6)] : Array.Empty<ColumnModel>()],
            [Sample.ForeignKey("CategoryId", "Category", "CategoryId")]);
        var attributes = Sample.Table("ProductAttribute", [Key("ProductAttributeId"), Sample.Column("ProductId", SqlDbType.Int, ordinal: 2), Text("Name", 3), Text("Value", 4, nullable: true)],
            [Sample.ForeignKey("ProductId", "Product", "ProductId")]);
        var documents = Sample.Table("ProductDocument", [Key("ProductDocumentId"), Sample.Column("ProductId", SqlDbType.Int, ordinal: 2), Text("Name", 3), Text("Url", 4), Text("Kind", 5, nullable: true)],
            [Sample.ForeignKey("ProductId", "Product", "ProductId")]);
        var lines = Sample.Table("ProductOrderLine", [Key("ProductOrderLineId"), Sample.Column("ProductId", SqlDbType.Int, ordinal: 2), Sample.Column("Quantity", SqlDbType.Int, ordinal: 3)],
            [Sample.ForeignKey("ProductId", "Product", "ProductId")]);
        return new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [category, product, attributes, documents, lines] };
    }

    private static ProjectSettings Project(params (string Key, string Value)[] more)
    {
        var values = new Dictionary<string, string>
        {
            ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["FacetTables"] = "ProductAttribute", ["TreeTables"] = "Category:ParentId", ["FacetListControls"] = "true", ["ProductPage"] = "true",
            ["ProductDocuments"] = "ProductDocument", ["StorefrontHome"] = "true", ["FeaturedColumn"] = "IsFeatured", ["PopularFrom"] = "ProductOrderLine",
        };
        foreach (var (key, value) in more)
            values[key] = value;
        return ProjectSettings.FromValues(values);
    }

    [TestMethod]
    public void Each_table_of_the_catalog_has_its_own_shape_object()
    {
        var database = Shop();
        var project = Project();
        TableShapes Of(int table) => TableShapes.For(database.Tables[table], project, database);
        Assert.AreEqual("Product", Of(1).CatalogProduct!.Catalog.Product.TableName);
        Assert.AreEqual("ProductAttribute", Of(2).CatalogAttribute!.Catalog.Attributes.TableName);
        Assert.AreEqual("Category", Of(0).CatalogCategory!.Catalog.Category!.Table.TableName);
        Assert.AreEqual("ProductDocument", Of(3).CatalogDocument!.Catalog.Page!.Documents!.Table.TableName);
        Assert.AreEqual("ProductOrderLine", Of(4).CatalogPopular!.Catalog.Home!.Popular!.Table.TableName);
        Assert.IsNull(Of(1).CatalogAttribute, "the product table is not the attribute table");
        Assert.IsNull(Of(4).CatalogProduct, "a line table is not the product table");
    }

    [TestMethod]
    public void A_project_without_the_settings_gives_no_shape_objects()
    {
        var database = Shop();
        var plain = ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop", ["AccessMode"] = "Ef" });
        foreach (var table in database.Tables)
        {
            var shapes = TableShapes.For(table, plain, database);
            Assert.IsNull(shapes.CatalogProduct);
            Assert.IsNull(shapes.CatalogAttribute);
            Assert.IsNull(shapes.CatalogCategory);
            Assert.IsNull(shapes.CatalogDocument);
            Assert.IsNull(shapes.CatalogPopular);
        }
    }

    [TestMethod]
    public void The_detector_suggests_the_documents_the_popular_lines_and_the_featured_flag()
    {
        var database = Shop();
        var project = Project(("ProductDocuments", ""), ("PopularFrom", ""), ("FeaturedColumn", ""), ("StorefrontHome", "false"));
        var found = DatabaseShapeDetector.Of(database, project).ToList();
        var documents = found.Single(d => d.Suggestion.Setting == "ProductDocuments");
        Assert.AreEqual("ProductDocument", documents.Table);
        Assert.IsTrue(documents.Suggestion.Fits, documents.Suggestion.Text);
        var popular = found.Single(d => d.Suggestion.Setting == "PopularFrom");
        Assert.AreEqual("ProductOrderLine", popular.Suggestion.Item);
        Assert.IsTrue(popular.Suggestion.Fits, popular.Suggestion.Text);
        var featured = found.Single(d => d.Suggestion.Setting == "FeaturedColumn");
        Assert.AreEqual("Product", featured.Table);
        Assert.AreEqual("IsFeatured", featured.Suggestion.Item);
    }

    [TestMethod]
    public void The_detector_does_not_suggest_what_the_project_names_or_a_table_that_is_not_a_catalog_table()
    {
        var found = DatabaseShapeDetector.Of(Shop(), Project()).Select(d => d.Suggestion.Setting).ToList();
        CollectionAssert.DoesNotContain(found, "ProductDocuments");
        CollectionAssert.DoesNotContain(found, "PopularFrom");
        CollectionAssert.DoesNotContain(found, "FeaturedColumn");
        var noFlags = DatabaseShapeDetector.Of(Shop(false), Project(("FeaturedColumn", ""), ("ProductDocuments", ""), ("PopularFrom", ""))).Select(d => d.Suggestion.Setting).ToList();
        CollectionAssert.DoesNotContain(noFlags, "FeaturedColumn");
        var noCatalog = DatabaseShapeDetector.Of(Shop(), ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop", ["AccessMode"] = "Ef" })).Select(d => d.Suggestion.Setting).ToList();
        CollectionAssert.DoesNotContain(noCatalog, "ProductDocuments");
        CollectionAssert.DoesNotContain(noCatalog, "PopularFrom");
    }
}
