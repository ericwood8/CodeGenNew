using System.Text;

namespace CodeGenNew.Core;

/// <summary> How wide a dashboard widget must be to show its fields without cutting them off. Every front end asks the same question of the same widget: the label and the value of each point, or the label and the
/// detail of each recent row, measured in characters. The answer is a number of grid columns: 1 for a short list, up to <see cref="MaxSpan"/> for long labels or many numbers. The rule is written here once;
/// <see cref="CSharp"/> and <see cref="TypeScript"/> write it into the pages of the stacks, so a change to it is one edit and <see cref="Span"/> is what the tests check it against. </summary>
public static class DashboardPanelSize
{
    /// <summary> The characters one grid column shows on a line. </summary>
    public const int ColumnChars = 34;

    /// <summary> The most columns a widget takes. </summary>
    public const int MaxSpan = 3;

    /// <summary> A label longer than this is not allowed to widen the widget any further. </summary>
    public const int LabelCap = 44;

    /// <summary> The characters the bar of a bar list needs to be readable. </summary>
    public const int BarChars = 10;

    /// <summary> The characters between two fields on a line. </summary>
    public const int Gap = 3;

    /// <summary> A card draws its numbers about this many times as wide as its labels. </summary>
    public const int CardNumberScale = 2;

    /// <summary> The width in pixels of one grid column of the desktop dashboard. </summary>
    public const int DesktopColumnWidth = 440;

    /// <summary> The pixels one character of a label takes in a desktop bar list. </summary>
    public const int DesktopCharWidth = 8;

    /// <summary> The widest and the narrowest label column of a desktop bar list, in pixels. </summary>
    public const int DesktopLabelMin = 110;
    public const int DesktopLabelMax = 280;

    /// <summary> The width in pixels of the label column of a bar list whose longest label has <paramref name="labelChars"/> characters. </summary>
    public static int LabelPixels(int labelChars) => Math.Clamp(Math.Min(labelChars, LabelCap) * DesktopCharWidth + DesktopCharWidth, DesktopLabelMin, DesktopLabelMax);

    /// <summary> The columns a widget of <paramref name="kind"/> needs for <paramref name="fields"/>: the characters of each label and of its value (or detail). A widget with no fields takes its kind's own width. </summary>
    public static int Span(string kind, IReadOnlyList<(int Label, int Value)> fields)
    {
        int basis = kind == "recent" ? 2 : 1;
        if (fields.Count == 0)
            return basis;

        int need = kind switch
        {
            "topBy" or "breakdown" => fields.Max(f => Math.Min(f.Label, LabelCap) + f.Value) + BarChars + 2 * Gap,
            "recent" => fields.Max(f => Math.Min(f.Label, LabelCap) + f.Value) + Gap,
            "trend" => fields.Max(f => f.Label + f.Value) + Gap,
            _ => fields.Sum(f => Math.Max(f.Label, f.Value * CardNumberScale)) + (fields.Count - 1) * 2 * Gap
        };
        return Math.Clamp((need + ColumnChars - 1) / ColumnChars, basis, MaxSpan);
    }

    /// <summary> The class a web page gives a widget that spans <paramref name="span"/> columns; none for one column. </summary>
    public static string SpanClass(int span) => span > 1 ? "dash-span-" + span : "";

    /// <summary> The static class <c>DashboardPanelSize</c> for the C# front ends (Blazor, WinUI3, Uno): <c>Span(widget, format)</c>, <c>SpanClass(span)</c> and <c>LabelWidth(widget)</c> over a <c>DashboardWidgetData</c> of <see cref="DashboardWire"/>. </summary>
    public static string CSharp(string modifier, string indent)
    {
        string text = """
// How many grid columns a widget needs to show its fields whole: the longest label with its number or detail, in characters (the rule is DashboardPanelSize of the generator).
§MOD§ static class DashboardPanelSize
{
    public static int Span(DashboardWidgetData widget, Func<double?, string> format)
    {
        bool rows = widget.Kind == "recent";
        var fields = rows
            ? widget.Rows.Select(r => (Label: (r.Label ?? "").Length, Value: (r.Detail ?? "").Length)).ToList()
            : widget.Points.Select(p => (Label: (p.Label ?? "").Length, Value: format(p.Value).Length)).ToList();
        int basis = rows ? 2 : 1;
        if (fields.Count == 0)
            return basis;

        int need = widget.Kind switch
        {
            "topBy" or "breakdown" => fields.Max(f => Math.Min(f.Label, §CAP§) + f.Value) + §BAR§ + §GAP2§,
            "recent" => fields.Max(f => Math.Min(f.Label, §CAP§) + f.Value) + §GAP§,
            "trend" => fields.Max(f => f.Label + f.Value) + §GAP§,
            _ => fields.Sum(f => Math.Max(f.Label, f.Value * §SCALE§)) + (fields.Count - 1) * §GAP2§
        };
        return Math.Clamp((need + §COL§ - 1) / §COL§, basis, §MAX§);
    }

    // The class a web page gives a widget that spans more than one column.
    public static string SpanClass(int span) => span > 1 ? "dash-span-" + span : "";

    // The width in pixels of the label column of a bar list, from its longest label.
    public static int LabelWidth(DashboardWidgetData widget) =>
        Math.Clamp((widget.Points.Count == 0 ? 0 : Math.Min(widget.Points.Max(p => (p.Label ?? "").Length), §CAP§)) * §CHAR§ + §CHAR§, §LMIN§, §LMAX§);
}
""";
        string filled = text.Replace("§MOD§", modifier).Replace("§CAP§", LabelCap.ToString()).Replace("§BAR§", BarChars.ToString()).Replace("§GAP2§", (2 * Gap).ToString())
            .Replace("§GAP§", Gap.ToString()).Replace("§SCALE§", CardNumberScale.ToString()).Replace("§COL§", ColumnChars.ToString()).Replace("§MAX§", MaxSpan.ToString())
            .Replace("§CHAR§", DesktopCharWidth.ToString()).Replace("§LMIN§", DesktopLabelMin.ToString()).Replace("§LMAX§", DesktopLabelMax.ToString());
        return string.Concat(filled.Split('\n').Select(line => line.Length == 0 ? "\n" : indent + line + "\n"));
    }

    /// <summary> The TypeScript function <c>panelSpan(widget, format)</c> for React and Angular, written at <paramref name="indent"/> spaces per level. </summary>
    public static string TypeScript(int indent)
    {
        string i = new(' ', indent);
        string i2 = i + i;
        var sb = new StringBuilder();
        void Line(string text = "") => sb.Append(text).Append('\n');
        Line("// How many grid columns a widget needs to show its fields whole: the longest label with its number or detail, in characters (the rule is DashboardPanelSize of the generator).");
        Line("export function panelSpan(widget: DashboardWidgetData, format: (value: number | null) => string): number {");
        Line(i + "const rows = widget.kind === 'recent';");
        Line(i + "const fields = rows");
        Line(i2 + "? widget.rows.map((r) => ({ label: (r.label ?? '').length, value: (r.detail ?? '').length }))");
        Line(i2 + ": widget.points.map((p) => ({ label: (p.label ?? '').length, value: format(p.value).length }));");
        Line(i + "const basis = rows ? 2 : 1;");
        Line(i + "if (fields.length === 0) return basis;");
        Line(i + "let need: number;");
        Line(i + "switch (widget.kind) {");
        Line(i2 + "case 'topBy':");
        Line(i2 + $"case 'breakdown': need = Math.max(...fields.map((f) => Math.min(f.label, {LabelCap}) + f.value)) + {BarChars} + {2 * Gap}; break;");
        Line(i2 + $"case 'recent': need = Math.max(...fields.map((f) => Math.min(f.label, {LabelCap}) + f.value)) + {Gap}; break;");
        Line(i2 + $"case 'trend': need = Math.max(...fields.map((f) => f.label + f.value)) + {Gap}; break;");
        Line(i2 + $"default: need = fields.reduce((sum, f) => sum + Math.max(f.label, f.value * {CardNumberScale}), 0) + (fields.length - 1) * {2 * Gap};");
        Line(i + "}");
        Line(i + $"return Math.min(Math.max(Math.ceil(need / {ColumnChars}), basis), {MaxSpan});");
        Line("}");
        Line();
        Line("// The class a web page gives a widget that spans more than one column.");
        Line("export function spanClass(span: number): string {");
        Line(i + "return span > 1 ? `dash-span-${span}` : '';");
        Line("}");
        return sb.ToString();
    }
}
