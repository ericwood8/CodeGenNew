using CodeGenNew.Core.Api;
using CodeGenNew.Core.Naming;

namespace CodeGenNew.Core.OrderQuantity;

/// <summary> The generated ASP.NET API tests of <c>OrderQuantityTables</c>, appended to the line table's own test class by <see cref="RowShapeTests"/>, and the step that gives every new test line a quantity its
/// product's rule allows. </summary>
public static class OrderQuantityApiTests
{
    public static string Methods(ApiTestPlan plan, TableModel table, ProjectSettings project)
    {
        if (OrderQuantityPlan.For(table, project) is not { } shape)
            return "";
        string link = JsonNames.Camel(shape.Link.Name), quantity = JsonNames.Camel(shape.Quantity.Name);
        string context = shape.Prices is { } p ? JsonNames.Camel(p.Context.Name) : "";
        var fills = new List<(string, string)> { ("§CONTEXT", context.Length == 0 ? "" : $"{{(body[\"{context}\"] is {{ }} held ? \"&{shape.Prices!.Query}=\" + Uri.EscapeDataString(held.ToString()) : \"\")}}"), ("§KEY", plan.KeyJson), ("§LINK", link), ("§QTY", quantity), ("§RULE", OrderQuantityPlan.RuleRoute), ("§QUERY", OrderQuantityPlan.ProductQuery) };
        string text = TemplateText.FillAll(Allow, [.. fills]);
        // the rule is played on a product of the tests' own, so the project's products keep theirs
        if (shape.Key.IsIdentity && shape.ProductKey.IsIdentity && ApiTestPlan.For(shape.Product, project) is not null)
        {
            string set = (shape.Minimum is null ? "" : $"        product[\"{JsonNames.Camel(shape.Minimum.Name)}\"] = {OrderQuantityTestPlan.Minimum};\n")
                + (shape.Multiple is null ? "" : $"        product[\"{JsonNames.Camel(shape.Multiple.Name)}\"] = {OrderQuantityTestPlan.Multiple};\n");
            string refused = string.Concat(OrderQuantityTestPlan.Refused(shape).Select(q => $"        await RefusedQuantityAsync(line, {q});\n"));
            fills.AddRange([("§PRODUCTTESTS", shape.Product.TableName + "ApiTests"), ("§PRODUCTROUTE", ApiRequests.Route(shape.Product)), ("§PRODUCTKEY", JsonNames.Camel(shape.ProductKey.Name)), ("§SET", set),
                ("§REFUSED", refused), ("§ALLOWED", OrderQuantityTestPlan.Allowed.ToString()), ("§FIRSTOFF", OrderQuantityTestPlan.Refused(shape)[0].ToString()), ("§WORDS", OrderQuantityTestPlan.Words(shape)),
                ("§TYPE", OrderQuantityWords.RefusedType)]);
            text += TemplateText.FillAll(Rule, [.. fills]);
        }
        return text;
    }

    private const string Allow = """

    // a new test line takes the first quantity the order rule of its product allows
    private static async Task<JsonObject> WithAllowedQuantityAsync(JsonObject body)
    {
        if (body["§LINK"] is { } product)
        {
            using var answer = await ApiFixture.Client.GetAsync($"{Route}/§RULE?§QUERY={product.ToJsonString()}§CONTEXT");
            if (answer.IsSuccessStatusCode && (await answer.Content.ReadFromJsonAsync<JsonObject>())!["first"] is { } first)
            {
                decimal value = first.GetValue<decimal>();
                body["§QTY"] = value % 1 == 0 ? JsonValue.Create((long)value) : JsonValue.Create(value);
            }
        }
        return body;
    }

""";

    private const string Rule = """
    private static async Task RefusedQuantityAsync(JsonObject line, int quantity)
    {
        var body = line.DeepClone().AsObject();
        body["§QTY"] = quantity;
        using var refused = await ApiFixture.Client.PostAsJsonAsync(Route, body);
        Assert.AreEqual(HttpStatusCode.BadRequest, refused.StatusCode, await refused.Content.ReadAsStringAsync());
        var problem = (await refused.Content.ReadFromJsonAsync<JsonObject>())!;
        Assert.AreEqual("§TYPE", problem["type"]!.GetValue<string>());
        StringAssert.Contains(problem["detail"]!.GetValue<string>(), "§WORDS", "the rule is named");
    }

    [TestMethod]
    public async Task A_quantity_the_order_rule_does_not_allow_is_refused_with_the_rule()
    {
        ApiFixture.RequireDatabase();
        var client = ApiFixture.Client;
        var product = await §PRODUCTTESTS.NewBodyAsync();
§SET        using var made = await client.PostAsJsonAsync("§PRODUCTROUTE", product);
        Assert.AreEqual(HttpStatusCode.Created, made.StatusCode, await made.Content.ReadAsStringAsync());
        long productKey = (await made.Content.ReadFromJsonAsync<JsonObject>())!["§PRODUCTKEY"]!.GetValue<long>();
        long? lineKey = null;
        try
        {
            var rule = (await client.GetFromJsonAsync<JsonObject>($"{Route}/§RULE?§QUERY={productKey}"))!;
            Assert.AreEqual("§WORDS", rule["text"]!.GetValue<string>());
            var line = await NewBodyAsync();
            line["§LINK"] = productKey;
            line["§QTY"] = §ALLOWED;
§REFUSED            using var added = await client.PostAsJsonAsync(Route, line);
            Assert.AreEqual(HttpStatusCode.Created, added.StatusCode, await added.Content.ReadAsStringAsync());
            var row = (await added.Content.ReadFromJsonAsync<JsonObject>())!;
            lineKey = row["§KEY"]!.GetValue<long>();
            var change = row.DeepClone().AsObject();
            change["§QTY"] = §FIRSTOFF;
            using var refused = await client.PutAsJsonAsync($"{Route}/{lineKey}", change);
            Assert.AreEqual(HttpStatusCode.BadRequest, refused.StatusCode, await refused.Content.ReadAsStringAsync());
            var kept = (await client.GetFromJsonAsync<JsonObject>($"{Route}/{lineKey}"))!;
            Assert.AreEqual(§ALLOWEDm, kept["§QTY"]!.GetValue<decimal>(), "nothing is rounded or saved");
        }
        finally
        {
            if (lineKey is not null)
                using (await client.DeleteAsync($"{Route}/{lineKey}")) { }
            using (await client.DeleteAsync($"§PRODUCTROUTE/{productKey}")) { }
        }
    }

""";
}
