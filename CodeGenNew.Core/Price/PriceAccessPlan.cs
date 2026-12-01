using CodeGenNew.Core.Cart;
using CodeGenNew.Core.Tenant;

namespace CodeGenNew.Core.Price;

/// <summary> The column of the buyer table that holds a buyer's customer group, the group a price list may be limited to. </summary>
public sealed record PriceGroupShape(TableModel Table, ColumnModel Key, ColumnModel Column);

/// <summary> Who sees prices and which price list is theirs. <c>HiddenText</c> is set when prices are hidden: a visitor who has not signed in gets this text instead, and so does a signed-in person who is not a buyer and has none of <c>Roles</c> (empty: every signed-in person). <c>Person</c> says which buyer a signed-in person is; <c>Group</c> is the buyer's customer group. </summary>
public sealed record PriceAccess(string? HiddenText, IReadOnlyList<string> Roles, PriceGroupShape? Group, CartPerson? Person)
{
    public bool Hides => HiddenText is not null;

    /// <summary> Set when the buyers belong to a tenant: a signed-in person is a buyer only in the tenant that holds their buyer row. </summary>
    public PriceBuyerRows? InTenant { get; init; }

    /// <summary> Whether a signed-in buyer is priced by their own group, whatever group a request names. </summary>
    public bool OwnGroup => Group is not null && Person is not null;
}

/// <summary> The buyer table, its key and its tenant column. </summary>
public sealed record PriceBuyerRows(TableModel Table, ColumnModel Key, ColumnModel Tenant);

public static class PriceHiddenWords
{
    public const string Type = ProblemTypes.Prefix + "price-hidden";
    public const string Title = "Price hidden";
}

/// <summary> <c>HiddenPriceText=Call for price</c>, <c>PriceViewRoles=Billing,Manager</c> and <c>PriceGroupColumn=Customer.CustomerGroup</c>. </summary>
public static class PriceAccessPlan
{
    public static bool IsListed(ProjectSettings project) => project.HiddenPriceText.Length > 0 || project.PriceGroupColumn.Length > 0;

    /// <summary> The plan for a price table's router; null when it needs nothing more than the sign-in. </summary>
    public static PriceAccess? ForLookup(DatabaseModel? database, ProjectSettings project) =>
        database is not null && For(database, project) is { } access && (access.Hides || access.OwnGroup) ? access : null;

    /// <summary> Whether the table holds prices (a price table or its table of lists). </summary>
    public static bool IsPriceTable(ProjectSettings project, string table) =>
        PriceListPlan.Entries(project).Any(e => e.Table.EqualsIgnoreCase(table) || e.ListTable.EqualsIgnoreCase(table));

    /// <summary> The plan for the database; null when neither setting is there or one cannot be served (<see cref="Problems"/> says why). </summary>
    public static PriceAccess? For(DatabaseModel database, ProjectSettings project) => IsListed(project) && Resolve(database, project, out var access) is null ? access : null;

    public static List<string> Problems(DatabaseModel database, ProjectSettings project)
    {
        if (!IsListed(project))
            return project.PriceViewRoles.Length > 0 ? ["PriceViewRoles needs HiddenPriceText: the text a person who may not see prices gets."] : [];
        return Resolve(database, project, out _) is { } problem ? [problem] : [];
    }

    private static string? Resolve(DatabaseModel database, ProjectSettings project, out PriceAccess? access)
    {
        access = null;
        string? hidden = project.HiddenPriceText.Length > 0 ? project.HiddenPriceText : null;
        if (hidden is not null)
        {
            if (!project.ApiAuth)
                return "HiddenPriceText needs ApiAuth: without a sign-in every caller is a visitor.";
            if (!CartPlan.IsListed(project) && PriceListPlan.Entries(project).Count == 0)
                return "HiddenPriceText needs CartTable or PriceListTables: there is no price to hide.";
            if (hidden.Any(char.IsControl))
                return "HiddenPriceText must be one line of text.";
        }
        else if (project.PriceViewRoles.Length > 0)
            return "PriceViewRoles needs HiddenPriceText: the text a person who may not see prices gets.";

        var cart = CartPlan.For(database, project);
        PriceGroupShape? group = null;
        if (project.PriceGroupColumn.Length > 0)
        {
            string[] parts = project.PriceGroupColumn.Split('.', StringSplitOptions.TrimEntries);
            var table = parts.Length == 2 ? database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(parts[0])) : null;
            var column = table?.FindColumn(parts[^1]);
            if (table is null || column is not { IsStringColumn: true } || table.PrimaryKeyColumns is not [{ IsIntegerColumn: true } key])
                return $"PriceGroupColumn: {project.PriceGroupColumn} must be Table.Column, a text column of a table with a single whole-number key.";
            if (!PriceListPlan.Entries(project).Any(e => e.Group is not null))
                return "PriceGroupColumn needs PriceListTables whose entry names the customer group column of the price lists.";
            if (cart is not null && !cart.BuyerTable.TableName.EqualsIgnoreCase(table.TableName))
                return $"PriceGroupColumn: the group belongs to the cart's buyer, so it is a column of {cart.BuyerTable.TableName}.";
            group = new PriceGroupShape(table, key, column);
        }

        CartPerson? person = cart?.Person;
        if (person is null && group is not null)
        {
            person = CartPlan.PersonOf(database, project, group.Table, out string? problem);
            if (problem is not null)
                return problem;
        }
        PriceBuyerRows? inTenant = null;
        if (person is not null && (cart?.BuyerTable ?? group?.Table) is { } buyers && TenantPlan.OwnedBy(buyers, project) is { } owned)
            inTenant = new PriceBuyerRows(buyers, cart?.BuyerKey ?? group!.Key, owned.Column);
        access = new PriceAccess(hidden, hidden is null ? [] : WriteRolePlan.PriceViewFor(project), group, person) { InTenant = inTenant };
        return null;
    }
}
