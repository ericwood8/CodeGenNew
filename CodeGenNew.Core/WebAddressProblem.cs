namespace CodeGenNew.Core;

/// <summary> The generated validators' words for a web address that is not one: what is wrong with it (backslashes, spaces, no scheme, one slash), so a person can fix it instead of reading "is not a URL". </summary>
public static class WebAddressProblem
{
    /// <summary> A static method <c>UrlProblem</c> for a validator class: the rest of the sentence that starts with the column's caption. </summary>
    public static readonly string[] CSharp =
    [
        "    private static string UrlProblem(string value)",
        "    {",
        "        if (value.Contains('\\\\'))",
        "            return \"uses backslashes (\\\\); a web address uses forward slashes (/).\";",
        "        if (value.Any(char.IsWhiteSpace))",
        "            return \"must not contain spaces; write a space as %20.\";",
        "        int colon = value.IndexOf(':');",
        "        if (colon < 0)",
        "            return \"must start with http:// or https://, for example https://example.com/image.jpg.\";",
        "        string scheme = value[..colon];",
        "        if (!scheme.Equals(\"http\", StringComparison.OrdinalIgnoreCase) && !scheme.Equals(\"https\", StringComparison.OrdinalIgnoreCase))",
        "            return \"must start with http:// or https://, but it starts with \\\"\" + scheme + \":\\\".\";",
        "        if (!value[(colon + 1)..].StartsWith(\"//\", StringComparison.Ordinal))",
        "            return \"needs two forward slashes after the colon, as in https://example.com.\";",
        "        return \"is not a complete web address, for example https://example.com/image.jpg.\";",
        "    }",
    ];
}
