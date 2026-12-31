using System.Data;
using System.Data.Common;
using CodeGenNew.Core;
using CodeGenNew.Core.Desktop;
using CodeGenNew.Core.Naming;
using CodeGenNew.Core.Sql;

namespace CodeGenNew.SchemaIntrospection;

/// <summary> What the app and the CLI need from a database: the table list, a table's columns for the tree, and a fully
/// populated TableModel. One implementation per database (SQL Server, PostgreSQL, MySQL, SQLite). </summary>
public interface ISchemaProvider
{
    /// <summary> The dialect of the database the provider reads. </summary>
    SqlDialect Dialect { get; }

    Task<List<TableSummary>> ListTablesAsync(CancellationToken cancellationToken = default);
    Task<List<ColumnSummary>> ListColumnSummariesAsync(string schemaName, string tableName, CancellationToken cancellationToken = default);
    Task<TableModel> BuildTableModelAsync(string schemaName, string tableName, bool includeRowData = false,
        bool includeReferencedDisplayColumns = false, CancellationToken cancellationToken = default);

    /// <summary> The views of a schema with their create statements; none for a provider that does not read them. </summary>
    Task<IReadOnlyList<ViewModel>> ListViewsAsync(string schemaName, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<ViewModel>>([]);

    /// <summary> The server's version text, for the provider that tells MySQL from MariaDB by it; null for a provider that does not read it. </summary>
    Task<string?> ReadServerVersionAsync(CancellationToken cancellationToken = default) => Task.FromResult<string?>(null);
}

/// <summary> A column as one database's catalog describes it, already put in the vocabulary the rest of the generator
/// uses: <see cref="SqlTypeName"/> is a SQL Server type name (int, bit, varchar, decimal, datetime2 ...) whatever the
/// source database is, so classification, C# and TypeScript type mapping need no per-database branches. A database whose own
/// type spelling differs (PostgreSQL's boolean, timestamptz) supplies <see cref="DeclarationOverride"/> for the SQL text. </summary>
public sealed record RawColumn(
    string Name, int OrdinalPosition, string SqlTypeName, int MaxLength, int Precision, int Scale,
    bool IsNullable, bool IsIdentity, int? IdentitySeed, int? IdentityIncrement,
    string? ComputedDefinition, string? DefaultDefinition, bool IsPrimaryKey, bool IsInUniqueIndex,
    string? DeclarationOverride = null, string? DefaultForCSharp = null, List<string>? Choices = null, string? EnumType = null, IReadOnlyList<string>? CheckDefinitions = null, string? Description = null, string? TextType = null,
    string? SpatialType = null, int Srid = 0, List<string>? SetValues = null, int? BitWidth = null);

/// <summary> One foreign key, either direction: the OTHER table's name and the two column lists. </summary>
public sealed record ForeignKeyRow(string ConstraintName, string OtherSchema, string OtherTable, List<string> ReferencingColumns, List<string> ReferencedColumns, ForeignKeyDeleteRule DeleteRule = ForeignKeyDeleteRule.NoAction);

/// <summary> One index as the catalog reports it: the key columns in order. </summary>
public sealed record IndexRow(string Name, bool IsUnique, List<string> Columns);

/// <summary> The database-independent part of reading a schema: turning raw catalog rows into a TableModel (display columns,
/// lookup shape, special-logic column rules, child tables). A subclass implements the catalog queries. </summary>
public abstract class SchemaProviderBase : ISchemaProvider
{
    private readonly string _specialLogicColumnsConfigPath;
    private readonly NamingStyle _naming;
    private readonly IReadOnlyCollection<string>? _acronyms;

    /// <param name="naming"> How a table or column name from the database becomes the name generated code uses (the project's NamingStyle). The SQL text keeps the
    /// real names (ColumnModel.DbName, TableModel.DbTableName); a table name passed in (and listed in TableSummary) is always the real one. </param>
    /// <param name="acronyms"> Words kept upper-case whole by the Pascal style (the project's Acronyms setting). </param>
    protected SchemaProviderBase(string specialLogicColumnsConfigPath, NamingStyle naming = NamingStyle.AsIs, IReadOnlyCollection<string>? acronyms = null)
    {
        _specialLogicColumnsConfigPath = specialLogicColumnsConfigPath;
        _naming = naming;
        _acronyms = acronyms;
    }

    /// <summary> Columns the project leaves out (its IgnoredColumns setting: <c>Column</c> for every table or <c>Table.Column</c>, by the database's name or the generated one): a
    /// type CodeGenNew cannot map (PostGIS geometry, a range of timestamps) is listed here so the table still generates. A primary key column is never left out. </summary>
    public IReadOnlyCollection<string>? IgnoredColumns { get; set; }

    /// <summary> The project's KeyColumns setting (<c>Table=Column</c> or <c>Table=ColumnA+ColumnB</c>, by the database's name or the generated one): the columns that identify a row of a table
    /// the database gives no primary key. The owner answers for their uniqueness; a column that allows NULL cannot be one. </summary>
    public IReadOnlyCollection<string>? KeyColumns { get; set; }

    /// <summary> Where a table's key came from when the database declares no primary key: <see cref="Source"/> says what was used (null: the declared key, or none was found), <see cref="Advice"/> what to do when none was found. </summary>
    private sealed record KeyChoice(string? Source = null, string? Advice = null);

    private async Task<(List<RawColumn> Columns, KeyChoice Key)> ReadVisibleColumnsAsync(DbConnection connection, string schemaName, string tableName, CancellationToken cancellationToken)
    {
        var (columns, key) = await ReadKeyedColumnsAsync(connection, schemaName, tableName, cancellationToken);
        if (IgnoredColumns is not { Count: > 0 } ignored)
            return (columns, key);
        bool Listed(RawColumn c) => ignored.Any(entry =>
            entry.EqualsIgnoreCase(c.Name) || entry.EqualsIgnoreCase($"{tableName}.{c.Name}")
            || entry.EqualsIgnoreCase(Named(c.Name)) || entry.EqualsIgnoreCase($"{Named(tableName)}.{Named(c.Name)}"));
        return (columns.Where(c => c.IsPrimaryKey || !Listed(c)).ToList(), key);
    }

    private async Task<List<RawColumn>> ReadKeyColumnsOnlyAsync(DbConnection connection, string schemaName, string tableName, CancellationToken cancellationToken) =>
        (await ReadKeyedColumnsAsync(connection, schemaName, tableName, cancellationToken)).Columns;

    /// <summary> The table's columns, with the key marked when the database declares none (<see cref="KeyChooser"/>), and the advice when no key is found. </summary>
    private async Task<(List<RawColumn> Columns, KeyChoice Key)> ReadKeyedColumnsAsync(DbConnection connection, string schemaName, string tableName, CancellationToken cancellationToken)
    {
        var columns = await ReadColumnsAsync(connection, schemaName, tableName, cancellationToken);
        if (columns.Count == 0 || columns.Any(c => c.IsPrimaryKey))
            return (columns, new KeyChoice());

        var indexes = await ReadIndexRowsAsync(connection, schemaName, tableName, cancellationToken);
        var pick = KeyChooser.Choose(columns, indexes, DeclaredKey(tableName), Named);
        return pick.Columns is not null
            ? (pick.Columns, new KeyChoice(Source: pick.Source, Advice: pick.Problem))
            : (columns, new KeyChoice(Advice: await KeyAdviceAsync(connection, schemaName, tableName, columns, pick.Problem, cancellationToken)));
    }

    /// <summary> The KeyColumns entry for a table (columns in the order written), or null. </summary>
    private string[]? DeclaredKey(string tableName)
    {
        foreach (string entry in KeyColumns ?? [])
        {
            int equals = entry.IndexOf('=');
            if (equals <= 0)
                continue;
            string table = entry[..equals].Trim();
            if (table.EqualsIgnoreCase(tableName) || table.EqualsIgnoreCase(Named(tableName)))
                return entry[(equals + 1)..].Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        }
        return null;
    }

    /// <summary> What to tell the owner of a table with no key: the way out, naming an Id column (Id, TableId or Table_Id) that is NOT NULL and holds no duplicate today when there is one. </summary>
    private async Task<string> KeyAdviceAsync(DbConnection connection, string schemaName, string tableName, List<RawColumn> columns, string? problem, CancellationToken cancellationToken)
    {
        string start = problem is null ? "no primary key and no unique index" : $"no primary key ({problem})";
        string Setting(string column) => $"KeyColumns={tableName}={column}";
        var candidate = columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase("Id") || c.Name.EqualsIgnoreCase(tableName + "Id") || c.Name.EqualsIgnoreCase(tableName + "_Id"));
        if (candidate is null)
            return $"{start}; add a key in the database, or set KeyColumns={tableName}=<the columns that identify a row>, or leave the table out";
        if (candidate.IsNullable)
            return $"{start}; {candidate.Name} allows NULL; make it NOT NULL and add a key in the database, or leave the table out";
        string? duplicates = null;
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = $"SELECT COUNT(*), COUNT(DISTINCT {Quote(candidate.Name)}) FROM {QuotedTable(schemaName, tableName)}";
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
                duplicates = Convert.ToInt64(reader.GetValue(0)) == Convert.ToInt64(reader.GetValue(1)) ? null : "yes";
        }
        catch (DbException)
        {
            return $"{start}; add a key in the database, or set {Setting(candidate.Name)} if {candidate.Name} identifies a row, or leave the table out";
        }
        return duplicates is null
            ? $"{start}; add a key in the database, or set {Setting(candidate.Name)} ({candidate.Name} has no duplicate value today), or leave the table out"
            : $"{start}; {candidate.Name} has duplicate values, so it cannot be the key; add a key in the database or leave the table out";
    }

    private (SpecialLogicRuleSet Rules, DateTime Stamp)? _loadedRules;

    /// <summary> The special-logic rules, read again only when the config file changed since the last read. Safe to call from
    /// several tables being read at once: the rules and their stamp are swapped as one value. </summary>
    private SpecialLogicRuleSet LoadRules()
    {
        var stamp = File.Exists(_specialLogicColumnsConfigPath) ? File.GetLastWriteTimeUtc(_specialLogicColumnsConfigPath) : DateTime.MinValue;
        if (_loadedRules is { } loaded && loaded.Stamp == stamp)
            return loaded.Rules;
        var rules = new SpecialLogicRuleSet(SpecialLogicColumnsConfig.Load(_specialLogicColumnsConfigPath));
        _loadedRules = (rules, stamp);
        return rules;
    }

    protected string Named(string databaseName) => NameConverter.Apply(_naming, databaseName, _acronyms);
    private static string? WhenDifferent(string databaseName, string named) => databaseName == named ? null : databaseName;

    /// <summary> Whether the generated names equal the database's own for all of these columns (always so under AsIs, unless a name had to be made a valid identifier). </summary>
    private bool KeepsNames(IEnumerable<string> databaseNames) => databaseNames.All(n => Named(n) == n);

    public abstract SqlDialect Dialect { get; }
    protected abstract Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken);
    protected abstract string Quote(string name);
    /// <summary> What the database says about the table itself (its comment); null when nothing. A database without table comments need not override it. </summary>
    protected virtual Task<string?> ReadServerVersionAsync(DbConnection connection, CancellationToken cancellationToken) => Task.FromResult<string?>(null);

    protected virtual Task<bool> ReadIsSystemVersionedAsync(DbConnection connection, string schemaName, string tableName, CancellationToken cancellationToken) => Task.FromResult(false);

    protected virtual Task<string?> ReadTableDescriptionAsync(DbConnection connection, string schemaName, string tableName, CancellationToken cancellationToken) => Task.FromResult<string?>(null);

    protected abstract Task<List<RawColumn>> ReadColumnsAsync(DbConnection connection, string schemaName, string tableName, CancellationToken cancellationToken);
    /// <summary> Foreign keys this table has (<paramref name="children"/> false) or that point at it (true), grouped per constraint. </summary>
    protected abstract Task<List<ForeignKeyRow>> ReadForeignKeyRowsAsync(DbConnection connection, string schemaName, string tableName, bool children, CancellationToken cancellationToken);
    /// <summary> The table's indexes (key columns only, none filtered or partial). A provider that cannot read them leaves the list empty. </summary>
    /// <summary> The table's CHECK constraints, whole (the create script writes them back). </summary>
    protected virtual Task<List<CheckConstraintModel>> ReadCheckConstraintsAsync(DbConnection connection, string schemaName, string tableName, CancellationToken cancellationToken) => Task.FromResult(new List<CheckConstraintModel>());

    /// <summary> The table's triggers (the create script writes them back). </summary>
    protected virtual Task<List<TriggerModel>> ReadTriggersAsync(DbConnection connection, string schemaName, string tableName, CancellationToken cancellationToken) => Task.FromResult(new List<TriggerModel>());

    /// <summary> The views of a schema (the create script writes them back). </summary>
    public virtual Task<IReadOnlyList<ViewModel>> ListViewsAsync(string schemaName, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<ViewModel>>([]);

    public virtual Task<string?> ReadServerVersionAsync(CancellationToken cancellationToken = default) => Task.FromResult<string?>(null);

    /// <summary> The table's filtered or partial indexes (the create script writes them back). </summary>
    protected virtual Task<List<PartialIndexModel>> ReadPartialIndexesAsync(DbConnection connection, string schemaName, string tableName, CancellationToken cancellationToken) => Task.FromResult(new List<PartialIndexModel>());

    /// <summary> One row per column of a partial index, in index order, grouped back into the indexes. </summary>
    protected static List<PartialIndexModel> GroupPartialIndexes(IEnumerable<(string Name, bool IsUnique, string Filter, string Column, bool Included)> rows) =>
        rows.GroupBy(r => r.Name).Select(g => new PartialIndexModel(g.Key, g.First().IsUnique, g.Where(r => !r.Included).Select(r => r.Column).ToList(),
            g.Where(r => r.Included).Select(r => r.Column).ToList(), g.First().Filter)).ToList();

    protected virtual Task<List<IndexRow>> ReadIndexRowsAsync(DbConnection connection, string schemaName, string tableName, CancellationToken cancellationToken) => Task.FromResult(new List<IndexRow>());

    /// <summary> Groups rows of (index name, unique flag, column name), already ordered by index and position, into indexes. </summary>
    protected static async Task<List<IndexRow>> GroupIndexRowsAsync(DbDataReader reader, CancellationToken cancellationToken)
    {
        var indexes = new Dictionary<string, IndexRow>(StringComparer.Ordinal);
        while (await reader.ReadAsync(cancellationToken))
        {
            string name = reader.GetString(0);
            if (!indexes.TryGetValue(name, out var index))
                indexes[name] = index = new IndexRow(name, Convert.ToBoolean(reader.GetValue(1)), []);
            index.Columns.Add(reader.GetString(2));
        }

        return [.. indexes.Values];
    }

    protected abstract Task<long> ReadRowCountAsync(DbConnection connection, string schemaName, string tableName, CancellationToken cancellationToken);
    protected abstract Task<List<object?[]>> ReadRowsAsync(DbConnection connection, string schemaName, string tableName,
        List<ColumnModel> columns, List<ColumnModel> primaryKeyColumns, CancellationToken cancellationToken);

    public abstract Task<List<TableSummary>> ListTablesAsync(CancellationToken cancellationToken = default);
    public abstract Task<List<ColumnSummary>> ListColumnSummariesAsync(string schemaName, string tableName, CancellationToken cancellationToken = default);

    protected string QuotedTable(string schemaName, string tableName) => $"{Quote(schemaName)}.{Quote(tableName)}";

    /// <summary> Row-data loading is meant for small reference/seed tables (SP_Load.tt). Refusing beyond this many rows
    /// keeps a mis-click on a big table from reading the whole thing into memory and into one generated file. </summary>
    public const int MaxRowDataRows = 5000;

    /// <param name="includeRowData"> Also read the table's rows into TableModel.Rows (a read-only SELECT), for a template that sets NeedsRowData. </param>
    /// <param name="includeReferencedDisplayColumns"> Also read, with read-only catalog queries, the display columns of the foreign-keyed tables
    /// (ForeignKeyModel.ReferencedDisplayColumns) and the columns, keys and foreign keys of the child tables (ChildForeignKeyModel), for a template that sets NeedsReferencedDisplayColumns. </param>
    public async Task<TableModel> BuildTableModelAsync(
        string schemaName, string tableName, bool includeRowData = false, bool includeReferencedDisplayColumns = false,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);

        var (rawColumns, keyChoice) = await ReadVisibleColumnsAsync(connection, schemaName, tableName, cancellationToken);
        if (rawColumns.Count == 0)
            throw new TableNotFoundException(schemaName, tableName);
        var foreignKeys = await ReadForeignKeysAsync(connection, schemaName, tableName, cancellationToken);
        var childForeignKeys = await ReadChildForeignKeysAsync(connection, schemaName, tableName, cancellationToken);

        var rules = LoadRules();
        if (includeReferencedDisplayColumns)
        {
            if (childForeignKeys.Count > 0)
                childForeignKeys = await AttachChildTableOwnKeysAsync(connection, childForeignKeys, rules, cancellationToken);
        }
        // Always read (the lookup shape of each referenced table); the display columns only when the template asks.
        foreignKeys = await AttachReferencedDisplayColumnsAsync(connection, foreignKeys, rules, includeReferencedDisplayColumns, cancellationToken);
        var columnNames = rawColumns.Select(c => Named(c.Name)).ToList();

        var columns = rawColumns.Select(c => BuildColumnModel(c, rules, tableName)).ToList();
        var primaryKeyColumns = columns.Where(c => c.IsPrimaryKey).OrderBy(c => c.OrdinalPosition).ToList();

        var (hasActivePair, activeCol, inactiveCol) = EvaluatePair(rules, "IsActiveFlag", columnNames, columns);
        var (hasStartEnd, startCol, endCol) = EvaluatePair(rules, "StartEndDate", columnNames, columns);
        var (hasSoftDelete, deletedCol, deletedDateCol) = EvaluatePair(rules, "SoftDelete", columnNames, columns);

        // Exact-name only (not a SpecialLogicColumns.config pattern rule -- that engine only matches one
        // column per side, and this needs two per side).
        ColumnModel? FindExact(string name) => columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(name));
        var inDateCol = FindExact("DateIn");
        var inTimeCol = FindExact("TimeIn");
        var outDateCol = FindExact("DateOut");
        var outTimeCol = FindExact("TimeOut");
        bool hasInOutDateTime = inDateCol is not null && inTimeCol is not null && outDateCol is not null && outTimeCol is not null;

        var rows = includeRowData
            ? await ReadRowsAsync(connection, schemaName, tableName, columns, primaryKeyColumns, cancellationToken)
            : [];

        return new TableModel
        {
            SchemaName = schemaName,
            TableName = Named(tableName),
            DatabaseTableName = WhenDifferent(tableName, Named(tableName)),
            QuotedName = QuotedTable(schemaName, tableName),
            Description = await ReadTableDescriptionAsync(connection, schemaName, tableName, cancellationToken),
            IsSystemVersioned = await ReadIsSystemVersionedAsync(connection, schemaName, tableName, cancellationToken),
            ServerVersion = await ReadServerVersionAsync(connection, cancellationToken),
            Dialect = Dialect,
            IsReservedWordName = tableName.IsSqlReservedWord(),
            IsCSharpReservedWordName = Named(tableName).IsCSharpReservedWord(),
            Columns = columns,
            PrimaryKeyColumns = primaryKeyColumns,
            KeySource = keyChoice.Source,
            KeyAdvice = keyChoice.Advice,
            DisplayColumns = columns.SelectDisplayColumns(foreignKeys.SelectMany(fk => fk.ReferencingColumns).ToList()),
            HasReferencedDisplayColumns = includeReferencedDisplayColumns,
            LookupShape = new LookupShape(LookupShape.Looks(columns, foreignKeys.Count), await ReadRowCountAsync(connection, schemaName, tableName, cancellationToken), LookupShape.HasKeyAndText(columns), RowsCounted: true),
            HasRowData = includeRowData,
            Rows = rows,
            ForeignKeys = foreignKeys,
            ChildForeignKeys = childForeignKeys,
            Indexes = (await ReadIndexRowsAsync(connection, schemaName, tableName, cancellationToken)).Select(row => new IndexModel(row.Name, row.IsUnique, row.Columns)).ToList(),
            PartialIndexes = await ReadPartialIndexesAsync(connection, schemaName, tableName, cancellationToken),
            CheckConstraints = await ReadCheckConstraintsAsync(connection, schemaName, tableName, cancellationToken),
            Triggers = await ReadTriggersAsync(connection, schemaName, tableName, cancellationToken),
            HasActiveInactivePair = hasActivePair,
            ActiveColumn = activeCol,
            InactiveDateColumn = inactiveCol,
            HasStartEndDatePair = hasStartEnd,
            StartDateColumn = startCol,
            EndDateColumn = endCol,
            HasSoftDelete = hasSoftDelete,
            IsDeletedColumn = deletedCol,
            DeletedDateColumn = deletedDateCol,
            HasInOutDateTimePair = hasInOutDateTime,
            InDateColumn = hasInOutDateTime ? inDateCol : null,
            InTimeColumn = hasInOutDateTime ? inTimeCol : null,
            OutDateColumn = hasInOutDateTime ? outDateCol : null,
            OutTimeColumn = hasInOutDateTime ? outTimeCol : null
        };
    }

    private static int? RankInCategory(SpecialLogicRuleSet rules, string category, string columnName)
    {
        var rule = rules.PerColumn(category);
        return rule?.MatchRank(columnName);
    }

    // A Lookup/WinUI3 parent-name display shows a human-recognizable NAME, so it must be a plain, bounded
    // string column -- not just "anything that isn't a blob". Restricting eligibility to actual string types
    // prevents any numeric/date/etc. column from being chosen as a display column in the first place (a plain int
    // "MonthNumber" matching the "*Number" pattern meant for a string business key rendered as `row.MonthNumber?.ToString()`,
    // which does not compile for a non-nullable int), matching DisplayColumnSelector's own fallback path.
    private static bool IsDisplayEligibleType(SqlDbType t) =>
        t is SqlDbType.Char or SqlDbType.VarChar or SqlDbType.NChar or SqlDbType.NVarChar;

    /// <summary> WriteFor each foreign key, reads the referenced table's columns (one catalog query per distinct table) and
    /// records which of them are its display columns. </summary>
    private async Task<List<ForeignKeyModel>> AttachReferencedDisplayColumnsAsync(
        DbConnection connection, List<ForeignKeyModel> foreignKeys, SpecialLogicRuleSet rules, bool includeDisplayColumns, CancellationToken cancellationToken)
    {
        var displayColumnsByTable = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var displayDbColumnsByTable = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var lookupShapeByTable = new Dictionary<string, LookupShape>(StringComparer.OrdinalIgnoreCase);
        var primaryKeyByTable = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var result = new List<ForeignKeyModel>();

        foreach (var fk in foreignKeys)
        {
            string referencedName = QuotedTable(fk.ReferencedSchema, fk.ReferencedDbTable);
            if (!displayColumnsByTable.TryGetValue(referencedName, out var displayColumns))
            {
                var referencedColumns = (await ReadKeyColumnsOnlyAsync(connection, fk.ReferencedSchema, fk.ReferencedDbTable, cancellationToken))
                    .Select(raw => BuildColumnModel(raw, rules, fk.ReferencedDbTable))
                    .ToList();
                var referencedForeignKeys = await ReadForeignKeysAsync(connection, fk.ReferencedSchema, fk.ReferencedDbTable, cancellationToken);
                var displayModels = includeDisplayColumns
                    ? referencedColumns.SelectDisplayColumns(referencedForeignKeys.SelectMany(f => f.ReferencingColumns).ToList()).ToList()
                    : [];
                displayColumns = displayModels.Select(c => c.Name).ToList();
                displayColumnsByTable[referencedName] = displayColumns;
                displayDbColumnsByTable[referencedName] = displayModels.Select(c => c.DbName).ToList();
                primaryKeyByTable[referencedName] = referencedColumns.Where(c => c.IsPrimaryKey).Select(c => c.Name).ToList();
                lookupShapeByTable[referencedName] = new LookupShape(
                    LookupShape.Looks(referencedColumns, referencedForeignKeys.Count),
                    await ReadRowCountAsync(connection, fk.ReferencedSchema, fk.ReferencedDbTable, cancellationToken),
                    LookupShape.HasKeyAndText(referencedColumns), RowsCounted: true);
            }

            result.Add(new ForeignKeyModel
            {
                ConstraintName = fk.ConstraintName,
                ReferencingColumns = fk.ReferencingColumns,
                ReferencedSchema = fk.ReferencedSchema,
                ReferencedTable = fk.ReferencedTable,
                ReferencedColumns = fk.ReferencedColumns,
                DeleteRule = fk.DeleteRule,
                ReferencingDatabaseColumns = fk.ReferencingDatabaseColumns,
                ReferencedDatabaseTable = fk.ReferencedDatabaseTable,
                ReferencedDatabaseColumns = fk.ReferencedDatabaseColumns,
                ReferencedDisplayColumns = displayColumns,
                ReferencedDisplayDatabaseColumns = _naming == NamingStyle.AsIs && KeepsNames(displayDbColumnsByTable[referencedName]) ? null : displayDbColumnsByTable[referencedName],
                ReferencedLookupShape = lookupShapeByTable[referencedName],
                ReferencesPrimaryKey = fk.ReferencedColumns.Count == primaryKeyByTable[referencedName].Count
                    && fk.ReferencedColumns.All(c => primaryKeyByTable[referencedName].Contains(c, StringComparer.OrdinalIgnoreCase))
            });
        }

        return result;
    }

    /// <summary> WriteFor each child (referencing) table, reads its own primary key and its own full foreign-key list
    /// (with THEIR referenced display columns resolved too) so a generated child grid can hide the child's
    /// identity column and resolve its OTHER foreign keys to a display name -- the same building blocks
    /// AttachReferencedDisplayColumnsAsync already uses for the primary table's own drop-downs, reused per child
    /// table instead of per referenced table. One extra catalog round-trip per distinct child table. </summary>
    private async Task<List<ChildForeignKeyModel>> AttachChildTableOwnKeysAsync(
        DbConnection connection, List<ChildForeignKeyModel> childForeignKeys, SpecialLogicRuleSet rules, CancellationToken cancellationToken)
    {
        var result = new List<ChildForeignKeyModel>();
        foreach (var child in childForeignKeys)
        {
            var childColumns = (await ReadKeyColumnsOnlyAsync(connection, child.ReferencingSchema, child.ReferencingDbTable, cancellationToken))
                .Select(raw => BuildColumnModel(raw, rules, child.ReferencingDbTable))
                .ToList();
            var childPrimaryKeyColumns = childColumns
                .Where(c => c.IsPrimaryKey).OrderBy(c => c.OrdinalPosition).Select(c => c.Name).ToList();
            var childForeignKeysOfItsOwn = await ReadForeignKeysAsync(connection, child.ReferencingSchema, child.ReferencingDbTable, cancellationToken);
            childForeignKeysOfItsOwn = await AttachReferencedDisplayColumnsAsync(connection, childForeignKeysOfItsOwn, rules, true, cancellationToken);
            bool childHasChildren = (await ReadChildForeignKeysAsync(connection, child.ReferencingSchema, child.ReferencingDbTable, cancellationToken)).Count > 0;

            result.Add(new ChildForeignKeyModel
            {
                ConstraintName = child.ConstraintName,
                ReferencingSchema = child.ReferencingSchema,
                ReferencingTable = child.ReferencingTable,
                ReferencingDatabaseTable = child.ReferencingDatabaseTable,
                ReferencingColumns = child.ReferencingColumns,
                ReferencedColumns = child.ReferencedColumns,
                ReferencingPrimaryKeyColumns = childPrimaryKeyColumns,
                ReferencingTableForeignKeys = childForeignKeysOfItsOwn,
                ReferencingTableColumns = childColumns,
                ReferencingTableHasChildren = childHasChildren
            });
        }
        return result;
    }

    private static bool MatchesCategory(SpecialLogicRuleSet rules, string category, string columnName)
    {
        var rule = rules.PerColumn(category);
        return rule is not null && rule.MatchesColumnRule(columnName);
    }

    private static (bool, ColumnModel?, ColumnModel?) EvaluatePair(
        SpecialLogicRuleSet rules, string category, List<string> columnNames, List<ColumnModel> columns)
    {
        var rule = rules.Pair(category);
        if (rule is null)
            return (false, null, null);

        var match = rule.EvaluatePairRule(columnNames);
        if (match is null)
            return (false, null, null);

        var flagColumn = columns.First(c => c.Name.EqualsIgnoreCase(match.Value.FlagColumn));
        var companionColumn = columns.First(c => c.Name.EqualsIgnoreCase(match.Value.CompanionColumn));
        return (true, flagColumn, companionColumn);
    }

    /// <summary> Gives each column the CHECK constraints that name it: <paramref name="checks"/> pairs a column (null when the catalog does not say which one) with a definition; a definition with no
    /// column is matched by the one column it mentions. A constraint over several columns belongs to none. </summary>
    protected static List<RawColumn> WithChecks(List<RawColumn> columns, IEnumerable<(string? Column, string Definition)> checks)
    {
        var byColumn = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (column, definition) in checks)
        {
            string? name = column ?? CheckConstraintParser.SingleColumn(definition);
            // a constraint that puts two date columns in order belongs to the one that must not be earlier
            if (name is null && CheckConstraintParser.DateOrder(definition) is { } order && columns.Any(c => c.Name.EqualsIgnoreCase(order.Start)))
                name = order.End;
            if (name is null || !columns.Any(c => c.Name.EqualsIgnoreCase(name)))
                continue;
            if (!byColumn.TryGetValue(name, out var list))
                byColumn[name] = list = [];
            list.Add(definition);
        }
        return columns.Select(c => byColumn.TryGetValue(c.Name, out var list) ? c with { CheckDefinitions = list } : c).ToList();
    }

    /// <summary> Gives each column the comment the database holds for it (<paramref name="descriptions"/>: database column name and text; an empty text is no comment). </summary>
    protected static List<RawColumn> WithDescriptions(List<RawColumn> columns, IEnumerable<(string Column, string Text)> descriptions)
    {
        var byColumn = descriptions.Where(d => !string.IsNullOrWhiteSpace(d.Text)).GroupBy(d => d.Column, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Text.Trim(), StringComparer.OrdinalIgnoreCase);
        return columns.Select(c => byColumn.TryGetValue(c.Name, out string? text) ? c with { Description = text } : c).ToList();
    }

    /// <summary> The date column a CHECK constraint says this date column must not be earlier than; the constraint is kept by the column that must not be earlier (<see cref="WithChecks"/>). </summary>
    private static string? DateOrderFromChecks(RawColumn raw) =>
        (raw.CheckDefinitions ?? []).Select(CheckConstraintParser.DateOrder).FirstOrDefault(o => o is { } order && order.End.EqualsIgnoreCase(raw.Name))?.Start;

    /// <summary> The values a text column's CHECK constraint lists (SQL Server and MySQL spell it as an OR chain or an IN list), which make it a drop-down like a MySQL enum. </summary>
    private static List<string>? ListFromChecks(RawColumn raw, bool isString) =>
        !isString || raw.CheckDefinitions is null ? null : raw.CheckDefinitions.Select(d => CheckConstraintParser.ParseList(d, raw.Name)).FirstOrDefault(v => v is not null);

    /// <summary> The notation a text column's CHECK constraints put on it: a LIKE first, else a length. </summary>
    private static TextNotation? TextFromChecks(RawColumn raw) =>
        (raw.CheckDefinitions ?? []).Select(d => CheckTextParser.Parse(d, raw.Name)).Where(n => n is not null).OrderByDescending(n => n!.Noun.StartsWith("text that matches", StringComparison.Ordinal)).FirstOrDefault();

    /// <summary> The limits all of a numeric column's CHECK constraints put on it together. </summary>
    private static CheckRange? RangeFromChecks(RawColumn raw)
    {
        CheckRange? range = null;
        foreach (string definition in raw.CheckDefinitions ?? [])
            if (CheckConstraintParser.ParseRange(definition, raw.Name) is { } parsed)
                range = range is null ? parsed : range.Combine(parsed);
        return range;
    }

    /// <summary> Columns the project says hold money (<c>MoneyColumns</c>) or never do (<c>NotMoneyColumns</c>): a column name for every table or <c>Table.Column</c>, by the database's name or the generated one. </summary>
    public IReadOnlyCollection<string>? MoneyColumns { get; set; }
    public IReadOnlyCollection<string>? NotMoneyColumns { get; set; }

    private bool Lists(IReadOnlyCollection<string>? entries, string table, string dbName, string name) =>
        entries is { Count: > 0 } && entries.Any(entry => entry.EqualsIgnoreCase(dbName) || entry.EqualsIgnoreCase(name)
            || entry.EqualsIgnoreCase($"{table}.{dbName}") || entry.EqualsIgnoreCase($"{Named(table)}.{name}"));

    /// <summary> Whether a decimal or floating-point column is shown as currency: the project's lists first, then its name, then (MySQL has no money type) the size a money column is given there,
    /// decimal(19,4) or decimal(10,4), unless the name says it counts or measures something. </summary>
    private bool IsCurrency(RawColumn raw, SqlDbType sqlType, string name, string table)
    {
        if (Lists(NotMoneyColumns, table, raw.Name, name))
            return false;
        if (Lists(MoneyColumns, table, raw.Name, name) || NumericClassifier.IsCurrencyName(name))
            return true;
        return Dialect == SqlDialect.MySql && sqlType == SqlDbType.Decimal && NumericClassifier.IsMoneySize(raw.Precision, raw.Scale) && !NumericClassifier.IsNotMoneyName(name);
    }

    private ColumnModel BuildColumnModel(RawColumn raw, SpecialLogicRuleSet rules, string tableName)
    {
        var sqlType = SqlTypeClassifier.MapSqlTypeName(raw.SqlTypeName);
        bool isInteger = SqlTypeClassifier.IsIntegerColumn(sqlType);
        bool isNumeric = SqlTypeClassifier.IsNumericColumn(sqlType);
        bool isMoney = SqlTypeClassifier.IsMoneyColumn(sqlType);
        bool isString = SqlTypeClassifier.IsStringColumn(sqlType);
        bool isDate = SqlTypeClassifier.IsDateColumn(sqlType);
        bool isBoolean = SqlTypeClassifier.IsBooleanColumn(sqlType);

        int? maxLength = isString || sqlType is SqlDbType.Binary or SqlDbType.VarBinary ? raw.MaxLength : null;

        // Everything that classifies a column by its name (audit columns, the special-logic rules, a currency name) reads the generated name, so
        // customer_id and CustomerId are the same column to every rule; the SQL keeps the real name.
        string name = Named(raw.Name);

        return new ColumnModel
        {
            Name = name,
            DatabaseName = WhenDifferent(raw.Name, name),
            QuotedName = Quote(raw.Name),
            SqlType = sqlType,
            SqlTypeDeclaration = raw.DeclarationOverride ?? SqlTypeClassifier.BuildDeclaration(raw.SqlTypeName, sqlType, raw.MaxLength, raw.Precision, raw.Scale),
            MaxLength = maxLength,
            Precision = sqlType == SqlDbType.Decimal ? raw.Precision : null,
            Scale = sqlType == SqlDbType.Decimal ? raw.Scale : null,
            IsNullable = raw.IsNullable,
            OrdinalPosition = raw.OrdinalPosition,
            IsIdentity = raw.IsIdentity,
            IdentitySeed = raw.IdentitySeed,
            IdentityIncrement = raw.IdentityIncrement,
            IsPrimaryKey = raw.IsPrimaryKey,
            IsInUniqueIndex = raw.IsInUniqueIndex,
            ComputedDefinition = raw.ComputedDefinition,
            DatabaseDefaultSql = raw.DefaultDefinition,
            SuggestedCSharpDefaultValueLiteral = ColumnDefaultResolver.Resolve(
                raw.Name, sqlType, raw.DefaultForCSharp ?? raw.DefaultDefinition, isBoolean, isDate, isMoney, isNumeric, isInteger, isString),
            Choices = raw.Choices ?? ListFromChecks(raw, isString),
            DbEnumType = raw.EnumType,
            DbTextType = raw.TextType,
            DbSpatialType = raw.SpatialType,
            DbSrid = raw.Srid,
            SetValues = raw.SetValues,
            DbBitWidth = raw.BitWidth,
            Check = isNumeric || isInteger || isMoney ? RangeFromChecks(raw) : null,
            CheckNotation = isString ? TextFromChecks(raw) : null,
            NotBeforeColumn = isDate && DateOrderFromChecks(raw) is { } startColumn ? Named(startColumn) : null,
            Description = raw.Description,
            IsCurrencyColumn = isMoney || (sqlType is SqlDbType.Decimal or SqlDbType.Float or SqlDbType.Real && IsCurrency(raw, sqlType, name, tableName)),
            IsCreateDateColumn = isDate && MatchesCategory(rules, "CreateDateColumn", name),
            DisplayRank = IsDisplayEligibleType(sqlType) ? RankInCategory(rules, "DisplayColumn", name) : null,
            IsCreateUserColumn = MatchesCategory(rules, "CreateUserColumn", name),
            IsModifiedDateColumn = isDate && MatchesCategory(rules, "ModifiedDateColumn", name),
            IsModifiedUserColumn = MatchesCategory(rules, "ModifiedUserColumn", name),
            IsLastChangedDateColumn = isDate && MatchesCategory(rules, "LastChangedDateColumn", name),
            IsInactiveReasonColumn = MatchesCategory(rules, "InactiveReasonColumn", name),
            IsAdminFlagColumn = MatchesCategory(rules, "AdminFlagColumn", name),
            IsFilePathColumn = MatchesCategory(rules, "FilePathColumn", name)
        };
    }

    private async Task<List<ForeignKeyModel>> ReadForeignKeysAsync(DbConnection connection, string schemaName, string tableName, CancellationToken cancellationToken)
    {
        var rows = await ReadForeignKeyRowsAsync(connection, schemaName, tableName, children: false, cancellationToken);
        return rows.Select(r => new ForeignKeyModel
        {
            ConstraintName = r.ConstraintName,
            ReferencingColumns = r.ReferencingColumns.Select(Named).ToList(),
            ReferencedSchema = r.OtherSchema,
            ReferencedTable = Named(r.OtherTable),
            ReferencedColumns = r.ReferencedColumns.Select(Named).ToList(),
            ReferencingDatabaseColumns = _naming == NamingStyle.AsIs && KeepsNames(r.ReferencingColumns) ? null : r.ReferencingColumns,
            ReferencedDatabaseTable = WhenDifferent(r.OtherTable, Named(r.OtherTable)),
            ReferencedDatabaseColumns = _naming == NamingStyle.AsIs && KeepsNames(r.ReferencedColumns) ? null : r.ReferencedColumns,
            DeleteRule = r.DeleteRule
        }).ToList();
    }

    /// <summary> Other tables that have a foreign key pointing back at this one (TableModel.ChildForeignKeys) --
    /// e.g. finding that E_TimeSheetDetail has an FK to E_TimeSheet's primary key, so a template could offer
    /// to generate a child grid of E_TimeSheetDetail rows on E_TimeSheet's detail screen. </summary>
    private async Task<List<ChildForeignKeyModel>> ReadChildForeignKeysAsync(DbConnection connection, string schemaName, string tableName, CancellationToken cancellationToken)
    {
        var rows = await ReadForeignKeyRowsAsync(connection, schemaName, tableName, children: true, cancellationToken);
        // a table of another schema is not part of this run, so it has no entity or screen for a child grid to open
        return rows.Where(r => r.OtherSchema.EqualsIgnoreCase(schemaName)).Select(r => new ChildForeignKeyModel
        {
            ConstraintName = r.ConstraintName,
            ReferencingSchema = r.OtherSchema,
            ReferencingTable = Named(r.OtherTable),
            ReferencingDatabaseTable = WhenDifferent(r.OtherTable, Named(r.OtherTable)),
            ReferencingColumns = r.ReferencingColumns.Select(Named).ToList(),
            ReferencedColumns = r.ReferencedColumns.Select(Named).ToList()
        }).ToList();
    }

    /// <summary> Groups catalog rows (one per column pair) into one <see cref="ForeignKeyRow"/> per constraint: a composite foreign
    /// key spans several rows. The key includes the other table, because PostgreSQL only requires a constraint name to be unique per table. </summary>
    protected static async Task<List<ForeignKeyRow>> GroupForeignKeyRowsAsync(DbDataReader reader, CancellationToken cancellationToken)
    {
        var grouped = new Dictionary<(string, string, string), ForeignKeyRow>();
        var order = new List<ForeignKeyRow>();
        while (await reader.ReadAsync(cancellationToken))
        {
            string constraintName = reader.GetString(reader.GetOrdinal("ConstraintName"));
            string otherSchema = reader.GetString(reader.GetOrdinal("OtherSchema"));
            string otherTable = reader.GetString(reader.GetOrdinal("OtherTable"));
            var key = (constraintName, otherSchema, otherTable);
            if (!grouped.TryGetValue(key, out var row))
            {
                row = new ForeignKeyRow(constraintName, otherSchema, otherTable, [], [], ForeignKeyDeleteRules.Parse(reader.GetString(reader.GetOrdinal("DeleteRule"))));
                grouped[key] = row;
                order.Add(row);
            }

            row.ReferencingColumns.Add(reader.GetString(reader.GetOrdinal("ReferencingColumn")));
            row.ReferencedColumns.Add(reader.GetString(reader.GetOrdinal("ReferencedColumn")));
        }

        return order;
    }
}
