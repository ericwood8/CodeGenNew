namespace CodeGenNew.Core.Desktop;

/// <summary> One search box of a desktop list page: the view-model field and property that hold what was typed, the name the API's search reads it by and the caption. </summary>
public sealed record GridSearchBox(string Field, string Prop, string ParamName, string Label, bool IsDate = false);

/// <summary> One drop-down filter of a desktop list page: the parent whose rows it lists, the C# type of the foreign key column and the <c>Convert</c> method that turns the boxed parent key into it
/// (null when it needs none), and the names of the view-model field, property and choices list. </summary>
public sealed record GridKeyFilter(FormParent Parent, string Label, string Type, string? Convert, string Field, string Prop, string Choices, string ParamName);

/// <summary> What the WinUI3 and Uno list pages and view models take from the form that is not markup: the search boxes, the parent drop-down filters and the text of a grid cell. Both stacks write the
/// same text from here. </summary>
public static class DesktopGridCode
{
    /// <summary> One box per searchable column and per typed key, in column order. The API's search takes them by name, so the order only sets the boxes' layout. </summary>
    public static List<GridSearchBox> SearchBoxes(FormModel form) => form.Table.SearchableColumns.Where(c => !Globals.GlobalVariablePlan.IsFixed(form.Project, form.Table, c)).Concat(form.TextKeyBoxes).OrderBy(c => c.OrdinalPosition)
        .Select(c => new GridSearchBox(TemplateHelpers.LowerFirst(c.Name) + "Filter", c.Name + "Filter", TemplateHelpers.LowerFirst(c.Name), GridCaption.For(c, Labels.Column(c.Name))))
        .Concat(form.DateRange.Select(d => new GridSearchBox(d.ParamName + "Filter", TemplateHelpers.UpperFirst(d.ParamName) + "Filter", d.ParamName, d.Label + " (yyyy-MM-dd)", true)))   // a log table's first and last day
        .ToList();

    /// <summary> A drop-down of the parent's rows per whole-number foreign key: an exact match on the key (the first entry, "All", is no filter). </summary>
    public static List<GridKeyFilter> KeyFilters(FormModel form) => form.SearchKeys
        .Select(k => new GridKeyFilter(k.Parent, k.Label, k.Column.CSharpBase(),
            k.Column.CSharpBase() switch { "int" => "ToInt32", "long" => "ToInt64", "short" => "ToInt16", "byte" => "ToByte", _ => null },
            TemplateHelpers.LowerFirst(k.Column.Name) + "Filter", k.Column.Name + "Filter", k.Column.Name + "Choices", k.ParamName))
        .ToList();

    /// <summary> The element of the view model's <c>cells</c> list that shows the column (sixteen spaces in, a comma at the end): the parent's name for a foreign key, yes / no, a date, an amount of money
    /// in the project's currency, a decimal with two places, text or the value; <paramref name="cut"/> shows a long text cut to <see cref="ChosenGridColumns.CutLength"/> characters. </summary>
    /// <summary> True when the grid shows the column as a number (money, a decimal or a whole number, not a key shown as the parent's name): the table right-aligns it, as a spreadsheet does. </summary>
    public static bool IsRightAligned(FormModel form, ColumnModel column)
    {
        var formColumn = form.Field(column);
        if (formColumn.IsLookupCell || formColumn.IsBooleanCell || formColumn.IsDateCell || formColumn.IsDateTimeCell)
            return false;
        return formColumn.IsMoneyCell || formColumn.IsDecimalCell || formColumn.IsRateCell || (!TemplateHelpers.IsText(column) && (column.IsNumericColumn || column.IsIntegerColumn));
    }

    public static string CellLines(FormModel form, ProjectSettings project, ColumnModel column, bool cut = false)
    {
        var formColumn = form.Field(column);
        string prop = column.Name;
        string varName = TemplateHelpers.LowerFirst(prop);
        bool nullable = column.IsNullable;
        string text;
        if (formColumn.IsLookupCell)
        {
            var p = form.ParentOf(column)!;
            text = nullable
                ? $"e.{prop} is {column.CSharpBase()} {varName}Id && {WinUI3Names.NamesDictionary(p)}.TryGetValue({varName}Id, out var {varName}Name) ? {varName}Name : \"\","
                : $"{WinUI3Names.NamesDictionary(p)}.TryGetValue(e.{prop}, out var {varName}Name) ? {varName}Name : e.{prop}.ToString(),";
        }
        else if (formColumn.IsBooleanCell && column.IsStatusColumn)
            text = nullable ? $"e.{prop} == true ? \"Active\" : \"Inactive\"," : $"e.{prop} ? \"Active\" : \"Inactive\",";
        else if (formColumn.IsBooleanCell)
            text = nullable ? $"e.{prop} switch {{ true => \"Yes\", false => \"No\", null => \"\" }}," : $"e.{prop} ? \"Yes\" : \"No\",";
        else if (formColumn.IsDateCell)
            text = (column.IsUtcMoment ? LocalStamp.CSharpMoment(nullable, $"e.{prop}") : $"e.{prop}")
                + (nullable ? "?.ToString(\"MM/dd/yyyy\") ?? \"\"" : ".ToString(\"MM/dd/yyyy\")") + ",";
        else if (formColumn.IsDateTimeCell && column.IsUtcStamp)
            text = LocalStamp.CSharp(column, $"e.{prop}") + (nullable ? "?.ToString(\"MM/dd/yyyy HH:mm\") ?? \"\"" : ".ToString(\"MM/dd/yyyy HH:mm\")") + ",";
        else if (formColumn.IsDateTimeCell)
            text = $"e.{prop}" + (nullable ? "?.ToString(\"MM/dd/yyyy HH:mm\") ?? \"\"" : ".ToString(\"MM/dd/yyyy HH:mm\")") + ",";
        else if (formColumn.IsMoneyCell)
            // currency, in the project's CurrencyCode with the column's own number of decimals (the same as the editor)
            text = (nullable ? $"e.{prop} is {{ }} {varName}Money ? " : "")
                + $"new Windows.Globalization.NumberFormatting.CurrencyFormatter(\"{project.CurrencyCode}\") {{ IsGrouped = true, FractionDigits = {NumericClassifier.CurrencyDigits(column)} }}.FormatDouble((double){(nullable ? varName + "Money" : "e." + prop)})"
                + (nullable ? " : \"\"" : "") + ",";
        else if (formColumn.IsRateCell)
            text = nullable ? $"e.{prop} is {{ }} {varName}Rate ? ({varName}Rate * 100).ToString(\"0.{new string('#', formColumn.RatePercentDecimals)}\") + \"%\" : \"\"," : $"(e.{prop} * 100).ToString(\"0.{new string('#', formColumn.RatePercentDecimals)}\") + \"%\",";
        else if (formColumn.IsDecimalCell)
            // a decimal that is not money shows two decimals, as on the web
            text = $"e.{prop}" + (nullable ? $"?.ToString(\"N{formColumn.CellDecimals}\") ?? \"\"" : $".ToString(\"N{formColumn.CellDecimals}\")") + ",";
        else if (TemplateHelpers.IsText(column))
            text = $"e.{prop}" + (nullable ? " ?? \"\"" : "") + ",";
        else   // number or Guid
            text = $"e.{prop}" + (nullable ? "?.ToString() ?? \"\"" : ".ToString()") + ",";
        // a long or multi-line text shows its first characters (GridColumnStore.Cut, written by the GridColumns templates)
        if (cut)
            text = "GridColumnStore.Cut(" + text.TrimEnd(',') + "),";
        return "                " + text + "\n";
    }
}
