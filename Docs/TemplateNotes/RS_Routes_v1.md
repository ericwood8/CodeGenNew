# RS_Routes_v1

`src/routes/<table>.rs`: the Axum handlers of a table, with the contract the other stacks keep.

| Route | Answer |
|:-|:-|
| `GET /api/<plural>` | every row (200) |
| `GET /api/<plural>/{id}` | the row, or 404 |
| `POST /api/<plural>` | 201 with a `Location` header and the new row |
| `PUT /api/<plural>/{id}` | the changed row; 400 when the id in the body differs, 404 for no such row |
| `DELETE /api/<plural>/{id}` | 200, 404, or 400 when the row is in use (a foreign key) |
| `POST /api/<plural>/{id}/clone` | 201 and the copy (a cloneable table) |
| `GET /api/<plural>/lookup` | `[{ id, name, isActive }]` of every row ordered by name, for the drop-downs and the "name of" columns of other screens (a table with a display column; `RustTable.LookupSql`) |
| `GET /api/<plural>/search` | `{ items, page, pageSize, totalCount, totalPages }`; 400 for `pageNumber` below 1 |

- The plural is `Pluralizer` of the lower-cased table name without an `E_` or `SY_` prefix (a bare trailing `s` stays: `/api/customerstatus`), the rule the TypeScript clients use too.
- A body that cannot be read answers 400 (`ApiJson` in `support.rs`; axum's own `Json` answers 422). A unique, check or not-null violation answers 400 with the database's message, and a database error answers 500 with nothing from the database in the body.
- With `ApiValidation=true` the create and update handlers call `validate` (`RS_Validate`) first and answer 400 in the ASP.NET validation-problem form.
- The page size is limited to 1000 rows; the default is 100.
- `RS_Mod` merges every table's `router()` into `routes::router()`.
- With a front end to serve (`FRONTEND_DIR`), an `/api` path no route answers is a 404; every other unknown path is the front end's `index.html`. Without it a browser keeps the page as the answer of a route that was missing when it first asked.

## Sign-in (ApiAuth)

With `ApiAuth=true` the Rust API signs people in like the ASP.NET one (`RS_EssentialAuth`, the `Jwt` group: `src/auth.rs`, which adds the crates `hmac`, `sha2`, `pbkdf2` and `base64`). `POST /api/auth/login` takes `{ "userName", "password" }` and answers `{ token, expiresUtc, user: { name, role, ownerId } }` (400 for a blank body, 401 for a wrong password, 429 after five wrong tries in a minute from one address). `lib.rs` puts the `require_user` middleware on every other route (the dashboard included), so a missing, bad or expired token is a 401. The token is an HS256 JWT; the key is the environment variable `Jwt__Key` (at least 32 characters; the server does not start without it). The password hash is the same `pbkdf2-sha256$600000$salt$hash` text the ASP.NET API writes, so one user table serves both. `Cargo.toml` builds the dependencies with optimisation even in a debug build (the hash runs 600000 rounds).

- **Who signs in:** without `UserTable` the one user is `Bootstrap__AdminUserName` with `Bootstrap__AdminPassword`; with it, the rows of that table (`RS_UserDirectory`, `src/users.rs`; settings as in `API_UserDirectory_v1.md`). `NEW_PASSWORD='a long throwaway' cargo run -- set-password <name>` (or the built program with the same arguments) sets a password (exit 0 done, 1 no such user, 2 usage).
- **Owned tables:** a table in `OwnedTables` lists, reads, changes, deletes and searches only the rows of the owner the caller may act for (`CurrentUser::scope`: the administrator role every owner, anyone else the owner id in the token). Another owner's row is a 403 problem (`/problems/not-your-row`); a create with a blank owner takes the caller's; a table with a NOT NULL foreign key to an owned table is scoped through its parent (`OwnedChildren`): the repository filters by the keys of the parents of that owner.
- **The user table:** the struct skips the password hash in JSON (the sign-in still reads it through its own statement), the repository never writes it in an insert, update or clone, only an administrator changes the administrator and role columns (403 `/problems/column-not-yours`; a create by anyone else starts them at false), a sign-in name is trimmed and unique (409), the last active administrator cannot lose the flag or be deleted (422), and only an administrator copies a person.
- **Checked:** generated from a SQLite file, built with cargo and driven over HTTP with real sign-ins: 55 checks (the sign-in, the 401s, the hash, the guards, the owner scope, a child through its parent, the throttle).

**Roles** (`ReadRoles`, `TableReadRoles`, `WriteRoles`, `TableWriteRoles`, with `ApiAuth`): a table with a rule gets `READ_ROLES` and `WRITE_ROLES` and its reading and writing methods become separate routes of the same path, each with `route_layer(middleware::from_fn(... check_roles ...))` (`check_roles` is in `src/auth.rs`); the lookup stays open. Another role gets 403 `role-not-allowed`; the administrator role is always listed. A project made before needs `--replace` of the Auth essentials.

## The lookup for a type-ahead

`lookup` takes the query string (`Query<repo::LookupQuery>`: `search`, `ids`, `take`) and passes it to `repo::lookup`; see RS_Repo for what each does. Without any of them the list is whole, as before.

A table in `LogTables` (an insert-only ledger, `LogTablePlan`) gets the reading routes only: a POST, PUT or DELETE answers 405 and there is no clone, and the repository's write functions are marked as unused. Its search takes `from` and `to` (the first and the last day, both included; a date that is not a date is a 400) and lists newest first when no sort is chosen, as the ASP.NET API does. See `TSX_LogPage_v1.md`.

- **A table with a Name and an IsActive column** (`NameActivePlan`) is served too, with the rules of the ASP.NET `NameActiveCrudApi` (sentences in `NameActiveWords`): the list is by name, `GET <route>/active` lists the active rows, `GET <route>/{name}` (a number there is a key) lists the active rows whose name contains the text (the ASP.NET API matches the start of the name), a name is trimmed and may not be empty (400, `/problems/name-required`), and a second active row with the same name is a 409 problem (`/problems/duplicate-name`, "An active row named 'x' already exists."), compared within the caller's tenant for a tenant-owned table. It has no search, no paging, no clone and no CSV routes. The Rust router answers the duplicate with `ApiError::Rejected`, whose detail is written for the request.

`RateInverse` and `RateDocuments` are built here too: `find_rate` answers from the opposite pair (header `X-Rate-Inverted`, key 0) and a document router has `convert_currency` (`RustRateDocumentWriter`), which writes the currency, the rate in force and the converted amount. `RateTables`: the router of a rate table has `check_rate` and `rate_on` with the same rule and words as the ASP.NET API; a rate the unique index refused answers the rule's 409 (`RustRateWriter`). With a date and time day column the lookup's `on` is read as text and accepts a date (the start of that day) or a date and time.

`PriceListTables` is built here too: the router of a price table has `check_price`, `price_refused`, `find_price` and `GET price` (the lists of the group first, then the lists with no group; the quantity is compared as an `f64` bound parameter; `RustPriceWriter`, whose `NamesFor` the template calls). The unique index's refusal answers as the rule does. A table limited to an owner or a tenant by a column of its own now gets the period check of `EffectiveDatedTables` too (`check_effective` only, with the owner or tenant column as a group; `GET current` is not written for such a table, since it would list other owners' rows).

`BankAccountTables`, `InstallmentTables` and `PaymentTermsTables` are built here too: the router gets `check_account` (with `iban_valid` and `routing_valid`), `check_installment` (with `other_installments` and `GET schedule`) or `check_due`, called before a create or an update writes the row (`RustPaymentWriter`, whose `NamesFor` the template calls). A decimal total is compared exactly; an `f64` one with a margin of a millionth. A payment means table whose terms have a discount or a penalty also gets `GET payable` (`payable_on`, worked out as `f64` and rounded to the scale of the total).

`LedgerTables` is built here too: a ledger table is also a log table (reading routes only), and its router gets `check_ledger`, `POST <route>/record` (`record_transaction`, which writes the row with `repo::insert` and answers 201, or 200 with the stored row for a retry: `check_ledger` returns it) and `GET <route>/paid` (`paid_amount`); the amounts are worked out as `f64` and rounded to the scale of the total. The log router then imports `post`, `ApiJson`, `Db`, `created` and `Response` (`RustPaymentWriter.NamesFor` takes the ledger shape only for a log table).

The names the tax, allowance and totals writers work from are built in Core, not in the template: `RustTaxWriter.NamesFor`, `RustAllowanceWriter.NamesFor` and `RustTotalsWriter.NamesFor` (one call per document shape) read the shape, the `RustTable` of each table and the dialect that quotes the column names, and the template only calls them.

`StockTables` is built here too (`RustStockWriter`): the ledger table router gets the nine stock routes over raw sqlx statements in a transaction (numbers cast to 64-bit, times as naive date-times); the level table router gets `check_stock_new`, `check_stock_changes` and `check_stock_delete`. With `StockLocationTables` the routes take a location and there is a tenth, `transfer`.

With `StockSweepMinutes` the ledger module also has `start_stock_sweep`, which `RS_Mod` calls from `start_background` (`expire_holds` every N minutes, the first run one interval after the start; run it in one instance only).

A product table of `FacetTables` gets `catalog_facets` and `catalog_narrow` (`RustCatalogWriter`). The query is written with sqlx's `QueryBuilder`, so the placeholders and the quotes follow the database; the repeated `filter` parameters are read as `Query<Vec<(String, String)>>`. The keyword is `LOWER(column) LIKE ... ESCAPE '!'` on each text column.

With a number column `catalog_where` also keeps the products with a number inside each `range=Name:Min:Max` (bound as 64-bit floating point) and each group answers `min`, `max`, `selectedMin` and `selectedMax`; the keyword is also matched against the attribute values. Rust does not read SQL Server, so `FacetFullText` does not apply.

A product table of `ManufacturerNumberTables` gets the same rule and the routes `GET by-number` and `GET by-manufacturer/{code}/{number}` (`RustManufacturerWriter`).

**One-to-one extensions** (`EditableChildren`): create and update of a table with a listed extension read the body twice, for the row and for the extension objects, and save both in one transaction: an object adds or changes the row, null removes it, a body without the property leaves it alone. The tenant of a tenant-owned extension is the caller's and its other foreign keys may only name rows the caller can see. A table that has a save rule of its own (shipping, document totals, a default mark and the like) is refused at generation.

**Child lists (`EditableChildren`).** The same lists and rules as the Python routes: `save_children` runs in the transaction of the row's own insert or update. A child or a parent with save rules of its own stops the generator.
