"""Read TestFlight crash feedback without printing personal data or crash logs."""

import urllib.parse

from testflight_group import api


def main():
    apps = api("GET", "/apps?" + urllib.parse.urlencode({"filter[bundleId]": "com.taopato.repairtown"}))
    if len(apps["data"]) != 1:
        raise RuntimeError("Repair Town app not found")
    app_id = apps["data"][0]["id"]
    result = api("GET", f"/apps/{app_id}/betaFeedbackCrashSubmissions?limit=50")
    print("Crash feedback submissions:", len(result["data"]))
    for item in result["data"][:10]:
        crash = api("GET", f"/betaFeedbackCrashSubmissions/{item['id']}/crashLog")
        log = crash.get("data", {}).get("attributes", {}).get("logText", "") or ""
        print("Crash feedback:",
              "watchdog=" + str("0x8badf00d" in log.lower()),
              "scene-update=" + str("scene-update" in log.lower()),
              "log-present=" + str(bool(log)))


if __name__ == "__main__":
    main()
