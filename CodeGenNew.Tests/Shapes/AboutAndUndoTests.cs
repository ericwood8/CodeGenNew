using System.Data;
using CodeGenNew.Core;

namespace CodeGenNew.Tests.Shapes;

/// <summary> The About page every app has and the Undo of a delete on a plain list screen. </summary>
[TestClass]
public class AboutAndUndoTests
{
    private static ProjectSettings Project(params (string Key, string Value)[] more) =>
        ProjectSettings.FromValues(new Dictionary<string, string>(more.Select(p => KeyValuePair.Create(p.Key, p.Value))) { ["ProjectName"] = "Shop" });

    private static TableModel Plain(bool identity = true) => Sample.Table("Product",
    [
        Sample.Column("ProductId", SqlDbType.Int, primaryKey: true, identity: identity, ordinal: 1),
        Sample.Column("Name", SqlDbType.VarChar, characters: 40, ordinal: 2),
    ], []);

    [TestMethod]
    public void The_about_page_names_the_application_its_version_and_the_generator_on_every_stack()
    {
        var project = Project();
        foreach (string page in new[] { AboutScreens.ReactPage(project), AboutScreens.AngularComponent(project), AboutScreens.BlazorPage(project), AboutScreens.DesktopPage("Shop.Views", project) })
        {
            StringAssert.Contains(page, "Shop");
            StringAssert.Contains(page, AboutScreens.Version);
            StringAssert.Contains(page, AboutScreens.Generator);
            StringAssert.Contains(page, AboutScreens.Title);
        }
        StringAssert.Contains(AboutScreens.BlazorPage(project), "@page \"/about\"");
        StringAssert.Contains(AboutScreens.DesktopPage("Shop.Views", project), "namespace Shop.Views;");
    }

    [TestMethod]
    public void Undo_of_a_delete_is_offered_for_a_plain_table_with_a_generated_whole_number_key()
    {
        Assert.IsTrue(UndoScreens.Applies(Plain(), Project()));
        Assert.IsFalse(UndoScreens.Applies(Plain(identity: false), Project()), "a typed key cannot be saved again as a new row");
        Assert.IsFalse(UndoScreens.Applies(Plain(), Project(("NoCloneTables", "Product"))));
    }
}
