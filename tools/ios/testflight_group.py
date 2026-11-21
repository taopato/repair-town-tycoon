"""Wait for an uploaded TestFlight build and give the internal group access.

Runs only in GitHub Actions with App Store Connect API credentials in secrets.
"""

import base64
import json
import os
import subprocess
import tempfile
import time
import urllib.error
import urllib.parse
import urllib.request


API = "https://api.appstoreconnect.apple.com/v1"
BUILD = os.environ.get("BUILD_NUMBER", "")
GROUP_NAME = os.environ.get("GROUP_NAME", "Repair Town İç Test")


def b64(data):
    return base64.urlsafe_b64encode(data).rstrip(b"=").decode("ascii")


def der_length(data, offset):
    first = data[offset]
    offset += 1
    if first < 128:
        return first, offset
    count = first & 127
    return int.from_bytes(data[offset : offset + count], "big"), offset + count


def raw_signature(der):
    if der[0] != 0x30:
        raise ValueError("Unexpected EC signature")
    _, offset = der_length(der, 1)
    values = []
    for _ in range(2):
        if der[offset] != 0x02:
            raise ValueError("Unexpected EC integer")
        length, offset = der_length(der, offset + 1)
        values.append(int.from_bytes(der[offset : offset + length], "big"))
        offset += length
    return b"".join(value.to_bytes(32, "big") for value in values)


def jwt():
    header = {"alg": "ES256", "kid": os.environ["ASC_KEY_ID"], "typ": "JWT"}
    payload = {
        "iss": os.environ["ASC_ISSUER_ID"],
        "aud": "appstoreconnect-v1",
        "exp": int(time.time()) + 900,
    }
    message = (b64(json.dumps(header, separators=(",", ":")).encode()) + "." +
               b64(json.dumps(payload, separators=(",", ":")).encode())).encode()
    key = base64.b64decode(os.environ["ASC_KEY_P8_BASE64"])
    with tempfile.NamedTemporaryFile() as handle:
        handle.write(key)
        handle.flush()
        signature = subprocess.run(
            ["openssl", "dgst", "-sha256", "-sign", handle.name],
            input=message, capture_output=True, check=True,
        ).stdout
    return message.decode() + "." + b64(raw_signature(signature))


def api(method, path, data=None):
    body = json.dumps(data).encode() if data is not None else None
    request = urllib.request.Request(
        API + path, data=body, method=method,
        headers={
            "Authorization": "Bearer " + jwt(),
            "Content-Type": "application/json",
        },
    )
    try:
        with urllib.request.urlopen(request, timeout=30) as response:
            return json.load(response) if response.status != 204 else {}
    except urllib.error.HTTPError as error:
        detail = error.read(600).decode("utf-8", "replace")
        raise RuntimeError(f"App Store Connect {method} {path}: HTTP {error.code} {detail}") from None


def main():
    bundle = os.environ["APP_BUNDLE_ID"]
    apps = api("GET", "/apps?" + urllib.parse.urlencode({"filter[bundleId]": bundle}))
    if len(apps["data"]) != 1:
        raise RuntimeError("Expected one App Store Connect app for bundle ID")
    app_id = apps["data"][0]["id"]
    group = None
    groups = api("GET", "/betaGroups?" + urllib.parse.urlencode({"filter[app]": app_id, "limit": 100}))
    for item in groups["data"]:
        if item["attributes"]["name"] == GROUP_NAME and item["attributes"].get("isInternalGroup"):
            group = item
            break
    if group is None:
        raise RuntimeError("Internal TestFlight group not found")
    print("Internal group found:", GROUP_NAME)
    print("Group has access to all builds:", group["attributes"].get("hasAccessToAllBuilds"))

    for attempt in range(31):
        builds = api("GET", f"/apps/{app_id}/builds?limit=100")
        build = next((item for item in builds["data"] if item["attributes"]["version"] == BUILD), None)
        state = build["attributes"].get("processingState") if build else "not listed"
        print("Build", BUILD, "state:", state, flush=True)
        if state == "VALID":
            break
        if state in ("FAILED", "INVALID"):
            raise RuntimeError("Apple rejected the uploaded build")
        if attempt == 30:
            raise RuntimeError("Apple did not finish processing within 30 minutes")
        time.sleep(60)

    build_id = build["id"]
    linked = api("GET", f"/betaGroups/{group['id']}/builds?limit=100")
    print("Build already in group:", any(item["id"] == build_id for item in linked["data"]))
    if os.environ.get("DIAGNOSE_ONLY") == "1":
        print("READ-ONLY DIAGNOSIS COMPLETE")
        return
    if group["attributes"].get("hasAccessToAllBuilds"):
        print("Internal group automatically receives all builds")
        print("TESTFLIGHT READY:", BUILD, GROUP_NAME)
        return
    if not any(item["id"] == build_id for item in linked["data"]):
        api("POST", f"/builds/{build_id}/relationships/betaGroups", {
            "data": [{"type": "betaGroups", "id": group["id"]}]
        })
        print("Added build to internal group")
    else:
        print("Build already belongs to internal group")
    print("TESTFLIGHT READY:", BUILD, GROUP_NAME)


if __name__ == "__main__":
    main()
