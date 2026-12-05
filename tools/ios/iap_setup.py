"""Idempotently configure Repair Town's eight App Store Connect IAP drafts.

Run only in GitHub Actions with the existing App Manager API key. This script
does not submit anything for App Review or accept an Apple agreement.
"""

import json
import os
from pathlib import Path
import sys
import urllib.error
import urllib.parse
import urllib.request

from testflight_group import jwt


BASE = "https://api.appstoreconnect.apple.com"
PRODUCTS = (
    ("remove_ads", "NON_CONSUMABLE", "3.99", "Reklamsız ödüller", "Ad-free rewards", "Reklam ödülleri reklam izlemeden verilir.", "Ad rewards instantly, no ads to watch."),
    ("starter_pack", "NON_CONSUMABLE", "2.99", "Başlangıç paketi", "Starter pack", "100 elmas, 5.000 altın, reklamsız ödüller.", "100 diamonds, 5,000 gold, ad-free rewards."),
    ("gems_50", "CONSUMABLE", "0.99", "50 elmas", "50 diamonds", "Oyun içinde 50 elmas verir.", "Adds 50 diamonds to the game."),
    ("gems_300", "CONSUMABLE", "4.99", "300 elmas", "300 diamonds", "Oyun içinde 300 elmas verir.", "Adds 300 diamonds to the game."),
    ("gems_1000", "CONSUMABLE", "12.99", "1000 elmas", "1000 diamonds", "Oyun içinde 1000 elmas verir.", "Adds 1,000 diamonds to the game."),
    ("gold_small", "CONSUMABLE", "1.99", "4 saatlik altın", "4 hours of gold", "Dört saatlik oyun geliri kadar altın verir.", "Adds gold equal to four hours of game income."),
    ("gold_big", "CONSUMABLE", "4.99", "24 saatlik altın", "24 hours of gold", "Yirmi dört saatlik oyun geliri kadar altın verir.", "Adds gold equal to twenty-four hours of game income."),
    ("chest_bundle", "CONSUMABLE", "5.99", "3 altın sandık", "3 gold chests", "3 altın sandık Sandıklarım'a eklenir.", "3 gold chests are added to My chests."),
)


def call(method, path, payload=None):
    body = json.dumps(payload, ensure_ascii=False).encode() if payload is not None else None
    request = urllib.request.Request(
        BASE + path, data=body, method=method,
        headers={"Authorization": "Bearer " + jwt(), "Content-Type": "application/json"},
    )
    try:
        with urllib.request.urlopen(request, timeout=40) as response:
            return json.load(response) if response.status != 204 else {}
    except urllib.error.HTTPError as error:
        try:
            detail = json.loads(error.read().decode("utf-8", "replace"))
            summary = "; ".join(item.get("detail", item.get("title", "")) for item in detail.get("errors", []))
        except (ValueError, UnicodeDecodeError):
            summary = "No JSON error detail"
        raise RuntimeError(f"HTTP {error.code} {method} {path.split('?')[0]}: {summary[:300]}") from None


def pages(path):
    while path:
        result = call("GET", path)
        yield from result.get("data", [])
        next_url = result.get("links", {}).get("next")
        path = next_url.removeprefix(BASE) if next_url else None


def ensure_version(product_id):
    versions = list(pages(f"/v2/inAppPurchases/{product_id}/versions?limit=100"))
    draft = next((v for v in versions if v.get("attributes", {}).get("state") == "PREPARE_FOR_SUBMISSION"), None)
    if draft:
        return draft["id"]
    if versions:
        print("  Existing version is not editable; skipping metadata")
        return None
    payload = {"data": {"type": "inAppPurchaseVersions", "relationships": {
        "inAppPurchase": {"data": {"type": "inAppPurchases", "id": product_id}}
    }}}
    return call("POST", "/v1/inAppPurchaseVersions", payload)["data"]["id"]


def ensure_localizations(version_id, row):
    existing = {item["attributes"]["locale"]: item for item in pages(f"/v1/inAppPurchaseVersions/{version_id}/localizations?limit=100")}
    for locale, name, description in (("tr", row[3], row[5]), ("en-US", row[4], row[6])):
        if locale in existing:
            current = existing[locale]
            if current["attributes"].get("name") != name or current["attributes"].get("description") != description:
                call("PATCH", f"/v2/inAppPurchaseLocalizations/{current['id']}", {"data": {
                    "type": "inAppPurchaseLocalizations", "id": current["id"],
                    "attributes": {"name": name, "description": description},
                }})
                print("  Localization updated:", locale)
            continue
        payload = {"data": {"type": "inAppPurchaseLocalizations", "attributes": {
            "locale": locale, "name": name, "description": description,
        }, "relationships": {"version": {"data": {"type": "inAppPurchaseVersions", "id": version_id}}}}}
        call("POST", "/v2/inAppPurchaseLocalizations", payload)
        print("  Localization:", locale)


def ensure_price(product_id, dollars):
    try:
        schedule = call("GET", f"/v2/inAppPurchases/{product_id}/iapPriceSchedule")
        if schedule.get("data"):
            print("  Price schedule already exists; no overwrite")
            return
    except RuntimeError as error:
        if not str(error).startswith("HTTP 404 "):
            raise
    query = urllib.parse.urlencode({"filter[territory]": "USA", "limit": "200"})
    points = pages(f"/v2/inAppPurchases/{product_id}/pricePoints?{query}")
    point = next((p for p in points if p.get("attributes", {}).get("customerPrice") == dollars), None)
    if point is None:
        raise RuntimeError(f"No USA price point for USD {dollars}")
    price_ref = "${initial-price}"
    payload = {"data": {"type": "inAppPurchasePriceSchedules", "relationships": {
        "inAppPurchase": {"data": {"type": "inAppPurchases", "id": product_id}},
        "baseTerritory": {"data": {"type": "territories", "id": "USA"}},
        "manualPrices": {"data": [{"type": "inAppPurchasePrices", "id": price_ref}]},
    }}, "included": [{"type": "inAppPurchasePrices", "id": price_ref,
        "attributes": {"startDate": None}, "relationships": {
            "inAppPurchaseV2": {"data": {"type": "inAppPurchases", "id": product_id}},
            "inAppPurchasePricePoint": {"data": {"type": "inAppPurchasePricePoints", "id": point["id"]}},
        }}]}
    call("POST", "/v1/inAppPurchasePriceSchedules", payload)
    print("  USA price: USD", dollars)


def ensure_availability(product_id, territories):
    try:
        current = call("GET", f"/v2/inAppPurchases/{product_id}/inAppPurchaseAvailability")
        if current.get("data"):
            print("  Availability already exists")
            return
    except RuntimeError as error:
        if not str(error).startswith("HTTP 404 "):
            raise
    payload = {"data": {"type": "inAppPurchaseAvailabilities", "attributes": {
        "availableInNewTerritories": True,
    }, "relationships": {
        "inAppPurchase": {"data": {"type": "inAppPurchases", "id": product_id}},
        "availableTerritories": {"data": [
            {"type": "territories", "id": territory} for territory in territories
        ]},
    }}}
    call("POST", "/v1/inAppPurchaseAvailabilities", payload)
    print("  Available territories:", len(territories))


def ensure_screenshot(product_id, screenshot):
    path = f"/v2/inAppPurchases/{product_id}/appStoreReviewScreenshot"
    try:
        existing = call("GET", path).get("data")
    except RuntimeError as error:
        if not str(error).startswith("HTTP 404 "):
            raise
        existing = None
    if existing and existing.get("attributes", {}).get("assetDeliveryState", {}).get("state") == "COMPLETE":
        print("  Review screenshot already complete")
        return
    if existing and existing.get("attributes", {}).get("uploaded"):
        print("  Review screenshot already uploaded")
        return
    if existing:
        raise RuntimeError("Review screenshot upload reserved but incomplete; inspect in App Store Connect")
    content = screenshot.read_bytes()
    payload = {"data": {"type": "inAppPurchaseAppStoreReviewScreenshots", "attributes": {
        "fileName": screenshot.name, "fileSize": len(content),
    }, "relationships": {"inAppPurchaseV2": {"data": {
        "type": "inAppPurchases", "id": product_id,
    }}}}}
    reserved = call("POST", "/v1/inAppPurchaseAppStoreReviewScreenshots", payload)["data"]
    for operation in reserved["attributes"].get("uploadOperations", []):
        offset = operation["offset"]
        chunk = content[offset:offset + operation["length"]]
        headers = {entry["name"]: entry["value"] for entry in operation.get("requestHeaders", [])}
        request = urllib.request.Request(operation["url"], data=chunk,
                                         headers=headers, method=operation["method"])
        with urllib.request.urlopen(request, timeout=120) as response:
            if response.status >= 300:
                raise RuntimeError(f"Screenshot upload status {response.status}")
    if not reserved["attributes"].get("uploadOperations"):
        raise RuntimeError("Apple returned no review screenshot upload operation")
    call("PATCH", f"/v1/inAppPurchaseAppStoreReviewScreenshots/{reserved['id']}",
         {"data": {"type": "inAppPurchaseAppStoreReviewScreenshots", "id": reserved["id"],
                   "attributes": {"uploaded": True}}})
    print("  Review screenshot uploaded")


def main():
    bundle = os.environ["APP_BUNDLE_ID"]
    app_query = urllib.parse.urlencode({"filter[bundleId]": bundle})
    apps = call("GET", f"/v1/apps?{app_query}")["data"]
    if len(apps) != 1:
        raise RuntimeError("Expected exactly one Repair Town app")
    app_id = apps[0]["id"]
    found = {item["attributes"]["productId"]: item for item in pages(f"/v1/apps/{app_id}/inAppPurchasesV2?limit=200")}
    print("Existing IAP products:", ", ".join(sorted(found)) or "none")
    if os.environ.get("IAP_MODE") == "inspect":
        for sku, product in sorted(found.items()):
            checks = []
            for segment in ("inAppPurchaseAvailability", "appStoreReviewScreenshot"):
                try:
                    checks.append(segment + "=" + str(bool(call("GET", f"/v2/inAppPurchases/{product['id']}/{segment}").get("data"))))
                except RuntimeError as error:
                    checks.append(segment + "=" + ("missing" if str(error).startswith("HTTP 404 ") else str(error)))
            print("Inspect:", sku, product["attributes"].get("state"), *checks)
        return
    territories = [item["id"] for item in pages("/v1/territories?limit=200")]
    if not territories:
        raise RuntimeError("Apple returned no territories")
    screenshot = Path(__file__).resolve().parents[2] / "docs/screenshots/v20/26-iap-review.png"
    if not screenshot.is_file():
        raise RuntimeError("Review screenshot is missing")
    errors = []
    for row in PRODUCTS:
        sku, kind, dollars = row[:3]
        try:
            product = found.get(sku)
            if product is None:
                payload = {"data": {"type": "inAppPurchases", "attributes": {
                    "name": row[4], "productId": sku, "inAppPurchaseType": kind,
                    "reviewNote": "Available in Repair Town's in-game Shop; digital game currency or ad-free rewards.",
                }, "relationships": {"app": {"data": {"type": "apps", "id": app_id}}}}}
                product = call("POST", "/v2/inAppPurchases", payload)["data"]
                print("Created:", sku)
            else:
                print("Existing:", sku)
                if product["attributes"]["inAppPurchaseType"] != kind:
                    raise RuntimeError("Product type differs from game code")
            version_id = ensure_version(product["id"])
            if version_id:
                ensure_localizations(version_id, row)
            ensure_price(product["id"], dollars)
            ensure_availability(product["id"], territories)
            ensure_screenshot(product["id"], screenshot)
            current = call("GET", f"/v2/inAppPurchases/{product['id']}")["data"]
            print("  State:", current["attributes"]["state"])
        except RuntimeError as error:
            print("ERROR", sku, str(error))
            errors.append(sku)
            if "HTTP 403 POST /v2/inAppPurchases" in str(error):
                print("Paid Apps Agreement or API role may block product creation. Stopping.")
                break
    if errors:
        print("Incomplete:", ", ".join(errors))
        sys.exit(1)


if __name__ == "__main__":
    main()
