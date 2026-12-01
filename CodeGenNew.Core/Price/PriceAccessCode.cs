using System.Text;

namespace CodeGenNew.Core.Price;

/// <summary> The C# that says whether a caller sees prices and which customer group is theirs, written as private members of each class that answers a price (the cart routes and the price table's shape). </summary>
public static class PriceAccessCode
{
    /// <summary> The members: <c>PriceBuyerAsync</c> when people are buyers, <c>BuyerGroupAsync</c> with a group, and <c>SeesPrices</c> and <c>PriceHidden</c> when prices are hidden. </summary>
    public static string Members(PriceAccess access, string contextType)
    {
        var b = new StringBuilder();
        string key = access.Person?.Buyer.CSharpBase() ?? access.Group?.Key.CSharpBase() ?? "int";
        void L(string text = "") => b.Append(text).Append('\n');
        if (access.Person is { } person)
        {
            L("    // the buyer the signed-in person is; null for a person who is no buyer");
            L($"    private static async Task<{key}?> PriceBuyerAsync({contextType} context, HttpContext http)");
            L("    {");
            L("        string name = http.User.Identity?.Name ?? \"\";");
            // the context shows only the caller's tenant, so a buyer of another tenant is none here
            string here = access.InTenant is { } rows ? $" && context.Set<{rows.Table.TableName}>().Any(b => b.{rows.Key.CSharpName()} == x.{person.Buyer.CSharpName()})" : "";
            L($"        return name.Length == 0 ? null : await context.Set<{person.Table.TableName}>().AsNoTracking().Where(x => x.{person.Name.CSharpName()} == name{here}).Select(x => ({key}?)x.{person.Buyer.CSharpName()}).FirstOrDefaultAsync();");
            L("    }");
            L();
        }
        if (access.Group is { } group)
        {
            L("    // the customer group of a buyer, which chooses the price list; null when they have none");
            L($"    private static async Task<string?> BuyerGroupAsync({contextType} context, {key}? buyer)");
            L("    {");
            L("        if (buyer is not { } wanted)");
            L("            return null;");
            L($"        string? group = await context.Set<{group.Table.TableName}>().AsNoTracking().Where(x => x.{group.Key.CSharpName()} == wanted).Select(x => x.{group.Column.CSharpName()}).FirstOrDefaultAsync();");
            L("        return string.IsNullOrWhiteSpace(group) ? null : group.Trim().ToUpperInvariant();");
            L("    }");
            L();
        }
        if (access.Hides)
        {
            string signedIn = "http.User.Identity?.IsAuthenticated == true";
            string role = access.Roles.Count == 0 ? "" : $"RoleGate.Allows(http.User, [{WriteRolePlan.Literal(access.Roles)}])";
            L("    // HiddenPriceText: a visitor sees no price; a signed-in buyer sees their own, anyone else needs a role of PriceViewRoles");
            if (AsksBuyer(access))
                L($"    private static async Task<bool> SeesPricesAsync({contextType} context, HttpContext http) =>\n        {signedIn} && ({role} || await PriceBuyerAsync(context, http) is not null);");
            else
                L($"    private static bool SeesPrices(HttpContext http) => {signedIn}{(role.Length == 0 ? "" : " && " + role)};");
            L();
            L($"    private static IResult PriceHidden() => Results.Problem(statusCode: {HttpStatus.Forbidden}, type: \"{PriceHiddenWords.Type}\", title: \"{PriceHiddenWords.Title}\", detail: {CSharpText.Quote(access.HiddenText!)});");
            L();
        }
        return b.ToString();
    }

    /// <summary> The expression that answers whether the caller of <c>http</c> sees prices. </summary>
    public static string Sees(PriceAccess access) => AsksBuyer(access) ? "await SeesPricesAsync(context, http)" : "SeesPrices(http)";

    // a buyer sees prices without one of the roles, so with roles the caller is looked up
    private static bool AsksBuyer(PriceAccess access) => access.Person is not null && access.Roles.Count > 0;
}
