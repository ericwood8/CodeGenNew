using CodeGenNew.Core.Naming;

namespace CodeGenNew.Core.PostalCode;

/// <summary> The React form code of an address (<see cref="PostalAddress"/>): leaving the postal code box asks <c>GET postal-codes</c> for its places, fills in the city and the
/// state from the default place (and the keys to the postal code and the place), and offers the other places as choices for the city. Choosing one of them sets the state and the
/// place; typing a city the code does not serve clears the key to the place, so the address keeps the text it was given. </summary>
public static class PostalCodeScreens
{
    private static string Prop(ColumnModel column) => JsonNames.Camel(column.Name);

    private static string Name(PostalAddress a) => a.Prefix.Length == 0 ? "Address" : a.Prefix;

    /// <summary> The function that fills <paramref name="a"/> from its postal code. </summary>
    public static string FillFunction(PostalAddress a) => $"fill{Name(a)}FromPostalCode";

    /// <summary> The id of the list of places offered for the city of <paramref name="a"/>. </summary>
    public static string ListId(PostalAddress a) => $"postal-places-{Name(a).ToLowerInvariant()}";

    public static string ReactImport(string apiFolder) => $"import {{ request }} from '../{apiFolder}/client';";

    /// <summary> The type, the state that holds the places of each address, and one fill function per address; placed after the page's <c>selectedRow</c> state. </summary>
    public static string ReactState(IReadOnlyList<PostalAddress> addresses)
    {
        var b = new System.Text.StringBuilder();
        b.Append("  // PostalCodeTables: the places a postal code serves fill in the city and state of the address\n");
        b.Append("  type PostalPlace = { postalCodeId: number; code: string; placeId: number; city: string; stateId: number; stateCode?: string | null; isDefault: boolean };\n");
        b.Append("  const [postalPlaces, setPostalPlaces] = useState<Record<string, PostalPlace[]>>({});\n");
        foreach (var a in addresses)
        {
            string key = Name(a);
            string country = a.Country is null ? "''" : $"(row.{Prop(a.Country)} ? `&{PostalCodeWords.CountryParameter}=${{row.{Prop(a.Country)}}}` : '')";
            var found = new List<string> { $"{Prop(a.City)}: first.city", $"{Prop(a.State)}: first.stateId" };
            var missing = new List<string>();
            if (a.PostalCodeKey is not null)
            {
                found.Add($"{Prop(a.PostalCodeKey)}: first.postalCodeId");
                missing.Add($"{Prop(a.PostalCodeKey)}: undefined");
            }
            if (a.PlaceKey is not null)
            {
                found.Add($"{Prop(a.PlaceKey)}: first.placeId");
                missing.Add($"{Prop(a.PlaceKey)}: undefined");
            }
            string none = missing.Count == 0 ? "row" : $"{{ ...row, {string.Join(", ", missing)} }}";
            b.Append($$"""
  async function {{FillFunction(a)}}(row: typeof selectedRow) {
    const code = String(row?.{{Prop(a.PostalText)}} ?? '').trim();
    if (!row || !code) {
      setPostalPlaces((all) => ({ ...all, {{key}}: [] }));
      return;
    }
    let places: PostalPlace[] = [];
    try {
      places = await request<PostalPlace[]>(`{{PostalCodeWords.Path}}?{{PostalCodeWords.CodeParameter}}=${encodeURIComponent(code)}${{{country}}}`);
    } catch {
      places = [];
    }
    setPostalPlaces((all) => ({ ...all, {{key}}: places }));
    const first = places.find((place) => place.isDefault) ?? places[0];
    setSelectedRow((current) => {
      if (!current) return current;
      const row = current;
      return first ? { ...row, {{string.Join(", ", found)}} } : {{none}};
    });
  }

""");
        }
        return b.ToString();
    }

    /// <summary> The attribute of the postal code box that fills the address when the box is left. </summary>
    public static string ReactPostalBlur(PostalAddress a) => $"              onBlur={{() => void {FillFunction(a)}(selectedRow)}}";

    /// <summary> The change handler of the city box: a city the code serves sets the state and the place; any other city clears the place. </summary>
    public static string ReactCityChange(PostalAddress a)
    {
        string place = a.PlaceKey is null ? "" : $", {Prop(a.PlaceKey)}: place.placeId";
        string clear = a.PlaceKey is null ? "{}" : $"{{ {Prop(a.PlaceKey)}: undefined }}";
        return $"              onChange={{(event) => {{ const city = event.target.value; const place = (postalPlaces['{Name(a)}'] ?? []).find((p) => p.city.toLowerCase() === city.trim().toLowerCase()); "
            + $"setSelectedRow({{ ...selectedRow, {Prop(a.City)}: city, ...(place ? {{ {Prop(a.State)}: place.stateId{place} }} : {clear}) }}); }}}}";
    }

    /// <summary> The attribute that ties the city box to its list of places. </summary>
    public static string ReactCityList(PostalAddress a) => $"              list=\"{ListId(a)}\"";

    /// <summary> The list of places offered for the city, placed after the city box. </summary>
    public static string ReactDatalist(PostalAddress a) =>
        $"            <datalist id=\"{ListId(a)}\">{{(postalPlaces['{Name(a)}'] ?? []).map((place) => <option key={{place.placeId}} value={{place.city}} />)}}</datalist>";

    /// <summary> The address <paramref name="column"/> is the postal code box of, or null. </summary>
    public static PostalAddress? PostalOf(IReadOnlyList<PostalAddress> addresses, ColumnModel column) => addresses.FirstOrDefault(a => a.PostalText.Name.EqualsIgnoreCase(column.Name));

    /// <summary> The address <paramref name="column"/> is the city box of, or null. </summary>
    public static PostalAddress? CityOf(IReadOnlyList<PostalAddress> addresses, ColumnModel column) => addresses.FirstOrDefault(a => a.City.Name.EqualsIgnoreCase(column.Name));
}
