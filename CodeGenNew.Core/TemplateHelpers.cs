using System.Data;
using System.Globalization;
using System.Text.RegularExpressions;

namespace CodeGenNew.Core;

/// <summary> Small text helpers templates import with <c>using static</c>, so a template calls them without declaring its own copy. </summary>
public static partial class TemplateHelpers
{
    public static string LowerFirst(string s) => s.Length == 0 ? s : char.ToLowerInvariant(s[0]) + s[1..];

    private static readonly HashSet<string> CSharpKeywords = new(StringComparer.Ordinal)
    {
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class", "const", "continue", "decimal", "default", "delegate", "do", "double", "else", "enum",
        "event", "explicit", "extern", "false", "finally", "fixed", "float", "for", "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock", "long", "namespace",
        "new", "null", "object", "operator", "out", "override", "params", "private", "protected", "public", "readonly", "ref", "return", "sbyte", "sealed", "short", "sizeof", "stackalloc",
        "static", "string", "struct", "switch", "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort", "using", "virtual", "void", "volatile", "while"
    };

    /// <summary> A name as a C# parameter or variable: a reserved word such as <c>class</c> gets the <c>@</c> prefix, so a column called Class still gives valid code. </summary>
    public static string CSharpIdentifier(string name) => CSharpKeywords.Contains(name) ? "@" + name : name;

    public static string UpperFirst(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    /// <summary> A table's name without the E_ or SY_ prefix some databases put on it. </summary>
    public static string BaseName(string table) => SystemPrefix().Replace(EntityPrefix().Replace(table, ""), "");

    public static bool IsText(ColumnModel c) => c.IsStringColumn;

    public static bool IsNumber(ColumnModel c) => c.IsIntegerColumn || c.IsNumericColumn || c.IsMoneyColumn;

    public static bool IsDate(ColumnModel c) => c.IsLocalDateColumn;

    public static bool IsGuid(ColumnModel c) => c.IsGuidColumn;

    public static bool IsBit(ColumnModel c) => c.IsBooleanColumn;

    /// <summary> A time of day with no date. </summary>
    public static bool IsTime(ColumnModel c) => c.IsTimeColumn;

    /// <summary> A person may leave the column blank on a new row, and the database numbers it. The Python and Rust APIs insert what they are sent, so there it stays required. </summary>
    public static bool NumberedByDatabase(ColumnModel c, ProjectSettings project) => c.IsSequenceNumbered
        && !project.Stacks.Any(s => s.EqualsIgnoreCase("Python") || s.EqualsIgnoreCase("Rust"));

    public static bool IsEditableType(ColumnModel c) => IsDate(c) || IsTime(c) || IsNumber(c) || IsGuid(c) || IsBit(c) || IsText(c);

    /// <summary> A decimal, float or real column that is not money. </summary>
    public static bool IsPlainDecimal(ColumnModel c) => !c.IsCurrencyColumn && c.IsNumericColumn;

    public static int Chars(ColumnModel c) => c.CharacterLength;

    public static bool IsMultiline(ColumnModel c) => IsText(c) && Chars(c) >= 100;

    /// <summary> A number in the shortest text that reads back to the same value ("R"), in the invariant culture. </summary>
    public static string Num(double value) => value.ToString("R", CultureInfo.InvariantCulture);

    /// <summary> The same for a single-precision value, which must not be widened to a double first (0.1f would read 0.10000000149011612). </summary>
    public static string Num(float value) => value.ToString("R", CultureInfo.InvariantCulture);

    /// <summary> A number with up to eight decimals and no exponent, in the invariant culture. </summary>
    public static string Inv(double value) => value.ToString("0.########", CultureInfo.InvariantCulture);
    [GeneratedRegex("^SY_")]
    private static partial Regex SystemPrefix();
    [GeneratedRegex("^E_")]
    private static partial Regex EntityPrefix();
}
