namespace CodeGenNew.Core.Catalog;

/// <summary> What <c>StorefrontHome</c> adds to the clients of the product table (the React api module, the Angular service and the Blazor client): one call for each home route the table has. The lines are first written without them. </summary>
public static class CatalogHomeScreens
{
    public static IReadOnlyList<string> ReactApi(IReadOnlyList<string> lines, string restPath, CatalogHome home)
    {
        var result = lines.ToList();
        if (home.Menu)
            result.Add($"  catalogMenu: () => request<{CatalogHomeView.MenuAnswer}>(`{restPath}/{CatalogPlan.CategoriesRoute}/{CatalogHomeWords.MenuRoute}`),");
        if (home.Manufacturers)
            result.Add($"  catalogManufacturers: (text = '', letter = '') => request<{CatalogHomeView.MakersAnswer}>(`{restPath}/{CatalogHomeWords.ManufacturersRoute}?${{new URLSearchParams([...(text ? [['q', text]] : []), ...(letter ? [['{CatalogHomeWords.LetterParameter}', letter]] : [])])}}`),");
        if (home.Strips)
            result.Add($"  catalogFeatured: () => request<{CatalogHomeView.FeaturedOf(home.Availability, home.HasNamed)}>(`{restPath}/{CatalogHomeWords.FeaturedRoute}`),");
        return result;
    }

    public static IReadOnlyList<string> AngularService(IReadOnlyList<string> lines, string urlMember, CatalogHome home)
    {
        var result = lines.ToList();
        if (home.Menu)
        {
            result.Add("");
            result.Add($"    catalogMenu(): Observable<{CatalogHomeView.MenuAnswer}> {{");
            result.Add($"        return this.http.get<{CatalogHomeView.MenuAnswer}>(`${{this.{urlMember}}}/{CatalogPlan.CategoriesRoute}/{CatalogHomeWords.MenuRoute}`);");
            result.Add("    }");
        }
        if (home.Manufacturers)
        {
            result.Add("");
            result.Add($"    catalogManufacturers(text = '', letter = ''): Observable<{CatalogHomeView.MakersAnswer}> {{");
            result.Add($"        return this.http.get<{CatalogHomeView.MakersAnswer}>(`${{this.{urlMember}}}/{CatalogHomeWords.ManufacturersRoute}`, {{ params: {{ ...(text ? {{ q: text }} : {{}}), ...(letter ? {{ {CatalogHomeWords.LetterParameter}: letter }} : {{}}) }} }});");
            result.Add("    }");
        }
        if (home.Strips)
        {
            result.Add("");
            result.Add($"    catalogFeatured(): Observable<{CatalogHomeView.FeaturedOf(home.Availability, home.HasNamed)}> {{");
            result.Add($"        return this.http.get<{CatalogHomeView.FeaturedOf(home.Availability, home.HasNamed)}>(`${{this.{urlMember}}}/{CatalogHomeWords.FeaturedRoute}`);");
            result.Add("    }");
        }
        return result;
    }

    public static IReadOnlyList<string> Client(IReadOnlyList<string> lines, string route, CatalogHome home)
    {
        var result = lines.ToList();
        if (home.Menu || home.Manufacturers || home.Strips)
            result.Add("");
        if (home.Menu)
            result.Add($"    public async Task<System.Text.Json.JsonElement> CatalogMenuAsync() => await (await http.GetAsync($\"{route}/{CatalogPlan.CategoriesRoute}/{CatalogHomeWords.MenuRoute}\")).ReadAsync<System.Text.Json.JsonElement>();");
        if (home.Manufacturers)
            result.Add($"    public async Task<System.Text.Json.JsonElement> CatalogManufacturersAsync(string text = \"\", string letter = \"\") => await (await http.GetAsync($\"{route}/{CatalogHomeWords.ManufacturersRoute}?q={{Uri.EscapeDataString(text)}}&{CatalogHomeWords.LetterParameter}={{Uri.EscapeDataString(letter)}}\")).ReadAsync<System.Text.Json.JsonElement>();");
        if (home.Strips)
            result.Add($"    public async Task<System.Text.Json.JsonElement> CatalogFeaturedAsync() => await (await http.GetAsync($\"{route}/{CatalogHomeWords.FeaturedRoute}\")).ReadAsync<System.Text.Json.JsonElement>();");
        return result;
    }
}
