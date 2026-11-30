using CodeGenNew.Core.Sql;
using CodeGenNew.Core.Stock;

namespace CodeGenNew.Core.Python;

/// <summary> <c>tests/test_stock.py</c> of the Python API (PY_TestStock), beside the <c>conftest.py</c> the approval tests share: the cases receive, reserve, commit, release and count stock of an item of their own through the routes of the stock ledger
/// and play the rules (<see cref="StockWords"/>). A ledger keeps its rows, so they stay in the scratch database. </summary>
public static class PythonStockTests
{
    public static bool Applies(DatabaseModel database, ProjectSettings project) =>
        project.PythonTests && DialectInfo.For(database.Dialect).RunsPythonTests && (StockTestPlan.For(database, project) is not null || StockTestPlan.For(database, project, placed: true) is not null);

    public static string File(DatabaseModel database, ProjectSettings project)
    {
        var plain = StockTestPlan.For(database, project);
        var placed = StockTestPlan.For(database, project, placed: true);
        var plan = plain ?? placed!;
        string auth = project.ApiAuth ? "from app.auth import CurrentUser, require_user\n" : "";
        string signIn = project.ApiAuth ? "    app.dependency_overrides[require_user] = lambda: CurrentUser(name=\"zz_stock\", role=None, owner_id=None)\n" : "";
        string signOut = project.ApiAuth ? "    app.dependency_overrides.pop(require_user, None)\n" : "";
        var names = new (string, string)[]
        {
            ("§AUTHIMPORT\n", auth), ("§SIGNIN", signIn), ("§SIGNOUT", signOut),
            ("§LEDGERROUTE", PythonNames.Str(plan.LedgerRoute)), ("§ITEMROW", PythonNames.Str(plan.ItemRow)), ("§LEDGERITEM", plan.LedgerItemJson), ("§LEDGERKEY", plan.LedgerKeyJson),
            ("§T_SHORT", StockWords.ShortType), ("§T_CLOSED", StockWords.ClosedType), ("§T_BELOW", StockWords.BelowReservedType), ("§T_UNKNOWN", StockWords.UnknownType),
        };
        string text = (plain is null ? "" : TemplateText.FillAll(CaseText, names)) + (placed is null ? "" : (plain is null ? "" : "\n\n\n") + Placed(placed));
        return TemplateText.FillAll(HeadText, names) + "\n" + (placed is null ? "" : "ITEM_FOR_PLACES = json.loads(" + PythonNames.Str(placed.ItemRow) + ")\n") + "\n\n" + AddText + "\n\n\n" + TemplateText.FillAll(SignInText, names) + "\n\n" + text + "\n";
    }

    private static string Placed(StockTestPlan plan) => TemplateText.FillAll(PlaceText, [
        ("§LEDGERROUTE", PythonNames.Str(plan.LedgerRoute)), ("§PLACEROW", PythonNames.Str(plan.PlaceRow!)), ("§T_SHORT", StockWords.ShortType),
    ]);

    private const string HeadText = """"
"""Stock through the routes of the ledger: a receipt puts stock on hand, a reservation takes it out of what is available with one guarded update, a commit turns a hold into a sale, a release gives it back and a stock-take writes an adjustment row."""
import json
import uuid

import pytest
from fastapi.testclient import TestClient

§AUTHIMPORT
LEDGER = §LEDGERROUTE
ITEM = json.loads(§ITEMROW)
"""";

    private const string AddText = """"
def add_row(client, row) -> int:
    """Adds a row the tests need, its parents first, with unique values of its own; the new key."""
    body = dict(row["body"])
    for member, parent in row["parents"].items():
        body[member] = add_row(client, parent)
    for member, length in row["unique"].items():
        body[member] = uuid.uuid4().hex[:length]
    made = client.post(row["route"], json=body)
    assert made.status_code == 201, made.text
    return made.json()[row["key"]]
"""";

    private const string SignInText = """"
@pytest.fixture
def signed_in(application):
    """A client over a scratch database."""
    app, _ = application
§SIGNIN    yield TestClient(app)
§SIGNOUT
"""";

    private const string CaseText = """"
class Stock:
    def __init__(self, client):
        self.client = client

    def item(self):
        return add_row(self.client, ITEM)

    def post(self, route, body=None):
        return self.client.post(f"{LEDGER}/{route}", json=body or {})

    def level(self, item):
        answer = self.client.get(f"{LEDGER}/available", params={"item": item})
        assert answer.status_code == 200, answer.text
        body = answer.json()
        return body["onHand"], body["reserved"], body["available"]


@pytest.fixture
def stock(signed_in):
    return Stock(signed_in)


def test_a_receipt_a_reservation_and_a_commit_move_the_level_and_write_the_ledger(stock):
    item = stock.item()
    assert stock.post("receive", {"item": item, "quantity": 10}).status_code == 201
    hold = stock.post("reserve", {"item": item, "quantity": 4})
    assert hold.status_code == 201, hold.text
    assert stock.level(item) == (10, 4, 6)
    sold = stock.post(f"commit/{hold.json()['reservation']}")
    assert sold.status_code == 200, sold.text
    assert stock.level(item) == (6, 0, 6), "a sale takes the quantity from on hand and from reserved"
    assert stock.post(f"commit/{hold.json()['reservation']}").status_code == 409, "a hold is committed once"


def test_the_last_item_goes_to_one_buyer_and_a_release_gives_a_hold_back(stock):
    item = stock.item()
    stock.post("receive", {"item": item, "quantity": 3})
    first = stock.post("reserve", {"item": item, "quantity": 3})
    assert first.status_code == 201, first.text
    refused = stock.post("reserve", {"item": item, "quantity": 1})
    assert refused.status_code == 409 and "§T_SHORT" in refused.text, refused.text
    assert stock.post(f"release/{first.json()['reservation']}").status_code == 200
    assert stock.level(item) == (3, 0, 3)
    closed = stock.post(f"commit/{first.json()['reservation']}")
    assert closed.status_code == 409 and "§T_CLOSED" in closed.text, closed.text
    assert stock.post("commit/987654").status_code == 404


def test_a_stock_take_writes_an_adjustment_and_a_count_below_what_is_reserved_is_refused(stock):
    item = stock.item()
    stock.post("receive", {"item": item, "quantity": 10})
    stock.post("reserve", {"item": item, "quantity": 4})
    below = stock.post("adjust", {"item": item, "counted": 3})
    assert below.status_code == 409 and "§T_BELOW" in below.text, below.text
    counted = stock.post("adjust", {"item": item, "counted": 9})
    assert counted.status_code == 200 and counted.json()["difference"] == -1, counted.text
    assert stock.level(item) == (9, 4, 5)
    checked = stock.client.get(f"{LEDGER}/check").json()
    assert all(row["item"] != item for row in checked["differences"]), "the level agrees with the ledger"


def test_a_ledger_row_is_never_changed_or_deleted(stock):
    item = stock.item()
    stock.post("receive", {"item": item, "quantity": 1})
    rows = stock.client.get(LEDGER, params={"search": "", "pageSize": 200}).json()
    rows = rows if isinstance(rows, list) else rows.get("items") or rows.get("data") or []
    row = next(r for r in rows if r["§LEDGERITEM"] == item)
    key = row["§LEDGERKEY"]
    assert stock.client.put(f"{LEDGER}/{key}", json=row).status_code == 405
    assert stock.client.delete(f"{LEDGER}/{key}").status_code == 405
"""";

    private const string PlaceText = """"
PLACE_LEDGER = §LEDGERROUTE
PLACE = json.loads(§PLACEROW)


class Placed:
    """An item of its own at two locations of its own."""

    def __init__(self, client):
        self.client = client
        self.item = add_row(client, ITEM_FOR_PLACES)
        self.here = add_row(client, PLACE)
        self.there = add_row(client, PLACE)

    def post(self, route, at, **more):
        return self.client.post(f"{PLACE_LEDGER}/{route}", json={"item": self.item, "location": at, **more})

    def level(self, at):
        answer = self.client.get(f"{PLACE_LEDGER}/available", params={"item": self.item, "location": at})
        assert answer.status_code == 200, answer.text
        body = answer.json()
        return body["onHand"], body["reserved"], body["available"]


@pytest.fixture
def placed(signed_in):
    return Placed(signed_in)


def test_stock_is_held_at_its_own_location(placed):
    assert placed.post("receive", placed.here, quantity=10).status_code == 201
    hold = placed.post("reserve", placed.here, quantity=4)
    assert hold.status_code == 201, hold.text
    assert placed.level(placed.here) == (10, 4, 6)
    assert placed.level(placed.there) == (0, 0, 0), "the other location has nothing"
    refused = placed.post("reserve", placed.there, quantity=1)
    assert refused.status_code == 409 and "§T_SHORT" in refused.text, refused.text
    assert placed.client.post(f"{PLACE_LEDGER}/commit/{hold.json()['reservation']}").status_code == 200
    assert placed.level(placed.here) == (6, 0, 6)


def test_a_transfer_moves_what_is_available_and_writes_two_ledger_rows(placed):
    placed.post("receive", placed.here, quantity=10)
    placed.post("reserve", placed.here, quantity=4)
    refused = placed.post("transfer", placed.here, to=placed.there, quantity=7)
    assert refused.status_code == 409 and "§T_SHORT" in refused.text, "what is held stays: " + refused.text
    assert placed.post("transfer", placed.here, to=placed.here, quantity=1).status_code == 400
    moved = placed.post("transfer", placed.here, to=placed.there, quantity=6)
    assert moved.status_code == 200, moved.text
    assert placed.level(placed.here) == (4, 4, 0)
    assert placed.level(placed.there) == (6, 0, 6)
    low = placed.client.get(f"{PLACE_LEDGER}/low", params={"location": placed.here}).json()
    assert [row["item"] for row in low] == [placed.item], "nothing is available here any more"
    checked = placed.client.get(f"{PLACE_LEDGER}/check").json()
    assert all(row["item"] != placed.item for row in checked["differences"]), "the levels agree with the ledger"
"""";
}
