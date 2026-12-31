namespace CodeGenNew.Core.Web;

/// <summary> <c>ActiveChoiceTables</c>: a React drop-down of one of these tables offers only its active rows, and the one the form already holds. The rule itself is one helper in the
/// app (components/activeChoices.ts, written with the Support essentials). Names are still looked up in every row, so a saved row shows what it has. </summary>
public static class ActiveChoices
{
    private const string Call = "activeChoices(";

    /// <summary> The list an option list is drawn from: <paramref name="list"/> itself unless its table is listed. <paramref name="held"/> says of a row <c>p</c> that the form holds it. </summary>
    public static string Of(ProjectSettings project, string table, string list, string held) =>
        project.IsActiveChoice(table) ? $"{Call}{list}, (p) => {held})" : list;

    /// <summary> The search of a type-ahead box, narrowed the same way (a box holds a key, not a row, so nothing inactive is offered). </summary>
    public static string Find(ProjectSettings project, string table, string find) =>
        project.IsActiveChoice(table) ? $"(query) => {find}(query).then((rows) => {Call}rows, () => false))" : find;

    /// <summary> A search that is already an arrow function, its rows narrowed the same way. </summary>
    public static string Then(string find) => $"{find}.then((rows) => {Call}rows, () => false))";

    /// <summary> The page with the import of the helper, when the page uses it. </summary>
    public static string WithImport(string page, string componentsFolder)
    {
        int at = page.Contains(Call) ? page.IndexOf("import { ApiError", StringComparison.Ordinal) : -1;
        return at < 0 ? page : page.Insert(at, $"import {{ activeChoices }} from '../{componentsFolder}/activeChoices';\n");
    }
}
