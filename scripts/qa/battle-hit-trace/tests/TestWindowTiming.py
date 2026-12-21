"""Synthetic window records including idle, a spawn gap and the last elimination."""
import json
from pathlib import Path
import sys
import tempfile
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from AnalyzeWindows import analyze, COLUMNS
from WindowTiming import COLUMNS as TIMING, RETURN_COLUMNS


class TimingTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.folder = Path(tmp.name)
        session = "P1VAL-NEPTUNE-W079-123456789abc"
        self.meta = dict(session=session, map="NEPTUNE", wave=79, windowProbe=True, windowTiming=True,
                         windowRun=True, windowCapture=False, trace="Off")
        self.times = []
        frames = []
        for i, t in enumerate([0, 1000, 1100, 1350, 1450, 2000, 3000, 9000]):
            live = int(i in (1, 2, 4, 5))
            frames.append([i, t, i, 79, 0, live, 0, 24, 24, 1, 390, 844, 1, i])
            mask = 127 if 2 <= i <= 6 else 0
            self.times.append([i, t*5000, t*10000, t*10000, t*2000, t*5000, i,
                               f"{i if mask else 0}.0000", *(["0.0000"]*6), mask])
        for role in ("host", "client"):
            for stage in ("ready", "cleared"):
                (self.folder/f"{role}-window-{stage}.txt").write_text(session)
            (self.folder/f"{role}-window-done.txt").write_text(
                f"session={session}\nrole={role}\nframes=8\nrenderer=Direct3D11\n")
            self.csv(role+"-window", COLUMNS, frames)
            self.csv(role+"-window-timing", TIMING, self.times)

    def csv(self, stem, keys, rows):
        lines = [",".join(map(str, row)) for row in [keys, *rows]]
        (self.folder/(stem+".csv")).write_text("\n".join(lines))

    def check(self, rows=None, **updates):
        (self.folder/"session.json").write_text(json.dumps(dict(self.meta, **updates)))
        self.csv("client-window-timing", TIMING, rows if rows is not None else self.times)
        return analyze(self.folder)["client"]

    def test_end_frame_and_aggregates(self):
        result = self.check()
        data = result["timing"]
        self.assertEqual(data["intervals"], result["observedWave"]["intervals"])
        self.assertEqual((data["elapsedMs"], data["gcDelta"]), (2000, 5))
        self.assertEqual(data["cpuPercent"], dict(systemBusy=75, playerOfSystem=10, mainOfElapsed=50))
        self.assertEqual(data["stageMs"]["other"], 1980)
        self.assertEqual(data["slow"]["intervals"], 3)
        self.assertEqual(data["slow"]["stageMs"]["wait"], 14)
        self.assertEqual(data["longest"][0]["frame"], 6)
        self.assertEqual(len(data["windows"]), 2)
        self.assertNotIn("monsterReturns", data)

    def extended(self, spans="2991.0000/2991.2500|2992.0000/2992.5000", wait=10000, tail=True):
        (self.folder/"session.json").write_text(json.dumps(self.meta))
        rows = [r + [0, ""] for r in self.times]
        rows[6][-2:] = [wait, spans]
        if tail:
            rows[7][-1] = "3001.0000/3001.1000"
        for role in ("host", "client"):
            self.csv(role + "-window-timing", RETURN_COLUMNS, rows)
        return analyze(self.folder)["client"]["timing"]

    def test_returns_nested_in_frame_and_tail_excluded(self):
        report = self.extended()
        self.assertEqual(report["stageMs"]["other"], 1980)
        detail = report["longest"][0]
        self.assertEqual((detail["mainCpuMs"], detail["waitMainCpuMs"]), (500, 1))
        self.assertEqual(detail["returnStartOffsetsMs"], [991, 992])
        self.assertEqual(detail["monsterReturns"], dict(calls=2, frames=1, elapsedMs=.75))
        self.assertEqual(report["monsterReturns"]["afterWave"], dict(calls=1, frames=1, elapsedMs=.1))
        self.assertEqual(report["monsterReturns"]["slow"], detail["monsterReturns"])

    def test_no_return_or_wrong_interval(self):
        for spans in ("", "1999.9999/2000.0000", "2999.0000/3000.0001", "2999.0000/2998.0000",
                      "2001.0000/2002.0000|2001.5000/2003.0000", "2000.0000/NaN"):
            with self.subTest(spans=spans), self.assertRaises(ValueError):
                self.extended(spans, tail=False)
        for wait in (-1, 5000001):
            with self.assertRaises(ValueError):
                self.extended(wait=wait)

    def test_longest_reports_both_sides_of_spawn_gap_and_last_elimination(self):
        longest = self.check()["timing"]["longest"]
        self.assertEqual(longest[0]["before"], dict(tick=5, alive1=1, alive2=0, focused=1))
        self.assertEqual(longest[0]["after"], dict(tick=6, alive1=0, alive2=0, focused=1))
        gap = next(s for s in longest if s["frame"] == 4)
        self.assertEqual((gap["before"]["alive1"], gap["after"]["alive1"]), (0, 1))

    def test_counter_quantization_aggregates_before_clamping(self):
        self.times[3][1] = self.times[2][1] + 5100000
        self.times[4][1] = self.times[3][1]
        self.times[5][1] = self.times[3][1]
        self.assertEqual(self.check()["timing"]["cpuPercent"]["systemBusy"], 75)

    def test_wrong_modes(self):
        for args in (dict(windowTiming=1), dict(windowCapture=True), dict(windowRun=False)):
            with self.assertRaises(ValueError):
                self.check(**args)
        self.assertNotIn("timing", self.check(windowTiming=False))

    def test_bad_mask_time_and_counters(self):
        for key, val in (("mask", 128), ("mask", 1), ("waitMs", "nan"), ("waitMs", "250.0100"),
                         ("finishMs", "-1.0000"), ("systemKernel", 1), ("gc", 0), ("processCpu", "1.1")):
            rows = [r[:] for r in self.times]
            rows[3][TIMING.index(key)] = val
            with self.subTest(key=key), self.assertRaises(ValueError):
                self.check(rows)

    def test_missing_duplicate_or_partial_rows(self):
        for rows in (self.times[:-1], self.times[1:], self.times + self.times[-1:],
                     [self.times[1]] + self.times[1:], self.times[:-1]+[self.times[-1][:-1]]):
            with self.assertRaises(ValueError):
                self.check(rows)


if __name__ == "__main__":
    unittest.main()
