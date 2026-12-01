# API_Cart and the cart templates

`CartTable=Cart`, `CartOrderTable=SalesOrder`, `SavedListTables=SavedList:SavedListItem` (with `CartItemTable`, `CartOrderLineTable`, `CartExpiryDays`, `CartHoldDays`, `CartAnonymous`, `CartUserBuyerColumn`, `CartCommitStatus`, `CartReleaseStatus`, `CartSweepMinutes` and `CartVisitorPerMinute`). Written once for the database by `API_Cart`, `PY_Cart`, `RS_Cart`; the screens by `TSX_Cart`, `TS_Cart`, `BLZ_Cart`, `WinUI3_Cart` and `UNO_Cart`; the tests by `API_TestCart`, `PY_TestCart`, `RS_TestCart`, `BLZ_CartTest`.

**Routes**, under the cart table's route:

| Route | Does |
| --- | --- |
| `POST open?customer=` (`currency=`) | the customer's open cart, made when there is none |
| `GET {id}/view` | the lines with number, description, price, line total, stock available and the total |
| `PUT {id}/products/{product}` `{quantity}`, `DELETE` | sets or removes a product |
| `PUT {id}/by-manufacturer/{code}/{number}` | the same, for products of `ManufacturerNumberTables` |
| `POST {id}/quick-order` `{text}` | one line each: number, then a tab, a comma or an x, then a quantity; answers the lines it could not add and why |
| `POST {id}/reorder?order=` | puts an earlier order of the customer in the cart |
| `POST {id}/add-list?list=` | puts a saved list of the customer in the cart |
| `GET choices?customer=` | the orders and saved lists to pick from |
| `POST {id}/checkout` | one transaction: the order and its lines, the stock held, the cart marked converted |
| `POST expire?days=` | marks untouched open carts abandoned and archives them (the administrator's, with `ApiAuth`; run it from a scheduler) |
| `GET mine` | with `CartUserBuyerColumn`: the customer the signed-in person is, or null |
| `POST open-anonymous`, `POST {id}/claim?customer=` | with `CartAnonymous`: a visitor's cart, and giving it to a customer |

With `CartAnonymous`, `GET catalog?search=` answers a visitor the products (number, description, price; 50 at most). With sign-in, requests without a token to the visitor routes are limited to `CartVisitorPerMinute` an address (429), counted in each running instance; behind a proxy every visitor has the proxy's address.

**Settling.** With `CartCommitStatus` or `CartReleaseStatus`, an order in that status has its held stock committed or released: after a change under the orders route, and by `POST expire` for changes made elsewhere. The WinUI3 app settles after it saves an order and when the shopping cart page loads; it leaves a hold that has run out to the stock screens. A hold past `CartHoldDays` is not committed. `CartSweepMinutes` runs `expire` on a timer.

**A route that fills the cart sets a product's quantity.** It does not add to what is there, so a paste, a reorder or a list sent twice changes nothing. Lines of one product in one paste, order or list are added together first.

**Price** is today's: the price list of `PriceListTables` in the cart's currency (no customer group, by quantity break), else the product's price column. A line keeps the price of the moment it was set; checkout reads it again, and when one changed it writes the new prices to the cart and answers 409 `cart-price-changed`, so the buyer sees them before ordering.

**Order rules** of `OrderQuantityTables` apply to cart lines and order lines.

**Stock** (`StockTables`, or `StockLocationTables` when the products have no stock without a location: the cart shows what all the locations have, and checkout takes each product from the location with the most available and the next when one is not enough, one hold for each location used) is shown on the cart and held at checkout: one reservation per product, with the order named, kept `CartHoldDays` days (7). A product without enough stock, or without a level row, refuses the whole checkout (409 `cart-short-stock`, naming the products). A cart in progress ties up no stock. Committing or releasing a hold is done on the stock ledger.

**The order** gets the customer, the currency, the time, the total, and the status `placed` (the column's default when the table's checks do not allow `placed`). Order line columns named like a product column are copied from the product.

**Archive.** When the database has `<Cart>Archive` and `<CartItem>Archive`, the expiry moves each abandoned cart and its lines there, one transaction per cart. The archive has the same keys (not identity columns on SQL Server) and may have `ArchivedOn`.

**Whose cart.**

- The screen names the customer.
- `CartUserBuyerColumn=CustomerId` names a column of the user table. A person with a value there reaches only that customer's carts, orders and lists through the cart routes, and the picker offers only them. A person without one acts for any customer. The ordinary list and edit routes of the tables are not limited by it; use roles for those.
- `CartAnonymous=true` gives a visitor a cart. The API makes the session key, stores only its SHA-256 and asks for it in `X-Cart-Session`. A visitor fills the cart; checking out, reordering and saved lists need `claim` first, which adds the lines to the customer's open cart when there is one. With `Auth`, React, Angular and Blazor get a signed-out `/shop` page (search, add, change, remove) linked from the sign-in page; after signing in, the shopping cart page offers to add that cart to the chosen customer's. WinUI3 and Uno have no such page. The page makes the products' numbers, descriptions and prices public. Visitor requests are limited by `CartVisitorPerMinute`.

**Owners and tenants.** Cart, order, list and product tables with an owner column of `OwnedTables` are limited to the owners the caller may see, price rows too. Ownership through a parent (`OwnedChildren`) is served for products by any parent, and for carts, orders and lists when the parent is the buyer (the customer column is the one the cart writes). An order table with an owner column of its own needs a cart that has one. `OrderQuantityTables` does not read a product owned through a parent. Tables of `TenantTable` are limited to the caller's tenant and new rows get it. Refused: `CartAnonymous` with owned carts or products. With `TenantTable`, `CartAnonymous` needs `TenantHostColumn`: a visitor works in the tenant the host name names (acme in acme.example.com), when it is switched on; a host that names none answers 404, and a visitor's key opens nothing on another tenant's host. A proxy in front of the API must pass the browser's host on, as the generated Vite, Angular and nginx proxies do. The Blazor app calls `ApiBaseUrl` itself, so that address must be on the shop's host name. The WinUI3 cart applies owner limits (the administrator sees every owner, others their own) and `CartUserBuyerColumn` when the app signs in (`Auth`, `ApiAuth`, `UserTable`); without a sign-in it refuses owner-limited tables and warns about the buyer column.

**Screens.** One shopping cart page (customer, lines, add by number, quick order, reorder, saved list, check out), a bar above the product list (customer, number, quantity), **Add to cart** on each product row (the bar's customer and quantity) and **Add all to cart** on each saved list row (the list's customer).

**Tests.** The generated API tests make a customer and a product of their own and leave them, with their orders, in the scratch database. A required foreign key takes the key of a row its table's API lists. Without a price column they find or add a price list of the cart's currency. For a tenant they work in one; for an owned cart they sign in as an administrator who is an owner. With `CartCommitStatus` or `CartReleaseStatus` they save an order in that status and check the stock; with `CartAnonymous` they search the catalog and take a visitor's cart. Not written: the visitor cases of a tenant (the tenant is the host name's) and the rate limit (it would block the other visitor cases); none at all when a required foreign key leads to a table with no API, or a key is not numbered by the database. The expiry has no generated test, since it would age other carts. `Docs/Verification/Tools/cart_run.py` and `cart_auth_run.py` play the rules, expiry and limit included.

**Hidden prices and customer groups** (`HiddenPriceText`, `PriceViewRoles`, `PriceGroupColumn`; the plan is `PriceAccessPlan`, the checks `PriceAccessCode`, `PythonPriceAccess` and `RustPriceAccess` in Core). With `HiddenPriceText`, `GET catalog` answers a caller who may not see prices with a null `price` and the text as `priceText`, and every other cart route answers them 403 `/problems/price-hidden`; `GET price` does the same. A visitor never sees a price, a signed-in buyer (`CartUserBuyerColumn`) sees their own, and anyone else needs a role of `PriceViewRoles` (blank: every signed-in person). The price tables are read by those roles. With `PriceGroupColumn` the cart is priced at the group of its customer, and `GET price` of a buyer uses their group whatever the request names. The WinUI3 app has the same rules in its shopping cart; the web `/shop` pages show the text and disable Add to cart. The generated cart tests play the catalog signed out and signed in; `Docs/Verification/Tools/cart_auth_run.py --kind hidden` plays all of it over HTTP on the three APIs.
