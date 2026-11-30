namespace CodeGenNew.Tests.Tenant;

/// <summary> The junction routes of a table that links people to tenants: the caller links their own tenant only. </summary>
[TestClass]
public class TenantJunctionTests
{
    private static Task<(bool Success, List<string> Errors, Func<string, string> Read, List<string> Files)> GenerateAsync(string stack, string tenantColumn = "TenantId") =>
        TenantPlanTests.GenerateAsync(new() { ["Stacks"] = stack, ["TenantMembership"] = $"EmployeeSite:EmployeeId:{tenantColumn}" }, stack,
            [$"CREATE TABLE EmployeeSite (EmployeeSiteId INTEGER PRIMARY KEY AUTOINCREMENT, EmployeeId INTEGER NOT NULL REFERENCES Employee (EmployeeId), {tenantColumn} INTEGER NOT NULL REFERENCES Tenant (TenantId))"]);

    [TestMethod]
    public async Task A_key_that_is_the_tenant_column_is_written_once_and_must_be_the_callers_tenant()
    {
        var (success, errors, read, _) = await GenerateAsync("api");

        Assert.IsTrue(success, string.Join(" | ", errors));
        string api = read("EmployeeSiteJunctionApi.cs");
        Expect.Contains(api, "new EmployeeSite { EmployeeId = request.AnchorId, TenantId = request.TargetId }");
        Expect.Contains(api, "if (request.TargetId != context.CurrentTenantId)");
        Expect.Contains(api, ".Where(t => t.TenantId == context.CurrentTenantId)");
        Expect.Contains(read("EmployeeSiteJunctionApiTests.cs"), "// No tests for the links of EmployeeSite");
    }

    [TestMethod]
    public async Task A_tenant_column_that_is_not_the_junctions_tenant_column_is_left_to_the_query_filter()
    {
        var (success, errors, read, _) = await GenerateAsync("api", "MemberTenantId");

        Assert.IsTrue(success, string.Join(" | ", errors));
        string api = read("EmployeeSiteJunctionApi.cs");
        Expect.Contains(api, "context.Set<Tenant>().AnyAsync(r => r.TenantId == request.TargetId)");
        Expect.DoesNotContain(api, "CurrentTenantId");
    }

    [TestMethod]
    public async Task Python_limits_both_sides_and_puts_the_junction_routes_before_the_tables_own()
    {
        var (success, errors, read, _) = await GenerateAsync("Python");

        Assert.IsTrue(success, string.Join(" | ", errors));
        string junction = read("employee_site_junction.py");
        Expect.Contains(junction, "query = only_members(query, source.c[key], user)");
        Expect.Contains(junction, "query = only_tenant(query, source.c[key], user)");
        Expect.Contains(junction, "statement = only_tenant(statement, TARGETS.c[\"TenantId\"], user)");
        string routers = read("app/routes/__init__.py");
        Assert.IsLessThan(routers.IndexOf("    employee_site.router,", StringComparison.Ordinal), routers.IndexOf("    employee_site_junction.router,", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task Python_lets_a_platform_administrator_use_a_tenant_column_of_another_name()
    {
        var (success, errors, read, _) = await GenerateAsync("Python", "MemberTenantId");

        Assert.IsTrue(success, string.Join(" | ", errors));
        Expect.Contains(read("employee_site_junction.py"), "query = only_own_tenant(query, source.c[key], user)");
    }

    [TestMethod]
    public async Task Rust_limits_both_sides_of_the_junction()
    {
        var (success, errors, read, _) = await GenerateAsync("Rust");

        Assert.IsTrue(success, string.Join(" | ", errors));
        string junction = read("employee_site_junction.rs");
        Expect.Contains(junction, "crate::tenancy::refuse_non_member(pool, *anchor, user).await?;");
        Expect.Contains(junction, "let owned = true;");
        Expect.DoesNotContain(junction, "const TARGET_TABLE");
    }
}
