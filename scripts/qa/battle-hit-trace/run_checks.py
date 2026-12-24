"""Run recorder and evidence tests offline on Windows. Optional inputs are read-only captures."""
import argparse
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

from ValidateResult import verify_pair


HERE = Path(__file__).resolve().parent
TESTS = HERE / "tests"


def run(command):
    subprocess.run([str(item) for item in command], check=True)


def compile_test(compiler, output, name, extra=()):
    exe = output / (name + ".exe")
    run([compiler, "/nologo", "/target:exe", "/optimize+", f"/out:{exe}", *extra,
         HERE / "fixture/BufferedPressureTrace.cs", TESTS / (name + ".cs")])
    return exe


def replay(exe, source, folder, rejoin):
    folder.mkdir()
    run([exe, source, folder])
    run([sys.executable, "-B", TESTS / "CheckReplay.py", source, folder])
    shutil.copyfile(source / "session.json", folder / "session.json")
    for role in ("host", "client"):
        for marker in source.glob(f"{role}-*.txt"):
            if marker.name.endswith(("-done.txt", "-drained.txt", "-failure.txt")) or "-rejoin-" in marker.name:
                shutil.copyfile(marker, folder / marker.name)
        for suffix in ("-events.csv", "-trace-result.txt"):
            shutil.copyfile(folder / ("replay-" + role + suffix), folder / (role + suffix))
    verify_pair(folder, rejoin)
    return json.loads((folder / "replay.json").read_text())


def main(args):
    compiler = args.compiler
    if not compiler:
        compiler = Path(os.environ.get("WINDIR", "")) / "Microsoft.NET/Framework64/v4.0.30319/csc.exe"
    if not Path(compiler).is_file():
        raise ValueError("Windows .NET Framework C# compiler not found. Supply --compiler.")
    folder = Path(args.output or tempfile.mkdtemp(prefix="battle-hit-tests-")).resolve()
    if args.output:
        folder.mkdir(parents=True, exist_ok=False)
    unit = compile_test(compiler, folder, "BufferedTraceTests")
    run([unit, folder])
    run([sys.executable, "-B", TESTS / "TestReceipt.py", folder])
    run([sys.executable, "-B", TESTS / "TestFrames.py"])
    run([sys.executable, "-B", TESTS / "TestWindows.py"])
    run([sys.executable, "-B", TESTS / "TestOpening.py"])
    run([sys.executable, "-B", TESTS / "TestWindowTiming.py"])
    run([sys.executable, "-B", TESTS / "TestFusionPlayer.py"])
    proof = {}
    if args.replay or args.rejoin_replay:
        exe = compile_test(compiler, folder, "ReplayR14", ["/reference:Microsoft.VisualBasic.dll"])
        for label, source in (("basic", args.replay), ("rejoin", args.rejoin_replay)):
            if source:
                proof[label] = replay(exe, source.resolve(), folder / label, label == "rejoin")
    print(json.dumps({"results": str(folder), "replay": proof, "livePair": "NOT_RUN"}, indent=2))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--compiler", type=Path)
    parser.add_argument("--output", type=Path, help="New output directory; defaults to a temporary directory")
    parser.add_argument("--replay", type=Path, help="Completed basic two-peer capture")
    parser.add_argument("--rejoin-replay", type=Path, help="Completed reconnect two-peer capture")
    main(parser.parse_args())
