namespace CodeGenNew.Core;

/// <summary> How a screen shows a creation or change date (<see cref="ColumnModel.IsUtcStamp"/>): the value is stored in UTC and shown in the reader's local time.
/// Only what is shown is converted; the value a screen saves back stays UTC. </summary>
public static class LocalStamp
{
    /// <summary> The format of a grid cell's date and time in the web screens, as the browser's Swedish locale writes it (2026-09-27 14:05:09), cut to the minute. </summary>
    private const string GridLocale = "sv-SE";

    /// <summary> A JavaScript or Angular template expression of the instant: the API sends the value without a zone (or with Z), and both mean UTC. </summary>
    public static string Instant(string value) => $"{value}.replace('Z', '') + 'Z'";

    /// <summary> A React grid cell's expression: local date and time to the minute, nothing for a missing value. </summary>
    public static string ReactCell(string value) => $"{value} ? new Date({Instant(value)}).toLocaleString('{GridLocale}').substring(0, 16) : ''";

    /// <summary> What an Angular date pipe reads: the instant, or null for a missing value. </summary>
    public static string AngularValue(string value) => $"({value} ? {Instant(value)} : null)";

    /// <summary> The C# local time of a DateTime expression that holds UTC; a nullable column gives a nullable result. </summary>
    public static string CSharp(ColumnModel column, string value) => column.IsNullable
        ? $"({value}.HasValue ? DateTime.SpecifyKind({value}.Value, DateTimeKind.Utc).ToLocalTime() : (DateTime?)null)"
        : $"DateTime.SpecifyKind({value}, DateTimeKind.Utc).ToLocalTime()";

    /// <summary> The desktop view-model method a stamp's text is bound to (the view model holds the stored UTC digits). </summary>
    public const string DesktopMethodName = "LocalStampText";

    public const string DesktopMethod = """

    /// <summary> A creation or change date, stored in UTC, as local date and time. </summary>
    public string LocalStampText(DateTimeOffset? value) => value is { } stamp ? DateTime.SpecifyKind(stamp.DateTime, DateTimeKind.Utc).ToLocalTime().ToString("g") : "";

""";
}
