# CS_DbContext_v1

The full design notes that used to head the template. The template keeps a short summary.

```text
Generates: <ContextName>.cs   (see OutputName in CS_DbContext_v1.tt.config)

The EF Core context for the whole database, written for the database the schema was read from:
  - one DbSet<Entity> per table that has a primary key (the tables CS_Entity writes an entity for), named like the table, or in the plural with
    the project setting DbSetNames=Plural;
  - OnModelCreating, only when a table has a composite primary key (a junction table): HasKey for each of them, then a call to the
    partial method OnModelCreatingPartial that a hand-written part of the class can implement;
  - both constructors: the one dependency injection uses (a web API) and the parameterless one a desktop app uses, whose
    OnConfiguring reads the connection string from appsettings.json next to the exe;
  - the provider call - UseSqlServer, UseNpgsql or UseMySql - in ONE place, UseProvider, which the API registration
    (API_Registration) calls too, so changing database is a regenerate and not a hand edit;
  - for PostgreSQL, a converter for every array, interval, range and built-in shape column (OnModelCreating, or the table's configuration with EfConfigurations): the entity holds the
    text in PostgreSQL's own notation and the converter turns it into what Npgsql writes. The converters are a small internal PgText class written at the end of the same file
    when any column needs it; the class is generated, so change the notation in CodeGenNew and regenerate;
  - for MySQL, a converter for every spatial column (the entity holds well-known text, `POINT(1 2)`, and the converter turns it into MySQL's binary form with the column's spatial reference system); the `MySqlSpatial` class is written at the end of the same file when a column needs it;
  - for PostgreSQL, "timestamp" as the column type of every DateTime: a DateTime maps to timestamptz by default and Npgsql then
    refuses any value that is not UTC, while the columns this generator reads are plain timestamps;
  - for PostgreSQL and MySQL the password is never in appsettings.json: Npgsql reads PGPASSWORD itself and, because the MySQL
    driver does not read MYSQL_PWD, the generated code adds it when the connection string has no password.
The class is partial (a context inside a WinUI 3 project is reachable from WinRT-projected types, which otherwise warns CsWinRT1028).
The NuGet package the provider needs is named in the class comment. Hand-written parts (extra DbSets for views, OnModelCreating)
go in another part of the partial class, so regenerating never loses them.
```

A table whose entity has the name of a type the generated projects import by default (`Attribute` against `System.Attribute`, `Action`, `Type`, `Task` and so on) would make that bare name ambiguous in every generated file (CS0104). The template then also writes `EntityAliases.cs` beside the context, a file of `global using Attribute = <EntityNamespace>.Attribute;` lines (`EntityNameClashes` in Core), and the alias wins over the imported type.

The `Name` and `IsActive` of a name / active table are declared on the entity's base class, which cannot carry a table's `[Column]`. When `NamingStyle` gave either column another name (`is_active` to `IsActive`), `OnModelCreating` says `HasColumnName` for it. With `EfConfigurations=true` the table's configuration says it. The columns of a base class of your own (`BaseEntity`) are not known to the generator, so map those in `OnModelCreatingPartial`.

For SQLite every constructor sets `Database.AutoTransactionBehavior = AutoTransactionBehavior.Always`. EF otherwise saves one row as a lone `INSERT`, `UPDATE` or `DELETE ... RETURNING` that commits by itself after the row has been handed back, and a commit that finds the file held is then lost without an error. In a transaction the commit is its own statement, which waits for the file or throws. `CS_Repo`, the APIs and the WinUI3 app all save through the context.

With `DocumentTotals` the context overrides `SaveChanges` and `SaveChangesAsync` to note the document headers a save touches (the header, its lines and its allowance rows), start a transaction when none is open, update those header rows before the first write (so saves of one document wait for each other instead of deadlocking on the foreign key check), save, write the worked-out totals with `ExecuteUpdate`, reload the headers the context tracks and commit. The code is a static class `DocumentTotals` and one `<Header>Totals` class per header after the context class (`DocumentTotalsWriter` in Core). When the tenant or people overrides are written as well, the totals wrap their save.
