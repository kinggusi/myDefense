using System;
using System.IO;
using System.Globalization;
using UnityEngine;
using Fusion;

public static class PressureTrace
{
    static StreamWriter writer;
    static BufferedPressureTrace memory;
    static string outputStem;
    public static bool CompleteMemoryTrace()
    {
        if(memory==null) return true;
        try { return memory.Complete(); }
        catch(System.IO.IOException error){ Debug.LogException(error); return false; }
        catch(UnauthorizedAccessException error){ Debug.LogException(error); return false; }
    }
    static void OnQuit() { if(memory==null)Flush();else CompleteMemoryTrace(); }
    static string session;
    public static bool HoldFire;
    public static string Phase = "startup";
    static int pending;
    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    static extern bool QueryPerformanceCounter(out long value);
    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    static extern bool QueryPerformanceFrequency(out long value);
    public static void Open(string stem,string room)
    {
        if(writer!=null)return;
        var args=Environment.GetCommandLineArgs();
        bool useMemory=Array.IndexOf(args,"-qaPressureTraceMemory")>=0;
        if(useMemory && (!Application.isBatchMode || Environment.GetEnvironmentVariable("MYDEFENSE_QA_MUTE")!="1" ||
            Array.IndexOf(args,"-pressureTrace8")<0 || Array.IndexOf(args,"-env=local")<0 ||
            Array.IndexOf(args,"-apiBaseUrl=http://127.0.0.1:18168/api")<0))
            throw new InvalidOperationException("Buffered tracing requires the muted, headless local QA fixture.");
        if(memory!=null && memory.IsActive){
            if(outputStem==stem && session==room)return;
            throw new InvalidOperationException("Finish the active trace before changing the output or room.");
        }
        if(useMemory){
            memory=new BufferedPressureTrace();
            memory.Begin(stem,65536);
        } else { memory=null; }
        outputStem=stem; session=room; HoldFire=true;
        if(Array.IndexOf(args,"-fusionRole=client")>=0 && Array.IndexOf(args,"-qaPressureClientFps=15")>=0)
        {
            QualitySettings.vSyncCount=0;
            Application.targetFrameRate=15;
        }
        File.WriteAllText(stem+"-projection.txt",FormattableString.Invariant($"headless={Application.isBatchMode}\nscreenWidth={Screen.width}\nscreenHeight={Screen.height}\ntargetFps={Application.targetFrameRate}\nvSyncCount={QualitySettings.vSyncCount}\nclientLowFps={Array.IndexOf(args,"-qaPressureClientFps=15")>=0}\n"));
        if(!useMemory)writer=new StreamWriter(stem+"-events.csv");
        QueryPerformanceFrequency(out long frequency);
        QueryPerformanceCounter(out long qpc);
        var utc=DateTime.UtcNow.Ticks;
        File.AppendAllText(stem+"-projection.txt",$"qpcStart={qpc}\nutcTicksAtStart={utc}\nqpcFrequency={frequency}\nqpcHighResolution=True\nqpcNative=True\n");
        if(!useMemory)writer.WriteLine(BufferedPressureTrace.Header);
        Application.quitting-=OnQuit;
        Application.quitting+=OnQuit;
    }
    public static void Log(string stage,NetworkRunner runner,ulong shot=0,long actor=0,uint net=0,ulong runtime=0,long species=0,string details="",Vector3 pos=default,string room=null)
    {
        if(writer==null && (memory==null || !memory.IsActive))return;
        using var benchmarkScope = new FrameCosts.Scope(FrameCosts.Part.Trace);
        int tick=runner!=null&&runner.IsRunning?runner.Tick.Raw:-1;
        QueryPerformanceCounter(out long qpc);
        if(memory!=null && memory.IsActive){
            memory.Record(new BufferedPressureTrace.Row { Phase=Phase,Stage=stage,Tick=tick,Frame=Time.frameCount,
                Seconds=Time.realtimeSinceStartupAsDouble,Session=room??session,Shot=shot,Actor=actor,Net=net,
                Runtime=runtime,Species=species,Details=details,X=pos.x,Y=pos.y,Z=pos.z,Qpc=qpc });
            return;
        }
        writer.WriteLine(FormattableString.Invariant($"{Phase},{stage},{tick},{Time.frameCount},{Time.realtimeSinceStartupAsDouble:F5},{room??session},{shot},{actor},{net},{runtime},{species},{details},{pos.x:R},{pos.y:R},{pos.z:R},{qpc}"));
        if(++pending>=64)Flush();
    }
    public static void Flush(){if(memory!=null && memory.IsActive)return;writer?.Flush();pending=0;}
}
