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
    public const string TermsLabel = "Terms and Conditions";
    public const string PrivacyLabel = "Privacy Policy";
    public const string TermsLead = "By sending this request you accept the";

    /// <summary> A name, then an at sign, then a name: the same test in every front end, so the form says no to the same addresses. </summary>
    public const string EmailPattern = @"^[^@\s]+@[^@\s]+$";

    public const string QuantityPattern = "^[1-9][0-9]{0,8}$";

    /// <summary> The field no person sees: a script that fills every field fills this one too, and the request is then dropped without a word. </summary>
    public const string Honeypot = "website";

    /// <summary> The names of the properties of the body the form posts; the inbound table keeps the body as text. </summary>
    public static readonly string[] Fields = ["name", "company", "email", "phone", "product", "productKey", "quantity", "note"];
}

/// <summary> The links under the form: the Terms and Conditions and the Privacy Policy, either or both. </summary>
public sealed record QuoteTerms(string TermsUrl, string PrivacyUrl)
{
    /// <summary> An address on this site or a full one, with nothing that could break out of an attribute or a template. </summary>
    public static bool IsAddress(string url) => System.Text.RegularExpressions.Regex.IsMatch(url, @"^(https?://|/)[^\s""'<>{}@`$\\]+$");

    public static QuoteTerms? Of(ProjectSettings project) =>
        project.QuoteRequestTermsUrl.Length == 0 && project.QuoteRequestPrivacyUrl.Length == 0 ? null
            : new QuoteTerms(project.QuoteRequestTermsUrl, project.QuoteRequestPrivacyUrl);

    /// <summary> The sentence with its links, as markup that reads the same in JSX, an Angular template and Razor. </summary>
    public string Markup()
    {
        string link(string url, string label) => $"<a href=\"{url}\" target=\"_blank\" rel=\"noopener noreferrer\">{label}</a>";
        string both = TermsUrl.Length > 0 && PrivacyUrl.Length > 0 ? $"{link(TermsUrl, QuoteRequestWords.TermsLabel)} and the {link(PrivacyUrl, QuoteRequestWords.PrivacyLabel)}"
            : TermsUrl.Length > 0 ? link(TermsUrl, QuoteRequestWords.TermsLabel) : link(PrivacyUrl, QuoteRequestWords.PrivacyLabel);
        return $"<small>{QuoteRequestWords.TermsLead} {both}.</small>";
    }
}

/// <summary> Request a Quote (<c>QuoteRequestTable</c>): the table is an inbound table with a collect route, and the product page of the front ends posts the visitor's request to it. </summary>
public sealed record QuoteFormShape(string Table, string Path, bool Intake, BotWidget? Bot, string SiteKey, QuoteTerms? Terms = null);

public static class QuoteRequestPlan
{
    public static QuoteFormShape? For(ProjectSettings project) =>
        project.QuoteRequestTable.Length == 0 || Problems(project, null).Count > 0 ? null
            : QuoteIntakePlan.Names(project) ? new QuoteFormShape(project.QuoteRequestTable, QuoteIntakeWords.Path, true, BotWidgets.Of(project.QuoteRequestBotCheck), project.QuoteRequestBotSiteKey, QuoteTerms.Of(project))
            : new QuoteFormShape(project.QuoteRequestTable, PathOf(project.QuoteRequestTable), false, null, "", QuoteTerms.Of(project));

    /// <summary> The address a request is posted to: the collect route of the inbound table. </summary>
    public static string PathOf(string table) => ApiRequests.Route(table) + "/collect";

    public static List<string> Problems(ProjectSettings project, DatabaseModel? database)
    {
        string table = project.QuoteRequestTable;
        if (table.Length == 0)
            return [];
        if (database is not null && !database.Tables.Any(t => t.TableName.EqualsIgnoreCase(table)))
            return [$"QuoteRequestTable: {table} is not a table of the database."];
        foreach (var (key, url) in new[] { ("QuoteRequestTermsUrl", project.QuoteRequestTermsUrl), ("QuoteRequestPrivacyUrl", project.QuoteRequestPrivacyUrl) })
            if (url.Length > 0 && !QuoteTerms.IsAddress(url))
                return [$"{key}: {url} must be an address on this site (/terms) or a full one (https://...), with no spaces or quotes."];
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
