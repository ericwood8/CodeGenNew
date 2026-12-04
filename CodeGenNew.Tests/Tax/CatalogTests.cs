using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Api;
using CodeGenNew.Core.Catalog;
using CodeGenNew.Core.Sql;

namespace CodeGenNew.Tests.Tax;

/// <summary> FacetTables: an attribute table (product, name, value) read back as facets by the product table. </summary>
[TestClass]
public class CatalogTests
{
    private static TableModel Products(SqlDialect dialect = SqlDialect.SqlServer) => Sample.Table("Product",
    [
        Sample.Column("ProductId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("CatalogNumber", SqlDbType.VarChar, characters: 40, ordinal: 2),
        Sample.Column("Name", SqlDbType.VarChar, characters: 120, ordinal: 3),
        Sample.Column("Description", SqlDbType.VarChar, nullable: true, characters: 255, ordinal: 4),
        Sample.Column("Manufacturer", SqlDbType.VarChar, characters: 60, ordinal: 5),
    ], [], dialect: dialect);

    private static TableModel Attributes(bool indexed = false, bool nullableName = false, string valueName = "Value", bool number = false, SqlDialect dialect = SqlDialect.SqlServer) => Sample.Table("ProductAttribute",
    [
        Sample.Column("ProductAttributeId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
        Sample.Column("ProductId", SqlDbType.Int, ordinal: 2),
        Sample.Column("Name", SqlDbType.VarChar, nullable: nullableName, characters: 40, ordinal: 3),
        Sample.Column(valueName, SqlDbType.VarChar, nullable: true, characters: 80, ordinal: 4),
        .. number ? new[] { Sample.Column("NumberValue", SqlDbType.Decimal, nullable: true, ordinal: 5) } : [],
    ], [Sample.ForeignKey("ProductId", "Product", "ProductId")],
    indexes: indexed ? [new IndexModel("IX_Product_Name", false, ["ProductId", "Name"])] : [], dialect: dialect);

    private static DatabaseModel Database(TableModel? attributes = null) =>
        new() { DatabaseName = "Shop", SchemaName = "dbo", Tables = [Products(), attributes ?? Attributes()] };

    private static ProjectSettings Project(string value = "ProductAttribute") =>
        ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop", ["FacetTables"] = value, ["AccessMode"] = "Ef" });

    [TestMethod]
    public void The_product_table_and_the_columns_are_found_from_the_foreign_key_and_the_names()
    {
        var database = Database();
        var project = Project();
        var shape = CatalogPlan.ForProduct(database.Tables[0], project, database)!;
        Assert.AreEqual("Product", shape.Product.TableName);
        Assert.AreEqual("ProductAttribute", shape.Attributes.TableName);
        Assert.AreEqual("ProductId", shape.AttributeProduct.Name);
        Assert.AreEqual("Name", shape.AttributeName.Name);
        Assert.AreEqual("Value", shape.AttributeValue.Name);
        Assert.AreEqual("Name", shape.Title!.Name);
        Assert.AreEqual("CatalogNumber", shape.Code!.Name);
        Assert.IsNotNull(shape.Detail);
        Assert.HasCount(4, shape.SearchColumns);
        Assert.IsTrue(CatalogPlan.IsAttributeTable("ProductAttribute", project));
        Assert.IsNull(CatalogPlan.ForProduct(database.Tables[1], project, database), "the attribute table is not the product table");
        Assert.HasCount(0, CatalogPlan.Problems(database, project));
    }

    [TestMethod]
    public void The_columns_can_be_named_and_the_text_the_name_and_value_are_found_by_other_words()
    {
        var database = Database(Attributes(valueName: "AttributeValue"));
        Assert.AreEqual("AttributeValue", CatalogPlan.ForProduct(database.Tables[0], Project(), database)!.AttributeValue.Name);
        Assert.AreEqual("Name", CatalogPlan.ForProduct(database.Tables[0], Project("ProductAttribute:ProductId:Name:AttributeValue"), database)!.AttributeName.Name);
    }

    [TestMethod]
    public void A_problem_is_named_for_a_missing_table_a_nullable_name_and_no_foreign_key()
    {
        Assert.Contains("is not a table of the database", CatalogPlan.Problems(Database(), Project("Missing")).Single());
        Assert.Contains("two text columns", CatalogPlan.Problems(Database(Attributes(nullableName: true)), Project()).Single());
        var noKey = Sample.Table("ProductAttribute",
        [
            Sample.Column("ProductAttributeId", SqlDbType.Int, primaryKey: true, identity: true, ordinal: 1),
            Sample.Column("ProductId", SqlDbType.Int, ordinal: 2),
            Sample.Column("Name", SqlDbType.VarChar, characters: 40, ordinal: 3),
            Sample.Column("Value", SqlDbType.VarChar, characters: 80, ordinal: 4),
        ], []);
        Assert.Contains("exactly one foreign key", CatalogPlan.Problems(Database(noKey), Project()).Single());
    }

    [TestMethod]
    public void An_attribute_table_without_an_index_on_the_product_and_name_is_a_warning()
    {
        Assert.HasCount(1, CatalogPlan.MissingIndexes(Database(), Project()));
        Assert.HasCount(0, CatalogPlan.MissingIndexes(Database(Attributes(indexed: true)), Project()));
    }

    [TestMethod]
    public void The_csharp_routes_count_each_attribute_without_its_own_filter_and_search_in_any_case()
    {
        var database = Database();
        var shape = CatalogPlan.ForProduct(database.Tables[0], Project(), database)!;
        string code = CatalogWriter.Code(shape, "ShopContext");
        Assert.Contains("Matching(context, q, filters, ranges, name)", code, "an attribute is counted without its own filter");
        Assert.Contains(".ToLower().Contains(term)", code);
        Assert.Contains("facet-filter-invalid", code);
        Assert.Contains("context.Set<ProductAttribute>().Any(a => a.ProductId == x.ProductId && a.Name == attribute && chosen.Contains(a.Value!))", code);
        string maps = CatalogWriter.MapLines(shape);
        Assert.Contains("§R/facets", maps);
        Assert.Contains("§R/narrow", maps);
    }

    [TestMethod]
    public void The_react_box_reads_the_two_routes_and_the_test_ticks_a_value()
    {
        var database = Database();
        var project = Project();
        Assert.IsTrue(CatalogScreens.HasBox(database.Tables[0], ProjectWithMemory(database, project)));
        string api = string.Join("\n", CatalogScreens.ReactApiLines());
        Assert.Contains("catalogFacets", api);
        Assert.Contains("/facets?", api);
        Assert.Contains("/narrow?", api);
        string box = string.Join("\n", CatalogScreens.ReactBox());
        Assert.Contains("aria-label=\"Catalog keyword\"", box);
        Assert.Contains("toggleFacet(group.name, v.value)", box);
        string routed = string.Join("\n", CatalogScreens.ReactBoxTests("productApi", "ProductPage", true));
        Assert.Contains("<MemoryRouter><ProductPage /></MemoryRouter>", routed);
        Assert.DoesNotContain("<MemoryRouter>", string.Join("\n", CatalogScreens.ReactBoxTests("productApi", "ProductPage")));
        Assert.DoesNotContain("waitFor", routed, "the test needs no import beyond the ones every page test has");
    }

    private static ProjectSettings ProjectWithMemory(DatabaseModel database, ProjectSettings project)
    {
        CodeGenNew.Core.Rate.RatePlan.Remember(database, project);
        return project;
    }

    [TestMethod]
    public void A_project_with_facet_tables_has_a_row_shape_for_the_product_table()
    {
        var database = Database();
        var project = Project();
        CodeGenNew.Core.Rate.RatePlan.Remember(database, project);
        Assert.IsTrue(RowShapePlan.Any(project));
        Assert.IsTrue(RowShapePlan.Has(database.Tables[0], project));
        Assert.IsFalse(RowShapePlan.Has(database.Tables[1], project));
    }

    [TestMethod]
    public void The_csharp_engine_is_shared_by_the_routes_and_the_desktop_list()
    {
        var database = Database();
        var shape = CatalogPlan.ForProduct(database.Tables[0], Project(), database)!;
        string engine = CatalogWriter.Engine(shape, "ShopContext");
        Assert.Contains("FacetsCoreAsync(ShopContext context", engine);
        Assert.Contains("NarrowCoreAsync(ShopContext context", engine);
        Assert.DoesNotContain("IResult", engine, "the engine answers data; the routes wrap it");
        Assert.Contains(engine, CatalogWriter.Code(shape, "ShopContext"));
        string desktop = CatalogScreens.WinUI3Members(shape, "_context", "ShopContext", "Product");
        Assert.Contains(engine, desktop);
        Assert.Contains("FacetsCoreAsync(_context, query, filters", desktop);
    }

    [TestMethod]
    public void The_python_routes_count_each_attribute_without_its_own_filter()
    {
        var database = Database();
        var project = Project();
        var shape = CatalogPlan.ForProduct(database.Tables[0], project, database)!;
        var names = Core.Python.PythonCatalogWriter.NamesFor(shape, Core.Python.PythonTable.Of(database.Tables[0], project), project)!;
        string helper = Core.Python.PythonCatalogWriter.Helper(names);
        string routes = Core.Python.PythonCatalogWriter.Routes(names, "/api/products", "", "");
        Assert.Contains("func.lower(Product.catalog_number).contains(term, autoescape=True)", helper);
        Assert.Contains("facet-filter-invalid", helper);
        Assert.Contains("@router.get(\"/api/products/facets\"", routes);
        Assert.Contains("@router.get(\"/api/products/narrow\"", routes);
        Assert.Contains("catalog_matching(q, chosen, bounds, name)", routes, "an attribute is counted without its own filter");
        Assert.Contains("size = min(25 if page_size is None else page_size, 200)", routes);
    }

    [TestMethod]
    public void The_rust_routes_build_the_query_for_the_database()
    {
        var database = Database();
        var project = Project();
        var shape = CatalogPlan.ForProduct(database.Tables[0], project, database)!;
        string code = Core.Rust.RustCatalogWriter.Code(shape, Core.Rust.RustTable.Of(database.Tables[0], project), project, DialectInfo.For(SqlDialect.PostgreSql));
        Assert.Contains("ESCAPE '!'", code);
        Assert.Contains("LOWER(", code);
        Assert.Contains("COUNT(DISTINCT", code);
        Assert.Contains("catalog_where(&mut builder, &query, Some(name))", code, "an attribute is counted without its own filter");
        Assert.Contains("facet-filter-invalid", code);
        string lines = Core.Rust.RustCatalogWriter.RouteLines("/api/products", "");
        Assert.Contains("/api/products/facets", lines);
        Assert.Contains("/api/products/narrow", lines);
    }

    [TestMethod]
    public void The_compare_route_is_written_in_the_three_apis_only_with_facet_compare()
    {
        var database = Database();
        var off = Project();
        var on = ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop", ["FacetTables"] = "ProductAttribute", ["FacetCompare"] = "true", ["AccessMode"] = "Ef" });
        var shapeOff = CatalogPlan.ForProduct(database.Tables[0], off, database)!;
        var shapeOn = CatalogPlan.ForProduct(database.Tables[0], on, database)!;
        Assert.IsFalse(CatalogWriter.Code(shapeOff, "ShopContext").Contains("CompareAsync") || CatalogWriter.MapLines(shapeOff).Contains("compare"));
        string csharp = CatalogWriter.Code(shapeOn, "ShopContext");
        Assert.Contains("CompareAsync(ShopContext context, string[]? ids)", csharp);
        Assert.Contains("compare-invalid", csharp);
        Assert.Contains("int.TryParse(raw, out key)", csharp);
        Assert.Contains("/compare\"", CatalogWriter.MapLines(shapeOn));
        var names = Core.Python.PythonCatalogWriter.NamesFor(shapeOn, Core.Python.PythonTable.Of(database.Tables[0], on), on)!;
        string python = Core.Python.PythonCatalogWriter.Routes(names, "/api/products", "", "");
        Assert.Contains("@router.get(\"/api/products/compare\"", python);
        Assert.Contains("key = int(part)", python);
        Assert.IsFalse(Core.Python.PythonCatalogWriter.Routes(Core.Python.PythonCatalogWriter.NamesFor(shapeOff, Core.Python.PythonTable.Of(database.Tables[0], off), off)!, "/api/products", "", "").Contains("compare"));
        string rust = Core.Rust.RustCatalogWriter.Code(shapeOn, Core.Rust.RustTable.Of(database.Tables[0], on), on, DialectInfo.For(SqlDialect.PostgreSql));
        Assert.Contains("async fn catalog_compare(", rust);
        Assert.IsFalse(rust.Contains('§'), "every token is filled");
        Assert.Contains("catalog_compare", Core.Rust.RustCatalogWriter.RouteLines("/api/products", "", true));
        Assert.IsFalse(Core.Rust.RustCatalogWriter.RouteLines("/api/products", "").Contains("compare"));
        Assert.IsFalse(Core.Rust.RustCatalogWriter.Code(shapeOff, Core.Rust.RustTable.Of(database.Tables[0], off), off, DialectInfo.For(SqlDialect.PostgreSql)).Contains("catalog_compare"));
    }

    [TestMethod]
    public void The_web_boxes_have_compare_check_boxes_only_with_facet_compare()
    {
        string react = string.Join(" ", CatalogScreens.ReactApiLines("${apiUrl}", true).Concat(CatalogScreens.ReactHandlers("productApi", null, true)).Concat(CatalogScreens.ReactBox(true)).Concat(CatalogScreens.ReactBoxTests("productApi", "ProductPage", true, "productId", true)));
        Assert.Contains("catalogCompare", react);
        Assert.Contains("toggleCompare", react);
        Assert.Contains("aria-label=\"Comparison\"", react);
        Assert.IsFalse(string.Join(" ", CatalogScreens.ReactApiLines("${apiUrl}").Concat(CatalogScreens.ReactHandlers("productApi")).Concat(CatalogScreens.ReactBox())).Contains("ompare"), "off, no compare");
        string angular = string.Join(" ", CatalogScreens.AngularServiceLines("apiUrl", true).Concat(CatalogScreens.AngularBox(true)).Concat(CatalogScreens.AngularHandlers(true, true))) + CatalogScreens.AngularBoxTest("productId", true);
        Assert.Contains("catalogCompare(ids", angular);
        Assert.Contains("runCompare()", angular);
        Assert.IsFalse((string.Join(" ", CatalogScreens.AngularServiceLines("apiUrl").Concat(CatalogScreens.AngularBox()).Concat(CatalogScreens.AngularHandlers())) + CatalogScreens.AngularBoxTest("productId")).Contains("ompare"), "off, no compare");
        string blazor = string.Join(" ", CatalogScreens.CsClientLines("api/products", true).Concat(CatalogScreens.BlazorBox(true)).Concat(CatalogScreens.BlazorHandlers("Client", "int", false, true))) + CatalogScreens.BlazorBoxTest("Row", true);
        Assert.Contains("CatalogCompareAsync", blazor);
        Assert.Contains("FacetKeys", blazor);
        Assert.IsFalse((string.Join(" ", CatalogScreens.CsClientLines("api/products").Concat(CatalogScreens.BlazorBox()).Concat(CatalogScreens.BlazorHandlers("Client", "int", false))) + CatalogScreens.BlazorBoxTest("Row")).Contains("ompare"), "off, no compare");
        Assert.IsFalse((react + angular).Contains('§'));
    }

    [TestMethod]
    public void The_sort_and_the_page_size_are_added_only_with_facet_list_controls()
    {
        var database = Database();
        var on = ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop", ["FacetTables"] = "ProductAttribute", ["FacetListControls"] = "true", ["AccessMode"] = "Ef" });
        var shape = CatalogPlan.ForProduct(database.Tables[0], on, database)!;
        var list = CatalogListScreens.For(shape)!;
        Assert.IsTrue(list.Name && list.Code && list.Maker, "a Manufacturer column is the maker");
        Assert.IsNull(CatalogListScreens.For(CatalogPlan.ForProduct(database.Tables[0], Project(), database)));
        string csharp = CatalogWriter.Code(shape, "ShopContext");
        Assert.Contains("string? sort = null", csharp);
        Assert.Contains("facet-sort-invalid", csharp);
        Assert.Contains("\"maker\" =>", csharp);
        Assert.Contains("[FromQuery(Name = \"sort\")]", CatalogWriter.MapLines(shape));
        var names = Core.Python.PythonCatalogWriter.NamesFor(shape, Core.Python.PythonTable.Of(database.Tables[0], on), on)!;
        Assert.Contains("sort: str | None = Query(None)", Core.Python.PythonCatalogWriter.Routes(names, "/api/products", "", ""));
        string rust = Core.Rust.RustCatalogWriter.Code(shape, Core.Rust.RustTable.Of(database.Tables[0], on), on, DialectInfo.For(SqlDialect.Sqlite));
        Assert.Contains("fn catalog_order(", rust);
        Assert.IsFalse(rust.Contains('§'), "every token is filled");
        var offShape = CatalogPlan.ForProduct(database.Tables[0], Project(), database)!;
        Assert.IsFalse(CatalogWriter.Code(offShape, "ShopContext").Contains("sort"));
        Assert.IsFalse(Core.Rust.RustCatalogWriter.Code(offShape, Core.Rust.RustTable.Of(database.Tables[0], Project()), Project(), DialectInfo.For(SqlDialect.Sqlite)).Contains("catalog_order"));
        string react = string.Join(" ", CatalogScreens.ReactApiLines("${apiUrl}", false, list).Concat(CatalogScreens.ReactHandlers("productApi", null, false, list)).Concat(CatalogScreens.ReactBox(false, list)).Concat(CatalogScreens.ReactBoxTests("productApi", "ProductPage", true, "productId", false, list)));
        Assert.Contains("aria-label=\"Sort by\"", react);
        Assert.Contains("changeSize", react);
        string angular = string.Join(" ", CatalogScreens.AngularServiceLines("apiUrl", false, list).Concat(CatalogScreens.AngularBox(false, list)).Concat(CatalogScreens.AngularHandlers(true, false, list))) + CatalogScreens.AngularBoxTest("productId", false, list);
        Assert.Contains("changeSort(", angular);
        string blazor = string.Join(" ", CatalogScreens.CsClientLines("api/products", false, list).Concat(CatalogScreens.BlazorBox(false, list)).Concat(CatalogScreens.BlazorHandlers("Client", "int", false, false, list))) + CatalogScreens.BlazorBoxTest("Row", false, list);
        Assert.Contains("ChangeSizeAsync", blazor);
        Assert.Contains("string? sort = null", blazor);
        foreach (string off in new[] { string.Join(" ", CatalogScreens.ReactApiLines().Concat(CatalogScreens.ReactHandlers("productApi")).Concat(CatalogScreens.ReactBox())), string.Join(" ", CatalogScreens.AngularBox().Concat(CatalogScreens.AngularHandlers())), string.Join(" ", CatalogScreens.BlazorBox().Concat(CatalogScreens.CsClientLines("api/products"))) })
            Assert.IsFalse(off.Contains("Sort by") || off.Contains("changeSort") || off.Contains("ChangeSort"), "off, no sort choice");
    }

    [TestMethod]
    public void The_angular_blazor_and_desktop_boxes_read_the_two_routes()
    {
        string service = string.Join("\n", CatalogScreens.AngularServiceLines("apiUrl"));
        Assert.Contains("catalogFacets(query: string, filters: string[], ranges: string[] = [])", service);
        Assert.Contains("/narrow`", service);
        string box = string.Join("\n", CatalogScreens.AngularBox());
        Assert.Contains("(change)=\"toggleFacet(group.name, v.value)\"", box);
        Assert.Contains("aria-label=\"Catalog keyword\"", box);
        Assert.Contains("this.service.catalogNarrow(query, this.facetFilters, pageNumber, ranges)", string.Join("\n", CatalogScreens.AngularHandlers()));
        Assert.Contains("component.findProducts()", CatalogScreens.AngularBoxTest("productId"));

        string client = string.Join("\n", CatalogScreens.CsClientLines("{Url}"));
        Assert.Contains("CatalogFacetsAsync(string query, IEnumerable<string> filters, IEnumerable<string>? ranges = null)", client);
        Assert.Contains("$\"{Url}/narrow{CatalogQuery(query, filters, ranges, page)}", client);
        Assert.Contains("@onchange=\"() => ToggleFacetAsync(choice.Name, choice.Value)\"", string.Join("\n", CatalogScreens.BlazorBox()));
        Assert.Contains("Client.CatalogNarrowAsync(query, FacetFilters, target, ranges)", string.Join("\n", CatalogScreens.BlazorHandlers("Client", "int", false)));
        Assert.Contains("filter=Material%3ACopper", CatalogScreens.BlazorBoxTest("Row"));

        Assert.Contains("Click=\"OnNarrowByClick\"", CatalogScreens.DesktopBox());
        Assert.Contains("new ToggleMenuFlyoutItem", CatalogScreens.DesktopHandlers());
        Assert.Contains("Client.CatalogFacetsAsync(query, CatalogFilters, RangeTexts())", CatalogScreens.UnoMembers("Product", "int"));
    }

    [TestMethod]
    public void The_keyword_reads_the_attribute_values_and_a_number_column_makes_ranges()
    {
        var database = Database(Attributes(number: true));
        var shape = CatalogPlan.ForProduct(database.Tables[0], Project(), database)!;
        Assert.AreEqual("NumberValue", shape.AttributeNumber!.Name);
        string code = CatalogWriter.Code(shape, "ShopContext");
        Assert.Contains("a.Value!.ToLower().Contains(term)", code, "the keyword reads the attribute values too");
        Assert.Contains("decimal? low = await numbers.MinAsync(", code);
        Assert.Contains("(decimal?)a.NumberValue >= low", code);
        Assert.Contains("[FromQuery(Name = \"range\")]", CatalogWriter.MapLines(shape));
        Assert.IsNull(CatalogPlan.ForProduct(Database().Tables[0], Project(), Database())!.AttributeNumber, "no number column, no range");
        Assert.DoesNotContain("MinAsync", CatalogWriter.Code(CatalogPlan.ForProduct(Database().Tables[0], Project(), Database())!, "ShopContext"));
    }

    [TestMethod]
    public void A_number_column_can_be_named_and_a_text_column_is_refused()
    {
        var database = Database(Attributes(number: true));
        Assert.AreEqual("NumberValue", CatalogPlan.ForProduct(database.Tables[0], Project("ProductAttribute:ProductId:Name:Value:NumberValue"), database)!.AttributeNumber!.Name);
        Assert.Contains("not a numeric column", CatalogPlan.Problems(database, Project("ProductAttribute:ProductId:Name:Value:Name")).Single());
    }

    [TestMethod]
    public void Full_text_makes_the_keyword_a_contains_condition_on_sql_server_only()
    {
        var project = ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop", ["FacetTables"] = "ProductAttribute", ["FacetFullText"] = "true", ["AccessMode"] = "Ef" });
        var database = Database();
        var shape = CatalogPlan.ForProduct(database.Tables[0], project, database)!;
        Assert.IsTrue(shape.FullText);
        string code = CatalogWriter.Code(shape, "ShopContext");
        Assert.Contains("EF.Functions.Contains(x.CatalogNumber, query)", code);
        Assert.Contains("EF.Functions.Contains(a.Value, query)", code);
        Assert.Contains("FullTextQuery(text)", code);
        Assert.DoesNotContain(".ToLower().Contains(term)", code);
        var other = new DatabaseModel { DatabaseName = "Shop", SchemaName = "main", Tables = [Products(SqlDialect.Sqlite), Attributes(dialect: SqlDialect.Sqlite)] };
        Assert.Contains("SQL Server only", CatalogPlan.Problems(other, project).Single());
    }

    [TestMethod]
    public void The_generated_python_and_rust_tests_are_written_for_a_product_table_they_can_fill()
    {
        var database = Database(Attributes(number: true));
        var project = ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop", ["FacetTables"] = "ProductAttribute", ["AccessMode"] = "Ef", ["PythonTests"] = "true", ["RustTests"] = "true" });
        var plan = CatalogTestPlan.For(database, project);
        Assert.IsNotNull(plan);
        Assert.AreEqual("name", plan.TitleJson);
        Assert.Contains("catalogNumber", plan.ProductBody);
        string python = Core.Python.PythonCatalogTests.File(database, project);
        Assert.Contains("def test_a_range_keeps_the_products", python);
        Assert.Contains("def test_the_keyword_reads_the_attribute_values_in_any_case", python);
        string rust = Core.Rust.RustCatalogTests.File(database, project);
        Assert.Contains("async fn a_range_keeps_the_products", rust);
        Assert.Contains("facet-filter-invalid", python + rust);
        Assert.Contains("PY_TestCatalog", project.ImpliedPlanTemplates);
    }
}
