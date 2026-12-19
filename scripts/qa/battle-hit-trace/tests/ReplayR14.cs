using System;
using System.IO;
using System.Globalization;
using Microsoft.VisualBasic.FileIO;

// Replay the 16-column capture without reconstructing event timestamps.
public static class ReplayR14
{
    static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
    static void Replay(string raw,string output)
    {
        var b=new BufferedPressureTrace();b.Begin(output,65536);
        using(var f=new TextFieldParser(raw)){
            f.SetDelimiters(",");
            f.TrimWhiteSpace=false;
            f.HasFieldsEnclosedInQuotes=true;
            if(string.Join(",", f.ReadFields())!=BufferedPressureTrace.Header)throw new Exception("schema");
            while(!f.EndOfData){
                var v=f.ReadFields();
                if(v.Length!=16)throw new Exception("Expected sixteen capture fields");
                b.Record(new BufferedPressureTrace.Row{Phase=v[0],Stage=v[1],Tick=int.Parse(v[2],Inv),Frame=int.Parse(v[3],Inv),
                    Seconds=double.Parse(v[4],Inv),Session=v[5],Shot=ulong.Parse(v[6],Inv),Actor=long.Parse(v[7],Inv),Net=uint.Parse(v[8],Inv),
                    Runtime=ulong.Parse(v[9],Inv),Species=long.Parse(v[10],Inv),Details=v[11],X=float.Parse(v[12],Inv),Y=float.Parse(v[13],Inv),
                    Z=float.Parse(v[14],Inv),Qpc=long.Parse(v[15],Inv)});
            }
        }
        if(!b.Complete())throw new Exception("invalid replay");
        Console.WriteLine("Replayed "+b.Count+" rows to "+output);
    }
    public static int Main(string[] args)
    {
        foreach(var peer in new[]{"host","client"}) Replay(Path.Combine(args[0],peer+"-events.csv"), Path.Combine(args[1],"replay-"+peer));
        return 0;
    }
}
