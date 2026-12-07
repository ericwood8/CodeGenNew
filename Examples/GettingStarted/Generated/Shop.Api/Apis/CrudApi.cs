namespace Shop.Api.Apis;

using System.Linq.Expressions;
using Shop.Api.Data;
using Shop.Api.Entities;
using Shop.Api.Repositories;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

/// <summary> One page of rows, in the shape the search endpoints answer with. </summary>
public record CrudPage<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount, int TotalPages);

/// <summary> What <c>GET &lt;route&gt;/lookup</c> answers for each row: the key, the text a person recognises the row by, and whether the row is active (null for a table with no IsActive column). A drop-down needs no more. </summary>
public record LookupItem<TKey>(TKey Id, string Name, bool? IsActive = null);

/// <summary> <see cref="LookupItem{TKey}"/> for a table with an int key, the common case. </summary>
public record LookupItem(int Id, string Name, bool? IsActive = null) : LookupItem<int>(Id, Name, IsActive);

/// <summary> What a type-ahead asks the lookup list for: <c>?ids=1,2</c> keeps the rows with those keys (the names of the keys a screen shows), <c>?search=text</c> keeps at most <c>take</c> (25 by default)
/// rows whose text contains the text, in the list's order. Without either the list is whole. </summary>
public static class LookupFilter
{
    private const int DefaultTake = 25;
    private const int MaxTake = 100;
    private const int MaxIds = 200;

    /// <summary> How many matches to list: <paramref name="take"/>, between 1 and the most a type-ahead may ask for. </summary>
    public static int Take(int? take) => Math.Clamp(take ?? DefaultTake, 1, MaxTake);

    /// <summary> The text to look for: trimmed and lower case. </summary>
    public static string Text(string search) => search.Trim().ToLower();

    /// <summary> The keys of a comma-separated list, the first <c>MaxIds</c> of them; a part that is not a key of the table's type is left out. </summary>
    public static List<TKey> ParseKeys<TKey>(string ids)
    {
        var keys = new List<TKey>();
        foreach (string part in ids.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Take(MaxIds))
        {
            if (typeof(TKey) == typeof(string))
                keys.Add((TKey)(object)part);
            else if (typeof(TKey) == typeof(int) && int.TryParse(part, out int i))
                keys.Add((TKey)(object)i);
            else if (typeof(TKey) == typeof(long) && long.TryParse(part, out long l))
                keys.Add((TKey)(object)l);
            else if (typeof(TKey) == typeof(Guid) && Guid.TryParse(part, out var g))
                keys.Add((TKey)(object)g);
        }
        return keys;
    }
}

/// <summary>
/// The five endpoints every table's API answers, written once, for a table whose key is a <typeparamref name="TKey"/> (int, long, Guid or string). A class for a table
/// (API_Crud writes it) says its repository (<see cref="NewRepo"/>), its key (<see cref="Key"/>) and, if the list should come newest first, the date column to order by (<see cref="NewestFirst"/>);
/// a table that can be cloned also says so (<see cref="CanClone"/>). Anything a table does differently (a rule before a save, a route of its own) is an override or a class of its own: this one
/// only holds what every table shares. A table with an int key derives from <c>CrudApi&lt;TEntity, TRepo&gt;</c> below. A text key is chosen by the person: a create without one is a 400, with one that exists a 409.
/// </summary>
public abstract class CrudApi<TEntity, TRepo, TKey> : BaseApi<TEntity>
    where TEntity : BaseEntity
    where TRepo : GenericRepo<TEntity, TKey>
    where TKey : notnull
{
    // the most rows one page may hold; a larger pageSize is lowered to this
    private const int MaxPageSize = 1000;

    // the route constraint of the key: {id:int}, {id:long}, {id:guid}, and none for text ({id})
    private static readonly string IdSegment = "/{id" + (typeof(TKey) == typeof(int) ? ":int" : typeof(TKey) == typeof(long) ? ":long" : typeof(TKey) == typeof(Guid) ? ":guid" : "") + "}";

    private string _route = "";
    private Func<TEntity, TKey>? _keyOf;

    /// <summary> The table's repository over this request's context. </summary>
    protected abstract TRepo NewRepo(ShopContext context);

    /// <summary> The primary key property: <c>c =&gt; c.CustomerId</c>. </summary>
    protected abstract Expression<Func<TEntity, TKey>> Key { get; }

    /// <summary> The date column the list comes newest first by (<c>c =&gt; c.WhenEntered</c>); null lists in key order. </summary>
    protected virtual Expression<Func<TEntity, DateTime>>? NewestFirst => null;

    /// <summary> True for a table that has a clone routine: <c>POST &lt;route&gt;/{id}/clone</c> copies a row and answers with the copy. </summary>
    protected virtual bool CanClone => false;

    /// <summary> True for a table the project lists in LogTables: an insert-only ledger the API only reads, so no create, update, delete or clone route is registered. </summary>
    protected virtual bool ReadOnly => false;

    /// <summary> Copies the row and returns the new key (the repository's <c>CloneAsync</c>); only called when <see cref="CanClone"/> is true. </summary>
    protected virtual Task<TKey> CloneAsync(TRepo repo, TKey id) => throw new NotSupportedException();

    /// <summary> True for a table that answers <c>GET &lt;route&gt;/lookup</c> (<see cref="LookupQuery"/>): only the key and the display column are read, for the drop-downs and the "name of" columns of other screens. </summary>
    protected virtual bool CanLookup => false;

    /// <summary> The rows as lookup items, in the order a drop-down lists them (<c>rows.OrderBy(c =&gt; c.Name).Select(c =&gt; new LookupItem(c.CustomerId, c.Name))</c>); only called when <see cref="CanLookup"/> is true. </summary>
    protected virtual IQueryable<LookupItem<TKey>> LookupQuery(IQueryable<TEntity> rows) => throw new NotSupportedException();

    /// <summary> The text a row's lookup name is made of (<c>c =&gt; c.Name</c>), which <c>GET &lt;route&gt;/lookup?search=text</c> looks in; null: the table cannot be searched, and a search is a 400. </summary>
    protected virtual Expression<Func<TEntity, string>>? LookupText => null;

    /// <summary> True for a table whose rows have a Name (the repository's <c>GetByName</c>): <c>GET &lt;route&gt;/{name}</c> lists the rows whose name starts with the text. Not for a text key: <c>/{id}</c> and <c>/{name}</c> would be the same route. </summary>
    protected virtual bool CanFindByName => false;

    /// <summary> The rows whose name starts with the text (the repository's <c>GetByName</c>); only called when <see cref="CanFindByName"/> is true. </summary>
    protected virtual Task<List<TEntity>> FindByNameAsync(TRepo repo, string name) => throw new NotSupportedException();

    private TKey KeyOf(TEntity row) => (_keyOf ??= Key.Compile())(row);

    private static bool SameKey(TKey a, TKey b) => EqualityComparer<TKey>.Default.Equals(a, b);

    /// <summary> Sets the audit columns no caller sets (when a row was created or changed) before it is validated and saved, on a body of the entity as on one built from an input. A table's API overrides it for its create, modified and last-changed dates (API_Crud); a column the database fills in (a default) is left to the database. </summary>
    protected virtual void Stamp(TEntity row, bool isNew)
    {
    }

    /// <summary> The current local time with no kind, the way a date column stores and answers it (a <c>DateTime.Now</c> would be answered with its UTC offset by the call that stamps it). </summary>
    protected static DateTime LocalNow => DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified);

    public override void Register(WebApplication app)
    {
        BreakIntoStrings(out string singular, out string plural, out string apiSubDir);
        _route = _apiSubDir;

        // Get all
        app.MapGet(apiSubDir, ([FromServices] ShopContext context, [FromQuery] int? pageNumber, [FromQuery] int? pageSize) => GetAllAsync(context, pageNumber, pageSize))
        .WithName($"Get{plural}")
        .WithOpenApi()
        .Produces<IEnumerable<TEntity>>()
        .Produces<CrudPage<TEntity>>()
        .ProducesProblem(400)
        .ProducesProblem(404)
        .ProducesProblem(500);

        // Get by ID
        app.MapGet(apiSubDir + IdSegment, ([FromServices] ShopContext context, TKey id) => GetByIdAsync(context, id))
        .WithName($"Get{singular}ById")
        .WithOpenApi()
        .Produces<TEntity>()
        .ProducesProblem(404)
        .ProducesProblem(500);

        // Create, update, delete and clone are left out of a table the project lists in LogTables (ReadOnly)
        if (!ReadOnly)
            RegisterWrites(app, singular, apiSubDir);

        if (CanLookup)
        {
            // Lookup: the key and the display column of every row, or only the rows whose text contains search (at most take, 25 by default) or whose key is in ids; "lookup" is not a name, so it is never the find-by-name route's
            app.MapGet(apiSubDir + "/lookup", ([FromServices] ShopContext context, [FromQuery] string? search, [FromQuery] string? ids, [FromQuery] int? take) => LookupAsync(context, search, ids, take))
            .WithName($"Get{plural}Lookup")
            .WithOpenApi()
            .Produces<IEnumerable<LookupItem<TKey>>>()
            .ProducesProblem(500);
        }

        if (CanFindByName)
        {
            // Find by name: a number in that place is an id (the int constraint wins), anything else is the start of a name; "search" is the search route's
            app.MapGet(apiSubDir + "/{name}", ([FromServices] ShopContext context, string name) => FindByNameRowsAsync(context, name))
            .WithName($"Get{plural}ByName")
            .WithOpenApi()
            .Produces<IEnumerable<TEntity>>()
            .ProducesProblem(500);
        }
    }

    // Create new, update, delete and clone: the routes that change rows
    private void RegisterWrites(WebApplication app, string singular, string apiSubDir)
    {
        // Create new
        app.MapPost(apiSubDir, ([FromServices] ShopContext context, [FromBody] TEntity newRow) => CreateAsync(context, newRow))
        .WithName($"Create{singular}")
        .WithOpenApi()
        .ProducesProblem(500);

        // Update existing
        app.MapPut(apiSubDir + IdSegment, ([FromServices] ShopContext context, TKey id, [FromBody] TEntity updatedRow) => UpdateAsync(context, id, updatedRow))
        .WithName($"Update{singular}")
        .WithOpenApi()
        .ProducesProblem(400)
        .ProducesProblem(404)
        .ProducesProblem(500);

        // Delete
        app.MapDelete(apiSubDir + IdSegment, ([FromServices] ShopContext context, TKey id) => DeleteAsync(context, id))
        .WithName($"Delete{singular}")
        .WithOpenApi()
        .ProducesProblem(404)
        .ProducesProblem(500);

        if (CanClone)
        {
            // Clone: copy a row into a new one and return it (the grids' Clone button opens the copy in the edit form)
            app.MapPost(apiSubDir + IdSegment + "/clone", ([FromServices] ShopContext context, TKey id) => CloneRowAsync(context, id))
            .WithName($"Clone{singular}")
            .WithOpenApi()
            .ProducesProblem(404)
            .ProducesProblem(500);
        }
    }

    /// <summary>
    /// Every row as a plain array (drop-downs and small tables use this), or, when pageNumber or pageSize is given, one page of them with the total:
    /// the table's route with pageNumber=2 and pageSize=50 in the query string. The page is ordered like the array and by the key, so pages do not overlap; a big table is read a page at a time.
    /// </summary>
    private async Task<IResult> GetAllAsync(ShopContext context, int? pageNumber, int? pageSize)
    {
        if (pageNumber is not null || pageSize is not null)
        {
            // 0 or less is an error inside the database (FETCH NEXT 0 ROWS) and a huge size reads the whole table: keep it between 1 and MaxPageSize
            int size = Math.Clamp(pageSize ?? 100, 1, MaxPageSize);
            int number = pageNumber ?? 1;
            if (number < 1)
                return Results.Problem(statusCode: 400, type: "/problems/invalid-page", title: "Invalid page", detail: "pageNumber must be 1 or greater.");
            if ((long)(number - 1) * size > int.MaxValue)
                return Results.Problem(statusCode: 400, type: "/problems/invalid-page", title: "Invalid page", detail: "pageNumber is too large for that pageSize.");

            IQueryable<TEntity> all = context.Set<TEntity>().AsNoTracking();
            int totalCount = await all.CountAsync();
            var ordered = NewestFirst is { } newest ? all.OrderByDescending(newest).ThenBy(Key) : all.OrderBy(Key);
            var page = await ordered.Skip((number - 1) * size).Take(size).ToListAsync();
            return Results.Ok(new CrudPage<TEntity>(page, number, size, totalCount, totalCount == 0 ? 0 : (int)Math.Ceiling(totalCount / (double)size)));
        }

        var repo = NewRepo(context);
        var rows = NewestFirst is { } order ? await repo.GetAllOrderByDescending(order) : await repo.GetAll();
        return Results.Ok(rows);
    }

    private async Task<IResult> GetByIdAsync(ShopContext context, TKey id)
    {
        var row = await NewRepo(context).GetByIdAsync(id);
        return row != null ? Results.Ok(row) : Results.NotFound();
    }

    private async Task<IResult> CreateAsync(ShopContext context, TEntity newRow)
    {
        Stamp(newRow, true);
        var repo = NewRepo(context);
        if (KeyOf(newRow) is string chosen)
        {
            // a text key is typed by the person: it cannot be empty and cannot be one that exists
            if (string.IsNullOrWhiteSpace(chosen))
                return Results.Problem(statusCode: 400, type: "/problems/key-required", title: "Key is required", detail: "The key cannot be empty.");
            if (await repo.ExistsAsync(KeyOf(newRow)))
                return Results.Problem(statusCode: 409, type: "/problems/duplicate-key", title: "Duplicate key", detail: $"A row with the key '{chosen}' already exists.");
        }
        await repo.AddAsync(newRow);
        return Results.Created($"/api{_route}/{KeyOf(newRow)}", newRow);
    }

    private async Task<IResult> UpdateAsync(ShopContext context, TKey id, TEntity updatedRow)
    {
        if (!SameKey(KeyOf(updatedRow), id))
            return Results.Problem(statusCode: 400, type: "/problems/invalid-id", title: "Invalid id", detail: "The id in the route and the id in the body disagree.");

        Stamp(updatedRow, false);
        var repo = NewRepo(context);
        if (!await repo.ExistsAsync(id))
            return Results.NotFound(); // 404 error if there is no row with that id
        var postUpdate = await repo.UpdateAsync(id, updatedRow);
        return Results.Ok(postUpdate);
    }

    private async Task<IResult> DeleteAsync(ShopContext context, TKey id)
    {
        var successNum = await NewRepo(context).DeleteAsync(typeof(TEntity).Name, id);
        if (successNum == 0)
        {
            return Results.Ok();
        }
        else if (successNum == -1)
            return Results.NotFound(); // cannot delete because does not exist
        else
            return Results.Problem(statusCode: 400, type: "/problems/in-use", title: "In use", detail: "It cannot be deleted because it is in use."); // every client reads a 400 as "in use"
    }

    private async Task<IResult> LookupAsync(ShopContext context, string? search, string? ids, int? take) =>
        await NarrowedLookupAsync(context.Set<TEntity>().AsNoTracking(), search, ids, take);

    private async Task<IResult> FindByNameRowsAsync(ShopContext context, string name) => Results.Ok(await FindByNameAsync(NewRepo(context), name));

    /// <summary> The lookup list of the rows: all of them, or with <paramref name="ids"/> the rows with those keys, or with <paramref name="search"/> (or <paramref name="take"/>) the first few whose text contains the search. </summary>
    private async Task<IResult> NarrowedLookupAsync(IQueryable<TEntity> rows, string? search, string? ids, int? take)
    {
        bool byIds = !string.IsNullOrWhiteSpace(ids);
        bool bySearch = !byIds && !string.IsNullOrWhiteSpace(search);
        if (bySearch && LookupText is null)
            return Results.Problem(statusCode: 400, type: "/problems/invalid-body", title: "Cannot search", detail: "This lookup list cannot be searched.");

        if (byIds)
        {
            var key = Key;
            var inList = Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), [typeof(TKey)], Expression.Constant(LookupFilter.ParseKeys<TKey>(ids!)), key.Body);
            rows = rows.Where(Expression.Lambda<Func<TEntity, bool>>(inList, key.Parameters));
        }
        else if (bySearch)
        {
            var text = LookupText!;
            var lower = Expression.Call(text.Body, typeof(string).GetMethod(nameof(string.ToLower), Type.EmptyTypes)!);
            var contains = Expression.Call(lower, typeof(string).GetMethod(nameof(string.Contains), [typeof(string)])!, Expression.Constant(LookupFilter.Text(search!)));
            rows = rows.Where(Expression.Lambda<Func<TEntity, bool>>(contains, text.Parameters));
        }

        var items = LookupQuery(rows);
        if (!byIds && (bySearch || take is not null))
            items = items.Take(LookupFilter.Take(take));
        return Results.Ok(await items.ToListAsync());
    }

    private async Task<IResult> CloneRowAsync(ShopContext context, TKey id)
    {
        var repo = NewRepo(context);
        if (!await repo.ExistsAsync(id))
            return Results.NotFound(); // 404 error if there is no row to copy
        var newId = await CloneAsync(repo, id);
        var copy = await repo.GetByIdAsync(newId);
        return Results.Created($"/api{_route}/{newId}", copy);
    }
}

/// <summary> <see cref="CrudApi{TEntity, TRepo, TKey}"/> for a table with an int key, the common case: every generated API class of such a table derives from this. </summary>
public abstract class CrudApi<TEntity, TRepo> : CrudApi<TEntity, TRepo, int>
    where TEntity : BaseEntity
    where TRepo : GenericRepo<TEntity>
{
}

/// <summary>
/// The endpoints of a table with a Name and an IsActive column (its repository is a NameActiveRepo), written once: the list (by name), the active list (<c>GET &lt;route&gt;/active</c>), the lookup list (<c>GET &lt;route&gt;/lookup</c>),
/// one row, find by name (<c>GET &lt;route&gt;/{name}</c>, the active rows that start with the text), create, update and delete. A name is trimmed and may not be empty (400); a second active row
/// with the same name is refused with a 409 problem whose detail the screens show as it is. A class for a table (API_Crud writes it) says only its repository and its key.
/// </summary>
public abstract class NameActiveCrudApi<TEntity, TRepo> : BaseApi<TEntity>
    where TEntity : BaseNameActiveEntity
    where TRepo : NameActiveRepo<TEntity>
{
    private string _route = "";
    private Func<TEntity, int>? _keyOf;

    /// <summary> The table's repository over this request's context. </summary>
    protected abstract TRepo NewRepo(ShopContext context);

    /// <summary> The primary key property: <c>c =&gt; c.DepartmentId</c>. </summary>
    protected abstract Expression<Func<TEntity, int>> Key { get; }

    private int KeyOf(TEntity row) => (_keyOf ??= Key.Compile())(row);

    public override void Register(WebApplication app)
    {
        BreakIntoStrings(out string singular, out string plural, out string apiSubDir);
        _route = _apiSubDir;


        app.MapGet(apiSubDir, ([FromServices] ShopContext context) => GetAllAsync(context))
        .WithName($"Get{plural}")
        .WithOpenApi()
        .Produces<IEnumerable<TEntity>>()
        .ProducesProblem(500);

        app.MapGet(apiSubDir + "/active", ([FromServices] ShopContext context) => GetAllActiveAsync(context))
        .WithName($"GetActive{plural}")
        .WithOpenApi()
        .Produces<IEnumerable<TEntity>>()
        .ProducesProblem(500);

        app.MapGet(apiSubDir + "/lookup", ([FromServices] ShopContext context, [FromQuery] string? search, [FromQuery] string? ids, [FromQuery] int? take) => LookupAsync(context, search, ids, take))
        .WithName($"Get{plural}Lookup")
        .WithOpenApi()
        .Produces<IEnumerable<LookupItem>>()
        .ProducesProblem(500);

        app.MapGet(apiSubDir + "/{id:int}", ([FromServices] ShopContext context, int id) => GetByIdAsync(context, id))
        .WithName($"Get{singular}ById")
        .WithOpenApi()
        .Produces<TEntity>()
        .ProducesProblem(404)
        .ProducesProblem(500);

        app.MapPost(apiSubDir, ([FromServices] ShopContext context, [FromBody] TEntity newRow) => CreateAsync(context, newRow))
        .WithName($"Create{singular}")
        .WithOpenApi()
        .ProducesProblem(400)
        .ProducesProblem(409)
        .ProducesProblem(500);

        app.MapPut(apiSubDir + "/{id:int}", ([FromServices] ShopContext context, int id, [FromBody] TEntity updatedRow) => UpdateAsync(context, id, updatedRow))
        .WithName($"Update{singular}")
        .WithOpenApi()
        .ProducesProblem(400)
        .ProducesProblem(404)
        .ProducesProblem(409)
        .ProducesProblem(500);

        app.MapDelete(apiSubDir + "/{id:int}", ([FromServices] ShopContext context, int id) => DeleteAsync(context, id))
        .WithName($"Delete{singular}")
        .WithOpenApi()
        .ProducesProblem(400)
        .ProducesProblem(404)
        .ProducesProblem(500);

        // Find by name: a number in that place is an id (the int constraint wins), anything else is the start of a name; "active" is the active list's
        app.MapGet(apiSubDir + "/{name}", ([FromServices] ShopContext context, string name) => FindByNameAsync(context, name))
        .WithName($"Get{plural}ByName")
        .WithOpenApi()
        .Produces<IEnumerable<TEntity>>()
        .ProducesProblem(500);
    }

    private async Task<IResult> GetAllAsync(ShopContext context) => Results.Ok(await NewRepo(context).GetAll());

    private async Task<IResult> GetAllActiveAsync(ShopContext context) => Results.Ok(await NewRepo(context).GetAllActive());

    /// <summary> Every row by name as { id, name, isActive }: only the key, the name and the flag are read; <see cref="LookupFilter"/> narrows it for a type-ahead. </summary>
    private async Task<IResult> LookupAsync(ShopContext context, string? search, string? ids, int? take)
    {
        string keyName = context.Model.FindEntityType(typeof(TEntity))!.FindPrimaryKey()!.Properties[0].Name;
        IQueryable<TEntity> rows = context.Set<TEntity>().AsNoTracking();
        bool byIds = !string.IsNullOrWhiteSpace(ids);
        bool bySearch = !byIds && !string.IsNullOrWhiteSpace(search);
        if (byIds)
        {
            var keys = LookupFilter.ParseKeys<int>(ids!);
            rows = rows.Where(c => keys.Contains(EF.Property<int>(c, keyName)));
        }
        else if (bySearch)
        {
            string text = LookupFilter.Text(search!);
            rows = rows.Where(c => c.Name.ToLower().Contains(text));
        }

        var items = rows.OrderBy(c => c.Name).Select(c => new LookupItem(EF.Property<int>(c, keyName), c.Name, c.IsActive));
        return Results.Ok(await (!byIds && (bySearch || take is not null) ? items.Take(LookupFilter.Take(take)) : items).ToListAsync());
    }

    private async Task<IResult> GetByIdAsync(ShopContext context, int id)
    {
        var row = await NewRepo(context).GetByIdAsync(id);
        return row != null ? Results.Ok(row) : Results.NotFound();
    }

    private async Task<IResult> FindByNameAsync(ShopContext context, string name) => Results.Ok(await NewRepo(context).GetByName(name));

    private async Task<IResult> CreateAsync(ShopContext context, TEntity newRow)
    {
        if (string.IsNullOrWhiteSpace(newRow.Name))
            return Results.Problem(statusCode: 400, type: "/problems/name-required", title: "Name is required", detail: "The name cannot be empty.");

        if (!await NewRepo(context).AddAsync(newRow))
            return DuplicateName(newRow.Name);
        return Results.Created($"/api{_route}/{KeyOf(newRow)}", newRow);
    }

    private async Task<IResult> UpdateAsync(ShopContext context, int id, TEntity updatedRow)
    {
        if (KeyOf(updatedRow) != id)
            return Results.Problem(statusCode: 400, type: "/problems/invalid-id", title: "Invalid id", detail: "The id in the route and the id in the body disagree.");
        if (string.IsNullOrWhiteSpace(updatedRow.Name))
            return Results.Problem(statusCode: 400, type: "/problems/name-required", title: "Name is required", detail: "The name cannot be empty.");

        var repo = NewRepo(context);
        if (!await repo.ExistsAsync(id))
            return Results.NotFound();
        var saved = await repo.UpdateAsync(id, updatedRow);
        return saved is null ? DuplicateName(updatedRow.Name) : Results.Ok(saved); // null: another active row has that name
    }

    private async Task<IResult> DeleteAsync(ShopContext context, int id)
    {
        int result = await NewRepo(context).DeleteAsync(typeof(TEntity).Name, id);
        return result switch
        {
            0 => Results.Ok(),
            -1 => Results.NotFound(),
            _ => Results.Problem(statusCode: 400, type: "/problems/in-use", title: "In use", detail: "It cannot be deleted because it is in use.")
        };
    }

    private static IResult DuplicateName(string name) =>
        Results.Problem(statusCode: 409, type: "/problems/duplicate-name", title: "Duplicate name", detail: $"An active row named '{name.Trim()}' already exists.");
}
