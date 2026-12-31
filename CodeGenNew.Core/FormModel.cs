using CodeGenNew.Core.Content;
using CodeGenNew.Core.Globals;
using CodeGenNew.Core.Naming;
using CodeGenNew.Core.Rate;
using CodeGenNew.Core.Tax;
using CodeGenNew.Core.Totals;





namespace CodeGenNew.Core;

/// <summary> A drop-down of the add form that starts on the entry named <paramref name="Name"/>. </summary>
public sealed record AddPick(ColumnModel Column, FormParent Parent, string Name);

/// <summary> What the form (and the editable part of the grid) of one table is made of, decided once for every front end: the columns a person fills in, the foreign key behind each column, which of
/// those foreign keys is a drop-down of the parent's rows, and the parents those drop-downs need. The React, Angular, Blazor and WinUI3 screens all read this instead of each working it out, so a rule
/// changed here changes every stack and the stacks cannot drift apart. </summary>
public sealed class FormModel
{
    private readonly ProjectSettings _project;
    private readonly IReadOnlyDictionary<string, ForeignKeyModel> _foreignKeyByColumn;

    private FormModel(TableModel table, ProjectSettings project)
    {
        Table = table;
        _project = project;
        KeyColumn = table.PrimaryKeyColumns.Count == 1 ? table.PrimaryKeyColumns[0] : null;
        KeyType = KeyColumn is null ? null : KeyType.Of(KeyColumn);
        TextKey = KeyType?.Kind == KeyKind.Text;
        TypedKey = KeyType.IsTyped(table, project);

        _foreignKeyByColumn = WithCompositeKeys(table, RatePlan.Remembered(project));

        // A typed key is the first field of a new row. Otherwise: not the key, not computed or identity, not a password hash, a type a box can edit, and not a foreign key to a parent the project hides.
        // A column called Name comes first, so the field a person looks for is at the top.
        Columns = PostalCode.PostalCodePlan.Arrange(table, project, table.Columns
            .Where(c => (TypedKey && c.IsPrimaryKey)
                        || (!c.IsPrimaryKey && !c.IsComputed && !c.IsIdentity && !c.IsCredentialColumn && TemplateHelpers.IsEditableType(c)
                            && !(_foreignKeyByColumn.TryGetValue(c.Name, out var hidden) && IsHiddenParent(hidden.ReferencedTable))
                            && !GlobalVariablePlan.IsFixed(project, table, c)))
            .OrderBy(c => TypedKey && c.IsPrimaryKey ? 0 : c.Name == "Name" ? 1 : 2).ThenBy(c => c.OrdinalPosition)
            .ToList());

        Parents = Columns.Select(LookupOf).OfType<ForeignKeyModel>()
            .GroupBy(fk => fk.ReferencedTable, StringComparer.OrdinalIgnoreCase).Select(g => g.First())
            .Select(fk => new FormParent(this, fk, project))
            .ToList();

        BaseName = ScreenNames.BaseName(table.TableName);
        Title = ScreenNames.Label(table.TableName);
        Variable = TemplateHelpers.LowerFirst(BaseName);
        Stem = ScreenNames.Stem(table.TableName);
        // the date and the name of a flag stamp (FlagStamps) are written by the server: the form shows them as text on the Audit tab
        _flagStamps = FlagStamps.Columns(table, project).Select(c => c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Pages = FormPages.For(Columns, Columns.Where(IsFlagStamp).ToList());
        GridColumns = Core.GridColumns.For(Columns, project.MaxGridColumns, table.DisplayColumns.FirstOrDefault());
        SortableColumns = GridColumns.Where(SearchSort.IsSortable).ToList();
        SearchKeys = _project.ListSearchProtocol ? [] : table.SearchKeyColumns
            .Where(c => !GlobalVariablePlan.IsFixed(project, table, c))
            .Select(c => (Column: c, Parent: ParentOf(c)))
            .Where(k => k.Parent is not null)
            .Select(k => new SearchKeyField(k.Column, k.Parent!, TemplateHelpers.LowerFirst(k.Column.Name), GridCaption.For(k.Column, k.Column.Label)))
            .ToList();
        // a text key the screen has no drop-down for is a search box again: it sends the key's own parameter, which matches exactly
        TextKeyBoxes = table.SearchKeyColumns.Where(c => c.IsStringColumn && !GlobalVariablePlan.IsFixed(project, table, c) && SearchKeys.All(k => k.Column != c)).ToList();
        SearchFields = table.SearchableColumns.Where(c => !GlobalVariablePlan.IsFixed(project, table, c)).Concat(TextKeyBoxes).OrderBy(c => c.OrdinalPosition)
            .Select(c => new SearchField(c, c.Name, TemplateHelpers.LowerFirst(c.Name), GridCaption.For(c, c.Label))).ToList();
        Log = TableShapes.For(table, project).Log;
        DateRange = Log is null ? [] : [new SearchField(Log.Timestamp, "From", LogShape.FromParameter, "From", true), new SearchField(Log.Timestamp, "To", LogShape.ToParameter, "To", true)];
        DateColumns = Columns.Where(c => TemplateHelpers.IsDate(c) && !c.IsSystemStampColumn && !IsGuardStamp(c) && !ContentScreens.IsStateColumn(table, project, c) && !SnapshotPlan.IsOwnedColumn(table, project, c) && !RateDocumentPlan.IsOwnedColumn(table, project, c) && !TaxLinePlan.IsOwnedColumn(table, project, c) && !DocumentTotalsPlan.IsOwnedColumn(table, project, c)).ToList();
        // the country of an address starts on the United States: the row of that name, or the words in a text column that holds them
        var countries = Web.AddressBlocks.For(Columns, project, table.TableName).SelectMany(g => g.Parts).Where(p => p.Part == "country").Select(p => p.Column).ToList();
        CountryTexts = countries.Where(c => ParentOf(c) is null && HoldsCountryName(c)).ToList();
        AddPicks = Columns.Select(c => (Column: c, Name: project.DefaultChoice(table.TableName, c.Name) ?? (countries.Contains(c) ? Web.AddressBlocks.DefaultCountry : null), Parent: ParentOf(c)))
            .Where(x => x.Name is not null && x.Parent is { TypeAhead: false, IsSelf: false })
            .Select(x => new AddPick(x.Column, x.Parent!, x.Name!))
            .ToList();
        NewRowTypeScript = WithCountry(NewRowMembers(table, TypedKey, KeyColumn, KeyType));
        // a created or updated stamp with a time of day is left to the database: a date sent from the form would be midnight of the person's day
        var stamps = table.Columns.Where(c => c.IsAuditColumn && c.IsDateTimeColumn).Select(c => JsonNames.Camel(c.Name) + ":").ToList();
        AddRowTypeScript = NewRowTypeScript.Where(m => !stamps.Any(s => m.StartsWith(s, StringComparison.Ordinal))).ToList();
        AddChoicesTypeScript = AddPicks
            .Select(x => $"    {Web.ReactNames.ApiVar(x.Parent.Table)}.getLookup().then((items) => {{ {Web.ReactNames.SetList(Web.ReactNames.ParentList(x.Parent))}(items); "
                + $"const pick = items.find((item) => item.name === '{x.Name.Replace("\\", "\\\\").Replace("'", "\\'")}'); "
                + $"if (pick) setSelectedRow((row) => (row && !row.{JsonNames.Camel(x.Column.Name)} ? {{ ...row, {JsonNames.Camel(x.Column.Name)}: pick.id }} : row)); }}).catch(() => {{}});")
            .ToList();
    }

    private IReadOnlyList<string> WithCountry(IReadOnlyList<string> members) =>
        members.Where(m => !CountryTexts.Any(c => m.StartsWith(JsonNames.Camel(c.Name) + ":", StringComparison.Ordinal)))
            .Concat(CountryTexts.Select(c => $"{JsonNames.Camel(c.Name)}: '{Web.AddressBlocks.DefaultCountry}'")).ToList();

    /// <summary> Whether a country text column has room for the country's name; a code column does not. </summary>
    private static bool HoldsCountryName(ColumnModel column) =>
        column.IsStringColumn && !column.HasChoices && column.Name.EndsWith("Country", StringComparison.OrdinalIgnoreCase)
        && (column.MaxLength is null or -1 || column.CharacterLength >= Web.AddressBlocks.DefaultCountry.Length);

    /// <summary> The model of <paramref name="table"/> for the project's settings. </summary>
    public static FormModel For(TableModel table, ProjectSettings project) => new(table, project);

    public TableModel Table { get; }

    /// <summary> The single primary key column, or null for no key or a composite key. </summary>
    public ColumnModel? KeyColumn { get; }

    /// <summary> How the key travels (a number, a uniqueidentifier or text); null when there is no usable single key. </summary>
    public KeyType? KeyType { get; }

    /// <summary> The key is a text key. </summary>
    public bool TextKey { get; }

    /// <summary> The key is typed by the person on a new row and read-only afterwards (<see cref="Core.KeyType.IsTyped"/>: a text key, or a whole number the database does not hand out), so it is a field of the form and a column of the grid. </summary>
    public bool TypedKey { get; }

    /// <summary> The columns of the form, in the order they appear. </summary>
    public IReadOnlyList<ColumnModel> Columns { get; }

    /// <summary> The flag that hides a field of the form (<c>FeatureFields</c>), or null: the field is in the form only while the flag is on for the signed-in person. </summary>
    public string? FeatureOf(ColumnModel column) => FeatureScreens.Reads(_project) ? FeatureScreens.FieldFlagOf(_project, Table.TableName, column.Name) : null;

    /// <summary> The flags that hide a field of the form, each once in the order of the fields; the screen keeps one value per flag (<see cref="FeatureIndex"/> numbers them). </summary>
    public IReadOnlyList<string> FeatureFlags => Columns.Select(FeatureOf).OfType<string>().Distinct(StringComparer.Ordinal).ToList();

    /// <summary> The place of a flag in <see cref="FeatureFlags"/>, for the name of the variable that holds its value. </summary>
    public int FeatureIndex(string flag) => FeatureFlags.ToList().IndexOf(flag);

    /// <summary> The project the form is built for. </summary>
    internal ProjectSettings Project => _project;

    /// <summary> The parent a column's drop-down reads, or null when the column is a plain box (see <see cref="LookupOf"/>). </summary>
    public FormParent? ParentOf(ColumnModel column) =>
        LookupOf(column) is { } foreignKey ? Parents.FirstOrDefault(p => p.Table.Equals(foreignKey.ReferencedTable, StringComparison.OrdinalIgnoreCase)) : null;

    /// <summary> The foreign key behind a drop-down for this column, or null when the column is a plain box: the project says the parent is not looked up (<c>NoLookupParents</c>), the parent has no display
    /// column, or the column's type cannot be a key. A foreign key to the table itself (a tree) is a drop-down too. </summary>
    public ForeignKeyModel? LookupOf(ColumnModel column) =>
        KeyType.Of(column) is not null
        && _foreignKeyByColumn.TryGetValue(column.Name, out var fk)
        && !_project.NoLookupFor(fk.ReferencedTable, fk.ReferencedLookupShape)
        && fk.ReferencesPrimaryKey
        && (fk.ReferencedDisplayColumns.Count > 0 || _project.LookupLabelParts(fk.ReferencedTable) is not null)
            ? fk : null;

    /// <summary> The parents the drop-downs of <see cref="Columns"/> read, one per parent table in column order. </summary>
    public IReadOnlyList<FormParent> Parents { get; }

    /// <summary> The table's name without an E_ or SY_ prefix (<c>E_TimeSheet</c> is <c>TimeSheet</c>). </summary>
    public string BaseName { get; }

    /// <summary> What the screen calls one row: "Time Sheet". </summary>
    public string Title { get; }

    /// <summary> The title in lower case, for a sentence ("This time sheet no longer exists!"). </summary>
    public string Noun => Title.ToLowerInvariant();

    /// <summary> The words of one row in lower case ("time sheet"), the same as <see cref="Noun"/>. </summary>
    public string Words => Noun;

    /// <summary> The words of several rows in lower case ("time sheets"). </summary>
    public string PluralWords => Noun.Pluralize();

    /// <summary> The base name with a lower-case first letter: <c>timeSheet</c>. </summary>
    public string Variable { get; }

    /// <summary> The base name in lower case, which the web stacks name the table's files from: <c>timesheet</c>. </summary>
    public string Stem { get; }

    /// <summary> The name of a form field's element: <c>timeSheetStartDate</c>. Every stack gives the same field the same id. </summary>
    public string FieldId(ColumnModel column) => Variable + TemplateHelpers.UpperFirst(JsonNames.Camel(column.Name));

    /// <summary> The table has a text column called Name, which the error messages of its screen can speak of. </summary>
    public bool HasName => Table.Columns.Any(c => c.IsStringColumn && c.Name == "Name");

    /// <summary> The table has a Name and an IsActive column, so its API is a name / active API with no plain list. </summary>
    public bool IsNameActive => Table.IsNameActiveTable;

    /// <summary> The grid has a Clone button: <see cref="CloneShape"/> allows the table (and a name / active table has none). </summary>
    public bool CanClone => !IsNameActive && CloneShape.CanClone(Table, _project);

    /// <summary> The tabs of the form (<see cref="FormPages"/>); one untitled page for a narrow table. </summary>
    public IReadOnlyList<FormPage> Pages { get; }

    public bool IsTabbed => Pages.Count > 1;

    /// <summary> The columns of the grid under the form (<see cref="Core.GridColumns.For"/>). </summary>
    public IReadOnlyList<ColumnModel> GridColumns { get; }

    /// <summary> The grid columns whose header sorts the grid. </summary>
    public IReadOnlyList<ColumnModel> SortableColumns { get; }

    /// <summary> One search box per searchable column, in table order, and one for each text key without a drop-down (<see cref="TextKeyBoxes"/>). </summary>
    public IReadOnlyList<SearchField> SearchFields { get; }

    /// <summary> The text foreign keys (<see cref="TableModel.SearchKeyColumns"/>) the screen has no drop-down for, because the parent is not read or the Search list protocol has one box. </summary>
    public IReadOnlyList<ColumnModel> TextKeyBoxes { get; }

    /// <summary> The search boxes of a web screen: one per searchable column, or the one box of the Search list protocol (<c>ListProtocol=Search</c>), where the server decides which columns it matches. </summary>
    public IReadOnlyList<SearchField> WebSearchFields => _project.ListSearchProtocol ? [new SearchField(null, "search", "search", "")] : [.. SearchFields, .. DateRange];

    /// <summary> The table the project lists in LogTables (a read-only, newest-first list with a date range), or null. </summary>
    public LogShape? Log { get; }

    /// <summary> True for a log table: no Add, Edit, Clone or Delete and no form. </summary>
    public bool ReadOnly => Log is not null;

    /// <summary> A log table's first and last day boxes (empty for any other table): the search fields the API takes as <c>from</c> and <c>to</c>, last in <see cref="WebSearchFields"/>. </summary>
    public IReadOnlyList<SearchField> DateRange { get; }

    /// <summary> One drop-down per whole-number foreign key the search can filter by (<see cref="TableModel.SearchKeyColumns"/>) whose parent the screen already reads for its form: picking a parent's row
    /// sends its key, an exact match. Empty with the Search list protocol (the one box is the whole search). </summary>
    public IReadOnlyList<SearchKeyField> SearchKeys { get; }

    /// <summary> The date columns a person edits; a stamp the system writes keeps the timestamp the API sent. </summary>
    /// <summary> The single-column foreign keys, and for a composite foreign key that keeps a child row with its owner (<c>(CustomerId, ShipToCustomerAddressId)</c> to <c>CustomerAddress (CustomerId, Id)</c>) the one column that holds the
    /// parent's key: it is a drop-down of the parent too, as if the key were on that column alone. The other column keeps its own key to its own parent. </summary>
    private static Dictionary<string, ForeignKeyModel> WithCompositeKeys(TableModel table, DatabaseModel? database)
    {
        var merged = new Dictionary<string, ForeignKeyModel>(table.ForeignKeyByColumn, StringComparer.OrdinalIgnoreCase);
        foreach (var fk in table.ForeignKeys.Where(f => f.ReferencingColumns.Count > 1 && f.ReferencingColumns.Count == f.ReferencedColumns.Count && f.ReferencedDisplayColumns.Count > 0))
        {
            for (int i = 0; i < fk.ReferencingColumns.Count; i++)
            {
                string referenced = fk.ReferencedColumns[i], own = fk.ReferencingColumns[i];
                if (merged.ContainsKey(own))
                    continue;
                if (!IsKeyOf(fk, referenced))
                {
                    if (OwnerKey(fk, referenced, own, database) is { } owner)
                        merged[own] = owner;
                    continue;
                }
                merged[own] = new ForeignKeyModel
                {
                    ConstraintName = fk.ConstraintName,
                    ReferencingColumns = [own],
                    ReferencedSchema = fk.ReferencedSchema,
                    ReferencedTable = fk.ReferencedTable,
                    ReferencedColumns = [referenced],
                    DeleteRule = fk.DeleteRule,
                    ReferencedDatabaseTable = fk.ReferencedDatabaseTable,
                    ReferencedDisplayColumns = fk.ReferencedDisplayColumns,
                    ReferencedDisplayDatabaseColumns = fk.ReferencedDisplayDatabaseColumns,
                    ReferencedLookupShape = fk.ReferencedLookupShape,
                };
            }
        }
        return merged;
    }

    private static bool IsKeyOf(ForeignKeyModel fk, string column) => column.EqualsIgnoreCase("Id") || column.EqualsIgnoreCase(fk.ReferencedTable + "Id");

    /// <summary> The other column of a composite key that keeps a row with its owner (the <c>CustomerId</c> beside an address) when it has no key of its own: the parent's own key on that column says which table it holds. </summary>
    private static ForeignKeyModel? OwnerKey(ForeignKeyModel composite, string referenced, string own, DatabaseModel? database)
    {
        if (!composite.ReferencedColumns.Any(c => IsKeyOf(composite, c)))
            return null;
        var owner = database?.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(composite.ReferencedTable))?.ForeignKeys
            .FirstOrDefault(f => f.ReferencingColumns.Count == 1 && f.ReferencingColumns[0].EqualsIgnoreCase(referenced) && f.ReferencesPrimaryKey);
        // the remembered database has no display columns on its keys, so the owner's table says what names it
        var names = owner is null ? [] : database!.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(owner.ReferencedTable))?.DisplayColumns.ToList() ?? [];
        return owner is null || names.Count == 0 ? null : new ForeignKeyModel
        {
            ConstraintName = composite.ConstraintName,
            ReferencingColumns = [own],
            ReferencedSchema = owner.ReferencedSchema,
            ReferencedTable = owner.ReferencedTable,
            ReferencedColumns = owner.ReferencedColumns,
            DeleteRule = composite.DeleteRule,
            ReferencedDatabaseTable = owner.ReferencedDatabaseTable,
            ReferencedDisplayColumns = names.Select(c => c.Name).ToList(),
            ReferencedDisplayDatabaseColumns = names.Select(c => c.DbName).ToList(),
            ReferencedLookupShape = owner.ReferencedLookupShape,
        };
    }

    public IReadOnlyList<ColumnModel> DateColumns { get; }

    /// <summary> What a new row starts with, as members of a TypeScript object literal (<c>name: ''</c>, <c>quantity: 0</c>): a typed key empty, and every required column a starting value (a flag its database
    /// default, a date today, a number 0, anything else empty), a month, year or quarter column today's (<see cref="DatePartDefault"/>), and a column with a plain database default that default (<see cref="ColumnDefault"/>), required or not. Both web stacks write the same row. </summary>
    public IReadOnlyList<string> NewRowTypeScript { get; }

    /// <summary> The text columns that hold the country of an address: a new row starts them on <see cref="Web.AddressBlocks.DefaultCountry"/>. </summary>
    public IReadOnlyList<ColumnModel> CountryTexts { get; }

    /// <summary> The drop-downs a new row starts on a named entry (the project's <c>DefaultChoices</c>, and the country of an address). </summary>
    public IReadOnlyList<AddPick> AddPicks { get; }

    /// <summary> The members a new row of the add form starts with: <see cref="NewRowTypeScript"/> without the stamps the database writes with a time of day. </summary>
    public IReadOnlyList<string> AddRowTypeScript { get; }

    /// <summary> Statements for the add handler that choose the row a drop-down starts on (the project's <c>DefaultChoices</c>), once the list has arrived and only while the person has chosen nothing. </summary>
    public IReadOnlyList<string> AddChoicesTypeScript { get; }

    /// <summary> Today as yyyy-MM-dd in the browser's own time zone. <c>toISOString</c> gives the UTC day, which is tomorrow during the evening west of Greenwich. </summary>
    public const string TodayTypeScript = "new Date().toLocaleDateString('en-CA')";

    private static List<string> NewRowMembers(TableModel table, bool textKey, ColumnModel? keyColumn, KeyType? keyType)
    {
        var members = new List<string>();
        if (textKey)
            members.Add($"{JsonNames.Camel(keyColumn!.Name)}: {keyType!.TypeScriptEmpty}");
        foreach (var c in table.Columns.Where(c => !c.IsPrimaryKey && !c.IsComputed && !c.IsIdentity && (!c.IsNullable || DatePartDefault.Of(table, c) is not null || ColumnDefault.Of(c, table.Dialect) is not null)))
        {
            string value = DatePartDefault.Of(table, c) is { } part ? DatePartDefault.TypeScript(part)
                : ColumnDefault.Of(c, table.Dialect) is { } declared ? declared.TypeScript
                : c.IsBooleanColumn ? (c.DatabaseDefaultSql is not null && c.DatabaseDefaultSql.Trim('(', ')', ' ') == "1" ? "true" : "false")
                : TemplateHelpers.IsDate(c) ? TodayTypeScript
                : TemplateHelpers.IsNumber(c) ? "0"
                : "''";
            members.Add($"{JsonNames.Camel(c.Name)}: {value}");
        }
        return members;
    }

    /// <summary> The foreign key points at the table itself. </summary>
    public bool IsSelfReference(ForeignKeyModel foreignKey) => foreignKey.ReferencedTable.Equals(Table.TableName, StringComparison.OrdinalIgnoreCase);

    /// <summary> The project leaves a foreign key to this table off the screen (<c>HiddenParents</c>: a styling id no one edits). </summary>
    public bool IsHiddenParent(string table) => _project.HiddenParents is { } hidden && hidden.Contains(table, StringComparer.OrdinalIgnoreCase);

    /// <summary> The distinct parent tables the given columns show the names of (a grid's foreign key columns), in column order. </summary>
    public List<FormParent> ParentsOf(IEnumerable<ColumnModel> columns) =>
        columns.Select(ParentOf).OfType<FormParent>().DistinctBy(p => p.Table, StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary> Long text is a multi-line box, except an email address, a phone number or a URL: those are one line, whatever their column length, so the browser can check them. </summary>
    public bool IsMultilineBox(ColumnModel column) => TemplateHelpers.IsMultiline(column) && column.InputType(_project, Table.TableName) == "text" && !IsAddressPart(column)
        && !_project.IsUploadUrl(Table.TableName, column.Name);   // the address of a file is one line, with its Browse button

    /// <summary> A field of an address with several fields is one line however long its column is; a lone address column keeps room for the whole address. </summary>
    private bool IsAddressPart(ColumnModel column) =>
        Web.AddressBlocks.For(Columns, _project, Table.TableName).Any(g => g.Parts.Count > 1 && g.Parts.Any(p => p.Column == column));

    /// <summary> The column as this form shows it: it answers which editor it gets and how a view model holds its value (see <see cref="FormColumn"/>). </summary>
    public FormColumn Field(ColumnModel column)
    {
        if (!_fields.TryGetValue(column, out var field))
            _fields[column] = field = new FormColumn(this, _project, column);
        return field;
    }

    private readonly Dictionary<ColumnModel, FormColumn> _fields = [];

    /// <summary> The project's guarded columns of this table (GuardedColumns): the screen asks the API which of them the caller may change and shows the others as text with the sentence. </summary>
    public IReadOnlyList<GuardHint> Guards => _guards ??= GatePlan.GuardsOf(_project, Table);
    private IReadOnlyList<GuardHint>? _guards;

    /// <summary> The guard of this column, or null when it is not guarded. </summary>
    public GuardHint? GuardOf(ColumnModel column) => Guards.FirstOrDefault(g => g.Column.EqualsIgnoreCase(column.Name));

    private readonly HashSet<string> _flagStamps;

    /// <summary> A column the server stamps for a yes/no column that records who ticked it and when (FlagStamps): shown as text on the Audit tab, never edited. </summary>
    public bool IsFlagStamp(ColumnModel column) => _flagStamps.Contains(column.Name);

    /// <summary> A column the server stamps for a guard (who changed the guarded column, and when): shown as text, never edited. </summary>
    public bool IsGuardStamp(ColumnModel column) => Guards.Any(g => g.Stamps.Any(s => s.EqualsIgnoreCase(column.Name)));

    /// <summary> The person must give this column a value (see <see cref="FormColumn.IsRequired"/>). </summary>
    public bool IsRequired(ColumnModel column) => Field(column).IsRequired;

    /// <summary> The caption of this column carries the red asterisk (see <see cref="FormColumn.IsMarked"/>). </summary>
    public bool IsMarked(ColumnModel column) => Field(column).IsMarked;

    /// <summary> A money column that is edited in a money box (see <see cref="FormColumn.IsMoneyInput"/>). </summary>
    public bool IsMoneyInput(ColumnModel column) => Field(column).IsMoneyInput;
}

/// <summary> One search box: the column it searches, the name the API takes it by and the caption. </summary>
/// <param name="Column"> The searchable column; null for the single box of the Search list protocol. </param>
/// <param name="Name"> The column's name. </param>
/// <param name="ParamName"> The query parameter and filter field: the column name with a lower-case first letter. </param>
/// <param name="Label"> The caption of the box. </param>
public sealed record SearchField(ColumnModel? Column, string Name, string ParamName, string Label, bool IsDate = false);

/// <summary> One key filter: the foreign key column, the parent whose rows the drop-down lists, the query parameter and filter field (the column name with a lower-case first letter) and the caption,
/// the same words as the column's grid heading. </summary>
public sealed record SearchKeyField(ColumnModel Column, FormParent Parent, string ParamName, string Label);
