using System.Text;
using CodeGenNew.Core.Api;
using CodeGenNew.Core.Settings;

namespace CodeGenNew.Core.Trees;

/// <summary> <c>TreeTables</c> in the desktop apps. WinUI3 writes to the database itself, so its repository carries the checks the API makes (no loop, the deepest level, no delete of a row with children) and
/// reads the tree; both desktop apps open the tree view from a button of the list page and start a new row under the picked one. </summary>
public static class TreeDesktop
{
    /// <summary> The repository methods of a tree table: <c>TreeProblemAsync</c>, <c>HasChildrenAsync</c> and <c>GetTreeAsync</c>. </summary>
    public static IReadOnlyList<string[]> RepoMethods(TreeShape tree, string context)
    {
        string entity = tree.Table.TableName, key = tree.Key.CSharpName(), keyType = tree.Key.CSharpBase(), parent = tree.Parent.CSharpName();
        var (textSelect, textValue) = TreeCSharp.Text(tree);
        string Fill(string text) => TemplateText.Fill(text, ("§TEXTSELECT", textSelect), ("§TEXTVALUE", textValue), ("§PT", tree.Parent.CSharpBase()), ("§P", parent),
            ("§KT", keyType), ("§K", key), ("§T", entity));
        static string Quote(string words) => "\"" + words.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        string problem = "    /// <summary> TreeTables: why the row cannot be saved under its parent (a loop, or deeper than the limit), or null. </summary>\n"
            + $"    public async Task<string?> TreeProblemAsync({entity} row)\n    {{\n{(tree.MaxDepth > 0 ? $"        const int MaxDepth = {tree.MaxDepth};\n" : "")}        var context = {context};\n"
            + Fill(TreeCSharp.CheckWalk(Quote(RowShapeWords.OwnParent), Quote(RowShapeWords.UnderItself), Quote(RowShapeWords.TooDeep(tree.MaxDepth)), tree.MaxDepth)).TrimEnd() + "\n    }";
        string children = "    /// <summary> A row with children is not deleted: they would be orphaned or refused by the foreign key. </summary>\n"
            + $"    public Task<bool> HasChildrenAsync({keyType} id) => {context}.Set<{entity}>().AsNoTracking().AnyAsync(x => x.{parent} == id);";
        string read = "    /// <summary> Every row depth first (children after their parent, by name) with its level, for the tree view. </summary>\n"
            + $"    public async Task<List<(long Id, int Depth, bool HasChildren, string Text)>> GetTreeAsync()\n    {{\n        var context = {context};\n        var result = new List<(long Id, int Depth, bool HasChildren, string Text)>();\n"
            + Fill(TreeCSharp.DepthFirst("result.Add((id, depth, children.Count > 0, text));")).TrimEnd() + "\n        return result;\n    }";
        return [problem.Split('\n'), children.Split('\n'), read.Split('\n')];
    }

    /// <summary> The lines a WinUI3 dialog runs before it saves a row of the table. </summary>
    public static string CheckLines(ProjectSettings project, TableModel table) =>
        TableShapes.For(table, project).Tree is null ? "" :
            "        if (await _repo.TreeProblemAsync(entity) is { } treeProblem)\n        {\n            if (_editing is not null)\n                await _context.Entry(entity).ReloadAsync();   // the refused values are not kept in the tracked row\n"
            + "            ErrorMessage = treeProblem;\n            return false;\n        }\n";

    /// <summary> The lines a desktop list view model runs before it deletes a row of a WinUI3 tree. </summary>
    public static string DeleteLines(ProjectSettings project, TableModel table) =>
        TableShapes.For(table, project).Tree is null ? "" :
            $"        if (await _repo.HasChildrenAsync(id))\n        {{\n            ErrorMessage = \"{RowShapeWords.HasChildren}\";\n            return;\n        }}\n";

    /// <summary> The tree view dialog of both desktop apps: the rows depth first, indented, a branch closing and opening, and <c>Add child</c> (which closes the dialog and leaves the row in <c>AddUnder</c>). </summary>
    public static string DialogClass(string viewNamespace) => TemplateText.Fill(DialogText, ("§NS", viewNamespace), ("§EXPANDALL", TreeScreens.ExpandAllCaption), ("§COLLAPSEALL", TreeScreens.CollapseAllCaption),
        ("§EXPAND", TreeScreens.ExpandLabel), ("§COLLAPSE", TreeScreens.CollapseLabel), ("§ADD", TreeScreens.AddChildCaption), ("§CLOSE", TreeScreens.CloseCaption), ("§EMPTY", TreeScreens.Empty),
        ("§INDENT", TreeScreens.Indent.ToString()));

    private const string DialogText = """
        using Microsoft.UI.Xaml;
        using Microsoft.UI.Xaml.Automation;
        using Microsoft.UI.Xaml.Controls;

        namespace §NS;

        /// <summary> The tree view of a table in TreeTables. </summary>
        public sealed class TreeViewDialog : ContentDialog
        {
            private readonly IReadOnlyList<(long Id, int Depth, bool HasChildren, string Text)> _rows;
            private readonly HashSet<long> _closed = [];
            private readonly StackPanel _list = new() { Spacing = 2 };
            private readonly int _maxDepth;
            private readonly bool _canAdd;

            /// <summary> The row whose Add child was pressed, or null. </summary>
            public long? AddUnder { get; private set; }

            public TreeViewDialog(string title, IReadOnlyList<(long Id, int Depth, bool HasChildren, string Text)> rows, int maxDepth, bool canAdd)
            {
                _rows = rows;
                _maxDepth = maxDepth;
                _canAdd = canAdd;
                Title = title;
                CloseButtonText = "§CLOSE";
                var expand = new Button { Content = "§EXPANDALL" };
                expand.Click += (_, _) => { _closed.Clear(); Show(); };
                var collapse = new Button { Content = "§COLLAPSEALL" };
                collapse.Click += (_, _) => { _closed.UnionWith(_rows.Where(r => r.HasChildren).Select(r => r.Id)); Show(); };
                var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
                bar.Children.Add(expand);
                bar.Children.Add(collapse);
                var content = new StackPanel { Spacing = 8, MinWidth = 420 };
                content.Children.Add(bar);
                content.Children.Add(new ScrollViewer { Content = _list, MaxHeight = 420, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto });
                Content = content;
                Show();
            }

            // the rows are depth first, so the branch of a closed row is every later row that is deeper than it
            private void Show()
            {
                _list.Children.Clear();
                int hiddenBelow = int.MaxValue;
                foreach (var row in _rows)
                {
                    if (row.Depth > hiddenBelow)
                        continue;
                    hiddenBelow = _closed.Contains(row.Id) ? row.Depth : int.MaxValue;
                    _list.Children.Add(Line(row));
                }
                if (_rows.Count == 0)
                    _list.Children.Add(new TextBlock { Text = "§EMPTY" });
            }

            private StackPanel Line((long Id, int Depth, bool HasChildren, string Text) row)
            {
                var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness((row.Depth - 1) * §INDENT, 0, 0, 0) };
                if (row.HasChildren)
                {
                    bool closed = _closed.Contains(row.Id);
                    var toggle = new Button { Content = closed ? "+" : "-", Width = 32 };
                    AutomationProperties.SetName(toggle, (closed ? "§EXPAND " : "§COLLAPSE ") + row.Text);
                    toggle.Click += (_, _) =>
                    {
                        if (!_closed.Remove(row.Id))
                            _closed.Add(row.Id);
                        Show();
                    };
                    line.Children.Add(toggle);
                }
                else
                    line.Children.Add(new Border { Width = 32 });
                line.Children.Add(new TextBlock { Text = row.Text, VerticalAlignment = VerticalAlignment.Center });
                if (_canAdd && (_maxDepth == 0 || row.Depth < _maxDepth))
                {
                    var add = new Button { Content = "§ADD" };
                    AutomationProperties.SetName(add, "§ADD of " + row.Text);
                    add.Click += (_, _) => { AddUnder = row.Id; Hide(); };
                    line.Children.Add(add);
                }
                return line;
            }
        }
        """;

    /// <summary> Whether a desktop screen can start a new row under a picked one: the parent column is a drop-down of the table itself. </summary>
    public static bool CanStart(TableModel table, ProjectSettings project) =>
        TableShapes.For(table, project).Tree is { } tree && table.ForeignKeys.Any(f => f.ReferencingColumns.Count == 1 && f.ReferencingColumns[0].EqualsIgnoreCase(tree.Parent.Name));

    /// <summary> The button of the bar above the grid. </summary>
    public static string Button(string visibility) =>
        $"                <Button Content=\"{TreeScreens.OpenCaption}\" Background=\"{{ThemeResource SystemControlBackgroundBaseLowBrush}}\" Click=\"OnTreeViewClick\" />\n";

    /// <summary> The click of the button: the tree view, then the new-row dialog under the row whose <c>Add child</c> was pressed. </summary>
    public static string Handler(TreeShape tree, string noun, string readRows, string newDialog, string canAdd) =>
        "    // TreeTables: the rows as a tree; Add child opens the new-row dialog under the picked row\n"
        + "    private async void OnTreeViewClick(object sender, RoutedEventArgs e)\n    {\n"
        + $"        var view = new TreeViewDialog(\"{TreeScreens.Title(noun)}\", {readRows}, {tree.MaxDepth}, {canAdd}) {{ XamlRoot = XamlRoot }};\n"
        + "        await view.ShowAsync();\n        if (view.AddUnder is not { } parent)\n            return;\n"
        + $"        var dialog = {newDialog};\n        dialog.ViewModel.StartParent = ({tree.Parent.CSharpBase()})parent;\n"
        + "        await dialog.ShowAndWaitAsync();\n        await ViewModel.LoadAsync();\n    }\n\n";

    /// <summary> The member of the detail view model that <see cref="Handler"/> sets. </summary>
    public static string Member(ProjectSettings project, TableModel table) =>
        TableShapes.For(table, project).Tree is { } tree
            ? $"    /// <summary> The parent a new row starts under (Add child of the tree view). </summary>\n    public {tree.Parent.CSharpBase()}? StartParent {{ get; set; }}\n\n"
            : "";

    /// <summary> The end of loading the drop-downs: a new row started from the tree view takes its parent. <paramref name="aheadText"/> is the statement that fills a type-ahead box's text, or empty. </summary>
    public static string LoadedLines(ProjectSettings project, TableModel table, string aheadText) =>
        TableShapes.For(table, project).Tree is { } tree
            ? $"        if (_editing is null && StartParent is {{ }} start)\n        {{\n            {tree.Parent.CSharpName()} = start;\n{aheadText}        }}\n"
            : "";
}
