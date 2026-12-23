using System.Text;
using CodeGenNew.Core.Allowance;
using CodeGenNew.Core.Content;
using CodeGenNew.Core.Party;
using CodeGenNew.Core.Payment;
using CodeGenNew.Core.Stock;
using CodeGenNew.Core.Price;
using CodeGenNew.Core.Rate;
using CodeGenNew.Core.Tax;
using CodeGenNew.Core.Web;

namespace CodeGenNew.Core.Api;

/// <summary> The C# a .NET front end (the Blazor and Uno apps) reads a table's API through: the model class the JSON becomes and the client over an <c>HttpClient</c> that calls the table's routes. Both
/// stacks write the same text from here and differ only in their namespaces. The client needs <c>ApiException</c>, <c>PagedResult&lt;T&gt;</c> and the response helpers of the Support essentials group. </summary>
public static class ApiClientCode
{
    /// <summary> The model class of the table, one property per column. A non-null text property starts as <c>""</c>, a binary one as an empty array. With <c>ApiAnnotations</c> the class carries the
    /// attributes of the API's entity. <paramref name="tinyIntAsShort"/>: a tinyint column is a <c>short</c> (the Blazor <c>InputNumber</c> has no byte), which the API still reads and writes as the same JSON number. </summary>
    public static string Model(TableModel table, ProjectSettings project, string modelNamespace, bool tinyIntAsShort)
    {
        string type = BlazorNames.TypeName(table.TableName);
        var o = new StringBuilder();
        void L(string s = "") => o.Append(s).Append('\n');
        if (project.ApiAnnotations)
        {
            L("using System.ComponentModel.DataAnnotations;");
            L();
        }
        L($"namespace {modelNamespace};");
        L();
        L($"public class {type}");
        L("{");
        foreach (var c in table.Columns)
        {
            string initial = c.IsNullable ? "" : c.CSharpBase() switch
            {
                "string" => " = \"\";",
                "byte[]" => " = [];",
                "object" => " = new();",
                _ => ""
            };
            string propertyType = tinyIntAsShort && c.IsTinyIntColumn ? (c.IsNullable ? "short?" : "short") : c.CSharp();
            // the columns a person fills in (not an audit column, not an identity key, not computed): the attributes CS_Validation writes on the entity's metadata class
            if (project.ApiAnnotations && !c.IsComputed && !c.IsAuditColumn && !(c.IsPrimaryKey && c.IsIdentity))
                foreach (string attribute in ValidationAttributes.Of(c, project, table.TableName, CodeGenNew.Core.Content.AssetScreens.OwnsFile(table, project, c)))
                    L("    " + attribute);
            L($"    public {propertyType} {c.CSharpName()} {{ get; set; }}{initial}");
        }
        L("}");
        return o.ToString();
    }

    /// <summary> The client class of the table (<c>&lt;Type&gt;Client</c>) with the lookup row record: GetAll, GetLookup (with a search or keys for a type-ahead), Get, Create, Update, Delete, Clone (a table
    /// <see cref="CloneShape"/> allows), GetGuards (a table with guarded columns) and GetPage (search, paging and sort). The table must have a client (<see cref="BlazorNames.Refusal"/> is null). </summary>
    public static string Client(TableModel table, ProjectSettings project, string modelNamespace, string clientNamespace, bool childRows = false, bool pagedHere = false)
    {
        string type = BlazorNames.TypeName(table.TableName);
        var key = KeyType.Of(table)!;
        bool nameActive = table.IsNameActiveTable;   // its API (NameActiveCrudApi) has no search, no paging and no clone
        string keyType = key.CSharp;   // int, long, Guid or string
        // a text key can hold characters a route treats as its own (a space, a slash, a question mark): it is escaped into the path
        string id = key.Kind == KeyKind.Text ? "Uri.EscapeDataString(id)" : "id";
        var o = new StringBuilder();
        void L(string s = "") => o.Append(s).Append('\n');

        L("using System.Net.Http.Json;");
        L($"using {modelNamespace};");
        L();
        L($"namespace {clientNamespace};");
        L();
        L("// One row of GET " + BlazorNames.ApiRoute(table.TableName) + "/lookup: the key, the text a person recognises the row by and whether the row is active (absent for a table with no IsActive column).");
        L($"public record {BlazorNames.LookupType(table.TableName)}({keyType} Id, string Name, bool? IsActive = null);");
        L();
        var queue = nameActive ? null : TableShapes.For(table, project).Queue;
        if (queue is not null)
        {
            L("// GET " + BlazorNames.ApiRoute(table.TableName) + "/stats: the rows in each status and the oldest pending row (QueueTables).");
            L($"public record {type}QueueStats(int Pending, int Claimed, int Done, int Failed, {keyType}? OldestPendingId, DateTime? OldestPendingOn);");
            L();
        }
        if (!nameActive && TableShapes.For(table, project).Inbound is not null)
        {
            L("// GET " + BlazorNames.ApiRoute(table.TableName) + "/status: the events that wait, with a sentence that says what the generator was told about the table (InboundTables).");
            L($"public record {type}InboundStatus(string Summary, int Total, int Unprocessed, {keyType}? OldestUnprocessedId);");
            L();
        }
        if (TableShapes.For(table, project).Tree is not null)
        {
            L("// One row of GET " + BlazorNames.ApiRoute(table.TableName) + "/tree: the rows depth first, level 1 is a root (TreeTables).");
            L($"public record {type}TreeNode(long Id, long? ParentId, int Depth, bool HasChildren, string Text);");
            L();
        }
        L($"public class {type}Client(HttpClient http)");
        L("{");
        L($"    private const string Url = \"{BlazorNames.ApiRoute(table.TableName)}\";");
        L();
        L($"    public async Task<List<{type}>> GetAllAsync() => await (await http.GetAsync(Url)).ReadAsync<List<{type}>>();");
        L();
        if (nameActive)
        {
            L("    // The rows whose IsActive is true. A name / active table's API has no search and no paging: GetAllAsync reads the whole list.");
            L($"    public async Task<List<{type}>> GetActiveAsync() => await (await http.GetAsync($\"{{Url}}/active\")).ReadAsync<List<{type}>>();");
            L();
        }
        L("    // With a search only the first few rows whose text contains it, with ids only the rows with those keys (a type-ahead for a parent with too many rows for a drop-down).");
        L($"    public async Task<List<{BlazorNames.LookupType(table.TableName)}>> GetLookupAsync(string? search = null, IEnumerable<{keyType}>? ids = null, int? take = null)");
        L("    {");
        L("        var query = new List<string>();");
        L("        if (!string.IsNullOrWhiteSpace(search)) query.Add($\"search={Uri.EscapeDataString(search)}\");");
        L("        if (ids is not null) query.Add($\"ids={Uri.EscapeDataString(string.Join(\",\", ids))}\");");
        L("        if (take is not null) query.Add($\"take={take}\");");
        L($"        return await (await http.GetAsync($\"{{Url}}/lookup{{(query.Count == 0 ? \"\" : \"?\" + string.Join(\"&\", query))}}\")).ReadAsync<List<{BlazorNames.LookupType(table.TableName)}>>();");
        L("    }");
        L();
        L($"    public async Task<{type}> GetAsync({keyType} id) => await (await http.GetAsync($\"{{Url}}/{{{id}}}\")).ReadAsync<{type}>();");
        L();
        L($"    public async Task<{type}> CreateAsync({type} row) => await (await http.PostAsJsonAsync(Url, row)).ReadAsync<{type}>();");
        L();
        L($"    public async Task UpdateAsync({keyType} id, {type} row) => await (await http.PutAsJsonAsync($\"{{Url}}/{{{id}}}\", row)).EnsureSuccessAsync();");
        if (childRows)
        {
            L();
            L("    // The row with the rows of its editable child tables (EditableChildren), saved in one request: each key of children is a property of the body: the list of a child's rows (departmentTeams), or the one object of an extension (customerProfile, null to remove it).");
            L($"    public async Task<{type}> CreateAsync({type} row, IReadOnlyDictionary<string, object?> children) => await (await http.PostAsJsonAsync(Url, WithChildren(row, children))).ReadAsync<{type}>();");
            L();
            L($"    public async Task UpdateAsync({keyType} id, {type} row, IReadOnlyDictionary<string, object?> children) => await (await http.PutAsJsonAsync($\"{{Url}}/{{{id}}}\", WithChildren(row, children))).EnsureSuccessAsync();");
            L();
            L($"    private static System.Text.Json.Nodes.JsonObject WithChildren({type} row, IReadOnlyDictionary<string, object?> children)");
            L("    {");
            L("        var body = System.Text.Json.JsonSerializer.SerializeToNode(row, System.Text.Json.JsonSerializerOptions.Web)!.AsObject();");
            L("        foreach (var (name, rows) in children)");
            L("            body[name] = System.Text.Json.JsonSerializer.SerializeToNode(rows, rows?.GetType() ?? typeof(object), System.Text.Json.JsonSerializerOptions.Web);");
            L("        return body;");
            L("    }");
        }
        L();
        L($"    public async Task DeleteAsync({keyType} id) => await (await http.DeleteAsync($\"{{Url}}/{{{id}}}\")).EnsureSuccessAsync();");
        if (!nameActive && CloneShape.CanClone(table, project))
        {
            L();
            L("    // A copy of the row, made by the API; the copy comes back.");
            L($"    public async Task<{type}> CloneAsync({keyType} id) => await (await http.PostAsync($\"{{Url}}/{{{id}}}/clone\", null)).ReadAsync<{type}>();");
        }
        if (queue is not null)
        {
            L();
            L("    // A work queue: the counts by status, and a failed row put back to pending; the row comes back.");
            L($"    public async Task<{type}QueueStats> GetQueueStatsAsync() => await (await http.GetAsync($\"{{Url}}/stats\")).ReadAsync<{type}QueueStats>();");
            L();
            L($"    public async Task<{type}> RetryAsync({keyType} id) => await (await http.PostAsync($\"{{Url}}/{{{id}}}/retry\", null)).ReadAsync<{type}>();");
        }
        if (!nameActive && TableShapes.For(table, project).Inbound is not null)
        {
            L();
            L("    // An inbound event table (InboundTables): the events that wait, and one event marked processed; marking it again changes nothing.");
            L($"    public async Task<{type}InboundStatus> GetInboundStatusAsync() => await (await http.GetAsync($\"{{Url}}/status\")).ReadAsync<{type}InboundStatus>();");
            L();
            L($"    public async Task MarkProcessedAsync({keyType} id) => await (await http.PostAsync($\"{{Url}}/{{{id}}}/processed\", null)).EnsureSuccessAsync();");
        }
        if (TableShapes.For(table, project).Tree is not null)
        {
            L();
            L("    // A tree (TreeTables): every row depth first with its level, and the children of a row handed to the row's parent so it can be deleted.");
            L($"    public async Task<List<{type}TreeNode>> GetTreeAsync() => await (await http.GetAsync($\"{{Url}}/tree\")).ReadAsync<List<{type}TreeNode>>();");
            L();
            L($"    public async Task PromoteChildrenAsync({keyType} id) => (await http.PostAsync($\"{{Url}}/{{{id}}}/promote-children\", null)).EnsureSuccessStatusCode();");
        }
        if (!nameActive && TableShapes.For(table, project).Asset is not null)
        {
            L();
            L("    // An asset table (AssetTables): a file is sent to the upload route (the server makes the storage key; the new row comes back) and a row's file is fetched with the name and type the server gives it.");
            L($"    public async Task<{type}> UploadAsync(Stream content, string fileName, string? contentType)");
            L("    {");
            L("        using var form = new MultipartFormDataContent();");
            L("        var part = new StreamContent(content);");
            L("        if (!string.IsNullOrEmpty(contentType))");
            L("            part.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);");
            L("        form.Add(part, \"file\", fileName);");
            L($"        return await (await http.PostAsync($\"{{Url}}/{AssetScreens.UploadRoute}\", form)).ReadAsync<{type}>();");
            L("    }");
            L();
            L($"    public async Task<(byte[] Content, string FileName, string ContentType)> DownloadAsync({keyType} id)");
            L("    {");
            L($"        using var response = await http.GetAsync($\"{{Url}}/{{{id}}}/{AssetScreens.DownloadRoute}\");");
            L("        await response.EnsureSuccessAsync();");
            L("        var disposition = response.Content.Headers.ContentDisposition;");
            L($"        string name = disposition?.FileNameStar ?? disposition?.FileName?.Trim('\"') ?? \"{AssetScreens.FallbackFileName}\";");
            L("        return (await response.Content.ReadAsByteArrayAsync(), name, response.Content.Headers.ContentType?.MediaType ?? \"application/octet-stream\");");
            L("    }");
        }
        if (!nameActive && TableShapes.For(table, project).Content is not null)
        {
            L();
            L("    // A content table (ContentTables): the state is changed by these calls, never by a save; the row comes back. Public reads need no sign-in and answer only published rows.");
            L($"    public async Task<{type}> PublishAsync({keyType} id) => await (await http.PostAsync($\"{{Url}}/{{{id}}}/publish\", null)).ReadAsync<{type}>();");
            L();
            L($"    public async Task<{type}> UnpublishAsync({keyType} id) => await (await http.PostAsync($\"{{Url}}/{{{id}}}/unpublish\", null)).ReadAsync<{type}>();");
            L();
            L($"    public async Task<{type}> ArchiveAsync({keyType} id) => await (await http.PostAsync($\"{{Url}}/{{{id}}}/archive\", null)).ReadAsync<{type}>();");
            L();
            L($"    public async Task<List<{type}>> GetPublicAsync(int page = 1, int pageSize = 20) => await (await http.GetAsync($\"{{Url}}/public?pageNumber={{page}}&pageSize={{pageSize}}\")).ReadAsync<List<{type}>>();");
            L();
            L($"    public async Task<{type}> GetPublicBySlugAsync(string slug) => await (await http.GetAsync($\"{{Url}}/public/{{Uri.EscapeDataString(slug)}}\")).ReadAsync<{type}>();");
        }
        if (PartyScreens.HasBox(table, project))
            foreach (string line in PartyScreens.CsClientLines(type)) L(line);
        if (OrderQuantity.OrderQuantityScreens.HasBox(table, project))
            foreach (string line in OrderQuantity.OrderQuantityScreens.CsClientLines(table, project, "{Url}")) L(line);
        if (Manufacturer.ManufacturerNumberScreens.HasBox(table, project))
            foreach (string line in Manufacturer.ManufacturerNumberScreens.CsClientLines(type, "{Url}")) L(line);
        if (RateScreens.HasBox(table, project))
            foreach (string line in RateScreens.CsClientLines(type, "{Url}")) L(line);
        if (PriceScreens.HasBox(table, project))
            foreach (string line in PriceScreens.CsClientLines(type, "{Url}")) L(line);
        if (PaymentScreens.HasBox(table, project))
            foreach (string line in PaymentScreens.CsClientLines("{Url}")) L(line);
        if (PaymentScreens.HasPaidBox(table, project))
            foreach (string line in PaymentScreens.CsClientLines("{Url}", PaymentScreens.Paid)) L(line);
        if (Quoting.QuoteScreens.Of(table, project) is { } quoteClient)
            foreach (string line in Quoting.QuoteScreens.CsClientLines(quoteClient, "{Url}")) L(line);
        if (Shipping.ShipmentScreens.HasBox(table, project))
            foreach (string line in Shipping.ShipmentScreens.CsClientLines("{Url}")) L(line);
        if (Packing.PackingScreens.HasBox(table, project))
            foreach (string line in Packing.PackingScreens.CsClientLines(Packing.PackingPlan.ForUnit(table, project)!, "{Url}")) L(line);
        if (Traceability.TraceScreens.Of(table, project) is { } traceClient)
            foreach (string line in Traceability.TraceScreens.CsClientLines(traceClient, "{Url}")) L(line);
        if (StockScreens.HasBox(table, project))
            foreach (string line in StockScreens.CsClientLines("{Url}", StockScreens.Placed(table, project))) L(line);
        if (Catalog.CatalogScreens.HasBox(table, project))
            foreach (string line in Catalog.CatalogScreens.CsClientLines("{Url}", project.FacetCompare, Catalog.CatalogScreens.Controls(table, project))) L(line);
        if (Suggest.SuggestScreens.HasBox(table, project))
            foreach (string line in Suggest.SuggestScreens.CsClientLines("{Url}")) L(line);
        if (TaxScreens.HasBox(table, project))
        {
            foreach (string line in TaxScreens.CsClientLines()) L(line);
            foreach (string line in TaxScreens.CsClientMethod("{Url}")) L(line);
        }
        if (AllowanceScreens.HasBox(table, project))
        {
            foreach (string line in AllowanceScreens.CsClientLines()) L(line);
            foreach (string line in AllowanceScreens.CsClientMethod("{Url}")) L(line);
        }
        if (!nameActive && TableShapes.For(table, project).DefaultRow is not null)
        {
            L();
            L("    // A table with one default row per group (DefaultRowTables): the row becomes the default of its group and the others lose the mark; the row comes back.");
            L($"    public async Task<{type}> {DefaultRowScreens.CsMethod}({keyType} id) => await (await http.PostAsync($\"{{Url}}/{{{id}}}/{DefaultRowScreens.RouteName}\", null)).ReadAsync<{type}>();");
        }
        if (TableShapes.For(table, project).SoftDelete is not null)
        {
            L();
            L("    // Soft delete (SoftDeleteTables): the deleted rows, and a deleted row brought back (an administrator); the row comes back.");
            L($"    public async Task<List<{type}>> GetDeletedAsync() => await (await http.GetAsync($\"{{Url}}/deleted\")).ReadAsync<List<{type}>>();");
            L();
            L($"    public async Task<{type}> RestoreAsync({keyType} id) => await (await http.PostAsync($\"{{Url}}/{{{id}}}/restore\", null)).ReadAsync<{type}>();");
        }
        if (TableShapes.For(table, project).Effective is not null)
        {
            L();
            L("    // Effective dating (EffectiveDatedTables): the rows in effect on a day (today when left out), by the date text the API reads (2026-10-27).");
            L($"    public async Task<List<{type}>> GetCurrentAsync(string? on = null) => await (await http.GetAsync(on is null ? $\"{{Url}}/current\" : $\"{{Url}}/current?on={{Uri.EscapeDataString(on)}}\")).ReadAsync<List<{type}>>();");
        }
        if (!nameActive && GatePlan.GuardsOf(project, table).Count > 0)
        {
            L();
            L("    // Which guarded columns the signed-in person may change (the form shows the others as text), by the column's JSON name.");
            L("    public async Task<Dictionary<string, bool>> GetGuardsAsync() => await (await http.GetAsync($\"{Url}/guards\")).ReadAsync<Dictionary<string, bool>>();");
        }
        if (nameActive)
        {
            if (pagedHere)
                NameActivePage(o, table, type);
            L("}");
            return o.ToString();
        }
        L();
        L("    // The filters are the search boxes of the screen, by the names the API's search endpoint reads; a blank filter is left out. sortBy is a column name.");
        L($"    public async Task<PagedResult<{type}>> GetPageAsync(int page, int pageSize, IReadOnlyDictionary<string, string?>? filters = null, string? sortBy = null, bool descending = false)");
        L("    {");
        L("        var query = new List<string> { $\"pageNumber={page}\", $\"pageSize={pageSize}\" };");
        L("        foreach (var (name, value) in filters ?? new Dictionary<string, string?>())");
        L("            if (!string.IsNullOrWhiteSpace(value))");
        L("                query.Add($\"{name}={Uri.EscapeDataString(value)}\");");
        L("        if (sortBy is not null)");
        L("        {");
        L("            query.Add($\"sortBy={Uri.EscapeDataString(sortBy)}\");");
        L("            query.Add($\"sortDir={(descending ? \"desc\" : \"asc\")}\");");
        L("        }");
        L($"        return await (await http.GetAsync($\"{{Url}}/search?{{string.Join('&', query)}}\")).ReadAsync<PagedResult<{type}>>();");
        L("    }");
        L("}");
        return o.ToString();
    }

    /// <summary> The paged read of a name / active table, whose API has no search and no paging: the whole list is read and narrowed, sorted and cut into pages in the client, so a screen that pages
    /// every table the same way (the Uno list) needs no case of its own. A filter named after a search box keeps the rows whose text contains the value, a key filter the rows with that key, and
    /// <c>isActive</c> set to <c>true</c> the active rows. Switches over the columns, not reflection, so a trimmed app keeps working. </summary>
    private static void NameActivePage(StringBuilder o, TableModel table, string type)
    {
        void L(string s = "") => o.Append(s).Append('\n');
        var filterColumns = table.SearchableColumns.Concat(table.SearchKeyColumns).Distinct().ToList();
        var sortColumns = table.Columns.Where(SearchSort.IsSortable).ToList();
        string Quote(string s) => "\"" + s + "\"";
        L();
        L("    // This table's API has no search and no paging: the list is read whole and narrowed, sorted and cut into pages here. A filter named after a search box keeps the rows whose text contains the value,");
        L("    // a key filter the rows with that key, and isActive set to true the active rows. sortBy is a column name.");
        L($"    public async Task<PagedResult<{type}>> GetPageAsync(int page, int pageSize, IReadOnlyDictionary<string, string?>? filters = null, string? sortBy = null, bool descending = false)");
        L("    {");
        L("        var rows = (await GetAllAsync()).AsEnumerable();");
        L("        foreach (var (name, value) in filters ?? new Dictionary<string, string?>())");
        L("        {");
        L("            if (string.IsNullOrWhiteSpace(value))");
        L("                continue;");
        L("            string wanted = value.Trim();");
        L("            rows = name.ToLowerInvariant() switch");
        L("            {");
        L("                \"isactive\" => wanted == \"true\" ? rows.Where(r => r.IsActive) : rows,");
        foreach (var c in filterColumns)
        {
            string test = c.IsStringColumn
                ? $"(r.{c.CSharpName()} ?? \"\").Contains(wanted, StringComparison.OrdinalIgnoreCase)"
                : $"Convert.ToString(r.{c.CSharpName()}, System.Globalization.CultureInfo.InvariantCulture) == wanted";
            L($"                {Quote(c.Name.ToLowerInvariant())} => rows.Where(r => {test}),");
        }
        L("                _ => rows");
        L("            };");
        L("        }");
        L("        if (sortBy is not null)");
        L("        {");
        L("            object? Key(" + type + " r) => sortBy switch");
        L("            {");
        foreach (var c in sortColumns)
            L($"                {Quote(c.Name)} => r.{c.CSharpName()},");
        L("                _ => null");
        L("            };");
        L("            rows = descending ? rows.OrderByDescending(Key) : rows.OrderBy(Key);");
        L("        }");
        L("        var all = rows.ToList();");
        L("        int pages = (all.Count + pageSize - 1) / pageSize;");
        L($"        return new PagedResult<{type}> {{ Items = all.Skip((page - 1) * pageSize).Take(pageSize).ToList(), Page = page, PageSize = pageSize, TotalCount = all.Count, TotalPages = pages }};");
        L("    }");
    }
}
