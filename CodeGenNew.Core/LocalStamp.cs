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

    /// <summary> A React or Angular script expression: the local day (yyyy-MM-dd) of a <see cref="ColumnModel.IsUtcMoment"/> value; a midnight value is a typed day and is kept. </summary>
    public static string ScriptDay(string value, bool nullable) =>
        $"{value} && !{value}.includes('T00:00:00') ? new Date({Instant(value)}).toLocaleDateString('en-CA') : {value}{(nullable ? "?" : "")}.substring(0, 10)";

    /// <summary> What an Angular date pipe reads for a moment: the instant, or the typed day as it is. </summary>
    public static string AngularMoment(string value) => $"({value} && !{value}.includes('T00:00:00') ? {Instant(value)} : {value})";

    /// <summary> The C# local time of a moment; a midnight value is a typed day and is kept. </summary>
    public static string CSharpMoment(bool nullable, string value) => nullable
        ? $"({value}.HasValue && {value}.Value.TimeOfDay != TimeSpan.Zero ? DateTime.SpecifyKind({value}.Value, DateTimeKind.Utc).ToLocalTime() : {value})"
        : $"({value}.TimeOfDay != TimeSpan.Zero ? DateTime.SpecifyKind({value}, DateTimeKind.Utc).ToLocalTime() : {value})";

    /// <summary> The desktop view-model method a stamp's text is bound to (the view model holds the stored UTC digits). </summary>
    public const string DesktopMethodName = "LocalStampText";

    public const string DesktopMethod = """

    /// <summary> A creation or change date, stored in UTC, as local date and time. </summary>
    public string LocalStampText(DateTimeOffset? value) => value is { } stamp ? DateTime.SpecifyKind(stamp.DateTime, DateTimeKind.Utc).ToLocalTime().ToString("g") : "";

""";
}
