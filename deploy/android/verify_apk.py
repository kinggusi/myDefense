"""Fail before publishing an APK built for the wrong host or missing gameplay data."""
import os
from pathlib import Path
import sys
import zipfile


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
    verify(sys.argv[1], os.environ["API_URL"])
