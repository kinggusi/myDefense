"""Measure live, rendered Battle windows. Frame intervals require two consecutive combat samples."""
import argparse
import json
import math
import re
import struct
from pathlib import Path

from AnalyzeFrames import check_fusion, read_rows
from ValidateResult import keyvalues
from WindowTiming import WindowTiming

COLUMNS = "frame,startMs,tick,wave,state,alive1,alive2,units1,units2,focused,width,height,muted,rendered".split(",")


def summary(intervals):
    if not intervals:
        return None
    times = sorted(i[0] for i in intervals)
    seconds = sum(times) / 1000
    rendered = sum(i[1] for i in intervals)
    ticks = sum(i[2] for i in intervals)
    return {"intervals": len(times), "seconds": round(seconds, 5), "fps": round(len(times) / seconds, 2),
            "rendered": rendered, "renderedFps": round(rendered / seconds, 2),
            "ticks": ticks, "ticksPerSecond": round(ticks / seconds, 2),
            "p95Ms": round(times[math.ceil(len(times) * .95) - 1], 3), "maxMs": round(times[-1], 3),
            "atLeast250ms": sum(t >= 250 for t in times)}


def measure(rows, wave, expected, timing=None):
    previous = None
    samples = total = 0
    intervals = []
    exits = []
    wave_intervals = []
    through_last_active = 0
    peaks = dict.fromkeys(("alive1", "alive2", "units1", "units2", "alive"), 0)
    sizes = set()
    for total, raw in enumerate(rows, 1):
        r = {k: float(v) if k == "startMs" else int(v) for k, v in raw.items()}
        if (not math.isfinite(r["startMs"]) or min(r.values()) < 0 or r["state"] > 2 or
                r["wave"] > 80 or r["focused"] > 1 or r["muted"] != 1 or
                min(r["width"], r["height"]) == 0 or max(r["units1"], r["units2"]) > 24):
            raise ValueError(f"Invalid or unmuted sample {total}")
        if previous and (r["frame"] != previous["frame"] + 1 or r["startMs"] <= previous["startMs"]
                         or r["rendered"] < previous["rendered"]):
            raise ValueError(f"Missing or unordered window frame {total}")
        r["alive"] = r["alive1"] + r["alive2"]
        r["combat"] = r["wave"] == wave and r["state"] == 0 and r["alive"] > 0
        if r["combat"]:
            samples += 1
            sizes.add((r["width"], r["height"]))
            for k in peaks:
                peaks[k] = max(peaks[k], r[k])
        in_wave = bool(previous and (previous["combat"] or wave_intervals)
                       and previous["wave"] == wave and previous["state"] == 0)
        if timing:
            timing.observe(previous, r, in_wave)
        if in_wave:
            focus = r["focused"] if previous["focused"] == r["focused"] else None
            duration = (r["startMs"] - previous["startMs"], r["rendered"] - previous["rendered"],
                        r["tick"] - previous["tick"], focus)
            wave_intervals.append(duration)
            if previous["combat"]:
                # Include gaps between spawns up to the last observed combat exit, not post-game waiting.
                through_last_active = len(wave_intervals)
                group = intervals if r["combat"] else exits
                group.append(duration)
        previous = r
    if total != expected or not intervals or not any(i[1] for i in intervals):
        raise ValueError("Incomplete recording or no rendered combat on requested wave")
    extra = {"timing": timing.finish(through_last_active)} if timing else {}
    return {**extra, "recordedFrames": total, "combatSamples": samples, "peaks": peaks, "sizes": sorted(sizes),
            "observedWave": summary(wave_intervals[:through_last_active]),
            "combat": summary(intervals), "focused": summary([i for i in intervals if i[3] == 1]),
            "background": summary([i for i in intervals if i[3] == 0]),
            "focusChanges": sum(i[3] is None for i in intervals), "exitFrames": summary(exits),
            "endedDuringCombat": previous["combat"]}


def verify_scenario(folder, role, name, result, capture):
    for stage in ("ready", "cleared"):
        path = folder / f"{role}-window-{stage}.txt"
        if not path.is_file() or path.read_text(encoding="utf-8-sig").strip() != name:
            raise ValueError(f"Missing or foreign {role} {stage} marker")
    if (result["endedDuringCombat"] or not result["exitFrames"] or
            any(result["peaks"][k] != 24 for k in ("units1", "units2"))):
        raise ValueError(f"Expected two full boards and a completed W079 on {role}")
    if capture:
        for index in (1, 2):
            path = folder / f"{role}-window-{index}.png"
            data = path.read_bytes() if path.is_file() else b""
            if (len(data) < 57 or data[:16] != b"\x89PNG\r\n\x1a\n\x00\x00\x00\rIHDR" or
                    not data.endswith(b"\x00\x00\x00\x00IEND\xaeB`\x82") or
                    struct.unpack(">II", data[16:24]) not in result["sizes"]):
                raise ValueError(f"Missing, incomplete or wrong-size graphical capture: {path.name}")


def analyze(folder, expect_fusion=None):
    meta = json.loads((folder / "session.json").read_text(encoding="utf-8-sig"))
    name, wave = meta["session"], meta["wave"]
    match = re.fullmatch(r"P1VAL-([A-Z]+)-W([0-9]{3})-[0-9a-fA-F]{12,32}", name)
    if (not match or match[1] != meta["map"] or int(match[2]) != wave or not 1 <= wave <= 80
            or meta.get("windowProbe") is not True or meta["trace"] != "Off"):
        raise ValueError("Expected a graphical P1VAL session without pressure tracing")
    auto = meta.get("windowRun", False)
    capture = meta.get("windowCapture", False)
    timing = meta.get("windowTiming", False)
    if (not isinstance(auto, bool) or not isinstance(capture, bool) or (capture and not auto)
            or not isinstance(timing, bool) or (timing and (not auto or capture))
            or (auto and (meta["map"] != "NEPTUNE" or wave != 79))):
        raise ValueError("Invalid graphical scenario options")
    result = {"session": name, "wave": wave, "windowRun": auto, "windowCapture": capture, "windowTiming": timing}
    if "openingRun" in meta:
        from OpeningResults import verify_opening
        result["opening"] = verify_opening(folder, meta)
    if expect_fusion:
        check_fusion(meta, expect_fusion)
        result["verifiedFusion"] = expect_fusion
    for role in ("host", "client"):
        marker = keyvalues(folder / f"{role}-window-done.txt")
        if (marker["session"] != name or marker["role"] != role or
                marker["renderer"].strip().lower() in ("", "null", "none")):
            raise ValueError(f"Incorrect {role} completion marker")
        rows = read_rows(folder / f"{role}-window.csv", COLUMNS)
        spans = WindowTiming(folder / f"{role}-window-timing.csv") if timing else None
        result[role] = dict(measure(rows, wave, int(marker["frames"]), spans), renderer=marker["renderer"])
        if auto:
            verify_scenario(folder, role, name, result[role], capture)
    return result


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("folder", type=Path)
    cli.add_argument("--expect-fusion", choices=("Debug", "Release"))
    print(json.dumps(analyze(**vars(cli.parse_args())), indent=2))
