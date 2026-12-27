using System.Text;

namespace CodeGenNew.Core;

/// <summary> <c>ActiveChoiceTables</c> in the ASP.NET API: a save that gives a row a new reference to an inactive row of a listed table is refused. The check is one save interceptor, so
/// every write through the context goes through it (a table's own routes, child rows, the cart). A reference the row already stored is left alone. </summary>
public static class ActiveChoiceWriter
{
    /// <summary> A column of an API table that points at a listed table. </summary>
    public sealed record Choice(TableModel Table, ColumnModel Column, TableModel Lookup, string KeyType);

    public static List<Choice> Choices(DatabaseModel database, ProjectSettings project)
    {
        if (project.ActiveChoiceTables.Length == 0)
            return [];
        var lookups = database.Tables
            .Where(t => project.IsActiveChoice(t.TableName) && t.PrimaryKeyColumns.Count == 1 && KeyType.Of(t.PrimaryKeyColumns[0]) is not null
                && t.Columns.Any(c => c.Name.EqualsIgnoreCase("IsActive")))
            .GroupBy(t => t.TableName, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var choices = new List<Choice>();
        foreach (var table in database.AspNetApiTables(project).OrderBy(t => t.TableName, StringComparer.OrdinalIgnoreCase))
            foreach (var key in table.ForeignKeys.Where(k => k.ReferencingColumns.Count == 1 && k.ReferencesPrimaryKey))
                if (lookups.TryGetValue(key.ReferencedTable, out var lookup)
                    && table.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(key.ReferencingColumns[0])) is { } column)
                    choices.Add(new Choice(table, column, lookup, KeyType.Of(lookup.PrimaryKeyColumns[0])!.CSharp));
        return choices;
    }

    /// <summary> The interceptor, its refusal and the handler that answers it, appended to ApiRegistration.cs. </summary>
    public static string CSharp(IReadOnlyList<Choice> choices)
    {
        var rows = new StringBuilder();
        foreach (var c in choices)
            rows.Append($"        (typeof({c.Table.TableName}), \"{c.Column.CSharpName()}\", \"{Words(c.Lookup.TableName)}\", (db, key, stop) => db.Set<{c.Lookup.TableName}>().AsNoTracking()")
                .Append($".AnyAsync(r => r.{c.Lookup.PrimaryKeyColumns[0].CSharpName()} == ({c.KeyType})key && r.IsActive == false, stop)),\n");
        return Code.ReplaceLineEndings("\n").Replace("§CHOICES\n", rows.ToString()).Replace("§TYPE", ProblemTypes.InactiveChoice);
    }

    private static string Words(string table) => Labels.Column(table).ToLowerInvariant();

    private const string Code = """

        /// <summary> ActiveChoiceTables: a save that newly points a row at an inactive row of one of these tables is refused. A reference that was already stored may stay. </summary>
        public sealed class ActiveChoiceInterceptor : Microsoft.EntityFrameworkCore.Diagnostics.SaveChangesInterceptor
        {
            public static readonly ActiveChoiceInterceptor Instance = new();

            private static readonly ILookup<Type, (Type Row, string Property, string Name, Func<DbContext, object, CancellationToken, Task<bool>> IsInactive)> Choices =
                new (Type Row, string Property, string Name, Func<DbContext, object, CancellationToken, Task<bool>> IsInactive)[]
            {
        §CHOICES
            }.ToLookup(choice => choice.Row);

            public override Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int> SavingChanges(Microsoft.EntityFrameworkCore.Diagnostics.DbContextEventData eventData,
                Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int> result)
            {
                CheckAsync(eventData.Context!, default).GetAwaiter().GetResult();
                return result;
            }

            public override async ValueTask<Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int>> SavingChangesAsync(Microsoft.EntityFrameworkCore.Diagnostics.DbContextEventData eventData,
                Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int> result, CancellationToken cancellationToken = default)
            {
                await CheckAsync(eventData.Context!, cancellationToken);
                return result;
            }

            private static async Task CheckAsync(DbContext context, CancellationToken cancellationToken)
            {
                foreach (var entry in context.ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified).ToList())
                {
                    Microsoft.EntityFrameworkCore.ChangeTracking.PropertyValues? stored = null;
                    foreach (var choice in Choices[entry.Metadata.ClrType])
                    {
                        var property = entry.Property(choice.Property);
                        var key = property.CurrentValue;
                        if (key is null)
                            continue;
                        if (entry.State == EntityState.Modified)
                        {
                            if (!property.IsModified)
                                continue;
                            stored ??= await entry.GetDatabaseValuesAsync(cancellationToken);
                            if (stored is not null && Equals(stored[choice.Property], key))
                                continue;
                        }
                        if (await choice.IsInactive(context, key, cancellationToken))
                            throw new InactiveChoiceException(choice.Name);
                    }
                }
            }
        }

        public sealed class InactiveChoiceException(string name) : Exception($"The chosen {name} is inactive. Choose an active one.");

        /// <summary> Answers <see cref="InactiveChoiceException"/> with 400 problem details. </summary>
        public sealed class InactiveChoiceHandler(IProblemDetailsService problems) : Microsoft.AspNetCore.Diagnostics.IExceptionHandler
        {
            public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken cancellationToken)
            {
                if (exception is not InactiveChoiceException)
                    return false;
                http.Response.StatusCode = StatusCodes.Status400BadRequest;
                var problem = new Microsoft.AspNetCore.Mvc.ProblemDetails { Status = StatusCodes.Status400BadRequest, Type = "§TYPE", Title = "Inactive choice", Detail = exception.Message };
                return await problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = http, ProblemDetails = problem, Exception = exception });
            }
        }

        """;
}
