#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.Globalization;
using System.IO;
using System.Text;
using MyDefense.Battle;
using MyDefense.Battle.Runtime;
using UnityEngine;
using UnityEngine.Rendering;
using Clock = System.Diagnostics.Stopwatch;

// Copied only into a disposable graphical player. Observe the real battle without driving it.
public sealed class BattleWindowProbe : MonoBehaviour
{
    private readonly StringBuilder pending = new(32768);
    private BattleWaveStateAuthority battle;
    private StreamWriter csv;
    private string session, role, stem;
    private double nextSearch, nextBoard, nextFlush;
    private int units1, units2, frames;
    private bool bound;
    private bool recordTiming;
    private BattleWindowTiming timing;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void StartProbe()
    {
        var args = Environment.GetCommandLineArgs();
        if (Array.IndexOf(args, "-qaBattleWindowProbe") < 0) return;
        string Value(string key) => Array.Find(args, a => a.StartsWith(key, StringComparison.Ordinal))?.Substring(key.Length);
        string room = Value("-fusionSession=");
        string peer = Value("-fusionRole=");
        int index = Array.IndexOf(args, "-logFile");
        string log = index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        if (Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null ||
            Environment.GetEnvironmentVariable("MYDEFENSE_QA_MUTE") != "1" ||
            Value("-env=") != "local" || Value("-apiBaseUrl=") != "http://127.0.0.1:18163/api" ||
            (peer != "host" && peer != "client") || string.IsNullOrEmpty(log) ||
            !Path.IsPathFullyQualified(log) || Path.GetFileName(log) != peer + ".log" ||
            BattleP1ValidationSessionProfile.Parse(room, out _, out _) != BattleP1ValidationParseState.Valid)
        {
            Debug.LogError("[WindowProbe] Expected a muted, graphical, local P1VAL pair.");
            return;
        }

        var probe = new GameObject(nameof(BattleWindowProbe)).AddComponent<BattleWindowProbe>();
        DontDestroyOnLoad(probe.gameObject);
        probe.session = room;
        probe.role = peer;
        probe.stem = Path.Combine(Path.GetDirectoryName(log), peer + "-window");
#if QA_OPENING_RUN
        string mode = Value("-qaOpeningRun=");
        if (!room.StartsWith("P1VAL-NEPTUNE-W001-", StringComparison.Ordinal) || (mode != "Normal" && mode != "Growth"))
        {
            Debug.LogError("[WindowProbe] Expected NEPTUNE W001 and an explicit opening strategy.");
            Application.Quit(7);
            return;
        }
        probe.scenario = new OpeningWaveScenario(probe.stem, room, peer, mode);
#else
        if (Array.IndexOf(args, "-qaWindowRun") >= 0 && room.StartsWith("P1VAL-NEPTUNE-W079-", StringComparison.Ordinal))
            probe.scenario = new W079WindowScenario(probe.stem, room, peer, Array.IndexOf(args, "-qaWindowCapture") >= 0);
#endif
        try
        {
            probe.recordTiming = Array.IndexOf(args, "-qaWindowTiming") >= 0;
            if (probe.recordTiming && (probe.scenario == null || Array.IndexOf(args, "-qaWindowCapture") >= 0))
                throw new InvalidOperationException("Timing requires an automatic W079 without screenshots.");
            if (File.Exists(probe.stem + "-done.txt")) throw new IOException("Existing window receipt.");
            probe.csv = new StreamWriter(new FileStream(probe.stem + ".csv", FileMode.CreateNew,
                FileAccess.Write, FileShare.Read), new UTF8Encoding(false));
            probe.csv.WriteLine("frame,startMs,tick,wave,state,alive1,alive2,units1,units2,focused,width,height,muted,rendered");
            probe.csv.Flush();
        }
        catch (Exception error) { probe.Fail(error); }
    }

#if QA_OPENING_RUN
    private OpeningWaveScenario scenario;
#else
    private W079WindowScenario scenario;
#endif

    private void LateUpdate()
    {
        double now = Clock.GetTimestamp() * 1000d / Clock.Frequency;
        try
        {
            if (!battle && !bound && now >= nextSearch)
            {
                nextSearch = now + 500;
                battle = FindFirstObjectByType<BattleWaveStateAuthority>();
            }
            if (!battle || !battle.IsSpawnedForAccess || !battle.Runner || !battle.Runner.IsRunning)
            {
                if (bound)
                {
                    if (scenario != null && !scenario.Completed) throw new InvalidOperationException("Scenario lost the Runner.");
                    if (scenario != null) Application.Quit(0);
                    Flush();
                    enabled = false; // Do not splice a second Runner into the same frame sequence.
                    Debug.Log($"[WindowProbe] Detached {role} {session} after {frames} frames.");
                }
                return;
            }
            if (!bound)
            {
                if (!battle.Runner.SessionInfo.IsValid) return;
                if (battle.Runner.SessionInfo.Name != session || battle.HasStateAuthority != (role == "host"))
                    throw new InvalidOperationException("Wrong room or authority for window capture.");
                bound = true;
                if (recordTiming)
                {
                    timing = new BattleWindowTiming();
                    now = Clock.GetTimestamp() * 1000d / Clock.Frequency;
                }
                Debug.Log($"[WindowProbe] Bound {role} {session} {SystemInfo.graphicsDeviceType} {SystemInfo.graphicsDeviceName}");
            }
            timing?.Sample(Time.frameCount);
            if (now >= nextBoard)
            {
                nextBoard = now + 250;
                units1 = units2 = 0;
                for (int i = 0; i < 24; ++i)
                {
                    if (battle.GetBoardAlienId(1, i) > 0) units1++;
                    if (battle.GetBoardAlienId(2, i) > 0) units2++;
                }
            }
            pending.Append(Time.frameCount).Append(',').Append(now.ToString("F4", CultureInfo.InvariantCulture))
                .Append(',').Append(battle.Runner.Tick.Raw).Append(',').Append(battle.CurrentWave)
                .Append(',').Append(battle.MatchStateValue).Append(',').Append(battle.Player1AliveMonsterCount)
                .Append(',').Append(battle.Player2AliveMonsterCount).Append(',').Append(units1).Append(',').Append(units2)
                .Append(',').Append(Application.isFocused ? 1 : 0).Append(',').Append(Screen.width).Append(',').Append(Screen.height)
                .Append(',').Append(AudioListener.volume == 0f ? 1 : 0).Append(',').Append(Time.renderedFrameCount).AppendLine();
            frames++;
            if (now >= nextFlush || pending.Length >= 32000)
            {
                Flush();
                nextFlush = now + 1000;
            }
            scenario?.Advance(battle);
        }
        catch (Exception error) { Fail(error); }
    }

    private void Flush()
    {
        csv.Write(pending.ToString());
        csv.Flush();
        pending.Clear();
    }

    private void Fail(Exception error)
    {
        enabled = false;
        Debug.LogException(error);
        var output = csv;
        csv = null;
        timing?.Dispose();
        output?.Dispose();
        if (scenario != null) Application.Quit(7);
    }

    private void OnApplicationQuit()
    {
        if (csv == null) return;
        Flush();
        csv.Dispose();
        csv = null;
        timing?.Save(stem);
        Debug.Log($"[WindowProbe] Closed {role} {session} after {frames} frames.");
        if (frames > 0)
            File.WriteAllText(stem + "-done.txt", $"session={session}\nrole={role}\nframes={frames}\nrenderer={SystemInfo.graphicsDeviceType}\n");
    }
}
#endif
