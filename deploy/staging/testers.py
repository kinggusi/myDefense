#!/usr/bin/python3 -I
"""Root-only staging account approval. No IP, JWT or guest secret is needed."""
import argparse
import os
from pathlib import Path
import re
import tempfile

DIRECTORY = Path("/etc/mydefense-testers")


def normalize(value):
    value = value.strip().lower()
    if not re.fullmatch(r"[0-9a-f]{20}|[0-9a-f]{4}(?:-[0-9a-f]{4}){4}", value):
        raise ValueError("Expected the 20-character tester ID shown by the app")
    return value.replace("-", "")


def update(path, action, value):
    if path.is_symlink():
        raise ValueError("Unexpected symlink")
    entries = set()
    if path.exists():
        for line in path.read_text(encoding="ascii").splitlines():
            if not re.fullmatch("[0-9a-f]{20}", line):
                raise ValueError("Invalid allowlist; inspect it before editing")
            entries.add(line)
    if action == "list":
        return sorted(entries)
    code = normalize(value)
    if action == "approve":
        entries.add(code)
        if len(entries) * 21 > 65536:
            raise ValueError("Approval file limit reached; revoke unused accounts first")
    elif action == "revoke":
        if code not in entries:
            raise ValueError("No matching tester")
        entries.remove(code)
    else:
        raise ValueError("Unknown action")
    with tempfile.NamedTemporaryFile(mode="w", newline="\n", encoding="ascii", dir=path.parent,
                                     delete=False) as out:
        out.writelines(key + "\n" for key in sorted(entries))
        out.flush()
        os.fsync(out.fileno())
    tmp = Path(out.name)
    try:
        tmp.chmod(0o644)  # identifiers only, read by the systemd DynamicUser
        tmp.replace(path)
    finally:
        tmp.unlink(missing_ok=True)
    return sorted(entries)


def main():
    import fcntl
    parser = argparse.ArgumentParser()
    parser.add_argument("action", choices=["approve", "revoke", "list"])
    parser.add_argument("code", nargs="?")
    args = parser.parse_args()
    if os.geteuid() != 0:
        parser.error("Run with sudo")
    if DIRECTORY.is_symlink() or DIRECTORY.stat().st_uid != 0 or DIRECTORY.stat().st_mode & 0o022:
        parser.error("Expected a root-managed directory")
    value = args.code
    if args.action != "list" and not value:
        value = input("Tester ID from a trusted tester: ")
    with (DIRECTORY / ".lock").open("a") as lock:
        fcntl.flock(lock, fcntl.LOCK_EX)
        try:
            entries = update(DIRECTORY / "approved", args.action, value)
        except ValueError as error:
            parser.error(str(error))
    if args.action == "list":
        for entry in entries:
            print("-".join(entry[i:i+4].upper() for i in range(0, 20, 4)))
    print(f"Approved testers: {len(entries)}")


if __name__ == "__main__":
    main()
