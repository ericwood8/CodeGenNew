using System.Text;
using System.Text.RegularExpressions;

namespace CodeGenNew.Core;

/// <summary>
/// <c>ApiTestFramework=xUnit</c>: rewrites what the API and CS test templates write (MSTest) into xUnit v3, so each template has one form of its tests.
/// An assert that carries a message keeps it: xUnit's equality asserts take none, so those become <c>Assert.True</c> or a call of the
/// <c>Expect</c> helper the test project gets.
/// </summary>
public static partial class XunitTestCode
{
    public const string SettingValue = "xUnit";

    private const string MsTestUsing = "using Microsoft.VisualStudio.TestTools.UnitTesting;";
    private const string MsTestPackage = "<PackageReference Include=\"MSTest\"";

    /// <summary> The templates whose test files this applies to; the Blazor, desktop, Python and Rust tests keep their own framework. </summary>
    public static bool AppliesTo(string templatePath, ProjectSettings? project)
    {
        if (project is null || !project.UsesXunit)
            return false;
        string name = Path.GetFileName(templatePath);
        return name.StartsWith("API_", StringComparison.OrdinalIgnoreCase) || name.StartsWith("CS_", StringComparison.OrdinalIgnoreCase);
    }

    public static string Convert(string text)
    {
        if (!text.Contains("[TestClass]") && !text.Contains(MsTestPackage) && !text.Contains(MsTestUsing))
            return text;

        string newLine = text.Contains("\r\n") ? "\r\n" : "\n";
        string result = text.Replace("\r\n", "\n");
        result = Project(result);
        result = Fixture(result);
        result = Attributes(result);
        result = Asserts(result).Replace("AssertInconclusiveException", "Xunit.Sdk.SkipException");
        result = GlobalUsings(result);
        return result.Replace("\n", newLine);
    }

    private static string Project(string text)
    {
        if (!text.Contains(MsTestPackage))
            return text;
        text = MsTestReference().Replace(text,
            "    <PackageReference Include=\"xunit.v3.mtp-off\" Version=\"4.0.4\" />\n"
            + "    <PackageReference Include=\"xunit.runner.visualstudio\" Version=\"4.0.2\" />\n"
            + "    <PackageReference Include=\"Microsoft.NET.Test.Sdk\" Version=\"18.13.0\" />\n");
        // xUnit v3 test projects are programs (mtp-off keeps dotnet test on VSTest, as for MSTest); xUnit1051 asks every awaited call for the test's cancellation token
        return text.Replace("    <IsPackable>false</IsPackable>\n",
            "    <IsPackable>false</IsPackable>\n    <OutputType>Exe</OutputType>\n    <NoWarn>$(NoWarn);xUnit1051</NoWarn>\n");
    }

    private static string GlobalUsings(string text)
    {
        text = text.Replace("global " + MsTestUsing, "global using Xunit;\n\n" + Helper).Replace(MsTestUsing, "using Xunit;");
        return text;
    }

    // one database is shared by every test, so the classes run one after another, as they do under MSTest
    private const string Helper = """
        // the tests share one database, so they run one after another
        [assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.None)]

        /// <summary> Equality with a message: what differed is shown under it. </summary>
        internal static class Expect
        {
            public static void Equal<T>(T expected, T actual, string message) =>
                Assert.True(EqualityComparer<T>.Default.Equals(expected, actual), $"{message}\nExpected: {expected}\nActual: {actual}");

            public static void NotEqual<T>(T notExpected, T actual, string message) =>
                Assert.True(!EqualityComparer<T>.Default.Equals(notExpected, actual), $"{message}\nNot expected: {actual}");

            public static void SameItems<T>(IEnumerable<T>? expected, IEnumerable<T>? actual, string message) =>
                Assert.True(expected is null ? actual is null : actual is not null && expected.SequenceEqual(actual), message);
        }

        """;

    // MSTest's assembly setup becomes an assembly fixture that calls the same static methods
    private static string Fixture(string text)
    {
        var setup = AssemblySetup().Match(text);
        if (!setup.Success)
            return text;
        string returns = setup.Groups["returns"].Value;
        int declared = text.LastIndexOf("public static class ", setup.Index, StringComparison.Ordinal);
        string fixture = text[(declared + "public static class ".Length)..].Split('\n')[0].Trim();
        var space = Namespace().Matches(text[..declared]).LastOrDefault();
        if (space is null)
            return text;
        string lifetime = fixture + "Lifetime";

        text = AssemblySetup().Replace(text, "${indent}public static ${returns} ${name}()");
        text = AssemblyCleanup().Replace(text, "");
        string start = returns == "void" ? $"{fixture}.Start();" : $"await {fixture}.Start();";
        string method = returns == "void"
            ? $"    public ValueTask InitializeAsync()\n    {{\n        {start}\n        return ValueTask.CompletedTask;\n    }}\n"
            : $"    public async ValueTask InitializeAsync() => {start}\n";
        string type = $"\n/// <summary> Runs <see cref=\"{fixture}\"/> once around the whole run. </summary>\npublic sealed class {lifetime} : IAsyncLifetime\n{{\n{method}\n"
            + $"    public ValueTask DisposeAsync()\n    {{\n        {fixture}.Stop();\n        return ValueTask.CompletedTask;\n    }}\n}}\n";

        // the class goes at the end of its own file, the assembly attribute before the file's namespace
        int end = text.IndexOf("\n@@@FILE ", space.Index, StringComparison.Ordinal);
        text = end < 0 ? text.TrimEnd('\n') + "\n" + type : text.Insert(end, type);
        return text.Insert(space.Index, $"[assembly: Xunit.AssemblyFixture(typeof({space.Groups[1].Value}.{lifetime}))]\n\n");
    }

    private static string Attributes(string text)
    {
        text = TestClassLine().Replace(text, "");
        return TestAttributes().Replace(text, block =>
        {
            string lines = block.Value;
            if (!lines.Contains("[TestMethod]"))
                return lines;
            return lines.Contains("[DataRow(")
                ? lines.Replace("[TestMethod]", "[Theory]").Replace("[DataRow(", "[InlineData(")
                : lines.Replace("[TestMethod]", "[Fact]");
        });
    }

    private static string Asserts(string text)
    {
        var output = new StringBuilder();
        int done = 0;
        foreach (Match call in AssertCall().Matches(text))
        {
            if (call.Index < done)
                continue;   // inside the arguments of a call already rewritten
            int open = call.Index + call.Length - 1;
            var (arguments, close) = Arguments(text, open);
            if (close < 0)
                continue;
            var rewritten = arguments.Select(Asserts).ToList();
            string? replacement = Rewrite(call.Groups["type"].Value, call.Groups["method"].Value, call.Groups["generic"].Value, rewritten);
            if (replacement is null)
                continue;
            output.Append(text, done, call.Index - done).Append(replacement);
            done = close + 1;
        }
        return output.Append(text, done, text.Length - done).ToString();
    }

    private static string? Rewrite(string type, string method, string generic, List<string> a)
    {
        string? message = null;
        string Call(string name, params string[] values) => $"{name}{generic}({string.Join(", ", values)})";
        bool Takes(int count)
        {
            if (a.Count > count)
                message = a[count];
            return a.Count == count || a.Count == count + 1;
        }
        string True(string condition) => Call("Assert.True", condition, message!);
        string Grouped(string value) => Simple().IsMatch(value) ? value : "(" + value + ")";

        switch (type + "." + method)
        {
            // a third argument that is a number is how far apart two numbers may be
            case "Assert.AreEqual" when a.Count is 3 or 4 && char.IsAsciiDigit(a[2][0]):
                if (a.Count == 3)
                    return Call("Assert.Equal", a[0], a[1], a[2]);
                message = a[3];
                return True("Math.Abs(" + Grouped(a[0]) + " - " + Grouped(a[1]) + ") <= " + a[2]);
            case "Assert.AreEqual" when Takes(2):
                if (message is not null)
                    return Call("Expect.Equal", a[0], a[1], message);
                return a[0] switch
                {
                    "null" => Call("Assert.Null", a[1]),
                    "true" => Call("Assert.True", a[1]),
                    "false" => Call("Assert.False", a[1]),
                    _ => Call("Assert.Equal", a[0], a[1])
                };
            case "Assert.AreNotEqual" when Takes(2):
                return message is null ? Call("Assert.NotEqual", a[0], a[1]) : Call("Expect.NotEqual", a[0], a[1], message);
            case "Assert.IsTrue" when Takes(1):
                return message is null ? Call("Assert.True", a[0]) : True(a[0]);
            case "Assert.IsFalse" when Takes(1):
                return message is null ? Call("Assert.False", a[0]) : Call("Assert.False", a[0], message);
            case "Assert.IsNull" when Takes(1):
                return message is null ? Call("Assert.Null", a[0]) : True(Grouped(a[0]) + " is null");
            case "Assert.IsNotNull" when Takes(1):
                return message is null ? Call("Assert.NotNull", a[0]) : True(Grouped(a[0]) + " is not null");
            case "Assert.Inconclusive":
                return Call("Assert.Skip", a.ToArray());
            case "Assert.HasCount" when Takes(2):
                if (message is null && a[0] == "1")
                    return Call("Assert.Single", a[1]);
                return message is null ? Call("Assert.Equal", a[0], Grouped(a[1]) + ".Cast<object>().Count()") : Call("Expect.Equal", a[0], Grouped(a[1]) + ".Cast<object>().Count()", message);
            case "Assert.IsEmpty" when Takes(1):
                return message is null ? Call("Assert.Empty", a[0]) : True("!" + Grouped(a[0]) + ".Cast<object>().Any()");
            case "Assert.Contains" when Takes(2):
                return message is null ? Call("Assert.Contains", a[0], a[1]) : True(Grouped(a[1]) + ".Contains(" + a[0] + ")");
            case "Assert.DoesNotContain" when Takes(2):
                return message is null ? Call("Assert.DoesNotContain", a[0], a[1]) : True("!" + Grouped(a[1]) + ".Contains(" + a[0] + ")");
            case "Assert.EndsWith" when Takes(2):
                return message is null ? Call("Assert.EndsWith", a[0], a[1]) : True(Grouped(a[1]) + ".EndsWith(" + a[0] + ")");
            case "Assert.IsGreaterThan" when Takes(2):
                message ??= "\"expected more than the lower bound\"";
                return True(Grouped(a[1]) + " > " + Grouped(a[0]));
            case "Assert.IsGreaterThanOrEqualTo" when Takes(2):
                message ??= "\"expected at least the lower bound\"";
                return True(Grouped(a[1]) + " >= " + Grouped(a[0]));
            case "Assert.Throws":
                return Call("Assert.ThrowsAny", a.ToArray());
            case "Assert.ThrowsAsync":
                return Call("Assert.ThrowsAnyAsync", a.ToArray());
            case "Assert.ThrowsExactly":
                return Call("Assert.Throws", a.ToArray());
            case "Assert.ThrowsExactlyAsync":
                return Call("Assert.ThrowsAsync", a.ToArray());
            case "StringAssert.Contains" when Takes(2):
                return message is null ? Call("Assert.Contains", a[1], a[0]) : True(Grouped(a[0]) + ".Contains(" + a[1] + ")");
            case "StringAssert.StartsWith" when Takes(2):
                return message is null ? Call("Assert.StartsWith", a[1], a[0]) : True(Grouped(a[0]) + ".StartsWith(" + a[1] + ")");
            case "StringAssert.EndsWith" when Takes(2):
                return message is null ? Call("Assert.EndsWith", a[1], a[0]) : True(Grouped(a[0]) + ".EndsWith(" + a[1] + ")");
            case "CollectionAssert.AreEqual" when Takes(2):
                return message is null ? Call("Assert.Equal", a[0], a[1]) : Call("Expect.SameItems", a[0], a[1], message);
            case "CollectionAssert.AreEquivalent" when Takes(2):
                return Call("Assert.Equivalent", a[0], a[1], "strict: true");
            case "CollectionAssert.Contains" when Takes(2):
                return message is null ? Call("Assert.Contains", a[1], a[0]) : True(Grouped(a[0]) + ".Contains(" + a[1] + ")");
            case "CollectionAssert.DoesNotContain" when Takes(2):
                return message is null ? Call("Assert.DoesNotContain", a[1], a[0]) : True("!" + Grouped(a[0]) + ".Contains(" + a[1] + ")");
            default:
                return null;
        }
    }

    /// <summary> The arguments of the call whose opening parenthesis is at <paramref name="open"/>, and where its closing one is (-1 when there is none). </summary>
    private static (List<string> Arguments, int Close) Arguments(string text, int open)
    {
        var arguments = new List<string>();
        int depth = 0, start = open + 1;
        for (int i = open; i < text.Length; i++)
        {
            char c = text[i];
            if (c is '"' or '\'')
                i = EndOfLiteral(text, i);
            else if (c is '(' or '[' or '{')
                depth++;
            else if (c is ')' or ']' or '}')
            {
                if (--depth > 0)
                    continue;
                string last = text[start..i].Trim();
                if (last.Length > 0)
                    arguments.Add(last);
                return (arguments, i);
            }
            else if (c == ',' && depth == 1)
            {
                arguments.Add(text[start..i].Trim());
                start = i + 1;
            }
        }
        return (arguments, -1);
    }

    // the index of the closing quote of the string or character literal that starts at this quote
    private static int EndOfLiteral(string text, int quote)
    {
        char mark = text[quote];
        int count = 1;
        while (mark == '"' && quote + count < text.Length && text[quote + count] == '"')
            count++;
        if (count >= 3)   // a raw string ends at the same number of quotes
        {
            int closing = text.IndexOf(new string('"', count), quote + count, StringComparison.Ordinal);
            return closing < 0 ? text.Length - 1 : closing + count - 1;
        }

        int prefix = quote - 1;
        bool verbatim = false, interpolated = false;
        while (prefix >= 0 && text[prefix] is '@' or '$')
        {
            verbatim |= text[prefix] == '@';
            interpolated |= text[prefix] == '$';
            prefix--;
        }
        int hole = 0;
        for (int i = quote + 1; i < text.Length; i++)
        {
            char c = text[i];
            if (hole > 0)
            {
                if (c is '"' or '\'')
                    i = EndOfLiteral(text, i);
                else if (c == '{')
                    hole++;
                else if (c == '}')
                    hole--;
            }
            else if (c == '\\' && !verbatim)
                i++;
            else if (interpolated && c is '{' or '}' && i + 1 < text.Length && text[i + 1] == c)
                i++;
            else if (interpolated && c == '{')
                hole++;
            else if (c == mark)
            {
                if (verbatim && i + 1 < text.Length && text[i + 1] == '"')
                    i++;
                else
                    return i;
            }
        }
        return text.Length - 1;
    }

    [GeneratedRegex("""[ \t]*<PackageReference Include="MSTest"[^\n]*\n""")]
    private static partial Regex MsTestReference();

    [GeneratedRegex("""(?<indent>[ \t]*)\[AssemblyInitialize\]\n[ \t]*public static (?<returns>async Task|void) (?<name>\w+)\(TestContext \w+\)""")]
    private static partial Regex AssemblySetup();

    [GeneratedRegex("""[ \t]*\[AssemblyCleanup\]\n""")]
    private static partial Regex AssemblyCleanup();

    [GeneratedRegex("""^namespace ([\w.]+);""", RegexOptions.Multiline)]
    private static partial Regex Namespace();

    [GeneratedRegex("""^[ \t]*\[TestClass\]\n""", RegexOptions.Multiline)]
    private static partial Regex TestClassLine();

    // consecutive attribute lines, so that a DataRow before or after TestMethod is seen with it
    [GeneratedRegex("""(?:^[ \t]*\[(?:TestMethod|DataRow)\b[^\n]*\n)+""", RegexOptions.Multiline)]
    private static partial Regex TestAttributes();

    [GeneratedRegex("""(?<![\w.])(?<type>Assert|StringAssert|CollectionAssert)\.(?<method>\w+)(?<generic><[\w.?, <>\[\]]+>)?\(""")]
    private static partial Regex AssertCall();

    // a name, member access, call or index needs no parentheses before a member or operator; an awaited one does
    [GeneratedRegex("""^\w[\w.!?]*(\([^()]*\)|\[[^\[\]]*\])*[\w.!?]*$""")]
    private static partial Regex Simple();
}
