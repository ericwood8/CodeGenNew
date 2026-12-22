namespace CodeGenNew.Core.Trees;

/// <summary> The C# walks of a tree that the ASP.NET API and the desktop app both run through the context, with the tokens <c>§T</c> (entity), <c>§K</c> and <c>§KT</c> (key and its type), <c>§P</c> and <c>§PT</c>
/// (parent and its type), <c>§TEXTSELECT</c> and <c>§TEXTVALUE</c> (the name column), left for the caller to fill; <c>context</c> and <c>row</c> are in scope and <c>MaxDepth</c> is the deepest level (0: no limit). </summary>
public static class TreeCSharp
{
    /// <summary> The body of a method that returns what refuses a save under the row's parent (each argument is the expression returned), or null. </summary>
    public static string CheckWalk(string ownParent, string underItself, string tooDeep, int maxDepth) => WithoutDepthLimit(maxDepth, TemplateText.Fill("""
                if (row.§P is not { } start)
                    return null;
                if (start == row.§K)
                    return §REFUSE_OWN;
                var set = context.Set<§T>().AsNoTracking();
                int depth = 1;
                var seen = new HashSet<§KT> { row.§K };
                §PT? up = start;
                while (up is { } id)
                {
                    if (!seen.Add(id))
                        return §REFUSE_UNDER;
                    depth++;
                    up = await set.Where(x => x.§K == id).Select(x => x.§P).FirstOrDefaultAsync();
                }
                if (MaxDepth > 0)
                {
                    int below = 0;
                    var level = new List<§KT> { row.§K };
                    while (depth + below <= MaxDepth)
                    {
                        var ids = level;
                        level = await set.Where(x => x.§P != null && ids.Contains(x.§P.Value)).Select(x => x.§K).ToListAsync();
                        if (level.Count == 0)
                            break;
                        below++;
                    }
                    if (depth + below > MaxDepth)
                        return §REFUSE_DEEP;
                }
                return null;
        """, ("§REFUSE_OWN", ownParent), ("§REFUSE_UNDER", underItself), ("§REFUSE_DEEP", tooDeep)));

    // a tree with no depth limit has MaxDepth 0, so the compiler sees the depth check as code that never runs: it is left out
    private static string WithoutDepthLimit(int maxDepth, string walk)
    {
        if (maxDepth > 0)
            return walk;
        int start = walk.IndexOf("if (MaxDepth > 0)", StringComparison.Ordinal);
        int end = start < 0 ? -1 : walk.IndexOf("return null;", start, StringComparison.Ordinal);
        if (start < 0 || end < 0)
            return walk;
        start = walk.LastIndexOf('\n', start) + 1;
        end = walk.LastIndexOf('\n', end) + 1;
        return walk[..start] + walk[end..];
    }

    /// <summary> The statements that fill <c>result</c> with every row depth first, children after their parent and by name; <paramref name="add"/> adds one row from <c>id</c>, <c>parent</c>, <c>depth</c>,
    /// <c>children</c> and <c>text</c>. </summary>
    public static string DepthFirst(string add) => TemplateText.Fill("""
                var rows = await context.Set<§T>().AsNoTracking().Select(x => new { Id = x.§K, Parent = x.§P§TEXTSELECT }).ToListAsync();
                var known = rows.Select(r => (long)r.Id).ToHashSet();
                var byParent = rows.Where(r => r.Parent is { } p && known.Contains(p)).ToLookup(r => (long)r.Parent!.Value);
                var visited = new HashSet<long>();
                void Walk(long id, long? parent, int depth, string text)
                {
                    if (!visited.Add(id))
                        return;
                    var children = byParent[id].OrderBy(r => §TEXTVALUE, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.Id).ToList();
                    §ADD
                    foreach (var r in children)
                        Walk(r.Id, id, depth + 1, §TEXTVALUE);
                }
                foreach (var r in rows.Where(r => r.Parent is null).OrderBy(r => §TEXTVALUE, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.Id))
                    Walk(r.Id, null, 1, §TEXTVALUE);
        """, ("§ADD", add));

    /// <summary> The tokens of a tree's name column. </summary>
    public static (string Select, string Value) Text(Api.TreeShape tree) =>
        (tree.Text is null ? "" : $", Text = x.{tree.Text.CSharpName()}",
         tree.Text is null ? "r.Id.ToString()" : tree.Text.IsNullable ? "r.Text ?? \"\"" : "r.Text");
}
