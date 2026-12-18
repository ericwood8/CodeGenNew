using System.Data;
using CodeGenNew.Core;

namespace CodeGenNew.Tests;

/// <summary> FlagStamps: a yes/no column that records who ticked it and when (IsReviewed with ReviewedOnDate and ReviewedBy): found by the names, written by the server and left out of the forms. </summary>
[TestClass]
public class FlagStampTests
{
    private static ProjectSettings Project(params (string Key, string Value)[] values)
    {
        var map = new Dictionary<string, string>
        {
            ["ProjectName"] = "Shop", ["ContextName"] = "ShopContext", ["ApiAuth"] = "true", ["AuthProvider"] = "Local", ["UserTable"] = "Employee", ["UserNameColumn"] = "Login",
            ["PasswordHashColumn"] = "PasswordHash", ["FlagStamps"] = "Summary"
        };
        foreach (var (key, value) in values)
            map[key] = value;
        return ProjectSettings.FromValues(map);
    }

    private static TableModel Summary(params (string Name, SqlDbType Type, int Characters)[] columns) => Sample.Table("Summary",
        new[] { Sample.Column("SummaryId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1) }
            .Concat(columns.Select((c, i) => Sample.Column(c.Name, c.Type, nullable: c.Type != SqlDbType.Bit, characters: c.Characters > 0 ? c.Characters : null, ordinal: i + 2))).ToList());

    private static TableModel Employee() => Sample.Table("Employee",
    [
        Sample.Column("EmployeeId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("Login", SqlDbType.VarChar, nullable: true, characters: 50, ordinal: 2),
        Sample.Column("PasswordHash", SqlDbType.VarChar, nullable: true, characters: 200, ordinal: 3)
    ]);

    private static string Found(TableModel table, ProjectSettings? project = null) =>
        string.Join(" | ", FlagStamps.For(table, project ?? Project()).Select(s => $"{s.Flag.Name}:{s.On?.Name}:{s.By?.Name}"));

    [TestMethod]
    [DataRow("IsReviewed", "ReviewedOnDate", "ReviewedBy", "IsReviewed:ReviewedOnDate:ReviewedBy")]
    [DataRow("IsApproved", "ApprovedAt", "ApprovedBy", "IsApproved:ApprovedAt:ApprovedBy")]
    [DataRow("is_approved", "approved_at", "approved_by", "is_approved:approved_at:approved_by")]
    [DataRow("IsAudited", "AuditedOn", "AuditedByName", "IsAudited:AuditedOn:AuditedByName")]
    [DataRow("HasAcceptedTerms", "AcceptedTermsAt", "AcceptedTermsBy", "HasAcceptedTerms:AcceptedTermsAt:AcceptedTermsBy")]
    [DataRow("has_accepted_terms", "accepted_terms_at", "accepted_terms_by", "has_accepted_terms:accepted_terms_at:accepted_terms_by")]
    [DataRow("is_opt_out", "opted_out_at", "opted_out_by", "is_opt_out:opted_out_at:opted_out_by")]
    [DataRow("IsExempt", "ExemptedAt", "ExemptedBy", "IsExempt:ExemptedAt:ExemptedBy")]
    [DataRow("is_soft_deleted", "deleted_at", "deleted_by", "is_soft_deleted:deleted_at:deleted_by")]
    [DataRow("privacy_consent_given", "privacy_consent_at", "privacy_consent_by", "privacy_consent_given:privacy_consent_at:privacy_consent_by")]
    [DataRow("IsPublished", "PublishedAtUtc", "PublishedBy", "IsPublished:PublishedAtUtc:PublishedBy")]
    [DataRow("IsShipped", "ShippedDate", "ShippedByUser", "IsShipped:ShippedDate:ShippedByUser")]
    public void The_stamp_columns_are_found_by_the_words_of_the_flags_name_in_camel_case_or_with_underscores(string flag, string on, string by, string expected) =>
        Assert.AreEqual(expected, Found(Summary((flag, SqlDbType.Bit, 0), (on, SqlDbType.DateTime, 0), (by, SqlDbType.VarChar, 50))));

    [TestMethod]
    public void A_flag_with_only_a_date_or_only_a_name_is_still_a_stamp_and_a_flag_with_neither_is_not()
    {
        Assert.AreEqual("IsClosed:ClosedOnDate:", Found(Summary(("IsClosed", SqlDbType.Bit, 0), ("ClosedOnDate", SqlDbType.DateTime, 0))));
        Assert.AreEqual("IsVerified::VerifiedBy", Found(Summary(("IsVerified", SqlDbType.Bit, 0), ("VerifiedBy", SqlDbType.VarChar, 40))));
        Assert.AreEqual("", Found(Summary(("IsActive", SqlDbType.Bit, 0), ("Note", SqlDbType.VarChar, 40))));
    }

    [TestMethod]
    public void Columns_that_cannot_hold_a_stamp_are_not_used()
    {
        Assert.AreEqual("", Found(Summary(("IsReviewed", SqlDbType.Bit, 0), ("ReviewedOnDate", SqlDbType.VarChar, 20), ("ReviewedBy", SqlDbType.Int, 0))), "a date column and a text column are needed");
        Assert.AreEqual("", Found(Summary(("IsReviewed", SqlDbType.Bit, 0), ("ReviewedById", SqlDbType.VarChar, 20))), "the name of the column ends in By");
    }

    [TestMethod]
    public void Only_the_tables_and_flags_the_setting_names_are_stamped()
    {
        var table = Summary(("IsReviewed", SqlDbType.Bit, 0), ("ReviewedBy", SqlDbType.VarChar, 40), ("IsClosed", SqlDbType.Bit, 0), ("ClosedOnDate", SqlDbType.DateTime, 0));

        Assert.AreEqual("IsReviewed::ReviewedBy | IsClosed:ClosedOnDate:", Found(table));
        Assert.AreEqual("IsClosed:ClosedOnDate:", Found(table, Project(("FlagStamps", "Summary.IsClosed"))));
        Assert.AreEqual("", Found(table, Project(("FlagStamps", "Other"))));
        Assert.AreEqual("", Found(table, Project(("FlagStamps", ""))));
        Assert.AreEqual("", Found(table, Project(("ApiAuth", "false"))), "the name of the person needs the sign-in");
    }

    [TestMethod]
    public void A_setting_that_does_not_fit_the_schema_is_a_sentence_and_not_a_half_built_rule()
    {
        var database = new DatabaseModel { DatabaseName = "Shop", SchemaName = "dbo", Tables = [Summary(("IsReviewed", SqlDbType.Bit, 0), ("Note", SqlDbType.VarChar, 40)), Employee()] };

        Assert.HasCount(0, FlagStamps.Problems(database, Project(("FlagStamps", ""))));
        Assert.IsTrue(FlagStamps.Problems(database, Project()).Single().Contains("no yes/no column with a date or a name column"));
        Assert.IsTrue(FlagStamps.Problems(database, Project(("FlagStamps", "Missing"))).Single().Contains("is not a table"));
        Assert.IsTrue(FlagStamps.Problems(database, Project(("FlagStamps", "Summary.IsNothing"))).Single().Contains("no yes/no column IsNothing"));
        Assert.IsTrue(FlagStamps.Problems(database, Project(("ApiAuth", "false"))).Single().Contains("needs ApiAuth=true"));
    }

    [TestMethod]
    public void The_form_shows_the_stamp_columns_as_text_on_the_Audit_tab()
    {
        var table = Summary(("IsReviewed", SqlDbType.Bit, 0), ("ReviewedOnDate", SqlDbType.DateTime, 0), ("ReviewedBy", SqlDbType.VarChar, 40), ("Note", SqlDbType.VarChar, 40));

        var stamped = FormModel.For(table, Project());
        var plain = FormModel.For(table, Project(("FlagStamps", "")));

        Assert.AreEqual("IsReviewed | Notes:Note | Audit:ReviewedOnDate,ReviewedBy", string.Join(" | ", stamped.Pages.Select(p => (p.Header == "" || p.Header == "Main" ? "" : p.Header + ":") + string.Join(",", p.Columns.Select(c => c.Name)))));
        Assert.IsTrue(stamped.Field(table.Columns.Single(c => c.Name == "ReviewedOnDate")).IsSystemStampField, "text, not a box");
        Assert.IsTrue(stamped.Field(table.Columns.Single(c => c.Name == "ReviewedBy")).IsSystemStampField);
        Assert.IsFalse(stamped.Field(table.Columns.Single(c => c.Name == "IsReviewed")).IsSystemStampField, "the check box stays a box");
        Assert.IsFalse(plain.Field(table.Columns.Single(c => c.Name == "ReviewedBy")).IsSystemStampField, "off: the form is as it was");
        Assert.IsFalse(plain.Pages.Any(p => p.Header == "Audit"), "off: no Audit tab");
    }

    private static DatabaseModel Shop() => new()
    {
        DatabaseName = "Shop", SchemaName = "dbo",
        Tables = [Summary(("IsReviewed", SqlDbType.Bit, 0), ("ReviewedOnDate", SqlDbType.DateTime, 0), ("ReviewedBy", SqlDbType.VarChar, 40)), Employee()]
    };

    private static async Task<string> Render(string template)
    {
        var result = await Repo.Cache.RunAsync(Repo.Template(template), Shop(), Project());
        Assert.IsTrue(result.Success, string.Join(" | ", result.Errors));
        return result.GeneratedText!.ReplaceLineEndings("\n");
    }

    [TestMethod]
    public async Task The_aspnet_api_stamps_a_box_that_is_ticked_clears_one_that_is_not_and_keeps_what_was_stored()
    {
        string code = await Render("API_Gates_v1.tt");

        Expect.Contains(code, "public static class SummaryGates");
        Expect.Contains(code, "// flag stamp Summary.IsReviewed: IsReviewed stamps ReviewedOnDate and ReviewedBy");
        Expect.Contains(code, "if (row.IsReviewed == true)");
        Expect.Contains(code, "row.ReviewedOnDate = DateTime.Now;");
        Expect.Contains(code, "string? stampNameReviewedBy = caller.FindFirstValue(AuthNames.NameClaim);");
        Expect.Contains(code, "row.ReviewedBy = stampNameReviewedBy is { Length: > 40 } ? stampNameReviewedBy[..40] : stampNameReviewedBy;");
        Expect.Contains(code, "row.ReviewedOnDate = null;");
        Expect.Contains(code, "row.ReviewedBy = null;");
        Expect.Contains(code, "if (copy.IsReviewed == true)");
    }

    [TestMethod]
    public async Task The_python_and_rust_apis_do_the_same()
    {
        string python = await Render("PY_Gates_v1.tt");
        Expect.Contains(python, "# flag stamp Summary.IsReviewed: IsReviewed stamps ReviewedOnDate and ReviewedBy");
        Expect.Contains(python, "if current is not None and current.is_reviewed:");
        Expect.Contains(python, "row.reviewed_by = (user.name or None) and user.name[:40]");
        Expect.Contains(python, "row.reviewed_on_date = None");

        string rust = await Render("RS_Gates_v1.tt");
        Expect.Contains(rust, "// flag stamp Summary.IsReviewed: IsReviewed stamps ReviewedOnDate and ReviewedBy");
        Expect.Contains(rust, "if current.map(|c| c.is_reviewed).unwrap_or(false) {");
        Expect.Contains(rust, "row.reviewed_on_date = None;");
    }

    [TestMethod]
    public void The_setting_brings_the_gate_templates_and_a_table_with_no_stamp_is_refused()
    {
        var names = Project().ImpliedPlanTemplates.ToList();
        CollectionAssert.Contains(names, "API_Gates");
        CollectionAssert.Contains(names, "PY_Gates");
        CollectionAssert.Contains(names, "RS_Gates");
        CollectionAssert.DoesNotContain(Project(("FlagStamps", "")).ImpliedPlanTemplates.ToList(), "API_Gates");
        Assert.IsTrue(GatePlan.HasRules(Project(), "Summary"));
        Assert.IsFalse(GatePlan.HasRules(Project(), "Other"));
    }
}
