using System.Data;
using CodeGenNew.Core.Naming;
using CodeGenNew.Core.Web;

namespace CodeGenNew.Core.Python;

/// <summary> One column of a Python table: the attribute name, the JSON name, the Pydantic annotation and the SQLAlchemy column type. <see cref="ReadOnly"/> is a column the database writes (identity or
/// computed, other than the key), which a request body may leave out. </summary>
public sealed record PythonField(ColumnModel Column, string Name, string Json, string Annotation, string SqlAlchemyType, bool ReadOnly)
{
    public bool IsNullable => Column.IsNullable;
}

/// <summary> A filter of the search: the attribute to match, the query-string name. </summary>
public sealed record PythonFilter(PythonField Field, string Query);

/// <summary> A sort the grid may ask for: the name in lower case and the field to order by. </summary>
public sealed record PythonSort(string Name, PythonField Field);

/// <summary> What a Python API needs to know about one table, worked out once from the schema: the SQLAlchemy class, the Pydantic schema, the search and the clone. The templates only lay it out.
/// A column whose type Python has no mapping for here (binary, a type CodeGenNew cannot map) is left out and listed in <see cref="Skipped"/>. </summary>
public sealed class PythonTable
{
    private readonly TableModel _model;
    private readonly ProjectSettings _project;

    private PythonTable(TableModel model, ProjectSettings project)
    {
        _model = model;
        _project = project;
        Model = model;
        Class = PythonNames.Pascal(ScreenNames.BaseName(model.TableName));
        Schema = Class + "Schema";
        Module = PythonNames.Snake(model.TableName);
        Route = BlazorNames.ApiRoute(model.TableName);

        var used = new HashSet<string>(StringComparer.Ordinal);
        var fields = new List<PythonField>();
        var skipped = new List<ColumnModel>();
        foreach (var column in model.Columns)
        {
            var type = TypeOf(column, model.Dialect);
            if (type is null)
            {
                skipped.Add(column);
                continue;
            }

            string name = PythonNames.Ident(PythonNames.Snake(column.Name));
            for (int n = 2; !used.Add(name); n++)
                name = PythonNames.Ident(PythonNames.Snake(column.Name)) + "_" + n;
            fields.Add(new PythonField(column, name, JsonNames.Camel(column.Name), type.Value.Annotation, type.Value.SqlAlchemy, (column.IsIdentity || column.IsComputed) && !column.IsPrimaryKey));
        }

        Fields = fields;
        Skipped = skipped;
        Key = fields.First(f => f.Column.IsPrimaryKey);
        // the user table's password hash is in the model (the sign-in reads it) and in no schema: no answer shows it and no body sets it
        string? hashName = TableShapes.For(model, project).User?.PasswordHash.Name;
        HashField = hashName is null ? null : fields.FirstOrDefault(f => f.Column.Name.EqualsIgnoreCase(hashName));
        SchemaFields = fields.Where(f => f != HashField).ToList();
        Written = SchemaFields.Where(f => !f.Column.IsIdentity && !f.Column.IsComputed).ToList();
        // the audit dates the server sets: a create date and the last-changed date on a new row, the modified and last-changed dates on a changed one (a create date is kept as stored)
        StampedOnNew = Written.Where(f => f.Column.IsDateColumn && f.Column.IsInsertStampColumn).ToList();
        StampedOnChange = Written.Where(f => f.Column.IsDateColumn && (f.Column.IsModifiedDateColumn || f.Column.IsLastChangedDateColumn)).ToList();
        Updated = Written.Where(f => !f.Column.IsPrimaryKey && !StampedOnNew.Contains(f) && !StampedOnChange.Contains(f)).ToList();

        var fieldOf = new Dictionary<ColumnModel, PythonField>();
        foreach (var field in SchemaFields)
            fieldOf.TryAdd(field.Column, field);

        var log = TableShapes.For(model, project).Log;
        var plan = SearchPlan.For(model, [], log);
        Filters = plan.Filters
            .Where(f => f.Column.CSharpBase() == "string" && fieldOf.ContainsKey(f.Column))
            .Select(f => new PythonFilter(fieldOf[f.Column], f.ParameterName)).ToList();
        KeyFilters = plan.KeyFilters.Where(k => fieldOf.ContainsKey(k.Column))
            .Select(k => new PythonFilter(fieldOf[k.Column], k.ParameterName)).ToList();
        Sorts = plan.Sorts.Where(s => fieldOf.ContainsKey(s.Column))
            .Select(s => new PythonSort(s.Name.ToLowerInvariant(), fieldOf[s.Column])).ToList();
        DefaultOrder = plan.DefaultOrder.Where(fieldOf.ContainsKey).Select(c => fieldOf[c]).ToList();
        if (DefaultOrder.Count == 0)
            DefaultOrder = [Key];
        LogStamp = log is not null && fieldOf.TryGetValue(log.Timestamp, out var stamp) ? stamp : null;

        LookupName = model.DisplayColumns.Where(fieldOf.ContainsKey).Select(c => fieldOf[c]).FirstOrDefault();
        ActiveField = model.IsActiveColumn is { } activeColumn && fieldOf.TryGetValue(activeColumn, out var activeField) ? activeField : null;
        LookupActive = LookupName is null ? null : ActiveField;

        if (CloneShape.CanClone(model, project))
            BuildClone();
    }

    public static PythonTable Of(TableModel model, ProjectSettings project) => new(model, project);

    public TableModel Model { get; }

    /// <summary> The SQLAlchemy class: <c>SalesInvoice</c>. </summary>
    public string Class { get; }

    /// <summary> The Pydantic class: <c>SalesInvoiceSchema</c>. </summary>
    public string Schema { get; }

    /// <summary> The module (file) name: <c>sales_invoice</c>. </summary>
    public string Module { get; }

    /// <summary> The route every stack uses for the table: <c>/api/customers</c>. </summary>
    public string Route { get; }

    /// <summary> Every mapped column: what the SQLAlchemy model holds. </summary>
    public IReadOnlyList<PythonField> Fields { get; }

    /// <summary> The fields of the request and response schema: <see cref="Fields"/> without the user table's password hash. </summary>
    public IReadOnlyList<PythonField> SchemaFields { get; }

    /// <summary> The password hash field of the user table (<c>UserTable</c> with <c>ApiAuth</c>); null for any other table. </summary>
    public PythonField? HashField { get; }
    public IReadOnlyList<ColumnModel> Skipped { get; }
    public PythonField Key { get; }

    /// <summary> The fields an INSERT writes: everything the database does not assign. </summary>
    public IReadOnlyList<PythonField> Written { get; }

    /// <summary> The fields an UPDATE sets: the written ones except the key and the audit dates the server stamps. </summary>
    public IReadOnlyList<PythonField> Updated { get; }

    /// <summary> The create and last-changed dates the server sets on a new row: a body need not carry them. </summary>
    public IReadOnlyList<PythonField> StampedOnNew { get; }

    /// <summary> The modified and last-changed dates the server sets on a changed row. </summary>
    public IReadOnlyList<PythonField> StampedOnChange { get; }

    /// <summary> A field the server stamps, so the request schema makes it optional. </summary>
    public bool IsStamped(PythonField field) => StampedOnNew.Contains(field) || StampedOnChange.Contains(field) || SnapshotPlan.IsOwnedColumn(_model, _project, field.Column) || CodeGenNew.Core.Totals.DocumentTotalsPlan.IsOwnedColumn(_model, _project, field.Column);

    /// <summary> The value a column has when nothing was entered, as Python writes it: <c>False</c>, <c>None</c>, <c>""</c>, <c>0</c>. </summary>
    public static string DefaultValue(ColumnModel column) =>
        column.IsBooleanColumn ? "False" : column.IsNullable ? "None" : column.IsStringColumn ? "\"\"" : TemplateHelpers.IsNumber(column) ? "0" : "None";

    /// <summary> Whether the column has left its default, in Python: a yes / no or a text is truthy, a number is not 0. </summary>
    public static string NotDefault(ColumnModel column, string access) =>
        column.IsBooleanColumn || column.IsStringColumn ? $"bool({access})"
        : column.IsNullable ? $"({access} or 0) != 0" : $"{access} != 0";

    /// <summary> The field of the column among the schema fields, or null when there is none (or no column). </summary>
    public PythonField? SchemaFieldOf(ColumnModel? column) => column is null ? null : SchemaFields.FirstOrDefault(f => f.Column.Name.EqualsIgnoreCase(column.Name));

    /// <summary> The field of the column: its attribute in the model and the schema. </summary>
    public PythonField FieldOf(ColumnModel column) => Fields.First(f => f.Column.Name.EqualsIgnoreCase(column.Name));

    /// <summary> The Python expression for "now" in a date field's type. </summary>
    public static string Now(PythonField field) => field.Column.IsDateOnlyColumn ? "date.today()" : "datetime.now()";

    public IReadOnlyList<PythonFilter> Filters { get; }

    /// <summary> The whole-number foreign keys the search can filter by (<see cref="SearchPlan.KeyFilters"/>): an exact match on the key, one optional integer query parameter each. </summary>
    public IReadOnlyList<PythonFilter> KeyFilters { get; }
    public IReadOnlyList<PythonSort> Sorts { get; }

    /// <summary> The order that applies without a sort and follows a chosen one: the best display column, then the key (a log table: the timestamp, then the key, newest first). </summary>
    public IReadOnlyList<PythonField> DefaultOrder { get; private set; }

    /// <summary> The timestamp field of a table in <c>LogTables</c> (an insert-only ledger the API only reads: no write routes, a date range, newest first); null for any other table. </summary>
    public PythonField? LogStamp { get; }

    /// <summary> Null when the table gets no Clone button (<see cref="CloneShape.CanClone"/>); otherwise the value each copied attribute of the new row gets, as Python text, in column order. </summary>
    public IReadOnlyList<(PythonField Field, string Value)>? Clone { get; private set; }

    /// <summary> The field <c>GET &lt;route&gt;/lookup</c> answers as <c>name</c> (the first display column, read as text and blank when null): the list the drop-downs and the "name of" columns of other screens read.
    /// Null when the table has no display column, and then it has no lookup. </summary>
    public PythonField? LookupName { get; }

    /// <summary> The field of the NOT NULL <c>IsActive</c> flag (<see cref="TableModel.IsActiveColumn"/>), or null when the table has none or the schema does not carry it. </summary>
    public PythonField? ActiveField { get; }

    /// <summary> The NOT NULL <c>IsActive</c> flag a lookup answers as <c>isActive</c>, or null (the lookup answers null). </summary>
    public PythonField? LookupActive { get; }

    /// <summary> The fields of a clone that need a free unique value (<c>suggest_free</c>). </summary>
    public IReadOnlyList<PythonField> CloneOverrides { get; private set; } = [];

    /// <summary> The Python annotation and SQLAlchemy type of a column, or null when there is none (the column is left out). </summary>
    public static (string Annotation, string SqlAlchemy)? TypeOf(ColumnModel column, SqlDialect dialect)
    {
        string declaration = column.SqlTypeDeclaration.ToLowerInvariant();
        // A PostgreSQL enum type: the driver has to know the type's name, or it sends the text as varchar and the database refuses it.
        if (dialect == SqlDialect.PostgreSql && column.DbEnumType is { } enumType && column.Choices is { Count: > 0 } choices)
        {
            string[] parts = enumType.Split('.');
            string schema = parts.Length > 1 ? $", schema={PythonNames.Str(parts[0])}" : "";
            return ("str", $"PgEnum({string.Join(", ", choices.Select(PythonNames.Str))}, name={PythonNames.Str(parts[^1])}{schema}, create_type=False)");
        }

        // MySQL: a spatial column is read as well-known text and written from it; a bit(n) column is read as the number its bits make (the driver would hand over bytes)
        if (dialect == SqlDialect.MySql && column.IsSpatialColumn)
            return ("str", $"MySqlSpatial({column.DbSrid})");
        if (dialect == SqlDialect.MySql && column.IsBitColumn)
            return column.DbBitWidth < 64 ? ("int", "MySqlBit(False)") : ("Decimal", "MySqlBit(True)");

        if (dialect == SqlDialect.PostgreSql && column.IsPgTextColumn)
            return ("str", $"PgText({PythonNames.Str(column.DbTextType!)})");

        if (column.IsInt32Column)
            return ("int", declaration.Contains("unsigned") ? "BigInteger" : "Integer");
        if (column.IsBigIntColumn)
            return ("int", "BigInteger");
        if (column.IsSmallIntColumn && declaration == "year")
            return ("int", "YEAR");
        if (column.IsSmallIntColumn || column.IsTinyIntColumn)
            return ("int", "SmallInteger");
        if (column.IsBooleanColumn)
            return ("bool", "Boolean");
        if (column.IsMoneyColumn && dialect == SqlDialect.PostgreSql)
            return null;
        if (column.IsMoneyColumn)
            return ("Decimal", "Numeric(19, 4)");
        if (column.IsDecimalColumn)
            return ("Decimal", column.Precision is { } p && p > 0 ? $"Numeric({p}, {column.Scale ?? 0})" : "Numeric");
        if (column.IsFloatColumn || column.IsRealColumn)
            return ("float", "Float");
        if (column.IsDateOnlyColumn)
            return ("date", "Date");
        if (column.IsDateTimeColumn)
            return ("datetime", "DateTime");
        if (column.IsDateTimeOffsetColumn)
            return ("datetime", "DateTime(timezone=True)");
        if (column.IsTimeColumn)
            return ("time", "Time");
        if (column.IsGuidColumn)
            return ("UUID", "Uuid");
        if (column.IsPlainTextColumn)
        {
            int length = column.CharacterLength;
            return ("str", length > 0 ? $"String({length})" : "Text");
        }
        if (column.IsLargeTextColumn || column.IsXmlColumn)
            return ("str", "Text");
        return null;
    }

    // The same rules as the other stacks' clone (RustTable.BuildClone): dates the row sets, audit and soft-delete columns cleared, the active flag reset, a unique text value made free.
    private void BuildClone()
    {
        var m = Model;
        var overrides = CloneShape.SuggestedColumns(m);
        var active = m.HasActiveInactivePair ? m.ActiveColumn : null;
        var inactiveDate = m.HasActiveInactivePair ? m.InactiveDateColumn : null;
        bool activeNegative = active is not null && active.IsInactive;
        var values = new List<(PythonField, string)>();
        var freed = new List<PythonField>();

        foreach (var column in CloneShape.Copyable(m))
        {
            var field = SchemaFields.FirstOrDefault(f => f.Column == column);
            if (field is null || column.IsPrimaryKey)
                continue;

            string? value;
            if (column.IsInsertStampColumn)
                value = column.IsDateColumn ? (column.IsDateOnlyColumn ? "date.today()" : "datetime.now()") : null;
            else if (column.IsModifiedDateColumn || column.IsModifiedUserColumn || column.IsInactiveReasonColumn || column == inactiveDate || (m.HasSoftDelete && column == m.DeletedDateColumn))
                value = "None";
            else if (column == active)
                value = column.IsStringColumn ? (activeNegative ? "\"0\"" : "\"1\"") : (activeNegative ? "False" : "True");
            else if (column.IsAdminFlagColumn || (m.HasSoftDelete && column == m.IsDeletedColumn))
                value = column.IsStringColumn ? "\"False\"" : "False";
            else if (column.IsCreateUserColumn)
                value = column.IsStringColumn ? "\"\"" : "None";
            else if (overrides.Contains(column))
            {
                freed.Add(field);
                int length = column.CharacterLength;
                value = $"suggest_free(session, {Class}.{field.Name}, source.{field.Name}, {length})";
                if (column.IsNullable)
                    value = $"None if source.{field.Name} is None else {value}";
            }
            else
                value = "source." + field.Name;

            if (value is not null)
                values.Add((field, value));
        }

        Clone = values;
        CloneOverrides = freed;
    }
}
