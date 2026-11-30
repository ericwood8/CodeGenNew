# API_Junction_v1

The full design notes that used to head the template. The template keeps a short summary.

```text
Generates: <TableName>JunctionApi.cs   (see OutputName in API_Junction_v1.tt.config)

The HTTP companion to SP_Junction.tt for a many-to-many junction table (TableModel.IsJunctionTable,
Requires=JunctionTable) - what WinUI3_JunctionEditor.tt's ViewModel reaches directly via EF Core
(it's in the same process as the database), a browser-based screen (TS_JunctionComponent.tt) cannot,
so this exposes the same operations over HTTP, and the list of every link instead:
    GET  /<plural>/junction/{anchorId}          every target row + IsSelected  (calls <Table>_List)
    GET  /<plural>/junction                    every existing link: both ids and both display texts, ordered by the two texts
    POST /<plural>/junction/link                { anchorId, targetId }          (calls <Table>_Link)
    POST /<plural>/junction/unlink               { anchorId, targetId }          (calls <Table>_Unlink)

Like API_Crud.tt, handlers are static methods over BaseApi<T>'s route-naming helper
(BreakIntoStrings), registered from Register(). Unlike API_Crud.tt, there is no <Table>Repo to go
through - a junction table's only real operations ARE List/Link/Unlink, so the handlers call the
three SP_Junction.tt procedures directly through the injected DbContext
(Database.SqlQueryRaw<T>/ExecuteSqlInterpolatedAsync), the same way WinUI3_JunctionEditor.tt's
ViewModel does - one fewer generated class, and one less thing for the two templates' conventions to
drift apart on.

Display columns are read as plain strings: SP_Junction.tt CASTs them to NVARCHAR in its SELECT list
specifically so this DTO never needs to know a display column's real SQL type.

Requires a primary key and TableModel.IsJunctionTable (Requires=JunctionTable), and the target
table's display columns (NeedsReferencedDisplayColumns=true), the same restrictions SP_Junction.tt
itself has - generate that first.
```

- **Access mode (EF Core instead of routines):** with `AccessMode=Ef` (always for SQLite) this template writes LINQ over the context instead of calls to the routines. See CS_SearchQuery_v1.md and Docs/Reference.md.


**Tenants.** With `TenantTable` and `ApiAuth` (and `AccessMode=Ef`) the list answers 404 unless the anchor row is one the caller can see, and a link or unlink unless both rows are (the context shows only the caller's tenant's rows), so a link cannot join another tenant's rows (`JunctionEf`).

**A junction with the tenant table as a side** (membership). The caller links their own tenant only, and the Python and Rust routes limit that side too. When the tenant column is one of the two keys, its value must be the caller's tenant, it is written once, and a caller in no tenant gets 404; with a column of another name a platform administrator may name any tenant. When the other side is the user table of `TenantMembership`, it takes members of the caller's tenant only, so nobody takes in another tenant's person, and no generated junction test is written (an unlinked person is no longer found). The WinUI3 editor reads the database itself and relies on the context's filter.
