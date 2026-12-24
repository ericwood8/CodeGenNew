using CodeGenNew.Core.Naming;

namespace CodeGenNew.Core.Web;

/// <summary> The Angular markup and members both component templates write for phone, email and web address boxes, address blocks and the choices a new row starts with. </summary>
public static class AngularContact
{
    /// <summary> <c>phone</c>, <c>email</c>, <c>url</c> or <c>zip</c> for a column that has its own box, else null. </summary>
    public static string? Kind(ColumnModel column, ProjectSettings project, string table) => ContactFields.ComponentOf(column, project, table) switch
    {
        ContactFields.Phone => "phone",
        ContactFields.Email => "email",
        ContactFields.Url => "url",
        ContactFields.Zip => "zip",
        _ => null
    };

    public static string Open(string kind, string model) => $"<app-contact-box kind=\"{kind}\" [value]=\"{model}\">";

    public const string Close = "</app-contact-box>";

    /// <summary> What the input inside the box adds to its own attributes (a leading space). </summary>
    public static string InputAttributes(string kind) => kind switch
    {
        "phone" => " appContact=\"phone\" inputmode=\"tel\" autocomplete=\"tel\"",
        "email" => " appContact=\"email\" autocomplete=\"email\" autocapitalize=\"none\" spellcheck=\"false\"",
        "zip" => " appContact=\"zip\" inputmode=\"numeric\"",
        _ => " appContact=\"url\" autocomplete=\"url\" autocapitalize=\"none\" spellcheck=\"false\""
    };

    /// <summary> <c>chooseDefaults()</c>: a new row's drop-downs start on their named entries once the lists are there. Empty when the form has none. </summary>
    public static IReadOnlyList<string> DefaultsMethod(FormModel form)
    {
        if (form.AddPicks.Count == 0)
            return [];
        var lines = new List<string>
        {
            "  // the drop-downs of a new row start on their usual entry (the country of an address, DefaultChoices), once the list is there and only while nothing is chosen",
            "  protected chooseDefaults(): void {",
            "    const row = this.selectedRow as unknown as Record<string, unknown> | null;",
            "    if (!row || !this.adding) return;",
        };
        foreach (var pick in form.AddPicks)
        {
            string key = JsonNames.Camel(pick.Column.Name);
            string name = pick.Name.Replace("\\", "\\\\").Replace("'", "\\'");
            lines.Add($"    if (!row['{key}']) {{ const pick = this.{pick.Parent.List}.find((p) => String(p.{pick.Parent.DisplayJson}) === '{name}'); if (pick) row['{key}'] = pick.{pick.Parent.KeyJson}; }}");
        }
        lines.Add("  }");
        return lines;
    }
}
