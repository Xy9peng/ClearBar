using System;
using System.IO;
using System.Threading;
using System.Diagnostics;
using System.Collections.Generic;
using ClearBar;

// Only the isolated test host compiled by LogRace.ps1 calls this class.
static class LogRace
{
    static readonly string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Race");
    static readonly string file=Path.Combine(root,"diagnostics.log");
    static string Flag(string name){return Path.Combine(root,name);}
    static void Signal(string name){File.WriteAllText(Flag(name),"1");}
    static void Wait(string name)
    {
        var timer=Stopwatch.StartNew();
        while(!File.Exists(Flag(name))){if(timer.ElapsedMilliseconds>30000)throw new TimeoutException(name);Thread.Sleep(2);}
    }
    static int Writer(string role)
    {
        int slot=int.Parse(role);
        Diagnostics.RenderBatch(RenderTrace.Row(slot,1,"Match 15 1/1 0 0 None"));
        Diagnostics.Flush();
        Signal("ready"+role);
        Wait("go");
        for(int i=1;i<=55;i++)
        {
            Diagnostics.RenderBatch(RenderTrace.Row(slot,i,"Route 0 2 11 0x00000000"));
            Diagnostics.Flush();
            if(i%12==0 && role=="2")Diagnostics.Clean(false);
        }
        Signal("done"+role);
        Wait("roll");
        for(int i=1;i<=140;i++)
        {
            Diagnostics.RenderBatch(RenderTrace.Row(slot,i,"Match 15 1/1 1 0 One"));
            Diagnostics.Flush();
        }
        Diagnostics.RenderBatch(RenderTrace.Row(slot,888,"Back 2 Print 9 120 0 1"));
        Diagnostics.Flush();
        Signal("finish"+role);
        Wait("erase");
        Signal("eraseStarted"+role);
        for(int i=0;i<50;i++)
        {
            Diagnostics.RenderBatch(RenderTrace.Row(slot,i,"Match 15 1/1 1 0 One"));
            Diagnostics.Flush();
        }
        Wait("purged");
        Diagnostics.RenderBatch(RenderTrace.Row(slot,999,"Module Changed"));
        Diagnostics.Flush();
        Diagnostics.Milestone(RunState.Restored);
        TaskbarGuard.Log("test only");
        return 0;
    }
    static int Count(string[] lines,string token){return Array.FindAll(lines,x=>x.Contains(token)).Length;}
    internal static int Run(string[] args)
    {
        if(!string.Equals(Path.GetDirectoryName(Engine.Regions),root,StringComparison.OrdinalIgnoreCase))throw new Exception("wrong test root");
        Engine.Logging=true;
        if(args.Length==1)return Writer(args[0]);
        Directory.CreateDirectory(root);
        if(Directory.GetFileSystemEntries(root).Length!=0)throw new Exception("not fresh");
        Diagnostics.Milestone(RunState.Run);
        Diagnostics.RenderBatch("%1 0 0 Host Main Desktop 1.0.20261231.24 0123ABCD",
            "%1 1 1 Wait 7828 0/1 Timeout 0x00000102","%1 1 1 Loss 2 Print 1 0 5 1");
        Diagnostics.Flush();
        var workers=new List<Process>();
        for(int i=1;i<=3;i++)
            workers.Add(Process.Start(new ProcessStartInfo(typeof(LogRace).Assembly.Location,i.ToString()){UseShellExecute=false,CreateNoWindow=true}));
        for(int i=1;i<=3;i++)Wait("ready"+i);
        Signal("go");
        for(int i=1;i<=3;i++)Wait("done"+i);
        var first=File.ReadAllLines(file);
        int total=Count(first," Route ");
        Signal("roll");
        for(int i=1;i<=3;i++)Wait("finish"+i);
        var lines=File.ReadAllLines(file);
        bool boundary=Count(lines," ~ Run")==1 && Count(lines," Host Main ")==1;
        bool cause=Count(lines," Wait 7828")==1 && Count(lines," Loss 2 Print")==1;
        int ends=Count(lines," 888 Back ");
        bool valid=Array.TrueForAll(lines,Diagnostics.ValidLine) && new FileInfo(file).Length<=32768 &&
            System.Text.Encoding.UTF8.GetByteCount(Diagnostics.LogText("test",lines))<=Diagnostics.MaxDetail;
        Signal("erase");
        for(int i=1;i<=3;i++)Wait("eraseStarted"+i);
        Engine.Logging=false;
        bool cleared=Diagnostics.Clean(true);
        Signal("purged");
        foreach(var p in workers){if(!p.WaitForExit(30000) || p.ExitCode!=0)throw new Exception("worker");p.Dispose();}
        bool stale=File.Exists(file) || File.Exists(Flag("recovery.log"));
        Engine.Logging=true;
        Diagnostics.RenderBatch("%1 1 901 Module Changed");
        Diagnostics.Flush();
        bool resumed=File.Exists(file) && Count(File.ReadAllLines(file)," 901 Module Changed")==1;
        Console.WriteLine("reenabled="+resumed);
        Console.WriteLine("before={0}/165 boundary={1} firstCause={2} ends={3}/3 valid={4} cleared={5} stale={6}",total,boundary,cause,ends,valid,cleared,stale);
        return total==165 && boundary && cause && ends==3 && valid && cleared && !stale && resumed?0:1;
    }
}
