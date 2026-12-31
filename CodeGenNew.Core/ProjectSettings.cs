using System.Collections.Concurrent;
using CodeGenNew.Core.Naming;
using CodeGenNew.Core.Api;
using CodeGenNew.Core.Content;
using CodeGenNew.Core.Party;
using CodeGenNew.Core.Price;
using CodeGenNew.Core.Rust;
using CodeGenNew.Core.Tax;
using CodeGenNew.Core.Tenant;
using CodeGenNew.Core.Usage;
using CodeGenNew.Core.Web;
using CodeGenNew.Core.Queue;
using CodeGenNew.Core.Approval;

namespace CodeGenNew.Core;

/// <summary>
/// Per-project generation settings: the namespaces, context name, folders and table lists a generated file needs
/// that belong to the TARGET project rather than to the table being generated. Stored as one
/// <c>&lt;ProjectName&gt;.config</c> file per project (key=value lines, # comments, comma-separated lists) and
/// handed to every template as its second parameter, <c>Project</c>. Values are written into the generated text as
/// literals at generation time -- the compiler never sees this file.
///
/// Resolution order for each value: an explicit value (a command-line override, else the file) wins; otherwise a
/// convention derived from <see cref="ProjectName"/>; otherwise null, which tells the template to use its own
/// built-in literal. <see cref="None"/> (no project chosen) therefore returns null everywhere except the year range,
/// so a template run with no project generates exactly as it did before project settings existed.
/// A list-valued setting is the one exception to "null means template default": once a project IS chosen and does
/// not list one, it is empty rather than the template's built-in list, because those built-in lists name another
/// project's tables.
/// </summary>
public partial class ProjectSettings
{
    public const int DefaultMinYear = 2000;
    public const int DefaultMaxYear = 2100;

    /// <summary> The recognized keys, in the order the settings screen shows them. </summary>
    public static readonly IReadOnlyList<string> Keys =
    [
        "ProjectName", "ViewNamespace", "ViewModelNamespace", "ContextName", "ContextNamespace", "ApiNamespace",
        "EnumNamespace", "RepoNamespace", "EntityNamespace", "MinYear", "MaxYear", "ViewsFolder", "ViewModelsFolder", "CurrencyCode", "MaxGridColumns",
        "Usings", "DetailMasterTables", "EnumTables", "ToggleSwitchColumns", "RadioButtonColumns", "EnumMaxRows", "EnumNameSuffixes", "HiddenParents", "ModelFileOverrides", "ChildGridTitles", "EditableChildren", "MaxChildGrids", "MenuTable", "MenuPortalType", "SeedTables", "BaseEntity", "BaseNameActiveEntity", "NoLookupParents", "TypeAheadRows", "TypeAheadParents", "NoRepositoryTables", "NoApiTables", "NoNavigationTables", "NamingStyle", "Acronyms", "Screens", "RequiredParentScreens", "NoCloneTables", "ApiAnnotations", "NonNegativeColumns", "NotFutureDateColumns", "DatePairs", "NoDatePairs", "PlainTextColumns", "EmailColumns", "UrlColumns", "MoneyColumns", "NotMoneyColumns", "PostalCodeTables", "ValidatorNamespace", "ApplicationNamespace", "FakerNamespace", "ErdTables", "OnlyTables", "ApiDocs", "ApiHttp", "ApiFakers", "ProjectDocs", "ApiValidation", "ApiCsv", "WebSpeed", "OData", "ODataTables", "ODataMaxTop", "ODataPageSize", "ODataExpandDepth", "ODataScreens", "EfConfigurations", "ApiProduction", "ApiTelemetry", "ApiTests", "ApiTestContainers", "ApiTestSchema", "ApiTestFramework", "BlazorTests", "DesktopTests", "ApiAuth", "OwnedTables", "OwnerColumn", "OwnedChildren", "RequiredMarks","AuthRoleClaim", "AuthOwnerClaim", "AuthAdminRole", "AuthProvider", "Auth0Domain", "Auth0ClientId", "Auth0Audience", "Auth0DesktopPort", "UserTable", "UserNameColumn", "PasswordHashColumn", "UserOwnerColumn", "UserRoleColumn", "UserAdminColumn", "UserRoleWhenTrue", "UserRoleWhenFalse", "ChangeGates", "GuardedColumns", "FlagStamps", "RowApprovals", "ApproverTable", "LogTables", "QueueTables", "InboundTables", "InboundSecret", "InboundSourceSecrets", "InboundEditTables", "InboundMaxBytes", "InboundToleranceSeconds", "InboundClientTables", "InboundClientPerMinute", "InboundClientMaxBytes", "PartitionTables", "PartitionMonthsAhead", "PartitionKeepMonths", "TokenTables", "TokenAnonymousSpend", "UsageTables", "UsageLimits", "UsageRollup", "UsageRollupDays", "UsageRollupHours", "UsageRefuse", "QueueMaxRetries", "QueueClaimMinutes", "ArchiveTables", "ArchiveBatchSize", "ArchiveRunAt", "TreeTables", "ContentTables", "ContentPublicColumns", "AssetTables", "AssetStoreFolder", "AssetMaxBytes", "AssetAllowedTypes", "PolymorphicLinks", "DefaultRowTables", "SortedTables", "LookupFilters", "UploadUrlColumns", "HiddenColumns", "GlobalVariables", "DefaultChoices", "NotCredentialColumns", "LookupLabels", "PartyTables", "ManufacturerNumberTables", "OrderQuantityTables", "CartTable", "CartItemTable", "CartOrderTable", "CartOrderLineTable", "CartExpiryDays", "SavedListTables", "CartAnonymous", "CartUserBuyerColumn", "CartHoldDays", "CartCommitStatus", "CartReleaseStatus", "CartSweepMinutes", "CartVisitorPerMinute", "QuickOrderChoices", "QuickOrderCustomLines", "QuickOrderPage", "QuickOrderExcel", "QuickOrderUploadBytes", "CartItemNoteColumn", "CartNumberTable", "CartLineActions", "CartSaveForLater", "RateTables", "PriceListTables", "HiddenPriceText", "PriceViewRoles", "PriceColumns", "PriceGroupColumn", "BankAccountTables", "InstallmentTables", "PaymentTermsTables", "LedgerTables", "StockTables", "StockLocationTables", "ShipmentTables", "PackingTables", "LotTables", "IdentifierTables", "RelationTables", "ClassificationTables", "UnitTables", "UnitLineTables", "QuoteTables", "RfqTables", "ShipmentOrderStatuses", "CarrierTrackingUrls", "StockHoldMinutes", "StockSweepMinutes", "FacetTables", "FacetFullText", "FacetCompare", "FacetListControls", "AvailabilityBadges", "AvailabilityShowQuantity", "AvailabilityBranchColumn", "ProductPage", "ProductDocuments", "StorefrontHome", "FeaturedColumn", "HomeStrips", "HomeCarousel", "HighlightedPicks", "PageStrips", "HomeQuickOrder", "PopularFrom", "OrderTrackEmail", "OrderTrackNumber", "QuoteRequestTable", "QuoteRequestBotCheck", "QuoteRequestBotSiteKey", "QuoteRequestBotSecret", "QuoteRequestTermsUrl", "QuoteRequestPrivacyUrl", "AccessRequestTables", "CreditApplicationAsset", "PasswordResetTable", "PasswordResetEmail", "PasswordResetQueue", "PasswordResetMinutes", "PasswordResetPerMinute", "BranchTables", "SupportMessageTable", "SuggestTables", "RateInverse", "BaseCurrency", "RateDocuments", "TaxLines", "AllowanceCharges", "DocumentTotals", "SnapshotColumns", "SoftDeleteTables", "NoDeleteTables", "ActiveChoiceTables", "EffectiveDatedTables", "TenantTable", "TenantColumn", "NoTenantTables", "TenantMembership", "TenantHostColumn", "SubscriptionTable", "PlanTable", "PlanLimitTable", "PlanLimits", "SubscriptionActiveStatuses", "SubscriptionRequired", "SubscriptionWebhookSecret", "SubscriptionPlanChoice", "SubscriptionPeriodDays", "WriteRoles", "TableWriteRoles", "Permissions", "PermissionTables", "FeatureTables", "FeaturePlanTable", "FeatureScreens", "FeatureFields", "FeatureCacheSeconds", "FeatureRefreshSeconds", "ReadRoles", "TableReadRoles", "Dtos", "Dashboard", "DashboardStrip", "DashboardMeasures", "NoDashboardTables", "AccessMode", "DtoNamespace", "FSharpNamespace", "ReplicationTargets", "TemporalTables", "KeySequenceTables", "KeySequenceTable", "BulkUpdateColumns", "BulkUpdateExpression", "ApiFolder", "ModelsFolder", "ServicesFolder", "ComponentsFolder", "PagesFolder", "DbSetNames", "AngularVersion", "Toasts", "Auth", "DockerUpstreamVariable", "ListProtocol", "PageParameter", "PageSizeParameter", "SortParameter", "SearchParameter", "PageBase", "ItemsMember", "TotalMember", "DefaultSorts", "SearchColumns", "IgnoredColumns", "KeyColumns", "SingleRowTables", "ListingName", "ListingFolder", "ListingPattern", "WinUI3Grid", "GridGroupBy", "GridExportTables", "GridTotalColumns", "GridFrozenColumns",
        "Stacks", "PlanAlso", "OutputApi", "OutputWinUI3", "OutputReact", "OutputAngular", "OutputBlazor", "OutputUno", "OutputRust", "OutputPython", "OutputApiTests", "OutputBlazorTests", "OutputWinUI3Tests", "OutputUnoTests", "RustCrateName", "RustPort", "RustTests", "PythonTests", "OutputSql", "AppNamespace", "DatabaseProvider", "MySqlFlavour", "DatabaseServer", "DatabaseName", "DatabaseUser", "ApiPort", "DevPort", "ProjectTitle",
        "BuildApi", "BuildWinUI3", "BuildReact", "BuildAngular", "BuildBlazor", "BuildUno", "BuildPython", "BuildRust", "TestApi", "TestWinUI3", "TestReact", "TestAngular", "TestBlazor", "TestUno", "TestPython", "TestRust"
    ];

    private readonly Dictionary<string, string> _values;

    private ProjectSettings(Dictionary<string, string> values) => _values = values;

    /// <summary> No project chosen: every value falls back to the template's own literal. </summary>
    public static ProjectSettings None { get; } = new(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));

    /// <summary> The raw explicit values, for the settings screen to show and edit. </summary>
    public IReadOnlyDictionary<string, string> Values => _values;

    public static ProjectSettings FromValues(IEnumerable<KeyValuePair<string, string>> values)
    {
        var dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in values)
        {
            if (!string.IsNullOrWhiteSpace(value))
                dictionary[key.Trim()] = value.Trim();
        }
        return new ProjectSettings(dictionary);
    }

    /// <summary> Parses key=value text; blank lines and lines starting with # are skipped. </summary>
    public static ProjectSettings Parse(string text)
    {
        var pairs = new List<KeyValuePair<string, string>>();
        foreach (string rawLine in text.Split('\n'))
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line[0] == '#')
                continue;
            int equals = line.IndexOf('=');
            if (equals <= 0)
                continue;
            pairs.Add(new(line[..equals], line[(equals + 1)..]));
        }
        return FromValues(pairs);
    }

    public static ProjectSettings Load(string path) => Parse(File.ReadAllText(path));

    public static string FilePathFor(string projectsDirectory, string projectName) =>
        Path.Combine(projectsDirectory, projectName + ".config");

    /// <summary> Names of every project that has a config file in <paramref name="projectsDirectory"/>. </summary>
    public static IReadOnlyList<string> ListProjects(string projectsDirectory) =>
        Directory.Exists(projectsDirectory)
            ? Directory.EnumerateFiles(projectsDirectory, "*.config")
                .Select(Path.GetFileNameWithoutExtension).OfType<string>()
                .Order(StringComparer.OrdinalIgnoreCase).ToList()
            : [];

    /// <summary> Loads the named project's file, or throws <see cref="FileNotFoundException"/> when there is none. </summary>
    public static ProjectSettings LoadNamed(string projectsDirectory, string projectName)
    {
        string path = FilePathFor(projectsDirectory, projectName);
        if (!File.Exists(path))
            throw new FileNotFoundException($"No project settings file '{path}'.", path);
        var loaded = Load(path);
        // The file name is the project's identity, so a file that omits ProjectName still gets one.
        return loaded.ProjectName is null ? loaded.WithOverrides([new("ProjectName", projectName)]) : loaded;
    }

    /// <summary> A copy with <paramref name="overrides"/> taking precedence (command-line flags over the file). </summary>
    public ProjectSettings WithOverrides(IEnumerable<KeyValuePair<string, string>> overrides)
    {
        var merged = new Dictionary<string, string>(_values, StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in overrides)
        {
            if (!string.IsNullOrWhiteSpace(value))
                merged[key.Trim()] = value.Trim();
        }
        return new ProjectSettings(merged);
    }

    /// <summary> The settings a run uses once it has read the server: when the project does not say <c>MySqlFlavour</c> and the server's version text names MariaDB, a copy with <c>MySqlFlavour=MariaDb</c>,
    /// so every template (a one-table template, the essentials) sees what the server is. Not for saving back to the project file. </summary>
    public ProjectSettings ForServer(string? serverVersion) =>
        MariaDbSetting is null && serverVersion?.Contains("MariaDB", StringComparison.OrdinalIgnoreCase) == true
            ? WithOverrides([new("MySqlFlavour", "MariaDb")])
            : this;

    /// <summary> Serializes the explicit values back to file text, with a short header. </summary>
    public string ToFileText()
    {
        var lines = new List<string>
        {
            "# Project settings for CodeGenNew: one project per file, named <ProjectName>.config.",
            "# key=value; # starts a comment; list values are comma-separated. Only ProjectName is required --",
            "# any namespace left out is derived from it (e.g. <ProjectName>.App.Views)."
        };
        foreach (string key in Keys)
        {
            if (_values.TryGetValue(key, out string? value))
                lines.Add($"{key}={value}");
        }
        return string.Join(Environment.NewLine, lines) + Environment.NewLine;
    }

    private string? Explicit(string key) => _values.TryGetValue(key, out string? value) ? value : null;

    /// <summary> Explicit value, else "<ProjectName><suffix>" when a project name is known, else null. </summary>
    private string? Derived(string key, string suffix) =>
        Explicit(key) ?? (ProjectName is { } name ? name + suffix : null);

    /// <summary> True when the project's stacks name the API and no app that shares its entities (WinUI3, Uno, Blazor): all the C# then lives in the one <c>&lt;ProjectName&gt;.Api</c> project, so every derived
    /// namespace is under <c>&lt;ProjectName&gt;.Api</c> (the namespace the API project's essentials and its GlobalUsings.cs use). Otherwise the shared code is <c>&lt;ProjectName&gt;.App.*</c> and the API's classes <c>&lt;ProjectName&gt;.ApiService.Apis</c>. </summary>
    private bool ApiOnly => Stacks is { Length: > 0 } stacks
        && stacks.Any(s => s.EqualsIgnoreCase("Api"))
        && !stacks.Any(s => s.EqualsIgnoreCase("WinUI3") || s.EqualsIgnoreCase("Uno") || s.EqualsIgnoreCase("Blazor"));

    /// <summary> The suffix of a derived namespace of shared code (<c>.Entities</c> -> <c>.Api.Entities</c> for an API-only project, else <c>.App.Entities</c>). </summary>
    private string Root(string folder) => (ApiOnly ? ".Api" : ".App") + folder;
    private string[]? List(string key) =>
        Explicit(key) is not null ? Items(key) : ProjectName is null ? null : [];

    public string? ProjectName => Explicit("ProjectName");

    /// <summary> How a table or column name from the database becomes the generated name: <c>NamingStyle=Pascal</c> turns <c>customer_item</c> into <c>CustomerItem</c>
    /// (the SQL keeps the real names); the default <c>AsIs</c> uses the database's names. Read by the schema reader, so it applies to every template. </summary>
    public NamingStyle Naming => Enum.TryParse<NamingStyle>(Explicit("NamingStyle"), ignoreCase: true, out var style) ? style : NamingStyle.AsIs;

    /// <summary> Words kept upper-case whole when <see cref="Naming"/> is Pascal: <c>Acronyms=PO,UPC,MSRP</c> gives <c>require_customer_po</c> -> <c>RequireCustomerPO</c>
    /// (what a SQL Server database with PascalCase names already says), so the generated names match across databases. Empty when not set. </summary>
    /// <summary> The tables that get a screen, in menu order (<c>Screens=CustomerMonthlySummary,SalesInvoice,Customer</c>). Empty when not set: the generated menu
    /// then lists every table that has an API and a search, alphabetically. </summary>
    public string[] Screens => Items("Screens");

    /// <summary> On unless <c>RequiredParentScreens=false</c>: a table a required foreign key of a screen points at gets a screen too, after the listed ones (<see cref="RequiredParentScreens"/>). </summary>
    public bool RequiredParentScreens => !string.Equals(Explicit("RequiredParentScreens"), "false", StringComparison.OrdinalIgnoreCase);

    /// <summary> Tables that get no Clone button even though they could (<c>NoCloneTables=Customer,SalesInvoice</c>): copying a customer or an invoice is rarely what is wanted. </summary>
    public bool NoClone(string table) => Items("NoCloneTables").Contains(table, StringComparer.OrdinalIgnoreCase);

    private readonly ConcurrentDictionary<string, string[]> _items = new(StringComparer.OrdinalIgnoreCase);

    /// <summary> The comma-separated list a key holds, split once; empty when the key is not set. </summary>
    private string[] Items(string key) => _items.GetOrAdd(key, k => Explicit(k) is { } text ? text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) : []);

    /// <summary> The databases a table's changes are copied to by SP_ReplicationTriggers (<c>ReplicationTargets=server1.Sales,server2.Sales</c>: linked server, then database). Empty when not set. </summary>
    public string[] ReplicationTargets => Items("ReplicationTargets");

    /// <summary> SQL Server tables the database itself versions (SP_TemporalTable, SYSTEM_VERSIONING): <c>TemporalTables=Customer,Item</c>. Empty when not set. </summary>
    public string[] TemporalTables => Items("TemporalTables");

    /// <summary> Tables whose primary key comes from the key-sequence table (SP_KeySequence) instead of an IDENTITY column (<c>KeySequenceTables=Customer,Item</c>): their insert routine asks the
    /// sequence for the next key. Empty when not set (every table keeps its own key rules). </summary>
    public bool UsesKeySequence(string table) => Items("KeySequenceTables").Contains(table, StringComparer.OrdinalIgnoreCase);

    public string[] KeySequenceTables => Items("KeySequenceTables");

    /// <summary> The table the key sequence is kept in (<c>KeySequenceTable=AutoInc</c>, the default). </summary>
    public string KeySequenceTable => Explicit("KeySequenceTable") ?? "AutoInc";

    /// <summary> Columns SP_BulkUpdate rewrites in every table that has one (<c>BulkUpdateColumns=Fnd,Acct</c>); empty when not set. </summary>
    public string[] BulkUpdateColumns => Items("BulkUpdateColumns");

    /// <summary> What each of those columns is set to, <c>{column}</c> standing for the column (<c>BulkUpdateExpression=UPPER({column})</c>, the default). </summary>
    public string BulkUpdateExpression => Explicit("BulkUpdateExpression") ?? "UPPER({column})";

    public string[] Acronyms => Items("Acronyms");

    /// <summary> The namespace of the F# records FS_Entity writes (<c>FSharpNamespace=Shop.Domain</c>; derived from the project name as <c>Name.Domain</c>). </summary>
    public string? FSharpNamespace => Derived("FSharpNamespace", ".Domain");

    public string? ViewNamespace => Derived("ViewNamespace", ".App.Views");
    public string? ViewModelNamespace => Derived("ViewModelNamespace", ".App.ViewModels");
    public string? ContextName => Derived("ContextName", "Context");
    public string? ContextNamespace => Derived("ContextNamespace", Root(".Data"));
    public string? ApiNamespace => Derived("ApiNamespace", ApiOnly ? ".Api.Apis" : ".ApiService.Apis");
    public string? EnumNamespace => Derived("EnumNamespace", Root(".Enums"));
    public string? RepoNamespace => Derived("RepoNamespace", Root(".Repositories"));
    /// <summary> The namespace of the data-transfer classes and mappers (CS_Dto, CS_Mapper, CS_DataContractDto, CS_TypedDataRow, CS_SerializationDtos): <c>DtoNamespace</c>, or <c>Name.App.Dtos</c>. </summary>
    public string? DtoNamespace => Derived("DtoNamespace", Root(".Dtos"));
    /// <summary> The namespace of the FluentValidation validators CS_Validator writes: <c>ValidatorNamespace</c>, or <c>Name.App.Validators</c>. </summary>
    public string? ValidatorNamespace => Derived("ValidatorNamespace", Root(".Validators"));

    /// <summary> The namespace of the commands, queries and handlers CS_CqrsHandlers writes: <c>ApplicationNamespace</c>, or <c>Name.App.Application</c>. </summary>
    public string? ApplicationNamespace => Derived("ApplicationNamespace", Root(".Application"));

    /// <summary> The namespace of the Bogus fakers CS_Faker writes: <c>FakerNamespace</c>, or <c>Name.App.Fakers</c>. </summary>
    public string? FakerNamespace => Derived("FakerNamespace", Root(".Fakers"));

    private bool Flag(string key) => Explicit(key) is { } text && (text.EqualsIgnoreCase("true") || text == "1" || text.EqualsIgnoreCase("yes"));

    /// <summary> <c>ApiDocs=true</c>: the plan also writes <c>openapi.yaml</c> (API_OpenApi) and the API serves it with a Swagger UI page at <c>/docs</c>. </summary>
    public bool ApiDocs => Flag("ApiDocs");

    /// <summary> <c>ApiHttp=true</c>: the plan also writes a <c>.http</c> request file per table (API_Http). </summary>
    public bool ApiHttp => Flag("ApiHttp");

    /// <summary> <c>ApiFakers=true</c>: the plan also writes a Bogus fake-data generator per table (CS_Faker), and the generated project references Bogus. </summary>
    public bool ApiFakers => Flag("ApiFakers");

    /// <summary> <c>ProjectDocs=true</c>: the plan also writes a data dictionary page per table and the ER diagram (MD_DataDictionary, MD_Erd). </summary>
    public bool ProjectDocs => Flag("ProjectDocs");

    /// <summary> <c>ApiProduction=true</c>: the API project also gets a production profile (ProductionProfile.cs, a Dockerfile) that uses only what ships in ASP.NET Core: Problem Details, health checks, rate limiting, response compression, security headers. </summary>
    public bool ApiProduction => Flag("ApiProduction");

    /// <summary> <c>ApiTelemetry=true</c>: the API project also gets OpenTelemetry traces, metrics and logs (Telemetry.cs) and references the OpenTelemetry packages; they are exported over OTLP when <c>OTEL_EXPORTER_OTLP_ENDPOINT</c> is set. </summary>
    public bool ApiTelemetry => Flag("ApiTelemetry");

    /// <summary> <c>ApiTests=true</c>: the plan also writes an integration test class per table (API_Test) and the test project around them (the Tests essentials group), in <see cref="OutputFolderOf"/> <c>apitests</c>. </summary>
    public bool ApiTests => Flag("ApiTests");

    /// <summary> <c>ApiTestFramework=xUnit</c>: the API project's tests (API_ and CS_ test templates) are xUnit v3 tests instead of MSTest tests (<see cref="XunitTestCode"/>). </summary>
    public bool UsesXunit => Explicit("ApiTestFramework")?.Trim().EqualsIgnoreCase(XunitTestCode.SettingValue) == true;

    /// <summary> <c>ApiTestContainers=true</c>: with <c>ApiTests</c> and a PostgreSQL, MySQL or SQL Server database, the test project starts a throwaway container of that database (Testcontainers; Docker must run) when <c>&lt;PROJECT&gt;_TEST_CONNECTION</c> is not set,
    /// applies the <see cref="ApiTestSchema"/> scripts to it and points the API at it. SQLite already tests over a copy of its file, so the setting does nothing there. </summary>
    public bool ApiTestContainers => Flag("ApiTestContainers");

    /// <summary> <c>ApiTestSchema=sql/Create.sql,sql/functions</c>: the scripts a test container is filled from, relative to the API project's folder, applied in the order listed; a folder means every <c>.sql</c> file in it by name. </summary>
    public string[] ApiTestSchema => Items("ApiTestSchema");

    /// <summary> <c>BlazorTests=true</c>: the plan also writes a bUnit test class per table (BLZ_Test) and the test project around them (the Blazor Tests essentials group), in <see cref="OutputFolderOf"/> <c>blazortests</c>. </summary>
    public bool BlazorTests => Flag("BlazorTests");

    /// <summary> <c>DesktopTests=true</c>: the plan also writes a view-model test class per WinUI3 and Uno dialog (WinUI3_Test, UNO_Test) and the test project around them (the Tests essentials group of each stack), in <see cref="OutputFolderOf"/> <c>winui3tests</c> and <c>unotests</c>. </summary>
    public bool DesktopTests => Flag("DesktopTests");

    /// <summary> <c>RustTests=true</c>: the plan also writes the integration tests of the crate in <c>tests/api</c> (RS_Test, RS_TestBodies, RS_TestJunction, and with a dashboard, ApiCsv or a gate or guard rule RS_TestDashboard, RS_TestCsv and RS_TestGates) and the helper they share (the Rust Tests essentials group); <c>cargo test</c> runs them. </summary>
    public bool RustTests => Flag("RustTests");

    /// <summary> <c>PythonTests=true</c>: the plan also writes the pytest tests of the Python API in <c>tests</c> (PY_TestApprovals, for a project with RowApprovals) and their fixtures, and the Python requirements list pytest and httpx. </summary>
    public bool PythonTests => Flag("PythonTests");

    /// <summary> <c>ApiValidation=true</c>: the plan also writes a FluentValidation validator per table (CS_Validator), and the create and update endpoints run them (a 400 with the messages). </summary>
    public bool ApiValidation => Flag("ApiValidation");

    /// <summary> <c>ApiAnnotations=true</c>: the plan also writes the DataAnnotations attributes per table (CS_Validation, as a separate metadata class), and the create and update handlers run them with <c>Validator.TryValidateObject</c> (a 400 with the messages). It works with or without <c>ApiValidation</c>. </summary>
    public bool ApiAnnotations => Flag("ApiAnnotations");

    /// <summary> <c>ApiCsv=true</c>: the plan also writes CSV export and import endpoints (API_Csv), and Program.cs maps them. </summary>
    public bool ApiCsv => Flag("ApiCsv");

    public const int DefaultODataMaxTop = 100;
    public const int DefaultODataPageSize = 25;
    public const int DefaultODataExpandDepth = 2;

    /// <summary> <c>OData=true</c>: the API also serves the tables <see cref="ODataPlan"/> selects as OData v4 (<c>/odata/&lt;set&gt;</c>, Microsoft.AspNetCore.OData), next to the REST routes, which stay. </summary>
    public bool OData => Flag("OData");

    /// <summary> <c>ODataTables=Customer,Product</c>: the tables served as OData; blank or <c>*</c>: every table that has a CRUD API and passes the refusals of <see cref="ODataPlan"/>. </summary>
    public string[] ODataTables => Items("ODataTables");

    /// <summary> The most rows one OData request may ask for with <c>$top</c> (<c>ODataMaxTop</c>, default 100). </summary>
    public int ODataMaxTop => PositiveInt("ODataMaxTop", DefaultODataMaxTop);

    /// <summary> The rows of one OData page; a longer answer carries <c>@odata.nextLink</c> (<c>ODataPageSize</c>, default 25, never above <see cref="ODataMaxTop"/>). </summary>
    public int ODataPageSize => Math.Min(PositiveInt("ODataPageSize", DefaultODataPageSize), ODataMaxTop);

    /// <summary> How many levels deep <c>$expand</c> may go (<c>ODataExpandDepth</c>, default 2). </summary>
    public int ODataExpandDepth => PositiveInt("ODataExpandDepth", DefaultODataExpandDepth);

    /// <summary> <c>ODataScreens=Replace</c>: the OData screen of a served table takes the place of its REST screen (same route, menu text and place) instead of being a second entry after the REST ones (<c>Add</c>, the default). </summary>
    public bool ODataReplacesScreens => string.Equals(Explicit("ODataScreens"), "Replace", StringComparison.OrdinalIgnoreCase);

    private int PositiveInt(string key, int fallback) => int.TryParse(Explicit(key), out int value) && value > 0 ? value : fallback;

    /// <summary> <c>Dtos=true</c>: a table's CRUD API takes an input type (only the columns a caller may set) and answers an output type (the transfer class, no navigation); see <see cref="DtoShape"/>. </summary>
    public bool Dtos => Flag("Dtos");

    /// <summary> <c>EfConfigurations=true</c>: the plan also writes an <c>IEntityTypeConfiguration</c> per table (CS_EfConfiguration), and the context applies them with <c>ApplyConfigurationsFromAssembly</c>. </summary>
    public bool EfConfigurations => Flag("EfConfigurations");

    /// <summary> <c>Dashboard</c>, on unless the project says <c>Dashboard=false</c>: the plan also writes the dashboard (its queries, endpoint, page and a menu entry per front end, and a Markdown page and SQL script that list the widgets). </summary>
    public bool Dashboard => Explicit("Dashboard") is not { } text || Flag("Dashboard");

    /// <summary> <c>DashboardStrip=true</c>: each screen of a table shows that table's two or three cards above its grid. Needs <see cref="Dashboard"/>. </summary>
    public bool DashboardStrip => Dashboard && Flag("DashboardStrip");

    /// <summary> <c>DashboardMeasures=SalesInvoice.TotalAmount:sum,SalesInvoice.TotalAmount:sum:InvoiceDate:month</c>: widgets the project names, which are always shown and replace the automatic widget of the same kind for that table. </summary>
    public string[] DashboardMeasures => Items("DashboardMeasures");

    /// <summary> <c>NoDashboardTables=AuditLog</c>: tables the dashboard leaves out. </summary>
    public string[] NoDashboardTables => Items("NoDashboardTables");

    /// <summary> <c>AccessMode=Routines</c> or <c>Ef</c>: how search, sort, paging, clone and the junction editors reach the database. Null when the project does not say; <see cref="AccessModes.For"/> decides then. </summary>
    public DbAccessMode? AccessModeSetting => AccessModes.Parse(Explicit("AccessMode"));

    /// <summary> The access mode this project uses over the given database. </summary>
    public DbAccessMode AccessModeFor(SqlDialect dialect) => AccessModes.For(this, dialect);

    /// <summary> The templates the flags above add to a plan, as if <c>PlanAlso</c> named them. </summary>
    public IEnumerable<string> ImpliedPlanTemplates
    {
        get
        {
            if (ApiDocs) yield return "API_OpenApi";
            if (OData) { yield return "API_OData"; yield return "TS_ODataService"; yield return "TS_ODataComponent"; yield return "TS_ODataDetailMasterComponent"; yield return "TSX_ODataApi"; yield return "TSX_ODataPage"; yield return "TSX_ODataDetailMasterPage"; yield return "BLZ_ODataClient"; yield return "BLZ_ODataPage"; yield return "UNO_ODataClient"; yield return "UNO_ODataPage"; }
            if (ApiAuth && (ChangeGates is not null || GuardedColumns is not null || FlagStamps.Length > 0)) { yield return "API_Gates"; yield return "PY_Gates"; yield return "RS_Gates"; yield return "WinUI3_Gates"; }
            if (ApiAuth && RowApprovals.Length > 0) { yield return "API_Approvals"; yield return "SP_ApprovalTable"; yield return "PY_Approvals"; yield return "RS_Approvals"; yield return "TSX_Approvals"; yield return "TS_Approvals"; yield return "BLZ_Approvals"; yield return "UNO_Approvals"; yield return "WinUI3_Approvals"; }
            if (LogTablePlan.Entries(this).Count > 0) yield return "SP_LogIndex";
            if (QueueTables.Length > 0) { yield return "API_Queue"; yield return "PY_Queue"; yield return "RS_Queue"; }
            if (InboundTables.Length > 0) { yield return "API_Inbound"; yield return "PY_Inbound"; yield return "RS_Inbound"; }
            if (ApiAuth && TokenTables.Length > 0) { yield return "API_Token"; yield return "PY_Token"; yield return "RS_Token"; }
            if (ApiAuth && UsageTables.Length > 0) { yield return "API_Usage"; yield return "PY_Usage"; yield return "RS_Usage"; }
            if (Auth && ApiAuth && TokenTables.Length > 0) { yield return "TSX_Tokens"; yield return "TS_Tokens"; yield return "BLZ_Tokens"; yield return "UNO_Tokens"; }
            if (TenantPlan.HasDesktopSignIn(this) && TokenTables.Length > 0) yield return "WinUI3_Tokens";
            if (ApiAuth && ApiTests && TokenTables.Length > 0) yield return "API_TestTokens";
            if (ApiAuth && ApiTests && UsageTables.Length > 0) yield return "API_TestUsage";
            if (ApiTests && CartTable.Length > 0) yield return "API_TestCart";
            if (ApiTests && FacetTables.Length > 0) yield return "API_TestCatalog";
            if (ProductPage && FacetTables.Length > 0) { yield return "TSX_ProductView"; yield return "TS_ProductView"; yield return "BLZ_ProductView"; if (BlazorTests) yield return "BLZ_ProductViewTest"; }
            if (StorefrontHome && FacetTables.Length > 0) { yield return "TSX_StorefrontHome"; yield return "TS_StorefrontHome"; yield return "BLZ_StorefrontHome"; if (BlazorTests) yield return "BLZ_StorefrontHomeTest"; }
            if (StorefrontHome && FacetTables.Length > 0) { yield return "WinUI3_StorefrontHome"; yield return "UNO_StorefrontHome"; }
            if (OrderTrackEmail.Length > 0 && CartTable.Length > 0) { yield return "TSX_OrderTrack"; yield return "TS_OrderTrack"; yield return "BLZ_OrderTrack"; if (BlazorTests) yield return "BLZ_OrderTrackTest"; }
            if (AccessRequestTables.Length > 0 && CartTable.Length > 0) { yield return "TSX_AccessRequest"; yield return "TS_AccessRequest"; yield return "BLZ_AccessRequest"; if (BlazorTests) yield return "BLZ_AccessRequestTest"; }
            if (PasswordResetTable.Length > 0 && ApiAuth) { yield return "API_PasswordReset"; yield return "PY_PasswordReset"; yield return "RS_PasswordReset"; }
            if (PostalCodeTables.Length > 0) yield return "API_PostalCodes";
            if (BranchTables.Length > 0 || SupportMessageTable.Length > 0) { yield return "API_Contact"; yield return "PY_Contact"; yield return "RS_Contact"; yield return "TSX_Contact"; yield return "TS_Contact"; yield return "BLZ_Contact"; if (BlazorTests) yield return "BLZ_ContactTest"; }
            if (PasswordResetTable.Length > 0 && ApiAuth && Auth) { yield return "TSX_PasswordReset"; yield return "TS_PasswordReset"; yield return "BLZ_PasswordReset"; if (BlazorTests) yield return "BLZ_PasswordResetTest"; }
            if (QuoteRequestTable.Length > 0 && ProductPage && Quoting.QuoteIntakePlan.Names(this)) { yield return "API_QuoteIntake"; yield return "PY_QuoteIntake"; yield return "RS_QuoteIntake"; }
            if (QuoteRequestTable.Length > 0 && ProductPage) { yield return "WinUI3_QuoteRequest"; yield return "UNO_QuoteRequest"; }
            if (QuoteRequestTable.Length > 0 && ProductPage) { yield return "TSX_QuoteRequest"; yield return "TS_QuoteRequest"; yield return "BLZ_QuoteRequest"; if (BlazorTests) yield return "BLZ_QuoteRequestTest"; }
            if (ApiTests && ShipmentTables.Length > 0) yield return "API_TestShipment";
            if (ApiAuth && ApiTests && ContentPlan.ApprovalTables(this).Count > 0) yield return "API_TestContentApprovals";
            if (ApiTests && InboundTables.Length > 0) yield return "API_TestInbound";
            if (Auth && ApiAuth && UsageTables.Length > 0 && TenantPlan.IsEnabled(this)) { yield return "TSX_Usage"; yield return "TS_Usage"; yield return "BLZ_Usage"; yield return "UNO_Usage"; }
            if (TenantPlan.HasDesktopTenants(this) && UsageTables.Length > 0) yield return "WinUI3_Usage";
            if (ArchiveTables.Length > 0) yield return "SP_ArchiveJob";
            if (PartitionTables.Length > 0) yield return "SP_PartitionJob";
            if (RowShapePlan.Any(this)) yield return "API_RowShapes";
            if (CartTable.Length > 0) { yield return "API_Cart"; yield return "PY_Cart"; yield return "RS_Cart"; yield return "TSX_Cart"; yield return "TS_Cart"; yield return "BLZ_Cart"; if (BlazorTests) yield return "BLZ_CartTest"; yield return "WinUI3_Cart"; yield return "UNO_Cart"; }
            if (PolymorphicLinks.Length > 0) { yield return "PY_Links"; yield return "RS_Links"; }
            if (AssetTables.Length > 0) { yield return "PY_Assets"; yield return "RS_Assets"; if (PythonTests) yield return "PY_TestAssets"; if (RustTests) yield return "RS_TestAssets"; }
            if (ContentTables.Length > 0) yield return "WinUI3_Content";
            if (AssetTables.Length > 0) yield return "WinUI3_Assets";
            if (ApiAuth && TenantTable is not null) { yield return "API_Tenants"; yield return "PY_Tenants"; yield return "RS_Tenants"; }
            if (ApiAuth && TenantTable is not null && SubscriptionTable is not null) yield return "PY_Subscriptions";
            if (ApiAuth && TenantTable is not null && SubscriptionTable is not null) yield return "RS_Subscriptions";
            if (ApiAuth && ApiTests && TenantTable is not null) yield return "API_TestTenants";
            if (TenantTable is not null) yield return "SP_TenantIndex";
            if (ApiAuth && SubscriptionTable is not null && TenantTable is not null) yield return "API_Subscriptions";
            if (FeatureFlagTables.IsConfigured(this)) yield return "API_Features";
            if (FeatureFlagTables.IsConfigured(this)) yield return "PY_Features";
            if (FeatureFlagTables.IsConfigured(this)) yield return "RS_Features";
            if (RustTests && FeatureFlagTables.IsConfigured(this)) yield return "RS_TestFeatures";
            if (Auth && FeatureFlagTables.IsConfigured(this)) yield return "TSX_Features";
            if (Auth && FeatureFlagTables.IsConfigured(this)) yield return "TS_Features";
            if (Auth && FeatureFlagTables.IsConfigured(this)) yield return "UNO_Features";
            if (TenantPlan.HasDesktopSignIn(this) && FeatureFlagTables.IsConfigured(this)) yield return "WinUI3_Features";
            if (Auth && FeatureFlagTables.IsConfigured(this)) { yield return "BLZ_Features"; if (BlazorTests) yield return "BLZ_FeaturesTest"; }
            if (ApiAuth && ApiTests && FeatureFlagTables.IsConfigured(this)) yield return "API_TestFeatures";
            if (ApiAuth && ApiTests && SubscriptionTable is not null && TenantTable is not null) yield return "API_TestSubscriptions";
            if (Auth && ApiAuth && SubscriptionTable is not null && TenantTable is not null) { yield return "TSX_Subscription"; yield return "TS_Subscription"; yield return "BLZ_Subscription"; if (BlazorTests) yield return "BLZ_SubscriptionTest"; yield return "UNO_Subscription"; }
            if (TenantPlan.HasDesktopTenants(this) && SubscriptionTable is not null) yield return "WinUI3_Subscription";
            if (TenantPlan.HasDesktopSignIn(this)) yield return "WinUI3_Auth";
            if (TenantPlan.HasDesktopSwitcher(this)) yield return "WinUI3_Members";
            if (Auth && ApiAuth && UserTable is not null) { yield return "TSX_People"; yield return "TS_People"; yield return "BLZ_People"; if (BlazorTests) yield return "BLZ_PeopleTest"; yield return "UNO_People"; }
            if (ApiAuth && UserTable is not null) { yield return "API_UserDirectory"; yield return "PY_UserDirectory"; yield return "RS_UserDirectory"; }
            if (ApiHttp) yield return "API_Http";
            if (ApiFakers) yield return "CS_Faker";
            if (TemporalTables.Length > 0) yield return "SP_TemporalTable";
            if (ApiTests) { yield return "API_Test"; yield return "API_JunctionTest"; }
            if (ApiTests && ApiTestContainers && ApiTestSchema.Length == 0 && DatabaseDialect != SqlDialect.Sqlite) yield return "SP_CreateSchema";
            if (BlazorTests) { yield return "BLZ_TestApprovals"; yield return "BLZ_Test"; yield return "BLZ_JunctionTest"; yield return "BLZ_TestMenu"; }
            if (DesktopTests) { yield return "WinUI3_Test"; yield return "UNO_Test"; yield return "WinUI3_TestApprovals"; yield return "UNO_TestApprovals"; }
            if (DesktopTests && TenantPlan.HasDesktopTenants(this) && SubscriptionTable is not null) yield return "WinUI3_TestSubscriptions";
            if (RustTests)
            {
                yield return "RS_Test";
                yield return "RS_TestBodies";
                yield return "RS_TestJunction";
                if (Dashboard) yield return "RS_TestDashboard";
                if (ApiCsv) yield return "RS_TestCsv";
                if (ApiAuth && (ChangeGates is not null || GuardedColumns is not null)) yield return "RS_TestGates";
                if (ApiAuth && RowApprovals.Length > 0) yield return "RS_TestApprovals";
                if (QueueTables.Length > 0) yield return "RS_TestQueue";
                if (PartyTables.Length > 0) yield return "RS_TestParties";
                if (ManufacturerNumberTables.Length > 0) yield return "RS_TestManufacturerNumbers";
                if (OrderQuantityTables.Length > 0) yield return "RS_TestOrderQuantity";
                if (RateTables.Length > 0) yield return "RS_TestRates";
                if (LedgerTables.Length > 0) yield return "RS_TestLedger";
                if (HasStockTables) yield return "RS_TestStock";
                if (ShipmentTables.Length > 0) yield return "RS_TestShipment";
                if (CartTable.Length > 0) yield return "RS_TestCart";
                if (FacetTables.Length > 0) yield return "RS_TestCatalog";
                if (TaxLines.Length > 0) yield return "RS_TestTax";
                if (AllowanceCharges.Length > 0) yield return "RS_TestAllowance";
                if (DocumentTotals.Length > 0) yield return "RS_TestTotals";
                if (InboundTables.Length > 0) yield return "RS_TestInbound";
                if (ApiAuth && TokenTables.Length > 0) yield return "RS_TestTokens";
                if (ApiAuth && TenantTable is not null) yield return "RS_TestTenants";
                if (ApiAuth && TenantTable is not null && SubscriptionTable is not null) yield return "RS_TestSubscriptions";
                if (ApiAuth && TenantTable is not null && UsageTables.Length > 0) yield return "RS_TestUsage";
            }
            if (PythonTests && ApiAuth && RowApprovals.Length > 0) yield return "PY_TestApprovals";
            if (PythonTests && QueueTables.Length > 0) yield return "PY_TestQueue";
            if (PythonTests && PartyTables.Length > 0) yield return "PY_TestParties";
            if (PythonTests && ManufacturerNumberTables.Length > 0) yield return "PY_TestManufacturerNumbers";
            if (PythonTests && OrderQuantityTables.Length > 0) yield return "PY_TestOrderQuantity";
            if (PythonTests && RateTables.Length > 0) yield return "PY_TestRates";
            if (PythonTests && LedgerTables.Length > 0) yield return "PY_TestLedger";
            if (PythonTests && HasStockTables) yield return "PY_TestStock";
            if (PythonTests && ShipmentTables.Length > 0) yield return "PY_TestShipment";
            if (PythonTests && CartTable.Length > 0) yield return "PY_TestCart";
            if (PythonTests && FacetTables.Length > 0) yield return "PY_TestCatalog";
            if (PythonTests && TaxLines.Length > 0) yield return "PY_TestTax";
            if (PythonTests && AllowanceCharges.Length > 0) yield return "PY_TestAllowance";
            if (PythonTests && DocumentTotals.Length > 0) yield return "PY_TestTotals";
            if (PythonTests && InboundTables.Length > 0) yield return "PY_TestInbound";
            if (PythonTests && ApiAuth && TokenTables.Length > 0) yield return "PY_TestTokens";
            if (PythonTests && ApiAuth && TenantTable is not null) yield return "PY_TestTenants";
            if (PythonTests && ApiAuth && TenantTable is not null && SubscriptionTable is not null) yield return "PY_TestSubscriptions";
            if (PythonTests && ApiAuth && TenantTable is not null && UsageTables.Length > 0) yield return "PY_TestUsage";
            if (PythonTests && FeatureFlagTables.IsConfigured(this)) yield return "PY_TestFeatures";
            if (ProjectDocs) { yield return "MD_DataDictionary"; yield return "MD_Erd"; }
            if (ApiAnnotations) yield return "CS_Validation";
            if (ApiValidation) { yield return "CS_Validator"; yield return "RS_Validate"; yield return "PY_Validate"; }
            if (ApiCsv) { yield return "API_Csv"; yield return "PY_Csv"; yield return "RS_Csv"; }
            if (Dtos) { yield return "CS_Dto"; yield return "CS_DtoInput"; yield return "CS_Mapper"; }
            if (ApiTests && Dtos) yield return "CS_RoundTripTest";
            if (SeedTables.Length > 0) { yield return "CS_Seed"; yield return "CS_SeedData"; }
            if (EfConfigurations) yield return "CS_EfConfiguration";
            if (Dashboard)
            {
                foreach (string name in new[] { "CS_Dashboard", "API_Dashboard", "TSX_Dashboard", "TS_Dashboard", "WinUI3_DashboardPage", "BLZ_Dashboard", "UNO_Dashboard", "RS_Dashboard", "PY_Dashboard", "SP_Dashboard", "MD_Dashboard" })
                    yield return name;
            }
        }
    }

    /// <summary> The child tables whose rows are edited inside their parent's form and saved with it in one request (<c>EditableChildren=DepartmentTeam</c>); see <see cref="EditableChild"/>. Empty: every child grid is read-only. </summary>
    public string[] EditableChildren => Items("EditableChildren");

    /// <summary> The most child grids a parent's page shows (<c>MaxChildGrids=8</c>). A parent with more keeps the editable children, the ones <c>ChildGridTitles</c> names, its parts (lines, items, details) and, up to the limit,
    /// the ones whose name starts with its own (<c>Location</c> keeps <c>LocationContact</c>); the rest get no grid. Blank: no limit. </summary>
    public int? MaxChildGrids => int.TryParse(Explicit("MaxChildGrids"), out int max) && max >= 0 ? max : null;

    /// <summary> The table the React shell draws its menu from (<c>MenuTable=Menus</c>): rows of MenuId, Parent_MenuId, MenuCaption, Route, IsActive and SortOrder, read when the app runs. Empty: every screen, in one list. </summary>
    public string MenuTable => Explicit("MenuTable") ?? "";

    /// <summary> One menu table for more than one portal (<c>MenuPortalType=Admin</c>): the menu shows only the rows whose <c>PortalTypeId</c> is the PortalType row of this name. Empty: every row. </summary>
    public string MenuPortalType => Explicit("MenuPortalType") ?? "";

    /// <summary> The tables whose current rows are written as seed data (<c>SeedTables=Region,Currency</c>, a parent before its children): <c>CS_Seed</c> writes a class per table that adds its rows when the table is
    /// empty and <c>CS_SeedData</c> the class that runs them all. Empty: nothing is seeded. </summary>
    public string[] SeedTables => Items("SeedTables");

    /// <summary> The tables the project is generated for (<c>OnlyTables=Customer,Item,SalesInvoice</c>); every other table of the schema is left out of the run, as if it were not in the database. Empty: every table. </summary>
    public string[] OnlyTables => Items("OnlyTables");

    /// <summary> The tables MD_Erd draws (<c>ErdTables=Customer,SalesInvoice</c>); empty: every table. </summary>
    public string[] ErdTables => Items("ErdTables");

    public string? EntityNamespace => Derived("EntityNamespace", Root(".Entities"));

    public int MinYear => int.TryParse(Explicit("MinYear"), out int year) ? year : DefaultMinYear;
    public int MaxYear => int.TryParse(Explicit("MaxYear"), out int year) ? year : DefaultMaxYear;

    /// <summary> The folders the React and Angular templates write into and import from, relative to the front end's source folder (<c>src</c> for React, <c>srcpp</c> for Angular).
    /// The defaults are what both samples use. </summary>
    /// <summary> <c>DbSetNames=Plural</c> names the context's DbSet properties in the plural (<c>Customers</c>); the default is the table's own name (<c>Customer</c>), which is what the samples use. </summary>
    public bool PluralDbSets => string.Equals(Explicit("DbSetNames"), "Plural", StringComparison.OrdinalIgnoreCase);

    /// <summary> The major version of Angular the project runs (<c>AngularVersion=22</c>); null when the project does not say, which keeps the output every Angular version from 18 accepts
    /// (<c>standalone: true</c>, <c>*ngIf</c> / <c>*ngFor</c>, the default change detection spelled <c>Default</c>). The specs and the essentials follow the newest version. </summary>
    public int? AngularVersion => int.TryParse(Explicit("AngularVersion"), out int version) && version > 0 ? version : null;

    /// <summary> <c>Toasts=ngx-toastr</c>: the Angular screens show what the API refuses as toasts from the ngx-toastr package; otherwise the browser's own dialogs. </summary>
    public bool Auth => Flag("Auth");

    /// <summary> <c>WebSpeed=false</c> turns the speed features off (on when not set): the web front end loads each page when its route is first opened and starts loading it when the pointer reaches its menu link,
    /// the page paints its first styles inline, the API compresses its answers, and the container's server caches the build's files (<see cref="Web.WebSpeed"/>). </summary>
    public bool WebSpeed => !(Explicit("WebSpeed") is { } text && (text.EqualsIgnoreCase("false") || text == "0" || text.EqualsIgnoreCase("no")));

    public const string DefaultDockerUpstreamVariable = "API_UPSTREAM";

    /// <summary> The environment variable the front end container's nginx reads the API from (<c>DockerUpstreamVariable=services__shopapi__https__0</c>, the name .NET Aspire service discovery gives); blank is <c>API_UPSTREAM</c>. </summary>
    public string DockerUpstreamVariable => Explicit("DockerUpstreamVariable") is { Length: > 0 } name ? name : DefaultDockerUpstreamVariable;

    /// <summary> True when the project names its own variable: it holds a whole address (<c>https://host:8443</c>) that nginx passes to as it is, not the <c>host:port</c> of the default variable's upstream block. </summary>
    public bool DockerUpstreamIsAddress => !string.Equals(DockerUpstreamVariable, DefaultDockerUpstreamVariable, StringComparison.Ordinal);   // environment variable names are case sensitive on Linux

    /// <summary> The optional essentials groups a setting turns on, as if the group were named on the command line: <c>Auth=true</c> adds the Angular sign-in group. </summary>
    public IEnumerable<string> ImpliedEssentialsGroups
    {
        get
        {
            if (Auth) yield return "Auth";
            if (ApiAuth) yield return "Jwt";
            if (OData) yield return "OData";
        }
    }

    public const string DefaultOwnerColumn = "EmployeeId";
    public const string DefaultRoleClaim = "role";
    public const string DefaultOwnerClaim = "employeeId";
    public const string DefaultAdminRole = "Administrator";

    /// <summary> <c>ApiAuth=true</c>: the API signs people in (JWT bearer, <c>POST /api/auth/login</c>, the Jwt essentials group) and every endpoint but the sign-in needs a token. </summary>
    public bool ApiAuth => Flag("ApiAuth");

    /// <summary> The tables whose rows belong to a person (<c>OwnedTables=TimeSheet,Expense</c>): with <see cref="ApiAuth"/> a caller reads and writes only the rows of the owners the owner scope allows.
    /// An entry may name its own owner column (<c>DonateLeave:DonateFrom_EmployeeId</c>). </summary>
    public string[] OwnedTables => Items("OwnedTables");

    /// <summary> The whole-number column that holds a row's owner in an owned table (<c>OwnerColumn=EmployeeId</c>, the default). </summary>
    public string OwnerColumn => Explicit("OwnerColumn") ?? DefaultOwnerColumn;

    /// <summary> On unless <c>OwnedChildren=false</c>: a table with a NOT NULL foreign key to an owned table belongs to the owner of that parent row. </summary>
    public bool OwnedChildren => !string.Equals(Explicit("OwnedChildren"), "false", StringComparison.OrdinalIgnoreCase);

    /// <summary> On unless <c>RequiredMarks=false</c>: the generated forms put a red * after the caption of every required field (<see cref="RequiredMark"/>). </summary>
    public bool RequiredMarks => !string.Equals(Explicit("RequiredMarks"), "false", StringComparison.OrdinalIgnoreCase);

    /// <summary> The claim that carries the person's role and the one that carries the owner id (their employee id), and the role that sees every row. </summary>
    public string AuthRoleClaim => Explicit("AuthRoleClaim") ?? DefaultRoleClaim;
    public string AuthOwnerClaim => Explicit("AuthOwnerClaim") ?? DefaultOwnerClaim;
    public string AuthAdminRole => Explicit("AuthAdminRole") ?? DefaultAdminRole;

    public const string AuthProviderAuth0 = "Auth0";
    public const string AuthProviderLocal = "Local";

    /// <summary> Who signs people in when <see cref="ApiAuth"/> or <see cref="Auth"/> is on: <c>Auth0</c> (the default; the hosted Universal Login page, the API only checks the token) or <c>Local</c> (the API's own
    /// login route and password check). Any other text is kept as written so a problem can name it. Exactly one is active; it never turns sign-in on. </summary>
    public string AuthProvider => string.IsNullOrWhiteSpace(Explicit("AuthProvider")) ? AuthProviderAuth0
        : Explicit("AuthProvider")!.Trim().EqualsIgnoreCase(AuthProviderLocal) ? AuthProviderLocal
        : Explicit("AuthProvider")!.Trim().EqualsIgnoreCase(AuthProviderAuth0) ? AuthProviderAuth0 : Explicit("AuthProvider")!.Trim();

    /// <summary> Sign-in is generated (<c>ApiAuth</c> or <c>Auth</c>) and the provider is Auth0. </summary>
    public bool UsesAuth0 => (ApiAuth || Auth) && AuthProvider == AuthProviderAuth0;

    /// <summary> The Auth0 tenant domain (<c>dev-abc123.eu.auth0.com</c>, no scheme), the application's client id and the API's audience (identifier). All three are public values. </summary>
    public string Auth0Domain => (Explicit("Auth0Domain") ?? "").Trim().Replace("https://", "", StringComparison.OrdinalIgnoreCase).TrimEnd('/');
    public string Auth0ClientId => (Explicit("Auth0ClientId") ?? "").Trim();
    public string Auth0Audience => (Explicit("Auth0Audience") ?? "").Trim();

    public const int DefaultAuth0DesktopPort = 54321;

    /// <summary> The port of the loopback address a desktop app (WinUI3, Uno) listens on while the person signs in in the browser: <c>http://127.0.0.1:port/callback</c>, which must be in the Auth0 application's Allowed Callback URLs. </summary>
    public int Auth0DesktopPort => int.TryParse(Explicit("Auth0DesktopPort"), out int port) ? port : DefaultAuth0DesktopPort;

    /// <summary> <c>UserTable=Employee</c> (with <c>ApiAuth</c>): the people who sign in are rows of this table, found by <see cref="UserNameColumn"/> and checked against <see cref="PasswordHashColumn"/>;
    /// API_UserDirectory writes the <c>IUserDirectory</c> for it and the <c>set-password</c> command. Null: the single bootstrap administrator. See <see cref="UserTable"/>. </summary>
    public string? UserTable => Explicit("UserTable");

    /// <summary> The text column of the user table that holds the sign-in name (<c>UserNameColumn=Login</c>). </summary>
    public string? UserNameColumn => Explicit("UserNameColumn");

    /// <summary> The text column that holds the password hash (<c>PasswordHashColumn=PasswordHash</c>, at least 90 characters wide). </summary>
    public string? PasswordHashColumn => Explicit("PasswordHashColumn");

    /// <summary> The int column whose value goes into the token as the owner id (<c>UserOwnerColumn=EmployeeId</c>); blank: no owner id. </summary>
    public string? UserOwnerColumn => Explicit("UserOwnerColumn");

    /// <summary> The column that decides the role: a yes/no column (<c>UserRoleColumn=IsManager</c>, the role is <see cref="UserRoleWhenTrue"/> or <see cref="UserRoleWhenFalse"/>) or a text column that holds the role; blank: no role. </summary>
    public string? UserRoleColumn => Explicit("UserRoleColumn");

    /// <summary> Rules that hold a change of a column: <c>SalesInvoice.InvoiceStatusId; to 2,3,4,5,6; when Customer.CustomerStatusId=2; unless Customer.IgnoreBadStatus=1; start 1</c>, several separated by <c>|</c>
    /// (see <see cref="GatePlan"/>). Needs <c>ApiAuth</c>. </summary>
    public string? ChangeGates => Explicit("ChangeGates");

    /// <summary> The tables whose rows each need their own decision (<c>RowApprovals=TimeSheet,Expense</c>): a request, an approval or rejection by someone else, a withdrawal. Needs <c>ApiAuth</c> and <c>UserTable</c> (see <see cref="ApprovalPlan"/>). </summary>
    public string[] RowApprovals => Items("RowApprovals");

    /// <summary> Who may approve, kept as rows instead of the user table's role flag (<c>ApproverTable=Approver:EmployeeId,TableName</c>): the table, the column that holds the person (the user table's key) and optionally a text
    /// column naming the <see cref="RowApprovals"/> table the person may decide (blank there = every table). An administrator still may. Blank: the role flag decides. See <see cref="ApprovalPlan"/>. </summary>
    public string? ApproverTable => Explicit("ApproverTable");

    /// <summary> Columns only some people may change: <c>Customer.IgnoreBadStatus; by Employee.IsManager; stampBy IgnoreBadStatusBy; stampOn IgnoreBadStatusOn</c>, several separated by <c>|</c>. Needs <c>ApiAuth</c> and <c>UserTable</c>. </summary>
    public string? GuardedColumns => Explicit("GuardedColumns");

    /// <summary> With <c>ApiAuth</c>: tables whose yes/no columns record who ticked them and when (<c>FlagStamps=CustomerMonthlySummary</c>, or <c>CustomerMonthlySummary.IsReviewed</c> for one flag): <c>IsReviewed</c> stamps
    /// <c>ReviewedOnDate</c> and <c>ReviewedBy</c>, <c>IsApproved</c> its <c>ApprovedOnDate</c> and <c>ApprovedBy</c> (see <see cref="FlagStamps"/>). The API writes the stamp, and the forms show it as text on the Audit tab. </summary>
    public string[] FlagStamps => Items("FlagStamps");

    /// <summary> The roles that may create, change and delete rows of every table (<c>WriteRoles=Administrator,Manager</c>); blank: any signed-in person. Needs <c>ApiAuth</c>; see <see cref="WriteRolePlan"/>. </summary>
    public string[] WriteRoles => Items("WriteRoles");

    /// <summary> The write roles of single tables (<c>TableWriteRoles=Holiday:Administrator;LeaveType:Administrator,Manager</c>), separated by <c>;</c>; a table with an entry uses it instead of <see cref="WriteRoles"/>, and <c>Table:</c> alone lets any signed-in person write it. </summary>
    public string? TableWriteRoles => Explicit("TableWriteRoles");

    /// <summary> The permissions and the roles that hold them (<c>Permissions=edit_billing:Billing,Manager;view_reports:Hr</c>), separated by <c>;</c>. A role list of <c>WriteRoles</c>, <c>TableWriteRoles</c>, <c>ReadRoles</c> or <c>TableReadRoles</c> may name a permission as <c>@edit_billing</c>; see <see cref="PermissionPlan"/>. </summary>
    public string? Permissions => Explicit("Permissions");

    /// <summary> The tables that keep roles and permissions (<c>PermissionTables=Role,Permission,RolePermission,UserRole</c>); see <see cref="PermissionTables"/>. Empty: roles come from the user table and <see cref="Permissions"/> only. </summary>
    public string[] PermissionTables => Items("PermissionTables");

    /// <summary> The tables that keep feature flags (<c>FeatureTables=Feature,FeatureOverride</c>); see <see cref="FeatureFlagTables"/>. Empty: no flags. </summary>
    public string[] FeatureTables => Items("FeatureTables");

    /// <summary> The screens a flag hides (<c>FeatureScreens=Invoice:new-invoice-screen,Report:beta-reports</c>): the table's entry is in the menu only while the flag is on for the signed-in person. Needs <c>FeatureTables</c> and <c>Auth</c>. </summary>
    public string[] FeatureScreens => Items("FeatureScreens");

    /// <summary> The fields a flag hides (<c>FeatureFields=Invoice.Notes:beta-notes</c>): the field is in the edit form of the table only while the flag is on for the signed-in person. Needs <c>FeatureTables</c> and <c>Auth</c>. </summary>
    public string[] FeatureFields => Items("FeatureFields");

    public const int DefaultFeatureCacheSeconds = 0;

    /// <summary> How many seconds the API keeps the flags it read for a tenant and a person (<c>FeatureCacheSeconds</c>, default 0: the tables are read on every call). A change through the feature routes forgets them at once. </summary>
    public int FeatureCacheSeconds => Explicit("FeatureCacheSeconds") is { } text && int.TryParse(text.Trim(), out int seconds) && seconds > 0 ? seconds : DefaultFeatureCacheSeconds;

    public const int DefaultFeatureRefreshSeconds = 0;

    /// <summary> How many seconds a front end waits before it reads the flags again while the person works (<c>FeatureRefreshSeconds</c>, default 0: the flags are read at sign-in and at a switch of tenant only). </summary>
    public int FeatureRefreshSeconds => Explicit("FeatureRefreshSeconds") is { } text && int.TryParse(text.Trim(), out int seconds) && seconds > 0 ? seconds : DefaultFeatureRefreshSeconds;

    /// <summary> The table that says which flags a plan switches on (<c>FeaturePlanTable=PlanFeature</c>): a row per plan and flag. Needs <c>FeatureTables</c> and <c>SubscriptionTable</c>. Null: plans switch nothing. </summary>
    public string? FeaturePlanTable => Explicit("FeaturePlanTable") is { } text && !string.IsNullOrWhiteSpace(text) ? text.Trim() : null;

    /// <summary> The roles that may read the rows of every table (<c>ReadRoles=Administrator,Manager</c>); blank: any signed-in person. Needs <c>ApiAuth</c>; see <see cref="WriteRolePlan"/>. </summary>
    public string[] ReadRoles => Items("ReadRoles");

    /// <summary> The read roles of single tables (<c>TableReadRoles=Salary:Administrator,Hr</c>), separated by <c>;</c>, like <see cref="TableWriteRoles"/>. </summary>
    public string? TableReadRoles => Explicit("TableReadRoles");

    /// <summary> A yes/no column of the user table (<c>UserAdminColumn=IsAdministrator</c>): true makes the person an administrator, the <see cref="AuthAdminRole"/>, whatever <see cref="UserRoleColumn"/> says. </summary>
    public string? UserAdminColumn => Explicit("UserAdminColumn");

    public string UserRoleWhenTrue => Explicit("UserRoleWhenTrue") ?? CodeGenNew.Core.UserTable.DefaultRoleWhenTrue;
    public string UserRoleWhenFalse => Explicit("UserRoleWhenFalse") ?? CodeGenNew.Core.UserTable.DefaultRoleWhenFalse;

    public bool ToastrToasts => string.Equals(Explicit("Toasts"), "ngx-toastr", StringComparison.OrdinalIgnoreCase);

    /// <summary> <c>ListProtocol=Search</c>: the Angular client asks a list the way many existing APIs answer it (<c>GET &lt;route&gt;?pageIndex=0&amp;pageSize=25&amp;sort=name:desc&amp;search=text</c>, one search box,
    /// the page answered as <c>{ data, count }</c>); the default <c>Columns</c> is <c>GET &lt;route&gt;/search?pageNumber&amp;pageSize&amp;&lt;one parameter per searchable column&gt;&amp;sortBy&amp;sortDir</c> answered as
    /// <c>{ items, totalCount, ... }</c> (what API_Search and CrudApi write). </summary>
    public bool ListSearchProtocol => string.Equals(Explicit("ListProtocol"), "Search", StringComparison.OrdinalIgnoreCase);

    /// <summary> The names a Search-protocol list uses in the query string and the answer; each setting changes one name and the defaults are the common ones. </summary>
    public string PageParameter => Explicit("PageParameter") ?? (PageBase == 0 ? "pageIndex" : "pageNumber");
    public string PageSizeParameter => Explicit("PageSizeParameter") ?? "pageSize";
    public string SortParameter => Explicit("SortParameter") ?? "sort";
    public string SearchParameter => Explicit("SearchParameter") ?? "search";
    public string ItemsMember => Explicit("ItemsMember") ?? "data";
    public string TotalMember => Explicit("TotalMember") ?? "count";

    /// <summary> 0 when the first page is page 0 (<c>pageIndex</c>), 1 when it is page 1 (<c>pageNumber</c>); the Search protocol's default is 0. </summary>
    public int PageBase => Explicit("PageBase") == "1" ? 1 : 0;

    /// <summary> The parts of the text a drop-down shows for a table with no name column (<c>LookupLabels=CustomerStorageItem=ProductId+BinLocation</c>: table, an equals sign, then columns joined by a plus:
    /// a key to a parent shows the parent's display column). Null when the table has none, or when the project has a stack that cannot read it (WinUI3, Uno, Python and Rust draw drop-downs another way). </summary>
    public List<string>? LookupLabelParts(string table)
    {
        if (Stacks.Any(s => s.EqualsIgnoreCase("WinUI3") || s.EqualsIgnoreCase("Uno") || s.EqualsIgnoreCase("Python") || s.EqualsIgnoreCase("Rust")))
            return null;
        foreach (string entry in List("LookupLabels") ?? [])
        {
            int equals = entry.IndexOf('=');
            if (equals <= 0 || equals == entry.Length - 1 || !entry[..equals].Trim().EqualsIgnoreCase(table))
                continue;
            return entry[(equals + 1)..].Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();
        }
        return null;
    }

    /// <summary> Web address columns that also have a Browse button (<c>UploadUrlColumns=ProfitCenterCarouselSlide.ImageUrl,StockSlide.ImageUrl</c>, or a column name for every table): React forms upload the chosen file to
    /// <c>POST /api/uploads</c> and put the address of the stored file in the box. The ASP.NET API keeps the file in the asset store (<c>AssetStoreFolder</c>, or the project's own <c>IAssetStore</c>). </summary>
    public string[] UploadUrlColumns => Items("UploadUrlColumns");
    public bool IsUploadUrl(string table, string column) => Lists("UploadUrlColumns", table, column);

    /// <summary> Columns no screen shows or edits (<c>HiddenColumns=RecentlyViewedProduct.SessionKey</c>, or a column name for every table): a visitor's key, a token the program owns. A saved row keeps the value it was read with. </summary>
    public bool IsHiddenColumn(string table, string column) => Lists("HiddenColumns", table, column);

    /// <summary> Values the WinUI3 app knows without asking (<c>GlobalVariables=CustomerId,UserId:CreatedById+SalesRepId:Stamp</c>): see <see cref="Globals.GlobalVariable"/>. </summary>
    public IReadOnlyList<Globals.GlobalVariable> GlobalVariables => Items(Globals.GlobalVariable.Setting).Select(Globals.GlobalVariable.Parse).ToList();

    /// <summary> The name of the row a drop-down starts on in an add form (<c>DefaultChoices=CustomerAddress.CountryId=United States</c>: table, a dot, the key column, an equals sign, the name the lookup shows).
    /// For a column whose database default is a function a form cannot evaluate. Null when the column has none. </summary>
    public string? DefaultChoice(string table, string column)
    {
        foreach (string entry in List("DefaultChoices") ?? [])
        {
            int equals = entry.IndexOf('=');
            if (equals <= 0 || equals == entry.Length - 1 || entry[..equals].Trim() is not { } key || key.Split('.') is not [var t, var c])
                continue;
            if (t.EqualsIgnoreCase(table) && c.EqualsIgnoreCase(column))
                return entry[(equals + 1)..].Trim();
        }
        return null;
    }

    /// <summary> The sort a screen starts with when the person has left none (<c>DefaultSorts=TimeSheet=WhenEntered:desc,Holiday=Name</c>: table, an equals sign, the column and optionally <c>:asc</c> or <c>:desc</c>).
    /// Null when the table has none. </summary>
    public (string Column, bool Descending)? DefaultSort(string table)
    {
        foreach (string pair in List("DefaultSorts") ?? [])
        {
            int equals = pair.IndexOf('=');
            if (equals <= 0 || equals == pair.Length - 1 || !pair[..equals].Trim().EqualsIgnoreCase(table))
                continue;
            string sort = pair[(equals + 1)..].Trim();
            int colon = sort.IndexOf(':');
            string column = (colon < 0 ? sort : sort[..colon]).Trim();
            bool descending = colon >= 0 && sort[(colon + 1)..].Trim().EqualsIgnoreCase("desc");
            return column.Length == 0 ? null : (column, descending);
        }
        return null;
    }

    /// <summary> The columns the one search box of <c>ListProtocol=Search</c> matches, as the project lists them (<c>SearchColumns=TimeSheet=Notes,TimeSheet=Employee.Name</c>: table, an equals sign, then a column of
    /// the table, or a navigation name and a column of its parent). Null when the table has no entry, which leaves the default (<see cref="SearchBox"/>). </summary>
    public List<string>? SearchColumnsOf(string table)
    {
        List<string>? found = null;
        foreach (string pair in List("SearchColumns") ?? [])
        {
            int equals = pair.IndexOf('=');
            if (equals <= 0 || equals == pair.Length - 1 || !pair[..equals].Trim().EqualsIgnoreCase(table))
                continue;
            (found ??= []).Add(pair[(equals + 1)..].Trim());
        }
        return found;
    }

    /// <summary> Version 19 made every component standalone, so <c>standalone: true</c> is redundant from there on. </summary>
    public bool AngularStandaloneFlag => AngularVersion is null or < 19;

    /// <summary> Built-in <c>@if</c> / <c>@for</c> instead of <c>*ngIf</c> / <c>*ngFor</c> (stable from 18, the old directives deprecated from 20). </summary>
    public bool AngularControlFlow => AngularVersion is >= 18;

    /// <summary> The eager strategy is spelled <c>Eager</c> from 22 (<c>Default</c> is deprecated there) and <c>Default</c> before. </summary>
    public string AngularEagerStrategy => AngularVersion is >= 22 ? "Eager" : "Default";

    /// <summary> The specs import the animation providers only when <c>package.json</c> has <c>@angular/animations</c>; with no <c>AngularVersion</c> both follow the newest version. </summary>
    public bool AngularSpecAnimations => AngularVersions.For(AngularVersion ?? AngularVersions.Newest).AnimationsPackage;

    /// <summary> A generated spec file without the animation providers when <see cref="AngularSpecAnimations"/> says they are not needed. </summary>
    public string AdaptAngularSpec(string spec) => AngularSpecAnimations ? spec
        : spec.Replace("import { provideNoopAnimations } from '@angular/platform-browser/animations';\n", "").Replace(", provideNoopAnimations()", "");

    /// <summary> The generated html with the built-in control flow when <see cref="AngularControlFlow"/> says so. </summary>
    public string AdaptAngularHtml(string html) => AngularControlFlow ? CodeGenNew.Core.Web.AngularControlFlow.Convert(html) : html;

    /// <summary> Columns left out of every table (<c>IgnoredColumns=Tags,Place.Location</c>: a column name for every table, or <c>Table.Column</c>): a type CodeGenNew cannot map
    /// (PostGIS geometry, a range of timestamps) is listed here so the rest of the table still generates. A primary key column is never left out. </summary>
    public string[] IgnoredColumns => Items("IgnoredColumns");

    /// <summary> The columns that identify a row of a table the database gives no primary key and no usable unique index (<c>KeyColumns=Customer_Memos=Id,Order_Lines=OrderId+LineNo</c>, a table name
    /// then <c>=</c> and its columns joined with <c>+</c>). The owner answers for their uniqueness; every column must be NOT NULL. A table with a declared key ignores its entry; the setting comes before a unique index and an identity column. </summary>
    public string[] KeyColumns => Items("KeyColumns");

    /// <summary> Tables the application keeps one row of (<c>SingleRowTables=Settings,GeneralLedgerPostingAccount</c>: a company's settings, a posting account): a stack that has a single-record screen
    /// shows the one row as a form, with no list, no Add after the first row and no Delete. A table served as OData keeps its OData pages, which are lists. </summary>
    public string[] SingleRowTables => Items("SingleRowTables");

    public bool IsSingleRow(string table) => SingleRowTables.Contains(table, StringComparer.OrdinalIgnoreCase);

    /// <summary> Insert-only tables the application only reads (<c>LogTables=ErrorLog,UserSession:StartedOn</c>: a table and optionally the column it is ordered by): no write routes, and a list that opens newest first with a date range and no Add, Edit, Clone or Delete. See <see cref="LogTablePlan"/>. </summary>
    public string[] LogTables => Items("LogTables");

    public const int DefaultQueueMaxRetries = 3;
    public const int DefaultQueueClaimMinutes = 15;

    /// <summary> Work-queue tables (<c>QueueTables=JobQueue,Mail:State:Attempts</c>: a table and optionally its status and retry columns, default Status and RetryCount): the API gets claim, complete, fail and retry routes, the rows are not edited by hand and the list shows the counts by status. See <see cref="QueuePlan"/>. </summary>
    public string[] QueueTables => Items("QueueTables");

    /// <summary> Inbound event landing tables (<c>InboundTables=WebhookEvent,ErrorReport:Payload:ExternalId</c>: a table and optionally its body and event id columns, found by name when left out): an insert-only table fed by a sender that is not a person. The API gets a receiving route that is open to anyone and checks a signature instead of a login, and a worker route to list the unprocessed events and mark one processed. See <see cref="InboundPlan"/>. </summary>
    public string[] InboundTables => Items("InboundTables");

    /// <summary> The name of the environment variable (or configuration key) that holds the shared secret the senders of the inbound tables sign their messages with (<c>InboundSecret=INBOUND_WEBHOOK_SECRET</c>). </summary>
    public string InboundSecret => Explicit("InboundSecret") is { } text && !string.IsNullOrWhiteSpace(text) ? text.Trim() : InboundPlan.DefaultSecret;

    /// <summary> The inbound tables whose rows a person may also add, change and delete (<c>InboundEditTables=WebhookEvent</c>): such a table is an ordinary table with the CRUD screens and routes, and keeps the inbound routes. </summary>
    public string[] InboundEditTables => Items("InboundEditTables");

    /// <summary> The senders that sign with a secret of their own (<c>InboundSourceSecrets=stripe:STRIPE_WEBHOOK_SECRET,github:GITHUB_WEBHOOK_SECRET</c>): the source in <c>receive/{source}</c> and the environment variable that holds its secret. </summary>
    public string[] InboundSourceSecrets => Items("InboundSourceSecrets");

    /// <summary> The largest body, in bytes, an inbound route accepts (<c>InboundMaxBytes</c>, default 1048576). </summary>
    public int InboundMaxBytes => PositiveInt("InboundMaxBytes", 1048576);

    /// <summary> How many seconds the signed time of an inbound message may differ from the server's time (<c>InboundToleranceSeconds</c>, default 300): an older message is a replay. </summary>
    public int InboundToleranceSeconds => PositiveInt("InboundToleranceSeconds", 300);

    /// <summary> The inbound tables that also get a write-only route for a browser (<c>InboundClientTables=PageView,SearchQuery</c>): open to anyone, no signature, a small body and a limit of requests a minute for each caller address. See <see cref="InboundPlan"/>. </summary>
    public string[] InboundClientTables => Items("InboundClientTables");

    /// <summary> How many requests a minute one caller address may make to a client route (<c>InboundClientPerMinute</c>, default 30). </summary>
    public int InboundClientPerMinute => PositiveInt("InboundClientPerMinute", 30);

    /// <summary> The largest body, in bytes, a client route accepts (<c>InboundClientMaxBytes</c>, default 4096). </summary>
    public int InboundClientMaxBytes => PositiveInt("InboundClientMaxBytes", 4096);

    /// <summary> Tables a script splits into one partition for each month of their date column (<c>PartitionTables=WebhookEvent,PageView:ViewedOn</c>), with a procedure that adds the coming months and drops the old ones. See <see cref="PartitionPlan"/>. </summary>
    public string[] PartitionTables => Items("PartitionTables");

    /// <summary> How many months ahead the partition procedure keeps ready (<c>PartitionMonthsAhead</c>, default 3). </summary>
    public int PartitionMonthsAhead => PositiveInt("PartitionMonthsAhead", 3);

    /// <summary> How many whole months of partitions the procedure keeps before it drops the oldest (<c>PartitionKeepMonths</c>; 0 or blank keeps every month). </summary>
    public int PartitionKeepMonths => PositiveInt("PartitionKeepMonths", 0);

    /// <summary> Session and token tables (<c>TokenTables=Session:TokenHash:ExpiresOn:UsedOn+RevokedOn:FamilyId</c>: a table and optionally its hash, expiry, ending columns joined with + and family column): no ordinary API or screen, only the routes of <see cref="TokenPlan"/>. </summary>
    public string[] TokenTables => Items("TokenTables");

    /// <summary> The token tables whose <c>spend</c> route needs no sign-in (<c>TokenAnonymousSpend=PasswordReset,EmailCode</c>): a reset or verification code is spent before the person is signed in. Each must be in <see cref="TokenTables"/>. A short code can be guessed, so use it for tokens that are long and random. </summary>
    public string[] TokenAnonymousSpend => Items("TokenAnonymousSpend");

    /// <summary> Usage ledger tables (<c>UsageTables=UsageEvent:Kind:Quantity:OccurredOn</c>: a table and optionally its kind, quantity and occurred-on columns, found by name when left out): append-only events of a tenant, summed per kind and month; no ordinary API or screen, only the routes and the recorder of <see cref="UsagePlan"/>. </summary>
    public string[] UsageTables => Items("UsageTables");

    /// <summary> The plan limits that are counted from the month's usage events (<c>UsageLimits=api_calls,emails</c>): each name is a kind of the usage table and a <c>LimitKey</c> of the plan limit table. </summary>
    public string[] UsageLimits => UsageLimitEntries.Select(e => e.Split(':', StringSplitOptions.TrimEntries)[0]).ToArray();

    /// <summary> The entries of <c>UsageLimits</c> as written: a kind, or <c>kind:UsageTable</c> when the kind belongs to a usage table other than the first one listed (<see cref="UsagePlan.LedgerOfLimit"/>). </summary>
    public string[] UsageLimitEntries => Items("UsageLimits");

    /// <summary> The monthly total table of the usage ledger (<c>UsageRollup=UsageMonthly:UsageMonth:Quantity</c>: a table and optionally its month and quantity columns): the events of whole months older than <see cref="UsageRollupDays"/> are added into it and removed, and the summary reads both. See <see cref="UsagePlan"/>. </summary>
    public string[] UsageRollup => Items("UsageRollup");

    /// <summary> How many days old an event is before it is rolled up into the monthly totals (<c>UsageRollupDays</c>, default 60): events before the first day of the month that contains that day. </summary>
    public int UsageRollupDays => PositiveInt("UsageRollupDays", 60);

    /// <summary> How often, in hours, the generated API rolls the old events up on its own (<c>UsageRollupHours=24</c>; none by default: the owner's scheduler calls the roll-up). The first run is one interval after the start. </summary>
    public int UsageRollupHours => PositiveInt("UsageRollupHours", 0);

    /// <summary> Whether the project asks for the scheduled roll-up of the usage ledger (<c>UsageRollupHours</c> with the sign-in, usage tables and monthly totals), judged from the settings alone; <see cref="UsagePlan.HasSchedule"/> also needs the tables to fit. </summary>
    public bool WantsUsageSchedule => ApiAuth && UsageRollupHours > 0 && UsageTables.Length > 0 && UsageRollup.Length > 0;

    /// <summary> Whether recording usage past the plan limit of a kind is refused (<c>UsageRefuse=true</c>): the event is not written and the record route answers 409. Otherwise the event is always written and the answer says the tenant is over. </summary>
    public bool UsageRefuse => Flag("UsageRefuse");

    /// <summary> How many times a queue row may fail before it stays failed (<c>QueueMaxRetries</c>, default 3). </summary>
    public int QueueMaxRetries => PositiveInt("QueueMaxRetries", DefaultQueueMaxRetries);

    /// <summary> The minutes after which a claim nobody completed is released back to pending (<c>QueueClaimMinutes</c>, default 15). </summary>
    public int QueueClaimMinutes => PositiveInt("QueueClaimMinutes", DefaultQueueClaimMinutes);

    /// <summary> Tables whose old rows a scheduled script moves to <c>&lt;Table&gt;Archive</c> or deletes (<c>ArchiveTables=ErrorLog:90,JobQueue:30:delete</c>: a table, the days to keep and optionally <c>delete</c>). See <see cref="ArchivePlan"/>. </summary>
    public string[] ArchiveTables => Items("ArchiveTables");

    /// <summary> Self-referencing tables (<c>TreeTables=Category:ParentId:4</c>: a table, optionally its parent column and the deepest level): cycles and too deep a level are refused, a row with children is not deleted, and <c>GET tree</c> answers the rows depth first. See <see cref="TreePlan"/>. </summary>
    public string[] TreeTables => Items("TreeTables");

    /// <summary> Posts, pages and articles with a state and a URL slug (<c>ContentTables=Post</c> or <c>Post:Title:Slug:Status:PublishedOn</c>): the server makes the slug, owns the status and answers the published rows without a sign-in. See <see cref="ContentPlan"/>. </summary>
    public string[] ContentTables => Items("ContentTables");

    /// <summary> <c>ContentPublicColumns=Post:Title+Slug+Body+PublishedOn</c>: the columns the public routes of that content table answer (the table, then the columns joined by +); a table not listed answers every column. </summary>
    public string[] ContentPublicColumns => Items("ContentPublicColumns");

    /// <summary> Tables that point at a stored file (<c>AssetTables=Asset</c> or <c>Asset:StorageKey:FileName:MimeType:Size:Url</c>): <c>POST upload</c> writes the file to the store and the row, <c>GET {id}/download</c> streams it, a delete removes both. See <see cref="AssetPlan"/>. </summary>
    public string[] AssetTables => Items("AssetTables");

    /// <summary> Tables whose rows attach to a row of any of several tables (<c>PolymorphicLinks=Attachment:OwnerType:OwnerId:Product|Opportunity|Customer</c>, with <c>:remove</c> to remove the links of a deleted row): the save checks the type and the row, the delete of a listed row is refused or removes its links. </summary>
    public string[] PolymorphicLinks => Items("PolymorphicLinks");

    /// <summary> Tables whose rows have a place in a group (<c>SortedTables=ProductAttributeValue:SortOrder:ProductId</c>: the table, its sort column and the group columns joined by a plus); see <see cref="Api.SortedRowPlan"/>. </summary>
    public string[] SortedTables => Items("SortedTables");

    /// <summary> Drop-downs that list only the rows of the chosen owner (<c>LookupFilters=Payment:SalesOrderId:CustomerId</c>). </summary>
    public string[] LookupFilters => Items("LookupFilters");

    /// <summary> Tables of which one row per group is the default (<c>DefaultRowTables=CustomerAddress:IsDefault:CustomerId+AddressType</c>: the table, its yes/no column, the columns that make a group). Empty when not set. </summary>
    public string[] DefaultRowTables => [.. Items("DefaultRowTables"), .. PartyPlan.ChildTables(this, "names", "contacts")];

    /// <summary> Party tables and the table of their identifiers (<c>PartyTables=Party:PartyIdentifier:Scheme:Value</c>: the party table, its identifier table, the scheme and the value column). Empty when not set. </summary>
    public string[] PartyTables => Items("PartyTables");

    /// <summary> Product tables addressed by manufacturer code and catalog number (<c>ManufacturerNumberTables=ManufacturerProduct:ManufacturerCode:CatalogNumber:ManufacturerProductNumber:NumberValue</c>: the table, the two key columns,
    /// then the table of old and alternate numbers and its column; only the table is needed when the columns have the usual names). Empty when not set. </summary>
    public string[] ManufacturerNumberTables => Items("ManufacturerNumberTables");

    /// <summary> Line tables whose quantity follows the order rule of their product (<c>OrderQuantityTables=SalesOrderLine:Quantity:ItemId:MinimumOrderQuantity:OrderMultiple</c>: the line table, its quantity and
    /// product columns, then the minimum and multiple columns of the product; only the table is needed when the columns have the usual names). Empty when not set. </summary>
    public string[] OrderQuantityTables => Items("OrderQuantityTables");

    /// <summary> The cart table (<c>CartTable=Cart</c>): with it the API has the cart routes (add and remove, quick order, checkout, expiry) and every front end has a cart page. Empty when not set. </summary>
    public string CartTable => Explicit("CartTable")?.Trim() ?? "";

    /// <summary> The cart's line table; the cart table's name with <c>Item</c> when not set. </summary>
    public string CartItemTable => Explicit("CartItemTable")?.Trim() ?? "";

    /// <summary> The order table a cart is checked out into and an order is copied back from. Empty: no checkout and no reorder. </summary>
    public string CartOrderTable => Explicit("CartOrderTable")?.Trim() ?? "";

    /// <summary> The order's line table; the order table's name with <c>Line</c> when not set. </summary>
    public string CartOrderLineTable => Explicit("CartOrderLineTable")?.Trim() ?? "";

    /// <summary> How many days an open cart may sit untouched before the expiry marks it abandoned. </summary>
    public int CartExpiryDays => int.TryParse(Explicit("CartExpiryDays"), out int days) && days > 0 ? days : Cart.CartPlan.DefaultExpiryDays;

    /// <summary> A buyer's saved lists (<c>SavedListTables=SavedList:SavedListItem</c>: the list table and its item table), put into a cart by one route. Empty when not set. </summary>
    public string[] SavedListTables => Items("SavedListTables");

    /// <summary> <c>CartAnonymous=true</c>: a visitor who has not signed in has a cart, known by a session key the API makes and keeps the hash of. </summary>
    public bool CartAnonymous => Flag("CartAnonymous");

    /// <summary> The column of the user table that says which buyer a person is (<c>CartUserBuyerColumn=CustomerId</c>): such a person reaches only that buyer's carts. Empty when not set. </summary>
    public string CartUserBuyerColumn => Explicit("CartUserBuyerColumn")?.Trim() ?? "";

    /// <summary> <c>HiddenPriceText=Call for price</c>: prices are hidden from visitors, who get this text instead. Empty: not hidden. </summary>
    public string HiddenPriceText => Explicit("HiddenPriceText")?.Trim() ?? "";

    /// <summary> With <c>HiddenPriceText</c>: the roles (or <c>@permission</c>) of the people who are not buyers and see prices (<c>PriceViewRoles=Billing,Manager</c>); blank: every signed-in person. </summary>
    public string[] PriceViewRoles => Items("PriceViewRoles");

    /// <summary> With <c>PriceViewRoles</c>: price columns of other tables (<c>PriceColumns=Product.ListPrice,OrderLine.UnitPrice</c>) that only those roles are sent. </summary>
    public string[] PriceColumns => Items("PriceColumns");

    /// <summary> The column of the buyer table that holds a buyer's customer group (<c>PriceGroupColumn=Customer.CustomerGroup</c>), which chooses the price list. Empty when not set. </summary>
    public string PriceGroupColumn => Explicit("PriceGroupColumn")?.Trim() ?? "";

    /// <summary> How many days the stock a checkout holds for its order is kept (<c>CartHoldDays</c>, default 7). </summary>
    public int CartHoldDays => PositiveInt("CartHoldDays", Cart.CartPlan.DefaultHoldDays);

    /// <summary> The order status that commits the stock held for the order (<c>CartCommitStatus=shipped</c>). Empty: nothing is committed by itself. </summary>
    public string CartCommitStatus => Explicit("CartCommitStatus")?.Trim() ?? "";

    /// <summary> The order status that releases the stock held for the order (<c>CartReleaseStatus=cancelled</c>). </summary>
    public string CartReleaseStatus => Explicit("CartReleaseStatus")?.Trim() ?? "";

    /// <summary> How often, in minutes, the generated API runs the cart expiry on its own (<c>CartSweepMinutes=60</c>; none by default). </summary>
    public int CartSweepMinutes => PositiveInt("CartSweepMinutes", 0);

    /// <summary> Whether the web front ends get the signed-out shop page: anonymous carts beside a sign-in. </summary>
    public bool WantsVisitorShop => CartAnonymous && CartTable.Length > 0 && Auth && ApiAuth;

    /// <summary> Whether the cart's visitor routes check a sign-in of a project with tenants, which needs the database (the Rust public router then takes the pool). </summary>
    public bool WantsHostVisitors => CartAnonymous && CartTable.Length > 0 && ApiAuth && TenantTable is not null;

    /// <summary> How many requests a minute one address may make to the visitor routes of the cart (<c>CartVisitorPerMinute</c>, default 60). </summary>
    public int CartVisitorPerMinute => PositiveInt("CartVisitorPerMinute", 60);

    /// <summary> <c>QuickOrderChoices=true</c>: a pasted line whose number names more than one product is answered with the candidates (product, number, description, manufacturer) so the buyer can pick one, instead of only a reason. </summary>
    public bool QuickOrderChoices => Flag("QuickOrderChoices");

    /// <summary> <c>QuickOrderCustomLines=true</c>: a pasted line that matches no product is kept as a custom line of the cart (a name, a manufacturer and a note, no product key), which a checkout turns into an order line that needs a price. </summary>
    public bool QuickOrderCustomLines => Flag("QuickOrderCustomLines");

    /// <summary> <c>QuickOrderPage=true</c>: the web front ends get a quick order page: a list kept in the browser (search box, bulk box, one line each with a quantity and a Remove) that one Add to Cart sends to the open cart. </summary>
    public bool QuickOrderPage => Flag("QuickOrderPage");

    /// <summary> <c>QuickOrderExcel=true</c>: <c>GET quick-order/template</c> answers a two-column .xlsx (catalog number, quantity) and <c>POST {id}/quick-order/upload</c> reads a filled one with the rules of the paste box. </summary>
    public bool QuickOrderExcel => Flag("QuickOrderExcel");

    /// <summary> The largest upload <c>QuickOrderExcel</c> reads, in bytes (<c>QuickOrderUploadBytes</c>, default 50 MB). </summary>
    public int QuickOrderUploadBytes => PositiveInt("QuickOrderUploadBytes", 50 * 1024 * 1024);

    /// <summary> The text column of the cart item table that holds a buyer's note on a line (<c>CartItemNoteColumn=Notes</c>), copied to the order line column of the same name. Empty when not set. </summary>
    public string CartItemNoteColumn => Explicit("CartItemNoteColumn")?.Trim() ?? "";

    /// <summary> A table of the other numbers of a product (<c>CartNumberTable=ProductNumber</c>): a key to the product and a number. Quick order and pasted lines find a product by any of them. Empty when not set. </summary>
    public string CartNumberTable => Explicit("CartNumberTable")?.Trim() ?? "";

    /// <summary> <c>CartLineActions=true</c>: <c>DELETE {id}/products</c> removes every line of an open cart (Remove All) and <c>GET {id}/count</c> answers how many lines and how much quantity it holds, also for a visitor's cart. </summary>
    public bool CartLineActions => Flag("CartLineActions");

    /// <summary> <c>CartSaveForLater=true</c>: <c>POST {id}/products/{product}/save-for-later</c> moves a line of an open cart into the buyer's saved list named "Saved for later" (made when the buyer has none) in one transaction. Needs <c>SavedListTables</c>. </summary>
    public bool CartSaveForLater => Flag("CartSaveForLater");

    /// <summary> Whether the project asks that an order's status settles the stock held for it. </summary>
    public bool WantsCartSettle => CartTable.Length > 0 && (CartCommitStatus.Length > 0 || CartReleaseStatus.Length > 0);

    /// <summary> Whether the project asks for the scheduled cart expiry. </summary>
    public bool WantsCartSchedule => CartSweepMinutes > 0 && CartTable.Length > 0;

    /// <summary> Exchange rate tables (<c>RateTables=ExchangeRate:FromCurrency:ToCurrency:Rate:RateDate</c>: the table, the two currency columns, the rate and the day it holds from). Empty when not set. </summary>
    public string[] RateTables => Items("RateTables");

    /// <summary> Price lists with quantity breaks (<c>PriceListTables=PriceListItem:PriceListId:ItemId:MinQuantity:Price:PriceList</c>: the price table, its list, item, minimum quantity and price columns and the table of the lists). Empty when not set. </summary>
    public string[] PriceListTables => Items("PriceListTables");

    /// <summary> Bank accounts whose IBAN, or account number and routing number, are checked on save (<c>BankAccountTables=Table[:IbanColumn[:AccountColumn[:RoutingColumn]]]</c>). </summary>
    public string[] BankAccountTables => Items("BankAccountTables");

    /// <summary> Installment schedules (<c>InstallmentTables=Table:DocumentColumn:DocumentTable:TotalColumn[:SequenceColumn[:DueColumn[:AmountColumn]]]</c>): numbered, in due order, adding up to no more than the document's total. </summary>
    public string[] InstallmentTables => Items("InstallmentTables");

    /// <summary> Payment transaction ledgers (<c>LedgerTables=Table:DocumentColumn:DocumentTable:TotalColumn[:KindColumn[:StatusColumn[:AmountColumn[:GatewayIdColumn[:IdempotencyKeyColumn]]]]]</c>): an append-only table of authorize, capture, refund and void rows, read-only on screen, recorded through <c>POST record</c>, with the paid amount of a document worked out from it. </summary>
    public string[] LedgerTables => Items("LedgerTables");

    /// <summary> Stock level tables (<c>StockTables=StockLevel[:ItemColumn[:OnHandColumn[:ReservedColumn[:LedgerTable[:ReservationTable[:ReorderColumn]]]]]]</c>, the item, on hand and reserved columns default to ItemId, OnHand and Reserved, the ledger and the holds to the
    /// table's name without Level plus Ledger and Reservation): the level of an item changes only through the routes of the ledger table (receive, reserve, commit, release, expire, adjust), each one a guarded update and a ledger row; the ledger and the holds are read-only lists. See <see cref="Stock.StockPlan"/>. </summary>
    public string[] StockTables => Items("StockTables");

    /// <summary> Stock kept for each item and location (<c>StockLocationTables=ItemLocationStock:StorageLocationId[:ItemColumn[:OnHandColumn[:ReservedColumn[:LedgerTable[:ReservationTable[:MinimumColumn]]]]]]</c>; the ledger and the holds default to the table's name without a leading Item and a trailing Level, plus Ledger and Reservation):
    /// as <see cref="StockTables"/>, with the location in every route, a transfer between two locations and a low stock list per location. </summary>
    public string[] StockLocationTables => Items("StockLocationTables");

    /// <summary> Whether the project names any stock table, with or without a location. </summary>
    public bool HasStockTables => StockTables.Length > 0 || StockLocationTables.Length > 0;

    /// <summary> Shipments of orders (<c>ShipmentTables=Shipment:ShipmentItem[:Quantity[:OrderedQuantity]]</c>): no more of an order line is shipped than was ordered, and the order's status follows from its shipments. </summary>
    public string[] ShipmentTables => Items("ShipmentTables");

    /// <summary> Packing units and what they hold (<c>PackingTables=HandlingUnit[:HandlingUnitItem]</c>, with the unit table also in <c>TreeTables</c>): a unit holds units and goods, the weight and volume roll up, no hazardous goods go in a unit marked against them and no more is packed than the shipment ships. </summary>
    public string[] PackingTables => Items("PackingTables");

    /// <summary> Lots and serial numbers (<c>LotTables=Lot[:SerialNumber]</c>): the lot table answers <c>GET {id}/trace</c> (every ledger line and serial of the lot, for a recall) and <c>GET pick?item=&amp;quantity=</c> (the lots to take from, the first to expire first), and a serial must name a lot of its own item. </summary>
    public string[] LotTables => Items("LotTables");

    /// <summary> Item identifiers (<c>IdentifierTables=ItemIdentifier</c>): a scheme and a value (a GTIN, a supplier part number) belong to one row, and <c>GET identify?value=&amp;scheme=</c> finds the item by any of them. </summary>
    public string[] IdentifierTables => Items("IdentifierTables");

    /// <summary> Related items (<c>RelationTables=ItemRelation</c>): an item cannot be related to itself (400) and a pair and kind of relation is recorded once (409). </summary>
    public string[] RelationTables => Items("RelationTables");

    /// <summary> Classification of items (<c>ClassificationTables=ItemClassification</c>): the table that puts an item in a category; the category table answers <c>GET classified?code=&amp;scheme=</c>, the items in the category with that commodity code and in every category under it. </summary>
    public string[] ClassificationTables => Items("ClassificationTables");

    /// <summary> Units of measure and pack conversions (<c>UnitTables=ItemUnit</c>): the table of the pack levels of an item (the item, the unit, how many of the base unit one holds); it refuses a unit that holds nothing, a base unit that does not hold 1, a unit recorded twice for an item and a second base unit, and answers <c>GET convert?item=&amp;from=&amp;to=&amp;quantity=</c>. </summary>
    public string[] UnitTables => Items("UnitTables");

    /// <summary> Lines stated in a unit (<c>UnitLineTables=SalesOrderLine</c>): a line that names a unit and the quantity in it has its quantity worked out in the base unit before it is saved. </summary>
    public string[] UnitLineTables => Items("UnitLineTables");

    /// <summary> Quotes, SELLER side (<c>QuoteTables=Quote:QuoteLine:Order:OrderLine</c>): a customer asks us for a price. A quote has a revision number, a status and a validity date; <c>accept</c> turns it into an order in one transaction, <c>revise</c> copies it into the next revision and retires it, and an accepted or superseded quote cannot be changed. </summary>
    public string[] QuoteTables => Items("QuoteTables");

    /// <summary> Requests for quotation, BUYER side (<c>RfqTables=Request:RequestLine:Quotation:QuotationLine:Order:OrderLine</c>): we ask several suppliers. Each supplier's quotation prices the lines of one request; <c>compare</c> puts the quotations side by side, and accepting one turns it into an order, rejects the others and closes the request. </summary>
    public string[] RfqTables => Items("RfqTables");

    /// <summary> The order statuses the shipments set (<c>ShipmentOrderStatuses=placed:part-shipped:shipped</c>, the default). </summary>
    public string ShipmentOrderStatuses => Explicit("ShipmentOrderStatuses")?.Trim() ?? "";

    /// <summary> For each carrier the address of its tracking page (<c>CarrierTrackingUrls=Carrier=https://...{number}</c>). </summary>
    public string[] CarrierTrackingUrls => Items("CarrierTrackingUrls");

    public const int DefaultStockHoldMinutes = 30;

    /// <summary> How many minutes a hold on stock lasts when the request does not say (<c>StockHoldMinutes</c>, default 30). </summary>
    public int StockHoldMinutes => PositiveInt("StockHoldMinutes", DefaultStockHoldMinutes);

    /// <summary> Attribute tables read back as facets (<c>FacetTables=ProductAttribute[:ProductColumn[:NameColumn[:ValueColumn]]]</c>: one row for each attribute a product carries, with the product, the attribute's name and its value). The product table, the parent of the product column, gets
    /// <c>GET facets</c> (the values of each attribute with the number of products that carry them) and <c>GET narrow</c> (the page of products that match the keyword and the chosen values). See <see cref="Catalog.CatalogPlan"/>. </summary>
    public string[] FacetTables => Items("FacetTables");

    /// <summary> Product tables whose search box offers products, categories and manufacturers while the buyer types (<c>SuggestTables=Product[:CategoryTable[:ManufacturerColumn[:PictureColumn]]]</c>): the table gets <c>GET suggest?term=</c>. See <see cref="Suggest.SuggestPlan"/>. </summary>
    public string[] SuggestTables => Items("SuggestTables");

    /// <summary> With <c>FacetTables</c> on SQL Server: the keyword is read by the full-text index (<c>CONTAINS</c>, words that start with the typed text) instead of <c>Contains</c> on lowered text. Needs the full-text indexes of the product and attribute tables. </summary>
    public bool FacetFullText => Flag("FacetFullText");

    /// <summary> With <c>FacetTables</c>: the product table also gets <c>GET compare?ids=</c>, which puts two to six products side by side by their attributes, and the box lists a Compare check box on each product. </summary>
    public bool FacetCompare => Flag("FacetCompare");

    /// <summary> With <c>FacetTables</c>: <c>GET narrow</c> also takes <c>sort=</c> (relevance, name, code, maker) and and <c>GET facets</c> also takes <c>all=</c> and <c>facetSearch=</c>; with a category tree <c>GET categories</c> and <c>category=</c>, with <c>StockTables</c> a Stock Indicator facet; the catalog box shows a sort choice, a page size of 25 or 50, a Share button, the category chips and in each facet a search box and Show all. </summary>
    public bool FacetListControls => Flag("FacetListControls");

    /// <summary> With <c>FacetTables</c> and <c>FacetListControls</c>: every row of <c>GET narrow</c> carries an <c>availability</c> sentence: "In stock" when the stock of the product (<c>StockTables</c>) is above zero, "n days lead time" when it is not and the product has a <c>LeadTimeDays</c> column with a number, and "Call for Availability" otherwise. No quantity is given. Default false. </summary>
    public bool AvailabilityBadges => Flag("AvailabilityBadges");
    /// <summary> With <c>AvailabilityBadges</c>: the in stock sentence carries the quantity ("12 in stock"). Default false: the answer never holds a quantity. </summary>
    public bool AvailabilityShowQuantity => AvailabilityBadges && Flag("AvailabilityShowQuantity");
    /// <summary> With <c>AvailabilityBadges</c>, <c>TenantTable</c> and <c>TenantHostColumn</c>: a true/false column of the tenant table that is the switch of a branch. The routes answer the availability sentence only when the branch the host name names has it on (a host that names no branch shows it). Blank: every branch shows it. </summary>
    public string? AvailabilityBranchColumn => Explicit("AvailabilityBranchColumn") is { } text && !string.IsNullOrWhiteSpace(text) ? text.Trim() : null;

    /// <summary> With <c>FacetTables</c>: the product table also gets <c>GET {id}/page</c>, everything a product page shows (the fields, the category path, the attribute rows), and the catalog box opens it from a Details button on each product with a Recently Viewed strip. </summary>
    public bool ProductPage => Flag("ProductPage");

    /// <summary> With <c>ProductPage</c>: <c>ProductDocuments=ProductDocument[:ProductColumn[:NameColumn[:UrlColumn[:KindColumn]]]]</c>, the table of the documents (spec sheets, guides) of a product, listed on its page. </summary>
    public string[] ProductDocuments => Items("ProductDocuments");

    /// <summary> With <c>FacetTables</c>: the home page of the shop. <c>GET categories/menu</c> (the top categories with their children, with <c>FacetListControls</c> and a category tree), <c>GET manufacturers</c> (the manufacturers by letter) and <c>GET featured</c> (the strips named by <see cref="FeaturedColumn"/> and <see cref="PopularFrom"/>) and, in the web front ends, a Products menu, a home page and a manufacturers page. </summary>
    public bool StorefrontHome => Flag("StorefrontHome");

    /// <summary> With <c>StorefrontHome</c>: the name of the yes or no column that marks a featured product (in the product table) and a featured category (in the category table). </summary>
    public string FeaturedColumn => Explicit("FeaturedColumn")?.Trim() ?? "";

    /// <summary> With <c>StorefrontHome</c>: <c>PopularFrom=OrderLine[:ProductColumn[:QuantityColumn]]</c>, the lines whose quantity decides which products are popular. </summary>
    public string[] PopularFrom => Items("PopularFrom");

    /// <summary> With <c>StorefrontHome</c>: <c>HomeStrips=Best Sellers:BestSeller,Most Popular:PopularFrom</c>, named strips of the home page. The source of a strip is a yes or no column of the product table, or the word <c>PopularFrom</c> for the products with the most quantity on the lines. They are drawn in this order in place of the two fixed strips. </summary>
    public string[] HomeStrips => Items("HomeStrips");

    /// <summary> With <c>StorefrontHome</c>: the strips of the home page (and the Highlighted Picks) show four tiles at a time with Previous and Next buttons. Default false: every tile is listed. </summary>
    public bool HomeCarousel => StorefrontHome && Flag("HomeCarousel");

    /// <summary> With <c>StorefrontHome</c> and a <c>FeaturedColumn</c>: the cart page and the product page of the web front ends have a Highlighted Picks strip of the featured products. Default false. </summary>
    public bool HighlightedPicks => StorefrontHome && Flag("HighlightedPicks");

    /// <summary> With <c>HomeStrips</c>: the cart page and the product page of the web front ends end with the named strips of the home. Default false. </summary>
    public bool PageStrips => StorefrontHome && HomeStrips.Length > 0 && Flag("PageStrips");

    /// <summary> With <c>StorefrontHome</c> and <c>QuickOrderPage</c>: the home page has a quick order panel (an add box and the list of the quick order page, with a link to that page). Default false. </summary>
    public bool HomeQuickOrder => StorefrontHome && QuickOrderPage && Flag("HomeQuickOrder");

    /// <summary> With <c>CartTable</c> and its order tables: <c>OrderTrackEmail=Email</c>, the column of the customer table that holds the email a guest gives to track an order. <c>GET order-track?number=&amp;email=</c> then answers the status, lines and shipments of the order. </summary>
    public string OrderTrackEmail => Explicit("OrderTrackEmail")?.Trim() ?? "";

    /// <summary> With <c>OrderTrackEmail</c>: the column of the order table a guest types as the order number (default: the order key). </summary>
    public string OrderTrackNumber => Explicit("OrderTrackNumber")?.Trim() ?? "";

    /// <summary> With <c>ProductPage</c>: <c>QuoteRequestTable=QuoteRequest</c>, an inbound table that is also in <c>InboundClientTables</c>. The product page of React, Angular and Blazor gets a Request a Quote form (name, company, email, phone, quantity, notes) that posts the request, with the product, to the collect route of that table. </summary>
    public string QuoteRequestTable => Explicit("QuoteRequestTable")?.Trim() ?? "";

    /// <summary> With <c>QuoteRequestTable</c> naming a table of <c>QuoteTables</c>: the bot check service the form uses, <c>turnstile</c>, <c>recaptcha</c> or <c>hcaptcha</c>. The page shows the service's box, the form sends its answer and <c>POST /api/quote-request</c> asks the service whether it is good before anything is written. </summary>
    public string QuoteRequestBotCheck => Explicit("QuoteRequestBotCheck")?.Trim() ?? "";

    /// <summary> With <c>QuoteRequestBotCheck</c>: the public site key of the service, written into the page. </summary>
    public string QuoteRequestBotSiteKey => Explicit("QuoteRequestBotSiteKey")?.Trim() ?? "";

    /// <summary> With <c>QuoteRequestTable</c>: the address of the Terms and Conditions page, linked under the Request a Quote form of React, Angular and Blazor. An address on this site (<c>/terms</c>) or a full one (<c>https://...</c>). </summary>
    public string QuoteRequestTermsUrl => Explicit("QuoteRequestTermsUrl")?.Trim() ?? "";

    /// <summary> With <c>QuoteRequestTable</c>: the address of the Privacy Policy page, linked under the form like <c>QuoteRequestTermsUrl</c>. </summary>
    public string QuoteRequestPrivacyUrl => Explicit("QuoteRequestPrivacyUrl")?.Trim() ?? "";

    /// <summary> With <c>QuoteRequestBotCheck</c>: the environment variable (or configuration key) that holds the secret key of the service on the server; default <c>QUOTE_BOT_SECRET</c>. </summary>
    public string QuoteRequestBotSecret => Explicit("QuoteRequestBotSecret")?.Trim() is { Length: > 0 } secret ? secret : Quoting.QuoteIntakeWords.DefaultSecret;

    /// <summary> With <c>CartTable</c>, <c>ApiAuth</c> and a <c>UserTable</c>: <c>AccessRequestTables=Applicant[:NameColumn[:EmailColumn[:StatusColumn]]]</c>, the table of people who ask for access. <c>POST access-request</c> writes a row (status pending) without a sign-in; an administrator approves or refuses it, and approving creates the user row (with no password) and the customer row. </summary>
    public string AccessRequestTables => Explicit("AccessRequestTables")?.Trim() ?? "";

    /// <summary> <c>CreditApplicationAsset=Asset:3</c>: the table in <c>AssetTables</c> and the whole-number key of the row whose file <c>GET credit-application</c> serves to anyone, the credit application form of the branch. </summary>
    public string CreditApplicationAsset => Explicit("CreditApplicationAsset")?.Trim() ?? "";

    /// <summary> With <c>ApiAuth</c>, <c>UserTable</c> and <c>TokenTables</c>: <c>PasswordResetTable=PasswordReset</c>, the token table that holds the codes of the forgotten user name and password flow (<c>POST /api/auth/forgot</c>, <c>remind</c> and <c>reset</c>, no sign-in). </summary>
    public string PasswordResetTable => Explicit("PasswordResetTable")?.Trim() ?? "";

    /// <summary> With <c>PasswordResetTable</c>: the text column of the user table that holds the person's email (default: the one column called <c>Email</c>). </summary>
    public string PasswordResetEmail => Explicit("PasswordResetEmail")?.Trim() ?? "";

    /// <summary> With <c>PasswordResetTable</c>: <c>PasswordResetQueue=Mail:ToColumn:BodyColumn</c>, the <c>QueueTables</c> table a message is written to, the column that holds the address and the column that holds the JSON message. </summary>
    public string PasswordResetQueue => Explicit("PasswordResetQueue")?.Trim() ?? "";

    /// <summary> With <c>PasswordResetTable</c>: how many minutes a reset code lasts (default 60). </summary>
    public int PasswordResetMinutes => PositiveInt("PasswordResetMinutes", Reset.PasswordResetPlan.DefaultMinutes);

    /// <summary> With <c>PasswordResetTable</c>: how many forgot, remind and reset requests one address makes a minute (default 5). </summary>
    public int PasswordResetPerMinute => PositiveInt("PasswordResetPerMinute", Reset.PasswordResetPlan.DefaultPerMinute);

    /// <summary> The table of the branches Contact Us lists: <c>BranchTables=Branch</c>. A text column named <c>Name</c> is needed; <c>Address</c>, <c>Hours</c>, <c>Phone</c>, <c>Email</c> and <c>MapUrl</c> are shown when the table has them. <c>GET contact</c> answers the rows without a sign-in. </summary>
    public string[] BranchTables => Items("BranchTables");

    /// <summary> The table the Contact Us form writes to: <c>SupportMessageTable=SupportMessage</c>, with text columns named <c>Email</c> and <c>Message</c> and, when it has them, <c>Name</c>, <c>Subject</c> and a received time (<c>CreatedOn</c>). <c>POST contact</c> adds one row, without a sign-in, <c>CartVisitorPerMinute</c> requests a minute for one address. </summary>
    public string SupportMessageTable => Explicit("SupportMessageTable")?.Trim() ?? "";

    /// <summary> The postal code table and the table of the places each code serves (<c>PostalCodeTables=PostalCode:PostalCodeLocality</c>): a postal code fills in the city and state of every
    /// address form, and <c>GET postal-codes</c> answers its places. See <see cref="PostalCode.PostalCodePlan"/>. </summary>
    public string[] PostalCodeTables => Items("PostalCodeTables");

    /// <summary> How often, in minutes, the generated API frees the holds that have run out on its own (<c>StockSweepMinutes=5</c>; none by default: holds are also freed when the item is reserved, committed or released, and by the expire route). The first run is one interval after the start. </summary>
    public int StockSweepMinutes => PositiveInt("StockSweepMinutes", 0);

    /// <summary> Whether the project asks for the scheduled sweep of the stock holds (<c>StockSweepMinutes</c> with <c>StockTables</c>), judged from the settings alone; <see cref="StockPlan.HasSweep"/> also needs the tables to fit. </summary>
    public bool WantsStockSchedule => StockSweepMinutes > 0 && HasStockTables;

    /// <summary> Whether the generated API starts any background work: the usage roll-up or the stock sweep. </summary>
    public bool WantsSchedule => WantsUsageSchedule || WantsStockSchedule || WantsCartSchedule;

    /// <summary> Payment means whose due date is worked out from the document's date and the payment terms (<c>PaymentTermsTables=Table:DocumentColumn:DocumentTable:DocumentDateColumn[:TermsColumn[:DueColumn[:TermsTable[:DaysColumn]]]]</c>). </summary>
    public string[] PaymentTermsTables => Items("PaymentTermsTables");

    /// <summary> <c>RateInverse</c>: the rate lookup also answers a pair from the opposite pair's rate (one divided by it) when that row is newer than the pair's own or the pair has none. </summary>
    public bool RateInverse => Flag("RateInverse");

    /// <summary> <c>BaseCurrency</c>: the currency the amounts of <see cref="RateDocuments"/> are converted to (upper case; empty when not set). </summary>
    public string BaseCurrency => (Explicit("BaseCurrency") ?? "").Trim().ToUpperInvariant();

    /// <summary> Documents that keep the exchange rate they were written with (<c>RateDocuments=Invoice:Currency:Rate:Amount:BaseAmount:Day</c>). Empty when not set. </summary>
    public string[] RateDocuments => Items("RateDocuments");

    /// <summary> Document lines that carry the tax rate of their category (<c>TaxLines=InvoiceLine:TaxCategoryId:TaxRate:LineTotal:TaxAmount:TaxCategory:Rate</c>). Empty when not set. </summary>
    public string[] TaxLines => Items("TaxLines");

    /// <summary> Tables of allowances and charges whose amount the server works out (<c>AllowanceCharges=InvoiceAllowanceCharge:IsCharge:BaseAmount:Percentage:Amount:InvoiceId</c>). Empty when not set. </summary>
    public string[] AllowanceCharges => Items("AllowanceCharges");

    /// <summary> Document headers whose totals the server writes from their lines (<c>DocumentTotals=Invoice:InvoiceLine:InvoiceId:LineTotal:Lines=LineTotal:Payable=Payable</c>). Empty when not set. </summary>
    public string[] DocumentTotals => Items("DocumentTotals");

    /// <summary> Child rows that keep what their parent looked like when they were written (<c>SnapshotColumns=OrderItem:ProductName&lt;-Product.Name+UnitPrice&lt;-Product.Price:LineTotal=Quantity*UnitPrice</c>: the table, the copied columns, an optional line total). Empty when not set. </summary>
    public string[] SnapshotColumns => Items("SnapshotColumns");

    /// <summary> The folder of the default asset store (<c>AssetStoreFolder</c>, default <c>App_Data/assets</c>), relative to the folder the API runs in. </summary>
    public string AssetStoreFolder => Explicit("AssetStoreFolder") is { } text && !string.IsNullOrWhiteSpace(text) ? text.Trim() : AssetWords.DefaultFolder;

    /// <summary> The largest upload, in bytes (<c>AssetMaxBytes</c>, default 10485760). </summary>
    public int AssetMaxBytes => PositiveInt("AssetMaxBytes", AssetWords.DefaultMaxBytes);

    /// <summary> The file types an upload may have (<c>AssetAllowedTypes=image/*,application/pdf</c>); empty for any type. </summary>
    public string[] AssetAllowedTypes => Items("AssetAllowedTypes");

    /// <summary> Tables whose rows are flagged instead of removed (<c>SoftDeleteTables=Customer</c> or <c>Customer:IsRemoved</c>): delete sets the flag, lists never see a flagged row, <c>GET deleted</c> and <c>POST {id}/restore</c>. See <see cref="SoftDeletePlan"/>. </summary>
    public string[] SoftDeleteTables => Items("SoftDeleteTables");

    /// <summary> Tables whose rows are never deleted (<c>NoDeleteTables=Country</c>): the ASP.NET API refuses the delete and the React screens have no Delete button. A row is made inactive instead. </summary>
    public string[] NoDeleteTables => Items("NoDeleteTables");
    public bool IsNoDelete(string table) => NoDeleteTables.Any(t => t.EqualsIgnoreCase(table));

    /// <summary> Tables whose inactive rows the React drop-downs do not offer (<c>ActiveChoiceTables=Country</c>), see <see cref="Web.ActiveChoices"/>. </summary>
    public string[] ActiveChoiceTables => Items("ActiveChoiceTables");
    public bool IsActiveChoice(string table) => ActiveChoiceTables.Any(t => t.EqualsIgnoreCase(table));

    /// <summary> Tables whose rows are valid for a period (<c>EffectiveDatedTables=Price:ValidFrom:ValidTo:ItemId</c>): no overlap within a group, <c>GET current?on=</c>. See <see cref="EffectiveDatePlan"/>. </summary>
    public string[] EffectiveDatedTables => [.. Items("EffectiveDatedTables"), .. PartyPlan.ChildTables(this, "taxes"), .. TaxLinePlan.EffectiveItems(this).Concat(PriceListPlan.EffectiveItems(this)).Where(item => !Items("EffectiveDatedTables").Any(own => own.Split(':')[0].EqualsIgnoreCase(item.Split(':')[0])))];

    /// <summary> The table of tenants (<c>TenantTable=Tenant</c>): with ApiAuth every table that has a NOT NULL whole-number <see cref="TenantColumn"/> pointing at it is tenant-owned, and a caller reaches only the rows of the tenant in their token. See <see cref="TenantPlan"/>. </summary>
    public string? TenantTable => Explicit("TenantTable") is { } text && !string.IsNullOrWhiteSpace(text) ? text.Trim() : null;

    /// <summary> The column that holds a row's tenant in a tenant-owned table (<c>TenantColumn=TenantId</c>, the default). </summary>
    public string TenantColumn => Explicit("TenantColumn") is { } text && !string.IsNullOrWhiteSpace(text) ? text.Trim() : TenantPlan.DefaultColumn;

    /// <summary> The text column of the tenant table whose value is the first label of the host name that belongs to the tenant (<c>TenantHostColumn=Slug</c>: acme.example.com is the tenant whose Slug is acme). See <see cref="TenantPlan.HostColumnOf"/>. </summary>
    public string? TenantHostColumn => Explicit("TenantHostColumn") is { } text && !string.IsNullOrWhiteSpace(text) ? text.Trim() : null;

    /// <summary> Tables that have the tenant column but are shared by every tenant (<c>NoTenantTables=Country,Currency</c>). </summary>
    public string[] NoTenantTables => Items("NoTenantTables");

    public bool NoTenant(string table) => NoTenantTables.Contains(table, StringComparer.OrdinalIgnoreCase);

    /// <summary> The junction that lets one person work in several tenants (<c>TenantMembershipShape=UserTenant:UserId:TenantId:Role</c>: the table, its person column, its tenant column and optionally a text role column). </summary>
    public string? TenantMembership => Explicit("TenantMembership") is { } text && !string.IsNullOrWhiteSpace(text) ? text.Trim() : null;

    /// <summary> The table of subscriptions (<c>SubscriptionTable=Subscription:PlanId:Status:PeriodEnd:GatewayId</c>: a tenant-owned table and optionally its plan, status, period end and gateway id columns). See <see cref="SubscriptionFeature"/>. </summary>
    public string? SubscriptionTable => Explicit("SubscriptionTable") is { } text && !string.IsNullOrWhiteSpace(text) ? text.Trim() : null;

    /// <summary> The name of the environment variable (or configuration key) that holds the shared secret of the payment gateway's webhook (<c>SubscriptionWebhookSecret=GATEWAY_WEBHOOK_SECRET</c>). With a gateway column on the subscription table the
    /// APIs then serve <c>POST /api/subscription/webhook</c>. The secret itself is never part of the project. </summary>
    public string? SubscriptionWebhookSecret => Explicit("SubscriptionWebhookSecret") is { } text && !string.IsNullOrWhiteSpace(text) ? text.Trim() : null;

    /// <summary> The table of plans (<c>PlanTable=Plan</c>), which the subscription's plan column points at. </summary>
    public string? PlanTable => Explicit("PlanTable") is { } text && !string.IsNullOrWhiteSpace(text) ? text.Trim() : null;

    /// <summary> The table that says what each plan allows (<c>PlanLimitTable=PlanLimit:PlanId:LimitKey:LimitValue</c>: a row per plan and limit name). </summary>
    public string? PlanLimitTable => Explicit("PlanLimitTable") is { } text && !string.IsNullOrWhiteSpace(text) ? text.Trim() : null;

    /// <summary> The tables whose new rows are counted against a limit (<c>PlanLimits=Project:projects,EmployeeTenant:seats</c>: a table and the limit's name in the plan limit table). </summary>
    public string[] PlanLimits => Items("PlanLimits");

    /// <summary> The statuses in which a tenant may write (<c>SubscriptionActiveStatuses=trialing,active</c>, the default); null when the setting is not given. </summary>
    public string[]? SubscriptionActiveStatusesOrNull => Items("SubscriptionActiveStatuses") is { Length: > 0 } statuses ? statuses : null;

    /// <summary> Whether a tenant with no subscription row is refused writes (<c>SubscriptionRequired=true</c>); otherwise it is on no plan and is not limited. </summary>
    public bool SubscriptionRequired => Flag("SubscriptionRequired");

    public const int DefaultSubscriptionPeriodDays = 30;

    /// <summary> Whether a tenant's administrator may choose the tenant's plan from the list (<c>SubscriptionPlanChoice=true</c>): the plan changes at once, with no payment step, so it is for a project whose billing happens elsewhere
    /// (an invoice, a trial, an internal tenant) or whose gateway handler runs before the choice is offered. Off: only a platform administrator, or the gateway's webhook, moves a tenant. </summary>
    public bool SubscriptionPlanChoice => Flag("SubscriptionPlanChoice");

    /// <summary> How many days a renewal adds to the period of a subscription (<c>SubscriptionPeriodDays</c>, default 30). </summary>
    public int SubscriptionPeriodDays => PositiveInt("SubscriptionPeriodDays", DefaultSubscriptionPeriodDays);

    public const int DefaultArchiveBatchSize = 1000;
    public const string DefaultArchiveRunAt = "02:00";

    /// <summary> The rows one batch of the archive script moves (<c>ArchiveBatchSize</c>, default 1000). </summary>
    public int ArchiveBatchSize => PositiveInt("ArchiveBatchSize", DefaultArchiveBatchSize);

    /// <summary> The time of day, as <c>HH:mm</c>, the commented scheduling text of the archive script runs it at (<c>ArchiveRunAt</c>, default 02:00); null when the setting is not a time. </summary>
    public TimeOnly? ArchiveRunTime => TimeOnly.TryParseExact(string.IsNullOrWhiteSpace(Explicit("ArchiveRunAt")) ? DefaultArchiveRunAt : Explicit("ArchiveRunAt")!.Trim(), "H:mm",
        System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var time) ? time : null;

    /// <summary> Decimal or floating-point columns the project says hold money (<c>MoneyColumns=Charge,Invoice.Surplus</c>) whatever their name, so a form shows them as currency. </summary>
    public string[] MoneyColumns => [.. Items("MoneyColumns"), .. CodeGenNew.Core.Totals.DocumentTotalsPlan.MoneyColumns(this)];

    /// <summary> Columns the project says are not money (<c>NotMoneyColumns=Rate,Item.Cost</c>) though their name or their size (MySQL decimal(19,4)) says so. </summary>
    public string[] NotMoneyColumns => [.. Items("NotMoneyColumns"), .. TaxLinePlan.RateColumns(this)];

    /// <summary> WinUI3_DirectoryListing: the class stem (<c>DocumentListPage</c>), the folder whose files are listed (environment variables are expanded when the app runs) and
    /// the file pattern. Null when not set; the template then uses <c>Document</c>, <c>%LocalAppData%\&lt;ProjectName&gt;\&lt;ListingName&gt;</c> and <c>*.*</c>. </summary>
    public string? ListingName => Explicit("ListingName");
    public string? ListingFolder => Explicit("ListingFolder");
    public string? ListingPattern => Explicit("ListingPattern");

    /// <summary> The grid <c>WinUI3_MasterScreen</c> draws: <see cref="WinUi3GridListView"/>, the hand-built header and <c>ListView</c> (the default), or <see cref="WinUi3GridTableView"/>, a
    /// <c>WinUI.TableView</c> table. Null when not set. </summary>
    public string? WinUI3Grid => Explicit("WinUI3Grid");

    public const string WinUi3GridListView = "ListView";
    public const string WinUi3GridTableView = "TableView";

    /// <summary> True when <c>WinUI3Grid=TableView</c>: the WinUI3 list pages draw their rows in a <c>WinUI.TableView</c> and the app project references that package. </summary>
    public bool WinUi3TableViewGrid => string.Equals(WinUI3Grid, WinUi3GridTableView, StringComparison.OrdinalIgnoreCase);

    /// <summary> What is wrong with <c>WinUI3Grid</c> (a value that is neither <c>ListView</c> nor <c>TableView</c>), or null; the WinUI3 templates that draw a grid stop with it. </summary>
    public string? WinUi3GridProblem => WinUI3Grid is null || WinUi3TableViewGrid || string.Equals(WinUI3Grid, WinUi3GridListView, StringComparison.OrdinalIgnoreCase)
        ? null
        : $"WinUI3Grid={WinUI3Grid} is neither {WinUi3GridListView} nor {WinUi3GridTableView}. Leave WinUI3Grid blank or set it to one of them.";

    /// <summary> The column a table's WinUI3 or Uno list groups its rows by (<c>GridGroupBy=SalesInvoice:CustomerId,Product:CategoryId</c>), or null. Needs <c>WinUI3Grid=TableView</c>. The groups are made from the rows of
    /// the page on show, so a toggle button on the toolbar switches them; the Uno desktop head (Skia) has no grouping in the package and ignores it. </summary>
    public string? GridGroupColumn(string table) => Items("GridGroupBy")
        .Select(item => item.Split(':', 2, StringSplitOptions.TrimEntries))
        .Where(parts => parts.Length == 2 && parts[0].EqualsIgnoreCase(table))
        .Select(parts => parts[1]).FirstOrDefault();

    /// <summary> True when the table's WinUI3 or Uno list has an Export all button (<c>GridExportTables=Customer,SalesInvoice</c>, or <c>*</c> for every list): a CSV file of every row the search matches, all pages. </summary>
    public bool GridExportAll(string table) => Items("GridExportTables").Any(t => t == "*" || t.EqualsIgnoreCase(table));

    /// <summary> The columns whose page total a table's WinUI3 or Uno list shows under the grid (<c>GridTotalColumns=SalesInvoiceLine:Quantity,SalesInvoiceLine:LineTotal</c>): the sum of the
    /// rows on show, for number columns only. Needs <c>WinUI3Grid=TableView</c>. </summary>
    public IReadOnlyList<string> GridTotalColumns(string table) => [.. Items("GridTotalColumns")
        .Select(item => item.Split(':', 2, StringSplitOptions.TrimEntries))
        .Where(parts => parts.Length == 2 && parts[0].EqualsIgnoreCase(table))
        .Select(parts => parts[1])];

    /// <summary> How many columns, from the left, stay in place while the rest of a table's WinUI3 or Uno list scrolls sideways (<c>GridFrozenColumns=SalesInvoice:1</c>), or 0. Needs <c>WinUI3Grid=TableView</c>. </summary>
    public int GridFrozenColumns(string table) => Items("GridFrozenColumns")
        .Select(item => item.Split(':', 2, StringSplitOptions.TrimEntries))
        .Where(parts => parts.Length == 2 && parts[0].EqualsIgnoreCase(table) && int.TryParse(parts[1], out int n) && n > 0)
        .Select(parts => int.Parse(parts[1])).FirstOrDefault();

    /// <summary> The version of the <c>WinUI.TableView</c> package the generated WinUI3 app references. </summary>
    public const string WinUi3TableViewVersion = "1.5.2";

    // ---- generating a whole project (codegen generate) and the essentials files

    /// <summary> The stacks a project generates (<c>Stacks=Api,React</c>): <c>Api</c>, <c>WinUI3</c>, <c>React</c>, <c>Angular</c>, <c>Blazor</c>, <c>Uno</c>, <c>Rust</c>, <c>Python</c>. Empty when not set (the command line then names them). </summary>
    public string[] Stacks => Items("Stacks");

    /// <summary> Templates a plan runs although their config does not put them in it (<c>PlanAlso=SP_Insert,SP_Update</c>: the PostgreSQL / MySQL routines nothing calls by default). </summary>
    public string[] PlanAlso => Items("PlanAlso");

    /// <summary> Where a stack's files go (<c>OutputApi=InvoiceSystem.Api</c>; relative to the output folder of the run). Null: the default, <c>&lt;ProjectName&gt;.Api</c>, <c>&lt;ProjectName&gt;.App</c>,
    /// <c>frontend</c> (React and Angular) and <c>sql</c>. </summary>
    public string OutputFolderOf(string root) => (root.ToLowerInvariant() switch
    {
        "api" => Explicit("OutputApi") ?? (ProjectName ?? "MyApp") + ".Api",
        "winui3" => Explicit("OutputWinUI3") ?? (ProjectName ?? "MyApp") + ".App",
        "react" => Explicit("OutputReact") ?? "frontend",
        "angular" => Explicit("OutputAngular") ?? "frontend",
        "blazor" => Explicit("OutputBlazor") ?? (ProjectName ?? "MyApp") + ".Blazor",
        "uno" => Explicit("OutputUno") ?? (ProjectName ?? "MyApp") + ".Uno",
        "python" => Explicit("OutputPython") ?? (ProjectName ?? "MyApp") + ".Python",
        "rust" => Explicit("OutputRust") ?? (ProjectName ?? "MyApp") + ".Rust",
        "apitests" => Explicit("OutputApiTests") ?? (ProjectName ?? "MyApp") + ".Api.Tests",
        "blazortests" => Explicit("OutputBlazorTests") ?? (ProjectName ?? "MyApp") + ".Blazor.Tests",
        "winui3tests" => Explicit("OutputWinUI3Tests") ?? (ProjectName ?? "MyApp") + ".WinUI3.Tests",
        "unotests" => Explicit("OutputUnoTests") ?? (ProjectName ?? "MyApp") + ".Uno.Tests",
        "sql" => Explicit("OutputSql") ?? SqlFolderBesideCode(),
        _ => root
    });

    /// <summary> The SQL goes inside the project's own code folder (<c>&lt;ProjectName&gt;.App/sql</c> for a desktop app, else the API's), so it travels with the other files. A project with no name keeps <c>sql</c>. </summary>
    private string SqlFolderBesideCode()
    {
        if (ProjectName is null)
            return "sql";
        string root = Stacks.Any(s => s.EqualsIgnoreCase("WinUI3")) ? OutputFolderOf("winui3")
            : Stacks.Any(s => s.EqualsIgnoreCase("Uno")) ? OutputFolderOf("uno")
            : OutputFolderOf("api");
        return Path.Combine(root, "sql");
    }

    /// <summary> The WinUI3 app's root namespace (App.xaml, MainWindow, GlobalUsings): <c>&lt;ProjectName&gt;.App</c> unless AppNamespace says otherwise. </summary>
    public string AppNamespace => Explicit("AppNamespace")
        ?? (ViewNamespace is { } views && views.EndsWith(".Views") ? views[..^".Views".Length] : (ProjectName ?? "MyApp") + ".App");

    /// <summary> The database the generated app talks to, for appsettings.json and the package reference: <c>SqlServer</c> (default), <c>PostgreSql</c> or <c>MySql</c>, the server (<c>localhost</c>),
    /// the database (the project name), the login (blank for SQL Server's Windows authentication). The password is never written: the context reads it from the environment. </summary>
    public SqlDialect DatabaseDialect => Explicit("DatabaseProvider")?.ToLowerInvariant() switch
    {
        "postgresql" or "postgres" or "pg" => SqlDialect.PostgreSql,
        "mysql" => SqlDialect.MySql,
        "sqlite" => SqlDialect.Sqlite,
        _ => SqlDialect.SqlServer
    };
    /// <summary> <c>MySqlFlavour</c>: <c>MariaDb</c> or <c>MySql</c> says which server is behind <c>DatabaseProvider=MySql</c>; null (blank or <c>Auto</c>) lets the schema reader's <c>SELECT VERSION()</c> decide
    /// (<see cref="DatabaseModel.UsesMariaDb"/>). </summary>
    public bool? MariaDbSetting => Explicit("MySqlFlavour")?.Trim().ToLowerInvariant() switch
    {
        "mariadb" => true,
        "mysql" => false,
        _ => null
    };

    /// <summary> The crate (package) name of the Rust API: <c>RustCrateName</c>, or the project name in snake_case (<c>invoice_system</c>). </summary>
    public string RustCrateName => Explicit("RustCrateName") ?? RustNames.Crate(ProjectName ?? "my_app");

    /// <summary> The port the Rust API listens on: <c>RustPort</c>, else <see cref="ApiPort"/>, so the front ends' proxies need no change. </summary>
    public int RustPort => int.TryParse(Explicit("RustPort"), out int port) ? port : ApiPort;

    public string DatabaseServer => Explicit("DatabaseServer") ?? "localhost";
    public string DatabaseName => Explicit("DatabaseName") ?? ProjectName ?? "MyDatabase";
    public string? DatabaseUser => Explicit("DatabaseUser");

    /// <summary> The port the API listens on (default 5080), the dev server's (React 5173, Angular 4200, Blazor 5190, the Uno app's browser head 5195) and the window title of a web app. </summary>
    public int ApiPort => int.TryParse(Explicit("ApiPort"), out int port) ? port : 5080;
    public int DevPort(string stack) => int.TryParse(Explicit("DevPort"), out int port) ? port
        : stack.EqualsIgnoreCase("Angular") ? 4200 : stack.EqualsIgnoreCase("Blazor") ? 5190 : stack.EqualsIgnoreCase("Uno") ? 5195 : 5173;
    public string ProjectTitle => Explicit("ProjectTitle") ?? WordBoundary().Replace(ProjectName ?? "My App", " ");

    /// <summary> The command a stack's build or test step runs after a generate (<c>BuildReact=npm run build</c>, <c>TestApi=dotnet test</c>); null when the project says nothing (the stack's
    /// default applies), an empty string or <c>none</c> to switch the step off. <paramref name="step"/> is <c>build</c> or <c>test</c>. </summary>
    public string? StepCommand(string step, string stack)
    {
        string key = (step.EqualsIgnoreCase("test") ? "Test" : "Build") + stack;
        return _values.FirstOrDefault(v => v.Key.EqualsIgnoreCase(key)).Value;
    }

    public string ApiFolder => Explicit("ApiFolder") ?? "api";
    public string ModelsFolder => Explicit("ModelsFolder") ?? "models";
    public string ServicesFolder => Explicit("ServicesFolder") ?? "services";
    public string ComponentsFolder => Explicit("ComponentsFolder") ?? "components";
    public string PagesFolder => Explicit("PagesFolder") ?? "pages";

    /// <summary> Money columns that can never be negative (<c>NonNegativeColumns=CreditLimit,Item.Cost</c>: a column name for every table, or <c>Table.Column</c> for one): their number box
    /// gets a minimum of 0. A column whose name says it counts stock or items (Quantity, Qty, OnHand, Reserved, Inventory) is never negative either, whatever the list says. </summary>
    public bool IsNonNegative(string table, string column) => (NumericClassifier.IsQuantityName(column) && !Stock.StockPlan.IsLedger(table, this)) || Items("NonNegativeColumns")
            .Any(entry => entry.EqualsIgnoreCase(column) || entry.EqualsIgnoreCase($"{table}.{column}"));

    /// <summary> Date columns that can never be later than today (<c>NotFutureDateColumns=BirthDate,Employee.HireDate</c>): the routines refuse a later date. The schema cannot say so. </summary>
    public bool IsNotFuture(string table, string column) => Lists("NotFutureDateColumns", table, column);

    /// <summary> Pairs of date columns where the second must not be earlier than the first (<c>DatePairs=FirstInvoice>LastInvoice,Project.Opened>Closed</c>: <c>Start>End</c>, or <c>Table.Start>End</c> for one table), added to the pairs the schema names. </summary>
    public string[] DatePairs => Items("DatePairs");

    /// <summary> Tables, end columns or <c>Table.End</c> columns the generator does not hold to a start date, whatever the names or a CHECK say (<c>NoDatePairs=Sabbatical,Project.Closed</c>). </summary>
    public string[] NoDatePairs => Items("NoDatePairs");

    /// <summary> Text columns named like an email address, a phone number or a URL that hold something else (<c>PlainTextColumns=EmailTemplate,Site.PhoneNotes</c>): they are not checked for that shape. </summary>
    public bool IsPlainText(string table, string column) => Lists("PlainTextColumns", table, column);

    /// <summary> Columns whose name says credential (a Token, a Secret) but that hold a reference people enter and see, such as a payment gateway's token (<c>NotCredentialColumns=GatewayToken</c>, or <c>CustomerPaymentCard.GatewayToken</c> for one table): they are shown and edited like any other text. </summary>
    public bool IsNotCredential(string table, string column) => Lists("NotCredentialColumns", table, column);

    /// <summary> Text columns the project says hold an email address (<c>EmailColumns=Contact,Site.OwnerMail</c>) whatever their name: they are checked and edited as one. </summary>
    public bool IsEmail(string table, string column) => Lists("EmailColumns", table, column);

    /// <summary> Text columns the project says hold a web address (<c>UrlColumns=Homepage,Site.Web</c>) whatever their name. </summary>
    public bool IsUrl(string table, string column) => Lists("UrlColumns", table, column);

    /// <summary> Yes/no columns the desktop forms show as a toggle switch (<c>ToggleSwitchColumns=IsActive,Item.InStock</c>) instead of a check box. </summary>
    public bool IsToggleSwitch(string table, string column) => Lists("ToggleSwitchColumns", table, column);
    /// <summary> Columns with a short list of choices (up to <see cref="MaxRadioChoices"/>) that the desktop forms show as radio buttons (<c>RadioButtonColumns=Priority,Task.Status</c>) instead of a drop-down. </summary>
    public bool IsRadioButtons(string table, string column) => Lists("RadioButtonColumns", table, column);
    public const int MaxRadioChoices = 4;

    private bool Lists(string key, string table, string column) => Items(key)
            .Any(entry => entry.EqualsIgnoreCase(column) || entry.EqualsIgnoreCase($"{table}.{column}"));

    public string? ViewsFolder => Explicit("ViewsFolder");
    public string? ViewModelsFolder => Explicit("ViewModelsFolder");

    /// <summary> Extra namespaces every generated file must "using". Null (no project) keeps the template's own list. </summary>
    public string[]? Usings => List("Usings");
    /// <summary> Tables whose Add/Edit dialog is a <Table>DetailMasterDialog (WinUI3_DetailMasterScreen) instead of the
    /// plain <Table>DetailDialog: a list screen and a parent's child grid open the one that exists. </summary>
    public string[]? DetailMasterTables => List("DetailMasterTables");

    /// <summary> Tables whose foreign key columns a generated TypeScript form hides (a system or display table the
    /// person never picks from). Null: no project, the template keeps its own. A chosen project that lists none hides none. </summary>
    public string[]? HiddenParents => List("HiddenParents");

    /// <summary> Table -> TypeScript model file name, for the tables whose model file is NOT named by the usual
    /// convention (the table's base name, lower-cased, which is also what TS_Model writes). Written in the project file
    /// as <c>ModelFileOverrides=DepartmentTeam=department,ProjectTask=project</c>. Null: no project, the template keeps
    /// its own map. A chosen project that lists none uses the convention for every table. </summary>
    public Dictionary<string, string>? ModelFileOverrides
    {
        get
        {
            if (ProjectName is null)
                return null;
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string pair in List("ModelFileOverrides") ?? [])
            {
                int equals = pair.IndexOf('=');
                if (equals > 0 && equals < pair.Length - 1)
                    map[pair[..equals].Trim()] = pair[(equals + 1)..].Trim();
            }
            return map;
        }
    }

    /// <summary> The heading of a child grid inside a master dialog, when the table's own name does not say what the rows mean. Written in the project file as
    /// <c>ChildGridTitles=Customer.CustomerItem=Item Purchase History,Item.CustomerItem=Who Purchased?</c> (parent table, a dot, child table, an equals sign, the title):
    /// the same junction-like table reads differently under each parent. Returns the fallback when no title is set. </summary>
    public string ChildGridTitle(string parentTable, string childTable, string fallback)
    {
        foreach (string pair in List("ChildGridTitles") ?? [])
        {
            int equals = pair.IndexOf('=');
            if (equals > 0 && equals < pair.Length - 1 && pair[..equals].Trim().EqualsIgnoreCase($"{parentTable}.{childTable}"))
                return pair[(equals + 1)..].Trim();
        }
        return fallback;
    }

    /// <summary> Base class of a generated entity; null keeps the template's own ("BaseEntity"). </summary>
    public string? BaseEntity => Explicit("BaseEntity");
    /// <summary> Base class of a generated entity for a Name + IsActive table; null keeps the template's own. </summary>
    public string? BaseNameActiveEntity => Explicit("BaseNameActiveEntity");

    /// <summary> The same question as <see cref="IsEnumTable(string, LookupShape)"/> asked of a whole table model. </summary>
    public bool? IsEnumTable(TableModel model) => IsEnumTable(model.TableName, model.LookupShape);
    /// <summary> ...and of the table a foreign key points at. </summary>
    public bool? IsEnumTable(ForeignKeyModel foreignKey) => IsEnumTable(foreignKey.ReferencedTable, foreignKey.ReferencedLookupShape);

    /// <summary> The whole-number limits a number box for this column should enforce: what its name suggests (a year runs from
    /// MinYear to MaxYear, a month 1-12, a percentage 0-100, a count or sequence from 0), always inside the limits of its SQL
    /// type. Null for a column that is not a whole number. </summary>
    public NumericRange? RangeFor(ColumnModel column) => column.RangeWith(MinYear, MaxYear);

    /// <summary> How many characters wide a number box for a whole-number column needs when its values are short (a month, a year, a percentage, a tinyint or smallint): the digits of its longest limit and room
    /// for the spin buttons. Null for a column whose values can be long, which keeps the form's own box width. </summary>
    public int? NumberBoxCharacters(ColumnModel column)
    {
        if (RangeFor(column) is not { } range)
            return null;
        int digits = Math.Max(range.Min.ToString().Length, range.Max.ToString().Length);
        return digits <= MaxShortNumberDigits ? digits + NumberBoxSpinnerCharacters : null;
    }

    private const int MaxShortNumberDigits = 6;
    private const int NumberBoxSpinnerCharacters = 5;

    /// <summary> The limits a money box (a currency column that is not a whole number) puts on its value: what the column's CHECK constraint says (<c>CHECK (credit_limit &gt;= 0)</c>), and a minimum of
    /// 0 for a column the project lists in <c>NonNegativeColumns</c> (for a database whose schema does not say so). Null for no limit. </summary>
    public (double? Min, double? Max) MoneyLimits(string table, ColumnModel column)
    {
        double? min = column.Check?.Min, max = column.Check?.Max;
        if (NumericClassifier.TypeLimitToCheck(column) is { } most)
        {
            min = min is null ? -most : Math.Max(min.Value, -most);
            max = max is null ? most : Math.Min(max.Value, most);
        }
        if (IsNonNegative(table, column.Name))
            min = min is null ? 0 : Math.Max(min.Value, 0);
        return (min, max);
    }

    private static string Number(double value) => value.ToString("0.########", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary> <see cref="MoneyLimits"/> as XAML attributes (<c>Minimum="0" Maximum="100" </c>, with a trailing space), or empty. </summary>
    public string MoneyLimitAttributes(string table, ColumnModel column)
    {
        var (min, max) = MoneyLimits(table, column);
        return (min is { } lo ? $"Minimum=\"{Number(lo)}\" " : "") + (max is { } hi ? $"Maximum=\"{Number(hi)}\" " : "");
    }

    /// <summary> <see cref="MoneyLimits"/> as html input attributes (<c> min="0" max="100"</c>, with a leading space), or empty. </summary>
    public string MoneyLimitHtml(string table, ColumnModel column)
    {
        var (min, max) = MoneyLimits(table, column);
        return (min is { } lo ? $" min=\"{Number(lo)}\"" : "") + (max is { } hi ? $" max=\"{Number(hi)}\"" : "");
    }

    /// <summary> The most columns a generated grid shows: <c>MaxGridColumns</c>, or <see cref="GridColumns.DefaultMaxColumns"/>; a value below 1 is ignored. </summary>
    public int MaxGridColumns => int.TryParse(Explicit("MaxGridColumns"), out int max) && max >= 1 ? max : GridColumns.DefaultMaxColumns;

    /// <summary> The ISO 4217 code (USD, EUR, ...) a currency number box formats with. </summary>
    public string CurrencyCode => Explicit("CurrencyCode")?.ToUpperInvariant() ?? "USD";

    /// <summary> What the Blazor pages print before an amount: <c>$</c> for dollars, else the code and a space (<c>EUR </c>). </summary>
    public string CurrencySymbol => CurrencyCode == "USD" ? "$" : CurrencyCode + " ";

    public const int DefaultEnumMaxRows = 25;

    /// <summary> A lookup table with more rows than this is not treated as an enum, however small its shape. </summary>
    /// <summary> A table whose name ends in one of these (and has an integer key and a text column) is treated as an enum
    /// even when its shape is not a bare lookup table -- the default suits names like LeaveType and MeterTypeCodes. </summary>
    public string[] EnumNameSuffixes =>
        Explicit("EnumNameSuffixes") is not null ? List("EnumNameSuffixes")! : ["Type", "Types", "Code", "Codes", "Status", "Kind"];

    private bool NameSaysEnum(string table) =>
        EnumNameSuffixes.Any(s => table.Length > s.Length && table.EndsWithIgnoreCase(s));

    public int EnumMaxRows => int.TryParse(Explicit("EnumMaxRows"), out int rows) ? rows : DefaultEnumMaxRows;

    public const int DefaultTypeAheadRows = 1000;

    /// <summary> A parent with more rows than this is picked by typing (a type-ahead) instead of from a drop-down of every row; 0 turns the automatic choice off. </summary>
    public int TypeAheadRows => int.TryParse(Explicit("TypeAheadRows"), out int rows) && rows >= 0 ? rows : DefaultTypeAheadRows;

    /// <summary> The parents the project always picks by typing, whatever their row count. </summary>
    public string[] TypeAheadParents => Explicit("TypeAheadParents") is null ? [] : List("TypeAheadParents")!;

    /// <summary> A foreign key to this table is picked by typing: the project lists the table, or its rows (as read from the database) are more than <see cref="TypeAheadRows"/>,
    /// or no rows were read and the table is not a lookup. A schema-only database says nothing about how large the table is where the app runs. </summary>
    public bool TypeAheadFor(string table, LookupShape shape) =>
        TypeAheadParents.Contains(table, StringComparer.OrdinalIgnoreCase)
        || (TypeAheadRows > 0 && (shape.RowCount > TypeAheadRows || (shape is { RowsCounted: true, RowCount: 0 } && !IsLookupByDesign(table, shape))));

    private bool IsLookupByDesign(string table, LookupShape shape) =>
        shape.LooksLikeLookup || IsActiveChoice(table) || (shape.HasIntKeyAndText && NameSaysEnum(table));

    /// <summary> The tables listed in the project file as enums, or null when it does not list any (then the schema
    /// decides, see <see cref="IsEnumTable"/>). </summary>
    public string[]? EnumTables => Explicit("EnumTables") is null ? null
        : List("EnumTables") is { Length: 1 } one && one[0].EqualsIgnoreCase("none") ? [] : List("EnumTables");

    /// <summary> Whether <paramref name="table"/> is one of this project's enum tables -- the ones with no entity,
    /// repository or API of their own. Null when no project is chosen (the caller keeps its own built-in list). A
    /// project's own EnumTables list wins; without one, a table is an enum when its schema looks like a lookup table
    /// (or its name ends in one of <see cref="EnumNameSuffixes"/> and it has an integer key and a text column) and it has
    /// at most <see cref="EnumMaxRows"/> rows. </summary>
    public bool? IsEnumTable(string table, LookupShape shape)
    {
        if (ProjectName is null)
            return null;
        if (EnumTables is { } listed)
            return listed.Contains(table, StringComparer.OrdinalIgnoreCase);
        // the postal codes and their places are looked up by the routes of PostalCodeTables, so they keep their entities
        if (PostalCodeTables.Length > 0 && Settings.SettingParts.Items(PostalCodeTables).Any(p => p.Take(2).Contains(table, StringComparer.OrdinalIgnoreCase)))
            return false;
        // an enum's members are the table's rows, so an empty table stays an ordinary table until it is loaded
        return shape.RowCount is > 0 && shape.RowCount <= EnumMaxRows && (shape.LooksLikeLookup || (shape.HasIntKeyAndText && NameSaysEnum(table)));
    }

    // Each of the four questions the templates ask about an enum table has its own optional list in the project file
    // (it wins for that question alone); otherwise they all share IsEnumTable's answer.
    private bool? Resolve(string key, string table, LookupShape shape) =>
        ProjectName is null ? null
        : Explicit(key) is not null ? List(key)!.Contains(table, StringComparer.OrdinalIgnoreCase)
        : IsEnumTable(table, shape);

    /// <summary> No API / TypeScript model or screen for this table. Null: no project, use the template's own list. </summary>
    public bool? NoApi(string table, LookupShape shape) => IsApprovalSide(table) || IsSubscriptionManaged(table) || FeatureFlagTables.IsFeatureTable(this, table) || FeatureFlagTables.IsPlanLinkTable(this, table) || TokenPlan.IsListed(table, this) || UsagePlan.IsListed(table, this) || UsagePlan.IsRollupTable(table, this) ? true : Resolve("NoApiTables", table, shape);

    /// <summary> The plan, plan limit and subscription tables (<c>PlanTable</c>, <c>PlanLimitTable</c>, <c>SubscriptionTable</c>): they get no ordinary API, since a list and edit screen would let a tenant's administrator change a plan, a limit or
    /// their own subscription. The subscription routes (<see cref="SubscriptionFeature"/>) are the only way to read or change them. </summary>
    public bool IsSubscriptionManaged(string table) => SubscriptionTable is not null
        && new[] { SubscriptionTable, PlanTable, PlanLimitTable }.Any(s => s is not null && s.Split(':', 2)[0].Trim().EqualsIgnoreCase(table));

    /// <summary> The side table of a RowApprovals table: only the approval routes write it, so it never gets an API of its own (that would let a caller skip the four eyes). </summary>
    public bool IsApprovalSide(string table) => RowApprovals.Any(t => ApprovalPlan.SideName(t).EqualsIgnoreCase(table));
    /// <summary> No repository (and no API class) for this table. </summary>
    public bool? NoRepository(string table, LookupShape shape) => Resolve("NoRepositoryTables", table, shape);
    /// <summary> No navigation property to this table on the entity or TypeScript model that references it. </summary>
    public bool? NoNavigation(string table, LookupShape shape) => Resolve("NoNavigationTables", table, shape);
    /// <summary> A foreign key to this table is a plain number box rather than a drop-down of its rows. </summary>
    public bool? NoLookup(string table, LookupShape shape) => Resolve("NoLookupParents", table, shape);

    /// <summary> <see cref="NoApi"/> as a plain yes / no: a table that no project setting or lookup shape excludes has an API. </summary>
    public bool NoApiFor(string table, LookupShape shape) => NoApi(table, shape) ?? false;
    /// <summary> <see cref="NoRepository"/> as a plain yes / no. </summary>
    public bool NoRepositoryFor(string table, LookupShape shape) => NoRepository(table, shape) ?? false;
    /// <summary> <see cref="NoNavigation"/> as a plain yes / no. </summary>
    public bool NoNavigationFor(string table, LookupShape shape) => NoNavigation(table, shape) ?? false;
    /// <summary> <see cref="NoLookup"/> as a plain yes / no. </summary>
    public bool NoLookupFor(string table, LookupShape shape) => NoLookup(table, shape) ?? false;

    /// <summary> The file (without its extension) of the TypeScript model that holds this table's interface: the project's <c>ModelFileOverrides</c> entry, else <paramref name="conventionalFile"/>. </summary>
    public string ModelFileOf(string table, string conventionalFile) => ModelFileOverrides is { } map && map.TryGetValue(table, out var file) ? file : conventionalFile;
    [System.Text.RegularExpressions.GeneratedRegex("(?<=[a-z0-9])(?=[A-Z])")]
    private static partial System.Text.RegularExpressions.Regex WordBoundary();
}
