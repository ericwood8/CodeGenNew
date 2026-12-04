# Standing test databases (SQL Server)

`InvoiceSystem_test` is a copy of the real InvoiceSystem database that a test may write to, so a click-through does not need a `_scratch` copy each time. The real databases are only read.

| File | What it is |
|---|---|
| `Regenerate-InvoiceSystemTest.ps1` | Rebuilds the test database from its source. `-Server` is the instance (default `localhost`, Windows authentication); `-SeedOnly` runs just the fixture rows again. |
| `Rebuild-TestDatabase.ps1` | What the regenerate script calls, for any SQL Server database (`-Source`, `-Project`, and `-ConfigFile` and `-SeedFile` when those files live elsewhere): backup and restore over `<Source>_test` (schema and every row), the users made limited, the routines that write generated and applied, the seed run. |
| `InvoiceSystemTest.config` | Project settings for the write routines (`SP_Insert`, `SP_Update`, `SP_Save`, `SP_Delete`, `SP_Lookup`, and `SP_BulkUpdate` for InvoiceSystem) with the value rules on (`NonNegativeColumns`, `NotFutureDateColumns`). |
| `InvoiceSystemTest.seed.sql` | The fixture rows. Every one is tagged `ZZ` and the seed removes the earlier ones first, so running it again is safe. It refuses to run in a database whose name does not end in `_test`. |
| `InvoiceSystemJunction.sql`, `InvoiceSystemJunction.seed.sql` | Added to the real InvoiceSystem database (not to the test copy only): the `EmployeeCustomer` junction table and 49 links for it. The seed leaves the first and last employee and customer unlinked, because the generated junction test unlinks the pair it takes from the start of each list. Rebuilding `InvoiceSystem_test` brings both in. |
| `InvoiceSystemJunction.PostgreSql.sql`, `InvoiceSystemJunction.MySql.sql` | The same kind of many-to-many table for the PostgreSQL and MySQL copies of InvoiceSystem (`CustomerFavoriteItem`, `customer_favorite_item`: a customer's favourite items). Run them to prove the generated junction tests over those databases, then drop the table; they are not part of the rebuilt test database. |
| `InvoiceSystemEmptyTest.sql` | Adds `EmptyTest`, an ordinary table that is kept EMPTY on purpose (no seed script writes to it). `EmptyTableTests` in the test project reads it from the live database (`CODEGENNEW_SQLSERVER_HOST` and `CODEGENNEW_SQLSERVER_DATABASE`, Windows authentication unless `CODEGENNEW_SQLSERVER_USER` is set), generates every stack for it with `Tables` set to `EmptyTest`, and fails if the table holds a row afterwards. A fourth test runs every shipped template on it: the ones that decline an ordinary table (the junction, detail-master, OData and opt-in templates) are listed in the test, each with a plain reason, and any other template that fails fails the test. |
| `InvoiceSystemTableShapes.sql`, `InvoiceSystemTableShapes.seed.sql`, `InvoiceSystemTableShapes.config` | Added to the real InvoiceSystem database and to `InvoiceSystem_test` (not to the test copy only): the tables of the table shapes of spec item 143 (cart, tokens, content, assets, webhooks, plans and subscriptions, usage, roles, flags, variants, stock, payments, shipments, addresses, versions, channels, a product catalog with attributes, products known by manufacturer and catalog number with their old numbers (`ManufacturerProduct`, `ManufacturerProductNumber`), workspaces, content types, tax, totals, allowances, price lists, currencies, parties, payment terms, receipts, credit notes, responses, quotations, item identification, lots, stock per location, packing, transport, delivery dates, contracts, statements, reminders, file hashes and the rest), with rows for each. Both scripts can be run again: a table that exists is left alone and a row is added only when its natural key is missing. Run them with `sqlcmd -S <server> -E -I -b -d <database> -i <file>`. The config generates the Search, Clone and junction routines of those tables: `codegen generate -S <server> -d InvoiceSystem -E --project InvoiceSystemTableShapes -o <folder> --only SP_Search,SP_Clone,SP_Junction --table <the tables>`, then apply each `.sql` with sqlcmd. A rebuild of the test database restores the real one over it, so the tables and rows come back with it, but not its older `Shape*` tables. The storefront of the catalog (entry 51 of the script and the seed) adds `Product.CategoryId`, `Product.IsFeatured`, `Category.IsFeatured`, the `ProductDocument` table and the `ProductOrderLine` table, with electrical categories, flagged products, three documents and six sales lines, for `StorefrontHome`, `FeaturedColumn=IsFeatured`, `PopularFrom=ProductOrderLine` and `ProductDocuments=ProductDocument`. |

Rebuild a database after a change to a template that writes routines, to put it back to a known state after a test that wrote rows, or after the real database changed. The script replaces everything in `<Source>_test`.

## The users

After the restore every user of the database is a member of `db_datareader` and `db_datawriter` only (a `db_owner` membership is dropped, so `jdoe` is limited here), with `EXECUTE` on `dbo`. They cannot create or alter a table. The server accepts SQL logins (mixed mode), so `akim` and `jdoe` can connect and the routines can be run as them; pass the password through `SQLCMDPASSWORD` or an environment variable, never a file. If a login is recreated, grant `EXECUTE ON SCHEMA::dbo` again (the rebuild does it).

## InvoiceSystem_test fixtures

| Rows (tag `ZZ-`) | For |
|---|---|
| `ZZ-BADEMAIL`, `ZZ-BADPHONE`, `ZZ-BADZIP` | a stored value that breaks a shape rule; an edit of another field must save |
| `ZZ-NEGCREDIT` (-5), `ZZ-FUTURECLOSED` (closed in the future), `ZZ-ITEM-NEGPRICE` (-5) | a stored value that breaks a number or date rule |
| `ZZ-OKCREDIT` (250) | a normal row beside `ZZ-NEGCREDIT`, for `BulkUpdateColumns` (adds 1 to a credit limit and leaves a negative one: -5 stays, 250 becomes 251) |
| `ZZ-FREE1..3`, `ZZ-ITEM-FREE1..2` | create, edit, clone and delete freely |
| `ZZ-INUSE`, `ZZ-ITEM-INUSE` | delete is refused: an invoice with two lines, a monthly summary and a purchase (the child-row editor) |
| `ZZ-HOSTILE` | quotes, `%`, `_`, brackets, a backslash, markup and accents in a name |
| `ZZ-FILL*`, `ZZ-ITEM-FILL*` | fillers that make the Customer and Item counts end in 1: the last page of a 10-row grid holds one row |
