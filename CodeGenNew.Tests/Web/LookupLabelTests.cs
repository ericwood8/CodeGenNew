using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Api;

namespace CodeGenNew.Tests.Web;

/// <summary> A table with no name column gets a drop-down text from the parts the project lists: a key shows its parent's display column. </summary>
[TestClass]
public class LookupLabelTests
{
    private static ProjectSettings Project(params (string Key, string Value)[] values) =>
        ProjectSettings.FromValues(values.Select(v => new KeyValuePair<string, string>(v.Key, v.Value)).Append(new("ProjectName", "Acme")));

    private static TableModel StoredItem() => Sample.Table("StoredItem",
    [
        Sample.Column("StoredItemId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("ProductId", SqlDbType.Int, ordinal: 2),
        Sample.Column("BinLocation", SqlDbType.VarChar, characters: 30, nullable: true, ordinal: 3)
    ],
    [Sample.ForeignKeyToParentOf(500, "ProductId", "Product", "ProductId", "Name")]);

    [TestMethod]
    public void The_listed_parts_make_the_text_of_the_lookup()
    {
        var project = Project(("LookupLabels", "StoredItem=ProductId+BinLocation"));

        Assert.AreEqual("\"\" + c.Product.Name + \" - \" + c.BinLocation", LookupLabel.Expression(StoredItem(), project));
        Assert.AreEqual("\"\" + c.Product.Name + \" - \" + c.BinLocation", CrudApiPlan.For(StoredItem(), project).LookupName);
    }

    [TestMethod]
    public void A_table_the_project_does_not_list_has_no_label()
    {
        Assert.IsNull(LookupLabel.Expression(StoredItem(), Project()));
        Assert.IsNull(LookupLabel.Expression(StoredItem(), Project(("LookupLabels", "StoredItem=Missing"))));
    }

    [TestMethod]
    public void A_desktop_stack_ignores_the_setting()
    {
        Assert.IsNull(Project(("LookupLabels", "StoredItem=ProductId"), ("Stacks", "Api,WinUI3")).LookupLabelParts("StoredItem"));
    }
}
