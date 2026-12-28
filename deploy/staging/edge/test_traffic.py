import json
import re
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

import traffic


def reading(seconds=0, rx=0, tx=0, boot="a", interface="ens5"):
    # 2026-01-01 00:00:00 UTC
    return dict(time=1767225600 + seconds, uptime=1000 + seconds,
                rx=rx, tx=tx, boot=boot, interface=interface)


class TrafficTest(unittest.TestCase):
    def test_route(self):
        routes = """Iface Destination Gateway Flags RefCnt Use Metric Mask
eth2 00000000 0 0000 0 0 1 00000000
eth1 00000000 0 0003 0 0 200 00000000
ens5 00000000 0 0003 0 0 100 00000000"""
        self.assertEqual(traffic.default_interface(routes), "ens5")
        with self.assertRaises(RuntimeError):
            traffic.default_interface("header")

    def test_first_sample_and_accumulation(self):
        state = traffic.measure({}, reading(rx=700, tx=200))
        self.assertEqual(state["month_bytes"], 0)
        state = traffic.measure(state, reading(60, 750, 300))
        state = traffic.measure(state, reading(120, 770, 310))
        self.assertEqual((state["month_rx"], state["month_tx"], state["month_bytes"]),
                         (70, 110, 180))

    def test_month_boundary(self):
        state = traffic.measure({}, reading(-90))
        state = traffic.measure(state, reading(-30, 80, 110))
        state = traffic.measure(state, reading(30, 120, 170))
        self.assertEqual((state["month"], state["month_bytes"]), ("2026-01", 50))

    def test_reset_and_reboot(self):
        state = traffic.measure({}, reading(rx=900, tx=999))
        state = traffic.measure(state, reading(60, 10, 1010))
        self.assertEqual(state["month_bytes"], 21)
        state = traffic.measure(state, reading(120, 5, 11, boot="b"))
        self.assertEqual(state["month_bytes"], 37)
        changed = traffic.measure(state, reading(180, 9, 10**9, boot="b", interface="eth0"))
        self.assertEqual(changed["month_bytes"], 37)
        self.assertFalse(changed["spike"])

    def test_detection_requires_reliable_tx_delta(self):
        prev = traffic.measure({}, reading())
        limit = traffic.TX_PER_MINUTE
        self.assertTrue(traffic.measure(prev, reading(60, tx=limit))["spike"])
        self.assertTrue(traffic.measure(prev, reading(30, tx=limit // 2))["spike"])
        for now in [reading(60, rx=limit * 10), reading(60, tx=limit - 1),
                    reading(600, tx=limit * 20), reading(60, tx=limit, boot="b"),
                    dict(reading(60, tx=limit), uptime=1030)]:
            self.assertFalse(traffic.measure(prev, now)["spike"])

    def test_markers_expire_without_new_samples_and_are_cleaned(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            path = root / "state.json"
            high = traffic.TX_PER_MINUTE
            samples = [reading(), reading(60, tx=high), reading(120, tx=high),
                       reading(260, tx=high)]
            slot = samples[1]["time"] // 100
            with patch.object(traffic, "STATE", path), patch.object(traffic, "MARKERS", root), \
                    patch.object(traffic, "sample", side_effect=samples):
                traffic.main()
                self.assertFalse(any(root.glob("blocked-*")))
                traffic.main()
                traffic.main()
                self.assertTrue((root / f"blocked-{slot + 1}").exists())
                self.assertFalse((root / f"blocked-{slot + 2}").exists())
                traffic.main()
                self.assertFalse(any(root.glob("blocked-*")))
                self.assertEqual(json.loads(path.read_text())["month_tx"], high)

    def test_nginx_slot_matches_guard(self):
        conf = Path(__file__).with_name("mydefense-edge.conf").read_text()
        expression = next(line.split()[0][1:] for line in conf.splitlines() if "~^" in line)
        seconds = reading()["time"]
        match = re.match(expression.replace("(?<", "(?P<"), f"{seconds}.123")
        self.assertEqual(int(match["mydefense_bucket"]), seconds // traffic.SLOT_SECONDS)

    def test_month_warning_once_per_crossing(self):
        limit = traffic.WARN_BYTES[0]
        samples = [reading(), reading(60, rx=limit), reading(120, rx=limit+1)]
        with tempfile.TemporaryDirectory() as temp, patch("builtins.print") as log, \
                patch.object(traffic, "STATE", Path(temp) / "state.json"), \
                patch.object(traffic, "MARKERS", Path(temp)), \
                patch.object(traffic, "sample", side_effect=samples):
            for _ in samples:
                traffic.main()
            log.assert_called_once()
            self.assertIn(str(limit), log.call_args.args[0])


if __name__ == "__main__":
    unittest.main()
