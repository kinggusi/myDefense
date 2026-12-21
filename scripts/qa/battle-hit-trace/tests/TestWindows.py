"""Offline checks of the two graphical window receipts."""
import json
from pathlib import Path
import sys
import tempfile
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from AnalyzeWindows import COLUMNS, analyze, measure, verify_scenario


class WindowTests(unittest.TestCase):
    def setUp(self):
        self.rows = [dict(zip(COLUMNS, [i, t, 10*i, 79, 0, 2, 1, 2, 3, int(i < 3), 390, 844, 1, i]))
                     for i, t in enumerate((50, 1000, 1050, 1150, 1400, 8000))]
        self.rows[0]["alive1"] = self.rows[0]["alive2"] = 0
        self.rows[-1]["wave"] = 80

    def test_focus_and_combat_boundaries(self):
        result = measure(self.rows, 79, 6)
        self.assertEqual(result["combat"]["intervals"], 3)
        self.assertEqual(result["combat"]["renderedFps"], 7.5)
        self.assertEqual(result["combat"]["atLeast250ms"], 1)
        self.assertEqual(result["focused"]["p95Ms"], 50)
        self.assertEqual(result["background"]["maxMs"], 250)
        self.assertEqual(result["focusChanges"], 1)
        self.assertEqual(result["peaks"]["alive"], 3)
        self.assertEqual(result["exitFrames"]["maxMs"], 6600)
        self.assertFalse(result["endedDuringCombat"])

    def test_last_monster_and_cut_short_capture_are_distinct(self):
        cleared = self.rows[:-1] + [dict(self.rows[-1], wave=79, alive1=0, alive2=0)]
        result = measure(cleared, 79, 6)
        self.assertEqual(result["exitFrames"]["atLeast250ms"], 1)
        self.assertEqual(result["combat"]["maxMs"], 250)
        cut = measure(cleared[:-1], 79, 5)
        self.assertTrue(cut["endedDuringCombat"])
        self.assertIsNone(cut["exitFrames"])

    def test_no_bridging_idle_or_terminal(self):
        for update in (dict(state=2), dict(alive1=0, alive2=0)):
            self.assertEqual(measure(self.rows[:2]+[dict(self.rows[2], **update)]+self.rows[3:],
                                     79, 6)["combat"]["intervals"], 1)

    def test_wave_includes_gaps_and_last_exit_but_not_lobby_or_shutdown(self):
        rows = self.rows[:2] + [dict(self.rows[2], alive1=0, alive2=0)] + self.rows[3:]
        rows.append(dict(rows[-1], frame=6, startMs=20000))
        result = measure(rows, 79, 7)
        self.assertEqual(result["observedWave"]["intervals"], 4)
        self.assertEqual(result["observedWave"]["seconds"], 7)
        self.assertEqual(result["observedWave"]["maxMs"], 6600)
        self.assertEqual(result["combat"]["intervals"], 1)

    def test_invalid_samples(self):
        for key, bad in (("startMs", "nan"), ("startMs", 90), ("frame", 4), ("muted", 0),
                         ("width", 0), ("units1", 25), ("alive2", -2), ("rendered", 0)):
            with self.subTest(key=key), self.assertRaises(ValueError):
                measure(self.rows[:2]+[dict(self.rows[2], **{key: bad})]+self.rows[3:], 79, 6)

    def test_incomplete_or_no_rendering(self):
        for rows in (self.rows[:-1], [dict(r, rendered=1) for r in self.rows],
                     [dict(r, wave=1) for r in self.rows]):
            with self.assertRaises(ValueError):
                measure(rows, 79, 6)

    def test_scenario_requires_both_boards_complete_markers_and_requested_png(self):
        with tempfile.TemporaryDirectory() as tmp:
            folder = Path(tmp)
            result = measure([dict(row, units1=24, units2=24) for row in self.rows], 79, 6)
            for key in ("ready", "cleared"):
                with self.assertRaises(ValueError):
                    verify_scenario(folder, "client", "room", result, False)
                (folder / f"client-window-{key}.txt").write_text("room")
            verify_scenario(folder, "client", "room", result, False)
            for bad in (dict(result, endedDuringCombat=True),
                        dict(result, peaks=dict(result["peaks"], units2=23))):
                with self.assertRaises(ValueError):
                    verify_scenario(folder, "client", "room", bad, False)
            with self.assertRaises(ValueError):
                verify_scenario(folder, "client", "other", result, False)
            with self.assertRaises(ValueError):
                verify_scenario(folder, "client", "room", result, True)
            (folder / "client-window-1.png").write_bytes(b"truncated")
            with self.assertRaises(ValueError):
                verify_scenario(folder, "client", "room", result, True)

    def test_real_pair_files_and_role_check(self):
        name = "P1VAL-NEPTUNE-W079-0123456789ab"
        with tempfile.TemporaryDirectory() as tmp:
            folder = Path(tmp)
            meta = dict(session=name, map="NEPTUNE", wave=79, windowProbe=True, trace="Off")
            (folder/"session.json").write_text(json.dumps(meta))
            for role in ("host", "client"):
                marker = folder/f"{role}-window-done.txt"
                marker.write_text(f"session={name}\nrole={role}\nframes=6\nrenderer=Direct3D11\n")
                records = [",".join(map(str, row.values())) for row in self.rows]
                (folder/f"{role}-window.csv").write_text("\n".join([",".join(COLUMNS)] + records))
            self.assertEqual(analyze(folder)["host"]["combatSamples"], 4)
            marker.write_text(marker.read_text().replace("role=client", "role=host"))
            with self.assertRaises(ValueError):
                analyze(folder)


if __name__ == "__main__":
    unittest.main()
