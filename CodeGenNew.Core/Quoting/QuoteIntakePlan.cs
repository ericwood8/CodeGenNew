using CodeGenNew.Core.Api;
using CodeGenNew.Core.Cart;

namespace CodeGenNew.Core.Quoting;

/// <summary> The words, problem types and limits of the quote request route, the same in every stack. </summary>
public static class QuoteIntakeWords
{
    public const string Path = "/api/quote-request";
    public const string InvalidType = ProblemTypes.Prefix + "quote-request-invalid";
    public const string InvalidTitle = "Not a valid request";
    public const string FillIn = "Fill in the form.";
    public const string BotType = ProblemTypes.Prefix + "quote-request-bot";
    public const string BotTitle = "Bot check";
    public const string BotMissing = "Complete the check before you send the request.";
    public const string BotFailed = "The check was not passed; try again.";
    public const string BotUnreachable = "The check could not be reached; try again in a minute.";
    public const string BotUnset = "The check is not set up on the server.";
    public const string DefaultSecret = "QUOTE_BOT_SECRET";
    public const string UrlVariable = "QUOTE_BOT_URL";
    public const int MaxNote = 4000;
    public const int MaxField = 200;
}

/// <summary> A bot check service: the script the page loads, the class of the box it fills, the field it writes the answer to and the address the server asks. Turnstile, reCAPTCHA and hCaptcha answer the same way. </summary>
public sealed record BotWidget(string Name, string Script, string Box, string Field, string Verify, string Global);

public static class BotWidgets
{
    public static readonly BotWidget[] All =
    [
        new("turnstile", "https://challenges.cloudflare.com/turnstile/v0/api.js", "cf-turnstile", "cf-turnstile-response", "https://challenges.cloudflare.com/turnstile/v0/siteverify", "turnstile"),
        new("recaptcha", "https://www.google.com/recaptcha/api.js", "g-recaptcha", "g-recaptcha-response", "https://www.google.com/recaptcha/api/siteverify", "grecaptcha"),
        new("hcaptcha", "https://js.hcaptcha.com/1/api.js", "h-captcha", "h-captcha-response", "https://api.hcaptcha.com/siteverify", "hcaptcha"),
    ];

    public static BotWidget? Of(string name) => All.FirstOrDefault(w => w.Name.EqualsIgnoreCase(name));

    public static string Names => string.Join(", ", All.Select(w => w.Name));
}

/// <summary> Request a Quote written into a seller quote table (<c>QuoteRequestTable=SalesQuote</c>, a table of <c>QuoteTables</c>): the request becomes a quote with the status <c>requested</c> and no customer, with the
/// contact columns the table has, and one line for the product the visitor named. <see cref="ProductLine"/> says the item table of the lines is the product table of the product page, so the key the page posts is an item of the lines;
/// when it is not (the lines name another table) the product goes into the notes only. <c>Email</c> is the one column the table must have; the others are filled when it has them, and what has no column of its own goes into the note. </summary>
public sealed record QuoteIntakeShape(QuoteShape Quote, ColumnModel Email, ColumnModel? Name, ColumnModel? Company, ColumnModel? Phone, ColumnModel? Note, BotWidget? Bot, bool ProductLine)
{
    public static int Limit(ColumnModel column, int fallback) => column.CharacterLength is > 0 and var length ? Math.Min(length, fallback) : fallback;
}

public static class QuoteIntakePlan
{
    private static readonly string[] EmailNames = ["ContactEmail", "RequesterEmail", "RequestEmail", "Email"];
    private static readonly string[] NameNames = ["ContactName", "RequesterName", "RequestName", "Name"];
    private static readonly string[] CompanyNames = ["Company", "CompanyName", "ContactCompany"];
    private static readonly string[] PhoneNames = ["ContactPhone", "Phone", "PhoneNumber"];
    private static readonly string[] NoteNames = ["RequestNote", "Note", "Notes", "Message", "Remarks"];

    /// <summary> Whether the setting names a table of <c>QuoteTables</c>, which makes the form write a quote instead of an inbound row. </summary>
    public static bool Names(ProjectSettings project) => project.QuoteRequestTable.Length > 0 && QuotePlan.Entries(project).Any(e => !e.Buyer && e.Quote.EqualsIgnoreCase(project.QuoteRequestTable));

    public static QuoteIntakeShape? For(DatabaseModel database, ProjectSettings project) =>
        Names(project) && Problems(database, project).Count == 0 && database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(project.QuoteRequestTable)) is { } table
            && QuotePlan.ForQuote(table, project, database) is { } quote ? Resolve(quote, project, database, out _) : null;

    public static List<string> Problems(DatabaseModel database, ProjectSettings project)
    {
        if (!Names(project))
            return [];
        var table = database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(project.QuoteRequestTable));
        if (table is null || QuotePlan.ForQuote(table, project, database) is not { } quote)
            return [$"QuoteRequestTable: {project.QuoteRequestTable} must be a quote table that QuoteTables can use."];
        Resolve(quote, project, database, out string? problem);
        return problem is null ? [] : [problem];
    }

    /// <summary> Whether the table has a text column that can hold the email of a request. </summary>
    public static bool HasEmail(TableModel table) => Text(table, EmailNames) is not null;

    private static ColumnModel? Text(TableModel table, string[] names) => names.Select(n => table.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(n) && c.IsStringColumn)).FirstOrDefault(c => c is not null);

    private static QuoteIntakeShape? Resolve(QuoteShape quote, ProjectSettings project, DatabaseModel database, out string? problem)
    {
        problem = null;
        string setting = $"QuoteRequestTable: {quote.Table.TableName}";
        if (!quote.PartyOptional)
        {
            problem = $"{setting}.{quote.Party.Name} must allow NULL: a request has no customer until a person chooses one.";
            return null;
        }
        var email = Text(quote.Table, EmailNames);
        var name = Text(quote.Table, NameNames);
        var note = Text(quote.Table, NoteNames);
        if (email is null || (name is null && note is null))
        {
            problem = $"{setting} needs a text column for the email (ContactEmail or Email) and one for the name (ContactName or Name) or for notes (Notes).";
            return null;
        }
        BotWidget? bot = null;
        if (project.QuoteRequestBotCheck.Length > 0 && (bot = BotWidgets.Of(project.QuoteRequestBotCheck)) is null)
        {
            problem = $"QuoteRequestBotCheck: {project.QuoteRequestBotCheck} is not one of {BotWidgets.Names}.";
            return null;
        }
        var company = Text(quote.Table, CompanyNames);
        var phone = Text(quote.Table, PhoneNames);
        var written = new[] { quote.Key, quote.Party, quote.Revision, quote.Status, email, name, company, phone, note }.OfType<ColumnModel>().Select(c => c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missing = quote.Table.Columns.Where(c => CartPlan.MustFill(c) && !written.Contains(c.Name)).Select(c => c.Name).ToList();
        if (missing.Count == 0)
        {
            var lineWritten = new[] { quote.LineKey, quote.LineQuote, quote.LineItem, quote.LineQuantity, quote.LinePrice }.OfType<ColumnModel>().Select(c => c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            missing = quote.Line.Columns.Where(c => CartPlan.MustFill(c) && !lineWritten.Contains(c.Name)).Select(c => c.Name).ToList();
        }
        if (missing.Count > 0)
        {
            problem = $"{setting} has columns that need a value a request cannot give ({string.Join(", ", missing)}); give them defaults or allow NULL.";
            return null;
        }
        bool productLine = database.Tables.Any(t => t.TableName.EqualsIgnoreCase(quote.ItemTable.TableName) && Catalog.CatalogPlan.ForProduct(t, project, database)?.Page is not null);
        return new QuoteIntakeShape(quote, email, name, company, phone, note, bot, productLine);
    }
}
