using System.Text;
using CodeGenNew.Core.Api;
using CodeGenNew.Core.Naming;

namespace CodeGenNew.Core.Manufacturer;

/// <summary> The generated ASP.NET API tests of <c>ManufacturerNumberTables</c>, appended to the product table's own test class by <see cref="RowShapeTests"/>: the pair is held by one product, a product is
/// found by its numbers, and its address is the pair. </summary>
public static class ManufacturerApiTests
{
    public static string Methods(ApiTestPlan plan, TableModel table, ProjectSettings project)
    {
        if (ManufacturerNumberPlan.For(table, project) is not { } shape || !ManufacturerTestPlan.Fits(shape.Maker) || !ManufacturerTestPlan.Fits(shape.Number))
            return "";
        string? numberBody = ManufacturerTestPlan.NumberRow(shape, project);
        var fills = new (string, string)[]
        {
            ("§KEY", plan.KeyJson), ("§MAKER", JsonNames.Camel(shape.Maker.Name)), ("§NUMBER", JsonNames.Camel(shape.Number.Name)),
            ("§T_TAKEN", ManufacturerWords.TakenType), ("§T_UNKNOWN", ManufacturerWords.UnknownType), ("§FIND", ManufacturerNumberPlan.FindRoute), ("§ADDRESS", ManufacturerNumberPlan.AddressRoute)
        };
        var o = new StringBuilder(TemplateText.FillAll(Text, fills));
        if (shape.Tenant is not null)
            o.Append(TemplateText.FillAll(TenantText, [.. fills, ("§ADMIN", project.AuthAdminRole)]));
        if (numberBody is not null)
        {
            string route = ApiRequests.Route(shape.Numbers!);
            o.Append(TemplateText.FillAll(OldText, [.. fills, ("§NUMBERROUTE", route), ("§NUMBERKEY", JsonNames.Camel(shape.Numbers!.PrimaryKeyColumns[0].Name)),
                ("§NUMBERBODY", numberBody.Replace("\"", "\"\"")), ("§LINK", JsonNames.Camel(shape.Link!.Name)), ("§VALUE", JsonNames.Camel(shape.Value!.Name))]));
        }
        return o.ToString();
    }

    private const string Text = """

    private static string Tag() => Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();

    private static Task<JsonObject> ProductAsync(string maker, string number) => MakeAsync(b => { b["§MAKER"] = maker; b["§NUMBER"] = number; });

    private static async Task<List<long>> FoundAsync(string query) =>
        (await ApiFixture.Client.GetFromJsonAsync<JsonArray>($"{Route}/§FIND?{query}"))!.Select(row => row!["§KEY"]!.GetValue<long>()).ToList();

    [TestMethod]
    public async Task A_manufacturer_and_number_another_product_holds_are_refused()
    {
        ApiFixture.RequireDatabase();
        string tag = Tag(), maker = "ZM" + tag, number = "N-" + tag;
        var first = await ProductAsync("  " + maker + " ", " " + number + " ");
        Assert.AreEqual(maker, first["§MAKER"]!.GetValue<string>(), "the code is trimmed");
        Assert.AreEqual(number, first["§NUMBER"]!.GetValue<string>(), "the number is trimmed");
        var again = await NewBodyAsync();
        again["§MAKER"] = maker.ToLowerInvariant();
        again["§NUMBER"] = number.ToLowerInvariant();
        using var refused = await ApiFixture.Client.PostAsJsonAsync(Route, again);
        Assert.AreEqual(HttpStatusCode.Conflict, refused.StatusCode, await refused.Content.ReadAsStringAsync());
        Assert.AreEqual("§T_TAKEN", (await refused.Content.ReadFromJsonAsync<JsonObject>())!["type"]!.GetValue<string>());
        var other = await ProductAsync("ZX" + tag, number);
        var second = await ProductAsync(maker, "S/" + tag);
        using var unchanged = await PutAsync(first, _ => { });
        Assert.IsTrue(unchanged.IsSuccessStatusCode, "a product saved again with its own pair is not refused");
        using var clash = await PutAsync(second, b => b["§NUMBER"] = number);
        Assert.AreEqual(HttpStatusCode.Conflict, clash.StatusCode, await clash.Content.ReadAsStringAsync());
        await RemoveAsync(first, other, second);
    }

    [TestMethod]
    public async Task A_product_is_found_by_its_number()
    {
        ApiFixture.RequireDatabase();
        string tag = Tag(), maker = "ZM" + tag, number = "N-" + tag;
        var first = await ProductAsync(maker, number);
        var other = await ProductAsync("ZX" + tag, number);
        long firstKey = first["§KEY"]!.GetValue<long>(), otherKey = other["§KEY"]!.GetValue<long>();
        var both = await FoundAsync("value=" + number.ToLowerInvariant());
        Assert.Contains(firstKey, both);
        Assert.Contains(otherKey, both);
        var one = await FoundAsync($"value={number}&manufacturer={maker.ToLowerInvariant()}");
        Assert.AreEqual(firstKey, one.Single(), "the manufacturer code narrows the search");
        Assert.IsEmpty(await FoundAsync("value=NOTHING" + tag));
        using var blank = await ApiFixture.Client.GetAsync($"{Route}/§FIND?value=%20");
        Assert.AreEqual(HttpStatusCode.BadRequest, blank.StatusCode);
        await RemoveAsync(first, other);
    }

    [TestMethod]
    public async Task The_address_of_a_product_is_its_manufacturer_and_number()
    {
        ApiFixture.RequireDatabase();
        string tag = Tag(), maker = "ZM" + tag, number = "S/" + tag;
        var first = await ProductAsync(maker, number);
        var found = (await ApiFixture.Client.GetFromJsonAsync<JsonObject>($"{Route}/§ADDRESS/{maker.ToLowerInvariant()}/{Uri.EscapeDataString(number)}"))!;
        Assert.AreEqual(first["§KEY"]!.GetValue<long>(), found["§KEY"]!.GetValue<long>(), "a number with a slash is addressed");
        using var unknown = await ApiFixture.Client.GetAsync($"{Route}/§ADDRESS/{maker}/NOTHING{tag}");
        Assert.AreEqual(HttpStatusCode.NotFound, unknown.StatusCode, await unknown.Content.ReadAsStringAsync());
        Assert.AreEqual("§T_UNKNOWN", (await unknown.Content.ReadFromJsonAsync<JsonObject>())!["type"]!.GetValue<string>());
        await RemoveAsync(first);
    }

""";

    private const string TenantText = """
    [TestMethod]
    public async Task Another_tenant_holds_its_own_manufacturer_and_number()
    {
        ApiFixture.RequireDatabase();
        if (ApiFixture.OtherTenantId is not int otherTenant)
        {
            Assert.Inconclusive("the database has one tenant only");
            return;
        }
        string tag = Tag(), maker = "ZM" + tag, number = "N-" + tag;
        var mine = await ProductAsync(maker, number);
        using var elsewhere = ApiFixture.ClientInTenant(otherTenant, "§ADMIN");
        var body = await NewBodyAsync();
        body["§MAKER"] = maker;
        body["§NUMBER"] = number;
        using var added = await elsewhere.PostAsJsonAsync(Route, body);
        Assert.AreEqual(HttpStatusCode.Created, added.StatusCode, await added.Content.ReadAsStringAsync());
        long theirs = (await added.Content.ReadFromJsonAsync<JsonObject>())!["§KEY"]!.GetValue<long>();
        Assert.AreEqual(mine["§KEY"]!.GetValue<long>(), (await FoundAsync("value=" + number)).Single(), "a tenant finds its own product only");
        var seen = (await elsewhere.GetFromJsonAsync<JsonArray>($"{Route}/§FIND?value={number}"))!;
        Assert.AreEqual(theirs, seen.Single()!["§KEY"]!.GetValue<long>(), "and so does the other");
        var addressed = (await elsewhere.GetFromJsonAsync<JsonObject>($"{Route}/§ADDRESS/{maker}/{number}"))!;
        Assert.AreEqual(theirs, addressed["§KEY"]!.GetValue<long>(), "the address is within the tenant");
        using (await elsewhere.DeleteAsync($"{Route}/{theirs}")) { }
        await RemoveAsync(mine);
    }

""";

    private const string OldText = """
    [TestMethod]
    public async Task An_old_number_leads_to_the_current_one()
    {
        ApiFixture.RequireDatabase();
        string tag = Tag(), maker = "ZM" + tag, number = "N-" + tag, old = "O-" + tag;
        var first = await ProductAsync(maker, number);
        long key = first["§KEY"]!.GetValue<long>();
        var body = JsonNode.Parse(@"§NUMBERBODY")!.AsObject();
        body["§LINK"] = key;
        body["§VALUE"] = old;
        using var added = await ApiFixture.Client.PostAsJsonAsync("§NUMBERROUTE", body);
        Assert.AreEqual(HttpStatusCode.Created, added.StatusCode, await added.Content.ReadAsStringAsync());
        long numberKey = (await added.Content.ReadFromJsonAsync<JsonObject>())!["§NUMBERKEY"]!.GetValue<long>();
        Assert.AreEqual(key, (await FoundAsync($"value={old}&manufacturer={maker}")).Single(), "the product is found by its old number");
        // the test client follows the redirect (without the sign-in header), so the address it ended at is read again
        using var moved = await ApiFixture.Client.GetAsync($"{Route}/§ADDRESS/{maker}/{old}");
        string ended = moved.RequestMessage!.RequestUri!.AbsolutePath;
        Assert.EndsWith($"/§ADDRESS/{maker}/{number}", ended);
        var current = (await ApiFixture.Client.GetFromJsonAsync<JsonObject>(ended))!;
        Assert.AreEqual(key, current["§KEY"]!.GetValue<long>(), "the old number leads to the product");
        using var elsewhere = await ApiFixture.Client.GetAsync($"{Route}/§ADDRESS/ZX{tag}/{old}");
        Assert.AreEqual(HttpStatusCode.NotFound, elsewhere.StatusCode, "another manufacturer's code does not find it");
        using (await ApiFixture.Client.DeleteAsync($"§NUMBERROUTE/{numberKey}")) { }
        await RemoveAsync(first);
    }

""";
}
