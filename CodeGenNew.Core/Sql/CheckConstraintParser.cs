using System.Globalization;
using System.Text.RegularExpressions;

namespace CodeGenNew.Core.Sql;

/// <summary> The limits a CHECK constraint puts on one numeric column: <c>CHECK (credit_limit &gt;= 0)</c> is a minimum of 0, <c>CHECK (rating BETWEEN 1 AND 5)</c> is 1 to 5.
/// A strict bound (<c>&gt; 0</c>) is kept as strict: a whole-number column turns it into the next whole number, a decimal box treats it as inclusive (the database still refuses the edge). </summary>
public sealed record CheckRange(double? Min, bool MinStrict, double? Max, bool MaxStrict)
{
    /// <summary> The lowest value an integer column accepts under this check, or null for no lower limit. </summary>
    public long? IntegerMin => Min is null ? null : (long)(MinStrict ? Math.Floor(Min.Value) + 1 : Math.Ceiling(Min.Value));

    /// <summary> The highest value an integer column accepts under this check, or null for no upper limit. </summary>
    public long? IntegerMax => Max is null ? null : (long)(MaxStrict ? Math.Ceiling(Max.Value) - 1 : Math.Floor(Max.Value));

    /// <summary> Both checks together: the stricter lower and upper limit of each. </summary>
    public CheckRange Combine(CheckRange other)
    {
        double? min = Min, max = Max;
        bool minStrict = MinStrict, maxStrict = MaxStrict;
        if (other.Min is { } om && (min is null || om > min || (om == min && other.MinStrict))) { min = om; minStrict = other.MinStrict; }
        if (other.Max is { } ox && (max is null || ox < max || (ox == max && other.MaxStrict))) { max = ox; maxStrict = other.MaxStrict; }
        return new CheckRange(min, minStrict, max, maxStrict);
    }
}

/// <summary> Reads what a database says about one column in a CHECK constraint, in the three spellings the databases store it: SQL Server <c>([Rating]&gt;=(1) AND [Rating]&lt;=(5))</c> and
/// <c>([Status]='Open' OR [Status]='Closed')</c> (an <c>IN</c> list is stored as that chain), PostgreSQL <c>CHECK (((points &gt;= 0) AND (points &lt;= 10)))</c> and
/// <c>= ANY (ARRAY[...])</c>, MySQL <c>(`rating` between 1 and 5)</c> and <c>(`status` in (_utf8mb4'Open',_utf8mb4'Closed'))</c>. Only plain shapes are understood (a column against number
/// literals joined by AND, or a column against string literals): an OR of ranges, a function, another column or anything else gives null and the column stays as the name rules say. </summary>
public static partial class CheckConstraintParser
{
    private static readonly Regex StringLiteral = StringLiteralPattern();
    private static readonly Regex Cast = CastPattern();
    private static readonly Regex Conjunct = ConjunctPattern();
    private static readonly Regex Between = BetweenPattern();

    /// <summary> The names a constraint definition mentions as quoted identifiers (<c>[Name]</c>, <c>`name`</c>, <c>"name"</c>), without duplicates. A constraint that names exactly one
    /// column is a column's own check, whichever way it was written; null otherwise. </summary>
    public static string? SingleColumn(string definition)
    {
        var withoutLiterals = StringLiteral.Replace(definition, "''");
        var names = QuotedNamePattern().Matches(withoutLiterals)
            .Select(m => (m.Groups[1].Success ? m.Groups[1] : m.Groups[2].Success ? m.Groups[2] : m.Groups[3]).Value)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return names.Count == 1 ? names[0] : null;
    }

    /// <summary> The two columns a CHECK constraint puts in order (<c>CHECK (start_date &lt;= end_date)</c>, <c>[End] &gt;= [Start]</c>, or either guarded for a blank: <c>[End] IS NULL OR [Start] &lt;= [End]</c>):
    /// the one that comes first and the one that must not be earlier, as the definition spells them; null for anything else (a literal, a function, an AND or an OR of other things). A strict comparison counts as the
    /// pair too, since the form only has to refuse the earlier date and the database refuses the equal one. </summary>
    public static (string Start, string End)? DateOrder(string definition)
    {
        if (definition.Contains('\''))
            return null;
        string text = Cast.Replace(definition, "");
        text = Regex.Replace(text, @"^\s*check\s*(?=\()", "", RegexOptions.IgnoreCase);   // the keyword, not a column that starts with it
        text = IdentifierQuotes().Replace(text, "");
        text = Parentheses().Replace(text, " ");
        text = Whitespace().Replace(text, " ").Trim();
        if (Regex.IsMatch(text, @"\sand\s", RegexOptions.IgnoreCase))
            return null;

        (string Left, string Op, string Right)? comparison = null;
        var guarded = new List<string>();
        foreach (string part in Regex.Split(text, @"\sor\s", RegexOptions.IgnoreCase))
        {
            var isNull = Regex.Match(part.Trim(), @"^(?<name>[\w$ ]+?)\s+is\s+null$", RegexOptions.IgnoreCase);
            if (isNull.Success)
            {
                guarded.Add(isNull.Groups["name"].Value.Trim());
                continue;
            }
            var compare = Regex.Match(part.Trim(), @"^(?<a>[A-Za-z_][\w$]*)\s*(?<op><=|>=|<|>)\s*(?<b>[A-Za-z_][\w$]*)$");
            if (!compare.Success || comparison is not null)
                return null;
            comparison = (compare.Groups["a"].Value, compare.Groups["op"].Value, compare.Groups["b"].Value);
        }
        if (comparison is not { } c || guarded.Any(g => !g.Equals(c.Left, StringComparison.OrdinalIgnoreCase) && !g.Equals(c.Right, StringComparison.OrdinalIgnoreCase)))
            return null;
        if (c.Left.Equals(c.Right, StringComparison.OrdinalIgnoreCase))
            return null;
        return c.Op.StartsWith('<') ? (c.Left, c.Right) : (c.Right, c.Left);
    }

    /// <summary> The limits <paramref name="definition"/> puts on <paramref name="column"/>, or null when it is not a plain range check on that column. </summary>
    public static CheckRange? ParseRange(string definition, string column)
    {
        if (definition.Contains('\'') || OrKeyword().IsMatch(definition))
            return null;   // a string comparison, or a choice of alternatives, is not a range

        string text = Cast.Replace(definition, "");
        text = CheckKeywordPrefix().Replace(text, "");
        text = IdentifierQuotes().Replace(text, "");
        text = NegatedNumber().Replace(text, "-$1");   // MySQL writes -90 as -(90)
        text = Parentheses().Replace(text, " ");
        text = Whitespace().Replace(text, " ").Trim().ToLowerInvariant();
        text = Between.Replace(text, m => $"{m.Groups["col"].Value} >= {m.Groups["lo"].Value} and {m.Groups["col"].Value} <= {m.Groups["hi"].Value}");

        string wanted = column.ToLowerInvariant();
        double? min = null, max = null;
        bool minStrict = false, maxStrict = false, any = false;
        foreach (string part in text.Split(" and ", StringSplitOptions.TrimEntries))
        {
            var match = Conjunct.Match(part);
            if (!match.Success)
                continue;   // an AND of other conditions (another column, two columns compared) limits the row, not this column
            bool columnFirst = match.Groups["col"].Success;
            string name = (columnFirst ? match.Groups["col"] : match.Groups["col2"]).Value.Trim();
            string op = (columnFirst ? match.Groups["op"] : match.Groups["op2"]).Value;
            double number = double.Parse((columnFirst ? match.Groups["num"] : match.Groups["num2"]).Value, CultureInfo.InvariantCulture);
            if (name != wanted)
                continue;
            if (op is "<>" or "!=")
                return null;
            if (!columnFirst)   // "0 <= col" says the same as "col >= 0"
                op = op switch { "<=" => ">=", ">=" => "<=", "<" => ">", ">" => "<", _ => op };

            any = true;
            switch (op)
            {
                case ">=": case ">": Tighten(ref min, ref minStrict, number, op == ">", lower: true); break;
                case "<=": case "<": Tighten(ref max, ref maxStrict, number, op == "<", lower: false); break;
                case "=": min = max = number; minStrict = maxStrict = false; break;
            }
        }
        return any ? new CheckRange(min, minStrict, max, maxStrict) : null;
    }

    private static void Tighten(ref double? bound, ref bool strict, double number, bool isStrict, bool lower)
    {
        bool tighter = bound is null || (lower ? number > bound : number < bound) || (number == bound && isStrict);
        if (!tighter)
            return;
        bound = number;
        strict = isStrict;
    }

    /// <summary> The values <paramref name="definition"/> lists for <paramref name="column"/> (<c>[Status]='Open' OR [Status]='Closed'</c>, or <c>`status` in ('Open','Closed')</c>), or null when
    /// it is not exactly such a list. </summary>
    public static List<string>? ParseList(string definition, string column)
    {
        definition = definition.Replace("\\'", "'");   // MySQL stores the quotes of a literal escaped
        string name = Regex.Escape(column);
        string identifier = $@"(?:\[{name}\]|`{name}`|""{name}""|\b{name}\b)";

        // an OR chain: col = 'a' OR col = 'b'
        var equals = new Regex($@"\(*\s*{identifier}\s*=\s*(?:_[a-z0-9]+)?N?'((?:[^']|'')*)'\s*\)*", RegexOptions.IgnoreCase);
        var matches = equals.Matches(definition);
        if (matches.Count > 0)
        {
            string rest = equals.Replace(definition, " ");
            rest = OrCheckOrBracket().Replace(rest, "");
            if (rest.Length == 0)
                return matches.Select(m => m.Groups[1].Value.Replace("''", "'")).ToList();
        }

        // an IN list: col in ('a', 'b')
        var inList = Regex.Match(definition, $@"^\s*(?:check\s*)?\(*\s*{identifier}\s+in\s*\((?<list>.*)\)\s*\)*\s*$", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        if (inList.Success)
        {
            string list = inList.Groups["list"].Value;
            var values = ListLiteralValue().Matches(list).Select(m => m.Groups[1].Value.Replace("''", "'")).ToList();
            string rest = ListLiteral().Replace(list, "");
            if (values.Count > 0 && ListSeparators().Replace(rest, "").Length == 0)
                return values;
        }
        return null;
    }

    [GeneratedRegex("N?'((?:[^']|'')*)'", RegexOptions.IgnoreCase | RegexOptions.Compiled, "en-US")]
    private static partial Regex StringLiteralPattern();
    [GeneratedRegex(@"::[a-z_][a-z0-9_ ]*(\[\])?", RegexOptions.IgnoreCase | RegexOptions.Compiled, "en-US")]
    private static partial Regex CastPattern();
    [GeneratedRegex(@"^(?:(?<col>[a-z0-9_$ ]+?)\s*(?<op>>=|<=|<>|!=|>|<|=)\s*(?<num>-?\d+(?:\.\d+)?)|(?<num2>-?\d+(?:\.\d+)?)\s*(?<op2>>=|<=|>|<|=)\s*(?<col2>[a-z0-9_$ ]+?))$", RegexOptions.IgnoreCase | RegexOptions.Compiled, "en-US")]
    private static partial Regex ConjunctPattern();
    [GeneratedRegex(@"(?<col>[a-z0-9_$]+)\s+between\s+(?<lo>-?\d+(?:\.\d+)?)\s+and\s+(?<hi>-?\d+(?:\.\d+)?)", RegexOptions.IgnoreCase | RegexOptions.Compiled, "en-US")]
    private static partial Regex BetweenPattern();
    [GeneratedRegex(@"\[([^\]]+)\]|`([^`]+)`|""([^""]+)""")]
    private static partial Regex QuotedNamePattern();
    [GeneratedRegex(@"\bOR\b", RegexOptions.IgnoreCase, "en-US")]
    private static partial Regex OrKeyword();
    [GeneratedRegex(@"^\s*check\s*", RegexOptions.IgnoreCase, "en-US")]
    private static partial Regex CheckKeywordPrefix();
    [GeneratedRegex(@"[\[\]`""]")]
    private static partial Regex IdentifierQuotes();
    [GeneratedRegex(@"[()]")]
    private static partial Regex Parentheses();
    [GeneratedRegex(@"-\(\s*(\d+(?:\.\d+)?)\s*\)")]
    private static partial Regex NegatedNumber();
    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
    [GeneratedRegex(@"\bor\b|\bcheck\b|[()\s]", RegexOptions.IgnoreCase, "en-US")]
    private static partial Regex OrCheckOrBracket();
    [GeneratedRegex(@"(?:_[a-z0-9]+)?N?'((?:[^']|'')*)'", RegexOptions.IgnoreCase, "en-US")]
    private static partial Regex ListLiteralValue();
    [GeneratedRegex(@"(?:_[a-z0-9]+)?N?'(?:[^']|'')*'", RegexOptions.IgnoreCase, "en-US")]
    private static partial Regex ListLiteral();
    [GeneratedRegex(@"[,\s()]")]
    private static partial Regex ListSeparators();
}