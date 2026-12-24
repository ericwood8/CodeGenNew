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
| `GET /api/postal-codes/find?code=&country=` | the postal code as typed (`postalCodeId`, `code`), 404 for none: a code with no place yet still gives an address its key |
| `GET /api/postal-codes/codes?city=&state=` | the codes of a city in a state (the state's key), in code order, at most 200 |
| `GET /api/postal-codes/{id}` | the postal code with that key (`postalCodeId`, `code`), 404 for none; an address that keeps its code only as a key shows the code of its key with it |
| `GET /api/postal-codes/states?country=` | the states or provinces of a country (`id`, `code`, `name`), in `SortOrder` then name order, active ones only when the table has `IsActive`; written when the state table has a key to the same country table as the postal codes |

**The addresses** a table holds are found by name: a text column ending in `PostalCode`, `ZipCode`, `Zip` or `PostCode`, with the city column and a key to the state table of the same prefix. `ShipToPostalCode` and `BillToPostalCode` are two addresses of one order. The keys to the postal code, the place and the country are the single-column keys to those tables whose names start with the prefix; each is optional. An address with **no text column** is found too: a key to the postal code table named like `ShipToPostalCodeId` (a postal code word and `Id`), with the city column and the state key of the same prefix. Its postal code box is the key's own: a text box that shows the code of the key (read from `GET /api/postal-codes/{id}`), looks the typed code up when it is left and sets the key, and says "No such postal code. Add it on the Postal Code screen first." while the key is empty. A key that cannot be NULL is cleared to 0 (shown blank). The table of places is found even when such address tables exist: a candidate that points at another candidate is an address, not the places.

**React** (TSX_Page, TSX_DetailMasterPage): an address is filled in the order Country, Postal code, City, State (in every stack's form, wherever the first of the four was), and the keys to the postal code and the place are not boxes: the postal code box sets them. Choosing a country loads that country's states into the state box, clears the state and the two keys, and looks the postal code already typed up again in the new country. Leaving the postal code box asks the lookup and fills the city, the state, and the keys to the postal code and the place from the default place; the other places become choices of the city box. Picking one of them sets the state and the place; typing a city the code does not serve clears the key to the place, and an unknown code clears both keys and leaves the text alone.

**Not yet:** the fill and the country-driven state list in the other UI stacks (they get the new field order and no key boxes), the Python and Rust routes, the address check on save (the database's own keys refuse a mismatch), and the billing and shipping pickers (see spec item 180).
