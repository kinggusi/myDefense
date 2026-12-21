"""Offline regression checks for the W079 frame and shot joins."""
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from AnalyzeFrames import (COLUMNS, PHASE_COLUMNS, check_drain, check_fusion, client_phases,
                           index_shots, match_shots, removal_costs, removal_delays)


def frame(number, start, count=0):
    return dict(dict.fromkeys(COLUMNS, 0), frame=number, startMs=start, SimulationCalls=1,
                RenderCalls=1, ArtworkCalls=count, ReleaseCalls=count,
                SimulationMs=12.4, DespawnCalls=count, DespawnMs=count, ArtworkMs=count * 0.25)


def hit(stage, qpc, shot=1, runtime="20"):
    return dict(stage=stage, qpc=qpc, actor="101", shot=shot, net="9", runtime=runtime, species="31")


class FrameTests(unittest.TestCase):
    def test_drain_tick_must_match_once_and_exclude_rejoin(self):
        gate = dict(stage="gate_drained", phase="drain", tick="32")
        check_drain([gate], {"tick": "32"})
        for events in ([], [gate, gate], [dict(gate, tick="30")], [gate, {"stage": "rejoin_restored"}]):
            with self.subTest(events=events), self.assertRaises(ValueError):
                check_drain(events, {"tick": "32"})

    def setUp(self):
        self.rows = [frame(1, 1.5, 3), frame(2, 320), frame(3, 350, 1), frame(4, 1450)]
        self.removed = {1: 3, 3: 1}

    def test_elapsed_is_not_sum_of_nested_measurements(self):
        result = removal_costs(self.rows, self.removed)
        self.assertEqual((result["frames"], result["over250ms"], result["over1000ms"]), (2, 2, 1))
        self.assertEqual(result["elapsedMs"], 1418.5)
        self.assertEqual(result["inclusiveMs"]["Artwork"], 1)
        self.assertEqual(result["peak"]["frame"], 3)

    def test_missing_next_sample_is_not_a_zero_duration(self):
        with self.assertRaises(ValueError):
            removal_costs(self.rows[:-1], self.removed)

    def test_gap_is_not_a_single_slow_frame(self):
        with self.assertRaises(ValueError):
            removal_costs(self.rows[:1] + self.rows[2:], self.removed)

    def test_corrupt_measurements(self):
        for key, bad in (("SimulationCalls", 0), ("DespawnCalls", 2), ("TraceMs", -2),
                         ("RenderMs", "nan"), ("startMs", "inf"), ("startMs", 330)):
            with self.subTest(key=key), self.assertRaises(ValueError):
                removal_costs([dict(self.rows[0], **{key: bad})] + self.rows[1:], self.removed)

    def test_missing_subscription_is_not_zero_cost(self):
        for key in ("RenderCalls", "ArtworkCalls", "ReleaseCalls"):
            with self.subTest(key=key), self.assertRaises(ValueError):
                removal_costs([dict(self.rows[0], **{key: 0})] + self.rows[1:], self.removed)

    def test_unlogged_removal_is_rejected_even_in_last_frame(self):
        with self.assertRaises(ValueError):
            removal_costs(self.rows[:-1] + [frame(4, 1450, 1)], self.removed)


class PhaseTests(unittest.TestCase):
    def test_build_identity_requires_all_five_hashes_from_one_mode(self):
        from build_fusion_player import expected_hashes
        release = {k: v.upper() for k, v in expected_hashes("Release").items()}
        check_fusion(dict(fusionSha256=release), "Release")
        mixed = release.copy()
        mixed["Fusion.Runtime.dll"] = expected_hashes("Debug")["Fusion.Runtime.dll"]
        for payload in ({}, dict(fusionSha256=mixed), dict(fusionSha256={})):
            with self.assertRaises(ValueError):
                check_fusion(payload, "Release")

    def setUp(self):
        self.costs = [frame(1, 1.5, 3), frame(2, 320), frame(3, 350, 1), frame(4, 1450)]
        self.phases = [dict(dict.fromkeys(PHASE_COLUMNS, 0), frame=row["frame"],
                            ForwardCalls=1, ForwardTicks=2, ForwardMs=10) for row in self.costs]
        self.phases[0].update(RemotePrefabsCalls=1, RemotePrefabsMs=4)
        self.phases[2].update(RemotePrefabsCalls=2, RemotePrefabsMs=9.5)

    def test_nested_callbacks_are_not_added_to_forward(self):
        result = client_phases(self.costs, self.phases, 3)
        self.assertEqual(result["peakFrame"]["ForwardMs"], 10)
        self.assertEqual(result["peakFrame"]["RemotePrefabsMs"], 9.5)
        self.assertEqual(result["removalFrames"]["ForwardTicks"], 4)
        self.assertEqual(result["largestRemovalBatch"]["frame"], 1)
        self.assertEqual(result["largestRemovalBatch"]["removed"], 3)
        self.assertEqual(result["unobservedInCapture"], ["Resimulation", "PredictionReset"])

    def test_both_streams_must_cover_exactly_the_same_frames(self):
        for rows in (self.phases[:-1], self.phases + self.phases[:1], self.phases[::-1]):
            with self.subTest(rows=rows), self.assertRaises(ValueError):
                client_phases(self.costs, rows, 3)

    def test_rejects_callback_mismatch_or_invalid_timing(self):
        for key, bad in (("phaseErrors", 1), ("ForwardCalls", 0), ("ForwardTicks", -1),
                         ("ForwardMs", "nan"), ("ForwardMs", 12.5), ("ResimulationTicks", 1)):
            with self.subTest(key=key), self.assertRaises(ValueError):
                client_phases(self.costs, [dict(self.phases[0], **{key: bad})] + self.phases[1:], 3)

    def test_disconnected_callbacks_cannot_be_reported_as_zero_cost(self):
        with self.assertRaises(ValueError):
            client_phases(self.costs, [dict(row, ForwardMs=0, ForwardCalls=0, ForwardTicks=0)
                                       for row in self.phases], 3)

    def test_peak_must_be_a_removal_frame(self):
        with self.assertRaises(ValueError):
            client_phases(self.costs, self.phases, 2)

    def test_other_frames_do_not_mask_missing_callbacks_on_a_removal_frame(self):
        for edits in (dict(RemotePrefabsCalls=0, RemotePrefabsMs=0),
                      dict(ForwardCalls=0, ForwardMs=0, ForwardTicks=0)):
            with self.subTest(edits=edits), self.assertRaises(ValueError):
                client_phases(self.costs, [dict(self.phases[0], **edits)] + self.phases[1:], 3)


class DelayTests(unittest.TestCase):
    def setUp(self):
        self.info = dict(qpcNative="True", qpcFrequency="2000")
        self.host = [dict(runtime=str(i), net=str(99+i), qpc="200") for i in range(1, 21)]
        self.client = [dict(e, qpc=str(200 + 2*int(e["runtime"]))) for e in self.host[::-1]]

    def test_matches_by_id_and_uses_nearest_rank(self):
        self.assertEqual(removal_delays(self.host, self.client, self.info, self.info),
                         dict(p50=10, p95=19, max=20))

    def test_rejects_wrong_removal_or_clock(self):
        for key, bad in (("net", "100"), ("runtime", "21"), ("runtime", "1"), ("qpc", "190")):
            with self.subTest(key=key), self.assertRaises(ValueError):
                removal_delays(self.host, [dict(self.client[0], **{key: bad})] + self.client[1:],
                               self.info, self.info)
        for info in (dict(self.info, qpcNative="False"), dict(self.info, qpcFrequency="2100")):
            with self.assertRaises(ValueError):
                removal_delays(self.host, self.client, self.info, info)


class ShotTests(unittest.TestCase):
    def setUp(self):
        self.accepted = index_shots([hit("accepted", 10), hit("accepted", 5, 2)])
        self.events = [hit("receive", 20), hit("receive", 25, 2),
                       hit("display", 30, 2), hit("display", 32),
                       hit("art_impact_only", 33, 2, "0"), hit("art_impact", 39, runtime="0")]

    def test_accepts_mixed_paths_and_interleaved_delivery(self):
        result = match_shots(self.accepted, self.events)
        self.assertFalse(any(result["missingShots"].values()))
        self.assertEqual(result["counts"]["art_impact"], 2)

    def test_preserves_missing_shot_identity(self):
        result = match_shots(self.accepted, self.events[:-1])
        self.assertEqual(result["missingShots"], {"receive": [], "display": [], "art_impact": [1]})

    def test_verified_removed_target_counts_as_display(self):
        self.events[2]["stage"] = "display_verified_fallback"
        result = match_shots(self.accepted, self.events)
        self.assertFalse(any(result["missingShots"].values()))

    def test_live_and_fallback_are_not_two_displays(self):
        with self.assertRaises(ValueError):
            match_shots(self.accepted, self.events + [hit("display_verified_fallback", 31, 2)])

    def test_duplicate_effect_across_paths(self):
        with self.assertRaises(ValueError):
            match_shots(self.accepted, self.events + [hit("art_impact_only", 40)])

    def test_rejects_wrong_target_and_prearrival_display(self):
        for value in (hit("display", 29, runtime="23"), hit("display", 5), hit("display", 40, 4)):
            with self.subTest(value=value), self.assertRaises(ValueError):
                match_shots(self.accepted, self.events[:3] + [value] + self.events[4:])


if __name__ == "__main__":
    unittest.main()
