using System.Globalization;
using System.Text;
using CodeGenNew.Core.Naming;
using CodeGenNew.Core.Python;
using CodeGenNew.Core.Rust;
using CodeGenNew.Core.Approval;

namespace CodeGenNew.Core;

/// <summary> How a gate or guard compares: the operators of the small rule language. </summary>
public enum GateOperator { Equal, NotEqual, Less, LessOrEqual, Greater, GreaterOrEqual, In }

/// <summary> One comparison of a rule: a column of the gated table (<see cref="Via"/> null) or of a parent reached through one foreign key, and the value or values it is compared with.
/// The values are normalised text: <c>true</c> / <c>false</c>, a number in invariant form, or the characters of a text. </summary>
public sealed record GateTerm(TableModel Table, ForeignKeyModel? Via, ColumnModel Column, GateOperator Operator, IReadOnlyList<string> Values)
{
    /// <summary> The values as a message says them: <c>2</c>, <c>2, 3, 4</c>, <c>anything but 1</c>, <c>a value &gt; 1</c>. </summary>
    public string ValueWords(Func<GateTerm, string, string>? say = null)
    {
        say ??= (_, value) => value;
        string First() => say(this, Values[0]);
        return Operator switch
        {
            GateOperator.Equal or GateOperator.In => string.Join(", ", Values.Select(v => say(this, v))),
            GateOperator.NotEqual => "anything but " + First(),
            GateOperator.Less => "a value < " + First(),
            GateOperator.LessOrEqual => "a value <= " + First(),
            GateOperator.Greater => "a value > " + First(),
            _ => "a value >= " + First()
        };
    }

    /// <summary> The foreign key of the term's column when its values are ids of a lookup row (a status table), so a message can say the name instead of the id; else null. Only
    /// whole-number ids compared with <c>=</c>, <c>&lt;&gt;</c> or <c>in</c> are named. </summary>
    public ForeignKeyModel? NamedBy => Operator is GateOperator.Equal or GateOperator.NotEqual or GateOperator.In && Column.IsIntegerColumn && Values.All(v => int.TryParse(v, out _))
        ? Table.ForeignKeys.FirstOrDefault(fk => fk.ReferencingColumns.Count == 1 && fk.ReferencingColumns[0].EqualsIgnoreCase(Column.Name))
        : null;

    /// <summary> The words of the comparison for a message: <c>Customer Status Id = 2</c>. </summary>
    public string Words(Func<GateTerm, string, string>? say = null)
    {
        string column = GateCode.Words(Column);
        string parent = ScreenNames.Words(ScreenNames.BaseName(Table.TableName));
        string name = Via is null || column.StartsWith(parent, StringComparison.OrdinalIgnoreCase) ? column : parent + " " + column;
        string symbol = Operator switch { GateOperator.Equal => "=", GateOperator.NotEqual => "<>", GateOperator.Less => "<", GateOperator.LessOrEqual => "<=", GateOperator.Greater => ">", GateOperator.GreaterOrEqual => ">=", _ => "in" };
        return $"{name} {symbol} {string.Join(", ", Values.Select(v => say is null ? v : say(this, v)))}";
    }
}

/// <summary> Terms joined by <c>and</c> and <c>or</c> (<c>and</c> binds tighter): a list of alternatives, each a list of terms that must all hold. </summary>
public sealed record GatePredicate(IReadOnlyList<IReadOnlyList<GateTerm>> AnyOf)
{
    public IEnumerable<GateTerm> Terms => AnyOf.SelectMany(all => all);
    public string Words(Func<GateTerm, string, string>? say = null) => string.Join(" or ", AnyOf.Select(all => string.Join(" and ", all.Select(t => t.Words(say)))));
}

/// <summary> A named column may not change to certain values while the <see cref="When"/> condition holds, unless <see cref="Unless"/> holds. A new row always starts as <see cref="Start"/> when that is given. </summary>
public sealed record ChangeGate(TableModel Table, ColumnModel Column, GateTerm To, GatePredicate When, GatePredicate? Unless, string? Start, string? Message, string Text, bool RequiresApproval = false, string? Exempt = null)
{
    /// <summary> The exemption as a message says it: the <c>unless</c> condition, and <c>approved</c> when the row's latest request (RowApprovals) was approved; null when there is none. </summary>
    private string? UnlessWords(Func<GateTerm, string, string>? say) =>
        Unless is null && !RequiresApproval && Exempt is null ? null : string.Join(" or ", new[] { Unless?.Words(say), RequiresApproval ? "the row is approved" : null, Exempt is null ? null : $"the caller has the {Exempt} permission" }.Where(w => w is not null));

    /// <summary> What the gate says in a comment: <c>not to 2, 3 while Customer Status = 2 unless Customer Ignore Bad Status = true</c>. </summary>
    public string Description => $"not to {To.ValueWords()} while {When.Words()}" + (UnlessWords(null) is { } unlessWords ? $" unless {unlessWords}" : "");

    /// <summary> The sentence of the 409 answer: the rule's own <c>message</c>, else one made from the rule. </summary>
    public string RefusalText => Message ?? RefusalWith(null);

    /// <summary> The default sentence with each value passed through <paramref name="say"/> (which may name a lookup row instead of its id); the project's own <c>message</c> is not used. </summary>
    public string RefusalWith(Func<GateTerm, string, string>? say) =>
        $"{GateCode.Words(Column)} cannot change to {To.ValueWords(say)} while {When.Words(say)}" + (UnlessWords(say) is { } unlessWords ? $" unless {unlessWords}" : "") + ".";

    /// <summary> Every term of the default sentence that can be said as a name: the new values and the conditions. </summary>
    public IReadOnlyList<GateTerm> NamedTerms => new[] { To }.Concat(When.Terms).Concat(Unless?.Terms ?? []).Where(t => t.NamedBy is not null).ToList();

    /// <summary> The sentence of the 400 answer for a new row that does not start as <see cref="Start"/>; null when the rule has no start. </summary>
    public string? StartRefusal => Start is null ? null : $"A new {Labels.Words(Table.TableName)} always starts with {GateCode.Words(Column)} = {Start}.";

    /// <summary> The terms of <see cref="When"/> and <see cref="Unless"/> that read a column of a parent row, in the order the rule names them. </summary>
    public IReadOnlyList<GateTerm> ParentTerms => When.Terms.Concat(Unless?.Terms ?? []).Where(t => t.Via is not null).ToList();

    /// <summary> The parent rows the conditions read, one per foreign key (in the order the rule first names it), with the distinct columns read from each. </summary>
    public IReadOnlyList<ParentRead> ParentReads => ParentTerms.GroupBy(t => t.Via!.ReferencingColumns[0], StringComparer.OrdinalIgnoreCase)
        .Select(g => new ParentRead(g.First().Via!, g.First().Table, g.Select(t => t.Column).DistinctBy(c => c.Name).ToList())).ToList();
}

/// <summary> A parent row a gate's condition reads: the foreign key that reaches it, the table that holds it and the columns read. </summary>
public sealed record ParentRead(ForeignKeyModel Via, TableModel Holder, IReadOnlyList<ColumnModel> Columns);

/// <summary> Only a person whose row in the user table has the yes/no column <see cref="By"/> set (or an administrator) may change the column. The optional stamp columns say who did it and when. </summary>
public sealed record ColumnGuard(TableModel Table, ColumnModel Column, TableModel UserTable, ColumnModel? By, ColumnModel? StampBy, ColumnModel? StampOn, string Text, string? Permission = null)
{
    /// <summary> What lets a person change the column: the user table's flag, or (<c>by @edit_billing</c>, with PermissionTables) a permission in the token. </summary>
    public string Holder => Permission is null ? $"{UserTable.TableName}.{By!.Name}" : $"the {Permission} permission";

    /// <summary> What the guard says in a comment: <c>only a person with Employee.IsManager (or an administrator) changes it</c>. </summary>
    public string Description => $"only a person with {Holder} (or an administrator) changes it";

    /// <summary> The sentence of the 403 answer. </summary>
    public string RefusalText => Permission is null
        ? $"Only a person with {By!.CaseWords} set on {Labels.Words(UserTable.TableName)} (or an administrator) may change {Column.CaseWords}."
        : $"Only a person with the {Permission} permission (or an administrator) may change {Column.CaseWords}.";

    /// <summary> The user table's column that holds the sign-in name the guard looks the caller up by. </summary>
    public ColumnModel UserNameColumn(ProjectSettings project) => CodeGenNew.Core.UserTable.ResolveTable(UserTable, project).Plan!.UserName;
}

/// <summary> One check of a table's gates and guards, in the order the API runs them: every guard first (it may stamp the row), then every gate. </summary>
public sealed record GateCheck(ColumnGuard? Guard, ChangeGate? Gate, FlagStamp? Stamp = null);

/// <summary> The gates and guards of one table, and the checks they make. </summary>
public sealed record GatedTable(TableModel Table, IReadOnlyList<ChangeGate> Gates, IReadOnlyList<ColumnGuard> Guards, IReadOnlyList<FlagStamp>? Stamps = null)
{
    /// <summary> The guards, then the gates: the order every emitter writes the checks in. </summary>
    public IReadOnlyList<GateCheck> Checks => [.. Guards.Select(g => new GateCheck(g, null)), .. (Stamps ?? []).Select(s => new GateCheck(null, null, s)), .. Gates.Select(g => new GateCheck(null, g))];
}

/// <summary> A guarded column as a screen sees it: the column, its JSON name (the key of the guards answer), the sentence shown instead of the control and the columns the server stamps (shown as text). </summary>
public sealed record GuardHint(string Column, string Json, string Note, IReadOnlyList<string> Stamps);

/// <summary> The gates and guards a project names (<c>ChangeGates</c>, <c>GuardedColumns</c>), checked against the schema. A rule that does not fit is a sentence in <see cref="Problems"/>, never a half-built rule. </summary>
public sealed partial record GatePlan(IReadOnlyList<ChangeGate> Gates, IReadOnlyList<ColumnGuard> Guards, IReadOnlyList<string> Problems, IReadOnlyList<FlagStamp>? Stamps = null)
{
    /// <summary> Splits a setting into its rules (separated by <c>|</c>) without reading the schema. </summary>
    public static IReadOnlyList<string> RulesOf(string? setting) => setting is null ? [] : SplitOutsideQuotes(setting, '|').Where(r => r.Length > 0).ToList();

    /// <summary> The table a rule names first (<c>SalesInvoice.InvoiceStatusId; to ...</c> is SalesInvoice), found without reading the schema; null for a rule with no table. </summary>
    public static string? TableOf(string rule)
    {
        string first = SplitOutsideQuotes(rule, ';')[0];
        int dot = first.IndexOf('.');
        return dot > 0 ? first[..dot].Trim() : null;
    }

    /// <summary> True when the project names a gate or a guard for <paramref name="table"/>. Answered from the settings alone, so a per-table template can ask it. </summary>
    public static bool HasRules(ProjectSettings project, TableModel table) => HasRules(project, table.TableName);

    /// <summary> The same, for a table known only by name. </summary>
    public static bool HasRules(ProjectSettings project, string table) =>
        project.ApiAuth && (RulesOf(project.ChangeGates).Concat(RulesOf(project.GuardedColumns)).Any(rule => TableOf(rule) is { } name && name.EqualsIgnoreCase(table)) || FlagStamps.Names(project, table));

    /// <summary> The guarded columns of <paramref name="table"/> as a screen needs them, read from the settings alone: the column, the sentence shown in place of the control, and the columns the server stamps.
    /// A rule that does not name a column of the table is left out (API_Gates reports it). </summary>
    public static IReadOnlyList<GuardHint> GuardsOf(ProjectSettings project, TableModel table)
    {
        var hints = new List<GuardHint>();
        if (!project.ApiAuth)
            return hints;
        foreach (string rule in RulesOf(project.GuardedColumns))
        {
            var clauses = SplitOutsideQuotes(rule, ';');
            string[] first = clauses[0].Split('.', 2, StringSplitOptions.TrimEntries);
            if (first.Length != 2 || !first[0].EqualsIgnoreCase(table.TableName) || table.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(first[1])) is not { } column)
                continue;
            string by = "", stampBy = "", stampOn = "";
            foreach (string clause in clauses.Skip(1))
            {
                var (keyword, text) = Keyword(clause);
                if (keyword == "by") by = text.Contains('.') ? text[(text.IndexOf('.') + 1)..].Trim() : text;
                else if (keyword == "stampby") stampBy = text;
                else if (keyword == "stampon") stampOn = text;
            }
            var stamps = new[] { stampBy, stampOn }.Where(n => n.Length > 0 && table.Columns.Any(c => c.Name.EqualsIgnoreCase(n))).ToList();
            hints.Add(new GuardHint(column.Name, JsonNames.Camel(column.Name), GuardNote(by), stamps));
        }
        return hints;
    }

    /// <summary> The sentence a screen shows in place of a guarded control: <c>Only a manager can change this.</c> for <c>IsManager</c>, else <c>Only people with Can Approve can change this.</c>. </summary>
    public static string GuardNote(string byColumn)
    {
        string words = Labels.Words(byColumn);
        return words.StartsWith("Is ", StringComparison.OrdinalIgnoreCase) && words.Length > 3
            ? $"Only a {words[3..].ToLowerInvariant()} can change this."
            : $"Only people with {words} can change this.";
    }

    public bool ForTable(TableModel table) => Gates.Any(g => g.Table == table) || Guards.Any(g => g.Table == table) || (Stamps ?? []).Any(s => s.Table == table);

    /// <summary> The tables that have a gate or a guard, by name, each with its rules: the list every emitter loops over. </summary>
    public IReadOnlyList<GatedTable> Tables => Gates.Select(g => g.Table).Concat(Guards.Select(g => g.Table)).Concat((Stamps ?? []).Select(s => s.Table)).Distinct()
        .OrderBy(t => t.TableName, StringComparer.OrdinalIgnoreCase)
        .Select(t => new GatedTable(t, Gates.Where(g => g.Table == t).ToList(), Guards.Where(g => g.Table == t).ToList(), (Stamps ?? []).Where(s => s.Table == t).ToList())).ToList();

    /// <summary> The tables the checks read without gating them: the parents a condition reads and the user tables the guards look callers up in. </summary>
    public IReadOnlyList<TableModel> HolderTables => Gates.SelectMany(g => g.ParentTerms).Select(t => t.Table).Concat(Guards.Select(g => g.UserTable))
        .Where(t => !Tables.Any(g => g.Table == t)).Distinct().ToList();

    /// <summary> Whether a guard's stamp-on column is a date, or a date and time: what a Python file needs to import. </summary>
    public bool StampsDate => Guards.Any(g => g.StampOn is { IsDateOnlyColumn: true });
    public bool StampsDateTime => Guards.Any(g => g.StampOn is { } on && !on.IsDateOnlyColumn);

    /// <summary> The rules that fit the schema, and a sentence for each one that does not. </summary>
    public static GatePlan Resolve(DatabaseModel database, ProjectSettings project)
    {
        var gates = new List<ChangeGate>();
        var guards = new List<ColumnGuard>();
        var problems = new List<string>();
        var rules = RulesOf(project.ChangeGates).Select(r => (Setting: "ChangeGates", Rule: r)).Concat(RulesOf(project.GuardedColumns).Select(r => (Setting: "GuardedColumns", Rule: r))).ToList();
        var stamps = project.ApiAuth ? database.Tables.SelectMany(t => FlagStamps.For(t, project)).ToList() : [];
        problems.AddRange(FlagStamps.Problems(database, project));
        if (rules.Count == 0)
            return new GatePlan(gates, guards, problems, stamps);
        if (!project.ApiAuth)
            return new GatePlan(gates, guards, ["ChangeGates and GuardedColumns need ApiAuth=true: a rule about who may change a value needs to know who is asking."], stamps);

        var apiTables = database.AspNetApiTables(project);
        foreach (var (setting, rule) in rules)
        {
            if (setting == "ChangeGates")
            {
                var (gate, problem) = ParseGate(rule, database, project, apiTables);
                if (gate is not null) gates.Add(gate); else problems.Add($"{setting}: \"{rule}\": {problem}");
            }
            else
            {
                var (guard, problem) = ParseGuard(rule, database, project, apiTables);
                if (guard is not null) guards.Add(guard); else problems.Add($"{setting}: \"{rule}\": {problem}");
            }
        }

        foreach (var table in gates.Select(g => g.Table).Concat(guards.Select(g => g.Table)).Distinct())
            if (UserTable.IsUserTable(table, project))
                problems.Add($"{table.TableName} is the user table; its own rules (credentials, administrators) cannot be combined with a gate or a guard.");
        foreach (var gate in gates.Where(g => g.RequiresApproval && !project.RowApprovals.Any(t => t.EqualsIgnoreCase(g.Table.TableName))))
            problems.Add($"ChangeGates: {gate.Table.TableName}.{gate.Column.Name} has 'approval' but {gate.Table.TableName} is not in RowApprovals.");
        if (gates.Any(g => g.RequiresApproval && project.RowApprovals.Any(t => t.EqualsIgnoreCase(g.Table.TableName))))
        {
            var approvals = ApprovalPlan.Resolve(database, project);
            foreach (var gate in gates.Where(g => g.RequiresApproval && !approvals.Tables.Any(a => a.Table == g.Table)))
                problems.Add($"ChangeGates: {gate.Table.TableName}.{gate.Column.Name} has 'approval' but the approval of {gate.Table.TableName} is not set up: " + (approvals.Problems.Count > 0 ? string.Join(" ", approvals.Problems) : "see RowApprovals."));
        }
        foreach (var duplicate in gates.GroupBy(g => (g.Table, g.Column)).Where(g => g.Count() > 1))
            problems.Add($"ChangeGates names {duplicate.Key.Table.TableName}.{duplicate.Key.Column.Name} more than once.");
        foreach (var duplicate in guards.GroupBy(g => (g.Table, g.Column)).Where(g => g.Count() > 1))
            problems.Add($"GuardedColumns names {duplicate.Key.Table.TableName}.{duplicate.Key.Column.Name} more than once.");
        return new GatePlan(gates, guards, problems, stamps);
    }

    // ChangeGates: SalesInvoice.InvoiceStatusId; to 2,3,4,5,6; exempt @override_status; when Customer.CustomerStatusId=2; unless Customer.IgnoreBadStatus=1; start 1; message "Customer is in bad standing."
    private static (ChangeGate? Gate, string? Problem) ParseGate(string rule, DatabaseModel database, ProjectSettings project, List<TableModel> apiTables)
    {
        var clauses = SplitOutsideQuotes(rule, ';');
        if (FindColumn(clauses[0], database, apiTables, out var table, out var column) is { } where)
            return (null, where);
        if (column!.IsComputed || table!.PrimaryKeyColumns.Any(k => k.Name == column.Name))
            return (null, $"{table!.TableName}.{column.Name} is a key or a computed column; a gate watches an ordinary column.");

        GateTerm? to = null;
        GatePredicate? when = null, unless = null;
        string? start = null, message = null;
        bool approval = false;
        string? exempt = null;
        foreach (string clause in clauses.Skip(1))
        {
            var (keyword, rest) = Keyword(clause);
            switch (keyword)
            {
                case "to":
                    if (ParseTerm("it " + (rest.StartsWith('<') || rest.StartsWith('>') || rest.StartsWith('=') ? "" : "in ") + rest, table, column, out to, forOwnColumn: true) is { } toProblem)
                        return (null, "to: " + toProblem);
                    break;
                case "when" or "unless":
                    var parsed = ParsePredicate(rest, database, table, out var predicate);
                    if (parsed is not null)
                        return (null, keyword + ": " + parsed);
                    if (keyword == "when") when = predicate; else unless = predicate;
                    break;
                case "start":
                    if (NormalizeValue(column, Unquote(rest), out start) is { } startProblem)
                        return (null, "start: " + startProblem);
                    break;
                case "message":
                    message = Unquote(rest);
                    break;
                case "approval":
                    approval = true;
                    break;
                case "exempt":
                    if (!rest.StartsWith(PermissionPlan.Marker) || rest.Length == PermissionPlan.Marker.Length || !PermissionTables.IsConfigured(project))
                        return (null, "exempt: 'exempt @permission' needs PermissionTables: the permission is read from the token.");
                    exempt = rest[PermissionPlan.Marker.Length..].Trim();
                    break;
                default:
                    return (null, $"'{clause.Trim()}' is not to, when, unless, exempt, start, approval or message.");
            }
        }
        if (to is null)
            return (null, "it needs 'to', the values the column may not change to (to 2,3,4 or to > 1).");
        if (when is null)
            return (null, "it needs 'when', the condition that holds the change (when Customer.CustomerStatusId=2).");
        return (new ChangeGate(table!, column, to, when, unless, start, message, rule, approval, exempt), null);
    }

    // GuardedColumns: Customer.IgnoreBadStatus; by Employee.IsManager; stampBy IgnoreBadStatusBy; stampOn IgnoreBadStatusOn
    private static (ColumnGuard? Guard, string? Problem) ParseGuard(string rule, DatabaseModel database, ProjectSettings project, List<TableModel> apiTables)
    {
        var clauses = SplitOutsideQuotes(rule, ';');
        if (FindColumn(clauses[0], database, apiTables, out var table, out var column) is { } where)
            return (null, where);
        if (column!.IsComputed || table!.PrimaryKeyColumns.Any(k => k.Name == column.Name))
            return (null, $"{table!.TableName}.{column.Name} is a key or a computed column; a guard protects an ordinary column.");
        if (!(column.IsBooleanColumn || column.IsIntegerColumn || column.IsNumericColumn || column.IsMoneyColumn || column.IsStringColumn))
            return (null, $"{table.TableName}.{column.Name} is not a yes/no, number or text column.");

        string? byText = null, stampByText = null, stampOnText = null;
        foreach (string clause in clauses.Skip(1))
        {
            var (keyword, rest) = Keyword(clause);
            switch (keyword)
            {
                case "by": byText = rest; break;
                case "stampby": stampByText = rest; break;
                case "stampon": stampOnText = rest; break;
                default: return (null, $"'{clause.Trim()}' is not by, stampBy or stampOn.");
            }
        }
        if (byText is null)
            return (null, "it needs 'by', the yes/no column of the user table that lets a person change it (by Employee.IsManager).");
        if (project.UserTable is not { } userTableName)
            return (null, "a guard reads the user table: set UserTable.");
        var userTable = database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(userTableName));
        if (userTable is null)
            return (null, $"UserTable names {userTableName}, which is not a table of the database.");
        ColumnModel? by = null;
        string? permission = null;
        if (byText.StartsWith(PermissionPlan.Marker))
        {
            permission = byText[PermissionPlan.Marker.Length..].Trim();
            if (permission.Length == 0 || !PermissionTables.IsConfigured(project))
                return (null, "'by @permission' needs PermissionTables: the permission is read from the token.");
        }
        else
        {
            string[] parts = byText.Split('.', 2, StringSplitOptions.TrimEntries);
            if (parts.Length != 2 || !parts[0].EqualsIgnoreCase(userTable.TableName))
                return (null, $"'by {byText}' must name a column of the user table ({userTable.TableName}.Column).");
            by = userTable.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(parts[1]));
            if (by is null)
                return (null, $"{userTable.TableName} has no column {parts[1]}.");
            if (!by.IsBooleanColumn)
                return (null, $"{userTable.TableName}.{by.Name} must be a yes/no column.");
        }

        ColumnModel? stampBy = null, stampOn = null;
        if (stampByText is not null)
        {
            stampBy = table.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(stampByText));
            if (stampBy is null || !stampBy.IsStringColumn)
                return (null, $"stampBy {stampByText} must be a text column of {table.TableName}.");
        }
        if (stampOnText is not null)
        {
            stampOn = table.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(stampOnText));
            if (stampOn is null || !stampOn.IsDateColumn)
                return (null, $"stampOn {stampOnText} must be a date column of {table.TableName}.");
        }
        return (new ColumnGuard(table, column, userTable, by, stampBy, stampOn, rule, permission), null);
    }

    private static string? FindColumn(string text, DatabaseModel database, List<TableModel> apiTables, out TableModel? table, out ColumnModel? column)
    {
        table = null;
        column = null;
        string[] parts = text.Split('.', 2, StringSplitOptions.TrimEntries);
        if (parts.Length != 2 || parts[0].Length == 0 || parts[1].Length == 0)
            return $"'{text.Trim()}' is not Table.Column.";
        table = database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(parts[0]));
        if (table is null)
            return $"{parts[0]} is not a table of the database.";
        if (!apiTables.Contains(table))
            return $"{table.TableName} has no generated API (a gate or guard is checked in the API).";
        column = table.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(parts[1]));
        return column is null ? $"{table.TableName} has no column {parts[1]}." : null;
    }

    private static (string Keyword, string Text) Keyword(string clause)
    {
        string text = clause.Trim();
        int space = text.IndexOf(' ');
        return space < 0 ? (text.ToLowerInvariant(), "") : (text[..space].ToLowerInvariant(), text[(space + 1)..].Trim());
    }

    // ----- predicates

    private static string? ParsePredicate(string text, DatabaseModel database, TableModel table, out GatePredicate? predicate)
    {
        predicate = null;
        var alternatives = new List<IReadOnlyList<GateTerm>>();
        foreach (string orPart in SplitWord(text, "or"))
        {
            var all = new List<GateTerm>();
            foreach (string andPart in SplitWord(orPart, "and"))
            {
                if (ParseTermWithPath(andPart, database, table, out var term) is { } problem)
                    return problem;
                all.Add(term!);
            }
            alternatives.Add(all);
        }
        predicate = new GatePredicate(alternatives);
        return null;
    }

    private static string? ParseTermWithPath(string text, DatabaseModel database, TableModel table, out GateTerm? term)
    {
        term = null;
        var match = QualifiedComparison().Match(text.Trim());
        if (!match.Success)
            return $"'{text.Trim()}' is not Column = value, Parent.Column = value, or a comparison with <>, <, >, <=, >= or in.";
        TableModel holder = table;
        ForeignKeyModel? via = null;
        if (match.Groups["parent"].Success)
        {
            string parentName = match.Groups["parent"].Value;
            var candidates = table.ForeignKeys.Where(fk => fk.ReferencedTable.EqualsIgnoreCase(parentName) && fk.ReferencingColumns.Count == 1 && fk.ReferencedColumns.Count == 1).ToList();
            if (candidates.Count == 0)
                return $"{table.TableName} has no single-column foreign key to {parentName}; a rule reads a column of the row or of a parent one foreign key away.";
            if (candidates.Count > 1)
                return $"{table.TableName} has {candidates.Count} foreign keys to {parentName} ({string.Join(", ", candidates.Select(c => c.ReferencingColumns[0]))}); a rule cannot tell which one is meant.";
            via = candidates[0];
            holder = database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(via.ReferencedTable) && t.SchemaName.EqualsIgnoreCase(via.ReferencedSchema)) ?? database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(via.ReferencedTable))!;
            if (holder is null)
                return $"{parentName} is not a table of the database.";
        }
        var column = holder.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(match.Groups["column"].Value));
        if (column is null)
            return $"{holder.TableName} has no column {match.Groups["column"].Value}.";
        string op = match.Groups["op"].Value.Trim().ToLowerInvariant();
        return ParseTerm($"{column.Name} {op} {match.Groups["value"].Value.Trim()}", holder, column, out term, forOwnColumn: false, via);
    }

    // "it in 2,3" / "it > 1" / "Status = 2": the operator and the values, checked against the column's type
    private static string? ParseTerm(string text, TableModel holder, ColumnModel column, out GateTerm? term, bool forOwnColumn, ForeignKeyModel? via = null)
    {
        term = null;
        var match = PlainComparison().Match(text.Trim());
        if (!match.Success)
            return $"'{text.Trim()}' is not an operator and a value.";
        var op = match.Groups["op"].Value.ToLowerInvariant() switch
        {
            "=" => GateOperator.Equal, "<>" => GateOperator.NotEqual, "<" => GateOperator.Less, "<=" => GateOperator.LessOrEqual,
            ">" => GateOperator.Greater, ">=" => GateOperator.GreaterOrEqual, _ => GateOperator.In
        };
        var values = new List<string>();
        foreach (string raw in op == GateOperator.In ? SplitOutsideQuotes(match.Groups["value"].Value, ',') : [match.Groups["value"].Value.Trim()])
        {
            if (NormalizeValue(column, Unquote(raw), out string? value) is { } problem)
                return problem;
            values.Add(value!);
        }
        if (op is GateOperator.Less or GateOperator.LessOrEqual or GateOperator.Greater or GateOperator.GreaterOrEqual && !(column.IsIntegerColumn || column.IsNumericColumn || column.IsMoneyColumn))
            return $"{column.Name} is not a number; use = <> or in.";
        if (op is GateOperator.Equal or GateOperator.NotEqual or GateOperator.Less or GateOperator.LessOrEqual or GateOperator.Greater or GateOperator.GreaterOrEqual && values.Count != 1)
            return "that operator takes one value.";
        term = new GateTerm(holder, via, column, op, values);
        return null;
    }

    /// <summary> The value as the rules keep it, or why the column cannot hold it. </summary>
    private static string? NormalizeValue(ColumnModel column, string text, out string? value)
    {
        value = null;
        if (column.IsBooleanColumn)
        {
            value = text.ToLowerInvariant() switch { "1" or "true" or "yes" => "true", "0" or "false" or "no" => "false", _ => null };
            return value is null ? $"{column.Name} is a yes/no column: use 1 or 0 (or true or false), not '{text}'." : null;
        }
        if (column.IsIntegerColumn || column.IsNumericColumn || column.IsMoneyColumn)
        {
            if (!decimal.TryParse(text, NumberStyles.Number | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out decimal number))
                return $"{column.Name} is a number column: '{text}' is not a number.";
            if (column.IsIntegerColumn && number != decimal.Truncate(number))
                return $"{column.Name} is a whole-number column: '{text}' has a fraction.";
            value = number.ToString(CultureInfo.InvariantCulture);
            return null;
        }
        if (column.IsStringColumn)
        {
            value = text;
            return null;
        }
        return $"{column.Name} is not a yes/no, number or text column; a rule compares only those.";
    }

    // ----- text helpers

    private static string Unquote(string text)
    {
        text = text.Trim();
        return text.Length >= 2 && (text[0] == '"' || text[0] == '\'') && text[^1] == text[0] ? text[1..^1] : text;
    }

    /// <summary> Splits on a separator character that is not inside a double or single quote. Each piece is trimmed. </summary>
    internal static List<string> SplitOutsideQuotes(string text, char separator)
    {
        var parts = new List<string>();
        var current = new StringBuilder();
        char quote = '\0';
        foreach (char c in text)
        {
            if (quote != '\0')
            {
                current.Append(c);
                if (c == quote) quote = '\0';
            }
            else if (c == '"' || c == '\'')
            {
                quote = c;
                current.Append(c);
            }
            else if (c == separator)
            {
                parts.Add(current.ToString().Trim());
                current.Clear();
            }
            else
                current.Append(c);
        }
        parts.Add(current.ToString().Trim());
        return parts;
    }

    // splits on the word between spaces (and / or), outside quotes
    private static List<string> SplitWord(string text, string word)
    {
        var parts = new List<string>();
        var current = new StringBuilder();
        char quote = '\0';
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (quote != '\0')
            {
                current.Append(c);
                if (c == quote) quote = '\0';
            }
            else if (c == '"' || c == '\'')
            {
                quote = c;
                current.Append(c);
            }
            else if (char.IsWhiteSpace(c) && i + word.Length + 1 < text.Length && string.Compare(text, i + 1, word, 0, word.Length, StringComparison.OrdinalIgnoreCase) == 0 && char.IsWhiteSpace(text[i + 1 + word.Length]))
            {
                parts.Add(current.ToString().Trim());
                current.Clear();
                i += word.Length + 1;
            }
            else
                current.Append(c);
        }
        parts.Add(current.ToString().Trim());
        return parts;
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"^(?:(?<parent>\w+)\.)?(?<column>\w+)\s*(?<op><>|<=|>=|=|<|>|\s+in\s+)\s*(?<value>.+)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase, "en-US")]
    private static partial System.Text.RegularExpressions.Regex QualifiedComparison();
    [System.Text.RegularExpressions.GeneratedRegex(@"^\S+\s*(?<op><>|<=|>=|=|<|>|in)\s*(?<value>.+)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase, "en-US")]
    private static partial System.Text.RegularExpressions.Regex PlainComparison();
}

/// <summary> The kinds of value a Rust gate compares. </summary>
public enum RustGateKind { Bool, Int, Text }

/// <summary> A gate's conditions as C# for the API template (API_Gates), and as Python and Rust for PY_Gates and RS_Gates. </summary>
public static class GateCode
{
    /// <summary> The column as a message says it: <c>Invoice Status</c> for <c>InvoiceStatusId</c> (a key reads as the thing it points at). </summary>
    public static string Words(ColumnModel column)
    {
        string words = column.CaseWords;
        return words.EndsWith(" Id", StringComparison.Ordinal) && words.Length > 3 ? words[..^3] : words;
    }

    /// <summary> The value as a C# literal of the column's type: <c>2</c>, <c>2m</c>, <c>true</c>, <c>"text"</c>. </summary>
    public static string Literal(ColumnModel column, string value)
    {
        if (column.IsBooleanColumn || column.IsStringColumn)
            return column.IsBooleanColumn ? value : CSharpText.Quote(value);
        return column.CSharpBase() switch { "decimal" => value + "m", "double" => value + "d", "float" => value + "f", _ => value };
    }

    /// <summary> <paramref name="access"/> compared as the term says: <c>row.Status == 2</c>, <c>row.Status is 2 or 3</c>. </summary>
    public static string Test(string access, GateTerm term)
    {
        string[] literals = term.Values.Select(v => Literal(term.Column, v)).ToArray();
        return term.Operator switch
        {
            GateOperator.Equal => $"{access} == {literals[0]}",
            GateOperator.NotEqual => $"{access} != {literals[0]}",
            GateOperator.Less => $"{access} < {literals[0]}",
            GateOperator.LessOrEqual => $"{access} <= {literals[0]}",
            GateOperator.Greater => $"{access} > {literals[0]}",
            GateOperator.GreaterOrEqual => $"{access} >= {literals[0]}",
            _ => $"{access} is {string.Join(" or ", literals)}"
        };
    }

    /// <summary> The whole condition; <paramref name="test"/> writes one term (it knows where the term's column is read from). </summary>
    public static string Predicate(GatePredicate predicate, Func<GateTerm, string> test) =>
        string.Join(" || ", predicate.AnyOf.Select(all => all.Count == 1 ? test(all[0]) : "(" + string.Join(" && ", all.Select(test)) + ")"));

    /// <summary> Whether a guarded column has left its default, in C#: a yes / no is true, a text is not empty, a number is not 0. </summary>
    public static string CSharpNotDefault(ColumnModel column, string access) =>
        column.IsBooleanColumn ? $"{access} == true"
        : column.IsStringColumn ? $"!string.IsNullOrEmpty({access})"
        : column.IsNullable ? $"({access} ?? 0) != 0" : $"{access} != 0";

    /// <summary> The value as a Python literal: <c>2</c>, <c>True</c>, <c>"text"</c> (a decimal compares with a plain number). </summary>
    public static string PythonLiteral(ColumnModel column, string value) =>
        column.IsBooleanColumn ? (value == "true" ? "True" : "False") : column.IsStringColumn ? PythonNames.Str(value) : value;

    /// <summary> <paramref name="access"/> compared as the term says, in Python. A nullable column is compared with an ordering operator only when it holds a value (Python cannot order None). </summary>
    public static string PythonTest(string access, GateTerm term)
    {
        string[] literals = term.Values.Select(v => PythonLiteral(term.Column, v)).ToArray();
        string Ordered(string op) => term.Column.IsNullable ? $"({access} is not None and {access} {op} {literals[0]})" : $"{access} {op} {literals[0]}";
        return term.Operator switch
        {
            GateOperator.Equal => $"{access} == {literals[0]}",
            GateOperator.NotEqual => $"{access} != {literals[0]}",
            GateOperator.Less => Ordered("<"),
            GateOperator.LessOrEqual => Ordered("<="),
            GateOperator.Greater => Ordered(">"),
            GateOperator.GreaterOrEqual => Ordered(">="),
            _ => $"{access} in ({string.Join(", ", literals)}{(literals.Length == 1 ? "," : "")})"
        };
    }

    /// <summary> What a Rust gate compares: a whole number, a yes / no or a text. Null for a column type the Rust gates do not compare (a decimal, a date), which the template reports. </summary>
    public static RustGateKind? RustKindOf(ColumnModel column, SqlDialect dialect) => RustTable.RustType(column, dialect) switch
    {
        "bool" => RustGateKind.Bool,
        "String" => RustGateKind.Text,
        "i8" or "i16" or "i32" or "i64" or "u8" or "u16" or "u32" or "u64" => RustGateKind.Int,
        _ => null
    };

    /// <summary> The value as a Rust literal: <c>2</c>, <c>true</c>, <c>"text"</c>. </summary>
    public static string RustLiteral(RustGateKind kind, string value) =>
        kind == RustGateKind.Text ? "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"" : value;

    /// <summary> <paramref name="access"/> compared as the term says, in Rust. With <paramref name="isOption"/> the access is an <c>Option</c> and a missing value matches nothing except <c>&lt;&gt;</c>. </summary>
    public static string RustTest(string access, GateTerm term, RustGateKind kind, bool isOption)
    {
        string[] literals = term.Values.Select(v => RustLiteral(kind, v)).ToArray();
        string text = kind == RustGateKind.Text ? ".as_deref()" : "";
        string asRef = kind == RustGateKind.Text ? ".as_str()" : "";
        if (!isOption)
        {
            return term.Operator switch
            {
                GateOperator.Equal => $"{access} == {literals[0]}",
                GateOperator.NotEqual => $"{access} != {literals[0]}",
                GateOperator.Less => $"{access} < {literals[0]}",
                GateOperator.LessOrEqual => $"{access} <= {literals[0]}",
                GateOperator.Greater => $"{access} > {literals[0]}",
                GateOperator.GreaterOrEqual => $"{access} >= {literals[0]}",
                _ => $"[{string.Join(", ", literals)}].contains(&{access}{asRef})"
            };
        }
        return term.Operator switch
        {
            GateOperator.Equal => $"{access}{text} == Some({literals[0]})",
            GateOperator.NotEqual => $"{access}{text} != Some({literals[0]})",
            GateOperator.Less => $"{access}.is_some_and(|v| v < {literals[0]})",
            GateOperator.LessOrEqual => $"{access}.is_some_and(|v| v <= {literals[0]})",
            GateOperator.Greater => $"{access}.is_some_and(|v| v > {literals[0]})",
            GateOperator.GreaterOrEqual => $"{access}.is_some_and(|v| v >= {literals[0]})",
            _ => $"{access}{text}.is_some_and(|v| [{string.Join(", ", literals)}].contains(&v))"
        };
    }

    /// <summary> The whole condition in Rust. </summary>
    public static string RustPredicate(GatePredicate predicate, Func<GateTerm, string> test) =>
        string.Join(" || ", predicate.AnyOf.Select(all => all.Count == 1 ? test(all[0]) : "(" + string.Join(" && ", all.Select(test)) + ")"));

    /// <summary> The whole condition in Python. </summary>
    public static string PythonPredicate(GatePredicate predicate, Func<GateTerm, string> test) =>
        string.Join(" or ", predicate.AnyOf.Select(all => all.Count == 1 ? test(all[0]) : "(" + string.Join(" and ", all.Select(test)) + ")"));
}

/// <summary> The words a screen shows for a guard's stamp column (who changed the guarded column, and when) on a row that was saved before the stamp existed. </summary>
public static class GuardStamp
{
    public const string NotRecorded = "not recorded";
}
