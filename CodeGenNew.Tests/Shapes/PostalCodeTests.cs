using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Api;
using CodeGenNew.Core.PostalCode;

namespace CodeGenNew.Tests.Shapes;

/// <summary> PostalCodeTables: a postal code of a country fills in the city and state of every address. </summary>
[TestClass]
public class PostalCodeTests
{
    private static TableModel Country() => Sample.Table("Country",
    [
        Sample.Column("Id", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("Code", SqlDbType.Char, characters: 2, ordinal: 2),
        Sample.Column("Name", SqlDbType.NVarChar, characters: 60, ordinal: 3),
    ]);

    private static TableModel State() => Sample.Table("StateProvince",
    [
        Sample.Column("Id", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("CountryId", SqlDbType.Int, ordinal: 2),
        Sample.Column("Code", SqlDbType.Char, characters: 2, ordinal: 3),
        Sample.Column("Name", SqlDbType.NVarChar, characters: 60, ordinal: 4),
    ], [Sample.ForeignKey("CountryId", "Country", "Id")]);

    private static TableModel Codes() => Sample.Table("PostalCode",
    [
        Sample.Column("Id", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("CountryId", SqlDbType.Int, ordinal: 2),
        Sample.Column("Code", SqlDbType.VarChar, characters: 10, ordinal: 3),
    ], [Sample.ForeignKey("CountryId", "Country", "Id")]);

    private static TableModel Places(bool withDefault = true) => Sample.Table("PostalCodeLocality",
    [
        Sample.Column("Id", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("PostalCodeId", SqlDbType.Int, ordinal: 2),
        Sample.Column("City", SqlDbType.NVarChar, characters: 60, ordinal: 3),
        Sample.Column("StateProvinceId", SqlDbType.Int, ordinal: 4),
        Sample.Column(withDefault ? "IsDefault" : "Flag", SqlDbType.Bit, ordinal: 5),
        Sample.Column("County", SqlDbType.NVarChar, characters: 60, nullable: true, ordinal: 6),
    ], [Sample.ForeignKey("PostalCodeId", "PostalCode", "Id"), Sample.ForeignKey("StateProvinceId", "StateProvince", "Id")]);

    // an order with a ship-to and a bill-to address, each with its own keys
    private static TableModel Order() => Sample.Table("SalesOrder",
    [
        Sample.Column("Id", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("ShipToCity", SqlDbType.NVarChar, characters: 60, nullable: true, ordinal: 2),
        Sample.Column("ShipToStateProvinceId", SqlDbType.Int, nullable: true, ordinal: 3),
        Sample.Column("ShipToPostalCode", SqlDbType.VarChar, characters: 10, nullable: true, ordinal: 4),
        Sample.Column("ShipToCountryId", SqlDbType.Int, nullable: true, ordinal: 5),
        Sample.Column("ShipToPostalCodeId", SqlDbType.Int, nullable: true, ordinal: 6),
        Sample.Column("ShipToPostalCodeLocalityId", SqlDbType.Int, nullable: true, ordinal: 7),
        Sample.Column("BillToCity", SqlDbType.NVarChar, characters: 60, nullable: true, ordinal: 8),
        Sample.Column("BillToStateProvinceId", SqlDbType.Int, nullable: true, ordinal: 9),
        Sample.Column("BillToPostalCode", SqlDbType.VarChar, characters: 10, nullable: true, ordinal: 10),
    ],
    [
        Sample.ForeignKey("ShipToStateProvinceId", "StateProvince", "Id"), Sample.ForeignKey("ShipToCountryId", "Country", "Id"),
        Sample.ForeignKey("ShipToPostalCodeId", "PostalCode", "Id"), Sample.ForeignKey("ShipToPostalCodeLocalityId", "PostalCodeLocality", "Id"),
        Sample.ForeignKey("BillToStateProvinceId", "StateProvince", "Id"),
    ]);

    // a table with one address and no prefix
    private static TableModel Address() => Sample.Table("CustomerAddress",
    [
        Sample.Column("Id", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("City", SqlDbType.NVarChar, characters: 60, ordinal: 2),
        Sample.Column("StateProvinceId", SqlDbType.Int, ordinal: 3),
        Sample.Column("PostalCode", SqlDbType.VarChar, characters: 10, ordinal: 4),
        Sample.Column("PostalCodeId", SqlDbType.Int, nullable: true, ordinal: 5),
    ], [Sample.ForeignKey("StateProvinceId", "StateProvince", "Id"), Sample.ForeignKey("PostalCodeId", "PostalCode", "Id")]);

    // an address that keeps its postal code only as a key to the postal code table
    private static TableModel KeyOnlyAddress() => Sample.Table("ProfitCenter",
    [
        Sample.Column("Id", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("City", SqlDbType.NVarChar, characters: 60, ordinal: 2),
        Sample.Column("StateProvinceId", SqlDbType.Int, ordinal: 3),
        Sample.Column("PostalCodeId", SqlDbType.Int, ordinal: 4),
        Sample.Column("PostalCodeLocalityId", SqlDbType.Int, nullable: true, ordinal: 5),
        Sample.Column("CountryId", SqlDbType.Int, ordinal: 6),
    ],
    [
        Sample.ForeignKey("StateProvinceId", "StateProvince", "Id"), Sample.ForeignKey("PostalCodeId", "PostalCode", "Id"),
        Sample.ForeignKey("PostalCodeLocalityId", "PostalCodeLocality", "Id"), Sample.ForeignKey("CountryId", "Country", "Id"),
    ]);

    private static DatabaseModel Database(TableModel? places = null) => new()
    {
        DatabaseName = "Shop", SchemaName = "dbo", Tables = [Country(), State(), Codes(), places ?? Places(), Order(), Address(), KeyOnlyAddress()]
    };

    private static ProjectSettings Project(string setting = "PostalCode", string access = "Ef") =>
        ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop", ["PostalCodeTables"] = setting, ["AccessMode"] = access });

    [TestMethod]
    public void The_postal_code_table_is_enough_and_the_place_table_is_found_beside_the_addresses()
    {
        var shape = PostalCodePlan.For(Database(), Project())!;
        Assert.AreEqual("Code", shape.Codes.Code.Name);
        Assert.AreEqual("CountryId", shape.Codes.Country!.Name);
        Assert.AreEqual("PostalCodeLocality", shape.Places.Table.TableName);   // the address tables also have a key to PostalCode and a city, but keep the code as text
        Assert.AreEqual("City", shape.Places.City.Name);
        Assert.AreEqual("StateProvinceId", shape.Places.State.Name);
        Assert.AreEqual("IsDefault", shape.Places.IsDefault!.Name);
        Assert.AreEqual("County", shape.Places.County!.Name);
        Assert.AreEqual("Code", shape.States.Code!.Name);
        Assert.HasCount(0, PostalCodePlan.Problems(Database(), Project()));
        Assert.HasCount(0, RowShapePlan.Problems(Database(), Project()));
        CollectionAssert.Contains(Project().ImpliedPlanTemplates.ToList(), "API_PostalCodes");
    }

    [TestMethod]
    public void Each_prefix_of_a_table_is_an_address_of_its_own_with_the_keys_of_that_prefix()
    {
        var database = Database();
        var shape = PostalCodePlan.For(database, Project())!;
        var order = PostalCodePlan.AddressesOf(database.Tables.Single(t => t.TableName == "SalesOrder"), shape);
        Assert.HasCount(2, order);
        Assert.AreEqual("BillTo", order[0].Prefix);
        Assert.AreEqual("BillToStateProvinceId", order[0].State.Name);
        Assert.IsNull(order[0].PostalCodeKey);   // the bill-to address of this order keeps only text
        Assert.AreEqual("ShipTo", order[1].Prefix);
        Assert.AreEqual("ShipToCity", order[1].City.Name);
        Assert.AreEqual("ShipToPostalCodeId", order[1].PostalCodeKey!.Name);
        Assert.AreEqual("ShipToPostalCodeLocalityId", order[1].PlaceKey!.Name);
        Assert.AreEqual("ShipToCountryId", order[1].Country!.Name);

        var single = PostalCodePlan.AddressesOf(database.Tables.Single(t => t.TableName == "CustomerAddress"), shape);
        Assert.HasCount(1, single);
        Assert.AreEqual("", single[0].Prefix);
        Assert.AreEqual("PostalCodeId", single[0].PostalCodeKey!.Name);
        Assert.IsNull(single[0].PlaceKey);
        Assert.HasCount(0, PostalCodePlan.AddressesOf(database.Tables.Single(t => t.TableName == "PostalCodeLocality"), shape));
    }

    [TestMethod]
    public void An_address_that_keeps_its_postal_code_only_as_a_key_is_found_and_its_key_is_the_postal_code_box()
    {
        var database = Database();
        var shape = PostalCodePlan.For(database, Project())!;
        var address = PostalCodePlan.AddressesOf(database.Tables.Single(t => t.TableName == "ProfitCenter"), shape).Single();
        Assert.IsTrue(address.KeyOnly);
        Assert.IsNull(address.PostalText);
        Assert.AreEqual("PostalCodeId", address.Box.Name);
        Assert.AreEqual("PostalCodeLocalityId", address.PlaceKey!.Name);
        Assert.AreEqual("CountryId", address.Country!.Name);
        Assert.AreEqual("", address.Prefix);

        var project = Project();
        PostalCodePlan.Remember(database, project);
        var names = FormModel.For(database.Tables.Single(t => t.TableName == "ProfitCenter"), project).Columns.Select(c => c.Name);
        Assert.AreEqual("CountryId,PostalCodeId,City,StateProvinceId", string.Join(",", names));   // the key stays: it is the box

        string state = PostalCodeScreens.ReactState([address], "id");
        Expect.Contains(state, "async function fillAddressFromPostalCode(row: typeof selectedRow, text: string)");
        Expect.Contains(state, "const code = text.trim();");
        Expect.Contains(state, "`/api/postal-codes/${id}`");
        Expect.Contains(string.Join("\n", PostalCodeScreens.ReactKeyBox(address, "profitCenterPostalCodeId", "Postal Code", true)), "value={postalTexts['Address'] ?? ''}");
        Expect.Contains(PostalCodeScreens.ReactPostalBlur(address), "fillAddressFromPostalCode(selectedRow, postalTexts['Address'] ?? '')");

        string cs = PostalCodeWriter.File(shape, Project(), "ShopContext", []);
        Expect.Contains(cs, "app.MapGet(\"/api/postal-codes/{id:int}\", CodeOfAsync)");
    }

    [TestMethod]
    [DataRow("Missing", "Ef", "is not a table of the database")]
    [DataRow("PostalCode:Missing", "Ef", "Missing is not a table of the database")]
    [DataRow("PostalCode:Country", "Ef", "needs exactly one single-column foreign key to PostalCode")]
    [DataRow("PostalCode", "Routines", "needs AccessMode=Ef")]
    public void A_setting_that_cannot_work_is_reported(string setting, string access, string expected)
    {
        var problems = PostalCodePlan.Problems(Database(), Project(setting, access));
        Assert.HasCount(1, problems);
        Expect.Contains(problems[0], expected);
        Assert.IsNull(PostalCodePlan.For(Database(), Project(setting, access)));
    }

    [TestMethod]
    public void The_routes_answer_the_places_of_a_code_default_first_and_the_codes_of_a_place()
    {
        string cs = PostalCodeWriter.File(PostalCodePlan.For(Database(), Project())!, Project(), "ShopContext", []);
        Expect.Contains(cs, "app.MapGet(\"/api/postal-codes\", PlacesAsync)");
        Expect.Contains(cs, "app.MapGet(\"/api/postal-codes/codes\", CodesAsync)");
        Expect.Contains(cs, "orderby place.IsDefault descending, place.City");
        Expect.Contains(cs, "(country == null || postal.CountryId == country)");
        Expect.Contains(cs, "return text[..5];");   // a ZIP+4 is read as its five digits
        Assert.DoesNotContain("AllowAnonymous", cs);   // without ApiAuth every route is open already

        string withoutDefault = PostalCodeWriter.File(PostalCodePlan.For(Database(Places(withDefault: false)), Project())!, Project(), "ShopContext", []);
        Expect.Contains(withoutDefault, "orderby place.City");
        Expect.Contains(withoutDefault, ", false))");
    }

    [TestMethod]
    public void The_react_form_fills_the_city_and_state_and_offers_the_other_places()
    {
        var database = Database();
        var ship = PostalCodePlan.AddressesOf(database.Tables.Single(t => t.TableName == "SalesOrder"), PostalCodePlan.For(database, Project())!).Single(a => a.Prefix == "ShipTo");
        string state = PostalCodeScreens.ReactState([ship], "id");
        Expect.Contains(state, "async function fillShipToFromPostalCode(row: typeof selectedRow)");
        Expect.Contains(state, "`/api/postal-codes?code=${encodeURIComponent(code)}${(row.shipToCountryId ? `&country=${row.shipToCountryId}` : '')}`");
        Expect.Contains(state, "shipToCity: first.city, shipToStateProvinceId: first.stateId, shipToPostalCodeId: first.postalCodeId, shipToPostalCodeLocalityId: first.placeId");
        Expect.Contains(state, "{ ...row, shipToPostalCodeId: undefined, shipToPostalCodeLocalityId: undefined }");
        Expect.Contains(PostalCodeScreens.ReactPostalBlur(ship), "onBlur={() => void fillShipToFromPostalCode(selectedRow)}");
        Expect.Contains(PostalCodeScreens.ReactCityChange(ship), "...(place ? { shipToStateProvinceId: place.stateId, shipToPostalCodeLocalityId: place.placeId } : { shipToPostalCodeLocalityId: undefined })");
        Expect.Contains(PostalCodeScreens.ReactDatalist(ship), "<datalist id=\"postal-places-shipto\">");
    }

    [TestMethod]
    public void An_address_is_filled_in_the_order_country_postal_code_city_state_and_the_keys_the_lookup_fills_are_not_boxes()
    {
        var database = Database();
        var project = Project();
        PostalCodePlan.Remember(database, project);
        var order = FormModel.For(database.Tables.Single(t => t.TableName == "SalesOrder"), project);
        var names = order.Columns.Select(c => c.Name).ToList();
        Assert.AreEqual("ShipToCountryId,ShipToPostalCode,ShipToCity,ShipToStateProvinceId", string.Join(",", names.Take(4)));
        CollectionAssert.DoesNotContain(names, "ShipToPostalCodeId");
        CollectionAssert.DoesNotContain(names, "ShipToPostalCodeLocalityId");
        Assert.AreEqual("BillToPostalCode,BillToCity,BillToStateProvinceId", string.Join(",", names.Skip(4)));   // an address without a country box starts at the postal code
    }

    [TestMethod]
    public void A_country_box_clears_the_state_and_looks_the_code_up_again_and_the_state_box_lists_the_states_of_the_country()
    {
        var database = Database();
        var shape = PostalCodePlan.For(database, Project())!;
        var ship = PostalCodePlan.AddressesOf(database.Tables.Single(t => t.TableName == "SalesOrder"), shape).Single(a => a.Prefix == "ShipTo");
        Assert.AreEqual("CountryId", ship.StateCountry!.Name);
        string change = PostalCodeScreens.ReactCountryChange(ship, "Number(event.target.value)");
        Expect.Contains(change, "shipToCountryId: Number(event.target.value), shipToStateProvinceId: undefined, shipToPostalCodeId: undefined, shipToPostalCodeLocalityId: undefined");
        Expect.Contains(change, "void fillShipToFromPostalCode(next)");
        Assert.AreEqual("(postalStates[selectedRow.shipToCountryId ?? 0] ?? states)", PostalCodeScreens.ReactStateList(ship, "states"));
        string state = PostalCodeScreens.ReactState([ship], "id");
        Expect.Contains(state, "`/api/postal-codes/states?country=${country}`");

        string cs = PostalCodeWriter.File(shape, Project(), "ShopContext", []);
        Expect.Contains(cs, "app.MapGet(\"/api/postal-codes/states\", StatesAsync)");
        Expect.Contains(cs, ".Where(state => state.CountryId == country)");
        Expect.Contains(cs, ".OrderBy(state => state.Name)");
    }

    [TestMethod]
    public void The_postal_code_tables_are_never_enum_tables()
    {
        var codes = Sample.Table("PostalCode", Codes().Columns, Codes().ForeignKeys, rowCount: 3, lookup: true);
        Assert.IsFalse(Project().IsEnumTable(codes));
    }
}
