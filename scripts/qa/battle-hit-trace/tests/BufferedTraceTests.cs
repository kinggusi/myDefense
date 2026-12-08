using System;
using System.IO;
using System.Globalization;
using System.Threading;

public class BufferedTraceTests
{
    static int passed;
    static void Check(bool value,string name) { if(!value)throw new Exception(name);Console.WriteLine("PASS "+name);++passed; }
    static bool Reject<T>(Action a) where T:Exception {try{a();}catch(T){return true;}return false;}
    static BufferedPressureTrace.Row Example(long qpc)
    {
        return new BufferedPressureTrace.Row { Phase="combat",Stage="receive",Tick=987,Frame=333,Seconds=45.123456,
            Session="fixture",Shot=ulong.MaxValue,Actor=-11,Net=uint.MaxValue,Runtime=12,Species=3,
            Details="한글,\"quote\"\r\nsecond",X=1.5f,Y=-2.25f,Z=0,Qpc=qpc};
    }
    public static int Main(string[] args)
    {
        string dir=args[0]; Directory.CreateDirectory(dir);
        var s=new BufferedPressureTrace(); string one=Path.Combine(dir,"normal"),two=Path.Combine(dir,"overflow"),three=Path.Combine(dir,"empty");
        Check(Reject<InvalidOperationException>(()=>s.Complete()),"completion requires active recording");
        Check(Reject<ArgumentException>(()=>s.Begin(one,0)),"reject invalid capacity");
        s.Begin(one,2);
        Check(Reject<InvalidOperationException>(()=>s.Begin(two,2)),"prevent active session replacement");
        var a=Example(21971234567890L);s.Record(a);
        a.Phase="modified";a.Qpc=11;a.Seconds=0;
        var b=Example(21971234567891L);b.Details=null;s.Record(b);
        Check(!File.Exists(one+"-events.csv")&&!File.Exists(one+"-trace-result.txt"),"no per-event output file");
        Check(s.Count==2 && s.Seen==2 && s.Dropped==0,"preallocation accepts exact capacity");
        Thread.CurrentThread.CurrentCulture=new CultureInfo("fr-FR");
        Check(s.Complete(),"first end succeeds");
        var data=File.ReadAllText(one+"-events.csv");
        Check(data.StartsWith(BufferedPressureTrace.Header+Environment.NewLine),"r14 field order");
        Check(data.Contains("combat,receive,987,333,45.12346,fixture,18446744073709551615,-11,4294967295,12,3,\"한글,\"\"quote\"\"\r\nsecond\",1.5,-2.25,0,21971234567890"),"immutable snapshot, invariant numbers, unsigned fields and escaped text");
        Check(data.IndexOf("21971234567890",StringComparison.Ordinal)<data.IndexOf("21971234567891",StringComparison.Ordinal),"original QPC and order preserved");
        var time=File.GetLastWriteTimeUtc(one+"-events.csv");
        Check(s.Complete() && File.GetLastWriteTimeUtc(one+"-events.csv")==time,"repeated end is idempotent");
        Check(Reject<InvalidOperationException>(()=>s.Record(a)),"reject late record at core boundary");
        Check(Reject<IOException>(()=>s.Begin(one,4)),"completed stem is never reused");
        s.Begin(two,1);s.Record(a);s.Record(a);s.Record(a);
        Check(!s.Complete() && !s.Complete() && s.Seen==3 && s.Dropped==2,"overflow permanently invalidates result");
        Check(!File.Exists(two+"-events.csv") && File.ReadAllText(two+"-trace-result.txt").Contains("state=INVALID_OVERFLOW"),"overflow cannot publish a partial CSV");
        s.Begin(three,1);Check(s.Count==0&&s.Seen==0&&s.Dropped==0&&s.Complete(),"reinitialize clears all counts");
        Check(File.ReadAllText(three+"-events.csv")==BufferedPressureTrace.Header+Environment.NewLine,"empty run writes only header");
        string four=Path.Combine(dir,"unpublished");s.Begin(four,1);s.Record(a);Directory.CreateDirectory(four+"-events.csv");
        Check(Reject<IOException>(()=>s.Complete()) && !File.Exists(four+"-trace-result.txt"),"failed final publication never produces a passing receipt");
        Console.WriteLine("TOTAL "+passed);return 0;
    }
}
