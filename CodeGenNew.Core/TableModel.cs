using System.Data;
using CodeGenNew.Core.Desktop;
using CodeGenNew.Core.Naming;
using CodeGenNew.Core.Usage;
using CodeGenNew.Core.Junction;

namespace CodeGenNew.Core;

public enum SqlDialect { SqlServer, PostgreSql, MySql, Sqlite }

/// <summary> Everything a template needs to know about one selected table, built fresh by CodeGenNew.SchemaIntrospection each time a table is selected. </summary>
public class TableModel
{
    #region Private Variables
    private bool? _isNameActiveTable;
    private bool? _isJunctionTable;
    private List<ColumnModel>? _junctionCandidateColumns;
    private List<ForeignKeyModel>? _junctionForeignKeys;
    private JunctionShape? _junction;
    private Dictionary<string, ForeignKeyModel>? _foreignKeyByColumn;
    #endregion

    /// <summary> The column of that name (any case), or null when the name is null or there is no such column. </summary>
    public ColumnModel? FindColumn(string? name) => name is null ? null : Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(name));

    public required string SchemaName { get; init; }
    /// <summary> The name generated code uses (a C# class, a file, a route). </summary>
    public required string TableName { get; init; }

    /// <summary> The table's real name in the database when the project's naming style changed <see cref="TableName"/> (customer_item -> CustomerItem); null when they are the same. </summary>
    public string? DatabaseTableName { get; init; }

    /// <summary> Columns whose database type CodeGenNew does not map (PostGIS geometry, a range of timestamps ...): they come through as an unsupported object column that an EF Core
    /// context cannot map, so the project lists them in IgnoredColumns. </summary>
    public IEnumerable<ColumnModel> UnsupportedColumns => Columns.Where(c => c.IsVariantColumn);

    /// <summary> The name SQL text uses: the database's own name. </summary>
    public string DbTableName => DatabaseTableName ?? TableName;

    public required string QuotedName { get; init; }

    /// <summary> The table's name as lower case words, without an E_ or SY_ prefix: "time sheet". </summary>
    public string Words => ScreenNames.Words(ScreenNames.BaseName(TableName)).ToLowerInvariant();

    /// <summary> The same words for several rows: "time sheets". </summary>
    public string PluralWords => Words.Pluralize();

    /// <summary> Which database the table was read from; a template that writes SQL text branches on it (T-SQL vs PostgreSQL). Given when the table is made, with no default. </summary>
    public required SqlDialect Dialect { get; init; }
    /// <summary> The database is PostgreSQL. </summary>
    public bool IsPostgreSql => Dialect == SqlDialect.PostgreSql;
    /// <summary> The database is SQL Server. </summary>
    public bool IsSqlServer => Dialect == SqlDialect.SqlServer;
    /// <summary> The database is MySQL (or MariaDB, which speaks the same protocol). </summary>
    public bool IsMySql => Dialect == SqlDialect.MySql;
    /// <summary> The database is SQLite. </summary>
    public bool IsSqlite => Dialect == SqlDialect.Sqlite;
    public bool IsReservedWordName { get; init; }
    public bool IsCSharpReservedWordName { get; init; }

    public required List<ColumnModel> Columns { get; init; }

    /// <summary> Ordered; supports composite and GUID primary keys (not just a single int identity column). </summary>
    public required List<ColumnModel> PrimaryKeyColumns { get; init; }
    public bool HasPrimaryKey => PrimaryKeyColumns.Count > 0;

    /// <summary> What stands in for a primary key the database does not declare ("the unique index IX_X", "the identity column", "the KeyColumns setting"); null when the key is the declared one or there is none. </summary>
    public string? KeySource { get; init; }

    /// <summary> WriteFor a table with no key: why none was found and what to do about it; for one whose key stands in for a declared primary key: why a KeyColumns entry was not used. Null otherwise. </summary>
    public string? KeyAdvice { get; init; }

    /// <summary> See PrimaryKeyShape and TemplateConfig.RequiresSingleKey (Docs/Reference.md) --
    /// several templates need more than just HasPrimaryKey. </summary>
    /// <summary> What the database says about the table (SQL Server <c>MS_Description</c>, PostgreSQL <c>COMMENT ON TABLE</c>, MySQL <c>COMMENT</c>); null when it says nothing. </summary>
    public string? Description { get; init; }

    /// <summary> True for a MariaDB table created <c>WITH SYSTEM VERSIONING</c> (it keeps the old versions of its rows); the create script writes that back. </summary>
    public bool IsSystemVersioned { get; init; }

    /// <summary> The server's own version text (<c>SELECT VERSION()</c>) for the provider that tells MySQL from MariaDB by it; null otherwise. A template of one table has no <see cref="DatabaseModel"/>,
    /// so this is how it learns the server (see <see cref="ProjectSettings.ForServer"/>). </summary>
    public string? ServerVersion { get; init; }

    /// <summary> True when API_Crud writes an API for the table under these project settings: a single whole-number key, not a name/active table, not one the project says has no repository (an enum). </summary>
    public bool HasCrudApi(ProjectSettings project) =>
        PrimaryKeyShape == PrimaryKeyShape.SingleIntPK && !IsNameActiveTable && project.NoRepository(TableName, LookupShape) != true && !project.IsApprovalSide(TableName) && !project.IsSubscriptionManaged(TableName) && !FeatureFlagTables.IsFeatureTable(project, TableName) && !FeatureFlagTables.IsPlanLinkTable(project, TableName) && !TokenPlan.IsListed(TableName, project) && !UsagePlan.IsListed(TableName, project) && !UsagePlan.IsRollupTable(TableName, project);

    /// <summary> True when API_Crud writes an API for a table whose single key is a uniqueidentifier or text (<c>CrudApi&lt;TEntity, TRepo, TKey&gt;</c>), under the same exclusions as <see cref="HasCrudApi"/>.
    /// <see cref="HasCrudApi"/> is false for these tables. </summary>
    public bool HasKeyedCrudApi(ProjectSettings project) =>
        PrimaryKeyShape is PrimaryKeyShape.SingleUniqueIdPK or PrimaryKeyShape.SingleTextPK && !IsNameActiveTable && project.NoRepository(TableName, LookupShape) != true && !project.IsSubscriptionManaged(TableName) && !FeatureFlagTables.IsFeatureTable(project, TableName) && !TokenPlan.IsListed(TableName, project) && !UsagePlan.IsListed(TableName, project) && !UsagePlan.IsRollupTable(TableName, project);

    /// <summary> True when API_Crud writes a name/active API for the table (a <c>NameActiveCrudApi</c> over its <c>NameActiveRepo</c>): a single whole-number key, the Name and IsActive shape, not an enum and not a table the project lists in <c>NoApiTables</c> (a user table with password hashes stays out).and not a table the project lists in <c>NoApiTables</c> (a user table with password hashes stays out).
    /// Only the ASP.NET API and the Angular templates handle these tables; the other stacks still leave them out (<see cref="HasCrudApi"/> is false for them). </summary>
    public bool HasNameActiveApi(ProjectSettings project) =>
        PrimaryKeyShape == PrimaryKeyShape.SingleIntPK && IsNameActiveTable && project.NoRepository(TableName, LookupShape) != true && project.NoApi(TableName, LookupShape) != true;

    /// <summary> True when the Python and Rust APIs serve the table: a plain CRUD API of any key type, or a name/active API (<see cref="NameActiveShape"/>). </summary>
    public bool HasPythonRustApi(ProjectSettings project) => HasCrudApiOfAnyKey(project) || HasNameActiveApi(project);

    /// <summary> True when the table also gets a search endpoint (API_Search): it has an API and is not a bare lookup table, or it is one the project lists in <c>Screens</c> (a list screen reads its rows a page at a time). </summary>
    public bool HasSearchApi(ProjectSettings project) => HasCrudApi(project) && NeedsSearch(project);

    /// <summary> True when the ASP.NET API has a plain CRUD API for the table, whatever its key (int, uniqueidentifier or text): the tables the request files, API tests and API documents list. </summary>
    public bool HasCrudApiOfAnyKey(ProjectSettings project) => HasCrudApi(project) || HasKeyedCrudApi(project);

    /// <summary> True when that API also has a search endpoint, whatever the key. </summary>
    public bool HasSearchApiOfAnyKey(ProjectSettings project) => HasSearchApi(project) || HasKeyedSearchApi(project);

    /// <summary> The same rule for a table with a uniqueidentifier or text key (<see cref="HasKeyedCrudApi"/>); only the stacks listed in <see cref="KeyType.StackHandlesEveryKey"/> use it. </summary>
    public bool HasKeyedSearchApi(ProjectSettings project) => HasKeyedCrudApi(project) && NeedsSearch(project);

    /// <summary> A log table (a queue, inbound, ledger or archive table is one too) is a read-only list read a page at a time, so it has a search endpoint even when its few columns look like a lookup table. </summary>
    private bool NeedsSearch(ProjectSettings project) => NeedsOwnSearch(project) || RequiredParentScreens.Adds(TableName, project);

    /// <summary> The same rule without the tables <see cref="RequiredParentScreens"/> adds, which it starts from. </summary>
    internal bool NeedsOwnSearch(ProjectSettings project) => !LookupShape.LooksLikeLookup || project.Screens.Contains(TableName, StringComparer.OrdinalIgnoreCase) || LogTablePlan.IsListed(TableName, project);

    public PrimaryKeyShape PrimaryKeyShape =>
        PrimaryKeyColumns.Count == 0 ? PrimaryKeyShape.NoPK :
        PrimaryKeyColumns.Count > 1 ? PrimaryKeyShape.CompositePK :
        PrimaryKeyColumns[0].IsGuidColumn ? PrimaryKeyShape.SingleUniqueIdPK :
        PrimaryKeyColumns[0].IsIntegerColumn ? PrimaryKeyShape.SingleIntPK :
        PrimaryKeyColumns[0].IsStringColumn && !PrimaryKeyColumns[0].IsLargeTextColumn ? PrimaryKeyShape.SingleTextPK :
        PrimaryKeyShape.SingleOtherPK;

    /// <summary> How the key travels through every layer (C#, TypeScript and Python types, route segment, empty value); null when the table has no single key of a supported type. </summary>
    public KeyType? PrimaryKeyType => KeyType.Of(this);

    /// <summary> The key type of a single-column foreign key of this table: the type of the referencing column, which is the type of the key it points at. A drop-down, a "name of" lookup
    /// and a child grid compare codes to codes through it. Null when the foreign key has several columns, the column is not here, or its type is not a key type. </summary>
    public KeyType? ForeignKeyType(ForeignKeyModel foreignKey) => KeyType.OfForeignKey(Columns, foreignKey);

    /// <summary> A NOT NULL text column called exactly "Name" plus a NOT NULL bit column called exactly "IsActive" (<see cref="RequiredNameColumn"/> and <see cref="IsActiveColumn"/>): the one shape test the
    /// API, entity and repository templates and the WinUI3 CRUD-screen family share. Such a table's repository is a NameActiveRepo, not a GenericRepo -- see
    /// TemplateConfig.RequiresNotNameActiveTable (Docs/Reference.md) for which templates that rules out and why. Exact-name match, not a SpecialLogicColumns.config pattern rule. </summary>
    public bool IsNameActiveTable => _isNameActiveTable ??= HasNameActiveShape(Columns) && !IsNameUniquePerParent;

    /// <summary> The name is unique only together with a parent (a unique index of a foreign key and <c>Name</c>, none on <c>Name</c> alone): two rows of different parents may share it, which the name / active rules would refuse. </summary>
    private bool IsNameUniquePerParent
    {
        get
        {
            if (FindRequiredName(Columns) is not { } name)
                return false;
            var named = Indexes.Where(i => i.IsUnique && i.Columns.Any(c => c.EqualsIgnoreCase(name.DbName))).ToList();
            return named.Count > 0 && named.All(i => i.Columns.Any(c => ForeignKeys.Any(f => f.ReferencingColumns.Any(k => FindColumn(k) is { } key && key != name && key.DbName.EqualsIgnoreCase(c)))));
        }
    }

    /// <summary> The columns whose properties the entity gets from its base class (a name / active table's Name and IsActive). The entity class cannot put <c>[Column]</c> on them, so the context maps them. </summary>
    public IReadOnlyList<ColumnModel> BaseClassColumns => IsNameActiveTable ? [RequiredNameColumn!, IsActiveColumn!] : [];

    /// <summary> Whether these columns are those of a name / active table (see <see cref="IsNameActiveTable"/>): lets a template ask the question of a child table, whose columns it holds but not its model. </summary>
    public static bool HasNameActiveShape(IEnumerable<ColumnModel> columns) =>
        FindRequiredName(columns) is not null && FindIsActive(columns) is not null;

    /// <summary> The NOT NULL text column called exactly "Name" among these columns, or null. </summary>
    public static ColumnModel? FindRequiredName(IEnumerable<ColumnModel> columns) =>
        columns.FirstOrDefault(c => c.IsStringColumn && !c.IsNullable && c.Name == "Name");

    /// <summary> The NOT NULL bit column called exactly "IsActive" among these columns, or null. </summary>
    public static ColumnModel? FindIsActive(IEnumerable<ColumnModel> columns) =>
        columns.FirstOrDefault(c => c.IsBooleanColumn && !c.IsNullable && c.Name == "IsActive");

    /// <summary> A column that records the row's creation and a column that records a later change (see <see cref="AuditTableShape"/>): the tables SP_AuditTable is offered for. </summary>
    public bool IsAuditTable => AuditTableShape.IsAuditTable(Columns.Select(c => c.Name));

    /// <summary> True only when the model was built with row data (a template's .tt.config sets NeedsRowData=true,
    /// e.g. SP_Load.tt). Otherwise Rows is empty because it was never read -- not because the table is empty. </summary>
    public bool HasRowData { get; init; }

    /// <summary> The table's current rows, ordered by primary key; each array holds one value per entry of
    /// Columns (same order), with null for SQL NULL (and for computed columns, which are never read). Format a value for T-SQL with SqlLiteral.Format. </summary>
    public List<object?[]> Rows { get; init; } = [];

    /// <summary> True only when the model was built with ForeignKeyModel.ReferencedDisplayColumns filled in (see there). </summary>
    public bool HasReferencedDisplayColumns { get; init; }

    /// <summary> This table's own display columns (see DisplayColumnSelector), in column order. </summary>
    public List<ColumnModel> DisplayColumns { get; init; } = [];

    /// <summary> Whether this table looks like a small lookup table a project would model as an enum (see LookupShape). </summary>
    public LookupShape LookupShape { get; init; }

    public required List<ForeignKeyModel> ForeignKeys { get; init; }
    public bool HasAtLeastOneForeignKey => ForeignKeys.Count > 0;

    /// <summary> The text column called exactly Name that is NOT NULL (its repository has GetByName), or null. </summary>
    public ColumnModel? RequiredNameColumn => FindRequiredName(Columns);

    /// <summary> The bit column called exactly IsActive that is NOT NULL, or null. Not <see cref="ActiveColumn"/>: that is the active / inactive flag a SpecialLogicColumns.config rule found, whatever its name. </summary>
    public ColumnModel? IsActiveColumn => FindIsActive(Columns);

    /// <summary> The table has a text column called Name that is NOT NULL: its repository has GetByName. </summary>
    public bool HasRequiredNameColumn => RequiredNameColumn is not null;

    /// <summary> The API answers <c>GET &lt;route&gt;/{name}</c> and the clients have <c>findByName</c>: a table with a required Name that is not a name / active table. A text key has none, since
    /// <c>GET &lt;route&gt;/{id}</c> and <c>GET &lt;route&gt;/{name}</c> would be one route. The API, the repository and every client ask this one question. </summary>
    public bool CanFindByName => HasRequiredNameColumn && !IsNameActiveTable && KeyType.Of(this) is { Kind: not KeyKind.Text };
    
    /// <summary> The single-column foreign keys by the name of their column. A real table can have two constraints on one column, so the first one wins. </summary>
    public IReadOnlyDictionary<string, ForeignKeyModel> ForeignKeyByColumn => _foreignKeyByColumn ??= ForeignKeys.Where(f => f.ReferencingColumns.Count == 1)
        .GroupBy(f => f.ReferencingColumns[0], StringComparer.OrdinalIgnoreCase)
        .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

    /// <summary> Other tables that have a foreign key pointing back at this one -- the mirror image of
    /// ForeignKeys. Always computed (not gated behind a template .tt.config flag), same as ForeignKeys. </summary>
    public required List<ChildForeignKeyModel> ChildForeignKeys { get; init; }
    public bool HasAtLeastOneChildForeignKey => ChildForeignKeys.Count > 0;

    /// <summary> The table's indexes, the primary key's included. </summary>
    public IReadOnlyList<IndexModel> Indexes { get; init; } = [];

    /// <summary> The filtered or partial indexes, which <see cref="Indexes"/> leaves out. </summary>
    public IReadOnlyList<PartialIndexModel> PartialIndexes { get; init; } = [];

    /// <summary> Every CHECK constraint of the table, whole, whichever columns it names. </summary>
    public IReadOnlyList<CheckConstraintModel> CheckConstraints { get; init; } = [];

    /// <summary> The triggers of the table. </summary>
    public IReadOnlyList<TriggerModel> Triggers { get; init; } = [];

    /// <summary> True when some index starts with exactly these columns (database names, in any order), so a lookup or join on them can use it. </summary>
    public bool IsIndexed(IReadOnlyList<string> databaseColumns) => Indexes.Any(index =>
        index.Columns.Count >= databaseColumns.Count
        && index.Columns.Take(databaseColumns.Count).ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(databaseColumns));

    public bool IsSelfReferencing(ForeignKeyModel fk) =>
        fk.ReferencedTable.EqualsIgnoreCase(TableName);

    /// <summary> The table's candidate "association" columns for junction-table purposes: every column
    /// except computed columns, audit-classified columns (IsAuditColumn -- Create*/Modif*/Change*/Delete*/
    /// Update*/Activ*/Inactiv*, per AuditColumnClassifier), and a surrogate identity primary key column.
    /// Real junction tables come in two shapes and both need to reduce to exactly these two columns:
    /// a natural composite key (PrimaryKeyColumns = the two FK columns themselves, no separate id) and a
    /// surrogate-id key (an identity PK plus two plain FK columns, e.g. dbo.NameBaseGroupXref's ID +
    /// NameBaseID + GroupID -- confirmed against a real database, 2026-09-25; the surrogate-id shape turned
    /// out to be the one a real table actually used, not the composite-key shape originally assumed). </summary>
    private List<ColumnModel> JunctionCandidateColumns => _junctionCandidateColumns ??=
        Columns.Where(c => !c.IsComputed && !c.IsAuditColumn && !(c.IsIdentity && c.IsPrimaryKey)).ToList();

    /// <summary> A many-to-many "junction"/"bridge" table: exactly two JunctionCandidateColumns, each
    /// individually covered by its own single-column foreign key (to the same parent table or two different
    /// ones -- a self-referencing many-to-many edge, e.g. a "follows" table between rows of the same Users
    /// table, counts too). A composite FK spanning both columns in one constraint does NOT count: that
    /// describes a table whose key duplicates a parent's own composite key, not a many-to-many association.
    /// Purely structural (no name-pattern guessing), unlike most SpecialLogicColumns.config categories. See
    /// The junction editor screen is the UI pattern this supports. </summary>
    public bool IsJunctionTable => _isJunctionTable ??=
        JunctionCandidateColumns.Count == 2 &&
        JunctionCandidateColumns.All(c => ForeignKeys.Any(fk =>
            fk.ReferencingColumns.Count == 1 && fk.ReferencingColumns[0].EqualsIgnoreCase(c.Name)));

    /// <summary> When IsJunctionTable, the two foreign keys that make up the many-to-many association (in
    /// JunctionCandidateColumns order) -- use this instead of ForeignKeys directly, since a junction table
    /// could rarely have another FK that isn't part of the association itself (e.g. a non-audit-named
    /// CreatedByUserId). Empty when IsJunctionTable is false. </summary>
    public List<ForeignKeyModel> JunctionForeignKeys => _junctionForeignKeys ??=
        !IsJunctionTable ? [] : JunctionCandidateColumns
            .Select(c => ForeignKeys.First(fk => fk.ReferencingColumns.Count == 1 && fk.ReferencingColumns[0].EqualsIgnoreCase(c.Name)))
            .ToList();

    /// <summary> When <see cref="IsJunctionTable"/>, the anchor and target sides of the association as the junction routes and screens read them; null otherwise. </summary>
    public JunctionShape? Junction => IsJunctionTable ? _junction ??= new JunctionShape(this) : null;    

    /// <summary> Columns SP_Search.tt, API_Search.tt and CS_Repo.tt's SearchAsync all filter on: every string
    /// column (never a long note: ColumnModel.IsLongTextColumn) that isn't audit-classified (IsAuditColumn -- Create*/Modif*/Change*/Delete*/Update*/Activ*/
    /// Inactiv*, per AuditColumnClassifier) and never a credential (ColumnModel.IsCredentialColumn) -- nobody types into a search box for "who created this row".
    /// Centralized here the same way Pluralizer was
    /// pulled up from three copies, so the three templates -- and every frontend search bar built from this
    /// same list -- can't drift apart on what's searchable. Empty when the table has nothing to filter on
    /// (all-numeric/date/bit columns); SP_Search.tt/API_Search.tt both refuse to generate in that case. </summary>
    public List<ColumnModel> SearchableColumns
    {
        get
        {
            var keys = SearchKeyColumns;
            return Columns.Where(c => c.IsStringColumn && !c.IsAuditColumn && !c.IsLongTextColumn && !c.IsCredentialColumn && !c.IsSpatialColumn && !keys.Contains(c)).Take(MaxSearchFields).ToList();
        }
    }

    /// <summary> The foreign key columns the search can filter by, an exact match on the key (<c>CustomerId = @pCustomerId</c>; NULL or blank means no filter): the routines, the LINQ query and the
    /// API take one optional parameter each, and a screen offers a drop-down of the parent's rows for the ones whose parent it reads. A whole-number, uniqueidentifier or short text key; not the primary
    /// key, an audit or system column, or a flag. A text key is no search box: the drop-down replaces it, so the column is not in <see cref="SearchableColumns"/>. At most <see cref="MaxSearchKeys"/>, in
    /// table order. It needs only the foreign keys, which every model carries, so every template that lists the parameters gets the same list. </summary>
    public List<ColumnModel> SearchKeyColumns =>
        Columns.Where(c => (c.IsIntegerColumn && !c.IsBooleanColumn || c.IsGuidColumn || c.IsStringColumn && !c.IsLongTextColumn && !c.IsCredentialColumn && c.DbCastType is null)
                           && !c.IsPrimaryKey && !c.IsAuditColumn && !c.IsSystemStampColumn && ForeignKeyByColumn.ContainsKey(c.Name))
            .Take(MaxSearchKeys).ToList();

    /// <summary> The most key filters a search has, next to the <see cref="MaxSearchFields"/> text boxes. </summary>
    public const int MaxSearchKeys = 4;

    /// <summary> The most search boxes a search bar gets: a table with 30 text columns would otherwise get an unusable bar and a procedure with 30 filters.
    /// The first eight searchable text columns, in table order, are used. </summary>
    public const int MaxSearchFields = 8;

    // Special-logic, table-level (see Docs/Reference.md). Populated from SpecialLogicColumns.config.
    public bool HasActiveInactivePair { get; init; }
    public ColumnModel? ActiveColumn { get; init; }
    public ColumnModel? InactiveDateColumn { get; init; }

    public bool HasStartEndDatePair { get; init; }
    public ColumnModel? StartDateColumn { get; init; }
    public ColumnModel? EndDateColumn { get; init; }

    public bool HasSoftDelete { get; init; }
    public ColumnModel? IsDeletedColumn { get; init; }
    public ColumnModel? DeletedDateColumn { get; init; }

    /// <summary> Set when the table has all four exact columns DateIn/TimeIn/DateOut/TimeOut
    /// (e.g. the CMS table) -- a separate-date-and-time variant of HasStartEndDatePair that the
    /// pattern-based SpecialLogicColumns.config rules can't express (it needs two columns per side, not
    /// one), so it's detected directly by exact column name instead. </summary>
    public bool HasInOutDateTimePair { get; init; }
    public ColumnModel? InDateColumn { get; init; }
    public ColumnModel? InTimeColumn { get; init; }
    public ColumnModel? OutDateColumn { get; init; }
    public ColumnModel? OutTimeColumn { get; init; }
}
