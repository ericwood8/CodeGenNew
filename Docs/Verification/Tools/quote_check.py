"""Plays the quote rules against a running API (ASP.NET, Python or Rust) over a fresh copy of Schemas/quotes.sql.

    python quote_check.py <base url>

Settings: QuoteTables=SalesQuote:SalesQuoteLine:SalesOrder:SalesOrderLine (seller side) and
RfqTables=RequestForQuotation:RequestForQuotationLine:Quotation:QuotationLine:PurchaseOrder:PurchaseOrderLine (buyer side).
Seller rows: quote 1 a draft with two lines, 2 a submitted quote whose validity has passed, 3 a draft to revise, 4 a draft with no lines. Buyer rows: request 1 (200 bolts, 50 nuts) with
quotations 1 (supplier 2, draft, 3010.00), 2 (supplier 3, superseded), 3 (supplier 3, submitted, 2905.00) and 4 (supplier 4, submitted, prices the bolts only); request 2 has none.
"""
import json
import sys
import urllib.error
import urllib.request

BASE = ""
FAILED = []


def call(method, path, body=None):
    request = urllib.request.Request(BASE + path, method=method, data=None if body is None else json.dumps(body).encode(), headers={"Content-Type": "application/json"})
    try:
        with urllib.request.urlopen(request, timeout=30) as response:
            status, raw = response.status, response.read().decode()
    except urllib.error.HTTPError as error:
        status, raw = error.code, error.read().decode()
    try:
        return status, json.loads(raw) if raw else None
    except ValueError:
        return status, raw


def check(label, condition, detail=None):
    print(("ok   " if condition else "FAIL ") + label + ("" if condition else f": {detail}"))
    if not condition:
        FAILED.append(label)


def kind(answer):
    return answer.get("type", "") if isinstance(answer, dict) else ""


def near(value, expected):
    return isinstance(value, (int, float)) and abs(value - expected) < 1e-6


def rule(status, answer, words=""):
    return status == 409 and "quote-rule" in kind(answer) and words in str(answer.get("detail", ""))


def get(path):
    status, answer = call("GET", path)
    return answer if status == 200 else None


def quote_body(**more):
    body = {"customerId": 1, "revisionNo": 1, "status": "draft", "currencyCode": "USD", "quotedOn": "2026-11-01", "validUntil": "2099-12-31", "notes": "n"}
    body.update(more)
    return body


def seller():
    status, answer = call("POST", "/api/salesquotes/1/accept")
    check("a draft quote is accepted", status == 200 and answer.get("quote") == 1 and answer.get("status") == "accepted" and answer.get("order"), (status, answer))
    order = answer.get("order") if status == 200 else None
    row = get("/api/salesorders/%s" % order) if order else None
    check("the order is the customer's, placed, and holds the quote's total: 100 at 0.90 and 40 at 0.45 are 108.00", row is not None and row.get("customerId") == 1 and row.get("status") == "placed" and near(row.get("total"), 108.0), row)
    status, lines = call("GET", "/api/salesorderlines?page=1&pageSize=50")
    mine = [x for x in (lines.get("items", lines) if isinstance(lines, dict) else lines or []) if x.get("salesOrderId") == order]
    check("the order has the quote's two lines with the item's number and the quote's price", len(mine) == 2 and sorted((x["itemNumber"], x["quantity"], round(float(x["unitPrice"]), 2)) for x in mine) == [("BOLT-1", 100, 0.9), ("NUT-1", 40, 0.45)], mine)
    quote = get("/api/salesquotes/1")
    check("the quote is accepted, dated and names its order", quote is not None and quote.get("status") == "accepted" and quote.get("acceptedOn") and quote.get("salesOrderId") == order, quote)
    status, answer = call("POST", "/api/salesquotes/1/accept")
    check("an accepted quote is not accepted again", rule(status, answer, "draft or submitted"), (status, answer))
    status, answer = call("PUT", "/api/salesquotes/1", {**quote, "notes": "changed"} if quote else {})
    check("an accepted quote cannot be changed", rule(status, answer, "accepted or superseded"), (status, answer))
    status, answer = call("DELETE", "/api/salesquotes/1")
    check("an accepted quote cannot be deleted", rule(status, answer, "accepted or superseded"), (status, answer))
    status, answer = call("POST", "/api/salesquotelines", {"salesQuoteId": 1, "itemId": 3, "quantity": 1, "unitPrice": 0.1})
    check("a line cannot be added to an accepted quote", rule(status, answer, "accepted or superseded"), (status, answer))
    status, answer = call("PUT", "/api/salesquotelines/1", {"salesQuoteLineId": 1, "salesQuoteId": 1, "itemId": 1, "quantity": 99, "unitPrice": 0.9})
    check("a line of an accepted quote cannot be changed", rule(status, answer, "accepted or superseded"), (status, answer))
    status, answer = call("DELETE", "/api/salesquotelines/1")
    check("a line of an accepted quote cannot be deleted", rule(status, answer, "accepted or superseded"), (status, answer))

    status, answer = call("POST", "/api/salesquotes/2/accept")
    check("a quote whose validity date has passed is not accepted", rule(status, answer, "validity date"), (status, answer))
    status, answer = call("POST", "/api/salesquotes/4/accept")
    check("a quote with no lines is not accepted", rule(status, answer, "no lines"), (status, answer))
    status, answer = call("POST", "/api/salesquotes/999/accept")
    check("a quote that is not there is 404", status == 404, (status, answer))
    status, answer = call("POST", "/api/salesquotes/expire-due")
    check("expire-due marks the quote whose validity has passed", status == 200 and answer.get("expired") == 1, (status, answer))
    check("and the quote is expired", (get("/api/salesquotes/2") or {}).get("status") == "expired")
    status, answer = call("POST", "/api/salesquotes/expire-due")
    check("a second expire-due finds nothing", status == 200 and answer.get("expired") == 0, (status, answer))

    status, answer = call("POST", "/api/salesquotes", quote_body(status="accepted", acceptedOn="2026-11-02"))
    check("a quote is not made accepted by hand", rule(status, answer, "accepting or revising"), (status, answer))
    status, answer = call("POST", "/api/salesquotes", quote_body())
    check("a draft quote is saved", status == 201, (status, answer))
    made = answer.get("salesQuoteId") if status == 201 else None
    if made:
        status, answer = call("PUT", f"/api/salesquotes/{made}", quote_body(salesQuoteId=made, notes="edited"))
        check("a draft quote is edited", status in (200, 204), (status, answer))
        status, answer = call("PUT", f"/api/salesquotes/{made}", quote_body(salesQuoteId=made, status="superseded"))
        check("a draft quote is not made superseded by hand", rule(status, answer, "accepting or revising"), (status, answer))
        status, answer = call("DELETE", f"/api/salesquotes/{made}")
        check("a draft quote is deleted", status in (200, 204), (status, answer))

    status, answer = call("POST", "/api/salesquotes/3/revise")
    check("a draft quote is revised into the next revision", status == 201 and answer.get("previous") == 3 and answer.get("revision") == 2 and answer.get("quote"), (status, answer))
    new = answer.get("quote") if status == 201 else None
    old = get("/api/salesquotes/3")
    check("the earlier revision is superseded", old is not None and old.get("status") == "superseded", old)
    row = get(f"/api/salesquotes/{new}") if new else None
    check("the new revision is a draft that follows the earlier one and keeps its customer, validity and note", row is not None and row.get("status") == "draft" and row.get("revisionNo") == 2 and row.get("previousSalesQuoteId") == 3
          and row.get("customerId") == 2 and str(row.get("validUntil", "")).startswith("2099-12-31") and row.get("notes") == "to revise" and row.get("acceptedOn") is None, row)
    status, lines = call("GET", "/api/salesquotelines?page=1&pageSize=50")
    copied = [x for x in (lines.get("items", lines) if isinstance(lines, dict) else lines or []) if x.get("salesQuoteId") == new]
    check("and has the same lines", sorted((x["itemId"], x["quantity"], round(float(x["unitPrice"]), 2)) for x in copied) == [(1, 5, 1.0), (3, 50, 0.08)], copied)
    status, answer = call("POST", "/api/salesquotes/3/revise")
    check("a superseded quote is not revised", rule(status, answer, "cannot be revised"), (status, answer))
    status, answer = call("POST", "/api/salesquotes/1/revise")
    check("an accepted quote is not revised", rule(status, answer, "cannot be revised"), (status, answer))
    status, answer = call("POST", "/api/salesquotes/999/revise")
    check("a quote that is not there is 404", status == 404, (status, answer))
    if new:
        status, answer = call("POST", f"/api/salesquotes/{new}/accept")
        check("the new revision is accepted", status == 200, (status, answer))


def buyer():
    status, answer = call("GET", "/api/requestforquotations/1/compare")
    check("compare answers the request", status == 200 and answer.get("request") == 1 and answer.get("status") == "sent", (status, answer))
    if status != 200:
        return
    lines = answer["lines"]
    check("it has the request's two lines with their quantities", [(x["line"], x["quantity"]) for x in lines] == [(1, 200), (2, 50)] and lines[0].get("description") == "Bolt, hex head", lines)
    ids = [x["quotation"] for x in answer["quotations"]]
    check("it holds the quotations still in play and leaves out a superseded one", ids == [1, 3, 4], ids)
    totals = {x["quotation"]: x["total"] for x in answer["quotations"]}
    check("a quotation that prices every line has its total", near(totals[1], 3010.0) and near(totals[3], 2905.0), totals)
    check("a quotation that leaves a line out has none", totals[4] is None and not [x for x in answer["quotations"] if x["quotation"] == 4][0]["complete"], answer["quotations"])
    check("the cheapest complete quotation is named", answer.get("best") == 3, answer.get("best"))
    first = lines[0]
    check("each line lists what each quotation offers and the cheapest for it", sorted((o["quotation"], round(o["price"], 2)) for o in first["offers"]) == [(1, 9.8), (3, 9.4), (4, 10.1)] and first["cheapest"] == 3, first)
    check("a supplier is named", all(x.get("supplierName") for x in answer["quotations"]), answer["quotations"])
    status, answer = call("GET", "/api/requestforquotations/999/compare")
    check("a request that is not there is 404", status == 404, (status, answer))
    status, answer = call("GET", "/api/requestforquotations/2/compare")
    check("a request nobody answered compares to nothing", status == 200 and answer["quotations"] == [] and answer.get("best") is None, (status, answer))

    status, answer = call("POST", "/api/quotations/3/accept")
    check("the chosen quotation is accepted", status == 200 and answer.get("quote") == 3 and answer.get("order"), (status, answer))
    order = answer.get("order") if status == 200 else None
    row = get("/api/purchaseorders/%s" % order) if order else None
    check("the purchase order is the supplier's, placed, and holds the quotation's total", row is not None and row.get("supplierPartyId") == 3 and row.get("status") == "placed" and near(row.get("total"), 2905.0), row)
    status, lines = call("GET", "/api/purchaseorderlines?page=1&pageSize=50")
    mine = [x for x in (lines.get("items", lines) if isinstance(lines, dict) else lines or []) if x.get("purchaseOrderId") == order]
    check("its lines are the request's items and quantities at the quotation's prices", sorted((x["itemId"], x["quantity"], round(float(x["unitPrice"]), 2)) for x in mine) == [(1, 200, 9.4), (2, 50, 20.5)], mine)
    quotation = get("/api/quotations/3")
    check("the quotation is accepted and names the order", quotation is not None and quotation.get("status") == "accepted" and quotation.get("purchaseOrderId") == order and quotation.get("acceptedOn"), quotation)
    check("the others that were open are rejected", [(get(f"/api/quotations/{i}") or {}).get("status") for i in (1, 4)] == ["rejected", "rejected"])
    check("and the superseded one stays superseded", (get("/api/quotations/2") or {}).get("status") == "superseded")
    check("the request is closed", (get("/api/requestforquotations/1") or {}).get("status") == "closed")
    status, answer = call("POST", "/api/quotations/1/accept")
    check("a rejected quotation is not accepted", rule(status, answer, "draft or submitted"), (status, answer))
    status, answer = call("PUT", "/api/quotations/3", {**quotation, "currencyCode": "EUR"} if quotation else {})
    check("an accepted quotation cannot be changed", rule(status, answer, "accepted or superseded"), (status, answer))
    status, answer = call("PUT", "/api/quotationlines/5", {"quotationLineId": 5, "quotationId": 3, "requestForQuotationLineId": 1, "unitPrice": 1, "leadTimeDays": 1})
    check("a line of an accepted quotation cannot be changed", rule(status, answer, "accepted or superseded"), (status, answer))
    status, answer = call("POST", "/api/quotations/1/revise")
    check("a rejected quotation can be revised", status == 201 and answer.get("revision") == 2, (status, answer))
    again = answer.get("quote") if status == 201 else None
    if again:
        status, answer = call("POST", f"/api/quotations/{again}/accept")
        check("but not accepted once the request is closed", rule(status, answer, "request for quotation is already closed"), (status, answer))
    status, answer = call("GET", "/api/requestforquotations/1/compare")
    check("compare after the award shows the accepted quotation", status == 200 and 3 in [x["quotation"] for x in answer["quotations"]] and [x for x in answer["quotations"] if x["quotation"] == 3][0]["status"] == "accepted", (status, answer))
    status, answer = call("POST", "/api/quotations/expire-due")
    check("expire-due answers on the quotation table too", status == 200 and "expired" in answer, (status, answer))


def main():
    seller()
    buyer()
    if FAILED:
        print(f"{len(FAILED)} failed")
        sys.exit(1)
    print("all passed")


if __name__ == "__main__":
    BASE = sys.argv[1].rstrip("/")
    main()
