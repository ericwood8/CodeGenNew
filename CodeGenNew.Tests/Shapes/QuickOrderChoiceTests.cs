using System.Data;
using System.Text.RegularExpressions;
using CodeGenNew.Core;
using CodeGenNew.Core.Cart;

namespace CodeGenNew.Tests.Shapes;

/// <summary> QuickOrderChoices: a pasted line whose number names more than one product is answered with the candidates, in every API; off, the answer is the reason only. </summary>
[TestClass]
public class QuickOrderChoiceTests
{
    private static ColumnModel Key(string name) => Sample.Column(name, SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1);

    private static ColumnModel Number(string name, int ordinal) => Sample.Column(name, SqlDbType.Int, ordinal: ordinal);

    private static ColumnModel Words(string name, int ordinal) => Sample.Column(name, SqlDbType.VarChar, characters: 40, ordinal: ordinal);

    private static DatabaseModel Shop()
    {
        var buyer = Sample.Table("Customer", [Key("CustomerId"), Words("Name", 2)], []);
        var item = Sample.Table("Item", [Key("ItemId"), Words("ItemNumber", 2), Words("Description", 3), Sample.Column("ListPrice", SqlDbType.Decimal, ordinal: 4)], []);
        var cart = Sample.Table("Cart", [Key("CartId"), Number("CustomerId", 2), Words("Status", 3)], [Sample.ForeignKey("CustomerId", "Customer", "CustomerId")]);
        var line = Sample.Table("CartItem", [Key("CartItemId"), Number("CartId", 2), Number("ItemId", 3), Number("Quantity", 4), Sample.Column("UnitPrice", SqlDbType.Decimal, ordinal: 5)],
            [Sample.ForeignKey("CartId", "Cart", "CartId"), Sample.ForeignKey("ItemId", "Item", "ItemId")]);
        return new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [buyer, item, cart, line] };
    }

    private static ProjectSettings Project(bool choices) => ProjectSettings.FromValues(new Dictionary<string, string>
    {
        ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["CartTable"] = "Cart", ["QuickOrderChoices"] = choices ? "true" : "false",
    });

    private static string Flat(string text) => text.Replace("\r\n", "\n");

    [TestMethod]
    public void The_setting_is_off_unless_named()
    {
        Assert.IsFalse(Project(false).QuickOrderChoices);
        Assert.IsTrue(Project(true).QuickOrderChoices);
    }

    [TestMethod]
    public void The_aspnet_answer_lists_the_candidates_of_a_held_line()
    {
        string text = Flat(CartWriter.File(Shop(), Project(true), "ShopContext", []));
        StringAssert.Contains(text, "IReadOnlyList<CartChoice>? Choices = null");
        StringAssert.Contains(text, "public sealed record CartChoice(int Product, string Number, string Description, string? Manufacturer);");
        StringAssert.Contains(text, "await HeldChoicesAsync(context, http, found)");
        StringAssert.Contains(text, $".Take({CartWords.ChoiceLimit})");
        string plain = Flat(CartWriter.File(Shop(), Project(false), "ShopContext", []));
        Assert.IsFalse(plain.Contains("CartChoice") || plain.Contains("ChoicesAsync(context, http, found)"), "off, the answer has no candidates");
        StringAssert.Contains(plain, ".Take(2)");
    }

    [TestMethod]
    public void The_python_answer_lists_the_candidates_of_a_held_line()
    {
        string text = Flat(PythonCartWriter.File(Shop(), Project(true)));
        StringAssert.Contains(text, "def held_choices(session: Session, ids: list) -> list:");
        StringAssert.Contains(text, "held[\"choices\"] = held_choices(session, found)");
        StringAssert.Contains(text, $".limit({CartWords.ChoiceLimit})");
        string plain = Flat(PythonCartWriter.File(Shop(), Project(false)));
        Assert.IsFalse(plain.Contains("held_choices") || plain.Contains("\"choices\""), "off, the answer has no candidates");
        StringAssert.Contains(plain, ".limit(2)");
    }

    [TestMethod]
    public void The_rust_answer_lists_the_candidates_of_a_held_line()
    {
        string text = Flat(RustCartWriter.File(Shop(), Project(true)));
        StringAssert.Contains(text, "async fn held_choices(pool: &Pool, ids: &[i64]) -> ApiResult<Vec<Choice>>");
        StringAssert.Contains(text, "choices: Some(choices)");
        StringAssert.Contains(text, $" LIMIT {CartWords.ChoiceLimit}");
        // every place that builds an unmatched line gives the new field
        foreach (Match built in Regex.Matches(text, @"Unmatched \{[^{}]*?reason:[^{}]*?\}"))
            StringAssert.Contains(built.Value, "choices:");
        string plain = Flat(RustCartWriter.File(Shop(), Project(false)));
        Assert.IsFalse(plain.Contains("held_choices") || plain.Contains("choices: None"), "off, the answer has no candidates");
        StringAssert.Contains(plain, " LIMIT 2");
    }
}
