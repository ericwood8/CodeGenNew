using CodeGenNew.Core.OrderQuantity;
using CodeGenNew.Core.Naming;
using CodeGenNew.Core.Sql;

namespace CodeGenNew.Core.Python;

/// <summary> <c>tests/test_order_quantity.py</c> of the Python API (PY_TestOrderQuantity), beside the <c>conftest.py</c> the other feature tests share: each case adds a product with a rule of its own, saves
/// lines of it, and removes them again. The words are <see cref="OrderQuantityWords"/>. </summary>
public static class PythonOrderQuantityTests
{
    /// <summary> Whether the tests are written: <c>PythonTests</c>, a line table the tests can fill, over a database the shared conftest can open (not SQL Server). </summary>
    public static bool Applies(DatabaseModel database, ProjectSettings project) =>
        project.PythonTests && DialectInfo.For(database.Dialect).RunsPythonTests && OrderQuantityTestPlan.For(database, project) is not null;

    public static string Conftest(ProjectSettings project, SqlDialect dialect) => PythonApprovalTests.Conftest(project, dialect);

    public static string File(DatabaseModel database, ProjectSettings project)
    {
        var plan = OrderQuantityTestPlan.For(database, project)!;
        var s = plan.Shape;
        bool tenanted = project.ApiAuth && project.TenantTable is not null;
        string auth = !project.ApiAuth ? "" : "from app.auth import ADMIN_ROLE, CurrentUser, require_user\n";
        string tenant = tenanted ? ", tenant_id=1" : "";
        string signIn = project.ApiAuth ? $"    app.dependency_overrides[require_user] = lambda: CurrentUser(name=\"zz_rules\", role=ADMIN_ROLE, owner_id=None{tenant})\n" : "";
        string signOut = project.ApiAuth ? "    app.dependency_overrides.pop(require_user, None)\n" : "";
        string Row(OrderQuantityTestRow row) =>
            $"({PythonNames.Str(row.Route)}, {PythonNames.Str(row.Body)}, [{string.Join(", ", row.Parents.Select(p => $"({PythonNames.Str(p.Field)}, {PythonNames.Str(p.Route)}, {PythonNames.Str(p.Key)})"))}], "
            + $"[{string.Join(", ", row.Unique.Select(u => $"({PythonNames.Str(u.Field)}, {u.Length})"))}])";
        var rule = new List<string>();
        if (s.Minimum is not null)
            rule.Add($"\"{JsonNames.Camel(s.Minimum.Name)}\": {OrderQuantityTestPlan.Minimum}");
        if (s.Multiple is not null)
            rule.Add($"\"{JsonNames.Camel(s.Multiple.Name)}\": {OrderQuantityTestPlan.Multiple}");
        return TemplateText.FillAll(Text, ("§AUTHIMPORT\n", auth), ("§SIGNIN", signIn), ("§SIGNOUT", signOut), ("§PRODUCTROW", Row(plan.Product)), ("§LINEROW", Row(plan.Line)),
            ("§RULEVALUES", "{" + string.Join(", ", rule) + "}"), ("§PRODUCTKEY", JsonNames.Camel(s.ProductKey.Name)), ("§KEY", JsonNames.Camel(s.Key.Name)),
            ("§LINK", JsonNames.Camel(s.Link.Name)), ("§QTY", JsonNames.Camel(s.Quantity.Name)), ("§RULE", OrderQuantityPlan.RuleRoute), ("§QUERY", OrderQuantityPlan.ProductQuery),
            ("§ALLOWED", OrderQuantityTestPlan.Allowed.ToString()), ("§REFUSED", string.Join(", ", OrderQuantityTestPlan.Refused(s))), ("§OFF", OrderQuantityTestPlan.Refused(s)[0].ToString()),
            ("§WORDS", OrderQuantityTestPlan.Words(s)), ("§TYPE", OrderQuantityWords.RefusedType)) + "\n";
    }

    private const string Text = """"
"""Order quantity rules: a line is saved only when its quantity follows its product's minimum and multiple, and the refusal names the rule. Written by PY_TestOrderQuantity; regenerated with the tables."""
import json
import uuid

import pytest
from fastapi.testclient import TestClient

§AUTHIMPORT
PRODUCT = §PRODUCTROW
LINE = §LINEROW
RULE = §RULEVALUES


class Rows:
    """Adds a product with a rule of its own and lines of it, and takes them out again."""

    def __init__(self, client):
        self.client = client
        self.made = []

    def body(self, row, **values):
        route, text, parents, unique = row
        body = json.loads(text)
        for field, parent, key in parents:
            listed = self.client.get(parent)
            assert listed.status_code == 200, listed.text
            if not listed.json():
                pytest.skip(f"no row to point at in {parent}")
            body[field] = listed.json()[0][key]
        for field, length in unique:
            body[field] = ("zz" + uuid.uuid4().hex)[:length]
        return route, {**body, **values}

    def add(self, row, key, **values):
        route, body = self.body(row, **values)
        reply = self.client.post(route, json=body)
        if reply.status_code == 201:
            self.made.append(f"{route}/{reply.json()[key]}")
        return reply

    def product(self):
        made = self.add(PRODUCT, "§PRODUCTKEY", **RULE)
        assert made.status_code == 201, made.text
        return made.json()["§PRODUCTKEY"]

    def line(self, product, quantity):
        return self.add(LINE, "§KEY", **{"§LINK": product, "§QTY": quantity})

    def remove(self):
        for address in reversed(self.made):
            self.client.delete(address)


@pytest.fixture
def rows(application):
    """A client over a scratch database; the rows a test adds are removed after it."""
    app, _ = application
§SIGNIN    made = Rows(TestClient(app))
    yield made
    made.remove()
§SIGNOUT

def refused(reply):
    return reply.status_code == 400 and "§TYPE" in reply.text and "§WORDS" in reply.json()["detail"]


def test_the_rule_of_a_product_is_answered(rows):
    product = rows.product()
    rule = rows.client.get(LINE[0] + "/§RULE", params={"§QUERY": product}).json()
    assert rule["text"] == "§WORDS" and float(rule["first"]) <= §ALLOWED, rule


def test_a_quantity_the_rule_does_not_allow_is_refused_with_the_rule(rows):
    product = rows.product()
    for quantity in (§REFUSED,):
        assert refused(rows.line(product, quantity)), quantity
    made = rows.line(product, §ALLOWED)
    assert made.status_code == 201, made.text


def test_a_change_the_rule_does_not_allow_saves_nothing(rows):
    product = rows.product()
    row = rows.line(product, §ALLOWED).json()
    address = f"{LINE[0]}/{row['§KEY']}"
    changed = rows.client.put(address, json={**row, "§QTY": §OFF})
    assert refused(changed), changed.text
    assert float(rows.client.get(address).json()["§QTY"]) == §ALLOWED
"""";
}
