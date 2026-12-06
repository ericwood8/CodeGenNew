using System.Text.RegularExpressions;

namespace CodeGenNew.Core;

/// <summary> A yes/no column that records who set it and when: <c>IsReviewed</c> with <c>ReviewedOnDate</c> and <c>ReviewedBy</c>, <c>IsApproved</c> with <c>ApprovedOnDate</c> and <c>ApprovedBy</c>, <c>IsClosed</c> with
/// <c>ClosedOnDate</c>. The server writes the date and the name of the signed-in person when the box is ticked and clears them when it is unticked, and the forms show them as text on the Audit tab, so nobody types them. </summary>
public sealed record FlagStamp(TableModel Table, ColumnModel Flag, ColumnModel? On, ColumnModel? By)
{
    /// <summary> What the stamp says in a comment: <c>IsReviewed stamps ReviewedOnDate and ReviewedBy</c>. </summary>
    public string Description => $"{Flag.Name} stamps " + string.Join(" and ", new[] { On?.Name, By?.Name }.Where(n => n is not null));

    /// <summary> The columns the server writes. </summary>
    public IEnumerable<ColumnModel> Columns => new[] { On, By }.Where(c => c is not null).Select(c => c!);
}

/// <summary> The flag stamps of a table, for the tables the project's <c>FlagStamps</c> names (<c>CustomerMonthlySummary</c>, or <c>CustomerMonthlySummary.IsReviewed</c> for one flag). A flag is a yes/no column; the name without its
/// <c>Is</c> or <c>Has</c> (<c>Reviewed</c>) is its stem, and the columns named after the stem are its stamp: a nullable date or date and time (<c>ReviewedOnDate</c>, <c>ReviewedDate</c>, <c>ReviewedOn</c>, <c>ReviewedAt</c>) and a nullable
/// text column (<c>ReviewedBy</c>, <c>ReviewedByName</c>, <c>ReviewedByUser</c>). A flag with neither is not a stamp. </summary>
public static class FlagStamps
{
    /// <summary> The words that end the name of the date column of a stamp, as lists of words, the likeliest first (<c>approved_at</c>, <c>ApprovedOnDate</c>, <c>approved_on_utc</c>). </summary>
    private static readonly string[][] OnSuffixes =
    [
        ["on", "date"], ["on", "date", "time"], ["date", "time"], ["date"], ["on"], ["at"], ["time"], ["timestamp"], ["at", "utc"], ["on", "utc"],
    ];

    /// <summary> The words that end the name of the column that holds who did it (<c>approved_by</c>, <c>ReviewedByName</c>). A column of the user's key (<c>ApprovedById</c>) is not read. </summary>
    private static readonly string[][] BySuffixes = [["by"], ["by", "name"], ["by", "user"], ["by", "user", "name"], ["by", "login"]];

    /// <summary> The words of a name, lower case, whether it is written in capitals (<c>IsApproved</c>) or with underscores (<c>is_approved</c>). </summary>
    public static IReadOnlyList<string> Words(string name) =>
        Regex.Matches(name, "[A-Z]+(?![a-z])|[A-Z]?[a-z]+|[0-9]+").Select(m => m.Value.ToLowerInvariant()).ToList();

    /// <summary> The word lists the stamp columns of a flag may start with: the flag's name without its <c>is</c> or <c>has</c>, and the same in the past tense (<c>opt_out</c> is <c>opted_out</c>, <c>exempt</c> is <c>exempted</c>),
    /// without a leading <c>soft</c> (<c>is_soft_deleted</c> stamps <c>deleted_at</c>) and without a trailing <c>given</c> (<c>privacy_consent_given</c> stamps <c>privacy_consent_at</c>). </summary>
    public static IReadOnlyList<IReadOnlyList<string>> Stems(string flagName)
    {
        var words = Words(flagName).ToList();
        if (words.Count > 1 && words[0] is "is" or "has")
            words.RemoveAt(0);
        var stems = new List<IReadOnlyList<string>> { words };
        void Add(List<string> candidate)
        {
            if (candidate.Count > 0 && string.Concat(candidate).Length >= 4 && !stems.Any(s => s.SequenceEqual(candidate)))
                stems.Add(candidate);
        }

        if (words.Count > 1 && words[0] is "soft" or "hard")
            Add(words.Skip(1).ToList());
        if (words.Count > 1 && words[^1] is "given" or "granted")
            Add(words.Take(words.Count - 1).ToList());
        string first = words[0];
        if (!first.EndsWith("ed", StringComparison.Ordinal))
            Add([first.EndsWith('e') ? first + "d" : first + "ed", .. words.Skip(1)]);
        else
            Add([first[..^2], .. words.Skip(1)]);
        return stems;
    }

    /// <summary> Whether the project names <paramref name="table"/> (as <c>Table</c> or <c>Table.Flag</c>). Answered from the settings alone, so a per-table template can ask it. </summary>
    public static bool Names(ProjectSettings project, string table) =>
        project.ApiAuth && project.FlagStamps.Any(entry => Scope(entry).Table.EqualsIgnoreCase(table));

    public static bool Names(ProjectSettings project, TableModel table) => Names(project, table.TableName);

    /// <summary> The stamps of <paramref name="table"/>: every flag the setting allows (all of them when it names the table alone) that has a stamp column. </summary>
    public static IReadOnlyList<FlagStamp> For(TableModel table, ProjectSettings project)
    {
        var stamps = new List<FlagStamp>();
        if (!Names(project, table))
            return stamps;
        var entries = project.FlagStamps.Select(Scope).Where(e => e.Table.EqualsIgnoreCase(table.TableName)).ToList();
        bool all = entries.Any(e => e.Flag is null);
        var claimed = new HashSet<ColumnModel>();
        foreach (var flag in table.Columns.Where(c => c.IsBooleanColumn && !c.IsPrimaryKey && !c.IsComputed))
        {
            if (!all && !entries.Any(e => flag.Name.EqualsIgnoreCase(e.Flag)))
                continue;
            var stems = Stems(flag.Name);
            if (string.Concat(stems[0]).Length < 4)
                continue;
            var on = Find(table, stems, OnSuffixes, c => c.IsDateColumn, claimed);
            var by = Find(table, stems, BySuffixes, c => c.IsStringColumn && !c.IsLongTextColumn, claimed);
            if (on is null && by is null)
                continue;
            claimed.UnionWith(new[] { on, by }.Where(c => c is not null).Select(c => c!));
            stamps.Add(new FlagStamp(table, flag, on, by));
        }
        return stamps;
    }

    /// <summary> The columns the server writes: the date and the name of every stamp of the table. The form shows them as text on the Audit tab. </summary>
    public static IReadOnlyList<ColumnModel> Columns(TableModel table, ProjectSettings project) =>
        For(table, project).SelectMany(s => s.Columns).ToList();

    /// <summary> A sentence for each setting that does not fit the schema, so a half-built rule is never written. </summary>
    public static IReadOnlyList<string> Problems(DatabaseModel database, ProjectSettings project)
    {
        var problems = new List<string>();
        if (project.FlagStamps.Length == 0)
            return problems;
        if (!project.ApiAuth)
            return ["FlagStamps needs ApiAuth=true: the stamp holds the name of the person who ticked the box, so the API has to know who is asking."];
        foreach (string entry in project.FlagStamps)
        {
            var (name, flag) = Scope(entry);
            var table = database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(name));
            if (table is null)
            {
                problems.Add($"FlagStamps: \"{entry}\": {name} is not a table of the database.");
                continue;
            }
            if (flag is not null && !table.Columns.Any(c => c.IsBooleanColumn && c.Name.EqualsIgnoreCase(flag)))
            {
                problems.Add($"FlagStamps: \"{entry}\": {name} has no yes/no column {flag}.");
                continue;
            }
            var found = For(table, project);
            if (found.Count == 0 || (flag is not null && !found.Any(s => s.Flag.Name.EqualsIgnoreCase(flag))))
                problems.Add($"FlagStamps: \"{entry}\": {name} has no yes/no column with a date or a name column named after it (IsReviewed with ReviewedOnDate or ReviewedBy).");
        }
        return problems;
    }

    private static (string Table, string? Flag) Scope(string entry)
    {
        int dot = entry.IndexOf('.');
        return dot < 0 ? (entry.Trim(), null) : (entry[..dot].Trim(), entry[(dot + 1)..].Trim());
    }

    private static ColumnModel? Find(TableModel table, IReadOnlyList<IReadOnlyList<string>> stems, string[][] suffixes, Func<ColumnModel, bool> kind, HashSet<ColumnModel> claimed)
    {
        foreach (var stem in stems)
        {
            foreach (var suffix in suffixes)
            {
                var wanted = stem.Concat(suffix).ToList();
                var column = table.Columns.FirstOrDefault(c => c.IsNullable && !c.IsPrimaryKey && !c.IsComputed && kind(c) && !claimed.Contains(c) && Words(c.Name).SequenceEqual(wanted));
                if (column is not null)
                    return column;
            }
        }
        return null;
    }
}
