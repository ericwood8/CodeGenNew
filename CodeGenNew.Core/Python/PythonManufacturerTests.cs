using CodeGenNew.Core.Manufacturer;
using CodeGenNew.Core.Naming;
using CodeGenNew.Core.Sql;
using CodeGenNew.Core.Tenant;

namespace CodeGenNew.Core.Python;

/// <summary> <c>tests/test_manufacturer_numbers.py</c> of the Python API (PY_TestManufacturerNumbers), beside the <c>conftest.py</c> the approval tests share: the cases add products and an old number through
/// the routes and remove them after the test. The words are <see cref="ManufacturerWords"/>. </summary>
public static class PythonManufacturerTests
{
    /// <summary> Whether the tests are written: <c>PythonTests</c>, a product table the tests can fill, over a database the shared conftest can open (not SQL Server). </summary>
    public static bool Applies(DatabaseModel database, ProjectSettings project) =>
        project.PythonTests && DialectInfo.For(database.Dialect).RunsPythonTests && ManufacturerTestPlan.For(database, project) is not null;

    public static string Conftest(ProjectSettings project, SqlDialect dialect) => PythonApprovalTests.Conftest(project, dialect);

    public static string File(DatabaseModel database, ProjectSettings project)
    {
        var plan = ManufacturerTestPlan.For(database, project)!;
        var s = plan.Shape;
        string Json(ColumnModel c) => JsonNames.Camel(c.Name);
        // a tenant-owned table is played in the first two tenants of the database, as an administrator of each
        bool tenanted = s.Tenant is not null;
        var tenantTable = tenanted ? database.Tables.First(t => t.TableName.EqualsIgnoreCase(project.TenantTable!)) : null;
        string auth = tenanted ? "from app.auth import ADMIN_ROLE, CurrentUser, require_user\n" : project.ApiAuth ? "from app.auth import CurrentUser, require_user\n" : "";
        string signIn = tenanted ? "    tenants = first_tenants(app)\n    work_in(app, tenants[0])\n"
            : project.ApiAuth ? "    app.dependency_overrides[require_user] = lambda: CurrentUser(name=\"zz_numbers\", role=None, owner_id=None)\n" : "";
        string signOut = project.ApiAuth ? "    app.dependency_overrides.pop(require_user, None)\n" : "";
        var fills = new List<(string, string)>
        {
            ("§AUTHIMPORT\n", auth), ("§SIGNIN", signIn), ("§SIGNOUT", signOut),
            ("§PRODUCTROUTE", PythonNames.Str(PythonTable.Of(s.Product, project).Route)), ("§PRODUCTBODY", PythonNames.Str(plan.ProductBody)),
            ("§KEY", Json(s.Key)), ("§MAKER", Json(s.Maker)), ("§NUMBER", Json(s.Number)),
            ("§T_TAKEN", ManufacturerWords.TakenType), ("§T_UNKNOWN", ManufacturerWords.UnknownType), ("§FIND", ManufacturerNumberPlan.FindRoute), ("§ADDRESS", ManufacturerNumberPlan.AddressRoute)
        };
        string text = Text, old = "";
        if (plan.NumberBody is not null)
        {
            old = OldText;
            fills.AddRange([("§NUMBERROUTE", PythonNames.Str(PythonTable.Of(s.Numbers!, project).Route)), ("§NUMBERBODY", PythonNames.Str(plan.NumberBody)),
                ("§NUMBERKEY", Json(s.Numbers!.PrimaryKeyColumns[0])), ("§LINK", Json(s.Link!)), ("§VALUE", Json(s.Value!))]);
        }
        text = text.Replace("§NUMBERCONSTANTS\n", plan.NumberBody is null ? "" : "NUMBERS = §NUMBERROUTE\nOLD_NUMBER = json.loads(§NUMBERBODY)\n")
            .Replace("§NUMBERMETHOD\n", plan.NumberBody is null ? "" : NumberMethod)
            .Replace("§NUMBERREMOVE\n", plan.NumberBody is null ? "" : "        for key in self.numbers:\n            self.client.delete(f\"{NUMBERS}/{key}\")\n");
        text = text.Replace("§TENANTHELPERS\n", tenanted ? TenantHelpers : "");
        if (tenanted)
        {
            old += TenantText;
            fills.AddRange([("§TENANTROUTE", PythonNames.Str(PythonTable.Of(tenantTable!, project).Route)), ("§TENANTKEY", Json(TenantPlan.KeyOf(tenantTable!)!))]);
        }
        return TemplateText.FillAll(text + old, [.. fills]) + "\n";
    }

    private const string NumberMethod = """"
    def old_number(self, product, value):
        made = self.client.post(NUMBERS, json={**OLD_NUMBER, "§LINK": product, "§VALUE": value})
        assert made.status_code == 201, made.text
        self.numbers.append(made.json()["§NUMBERKEY"])

"""";

    private const string Text = """"
"""Products addressed by manufacturer code and catalog number: the pair is held by one product, a product is found by its numbers, and its address is the pair. Written by PY_TestManufacturerNumbers; regenerated with the tables."""
import json
import uuid
from urllib.parse import quote

import pytest
from fastapi.testclient import TestClient

§AUTHIMPORT
PRODUCTS = §PRODUCTROUTE
PRODUCT = json.loads(§PRODUCTBODY)
§NUMBERCONSTANTS

§TENANTHELPERS
class Rows:
    """Adds products and remembers them, so the test can take them out again."""

    def __init__(self, client):
        self.client = client
        self.tag = uuid.uuid4().hex[:8].upper()
        self.maker = "ZM" + self.tag
        self.other = "ZX" + self.tag
        self.number = "N-" + self.tag
        self.products = []
        self.numbers = []

    def add(self, maker, number):
        made = self.client.post(PRODUCTS, json={**PRODUCT, "§MAKER": maker, "§NUMBER": number})
        if made.status_code == 201:
            self.products.append(made.json()["§KEY"])
        return made

    def product(self, maker, number):
        made = self.add(maker, number)
        assert made.status_code == 201, made.text
        return made.json()

§NUMBERMETHOD
    def found(self, **query):
        reply = self.client.get(PRODUCTS + "/§FIND", params=query)
        assert reply.status_code == 200, reply.text
        return sorted(row["§KEY"] for row in reply.json())

    def address(self, maker, number):
        return self.client.get(f"{PRODUCTS}/§ADDRESS/{quote(maker, safe='')}/{quote(number, safe='')}", follow_redirects=False)

    def remove(self):
§NUMBERREMOVE
        for key in self.products:
            self.client.delete(f"{PRODUCTS}/{key}")


@pytest.fixture
def rows(application):
    """A client over a scratch database; the rows a test adds are removed after it."""
    app, _ = application
§SIGNIN    made = Rows(TestClient(app))
    yield made
    made.remove()
§SIGNOUT

def test_a_manufacturer_and_number_another_product_holds_are_refused(rows):
    first = rows.product("  " + rows.maker + " ", " " + rows.number + " ")
    assert first["§MAKER"] == rows.maker and first["§NUMBER"] == rows.number, "both are trimmed"
    same = rows.add(rows.maker.lower(), rows.number.lower())
    assert same.status_code == 409 and "§T_TAKEN" in same.text, same.text
    rows.product(rows.other, rows.number)
    second = rows.product(rows.maker, "S/" + rows.tag)
    kept = rows.client.put(f"{PRODUCTS}/{first['§KEY']}", json=first)
    assert kept.status_code in (200, 204), "a product keeps its own pair"
    clash = rows.client.put(f"{PRODUCTS}/{second['§KEY']}", json={**second, "§NUMBER": rows.number})
    assert clash.status_code == 409 and "§T_TAKEN" in clash.text, clash.text


def test_a_product_is_found_by_its_number(rows):
    first = rows.product(rows.maker, rows.number)["§KEY"]
    other = rows.product(rows.other, rows.number)["§KEY"]
    assert rows.found(value=rows.number.lower()) == sorted([first, other])
    assert rows.found(value=rows.number, manufacturer=rows.maker.lower()) == [first], "the manufacturer code narrows the search"
    assert rows.found(value="NOTHING" + rows.tag) == []
    assert rows.client.get(PRODUCTS + "/§FIND", params={"value": " "}).status_code == 400


def test_the_address_of_a_product_is_its_manufacturer_and_number(rows):
    number = "S/" + rows.tag
    first = rows.product(rows.maker, number)["§KEY"]
    found = rows.address(rows.maker.lower(), number)
    assert found.status_code == 200 and found.json()["§KEY"] == first, found.text
    unknown = rows.address(rows.maker, "NOTHING" + rows.tag)
    assert unknown.status_code == 404 and "§T_UNKNOWN" in unknown.text, unknown.text
"""";

    private const string TenantHelpers = """"
def work_in(app, tenant):
    """The requests that follow come from an administrator working in this tenant (None: a platform administrator)."""
    app.dependency_overrides[require_user] = lambda: CurrentUser(name="zz_numbers", role=ADMIN_ROLE, owner_id=None, tenant_id=tenant)


def first_tenants(app):
    work_in(app, None)
    reply = TestClient(app).get(§TENANTROUTE)
    assert reply.status_code == 200, reply.text
    keys = sorted(row["§TENANTKEY"] for row in reply.json())
    assert keys, "the database needs a tenant"
    return keys[:2]


"""";

    private const string TenantText = """"


def test_another_tenant_holds_its_own_manufacturer_and_number(rows):
    app = rows.client.app
    tenants = first_tenants(app)
    if len(tenants) < 2:
        pytest.skip("the database has one tenant only")
    work_in(app, tenants[0])
    mine = rows.product(rows.maker, rows.number)["§KEY"]
    work_in(app, tenants[1])
    theirs = rows.client.post(PRODUCTS, json={**PRODUCT, "§MAKER": rows.maker, "§NUMBER": rows.number})
    assert theirs.status_code == 201, theirs.text
    other = theirs.json()["§KEY"]
    assert rows.found(value=rows.number) == [other], "a tenant finds its own product only"
    assert rows.address(rows.maker, rows.number).json()["§KEY"] == other, "the address is within the tenant"
    rows.client.delete(f"{PRODUCTS}/{other}")
    work_in(app, tenants[0])
    assert rows.found(value=rows.number) == [mine]
"""";

    private const string OldText = """"


def test_an_old_number_leads_to_the_current_one(rows):
    first = rows.product(rows.maker, rows.number)["§KEY"]
    old = "O-" + rows.tag
    rows.old_number(first, old)
    assert rows.found(value=old, manufacturer=rows.maker) == [first], "the product is found by its old number"
    moved = rows.address(rows.maker, old)
    assert moved.status_code == 307 and moved.headers["location"].endswith(f"/§ADDRESS/{rows.maker}/{rows.number}"), moved.text
    assert rows.address(rows.other, old).status_code == 404, "another manufacturer's code does not find it"
"""";
}
