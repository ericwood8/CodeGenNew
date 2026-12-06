using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Cart;

namespace CodeGenNew.Tests.Shapes;

/// <summary> BranchTables and SupportMessageTable: Contact Us in the three APIs and the three web front ends; off, nothing is written. </summary>
[TestClass]
public class ContactTests
{
    private static ColumnModel Key(string name) => Sample.Column(name, SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1);

    private static ColumnModel Text(string name, int ordinal, int characters = 60, bool nullable = true) => Sample.Column(name, SqlDbType.VarChar, characters: characters, nullable: nullable, ordinal: ordinal);

    private static DatabaseModel Shop(bool created = true, bool extraRequired = false, bool subject = true)
    {
        var branch = Sample.Table("Branch", [Key("BranchId"), Text("Name", 2, nullable: false), Text("Address", 3), Text("Hours", 4), Text("Phone", 5), Text("Email", 6), Text("MapUrl", 7)], []);
        var message = new List<ColumnModel> { Key("SupportMessageId"), Text("Name", 2, 30, false), Text("Email", 3, 60, false), Text("Message", 4, 100, false) };
        if (subject)
            message.Add(Text("Subject", 5, 20));
        if (created)
            message.Add(Sample.Column("CreatedOn", SqlDbType.DateTime, nullable: false, ordinal: 6));
        if (extraRequired)
            message.Add(Text("Topic2", 7, 20, false));
        return new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [branch, Sample.Table("SupportMessage", message, [])] };
    }

    private static ProjectSettings Project(bool branches = true, bool messages = true, bool auth = false) => ProjectSettings.FromValues(new Dictionary<string, string>
    {
        ["ProjectName"] = "Shop", ["AccessMode"] = "Ef", ["BranchTables"] = branches ? "Branch" : "", ["SupportMessageTable"] = messages ? "SupportMessage" : "", ["ApiAuth"] = auth ? "true" : "false",
    });

    private static string Flat(string text) => text.Replace("\r\n", "\n");

    [TestMethod]
    public void The_plan_finds_the_branch_columns_and_the_message_columns_by_name()
    {
        var shape = ContactPlan.For(Shop(), Project())!;
        Assert.AreEqual("MapUrl", shape.Branch!.Map!.Name);
        Assert.AreEqual("Hours", shape.Branch.Hours!.Name);
        Assert.AreEqual("Email", shape.Support!.Email.Name);
        Assert.AreEqual("Message", shape.Support.Message.Name);
        Assert.AreEqual("CreatedOn", shape.Support.Created!.Name);
        Assert.IsNull(ContactPlan.For(Shop(), Project(false, false)));
        Assert.IsNull(ContactPlan.For(Shop(), Project(messages: false))!.Support);
        Assert.IsNull(ContactPlan.For(Shop(), Project(branches: false))!.Branch);
    }

    [TestMethod]
    public void A_table_the_form_cannot_fill_is_refused()
    {
        string problems = string.Join(" ", ContactPlan.Problems(Shop(extraRequired: true), Project()));
        StringAssert.Contains(problems, "Topic2");
        Assert.IsNull(ContactPlan.For(Shop(extraRequired: true), Project()));
        StringAssert.Contains(string.Join(" ", ContactPlan.Problems(Shop(), ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop", ["BranchTables"] = "Nothing" }))), "not a table");
    }

    [TestMethod]
    public void The_aspnet_routes_read_the_branches_and_store_a_trimmed_cut_message()
    {
        var shape = ContactPlan.For(Shop(), Project())!;
        string text = Flat(ContactWriter.File(shape, Project(), "ShopContext", []));
        StringAssert.Contains(text, "app.MapGet(\"/api/contact\", ReadAsync)");
        StringAssert.Contains(text, "app.MapPost(\"/api/contact\", SendAsync)");
        StringAssert.Contains(text, "Cut(body.Name, 30)");
        StringAssert.Contains(text, "Cut(body.Message, 100)");
        StringAssert.Contains(text, "return Invalid(\"Message is required.\")");
        StringAssert.Contains(text, "CreatedOn = DateTime.Now");
        Assert.IsFalse(text.Contains("AllowAnonymous"), "without a sign-in there is nothing to allow");
        StringAssert.Contains(Flat(ContactWriter.File(shape, Project(auth: true), "ShopContext", [])), ".AllowAnonymous()");
        string readOnly = Flat(ContactWriter.File(ContactPlan.For(Shop(), Project(messages: false))!, Project(messages: false), "ShopContext", []));
        Assert.IsFalse(readOnly.Contains("MapPost") || readOnly.Contains("SendAsync"), "with no message table there is no form route");
    }

    [TestMethod]
    public void The_python_routes_read_the_branches_and_store_a_trimmed_cut_message()
    {
        var shape = ContactPlan.For(Shop(), Project())!;
        string text = Flat(PythonContact.File(shape, Project()));
        StringAssert.Contains(text, "@router.get(\"/api/contact\"");
        StringAssert.Contains(text, "@router.post(\"/api/contact\", status_code=201");
        StringAssert.Contains(text, "cut(body.message, 100)");
        StringAssert.Contains(text, "raise invalid(\"Message is required.\")");
        StringAssert.Contains(Flat(PythonContact.File(shape, Project(auth: true))), "@public_router.get(");
        Assert.IsFalse(Flat(PythonContact.File(ContactPlan.For(Shop(), Project(messages: false))!, Project(messages: false))).Contains("send_contact"));
    }

    [TestMethod]
    public void The_rust_routes_read_the_branches_and_store_a_trimmed_cut_message()
    {
        var shape = ContactPlan.For(Shop(), Project())!;
        string text = Flat(RustContact.File(shape, Shop(), Project()));
        StringAssert.Contains(text, "get(read_contact).post(send_contact)");
        StringAssert.Contains(text, "cut(body.message.as_deref(), 100)");
        StringAssert.Contains(text, "INSERT INTO");
        StringAssert.Contains(Flat(RustContact.File(shape, Shop(), Project(auth: true))), "pub fn public_router()");
        Assert.IsFalse(Flat(RustContact.File(ContactPlan.For(Shop(), Project(messages: false))!, Shop(), Project(messages: false))).Contains("send_contact"));
    }

    [TestMethod]
    public void The_pages_are_written_for_the_three_web_front_ends()
    {
        StringAssert.Contains(ContactScreens.ReactPage("api"), "contactApi.send(");
        StringAssert.Contains(ContactScreens.AngularComponent(), "this.http.post('/api/contact'");
        StringAssert.Contains(ContactScreens.BlazorPageText("Shop"), "@page \"/contact\"");
        StringAssert.Contains(ContactScreens.BlazorClientText("Shop"), "PostAsJsonAsync(\"/api/contact\"");
    }
}
