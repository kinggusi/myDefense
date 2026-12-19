using System;
using System.Globalization;
using System.IO;
using System.Text;

// Private, opt-in QA instrumentation. This file belongs only in the pressure clone.
public sealed class BufferedPressureTrace
{
    public const string Header = "phase,stage,tick,frame,seconds,session,shot,actor,net,runtime,species,details,x,y,z,qpc";
    public struct Row
    {
        public string Phase, Stage, Session, Details;
        public int Tick, Frame;
        public double Seconds;
        public ulong Shot, Runtime;
        public long Actor, Species, Qpc;
        public uint Net;
        public float X, Y, Z;
    }

    Row[] rows;
    string stem;
    int count;
    long seen, dropped;
    bool complete, valid;

    public int Count { get { return count; } }
    public long Seen { get { return seen; } }
    public long Dropped { get { return dropped; } }
    public bool IsActive { get { return rows != null && !complete; } }
    public bool IsComplete { get { return complete; } }

    public void Begin(string outputStem, int capacity)
    {
        if (IsActive) throw new InvalidOperationException("The current trace must finish first.");
        if (string.IsNullOrWhiteSpace(outputStem) || capacity <= 0) throw new ArgumentException("A fresh stem and positive capacity are required.");
        if (File.Exists(outputStem+"-events.csv") || File.Exists(outputStem+"-trace-result.txt") || File.Exists(outputStem+"-events.partial"))
            throw new IOException("Choose a fresh QA output stem.");
        rows = new Row[capacity];
        stem = outputStem; count = 0; seen = 0; dropped = 0; complete = false; valid = false;
    }

    // All primitive values and the immutable strings are captured before returning to the caller.
    public void Record(Row row)
    {
        if (!IsActive) throw new InvalidOperationException("No active trace.");
        ++seen;
        if (count == rows.Length) { ++dropped; return; }
        rows[count++] = row;
    }

    static string Csv(string s)
    {
        if (s == null) return "";
        return (s.IndexOf(',') < 0 && s.IndexOf('"') < 0 && s.IndexOf('\r') < 0 && s.IndexOf('\n') < 0)
            ? s : "\"" + s.Replace("\"", "\"\"") + "\"";
    }
    static void WriteRow(TextWriter dest, Row r)
    {
        dest.WriteLine(string.Format(CultureInfo.InvariantCulture,
            "{0},{1},{2},{3},{4:F5},{5},{6},{7},{8},{9},{10},{11},{12:R},{13:R},{14:R},{15}",
            Csv(r.Phase),Csv(r.Stage),r.Tick,r.Frame,r.Seconds,Csv(r.Session),r.Shot,r.Actor,r.Net,r.Runtime,r.Species,Csv(r.Details),r.X,r.Y,r.Z,r.Qpc));
    }
    void Receipt(string state)
    {
        // Success is accepted only if this receipt exists in addition to the final CSV.
        using (var f=new FileStream(stem+"-trace-result.txt",FileMode.CreateNew,FileAccess.Write,FileShare.None))
        using (var w=new StreamWriter(f,new UTF8Encoding(false)))
            w.Write(string.Format(CultureInfo.InvariantCulture,"state={0}\nmode=buffered\nseen={1}\nrecorded={2}\ndropped={3}\n",state,seen,count,dropped));
    }
    public bool Complete()
    {
        if (complete) return valid;
        if (!IsActive) throw new InvalidOperationException("No active trace.");
        complete = true;
        try
        {
            if (dropped != 0) { Receipt("INVALID_OVERFLOW"); return false; }
            string partial=stem+"-events.partial";
            using (var f=new FileStream(partial,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using (var w=new StreamWriter(f,new UTF8Encoding(false)))
            {
                w.WriteLine(Header);
                for (int i=0; i<count; ++i) WriteRow(w,rows[i]);
            }
            File.Move(partial,stem+"-events.csv");
            Receipt("PASS"); valid=true; return true;
        }
        finally { rows=null; }
    }
}
