using System.Text.RegularExpressions;

namespace CodeGenNew.Core.Web;

/// <summary> One field of an address: the column and which part of the address it is (<c>line1</c>, <c>line2</c>, <c>city</c>, <c>state</c>, <c>postal</c> or <c>country</c>). </summary>
public sealed record AddressPart(ColumnModel Column, string Part);

/// <summary> The fields of one address of a table (the plain one, a shipping one, a billing one ...), shown together on a form. </summary>
public sealed record AddressGroup(string Prefix, IReadOnlyList<AddressPart> Parts)
{
    public string Legend => Prefix.Length == 0 ? "Address" : $"{Words(Prefix)} address";

    /// <summary> The autofill section of the address: <c>shipping</c>, <c>billing</c> or none. </summary>
    /// <summary> The autofill name of the box that holds <paramref name="part"/>. </summary>
    public string Autocomplete(string part)
    {
        string token = part switch { "line1" => "address-line1", "line2" => "address-line2", "city" => "address-level2", "state" => "address-level1", "postal" => "postal-code", _ => "country-name" };
        return Section.Length == 0 ? token : $"{Section} {token}";
    }

    public string Section => Prefix.Contains("Ship", StringComparison.OrdinalIgnoreCase) ? "shipping" : Prefix.Contains("Bill", StringComparison.OrdinalIgnoreCase) ? "billing" : "";

    private static string Words(string prefix)
    {
        var words = Regex.Matches(prefix, "[A-Z]+(?![a-z])|[A-Z]?[a-z]+|[0-9]+").Select(m => m.Value.ToLowerInvariant()).ToList();
        if (words.Count == 0)
            return prefix;
        words[0] = char.ToUpperInvariant(words[0][0]) + words[0][1..];
        return string.Join(" ", words);
    }
}

/// <summary> Finds the addresses among the columns of a form by their names: a street line or a city with the parts that share its prefix. An email, web or network address is not one. </summary>
public static class AddressBlocks
{
    /// <summary> The country an address starts on in an add form, unless <c>DefaultChoices</c> names another. </summary>
    public const string DefaultCountry = "United States";

    /// <summary> The countries whose zip codes are digits and hyphens, lower case without periods; blank is the default country. Elsewhere a postal code may hold letters. </summary>
    public static readonly string[] DigitZipCountries = ["", "us", "usa", "united states", "united states of america", "mx", "mex", "mexico", "m\u00e9xico"];

    /// <summary> <see cref="DigitZipCountries"/> as the items of a TypeScript array or a C# collection. </summary>
    public static string DigitZipCountryItems(char quote) => string.Join(", ", DigitZipCountries.Select(c => $"{quote}{c}{quote}"));

    private static readonly (string Suffix, string Part)[] Suffixes =
    [
        ("AddressLine1", "line1"), ("AddressLine2", "line2"), ("AddressLine3", "line2"), ("Address1", "line1"), ("Address2", "line2"), ("StreetAddress", "line1"), ("Street1", "line1"), ("Street2", "line2"),
        ("Street", "line1"), ("Address", "line1"), ("City", "city"), ("Town", "city"), ("StateProvinceId", "state"), ("StateProvince", "state"), ("StateId", "state"), ("State", "state"),
        ("ProvinceId", "state"), ("Province", "state"), ("PostalCodeId", "postal"), ("PostalCode", "postal"), ("ZipCodeId", "postal"), ("ZipCode", "postal"), ("Zip", "postal"), ("PostCode", "postal"),
        ("CountryId", "country"), ("CountryCode", "country"), ("Country", "country"),
    ];

    private static readonly string[] NotPostal = ["Email", "Mail", "Ip", "Web", "Mac", "Url", "Server", "Wallet", "Network"];

    /// <summary> A text column that holds a zip or postal code, going by its name. A key is not one. </summary>
    public static bool IsZip(ColumnModel column)
    {
        var (suffix, part) = Suffixes.FirstOrDefault(s => column.Name.EndsWith(s.Suffix, StringComparison.OrdinalIgnoreCase));
        return suffix is not null && part == "postal" && column.IsStringColumn && !column.IsPrimaryKey
            && !NotPostal.Any(n => column.Name[..^suffix.Length].EndsWith(n, StringComparison.Ordinal));
    }

    public static List<AddressGroup> For(IReadOnlyList<ColumnModel> columns, ProjectSettings project, string table)
    {
        var found = new List<(string Prefix, AddressPart Part)>();
        foreach (var column in columns)
        {
            var (suffix, part) = Suffixes.FirstOrDefault(s => column.Name.EndsWith(s.Suffix, StringComparison.OrdinalIgnoreCase));
            if (suffix is null)
                continue;
            string prefix = column.Name[..^suffix.Length];
            if (NotPostal.Any(n => prefix.EndsWith(n, StringComparison.Ordinal)) || column.IsBooleanColumn || column.IsDateColumn
                || column.RuleOf(project, table)?.Shape is TextShape.Email or TextShape.Url)
                continue;
            if (part is "line1" or "line2" or "city" && !column.IsStringColumn)
                continue;
            found.Add((prefix, new AddressPart(column, part)));
        }
        // a lone city, state or country is an ordinary field; a lone street line is still an address
        return found.GroupBy(f => f.Prefix, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Any(f => f.Part.Part == "line1") || (g.Any(f => f.Part.Part == "city") && g.Select(f => f.Part.Part).Distinct().Count() > 1))
            .Select(g => new AddressGroup(g.Key, g.Select(f => f.Part).OrderBy(p => p.Part == "country" ? 0 : p.Part == "line1" ? 1 : p.Part == "line2" ? 2 : 3).ToList()))
            .ToList();
    }

    /// <summary> <paramref name="columns"/> with the fields of each address moved up beside its first one: the country, then the street lines, then the rest. </summary>
    public static List<ColumnModel> Together(IReadOnlyList<ColumnModel> columns, IReadOnlyList<AddressGroup> groups) =>
        FormLayout.Together(columns, groups.Select(g => g.Parts.Select(p => p.Column).ToList()).ToList());
}
