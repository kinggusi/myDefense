"""Produce a standalone source overlay for a disposable Development Unity project."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile


HERE = Path(__file__).resolve().parent


def prepare(client, output):
    client = client.resolve()
    output = output.resolve()
    if output.exists() or output.is_relative_to(client):
        raise ValueError("Choose a new output folder outside the source Unity project.")
    sources = json.loads((HERE / "hook-sources.json").read_text(encoding="utf-8"))
    with tempfile.TemporaryDirectory() as temp:
        stage = Path(temp).resolve()
        for name, expected in sources.items():
            source = (client / name).read_text(encoding="utf-8-sig").encode("utf-8")
            if hashlib.sha256(source).hexdigest() != expected:
                raise ValueError(f"QA instrumentation needs review against changed source: {name}")
            target = stage / name
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_bytes(source)
        subprocess.run(
            ["git", "apply", "--no-index", "--unidiff-zero", str(HERE / "unity-hooks.patch")],
            cwd=stage, check=True,
            env={**os.environ, "GIT_CEILING_DIRECTORIES": str(stage.parent)},
        )
        for file in (HERE / "fixture").glob("*.cs"):
            (stage / "Assets/Scripts/Battle" / file.name).write_bytes(file.read_bytes())
        shutil.copytree(stage, output)
    print(f"Prepared Battle QA source overlay: {output}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("client", type=Path, help="Source Unity project root (Client)")
    parser.add_argument("output", type=Path, help="New standalone output folder")
    args = parser.parse_args()
    prepare(args.client, args.output)
