using CodeGenNew.Core.Naming;

namespace CodeGenNew.Core;

/// <summary> The help a required drop-down of an add / edit form gets, so a person is never stuck with an empty list and a save that cannot pass. Under the drop-down, a short sentence says
/// when the list is empty. On the web, an "Add new" link beside it opens the parent's screen in a new browser tab (the form keeps what was typed), and the list is read again when the
/// drop-down gets the focus, so the new row is there on coming back. A desktop dialog cannot open another screen, so it only says what to do. Every stack uses these words. </summary>
public static class RequiredListHelp
{
    public const string AddNewText = "Add new";

    /// <summary> True for a required drop-down of a parent table (not a type-ahead box, not the key of a saved row). </summary>
    public static bool Applies(FormModel form, ColumnModel column) =>
        form.Field(column) is { IsLookupField: true, IsRequired: true, IsKeyLookupField: false };

    /// <summary> True when the parent table has a screen of its own to add a row on. </summary>
    public static bool HasScreen(string parentTable, ProjectSettings project) =>
        project.Screens.Length == 0 || project.Screens.Contains(parentTable, StringComparer.OrdinalIgnoreCase) || RequiredParentScreens.Adds(parentTable, project);

    /// <summary> The sentence shown under the drop-down while its list is empty. </summary>
    public static string EmptyText(string parentTable, ProjectSettings project)
    {
        string label = ScreenNames.Label(parentTable);
        return HasScreen(parentTable, project)
            ? $"No {label} exists yet: add one on the {label} screen first."
            : $"No {label} exists yet: one must be added before this can be saved.";
    }

    /// <summary> True when one of the form's drop-downs of this parent list gets the "Add new" link, so the page reads the list again when it gets the focus. </summary>
    public static bool RereadsList(FormModel form, string parentTable, ProjectSettings project) =>
        HasScreen(parentTable, project) && form.Columns.Any(c => Applies(form, c) && form.ParentOf(c)?.Table.EqualsIgnoreCase(parentTable) == true);

    /// <summary> The Angular method that reads a parent list again: <c>customerStatus</c> -> <c>rereadCustomerStatus</c>. </summary>
    public static string AngularRereadMethod(string list) => "reread" + char.ToUpperInvariant(list[0]) + list[1..];

    /// <summary> True when one of the form's drop-downs of this parent list says so when the list is empty. </summary>
    public static bool TellsEmpty(FormModel form, string parentTable) =>
        form.Columns.Any(c => Applies(form, c) && form.ParentOf(c)?.Table.EqualsIgnoreCase(parentTable) == true);

    /// <summary> The desktop sentence: a dialog reads its lists when it opens, so the person opens it again after adding the row. </summary>
    public static string DesktopEmptyText(string parentTable, ProjectSettings project)
    {
        string label = ScreenNames.Label(parentTable);
        return HasScreen(parentTable, project)
            ? $"No {label} exists yet: add one on the {label} screen first, then open this form again."
            : $"No {label} exists yet: one must be added before this can be saved.";
    }

    /// <summary> The view-model property that is true while a drop-down's list of <paramref name="optionsProperty"/> has no row to pick. </summary>
    public static string DesktopEmptyProperty(string optionsProperty) => optionsProperty + "Empty";

    /// <summary> The web route of the parent's screen, with its leading slash. </summary>
    public static string WebRoute(string parentTable) => "/" + ScreenNames.Route(parentTable);
}
