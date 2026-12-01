using CodeGenNew.Core.Api;
using CodeGenNew.Core.Naming;

namespace CodeGenNew.Core.Trees;

/// <summary> The tree view of a table in <c>TreeTables</c>: a <c>Tree view</c> button on the list page opens the rows as an indented list that opens and closes by branch, and <c>Add child</c> on a row
/// opens the ordinary new-row form with that row as the parent. A row at the deepest level the project allows has no <c>Add child</c>. The words are here so every front end agrees. </summary>
public static class TreeScreens
{
    public const string OpenCaption = "Tree view";
    public const string AddChildCaption = "Add child";
    public const string ExpandAllCaption = "Expand all";
    public const string CollapseAllCaption = "Collapse all";
    public const string CloseCaption = "Close";
    public const string ExpandLabel = "Expand";
    public const string CollapseLabel = "Collapse";
    public const string Empty = "Nothing to show.";
    public const string LoadFailed = "Failed to load the tree.";

    /// <summary> The pixels a level is indented by. </summary>
    public const int Indent = 24;

    /// <summary> The tree of the table, or null. A page without a list (a single-row table) or without Add New (a log) does not ask. </summary>
    public static TreeShape? For(TableModel table, ProjectSettings project) => TableShapes.For(table, project).Tree;

    public static string Title(string noun) => noun + " tree";

    private static string Quoted(string text) => text.Replace("'", "\\'");

    // React

    public static string ReactImport(string componentsFolder) => $"import {{ TreeDialog }} from '../{componentsFolder}/TreeDialog';";

    public static string ReactState => "  const [treeOpen, setTreeOpen] = useState(false); // the tree view (TreeTables)";

    /// <summary> Placed after <c>add</c>, which it starts from. </summary>
    public static IReadOnlyList<string> ReactHandlers(TreeShape tree) =>
    [
        "  const addChild = (parent: number) => {",
        "    setTreeOpen(false);",
        "    add();",
        $"    setSelectedRow((current) => (current ? {{ ...current, {JsonNames.Camel(tree.Parent.Name)}: parent }} : current));",
        "  };",
        "",
    ];

    public static string ReactButton => $"      <button type=\"button\" onClick={{() => setTreeOpen(true)}}>{OpenCaption}</button>";

    public static string ReactDialog(TreeShape tree, string noun, string apiVar, bool gated) =>
        $"      {{treeOpen ? <TreeDialog title=\"{Title(noun)}\" load={{{apiVar}.getTree}} maxDepth={{{tree.MaxDepth}}} onAddChild={{{(gated ? "canWrite ? addChild : undefined" : "addChild")}}} onClose={{() => setTreeOpen(false)}} /> : null}}";

    // Angular

    public static string AngularImport => "import { TreeDialogComponent } from '../tree-dialog';";

    public static string AngularButton => $"    <button type=\"button\" (click)=\"treeOpen = true\" class=\"btn\">{OpenCaption}</button>";

    public static string AngularDialog(TreeShape tree, string noun, bool gated) =>
        $"    <app-tree-dialog *ngIf=\"treeOpen\" title=\"{Title(noun)}\" [load]=\"treeLoad\" [maxDepth]=\"{tree.MaxDepth}\" [canAdd]=\"{(gated ? "canWrite" : "true")}\" (addChild)=\"addChildOf($event)\" (closed)=\"treeOpen = false\"></app-tree-dialog>";

    public static IReadOnlyList<string> AngularMembers(TreeShape tree, string serviceMember) =>
    [
        "  treeOpen = false; // the tree view (TreeTables)",
        $"  readonly treeLoad = () => this.{serviceMember}.getTree();",
        "",
        "  addChildOf(parent: number): void {",
        "    this.treeOpen = false;",
        "    this.add();",
        $"    this.selectedRow = {{ ...this.selectedRow!, {JsonNames.Camel(tree.Parent.Name)}: parent }};",
        "  }",
        "",
    ];

    // Blazor

    public static string BlazorButton => $"<button type=\"button\" @onclick=\"() => treeOpen = true\">{OpenCaption}</button>";

    public static IReadOnlyList<string> BlazorDialog(TreeShape tree, string noun, bool gated) =>
    [
        "@if (treeOpen)",
        "{",
        $"    <TreeDialog Title=\"{Quoted(Title(noun))}\" Load=\"LoadTreeAsync\" MaxDepth=\"{tree.MaxDepth}\" CanAdd=\"{(gated ? "CanWrite" : "true")}\" OnAddChild=\"AddChildAsync\" OnClose=\"() => treeOpen = false\" />",
        "}",
    ];

    /// <summary> <paramref name="addIsAsync"/>: the page's <c>Add</c> answers a task (a page with child grids). </summary>
    public static IReadOnlyList<string> BlazorMembers(TreeShape tree, string client, bool addIsAsync) =>
    [
        "    private bool treeOpen; // the tree view (TreeTables)",
        "",
        $"    private async Task<List<TreeDialog.Node>> LoadTreeAsync() => (await {client}.GetTreeAsync()).Select(n => new TreeDialog.Node(n.Id, n.Depth, n.HasChildren, n.Text)).ToList();",
        "",
        addIsAsync ? "    private async Task AddChildAsync(long parent)" : "    private Task AddChildAsync(long parent)",
        "    {",
        "        treeOpen = false;",
        addIsAsync ? "        await Add();" : "        Add();",
        $"        row!.{tree.Parent.CSharpName()} = ({tree.Parent.CSharpBase()})parent;",
        .. addIsAsync ? Array.Empty<string>() : ["        return Task.CompletedTask;"],
        "    }",
        "",
    ];
}
