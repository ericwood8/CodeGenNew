using CodeGenNew.Core.Naming;
using CodeGenNew.Core.Tax;

namespace CodeGenNew.Core;

/// <summary> A foreign key of a child grid that is shown as the parent's name (a customer's purchase history lists item numbers, not item ids). </summary>
/// <param name="ForeignKey"> The child table's foreign key. </param>
/// <param name="Column"> The child column that holds the parent's key. </param>
/// <param name="ColumnKeyType"> How that key travels (a number, a uniqueidentifier or text). </param>
/// <param name="TypeAhead"> The parent has too many rows to list whole (<see cref="ProjectSettings.TypeAheadFor"/>): the grid asks the lookup list for the names of the keys it shows (<c>lookup?ids=</c>). </param>
public sealed record ChildLookup(ForeignKeyModel ForeignKey, ColumnModel? Column, KeyType? ColumnKeyType, bool TypeAhead = false)
{
    public string ColumnName => ForeignKey.ReferencingColumns[0];
    public string ParentTable => ForeignKey.ReferencedTable;
    public string ParentKeyName => ForeignKey.ReferencedColumns[0];
    public string ParentDisplayName => ForeignKey.ReferencedDisplayColumns[0];

    /// <summary> The caption of the child column as the grid's header shows it (<c>Item</c>), which also names the filter: "Filter by Item". </summary>
    public string Label => Column is null ? Labels.Words(TemplateHelpers.BaseName(ParentTable)) : GridCaption.For(Column, Labels.Column(ColumnName));

    /// <summary> A key (a number, a uniqueidentifier or text) is named by the parent's <c>GET &lt;route&gt;/lookup</c> (id and name only); a column that cannot be a key reads the parent's rows. </summary>
    public bool UsesLookupEndpoint => ColumnKeyType is not null;

    /// <summary> The JSON name of the child column that holds the key. </summary>
    public string ColumnJson => JsonNames.Camel(ColumnName);

    /// <summary> The api route a web client reads the parent's names from: the lookup list for a key, else the parent's rows (<c>customers/lookup</c>, <c>customers</c>). </summary>
    public string WebRoute => ScreenNames.ApiRoute(ParentTable) + (UsesLookupEndpoint ? "/lookup" : "");

    /// <summary> The JSON name of the parent's key in what <see cref="WebRoute"/> answers. </summary>
    public string WebKey => UsesLookupEndpoint ? "id" : JsonNames.Camel(ParentKeyName);

    /// <summary> The JSON name of the parent's display column in what <see cref="WebRoute"/> answers. </summary>
    public string WebDisplay => UsesLookupEndpoint ? "name" : JsonNames.Camel(ParentDisplayName);
}

/// <summary> One read-only (or, with <c>EditableChildren</c>, editable) grid of a child table under a master's form, decided once for every front end: which child tables get a grid, what the grid
/// is called, which of the child's columns hold the link back to the row, its own key, and the names it resolves. A child that references the parent twice (a donation has a donor and a
/// recipient) gets one grid per foreign key, told apart by the <see cref="Role"/> the column plays. </summary>
public sealed partial class ChildGrid
{
    private readonly ProjectSettings _project;

    private ChildGrid(ChildForeignKeyModel link, string role, string title, TableModel parent, ProjectSettings project)
    {
        _project = project;
        Link = link;
        Role = role;
        Title = title;
        BaseName = TemplateHelpers.BaseName(link.ReferencingTable);
        ForeignKeyColumn = link.ReferencingTableColumns.FirstOrDefault(c => c.Name.Equals(link.ReferencingColumns[0], StringComparison.OrdinalIgnoreCase));
        KeyColumn = link.ReferencingPrimaryKeyColumns.Count == 1
            ? link.ReferencingTableColumns.FirstOrDefault(c => c.Name.Equals(link.ReferencingPrimaryKeyColumns[0], StringComparison.OrdinalIgnoreCase))
            : null;
        KeyType = KeyColumn is null ? null : KeyType.Of(KeyColumn);

        // The child's other foreign keys that point at a table with a display column are shown as that name, unless the project says that parent is not looked up (as in the table's own grid).
        Lookups = link.ReferencingTableForeignKeys
            .Where(o => o.ReferencingColumns.Count == 1 && !o.ReferencingColumns[0].Equals(link.ReferencingColumns[0], StringComparison.OrdinalIgnoreCase)
                        && !o.ReferencedTable.Equals(link.ReferencingTable, StringComparison.OrdinalIgnoreCase)
                        && !link.ReferencingTableColumns.Any(c => c.Name.EqualsIgnoreCase(o.ReferencingColumns[0]) && IsFilledByApp(c))
                        && (o.ReferencedDisplayColumns.Count > 0 || project.LookupLabelParts(o.ReferencedTable) is not null) && !project.NoApiFor(o.ReferencedTable, default) && !project.NoLookupFor(o.ReferencedTable, o.ReferencedLookupShape))
            .GroupBy(o => o.ReferencingColumns[0], StringComparer.OrdinalIgnoreCase).Select(g => g.First())
            .Select(o =>
            {
                var keyType = KeyType.OfForeignKey(link.ReferencingTableColumns, o);
                return new ChildLookup(o, link.ReferencingTableColumns.FirstOrDefault(c => c.Name.Equals(o.ReferencingColumns[0], StringComparison.OrdinalIgnoreCase)), keyType,
                    keyType is not null && project.TypeAheadFor(o.ReferencedTable, o.ReferencedLookupShape));
            })
            .ToList();

        // The grid's own foreign key (always this row), the child's own key, every other id column that is not resolved to a name and a row version are left out.
        var resolved = Lookups.Select(l => l.ColumnName).ToList();
        HiddenColumns = link.ReferencingColumns.Concat(link.ReferencingPrimaryKeyColumns).Concat(link.TypeColumn is null ? [] : [link.TypeColumn])
            .Concat(link.ReferencingTableForeignKeys.SelectMany(o => o.ReferencingColumns).Except(resolved, StringComparer.OrdinalIgnoreCase))
            .Concat(link.ReferencingTableColumns.Where(c => c.IsRowVersionColumn).Select(c => c.Name))   // a row version is a number for the database, nothing a person reads
            .Concat(link.ReferencingTableColumns.Where(IsSecret).Select(c => c.Name))
            .Concat(link.ReferencingTableColumns.Where(IsFilledByApp).Select(c => c.Name))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        IsExtension = EditableChild.IsExtension(parent, link, project);
        IsEditable = IsExtension || EditableChild.IsEditable(parent, link, project);
    }

    // a column a global variable fills is on no screen
    private bool IsFilledByApp(ColumnModel column) => Globals.GlobalVariablePlan.IsFixed(_project, Link.ReferencingTable, column,
        Link.ReferencingPrimaryKeyColumns is [var key] && key.EqualsIgnoreCase(column.Name));

    // a credential of the child: by its name, or the password hash of the user table, which is marked only on the table a template runs for
    private bool IsSecret(ColumnModel column) => column.IsCredentialColumn
        || _project.ApiAuth && _project.UserTable is { } user && user.EqualsIgnoreCase(Link.ReferencingTable)
           && (_project.PasswordHashColumn is { } hash ? hash.EqualsIgnoreCase(column.Name) : UserTable.PasswordHashNames.Any(n => n.EqualsIgnoreCase(column.Name)));

    /// <summary> The child tables of <paramref name="table"/> that get a grid: a single-column foreign key from a table the project gives an API, other than a table of tokens. </summary>
    public static IReadOnlyList<ChildGrid> For(TableModel table, ProjectSettings project)
    {
        var links = table.ChildForeignKeys
            .Where(fk => fk.ReferencingColumns.Count == 1 && !project.NoApiFor(fk.ReferencingTable, default) && !TokenPlan.HoldsTokens(fk.ReferencingTableColumns))
            // two constraints on the same column (a duplicate foreign key in the database) are one grid, not two grids with the same name
            .DistinctBy(fk => (fk.ReferencingTable.ToUpperInvariant(), fk.ReferencingColumns[0].ToUpperInvariant()))
            .ToList();
        links = Limited(table, links, project);

        string RoleOf(ChildForeignKeyModel fk) => links.Count(o => o.ReferencingTable.Equals(fk.ReferencingTable, StringComparison.OrdinalIgnoreCase)) > 1 ? RoleName(fk.ReferencingColumns[0]) : "";

        return links.Select(fk =>
        {
            string role = RoleOf(fk);
            // an extension is one row of the parent, so its heading is not a plural
            string title = project.ChildGridTitle(table.TableName, fk.ReferencingTable, EditableChild.IsExtension(table, fk, project) ? Labels.Words(TemplateHelpers.BaseName(fk.ReferencingTable)) : (fk.IsPolymorphic ? Labels.Words(TemplateHelpers.BaseName(fk.ReferencingTable)).Pluralize() : Labels.Words(TemplateHelpers.BaseName(fk.ReferencingTable))) + (role == "" ? "" : " (" + Labels.Words(role) + ")"));
            return new ChildGrid(fk, role, title, table, project) { IsPart = IsPartOf(table, fk) };
        }).ToList();
    }

    /// <summary> A line, item or detail of the parent (see <see cref="DetailParts"/>). </summary>
    public bool IsPart { get; private init; }

    private static bool IsPartOf(TableModel parent, ChildForeignKeyModel fk) =>
        DetailParts.IsPart(fk.ReferencingTable, parent.TableName, parent.ForeignKeys.Select(f => f.ReferencedTable));

    // MaxChildGrids: a hub table (a branch or a manufacturer that hundreds of tables point at) keeps only the children that are part of it
    private static List<ChildForeignKeyModel> Limited(TableModel table, List<ChildForeignKeyModel> links, ProjectSettings project)
    {
        if (project.MaxChildGrids is not { } max || links.Count <= max)
            return links;
        string parent = TemplateHelpers.BaseName(table.TableName);
        bool Kept(ChildForeignKeyModel fk) => EditableChild.IsEditable(table, fk, project) || EditableChild.IsExtension(table, fk, project)
            || project.ChildGridTitle(table.TableName, fk.ReferencingTable, "").Length > 0 || IsPartOf(table, fk);
        var named = links.Where(Kept).ToList();
        var owned = links.Where(fk => !Kept(fk) && TemplateHelpers.BaseName(fk.ReferencingTable).StartsWith(parent, StringComparison.OrdinalIgnoreCase))
            .OrderBy(fk => fk.ReferencingTable, StringComparer.OrdinalIgnoreCase).Take(Math.Max(0, max - named.Count));
        var chosen = named.Concat(owned).ToHashSet();
        return links.Where(chosen.Contains).ToList();
    }

    /// <summary> The child tables a web page can show a grid of: <see cref="For"/> without the children whose API has no plain list to read (a junction or other composite-key table, a table the project gives no repository). </summary>
    public static IReadOnlyList<ChildGrid> ForWeb(TableModel table, ProjectSettings project) => For(table, project).Where(g => g.HasWebList).ToList();

    /// <summary> The child's API serves the plain list of its rows that a web grid reads: not a composite key, and a repository. </summary>
    public bool HasWebList => Link.ReferencingPrimaryKeyColumns.Count <= 1 && (Link.ReferencingTableColumns.Count == 0 || KeyColumn is not null) && !_project.NoRepositoryFor(Table, default);

    // "Donor_EmployeeId" -> "DonorEmployee": the role the foreign key's column plays.
    private static string RoleName(string column) => IdSuffix().Replace(column, "").Replace("_", "");

    public ChildForeignKeyModel Link { get; }

    public string Table => Link.ReferencingTable;

    /// <summary> The table's name without an E_ or SY_ prefix. </summary>
    public string BaseName { get; }

    /// <summary> The child table as words: "Time Sheet Detail". </summary>
    public string Words => Labels.Words(BaseName);

    /// <summary> What tells this grid from another grid of the same child table; empty when the child references the parent once. </summary>
    public string Role { get; }

    /// <summary> The name of the grid's variable and methods: the base name plus the role. </summary>
    public string Name => BaseName + Role;

    /// <summary> <see cref="Name"/> with a lower-case first letter: the grid's variable on the web screens. </summary>
    public string Variable => TemplateHelpers.LowerFirst(Name);

    /// <summary> The property of the save request that holds this child's rows when the table is edited in the form (<c>EditableChildren</c>). </summary>
    public string JsonName => IsExtension ? EditableChild.ExtensionJsonName(Link) : EditableChild.JsonName(Link);

    /// <summary> The route of the child's api: <c>salesinvoices</c>. </summary>
    public string ApiRoute => ScreenNames.ApiRoute(Table);

    /// <summary> The route of the child's own screen: <c>sales-invoice</c>. A row of the grid opens it. </summary>
    public string PageRoute => ScreenNames.Route(Table);

    /// <summary> The JSON name of the child's key; null for a composite key. </summary>
    public string? KeyJson => KeyName is null ? null : JsonNames.Camel(KeyName);

    /// <summary> A text key travels encoded in the links and the delete route. </summary>
    public bool KeyIsText => KeyType?.Kind == KeyKind.Text;

    /// <summary> The JSON name of the child column that points back at the row being edited. </summary>
    public string ForeignKeyJson => JsonNames.Camel(Link.ReferencingColumns[0]);

    /// <summary> The JSON name of the record type column of a polymorphic link's grid, which a row must hold <see cref="TypeValue"/> in to belong to this parent (null on a foreign key). </summary>
    public string? TypeJson => Link.TypeColumn is null ? null : JsonNames.Camel(Link.TypeColumn);

    public string? TypeValue => Link.TypeValue;

    /// <summary> <see cref="HiddenColumns"/> by their JSON names. </summary>
    public IReadOnlyList<string> HiddenJson => HiddenColumns.Select(JsonNames.Camel).ToList();

    /// <summary> The flag of <c>FeatureFields</c> that hides a column of the child table (the grid draws it only while the flag is on), or null. </summary>
    public string? FeatureOf(string column) => FeatureScreens.Reads(_project) ? FeatureScreens.FieldFlagOf(_project, Link.ReferencingTable, column) : null;

    /// <summary> The child's columns a flag hides, by their JSON name, with the flag. </summary>
    public IReadOnlyList<(string Json, string Flag)> FlaggedJson => Link.ReferencingTableColumns
        .Select(c => (Json: JsonNames.Camel(c.Name), Flag: FeatureOf(c.Name)))
        .Where(x => x.Flag is not null).Select(x => (x.Json, x.Flag!)).ToList();

    /// <summary> The flags that hide a cell of the editable child grid, each once. </summary>
    public IReadOnlyList<string> EditFlags => EditColumns.Select(c => FeatureOf(c.Name)).OfType<string>().Distinct(StringComparer.Ordinal).ToList();

    /// <summary> The place of the flag in <see cref="EditFlags"/>, which names the variable that holds it. </summary>
    public int EditFlagIndex(string flag) => EditFlags.ToList().IndexOf(flag);

    /// <summary> The child's columns a flag hides, by their name in the entity, with the flag. </summary>
    public IReadOnlyList<(string Name, string Flag)> FlaggedNames => Link.ReferencingTableColumns
        .Select(c => (Name: c.CSharpName(), Flag: FeatureOf(c.Name)))
        .Where(x => x.Flag is not null).Select(x => (x.Name, x.Flag!)).ToList();

    /// <summary> The child's amounts of money (JSON name and decimal places): the grid shows them as currency. </summary>
    public IReadOnlyList<(string Name, int Digits)> MoneyColumns => Link.ReferencingTableColumns.Where(c => c.IsMoneyAmount).Select(c => (JsonNames.Camel(c.Name), NumericClassifier.CurrencyDigits(c))).ToList();

    /// <summary> The child's tax rate columns (JSON name and most decimals of the percentage): a rate is a fraction, so the grid shows 0.2 as 20%. </summary>
    public IReadOnlyList<(string Name, int Digits)> RateColumns => Link.ReferencingTableColumns
        .Where(c => TaxLinePlan.RateColumns(_project).Any(r => r.EqualsIgnoreCase($"{Link.ReferencingTable}.{c.Name}")))
        .Select(c => (JsonNames.Camel(c.Name), Math.Max(2, (c.Scale ?? 2) - 2))).ToList();

    /// <summary> The child's long text columns by their JSON names: the grid puts them last. </summary>
    /// <summary> The JSON names of the child's stamped dates and times (created, modified): shown with the time of day. </summary>
    public IReadOnlyList<string> DateTimeJson => Link.ReferencingTableColumns.Where(c => c.IsDateTimeCell).Select(c => JsonNames.Camel(c.Name)).ToList();

    /// <summary> The JSON names of the child's creation and change dates: stored in UTC, shown in local time. </summary>
    public IReadOnlyList<string> UtcStampJson => Link.ReferencingTableColumns.Where(c => c.IsUtcStamp).Select(c => JsonNames.Camel(c.Name)).ToList();

    public IReadOnlyList<string> LongTextJson => Link.ReferencingTableColumns.Where(c => c.IsLongTextColumn).Select(c => JsonNames.Camel(c.Name)).ToList();

    /// <summary> The caption each child column gets in the grid (JSON name and caption: date columns lose "Date", yes/no columns end in "?", Number becomes #, Percent becomes %). </summary>
    public IReadOnlyList<(string Name, string Caption)> Captions => Link.ReferencingTableColumns.Select(c => (JsonNames.Camel(c.Name), GridCaption.For(c, Labels.Column(c.Name)))).ToList();

    /// <summary> The foreign key behind a drop-down for one of the child's columns when its rows are edited inside the form: a column that can be a key, points at a parent with a display
    /// column and an API, and that the project does not leave unlooked-up. Null for a plain box. </summary>
    public ForeignKeyModel? EditLookupOf(ColumnModel column) => KeyType.Of(column) is null ? null
        : Link.ReferencingTableForeignKeys.FirstOrDefault(o => o.ReferencingColumns.Count == 1 && o.ReferencingColumns[0].Equals(column.Name, StringComparison.OrdinalIgnoreCase)
            && (o.ReferencedDisplayColumns.Count > 0 || _project.LookupLabelParts(o.ReferencedTable) is not null) && !_project.NoApiFor(o.ReferencedTable, o.ReferencedLookupShape) && !_project.NoLookupFor(o.ReferencedTable, o.ReferencedLookupShape));

    /// <summary> The drop-down of <see cref="EditLookupOf"/> would list a parent with too many rows (<see cref="ProjectSettings.TypeAheadFor"/>): the cell is a box that finds the row by what is typed in it. </summary>
    public bool EditTypeAhead(ColumnModel column) => EditLookupOf(column) is { } fk && _project.TypeAheadFor(fk.ReferencedTable, fk.ReferencedLookupShape);

    /// <summary> A money column of the child that is edited in a money box: not a foreign key drop-down or a list of choices. </summary>
    public bool IsMoneyInput(ColumnModel column) => column.IsMoneyAmount && TemplateHelpers.IsNumber(column) && EditLookupOf(column) is null && !column.HasChoices;

    /// <summary> The control an Angular or React form gives one of the child's columns when its rows are edited inside the form; the first rule that fits decides. </summary>
    public ChildInputKind InputKindOf(ColumnModel column) =>
        EditTypeAhead(column) ? ChildInputKind.TypeAhead
        : EditLookupOf(column) is not null ? ChildInputKind.Lookup
        : column.HasChoices ? ChildInputKind.Choices
        : column.IsBooleanColumn ? ChildInputKind.Boolean
        : TemplateHelpers.IsDate(column) ? ChildInputKind.Date
        : TemplateHelpers.IsTime(column) ? ChildInputKind.Time
        : IsMoneyInput(column) ? ChildInputKind.Money
        : TemplateHelpers.IsNumber(column) ? ChildInputKind.Number
        : ChildInputKind.Text;

    /// <summary> The columns of the child a person edits inside the form (<see cref="EditableChild.Columns"/>). </summary>
    public IReadOnlyList<ColumnModel> EditColumns => Tenant.TenantPlan.ChildTenantColumn(Link, _project) is { } tenant   // the save writes the caller's tenant, whatever the form holds
        ? EditableChild.Columns(Link).Where(c => !c.Name.EqualsIgnoreCase(tenant.Name) && !IsSecret(c)).ToList()
        : EditableChild.Columns(Link).Where(c => !IsSecret(c)).ToList();

    /// <summary> The editable rows are blocks of labelled fields, not one table of inputs: the one row of an extension, or a child with too many columns. </summary>
    public bool UsesCards => IsExtension || EditableChild.UsesCards(Link);

    /// <summary> The money box of one of the child's columns. </summary>
    public MoneyBox MoneyBoxOf(ColumnModel column) => MoneyBox.For(Table, column, _project);

    /// <summary> The number box of one of the child's columns. </summary>
    public NumberBox NumberBoxOf(ColumnModel column) => NumberBox.For(Table, column, _project);

    /// <summary> The caption of an editable child column carries the red asterisk: a NOT NULL column that is not a yes/no box (the same rule as <see cref="FormModel.IsMarked"/>). </summary>
    public bool IsMarked(ColumnModel column) => _project.RequiredMarks && !column.IsNullable && !column.IsBooleanColumn;

    /// <summary> The heading of the grid: the project's <c>ChildGridTitles</c> entry, else the table's name (with the role when there are several). </summary>
    public string Title { get; }

    /// <summary> The child column that points back at the row being edited. </summary>
    public ColumnModel? ForeignKeyColumn { get; }

    /// <summary> The name of the child's own single-column key; null for a composite key (the grid cannot then edit or delete a row). </summary>
    public string? KeyName => Link.ReferencingPrimaryKeyColumns.Count == 1 ? Link.ReferencingPrimaryKeyColumns[0] : null;

    /// <summary> The child's key column, when the model carries the child's columns. </summary>
    public ColumnModel? KeyColumn { get; }

    public KeyType? KeyType { get; }

    /// <summary> The child is a name / active table, whose API is hand-maintained and has no plain list. </summary>
    public bool IsNameActive => TableModel.HasNameActiveShape(Link.ReferencingTableColumns);

    /// <summary> The other foreign keys that are resolved to the parent's name. </summary>
    public IReadOnlyList<ChildLookup> Lookups { get; }

    /// <summary> The names a person can filter the grid by: a drop-down for each foreign key shown as a name (at most <see cref="MaxFilters"/>), listing the names found in the rows of the grid.
    /// The grid already holds every row of the child for this parent, so the filter is applied to those rows and asks the server for nothing. </summary>
    public IReadOnlyList<ChildLookup> Filters => Lookups.Take(MaxFilters).ToList();

    /// <summary> The most filter drop-downs a child grid gets. </summary>
    public const int MaxFilters = 3;

    /// <summary> The child's column names the grid leaves out. </summary>
    public IReadOnlyList<string> HiddenColumns { get; }

    /// <summary> The project lists the table in <c>EditableChildren</c>: its rows are edited inside the parent's form and saved with it. </summary>
    public bool IsEditable { get; }

    /// <summary> An editable child that is a one-to-one extension (<see cref="EditableChild.IsExtension"/>): the form holds no row or one, and the save sends it as an object, or null to remove it. </summary>
    public bool IsExtension { get; }

    [System.Text.RegularExpressions.GeneratedRegex("Id$")]
    private static partial System.Text.RegularExpressions.Regex IdSuffix();
}

public enum ChildInputKind { TypeAhead, Lookup, Choices, Boolean, Date, Time, Money, Number, Text }
