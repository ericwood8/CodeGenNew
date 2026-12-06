using CodeGenNew.Core.Queue;
using CodeGenNew.Core.Settings;
using CodeGenNew.Core.Tenant;

namespace CodeGenNew.Core.Reset;

/// <summary> The words, problem types and routes of the forgotten user name and password flow, the same in every stack. </summary>
public static class PasswordResetWords
{
    public const string ForgotPath = "/api/auth/forgot";
    public const string RemindPath = "/api/auth/remind";
    public const string ResetPath = "/api/auth/reset";
    public const string LoginField = "login";
    public const string EmailField = "email";
    public const string TokenField = "token";
    public const string PasswordField = "password";

    /// <summary> What <c>forgot</c> and <c>remind</c> answer whether or not the person exists, so neither route can be used to list the people. </summary>
    public const string Sent = "If that person is known, a message has been sent to them.";
    public const string InvalidType = ProblemTypes.Prefix + "password-reset-invalid";
    public const string InvalidTitle = "Not a valid request";
    public const string ForgotInvalid = "Give a user name or an email.";
    public const string RemindInvalid = "Give an email.";
    public const string ShortType = ProblemTypes.Prefix + "password-reset-short";
    public const string ShortTitle = "The new password is too short";
    public const string BusyType = ProblemTypes.Prefix + "password-reset-busy";
    public const string BusyTitle = "Too many requests";
    public const string Busy = "Wait a minute and try again.";

    /// <summary> The kinds of message the queue row carries, as the <c>kind</c> of its JSON body. </summary>
    public const string ResetKind = "reset";
    public const string RemindKind = "remind";

    /// <summary> The most people one email or user name starts a message for. </summary>
    public const int MostPeople = 5;

    /// <summary> The characters of random text a code is made of (two GUIDs in hex). </summary>
    public const int CodeLength = 64;

    public static string Short(int minimum) => $"Use at least {minimum} characters.";
}

/// <summary> The forgotten user name and password flow (<c>PasswordResetTable</c>). <c>Token</c> is the table that holds the hash of each code, <c>Queue</c> the table a message is written to: the generator sends no email, a worker that
/// claims the queue rows does. </summary>
public sealed record PasswordResetShape(UserTableShape User, ColumnModel UserKey, ColumnModel Email, TokenShape Token, ColumnModel TokenPerson, QueueShape Queue, ColumnModel QueueTo, ColumnModel QueueBody, int Minutes, int PerMinute);

public static class PasswordResetPlan
{
    public const int DefaultMinutes = 60;
    public const int DefaultPerMinute = 5;

    /// <summary> The message body is JSON with a kind, a user name and (for a reset) a code of <see cref="PasswordResetWords.CodeLength"/> characters. </summary>
    public const int MinimumBodyLength = 200;

    private static readonly string[] EmailNames = ["Email", "EmailAddress", "Mail", "EMail"];

    public static bool IsListed(ProjectSettings project) => project.PasswordResetTable.Length > 0;

    public static PasswordResetShape? For(DatabaseModel database, ProjectSettings project) =>
        IsListed(project) ? Resolve(database, project, out _) : null;

    public static List<string> Problems(DatabaseModel database, ProjectSettings project)
    {
        if (!IsListed(project))
            return [];
        Resolve(database, project, out string? problem);
        return problem is null ? [] : [problem];
    }

    private static bool Needs(ColumnModel c) => !c.IsNullable && !c.IsIdentity && c.DatabaseDefaultSql is null && !c.IsComputed;

    private static PasswordResetShape? Resolve(DatabaseModel database, ProjectSettings project, out string? problem)
    {
        problem = null;
        const string prefix = "PasswordResetTable";
        if (!project.ApiAuth)
            problem = $"{prefix} needs ApiAuth, since the sign-in is what it resets the password of.";
        else if (TenantPlan.IsEnabled(project))
            problem = $"{prefix} does not work with tenants: nobody works in a tenant before they sign in.";
        else if (UserTable.Resolve(database, project) is not { Plan: { } user })
            problem = $"{prefix} needs UserTable (the people whose passwords are reset).";
        else if (user.Table.PrimaryKeyColumns is not [{ IsIntegerColumn: true } userKey])
            problem = $"{prefix}: {user.Table.TableName} needs a single whole-number key.";
        else
            return ResolveParts(database, project, user, userKey, out problem);
        return null;
    }

    private static PasswordResetShape? ResolveParts(DatabaseModel database, ProjectSettings project, UserTableShape user, ColumnModel userKey, out string? problem)
    {
        problem = null;
        var tokenTable = database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(project.PasswordResetTable));
        if (tokenTable is null)
        {
            problem = $"PasswordResetTable names {project.PasswordResetTable}, which is not a table of the database.";
            return null;
        }
        if (TokenPlan.For(tokenTable, project) is not { } token)
        {
            problem = $"PasswordResetTable: {tokenTable.TableName} must be listed in TokenTables and be a valid token table ({TokenPlan.Problem(tokenTable, project) ?? "add it to TokenTables"}).";
            return null;
        }
        if (token.Person is not { } person || !user.Table.TableName.EqualsIgnoreCase(token.PersonTable ?? ""))
        {
            problem = $"PasswordResetTable: {tokenTable.TableName} needs a column that is a foreign key to {user.Table.TableName}, the person a code belongs to.";
            return null;
        }
        string[] managed = new[] { token.Hash, token.Expiry, person }.Select(c => c.Name).ToArray();
        var lacks = tokenTable.Columns.Where(c => Needs(c) && !managed.Any(m => m.EqualsIgnoreCase(c.Name)) && !token.Ends.Any(e => e.Name.EqualsIgnoreCase(c.Name) && e.IsBooleanColumn)).Select(c => c.Name).ToList();
        if (lacks.Count > 0)
        {
            problem = $"PasswordResetTable: {tokenTable.TableName} has columns the route cannot fill ({string.Join(", ", lacks)}); let them be NULL or give them a default.";
            return null;
        }

        ColumnModel? email;
        if (project.PasswordResetEmail.Length > 0)
            email = user.Table.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(project.PasswordResetEmail));
        else
        {
            var found = user.Table.Columns.Where(c => EmailNames.Any(n => c.Name.EqualsIgnoreCase(n))).ToList();
            email = found.Count == 1 ? found[0] : null;
        }
        if (email is not { IsStringColumn: true })
        {
            problem = $"PasswordResetEmail: {user.Table.TableName} has no text column {(project.PasswordResetEmail.Length > 0 ? project.PasswordResetEmail : "called Email")}; name it in PasswordResetEmail.";
            return null;
        }

        var queue = SettingParts.Items([project.PasswordResetQueue]).FirstOrDefault();
        var queueTable = queue is null ? null : database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(queue[0]));
        if (queue is null || queueTable is null || SettingParts.At(queue, 1) is not { } toName || SettingParts.At(queue, 2) is not { } bodyName)
        {
            problem = "PasswordResetQueue=Table:ToColumn:BodyColumn names the queue table a message is written to, the column that holds the address and the column that holds the message.";
            return null;
        }
        if (QueuePlan.For(queueTable, project) is not { } shape)
        {
            problem = $"PasswordResetQueue: {queueTable.TableName} must be listed in QueueTables ({QueuePlan.Problem(queueTable, project) ?? "add it to QueueTables"}).";
            return null;
        }
        var to = queueTable.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(toName));
        var body = queueTable.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(bodyName));
        if (to is not { IsStringColumn: true } || body is not { IsStringColumn: true })
        {
            problem = $"PasswordResetQueue: {queueTable.TableName} needs the text columns {toName} and {bodyName}.";
            return null;
        }
        if (body.CharacterLength is > 0 and < MinimumBodyLength)
            problem = $"PasswordResetQueue: {queueTable.TableName}.{body.Name} holds {body.CharacterLength} characters; the message needs at least {MinimumBodyLength}.";
        else if (queueTable.Columns.Where(c => Needs(c) && !new[] { shape.Status, shape.Retry, shape.Created, to, body }.Any(m => m.Name.EqualsIgnoreCase(c.Name))).Select(c => c.Name).ToList() is { Count: > 0 } missing)
            problem = $"PasswordResetQueue: {queueTable.TableName} has columns the route cannot fill ({string.Join(", ", missing)}); let them be NULL or give them a default.";
        if (problem is not null)
            return null;
        return new PasswordResetShape(user, userKey, email, token, person, shape, to, body, project.PasswordResetMinutes, project.PasswordResetPerMinute);
    }
}
