using CodeGenNew.Core.Naming;
using CodeGenNew.Core.Content;
using CodeGenNew.Core.Settings;
using CodeGenNew.Core.Shipping;

namespace CodeGenNew.Core.Cart;

/// <summary> The words, problem types and routes of the access request and the credit application download, the same in every stack. </summary>
public static class AccessRequestWords
{
    public const string Route = "access-request";
    public const string Path = "/api/" + Route;
    public const string ApproveRoute = "approve";
    public const string RefuseRoute = "refuse";
    public const string Pending = "pending";
    public const string Approved = "approved";
    public const string Refused = "refused";

    /// <summary> Days a password setting token made by an approval stays valid. </summary>
    public const int LinkDays = 7;

    /// <summary> The login of the new person is a hash that matches no password, so nobody signs in until the person has set one. </summary>
    public const string NoPassword = "!";

    public const string InvalidType = ProblemTypes.Prefix + "access-request-invalid";
    public const string InvalidTitle = "Not a valid request";
    public const string Required = "Fill in the boxes marked required.";
    public const string BadEmail = "Give a valid email.";
    public static string TooLong(string field, int max) => $"{field} is longer than {max} characters.";
    public const string UnknownType = ProblemTypes.Prefix + "access-request-unknown";
    public const string UnknownTitle = "Not found";
    public const string Unknown = "There is no such access request.";
    public const string DecidedType = ProblemTypes.Prefix + "access-request-decided";
    public const string DecidedTitle = "Already decided";
    public const string Decided = "This access request has been decided already.";
    public const string TakenType = ProblemTypes.Prefix + "access-request-taken";
    public const string TakenTitle = "User name in use";
    public const string Taken = "A person with that user name exists already.";
    public const string Received = "Your request has been received. A person of the branch will answer it.";

    public const string CreditRoute = "credit-application";
    public const string CreditPath = "/api/" + CreditRoute;

    public const string TokenParameter = "token";
}

/// <summary> One box of the application form: a text column of the applicant table. </summary>
public sealed record AccessRequestField(ColumnModel Column, string Json, string Label, bool Required, int Max);

/// <summary> The password token row an approval writes (<c>TokenTables</c> row named like a reset, with a person column). </summary>
public sealed record AccessRequestLink(TokenShape Token);

/// <summary> The applicant table (<c>AccessRequestTables</c>), the user table an approval writes a row to, the customer (cart buyer) table it writes a row to, and the optional password token table. </summary>
public sealed record AccessRequestShape(CartShape Cart, UserTableShape User, ColumnModel UserKey, TableModel Table, ColumnModel Key, ColumnModel Status, ColumnModel Name, ColumnModel Email,
    IReadOnlyList<AccessRequestField> Fields, ColumnModel? BuyerName, ColumnModel? BuyerEmail, ColumnModel? UserBuyer, AccessRequestLink? Link, CreditApplicationShape? Credit)
{
    public TableModel BuyerTable => Cart.BuyerTable;

    public ColumnModel BuyerKey => Cart.BuyerKey;

    /// <summary> Every box of the form, the name and the email first. </summary>
    public IReadOnlyList<AccessRequestField> Boxes =>
    [
        new AccessRequestField(Name, JsonNames.Camel(Name.Name), Labels.Words(Name.Name), true, Max(Name)),
        new AccessRequestField(Email, JsonNames.Camel(Email.Name), Labels.Words(Email.Name), true, Max(Email)),
        .. Fields,
    ];

    public static int Max(ColumnModel c) => c.CharacterLength > 0 ? c.CharacterLength : 0;
}

/// <summary> The credit application document: the asset row whose file <c>GET credit-application</c> serves to anyone (<c>CreditApplicationAsset=Asset:3</c>). </summary>
public sealed record CreditApplicationShape(AssetShape Asset, string KeyText);

public static class AccessRequestPlan
{
    public static bool IsListed(ProjectSettings project) => project.AccessRequestTables.Length > 0;

    public static bool CreditIsListed(ProjectSettings project) => project.CreditApplicationAsset.Length > 0;

    /// <summary> The access request, or null when the project names none or the settings do not fit. </summary>
    public static AccessRequestShape? For(DatabaseModel database, ProjectSettings project) =>
        IsListed(project) && CartPlan.For(database, project) is { } cart ? Resolve(cart, database, project, out _) : null;

    /// <summary> The credit application download, or null when there is none or it does not fit. </summary>
    public static CreditApplicationShape? CreditFor(DatabaseModel database, ProjectSettings project) =>
        CreditIsListed(project) && CartPlan.For(database, project) is not null ? ResolveCredit(database, project, out _) : null;

    public static List<string> Problems(DatabaseModel database, ProjectSettings project)
    {
        var problems = new List<string>();
        if (CreditIsListed(project) && CartPlan.For(database, project) is null)
            problems.Add("CreditApplicationAsset needs CartTable.");
        else if (CreditIsListed(project))
        {
            ResolveCredit(database, project, out string? creditProblem);
            if (creditProblem is not null)
                problems.Add(creditProblem);
        }
        if (!IsListed(project))
            return problems;
        if (CartPlan.For(database, project) is not { } cart)
        {
            problems.Add("AccessRequestTables needs CartTable.");
            return problems;
        }
        Resolve(cart, database, project, out string? problem);
        if (problem is not null)
            problems.Add(problem);
        return problems;
    }

    private static CreditApplicationShape? ResolveCredit(DatabaseModel database, ProjectSettings project, out string? problem)
    {
        problem = null;
        string[] parts = project.CreditApplicationAsset.Split(':', 2, StringSplitOptions.TrimEntries);
        if (parts.Length != 2 || parts[1].Length == 0 || !long.TryParse(parts[1], out _))
        {
            problem = "CreditApplicationAsset must be Table:Key, the AssetTables table and the whole-number key of the row.";
            return null;
        }
        var table = database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(parts[0]));
        if (table is null)
        {
            problem = $"CreditApplicationAsset: {parts[0]} is not a table of the database.";
            return null;
        }
        if (AssetPlan.For(table, project) is not { } asset)
        {
            problem = $"CreditApplicationAsset: {table.TableName} is not in AssetTables, or its columns do not fit.";
            return null;
        }
        if (!asset.Key.IsIntegerColumn)
        {
            problem = $"CreditApplicationAsset: {table.TableName} needs a whole-number key.";
            return null;
        }
        return new CreditApplicationShape(asset, parts[1]);
    }

    private static AccessRequestShape? Resolve(CartShape cart, DatabaseModel database, ProjectSettings project, out string? problem)
    {
        problem = null;
        string[] parts = project.AccessRequestTables.Split(':', StringSplitOptions.TrimEntries);
        string prefix = "AccessRequestTables";
        if (!project.ApiAuth || UserTable.Resolve(database, project).Plan is not { } user)
        {
            problem = $"{prefix} needs ApiAuth and a UserTable: approving a request makes a person who signs in.";
            return null;
        }
        if (cart.Tenanted)
        {
            problem = $"{prefix} does not work with tenants: a request has no tenant.";
            return null;
        }
        var table = database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(parts[0]));
        if (table is null)
        {
            problem = $"{prefix}: {parts[0]} is not a table of the database.";
            return null;
        }
        if (table.TableName.EqualsIgnoreCase(user.Table.TableName) || table.TableName.EqualsIgnoreCase(cart.BuyerTable.TableName))
        {
            problem = $"{prefix}: {table.TableName} must be a table of its own, not the user table or the customer table.";
            return null;
        }
        if (CartPlan.SingleKey(table) is not { } key)
        {
            problem = $"{prefix}: {table.TableName} needs a single whole-number key.";
            return null;
        }
        ColumnModel? Named(string? wanted, params string[] usual) =>
            wanted is not null ? table.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(wanted)) : table.Columns.FirstOrDefault(c => usual.Any(u => c.Name.EqualsIgnoreCase(u)));
        var name = Named(SettingParts.At(parts, 1), "Name", "FullName", "ContactName");
        var email = Named(SettingParts.At(parts, 2), "Email", "EmailAddress", "ContactEmail");
        var status = Named(SettingParts.At(parts, 3), "Status", "State");
        if (name is not { IsStringColumn: true } || email is not { IsStringColumn: true } || status is not { IsStringColumn: true })
        {
            problem = $"{prefix}: {table.TableName} needs text columns for the name (Name), the email (Email) and the status (Status); name them as {table.TableName}:Name:Email:Status.";
            return null;
        }
        if (status.CharacterLength is > 0 and < 8)
        {
            problem = $"{prefix}: {table.TableName}.{status.Name} must hold at least 8 characters (pending, approved, refused).";
            return null;
        }
        var shown = new[] { key, status, name, email };
        var fields = table.Columns.Where(c => c.IsStringColumn && !c.IsComputed && !c.IsIdentity && !shown.Contains(c) && !c.IsCredentialColumn)
            .Select(c => new AccessRequestField(c, JsonNames.Camel(c.Name), Labels.Words(c.Name), !c.IsNullable, AccessRequestShape.Max(c))).ToList();
        if (Unfilled(table, [key, status, name, email, .. fields.Select(f => f.Column)]) is { } missing)
        {
            problem = $"{prefix}: {missing}";
            return null;
        }

        var buyerName = cart.BuyerName;
        var buyerEmail = BuyerEmail(cart.BuyerTable, project);
        if (buyerName is null && buyerEmail is null)
        {
            problem = $"{prefix}: {cart.BuyerTable.TableName} needs a name column (Name) or an email column (Email) to keep the new customer.";
            return null;
        }
        if (Unfilled(cart.BuyerTable, [cart.BuyerKey, buyerName, buyerEmail]) is { } buyerMissing)
        {
            problem = $"{prefix}: {buyerMissing}";
            return null;
        }
        if (user.Table.PrimaryKeyColumns is not [{ IsIntegerColumn: true } userKey])
        {
            problem = $"{prefix}: {user.Table.TableName} needs a single whole-number key.";
            return null;
        }
        var userBuyer = cart.Person?.Buyer;
        if (Unfilled(user.Table, [userKey, user.UserName, user.PasswordHash, userBuyer]) is { } userMissing)
        {
            problem = $"{prefix}: {userMissing}";
            return null;
        }
        if (!cart.BuyerKey.IsIntegerColumn)
        {
            problem = $"{prefix}: {cart.BuyerTable.TableName} needs a whole-number key.";
            return null;
        }

        AccessRequestLink? link = null;
        var reset = database.Tables.Where(t => TokenPlan.IsListed(t.TableName, project) && t.TableName.ContainsIgnoreCase("Reset")).Select(t => TokenPlan.For(t, project)).OfType<TokenShape>().FirstOrDefault();
        if (reset is { Person: not null, Family: null })
        {
            if (Unfilled(reset.Table, [reset.Key, reset.Hash, reset.Expiry, reset.Person, .. reset.Ends.Where(e => e.IsBooleanColumn)]) is { } tokenMissing)
            {
                problem = $"{prefix}: {tokenMissing}";
                return null;
            }
            if (!reset.Hash.IsStringColumn || reset.Key.IsIntegerColumn is false)
                reset = null;
            if (reset is not null)
                link = new AccessRequestLink(reset);
        }
        return new AccessRequestShape(cart, user, userKey, table, key, status, name, email, fields, buyerName, buyerEmail, userBuyer, link, CreditFor(database, project));
    }

    private static ColumnModel? BuyerEmail(TableModel buyer, ProjectSettings project)
    {
        string[] usual = project.OrderTrackEmail.Length > 0 ? [project.OrderTrackEmail, "Email", "EmailAddress"] : ["Email", "EmailAddress"];
        return buyer.Columns.FirstOrDefault(c => c.IsStringColumn && usual.Any(u => c.Name.EqualsIgnoreCase(u)));
    }

    private static string? Unfilled(TableModel table, IEnumerable<ColumnModel?> written)
    {
        var names = written.OfType<ColumnModel>().Select(c => c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missing = table.Columns.Where(c => CartPlan.MustFill(c) && !names.Contains(c.Name)).Select(c => c.Name).ToList();
        return missing.Count == 0 ? null : $"{table.TableName} has columns that need a value the access request cannot give ({string.Join(", ", missing)}); give them defaults or allow NULL.";
    }
}
