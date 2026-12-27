using System.Data;
using System.Text;
using CodeGenNew.Core.Content;
using CodeGenNew.Core.Rate;
using CodeGenNew.Core.Tax;
using CodeGenNew.Core.Totals;
using CodeGenNew.Core.Web;

namespace CodeGenNew.Core.Desktop;

/// <summary> The XAML of one field of a desktop dialog (WinUI3 and Uno, plain and master-detail): the control <see cref="FormModel.KindOf"/> and <see cref="FormModel.ValueOf"/> choose for the column, bound
/// to the view model's property of the column's name. Every dialog writes the same text from here. A guarded field is wrapped by the template around this. Twelve spaces in, whole lines. </summary>
public static class DesktopFormXaml
{
    /// <summary> The view-model method the form of a table with a tax rate column binds to (four spaces in, a blank line after), so the rate reads as a percentage; empty for any other table. </summary>
    public static string RatePercentMember(FormModel form, ProjectSettings project) =>
        form.Columns.Any(c => form.Field(c).IsRateCell && form.Field(c).IsSystemStampField)
            ? "    public string RatePercent(double? value) => value is { } rate ? Math.Round(rate * 100, 4).ToString(\"0.####\", System.Globalization.CultureInfo.CurrentCulture) + \"%\" : \"\";\n\n"
            : "";

    /// <summary> <paramref name="withGuards"/>: a guarded column (<c>GuardedColumns</c>) is wrapped in a panel that is enabled only when the view model's <c>&lt;Column&gt;Allowed</c> is true, with the guard's sentence
    /// under it when not (the Uno dialogs read the API's guards; the WinUI3 ones have none). </summary>
    public static string Field(FormModel form, ProjectSettings project, TableModel table, ColumnModel column, bool textKey, bool withGuards = false)
    {
        var guard = withGuards && !form.Field(column).IsSystemStampField ? form.GuardOf(column) : null;
        if (guard is null)
            return OrderQuantity.OrderQuantityDesktop.Xaml(table, column, project, Control(form, project, table, column, textKey));
        // a guarded column is a control only for a person who may change it (the API's guards answer); everyone else sees it disabled and why
        return $"            <ContentControl HorizontalContentAlignment=\"Stretch\" IsEnabled=\"{{x:Bind ViewModel.{column.Name}Allowed, Mode=OneWay}}\">\n"
            + OrderQuantity.OrderQuantityDesktop.Xaml(table, column, project, Control(form, project, table, column, textKey))
            + "            </ContentControl>\n"
            + $"            <TextBlock Text=\"{System.Security.SecurityElement.Escape(guard.Note)}\" TextWrapping=\"Wrap\" FontStyle=\"Italic\" Visibility=\"{{x:Bind ViewModel.{column.Name}NoteVisibility, Mode=OneWay}}\" />\n";
    }

    /// <summary> The pixels a field's box takes: a number box as wide as the widest number it holds (at most nine digits, twelve for a decimal) plus about 150 pixels for the spin buttons, clear button and padding, and never
    /// narrower than its header text; a date box and its Clear button; any other field fills the line, so it counts as 200. </summary>
    public static int ControlWidth(FormModel form, ProjectSettings project, ColumnModel column)
    {
        var formColumn = form.Field(column);
        int header = column.Label.Length * 7 + 8;
        if (formColumn.IsMoneyField)
            return 180;
        if (formColumn.IsDecimalValue)
        {
            var (_, decMax) = NumericClassifier.DecimalRange(column);
            int decDigits = TemplateHelpers.Inv(decMax).Length + (column.IsDecimalColumn ? NumericClassifier.DecimalPlaces(column) : 4);
            return Math.Max(Math.Min(decDigits, 12) * 10 + 150, header);
        }
        if (formColumn.IsWholeNumberValue && !formColumn.IsLookupField && project.RangeFor(column) is { } range)
        {
            int digits = Math.Max(range.Min.ToString().Length, range.Max.ToString().Length);
            return Math.Max(Math.Min(digits, 9) * 10 + 150, header);
        }
        return formColumn.IsDateField || formColumn.IsTimeField ? (column.IsNullable ? 250 : 180) : 200;
    }

    /// <summary> The fields of one page in <see cref="FormLayout"/>'s lines: a line with several fields is a grid of equal columns, a line that a check box shows is wrapped in a panel bound to that check box
    /// (the view model's <see cref="DesktopFormCode.ShownProperties"/>). <paramref name="field"/> gives the XAML of one column, wrappers included. </summary>
    public static string Lines(FormModel form, ProjectSettings project, IReadOnlyList<ColumnModel> columns, Func<ColumnModel, string> field)
    {
        var o = new StringBuilder();
        var blocks = AddressBlocks.For(columns, project, form.Table.TableName);
        var lines = FormLayout.For(form, columns.Where(c => !blocks.Any(g => g.Parts.Any(p => p.Column == c))).ToList(), c => ControlWidth(form, project, c));
        var written = new HashSet<ColumnModel>();
        foreach (var column in AddressBlocks.Together(columns, blocks))
        {
            if (written.Contains(column))
                continue;
            var block = blocks.FirstOrDefault(g => g.Parts.Any(p => p.Column == column));
            if (block is null)
            {
                var line = lines.First(l => l.Columns.Contains(column));
                written.UnionWith(line.Columns);
                string body = Row(line.Columns, field);
                o.Append(line.ShownWhen is null ? body : $"            <StackPanel Visibility=\"{{x:Bind ViewModel.{DesktopFormCode.ShownProperty(line.ShownWhen)}, Mode=OneWay}}\">\n{body}            </StackPanel>\n");
                continue;
            }
            written.UnionWith(block.Parts.Select(p => p.Column));
            var parts = new StringBuilder();
            foreach (var part in block.Parts.Where(p => p.Part is "country" or "line1" or "line2"))
            {
                bool optional = part.Part == "line2" && !form.IsRequired(part.Column) && form.FeatureOf(part.Column) is null;
                string xaml = optional ? DesktopContact.Optional(part.Column.Label, field(part.Column)) : field(part.Column);
                // the zip box of the block asks which country is chosen
                parts.Append(part.Part == "country" && block.Parts.Any(p => AddressBlocks.IsZip(p.Column)) ? DesktopContact.Country(xaml) : xaml);
            }
            var rest = block.Parts.Where(p => p.Part is not ("country" or "line1" or "line2")).Select(p => p.Column).ToList();
            if (rest.Count > 0)
                parts.Append(Row(rest, field));
            o.Append(DesktopContact.Block(block.Legend, parts.ToString()));
        }
        return o.ToString();
    }

    /// <summary> One column as it is, several as a grid of equal columns. </summary>
    private static string Row(IReadOnlyList<ColumnModel> columns, Func<ColumnModel, string> field)
    {
        if (columns.Count == 1)
            return field(columns[0]);
        var g = new StringBuilder();
        g.Append("            <Grid ColumnSpacing=\"16\">\n                <Grid.ColumnDefinitions>\n");
        foreach (var _ in columns)
            g.Append("                    <ColumnDefinition Width=\"*\" />\n");
        g.Append("                </Grid.ColumnDefinitions>\n");
        for (int i = 0; i < columns.Count; i++)
            g.Append(UserScreenPlan.WithAttribute(field(columns[i]), $"Grid.Column=\"{i}\""));
        g.Append("            </Grid>\n");
        return g.ToString();
    }

    private static string Control(FormModel form, ProjectSettings project, TableModel table, ColumnModel column, bool textKey)
    {
        var formColumn = form.Field(column);
        string prop = column.Name;
        string label = column.Label;
        bool blankDate = DesktopFormCode.FillsBlankDate(column);   // a date the database fills is not required of a new row
        string required = RequiredMark.XamlAttributes(form.IsRequired(column) && !blankDate, form.IsMarked(column) && !blankDate);
        var o = new StringBuilder();
        void L(string s) => o.Append(s).Append('\n');
        const string I = "            ";
        string hint = ContentScreens.IsSlug(table, project, column) ? $" PlaceholderText=\"{ContentScreens.SlugHint}\"" : "";   // the server makes a blank slug from the title

        if (formColumn.IsSystemStampField)
        {
            // who made the row and when it changed: the system writes it, so it is text, not a box
            // a column the server fills on the first save has nothing to show on a new row
            string panelVisibility = SnapshotPlan.IsOwnedColumn(table, project, column) || RateDocumentPlan.IsOwnedColumn(table, project, column) || TaxLinePlan.IsOwnedColumn(table, project, column) || DocumentTotalsPlan.IsOwnedColumn(table, project, column) ? " Visibility=\"{x:Bind ViewModel.SavedRowVisibility}\"" : "";
            L(I + $"<StackPanel Spacing=\"2\"{panelVisibility}>");
            L(I + $"    <TextBlock Text=\"{label}\" FontWeight=\"SemiBold\" />");
            // the default flag reads "Yes" or "No" (the view model's YesNo, written with the dialog's Make default members)
            string shown = DefaultRowScreens.IsFlagColumn(table, project, column) ? $"ViewModel.{DefaultRowScreens.YesNoMethod}(ViewModel.{prop})" : formColumn.IsRateCell ? $"ViewModel.RatePercent(ViewModel.{prop})" : column.IsUtcStamp ? $"ViewModel.{LocalStamp.DesktopMethodName}(ViewModel.{prop})" : $"ViewModel.{prop}";
            L(I + $"    <TextBlock Text=\"{{x:Bind {shown}, Mode=OneWay}}\" IsTextSelectionEnabled=\"True\" />");
            L(I + "</StackPanel>");
            return o.ToString();
        }

        if (formColumn.IsLookupField)
        {
            var p = form.ParentOf(column)!;
            if (p.TypeAhead)
            {
                L(I + "<AutoSuggestBox" + (form.IsMarked(column) ? "" : " Header=\"" + label + "\"") + RequiredMark.XamlAttributes(form.IsRequired(column), false)
                    + $" AutomationProperties.Name=\"{label}\" PlaceholderText=\"Type to find\" DisplayMemberPath=\"Text\" TextMemberPath=\"Text\"");
                L(I + $"                Text=\"{{x:Bind ViewModel.{prop}Text, Mode=TwoWay}}\"{(formColumn.IsKeyLookupField ? " IsEnabled=\"{x:Bind ViewModel.IsNewRow}\"" : "")} TextChanged=\"On{prop}TextChanged\" SuggestionChosen=\"On{prop}Chosen\">");
                if (form.IsMarked(column))
                {
                    // an AutoSuggestBox has no header template: the caption and its red asterisk are the header itself
                    L(I + "    <AutoSuggestBox.Header>");
                    L(I + $"        <TextBlock><Run Text=\"{label}\" /><Run Text=\" {RequiredMark.Glyph}\" Foreground=\"Red\" /></TextBlock>");
                    L(I + "    </AutoSuggestBox.Header>");
                }
                L(I + "</AutoSuggestBox>");
            }
            else
            {
                bool listHelp = RequiredListHelp.Applies(form, column);   // an empty list says so under the drop-down
                string J = listHelp ? I + "    " : I;
                if (listHelp) L(I + "<StackPanel Spacing=\"2\">");
                L(J + $"<ComboBox Header=\"{label}\"{required} ItemsSource=\"{{x:Bind ViewModel.{WinUI3Names.OptionsProperty(p)}}}\"");
                L(J + "          SelectedValuePath=\"Id\" DisplayMemberPath=\"Text\"");
                L(J + $"          SelectedValue=\"{{x:Bind ViewModel.{prop}, Mode=TwoWay}}\"{(formColumn.IsKeyLookupField ? " IsEnabled=\"{x:Bind ViewModel.IsNewRow}\"" : "")} />");
                if (listHelp)
                {
                    L(J + $"<TextBlock Text=\"{RequiredListHelp.DesktopEmptyText(p.Table, project)}\" TextWrapping=\"Wrap\" Foreground=\"{{ThemeResource SystemFillColorCriticalBrush}}\" Visibility=\"{{x:Bind ViewModel.{RequiredListHelp.DesktopEmptyProperty(WinUI3Names.OptionsProperty(p))}, Mode=OneWay}}\" />");
                    L(I + "</StackPanel>");
                }
            }
        }
        else if (formColumn.IsChoicesField && column.Choices!.Count <= ProjectSettings.MaxRadioChoices && project.IsRadioButtons(table.TableName, column.Name))
        {
            L(I + $"<RadioButtons Header=\"{label}\"{required} ItemsSource=\"{{x:Bind ViewModel.{prop}Choices}}\"");
            L(I + $"              SelectedItem=\"{{x:Bind ViewModel.{prop}, Mode=TwoWay}}\" />");
        }
        else if (formColumn.IsChoicesField)
        {
            L(I + $"<ComboBox Header=\"{label}\"{required} ItemsSource=\"{{x:Bind ViewModel.{prop}Choices}}\"");
            L(I + $"          SelectedItem=\"{{x:Bind ViewModel.{prop}, Mode=TwoWay}}\" />");
        }
        else if (formColumn.IsMoneyField)
        {
            L(I + $"<NumberBox x:Name=\"{prop}Box\" Header=\"{label}\"{required} Value=\"{{x:Bind ViewModel.{prop}, Mode=TwoWay}}\"");
            L(I + $"           {project.MoneyLimitAttributes(table.TableName, column)}ValidationMode=\"InvalidInputOverwritten\" Width=\"180\" HorizontalAlignment=\"Left\" />");
        }
        else if (formColumn.IsDecimalValue)
        {
            var (decMin, decMax) = NumericClassifier.DecimalRange(column);
            string decWidth = $" Width=\"{ControlWidth(form, project, column)}\" HorizontalAlignment=\"Left\"";
            L(I + $"<NumberBox x:Name=\"{prop}Box\" Header=\"{label}\"{required} Value=\"{{x:Bind ViewModel.{prop}, Mode=TwoWay}}\"");
            L(I + $"           Minimum=\"{TemplateHelpers.Inv(decMin)}\" Maximum=\"{TemplateHelpers.Inv(decMax)}\" SmallChange=\"1\" LargeChange=\"10\"");
            L(I + $"           SpinButtonPlacementMode=\"Inline\" ValidationMode=\"InvalidInputOverwritten\"{decWidth} />");
        }
        else if (formColumn.IsWholeNumberValue)
        {
            var range = project.RangeFor(column)!.Value;
            string width = $" Width=\"{ControlWidth(form, project, column)}\" HorizontalAlignment=\"Left\"";
            // the key of a new row is typed; once the row exists it cannot change, and a NumberBox has no read-only state
            string enabled = formColumn.IsTypedNumberKeyField ? " IsEnabled=\"{x:Bind ViewModel.IsNewRow}\"" : "";
            L(I + $"<NumberBox Header=\"{label}\"{required} Value=\"{{x:Bind ViewModel.{prop}, Mode=TwoWay}}\"{enabled}");
            L(I + $"           Minimum=\"{range.Min}\" Maximum=\"{range.Max}\" SmallChange=\"1\" LargeChange=\"{(range.Max - range.Min >= 100 ? 10 : 1)}\"");
            L(I + $"           SpinButtonPlacementMode=\"Inline\" ValidationMode=\"InvalidInputOverwritten\"{width} />");
        }
        else if (formColumn.IsBooleanField && formColumn.IsToggleSwitchValue)
        {
            L(I + $"<{DesktopContact.Switch} Header=\"{label}\"{(column.IsStatusColumn ? " ActiveColors=\"True\"" : "")} IsChecked=\"{{x:Bind ViewModel.{prop}, Mode=TwoWay}}\" />");
        }
        else if (formColumn.IsBooleanField)
        {
            L(I + $"<CheckBox Content=\"{label}\" IsChecked=\"{{x:Bind ViewModel.{prop}, Mode=TwoWay}}\" />");
        }
        else if (formColumn.IsTimeField)
        {
            L(I + "<StackPanel Orientation=\"Horizontal\" Spacing=\"8\">");
            L(I + $"    <TimePicker Header=\"{label}\"{required} SelectedTime=\"{{x:Bind ViewModel.{prop}, Mode=TwoWay}}\" />");
            if (column.IsNullable)
                L(I + $"    <Button Content=\"Clear\" VerticalAlignment=\"Bottom\" Click=\"OnClear{prop}Click\" />");
            L(I + "</StackPanel>");
        }
        else if (formColumn.IsDateField)
        {
            L(I + "<StackPanel Orientation=\"Horizontal\" Spacing=\"8\">");
            // an end date cannot be picked before its start: the calendar's first date follows the start's
            string minimum = DatePairs.EndingAt(table, project, column) is { } endsAfter && form.Columns.Contains(endsAfter.Start) && form.Field(endsAfter.Start).IsDateValue ? $" MinDate=\"{{x:Bind ViewModel.{prop}MinDate, Mode=OneWay}}\"" : "";
            L(I + $"    <CalendarDatePicker Header=\"{label}\"{required}{minimum} Date=\"{{x:Bind ViewModel.{prop}, Mode=TwoWay}}\"");
            L(I + "                        DateFormat=\"{}{month.integer}/{day.integer}/{year.full}\" PlaceholderText=\"mm/dd/yyyy\" Width=\"180\" />");
            if (column.IsNullable)
                L(I + $"    <Button Content=\"Clear\" VerticalAlignment=\"Bottom\" Click=\"OnClear{prop}Click\" />");
            L(I + "</StackPanel>");
        }
        else if (formColumn.IsMultilineField)
        {
            L(I + $"<TextBox Header=\"{label}\"{required} Text=\"{{x:Bind ViewModel.{prop}, Mode=TwoWay}}\"{hint}");
            L(I + $"         AcceptsReturn=\"True\" TextWrapping=\"Wrap\" Height=\"80\" MaxLength=\"{TemplateHelpers.Chars(column)}\" />");
        }
        else
        {
            string maxLen = TemplateHelpers.IsText(column) && TemplateHelpers.Chars(column) > 0 ? $" MaxLength=\"{TemplateHelpers.Chars(column)}\"" : "";
            // the key of a new row is typed; once the row exists it is read-only (the API does not change a key)
            string readOnly = textKey && column.IsPrimaryKey ? " IsReadOnly=\"{x:Bind ViewModel.IsExisting}\"" : "";
            L(I + $"<TextBox Header=\"{label}\"{required} Text=\"{{x:Bind ViewModel.{prop}, Mode=TwoWay}}\"{maxLen}{readOnly}{hint}{DesktopContact.KindAttribute(column, project, table.TableName)} />");
        }
        return o.ToString();
    }
}
