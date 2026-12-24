"""Isolated fake checkout and fake Unity callbacks. No engine or network required."""
from pathlib import Path
import shutil
import stat
from types import SimpleNamespace
import sys
import tempfile
import unittest
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import build_fusion_player as player


class TestFusionPlayer(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        root = Path(temp.name).resolve()
        self.checkout = root / "checkout"
        self.base = root / "qa"
        self.out = self.base / "fresh"
        self.unity = root / "Unity.exe"
        self.unity.touch()
        self.source = self.checkout / "Client" / player.ASSEMBLIES
        for folder in ("Client/Packages", "Client/ProjectSettings", "contracts", "Client/Library",
                       "Client/Assets/Temp"):
            path = self.checkout / folder
            path.mkdir(parents=True)
            (path / "test.txt").write_text(folder)
        for mode in ("Release", "Debug"):
            folder = self.source / mode
            folder.mkdir(parents=True)
            for dll in player.DLLS:
                (folder / (dll + "." + mode.lower())).write_text(mode + dll)
        for dll in player.DLLS:
            (self.source / dll).write_text("Debug" + dll)
        for mock in (patch.object(player, "ROOT", self.checkout), patch.object(player, "qa_root", return_value=self.base)):
            mock.start()
            self.addCleanup(mock.stop)

    def fake_unity(self, unity, client, method, log, *args):
        self.assertEqual(client, self.out / "project/Client")
        active = client / player.ASSEMBLIES
        if method == player.SWITCH + "Release":
            for dll in player.DLLS:
                shutil.copyfile(active / "Release" / (dll + ".release"), active / dll)
            return
        self.assertEqual(method, player.BUILD)
        self.assertEqual(args[0], "-battleArtBuildOutput")
        target = Path(args[1])
        target.write_bytes(b"player")
        managed = target.parent / "Client_Data/Managed"
        managed.mkdir(parents=True)
        for dll in player.DLLS:
            shutil.copyfile(active / dll, managed / dll)

    def test_release_isolated_switch_and_player(self):
        with patch.object(player, "execute", side_effect=self.fake_unity) as run:
            exe = player.build(self.unity, self.out, "Release")
        self.assertEqual(exe, self.out / "player/Client.exe")
        self.assertEqual(run.call_count, 2)
        self.assertTrue((self.out / "project/contracts/test.txt").is_file())
        self.assertFalse((self.out / "project/Client/Library").exists())
        self.assertFalse((self.out / "project/Client/Assets/Temp").exists())
        self.assertFalse((self.out / "overlay").exists())
        for dll in player.DLLS:
            self.assertEqual((self.source / dll).read_text(), "Debug" + dll)

    def test_window_build_observes_only_and_stays_in_copy(self):
        runner = self.checkout / "Client/Assets/Scripts/Battle/Runtime/BattleRunnerLifecycle.cs"
        runner.parent.mkdir(parents=True)
        original = "_runnerObject.AddComponent<NetworkObjectProviderDefault>();"
        runner.write_text(original)
        with patch.object(player, "execute", side_effect=self.fake_unity):
            player.build(self.unity, self.out, "Release", window_probe=True)
        folder = self.out / "project/Client/Assets/Scripts/Battle"
        self.assertEqual({f.name for f in folder.iterdir()},
                         {"QaStartupMute.cs", "BattleWindowProbe.cs", "W079WindowScenario.cs",
                          "BattleWindowTiming.cs", "WindowMonsterProvider.cs", "Runtime"})
        self.assertEqual(runner.read_text(), original)
        patched = (folder / "Runtime/BattleRunnerLifecycle.cs").read_text()
        for token in ("-qaWindowTiming", "WindowMonsterProvider", "NetworkObjectProviderDefault"):
            self.assertIn(token, patched)

    def test_opening_build_keeps_original_source_and_skips_w079_driver(self):
        path = Path("Client/Assets/Scripts/Battle/Wave/BattleWaveExecutor.cs")
        executor = self.checkout / path
        executor.parent.mkdir(parents=True)
        original = ("void Arm() { _p1ValidationLookupCursor = previousEnabledRound; }\n"
                    "private void StartConfiguredWaves() { StartLoop(); }")
        executor.write_text(original)
        with patch.object(player, "execute", side_effect=self.fake_unity):
            player.build(self.unity, self.out, "Release", opening=True)
        patched = self.out / "project" / path
        folder = patched.parent.parent
        self.assertEqual(executor.read_text(), original)
        self.assertTrue((folder / "OpeningWaveScenario.cs").is_file())
        self.assertTrue((folder / "QaStartupMute.cs").is_file())
        self.assertFalse((folder / "W079WindowScenario.cs").exists())
        self.assertTrue((folder / "BattleWindowProbe.cs").read_bytes().startswith(b"#define QA_OPENING_RUN"))
        for token in ("OpeningWaveScenario.HoldStart", "OpeningWaveScenario.WaitingForPair", "StartLoop();"):
            self.assertEqual(patched.read_text().count(token), 1)
        self.assertFalse((executor.parent.parent / "OpeningWaveScenario.cs").exists())

    def test_opening_rejects_unknown_executor_before_unity(self):
        executor = self.checkout / "Client/Assets/Scripts/Battle/Wave/BattleWaveExecutor.cs"
        executor.parent.mkdir(parents=True)
        executor.write_text("changed")
        with patch.object(player, "execute") as run, self.assertRaisesRegex(ValueError, "BattleWaveExecutor"):
            player.build(self.unity, self.out, "Release", opening=True)
        run.assert_not_called()

    def test_opening_cannot_mix_with_existing_overlays(self):
        for other in ("trace", "window_probe"):
            with self.subTest(other=other), self.assertRaises(ValueError):
                player.build(self.unity, self.out, "Debug", opening=True, **{other: True})
            self.assertFalse(self.out.exists())

    def test_changed_window_provider_site_is_rejected(self):
        runner = self.checkout / "Client/Assets/Scripts/Battle/Runtime/BattleRunnerLifecycle.cs"
        runner.parent.mkdir(parents=True)
        runner.write_text("new provider")
        with patch.object(player, "execute") as run, self.assertRaisesRegex(ValueError, "BattleRunnerLifecycle"):
            player.build(self.unity, self.out, "Release", window_probe=True)
        run.assert_not_called()

    def test_cannot_combine_window_and_trace(self):
        with self.assertRaises(ValueError):
            player.build(self.unity, self.out, "Release", trace=True, window_probe=True)
        self.assertFalse(self.out.exists())

    def test_debug_trace_only_applied_to_copy(self):
        def overlay(client, path):
            self.assertEqual(client, self.out / "project/Client")
            (path / "Assets").mkdir(parents=True)
            (path / "Assets/Probe.cs").touch()
        with patch.object(player, "execute", side_effect=self.fake_unity) as run, \
                patch.object(player.prepare_fixture, "prepare", side_effect=overlay):
            player.build(self.unity, self.out, "Debug", True)
        self.assertEqual(run.call_count, 1)
        self.assertTrue((self.out / "project/Client/Assets/Probe.cs").exists())
        self.assertFalse((self.checkout / "Client/Assets/Probe.cs").exists())

    def test_unsafe_destinations_rejected(self):
        (self.base / "nested/.git").mkdir(parents=True)
        (self.base / "existing").mkdir()
        for path in (Path("relative"), self.base, self.checkout / "bad", self.base / "existing",
                     self.base / "BattlePairRuntime/data", self.base / "nested/new", self.out / ".." / "escape"):
            with self.subTest(path=path), self.assertRaises(ValueError):
                player.validate_output(path)

    def test_linked_sources_and_destinations_are_rejected(self):
        # Exercise Windows junction detection without symlink privileges.
        self.base.mkdir()
        link = self.base / "linked"
        source = self.checkout / "Client/Assets/linked"
        link.mkdir()
        source.mkdir()
        real_lstat = Path.lstat

        def lstat(path):
            info = real_lstat(path)
            if path in (link, source):
                return SimpleNamespace(st_mode=info.st_mode, st_file_attributes=stat.FILE_ATTRIBUTE_REPARSE_POINT)
            return info

        with patch.object(Path, "lstat", lstat), patch.object(player, "execute") as run:
            with self.assertRaisesRegex(ValueError, "reparse"):
                player.validate_output(link / "new")
            with self.assertRaisesRegex(ValueError, "reparse"):
                player.build(self.unity, self.out, "Debug")
            run.assert_not_called()

    def test_command_uses_copy_and_batch_flags(self):
        project = self.out / "project/Client"
        with patch.object(player.subprocess, "run") as run:
            player.execute(self.unity, project, player.BUILD, self.out / "build.log")
        args = run.call_args.args[0]
        self.assertEqual(run.call_args.kwargs["cwd"], project)
        self.assertTrue(run.call_args.kwargs["check"])
        self.assertEqual(args[1:6], ["-batchmode", "-nographics", "-quit", "-job-worker-count", "3"])
        self.assertEqual(args[6:10], ["-projectPath", str(project), "-executeMethod", player.BUILD])
        if sys.platform == "win32":
            self.assertEqual(run.call_args.kwargs["creationflags"], player.subprocess.CREATE_NO_WINDOW)

    def test_incomplete_switch_stops_before_build(self):
        with patch.object(player, "execute") as run, self.assertRaisesRegex(ValueError, "DLL mismatch"):
            player.build(self.unity, self.out, "Release")
        self.assertEqual(run.call_count, 1)

    def test_tampered_managed_dll_is_rejected(self):
        def damaged(*args):
            self.fake_unity(*args)
            (self.out / "player/Client_Data/Managed/Fusion.Sockets.dll").write_bytes(b"wrong")
        with patch.object(player, "execute", side_effect=damaged), self.assertRaisesRegex(ValueError, "Fusion.Sockets.dll"):
            player.build(self.unity, self.out, "Debug")

    def test_missing_reference_never_invokes_unity(self):
        (self.source / "Release/Fusion.Log.dll.release").unlink()
        with patch.object(player, "execute") as run, self.assertRaisesRegex(ValueError, "Fusion.Log.dll"):
            player.build(self.unity, self.out, "Release")
        run.assert_not_called()
        self.assertFalse(self.out.exists())


if __name__ == "__main__":
    unittest.main()
