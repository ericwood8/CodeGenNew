# UNO_MasterScreen_v1

The Uno twin of `WinUI3_MasterScreen` (see `WinUI3_MasterScreen_v1.md`): `Views/<Table>ListPage.xaml` and `.xaml.cs`, `ViewModels/<Table>ListViewModel.cs`. `PaginationBar` and `GridSortStore` come from the `Controls` essentials group (`UNO_EssentialControls`). The XAML is the WinUI 3 page's. The view model reads through the table's client (`UNO_Client`): `GetPageAsync` for the rows (filters by the names the API's search endpoint reads, the sort column and direction, paging), `GetLookupAsync` for the parents' names (the whole list for a drop-down, only the keys the page shows, by `ids`, for a parent with too many rows) and `GetAsync`, `DeleteAsync` and `CloneAsync` for the row buttons.

A call that fails does not throw into the page: `LoadAsync` puts the sentence in `ErrorMessage` (the page's error bar) and marks the page as loaded. Delete shows "This row cannot be deleted because it is in use." for a 400 and "This row no longer exists." for a 404. Clone opens the copy the API returns in the edit dialog.

Add and Edit open `UNO_DetailScreen`'s dialog, or `UNO_DetailMasterScreen`'s for a table that has child tables. With `Auth=true` Add New and the Edit, Clone and Delete buttons show only to the roles `WriteRoles` names for the table. Run with `Variant=OData` the template is `UNO_ODataPage` (`UNO_ODataPage_v1.md`). The page takes `ApiClients`, not an EF context. See `UNO_Screens_v1.md` for the whole stack.

**Name and IsActive tables.** A table with a NOT NULL `Name` and a NOT NULL `IsActive` column gets the page too. Its API has no search and no paging, so its client (`UNO_Client`) reads the whole list and `GetPageAsync` narrows, sorts and pages it in the client: the search boxes keep the rows whose text contains the value, a parent drop-down the rows with that key, and the Active only check box (`isActive` = `true`) the active rows. There is no Clone button and no OData page; a foreign key column sorts by its key. The dialogs say `A <table> with this name already exists.` for a 409. Only a table the Screens setting lists gets a page.

**Columns menu.** The header is built in code for the shown columns (`BuildHeader`), and the row draws their texts in `GridCells`. The Columns button beside Refresh lists every column of the form (`ChosenGridColumns`, the same rule as the web) with a check mark; the grid starts with the columns `GridColumns` picks, and the choice is kept between runs (`GridColumnStore`, `GridColumns.json`; Reset forgets it). A long or multi-line text is offered and shows its first 60 characters. Hiding the sorted column drops the sort. The text of the members is `DesktopGridColumns` in Core.

`RateTables`: the list screen of a rate table has two currency boxes, a day box and a `Find rate` button in the top bar (the view model's `FindRateAsync` asks the API client's `RateOnAsync`) that show the rate in force, or that there is none, or that the day is not a date. The grid stays the table's pages. With `RateInverse` the answer says when the rate was worked out from the opposite pair (the API answers such a row with no key of its own), with a generated test of it. With `RateDocuments` the form shows the rate and the converted amount of a document as text, not boxes: the server writes both.

`PriceListTables`: the list screen of a price table has boxes for the item, the quantity, the currency and the day (and the customer group when the entry names it) and a `Find price` button in the top bar (the view model's `FindPriceAsync` asks the API client's `PriceOnAsync`) that show the price in force, or that there is none (`PriceScreens`).

`InstallmentTables`: the bar of an installment table has a document box and a `Show schedule` button that ask the API client (`ScheduleAsync`); the answer is shown beside the button.

`LedgerTables`: the bar of a ledger table has a document box and a `Show paid` button that answer what the document has been paid over the client's `PaidAsync` (`PaymentScreens.DesktopBox`, `DesktopHandlers`, `DesktopMembers` and `UnoRead` with `PaymentScreens.Paid`).

`StockTables`: the list of the stock ledger has the stock bar (two boxes, `Show stock`, `Stock-take`, `Low stock`) over the API client. With `StockLocationTables` the bar also has `Location`, `To` and `Quantity` boxes and `Transfer`.

A product table of `FacetTables` gets a keyword box, Find products, Narrow by and Clear filters in the bar and the answer beside them. Narrow by opens a menu with one check item for each value of each attribute (with its count); choosing one runs the search again. The view model reads through the API client (`CatalogFacetsAsync`, `CatalogNarrowAsync`). The bar shows the number of products and the first five.

With `FacetTables` the bar also has Ranges (a From and a To box for each numeric attribute). After Find products, a value or a range, the grid lists the matching products a page at a time, each read from the API by its key, and Clear filters brings the grid's own rows back.

A product table of `ManufacturerNumberTables` gets the same boxes in the bar; the grid lists what `ByNumberAsync` answers.
