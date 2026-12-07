using System.Globalization;
using System.Text.RegularExpressions;
using CodeGenNew.Core.Payment;
using CodeGenNew.Core.Quoting;
using CodeGenNew.Core.Shipping;

namespace CodeGenNew.Core.Api;

/// <summary> What a new row of a test needs so that a database which already holds rows takes it: a fresh number or parent where a unique index would repeat, and a value that keeps the rules the CHECK
/// constraints and the project's table shapes set. A column with no special need is left to <see cref="ApiTestPlan"/>. </summary>
internal sealed partial class ApiTestData
{
    /// <summary> A number column whose range is narrower than this keeps its ordinary sample: there is too little room to draw a free one from. </summary>
    private const long NarrowestFreeRange = 1000;
    private const long HighestFreeNumber = 2_000_000_000;

    private readonly TableModel _model;
    private readonly ProjectSettings _project;
    private readonly List<ColumnModel> _freshNumbers = [];
    private readonly List<ColumnModel> _newParents = [];
    private readonly List<ColumnModel> _unusedParents = [];
    private readonly List<ColumnModel> _otherRows = [];
    private readonly List<ColumnModel> _alsoSent = [];
    private readonly List<ColumnModel> _json = [];
    private readonly Dictionary<ColumnModel, string> _fixed = [];

    public ApiTestData(TableModel model, ProjectSettings project)
    {
        _model = model;
        _project = project;
        ReadUniqueIndexes();
        ReadChecks();
        ReadShapes();
    }

    /// <summary> The nullable columns a body sends as well, because a CHECK asks for a value. </summary>
    public IReadOnlyList<ColumnModel> AlsoSent => _alsoSent;

    /// <summary> True for a table with one row for each tenant: a test is skipped when the caller's tenant already has it. </summary>
    public bool OneRowPerTenant { get; private set; }

    /// <summary> A text column that must hold JSON, so no test writes other text to it. </summary>
    public bool IsJson(ColumnModel c) => _json.Contains(c);

    /// <summary> True for a column that needs a parent just added, because the state of an existing one may refuse the row. </summary>
    public bool NeedsNewParent(ColumnModel c) => _newParents.Contains(c);

    /// <summary> True for a column that needs a parent no row points at yet, or the unique index repeats. </summary>
    public bool NeedsUnusedParent(ColumnModel c) => _unusedParents.Contains(c);

    /// <summary> True for the second of two links that must differ: it takes another row than the first one. </summary>
    public bool NeedsOtherRow(ColumnModel c) => _otherRows.Contains(c);

    /// <summary> The C# expression of a column's value when it needs a special one; null otherwise. </summary>
    public string? Value(ColumnModel c)
    {
        if (_fixed.TryGetValue(c, out var value))
            return value;
        if (!_freshNumbers.Contains(c))
            return null;
        long high = HighestOf(c);
        return $"ApiFixture.NewKey({(high / 2).ToString(CultureInfo.InvariantCulture)}, {high.ToString(CultureInfo.InvariantCulture)})";
    }

    private long HighestOf(ColumnModel c)
    {
        long high = Math.Min(c.TypeRange.Max, HighestFreeNumber);
        return _project.RangeFor(c) is { } range ? Math.Min(high, range.Max) : high;
    }

    private ColumnModel? Column(string name) => _model.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(name) || c.DbName.EqualsIgnoreCase(name));

    private bool IsLink(ColumnModel c) => _model.ForeignKeys.Any(f => f.ReferencingColumns.Count == 1 && f.ReferencingColumns[0] == c.Name && f.ReferencedTable != _model.TableName);

    private bool IsTenant(ColumnModel c) => _project.TenantTable is not null && c.Name.EqualsIgnoreCase(_project.TenantColumn);

    private void ReadUniqueIndexes()
    {
        foreach (var index in _model.Indexes.Where(i => i.IsUnique))
        {
            var columns = index.Columns.Select(Column).OfType<ColumnModel>().ToList();
            if (columns.Count != index.Columns.Count || columns.Any(c => c.IsPrimaryKey))
                continue;
            if (columns is [var only] && IsTenant(only))
            {
                OneRowPerTenant = true;
                continue;
            }
            var own = columns.Where(c => !IsTenant(c)).ToList();
            if (own.FirstOrDefault(c => c.IsIntegerColumn && !IsLink(c) && HighestOf(c) >= NarrowestFreeRange) is { } number)
                _freshNumbers.Add(number);
            else if (own.Count > 0 && own.All(IsLink))
                _unusedParents.Add(own[0]);
        }
    }

    private void ReadChecks()
    {
        foreach (var check in _model.CheckConstraints)
        {
            string text = Plain(check.Definition);
            if (JsonCheck().Match(text) is { Success: true } json && Column(json.Groups["a"].Value) is { } holds)
            {
                _json.Add(holds);
                _fixed[holds] = ApiSampleValues.Json("{}");
            }
            else if (DiffersCheck().Match(text) is { Success: true } differs && Column(differs.Groups["a"].Value) is { } first && Column(differs.Groups["b"].Value) is { } second
                     && IsLink(first) && IsLink(second))
            {
                _otherRows.Add(second);
            }
            else if (OneOfCheck().Match(text) is { Success: true } one && Column(one.Groups["a"].Value) is { } left && Column(one.Groups["b"].Value) is { } right)
            {
                Send(IsTenant(left) ? right : left);
            }
            else if (ZeroOrGivenCheck().Match(text) is { Success: true } given && Column(given.Groups["b"].Value) is { } needed)
            {
                Send(needed);
            }
        }
        ReadSums();
    }

    // a total a CHECK works out from other columns; one total can be a part of the next, so the pass is repeated
    private void ReadSums()
    {
        var sums = _model.CheckConstraints.Select(c => SumCheck().Match(Plain(c.Definition))).Where(m => m.Success).ToList();
        for (int pass = 0; pass < sums.Count; pass++)
            foreach (var sum in sums)
                if (Column(sum.Groups["a"].Value) is { } total && Column(sum.Groups["b"].Value) is { } first && Number(first) is { } result)
                {
                    foreach (Match term in TermText().Matches(sum.Groups["rest"].Value))
                        result += (term.Groups["sign"].Value == "-" ? -1 : 1) * (Column(term.Groups["name"].Value) is { } part && Number(part) is { } value ? value : double.NaN);
                    if (!double.IsNaN(result))
                        _fixed[total] = TemplateHelpers.Num(result);
                }
    }

    private void Send(ColumnModel c)
    {
        if (c.IsNullable && !_alsoSent.Contains(c))
            _alsoSent.Add(c);
    }

    // the number a body holds for a column it always sends; null when it sends none
    private double? Number(ColumnModel c) =>
        !c.IsNullable && double.TryParse(_fixed.GetValueOrDefault(c) ?? c.ValidExample(_project, _model.TableName), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : null;

    private void ReadShapes()
    {
        // QuoteTables: a new quote is a draft (accepted and superseded are reached by accepting and revising), and a new line goes on a new quote, since an old one may be closed
        if (QuotePlan.ForQuote(_model, _project) is { } quote && Column(quote.Status.Name) is { } status)
            _fixed[status] = ApiSampleValues.Json(QuotePlan.Draft);
        if (QuotePlan.ForLine(_model, _project) is { } line && Column(line.Quote.LineQuote.Name) is { } header)
            _newParents.Add(header);

        // InstallmentTables: the due dates of a document run in the order of its installments, so a new one goes on a new document
        if (PaymentPlan.InstallmentFor(_model, _project) is { } installment && Column(installment.Document.Name) is { } document)
            _newParents.Add(document);

        // ShipmentTables: a shipment holds only lines of its own order. A new shipment and a new line both take the first order, and the new line has all of its quantity left
        if (ShipmentPlan.IsItem(_model.TableName, _project))
            foreach (var shape in ShipmentPlan.Entries(_project).Where(e => e.Item.EqualsIgnoreCase(_model.TableName)).Take(1))
                foreach (var link in _model.Columns.Where(c => IsLink(c) && !IsTenant(c)))
                    _newParents.Add(link);
    }

    // the CHECK as plain words: no brackets, quotes, parentheses or casts, so one pattern reads every database's way of writing it
    private static string Plain(string definition)
    {
        string text = CastText().Replace(definition, " ");
        text = BracketText().Replace(text, " ");
        text = SpaceText().Replace(text, " ").Trim();
        return text.StartsWith("CHECK ", StringComparison.OrdinalIgnoreCase) ? text["CHECK ".Length..] : text;
    }

    [GeneratedRegex(@"::\s*[a-z_]+( varying)?(\[\])?", RegexOptions.IgnoreCase)]
    private static partial Regex CastText();

    [GeneratedRegex("""[\[\]`"()]""")]
    private static partial Regex BracketText();

    [GeneratedRegex(@"\s+")]
    private static partial Regex SpaceText();

    [GeneratedRegex(@"^(isjson|json_valid) (?<a>\w+)( ?= ?1)?$", RegexOptions.IgnoreCase)]
    private static partial Regex JsonCheck();

    [GeneratedRegex(@"^(?<a>\w+) ?(<>|!=) ?(?<b>\w+)$")]
    private static partial Regex DiffersCheck();

    [GeneratedRegex(@"^(?<a>\w+) is null and (?<b>\w+) is not null or (\k<b> is null and \k<a> is not null|\k<a> is not null and \k<b> is null)$", RegexOptions.IgnoreCase)]
    private static partial Regex OneOfCheck();

    [GeneratedRegex(@"^\w+ ?= ?0(\.0+)? or (?<b>\w+) is not null$", RegexOptions.IgnoreCase)]
    private static partial Regex ZeroOrGivenCheck();

    [GeneratedRegex(@"^(?<a>\w+) ?= ?(?<b>\w+)(?<rest>( ?[+-] ?\w+)+)$")]
    private static partial Regex SumCheck();

    [GeneratedRegex(@"(?<sign>[+-]) ?(?<name>\w+)")]
    private static partial Regex TermText();
}
