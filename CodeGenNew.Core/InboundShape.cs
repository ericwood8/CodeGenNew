using System.Text.Json;
using CodeGenNew.Core.Naming;

namespace CodeGenNew.Core;

/// <summary> An inbound event landing table and the columns the receiving route uses. <c>EventId</c> and <c>Source</c> are optional; the others must exist. </summary>
public sealed record InboundShape(TableModel Table, ColumnModel Key, ColumnModel Body, ColumnModel? EventId, ColumnModel? Source, ColumnModel Received, ColumnModel Processed)
{
    /// <summary> The processed column is a yes / no flag; otherwise it is a date and time that is NULL until the event is processed. </summary>
    public bool ProcessedIsFlag => Processed.IsBooleanColumn;

    /// <summary> The characters the body column holds (0 when it has no limit). </summary>
    public int BodyLength => Body.CharacterLength > 0 ? Body.CharacterLength : 0;

    /// <summary> The name of the processed column in the JSON of the API. </summary>
    public string ProcessedJson => JsonNames.Camel(Processed.Name);

    /// <summary> The table also has the write-only collect route for a browser (<c>InboundClientTables</c>). </summary>
    public bool Client { get; init; }
}
