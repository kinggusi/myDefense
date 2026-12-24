"""Build a Battle-only Windows Development player with verified Fusion DLLs in a new QA copy."""
import argparse
import hashlib
import os
from pathlib import Path
import shutil
import stat
import subprocess

import prepare_fixture


ROOT = Path(__file__).resolve().parents[3]
ASSEMBLIES = Path("Assets/Photon/Fusion/Assemblies")
DLLS = tuple(f"Fusion.{name}.dll" for name in ("Runtime", "Realtime", "Log", "Common", "Sockets"))
SWITCH = "Fusion.Editor.ChangeDllManager.ChangeDllModeToShared"
BUILD = "MyDefense.Battle.Editor.BattleArtAssetGenerator.BuildBattleClientFromCommandLine"
CACHES = {"library", "temp", "obj", "logs", ".git", ".vs", "__pycache__", "usersettings"}


def hidden():
    if os.name != "nt":
        return {}
    startup = subprocess.STARTUPINFO()
    startup.dwFlags |= subprocess.STARTF_USESHOWWINDOW
    startup.wShowWindow = subprocess.SW_HIDE
    return {"startupinfo": startup, "creationflags": subprocess.CREATE_NO_WINDOW}


def qa_root():
    result = subprocess.run(
        ["git", "--no-optional-locks", "rev-parse", "--path-format=absolute", "--git-common-dir"],
        cwd=ROOT, capture_output=True, text=True, check=True, **hidden())
    common = Path(result.stdout.strip())
    if not common.is_absolute():
        raise ValueError("Could not determine the shared Git directory.")
    return common.parent / "_localbuild/P2Validation"


def reject_link(path):
    try:
        info = path.lstat()
    except FileNotFoundError:
        return
    if stat.S_ISLNK(info.st_mode) or getattr(info, "st_file_attributes", 0) & stat.FILE_ATTRIBUTE_REPARSE_POINT:
        raise ValueError(f"Links and reparse points are not permitted: {path}")


def check_path(path):
    if not path.is_absolute() or ".." in path.parts:
        raise ValueError(f"Expected an absolute path without traversal: {path}")
    for entry in (*reversed(path.parents), path):
        reject_link(entry)


def validate_output(output):
    base = qa_root()
    check_path(output)
    check_path(base)
    if output.exists() or not output.is_relative_to(base) or output == base:
        raise ValueError(f"Choose a new directory under {base}")
    parts = output.relative_to(base).parts
    if any(p.casefold() in {"battlepairruntime", ".git"} or p.rstrip(". ") != p or ":" in p for p in parts):
        raise ValueError("Reserved output path.")
    resolved = output.resolve()
    if resolved != output or (ROOT.is_relative_to(base) and resolved.is_relative_to(ROOT)):
        raise ValueError("Aliases and checkout paths are not build destinations.")
    for parent in output.parents:
        if (parent / ".git").exists():
            raise ValueError("Output cannot be inside a checkout under the QA directory.")
        if parent == base:
            break


def ignore_cache(folder, names):
    skipped = set()
    for name in names:
        item = Path(folder) / name
        reject_link(item)
        if name.casefold() in CACHES and item.is_dir():
            skipped.add(name)
    return skipped


def prepare_opening(folder):
    # The probe and its two entry gates exist only in the disposable Development copy.
    # Keep profile validation, roster, Settlement suppression and the canonical wave loop intact.
    executor = folder / "Wave/BattleWaveExecutor.cs"
    source = executor.read_bytes()
    for site, gate in (
        (b"_p1ValidationLookupCursor = previousEnabledRound;",
         b"if (global::OpeningWaveScenario.HoldStart(profile.SessionName)) { reason = string.Empty; return true; }"),
        (b"private void StartConfiguredWaves()",
         b"if (global::OpeningWaveScenario.WaitingForPair) return;"),
    ):
        if source.count(site) != 1:
            raise ValueError("Review opening entry against BattleWaveExecutor")
        start = source.index(site)
        if site.startswith(b"private"):
            start = source.index(b"{", start) + 1
        source = (source[:start] + b"\n#if DEVELOPMENT_BUILD && !UNITY_EDITOR\n            " + gate
                  + b"\n#endif\n            " + source[start:])
    executor.write_bytes(source)


def copy_project(output, trace, window_probe=False, opening=False):
    client = output / "project/Client"
    for subtree in ("Client/Assets", "Client/Packages", "Client/ProjectSettings", "contracts"):
        source = ROOT / subtree
        check_path(source)
        shutil.copytree(source, output / "project" / subtree, ignore=ignore_cache,
                        copy_function=shutil.copyfile)
    if trace:
        overlay = output / "overlay"
        prepare_fixture.prepare(client, overlay)
        shutil.copytree(overlay, client, dirs_exist_ok=True, ignore=ignore_cache, copy_function=shutil.copyfile)
    if opening:
        tools = Path(__file__).resolve().parent
        folder = client / "Assets/Scripts/Battle"
        prepare_opening(folder)
        for source in (tools / "window/BattleWindowProbe.cs", tools / "window/OpeningWaveScenario.cs",
                       tools / "window/BattleWindowTiming.cs", tools / "fixture/QaStartupMute.cs"):
            check_path(source)
            with (folder / source.name).open("xb") as target:
                if source.name == "BattleWindowProbe.cs":
                    target.write(b"#define QA_OPENING_RUN\n")
                target.write(source.read_bytes())
    if window_probe:
        tools = Path(__file__).resolve().parent
        folder = client / "Assets/Scripts/Battle"
        folder.mkdir(parents=True, exist_ok=True)
        lifecycle = folder / "Runtime/BattleRunnerLifecycle.cs"
        original = lifecycle.read_bytes()
        site = b"_runnerObject.AddComponent<NetworkObjectProviderDefault>()"
        if original.count(site) != 1:
            raise ValueError("Review the graphical QA provider against BattleRunnerLifecycle")
        replacement = (b'(System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-qaWindowTiming") >= 0 '
                       b'? _runnerObject.AddComponent<global::WindowMonsterProvider>() : ' + site + b')')
        lifecycle.write_bytes(original.replace(site, replacement))
        for source in (tools / "window/BattleWindowProbe.cs", tools / "window/W079WindowScenario.cs",
                       tools / "window/BattleWindowTiming.cs", tools / "window/WindowMonsterProvider.cs",
                       tools / "fixture/QaStartupMute.cs"):
            check_path(source)
            with (folder / source.name).open("xb") as target:
                target.write(source.read_bytes())
    return client


def digest(path):
    check_path(path)
    if not path.is_file() or not path.stat().st_size:
        raise ValueError(f"Required DLL missing or empty: {path}")
    return hashlib.sha256(path.read_bytes()).hexdigest()


def verify(folder, expected):
    wrong = [name for name, value in expected.items() if digest(folder / name) != value]
    if wrong:
        raise ValueError(f"Fusion DLL mismatch under {folder}: {', '.join(wrong)}")


def execute(unity, client, method, log, *args):
    subprocess.run([str(unity), "-batchmode", "-nographics", "-quit", "-job-worker-count", "3",
                    "-projectPath", str(client), "-executeMethod", method, *args, "-logFile", str(log)],
                   cwd=client, check=True, **hidden())


def expected_hashes(mode):
    if mode not in ("Debug", "Release"):
        raise ValueError("Specify Debug or Release.")
    reference = ROOT / "Client" / ASSEMBLIES / mode
    return {dll: digest(reference / (dll + "." + mode.lower())) for dll in DLLS}


def build(unity, output, mode, trace=False, window_probe=False, opening=False):
    if sum((trace, window_probe, opening)) > 1:
        raise ValueError("Choose one of the window, opening and headless probes.")
    check_path(unity)
    if unity.name.lower() != "unity.exe" or not unity.is_file():
        raise ValueError("Specify an absolute path to the Unity editor executable.")
    validate_output(output)
    expected = expected_hashes(mode)
    output.mkdir(parents=True, exist_ok=False)
    client = copy_project(output, trace, window_probe, opening)
    active = client / ASSEMBLIES
    if any(digest(active / dll) != expected[dll] for dll in DLLS):
        execute(unity, client, SWITCH + mode, output / "switch.log")
    verify(active, expected)
    player = output / "player/Client.exe"
    player.parent.mkdir()
    execute(unity, client, BUILD, output / "build.log", "-battleArtBuildOutput", str(player))
    check_path(player)
    if not player.is_file() or not player.stat().st_size:
        raise ValueError("Unity did not produce a Windows player.")
    verify(active, expected)
    verify(player.parent / "Client_Data/Managed", expected)
    return player


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--unity", required=True, type=Path)
    parser.add_argument("--output", required=True, type=Path)
    parser.add_argument("--mode", required=True, choices=("Debug", "Release"))
    overlay = parser.add_mutually_exclusive_group()
    overlay.add_argument("--trace", action="store_true")
    overlay.add_argument("--window-probe", action="store_true", help="Record real graphical frames with player audio muted")
    overlay.add_argument("--opening", action="store_true", help="Isolated NEPTUNE W001 to W010 graphical validation")
    print("Verified Battle player:", build(**vars(parser.parse_args())))
