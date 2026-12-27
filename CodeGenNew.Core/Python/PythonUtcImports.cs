using System.Text.RegularExpressions;

namespace CodeGenNew.Core;

/// <summary> Generated Python that stamps a UTC date (<see cref="StampTime.Python"/>) imports the names it needs. One pass over the finished text, so no writer has to track them. </summary>
public static partial class PythonUtcImports
{
    private const string Use = "datetime.now(timezone.utc)";
    private const string FileMark = "@@@FILE ";

    public static string Add(string text) =>
        text.Contains(Use, StringComparison.Ordinal) ? string.Join(FileMark, text.Split(FileMark).Select(AddToFile)) : text;

    private static string AddToFile(string file)
    {
        if (!file.Contains(Use, StringComparison.Ordinal))
            return file;

        var import = DatetimeImport().Match(file);
        if (import.Success)
        {
            var names = import.Groups["names"].Value.Split(',', StringSplitOptions.TrimEntries).Union(["datetime", "timezone"]).Order(StringComparer.Ordinal);
            var group = import.Groups["names"];
            return file[..group.Index] + string.Join(", ", names) + file[(group.Index + group.Length)..];
        }

        var first = AnyImport().Match(file);
        string newLine = file.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        return first.Success ? file.Insert(first.Index, "from datetime import datetime, timezone" + newLine) : file;
    }

    [GeneratedRegex(@"^from datetime import (?<names>[^\r\n]+)", RegexOptions.Multiline)]
    private static partial Regex DatetimeImport();

    [GeneratedRegex(@"^(from|import) ", RegexOptions.Multiline)]
    private static partial Regex AnyImport();
}
