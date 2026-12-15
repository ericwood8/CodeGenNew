namespace CodeGenNew.Core.Web;

/// <summary> What makes a generated web front end load fast, written once so every web stack (React now; Angular, Blazor and the others later) says the same thing
/// (<c>WebSpeed</c> project setting, on unless <c>WebSpeed=false</c>; Specs item 1). Nothing here is stack-specific: the React text lives in <see cref="ReactWebSpeed"/>. </summary>
public static class WebSpeed
{
    /// <summary> <c>Cache-Control</c> of the build's hashed files (a changed file has a new name, so the old one never goes stale): a year, never asked about again. </summary>
    public const string HashedFileCacheControl = "public, max-age=31536000, immutable";

    /// <summary> <c>Cache-Control</c> of the entry page (it names the current hashed files): the browser asks every time and gets a 304 when nothing changed. </summary>
    public const string EntryPageCacheControl = "no-cache";

    /// <summary> The text types a server compresses: the page, the scripts and styles, and the API's JSON lists (text/html is always compressed once compression is on). </summary>
    public static readonly IReadOnlyList<string> CompressibleTypes =
    [
        "application/javascript", "text/javascript", "text/css", "application/json", "image/svg+xml", "text/plain", "application/xml"
    ];

    /// <summary> The types as nginx's <c>gzip_types</c> wants them. </summary>
    public static string GzipTypes => string.Join(' ', CompressibleTypes);

    /// <summary> A response smaller than this is sent as it is: compressing it costs more than it saves. </summary>
    public const int CompressMinimumBytes = 1024;

    /// <summary> The styles that paint the empty page before the first script has run: no white flash, and the page already has the height and the font the app will use, so nothing
    /// moves when the app appears. These are the same values as the app's own style sheet. </summary>
    public const string CriticalCss = "html{color-scheme:light dark}body{margin:0;font-family:system-ui,sans-serif}#root{min-height:100vh}";

    /// <summary> Whether the project asks for the speed features (<c>WebSpeed</c>, on unless it says false). </summary>
    public static bool Enabled(ProjectSettings project) => project.WebSpeed;

    /// <summary> The C# that turns on response compression in an ASP.NET API (Brotli and gzip, for the text types above). A bearer-token API puts no secret into a response body that
    /// a caller did not ask for, so compressing over HTTPS is safe (the BREACH attack needs a secret reflected next to attacker-chosen text). </summary>
    public static string ApiCompressionServices(string indent = "") =>
        $"{indent}builder.Services.AddResponseCompression(options => options.EnableForHttps = true);";
}
