using CodeGenNew.Core.Naming;

namespace CodeGenNew.Core.PostalCode;

/// <summary> The React form code of an address (<see cref="PostalAddress"/>): leaving the postal code box asks <c>GET postal-codes</c> for its places, fills in the city and the
/// state from the default place (and the keys to the postal code and the place), and offers the other places as choices for the city. Choosing one of them sets the state and the
/// place; typing a city the code does not serve clears the key to the place, so the address keeps the text it was given. </summary>
public static class PostalCodeScreens
{
    private static string Prop(ColumnModel column) => JsonNames.Camel(column.Name);

    /// <summary> What a key holds when nothing is chosen: undefined, or 0 for a key that cannot be NULL (the form shows 0 as blank). </summary>
    private static string Empty(ColumnModel key) => key.IsNullable ? "undefined" : "0";

    private static string Name(PostalAddress a) => a.Prefix.Length == 0 ? "Address" : a.Prefix;

    /// <summary> The function that fills <paramref name="a"/> from its postal code. </summary>
    public static string FillFunction(PostalAddress a) => $"fill{Name(a)}FromPostalCode";

    /// <summary> The id of the list of places offered for the city of <paramref name="a"/>. </summary>
    public static string ListId(PostalAddress a) => $"postal-places-{Name(a).ToLowerInvariant()}";

    public static string ReactImport(string apiFolder) => $"import {{ request }} from '../{apiFolder}/client';";

    /// <summary> The type, the state that holds the places of each address, and one fill function per address; placed after the page's <c>selectedRow</c> state. </summary>
    public static string ReactState(IReadOnlyList<PostalAddress> addresses, string rowKey)
    {
        var b = new System.Text.StringBuilder();
        b.Append("  // PostalCodeTables: the places a postal code serves fill in the city and state of the address\n");
        b.Append("  type PostalPlace = { postalCodeId: number; code: string; placeId: number; city: string; stateId: number; stateCode?: string | null; isDefault: boolean };\n");
        b.Append("  const [postalPlaces, setPostalPlaces] = useState<Record<string, PostalPlace[]>>({});\n");
        b.Append("  const latestPostal = useRef<Record<string, string>>({}); // the code last asked about, so a slower answer for an older one is dropped\n");
        var keyOnly = addresses.Where(a => a.KeyOnly).ToList();
        if (keyOnly.Count > 0)
        {
            b.Append("  const [postalTexts, setPostalTexts] = useState<Record<string, string>>({});\n");
            b.Append("  const [unknownPostal, setUnknownPostal] = useState<Record<string, string>>({}); // the code a lookup found nothing for\n");
            b.Append($"  useEffect(() => {{ setPostalTexts({{}}); setUnknownPostal({{}}); }}, [selectedRow?.{rowKey}]);\n");
            foreach (var a in keyOnly)
            {
                // the code is looked up as it is typed, so Save and Enter do not wait for the box to be left
                b.Append($$"""
  useEffect(() => {
    const text = (postalTexts['{{Name(a)}}'] ?? '').trim();
    if (text.length < 3 || selectedRow?.{{Prop(a.PostalCodeKey!)}}) return;
    const timer = setTimeout(() => void {{FillFunction(a)}}(selectedRow, text), 400);
    return () => clearTimeout(timer);
  }, [postalTexts['{{Name(a)}}']]);

""");
            }
            foreach (var a in keyOnly)
            {
                string keyProp = Prop(a.PostalCodeKey!);
                b.Append($$"""
  useEffect(() => {
    const id = selectedRow?.{{keyProp}};
    if (!id) return;
    request<{ postalCodeId: number; code: string }>(`{{PostalCodeWords.Path}}/${id}`)
      .then((found) => setPostalTexts((all) => (all['{{Name(a)}}'] ? all : { ...all, '{{Name(a)}}': found.code })))
      .catch(() => {});
  }, [selectedRow?.{{rowKey}}, selectedRow?.{{keyProp}}]);

""");
            }
        }
        var byCountry = addresses.Where(a => a.Country is not null && a.StateCountry is not null).ToList();
        if (byCountry.Count > 0)
        {
            b.Append("  const [postalStates, setPostalStates] = useState<Record<number, Lookup[]>>({});\n");
            foreach (var a in byCountry)
            {
                string country = $"selectedRow?.{Prop(a.Country!)}";
                b.Append($$"""
  useEffect(() => {
    const country = {{country}};
    if (!country || postalStates[country]) return;
    request<Lookup[]>(`{{PostalCodeWords.Path}}/{{PostalCodeWords.StatesRoute}}?{{PostalCodeWords.CountryParameter}}=${country}`)
      .then((states) => setPostalStates((all) => ({ ...all, [country]: states })))
      .catch(() => {});
  }, [{{country}}]);

""");
            }
        }
        foreach (var a in addresses)
        {
            string key = Name(a);
            string country = a.Country is null ? "''" : $"(row.{Prop(a.Country)} ? `&{PostalCodeWords.CountryParameter}=${{row.{Prop(a.Country)}}}` : '')";
            var found = new List<string> { $"{Prop(a.City)}: first.city", $"{Prop(a.State)}: first.stateId" };
            var missing = new List<string>();
            if (a.PostalCodeKey is not null)
            {
                found.Add($"{Prop(a.PostalCodeKey)}: first.postalCodeId");
                missing.Add($"{Prop(a.PostalCodeKey)}: {Empty(a.PostalCodeKey)}");
            }
            if (a.PlaceKey is not null)
            {
                found.Add($"{Prop(a.PlaceKey)}: first.placeId");
                missing.Add($"{Prop(a.PlaceKey)}: {Empty(a.PlaceKey)}");
            }
            string none = missing.Count == 0 ? "row" : $"{{ ...row, {string.Join(", ", missing)} }}";
            // a code with no place yet still gives the address its key
            string bare = "", bareChoice = none, unknown = "";
            if (a.PostalCodeKey is not null)
            {
                var keyed = new List<string> { $"{Prop(a.PostalCodeKey)}: bare" };
                if (a.PlaceKey is not null)
                    keyed.Add($"{Prop(a.PlaceKey)}: {Empty(a.PlaceKey)}");
                bare = $$"""
    let bare: number | undefined;
    if (places.length === 0) {
      try {
        bare = (await request<{ postalCodeId: number }>(`{{PostalCodeWords.Path}}/{{PostalCodeWords.FindRoute}}?{{PostalCodeWords.CodeParameter}}=${encodeURIComponent(code)}${{{country}}}`)).postalCodeId;
      } catch {
        bare = undefined;
      }
    }

""";
                bareChoice = $"bare ? {{ ...row, {string.Join(", ", keyed)} }} : {none}";
            }
            if (a.KeyOnly)
                unknown = $"    setUnknownPostal((all) => ({{ ...all, {key}: places.length > 0 || bare ? '' : code }}));\n";
            b.Append($$"""
  async function {{FillFunction(a)}}(row: typeof selectedRow{{(a.KeyOnly ? ", text: string" : "")}}) {
    const code = {{(a.KeyOnly ? "text.trim()" : $"String(row?.{Prop(a.PostalText!)} ?? '').trim()")}};
    if (!row || !code) {
      setPostalPlaces((all) => ({ ...all, {{key}}: [] }));
      return;
    }
    latestPostal.current.{{key}} = code;
    let places: PostalPlace[] = [];
    try {
      places = await request<PostalPlace[]>(`{{PostalCodeWords.Path}}?{{PostalCodeWords.CodeParameter}}=${encodeURIComponent(code)}${{{country}}}`);
    } catch {
      places = [];
    }
{{bare}}    if (latestPostal.current.{{key}} !== code) return;
    setPostalPlaces((all) => ({ ...all, {{key}}: places }));
{{unknown}}    const first = places.find((place) => place.isDefault) ?? places[0];
    setSelectedRow((current) => {
      if (!current) return current;
      const row = current;
      return first ? { ...row, {{string.Join(", ", found)}} } : {{bareChoice}};
    });
  }

""");
        }
        return b.ToString();
    }

    /// <summary> The attribute of the postal code box that fills the address when the box is left. </summary>
    public static string ReactPostalBlur(PostalAddress a) => $"              onBlur={{() => void {FillFunction(a)}(selectedRow{TextArgument(a)})}}";

    /// <summary> The second argument of the fill function: the code typed, for an address that has no text column (nothing otherwise). </summary>
    private static string TextArgument(PostalAddress a) => a.KeyOnly ? $", postalTexts['{Name(a)}'] ?? ''" : "";

    /// <summary> The postal code box of an address that holds the code only as a key: it shows the code of the key (or what was typed), fills the address when left, and says so when the
    /// code is not known. </summary>
    public static IEnumerable<string> ReactKeyBox(PostalAddress a, string id, string label, bool required)
    {
        string key = Prop(a.PostalCodeKey!);
        yield return "            <ZipInput";
        yield return $"              id=\"{id}\"";
        yield return "              placeholder=\"\"";
        yield return $"              aria-label=\"{label}\"";
        yield return $"              value={{postalTexts['{Name(a)}'] ?? ''}}";
        // typing drops the key of the old code; the lookup gives the key of the new one
        string cleared = a.PlaceKey is null ? $"{key}: {Empty(a.PostalCodeKey!)}" : $"{key}: {Empty(a.PostalCodeKey!)}, {Prop(a.PlaceKey)}: {Empty(a.PlaceKey)}";
        string typed = $"(postalTexts['{Name(a)}'] ?? '').trim()";
        string unknown = $"unknownPostal['{Name(a)}'] === {typed}";
        yield return $"              onChange={{(event) => {{ setPostalTexts((all) => ({{ ...all, '{Name(a)}': event.target.value }})); setSelectedRow({{ ...selectedRow, {cleared} }}); }}}}";
        yield return ReactPostalBlur(a);
        yield return $"              ref={{(box) => box?.setCustomValidity({typed} === '' || selectedRow.{key} ? '' : {unknown} || {typed}.length < 3 ? '{UnknownCodeText}' : '{PendingCodeText}')}}";
        if (required)
            yield return "              required";
        yield return "            />";
        yield return $"            {{{typed} !== '' && !selectedRow.{key} && {unknown} && <small role=\"alert\">{UnknownCodeText}</small>}}";
    }

    public const string PendingCodeText = "Still looking up the postal code. Try again in a moment.";

    public const string UnknownCodeText = "No such postal code. Add it on the Postal Code screen first.";

    /// <summary> The change handler of the city box: a city the code serves sets the state and the place; any other city clears the place. </summary>
    public static string ReactCityChange(PostalAddress a)
    {
        string place = a.PlaceKey is null ? "" : $", {Prop(a.PlaceKey)}: place.placeId";
        string clear = a.PlaceKey is null ? "{}" : $"{{ {Prop(a.PlaceKey)}: {Empty(a.PlaceKey)} }}";
        return $"              onChange={{(event) => {{ const city = event.target.value; const place = (postalPlaces['{Name(a)}'] ?? []).find((p) => p.city.toLowerCase() === city.trim().toLowerCase()); "
            + $"setSelectedRow({{ ...selectedRow, {Prop(a.City)}: city, ...(place ? {{ {Prop(a.State)}: place.stateId{place} }} : {clear}) }}); }}}}";
    }

    /// <summary> The attribute that ties the city box to its list of places. </summary>
    public static string ReactCityList(PostalAddress a) => $"              list=\"{ListId(a)}\"";

    /// <summary> The list of places offered for the city, placed after the city box. </summary>
    public static string ReactDatalist(PostalAddress a) =>
        $"            <datalist id=\"{ListId(a)}\">{{(postalPlaces['{Name(a)}'] ?? []).map((place) => <option key={{place.placeId}} value={{place.city}} />)}}</datalist>";

    /// <summary> The address <paramref name="column"/> is the postal code box of, or null. </summary>
    public static PostalAddress? PostalOf(IReadOnlyList<PostalAddress> addresses, ColumnModel column) => addresses.FirstOrDefault(a => a.PostalText is { } text && text.Name.EqualsIgnoreCase(column.Name));

    /// <summary> The address <paramref name="column"/> is the key-only postal code box of, or null. </summary>
    public static PostalAddress? KeyBoxOf(IReadOnlyList<PostalAddress> addresses, ColumnModel column) => addresses.FirstOrDefault(a => a.KeyOnly && a.PostalCodeKey is { } key && key.Name.EqualsIgnoreCase(column.Name));

    /// <summary> The address <paramref name="column"/> is the city box of, or null. </summary>
    public static PostalAddress? CityOf(IReadOnlyList<PostalAddress> addresses, ColumnModel column) => addresses.FirstOrDefault(a => a.City.Name.EqualsIgnoreCase(column.Name));

    /// <summary> The address <paramref name="column"/> is the country box of, or null. </summary>
    public static PostalAddress? CountryOf(IReadOnlyList<PostalAddress> addresses, ColumnModel column) => addresses.FirstOrDefault(a => a.Country is { } c && c.Name.EqualsIgnoreCase(column.Name));

    /// <summary> The address <paramref name="column"/> is the state box of, when the states can be told apart by country; null otherwise. </summary>
    public static PostalAddress? StateOf(IReadOnlyList<PostalAddress> addresses, ColumnModel column) =>
        addresses.FirstOrDefault(a => a.Country is not null && a.StateCountry is not null && a.State.Name.EqualsIgnoreCase(column.Name));

    /// <summary> The change handler of the country box: the state and the keys to the postal code and the place belong to the old country, so they are cleared, and the postal code
    /// already typed is looked up again in the new one. <paramref name="value"/> is the expression for the chosen key. </summary>
    public static string ReactCountryChange(PostalAddress a, string value)
    {
        var cleared = new List<string> { $"{Prop(a.State)}: {(a.State.IsNullable ? "undefined" : "0")}" };
        if (a.PostalCodeKey is not null)
            cleared.Add($"{Prop(a.PostalCodeKey)}: {Empty(a.PostalCodeKey)}");
        if (a.PlaceKey is not null)
            cleared.Add($"{Prop(a.PlaceKey)}: {Empty(a.PlaceKey)}");
        return $"              onChange={{(event) => {{ const next = {{ ...selectedRow, {Prop(a.Country!)}: {value}, {string.Join(", ", cleared)} }}; setSelectedRow(next); void {FillFunction(a)}(next{TextArgument(a)}); }}}}";
    }

    /// <summary> The list the state box shows: the states of the country chosen on the form once they are loaded, otherwise <paramref name="all"/>. </summary>
    public static string ReactStateList(PostalAddress a, string all) => $"(postalStates[selectedRow.{Prop(a.Country!)} ?? 0] ?? {all})";
}
