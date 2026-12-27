"""Fail before publishing an APK built for the wrong host or missing gameplay data."""
import os
from pathlib import Path
import re
import sys
import zipfile


STAGING_SHA256 = "931f99c8e7b1f8218f27d9990286588479c8f3f9b8a8acc35fd3d5e17a46b989"


def verify_signer(output):
    """Accept a single Build Tools 36 or 37 signer, never a mixed or partial identity."""
    signer = None
    fields = {}
    for line in output.splitlines():
        match = re.fullmatch(
            r"(Signer #1|V3\.0 Signer:) certificate (DN|SHA-256 digest|SHA-1 digest|MD5 digest): (.+)", line)
        if not match or line.count(" certificate ") != 1:
            raise ValueError("Unexpected signer output")
        prefix, field, value = match.groups()
        if (signer is not None and prefix != signer) or field in fields:
            raise ValueError("Ambiguous signer output")
        signer = prefix
        fields[field] = value
    if fields.get("SHA-256 digest") != STAGING_SHA256:
        raise ValueError("Staging signing certificate mismatch")


def verify(apk, url):
    with zipfile.ZipFile(apk) as archive:
        entries = archive.namelist()
        if len(entries) != len(set(entries)) or archive.testzip():
            raise ValueError("Invalid APK archive")
        if "lib/arm64-v8a/libil2cpp.so" not in entries:
            raise ValueError("ARM64 player missing")
        if not any(b"Lcom/mydefense/auth/CredentialVault;" in archive.read(name)
                   for name in entries if name.startswith("classes") and name.endswith(".dex")):
            raise ValueError("CredentialVault missing")
        for scene in ("level0", "level1"):
            data = archive.read("assets/bin/Data/" + scene)
            if url.encode() not in data or b"http://localhost:8080/api" in data:
                raise ValueError("Wrong staging endpoint: " + scene)
        directory = Path("Client/Assets/StreamingAssets/Balance/generated")
        files = list(directory.glob("*.json"))
        if not (directory / "balance-manifest.json").is_file() or len(files) < 2:
            raise ValueError("Missing balance data")
        for file in files:
            if archive.read("assets/Balance/generated/" + file.name) != file.read_bytes():
                raise ValueError("Wrong APK balance: " + file.name)


if __name__ == "__main__":
    if sys.argv[1:] == ["--signer"]:
        try:
            verify_signer(sys.stdin.read())
        except ValueError:
            sys.exit(1)
    else:
        verify(sys.argv[1], os.environ["API_URL"])
