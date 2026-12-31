using System.Text.RegularExpressions;

namespace CodeGenNew.Core.Globals;

/// <summary> What the app does with a global variable's columns. </summary>
public enum GlobalVariableKind
{
    /// <summary> The column is on no screen, new rows are given the value and only the rows that hold it are read. </summary>
    Scope,
    /// <summary> The column is on no screen and new rows are given the value; every row is read. </summary>
    Stamp,
    /// <summary> The column stays on the screens; a new row starts on the value and the person can change it. </summary>
    Default
}

/// <summary> A value the app knows without asking (the customer who signed in, the profit center, the default state). The project says them in <c>GlobalVariables</c>, one item each:
/// <c>Name[:Column+Table.Column[:Kind[:StartingValue]]]</c>. With no column named it stands for the columns called <see cref="Name"/>. A column written with a <c>?</c> at the end
/// (<c>Catalog.CustomerId?</c>) is shared: its rows with no value are read by everyone. </summary>
public sealed partial record GlobalVariable(string Name, IReadOnlyList<string> Columns, GlobalVariableKind Kind = GlobalVariableKind.Scope, string Value = "")
{
    public const string Setting = "GlobalVariables";

    /// <summary> The columns it stands for: those named, else the columns called like the variable. </summary>
    public IReadOnlyList<string> Matches => Columns.Count > 0 ? Columns : [Name];

    public static GlobalVariable Parse(string item)
    {
        string[] parts = item.Split(':', 4);
        string Part(int i) => parts.Length > i ? parts[i].Trim() : "";
        return new GlobalVariable(Part(0), Part(1).Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries),
            Enum.TryParse(Part(2), ignoreCase: true, out GlobalVariableKind kind) ? kind : GlobalVariableKind.Scope, Part(3));
    }

    public override string ToString() => $"{Name}:{string.Join("+", Columns)}:{Kind}" + (Value.Length > 0 ? ":" + Value : "");

    public static string Format(IEnumerable<GlobalVariable> variables) => string.Join(",", variables.Select(v => v.ToString()));

    /// <summary> Why the variables cannot be used, in words; empty when they can. </summary>
    public static IReadOnlyList<string> Problems(IReadOnlyList<GlobalVariable> variables)
    {
        var problems = new List<string>();
        foreach (var variable in variables)
        {
            if (!NamePattern().IsMatch(variable.Name) || Reserved.Contains(variable.Name, StringComparer.Ordinal))
                problems.Add($"'{variable.Name}' is not a usable name: letters, digits and _ only, not starting with a digit, and not {string.Join(", ", Reserved)}.");
            foreach (string column in variable.Columns.Where(c => !ColumnPattern().IsMatch(c)))
                problems.Add($"{variable.Name}: '{column}' is not a column (write Column or Table.Column).");
            if (variable.Value.Contains(','))
                problems.Add($"{variable.Name}: a starting value cannot contain a comma; type it in globals.config instead.");
        }
        problems.AddRange(variables.GroupBy(v => v.Name, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => $"'{g.Key}' is listed twice."));
        return problems;
    }

    // the members of the generated GlobalValues class
    private static readonly string[] Reserved = ["FileName", "Values", "Read", "Set", "Text", "Get", "Number", "Missing", "Problem", "Apply", "Columns", "FixedProperties", "GlobalValues", "Off", "Source", "NewRowDefaults", "Fill"];

    [GeneratedRegex("^[A-Za-z_][A-Za-z0-9_]*$")]
    private static partial Regex NamePattern();

    [GeneratedRegex(@"^([A-Za-z_][A-Za-z0-9_ ]*\.)?[A-Za-z_][A-Za-z0-9_ ]*\??$")]
    private static partial Regex ColumnPattern();
}
