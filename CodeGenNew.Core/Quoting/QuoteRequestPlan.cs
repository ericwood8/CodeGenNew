using CodeGenNew.Core.Api;

namespace CodeGenNew.Core.Quoting;

/// <summary> The words, field names and input rules of the Request a Quote form, the same in every front end. </summary>
public static class QuoteRequestWords
{
    public const string Title = "Request a Quote";
    public const string Send = "Send request";
    public const string NameLabel = "Your name";
    public const string CompanyLabel = "Company";
    public const string EmailLabel = "Email";
    public const string PhoneLabel = "Phone";
    public const string QuantityLabel = "Quantity";
    public const string NoteLabel = "Notes";
    public const string SentText = "Thank you. The branch will reply to ";
    public const string FailedText = "The request could not be sent.";
    public const string NeedContact = "Give your name and a valid email.";
    public const string BadQuantity = "The quantity must be a whole number of 1 or more.";

    /// <summary> A name, then an at sign, then a name: the same test in every front end, so the form says no to the same addresses. </summary>
    public const string EmailPattern = @"^[^@\s]+@[^@\s]+$";

    public const string QuantityPattern = "^[1-9][0-9]{0,8}$";

    /// <summary> The field no person sees: a script that fills every field fills this one too, and the request is then dropped without a word. </summary>
    public const string Honeypot = "website";

    /// <summary> The names of the properties of the body the form posts; the inbound table keeps the body as text. </summary>
    public static readonly string[] Fields = ["name", "company", "email", "phone", "product", "productKey", "quantity", "note"];
}

/// <summary> Request a Quote (<c>QuoteRequestTable</c>): the table is an inbound table with a collect route, and the product page of the front ends posts the visitor's request to it. </summary>
public sealed record QuoteFormShape(string Table, string Path, bool Intake, BotWidget? Bot, string SiteKey);

public static class QuoteRequestPlan
{
    public static QuoteFormShape? For(ProjectSettings project) =>
        project.QuoteRequestTable.Length == 0 || Problems(project, null).Count > 0 ? null
            : QuoteIntakePlan.Names(project) ? new QuoteFormShape(project.QuoteRequestTable, QuoteIntakeWords.Path, true, BotWidgets.Of(project.QuoteRequestBotCheck), project.QuoteRequestBotSiteKey)
            : new QuoteFormShape(project.QuoteRequestTable, PathOf(project.QuoteRequestTable), false, null, "");

    /// <summary> The address a request is posted to: the collect route of the inbound table. </summary>
    public static string PathOf(string table) => ApiRequests.Route(table) + "/collect";

    public static List<string> Problems(ProjectSettings project, DatabaseModel? database)
    {
        string table = project.QuoteRequestTable;
        if (table.Length == 0)
            return [];
        if (database is not null && !database.Tables.Any(t => t.TableName.EqualsIgnoreCase(table)))
            return [$"QuoteRequestTable: {table} is not a table of the database."];
        if (QuoteIntakePlan.Names(project))
        {
            if (!project.ProductPage)
                return ["QuoteRequestTable needs ProductPage: the form is a part of the product page."];
            if (project.QuoteRequestBotCheck.Length > 0 && (BotWidgets.Of(project.QuoteRequestBotCheck) is null || project.QuoteRequestBotSiteKey.Length == 0))
                return [$"QuoteRequestBotCheck: {project.QuoteRequestBotCheck} is not one of {BotWidgets.Names}, or QuoteRequestBotSiteKey is empty."];
            return database is null ? [] : QuoteIntakePlan.Problems(database, project);
        }
        if (!InboundPlan.IsListed(table, project) || !project.InboundClientTables.Any(t => t.EqualsIgnoreCase(table)))
            return [$"QuoteRequestTable: {table} must be in InboundTables and in InboundClientTables, since the form posts to its collect route."];
        if (!project.ProductPage)
            return ["QuoteRequestTable needs ProductPage: the form is a part of the product page."];
        return [];
    }
}
