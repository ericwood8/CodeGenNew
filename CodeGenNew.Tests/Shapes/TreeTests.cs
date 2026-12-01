using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Api;
using CodeGenNew.Core.Rust;
using CodeGenNew.Core.Sql;
using CodeGenNew.Core.Trees;

namespace CodeGenNew.Tests.Shapes;

/// <summary> TreeTables: the screens, the desktop checks, the write turns and the Rust tree of a limited table. </summary>
[TestClass]
public class TreeTests
{
    private static TableModel Category(bool key = true) => Sample.Table("Category",
    [
        Sample.Column("CategoryId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("Name", SqlDbType.VarChar, characters: 60, ordinal: 2),
        Sample.Column("ParentCategoryId", SqlDbType.Int, nullable: true, ordinal: 3),
    ], key ? [Sample.ForeignKey("ParentCategoryId", "Category", "CategoryId")] : []);

    private static ProjectSettings Project(string value = "Category:ParentCategoryId:3") =>
        ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop", ["TreeTables"] = value, ["AccessMode"] = "Ef" });

    private static TreeShape Shape(TableModel table, ProjectSettings project) => TreeScreens.For(table, project)!;

    [TestMethod]
    public void Add_child_starts_the_ordinary_new_row_under_the_picked_one()
    {
        var table = Category();
        var project = Project();
        var tree = Shape(table, project);
        StringAssert.Contains(string.Join("\n", TreeScreens.ReactHandlers(tree)), "parentCategoryId: parent");
        StringAssert.Contains(TreeScreens.ReactDialog(tree, "Category", "categoryApi", gated: true), "onAddChild={canWrite ? addChild : undefined}");
        StringAssert.Contains(TreeScreens.AngularDialog(tree, "Category", gated: false), "[maxDepth]=\"3\"");
        StringAssert.Contains(string.Join("\n", TreeScreens.BlazorMembers(tree, "Client", addIsAsync: false)), "row!.ParentCategoryId = (int)parent;");
        StringAssert.Contains(TreeDesktop.LoadedLines(project, table, ""), "ParentCategoryId = start;");
        Assert.IsTrue(TreeDesktop.CanStart(table, project));
        Assert.IsFalse(TreeDesktop.CanStart(Category(key: false), project), "a parent column that is not a key to the table has no drop-down to fill");
    }

    [TestMethod]
    public void The_desktop_repository_makes_the_checks_of_the_API()
    {
        var table = Category();
        var project = Project();
        string repo = string.Join("\n", TreeDesktop.RepoMethods(Shape(table, project), "_context").SelectMany(lines => lines));
        StringAssert.Contains(repo, "const int MaxDepth = 3;");
        StringAssert.Contains(repo, "return \"" + RowShapeWords.UnderItself + "\";");
        StringAssert.Contains(repo, "public Task<bool> HasChildrenAsync(int id)");
        Assert.IsFalse(repo.Contains('§'), repo);
        StringAssert.Contains(TreeDesktop.CheckLines(project, table), "TreeProblemAsync(entity)");
        Assert.AreEqual("", TreeDesktop.CheckLines(Project("Other"), table));
        Assert.IsFalse(TreeDesktop.DialogClass("Shop.Views").Contains('§'));
    }

    [TestMethod]
    public void Each_API_lets_the_writes_of_a_tree_take_turns()
    {
        var table = Category();
        var database = new DatabaseModel { DatabaseName = "Shop", SchemaName = "dbo", Tables = [table] };
        string api = RowShapeWriter.File(database, Project(), "ShopContext", []);
        StringAssert.Contains(api, "TreeGate.Hold(app, \"/api/categories\");");
        StringAssert.Contains(api, "public static async Task<IResult?> CheckTreeAsync(ShopContext context, Category row)");
        Assert.IsFalse(api.Contains('§'), api);
        StringAssert.Contains(TreeGate.PythonRouter, "tree_gate");
        StringAssert.Contains(TreeGate.Rust, "TREE_TURN.lock()");
    }

    [TestMethod]
    public void The_Rust_tree_of_a_limited_table_walks_only_the_rows_the_caller_sees()
    {
        var table = Category();
        var project = Project();
        string code = RustTreeWriter.LimitedCode(Shape(table, project), DialectInfo.For(SqlDialect.Sqlite), "i32", "category_id", "parent_category_id", "name", false,
            "repo::get_all_scoped(pool, &Tenancy::of(&user))", "");
        StringAssert.Contains(code, "repo::get_all_scoped(pool, &Tenancy::of(&user)).await?");
        StringAssert.Contains(code, "async fn check_tree(pool: &Pool, user: &CurrentUser");
        StringAssert.Contains(code, "struct TreeNode");
        Assert.IsFalse(code.Contains('§') || code.Contains("TREE_ROWS"), code);
    }
}
