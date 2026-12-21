#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using MyDefense.Battle;
using UnityEngine;

// Optional paired graphical smoke test. No pressure spawns, combat hooks or changes to the game clock.
internal sealed class W079WindowScenario
{
    private enum Step { Join, Place, Boards, Start, Play, Finish, Exit }
    private readonly string stem, session, other;
    private readonly int slot;
    private readonly bool capture;
    private Step step;
    private int requested, pictures;
    private double started, finished;
    internal bool Completed => step == Step.Finish || step == Step.Exit;

    internal W079WindowScenario(string stem, string session, string peer, bool capture)
    {
        this.stem = stem;
        this.session = session;
        this.capture = capture;
        slot = peer == "host" ? 1 : 2;
        other = Path.Combine(Path.GetDirectoryName(stem), slot == 1 ? "client-window" : "host-window");
    }

    private bool OtherReady(string mark)
    {
        string path = other + mark;
        return File.Exists(path) && File.ReadAllText(path) == session;
    }

    private void Publish(string mark)
    {
        // Readers must not see the file until the writer has closed it.
        string path = stem + mark;
        File.WriteAllText(path + ".partial", session);
        File.Move(path + ".partial", path);
    }

    private static bool Full(BattleWaveStateAuthority battle, int owner)
    {
        for (int i = 0; i < 24; i++)
            if (battle.GetBoardAlienId(owner, i) != 29 + i % 4) return false;
        return true;
    }

    internal void Advance(BattleWaveStateAuthority battle)
    {
        double now = Time.realtimeSinceStartupAsDouble;
        switch (step)
        {
            case Step.Join:
                if (battle.Runner.ActivePlayers.Count() != 2 ||
                    battle.GetNetworkedPlayerSlot(battle.Runner.LocalPlayer) != slot ||
                    battle.GetInGameGoldForPlayerSlot(2) <= 0) return;
                if (battle.CurrentWave != 0 || battle.GetBoardAlienId(slot, 0) != 0)
                    throw new InvalidOperationException("Expected a fresh unstarted P1VAL room.");
                if (slot == 1)
                {
                    battle.Runner.SessionInfo.IsOpen = false;
                    battle.Runner.SessionInfo.IsVisible = false;
                }
                step = Step.Place;
                break;
            case Step.Place:
                if (requested > 0 && battle.GetBoardAlienId(slot, requested - 1) != 29 + (requested - 1) % 4) return;
                if (requested < 24)
                {
                    battle.RequestDevelopmentMythicFixture(29 + requested % 4, "NONE");
                    requested++;
                }
                else step = Step.Boards;
                break;
            case Step.Boards:
                if (!Full(battle, 1) || !Full(battle, 2)) return;
                Publish("-ready.txt");
                step = Step.Start;
                break;
            case Step.Start:
                if (!OtherReady("-ready.txt")) return;
                if (slot == 1)
                {
                    if (battle.Executor == null || !battle.Executor.IsP1ValidationArmed) return;
                    if (!battle.TryStartNextWave()) throw new InvalidOperationException("Host rejected W079.");
                }
                step = Step.Play;
                break;
            case Step.Play:
                if (started == 0)
                {
                    if (battle.CurrentWave != 79 || battle.Player1AliveMonsterCount + battle.Player2AliveMonsterCount == 0) return;
                    started = now;
                }
                if (capture && pictures < 2 && now - started >= (pictures == 0 ? 7 : 21))
                {
                    pictures++;
                    ScreenCapture.CaptureScreenshot(stem + "-" + pictures + ".png");
                    Debug.Log($"[WindowScenario] Picture {pictures} requested at frame {Time.frameCount}.");
                }
                if (battle.HighestClearedWave != 79 || battle.IsWaveRunning ||
                    battle.Player1AliveMonsterCount + battle.Player2AliveMonsterCount != 0) return;
                Publish("-cleared.txt");
                step = Step.Finish;
                break;
            case Step.Finish:
                if (!OtherReady("-cleared.txt")) return;
                finished = now;
                step = Step.Exit;
                break;
            case Step.Exit:
                if (now - finished >= (slot == 1 ? 4 : 3)) Application.Quit(0);
                break;
        }
    }
}
#endif
