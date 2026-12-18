using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Python;
using CodeGenNew.Core.Reset;
using CodeGenNew.Core.Rust;
using CodeGenNew.Core.Settings;

namespace CodeGenNew.Tests.Shapes;

/// <summary> PasswordResetTable (forgot, remind and reset over a token table, a user table and a mail queue). </summary>
[TestClass]
public class PasswordResetPlanTests
{
    private static ColumnModel C(string name, SqlDbType type, bool nullable = false, bool primaryKey = false, int ordinal = 0, int? characters = null, bool identity = false, string? defaultSql = null) =>
        Sample.Column(name, type, nullable: nullable, primaryKey: primaryKey, ordinal: ordinal, characters: characters, identity: identity, defaultSql: defaultSql);

    private static TableModel Employee(bool email = true) => Sample.Table("Employee",
        new List<ColumnModel>
        {
            C("EmployeeId", SqlDbType.Int, primaryKey: true, ordinal: 1, identity: true), C("Login", SqlDbType.VarChar, ordinal: 2, characters: 30), C("PasswordHash", SqlDbType.VarChar, ordinal: 3, characters: 200, defaultSql: "('x')")
        }.Concat(email ? [C("Email", SqlDbType.VarChar, nullable: true, ordinal: 4, characters: 80)] : []).ToList());

    private static TableModel Reset(bool extraRequired = false) => Sample.Table("PasswordReset",
        new List<ColumnModel>
        {
            C("PasswordResetId", SqlDbType.Int, primaryKey: true, ordinal: 1, identity: true), C("EmployeeId", SqlDbType.Int, ordinal: 2), C("CodeHash", SqlDbType.VarChar, ordinal: 3, characters: 64),
            C("ExpiresOn", SqlDbType.DateTime, ordinal: 4), C("UsedOn", SqlDbType.DateTime, nullable: true, ordinal: 5)
        }.Concat(extraRequired ? [C("Note", SqlDbType.VarChar, ordinal: 6, characters: 20)] : []).ToList(),
        [new ForeignKeyModel { ConstraintName = "FK_pr", ReferencingColumns = ["EmployeeId"], ReferencedSchema = "dbo", ReferencedTable = "Employee", ReferencedColumns = ["EmployeeId"] }]);

    private static TableModel Mail(int bodyLength = 400) => Sample.Table("Mail",
        [
            C("MailId", SqlDbType.Int, primaryKey: true, ordinal: 1, identity: true), C("ToAddress", SqlDbType.VarChar, ordinal: 2, characters: 120), C("Body", SqlDbType.VarChar, ordinal: 3, characters: bodyLength),
            C("Status", SqlDbType.VarChar, ordinal: 4, characters: 12), C("RetryCount", SqlDbType.Int, ordinal: 5), C("CreatedOn", SqlDbType.DateTime, ordinal: 6),
            C("ClaimedOn", SqlDbType.DateTime, nullable: true, ordinal: 7), C("ProcessedOn", SqlDbType.DateTime, nullable: true, ordinal: 8)
        ]);

    private static DatabaseModel Database(bool email = true, bool extraRequired = false, int bodyLength = 400) =>
        new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [Employee(email), Reset(extraRequired), Mail(bodyLength)] };

    private static ProjectSettings Project(Dictionary<string, string>? extra = null)
    {
        var values = new Dictionary<string, string>
        {
            ["AccessMode"] = "Ef", ["DatabaseProvider"] = "SqlServer", ["ApiAuth"] = "true", ["AuthProvider"] = "Local", ["UserTable"] = "Employee", ["UserNameColumn"] = "Login", ["TokenTables"] = "PasswordReset", ["QueueTables"] = "Mail",
            ["PasswordResetTable"] = "PasswordReset", ["PasswordResetQueue"] = "Mail:ToAddress:Body"
        };
        foreach (var (key, value) in extra ?? new Dictionary<string, string>())
            values[key] = value;
        return ProjectSettings.FromValues(values);
    }

    [TestMethod]
    public void The_plan_finds_the_person_the_email_the_token_table_and_the_queue_columns()
    {
        var plan = PasswordResetPlan.For(Database(), Project())!;

        Assert.AreEqual("EmployeeId", plan.UserKey.Name);
        Assert.AreEqual("Email", plan.Email.Name);
        Assert.AreEqual("EmployeeId", plan.TokenPerson.Name);
        Assert.AreEqual("ToAddress", plan.QueueTo.Name);
        Assert.AreEqual("Body", plan.QueueBody.Name);
        Assert.AreEqual(PasswordResetPlan.DefaultMinutes, plan.Minutes);
        Assert.AreEqual(PasswordResetPlan.DefaultPerMinute, plan.PerMinute);
        Assert.AreEqual(0, PasswordResetPlan.Problems(Database(), Project()).Count);
        Assert.IsNull(PasswordResetPlan.For(Database(), Project(new() { ["PasswordResetTable"] = "" })));
    }

    [TestMethod]
    public void The_minutes_and_the_limit_are_settings()
    {
        var plan = PasswordResetPlan.For(Database(), Project(new() { ["PasswordResetMinutes"] = "15", ["PasswordResetPerMinute"] = "2" }))!;

        Assert.AreEqual(15, plan.Minutes);
        Assert.AreEqual(2, plan.PerMinute);
    }

    [TestMethod]
    public void Whatever_is_missing_is_named_in_one_sentence()
    {
        Assert.Contains("ApiAuth", PasswordResetPlan.Problems(Database(), Project(new() { ["ApiAuth"] = "false" }))[0]);
        Assert.Contains("tenants", PasswordResetPlan.Problems(Database(), Project(new() { ["TenantTable"] = "Tenant" }))[0]);
        Assert.Contains("TokenTables", PasswordResetPlan.Problems(Database(), Project(new() { ["TokenTables"] = "Other" }))[0]);
        Assert.Contains("Email", PasswordResetPlan.Problems(Database(email: false), Project())[0]);
        Assert.Contains("Note", PasswordResetPlan.Problems(Database(extraRequired: true), Project())[0]);
        Assert.Contains("PasswordResetQueue", PasswordResetPlan.Problems(Database(), Project(new() { ["PasswordResetQueue"] = "" }))[0]);
        Assert.Contains("QueueTables", PasswordResetPlan.Problems(Database(), Project(new() { ["QueueTables"] = "" }))[0]);
        Assert.Contains("at least", PasswordResetPlan.Problems(Database(bodyLength: 100), Project())[0]);
        Assert.Contains("Missing", PasswordResetPlan.Problems(Database(), Project(new() { ["PasswordResetTable"] = "Missing" }))[0]);
    }

    [TestMethod]
    public void The_templates_join_the_plan_with_ApiAuth_and_the_pages_with_Auth()
    {
        var plan = Project().ImpliedPlanTemplates.ToList();
        CollectionAssert.Contains(plan, "API_PasswordReset");
        CollectionAssert.Contains(plan, "PY_PasswordReset");
        CollectionAssert.Contains(plan, "RS_PasswordReset");
        CollectionAssert.DoesNotContain(plan, "TSX_PasswordReset");
        var withAuth = Project(new() { ["Auth"] = "true", ["AuthProvider"] = "Local", ["BlazorTests"] = "true" }).ImpliedPlanTemplates.ToList();
        foreach (string name in new[] { "TSX_PasswordReset", "TS_PasswordReset", "BLZ_PasswordReset", "BLZ_PasswordResetTest" })
            CollectionAssert.Contains(withAuth, name);
        CollectionAssert.DoesNotContain(Project(new() { ["PasswordResetTable"] = "" }).ImpliedPlanTemplates.ToList(), "API_PasswordReset");
    }

    [TestMethod]
    public void The_settings_are_on_their_own_tab_and_have_hints()
    {
        foreach (string key in new[] { "PasswordResetTable", "PasswordResetEmail", "PasswordResetQueue", "PasswordResetMinutes", "PasswordResetPerMinute" })
        {
            Assert.AreEqual("Password reset", ProjectSettingGroups.TabOf(key), key);
            Assert.IsTrue(ProjectSettingsHints.All.ContainsKey(key), key);
        }
    }

    [TestMethod]
    public void The_aspnet_routes_answer_alike_hash_the_code_and_spend_it_once()
    {
        var plan = PasswordResetPlan.For(Database(), Project())!;
        string code = PasswordResetWriter.File(plan, "ShopContext", []);

        Assert.Contains("app.MapPost(\"/api/auth/forgot\", ForgotAsync).AllowAnonymous()", code);
        Assert.Contains("app.MapPost(\"/api/auth/remind\", RemindAsync).AllowAnonymous()", code);
        Assert.Contains("app.MapPost(\"/api/auth/reset\", ResetAsync).AllowAnonymous()", code);
        Assert.Contains("PasswordResetTokens.IssueAsync(context, code, DateTime.Now.AddMinutes(60)", code);
        Assert.Contains("PasswordResetTokens.SpendAsync(context, request?.Token)", code);
        Assert.Contains("PasswordService.Hash(password)", code);
        Assert.Contains("interface IPasswordResetDelivery", code);
        Assert.Contains("Status = \"pending\"", code);
        Assert.Contains("seen.Count > 5", code);
        Assert.Contains(PasswordResetWords.Sent, code);
        Assert.IsFalse(code.Contains('§'), "every token is filled");
    }

    [TestMethod]
    public void The_python_and_rust_routes_have_the_same_paths_and_limit()
    {
        var plan = PasswordResetPlan.For(Database(), Project())!;
        string python = PythonPasswordReset.File(plan);
        string rust = RustPasswordReset.File(plan, Database(), Project());

        foreach (string text in new[] { python, rust })
        {
            Assert.Contains("/api/auth/forgot", text);
            Assert.Contains("/api/auth/remind", text);
            Assert.Contains("/api/auth/reset", text);
            Assert.Contains(PasswordResetWords.Sent, text);
            Assert.Contains("password-reset-short", text);
            Assert.IsFalse(text.Contains('§'), "every token is filled");
        }
        Assert.Contains("PER_MINUTE = 5", python);
        Assert.Contains("count > 5", rust);
        Assert.Contains("spend_row_password_reset", rust);
    }
}
