using System;
using System.IO;
using System.Collections.Generic;
using ClearBar;

partial class Tests
{
    // 无屏幕和真实配置。用同一分离器、诊断白名单、轮转与附件格式生成合成样本。
    static string RenderSample()
    {
        var rows=new List<string>{"~ Run","%1 0 0 Clock 00000001 0","%1 0 0 Host Main Desktop 1.0.20261231.24 00000000",
            "%1 0 0 System 26100.3775 x64 2","%1 1 1 Screen 2 P 1920x1080@100 0 2 0 1100",
            "%1 1 1 Match 15 1/1 0 0 None","%1 1 1 Link 2","%1 0 2 Shell 1 2 x64",
            "%1 0 2 Image 15 000000000000",NativeTransport.Phase(0,2,"Open",31,0,0,0),
            NativeTransport.Phase(0,2,"Init",31,0,0,0),"%1 0 0 Clock 00000001 150",
            "%1 0 2 Tap Subscribed 150 OK 0x00000000","%1 0 2 Islands 2 2 0","%1 0 2 Register 0 0 0",
            "%1 0 0 Clock 00000001 7828",NativeTransport.Phase(1,2,"Wait",7828,0,1,258)};
        var sample=new FrameSample{Calls=3};
        var issue=BarImage.SeparateResult(new int[1920*48],1920,48,new int[256],sample:sample);
        rows.AddRange(sample.Lines(1,2,3,1,false,false,1920,48,issue,4));
        rows.AddRange(new FrameSample{Calls=1}.Lines(1,2,3,2,false,false,1920,48,FrameIssue.Print,1));
        rows.AddRange(sample.Lines(1,2,3,3,true,false,1920,48,issue,4));
        rows.Add("%1 1 2 Loss 3 NoNeutralBase 1 0 5 1");
        rows.Add("%1 0 0 Clock 00000001 13000");
        rows.Add("%1 1 4 Module Changed");
        rows.Add("%1 1 4 Back 5 NoNeutralBase 1 5 0 1");
        rows.Add("%1 1 4 Route 0 2 11 0x00000000");
        var timeout=new System.Net.WebException("private",System.Net.WebExceptionStatus.Timeout);
        var points=new List<NetPoint>();
        var network=new NetTrace(points.Add);
        network.Mark(NetPoint.Form);network.Mark(NetPoint.Writing);
        network.Fault(Step.Upload,0,timeout);network.Finish(false);network.Late(true);
        foreach(var point in points)
            rows.Add(Diagnostics.NetworkEvent(17,point,point==NetPoint.Form?0:point==NetPoint.Writing?30:30000,
                0,point==NetPoint.RequestTimeout?timeout:null));
        rows.Add(@"%1 0 0 Host C:\secret.png");
        string path=Path.GetTempFileName();
        try
        {
            var now=new DateTime(2026,12,31,7,0,3,DateTimeKind.Utc);
            Diagnostics.WriteEvents(path,now,rows.ToArray());
            return Diagnostics.LogText("SYNTHETIC / OFFLINE",Diagnostics.Recent(path,1,now));
        }finally{File.Delete(path);}
    }

    static void CheckRenderTrace()
    {
        string exported=RenderSample();
        Assert(exported.Contains("0 2 Init 31 0/0 OK 0x00000000") && exported.Contains("1 2 Wait 7828 0/1 Timeout 0x00000102") &&
            exported.Contains("Register 0 0 0") && exported.Contains("Match 15 1/1 0 0 None"),"Init success is separate from subscription, registration and wait");
        Assert(exported.Contains("1 4 Module Changed") && exported.IndexOf("Clock 00000001 7828")<exported.IndexOf("Clock 00000001 13000") &&
            exported.Contains("1 4 Route 0 2 11 0x00000000"),"generation and fallback end state on one run clock");
        Assert(exported.Contains("Source 3 1 C03 NoNeutralBase") && exported.Contains("Source 3 2 C01 Print") &&
            exported.Contains("Source 3 3 P03 NoNeutralBase") && exported.Contains("Peak 3 1 0 1152") &&
            exported.Contains("Base 3 1 22560 22560 0 5"),"actual sample order and threshold, no frame distinct from rejected frame");
        Assert(exported.Contains("# N0011 RequestTimeout 30000 000 Timeout") && exported.Contains("N0011 EndUnknown") &&
            exported.Contains("N0011 LateReceipt") && !exported.Contains("EndConfirmed 30000") && !exported.Contains("secret") && !exported.Contains("private"),"offline export timeout without untrusted input");
        Assert(RenderTrace.RouteError(true,false,258)==0 && RenderTrace.RouteError(false,false,258)==258,"fallback success clears stale native timeout");
        var trace=new RenderTrace{Slot=2,Attempt=7};
        Assert(trace.Loss(FrameIssue.Print,5,true,0,1)!=null && !trace.Due(299999),"first per-screen failure");
        for(int i=1;i<100000;i++)if(trace.Loss(FrameIssue.Print,30,true,i,2)!=null)throw new Exception("duplicate");
        Assert(trace.Loss(FrameIssue.Print,30,true,300000,4).Contains("100001 300 30 1") &&
            trace.Back(305000,5).Contains("100001 305 0 1") && trace.Back(310000,5)==null,"periodic count and exactly one recovery");
        Assert(trace.Loss(FrameIssue.Print,5,false,int.MaxValue,1)!=null &&
            trace.Loss(FrameIssue.Print,5,false,int.MinValue,2)==null &&
            trace.Loss(FrameIssue.Hidden,1,false,int.MinValue+1,3)!=null,"wraparound, reason change and restoration flag");
        string stamp="20261231093000 ";
        foreach(var group in new[]{"panelGlass","panelCleanup","glassHelper","splitSurface","splitScan","display","monitor"})
            Assert(Diagnostics.ValidLine(stamp+"! "+group+" 0x80004005"),"fixed component fault "+group);
#if TASKBAR_XAML
        foreach(FlyoutReadiness cause in Enum.GetValues(typeof(FlyoutReadiness)))
            Assert(RenderTrace.Valid("%1 0 0 Flyout Menu "+cause) && RenderTrace.Valid("%1 0 0 Flyout Tray "+cause),"fixed flyout result "+cause);
#endif
        Assert(RenderTrace.Valid("%1 0 0 Flyout Menu NoReceiver") && RenderTrace.Valid("%1 0 0 Flyout Tray Applied"),"native flyout records readable in reporter builds");
        Assert(RenderTrace.Valid("%1 0 0 Glass EdgeFallback") && RenderTrace.Valid("%1 0 0 Glass HighlightFallback") &&
            RenderTrace.Valid("%1 1 2 Media Failed") && RenderTrace.Valid("%1 1 2 Media Ready") &&
            !RenderTrace.Valid("%1 1 2 Media PRIVATE") && !RenderTrace.Valid("%1 0 0 Flyout Menu title"),"fixed media, glass and flyout privacy");
        foreach(string bad in new[]{"%1 1 1 Host user","%1 1 2 Source C01 Print secret","%1 1 1 Register 0 1 2\nPRIVATE",
            "%1 0 0 Clock DEADBEEF 1 https://secret","%1 2 1 Life Exit\0","%1 0 2 Tap Unknown 9 OK 0x00000000 PID","%2 0 0 Life Exit"})
            Assert(!Diagnostics.ValidLine(stamp+bad),"reject malformed render record");
        Assert(Diagnostics.ValidLine(stamp+"@ Init 31 0/0 0x00000000") && Diagnostics.ValidLine(stamp+"~ Capture NoNeutralBase"),"previous diagnostics remain readable");
        Assert(RenderTrace.Code(1).StartsWith("Success") && RenderTrace.Code(unchecked((int)0x80070005))=="Denied 0x80070005" &&
            RenderTrace.Code(unchecked((int)0x8001010a))=="Busy 0x8001010A","raw HRESULT and category");
        bool logging=Engine.Logging;
        try
        {
            Engine.Logging=true;
            int epoch=Diagnostics.Epoch;
            Engine.Logging=false;
            Assert(!Diagnostics.Current(epoch) && Diagnostics.Epoch==0,"disabled rejects in-flight diagnostics");
            Diagnostics.Invalidate();Engine.Logging=true;
            Assert(!Diagnostics.Current(epoch) && !Diagnostics.Current(0),"clear and reenable cannot replay old observation");
        }finally{Engine.Logging=logging;}
        foreach(int p in new[]{0,unchecked((int)0xff000000),0xffffff,0x123456,0x404040})
        {
            var sample=new FrameSample();
            int[] data=new int[1920*48];
            for(int i=0;i<data.Length;i++)data[i]=p;
            var issue=BarImage.SeparateResult(data,1920,48,new int[256],sample:sample);
            int reject=p==0 || p==0x123456?5:p==0xffffff?2:p==0x404040?0:1;
            Assert(sample.Reject==reject && sample.Zero==(p==0?22560:0) &&
                issue==(reject==0?FrameIssue.SparseInk:FrameIssue.NoNeutralBase),"base distribution and rejection mask "+reject);
            foreach(var line in sample.Lines(99,99999,99999,1,true,true,1920,48,issue,1400))
                Assert(Diagnostics.ValidLine(stamp+line),"sample fits old line limit");
        }
#if TASKBAR_XAML
        var packet=new int[]{0x43420101,42,7,unchecked((int)0x80004005),8,7,3,1,2,0,1,unchecked((int)0x80070005),142};
        var tap=NativeTransport.DecodeTap(packet,42,2,150);
        Assert(tap[0].Contains("AdviseError 150 Failed 0x80004005") && tap[2].Contains("Register 1 2 0") &&
            tap[3].Contains("Reject 1 0x80070005") && tap[4].Contains("Reached 08E") && Array.TrueForAll(tap,RenderTrace.Valid),"asynchronous HRESULT and registration snapshot");
        Assert(NativeTransport.DecodeTap(packet,41,2,1)==null && NativeTransport.DecodeTap(new int[2],42,2,1)==null,"reject other host and truncated payload");
        foreach(int i in new[]{0,2,4,10,12})
        {
            var bad=(int[])packet.Clone();bad[i]=-1;
            Assert(NativeTransport.DecodeTap(bad,42,2,1)==null,"reject invalid TAP header, phase or counter");
        }
#endif
        var now=DateTime.UtcNow;
        string path=Path.GetTempFileName();
        try
        {
            Diagnostics.WriteEvents(path,now,new[]{"~ Run","%1 0 0 Clock 00000001 123","%1 0 0 Host Main Desktop 1.0.20261231.24 00112233",
                "%1 0 2 Init 31 0/0 OK 0x00000000","%1 1 2 Wait 7828 0/1 Timeout 0x00000102","%1 1 2 Loss 3 NoNeutralBase 1 0 5 1"});
            var fill=new string[120];
            for(int i=0;i<120;i++)fill[i]="# MirrorNotice 99 304 OK 0x00000000";
            for(int i=0;i<18;i++)Diagnostics.WriteEvents(path,now,fill);
            Diagnostics.WriteEvents(path,now,new[]{"%1 1 2 Back 5 NoNeutralBase 1 5 0 1","%1 1 2 Route 0 2 11 0x00000000"});
            string detail=Diagnostics.LogText("sample",Diagnostics.Recent(path,1,now));
            Assert(new FileInfo(path).Length<=32768 && System.Text.Encoding.UTF8.GetByteCount(detail)<=Diagnostics.MaxDetail &&
                detail.Contains("Host Main") && detail.Contains("Init 31") && detail.Contains("Wait 7828") && detail.Contains("Loss 3") &&
                detail.Contains("Back 5") && detail.Contains("Route 0 2"),"rotation preserves run, first failure and terminal state");
            for(int i=0;i<12;i++)Diagnostics.WriteEvents(path,now,fill);
            var evidence=Diagnostics.Recent(path,1,now);
            string incident=FailureReport.Incident(FailureStage.Runtime,26100,evidence);
            Assert(incident.Contains("Init 31") && incident.Contains("Wait 7828") && incident.Contains("Loss 3") &&
                incident.Contains("Back 5") && incident.Contains("Route 0 2"),"crash export keeps onset and recovery after further rotations");
            Assert(Diagnostics.Recent(path,1,now.AddDays(2)).Length==0,"expired anchors removed");
        }finally{File.Delete(path);}
    }
}
