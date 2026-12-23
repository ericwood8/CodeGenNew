using System.Text.RegularExpressions;

namespace CodeGenNew.Core;

/// <summary> One line of a form page: the fields that sit side by side on it, and the check box that must be ticked for the line to be shown (null: always shown). </summary>
public sealed record FormLine(IReadOnlyList<ColumnModel> Columns, ColumnModel? ShownWhen);

/// <summary> How the fields of one form page are put on lines, the same for every stack. Fields that belong together share a line: a first and a last (<c>FirstInvoiceDate</c>, <c>LastInvoiceDate</c>),
/// a minimum and a maximum (<c>MinimumInvoiceAmount</c>, <c>MaximumInvoiceAmount</c>), the sides of a box (<c>LengthCm</c>, <c>WidthCm</c>, <c>HeightCm</c>, or the same in inches or any other unit), the day, month and year of one date, and a column with the one that qualifies it (<c>QuantityUm</c>, <c>QuantityUmRatio</c>).
/// A check box that a column's name builds on (<c>IsReviewed</c>, <c>ReviewedOnDate</c>, <c>ReviewedBy</c>) shows those columns only while it is ticked. Only the names decide: a pair is never made of two
/// columns whose names merely look alike but whose words differ (<c>MinimumMargin</c> and <c>MaximumDiscount</c> stay apart). </summary>
public static class FormLayout
{
    /// <summary> The most pixels of fields the desktop puts on one line (the dialog's content is at least 560 wide, less its scroll bar and padding). </summary>
    public const int LineWidth = 500;

    /// <summary> The class of the box that holds the fields of one line on the web (each field sits in a plain <c>div</c> inside it). </summary>
    public const string LineClass = "field-line";

    /// <summary> The style of a line on the web: its fields side by side, each as wide as the others, each with its label above its box. </summary>
    public const string LineCss = ".field-line { display: flex; gap: 12px; } .field-line > div { flex: 1; display: flex; flex-direction: column; min-width: 0; }";

    /// <summary> The most fields a line holds when no widths are known. </summary>
    public const int MostFields = 3;

    private static readonly (string Low, string High)[] Bounds =
    [
        ("First", "Last"), ("Minimum", "Maximum"), ("Min", "Max"), ("Start", "End"), ("Begin", "End"), ("From", "To"), ("Low", "High"), ("Lower", "Upper"),
    ];

    private static readonly string[] Companions = ["Ratio", "Factor", "Multiplier", "Divisor", "Rate", "Scale"];

    private static readonly Regex DatePart = new(@"^(?<pre>.*?)(?<part>Year|Month|Day)(?:Number|Num|No|Nbr|Nr)?$", RegexOptions.Compiled);

    /// <param name="width"> The pixels a field needs; null when the stack has no widths (a line then holds <see cref="MostFields"/> at most). </param>
    public static List<FormLine> For(FormModel form, IReadOnlyList<ColumnModel> columns, Func<ColumnModel, int>? width = null)
    {
        var dependents = Dependents(form, columns);
        var claimed = dependents.SelectMany(d => d.Value).ToHashSet();
        var lines = new List<FormLine>();
        foreach (var group in Groups(form, columns.Where(c => !claimed.Contains(c)).ToList(), width))
        {
            lines.Add(new FormLine(group, null));
            foreach (var flag in group.Where(dependents.ContainsKey))
                lines.AddRange(Groups(form, dependents[flag], width).Select(g => new FormLine(g, flag)));
        }
        return lines;
    }

    /// <summary> The check boxes whose ticked state shows some other columns, over every page of the form, in order. </summary>
    public static List<ColumnModel> Flags(FormModel form) =>
        form.Pages.SelectMany(p => Dependents(form, p.Columns).Keys).ToList();

    /// <summary> The columns each check box shows while it is ticked: the nullable columns whose name starts with the check box's name less its Is or Has (<c>IsReviewed</c> shows <c>ReviewedOnDate</c> and
    /// <c>ReviewedBy</c>). A required column is never hidden, so a form can always be saved. </summary>
    private static Dictionary<ColumnModel, List<ColumnModel>> Dependents(FormModel form, IReadOnlyList<ColumnModel> columns)
    {
        var result = new Dictionary<ColumnModel, List<ColumnModel>>();
        var claimed = new HashSet<ColumnModel>();
        foreach (var flag in columns.Where(c => form.Field(c).IsBooleanField && Plain(form, c)))
        {
            string stem = Regex.Replace(flag.Name, "^(Is|Has)(?=[A-Z])", "");
            if (stem.Length < 4)
                continue;
            var shown = columns.Where(d => d != flag && !claimed.Contains(d) && d.IsNullable && Plain(form, d) && !form.Field(d).IsBooleanField
                                           && d.Name.Length > stem.Length && d.Name.StartsWith(stem, StringComparison.Ordinal) && char.IsUpper(d.Name[stem.Length])).ToList();
            if (shown.Count == 0)
                continue;
            claimed.UnionWith(shown);
            result[flag] = shown;
        }
        return result;
    }

    private static List<List<ColumnModel>> Groups(FormModel form, IReadOnlyList<ColumnModel> columns, Func<ColumnModel, int>? width)
    {
        var used = new HashSet<ColumnModel>();
        var groups = new List<List<ColumnModel>>();
        foreach (var column in columns)
        {
            if (used.Contains(column))
                continue;
            var members = Related(form, column, columns).Where(m => used.Add(m)).ToList();
            groups.AddRange(Chunk(members, width));
        }
        return groups;
    }

    /// <summary> Splits a group so that no line is wider than <see cref="LineWidth"/> (or longer than <see cref="MostFields"/> without widths). </summary>
    private static IEnumerable<List<ColumnModel>> Chunk(List<ColumnModel> members, Func<ColumnModel, int>? width)
    {
        var line = new List<ColumnModel>();
        int used = 0;
        foreach (var m in members)
        {
            int w = width?.Invoke(m) ?? 0;
            if (line.Count > 0 && (width is null ? line.Count >= MostFields : used + w > LineWidth))
            {
                yield return line;
                line = [];
                used = 0;
            }
            line.Add(m);
            used += w;
        }
        yield return line;
    }

    /// <summary> The day, month and year (or any two of them) that share a name before the part (<c>ExpiryMonth</c> and <c>ExpiryYear</c>), or null. </summary>
    private static List<ColumnModel>? DatePartGroup(FormModel form, ColumnModel c, IReadOnlyList<ColumnModel> columns)
    {
        if (!Plain(form, c) || !form.Field(c).IsWholeNumberValue || form.Field(c).IsLookupField || DatePart.Match(c.Name) is not { Success: true } mine)
            return null;
        var parts = columns.Where(o => Plain(form, o) && form.Field(o).IsWholeNumberValue && !form.Field(o).IsLookupField
                                       && DatePart.Match(o.Name) is { Success: true } m && m.Groups["pre"].Value == mine.Groups["pre"].Value).ToList();
        return parts.Count > 1 ? parts : null;
    }

    /// <summary> The columns that share a line with <paramref name="c"/> (itself included, in the order they should appear). </summary>
    private static List<ColumnModel> Related(FormModel form, ColumnModel c, IReadOnlyList<ColumnModel> columns)
    {
        if (!Plain(form, c))
            return [c];
        ColumnModel? Find(string name) => columns.FirstOrDefault(o => o != c && o.Name.EqualsIgnoreCase(name) && Plain(form, o));

        if (BoundPair(form, c, columns) is { } bounds)
            return bounds;
        if (DimensionGroup(form, c, columns) is { } sides)
            return sides;

        if (DatePartGroup(form, c, columns) is { } dateParts)
            return dateParts;

        foreach (string word in Companions)
        {
            if (Find(c.Name + word) is { } companion && !form.Field(c).IsDateField && !form.Field(companion).IsDateField)
                return [c, companion];
            if (c.Name.Length > word.Length && c.Name.EndsWith(word, StringComparison.Ordinal) && Find(c.Name[..^word.Length]) is { } qualified && !form.Field(qualified).IsDateField)
                return [qualified, c];
        }
        return [c];
    }

    /// <summary> The low and the high column of a pair that <paramref name="c"/> belongs to (a first and a last, a minimum and a maximum ...), or null. The bound word may stand anywhere in the name as a word of
    /// its own: <c>MinSpeed</c> and <c>MaxSpeed</c>, <c>SpeedMin</c> and <c>SpeedMax</c>, <c>StorageTempMinC</c> and <c>StorageTempMaxC</c>, <c>FicoMin</c> and <c>FicoMax</c>. The rest of the name must be the same
    /// and both columns the same kind (dates, or numbers). </summary>
    private static List<ColumnModel>? BoundPair(FormModel form, ColumnModel c, IReadOnlyList<ColumnModel> columns)
    {
        if (!Plain(form, c))
            return null;
        ColumnModel? Find(string name) => columns.FirstOrDefault(o => o != c && o.Name.EqualsIgnoreCase(name) && Plain(form, o));

        foreach (var (low, high) in Bounds)
        {
            foreach (var (mine, other, mineIsLow) in new[] { (low, high, true), (high, low, false) })
            {
                foreach (string name in Swapped(c.Name, mine, other))
                {
                    if (Find(name) is { } partner && SameKind(form, c, partner))
                        return mineIsLow ? [c, partner] : [partner, c];
                }
            }
        }
        return null;
    }

    /// <summary> The names that <paramref name="name"/> becomes when <paramref name="word"/> is replaced by <paramref name="other"/>, once for each place the word stands as a word of its own: it starts with a capital
    /// and is not followed by a small letter (<c>Min</c> in <c>StorageTempMinC</c> counts, in <c>Minimum</c> it does not). </summary>
    private static IEnumerable<string> Swapped(string name, string word, string other)
    {
        for (int at = name.IndexOf(word, StringComparison.Ordinal); at >= 0; at = name.IndexOf(word, at + 1, StringComparison.Ordinal))
        {
            int end = at + word.Length;
            if (end == name.Length || !char.IsLower(name[end]))
                yield return name[..at] + other + name[end..];
        }
    }

    /// <summary> The words that name the sides of a box, in the order they are written on a line. A column whose name holds one of them as a word, and that has neighbours with the same name but another of the words
    /// (<c>LengthCm</c>, <c>WidthCm</c>, <c>HeightCm</c>; <c>PackageLengthIn</c>, <c>PackageWidthIn</c>), sits on one line with them. What stands around the word, the unit (<c>Cm</c>, <c>In</c>, <c>Inches</c>, <c>Mm</c>)
    /// included, only has to be the same, so any unit works. </summary>
    private static readonly string[] Dimensions = ["Length", "Width", "Height", "Depth"];

    /// <summary> The dimension columns that share a line with <paramref name="c"/>, in the order of <see cref="Dimensions"/>, or null when it has no such neighbour. Numbers only. </summary>
    private static List<ColumnModel>? DimensionGroup(FormModel form, ColumnModel c, IReadOnlyList<ColumnModel> columns)
    {
        if (!Plain(form, c) || !IsNumber(form.Field(c)))
            return null;
        foreach (string word in Dimensions)
        {
            for (int at = c.Name.IndexOf(word, StringComparison.Ordinal); at >= 0; at = c.Name.IndexOf(word, at + 1, StringComparison.Ordinal))
            {
                int end = at + word.Length;
                if (end < c.Name.Length && char.IsLower(c.Name[end]))
                    continue;
                string before = c.Name[..at], after = c.Name[end..];
                var group = new List<ColumnModel>();
                foreach (string other in Dimensions)
                {
                    var member = other == word ? c : columns.FirstOrDefault(o => o != c && o.Name.EqualsIgnoreCase(before + other + after) && Plain(form, o) && IsNumber(form.Field(o)));
                    if (member is not null)
                        group.Add(member);
                }
                if (group.Count > 1)
                    return group;
            }
        }
        return null;
    }

    /// <summary> The groups of one form page that sit on a line together on the web, in the order of their first column: a minimum and its maximum (<see cref="BoundPair"/>), or the sides of a box
    /// (<see cref="DimensionGroup"/>). The other groupings of <see cref="For"/> (the day, month and year of a date, a column with its ratio, the columns a check box shows) are not made on the web. </summary>
    public static List<List<ColumnModel>> Lines(FormModel form, IReadOnlyList<ColumnModel> columns)
    {
        var used = new HashSet<ColumnModel>();
        var lines = new List<List<ColumnModel>>();
        foreach (var column in columns)
        {
            if (used.Contains(column))
                continue;
            var group = BoundPair(form, column, columns) ?? DimensionGroup(form, column, columns) ?? DatePartGroup(form, column, columns);
            if (group is null || group.Any(used.Contains))
                continue;
            used.UnionWith(group);
            lines.Add(group);
        }
        return lines;
    }

    /// <summary> The columns in the page's order, the rest of each line moved up beside its first column, so a line is written as neighbours. </summary>
    public static List<ColumnModel> Together(IReadOnlyList<ColumnModel> columns, IReadOnlyList<List<ColumnModel>> lines)
    {
        var result = new List<ColumnModel>();
        var placed = new HashSet<ColumnModel>();
        foreach (var column in columns)
        {
            if (placed.Contains(column))
                continue;
            var line = lines.FirstOrDefault(l => l.Contains(column));
            foreach (var member in line ?? [column])
            {
                result.Add(member);
                placed.Add(member);
            }
        }
        return result;
    }

    private static bool IsNumber(FormColumn f) => (f.IsMoneyField || f.IsDecimalValue || f.IsWholeNumberValue) && !f.IsLookupField;

    /// <summary> A field that may share a line or be hidden by a check box: an ordinary one-line field the system does not write, no guard, no feature flag, not the key. </summary>
    private static bool Plain(FormModel form, ColumnModel c)
    {
        var field = form.Field(c);
        return !c.IsPrimaryKey && !field.IsSystemStampField && !field.IsMultilineField && form.GuardOf(c) is null && form.FeatureOf(c) is null;
    }

    private static bool SameKind(FormModel form, ColumnModel a, ColumnModel b)
    {
        var x = form.Field(a);
        var y = form.Field(b);
        return (x.IsDateField && y.IsDateField) || (IsNumber(x) && IsNumber(y));
    }
}
