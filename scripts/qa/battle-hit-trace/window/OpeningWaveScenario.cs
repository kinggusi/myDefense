#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyDefense.Battle;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// Only copied into --opening players. The host releases the normal continuous loop once.
// No changes to the board, cursor, timers, damage, rewards or network state by the probe.
internal sealed class OpeningWaveScenario
{
    private static string hostRoom;
    internal static bool WaitingForPair { get; private set; }
    internal static bool HoldStart(string room)
    {
        if (hostRoom == null || hostRoom != room) return false;
        WaitingForPair = true;
        return true;
    }

    private readonly string stem, room, other, mode;
    private readonly int slot;
    private readonly double deadline = Now + 510;
    private static double Now => Time.realtimeSinceStartupAsDouble;
    private readonly HashSet<ulong> seen = new();
    private readonly List<double> lifetimes = new();
    private double waveStart, first, next, clearTime, finish;
    private int wave, cleared, clicks, hits, peak, mergeSource = -1, mergeTarget, mergeGrade;
    private int lastMergeWave, merges, captured, totalDeaths;
    private bool joined, released;
    private float damage;
    internal bool Completed { get; private set; }

    internal OpeningWaveScenario(string stem, string room, string role, string mode)
    {
        this.stem = stem;
        this.room = room;
        this.mode = mode;
        slot = role == "host" ? 1 : 2;
        other = Path.Combine(Path.GetDirectoryName(stem), slot == 1 ? "client-window" : "host-window");
        if (slot == 1) hostRoom = room;
        // Only this opt-in player process. Drag uses Mouse.current even outside the EventSystem.
        InputSystem.onEvent += IgnoreManualPointer;
        Application.quitting += () => InputSystem.onEvent -= IgnoreManualPointer;
    }

    private static void IgnoreManualPointer(InputEventPtr input, InputDevice device)
    {
        if (device is UnityEngine.InputSystem.Pointer &&
            (input.IsA<StateEvent>() || input.IsA<DeltaStateEvent>()))
            input.handled = true;
    }

    private void Publish(string suffix, string text)
    {
        File.WriteAllText(stem + suffix + ".tmp", text);
        File.Move(stem + suffix + ".tmp", stem + suffix);
    }

    private bool Peer(string suffix, string expected)
    {
        if (!File.Exists(other + suffix)) return false;
        if (File.ReadAllText(other + suffix) != expected)
            throw new InvalidOperationException("Peer disagrees at " + suffix);
        return true;
    }

    private void Track(BattleMonsterNetworkState monster)
    {
        if (!monster || !monster.HasStateAuthority || !seen.Add(monster.RuntimeMonsterId)) return;
        var stat = monster.GetComponent<MonsterStat>();
        double born = Now;
        if (monster.IsBoss) Debug.Log($"[Opening] boss appeared hp={monster.MaxHp} id={monster.RuntimeMonsterId}");
        stat.DevelopmentDamageApplied += hit =>
        {
            hits++;
            damage += hit.EffectiveDamage;
            if (!hit.Killed) return;
            lifetimes.Add(Now - born);
            totalDeaths++;
            if (lifetimes.Count == 1) first = Now - waveStart;
        };
    }

    private void Join(BattleWaveStateAuthority b)
    {
        if (b.Runner.ActivePlayers.Count() != 2 || b.GetNetworkedPlayerSlot(b.Runner.LocalPlayer) != slot) return;
        if (!joined)
        {
            if (b.GetInGameGoldForPlayerSlot(slot) != 500) return;
            if (b.CurrentWave != 0 || b.GetKidnapCount(slot) != 0 ||
                Enumerable.Range(0, 24).Any(i => b.IsBoardOccupied(slot, i)))
                throw new InvalidOperationException("Expected a fresh board.");
            if (slot == 1)
            {
                if (!WaitingForPair || b.Executor == null || !b.BothEntrySnapshotsReady) return;
                b.Runner.SessionInfo.IsOpen = false;
                b.Runner.SessionInfo.IsVisible = false;
                BattleMonsterNetworkState.PresentationReady += Track;
            }
            Publish("-ready.txt", room + mode);
            joined = true;
        }
        if (!Peer("-ready.txt", room + mode)) return;
        if (slot == 1)
        {
            if (b.Runner.SessionInfo.IsOpen != false || b.Runner.SessionInfo.IsVisible != false) return;
            WaitingForPair = false;
            b.Executor.StartConfiguredWavesIfReady();
        }
        released = true;
    }

    private void Play(BattleWaveStateAuthority b)
    {
        if (mergeSource >= 0)
        {
            if (b.IsBoardOccupied(slot, mergeSource) || b.GetBoardGrade(slot, mergeTarget) != mergeGrade + 1)
            {
                if (Now > next + 3) throw new InvalidOperationException("Unconfirmed merge");
                return;
            }
            mergeSource = -1;
            merges++;
        }
        if (Now < next || clicks != b.GetKidnapCount(slot)) return;
        int target = 6 + (mode == "Growth" ? (wave - 1) * 2 : 0);
        if (clicks < target)
        {
            var button = GameObject.Find("BattleHudCanvas/BattleControls/Kidnap").GetComponent<Button>();
            if (!button.interactable) return;
            button.onClick.Invoke();
            clicks++;
            next = Now + 1;
            return;
        }
        if (mode != "Growth" || wave == 1 || lastMergeWave == wave) return;
        lastMergeWave = wave;
        for (int i = 0; i < 24; i++)
        {
            long id = b.GetBoardAlienId(slot, i);
            int grade = b.GetBoardGrade(slot, i);
            if (id <= 0 || grade > 1 || b.IsBoardInjector(slot, i)) continue;
            for (int j = i + 1; j < 24; j++)
            {
                if (id != b.GetBoardAlienId(slot, j) || grade != b.GetBoardGrade(slot, j)) continue;
                mergeSource = j;
                mergeTarget = i;
                mergeGrade = grade;
                next = Now + 1;
                b.RequestMerge(j, i);
                return;
            }
        }
    }

    private static string Board(BattleWaveStateAuthority b, int p)
    {
        var cells = Enumerable.Range(0, 24).Select(i => !b.IsBoardOccupied(p, i) ? "-" :
            b.IsBoardInjector(p, i) ? "I" + b.GetBoardMutationType(p, i) :
            b.GetBoardAlienId(p, i) + "/" + b.GetBoardGrade(p, i));
        return $"{b.GetKidnapCount(p)}:{b.GetInGameGoldForPlayerSlot(p)}:{b.GetInGameGoldSpentForPlayerSlot(p)}:{string.Join(",", cells)}";
    }

    private void Record(BattleWaveStateAuthority b)
    {
        int units = Enumerable.Range(0, 24).Count(i => b.GetBoardAlienId(slot, i) > 0);
        int count = b.GetKidnapCount(slot);
        if (mergeSource >= 0 || count != clicks || count != (mode == "Growth" ? 6 + 2 * (Math.Min(wave, 9) - 1) : 6))
            throw new InvalidOperationException("Missing command confirmation");
        string state = $"{room}|{mode}|{wave}|{Board(b, 1)}|{Board(b, 2)}";
        Publish($"-wave{wave:D2}.txt", state);
        Debug.Log($"[Opening] board w={wave} mode={mode} slot={slot} units={units} purchases={count} merges={merges} gold={b.GetInGameGoldForPlayerSlot(slot)}");
        if (slot == 1)
        {
            var ledger = b.KillAuditRecords;
            int kills = ledger.Count(k => k.SpawnWave == wave);
            if (kills == 0 || kills != lifetimes.Count || ledger.Count != totalDeaths || seen.Count != totalDeaths ||
                ledger.Select(k => k.RuntimeMonsterId).Distinct().Count() != ledger.Count ||
                ledger.Any(k => !seen.Contains(k.RuntimeMonsterId)) ||
                ledger.Count(k => k.IsBoss) != (wave == 10 ? 1 : 0))
                throw new InvalidOperationException("Spawn, damage and kill ledger disagree.");
            Debug.Log(FormattableString.Invariant($"[Opening] result w={wave} elapsed={clearTime - waveStart:F3} first={first:F3} mean={lifetimes.Average():F3} max={lifetimes.Max():F3} peak={peak} kills={kills} total={totalDeaths} hits={hits} damage={damage:F1}"));
        }
        cleared = wave;
    }

    internal void Advance(BattleWaveStateAuthority b)
    {
        if (Completed)
        {
            if (Now > finish + (slot == 1 ? 1.1 : 0.7)) Application.Quit(0);
            return;
        }
        if (Now > deadline) throw new TimeoutException("Opening timeout W" + wave);
        if (!released) { Join(b); return; }
        if (b.MatchState == MyDefense.Shared.Contracts.MatchState.FAILED)
            throw new InvalidOperationException($"Match lost W{wave} cleared={b.HighestClearedWave} bossDamage={damage}");
        if (wave != b.CurrentWave)
        {
            if (wave != cleared || b.CurrentWave != wave + 1 || b.CurrentWave > 10)
                throw new InvalidOperationException("Missed opening wave boundary.");
            wave = b.CurrentWave;
            waveStart = Now;
            first = clearTime = damage = hits = peak = 0;
            lifetimes.Clear();
            next = Now + 1;
            Debug.Log($"[Opening] start W{wave} gold={b.GetInGameGoldForPlayerSlot(slot)}");
        }
        if (wave == 0) return;
        if (cleared == wave)
        {
            if (wave != 10 || !Peer("-wave10.txt", File.ReadAllText(stem + "-wave10.txt"))) return;
            for (int i = 1; i <= 10; i++)
            {
                string suffix = $"-wave{i:D2}.txt";
                if (!Peer(suffix, File.ReadAllText(stem + suffix))) throw new InvalidOperationException("No peer checkpoint");
            }
            if (!File.Exists(stem + "-cleared.txt")) Publish("-cleared.txt", room);
            if (!Peer("-cleared.txt", room)) return;
            Debug.Log("[Opening] both peers agree through W010");
            finish = Now;
            Completed = true;
            return;
        }
        if (wave <= 9) Play(b);
        int alive = b.Player1AliveMonsterCount + b.Player2AliveMonsterCount;
        peak = Math.Max(peak, alive);
        if (captured != wave && Now - waveStart >= (wave == 10 ? 1 : 7))
        {
            captured = wave;
            if (wave == 1 || wave == 5 || wave >= 9)
                ScreenCapture.CaptureScreenshot(stem + $"-w{wave:D2}.png");
        }
        if (b.HighestClearedWave != wave || b.IsWaveRunning || b.BossTimer.IsRunning || alive != 0) return;
        if (clearTime == 0) clearTime = Now;
        if (Now - clearTime >= 0.4) Record(b);
    }
}
#endif
