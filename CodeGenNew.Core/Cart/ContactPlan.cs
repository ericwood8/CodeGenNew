using CodeGenNew.Core.Settings;

namespace CodeGenNew.Core.Cart;

/// <summary> The words, problem types and route of Contact Us, the same in every stack. </summary>
public static class ContactWords
{
    public const string Route = "contact";
    public const string Path = "/api/" + Route;
    public const string InvalidType = ProblemTypes.Prefix + "contact-invalid";
    public const string InvalidTitle = "Not a valid message";
    public const string NeedsEmail = "Give a valid email address.";
    public const string Received = "received";
    public const int NameLimit = 200;
    public const int EmailLimit = 254;
    public const int SubjectLimit = 200;
    public const int MessageLimit = 4000;
}

/// <summary> The branch table (<c>BranchTables</c>): a row for each branch with its address, hours, phone, email and map link; every column but the name may be missing. </summary>
public sealed record BranchShape(TableModel Table, ColumnModel Key, ColumnModel Name, ColumnModel? Address, ColumnModel? Hours, ColumnModel? Phone, ColumnModel? Email, ColumnModel? Map);

/// <summary> The table the contact form writes to (<c>SupportMessageTable</c>): the sender's email and the message, and the name, subject and a received time when the table has them. </summary>
public sealed record SupportShape(TableModel Table, ColumnModel Key, ColumnModel? Name, ColumnModel Email, ColumnModel? Subject, ColumnModel Message, ColumnModel? Created)
{
    /// <summary> The form fields the table holds, in the order of the form: the JSON name, the label and the column. </summary>
    public IEnumerable<(string Field, string Label, ColumnModel Column, int Fallback)> Fields()
    {
        if (Name is not null)
            yield return ("name", "Name", Name, ContactWords.NameLimit);
        yield return ("email", "Email", Email, ContactWords.EmailLimit);
        if (Subject is not null)
            yield return ("subject", "Subject", Subject, ContactWords.SubjectLimit);
        yield return ("message", "Message", Message, ContactWords.MessageLimit);
    }

    /// <summary> The most characters a field may hold: the column's own limit, else a fixed one. </summary>
    public static int Limit(ColumnModel column, int fallback) => column.CharacterLength > 0 ? column.CharacterLength : fallback;
}

/// <summary> Contact Us: <c>GET contact</c> answers the branches and whether a message may be sent, <c>POST contact</c> writes one row of the support message table. Both are open to anyone,
/// limited to <c>CartVisitorPerMinute</c> requests a minute for one address. </summary>
public sealed record ContactShape(BranchShape? Branch, SupportShape? Support);

public static class ContactPlan
{
    public static readonly string[] BranchNames = ["Name", "BranchName", "Title"];
    public static readonly string[] AddressNames = ["Address", "StreetAddress", "Address1", "Street"];
    public static readonly string[] HoursNames = ["Hours", "OpeningHours", "BusinessHours", "HoursOfOperation"];
    public static readonly string[] PhoneNames = ["Phone", "PhoneNumber", "Telephone", "Tel"];
    public static readonly string[] EmailNames = ["Email", "EmailAddress", "ContactEmail"];
    public static readonly string[] MapNames = ["MapUrl", "MapLink", "Map", "DirectionsUrl", "DirectionsLink"];
    public static readonly string[] SenderNames = ["Name", "SenderName", "ContactName", "FullName"];
    public static readonly string[] SenderEmailNames = ["Email", "EmailAddress", "SenderEmail", "ContactEmail"];
    public static readonly string[] SubjectNames = ["Subject", "Topic"];
    public static readonly string[] MessageNames = ["Message", "Body", "Details", "Comments", "Text"];
    public static readonly string[] CreatedNames = ["CreatedOn", "CreatedAt", "CreatedDate", "ReceivedOn", "SentOn", "SubmittedOn", "Created"];

    public static bool IsListed(ProjectSettings project) => project.BranchTables.Length > 0 || project.SupportMessageTable.Length > 0;

    public static ContactShape? For(DatabaseModel database, ProjectSettings project) =>
        IsListed(project) && Problems(database, project).Count == 0 ? new ContactShape(Branch(database, project, out _), Support(database, project, out _)) : null;

    /// <summary> Whether the table is one the contact routes read or write. </summary>
    public static bool IsContactTable(string table, ProjectSettings project) =>
        project.SupportMessageTable.EqualsIgnoreCase(table) || project.BranchTables.Any(t => t.EqualsIgnoreCase(table));

    public static List<string> Problems(DatabaseModel database, ProjectSettings project)
    {
        var problems = new List<string>();
        if (!IsListed(project))
            return problems;
        if (project.BranchTables.Length > 1)
            problems.Add("BranchTables takes one table.");
        else if (project.BranchTables.Length == 1)
        {
            Branch(database, project, out string? problem);
            if (problem is not null)
                problems.Add(problem);
        }
        if (project.SupportMessageTable.Length > 0)
        {
            Support(database, project, out string? problem);
            if (problem is not null)
                problems.Add(problem);
        }
        return problems;
    }

    private static ColumnModel? Find(TableModel table, string[] names) =>
        names.Select(n => table.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(n) && c.IsStringColumn && !c.IsPrimaryKey && !c.IsCredentialColumn)).FirstOrDefault(c => c is not null);

    private static string? Refused(TableModel table, ProjectSettings project) =>
        OwnedTable.OwnerColumn(table, project) is not null || OwnedTable.Through(table, project) is not null || Tenant.TenantPlan.OwnedBy(table, project) is not null
            ? $"{table.TableName} is owned by a person or a tenant, and a visitor has neither."
            : null;

    private static BranchShape? Branch(DatabaseModel database, ProjectSettings project, out string? problem)
    {
        problem = null;
        if (project.BranchTables.Length != 1)
            return null;
        string name = project.BranchTables[0];
        if (database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(name)) is not { } table)
        {
            problem = $"BranchTables: {name} is not a table of the database.";
            return null;
        }
        if (Refused(table, project) is { } refused)
        {
            problem = $"BranchTables: {refused}";
            return null;
        }
        if (table.PrimaryKeyColumns is not [var key] || Find(table, BranchNames) is not { } branchName)
        {
            problem = $"BranchTables: {table.TableName} needs a single key column and a text column named {string.Join(", ", BranchNames)}.";
            return null;
        }
        return new BranchShape(table, key, branchName, Other(table, AddressNames, branchName), Other(table, HoursNames, branchName), Other(table, PhoneNames, branchName), Other(table, EmailNames, branchName), Other(table, MapNames, branchName));
    }

    private static ColumnModel? Other(TableModel table, string[] names, ColumnModel not) => Find(table, names) is { } found && !found.Name.EqualsIgnoreCase(not.Name) ? found : null;

    private static SupportShape? Support(DatabaseModel database, ProjectSettings project, out string? problem)
    {
        problem = null;
        string name = project.SupportMessageTable;
        if (name.Length == 0)
            return null;
        if (database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(name)) is not { } table)
        {
            problem = $"SupportMessageTable: {name} is not a table of the database.";
            return null;
        }
        if (Refused(table, project) is { } refused)
        {
            problem = $"SupportMessageTable: {refused}";
            return null;
        }
        if (table.PrimaryKeyColumns is not [{ IsIntegerColumn: true } key])
        {
            problem = $"SupportMessageTable: {table.TableName} needs a single whole-number key.";
            return null;
        }
        var email = Find(table, SenderEmailNames);
        var message = Find(table, MessageNames);
        if (email is null || message is null || email.Name.EqualsIgnoreCase(message.Name))
        {
            problem = $"SupportMessageTable: {table.TableName} needs a text column named {string.Join(", ", SenderEmailNames)} and one named {string.Join(", ", MessageNames)}.";
            return null;
        }
        var sender = Find(table, SenderNames);
        var subject = Find(table, SubjectNames);
        var taken = new List<ColumnModel> { email, message };
        if (sender is not null && taken.All(c => !c.Name.EqualsIgnoreCase(sender.Name)))
            taken.Add(sender);
        else
            sender = null;
        if (subject is not null && taken.All(c => !c.Name.EqualsIgnoreCase(subject.Name)))
            taken.Add(subject);
        else
            subject = null;
        var created = CreatedNames.Select(n => table.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(n) && c.IsDateColumn)).FirstOrDefault(c => c is not null);
        if (created is not null)
            taken.Add(created);
        // a column the form cannot fill and the database does not default would refuse every message
        var unfilled = table.Columns.FirstOrDefault(c => !c.IsNullable && !c.IsIdentity && !c.IsPrimaryKey && !c.IsComputed && c.DatabaseDefaultSql is null && taken.All(t => !t.Name.EqualsIgnoreCase(c.Name)));
        if (unfilled is not null)
        {
            problem = $"SupportMessageTable: {table.TableName}.{unfilled.Name} is required and has no default, and the contact form does not fill it.";
            return null;
        }
        return new SupportShape(table, key, sender, email, subject, message, created);
    }
}
