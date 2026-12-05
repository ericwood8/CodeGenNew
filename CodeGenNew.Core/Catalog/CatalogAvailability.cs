namespace CodeGenNew.Core.Catalog;

/// <summary> The availability sentence of a product row (<c>AvailabilityBadges</c>): "In stock" when what is available covers the product's order minimum, "n days lead time" when it does not but the product has a lead time, and "Call for Availability" when the shop does not know.
/// The rule is written once here; each API gets a small function with the same rule and the same words, and a test plays them against each other. No quantity is part of the answer unless <c>AvailabilityShowQuantity</c> is on, and then it is the words "12 in stock". </summary>
/// <summary> The switch of a branch (<c>AvailabilityBranchColumn</c>): the tenant table, its key and the true/false column that says whether the branch shows the availability sentence. </summary>
public sealed record AvailabilityBranch(TableModel Tenant, ColumnModel Key, ColumnModel Switch);

public static class CatalogAvailability
{
    public const string InStock = CatalogWords.StockIn;
    public const string Call = "Call for Availability";
    public static readonly string[] LeadColumns = ["LeadTimeDays", "LeadDays", "LeadTime"];
    public static readonly string[] MinimumColumns = ["MinimumOrderQuantity", "MinOrderQty", "MinimumQuantity", "OrderMinimum", "MinOrder"];

    /// <summary> The sentence for what is available (null when the product has no stock rows), the lead time in days (null when there is none) and the order minimum (null or zero when there is none). </summary>
    public static string Text(decimal? available, int? leadDays, decimal? minimum = null, bool quantity = false) =>
        available is > 0 && (minimum is null || available >= minimum) ? (quantity ? Quantity(available.Value) + " in stock" : InStock)
        : leadDays is > 0 ? Lead(leadDays.Value)
        : Call;

    public static string Lead(int days) => days == 1 ? "1 day lead time" : $"{days} days lead time";

    /// <summary> A quantity as the answer writes it: at most four decimals, none when whole. </summary>
    public static string Quantity(decimal value) => value.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary> The switch of a branch, or null when the project names none or the tenant table cannot hold it. </summary>
    public static AvailabilityBranch? BranchOf(DatabaseModel database, ProjectSettings project)
    {
        if (project.AvailabilityBranchColumn is not { } name || Tenant.TenantPlan.TenantTableOf(database, project) is not { } tenant || Tenant.TenantPlan.KeyOf(tenant) is not { } key || Tenant.TenantPlan.HostColumnOf(database, project) is null)
            return null;
        return tenant.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(name) && c.IsBooleanColumn) is { } found ? new AvailabilityBranch(tenant, key, found) : null;
    }

    /// <summary> The C# function that says whether the branch of the request shows availability. </summary>
    public static string CSharpBranch(CatalogShape s, string contextType) => $$"""
    /// <summary> Whether the branch the host name names shows the availability sentence: its tenant row has the switch on. A host that names no branch shows it. </summary>
    public static async Task<bool> AvailabilityOnAsync({{contextType}} context, HttpContext http)
    {
        if (await TenantHost.FindAsync(context, http, http.RequestAborted) is not int branch)
            return true;
        return await context.Set<{{s.Branch!.Tenant.TableName}}>().IgnoreQueryFilters().AsNoTracking().Where(t => t.{{s.Branch.Key.CSharpName()}} == branch).Select(t => t.{{s.Branch.Switch.CSharpName()}} != false).FirstOrDefaultAsync(http.RequestAborted);
    }
""";

    /// <summary> The lead time column of a product table: a whole number column named like <see cref="LeadColumns"/>. </summary>
    public static ColumnModel? LeadColumn(TableModel product) =>
        LeadColumns.Select(n => product.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(n))).FirstOrDefault(c => c is { IsIntegerColumn: true });

    /// <summary> The order minimum column of a product table: a number column named like <see cref="MinimumColumns"/>. </summary>
    public static ColumnModel? MinimumColumn(TableModel product) =>
        MinimumColumns.Select(n => product.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(n))).FirstOrDefault(c => c is { IsNumericColumn: true });

    /// <summary> The three values of a product the C# function reads, as members of an anonymous type in a query over <c>x</c>. </summary>
    public static string CSharpColumns(CatalogShape s) =>
        $"Available = {(s.Stock is null ? "(decimal?)null" : "(decimal?)" + CatalogStockWriter.AvailableExpression(s))}, Lead = {(s.Lead is null ? "(int?)null" : "(int?)x." + s.Lead.CSharpName())}, Minimum = {(s.Minimum is null ? "(decimal?)null" : "(decimal?)x." + s.Minimum.CSharpName())}";

    /// <summary> The C# function that gives the sentence of each of a few products at once, by key: the strips of the home page and the lines of a cart call it. </summary>
    public static string CSharpByKey(CatalogShape s, string contextType) => $$"""
    /// <summary> The availability sentence of each of the products, by key. </summary>
    public static async Task<Dictionary<{{s.Key.CSharpBase()}}, string>> AvailabilityByKeyAsync({{contextType}} context, IEnumerable<{{s.Key.CSharpBase()}}> keys)
    {
        var ids = keys.Distinct().ToList();
        var rows = await context.Set<{{s.Product.TableName}}>().AsNoTracking().Where(x => ids.Contains(x.{{s.Key.CSharpName()}}))
            .Select(x => new { Id = x.{{s.Key.CSharpName()}}, {{CSharpColumns(s)}} }).ToListAsync();
        return rows.ToDictionary(r => r.Id, r => AvailabilityText(r.Available, r.Lead, r.Minimum));
    }
""";

    /// <summary> The C# function of the ASP.NET catalog. </summary>
    public static string CSharp(bool quantity = false) => $$"""
    /// <summary> The availability sentence of a row: in stock, the lead time, or a call. </summary>
    public static string AvailabilityText(decimal? available, int? leadDays, decimal? minimum = null) =>
        available is > 0 && (minimum is null || available >= minimum) ? {{(quantity ? "available.Value.ToString(\"0.####\", System.Globalization.CultureInfo.InvariantCulture) + \" in stock\"" : "\"" + InStock + "\"")}} : leadDays is > 0 ? (leadDays == 1 ? "1 day lead time" : leadDays + " days lead time") : "{{Call}}";
""";

    /// <summary> The Python function of the Python catalog. </summary>
    public static string Python(bool quantity = false) => $$""""
def availability_text(available, lead_days, minimum=None):
    """The availability sentence of a row: in stock, the lead time, or a call."""
    if available is not None and available > 0 and (minimum is None or available >= minimum):
        return {{(quantity ? "f\"{float(available):.4f}\".rstrip(\"0\").rstrip(\".\") + \" in stock\"" : "\"" + InStock + "\"")}}
    if lead_days is not None and lead_days > 0:
        return "1 day lead time" if lead_days == 1 else f"{lead_days} days lead time"
    return "{{Call}}"
"""";

    /// <summary> The Rust function of the Rust catalog. </summary>
    public static string Rust(bool quantity = false) => $$"""
/// The availability sentence of a row: in stock, the lead time, or a call.
fn availability_text(available: Option<f64>, lead_days: Option<i64>, minimum: Option<f64>) -> String {
    match (available, lead_days) {
        (Some(a), _) if a > 0.0 && minimum.map_or(true, |m| a >= m) => {{(quantity ? "format!(\"{} in stock\", format!(\"{:.4}\", a).trim_end_matches('0').trim_end_matches('.'))" : "\"" + InStock + "\".to_string()")}},
        (_, Some(1)) => "1 day lead time".to_string(),
        (_, Some(d)) if d > 1 => format!("{d} days lead time"),
        _ => "{{Call}}".to_string(),
    }
}
""";
}
