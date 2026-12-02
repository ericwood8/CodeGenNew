using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Api;
using CodeGenNew.Core.Python;
using CodeGenNew.Core.Rate;
using CodeGenNew.Core.Rust;
using CodeGenNew.Core.Traceability;

namespace CodeGenNew.Tests.Shapes;

/// <summary> LotTables and IdentifierTables: lots with a best-before date, the trace of a recall, the pick of the first to expire, serial numbers of their own lot and one row for a scheme and a value. </summary>
[TestClass]
public class TraceTests
{
    private static TableModel Item() => Sample.Table("Item",
    [
        Sample.Column("ItemId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("ItemNumber", SqlDbType.VarChar, characters: 30, ordinal: 2),
    ], []);

    private static TableModel Lot() => Sample.Table("Lot",
    [
        Sample.Column("LotId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("ItemId", SqlDbType.Int, ordinal: 2),
        Sample.Column("LotNumber", SqlDbType.VarChar, characters: 40, ordinal: 3),
        Sample.Column("ManufacturedOn", SqlDbType.Date, nullable: true, ordinal: 4),
        Sample.Column("BestBefore", SqlDbType.Date, nullable: true, ordinal: 5),
    ], [Sample.ForeignKey("ItemId", "Item", "ItemId")]);

    private static TableModel Ledger(string name) => Sample.Table(name,
    [
        Sample.Column(name + "Id", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("ItemId", SqlDbType.Int, ordinal: 2),
        Sample.Column("LotId", SqlDbType.Int, nullable: true, ordinal: 3),
        Sample.Column("Kind", SqlDbType.VarChar, characters: 12, ordinal: 4),
        Sample.Column("Quantity", SqlDbType.Int, ordinal: 5),
        Sample.Column("OccurredOn", SqlDbType.DateTime, ordinal: 6),
        Sample.Column("Reference", SqlDbType.VarChar, nullable: true, characters: 60, ordinal: 7),
    ], [Sample.ForeignKey("ItemId", "Item", "ItemId"), Sample.ForeignKey("LotId", "Lot", "LotId")]);

    private static TableModel Serial() => Sample.Table("SerialNumber",
    [
        Sample.Column("SerialNumberId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("ItemId", SqlDbType.Int, ordinal: 2),
        Sample.Column("LotId", SqlDbType.Int, nullable: true, ordinal: 3),
        Sample.Column("Serial", SqlDbType.VarChar, characters: 60, ordinal: 4),
        Sample.Column("Status", SqlDbType.VarChar, characters: 10, ordinal: 5),
    ], [Sample.ForeignKey("ItemId", "Item", "ItemId"), Sample.ForeignKey("LotId", "Lot", "LotId")]);

    private static TableModel Identifier() => Sample.Table("ItemIdentifier",
    [
        Sample.Column("ItemIdentifierId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("ItemId", SqlDbType.Int, ordinal: 2),
        Sample.Column("SchemeCode", SqlDbType.VarChar, characters: 20, ordinal: 3),
        Sample.Column("IdentifierValue", SqlDbType.VarChar, characters: 60, ordinal: 4),
    ], [Sample.ForeignKey("ItemId", "Item", "ItemId")]);

    private static DatabaseModel Database() =>
        new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [Item(), Lot(), Ledger("StockLedger"), Ledger("LocationStockLedger"), Serial(), Identifier()] };

    private static ProjectSettings Project(string lots = "Lot:SerialNumber", string identifiers = "ItemIdentifier") =>
        ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop", ["LotTables"] = lots, ["IdentifierTables"] = identifiers, ["AccessMode"] = "Ef" });

    private static LotShape LotShapeOf(DatabaseModel database, ProjectSettings project) => TracePlan.ForLot(database.Tables.Single(t => t.TableName == "Lot"), project, database)!;

    [TestMethod]
    public void The_lot_its_dates_every_ledger_and_the_serials_are_found_by_name_and_key()
    {
        var database = Database();
        var project = Project();
        var shape = LotShapeOf(database, project);
        Assert.AreEqual("LotNumber", shape.Number.Name);
        Assert.AreEqual("BestBefore", shape.BestBefore!.Name);
        Assert.AreEqual("ManufacturedOn", shape.Made!.Name);
        CollectionAssert.AreEquivalent(new[] { "StockLedger", "LocationStockLedger" }, shape.Ledgers.Select(l => l.Table.TableName).ToArray());
        Assert.AreEqual("SerialNumber", shape.Serial!.Table.TableName);
        Assert.AreEqual("Serial", shape.Serial.Serial.Name);
        Assert.AreEqual("Status", shape.Serial.Status!.Name);
        Assert.IsNull(shape.Serial.SaleLine);
        Assert.HasCount(0, TracePlan.Problems(database, project));
        Assert.IsNotNull(TracePlan.ForSerial(shape.Serial.Table, project, database));
        var identifier = TracePlan.ForIdentifier(database.Tables.Single(t => t.TableName == "ItemIdentifier"), project, database)!;
        Assert.AreEqual("SchemeCode", identifier.Scheme.Name);
        Assert.AreEqual("IdentifierValue", identifier.Value.Name);
    }

    [TestMethod]
    public void A_table_that_is_missing_or_has_no_lot_number_or_no_scheme_is_a_problem()
    {
        var missing = TracePlan.Problems(Database(), Project(lots: "Batch", identifiers: "Nothing"));
        Assert.HasCount(2, missing);
        StringAssert.Contains(missing[0], "must be tables of the database");
        StringAssert.Contains(missing[1], "IdentifierTables");
        var noScheme = TracePlan.Problems(Database(), Project(identifiers: "Item"));
        Assert.HasCount(1, noScheme);
        StringAssert.Contains(noScheme[0], "scheme");
    }

    [TestMethod]
    public void Every_save_runs_the_rules_and_the_routes_use_them()
    {
        var database = Database();
        var project = Project();
        var shape = LotShapeOf(database, project);
        var identifier = TracePlan.ForIdentifier(database.Tables.Single(t => t.TableName == "ItemIdentifier"), project, database)!;
        string context = TraceWriter.Context([shape], [identifier], [], [], "ShopContext");
        StringAssert.Contains(context, "public static class LotTrace");
        StringAssert.Contains(context, "public static class ItemIdentifierLookup");
        StringAssert.Contains(context, "public static class Tracing");
        StringAssert.Contains(context, "context.ChangeTracker.Clear();");
        StringAssert.Contains(context, TraceWords.WrongLotType);
        StringAssert.Contains(context, TraceWords.TakenType);
        StringAssert.Contains(context, "context.Set<StockLedger>()");
        StringAssert.Contains(context, "context.Set<LocationStockLedger>()");
        string routes = TraceWriter.LotMapLines(shape, "ShopContext") + TraceWriter.IdentifierMapLines("ShopContext");
        foreach (string route in new[] { TracePlan.TraceRoute, TracePlan.PickRoute, TracePlan.LookupRoute })
            StringAssert.Contains(routes, route);
        Assert.IsTrue(RowShapePlan.Has(shape.Lot, project));
        Assert.IsTrue(RowShapePlan.Has(identifier.Table, project));
        Assert.IsFalse(RowShapePlan.Has(shape.Serial!.Table, project), "a serial has no routes of its own");
    }

    [TestMethod]
    public void The_pick_leaves_out_holds_and_the_identifier_route_does_not_clash_with_the_lookup_list()
    {
        string[] kinds = TracePlan.OnHandKinds;
        CollectionAssert.DoesNotContain(kinds, "reservation");
        CollectionAssert.DoesNotContain(kinds, "release");
        CollectionAssert.Contains(kinds, "receipt");
        Assert.AreNotEqual("lookup", TracePlan.LookupRoute, "a table's own lookup list already answers GET lookup");
    }

    [TestMethod]
    public void The_python_and_rust_stacks_have_the_checks_and_the_routes()
    {
        var database = Database();
        var project = Project();
        var shape = LotShapeOf(database, project);
        var python = PythonTraceWriter.LotFor(shape, project)!;
        StringAssert.Contains(PythonTraceWriter.LotRoutes(python, "", ""), "def lot_trace");
        StringAssert.Contains(PythonTraceWriter.LotRoutes(python, "", ""), "def lot_pick");
        StringAssert.Contains(PythonTraceWriter.SerialHelpers(PythonTraceWriter.SerialFor(shape, project)!), "def check_serial_lot");
        var identifier = TracePlan.ForIdentifier(database.Tables.Single(t => t.TableName == "ItemIdentifier"), project, database)!;
        StringAssert.Contains(PythonTraceWriter.IdentifierRoutes(PythonTraceWriter.IdentifierFor(identifier, project)!, "", ""), "def identifier_identify");
        var dialect = CodeGenNew.Core.Sql.DialectInfo.For(SqlDialect.Sqlite);
        StringAssert.Contains(RustTraceWriter.LotCode(RustTraceWriter.LotFor(shape, project, dialect)!), "async fn lot_pick");
        StringAssert.Contains(RustTraceWriter.SerialCode(RustTraceWriter.SerialFor(shape, project, dialect)!), "async fn check_serial_lot");
        StringAssert.Contains(RustTraceWriter.IdentifierCode(RustTraceWriter.IdentifierFor(identifier, project, dialect)!), "async fn identifier_identify");
        StringAssert.Contains(RustTraceWriter.LotRouteLines("/api/lots", ""), "/api/lots/pick");
    }

    [TestMethod]
    public void Every_screen_has_the_bar_of_a_lot_list_and_of_an_identifier_list()
    {
        var database = Database();
        var project = Project();
        RatePlan.Remember(database, project);
        var lot = TraceScreens.Of(database.Tables.Single(t => t.TableName == "Lot"), project)!;
        var identifier = TraceScreens.Of(database.Tables.Single(t => t.TableName == "ItemIdentifier"), project)!;
        Assert.IsNull(TraceScreens.Of(database.Tables.Single(t => t.TableName == "SerialNumber"), project));
        foreach (var lines in new[] { TraceScreens.ReactBox(lot), TraceScreens.AngularBox(lot), TraceScreens.BlazorBox(lot) })
        {
            StringAssert.Contains(string.Join("\n", lines), TraceScreens.TraceCaption);
            StringAssert.Contains(string.Join("\n", lines), TraceScreens.PickCaption);
        }
        foreach (var lines in new[] { TraceScreens.ReactBox(identifier), TraceScreens.AngularBox(identifier), TraceScreens.BlazorBox(identifier) })
            StringAssert.Contains(string.Join("\n", lines), TraceScreens.FindCaption);
        StringAssert.Contains(string.Join("\n", TraceScreens.ReactApiLines(lot)), "/pick?item=");
        StringAssert.Contains(string.Join("\n", TraceScreens.ReactApiLines(identifier)), "/identify?value=");
        StringAssert.Contains(string.Join("\n", TraceScreens.CsClientLines(lot, "/api/lots")), "TraceLotAsync");
        StringAssert.Contains(TraceScreens.WinUI3Members(lot, "_context"), "LotTrace.TraceAsync(_context, id)");
        StringAssert.Contains(TraceScreens.WinUI3Members(identifier, "_context"), "ItemIdentifierLookup.LookupAsync(_context");
        StringAssert.Contains(TraceScreens.DesktopBox(lot), "OnTracePickClick");
        StringAssert.Contains(TraceScreens.DesktopHandlers(identifier), "OnTraceFindClick");
    }
}
