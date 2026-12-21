# API_PostalCodes and the address forms

`PostalCodeTables=PostalCode:PostalCodeLocality` (the second table is found when only one fits). Needs `AccessMode=Ef`.

**The tables**

- The postal code table: a whole-number key, a text code that cannot be NULL (`Code`, `PostalCode` or `ZipCode`), and a key to the country table when codes of several countries are kept (a key column whose name holds `Country`).
- The table of places: one key to the postal code table, a city (`City`), a key to the state or province table (a key column whose name holds `State`, `Province` or `Region`), `IsDefault` for the place filled in first, and `County` when it has one. A city with many codes is many rows with the same city; a code that serves several cities, suburbs or unincorporated communities is many rows with the same code.
- A key from the place table to a type table with a yes or no `IsOfferedToUser` leaves out the names that column turns off (a name the post office does not accept). An enum type table is not read.
- The postal code and place tables never become enum tables, whatever their row count, so the routes can read them.

**Routes** (`PostalCodeRoutes.cs`), open to anyone so a visitor's form fills in too:

| Route | Does |
| --- | --- |
| `GET /api/postal-codes?code=&country=` | the places of a code, the default first (an empty list for an unknown code; 400 without a code). The code is trimmed and put in capitals, a US ZIP+4 is read as its five digits, and a Canadian code typed without its space gets it. `country` is the key of the country, left out to search every country. |
| `GET /api/postal-codes/codes?city=&state=` | the codes of a city in a state (the state's key), in code order, at most 200 |

**The addresses** a table holds are found by name: a text column ending in `PostalCode`, `ZipCode`, `Zip` or `PostCode`, with the city column and a key to the state table of the same prefix. `ShipToPostalCode` and `BillToPostalCode` are two addresses of one order. The keys to the postal code, the place and the country are the single-column keys to those tables whose names start with the prefix; each is optional.

**React** (TSX_Page, TSX_DetailMasterPage): leaving the postal code box asks the lookup and fills the city, the state, and the keys to the postal code and the place from the default place; the other places become choices of the city box. Picking one of them sets the state and the place; typing a city the code does not serve clears the key to the place, and an unknown code clears both keys and leaves the text alone.

**Not yet:** the other UI stacks, the Python and Rust routes, the address check on save (the database's own keys refuse a mismatch), the field order Country, Postal code, City, State, and the billing and shipping pickers (see spec item 180).
