namespace CodeGenNew.Core.Settings;

/// <summary> One tab of the Project Settings screen: its title, the text that says what to expect on it, and the settings it shows. </summary>
public sealed record ProjectSettingGroup(string Title, string Description, string[] Keys);

/// <summary> Which tab of the Project Settings screen each setting is shown on. A key that no group lists falls into the first group, so a new setting is never hidden. </summary>
public static class ProjectSettingGroups
{
    public const string General = "General";

    /// <summary> The most settings one tab may hold; a tab that outgrows it is split. </summary>
    public const int MaxKeysPerTab = 20;

    public static readonly IReadOnlyList<ProjectSettingGroup> All =
    [
        new(General, "This tab has the context name, currency, the most grid columns, years, naming style, acronyms, title, app namespace, usings, the red * on required fields, when a parent is found by typing and the tables to generate for.",
            ["ContextName", "CurrencyCode", "MaxGridColumns", "MaxChildGrids", "MenuTable", "MenuPortalType", "MinYear", "MaxYear", "NamingStyle", "Acronyms", "ProjectTitle", "AppNamespace", "Usings", "RequiredMarks", "TypeAheadRows", "TypeAheadParents", "OnlyTables"]),
        new("Namespaces", "This tab has the context, API, enum, repo, entity, validator, application, faker, DTO and F# namespaces.",
            ["ContextNamespace", "ApiNamespace", "EnumNamespace", "RepoNamespace", "EntityNamespace", "ValidatorNamespace", "ApplicationNamespace", "FakerNamespace", "DtoNamespace", "FSharpNamespace"]),
        new("Tables", "This tab has screens, enum rules, the \"No...\" lists, base entity, DbSet names, ignored columns, key columns, editable child tables, seed tables and ERD tables.",
            ["Screens", "EnumTables", "EnumMaxRows", "EnumNameSuffixes", "HiddenParents", "NoLookupParents", "NoRepositoryTables", "NoApiTables", "NoNavigationTables", "NoCloneTables",
             "BaseEntity", "BaseNameActiveEntity", "DbSetNames", "IgnoredColumns", "KeyColumns", "ModelFileOverrides", "ChildGridTitles", "EditableChildren", "SeedTables", "ErdTables"]),
        new("Validation", "This tab has running the validation attributes in the API, the columns the project says are never negative, the date columns that cannot be in the future, the text columns that get no email, phone, URL, postal code or social security number check, the columns that are email addresses or web addresses whatever their name, the columns that are or are not money, and the postal code tables that fill in the city and state of an address.",
            ["ApiAnnotations", "NonNegativeColumns", "NotFutureDateColumns", "DatePairs", "NoDatePairs", "PlainTextColumns", "EmailColumns", "UrlColumns", "MoneyColumns", "NotMoneyColumns", "PostalCodeTables"]),
        new("Database", "This tab has the provider, server, name, user, access mode, replication, temporal, key-sequence and bulk-update settings.",
            ["DatabaseProvider", "DatabaseServer", "DatabaseName", "DatabaseUser", "MySqlFlavour", "AccessMode", "ReplicationTargets", "TemporalTables", "KeySequenceTables", "KeySequenceTable", "BulkUpdateColumns", "BulkUpdateExpression"]),
        new("API", "This tab has docs, HTTP, fakers, validation, CSV, OData, EF configurations, production profile, telemetry, project docs, folder, port, and DTOs.",
            ["ApiDocs", "ApiHttp", "ApiFakers", "ApiValidation", "ApiCsv", "OData", "ODataTables", "ODataMaxTop", "ODataPageSize", "ODataExpandDepth", "ODataScreens", "EfConfigurations", "ApiProduction", "ApiTelemetry", "ProjectDocs", "ApiFolder", "ApiPort", "Dtos"]),
        new("Table shapes", "This tab has the log tables, the work-queue tables with their retries and claim time, the tables a script archives or purges, the tree, content (post and page), soft-delete and effective-dated tables, and the tenants of a multi-tenant API.",
            ["LogTables", "QueueTables", "TokenTables", "TokenAnonymousSpend", "QueueMaxRetries", "QueueClaimMinutes", "ArchiveTables", "ArchiveBatchSize", "ArchiveRunAt", "TreeTables", "ContentTables", "ContentPublicColumns", "SoftDeleteTables", "EffectiveDatedTables", "DefaultRowTables", "TenantTable", "TenantColumn", "NoTenantTables", "TenantMembership", "TenantHostColumn"]),
        new("Inbound events", "This tab has the inbound event landing tables, the environment variable that holds the shared secret of the senders and the senders that have a secret of their own, the largest body a route accepts, how far a signed time may be from the server's, the inbound tables a person may also edit, the tables a browser may write to and the tables split by month, the stock tables with their ledger and holds, with or without a location, and the line tables that follow their product's order quantity rule.",
            ["InboundTables", "InboundEditTables", "InboundSecret", "InboundSourceSecrets", "InboundMaxBytes", "InboundToleranceSeconds", "InboundClientTables", "InboundClientPerMinute", "InboundClientMaxBytes", "PartitionTables", "PartitionMonthsAhead", "PartitionKeepMonths", "StockTables", "StockLocationTables", "StockHoldMinutes", "StockSweepMinutes", "OrderQuantityTables"]),
        new("Stored files", "This tab has the tables whose rows point at an uploaded file, the folder of the default store, the largest upload and the file types an upload may have, the tables whose rows attach to a row of any of several tables, the child tables that copy columns of their parents, the party tables with their identifiers and the exchange rate tables.",
            ["AssetTables", "AssetStoreFolder", "AssetMaxBytes", "AssetAllowedTypes", "PolymorphicLinks", "SnapshotColumns", "PartyTables", "ManufacturerNumberTables", "RateTables", "PriceListTables", "BankAccountTables", "InstallmentTables", "PaymentTermsTables", "LedgerTables", "RateInverse", "BaseCurrency", "RateDocuments", "TaxLines", "AllowanceCharges", "DocumentTotals"]),
        new("Shipments", "This tab has the shipment tables of orders, the order statuses they set, the tracking pages of the carriers the packing units that hold what a shipment ships and the product catalog: the attribute tables read as facets, the full-text keyword, the comparison of products, the sort and page size of the list and the search suggestions.",
            ["ShipmentTables", "ShipmentOrderStatuses", "CarrierTrackingUrls", "PackingTables", "LotTables", "IdentifierTables", "RelationTables", "ClassificationTables", "UnitTables", "UnitLineTables", "QuoteTables", "RfqTables", "FacetTables", "FacetFullText", "FacetCompare", "FacetListControls", "SuggestTables", "ProductPage", "ProductDocuments"]),
        new("Storefront", "This tab has the home page of the shop: the menu of categories, the manufacturers by letter and the strips of featured and popular products, and the availability sentence of a product.",
            ["StorefrontHome", "FeaturedColumn", "PopularFrom", "HomeStrips", "HomeCarousel", "HighlightedPicks", "PageStrips", "HomeQuickOrder", "AvailabilityBadges", "AvailabilityShowQuantity", "AvailabilityBranchColumn"]),
        new("Guests", "This tab has the pages a visitor who has not signed in uses: tracking an order, asking for access with the credit application, Contact Us, and Request a Quote with its bot check.",
            ["OrderTrackEmail", "OrderTrackNumber", "QuoteRequestTable", "QuoteRequestBotCheck", "QuoteRequestBotSiteKey", "QuoteRequestBotSecret", "QuoteRequestTermsUrl", "QuoteRequestPrivacyUrl", "AccessRequestTables", "CreditApplicationAsset", "BranchTables", "SupportMessageTable"]),
        new("Cart", "This tab has the cart and its line table, the order and order line tables a cart is checked out into, the days an open cart may sit untouched, the saved list tables, carts for visitors who have not signed in, the buyer a signed-in person is and the days a stock hold is kept. It also has the text shown in place of a hidden price, the roles that see prices and the customer group column of the buyers.",
            ["CartTable", "CartItemTable", "CartOrderTable", "CartOrderLineTable", "CartExpiryDays", "SavedListTables", "CartAnonymous", "CartUserBuyerColumn", "CartItemNoteColumn", "CartLineActions", "CartSaveForLater", "CartHoldDays", "CartCommitStatus", "CartReleaseStatus", "CartSweepMinutes", "CartVisitorPerMinute", "HiddenPriceText", "PriceViewRoles", "PriceColumns", "PriceGroupColumn"]),
        new("Quick order", "This tab has the quick order of the cart: the candidates of a held line, custom lines for numbers that match nothing, the quick order page, the Excel template and upload, and the table of other product numbers.",
            ["QuickOrderChoices", "QuickOrderCustomLines", "QuickOrderPage", "QuickOrderExcel", "QuickOrderUploadBytes", "CartNumberTable"]),
        new("Plans", "This tab has the subscription, plan and plan limit tables of a multi-tenant API, the limits it counts, the statuses that may write, whether a subscription is required, and the usage ledger with its limits and monthly roll-up.",
            ["SubscriptionTable", "PlanTable", "PlanLimitTable", "PlanLimits", "SubscriptionActiveStatuses", "SubscriptionRequired", "SubscriptionWebhookSecret", "SubscriptionPlanChoice", "SubscriptionPeriodDays", "UsageTables", "UsageLimits", "UsageRollup", "UsageRollupDays", "UsageRollupHours", "UsageRefuse"]),
        new("Tests", "This tab has the generated test projects: the API integration tests, the Blazor page tests, the Rust crate tests and the Python API tests.",
            ["ApiTests", "ApiTestFramework", "ApiTestContainers", "ApiTestSchema", "BlazorTests", "DesktopTests", "RustTests", "PythonTests"]),
        new("Sign-in", "This tab has the API sign-in, the owned tables and claim names, and the user table the people sign in against.",
            ["ApiAuth", "OwnedTables", "OwnerColumn", "OwnedChildren", "AuthRoleClaim", "AuthOwnerClaim", "AuthAdminRole", "UserTable", "UserNameColumn", "PasswordHashColumn", "UserOwnerColumn", "UserRoleColumn", "UserAdminColumn", "UserRoleWhenTrue", "UserRoleWhenFalse", "ChangeGates", "GuardedColumns", "FlagStamps", "RowApprovals", "ApproverTable"]),
        new("Form helpers", "This tab has the places of rows in a group, the Browse button on web address boxes, the columns no screen shows, the row a drop-down starts on, the columns that are not credentials and the text drop-downs show for a table with no name.",
            ["SortedTables", "NoDeleteTables", "ActiveChoiceTables", "LookupFilters", "UploadUrlColumns", "HiddenColumns", "GlobalVariables", "DefaultChoices", "NotCredentialColumns", "LookupLabels"]),
        new("Auth0", "This tab has who signs people in when ApiAuth or Auth is on: Auth0 (the default) or the API's own sign-in, and the three public values of the Auth0 tenant.",
            ["AuthProvider", "Auth0Domain", "Auth0ClientId", "Auth0Audience", "Auth0DesktopPort"]),
        new("Password reset", "This tab has the forgotten user name and password flow: the token table of the reset codes, the email column of the user table, the queue table the messages are written to, how long a code lasts and how many requests one address may make.",
            ["PasswordResetTable", "PasswordResetEmail", "PasswordResetQueue", "PasswordResetMinutes", "PasswordResetPerMinute"]),
        new("Roles", "This tab has the roles that may read and the roles that may write, for every table and for single tables.",
            ["ReadRoles", "TableReadRoles", "WriteRoles", "TableWriteRoles", "Permissions", "PermissionTables", "FeatureTables", "FeaturePlanTable", "FeatureScreens", "FeatureFields", "FeatureCacheSeconds", "FeatureRefreshSeconds"]),
        new("Dashboard", "This tab has Dashboard, Dashboard Strip, Dashboard Measures and No Dashboard Tables.",
            ["Dashboard", "DashboardStrip", "DashboardMeasures", "NoDashboardTables"]),
        new("WinUI3", "This tab has the view and view-model namespaces and folders, detail-master tables, single-row tables and the directory listing, the yes/no columns and short choice lists that use a toggle switch or radio buttons, and the control that draws a list page's grid.",
            ["ViewNamespace", "ViewModelNamespace", "ViewsFolder", "ViewModelsFolder", "DetailMasterTables", "SingleRowTables", "ListingName", "ListingFolder", "ListingPattern", "ToggleSwitchColumns", "RadioButtonColumns", "WinUI3Grid", "GridGroupBy", "GridExportTables", "GridTotalColumns", "GridFrozenColumns"]),
        new("Web", "This tab has the React and Angular folders, Angular version, toasts, sign-in, the container's API variable, the list protocol and dev port.",
            ["ModelsFolder", "ServicesFolder", "ComponentsFolder", "PagesFolder", "AngularVersion", "Toasts", "Auth", "DockerUpstreamVariable", "ListProtocol", "PageParameter", "PageSizeParameter", "SortParameter", "SearchParameter", "PageBase", "ItemsMember", "TotalMember", "DefaultSorts", "SearchColumns", "DevPort", "WebSpeed"]),
        new("Output", "This tab has Stacks (which front ends and APIs are generated), the screens a required foreign key adds, plan-also, the output folders, and the Rust crate and port.",
            ["Stacks", "RequiredParentScreens", "PlanAlso", "OutputApi", "OutputWinUI3", "OutputReact", "OutputAngular", "OutputBlazor", "OutputUno", "OutputRust", "OutputPython", "OutputApiTests", "OutputBlazorTests", "OutputWinUI3Tests", "OutputUnoTests", "RustCrateName", "RustPort", "OutputSql"]),
        new("Build", "This tab has the build and test commands.",
            ["BuildApi", "BuildWinUI3", "BuildReact", "BuildAngular", "BuildBlazor", "BuildUno", "BuildPython", "BuildRust", "TestApi", "TestWinUI3", "TestReact", "TestAngular", "TestBlazor", "TestUno", "TestPython", "TestRust"]),
    ];

    /// <summary> The title of the tab a key is shown on. </summary>
    public static string TabOf(string key) =>
        All.FirstOrDefault(g => g.Keys.Contains(key, StringComparer.OrdinalIgnoreCase))?.Title ?? General;
}
