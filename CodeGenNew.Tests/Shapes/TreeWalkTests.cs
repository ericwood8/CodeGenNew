using CodeGenNew.Core.Trees;

namespace CodeGenNew.Tests.Shapes;

/// <summary> The walk that refuses a save under the row's own descendants, with and without a depth limit. </summary>
[TestClass]
public class TreeWalkTests
{
    [TestMethod]
    public void A_tree_with_a_depth_limit_checks_how_deep_the_row_would_be()
    {
        string walk = TreeCSharp.CheckWalk("\"own\"", "\"under\"", "\"deep\"", 4);
        Expect.Contains(walk, "if (MaxDepth > 0)");
        Expect.Contains(walk, "return \"deep\";");
        Expect.Contains(walk, "return null;");
    }

    [TestMethod]
    public void A_tree_with_no_limit_has_no_depth_check_the_compiler_would_call_unreachable()
    {
        string walk = TreeCSharp.CheckWalk("\"own\"", "\"under\"", "\"deep\"", 0);
        Expect.DoesNotContain(walk, "MaxDepth");
        Expect.DoesNotContain(walk, "\"deep\"");
        Expect.Contains(walk, "return \"under\";");
        Expect.Contains(walk, "return null;");
    }
}
