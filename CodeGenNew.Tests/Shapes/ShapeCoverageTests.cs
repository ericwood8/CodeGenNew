using System.Data;
using System.Reflection;
using CodeGenNew.Core;

namespace CodeGenNew.Tests.Shapes;

/// <summary> Every shape a table can have is listed in <see cref="TableShapes.All"/>, and the table detector suggests the settings that have a name-based signal. </summary>
[TestClass]
public class ShapeCoverageTests
{
    private static ColumnModel Key(string name) => Sample.Column(name, SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1);

    private static ColumnModel Text(string name, int ordinal) => Sample.Column(name, SqlDbType.VarChar, characters: 40, ordinal: ordinal);

    private static ColumnModel Number(string name, int ordinal) => Sample.Column(name, SqlDbType.Int, ordinal: ordinal);

    private static ProjectSettings Project() => ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop", ["AccessMode"] = "Ef" });

    [TestMethod]
    public void Every_shape_property_of_a_table_is_in_the_list_of_all_its_shapes()
    {
        const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Static;
        var listed = ((Type[])typeof(TableShapes).GetField("Known", Private)!.GetValue(null)!).Concat((Type[])typeof(TableShapes).GetField("NeedDatabase", Private)!.GetValue(null)!).ToHashSet();
        var missing = typeof(TableShapes).GetProperties()
            .Where(p => p.PropertyType.IsClass && p.PropertyType != typeof(ColumnModel) && p.PropertyType != typeof(string) && p.PropertyType.IsGenericType == false && p.PropertyType != typeof(IReadOnlyList<object>))
            .Select(p => Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType)
            .Where(t => !listed.Contains(t))
            .Select(t => t.Name)
            .ToList();
        Assert.AreEqual(0, missing.Count, "TableShapes.All leaves out: " + string.Join(", ", missing));
    }

    [TestMethod]
    public void The_detector_suggests_the_relation_and_the_classification_tables_of_items()
    {
        var item = Sample.Table("Item", [Key("ItemId"), Text("Name", 2)]);
        var relation = Sample.Table("ItemRelation", [Key("ItemRelationId"), Number("ItemId", 2), Number("RelatedItemId", 3), Text("RelationType", 4)],
            [Sample.ForeignKey("ItemId", "Item", "ItemId"), Sample.ForeignKey("RelatedItemId", "Item", "ItemId")]);
        var category = Sample.Table("Category", [Key("CategoryId"), Text("Code", 2), Text("Name", 3)]);
        var classification = Sample.Table("ItemClassification", [Key("ItemClassificationId"), Number("ItemId", 2), Number("CategoryId", 3)],
            [Sample.ForeignKey("ItemId", "Item", "ItemId"), Sample.ForeignKey("CategoryId", "Category", "CategoryId")]);
        var database = new DatabaseModel { DatabaseName = "Shop", SchemaName = "dbo", Tables = [item, relation, category, classification] };

        var found = DatabaseShapeDetector.Of(database, Project()).ToList();
        var related = found.Single(d => d.Suggestion.Setting == "RelationTables");
        Assert.AreEqual("ItemRelation", related.Table);
        Assert.IsTrue(related.Suggestion.Fits, related.Suggestion.Text);
        var classified = found.Single(d => d.Suggestion.Setting == "ClassificationTables");
        Assert.AreEqual("ItemClassification", classified.Table);
        Assert.IsTrue(classified.Suggestion.Fits, classified.Suggestion.Text);

        var named = ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["RelationTables"] = "ItemRelation", ["ClassificationTables"] = "ItemClassification" });
        var again = DatabaseShapeDetector.Of(database, named).Select(d => d.Suggestion.Setting).ToList();
        CollectionAssert.DoesNotContain(again, "RelationTables");
        CollectionAssert.DoesNotContain(again, "ClassificationTables");
    }

    [TestMethod]
    public void A_table_with_a_similar_name_but_no_keys_is_not_suggested()
    {
        var plain = Sample.Table("RelationNote", [Key("RelationNoteId"), Text("Note", 2)]);
        var database = new DatabaseModel { DatabaseName = "Shop", SchemaName = "dbo", Tables = [plain] };
        var found = DatabaseShapeDetector.Of(database, Project()).Select(d => d.Suggestion.Setting).ToList();
        CollectionAssert.DoesNotContain(found, "RelationTables");
        CollectionAssert.DoesNotContain(found, "ClassificationTables");
    }
}
