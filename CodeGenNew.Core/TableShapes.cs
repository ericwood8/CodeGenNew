using System.Runtime.CompilerServices;
using CodeGenNew.Core.Api;
using CodeGenNew.Core.Content;
using CodeGenNew.Core.Manufacturer;
using CodeGenNew.Core.OrderQuantity;
using CodeGenNew.Core.Packing;
using CodeGenNew.Core.Quoting;
using CodeGenNew.Core.Traceability;
using CodeGenNew.Core.Party;
using CodeGenNew.Core.Payment;
using CodeGenNew.Core.Price;
using CodeGenNew.Core.Rate;
using CodeGenNew.Core.Shipping;
using CodeGenNew.Core.Stock;
using CodeGenNew.Core.Tax;
using CodeGenNew.Core.Tenant;
using CodeGenNew.Core.Units;
using CodeGenNew.Core.Usage;

namespace CodeGenNew.Core;

/// <summary> What one table is, for the project's settings: one shape object for each shape the table has (soft delete, queue, log, tree, effective dated, Name and IsActive, owned by a tenant, junction), asked of the
/// planner that holds the rule. A table may have several at once. Each shape is worked out the first time it is asked for and kept; nothing is worked out for a shape nobody asks about. </summary>
public sealed class TableShapes
{
    private readonly TableModel _table;
    private readonly ProjectSettings _project;
    private readonly DatabaseModel? _database;
    private readonly Dictionary<Type, object?> _kept = [];

    private TableShapes(TableModel table, ProjectSettings project, DatabaseModel? database)
    {
        _table = table;
        _project = project;
        _database = database;
    }

    /// <summary> The shapes of <paramref name="table"/> for the project's settings. The shapes that need another table (the membership of a tenant, an approval and its side table) need the <paramref name="database"/>; asking for one without it is an error. </summary>
    public static TableShapes For(TableModel table, ProjectSettings project, DatabaseModel? database = null)
    {
        var byTable = Made.GetValue(project, _ => new ConditionalWeakTable<TableModel, TableShapes>());
        if (byTable.TryGetValue(table, out var made) && (database is null || made._database is not null))
            return made;
        var shapes = new TableShapes(table, project, database);
        byTable.Remove(table);
        byTable.Add(table, shapes);
        return shapes;
    }

    // one set of shapes per table and project object, so every writer that asks gets the answer the first one worked out
    private static readonly ConditionalWeakTable<ProjectSettings, ConditionalWeakTable<TableModel, TableShapes>> Made = new();

    /// <summary> The tenant column of the table and the tenant table it points at, or null when the project has no tenants or the table is not owned by one. </summary>
    public TenantOwnedShape? Tenant => Shape<TenantOwnedShape>();

    /// <summary> The table as a work queue, a soft deleted table, a tree, an effective dated table, a log or a table with a Name and an IsActive column; null when it is not. </summary>
    public QueueShape? Queue => Shape<QueueShape>();

    /// <summary> The table as an inbound event landing table; null when it is not. </summary>
    public InboundShape? Inbound => Shape<InboundShape>();
    public TokenShape? Token => Shape<TokenShape>();
    public UsageShape? Usage => Shape<UsageShape>();
    public SoftDeleteShape? SoftDelete => Shape<SoftDeleteShape>();
    public TreeShape? Tree => Shape<TreeShape>();
    public ContentShape? Content => Shape<ContentShape>();
    public AssetShape? Asset => Shape<AssetShape>();
    public EffectiveShape? Effective => Shape<EffectiveShape>();
    public DefaultRowShape? DefaultRow => Shape<DefaultRowShape>();
    public ExtensionShape? Extension => Shape<ExtensionShape>();

    /// <summary> The table as a document line that carries the rate of its tax category (<c>TaxLines</c>); null when it is not, or when the generator has not remembered the database of the run. </summary>
    public TaxLineShape? TaxLine => Shape<TaxLineShape>();
    /// <summary> The table as the price rows of a price list (<c>PriceListTables</c>); null when it is not, or when the generator has not remembered the database of the run. </summary>
    public PriceListShape? PriceList => Shape<PriceListShape>();

    /// <summary> The table as a bank account whose IBAN, or account and routing number, are checked (<c>BankAccountTables</c>); null when it is not, or when the generator has not remembered the database of the run. </summary>
    public BankAccountShape? BankAccount => Shape<BankAccountShape>();

    /// <summary> The table as the installments of a document (<c>InstallmentTables</c>); null when it is not, or when the generator has not remembered the database of the run. </summary>
    public InstallmentShape? Installment => Shape<InstallmentShape>();

    /// <summary> The table as payment means whose due date is worked out from payment terms (<c>PaymentTermsTables</c>); null when it is not, or when the generator has not remembered the database of the run. </summary>
    public DueDateShape? DueDate => Shape<DueDateShape>();
    public LedgerShape? Ledger => Shape<LedgerShape>();

    /// <summary> The table as a stock level table of <c>StockTables</c> or <c>StockLocationTables</c> (its saves and deletes may not change the quantities); null when it is not. Stock per location has <c>Place</c> set. </summary>
    public StockShape? StockLevel => Shape<StockShape>();

    /// <summary> The table as the ledger of a stock table (<c>StockTables</c> or <c>StockLocationTables</c>): the table that carries the stock routes; null when it is not. </summary>
    public StockLedgerOf? StockLedger => Shape<StockLedgerOf>();

    /// <summary> The table as the shipment table of <c>ShipmentTables</c> (it carries the shipping routes); null when it is not. </summary>
    public ShipmentShape? Shipment => Shape<ShipmentShape>();

    /// <summary> The table as the unit table of <c>PackingTables</c> (it carries the roll-up, check and packing list routes); null when it is not. </summary>
    public PackingShape? PackingUnit => Shape<PackingShape>();

    /// <summary> The table as the content table of <c>PackingTables</c> (what a unit holds); null when it is not. </summary>
    public PackingContentOf? PackingContent => Shape<PackingContentOf>();

    /// <summary> The table as the lot table of <c>LotTables</c> (it carries the trace and pick routes); null when it is not. </summary>
    public LotShape? Lot => Shape<LotShape>();

    /// <summary> The table as the serial number table of <c>LotTables</c> (a serial must name a lot of its own item); null when it is not. </summary>
    public LotSerialOf? LotSerial => Shape<LotSerialOf>();

    /// <summary> The table as the related items table of <c>RelationTables</c>; null when it is not. </summary>
    public RelationShape? Relation => Shape<RelationShape>();

    /// <summary> The table as the category table of <c>ClassificationTables</c> (it carries the classified route); null when it is not. </summary>
    public ClassifyShape? Category => Shape<ClassifyShape>();

    /// <summary> The table as the pack level table of <c>UnitTables</c> (it carries the convert route); null when it is not. </summary>
    public UnitShape? Unit => Shape<UnitShape>();

    /// <summary> The table as the quote table of <c>QuoteTables</c> (seller side) or the quotation table of <c>RfqTables</c> (buyer side); it carries the accept, revise and expire-due routes. </summary>
    public QuoteShape? Quote => Shape<QuoteShape>();

    /// <summary> The table as the line table of a quote: a write is refused once its quote is accepted or superseded. </summary>
    public QuoteLineOf? QuoteLine => Shape<QuoteLineOf>();

    /// <summary> The table as the request for quotation of <c>RfqTables</c> (buyer side): it carries the compare route. </summary>
    public RfqShape? Rfq => Shape<RfqShape>();

    /// <summary> The table as the identifier table of <c>IdentifierTables</c> (it carries the lookup route); null when it is not. </summary>
    public IdentifierShape? Identifier => Shape<IdentifierShape>();

    /// <summary> The table as the table of price lists that a price table (<c>PriceListTables</c>) points at; null when it is not. </summary>
    public PriceListHeadShape? PriceListHead => Shape<PriceListHeadShape>();

    public LogShape? Log => Shape<LogShape>();
    public NameActiveShape? NameActive => Shape<NameActiveShape>();

    /// <summary> The table as a table of exchange rates (<c>RateTables</c>); null when it is not. </summary>
    public RateShape? Rate => Shape<RateShape>();

    /// <summary> The table as one the project keeps a single row of (<c>SingleRowTables</c>), shown as a form. </summary>
    public SingleRowShape? SingleRow => Shape<SingleRowShape>();

    /// <summary> The table as one the database versions itself (<c>TemporalTables</c>). </summary>
    public TemporalShape? Temporal => Shape<TemporalShape>();

    /// <summary> The table as one whose key comes from the key-sequence table (<c>KeySequenceTables</c>). </summary>
    public KeySequenceShape? KeySequence => Shape<KeySequenceShape>();

    // the shapes below read other tables, so they need the database

    /// <summary> The table as a child that copies columns of its parents when a row is saved (<c>SnapshotColumns</c>). </summary>
    public SnapshotShape? Snapshot => Shape<SnapshotShape>();

    /// <summary> The table as a document that keeps the exchange rate it was written with (<c>RateDocuments</c>). </summary>
    public RateDocumentShape? RateDocument => Shape<RateDocumentShape>();

    /// <summary> The table as a party table, the one that has identifiers (<c>PartyTables</c>). </summary>
    public PartyRootShape? PartyRoot => Shape<PartyRootShape>();

    /// <summary> The table as the identifier table of a party table (<c>PartyTables</c>). </summary>
    public PartyIdentifierShape? PartyIdentifiers => Shape<PartyIdentifierShape>();

    /// <summary> The table as a product table addressed by manufacturer code and catalog number (<c>ManufacturerNumberTables</c>). </summary>
    public ManufacturerNumberShape? ManufacturerNumbers => Shape<ManufacturerNumberShape>();

    /// <summary> The table as the table of old and alternate numbers of such a product table. </summary>
    public ManufacturerNumberListShape? ManufacturerNumberList => Shape<ManufacturerNumberListShape>();

    /// <summary> The table as a line table whose quantity follows its product's order rule (<c>OrderQuantityTables</c>). </summary>
    public OrderQuantityShape? OrderQuantity => Shape<OrderQuantityShape>();

    /// <summary> The table as the product table that holds the order rule of such a line table. </summary>
    public OrderRuleProductShape? OrderRuleProduct => Shape<OrderRuleProductShape>();

    /// <summary> The table as the cart of <c>CartTable</c> or its line table. </summary>
    public CartTableShape? CartTable => Shape<CartTableShape>();

    /// <summary> The table as a saved list table or its item table (<c>SavedListTables</c>). </summary>
    public SavedListTableShape? SavedList => Shape<SavedListTableShape>();

    /// <summary> The table as the product table of a catalog (<c>FacetTables</c>): the routes and screens of its facets, category chips, compare, suggest, product page and storefront home. </summary>
    public CatalogProductShape? CatalogProduct => Shape<CatalogProductShape>();

    /// <summary> The table as the attribute table of a catalog (<c>FacetTables</c>): the name and value rows read back as facets. </summary>
    public CatalogAttributeShape? CatalogAttribute => Shape<CatalogAttributeShape>();

    /// <summary> The table as the category tree of a catalog's product table (<c>FacetListControls</c>): the chips, the menu and the path of a product page. </summary>
    public CatalogCategoryShape? CatalogCategory => Shape<CatalogCategoryShape>();

    /// <summary> The table as the documents of the products of a catalog (<c>ProductDocuments</c>): spec sheets and guides listed on the product page. </summary>
    public CatalogDocumentShape? CatalogDocument => Shape<CatalogDocumentShape>();

    /// <summary> The table as the lines whose quantity makes a product popular on the storefront home (<c>PopularFrom</c>). </summary>
    public CatalogPopularShape? CatalogPopular => Shape<CatalogPopularShape>();

    /// <summary> The table as the order table a guest tracks (<c>OrderTrackEmail</c>). </summary>
    public OrderTrackedShape? OrderTracked => Shape<OrderTrackedShape>();

    /// <summary> The table as the customer table whose email a guest gives to track an order (<c>OrderTrackEmail</c>). </summary>
    public OrderTrackCustomerShape? OrderTrackCustomer => Shape<OrderTrackCustomerShape>();

    /// <summary> The table as a polymorphic link table: a type and an id that name a row of any of several tables (<c>PolymorphicLinks</c>). </summary>
    public LinkShape? Link => Shape<LinkShape>();

    /// <summary> The table as one a polymorphic link table may name. </summary>
    public LinkedShape? Linked => Shape<LinkedShape>();

    /// <summary> The table as one a script keeps small by moving or deleting old rows (<c>ArchiveTables</c>). </summary>
    public ArchiveJob? Archive => Shape<ArchiveJob>();

    /// <summary> The table as one a script splits into a partition for each month (<c>PartitionTables</c>). </summary>
    public PartitionJob? Partition => Shape<PartitionJob>();

    /// <summary> The table as the category table of a tax line table (<c>TaxLines</c>). </summary>
    public TaxCategoryShape? TaxCategory => Shape<TaxCategoryShape>();

    /// <summary> The table as one of the four tables of roles and permissions (<c>PermissionTables</c>). </summary>
    public PermissionTableShape? Permission => Shape<PermissionTableShape>();

    /// <summary> The table as the flag table or the override table of feature flags (<c>FeatureTables</c>). </summary>
    public FeatureTableShape? Feature => Shape<FeatureTableShape>();

    /// <summary> The table as the subscription table of a tenant (<c>SubscriptionTable</c>). </summary>
    public SubscriptionModel? Subscription => Shape<SubscriptionModel>();

    /// <summary> The table as the plan table of the subscriptions (<c>PlanTable</c>). </summary>
    public SubscriptionPlanShape? SubscriptionPlan => Shape<SubscriptionPlanShape>();

    /// <summary> The table as the table of what each plan allows (<c>PlanLimitTable</c>). </summary>
    public PlanLimitModel? PlanLimit => Shape<PlanLimitModel>();

    /// <summary> The plan of the table when it is the user table and the settings fit it. </summary>
    public UserTableShape? User => Shape<UserTableShape>();

    /// <summary> The column that says which person owns a row of the table, or null. </summary>
    public ColumnModel? Owner => Shape<OwnerColumnShape>()?.Column;

    /// <summary> The parent that says which person owns a row of the table (an owner through a link), or null. </summary>
    public OwnerLinkShape? OwnerThrough => Shape<OwnerLinkShape>();

    /// <summary> The table's shape of type <typeparamref name="T"/>, or null when the table does not have it. </summary>
    public T? Shape<T>() where T : class
    {
        return (T?)ShapeOf(typeof(T));
    }

    private static readonly Type[] Known = [typeof(SoftDeleteShape), typeof(QueueShape), typeof(InboundShape), typeof(TokenShape), typeof(UsageShape), typeof(LogShape), typeof(TreeShape), typeof(ContentShape), typeof(AssetShape), typeof(EffectiveShape), typeof(DefaultRowShape), typeof(ExtensionShape), typeof(TaxLineShape), typeof(NameActiveShape), typeof(TenantOwnedShape), typeof(JunctionShape), typeof(UserTableShape), typeof(OwnerLinkShape), typeof(OwnerColumnShape), typeof(TenantTableShape),
        typeof(RateShape), typeof(ShipmentShape), typeof(PackingShape), typeof(PackingContentOf), typeof(LotShape), typeof(LotSerialOf), typeof(IdentifierShape), typeof(RelationShape), typeof(ClassifyShape), typeof(UnitShape), typeof(QuoteShape), typeof(QuoteLineOf), typeof(RfqShape), typeof(PriceListShape), typeof(PriceListHeadShape), typeof(SingleRowShape), typeof(TemporalShape), typeof(KeySequenceShape),
        typeof(BankAccountShape), typeof(InstallmentShape), typeof(DueDateShape), typeof(LedgerShape), typeof(StockShape), typeof(StockLedgerOf)];
    private static readonly Type[] NeedDatabase = [typeof(TenantMembershipShape), typeof(ApprovalTableShape), typeof(ApprovalSide), typeof(SnapshotShape), typeof(RateDocumentShape), typeof(PartyRootShape), typeof(PartyIdentifierShape), typeof(ManufacturerNumberShape), typeof(ManufacturerNumberListShape), typeof(OrderQuantityShape), typeof(OrderRuleProductShape), typeof(CartTableShape), typeof(SavedListTableShape), typeof(CatalogProductShape), typeof(CatalogAttributeShape), typeof(CatalogCategoryShape), typeof(CatalogDocumentShape), typeof(CatalogPopularShape), typeof(OrderTrackedShape), typeof(OrderTrackCustomerShape),
        typeof(LinkShape), typeof(LinkedShape), typeof(ArchiveJob), typeof(PartitionJob), typeof(TaxCategoryShape), typeof(PermissionTableShape), typeof(FeatureTableShape), typeof(SubscriptionModel), typeof(SubscriptionPlanShape),
        typeof(PlanLimitModel)];

    /// <summary> Every shape the table has, in a fixed order; a table with none gives an empty list. </summary>
    public IReadOnlyList<object> All => (_database is null ? Known : [.. Known, .. NeedDatabase]).Select(t => ShapeOf(t)).OfType<object>().ToList();

    private object? ShapeOf(Type type)
    {
        if (!_kept.TryGetValue(type, out object? shape))
        {
            shape = Work(type);
            _kept[type] = shape;
        }
        return shape;
    }

    /// <summary> True when the table has a shape of type <typeparamref name="T"/>. </summary>
    public bool Has<T>() where T : class => Shape<T>() is not null;

    private object? Work(Type shape)
    {
        if (shape == typeof(SoftDeleteShape)) return SoftDeletePlan.For(_table, _project);
        if (shape == typeof(QueueShape)) return QueuePlan.For(_table, _project);
        if (shape == typeof(InboundShape)) return InboundPlan.For(_table, _project);
        if (shape == typeof(TokenShape)) return TokenPlan.For(_table, _project);
        if (shape == typeof(UsageShape)) return UsagePlan.For(_table, _project);
        if (shape == typeof(LogShape)) return LogTablePlan.For(_table, _project);
        if (shape == typeof(TreeShape)) return TreePlan.For(_table, _project);
        if (shape == typeof(ContentShape)) return ContentPlan.For(_table, _project);
        if (shape == typeof(AssetShape)) return AssetPlan.For(_table, _project);
        if (shape == typeof(EffectiveShape)) return EffectiveDatePlan.For(_table, _project);
        if (shape == typeof(DefaultRowShape)) return DefaultRowPlan.For(_table, _project);
        if (shape == typeof(ExtensionShape)) return ExtensionPlan.For(_table, _project);
        if (shape == typeof(PriceListShape)) return _database is null ? PriceListPlan.For(_table, _project) : PriceListPlan.For(_table, _project, _database);
        if (shape == typeof(BankAccountShape)) return _database is null ? PaymentPlan.BankFor(_table, _project) : PaymentPlan.BankFor(_table, _project, _database);
        if (shape == typeof(InstallmentShape)) return _database is null ? PaymentPlan.InstallmentFor(_table, _project) : PaymentPlan.InstallmentFor(_table, _project, _database);
        if (shape == typeof(StockShape)) return _database is null ? StockPlan.ForLevel(_table, _project) : StockPlan.ForLevel(_table, _project, _database);
        if (shape == typeof(StockLedgerOf)) return (_database is null ? StockPlan.ForLedger(_table, _project) : StockPlan.ForLedger(_table, _project, _database)) is { } stock ? new StockLedgerOf(stock) : null;
        if (shape == typeof(PackingShape)) return _database is null ? PackingPlan.ForUnit(_table, _project) : PackingPlan.ForUnit(_table, _project, _database);
        if (shape == typeof(PackingContentOf)) return (_database is null ? PackingPlan.ForContent(_table, _project) : PackingPlan.ForContent(_table, _project, _database)) is { } packed ? new PackingContentOf(packed) : null;
        if (shape == typeof(LotShape)) return _database is null ? TracePlan.ForLot(_table, _project) : TracePlan.ForLot(_table, _project, _database);
        if (shape == typeof(LotSerialOf)) return (_database is null ? TracePlan.ForSerial(_table, _project) : TracePlan.ForSerial(_table, _project, _database)) is { } lots ? new LotSerialOf(lots) : null;
        if (shape == typeof(RelationShape)) return _database is null ? ClassifyPlan.ForRelation(_table, _project) : ClassifyPlan.ForRelation(_table, _project, _database);
        if (shape == typeof(ClassifyShape)) return _database is null ? ClassifyPlan.ForCategory(_table, _project) : ClassifyPlan.ForCategory(_table, _project, _database);
        if (shape == typeof(UnitShape)) return _database is null ? UnitPlan.For(_table, _project) : UnitPlan.For(_table, _project, _database);
        if (shape == typeof(QuoteShape)) return _database is null ? QuotePlan.ForQuote(_table, _project) : QuotePlan.ForQuote(_table, _project, _database);
        if (shape == typeof(QuoteLineOf)) return _database is null ? QuotePlan.ForLine(_table, _project) : QuotePlan.ForLine(_table, _project, _database);
        if (shape == typeof(RfqShape)) return _database is null ? QuotePlan.ForRequest(_table, _project) : QuotePlan.ForRequest(_table, _project, _database);
        if (shape == typeof(IdentifierShape)) return _database is null ? TracePlan.ForIdentifier(_table, _project) : TracePlan.ForIdentifier(_table, _project, _database);
        if (shape == typeof(ShipmentShape)) return _database is null ? ShipmentPlan.ForShipment(_table, _project) : ShipmentPlan.ForShipment(_table, _project, _database);
        if (shape == typeof(LedgerShape)) return _database is null ? LedgerPlan.For(_table, _project) : LedgerPlan.For(_table, _project, _database);
        if (shape == typeof(DueDateShape)) return _database is null ? PaymentPlan.DueFor(_table, _project) : PaymentPlan.DueFor(_table, _project, _database);
        if (shape == typeof(PriceListHeadShape)) return (_database ?? RatePlan.Remembered(_project)) is { } known ? PriceListPlan.HeadOf(_table, _project, known) is { } priced ? new PriceListHeadShape(priced) : null : null;
        if (shape == typeof(TaxLineShape)) return _database is null ? TaxLinePlan.For(_table, _project) : TaxLinePlan.For(_table, _project, _database);
        if (shape == typeof(NameActiveShape)) return NameActiveShape.For(_table, _project);
        if (shape == typeof(TenantOwnedShape)) return TenantPlan.OwnedBy(_table, _project);
        if (shape == typeof(JunctionShape)) return _table.Junction;
        if (shape == typeof(UserTableShape)) return UserTable.PlanOf(_table, _project);
        if (shape == typeof(OwnerColumnShape)) return OwnedTable.OwnerColumn(_table, _project) is { } owner ? new OwnerColumnShape(owner) : null;
        if (shape == typeof(OwnerLinkShape)) return OwnedTable.Through(_table, _project);
        if (shape == typeof(TenantTableShape)) return TenantPlan.IsTenantTable(_table, _project) ? new TenantTableShape(_table) : null;
        if (shape == typeof(RateShape)) return RatePlan.For(_table, _project);
        if (shape == typeof(SingleRowShape)) return _project.IsSingleRow(_table.TableName) ? new SingleRowShape(_table) : null;
        if (shape == typeof(TemporalShape)) return _project.TemporalTables.Contains(_table.TableName, StringComparer.OrdinalIgnoreCase) ? new TemporalShape(_table) : null;
        if (shape == typeof(KeySequenceShape)) return _project.UsesKeySequence(_table.TableName) ? new KeySequenceShape(_table) : null;
        if (NeedDatabase.Contains(shape))
        {
            var database = _database ?? throw new InvalidOperationException($"{shape.Name} needs the database: make the shapes with TableShapes.For(table, project, database).");
            return WorkWithDatabase(shape, database);
        }
        throw new ArgumentException($"{shape.Name} is not a shape of a table.");
    }

    private bool IsThis(TableModel other) => IsThis(other.TableName);

    private bool IsThis(string name) => name.EqualsIgnoreCase(_table.TableName);

    // each shape asks its own planner, and only when the project's setting names this table, so a table the project does not list costs nothing
    private object? WorkWithDatabase(Type shape, DatabaseModel database)
    {
        if (shape == typeof(TenantMembershipShape)) return TenantPlan.MembershipOf(database, _project) is { } membership && IsThis(membership.Table) ? membership : null;
        if (shape == typeof(ApprovalTableShape)) return _project.RowApprovals.Length == 0 ? null : ApprovalPlan.Resolve(database, _project).Tables.FirstOrDefault(a => IsThis(a.Table));
        if (shape == typeof(ApprovalSide)) return _project.RowApprovals.Length > 0 && ApprovalPlan.Resolve(database, _project).Tables.FirstOrDefault(a => IsThis(a.Side)) is { } approval ? new ApprovalSide(approval) : null;
        if (shape == typeof(SnapshotShape)) return SnapshotPlan.For(_table, _project, database);
        if (shape == typeof(RateDocumentShape)) return RateDocumentPlan.For(_table, _project, database);
        if (shape == typeof(PartyRootShape)) return PartyPlan.PartyOf(_table, _project, database) is { } party ? new PartyRootShape(party) : null;
        if (shape == typeof(PartyIdentifierShape)) return PartyPlan.IdentifiersOf(_table, _project, database) is { } identifiers ? new PartyIdentifierShape(identifiers) : null;
        if (shape == typeof(ManufacturerNumberShape)) return ManufacturerNumberPlan.For(_table, _project, database);
        if (shape == typeof(ManufacturerNumberListShape))
            return ManufacturerNumberPlan.Entries(_project).Select(e => ManufacturerNumberPlan.Resolve(e, database, _project, out _)).FirstOrDefault(s => s?.Numbers is not null && IsThis(s.Numbers)) is { } held ? new ManufacturerNumberListShape(held) : null;
        if (shape == typeof(OrderQuantityShape)) return OrderQuantityPlan.For(_table, _project, database);
        if (shape == typeof(OrderRuleProductShape))
            return OrderQuantityPlan.All(database, _project).Where(s => IsThis(s.Product)).ToList() is { Count: > 0 } lines ? new OrderRuleProductShape(lines) : null;
        if (shape == typeof(CartTableShape))
            return Cart.CartPlan.For(database, _project) is { } cart && (IsThis(cart.Cart) || IsThis(cart.Item)) ? new CartTableShape(cart, IsThis(cart.Item)) : null;
        if (shape == typeof(CatalogProductShape))
            return Catalog.CatalogPlan.ForProduct(_table, _project, database) is { } catalog ? new CatalogProductShape(catalog) : null;
        if (shape == typeof(CatalogAttributeShape))
            return Catalog.CatalogPlan.Entries(_project).Select(e => Catalog.CatalogPlan.Resolve(e, _project, database, out _)).FirstOrDefault(c => c is not null && IsThis(c.Attributes)) is { } attributes ? new CatalogAttributeShape(attributes) : null;
        if (shape == typeof(CatalogCategoryShape))
            return Catalog.CatalogPlan.Entries(_project).Select(e => Catalog.CatalogPlan.Resolve(e, _project, database, out _)).FirstOrDefault(c => c?.Category is { } tree && IsThis(tree.Table)) is { } chipped ? new CatalogCategoryShape(chipped) : null;
        if (shape == typeof(CatalogDocumentShape))
            return Catalog.CatalogPlan.Entries(_project).Select(e => Catalog.CatalogPlan.Resolve(e, _project, database, out _)).FirstOrDefault(c => c?.Page?.Documents is { } docs && IsThis(docs.Table)) is { } documented ? new CatalogDocumentShape(documented) : null;
        if (shape == typeof(CatalogPopularShape))
            return Catalog.CatalogPlan.Entries(_project).Select(e => Catalog.CatalogPlan.Resolve(e, _project, database, out _)).FirstOrDefault(c => c?.Home?.Popular is { } popular && IsThis(popular.Table)) is { } popularFor ? new CatalogPopularShape(popularFor) : null;
        if (shape == typeof(OrderTrackCustomerShape))
            return Cart.OrderTrackPlan.For(database, _project) is { } trackCustomer && IsThis(trackCustomer.BuyerTable) ? new OrderTrackCustomerShape(trackCustomer) : null;
        if (shape == typeof(OrderTrackedShape))
            return Cart.OrderTrackPlan.For(database, _project) is { } track && IsThis(track.Orders.Table) ? new OrderTrackedShape(track) : null;
        if (shape == typeof(SavedListTableShape))
            return Cart.CartPlan.For(database, _project)?.Lists is { } lists && (IsThis(lists.List) || IsThis(lists.Item)) ? new SavedListTableShape(lists, IsThis(lists.Item)) : null;
        if (shape == typeof(LinkShape)) return PolymorphicPlan.LinkOf(_table, _project, database);
        if (shape == typeof(LinkedShape)) return PolymorphicPlan.TargetOf(_table, _project, database);
        if (shape == typeof(ArchiveJob)) return ArchivePlan.Entries(_project).Any(e => IsThis(e.Table)) ? ArchivePlan.Resolve(database, _project).Jobs.FirstOrDefault(j => IsThis(j.Table)) : null;
        if (shape == typeof(PartitionJob)) return PartitionPlan.Entries(_project).Any(e => IsThis(e.Table)) ? PartitionPlan.Resolve(database, _project).Jobs.FirstOrDefault(j => IsThis(j.Table)) : null;
        if (shape == typeof(TaxCategoryShape))
            return TaxLinePlan.Entries(_project).Where(e => e.CategoryTable is not null && IsThis(e.CategoryTable))
                .Select(e => database.Tables.FirstOrDefault(t => t.TableName.EqualsIgnoreCase(e.Table))).OfType<TableModel>()
                .Select(line => TaxLinePlan.For(line, _project, database)).OfType<TaxLineShape>().FirstOrDefault() is { } taxLine ? new TaxCategoryShape(taxLine) : null;
        if (shape == typeof(PermissionTableShape))
        {
            if (!PermissionTables.IsConfigured(_project) || PermissionTables.Resolve(database, _project).Plan is not { } plan)
                return null;
            string? role = IsThis(plan.Role) ? "Role" : IsThis(plan.Permission) ? "Permission" : IsThis(plan.RolePermission) ? "RolePermission" : IsThis(plan.UserRole) ? "UserRole" : null;
            return role is null ? null : new PermissionTableShape(plan, role);
        }
        if (shape == typeof(FeatureTableShape))
        {
            if (!FeatureFlagTables.IsConfigured(_project) || FeatureFlagTables.Resolve(database, _project).Plan is not { } plan)
                return null;
            string? role = IsThis(plan.Flag) ? "Flag" : IsThis(plan.Override) ? "Override" : plan.PlanLink is { } link && IsThis(link.Table) ? "PlanLink" : null;
            return role is null ? null : new FeatureTableShape(plan, role);
        }
        if (_project.SubscriptionTable is null)
            return null;
        if (shape == typeof(SubscriptionModel)) return SubscriptionFeature.SubscriptionOf(database, _project) is { } model && IsThis(model.Table) ? model : null;
        if (shape == typeof(SubscriptionPlanShape)) return SubscriptionFeature.SubscriptionOf(database, _project) is { } owner && IsThis(owner.PlanTable) ? new SubscriptionPlanShape(owner) : null;
        return SubscriptionFeature.LimitTableOf(database, _project) is { } limits && IsThis(limits.Table) ? limits : null;
    }
}

/// <summary> The table is one the project keeps a single row of (<c>SingleRowTables</c>). </summary>
public sealed record SingleRowShape(TableModel Table);

/// <summary> The table is one the database versions itself (<c>TemporalTables</c>). </summary>
public sealed record TemporalShape(TableModel Table);

/// <summary> The table takes its key from the key-sequence table (<c>KeySequenceTables</c>). </summary>
public sealed record KeySequenceShape(TableModel Table);

/// <summary> The table is the party table of <see cref="Party"/>, the one that has identifiers. </summary>
public sealed record PartyRootShape(PartyShape Party);

/// <summary> The table is the identifier table of <see cref="Party"/>. </summary>
public sealed record PartyIdentifierShape(PartyShape Party);

/// <summary> The table holds the old and alternate numbers of the product table of <see cref="Product"/>. </summary>
public sealed record ManufacturerNumberListShape(ManufacturerNumberShape Product);

/// <summary> The table holds the order rule that the line tables of <see cref="Lines"/> follow. </summary>
public sealed record OrderRuleProductShape(IReadOnlyList<OrderQuantityShape> Lines);

/// <summary> The table is the cart of <see cref="Cart"/>, or (<see cref="IsLine"/>) its line table. </summary>
public sealed record CartTableShape(Cart.CartShape Cart, bool IsLine);

/// <summary> The table is the product table of the catalog in <see cref="Catalog"/>. </summary>
public sealed record CatalogProductShape(Catalog.CatalogShape Catalog);

/// <summary> The table is the attribute table of the catalog in <see cref="Catalog"/>. </summary>
public sealed record CatalogAttributeShape(Catalog.CatalogShape Catalog);

/// <summary> The table is the category tree of the catalog in <see cref="Catalog"/>. </summary>
public sealed record CatalogCategoryShape(Catalog.CatalogShape Catalog);

/// <summary> The table holds the documents of the products of the catalog in <see cref="Catalog"/>. </summary>
public sealed record CatalogDocumentShape(Catalog.CatalogShape Catalog);

/// <summary> The table holds the lines that make the products of the catalog in <see cref="Catalog"/> popular. </summary>
public sealed record CatalogPopularShape(Catalog.CatalogShape Catalog);

/// <summary> The table is the customer table whose email <see cref="Track"/> checks. </summary>
public sealed record OrderTrackCustomerShape(Cart.OrderTrackShape Track);

/// <summary> The table is the order table that <see cref="Track"/> finds by number and customer email. </summary>
public sealed record OrderTrackedShape(Cart.OrderTrackShape Track);

/// <summary> The table is a saved list table, or (<see cref="IsItem"/>) its item table. </summary>
public sealed record SavedListTableShape(Cart.SavedListShape Lists, bool IsItem);

/// <summary> The table is the category table of the tax lines in <see cref="Line"/>. </summary>
public sealed record TaxCategoryShape(TaxLineShape Line);

/// <summary> The table of price lists that a price table points at. </summary>
public sealed record PriceListHeadShape(PriceListShape Prices);

/// <summary> The table is one of the four tables of roles and permissions; <see cref="Role"/> says which (Role, Permission, RolePermission or UserRole). </summary>
public sealed record PermissionTableShape(PermissionTablesPlan Plan, string Role);

/// <summary> The table is one of the tables of feature flags; <see cref="Role"/> says which (Flag, Override or PlanLink). </summary>
public sealed record FeatureTableShape(FeatureFlagPlan Plan, string Role);

/// <summary> The table is the plan table of <see cref="Subscription"/>. </summary>
public sealed record SubscriptionPlanShape(SubscriptionModel Subscription);

/// <summary> The table is the project's tenant table (<c>TenantTable</c>). </summary>
public sealed record TenantTableShape(TableModel Table);

/// <summary> The table is the side table that holds the request cycles of an approval table. </summary>
public sealed record ApprovalSide(ApprovalTableShape Approval);

/// <summary> The table is owned through a column of its own (<c>OwnedTables</c>). </summary>
public sealed record OwnerColumnShape(ColumnModel Column);
