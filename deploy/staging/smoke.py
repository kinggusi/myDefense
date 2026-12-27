"""Run only on an isolated MySQL fixture. Never on the live staging host."""
import json
import os
from pathlib import Path
import secrets
import subprocess
import time
import urllib.error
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


@contextmanager
def start():
    subprocess.run(["java", "-Xmx128m", "-jar", ARTIFACTS / "staging-migrator.jar"],
                   env={"MIGRATION_PASSWORD": os.environ["MIGRATION_PASSWORD"],
                        **{k: os.environ[k] for k in ("PATH", "SystemRoot") if k in os.environ}},
                   check=True, timeout=90)
    env = os.environ.copy()
    del env["MIGRATION_PASSWORD"]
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


if __name__ == "__main__":
    guest = {"guestSecret": secrets.token_urlsafe(32)}
    with start():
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
    with start():
        if api("/api/auth/me", login["accessToken"]) != account:
            raise RuntimeError("JWT/session did not survive restart")
        again = api("/api/auth/guest", body=guest)
        if again["user"]["userId"] != account["userId"]:
            raise RuntimeError("Guest identity changed")
        api("/api/shop/catalog", again["accessToken"])
    print("MySQL migration, auth, JWT, shop and restart OK")
