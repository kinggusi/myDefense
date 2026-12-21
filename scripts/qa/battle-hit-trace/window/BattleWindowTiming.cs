#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine.LowLevel;
using Clock = System.Diagnostics.Stopwatch;

// Only installed in the disposable Windows graphical pair after verifying the W079 session.
// One row covers the PREVIOUS LateUpdate to this one. Do not key individual samples by
// Time.frameCount: WaitForLastPresentationAndUpdateTime can cross the Unity frame boundary.
internal sealed class BattleWindowTiming : IDisposable
{
    private const int Capacity = 65536;
    private static readonly string[] Stages =
    {
        "WaitForLastPresentationAndUpdateTime", "FinishFrameRendering", "PresentAfterDraw",
        "NetworkRunnerUpdate", "NetworkRunnerRender", "ScriptRunBehaviourUpdate", "UpdateAllRenderers"
    };

    [DllImport("kernel32.dll")] private static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32.dll")] private static extern IntPtr GetCurrentThread();
    [DllImport("kernel32.dll")] private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [DllImport("kernel32.dll")] private static extern bool GetProcessTimes(IntPtr process, out long created,
        out long exited, out long kernel, out long user);
    [DllImport("kernel32.dll")] private static extern bool GetThreadTimes(IntPtr thread, out long created,
        out long exited, out long kernel, out long user);

    private struct Row
    {
        internal int Frame, Collections, Mask;
        internal long Idle, Kernel, User, Process, Main, WaitCpu;
    }

    private readonly Row[] rows = new Row[Capacity];
    private readonly long[] ticks = new long[Capacity * Stages.Length];
    private readonly IntPtr process = GetCurrentProcess(), thread = GetCurrentThread();
    private int count, installed;
    private bool active;
    private bool cpuError;
    private readonly List<(int Row, long Start, long End)> returns = new(256);
    internal static BattleWindowTiming Active { get; private set; }

    internal void Returned(long start, long end) => returns.Add((count, start, end));

    private long ThreadCpu()
    {
        if (!GetThreadTimes(thread, out _, out _, out long kernel, out long user)) cpuError = true;
        return kernel + user;
    }

    internal BattleWindowTiming()
    {
        var loop = PlayerLoop.GetCurrentPlayerLoop();
        Edit(ref loop, true);
        if (installed != (1 << Stages.Length) - 1)
            throw new InvalidOperationException($"Incomplete window timing stages (mask {installed}).");
        PlayerLoop.SetPlayerLoop(loop);
        active = true;
        Active = this;
    }

    // Keep Unity native function pointers, Fusion delegates and the ordering of all systems intact.
    // Only bracket disjoint leaf nodes. Never restore a stale snapshot of the player's loop.
    private void Edit(ref PlayerLoopSystem parent, bool add)
    {
        if (parent.subSystemList == null) return;
        var children = new List<PlayerLoopSystem>(parent.subSystemList.Length + 4);
        foreach (var child in parent.subSystemList)
        {
            if (child.type == typeof(BattleWindowTiming))
            {
                if (add) throw new InvalidOperationException("Window timing already installed.");
                continue;
            }
            var node = child;
            int index = add && node.type != null ? Array.IndexOf(Stages, node.type.Name) : -1;
            if (index < 0 || node.type.Namespace != (index == 3 || index == 4 ? "Fusion" : "UnityEngine.PlayerLoop"))
            {
                Edit(ref node, add);
                children.Add(node);
                continue;
            }
            if ((installed & (1 << index)) != 0 || node.subSystemList?.Length > 0)
                throw new InvalidOperationException("Ambiguous timing stage " + node.type.FullName);
            installed |= 1 << index;
            long start = 0, waitCpu = 0;
            children.Add(new PlayerLoopSystem { type = typeof(BattleWindowTiming),
                updateDelegate = () =>
                {
                    if (index == 0) waitCpu = ThreadCpu();
                    start = Clock.GetTimestamp();
                } });
            children.Add(node);
            children.Add(new PlayerLoopSystem { type = typeof(BattleWindowTiming),
                updateDelegate = () =>
                {
                    long end = Clock.GetTimestamp();
                    if (!active || count >= Capacity || start == 0) return;
                    if (index == 0) rows[count].WaitCpu += ThreadCpu() - waitCpu;
                    ticks[count * Stages.Length + index] += end - start;
                    rows[count].Mask |= 1 << index;
                    start = 0;
                } });
        }
        parent.subSystemList = children.ToArray();
    }

    internal void Sample(int frame)
    {
        if (cpuError) throw new InvalidOperationException("Windows wait CPU counter unavailable.");
        if (count == Capacity) throw new InvalidOperationException("Window timing recorder full.");
        ref var row = ref rows[count++];
        row.Frame = frame;
        row.Collections = GC.CollectionCount(0);
        if (!GetSystemTimes(out row.Idle, out row.Kernel, out row.User) ||
            !GetProcessTimes(process, out _, out _, out long pk, out long pu) ||
            !GetThreadTimes(thread, out _, out _, out long tk, out long tu))
            throw new InvalidOperationException("Windows CPU counters unavailable.");
        row.Process = pk + pu;
        row.Main = tk + tu;
    }

    internal void Save(string stem)
    {
        Dispose();
        using var writer = new StreamWriter(new FileStream(stem + "-timing.csv",
            FileMode.CreateNew, FileAccess.Write, FileShare.Read), new UTF8Encoding(false));
        writer.WriteLine("frame,systemIdle,systemKernel,systemUser,processCpu,mainCpu,gc,waitMs,finishMs,presentMs,fusionUpdateMs,fusionRenderMs,scriptsMs,renderersMs,mask,waitCpu,monsterReturns");
        int next = 0;
        for (int i = 0; i < count; ++i)
        {
            ref var r = ref rows[i];
            writer.Write($"{r.Frame},{r.Idle},{r.Kernel},{r.User},{r.Process},{r.Main},{r.Collections}");
            for (int j = 0; j < Stages.Length; ++j)
            {
                double ms = ticks[i * Stages.Length + j] * 1000d / Clock.Frequency;
                writer.Write(",");
                writer.Write(ms.ToString("F4", CultureInfo.InvariantCulture));
            }
            writer.Write($",{r.Mask},{r.WaitCpu},");
            // Absolute Stopwatch timestamps in ms, in the same epoch as the paired -window.csv.
            while (next < returns.Count && returns[next].Row == i)
            {
                var span = returns[next++];
                writer.Write(FormattableString.Invariant($"{span.Start * 1000d / Clock.Frequency:F4}/{span.End * 1000d / Clock.Frequency:F4}"));
                if (next < returns.Count && returns[next].Row == i) writer.Write('|');
            }
            writer.WriteLine();
        }
    }

    public void Dispose()
    {
        if (!active) return;
        active = false;
        Active = null;
        var loop = PlayerLoop.GetCurrentPlayerLoop();
        Edit(ref loop, false);
        PlayerLoop.SetPlayerLoop(loop);
    }
}
#endif
