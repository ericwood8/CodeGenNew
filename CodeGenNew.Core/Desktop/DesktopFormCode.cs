using System.Data;
using System.Text;
using CodeGenNew.Core.Api;
using CodeGenNew.Core.Content;
using CodeGenNew.Core.Globals;
using CodeGenNew.Core.Rate;
using CodeGenNew.Core.Tax;
using CodeGenNew.Core.Totals;

namespace CodeGenNew.Core.Desktop;

/// <summary> The C# of a desktop form's view model that depends only on the column and the project's rules: how a field is held, how it is filled from the row being edited, and how it is checked and
/// copied back into the row on Save. The WinUI3 and Uno dialogs (plain and master-detail) all write the same text from here, so the four templates cannot drift apart. The numbers are held as
/// doubles (NaN is blank) and the dates as <c>DateTimeOffset</c> (see <see cref="FormModel.ValueOf"/>). Every method returns whole lines ending in a line feed, indented as they sit in the view model. </summary>
public static class DesktopFormCode
{
    /// <summary> The type of the view-model property that holds the column's value. </summary>
    public static string FieldType(FormModel form, ColumnModel column)
    {
        var formColumn = form.Field(column);
        return formColumn.IsLookupValue ? form.ParentOf(column)!.KeyCs + "?"
            : formColumn.IsToggleSwitchValue ? "bool"
            : formColumn.IsBooleanValue ? "bool?"
            : (formColumn.IsMoneyValue || formColumn.IsDecimalValue || formColumn.IsWholeNumberValue) ? "double"
            : TemplateHelpers.IsDate(column) ? "DateTimeOffset?"
            : TemplateHelpers.IsTime(column) ? "TimeSpan?"
            : "string?";
    }

    /// <summary> The check the project's validation rules ask of a text field: the shape of an email address, phone number, URL, postal code or social security number. A value still equal to the stored
    /// one is not held against the person (an old value that breaks the rule does not stop an edit of another field). Null when the column has no such rule. </summary>
    public static string? ShapeCheck(ProjectSettings project, TableModel table, ColumnModel column, string prop, string label, bool optional)
    {
        if (column.RuleOf(project, table.TableName) is not { Shape: not TextShape.None } rule)
            return null;
        string test = ColumnRules.CSharpTest(rule, prop);
        string refuse = "{ ErrorMessage = \"" + label + " is not " + ColumnRules.NounOf(rule) + ".\"; return false; }";
        string changed = "!string.Equals(entity." + prop + ", " + prop + ")";
        return optional ? "if (!string.IsNullOrWhiteSpace(" + prop + ") && " + changed + " && !(" + test + ")) " + refuse : "if (" + changed + " && !(" + test + ")) " + refuse;
    }

    /// <summary> The check of a date that is never later than today (a changed value only), or null when the column has no such rule. </summary>
    public static string? FutureCheck(ProjectSettings project, TableModel table, ColumnModel column, string prop, string label) =>
        column.RuleOf(project, table.TableName) is { NotFuture: true }
            ? "else if (" + prop + ".Value.Date > DateTime.Today && ((DateTime?)entity." + prop + ")?.Date != " + prop + ".Value.Date) { ErrorMessage = \"" + label + " must not be later than today.\"; return false; }"
            : null;

    /// <summary> WriteFor each date that must not be earlier than another (<see cref="DatePairs"/>): the earliest date the end's calendar offers, which follows the start, and the notice that tells the calendar when the start changes
    /// (four spaces in). Empty when the table has no pair. </summary>
    public static string PairProperties(FormModel form, ProjectSettings project)
    {
        var o = new StringBuilder();
        foreach (var pair in DatePairs.For(form.Table, project).Where(p => form.Columns.Contains(p.End) && form.Columns.Contains(p.Start) && form.Field(p.End).IsDateValue && form.Field(p.Start).IsDateValue))
        {
            o.Append('\n');
            o.Append($"    /// <summary> The earliest date the {pair.End.Name} calendar offers: the {pair.Start.Name} date (the calendar's own first date while there is none). </summary>\n");
            o.Append($"    public DateTimeOffset {pair.End.Name}MinDate => {pair.Start.Name}?.Date is {{ }} start ? new DateTimeOffset(start, TimeSpan.Zero) : new DateTimeOffset(1920, 1, 1, 0, 0, 0, TimeSpan.Zero);\n");
            o.Append($"    partial void On{pair.Start.Name}Changed(DateTimeOffset? value) => OnPropertyChanged(nameof({pair.End.Name}MinDate));\n");
        }
        return o.ToString();
    }

    /// <summary> The name of the view-model property that tells whether a check box's dependent fields are shown (<see cref="FormLayout"/>). </summary>
    public static string ShownProperty(ColumnModel flag) => flag.Name + "DependentsVisibility";

    /// <summary> The properties that show the fields of each check box (<see cref="FormLayout.Flags"/>) only while it is ticked, and tell the dialog when the check box changes (four spaces in). Empty when no field depends on a check box. </summary>
    public static string ShownProperties(FormModel form)
    {
        var o = new StringBuilder();
        foreach (var flag in FormLayout.Flags(form))
        {
            o.Append('\n');
            o.Append($"    /// <summary> Shown while {flag.Name} is ticked: the fields named after it. </summary>\n");
            o.Append($"    public Microsoft.UI.Xaml.Visibility {ShownProperty(flag)} => {flag.Name} == true ? Microsoft.UI.Xaml.Visibility.Visible : Microsoft.UI.Xaml.Visibility.Collapsed;\n");
            o.Append($"    partial void On{flag.Name}Changed({(form.Field(flag).IsToggleSwitchValue ? "bool" : "bool?")} value) => OnPropertyChanged(nameof({ShownProperty(flag)}));\n");
        }
        if (form.Columns.Any(c => c.IsUtcStamp && form.Field(c).IsSystemStampField))
            o.Append(LocalStamp.DesktopMethod.ReplaceLineEndings("\n"));
        return o.ToString();
    }

    /// <summary> The check of a date that must not be earlier than the date it follows (a changed value only), or null when the column ends no pair. </summary>
    public static string? PairCheck(FormModel form, ProjectSettings project, TableModel table, ColumnModel column, string prop)
    {
        if (DatePairs.EndingAt(table, project, column) is not { } pair || !form.Columns.Contains(pair.Start) || !form.Field(pair.Start).IsDateValue)
            return null;
        string start = pair.Start.Name;
        return $"else if ({start} is not null && {prop}.Value.Date < {start}.Value.Date && (((DateTime?)entity.{prop})?.Date != {prop}.Value.Date || ((DateTime?)entity.{start})?.Date != {start}.Value.Date)) {{ ErrorMessage = \"{pair.Message}\"; return false; }}";
    }

    /// <summary> The <c>else</c> of the constructor's <c>if (editing is not null)</c>: a new row's month, year and quarter fields start at today's (<see cref="DatePartDefault"/>), and a field whose column has a plain
    /// database default starts at it (<see cref="ColumnDefault"/>). Empty when the form has none. </summary>
    public static string NewRowLines(FormModel form, IEnumerable<ColumnModel> shown)
    {
        var lines = new List<string>();
        foreach (var column in shown)
        {
            string fieldType = FieldType(form, column);
            if (DatePartDefault.Of(form.Table, column) is { } part && !form.Field(column).IsLookupValue)
                lines.Add($"{column.Name} = {DatePartDefault.CSharp(part, column)};");
            else if (ColumnDefault.Of(column, form.Table.Dialect) is { } declared && fieldType != "bool" && fieldType != "bool?")
                lines.Add($"{column.Name} = {(fieldType == "double" ? declared.Value : declared.CSharp(column, "new DateTimeOffset(DateTime.Today)"))};");
        }
        foreach (var column in form.CountryTexts)
        {
            lines.RemoveAll(l => l.StartsWith(column.Name + " = ", StringComparison.Ordinal));
            lines.Add($"{column.Name} = \"{Web.AddressBlocks.DefaultCountry}\";");
        }
        // a column a Default global variable stands for starts on its value; a drop-down does once its rows are there (GlobalPickLines)
        foreach (var column in shown.Where(c => !form.Field(c).IsLookupValue))
        {
            if (GlobalDefault(form, column) is not { } value)
                continue;
            lines.RemoveAll(l => l.StartsWith(column.Name + " = ", StringComparison.Ordinal) && value.Always);
            lines.Add(value.Always ? $"{column.Name} = {value.Expression};" : $"if (GlobalValues.Text(\"{value.Name}\") is not null) {column.Name} = {value.Expression};");
        }
        if (lines.Count == 0)
            return "";
        var o = new StringBuilder("        else\n        {\n");
        foreach (string line in lines)
            o.Append("            ").Append(line).Append('\n');
        return o.Append("        }\n").ToString();
    }

    // What a Default global variable puts in a new row's field: null for a column without one, or a date or time field. Always: the value stands even when it is blank (a number box's NaN).
    private static (string Name, string Expression, bool Always)? GlobalDefault(FormModel form, ColumnModel column)
    {
        if (GlobalVariablePlan.Of(form.Project, form.Table, column) is not { Kind: GlobalVariableKind.Default } variable)
            return null;
        string name = variable.Name;
        return FieldType(form, column) switch
        {
            "double" => (name, $"GlobalValues.Number(\"{name}\")", false),
            "string?" => (name, $"GlobalValues.Text(\"{name}\")", false),
            "bool" => (name, $"GlobalValues.Get<bool>(\"{name}\") ?? false", false),
            "bool?" => (name, $"GlobalValues.Get<bool>(\"{name}\")", false),
            _ => null
        };
    }

    /// <summary> The lines after a drop-down's options are filled that start a new row on the key a Default global variable holds (eight spaces in). </summary>
    public static string GlobalPickLines(FormModel form, IReadOnlyList<ColumnModel> columns)
    {
        var o = new StringBuilder();
        foreach (var column in columns.Where(c => form.Field(c).IsLookupValue))
        {
            if (GlobalVariablePlan.Of(form.Project, form.Table, column) is not { Kind: GlobalVariableKind.Default } variable)
                continue;
            string read = GlobalVariablePlan.Read(variable.Name, form.ParentOf(column)!.KeyCs);
            o.Append($"        if (_editing is null && {read} is not null)\n            {column.Name} = {read};\n");
        }
        return o.ToString();
    }

    /// <summary> The line that fills the view-model property from <c>editing</c>, the row being edited (twelve spaces in). A foreign key is not set here: its drop-down is filled first. Empty for it. </summary>
    public static string LoadLines(FormModel form, ColumnModel column)
    {
        var formColumn = form.Field(column);
        string prop = column.Name;
        var o = new StringBuilder();
        void L(string s) => o.Append("            ").Append(s).Append('\n');
        {
            if (formColumn.IsLookupValue)
            {
            }
            else if (formColumn.IsMoneyValue || formColumn.IsDecimalValue)
            {
                L($"{prop} = " + (column.IsNullable ? $"editing.{prop}.HasValue ? (double)editing.{prop}.Value : double.NaN" : $"(double)editing.{prop}") + ";");
            }
            else if (formColumn.IsWholeNumberValue)
            {
                L($"{prop} = editing.{prop}" + (column.IsNullable ? " ?? double.NaN" : "") + ";");
            }
            else if (formColumn.IsBooleanValue)
            {
                L($"{prop} = editing.{prop}" + (formColumn.IsToggleSwitchValue && column.IsNullable ? " ?? false" : "") + ";");
            }
            else if (formColumn.IsTimeValue)
            {
                L($"{prop} = editing.{prop};");
            }
            else if (formColumn.IsDateValue)
            {
                L($"{prop} = " + (column.IsNullable ? $"editing.{prop}.HasValue ? new DateTimeOffset(editing.{prop}.Value) : null" : $"new DateTimeOffset(editing.{prop})") + ";");
                L($"_{char.ToLowerInvariant(prop[0]) + prop[1..]}Time = editing.{prop}" + (column.IsNullable ? "?.TimeOfDay ?? TimeSpan.Zero" : ".TimeOfDay") + ";");
            }
            else
            {
                L($"{prop} = editing.{prop}" + (column.IsNullable ? "?.ToString()" : ".ToString()") + ";");
            }
        }
        return o.ToString();
    }

    /// <summary> The view-model members of the guarded columns (four spaces in): for each, whether the signed-in person may change it (set from the API's guards) and the visibility of the guard's
    /// sentence, which shows when they may not. Empty when the table has no guarded column. </summary>
    public static string GuardProperties(FormModel form)
    {
        var o = new StringBuilder();
        foreach (var c in form.Columns.Where(c => form.GuardOf(c) is not null))
        {
            o.Append('\n');
            o.Append($"    /// <summary> The signed-in person may change {c.Name} (a guarded column); otherwise its field is disabled and the note shows. </summary>\n");
            o.Append($"    [NotifyPropertyChangedFor(nameof({c.Name}NoteVisibility))]\n");
            o.Append("    [ObservableProperty]\n");
            o.Append($"    private bool _{char.ToLowerInvariant(c.Name[0])}{c.Name[1..]}Allowed;\n");
            o.Append($"    public Visibility {c.Name}NoteVisibility => {c.Name}Allowed ? Visibility.Collapsed : Visibility.Visible;\n");
        }
        return o.ToString();
    }

    /// <summary> The lines of the view model's load that ask the gates class which guarded columns the person may change (eight spaces in), for the app that reads the database itself (WinUI3): the user table's
    /// row for <c>DesktopCaller.Name</c> answers. <paramref name="context"/> is the view model's context field. Empty when the table has no guarded column. </summary>
    public static string GuardContextLoadLines(FormModel form, string context)
    {
        if (form.Guards.Count == 0)
            return "";
        var o = new StringBuilder();
        o.Append("        // which guarded columns the signed-in person may change (their row of the user table); the others are read-only\n");
        foreach (var c in form.Columns.Where(c => form.GuardOf(c) is not null))
            o.Append($"        {c.Name}Allowed = await {form.Table.TableName}Gates.May{c.CSharpName()}Async({context});\n");
        return o.ToString();
    }

    /// <summary> The lines of <c>SaveAsync</c> that run the table's change gates and column guards on the row before it is saved (eight spaces in), for the app that reads the database itself: a refusal is
    /// the dialog's error, and an edited row is read again so the refused values do not stay in the tracked row. Empty when the table has no rule. </summary>
    public static string GateCheckLines(ProjectSettings project, TableModel table, string context)
    {
        if (!GatePlan.HasRules(project, table))
            return "";
        var o = new StringBuilder();
        o.Append($"        if (await {table.TableName}Gates.CheckAsync({context}, entity, _editing is null) is {{ }} refusal)\n");
        o.Append("        {\n");
        o.Append("            ErrorMessage = refusal;\n");
        o.Append("            if (_editing is not null)\n");
        o.Append($"                await {context}.Entry(entity).ReloadAsync();   // the refused values are not kept in the tracked row\n");
        o.Append("            return false;\n");
        o.Append("        }\n\n");
        return o.ToString();
    }

    /// <summary> The lines of <c>SaveAsync</c> that run the content rules of a table in <c>ContentTables</c> (the slug is made, a new row is a draft) on the row before it is saved (eight spaces in), for the app that reads the
    /// database itself. A slug the person named that is taken is the dialog's error. Empty when the table is not a content table. </summary>
    public static string ContentCheckLines(ProjectSettings project, TableModel table, string context)
    {
        if (TableShapes.For(table, project).Content is null)
            return "";
        var o = new StringBuilder();
        o.Append($"        if (await {table.TableName}Content.PrepareAsync({context}, entity, _editing is null) is {{ }} contentRefusal)\n");
        o.Append("        {\n");
        o.Append("            ErrorMessage = contentRefusal;\n");
        o.Append("            return false;\n");
        o.Append("        }\n\n");
        return o.ToString();
    }

    /// <summary> The view-model member the text of a snapshot column is hidden by while the row is new (the server fills it on the first save), written after <c>IsNewRow</c>. </summary>
    public const string SavedRowVisibilityMember = "\n\n    /// <summary> Collapsed for a new row: the copied columns and the total are filled by the first save. </summary>\n    public Microsoft.UI.Xaml.Visibility SavedRowVisibility => _editing is null ? Microsoft.UI.Xaml.Visibility.Collapsed : Microsoft.UI.Xaml.Visibility.Visible;";

    /// <summary> The lines a WinUI3 dialog runs before it saves a table of <c>SnapshotColumns</c> (it writes through its own context, not through the API): a new row copies the named columns of its parents, an
    /// edited row keeps its stored copies (the form leaves them alone), and the total is worked out. </summary>
    public static string SnapshotCheckLines(ProjectSettings project, TableModel table, string context)
    {
        if (SnapshotPlan.For(table, project) is not { } shape)
            return "";
        var o = new StringBuilder();
        o.Append("        if (_editing is null)\n        {\n");
        int p = 0;
        foreach (var parent in shape.Copies.GroupBy(c => c.Link.Name, StringComparer.OrdinalIgnoreCase))
        {
            var first = parent.First();
            string link = first.Link.CSharpName(), key = first.ParentKey.CSharpName(), parentTable = first.Parent.TableName;
            string select = string.Join(", ", parent.Select(c => $"{c.Source.CSharpName()} = x.{c.Source.CSharpName()}"));
            string indent = "            ";
            string linkValue = $"entity.{link}";
            if (first.Link.IsNullable)
            {
                o.Append($"{indent}if (entity.{link} is {{ }} link{p})\n{indent}{{\n");
                indent += "    ";
                linkValue = $"link{p}";
            }
            o.Append($"{indent}var parent{p} = await {context}.Set<{parentTable}>().Where(x => x.{key} == {linkValue}).Select(x => new {{ {select} }}).FirstOrDefaultAsync();\n");
            o.Append($"{indent}if (parent{p} is null)\n{indent}{{\n{indent}    ErrorMessage = \"{RowShapeWords.SnapshotParentMissing(parentTable)}\";\n{indent}    return false;\n{indent}}}\n");
            foreach (var c in parent)
                o.Append($"{indent}entity.{c.Target.CSharpName()} = parent{p}.{c.Source.CSharpName()};\n");
            if (first.Link.IsNullable)
                o.Append("            }\n");
            p++;
        }
        o.Append("        }\n");
        if (shape.Total is { } total)
            o.Append($"        entity.{total.Target.CSharpName()} = ({total.Target.CSharpBase()})(entity.{total.FactorA.CSharpName()} * entity.{total.FactorB.CSharpName()});\n");
        return o.Append('\n').ToString();
    }

    /// <summary> The lines of the view model's load that ask the API which guarded columns the signed-in person may change (eight spaces in); until it answers, and when it cannot, the fields stay read-only.
    /// <paramref name="clientProperty"/> is the table's property of <c>ApiClients</c>. Empty when the table has no guarded column. </summary>
    public static string GuardLoadLines(FormModel form, string clientProperty)
    {
        if (form.Guards.Count == 0)
            return "";
        var o = new StringBuilder();
        o.Append("        // which guarded columns the signed-in person may change (GET guards); until it answers, and when it cannot, they are read-only\n");
        o.Append("        try\n");
        o.Append("        {\n");
        o.Append($"            var guards = await _api.{clientProperty}.GetGuardsAsync();\n");
        foreach (var c in form.Columns.Where(c => form.GuardOf(c) is not null))
            o.Append($"            {c.Name}Allowed = guards.GetValueOrDefault(\"{form.GuardOf(c)!.Json}\");\n");
        o.Append("        }\n");
        o.Append("        catch (Exception ex) when (ex is ApiException or HttpRequestException)\n");
        o.Append("        {\n");
        o.Append("        }\n");
        return o.ToString();
    }

    /// <summary> The lines of <c>SaveAsync</c> that check one field and copy it into <c>entity</c> (eight spaces in): a missing required value, a number that is not whole or out of range, a text
    /// that breaks a shape rule, a date after today, each setting <c>ErrorMessage</c> and returning false. </summary>
    /// <summary> A NOT NULL date-and-time column that the database fills when no value is given (a DEFAULT): a new row may leave its box blank and gets the time of the save. The entity has no
    /// database-default mapping, so the desktop apps give the value themselves. </summary>
    public static bool FillsBlankDate(ColumnModel column) =>
        !column.IsNullable && column.IsDateTimeColumn && !string.IsNullOrWhiteSpace(column.DatabaseDefaultSql);

    public static string SaveLines(FormModel form, ProjectSettings project, ColumnModel column)
    {
        var formColumn = form.Field(column);
        string prop = column.Name;
        string label = Labels.Column(column.Name);
        var table = form.Table;
        // the status and published time of a content table are shown, not edited: the routes (and the content rules before the save) own them
        if (ContentScreens.IsStateColumn(table, project, column) || DefaultRowScreens.IsFlagColumn(table, project, column) || SnapshotPlan.IsOwnedColumn(table, project, column) || RateDocumentPlan.IsOwnedColumn(table, project, column) || TaxLinePlan.IsOwnedColumn(table, project, column) || DocumentTotalsPlan.IsOwnedColumn(table, project, column))
            return "";
        var o = new StringBuilder();
        void L(string s) => o.Append("        ").Append(s).Append('\n');
        // the branch taken for a blank value: refused when the column is NOT NULL, else stored as null
        void Blank() => L(column.IsNullable ? "    entity." + prop + " = null;" : "    ErrorMessage = \"" + label + " is required.\"; return false;");

        {
            if (formColumn.IsLookupValue)
            {
                if (!column.IsNullable)
                {
                    L($"if ({prop} is null) {{ ErrorMessage = \"{label} is required.\"; return false; }}");
                    L($"entity.{prop} = {prop}" + (form.ParentOf(column)!.KeyCs == "string" ? "" : ".Value") + ";");
                }
                else
                    L($"entity.{prop} = {prop};");
            }
            else if (formColumn.IsMoneyValue)
            {
                L($"if (double.IsNaN({prop}))");
                L("{");
                Blank();
                L("}");
                L($"else {{ entity.{prop} = Math.Round((decimal){prop}, {NumericClassifier.CurrencyDigits(column)}); }}");
            }
            else if (formColumn.IsDecimalValue)
            {
                var (decMin, decMax) = NumericClassifier.DecimalRange(column);
                string decValue = column.IsDecimalColumn ? $"Math.Round((decimal){prop}, {NumericClassifier.DecimalPlaces(column)})" : column.IsRealColumn ? $"(float){prop}" : prop;
                L($"if (double.IsNaN({prop}))");
                L("{");
                Blank();
                L("}");
                L($"else if ({prop} < {TemplateHelpers.Inv(decMin)} || {prop} > {TemplateHelpers.Inv(decMax)}) {{ ErrorMessage = \"{label} must be between {TemplateHelpers.Inv(decMin)} and {TemplateHelpers.Inv(decMax)}.\"; return false; }}");
                L($"else {{ entity.{prop} = {decValue}; }}");
            }
            else if (formColumn.IsWholeNumberValue)
            {
                var range = project.RangeFor(column)!.Value;
                string intType = NumericClassifier.NumericCSharpType(column);
                L($"if (double.IsNaN({prop}))");
                L("{");
                Blank();
                L("}");
                L($"else if ({prop} != Math.Floor({prop})) {{ ErrorMessage = \"{label} must be a whole number.\"; return false; }}");
                L($"else if ({prop} < {range.Min} || {prop} > {range.Max}) {{ ErrorMessage = \"{label} must be between {range.Min} and {range.Max}.\"; return false; }}");
                L($"else {{ entity.{prop} = ({intType}){prop}; }}");
            }
            else if (formColumn.IsBooleanValue)
            {
                L($"entity.{prop} = {prop}" + (column.IsNullable || formColumn.IsToggleSwitchValue ? "" : " ?? false") + ";");
            }
            else if (formColumn.IsDateValue)
            {
                L($"if ({prop} is null)");
                L("{");
                if (FillsBlankDate(column))
                    L("    if (_editing is null) entity." + prop + " = " + StampTime.CSharp(column) + ";");   // the database would have filled it
                else
                    Blank();
                L("}");
                if (FutureCheck(project, table, column, prop, label) is { } futureCheck)
                    L(futureCheck);
                if (PairCheck(form, project, table, column, prop) is { } pairCheck)
                    L(pairCheck);
                L($"else {{ entity.{prop} = {prop}.Value.Date + _{char.ToLowerInvariant(prop[0]) + prop[1..]}Time; }}");
            }
            else if (formColumn.IsTimeValue)
            {
                L($"if ({prop} is null)");
                L("{");
                Blank();
                L("}");
                L($"else {{ entity.{prop} = {prop}.Value; }}");
            }
            else if (formColumn.IsGuidValue)
            {
                L($"if (string.IsNullOrWhiteSpace({prop}))");
                L("{");
                Blank();
                L("}");
                L($"else if (!Guid.TryParse({prop}, out var {prop}Value)) {{ ErrorMessage = \"{label} is not a valid value.\"; return false; }}");
                L($"else {{ entity.{prop} = {prop}Value; }}");
            }
            else if (formColumn.IsNumberValue)
            {
                string numType = NumericClassifier.NumericCSharpType(column);
                L($"if (string.IsNullOrWhiteSpace({prop}))");
                L("{");
                Blank();
                L("}");
                L($"else if (!{numType}.TryParse({prop}, out var {prop}Value)) {{ ErrorMessage = \"{label} is not a valid number.\"; return false; }}");
                L($"else {{ entity.{prop} = {prop}Value; }}");
            }
            else
            {
                if (ContentScreens.IsSlug(table, project, column) && !column.IsNullable)
                {
                    // the slug of a content table may stay blank: the content rules make it from the title before the row is saved
                    L($"entity.{prop} = ({prop} ?? \"\").Trim();");
                }
                else if (!column.IsNullable)
                {
                    L($"if (string.IsNullOrWhiteSpace({prop})) {{ ErrorMessage = \"{label} is required.\"; return false; }}");
                    if (ShapeCheck(project, table, column, prop, label, false) is { } requiredShape)
                        L(requiredShape);
                    L($"entity.{prop} = {prop};");
                }
                else
                {
                    if (ShapeCheck(project, table, column, prop, label, true) is { } optionalShape)
                        L(optionalShape);
                    L($"entity.{prop} = string.IsNullOrWhiteSpace({prop}) ? null : {prop};");
                }
            }
        }
        return o.ToString();
    }
}
