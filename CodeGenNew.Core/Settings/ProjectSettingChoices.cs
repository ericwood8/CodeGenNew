namespace CodeGenNew.Core.Settings;

public enum SettingKind { TextSetting, BooleanSetting, RadioSetting, DropdownSetting, MultiSetting, NumberSetting }

/// <summary> One valid value of a setting and the words the settings screen shows for it. </summary>
public sealed record SettingChoice(string Value, string Label);

/// <summary> The settings whose value comes from a short fixed list, so the settings screen offers the list instead of a box to type in. A single-choice setting starts with a
/// blank choice that stands for "not set" (the default). </summary>
public static class ProjectSettingChoices
{
    private static SettingChoice NotSet(string meaning) => new("", $"Not set ({meaning})");

    /// <summary> The stacks a project can generate; the same list as ProjectPlan.KnownStacks (a test keeps them equal). </summary>
    public static readonly string[] Stacks = ["Api", "WinUI3", "React", "Angular", "Blazor", "Uno", "Rust", "Python"];

    public const int HighestPort = 65535;

    /// <summary> The settings that are whole numbers, with the lowest and highest value the settings screen accepts. </summary>
    public static readonly IReadOnlyDictionary<string, (int Min, int Max)> Numbers =
        new Dictionary<string, (int, int)>(StringComparer.OrdinalIgnoreCase)
        {
            ["MinYear"] = (1, 9999),
            ["MaxYear"] = (1, 9999),
            ["EnumMaxRows"] = (1, 100000),
            ["TypeAheadRows"] = (1, 10000000),
            ["ODataMaxTop"] = (1, 10000),
            ["ODataPageSize"] = (1, 10000),
            ["ODataExpandDepth"] = (1, 5),
            ["QueueMaxRetries"] = (1, 100),
            ["QueueClaimMinutes"] = (1, 10080),
            ["ArchiveBatchSize"] = (1, 1000000),
            ["AngularVersion"] = (1, 99),
            ["ApiPort"] = (1, HighestPort),
            ["DevPort"] = (1, HighestPort),
            ["RustPort"] = (1, HighestPort),
        };

    public static readonly IReadOnlyDictionary<string, (SettingKind Kind, SettingChoice[] Choices)> All =
        new Dictionary<string, (SettingKind, SettingChoice[])>(StringComparer.OrdinalIgnoreCase)
        {
            ["Stacks"] = (SettingKind.MultiSetting, Stacks.Select(s => new SettingChoice(s, s)).ToArray()),
            ["DatabaseProvider"] = (SettingKind.DropdownSetting,
            [
                NotSet("SQL Server"), new("SqlServer", "SQL Server"), new("PostgreSql", "PostgreSQL"), new("MySql", "MySQL"), new("Sqlite", "SQLite")
            ]),
            ["MySqlFlavour"] = (SettingKind.DropdownSetting, [NotSet("Auto"), new("Auto", "Auto (ask the server)"), new("MySql", "MySQL"), new("MariaDb", "MariaDB")]),
            ["AccessMode"] = (SettingKind.RadioSetting, [NotSet("Routines"), new("Routines", "Routines"), new("Ef", "Ef")]),
            ["NamingStyle"] = (SettingKind.RadioSetting, [NotSet("as is"), new("AsIs", "As is"), new("Pascal", "Pascal")]),
            ["DbSetNames"] = (SettingKind.RadioSetting, [NotSet("the table name"), new("Plural", "Plural")]),
            ["ODataScreens"] = (SettingKind.RadioSetting, [NotSet("Add"), new("Add", "Add"), new("Replace", "Replace")]),
            ["ListProtocol"] = (SettingKind.RadioSetting, [NotSet("Columns"), new("Columns", "Columns"), new("Search", "Search")]),
            ["PageBase"] = (SettingKind.RadioSetting, [NotSet("0 for Search"), new("0", "0, a page index"), new("1", "1, a page number")]),
            ["WinUI3Grid"] = (SettingKind.RadioSetting, [NotSet("ListView"), new("ListView", "ListView"), new("TableView", "TableView")]),
            ["Toasts"] = (SettingKind.RadioSetting, [NotSet("browser dialogs"), new("ngx-toastr", "ngx-toastr")]),
        };
}
