"""Removes the products the manufacturer number checks left behind (their makers are SQ or EA and five digits, or R and seven hex digits), with their old numbers, through a running generated API.

  python manufacturer_number_cleanup.py <base url>
"""
import re
import sys

import httpx

client = httpx.Client(base_url=sys.argv[1].rstrip("/"), timeout=120)
made = re.compile(r"(SQ|EA)\d{5}|R[0-9A-F]{7}", re.IGNORECASE)
products = {row["manufacturerProductId"] for row in client.get("/api/manufacturerproducts").raise_for_status().json() if made.fullmatch(row["manufacturerCode"])}
numbers = [row["manufacturerProductNumberId"] for row in client.get("/api/manufacturerproductnumbers").raise_for_status().json() if row["manufacturerProductId"] in products]
for key in numbers:
    client.delete(f"/api/manufacturerproductnumbers/{key}").raise_for_status()
for key in products:
    client.delete(f"/api/manufacturerproducts/{key}").raise_for_status()
print(f"ok   removed {len(products)} products and {len(numbers)} old numbers")
