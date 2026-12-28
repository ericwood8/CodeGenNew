using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Rust;
using CodeGenNew.Core.Sql;

namespace CodeGenNew.Tests.DataTypes;

/// <summary> The audit dates the server stamps: set in the statement or the handler (never from the body), shown with the time of day, and kept to the digits the column holds. </summary>
[TestClass]
public class StampedDateTests
{
    private static ProjectSettings Project(params (string Key, string Value)[] values) =>
        ProjectSettings.FromValues(values.Select(v => new KeyValuePair<string, string>(v.Key, v.Value)).Append(new("ProjectName", "Acme")));

    private static TableModel Stock(SqlDialect dialect = SqlDialect.SqlServer, string datetime = "datetime2") => Sample.Table("Stock",
    [
        Sample.Column("StockId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("Cube", SqlDbType.VarChar, characters: 40, ordinal: 2),
        Sample.Column("CreatedDate", SqlDbType.DateTime2, createDateColumn: true, defaultSql: "(sysdatetime())", sqlDeclaration: datetime, ordinal: 3),
        Sample.Column("ModifiedDate", SqlDbType.DateTime2, nullable: true, modifiedDateColumn: true, sqlDeclaration: datetime, ordinal: 4)
    ], dialect: dialect);

    private static async Task<string> Rendered(string template, TableModel table, ProjectSettings project)
    {
        var result = await Repo.Cache.RunAsync(Repo.Template(template), table, project);
        Assert.IsTrue(result.Success, $"{template}: {string.Join(" | ", result.Errors)}");
        return result.GeneratedText!.ReplaceLineEndings("\n");
    }

    [TestMethod]
    public async Task The_aspnet_api_stamps_with_a_time_that_has_no_kind()
    {
        string api = await Rendered("API_Crud_v1.tt", Stock(), Project());

        Expect.Contains(api, "protected override void Stamp(Stock row, bool isNew)");
        Expect.Contains(api, "row.ModifiedDate = DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified);");
        Expect.Contains(api, "row.CreatedDate = DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified);");
    }

    [TestMethod]
    public async Task The_python_api_makes_the_dates_optional_stamps_them_and_keeps_the_created_date_on_a_change()
    {
        var project = Project(("Stacks", "Python"));
        string schema = await Rendered("PY_Schema_v1.tt", Stock(), project);
        Expect.Contains(schema, "created_date: datetime | None = Field(None, alias=\"createdDate\")");
        string changes = schema[schema.IndexOf("def changes", StringComparison.Ordinal)..];
        Expect.DoesNotContain(changes, "created_date");
        Expect.DoesNotContain(changes, "modified_date");
        Expect.Contains(schema, "def columns(self)");

        string routes = await Rendered("PY_Routes_v1.tt", Stock(), project);
        Expect.Contains(routes, "from datetime import datetime, timezone");
        Expect.Contains(routes, "row.created_date = datetime.now(timezone.utc).replace(tzinfo=None)");
        Expect.Contains(routes, "row.modified_date = datetime.now(timezone.utc).replace(tzinfo=None)");
        Assert.IsLessThan(routes.IndexOf("row.modified_date = datetime.now(timezone.utc).replace(tzinfo=None)", StringComparison.Ordinal), routes.IndexOf("row.created_date = datetime.now(timezone.utc).replace(tzinfo=None)", StringComparison.Ordinal));
    }

    [TestMethod]
    public void The_rust_statements_set_the_dates_themselves_and_bind_nothing_for_them()
    {
        foreach (var (dialect, now, placeholder) in new[] { (SqlDialect.PostgreSql, "(now() AT TIME ZONE 'utc')", "$"), (SqlDialect.MySql, "UTC_TIMESTAMP()", "?") })
        {
            var t = RustTable.Of(Stock(dialect), Project());
            string first = dialect == SqlDialect.PostgreSql ? "$1" : "?", second = dialect == SqlDialect.PostgreSql ? "$2" : "?";
            Expect.Contains(t.Insert, $"VALUES ({first}, {now}, {second})");
            Expect.DoesNotContain(t.Update, "CreatedDate\" = " + placeholder);
            Expect.Contains(t.Update, $"= {now} WHERE");
            CollectionAssert.AreEqual(new[] { "cube", "modified_date" }, t.InsertBound.Select(f => f.Name).ToArray());
            CollectionAssert.AreEqual(new[] { "cube" }, t.Updated.Select(f => f.Name).ToArray());
        }
    }

    [TestMethod]
    public void MySql_stamps_a_fractional_column_with_the_digits_it_holds()
    {
        string fractional = MySqlProcedures.Insert(Stock(SqlDialect.MySql, "datetime(6)"));
        Expect.Contains(fractional, "UTC_TIMESTAMP(6)");
        string whole = MySqlProcedures.Insert(Stock(SqlDialect.MySql, "datetime"));
        Expect.Contains(whole, "UTC_TIMESTAMP()");
        Expect.DoesNotContain(whole, "UTC_TIMESTAMP(6)");
    }

    [TestMethod]
    public async Task A_grid_shows_a_stamped_date_with_its_time_of_day_and_a_plain_date_without()
    {
        var plain = Sample.Table("Stock",
        [
            Sample.Column("StockId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
            Sample.Column("Cube", SqlDbType.VarChar, characters: 40, ordinal: 2),
            Sample.Column("Received", SqlDbType.Date, ordinal: 3)
        ]);

        Assert.IsTrue(Stock().Columns.Single(c => c.Name == "CreatedDate").IsDateTimeCell);
        Assert.IsTrue(plain.Columns.Single(c => c.Name == "Received").IsDateCell);

        Expect.Contains(await Rendered("TSX_Page_v1.tt", Stock(), Project()), ".createdDate.replace('Z', '') + 'Z').toLocaleString('sv-SE').substring(0, 16)");
        Expect.Contains(await Rendered("TS_Component_v1.tt", Stock(), Project()), ".createdDate.replace('Z', '') + 'Z' : null) | date:'MM/dd/yyyy HH:mm'");
        Expect.Contains(await Rendered("BLZ_Page_v1.tt", Stock(), Project()), "DateTime.SpecifyKind(");
        Expect.DoesNotContain(await Rendered("TSX_Page_v1.tt", plain, Project()), "substring(0, 16)");
    }

    [TestMethod]
    public void A_screen_converts_only_a_create_or_change_date_with_a_time()
    {
        var table = Stock();
        Assert.IsTrue(table.Columns.Single(c => c.Name == "CreatedDate").IsUtcStamp);
        Assert.IsFalse(Sample.Column("ShippedOn", SqlDbType.DateTime2).IsUtcStamp);
        Assert.IsFalse(Sample.Column("ModifiedDate", SqlDbType.Date, modifiedDateColumn: true).IsUtcStamp);
        Assert.IsFalse(Sample.Column("CreatedOn", SqlDbType.DateTimeOffset, createDateColumn: true).IsUtcStamp);
        Assert.AreEqual("(Row.ModifiedDate.HasValue ? DateTime.SpecifyKind(Row.ModifiedDate.Value, DateTimeKind.Utc).ToLocalTime() : (DateTime?)null)",
            LocalStamp.CSharp(table.Columns.Single(c => c.Name == "ModifiedDate"), "Row.ModifiedDate"));
    }

    [TestMethod]
    public async Task A_desktop_dialog_shows_a_stamp_in_local_time_through_its_view_model()
    {
        string dialog = await Rendered("WinUI3_DetailScreen_v1.tt", Stock(), Project());

        Expect.Contains(dialog, "ViewModel.LocalStampText(ViewModel.CreatedDate)");
        Expect.Contains(dialog, "public string LocalStampText(DateTimeOffset? value)");
    }

    [TestMethod]
    public void Only_a_create_or_change_date_is_stamped_in_utc()
    {
        var created = Sample.Column("CreatedOn", SqlDbType.DateTimeOffset, createDateColumn: true);
        var day = Sample.Column("ModifiedDate", SqlDbType.Date, modifiedDateColumn: true);
        var shipped = Sample.Column("ShippedOn", SqlDbType.DateTime2);

        Assert.AreEqual("DateTimeOffset.UtcNow", StampTime.CSharp(created));
        Assert.AreEqual("DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified)", StampTime.CSharp(day));
        Assert.AreEqual("DateTime.Now", StampTime.CSharp(shipped));
        var ordered = Sample.Column("OrderedOn", SqlDbType.DateTime2);
        Assert.AreEqual("DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified)", StampTime.CSharp(ordered), "when an order was placed is UTC");
        Assert.AreEqual("DateTime.Now", StampTime.CSharp(Sample.Column("OrderDate", SqlDbType.Date)), "a date with no time keeps the local day");
        Assert.AreEqual("datetime.now(timezone.utc).date()", StampTime.Python(day));
        Assert.AreEqual("datetime.now()", StampTime.Python(shipped));
        Assert.AreEqual("now()", StampTime.Postgres(created));
    }

    [TestMethod]
    public void A_python_file_that_stamps_utc_imports_what_it_needs()
    {
        const string text = "@@@FILE a.py@@@\nfrom datetime import date\nx = datetime.now(timezone.utc).date()\n@@@FILE b.py@@@\nfrom datetime import date\n";

        Assert.AreEqual("@@@FILE a.py@@@\nfrom datetime import date, datetime, timezone\nx = datetime.now(timezone.utc).date()\n@@@FILE b.py@@@\nfrom datetime import date\n", PythonUtcImports.Add(text));
    }
}
