"""Offline acceptance tests for paired opening evidence."""
from pathlib import Path
import sys
import tempfile
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from OpeningResults import expected, verify_opening


class OpeningTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.folder = Path(temp.name)
        self.meta = dict(session="room", openingRun="Normal", map="NEPTUNE", wave=1)
        self.make_run()

    def make_run(self, growth=False):
        mode = "Growth" if growth else "Normal"
        self.meta["openingRun"] = mode
        earned = total = 0
        rows = []
        for wave, (n, reward, damage) in expected()[0].items():
            total += n
            earned += reward
            rows.append(f"[Opening] result w={wave} elapsed=14 first=2 mean=2 max=3 kills={n} total={total} damage={damage}")
            merges = min(9, wave) - 1 if growth else 0
            count = 6 + 2 * merges
            cost = sum(50 + 10 * i for i in range(count))
            cells = ["22/0"] * 5 + ["IGIANT"] + ["15/1"] * merges
            raw = ",".join(cells + ["-"] * (24 - len(cells)))
            player = f"{count}:{500 + earned - cost}:{cost}:{raw}"
            for role in ("host", "client"):
                self.path(role, wave).write_text(f"room|{mode}|{wave}|{player}|{player}")
        for slot in (1, 2):
            rows += [f"[Fusion] Kidnap request authorized: slot={slot},"] * count
            rows += [f"[Fusion] Merge request authorized: slot={slot},"] * merges
        (self.folder / "host.log").write_text("\n".join(rows))
        for role in ("host", "client"):
            (self.folder / f"{role}-window-ready.txt").write_text("room" + mode)
            (self.folder / f"{role}-window-cleared.txt").write_text("room")

    def path(self, role, wave):
        return self.folder / f"{role}-window-wave{wave:02}.txt"

    def test_normal_with_injector(self):
        result = verify_opening(self.folder, self.meta)
        self.assertEqual(result["kills"], 257)
        self.assertEqual(result["waves"][-1]["players"][0],
                         dict(gold=5370, spent=450, units=5, injectors=1, merges=0))

    def test_growth(self):
        self.make_run(True)
        self.assertEqual(verify_opening(self.folder, self.meta)["waves"][-1]["players"][1],
                         dict(gold=2410, spent=3410, units=13, injectors=1, merges=8))

    def test_single_peer_drift(self):
        p = self.path("client", 7)
        p.write_text(p.read_text().replace("22/0", "23/0"))
        with self.assertRaises(ValueError):
            verify_opening(self.folder, self.meta)

    def test_matching_but_incorrect_boards(self):
        for bad in (":450:", "22/1", "23/0", "-"):
            with self.subTest(bad=bad):
                self.make_run()
                for role in ("host", "client"):
                    p = self.path(role, 3)
                    s = p.read_text()
                    p.write_text(s.replace(bad, ":460:") if bad == ":450:" else s.replace("22/0", bad))
                with self.assertRaises(ValueError):
                    verify_opening(self.folder, self.meta)

    def test_no_early_promotion_or_unknown_injector(self):
        for old, new in (("22/0", "15/1"), ("IGIANT", "IUNKNOWN")):
            self.make_run()
            for role in ("host", "client"):
                for wave in range(1, 11):
                    p = self.path(role, wave)
                    p.write_text(p.read_text().replace(old, new))
            with self.assertRaises(ValueError):
                verify_opening(self.folder, self.meta)

    def test_unplanned_command_or_missing_approval(self):
        log = self.folder / "host.log"
        s = log.read_text()
        for invalid in (s + "\n[Fusion] Mutation Injector applied: player=1",
                        s + "\n[FusionKidnapBoardView] move slot=1", s.rsplit("\n", 1)[0]):
            log.write_text(invalid)
            with self.assertRaises(ValueError):
                verify_opening(self.folder, self.meta)

    def test_missing_boss_or_incomplete_wave(self):
        log = self.folder / "host.log"
        s = log.read_text()
        for invalid in (s.replace("[Opening] result w=10", "lost"), s.replace("total=257", "total=256"),
                        s.replace("kills=24", "kills=22"), s.replace("damage=720", "damage=700")):
            log.write_text(invalid)
            with self.assertRaises(ValueError):
                verify_opening(self.folder, self.meta)


if __name__ == "__main__":
    unittest.main()
