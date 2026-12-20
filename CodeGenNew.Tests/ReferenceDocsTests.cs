using CodeGenNew.Core;
using CodeGenNew.Core.Settings;

namespace CodeGenNew.Tests;

[TestClass]
public class ReferenceDocsTests
{
    private static string RepositoryFile(params string[] parts)
    {
        string? directory = AppContext.BaseDirectory;
        while (directory is not null && !File.Exists(Path.Combine(directory, "CodeGenNew.slnx")))
            directory = Path.GetDirectoryName(directory);
        Assert.IsNotNull(directory, "the repository root (CodeGenNew.slnx) was not found above the test folder");
        return Path.Combine([directory, .. parts]);
    }

    [TestMethod]
    public void Every_project_setting_key_has_a_hint()
    {
        var missing = ProjectSettings.Keys.Where(k => !ProjectSettingsHints.All.TryGetValue(k, out string? hint) || string.IsNullOrWhiteSpace(hint)).ToList();
        Assert.IsEmpty(missing, "keys without a hint in ProjectSettingsHints: " + string.Join(", ", missing));
    }

    [TestMethod]
    public void A_setting_read_as_true_false_or_a_number_has_the_matching_field_on_the_settings_screen()
    {
        string source = File.ReadAllText(RepositoryFile("CodeGenNew.Core", "ProjectSettings.cs"));
        var flags = System.Text.RegularExpressions.Regex.Matches(source, @"\bFlag\(""([A-Za-z0-9_]+)""").Select(m => m.Groups[1].Value).Distinct().ToList();
        var offSwitches = System.Text.RegularExpressions.Regex.Matches(source, @"Explicit\(""([A-Za-z0-9_]+)""\),\s*""false""").Select(m => m.Groups[1].Value).Distinct().ToList();
        var numbers = System.Text.RegularExpressions.Regex.Matches(source, @"(?:PositiveInt|int\.TryParse\(Explicit)\(""([A-Za-z0-9_]+)""").Select(m => m.Groups[1].Value).Distinct().ToList();
        var noCheckBox = flags.Concat(offSwitches).Where(k => !ProjectSettingsHints.BooleanKeys.Contains(k)).ToList();
        var noNumberBox = numbers.Where(k => !ProjectSettingChoices.Numbers.ContainsKey(k)).ToList();
        Assert.IsEmpty(noCheckBox, "true or false settings with no check box in ProjectSettingsHints.BooleanKeys: " + string.Join(", ", noCheckBox));
        Assert.IsEmpty(noNumberBox, "whole-number settings with no range in ProjectSettingChoices.Numbers: " + string.Join(", ", noNumberBox));
        Assert.IsTrue(ProjectSettingsHints.DefaultOnKeys.All(k => ProjectSettingsHints.BooleanKeys.Contains(k)));
    }

    [TestMethod]
    public void Every_hint_belongs_to_a_known_key()
    {
        var unknown = ProjectSettingsHints.All.Keys.Where(h => !ProjectSettings.Keys.Contains(h, StringComparer.OrdinalIgnoreCase)).ToList();
        Assert.IsEmpty(unknown, "hints for keys that no longer exist: " + string.Join(", ", unknown));
    }

    [TestMethod]
    public void Reference_lists_every_project_setting_key()
    {
        string text = File.ReadAllText(RepositoryFile("Docs", "Reference.md"));
        var missing = ProjectSettings.Keys.Where(k => !text.Contains($"| `{k}` |", StringComparison.Ordinal)).ToList();
        Assert.IsEmpty(missing, "Docs/Reference.md section 8 has no line for: " + string.Join(", ", missing));
    }

    [TestMethod]
    public void Reference_lists_every_template_config_key()
    {
        string text = File.ReadAllText(RepositoryFile("Docs", "Reference.md"));
        var keys = Directory.GetFiles(RepositoryFile("Templates"), "*.tt.config")
            .SelectMany(File.ReadAllLines)
            .Select(l => l.Trim())
            .Where(l => l.Length > 0 && !l.StartsWith('#') && l.Contains('='))
            .Select(l => l[..l.IndexOf('=')].Trim().Split('.')[0])   // OutputFolder.React is documented as OutputFolder.<Stack>
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        Assert.IsGreaterThan(10, keys.Count, "no .tt.config keys were found");
        var missing = keys.Where(k => !text.Contains($"`{k}", StringComparison.Ordinal)).ToList();
        Assert.IsEmpty(missing, "Docs/Reference.md section 3 does not mention: " + string.Join(", ", missing));
    }
}
