"""Upload only the verified APK to the staging tester group, never GitHub artifacts."""
import http.client
import json
import os
from pathlib import Path
import re
import subprocess
import time
from urllib.parse import urlencode

FIREBASE = "firebaseappdistribution.googleapis.com"
GITHUB = "api.github.com"
REPO = "kinggusi/myDefense"


def request(host, path, method="GET", payload=None):
    # Fixed hosts, no redirects, no credentials/response bodies in public CI logs.
    token = os.environ["GH_TOKEN" if host == GITHUB else "FIREBASE_TOKEN"]
    headers = {"Authorization": "Bearer " + token, "User-Agent": "mydefense-staging"}
    conn = http.client.HTTPSConnection(host, timeout=180)
    try:
        if isinstance(payload, Path):
            headers.update({"X-Goog-Upload-Protocol": "raw", "X-Goog-Upload-File-Name": payload.name,
                            "Content-Type": "application/octet-stream", "Content-Length": str(payload.stat().st_size)})
            with payload.open("rb") as binary:
                conn.request(method, path, binary, headers)
        else:
            headers["Content-Type"] = "application/json"
            conn.request(method, path, json.dumps(payload).encode() if payload is not None else None, headers)
        response = conn.getresponse()
        if response.status not in (200, 201, 202, 204):
            raise RuntimeError(f"{host} {method} failed: HTTP {response.status}")
        return json.loads(response.read() or b"{}")
    finally:
        conn.close()


def current_client():
    root = request(GITHUB, f"/repos/{REPO}/git/trees/dev")
    local = subprocess.check_output(["git", "rev-parse", "HEAD:Client"], text=True).strip()
    if root.get("truncated") or not any(e["path"] == "Client" and e["sha"] == local for e in root["tree"]):
        raise RuntimeError("Client has changed on dev. Publish the latest revision instead.")


def ensure_newer(app, code):
    page = {"pageSize": 100}
    while True:
        result = request(FIREBASE, "/v1/" + app + "/releases?" + urlencode(page))
        if any(int(r["buildVersion"]) >= code for r in result.get("releases", [])):
            raise RuntimeError("A newer or equal build exists. Start a new workflow, not a rerun.")
        if not result.get("nextPageToken"):
            return
        page["pageToken"] = result["nextPageToken"]


def distribute(apk, app_id, version):
    match = re.fullmatch(r"1:([0-9]+):android:[0-9a-f]+", app_id)
    if not match or not 1 <= version <= 2100000000:
        raise ValueError("Invalid staging application or version")
    app = f"projects/{match[1]}/apps/{app_id}"
    prefix = re.escape(app) + r"/releases/[a-zA-Z0-9_-]+"
    current_client()
    ensure_newer(app, version)
    print(f"Uploading verified Android build {version} to Firebase", flush=True)
    op = request(FIREBASE, "/upload/v1/" + app + "/releases:upload", "POST", apk)
    for _ in range(90):
        if op.get("done"):
            break
        name = op["name"]
        if not re.fullmatch(prefix + r"/operations/[a-zA-Z0-9_-]+", name):
            raise RuntimeError("Unexpected operation identifier")
        time.sleep(4)
        op = request(FIREBASE, "/v1/" + name)
    if not op.get("done") or "error" in op:
        raise RuntimeError("Firebase upload failed or timed out; check App Distribution")
    release = op["response"]["release"]
    if not re.fullmatch(prefix, release["name"]) or int(release["buildVersion"]) != version:
        raise RuntimeError("Firebase returned an unexpected release")
    current_client()
    request(FIREBASE, "/v1/" + release["name"] + ":distribute", "POST", {"groupAliases": ["staging"]})
    print(f"Firebase staging group: distributed version {version}")


if __name__ == "__main__":
    distribute(Path(os.environ["RUNNER_TEMP"]) / "MyDefense-Staging.apk",
               os.environ["FIREBASE_APP_ID"], int(os.environ["VERSION_CODE"]))
