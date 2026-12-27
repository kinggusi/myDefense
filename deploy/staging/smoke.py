"""Run only on an isolated MySQL fixture. Never on the live staging host."""
import hashlib
import json
import os
from pathlib import Path
import secrets
import subprocess
import tempfile
import time
import urllib.error
import urllib.parse
import urllib.request
from contextlib import contextmanager

BASE = "http://127.0.0.1:8080"
ARTIFACTS = Path(__file__).resolve().parents[2] / "server/build/staging"


def api(path, token=None, body=None):
    headers = {"Content-Type": "application/json"}
    if token:
        headers["Authorization"] = "Bearer " + token
    request = urllib.request.Request(BASE + path, headers=headers,
                                     data=json.dumps(body).encode() if body else None)
    with urllib.request.urlopen(request, timeout=10) as response:
        return json.loads(response.read() or b"null")


def denied(path, token=None, body=None):
    try:
        api(path, token, body)
    except urllib.error.HTTPError as err:
        if err.code != 403:
            raise
        result = json.load(err)
        if result["code"] != "STAGING_APPROVAL_REQUIRED":
            raise RuntimeError("Unexpected refusal")
        return result["message"]
    raise RuntimeError("Unapproved staging access succeeded")


@contextmanager
def start(allowlist):
    subprocess.run(["java", "-Xmx128m", "-jar", ARTIFACTS / "staging-migrator.jar"],
                   env={"MIGRATION_PASSWORD": os.environ["MIGRATION_PASSWORD"],
                        **{k: os.environ[k] for k in ("PATH", "SystemRoot") if k in os.environ}},
                   check=True, timeout=90)
    env = os.environ.copy()
    del env["MIGRATION_PASSWORD"]
    env["MYDEFENSE_TESTERS_FILE"] = str(allowlist)
    app = subprocess.Popen(["java", "-Xmx512m", "-jar", ARTIFACTS / "server.jar",
                            "--spring.profiles.active=staging"], env=env)
    try:
        for _ in range(90):
            if app.poll() is not None:
                raise RuntimeError("API exited at startup")
            try:
                api("/internal/ready")
                break
            except OSError:
                time.sleep(1)
        else:
            raise TimeoutError("API not ready")
        yield
    finally:
        app.terminate()
        try:
            app.wait(timeout=25)
        except subprocess.TimeoutExpired:
            app.kill()
            app.wait()


def verify(allowlist):
    guest = {"guestSecret": secrets.token_urlsafe(32)}
    with start(allowlist):
        api("/internal/tester-gate")
        code = denied("/api/auth/guest", body=guest)
        secret_hash = hashlib.sha256(guest["guestSecret"].encode()).hexdigest()
        if code != hashlib.sha256(("mydefense-staging-v1:" + secret_hash).encode()).hexdigest()[:20]:
            raise RuntimeError("Unexpected approval identifier")
        allowlist.write_text(code + "\n", encoding="ascii")
        try:
            api("/api/auth/me")
        except urllib.error.HTTPError as err:
            if err.code != 401:
                raise
        else:
            raise RuntimeError("Anonymous access to /me")
        login = api("/api/auth/guest", body=guest)
        account = api("/api/auth/me", login["accessToken"])
        api("/api/shop/catalog", login["accessToken"])
        query = "?" + urllib.parse.urlencode({"username": account["username"]})
        for path in ("aliens/1/upgrade-status", "planet-progressions", "mythic-breeding/slots",
                     "quests", "daily-contents"):
            api("/api/" + path + query, login["accessToken"])
    with start(allowlist):
        if api("/api/auth/me", login["accessToken"]) != account:
            raise RuntimeError("JWT/session did not survive restart")
        again = api("/api/auth/guest", body=guest)
        if again["user"]["userId"] != account["userId"]:
            raise RuntimeError("Guest identity changed")
        api("/api/shop/catalog", again["accessToken"])
        allowlist.write_text("", encoding="ascii")
        denied("/api/auth/guest", body=guest)
        denied("/api/auth/me", again["accessToken"])
        denied("/api/shop/catalog", again["accessToken"])
        denied("/api/aliens/1/upgrade-status" + query, again["accessToken"])
        denied("/api/alpha/matches/active", again["accessToken"])
        denied("/api/auth/refresh", body={"refreshToken": again["refreshToken"]})
    print("MySQL migration, tester approval/revocation, auth, JWT, shop and restart OK")


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as tmp:
        verify(Path(tmp) / "approved")
