"""Join optional Windows CPU counters and non-overlapping PlayerLoop spans to observedWave."""
import math
import re

from AnalyzeFrames import read_rows

COUNTERS = "systemIdle systemKernel systemUser processCpu mainCpu gc".split()
STAGES = "wait finish present fusionUpdate fusionRender scripts renderers".split()
COLUMNS = ["frame", *COUNTERS, *(name + "Ms" for name in STAGES), "mask"]
RETURN_COLUMNS = [*COLUMNS, "waitCpu", "monsterReturns"]
FULL = (1 << len(STAGES)) - 1


def parse(row):
    for key, value in row.items():
        pattern = r"[0-9]+\.[0-9]{4}" if key.endswith("Ms") else r"[0-9]+"
        if not re.fullmatch(pattern, value):
            raise ValueError(f"Invalid window timing field {key}")
    numbers = {k: float(v) if k.endswith("Ms") else int(v) for k, v in row.items()}
    if numbers["mask"] > FULL or any(not math.isfinite(v) for v in numbers.values()):
        raise ValueError("Invalid window timing mask or value")
    for bit, name in enumerate(STAGES):
        if not numbers["mask"] & (1 << bit) and numbers[name + "Ms"]:
            raise ValueError(f"Unobserved {name} time")
    return numbers


def cpu(samples):
    # Kernel includes idle. Keep signed differences until aggregation: clocks advance in quanta.
    idle, kernel, user, process, main, _ = (sum(s[k] for s in samples) for k in COUNTERS)
    total = kernel + user
    elapsed = sum(s["ms"] for s in samples)
    return {"systemBusy": round(100 * max(total - idle, 0) / total, 2) if total else None,
            "playerOfSystem": round(100 * process / total, 2) if total else None,
            "mainOfElapsed": round(main / (elapsed * 100), 2)}


def totals(samples):
    return {"intervals": len(samples), "elapsedMs": round(sum(s["ms"] for s in samples), 4),
            "gcDelta": sum(s["gc"] for s in samples),
            "stageMs": {k: round(sum(s[k] for s in samples), 4) for k in (*STAGES, "other")}}


def parse_returns(raw, before, after):
    spans = []
    previous = before["startMs"] if before else None
    for item in raw.split("|") if raw else ():
        if previous is None or not re.fullmatch(r"[0-9]+\.[0-9]{4}/[0-9]+\.[0-9]{4}", item):
            raise ValueError("Invalid monster return timestamp")
        start, end = map(float, item.split("/"))
        if not previous <= start <= end <= after["startMs"]:
            raise ValueError("Overlapping or misplaced monster returns")
        spans.append((start, end))
        previous = end
    return spans


def return_stats(samples):
    spans = [span for s in samples for span in s["returns"]]
    return {"calls": len(spans), "frames": sum(bool(s["returns"]) for s in samples),
            "elapsedMs": round(sum(end - start for start, end in spans), 4)}


def windows(samples):
    # Never split a frame. Merge a sub-second final remainder into its preceding window.
    groups, begin, elapsed = [], 0, 0
    for end, sample in enumerate(samples, 1):
        elapsed += sample["ms"]
        if elapsed >= 1000:
            groups.append(samples[begin:end])
            begin, elapsed = end, 0
    if not groups:
        groups.append(samples)
    else:
        groups[-1].extend(samples[begin:])
    for group in groups:
        yield {"endFrame": group[-1]["frame"], "elapsedMs": round(sum(s["ms"] for s in group), 3),
               "maxMs": round(max(s["ms"] for s in group), 3), "intervals": len(group),
               "atLeast250ms": sum(s["ms"] >= 250 for s in group), "cpuPercent": cpu(group)}


class WindowTiming:
    def __init__(self, path):
        with path.open(encoding="utf-8-sig") as stream:
            self.extended = stream.readline().rstrip("\r\n") == ",".join(RETURN_COLUMNS)
        self.rows = read_rows(path, RETURN_COLUMNS if self.extended else COLUMNS)
        self.previous = None
        self.intervals = []
        self.tail = []

    def observe(self, before, after, in_wave):
        frame = after["frame"]
        raw = next(self.rows, None)
        if not raw:
            raise ValueError(f"Missing timing frame {frame}")
        spans = parse_returns(raw.pop("monsterReturns", ""), before, after)
        row = parse(raw)
        if row["frame"] != frame:
            raise ValueError(f"Timing frame mismatch at {frame}")
        if self.previous is not None:
            duration = after["startMs"] - before["startMs"]
            delta = {k: row[k] - self.previous[k] for k in COUNTERS}
            if min(delta.values()) < 0:
                raise ValueError(f"Regressing CPU or GC counter at frame {frame}")
            if self.extended and row["waitCpu"] > delta["mainCpu"]:
                raise ValueError(f"Wait CPU exceeds main thread CPU at frame {frame}")
            stages = {k: row[k + "Ms"] for k in STAGES}
            other = duration - sum(stages.values())
            # Seven F4 durations and two independently rounded F4 timestamps.
            if other < -0.0005:
                raise ValueError(f"Overlapping or misplaced stage times at frame {frame}")
            if in_wave:
                self.intervals.append(dict(delta, **stages, other=max(0, other), frame=frame,
                                           ms=duration, mask=row["mask"], before=before, after=after,
                                           returns=spans, waitCpu=row.get("waitCpu")))
            elif spans and self.intervals:
                self.tail.append({"returns": spans})
        self.previous = row

    def finish(self, count):
        if next(self.rows, None) is not None:
            raise ValueError("Trailing window timing rows")
        samples = self.intervals[:count]
        if not count or len(samples) != count or any(s["mask"] != FULL for s in samples):
            raise ValueError("Incomplete timing coverage of observed wave")
        slow = [s for s in samples if s["ms"] >= 250]
        longest = []
        for s in sorted(samples, key=lambda s: s["ms"], reverse=True)[:5]:
            detail = dict(totals([s]), frame=s["frame"])
            if self.extended:
                # Thread CPU is quantized in Windows. The difference is not an exact blocked duration.
                detail.update(mainCpuMs=s["mainCpu"] / 10000, waitMainCpuMs=s["waitCpu"] / 10000,
                              monsterReturns=return_stats([s]),
                              returnStartOffsetsMs=[round(a-s["before"]["startMs"], 4) for a, _ in s["returns"]])
            for side in ("before", "after"):
                detail[side] = {key: s[side][key] for key in ("tick", "alive1", "alive2", "focused")}
            longest.append(detail)
        result = dict(totals(samples), cpuPercent=cpu(samples), slow=totals(slow),
                      longest=longest, windows=list(windows(samples)))
        if self.extended:
            if not self.tail and not any(s["returns"] for s in self.intervals):
                raise ValueError("No W079 monster provider returns recorded")
            result["monsterReturns"] = dict(observedWave=return_stats(samples), slow=return_stats(slow),
                                             afterWave=return_stats(self.intervals[count:] + self.tail))
        return result
