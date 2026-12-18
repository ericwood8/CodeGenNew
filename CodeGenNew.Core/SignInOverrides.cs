namespace CodeGenNew.Core;

/// <summary> The sign-in settings a person changes for a run or in a project file: whether the API and the UI sign in (<c>ApiAuth</c>, <c>Auth</c>), who signs people in (<c>AuthProvider</c>) and the Auth0 values. A null field is left as the
/// project has it. The Generate all dialog (a saved project) and the command-line options both go through here. </summary>
public sealed record SignInOverrides(bool? ApiSignIn = null, bool? UiSignIn = null, string? Provider = null, string? Domain = null, string? ClientId = null, string? Audience = null, int? Port = null)
{
    public bool IsEmpty => this == new SignInOverrides();

    public IReadOnlyList<KeyValuePair<string, string>> Pairs()
    {
        var pairs = new List<KeyValuePair<string, string>>();
        void Add(string key, string? value)
        {
            if (value is not null)
                pairs.Add(new(key, value.Trim()));
        }
        Add("ApiAuth", ApiSignIn is { } api ? (api ? "true" : "false") : null);
        Add("Auth", UiSignIn is { } ui ? (ui ? "true" : "false") : null);
        Add("AuthProvider", Provider);
        Add("Auth0Domain", Domain);
        Add("Auth0ClientId", ClientId);
        Add("Auth0Audience", Audience);
        Add("Auth0DesktopPort", Port?.ToString());
        return pairs;
    }

    /// <summary> The project with these values laid over it; a value that is already there changes nothing. </summary>
    public ProjectSettings ApplyTo(ProjectSettings project) => IsEmpty ? project : project.WithOverrides(Pairs());

    /// <summary> The text of a provider the way the setting spells it (Auth0 or Local), or null for text that is neither. </summary>
    public static string? ProviderFrom(string text) =>
        text.Trim().EqualsIgnoreCase(ProjectSettings.AuthProviderAuth0) ? ProjectSettings.AuthProviderAuth0
        : text.Trim().EqualsIgnoreCase(ProjectSettings.AuthProviderLocal) ? ProjectSettings.AuthProviderLocal : null;

    /// <summary> The values of a project that differ from these, as the pairs to write: what a saved project's file needs to say after the person changed them. </summary>
    public IReadOnlyList<KeyValuePair<string, string>> ChangesTo(ProjectSettings project) =>
        [.. Pairs().Where(pair => !(project.Values.TryGetValue(pair.Key, out string? current) ? current : DefaultOf(pair.Key)).Equals(pair.Value, StringComparison.OrdinalIgnoreCase))];

    // what a setting means when the file does not say it, so a value equal to it is not a change
    private static string DefaultOf(string key) => key switch
    {
        "ApiAuth" or "Auth" => "false",
        "AuthProvider" => ProjectSettings.AuthProviderAuth0,
        "Auth0DesktopPort" => ProjectSettings.DefaultAuth0DesktopPort.ToString(),
        _ => ""
    };

    /// <summary> Writes the pairs into a project file in place: a line that sets the key is replaced, a key that is not there is added at the end, and every other line (comments, other settings, the order) stays as it is. </summary>
    public static void WriteInto(string path, IEnumerable<KeyValuePair<string, string>> pairs)
    {
        var pending = pairs.ToDictionary(p => p.Key, p => p.Value, StringComparer.OrdinalIgnoreCase);
        if (pending.Count == 0)
            return;
        string text = File.ReadAllText(path);
        string newline = text.Contains("\r\n") ? "\r\n" : "\n";
        var lines = text.Split(["\r\n", "\n"], StringSplitOptions.None).ToList();
        if (lines.Count > 0 && lines[^1].Length == 0)
            lines.RemoveAt(lines.Count - 1);
        for (int i = 0; i < lines.Count; i++)
        {
            string trimmed = lines[i].TrimStart();
            int equals = trimmed.IndexOf('=');
            if (trimmed.StartsWith('#') || equals <= 0)
                continue;
            string key = trimmed[..equals].Trim();
            if (pending.Remove(key, out string? value))
                lines[i] = $"{key}={value}";
        }
        lines.AddRange(pending.Select(p => $"{p.Key}={p.Value}"));
        File.WriteAllText(path, string.Join(newline, lines) + newline);
    }
}
