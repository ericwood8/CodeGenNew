using CodeGenNew.Core.Settings;

namespace CodeGenNew.Core.PostalCode;

/// <summary> The words and routes of the postal code lookup, the same in every stack. </summary>
public static class PostalCodeWords
{
    public const string Route = "postal-codes";
    public const string Path = "/api/" + Route;
    public const string CodesRoute = "codes";
    public const string CodeParameter = "code";
    public const string CountryParameter = "country";
    public const string CityParameter = "city";
    public const string StateParameter = "state";
    public const string InvalidType = ProblemTypes.Prefix + "postal-code-invalid";
    public const string InvalidTitle = "Not a valid request";
    public const string NeedsCode = "Give the postal code (code=).";
    public const string NeedsPlace = "Give the city and the state (city=, state=).";
    public const int MostCodes = 200;
}

/// <summary> The postal code table: a code, and the country it belongs to when the table has a key to one. </summary>
public sealed record PostalCodeTable(TableModel Table, ColumnModel Key, ColumnModel Code, ColumnModel? Country);

/// <summary> The table of the places a postal code serves: one row per pair of code and place, with the place's city and state, and which place is filled in first. A key to a
/// type table with a yes or no column <c>IsOfferedToUser</c> leaves out the names the post office does not accept. </summary>
public sealed record PostalLocalityTable(TableModel Table, ColumnModel Key, ColumnModel PostalCode, ColumnModel City, ColumnModel State, ColumnModel? IsDefault, ColumnModel? County,
    ColumnModel? CityType, TableModel? CityTypeTable, ColumnModel? CityTypeKey, ColumnModel? Offered);

/// <summary> The state or province table the places point at: its key, and its code and name when it has them. </summary>
public sealed record PostalStateTable(TableModel Table, ColumnModel Key, ColumnModel? Code, ColumnModel? Name);

/// <summary> <c>PostalCodeTables=PostalCode[:PostalCodeLocality]</c>: a postal code of a country fills in the city and state of an address. </summary>
public sealed record PostalCodeShape(PostalCodeTable Codes, PostalLocalityTable Places, PostalStateTable States);

/// <summary> One address in a table: the postal code typed, the city and the key to the state that the lookup fills, and the keys to the postal code, the place and the country when
/// the table holds them. <see cref="Prefix"/> tells two addresses of one table apart (<c>ShipTo</c> and <c>BillTo</c> of an order; empty for a table with one address). </summary>
public sealed record PostalAddress(TableModel Table, string Prefix, ColumnModel PostalText, ColumnModel City, ColumnModel State, ColumnModel? PostalCodeKey, ColumnModel? PlaceKey,
    ColumnModel? Country);

public static class PostalCodePlan
{
    public static readonly string[] CodeNames = ["Code", "PostalCode", "ZipCode", "Zip", "PostCode"];
    public static readonly string[] CityNames = ["City", "CityName", "Place", "Locality", "Town"];
    public static readonly string[] DefaultNames = ["IsDefault", "IsPrimary", "IsPreferred"];
    public static readonly string[] CountyNames = ["CountyName", "County"];
    public static readonly string[] StateCodeNames = ["Code", "StateCode", "ProvinceCode", "Abbreviation"];
    public static readonly string[] StateNameNames = ["Name", "StateName", "ProvinceName"];
    public static readonly string[] OfferedNames = ["IsOfferedToUser", "IsAcceptable", "IsAccepted"];
    public static readonly string[] AddressCodeSuffixes = ["PostalCode", "ZipCode", "Zip", "PostCode"];

    public sealed record Entry(string Codes, string? Places);

    public static Entry? EntryOf(ProjectSettings project) =>
        SettingParts.Items(project.PostalCodeTables).Select(p => new Entry(p[0], SettingParts.At(p, 1))).FirstOrDefault();

    public static bool IsListed(ProjectSettings project) => project.PostalCodeTables.Length > 0;

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ProjectSettings, DatabaseModel> Known = new();

    /// <summary> Keeps the database of a run for the templates that see one table at a time (the address forms). </summary>
    public static void Remember(DatabaseModel database, ProjectSettings project)
    {
        if (!IsListed(project))
            return;
        Known.Remove(project);
        Known.Add(project, database);
    }

    /// <summary> The shape when the setting names tables <paramref name="database"/> can serve; null otherwise. </summary>
    public static PostalCodeShape? For(DatabaseModel database, ProjectSettings project) =>
        EntryOf(project) is { } entry && project.AccessModeFor(database.Dialect) == DbAccessMode.LinqOverEf ? Resolve(entry, database, project, out _) : null;

    /// <summary> The addresses of <paramref name="table"/> when the generator remembered the database of the run. </summary>
    public static IReadOnlyList<PostalAddress> AddressesOf(TableModel table, ProjectSettings project) =>
        Known.TryGetValue(project, out var database) && For(database, project) is { } shape ? AddressesOf(table, shape) : [];

    public static List<string> Problems(DatabaseModel database, ProjectSettings project)
    {
        if (EntryOf(project) is not { } entry)
            return [];
        if (project.AccessModeFor(database.Dialect) != DbAccessMode.LinqOverEf)
            return ["PostalCodeTables needs AccessMode=Ef."];
        Resolve(entry, database, project, out string? problem);
        return problem is null ? [] : [problem];
    }

    public static PostalCodeShape? Resolve(Entry entry, DatabaseModel database, ProjectSettings project, out string? problem)
    {
        problem = null;
        string prefix = $"PostalCodeTables: {entry.Codes}";
        if (Table(database, entry.Codes) is not { } codes)
        {
            problem = $"{prefix} is not a table of the database.";
            return null;
        }
        if (codes.PrimaryKeyColumns is not [{ IsIntegerColumn: true } codeKey])
        {
            problem = $"{prefix} needs a single whole-number key.";
            return null;
        }
        var code = Column(codes, CodeNames);
        if (code is not { IsStringColumn: true, IsNullable: false })
        {
            problem = $"{prefix} needs a text column for the code that cannot be NULL (Code, PostalCode or ZipCode).";
            return null;
        }
        var countryLink = codes.ForeignKeys.FirstOrDefault(f => f.ReferencingColumns.Count == 1 && !f.ReferencedTable.EqualsIgnoreCase(codes.TableName)
            && Column(codes, [f.ReferencingColumns[0]]) is { } c && c.Name.Contains("Country", StringComparison.OrdinalIgnoreCase));
        var country = countryLink is null ? null : Column(codes, [countryLink.ReferencingColumns[0]]);

        TableModel? places;
        if (entry.Places is not null)
        {
            places = Table(database, entry.Places);
            if (places is null)
            {
                problem = $"{prefix}: {entry.Places} is not a table of the database.";
                return null;
            }
        }
        else
        {
            // an address table also has one key to the postal codes and a city, but it keeps the code it was given as text; the table of places does not
            var candidates = database.Tables.Where(t => !t.TableName.EqualsIgnoreCase(codes.TableName) && LinksTo(t, codes).Count == 1 && Column(t, CityNames) is { IsStringColumn: true }
                && !t.Columns.Any(c => c.IsStringColumn && AddressCodeSuffixes.Any(s => c.Name.EndsWith(s, StringComparison.OrdinalIgnoreCase)))).ToList();
            places = candidates.Count == 1 ? candidates[0] : null;
            if (places is null)
            {
                problem = candidates.Count == 0
                    ? $"{prefix}: no table has one key to {codes.TableName} and a city column; name the table of places (PostalCodeTables={codes.TableName}:PlaceTable)."
                    : $"{prefix}: {string.Join(", ", candidates.Select(c => c.TableName))} could each be the table of places; name one (PostalCodeTables={codes.TableName}:PlaceTable).";
                return null;
            }
        }
        if (places.PrimaryKeyColumns is not [{ IsIntegerColumn: true } placeKey])
        {
            problem = $"{prefix}: {places.TableName} needs a single whole-number key.";
            return null;
        }
        var links = LinksTo(places, codes);
        if (links.Count != 1 || Column(places, [links[0].ReferencingColumns[0]]) is not { } placeCode)
        {
            problem = $"{prefix}: {places.TableName} needs exactly one single-column foreign key to {codes.TableName}.";
            return null;
        }
        var city = Column(places, CityNames);
        if (city is not { IsStringColumn: true, IsNullable: false })
        {
            problem = $"{prefix}: {places.TableName} needs a city column that cannot be NULL (City).";
            return null;
        }
        var stateLink = places.ForeignKeys.FirstOrDefault(f => f.ReferencingColumns.Count == 1 && Column(places, [f.ReferencingColumns[0]]) is { } c
            && (c.Name.Contains("State", StringComparison.OrdinalIgnoreCase) || c.Name.Contains("Province", StringComparison.OrdinalIgnoreCase) || c.Name.Contains("Region", StringComparison.OrdinalIgnoreCase)));
        if (stateLink is null || Column(places, [stateLink.ReferencingColumns[0]]) is not { IsNullable: false } state || Table(database, stateLink.ReferencedTable) is not { } stateTable
            || stateTable.PrimaryKeyColumns is not [{ } stateKey])
        {
            problem = $"{prefix}: {places.TableName} needs a key to the state or province table that cannot be NULL (StateProvinceId).";
            return null;
        }
        var isDefault = places.Columns.FirstOrDefault(c => DefaultNames.Any(n => c.Name.EqualsIgnoreCase(n)) && c.CSharpBase() == "bool");
        var county = Column(places, CountyNames) is { IsStringColumn: true } countyColumn ? countyColumn : null;

        // a key to a type table with a yes or no column that says whether the name is offered to the person typing
        ColumnModel? cityType = null, offered = null, cityTypeKey = null;
        TableModel? cityTypeTable = null;
        foreach (var link in places.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && f != stateLink && f != links[0]))
        {
            if (Table(database, link.ReferencedTable) is { PrimaryKeyColumns: [{ } typeKey] } typeTable && project.IsEnumTable(typeTable) != true
                && typeTable.Columns.FirstOrDefault(c => OfferedNames.Any(n => c.Name.EqualsIgnoreCase(n)) && c.CSharpBase() == "bool") is { } flag)
            {
                cityType = Column(places, [link.ReferencingColumns[0]]);
                cityTypeTable = typeTable;
                cityTypeKey = typeKey;
                offered = flag;
                break;
            }
        }
        var states = new PostalStateTable(stateTable, stateKey, Column(stateTable, StateCodeNames) is { IsStringColumn: true } sc ? sc : null,
            Column(stateTable, StateNameNames) is { IsStringColumn: true } sn ? sn : null);
        return new PostalCodeShape(new PostalCodeTable(codes, codeKey, code, country),
            new PostalLocalityTable(places, placeKey, placeCode, city, state, isDefault, county, cityType, cityTypeTable, cityTypeKey, offered), states);
    }

    /// <summary> The addresses of a table: each text column whose name ends in a postal code word, with the city and the state key of the same prefix. The keys to the postal code,
    /// the place and the country are the single-column foreign keys to those tables whose names start with the prefix. </summary>
    public static IReadOnlyList<PostalAddress> AddressesOf(TableModel table, PostalCodeShape shape)
    {
        if (table.TableName.EqualsIgnoreCase(shape.Codes.Table.TableName) || table.TableName.EqualsIgnoreCase(shape.Places.Table.TableName))
            return [];
        var found = new List<PostalAddress>();
        var texts = table.Columns.Where(c => c.IsStringColumn && AddressCodeSuffixes.Any(s => c.Name.EndsWith(s, StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(c => c.Name.Length).ToList();
        var claimed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var text in texts)
        {
            string suffix = AddressCodeSuffixes.First(s => text.Name.EndsWith(s, StringComparison.OrdinalIgnoreCase));
            string prefix = text.Name[..^suffix.Length];
            var city = CityNames.Select(n => table.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(prefix + n) && c.IsStringColumn)).OfType<ColumnModel>().FirstOrDefault();
            var state = KeyTo(table, shape.States.Table, prefix, claimed);
            if (city is null || state is null)
                continue;
            var postalKey = KeyTo(table, shape.Codes.Table, prefix, claimed);
            var placeKey = KeyTo(table, shape.Places.Table, prefix, claimed);
            var country = shape.Codes.Country is { } codeCountry
                && shape.Codes.Table.ForeignKeys.FirstOrDefault(f => f.ReferencingColumns.Count == 1 && f.ReferencingColumns[0].EqualsIgnoreCase(codeCountry.Name)) is { } countryLink
                    ? KeyToNamed(table, countryLink.ReferencedTable, prefix, claimed)
                    : null;
            foreach (var used in new[] { state, postalKey, placeKey, country }.OfType<ColumnModel>())
                claimed.Add(used.Name);
            found.Add(new PostalAddress(table, prefix, text, city, state, postalKey, placeKey, country));
        }
        return found.OrderBy(a => a.Prefix.Length).ThenBy(a => a.Prefix, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static ColumnModel? KeyTo(TableModel table, TableModel target, string prefix, HashSet<string> claimed) => KeyToNamed(table, target.TableName, prefix, claimed);

    private static ColumnModel? KeyToNamed(TableModel table, string target, string prefix, HashSet<string> claimed) =>
        table.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1 && f.ReferencedTable.EqualsIgnoreCase(target))
            .Select(f => table.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(f.ReferencingColumns[0])))
            .OfType<ColumnModel>()
            .Where(c => c.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && !claimed.Contains(c.Name))
            .OrderBy(c => c.Name.Length)
            .FirstOrDefault();

    private static TableModel? Table(DatabaseModel database, string name) => database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(name));

    private static List<ForeignKeyModel> LinksTo(TableModel from, TableModel to) =>
        from.ForeignKeys.Where(f => f.ReferencedTable.EqualsIgnoreCase(to.TableName) && f.ReferencingColumns.Count == 1).ToList();

    private static ColumnModel? Column(TableModel table, string[] names) =>
        names.Select(n => table.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(n))).OfType<ColumnModel>().FirstOrDefault();
}
