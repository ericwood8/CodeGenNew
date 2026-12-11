using System.Text.RegularExpressions;

namespace CodeGenNew.Core;

public enum ColumnDefaultKind { Number, Text, Today }

/// <summary> The value the database itself gives a column that an insert leaves out (its DEFAULT), when that value is plain: a number, a text, or today for a "now" function on a date column.
/// An add form starts a new row with it in every stack, so a person sees the status, revision or language a row gets anyway (a customer status of 1, a status of 'draft').
/// A form sends every field, so the database default would never apply to a row saved from it. Anything else (an expression, a new id, a sequence) is not a default a form can show. </summary>
public sealed partial record ColumnDefault(ColumnDefaultKind Kind, string Value)
{
    /// <summary> The plain default of the column, or null. A flag keeps its own rule; a key, an identity, a computed column and a stamp the system writes get none. </summary>
    public static ColumnDefault? Of(ColumnModel column, SqlDialect dialect)
    {
        if (column.IsBooleanColumn || column.IsPrimaryKey || column.IsIdentity || column.IsComputed || column.IsAuditColumn || column.IsRowVersionColumn)
            return null;
        string? raw = Bare(column.DatabaseDefaultSql);
        if (raw is null || raw.Equals("NULL", StringComparison.OrdinalIgnoreCase))
            return null;
        if (TemplateHelpers.IsDate(column))
            return Now().IsMatch(raw) ? new(ColumnDefaultKind.Today, "") : null;
        if (Quoted().Match(raw) is { Success: true } quoted)
        {
            string text = quoted.Groups[1].Value.Replace("''", "'");
            return column.IsStringColumn ? new(ColumnDefaultKind.Text, text)
                : TemplateHelpers.IsNumber(column) && Number().IsMatch(text) ? new(ColumnDefaultKind.Number, text) : null;
        }
        if (TemplateHelpers.IsNumber(column) && Number().IsMatch(raw))
            return new(ColumnDefaultKind.Number, raw);
        // MySQL reports a text default without its quotes
        if (dialect == SqlDialect.MySql && column.IsStringColumn && !raw.Contains('('))
            return new(ColumnDefaultKind.Text, raw);
        return null;
    }

    /// <summary> The value as TypeScript. </summary>
    public string TypeScript => Kind switch
    {
        ColumnDefaultKind.Number => Value,
        ColumnDefaultKind.Text => "'" + Value.Replace("\\", "\\\\").Replace("'", "\\'") + "'",
        _ => FormModel.TodayTypeScript,
    };

    /// <summary> The value as C# for a property of the column's own type (a decimal number gets its suffix); <paramref name="date"/> is the expression of today. </summary>
    public string CSharp(ColumnModel column, string date = "DateTime.Today") => Kind switch
    {
        ColumnDefaultKind.Number => column.CSharpBase() switch
        {
            "decimal" => Value + "m",
            "float" => Value + "f",
            "double" => Value.Contains('.') ? Value : Value + ".0",
            _ => Value,
        },
        ColumnDefaultKind.Text => "\"" + Value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"",
        _ => date,
    };

    /// <summary> The text without the outer parentheses SQL Server writes and the <c>::type</c> cast PostgreSQL adds. </summary>
    private static string? Bare(string? raw)
    {
        string? text = raw?.Trim();
        while (!string.IsNullOrEmpty(text))
        {
            string before = text;
            if (text.StartsWith('(') && text.EndsWith(')') && Balanced(text[1..^1]))
                text = text[1..^1].Trim();
            text = Cast().Replace(text, "").Trim();
            if (text == before)
                break;
        }
        return text;
    }

    private static bool Balanced(string text)
    {
        int depth = 0;
        bool quoted = false;
        foreach (char c in text)
        {
            if (c == '\'') quoted = !quoted;
            else if (!quoted && c == '(') depth++;
            else if (!quoted && c == ')' && --depth < 0) return false;
        }
        return depth == 0 && !quoted;
    }

    [GeneratedRegex(@"::[a-z ]+(\(\d+(,\s*\d+)?\))?(\[\])?$", RegexOptions.IgnoreCase)]
    private static partial Regex Cast();

    [GeneratedRegex(@"^N?'((?:[^']|'')*)'$")]
    private static partial Regex Quoted();

    [GeneratedRegex(@"^-?\d+(\.\d+)?$")]
    private static partial Regex Number();

    // getdate(), sysdatetime(), getutcdate(), sysutcdatetime(), current_timestamp, current_date, now(), localtimestamp, and the same cast to a date (CONVERT([date],getdate()), CAST(GETDATE() AS date), curdate())
    [GeneratedRegex(@"^(convert\(\s*\[?date\]?\s*,\s*)?(cast\(\s*)?(getdate\(\)|getutcdate\(\)|sysdatetime\(\)|sysutcdatetime\(\)|sysdatetimeoffset\(\)|current_timestamp(\(\d*\))?|current_date|curdate\(\)|now\(\)|localtimestamp|datetime\('now'\)|date\('now'\))(\s+as\s+date\s*\))?\)?$", RegexOptions.IgnoreCase)]
    private static partial Regex Now();
}
