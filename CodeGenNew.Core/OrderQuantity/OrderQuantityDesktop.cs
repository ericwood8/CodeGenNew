using System.Text;
using CodeGenNew.Core.Desktop;

namespace CodeGenNew.Core.OrderQuantity;

/// <summary> What the WinUI3 and Uno dialogs of a line table of <c>OrderQuantityTables</c> add: the rule of the picked product under the quantity box, the box stepping by the multiple and the first allowed
/// quantity in a new line. A WinUI3 dialog writes through its own context, so it repeats the API's check; the box is never given the rule's minimum as its own, which would change a typed value silently. </summary>
public static class OrderQuantityDesktop
{
    /// <summary> The XAML of the quantity box with the rule's step and its words under it; <paramref name="control"/> is returned as it is for any other column. </summary>
    public static string Xaml(TableModel table, ColumnModel column, ProjectSettings project, string control) =>
        !OrderQuantityScreens.IsQuantity(table, column, project) ? control
            : control.Replace("SmallChange=\"1\"", "SmallChange=\"{x:Bind ViewModel.OrderStep, Mode=OneWay}\"")
              + "            <TextBlock Text=\"{x:Bind ViewModel.OrderRuleText, Mode=OneWay}\" TextWrapping=\"Wrap\" />\n";

    /// <summary> The line at the end of the dialog's loading; empty for any other table. </summary>
    public static string LoadedLines(TableModel table, ProjectSettings project) =>
        OrderQuantityScreens.HasBox(table, project) ? "        _ruleReady = true;\n        _ruleTask = ShowOrderRuleAsync();\n" : "";

    /// <summary> The members of the dialog's view model. <paramref name="client"/> is the API client of the Uno dialogs; null for the WinUI3 dialogs, which read their context. </summary>
    public static string Members(FormModel form, TableModel table, ProjectSettings project, string? client)
    {
        if (OrderQuantityScreens.Shape(table, project) is not { } s)
            return "";
        var link = form.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(s.Link.Name));
        var quantity = form.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(s.Quantity.Name));
        if (link is null || quantity is null)
            return "";
        var context = s.Prices is null ? null : form.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(s.Prices.Context.Name));
        string pass = context is null ? "" : s.Prices!.Parent is null ? $", {context.Name}?.ToString()" : $", Picked({context.Name})";
        string priced = client is null && context is not null ? PriceQuery(s, "_context", s.Prices!.Parent is null ? $"{context.Name}?.ToString()" : $"Picked({context.Name})", "product", "            ") : "";
        string read = client is null
            ? "        await ContextGate.WaitAsync();\n"
              + "        try\n"
              + "        {\n"
              + $"            var ruled = await _context.Set<{s.Product.TableName}>().AsNoTracking().Where(p => p.{s.ProductKey.CSharpName()} == product).Select(p => new {{ Minimum = {Value(s.Minimum)}, Multiple = {Value(s.Multiple)} }}).FirstOrDefaultAsync();\n"
              + "            (least, step) = (ruled?.Minimum, ruled?.Multiple);\n"
              + priced
              + "        }\n"
              + "        finally { ContextGate.Release(); }\n"
            : "        try\n"
              + "        {\n"
              + "            if (product != 0)\n"
              + "            {\n"
              + $"                var ruled = await {client}.{OrderQuantityScreens.CsMethod}(product{pass});\n"
              + "                (least, step) = (ruled.Minimum, ruled.Multiple);\n"
              + "            }\n"
              + "        }\n"
              + "        catch (Exception ex) when (ex is ApiException or System.Net.Http.HttpRequestException) { }   // the dialog still works without the hint; the API judges the save\n";
        string changed = context is null ? "" : $"    partial void On{context.Name}Changed({DesktopFormCode.FieldType(form, context)} value)\n    {{\n        if (_ruleReady)\n            _ruleTask = ShowOrderRuleAsync();\n    }}\n\n";
        string helper = context is not null && s.Prices!.Parent is not null ? "    private static int? Picked(object? value) => value is null ? null : Convert.ToInt32(value);\n\n" : "";
        return TemplateText.FillAll(MembersText, ("§LINKTYPE", DesktopFormCode.FieldType(form, link)), ("§LINK", link.Name), ("§QTY", quantity.Name), ("§READ", read), ("§WORDS", Words("least", "step")), ("§CHANGED", changed + helper)) + "\n";
    }

    /// <summary> The lines a WinUI3 dialog runs before it saves a line (it writes through its own context; the same rule as <c>CheckOrderQuantityAsync</c> of the API). </summary>
    public static string CheckLines(ProjectSettings project, TableModel table, string context)
    {
        if (OrderQuantityScreens.Shape(table, project) is not { } s)
            return "";
        string row = s.Line.TableName, key = s.Key.CSharpName(), link = s.Link.CSharpName(), quantity = s.Quantity.CSharpName();
        var o = new StringBuilder();
        void L(string text) => o.Append("        ").Append(text).Append('\n');
        L("await _ruleTask;   // the context serves one query at a time");
        L("{");
        string sameContext = s.Prices is { } p ? $" && x.{p.Context.CSharpName()} == entity.{p.Context.CSharpName()}" : "";
        L($"    bool ruleKept = _editing is not null && await {context}.Set<{row}>().AsNoTracking().AnyAsync(x => x.{key} == entity.{key} && x.{link} == entity.{link} && x.{quantity} == entity.{quantity}{sameContext});");
        L("    if (!ruleKept)");
        L("    {");
        L($"        var ruled = await {context}.Set<{s.Product.TableName}>().AsNoTracking().Where(p => p.{s.ProductKey.CSharpName()} == entity.{link}).Select(p => new {{ Minimum = {Value(s.Minimum)}, Multiple = {Value(s.Multiple)} }}).FirstOrDefaultAsync();");
        L("        decimal? least = ruled?.Minimum, step = ruled?.Multiple;");
        if (s.Prices is not null)
            o.Append(PriceQuery(s, context, $"entity.{s.Prices.Context.CSharpName()}", $"entity.{link}", "                "));
        L("        (least, step) = (least > 0 ? least : null, step > 0 ? step : null);");
        L($"        if ((decimal?)entity.{quantity} is {{ }} asked && ((least is {{ }} low && asked < low) || (step is {{ }} each && asked % each != 0)))");
        L("        {");
        L($"            ErrorMessage = \"{OrderQuantityWords.Refused}\" + {Words("least", "step")} + \".\";");
        L("            return false;");
        L("        }");
        L("    }");
        L("}");
        L("");
        return o.ToString();
    }

    /// <summary> The lines a WinUI3 list runs before it copies a line: a copy is a new line. Empty for any other table. </summary>
    public static string CloneLines(ProjectSettings project, TableModel table, string context)
    {
        if (OrderQuantityScreens.Shape(table, project) is not { } s)
            return "";
        string link = s.Link.CSharpName(), quantity = s.Quantity.CSharpName();
        var o = new StringBuilder();
        void L(string text) => o.Append("            ").Append(text).Append('\n');
        L($"if (await {context}.Set<{s.Line.TableName}>().AsNoTracking().FirstOrDefaultAsync(x => x.{s.Key.CSharpName()} == id) is {{ }} copied)");
        L("{");
        L($"    var ruled = await {context}.Set<{s.Product.TableName}>().AsNoTracking().Where(p => p.{s.ProductKey.CSharpName()} == copied.{link}).Select(p => new {{ Minimum = {Value(s.Minimum)}, Multiple = {Value(s.Multiple)} }}).FirstOrDefaultAsync();");
        L("    decimal? least = ruled?.Minimum, step = ruled?.Multiple;");
        if (s.Prices is not null)
            o.Append(PriceQuery(s, context, $"copied.{s.Prices.Context.CSharpName()}", $"copied.{link}", "                "));
        L("    (least, step) = (least > 0 ? least : null, step > 0 ? step : null);");
        L($"    if ((decimal?)copied.{quantity} is {{ }} asked && ((least is {{ }} low && asked < low) || (step is {{ }} each && asked % each != 0)))");
        L("    {");
        L($"        ErrorMessage = \"{OrderQuantityWords.Refused}\" + {Words("least", "step")} + \".\";");
        L("        return null;");
        L("    }");
        L("}");
        return o.ToString();
    }

    /// <summary> Adds to the code of a row's cell (from <paramref name="start"/>) what the order rule needs: the product box reads the rule again, and the quantity box carries the words under it. </summary>
    public static void RuleCell(StringBuilder code, int start, OrderRuleRows rows, ColumnModel column)
    {
        string cell = code.ToString(start, code.Length - start);
        string name = column.CSharpName(), box = "box" + name;
        if (column.Name.EqualsIgnoreCase(rows.Shape.Link.Name))
            cell = cell.Replace($"row.{name} = (", $"row.{name} = (").Replace($"?.Id is {column.CSharpBase()} picked ? picked : null;\n", $"?.Id is {column.CSharpBase()} picked ? picked : null;\n                {box}.SelectionChanged += (_, _) => showRule();\n")
                .Replace("row." + name + "Text = picked.Text;\n", "row." + name + "Text = picked.Text;\n                    showRule();\n");
        else if (column.Name.EqualsIgnoreCase(rows.Shape.Quantity.Name))
            cell = cell.Replace($"line.Children.Add({box});", $"var words = new TextBlock {{ Width = CellWidth, TextWrapping = TextWrapping.Wrap }};\n"
                + $"                var held = new StackPanel {{ Spacing = 2 }};\n"
                + $"                held.Children.Add({box});\n"
                + $"                held.Children.Add(words);\n"
                + $"                double given = double.NaN;\n"
                + $"                showRule = async () =>\n"
                + $"                {{\n"
                + $"                    if (RuleOf is null) return;\n"
                + $"                    var rule = await RuleOf(row);\n"
                + $"                    words.Text = rule.Text;\n"
                + $"                    {box}.SmallChange = rule.Step;\n"
                + $"                    if (row.RowKey == default && (double.IsNaN({box}.Value) || {box}.Value == 0 || {box}.Value == given))\n"
                + $"                    {{\n"
                + $"                        given = rule.First;\n"
                + $"                        {box}.Value = rule.First;\n"
                + $"                    }}\n"
                + $"                }};\n"
                + $"                line.Children.Add(held);");
        code.Length = start;
        code.Append(cell);
    }

    private static string Method(string rowsVar) => char.ToUpperInvariant(rowsVar[0]) + rowsVar[1..] + "RuleAsync";

    /// <summary> The line of the dialog that hands the panel of a ruled grid the view model's reading; empty for any other grid. </summary>
    public static string RowsWiring(ProjectSettings project, string child, string parentColumn, IEnumerable<ColumnModel> columns, string rowsVar) =>
        OrderRuleRows.For(project, child, parentColumn, columns) is null ? "" : $"        _{rowsVar}Panel.RuleOf = ViewModel.{Method(rowsVar)};\n";

    /// <summary> The view model's reading of the rule of one grid row. <paramref name="client"/> is the API client of the Uno dialogs; null for the WinUI3 dialogs, which read their context. </summary>
    public static string RowsMembers(ProjectSettings project, TableModel parent, string child, string parentColumn, IEnumerable<ColumnModel> columns, string rowsVar, string rowClass, string? client)
    {
        if (OrderRuleRows.For(project, child, parentColumn, columns) is not { } rows)
            return "";
        var s = rows.Shape;
        // the value the price rows are read with: the parent's key (none until it is saved) or the row's own box
        string? context = s.Prices is not { } p ? null : rows.FromParent ? $"_editing?.{parent.PrimaryKeyColumns[0].CSharpName()}" : $"row.{p.Context.CSharpName()}";
        var o = new StringBuilder();
        void L(string text = "") => o.Append(text.Length == 0 ? "" : "    " + text).Append('\n');
        L("/// <summary> The order rule of a grid row (OrderQuantityTables): its words, the box's step and the first quantity it allows. </summary>");
        L($"public async Task<(string Text, double Step, double First)> {Method(rowsVar)}({rowClass} row)");
        L("{");
        L("    decimal? least = null, step = null;");
        L($"    if (row.{s.Link.CSharpName()} is {{ }} product)");
        L("    {");
        if (client is null)
        {
            L("        await ContextGate.WaitAsync();");
            L("        try");
            L("        {");
            L($"            var ruled = await _context.Set<{s.Product.TableName}>().AsNoTracking().Where(p => p.{s.ProductKey.CSharpName()} == product).Select(p => new {{ Minimum = {Value(s.Minimum)}, Multiple = {Value(s.Multiple)} }}).FirstOrDefaultAsync();");
            L("            (least, step) = (ruled?.Minimum, ruled?.Multiple);");
            if (s.Prices is not null)
                o.Append(PriceQuery(s, "_context", context!, "product", "                "));
            L("        }");
            L("        finally { ContextGate.Release(); }");
        }
        else
        {
            L("        try");
            L("        {");
            L($"            var ruled = await {client}.{OrderQuantityScreens.CsMethod}(product{(context is null ? "" : ", " + context)});");
            L("            (least, step) = (ruled.Minimum, ruled.Multiple);");
            L("        }");
            L("        catch (Exception ex) when (ex is ApiException or System.Net.Http.HttpRequestException) { }   // the row still works without the hint; the API judges the save");
        }
        L("    }");
        L("    (least, step) = (least > 0 ? least : null, step > 0 ? step : null);");
        L("    decimal? first = step is { } m ? Math.Ceiling(Math.Max(least ?? m, m) / m) * m : least;");
        L($"    return ({Words("least", "step")}, step is {{ }} each ? (double)each : 1, first is {{ }} start ? (double)start : double.NaN);");
        L("}");
        L();
        return o.ToString();
    }

    /// <summary> The same check for the lines edited inside a parent's dialog (<c>EditableChildren</c>): <paramref name="rows"/> is the collection of the lines. Empty when <paramref name="child"/> is not a line
    /// table whose product and quantity are boxes of the line. </summary>
    public static string RowsCheckLines(ProjectSettings project, TableModel parent, string child, string rows, string context)
    {
        if (!OrderQuantityPlan.IsLineTable(child, project) || parent.ChildForeignKeys.FirstOrDefault(f => f.ReferencingTable.EqualsIgnoreCase(child)) is not { } foreign
            || foreign.ReferencingTableColumns.Count == 0 || Shape(project, child) is not { } s || foreign.ReferencingColumns.Any(c => c.EqualsIgnoreCase(s.Link.Name)))
            return "";
        // the value the price rows are read with: the parent's key or currency when the line takes it from this parent, else the line's own box
        string? contextValue = s.Prices is not { } source ? null
            : foreign.ReferencingColumns.Any(c => c.EqualsIgnoreCase(source.Context.Name)) ? $"entity.{parent.PrimaryKeyColumns[0].CSharpName()}"
            : $"ruledLine.{source.Context.CSharpName()}";
        string rowContext = s.Prices is { } held && contextValue!.StartsWith("ruledLine.") ? $" && x.{held.Context.CSharpName()} == {contextValue}" : "";
        string key = s.Key.CSharpName(), link = s.Link.CSharpName(), quantity = s.Quantity.CSharpName(), type = s.Quantity.CSharpBase();
        var o = new StringBuilder();
        void L(string text) => o.Append("        ").Append(text).Append('\n');
        L($"foreach (var ruledLine in {rows})");
        L("{");
        L($"    if (ruledLine.{link} is not {{ }} product || double.IsNaN(ruledLine.{quantity}))");
        L("        continue;");
        L($"    var typed = ({type})ruledLine.{quantity};");
        L($"    if (ruledLine.RowKey != default && await {context}.Set<{s.Line.TableName}>().AsNoTracking().AnyAsync(x => x.{key} == ruledLine.RowKey && x.{link} == product && x.{quantity} == typed{rowContext}))");
        L("        continue;");
        L($"    var ruled = await {context}.Set<{s.Product.TableName}>().AsNoTracking().Where(p => p.{s.ProductKey.CSharpName()} == product).Select(p => new {{ Minimum = {Value(s.Minimum)}, Multiple = {Value(s.Multiple)} }}).FirstOrDefaultAsync();");
        L("    decimal? least = ruled?.Minimum, step = ruled?.Multiple;");
        if (s.Prices is not null)
            o.Append(PriceQuery(s, context, contextValue!, "product", "            "));
        L("    (least, step) = (least > 0 ? least : null, step > 0 ? step : null);");
        L("    if ((least is { } low && (decimal)typed < low) || (step is { } each && (decimal)typed % each != 0))");
        L("    {");
        L($"        ErrorMessage = \"{OrderQuantityWords.Refused}\" + {Words("least", "step")} + \".\";");
        L("        return false;");
        L("    }");
        L("}");
        L("");
        return o.ToString();
    }

    // sets least and step from the price row in force, when there is one that states a rule (the same row the API reads)
    private static string PriceQuery(OrderQuantityShape s, string context, string value, string product, string indent)
    {
        var p = s.Prices!;
        var rows = p.Rows;
        string asked = p.Parent is null ? $"string? priceCurrency = {value};"
            : $"var priceDocument = {value};\n{indent}string? priceCurrency = await {context}.Set<{p.Parent.TableName}>().AsNoTracking().Where(d => d.{p.ParentKey!.CSharpName()} == priceDocument).Select(d => d.{p.Currency.CSharpName()}).FirstOrDefaultAsync();";
        string noGroup = rows.Group is null ? "" : $" && l.{rows.Group.CSharpName()} == null";
        var stated = new[] { p.Minimum, p.Multiple }.OfType<ColumnModel>().ToList();
        string has = stated.All(c => c.IsNullable) ? " && (" + string.Join(" || ", stated.Select(c => $"x.{c.CSharpName()} != null")) + ")" : "";
        return $"{indent}{{\n{indent}{asked}\n"
            + $"{indent}string priceWanted = (priceCurrency ?? \"\").Trim().ToUpperInvariant();\n"
            + $"{indent}var priceDay = DateTime.Today;\n"
            + $"{indent}var priceLists = {context}.Set<{rows.ListTable.TableName}>().AsNoTracking().Where(l => l.{rows.Currency.CSharpName()}.ToUpper() == priceWanted && l.{rows.ValidFrom.CSharpName()} <= priceDay && (l.{rows.ValidTo.CSharpName()} == null || l.{rows.ValidTo.CSharpName()} >= priceDay){noGroup}).Select(l => l.{rows.ListKey.CSharpName()});\n"
            + $"{indent}var priceRows = await {context}.Set<{rows.Table.TableName}>().AsNoTracking().Where(x => x.{rows.Item.CSharpName()} == {product} && priceLists.Contains(x.{rows.List.CSharpName()}){has}).ToListAsync();\n"
            + $"{indent}if (priceRows.OrderBy(x => (decimal)x.{rows.MinQuantity.CSharpName()}).ThenBy(x => x.{rows.Key.CSharpName()}).FirstOrDefault() is {{ }} priceRow)\n"
            + $"{indent}    (least, step) = ({Value(p.Minimum, "priceRow")}, {Value(p.Multiple, "priceRow")});\n"
            + $"{indent}}}\n";
    }

    private static string Value(ColumnModel? column, string row) => column is null ? "(decimal?)null" : $"(decimal?){row}.{column.CSharpName()}";

    private static OrderQuantityShape? Shape(ProjectSettings project, string line) => OrderQuantityPlan.Remembered(project) is { } database
        && database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(line)) is { } table ? OrderQuantityPlan.For(table, project, database) : null;

    private static string Value(ColumnModel? column) => column is null ? "(decimal?)null" : $"(decimal?)p.{column.CSharpName()}";

    private static string Words(string least, string step) =>
        $"({least} is {{ }} min ? \"{OrderQuantityWords.MinimumWord}\" + min.ToString(\"{OrderQuantityWords.NumberFormat}\") + ({step} is {{ }} also ? \"{OrderQuantityWords.AlsoMultipleWord}\" + also.ToString(\"{OrderQuantityWords.NumberFormat}\") : \"\")"
        + $" : {step} is {{ }} only ? \"{OrderQuantityWords.OnlyMultipleWord}\" + only.ToString(\"{OrderQuantityWords.NumberFormat}\") : \"\")";

    private const string MembersText = """
    // OrderQuantityTables: the order rule of the picked product; the quantity box steps by its multiple
    [ObservableProperty]
    private string _orderRuleText = "";
    [ObservableProperty]
    private double _orderStep = 1;
    private double _givenQuantity = double.NaN;   // the quantity the rule put in the box, replaced when another product is picked
    private bool _ruleReady;
    private Task _ruleTask = Task.CompletedTask;

    partial void On§LINKChanged(§LINKTYPE value)
    {
        if (_ruleReady)
            _ruleTask = ShowOrderRuleAsync();
    }

§CHANGED    private async Task ShowOrderRuleAsync()
    {
        object? picked = §LINK;
        int product = picked is null ? 0 : Convert.ToInt32(picked);
        decimal? least = null, step = null;
§READ        least = least > 0 ? least : null;
        step = step > 0 ? step : null;
        decimal? first = step is { } m ? Math.Ceiling(Math.Max(least ?? m, m) / m) * m : least;
        OrderStep = step is { } stepped ? (double)stepped : 1;
        OrderRuleText = §WORDS;
        if (_editing is null && (double.IsNaN(§QTY) || §QTY == 0 || §QTY == _givenQuantity))
        {
            _givenQuantity = first is { } given ? (double)given : double.NaN;
            §QTY = _givenQuantity;
        }
    }

""";
}
