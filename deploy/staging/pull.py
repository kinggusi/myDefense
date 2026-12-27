"""Lightsail pull deployer. Only the fixed systemd commands require sudo."""
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import tempfile
import time
import urllib.request
import zipfile

ROOT = Path("/opt/mydefense")
REPO = "kinggusi/myDefense"
API = f"https://api.github.com/repos/{REPO}/actions"
JARS = {"server.jar", "staging-migrator.jar"}
LIMIT = 200 * 1024 * 1024


class HttpsRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        if not newurl.startswith("https://"):
            raise ValueError("Refusing unencrypted redirect")
        return super().redirect_request(req, fp, code, msg, headers, newurl)


def github(path):
    request = urllib.request.Request(API + path)
    # Artifact downloads redirect off GitHub; never forward the token there.
    request.add_unredirected_header("Authorization", "Bearer " + os.environ["GH_ACTIONS_TOKEN"])
    return urllib.request.build_opener(HttpsRedirect).open(request, timeout=45)


def metadata(path):
    with github(path) as response:
        return json.load(response)


def latest():
    runs = metadata("/workflows/balance-sync.yml/runs?branch=dev&event=push&per_page=1")["workflow_runs"]
    if not runs:
        return None
    run = runs[0]
    if (run["status"] != "completed" or run["conclusion"] != "success" or
            run["event"] != "push" or run["head_branch"] != "dev" or
            run["head_repository"]["full_name"].lower() != REPO.lower()):
        return None
    sha = run["head_sha"]
    if not re.fullmatch("[0-9a-f]{40}", sha):
        raise ValueError("Unexpected revision")
    return int(run["id"]), int(run["run_attempt"]), sha


def unpack(artifact, directory):
    with tempfile.TemporaryFile(dir=ROOT) as archive:
        digest = hashlib.sha256()
        with github(f"/artifacts/{int(artifact['id'])}/zip") as download:
            while chunk := download.read(1024 * 1024):
                if archive.tell() + len(chunk) > LIMIT:
                    raise ValueError("Oversized artifact")
                digest.update(chunk)
                archive.write(chunk)
        if artifact.get("digest") != "sha256:" + digest.hexdigest():
            raise ValueError("Artifact digest mismatch")
        with zipfile.ZipFile(archive) as bundle:
            if sorted(bundle.namelist()) != sorted(JARS) or sum(i.file_size for i in bundle.infolist()) > LIMIT:
                raise ValueError("Unexpected staging bundle")
            for name in JARS:
                target = directory / name
                with bundle.open(name) as source, target.open("xb") as dest:
                    shutil.copyfileobj(source, dest)
                target.chmod(0o644)


def activate(path, jar):
    temporary = path.with_suffix(".next")
    temporary.unlink(missing_ok=True)
    temporary.hardlink_to(jar)
    temporary.replace(path)


def service(action, name):
    subprocess.run(["sudo", "-n", "/usr/bin/systemctl", action, name], check=True)


def restart():
    service("restart", "mydefense.service")
    for _ in range(60):
        try:
            with urllib.request.urlopen("http://127.0.0.1:8080/internal/ready", timeout=2) as response:
                if response.status == 200:
                    return
        except OSError:
            pass
        time.sleep(1)
    raise RuntimeError("Staging readiness failed")


def restore(previous):
    if previous:
        activate(ROOT / "current.jar", previous / "server.jar")
        restart()
    else:
        (ROOT / "current.jar").unlink(missing_ok=True)
        service("stop", "mydefense.service")
    (ROOT / "pending").unlink()


def deploy():
    # Only advance last-good after readiness. Recover interrupted switches even
    # if GitHub cannot be reached after a host restart.
    good, pending = ROOT / "last-good", ROOT / "pending"
    previous = None
    if good.exists():
        previous_name = good.read_text(encoding="ascii")
        if not re.fullmatch(r"release-\d+-\d+-[0-9a-f]{40}", previous_name):
            raise ValueError("Invalid last-good release")
        previous = ROOT / previous_name
    if pending.exists():
        restore(previous)
    version = latest()
    if version is None:
        return
    run, attempt, sha = version
    name = f"release-{run}-{attempt}-{sha}"
    release = ROOT / name
    if previous == release:
        return
    if release.exists():
        raise RuntimeError("Release quarantined; inspect logs and re-run the GitHub workflow")
    artifacts = metadata(f"/runs/{run}/artifacts")["artifacts"]
    matches = [a for a in artifacts if not a["expired"] and a["name"] == f"staging-{sha}-{attempt}"]
    if not matches:
        return  # disabled or expired
    with tempfile.TemporaryDirectory(dir=ROOT) as tmp:
        unpack(matches[0], Path(tmp))
        if latest() != version:
            return
        Path(tmp).chmod(0o755)
        Path(tmp).rename(release)

    print(f"Migrating {name}", flush=True)
    activate(ROOT / "candidate.jar", release / "staging-migrator.jar")
    service("start", "mydefense-migrate.service")
    pending.touch()
    try:
        activate(ROOT / "current.jar", release / "server.jar")
        restart()
        staged = ROOT / "last-good.next"
        staged.write_text(name, encoding="ascii")
        staged.replace(good)
    except Exception:
        restore(previous)
        raise
    pending.unlink()
    print(f"Ready: {name}", flush=True)
    for old in ROOT.glob("release-*"):
        if old not in (release, previous) and re.fullmatch(r"release-\d+-\d+-[0-9a-f]{40}", old.name):
            shutil.rmtree(old)


if __name__ == "__main__":
    deploy()
