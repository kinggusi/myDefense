#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Globalization;
using System.IO;
using Fusion;
using UnityEngine;
using UnityEngine.LowLevel;
using Clock = System.Diagnostics.Stopwatch;
using LogType = UnityEngine.LogType;

// Disposable W079 overlay only. One entry per observed Unity frame, recorded on the main thread.
internal static class FrameCosts
{
    internal enum Part { Simulation, Render, Despawn, Artwork, Release, Acquire, Trace, Count }
    private const int Capacity = 65536;
    private const int Width = (int)Part.Count;
    private struct Frame
    {
        internal int Number, Collections, Warnings, ShortProjectiles;
        internal long Start;
    }
    private struct Sample
    {
        internal long Ticks;
        internal int Calls;
    }

    // Client callback spans can overlap. Keep a separate start and frame total for each.
    internal enum Phase { Resimulation, Forward, PredictionReset, RemotePrefabs, Count }
    private const int PhaseWidth = (int)Phase.Count;
    private struct PhaseSample
    {
        internal long Elapsed;
        internal int Calls, Ticks;
    }
    private struct OpenPhase
    {
        internal bool Pending;
        internal int Row, Ticks;
        internal long Start;
    }

    private sealed class ClientPhases
    {
        private readonly PhaseSample[] data = new PhaseSample[Capacity * PhaseWidth];
        private readonly OpenPhase[] openings = new OpenPhase[PhaseWidth];
        private readonly int[] errors = new int[Capacity];

        internal void Before(Phase phase, int ticks)
        {
            int row = Current();
            if (row < 0) return;
            ref OpenPhase opening = ref openings[(int)phase];
            if (opening.Pending) errors[opening.Row]++;
            opening = new OpenPhase { Pending = true, Row = row, Ticks = ticks, Start = Clock.GetTimestamp() };
        }

        internal void After(Phase phase, int ticks)
        {
            long end = Clock.GetTimestamp();
            int row = Current();
            if (row < 0) return;
            ref OpenPhase opening = ref openings[(int)phase];
            if (!opening.Pending || opening.Row != row || opening.Ticks != ticks || ticks < 0 || end < opening.Start)
            {
                errors[row]++;
                opening.Pending = false;
                return;
            }
            opening.Pending = false;
            ref PhaseSample sample = ref data[row * PhaseWidth + (int)phase];
            if (ticks > int.MaxValue - sample.Ticks) { errors[row]++; return; }
            sample.Elapsed += end - opening.Start;
            sample.Calls++;
            sample.Ticks += ticks;
        }

        internal void Write(string stem, Frame[] rows, Sample[] sections, int rowCount)
        {
            foreach (var opening in openings)
                if (opening.Pending) errors[opening.Row]++;

            using var file = new StreamWriter(stem + "-phases.csv");
            file.WriteLine("frame,ResimulationMs,ResimulationCalls,ResimulationTicks,ForwardMs,ForwardCalls,ForwardTicks,PredictionResetMs,PredictionResetCalls,RemotePrefabsMs,RemotePrefabsCalls,phaseErrors");
            int errorCount = 0;
            int[] calls = new int[PhaseWidth];
            for (int row = 0; row < rowCount; row++)
            {
                file.Write(rows[row].Number.ToString(CultureInfo.InvariantCulture));
                bool noUpdate = sections[row * Width + (int)Part.Simulation].Calls == 0;
                for (int i = 0; i < PhaseWidth; i++)
                {
                    var item = data[row * PhaseWidth + i];
                    if (noUpdate && item.Calls != 0) errors[row]++;
                    calls[i] += item.Calls;
                    file.Write(FormattableString.Invariant($",{item.Elapsed * 1000d / Clock.Frequency:F4},{item.Calls}"));
                    if (i == (int)Phase.Resimulation || i == (int)Phase.Forward)
                        file.Write(FormattableString.Invariant($",{item.Ticks}"));
                }
                file.WriteLine(FormattableString.Invariant($",{errors[row]}"));
                errorCount += errors[row];
            }
            for (int i = 0; i < PhaseWidth; i++)
                if (calls[i] == 0) Debug.LogWarning($"[FrameCosts] No Client {(Phase)i} callbacks were observed.");
            if (errorCount != 0 || calls[(int)Phase.Forward] == 0)
                throw new InvalidOperationException($"Invalid Client phases: {errorCount} errors, {calls[(int)Phase.Forward]} forward batches.");
        }
    }

    private static ClientPhases phases;
    internal static void BeforePhase(Phase phase, int ticks = 0) => phases?.Before(phase, ticks);
    internal static void AfterPhase(Phase phase, int ticks = 0) => phases?.After(phase, ticks);

    private static Frame[] frames;
    private static Sample[] samples;
    private static int count;
    private static bool active, overflow;

    private static int Current()
    {
        int frame = Time.frameCount;
        if (count > 0 && frames[count - 1].Number == frame) return count - 1;
        if (count == Capacity) { overflow = true; return -1; }
        frames[count] = new Frame { Number = frame, Start = Clock.GetTimestamp(), Collections = GC.CollectionCount(0) };
        return count++;
    }

    internal readonly struct Scope : IDisposable
    {
        private readonly int index;
        private readonly long start;
        internal Scope(Part part)
        {
            int row = active ? Current() : -1;
            index = row < 0 ? -1 : row * Width + (int)part;
            start = index < 0 ? 0 : Clock.GetTimestamp();
        }

        public void Dispose()
        {
            if (index < 0 || !active) return;
            samples[index].Ticks += Clock.GetTimestamp() - start;
            samples[index].Calls++;
        }
    }

    private sealed class Hook
    {
        internal PlayerLoopSystem.UpdateFunction Original;
        internal Part Section;
        internal void Invoke()
        {
            using var scope = new Scope(Section);
            Original();
        }
    }

    // Walk the *current* loop on removal. Never restore a stale copy of other systems.
    private static void Visit(ref PlayerLoopSystem node, bool install, ref int simulation, ref int render)
    {
        var type = node.type;
        if (type != null && type.Namespace == "Fusion" && node.updateDelegate != null &&
            (type.Name == "NetworkRunnerUpdate" || type.Name == "NetworkRunnerRender"))
        {
            bool update = type.Name == "NetworkRunnerUpdate";
            if (install)
            {
                var hook = new Hook { Original = node.updateDelegate, Section = update ? Part.Simulation : Part.Render };
                node.updateDelegate = hook.Invoke;
                if (update) simulation++; else render++;
            }
            else
            {
                PlayerLoopSystem.UpdateFunction restored = null;
                foreach (PlayerLoopSystem.UpdateFunction callback in node.updateDelegate.GetInvocationList())
                {
                    if (callback.Target is Hook hook)
                    {
                        restored += hook.Original;
                        if (update) simulation++; else render++;
                    }
                    else restored += callback;
                }
                node.updateDelegate = restored;
            }
        }
        if (node.subSystemList != null)
            for (int i = 0; i < node.subSystemList.Length; ++i)
                Visit(ref node.subSystemList[i], install, ref simulation, ref render);
    }

    internal static void Begin(bool measureClient)
    {
        if (active) throw new InvalidOperationException("Frame cost recorder is already running.");
        var loop = PlayerLoop.GetCurrentPlayerLoop();
        int simulation = 0, render = 0;
        Visit(ref loop, true, ref simulation, ref render);
        if (simulation != 1 || render != 1)
            throw new InvalidOperationException($"Expected one Fusion Update and Render, got {simulation} and {render}.");
        frames = new Frame[Capacity];
        samples = new Sample[Capacity * Width];
        phases = measureClient ? new ClientPhases() : null;
        count = 0;
        overflow = false;
        active = true;
        Application.logMessageReceived += OnLog;
        Application.quitting += Cancel;
        PlayerLoop.SetPlayerLoop(loop);
    }

    private static void OnLog(string message, string stack, LogType type)
    {
        if (!active || type != LogType.Warning) return;
        int row = Current();
        if (row < 0) return;
        frames[row].Warnings++;
        if (message.Contains("spawned and despawned in the same tick")) frames[row].ShortProjectiles++;
    }

    internal static void Cancel()
    {
        if (!active) return;
        active = false;
        Application.logMessageReceived -= OnLog;
        Application.quitting -= Cancel;
        frames = null;
        samples = null;
        phases = null;
        var loop = PlayerLoop.GetCurrentPlayerLoop();
        int simulation = 0, render = 0;
        Visit(ref loop, false, ref simulation, ref render);
        if (simulation + render > 0) PlayerLoop.SetPlayerLoop(loop);
    }

    internal static void Finish(string stem)
    {
        var rows = frames;
        var sections = samples;
        var client = phases;
        Cancel();
        if (rows == null || count == 0 || overflow)
            throw new InvalidOperationException("Frame costs missing or capacity exceeded.");
        using var file = new StreamWriter(stem + "-costs.csv");
        file.Write("frame,startMs,gc,warnings,shortProjectiles");
        for (int i = 0; i < Width; i++) file.Write($",{(Part)i}Ms,{(Part)i}Calls");
        file.WriteLine();
        for (int row = 0; row < count; row++)
        {
            var frame = rows[row];
            file.Write(string.Format(CultureInfo.InvariantCulture, "{0},{1:F3},{2},{3},{4}",
                frame.Number, frame.Start * 1000d / Clock.Frequency, frame.Collections, frame.Warnings, frame.ShortProjectiles));
            for (int i = 0; i < Width; i++)
            {
                var item = sections[row * Width + i];
                file.Write(FormattableString.Invariant($",{item.Ticks * 1000d / Clock.Frequency:F4},{item.Calls}"));
            }
            file.WriteLine();
        }
        client?.Write(stem, rows, sections, count);
    }
}

public sealed class MeasuredBattleProvider : NetworkObjectProviderDefault
{
    public override void ReleaseInstance(NetworkRunner runner, in NetworkObjectReleaseContext context)
    {
        using (new FrameCosts.Scope(FrameCosts.Part.Release)) base.ReleaseInstance(runner, context);
    }

    public override NetworkObjectAcquireResult AcquirePrefabInstance(NetworkRunner runner, in NetworkPrefabAcquireContext context, out NetworkObject instance)
    {
        using (new FrameCosts.Scope(FrameCosts.Part.Acquire)) return base.AcquirePrefabInstance(runner, context, out instance);
    }
}
#endif
