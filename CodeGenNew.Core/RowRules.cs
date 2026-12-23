using System.Text.RegularExpressions;

namespace CodeGenNew.Core;

/// <summary> A rule between two columns of one row that a CHECK constraint states: exactly one of two optional columns is filled (an author who is a customer user or a sales person), or two columns differ
/// (a fee product is not the product itself). The validators say it in a sentence before the database refuses the row. </summary>
public sealed record RowRule(RowRuleKind Kind, ColumnModel First, ColumnModel Second)
{
    public string Message => Kind == RowRuleKind.ExactlyOne
        ? RuleMessages.ExactlyOne(First.Label, Second.Label)
        : Kind == RowRuleKind.NotPastMonth ? RuleMessages.NotPastMonth(First.Label, Second.Label)
        : RuleMessages.Different(First.Label, Second.Label);
}

public enum RowRuleKind { ExactlyOne, Different, NotPastMonth }

public static partial class RowRules
{
    public static IReadOnlyList<RowRule> For(TableModel table)
    {
        var rules = new List<RowRule>();
        foreach (var check in table.CheckConstraints)
        {
            string text = Normalize(check.Definition);
            var different = Different().Match(text);
            var one = ExactlyOne().Match(text);
            if (!one.Success)
                one = ExactlyOneReversed().Match(text);
            if (different.Success && Find(table, different.Groups[1].Value) is { } a && Find(table, different.Groups[2].Value) is { } b && a != b)
                rules.Add(new RowRule(RowRuleKind.Different, a, b));
            else if (one.Success && Find(table, one.Groups[1].Value) is { IsNullable: true } first && Find(table, one.Groups[2].Value) is { IsNullable: true } second && first != second)
                rules.Add(new RowRule(RowRuleKind.ExactlyOne, first, second));
        }
        // a card's expiry month and year: the month is over only after its last day
        foreach (var month in table.Columns.Where(c => c.IsIntegerColumn && ExpiryMonth().IsMatch(c.Name)))
            if (table.Columns.FirstOrDefault(c => c.IsIntegerColumn && c.Name.EqualsIgnoreCase(month.Name[..^5] + "Year")) is { } year)
                rules.Add(new RowRule(RowRuleKind.NotPastMonth, month, year));
        return rules;
    }

    private static ColumnModel? Find(TableModel table, string dbName) => table.Columns.FirstOrDefault(c => c.DbName.EqualsIgnoreCase(dbName));

    private static string Normalize(string definition)
    {
        string text = Regex.Replace(definition, @"[\[\]`""()]", " ");
        text = Regex.Replace(text, @"^\s*check\b", "", RegexOptions.IgnoreCase);
        return Regex.Replace(text, @"\s+", " ").Trim().ToLowerInvariant();
    }

    [GeneratedRegex(@"(?:Expir\w*|Exp)Month$")]
    private static partial Regex ExpiryMonth();

    [GeneratedRegex(@"^(\w+) ?(?:<>|!=) ?(\w+)$")]
    private static partial Regex Different();

    [GeneratedRegex(@"^(\w+) is not null and (\w+) is null or \1 is null and \2 is not null$")]
    private static partial Regex ExactlyOne();

    [GeneratedRegex(@"^(\w+) is null and (\w+) is not null or \1 is not null and \2 is null$")]
    private static partial Regex ExactlyOneReversed();
}
