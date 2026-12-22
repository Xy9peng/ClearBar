using System;
using System.IO;
using ClearBar;
class Tests {
    static int failures, sent;
    static void Assert(bool b,string test){Console.WriteLine((b?"OK ":"FAIL ")+test);if(!b)failures++;}
    static bool Send(Probe p){sent++;return true;}
    static int Main(){
        var s=new Probe{Explorer=1,Engine=5,Islands=1,Version="2026.4.0.0"};
        var r=new Recovery();
        for(int i=0;i<20;i++)r.Tick(s,i,Send);
        Assert(sent==0,"wait for taskbar");
        s.Ready=true;r.Tick(s,20,Send);r.Tick(s,27,Send);Assert(sent==0,"debounce");
        s.Explorer=2;r.Tick(s,28,Send);Assert(sent==0,"Explorer changed");
        r.Tick(s,36,Send);Assert(sent==1,"first refresh");
        r.Tick(s,44,Send);Assert(sent==1,"cooldown");
        s.Tap=true;r.Tick(s,47,Send);Assert(r.Done && r.Success,"recovery");
        r=new Recovery();s.Tap=false;sent=0;
        for(int i=0;i<150;i++)r.Tick(s,i,Send);
        Assert(sent==3 && r.Done && !r.Success,"retry limit");
        r=new Recovery();s.Islands=2;s.Hooks=true;r.Tick(s,0,Send);Assert(r.Success && sent==3,"mixed shell");
        r=new Recovery();s.Version="other";r.Tick(s,0,Send);Assert(!r.Success && r.Done,"unknown version");
        Assert(Engine.Config(0).Contains("#00000000") && Engine.Config(1).Contains("acrylic") && Engine.Config(2).Contains("opaque"),"styles");
        Engine.Unpack("test-unpack");
        Assert(File.Exists(@"test-unpack\TranslucentTB.exe") && File.Exists(@"test-unpack\ExplorerTAP.dll"),"verified portable package");
        return failures;
    }
}
