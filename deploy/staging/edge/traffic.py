"""Approximate UTC-month traffic on the staging host, not an AWS bill."""
import json
import time
from datetime import datetime, timezone
from pathlib import Path

STATE = Path("/var/lib/mydefense-traffic/state.json")
MARKERS = Path("/run/mydefense-traffic")
TX_PER_MINUTE = 128 * 1024**2
SLOT_SECONDS = 100
# Conservative local thresholds for the 3 TB bundle, not AWS billing data.
WARN_BYTES = (2_100_000_000_000, 2_550_000_000_000, 2_850_000_000_000)


def default_interface(routes):
    candidates = []
    for line in routes.splitlines()[1:]:
        row = line.split()
        if len(row) >= 8 and row[1] == row[7] == "00000000" and int(row[3], 16) & 1:
            candidates.append((int(row[6]), row[0]))
    if not candidates:
        raise RuntimeError("No active default IPv4 route")
    return min(candidates)[1]


def sample():
    interface = default_interface(Path("/proc/net/route").read_text())
    counters = Path("/sys/class/net") / interface / "statistics"
    return dict(interface=interface,
                boot=Path("/proc/sys/kernel/random/boot_id").read_text().strip(),
                time=int(time.time()), uptime=int(time.clock_gettime(time.CLOCK_BOOTTIME)),
                rx=int((counters / "rx_bytes").read_text()),
                tx=int((counters / "tx_bytes").read_text()))


def measure(prev, now):
    utc = datetime.fromtimestamp(now["time"], timezone.utc)
    month = utc.strftime("%Y-%m")
    same_month = prev.get("month") == month
    same_device = (prev.get("boot") == now["boot"]
                   and prev.get("interface") == now["interface"])
    elapsed = now["uptime"] - prev.get("uptime", 0)
    wall = now["time"] - prev.get("time", 0)
    reliable = same_device and 30 <= elapsed <= 120 and abs(wall - elapsed) <= 5
    result = dict(now, month=month)
    for key in ("rx", "tx"):
        total = "month_" + key
        delta = 0
        if same_device and now[key] >= prev[key]:
            delta = now[key] - prev[key]
        elif prev and (same_device or prev["boot"] != now["boot"]):
            # Reboot or counter reset: only bytes since reset are available.
            delta = now[key]
            reliable = False
        if not same_month and wall > 0:
            start = int(utc.replace(day=1, hour=0, minute=0, second=0).timestamp())
            delta = delta * min(wall, now["time"] - start) // wall
        result[total] = (prev[total] if same_month else 0) + delta
        if key == "tx":
            result["spike"] = reliable and delta * 60 >= TX_PER_MINUTE * elapsed
    result["month_bytes"] = result["month_rx"] + result["month_tx"]
    return result


def update_markers(directory, state):
    slot = state["time"] // SLOT_SECONDS
    targets = [directory / f"blocked-{i}" for i in (slot, slot + 1)]
    for old in directory.glob("blocked-*"):
        if old not in targets:
            old.unlink()
    if state["spike"]:
        for target in targets:
            target.touch()
        print("High outbound traffic: temporary API limit (HTTP 429)", flush=True)


def main():
    prev = json.loads(STATE.read_text()) if STATE.exists() else {}
    state = measure(prev, sample())
    prior = prev["month_bytes"] if prev.get("month") == state["month"] else 0
    for threshold in WARN_BYTES:
        if prior < threshold <= state["month_bytes"]:
            print(f"Traffic warning: estimated UTC month usage >= {threshold} bytes; "
                  "check Lightsail usage and billing", flush=True)
    update_markers(MARKERS, state)
    tmp = STATE.with_suffix(".tmp")
    tmp.write_text(json.dumps(state) + "\n")
    tmp.replace(STATE)


if __name__ == "__main__":
    main()
