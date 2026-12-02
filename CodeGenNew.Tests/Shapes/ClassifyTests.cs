using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Python;
using CodeGenNew.Core.Rate;
using CodeGenNew.Core.Rust;
using CodeGenNew.Core.Traceability;

namespace CodeGenNew.Tests.Shapes;

/// <summary> RelationTables and ClassificationTables: related items that are not the same item and are recorded once, and the items of a commodity code with the categories under it. </summary>
[TestClass]
public class ClassifyTests
{
    private static TableModel Item() => Sample.Table("Item",
    [
        Sample.Column("ItemId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("ItemNumber", SqlDbType.VarChar, characters: 30, ordinal: 2),
    ], []);

    private static TableModel Relation() => Sample.Table("ItemRelation",
    [
        Sample.Column("ItemRelationId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("ItemId", SqlDbType.Int, ordinal: 2),
        Sample.Column("RelatedItemId", SqlDbType.Int, ordinal: 3),
        Sample.Column("RelationType", SqlDbType.VarChar, characters: 12, ordinal: 4),
    ], [Sample.ForeignKey("ItemId", "Item", "ItemId"), Sample.ForeignKey("RelatedItemId", "Item", "ItemId")]);

    private static TableModel Scheme() => Sample.Table("ClassificationScheme",
    [
        Sample.Column("ClassificationSchemeId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("Code", SqlDbType.VarChar, characters: 20, ordinal: 2),
        Sample.Column("Name", SqlDbType.VarChar, characters: 80, ordinal: 3),
    ], []);

    private static TableModel Category() => Sample.Table("ClassificationCategory",
    [
        Sample.Column("ClassificationCategoryId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("ClassificationSchemeId", SqlDbType.Int, ordinal: 2),
        Sample.Column("ParentCategoryId", SqlDbType.Int, nullable: true, ordinal: 3),
        Sample.Column("Code", SqlDbType.VarChar, characters: 20, ordinal: 4),
        Sample.Column("Name", SqlDbType.VarChar, characters: 120, ordinal: 5),
    ], [Sample.ForeignKey("ClassificationSchemeId", "ClassificationScheme", "ClassificationSchemeId"), Sample.ForeignKey("ParentCategoryId", "ClassificationCategory", "ClassificationCategoryId")]);

    private static TableModel Link() => Sample.Table("ItemClassification",
    [
        Sample.Column("ItemId", SqlDbType.Int, primaryKey: true, ordinal: 1),
        Sample.Column("ClassificationCategoryId", SqlDbType.Int, primaryKey: true, ordinal: 2),
    ], [Sample.ForeignKey("ItemId", "Item", "ItemId"), Sample.ForeignKey("ClassificationCategoryId", "ClassificationCategory", "ClassificationCategoryId")]);

    private static DatabaseModel Database() => new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [Item(), Relation(), Scheme(), Category(), Link()] };

    private static ProjectSettings Project() =>
        ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop", ["RelationTables"] = "ItemRelation", ["ClassificationTables"] = "ItemClassification", ["AccessMode"] = "Ef" });

    [TestMethod]
    public void The_relation_and_the_category_with_its_scheme_and_tree_are_found_by_name_and_key()
    {
        var database = Database();
        var project = Project();
        var relation = ClassifyPlan.ForRelation(database.Tables.Single(t => t.TableName == "ItemRelation"), project, database)!;
        Assert.AreEqual("ItemId", relation.Item.Name);
        Assert.AreEqual("RelatedItemId", relation.Related.Name);
        Assert.AreEqual("RelationType", relation.Type!.Name);
        var category = ClassifyPlan.ForCategory(database.Tables.Single(t => t.TableName == "ClassificationCategory"), project, database)!;
        Assert.AreEqual("ItemClassification", category.Link.TableName);
        Assert.AreEqual("ItemId", category.LinkItem.Name);
        Assert.AreEqual("Code", category.Code.Name);
        Assert.AreEqual("ParentCategoryId", category.Parent!.Name);
        Assert.AreEqual("ClassificationScheme", category.SchemeTable!.TableName);
        Assert.HasCount(0, ClassifyPlan.Problems(database, project));
    }

    [TestMethod]
    public void A_missing_table_or_a_link_without_a_category_with_a_code_is_a_problem()
    {
        var missing = ClassifyPlan.Problems(Database(), ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop", ["RelationTables"] = "Nothing", ["ClassificationTables"] = "Item" }));
        Assert.HasCount(2, missing);
        StringAssert.Contains(missing[0], "RelationTables");
        StringAssert.Contains(missing[1], "ClassificationTables");
    }

    [TestMethod]
    public void The_rules_are_written_once_and_the_routes_use_them()
    {
        var database = Database();
        var project = Project();
        var relation = ClassifyPlan.ForRelation(database.Tables.Single(t => t.TableName == "ItemRelation"), project, database)!;
        var category = ClassifyPlan.ForCategory(database.Tables.Single(t => t.TableName == "ClassificationCategory"), project, database)!;
        string context = TraceWriter.Context([], [], [relation], [category], "ShopContext");
        StringAssert.Contains(context, "public static class ItemRelationRules");
        StringAssert.Contains(context, "public static class ClassificationCategoryClassified");
        StringAssert.Contains(context, ClassifyWords.SelfType);
        StringAssert.Contains(context, ClassifyWords.TakenType);
        StringAssert.Contains(context, "ChangeTracker.Entries<ItemRelation>");
        StringAssert.Contains(ClassifyWriter.MapLines(category, "ShopContext"), ClassifyPlan.ClassifiedRoute);
    }

    [TestMethod]
    public void The_python_and_rust_stacks_have_the_check_and_the_route()
    {
        var database = Database();
        var project = Project();
        var relation = ClassifyPlan.ForRelation(database.Tables.Single(t => t.TableName == "ItemRelation"), project, database)!;
        var category = ClassifyPlan.ForCategory(database.Tables.Single(t => t.TableName == "ClassificationCategory"), project, database)!;
        StringAssert.Contains(PythonClassifyWriter.RelationHelpers(PythonClassifyWriter.RelationFor(relation, project)!), "def check_relation");
        StringAssert.Contains(PythonClassifyWriter.CategoryRoutes(PythonClassifyWriter.CategoryFor(category, project)!, "", ""), "def classified_items");
        var dialect = CodeGenNew.Core.Sql.DialectInfo.For(SqlDialect.Sqlite);
        StringAssert.Contains(RustClassifyWriter.RelationCode(RustClassifyWriter.RelationFor(relation, project, dialect)!), "async fn check_relation");
        StringAssert.Contains(RustClassifyWriter.CategoryCode(RustClassifyWriter.CategoryFor(category, project, dialect)!), "async fn classified_items");
    }

    [TestMethod]
    public void Every_screen_has_the_find_items_box_on_the_category_list()
    {
        var database = Database();
        var project = Project();
        RatePlan.Remember(database, project);
        var box = TraceScreens.Of(database.Tables.Single(t => t.TableName == "ClassificationCategory"), project)!;
        Assert.IsNull(TraceScreens.Of(database.Tables.Single(t => t.TableName == "ItemRelation"), project));
        foreach (var lines in new[] { TraceScreens.ReactBox(box), TraceScreens.AngularBox(box), TraceScreens.BlazorBox(box) })
            StringAssert.Contains(string.Join("\n", lines), TraceScreens.ItemsCaption);
        StringAssert.Contains(string.Join("\n", TraceScreens.ReactApiLines(box)), "/classified?code=");
        StringAssert.Contains(string.Join("\n", TraceScreens.CsClientLines(box, "/api/classificationcategories")), "ClassifiedItemsAsync");
        StringAssert.Contains(TraceScreens.WinUI3Members(box, "_context"), "ClassificationCategoryClassified.ClassifiedAsync(_context");
        StringAssert.Contains(TraceScreens.DesktopHandlers(box), "OnTraceItemsClick");
    }

    [TestMethod]
    public void The_desktop_name_lookups_do_not_track_rows_so_a_dialog_can_save_the_row_it_opened()
    {
        foreach (string template in new[] { "WinUI3_MasterScreen_v1.tt", "WinUI3_DetailMasterScreen_v1.tt" })
        {
            string text = File.ReadAllText(Repo.Template(template));
            Assert.DoesNotContain(">().ToDictionaryAsync(", text, "a tracked name lookup of the item table clashes with the item the dialog saves");
            StringAssert.Contains(text, ".AsNoTracking().ToDictionaryAsync(");
        }
    }
}
