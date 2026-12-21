"""Match W079 damage receipts to peer effects and inclusive removal frame timings."""
import argparse
from collections import Counter
import csv
import json
import math
from pathlib import Path

from ValidateResult import HEADER, keyvalues, verify_pair

PARTS = ("Simulation", "Render", "Despawn", "Artwork", "Release", "Acquire", "Trace")
COLUMNS = ["frame", "startMs", "gc", "warnings", "shortProjectiles"] + [
    part + suffix for part in PARTS for suffix in ("Ms", "Calls")]


def read_rows(path, header):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        reader = csv.DictReader(stream, strict=True)
        if reader.fieldnames != header:
            raise ValueError(f"Invalid columns in {path.name}")
        for row in reader:
            if None in row or None in row.values():
                raise ValueError(f"Partial record in {path.name}")
            yield row


def removal_costs(rows, removals):
    """Subtract consecutive frame starts. The final open frame has no duration."""
    selected = []
    previous = None
    for source in rows:
        row = {k: float(v) if k.endswith("Ms") else int(v) for k, v in source.items()}
        if any(not math.isfinite(v) or v < 0 for v in row.values()):
            raise ValueError("Invalid counter or timing")
        removed = removals.get(row["frame"], 0)
        if row["DespawnCalls"] != removed or row["ArtworkCalls"] != removed:
            raise ValueError("Despawn/artwork counters do not match the removal log")
        if removed and (row["SimulationCalls"] != 1 or row["RenderCalls"] != 1 or row["ReleaseCalls"] < removed):
            raise ValueError("Incomplete Fusion or provider sample")
        if previous:
            elapsed = row["startMs"] - previous["startMs"]
            if row["frame"] != previous["frame"] + 1 or elapsed <= 0:
                raise ValueError("Missing or unordered frame")
            count = removals.get(previous["frame"], 0)
            if count:
                selected.append(dict(previous, elapsed=elapsed, removed=count))
        previous = row
    if not selected or len(selected) != len(removals):
        raise ValueError("Missing frame duration for a removal")
    peak = max(selected, key=lambda f: f["elapsed"])
    return {
        "frames": len(selected),
        "over250ms": sum(row["elapsed"] >= 250 for row in selected),
        "over1000ms": sum(row["elapsed"] >= 1000 for row in selected),
        "elapsedMs": round(sum(row["elapsed"] for row in selected), 3),
        "inclusiveMs": {k: round(sum(row[k + "Ms"] for row in selected), 3) for k in PARTS},
        "peak": {k: round(peak[k], 3) for k in ("frame", "elapsed", "removed", "warnings",
                                               "SimulationMs", "DespawnMs", "ArtworkMs", "TraceMs")}
    }


def index_shots(rows):
    result = {}
    for row in rows:
        shot = int(row["shot"])
        if shot <= 0 or shot in result:
            raise ValueError(f"Duplicate or invalid shot {shot}")
        result[shot] = row
    return result


def match_shots(accepted, events):
    counts = {}
    missing = {}
    stages = (("receive",), ("display", "display_verified_fallback"), ("art_impact", "art_impact_only"))
    previous = accepted
    for stages_here in stages:
        name = stages_here[0]
        entries = index_shots(e for e in events if e["stage"] in stages_here)
        keys = ("actor", "species") if name == "art_impact" else ("actor", "species", "net", "runtime")
        for shot, entry in entries.items():
            if shot not in previous or any(accepted[shot][k] != entry[k] for k in keys):
                raise ValueError(f"Unmatched {name} shot {shot}")
            if int(entry["qpc"]) < int(previous[shot]["qpc"]):
                raise ValueError(f"Out-of-order {name} shot {shot}")
        counts[name] = len(entries)
        missing[name] = sorted(accepted.keys() - entries.keys())
        previous = entries
    return {"counts": counts, "missingShots": missing}


def check_drain(events, drain):
    gates = [(e["phase"], e["tick"]) for e in events if e["stage"] == "gate_drained"]
    if gates != [("drain", drain["tick"])] or any(e["stage"].startswith("rejoin_") for e in events):
        raise ValueError("Missing, mixed or inconsistent drain marker")


PHASES = ("Resimulation", "Forward", "PredictionReset", "RemotePrefabs")
PHASE_COLUMNS = [
    "frame", "ResimulationMs", "ResimulationCalls", "ResimulationTicks",
    "ForwardMs", "ForwardCalls", "ForwardTicks", "PredictionResetMs",
    "PredictionResetCalls", "RemotePrefabsMs", "RemotePrefabsCalls", "phaseErrors"
]


def client_phases(cost_rows, phase_rows, peak_frame):
    """Join by frame, rejecting missing samples. Nested intervals must not be summed."""
    from itertools import zip_longest

    peak = None
    largest = None
    totals = Counter()
    all_calls = Counter()
    for costs, source in zip_longest(cost_rows, phase_rows):
        if not costs or not source or int(source["frame"]) != int(costs["frame"]):
            raise ValueError("Client phase and cost frames disagree")
        phase = {key: float(value) if key.endswith("Ms") else int(value) for key, value in source.items()}
        if phase["phaseErrors"] or any(not math.isfinite(v) or v < 0 for v in phase.values()):
            raise ValueError("Invalid Client phase measurement")
        for name in PHASES:
            calls = phase[name + "Calls"]
            elapsed = phase[name + "Ms"]
            ticks = phase.get(name + "Ticks", 0)
            if not calls and (elapsed or ticks):
                raise ValueError("Phase without callbacks")
            if elapsed > float(costs["SimulationMs"]) + 0.001:
                raise ValueError("Phase longer than the surrounding Fusion update")
            all_calls[name] += calls
        removed = int(costs["DespawnCalls"])
        if removed:
            if not phase["ForwardCalls"] or not phase["RemotePrefabsCalls"]:
                raise ValueError("Missing Client callbacks on a removal frame")
            totals.update(phase)
            if phase["frame"] == peak_frame:
                peak = phase
            if not largest or removed > largest["removed"]:
                largest = dict(phase, removed=removed)
    if not all_calls["Forward"]:
        raise ValueError("Missing Client forward phase callbacks")
    if not peak:
        raise ValueError("Missing peak removal frame")
    return {
        "peakFrame": peak,
        "largestRemovalBatch": largest,
        "unobservedInCapture": [name for name in PHASES if not all_calls[name]],
        "removalFrames": {key: round(totals[key], 4) for key in PHASE_COLUMNS[1:-1]}
    }


def removal_delays(host, client, host_info, client_info):
    """Compare native performance-counter timestamps from a single Windows machine only."""
    frequency = int(host_info["qpcFrequency"])
    if (frequency <= 0 or frequency != int(client_info["qpcFrequency"])
            or any(info["qpcNative"] != "True" for info in (host_info, client_info))):
        raise ValueError("Expected matching native QPC clocks for this single-PC run")
    by_id = {e["runtime"]: e for e in host}
    if (not host or len(by_id) != len(host) or len(client) != len(host)
            or set(by_id) != {e["runtime"] for e in client}):
        raise ValueError("Host and Client removal identities disagree")
    delays = []
    for e in client:
        other = by_id[e["runtime"]]
        delta = int(e["qpc"]) - int(other["qpc"])
        if e["net"] != other["net"] or delta < 0:
            raise ValueError("Mismatched NetworkId or out-of-order removal")
        delays.append(delta * 1000 / frequency)
    delays.sort()
    return {key: round(delays[math.ceil(len(delays) * rank / 100) - 1], 3)
            for key, rank in (("p50", 50), ("p95", 95), ("max", 100))}


def check_fusion(meta, mode):
    from build_fusion_player import expected_hashes
    hashes = meta.get("fusionSha256")
    if (not isinstance(hashes, dict) or {k: str(v).lower() for k, v in hashes.items()} != expected_hashes(mode)):
        raise ValueError(f"Missing or mismatched Fusion {mode} assembly receipt")


def analyze(folder, require_phases=False, expect_fusion=None):
    meta = json.loads((folder / "session.json").read_text(encoding="utf-8-sig"))
    session = meta["session"]
    if not session or meta["map"] != "NEPTUNE" or meta["wave"] != 79 or meta["trace"] not in ("Memory", "Stream"):
        raise ValueError("Expected a NEPTUNE W079 pair")
    if meta["trace"] == "Memory":
        verify_pair(folder)
    elif any(folder.glob("*-trace-result.txt")) or any(folder.glob("*-events.partial")):
        raise ValueError("Unexpected buffered data in a Stream capture")
    if any(folder.glob("*-oom.txt")) or any(folder.glob("*-rejoin-*")):
        raise ValueError("Expected a complete base run without allocator failure or rejoin")
    output = {"session": session, "trace": meta["trace"]}
    if expect_fusion:
        check_fusion(meta, expect_fusion)
        output["verifiedFusion"] = expect_fusion
    host_boards = None
    for slot, role in enumerate(("host", "client"), 1):
        if (folder / f"{role}-failure.txt").exists():
            raise ValueError(f"Failed {role} run")
        done = keyvalues(folder / f"{role}-done.txt")
        drain = keyvalues(folder / f"{role}-drained.txt")
        if (done["session"] != session or int(done["slot"]) != slot or drain["room"] != session
                or done["map"] != meta["map"] or int(done["wave"]) != meta["wave"]
                or int(done["maxAlive"]) != 198 or int(drain["live"]) != 0 or int(done["removed"]) != 198):
            raise ValueError(f"Incomplete {role} run")
        boards = drain["boards"].split(",")
        if len(boards) != 2 or any(len(b.split("/")) != 24 or
                                   not all(int(v) in range(29, 33) for v in b.split("/")) for b in boards):
            raise ValueError("Expected two complete W079 boards")
        if host_boards is not None and boards != host_boards:
            raise ValueError("Board mismatch")
        host_boards = boards
        events = list(read_rows(folder / f"{role}-events.csv", HEADER))
        check_drain(events, drain)
        if any(e["session"] != session for e in events):
            raise ValueError("Foreign session in events")
        if role == "host":
            accepted = index_shots(e for e in events if e["stage"] == "accepted")
            damage = index_shots(read_rows(folder / "host-hits.csv", ["shot", "monster", "damage"]))
            if not accepted or accepted.keys() != damage.keys() or len(damage) != int(done["hits"]):
                raise ValueError("Damage and accepted shot IDs disagree")
            if any(hit["monster"] != accepted[shot]["runtime"] for shot, hit in damage.items()):
                raise ValueError("Damage target mismatch")
            output["accepted"] = len(accepted)
        removed = [e for e in events if e["stage"] == "remove"]
        if len(removed) != 198 or len({e["runtime"] for e in removed}) != 198:
            raise ValueError(f"Expected 198 unique {role} removals")
        costs = read_rows(folder / f"{role}-costs.csv", COLUMNS)
        output[role] = match_shots(accepted, events)
        output[role]["removals"] = removal_costs(costs, Counter(int(e["frame"]) for e in removed))
        phase_path = folder / "client-phases.csv"
        if role == "client" and (require_phases or phase_path.exists()):
            output[role]["phases"] = client_phases(
                read_rows(folder / "client-costs.csv", COLUMNS),
                read_rows(phase_path, PHASE_COLUMNS), output[role]["removals"]["peak"]["frame"])
        if role == "host":
            host_removals = removed
        elif require_phases or phase_path.exists():
            output["removalDelayMs"] = removal_delays(
                host_removals, removed, keyvalues(folder / "host-projection.txt"),
                keyvalues(folder / "client-projection.txt"))
    return output


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("pair", type=Path)
    cli.add_argument("--require-phases", action="store_true", help="Reject legacy captures without client-phases.csv")
    cli.add_argument("--expect-fusion", choices=("Debug", "Release"), help="Verify all five recorded SDK hashes")
    args = cli.parse_args()
    result = analyze(args.pair, args.require_phases, args.expect_fusion)
    print(json.dumps(result, indent=2))
    if any(any(result[peer]["missingShots"].values()) for peer in ("host", "client")):
        raise SystemExit(1)
