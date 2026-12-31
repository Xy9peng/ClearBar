// 2026/12/29 18:29:00  Xy9peng  核对 .18 故障报告中的产品版本。
// 2026/12/29 14:11:25  Xy9peng  用 .17 版本验证十二种语言的故障反馈。
using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using ClearBar;

partial class Tests
{
    static void CheckFailureReport()
    {
        int old=Locale.Index;
        try
        {
            CheckIncident();
            string quickVersion="1.0.20261231.23";
            string quickTime="20261231093000 ";
            var brief=FailureReport.QuickPayload(quickVersion,26200,new[]{quickTime+"! crash 0x80000001",quickTime+"~ Run",
                @"C:\private\name.txt",quickTime+"! crash 0x80263001"});
            string quickData=brief.Substring(brief.IndexOf("&diag=",StringComparison.Ordinal)+6).Replace('-','+').Replace('_','/');
            string latest=System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(quickData.PadRight((quickData.Length+3)/4*4,'=')));
            Assert(FailureReport.QuickPayload(quickVersion,26200,new string[0])==null &&
                FailureReport.QuickPayload(quickVersion,26200,new[]{"personal data"})==null &&
                brief.Contains("&count=0&diag=") && !latest.Contains("private") && !latest.Contains("80000001") &&
                latest.Contains("80263001"),"one-click tool sends only the latest nonempty filtered diagnostic session");
            CheckRuntimeTrace();
            CheckCompositionLoss();
            FailureStage stage;
            int code;
            Assert(FailureReport.Parse(new[]{"--failure-report","Startup","80004005"},out stage,out code) &&
                code==unchecked((int)0x80004005) && stage==FailureStage.Startup,"typed startup report");
            Assert(!FailureReport.Parse(new[]{"--failure-report","Startup","password"},out stage,out code) &&
                !FailureReport.Parse(new[]{"--failure-report","3","00000000"},out stage,out code) &&
                !FailureReport.Parse(new[]{"--failure-report",@"C:\test","00000000"},out stage,out code),
                "refuse arbitrary report text and paths");
            var shortRun=TimeSpan.FromSeconds(2);
            Assert(TaskbarGuard.Reportable(unchecked((int)0xC000041D),false,false,shortRun,false) &&
                !TaskbarGuard.Reportable(0,false,false,shortRun,false) &&
                !TaskbarGuard.Reportable(1,false,false,shortRun,false) &&
                !TaskbarGuard.Reportable(TaskbarGuard.CrashExit,true,false,shortRun,false) &&
                !TaskbarGuard.Reportable(TaskbarGuard.CrashExit,false,true,shortRun,false) &&
                !TaskbarGuard.Reportable(TaskbarGuard.CrashExit,false,false,shortRun,true),
                "no crash prompts for normal exit, session end, unknown kills or immediate recovery loops");
            for(int i=0;i<Locale.Codes.Length;i++)
            {
                Locale.Index=i;
                bool valid=true;
                foreach(FailureStage phase in Enum.GetValues(typeof(FailureStage)))
                {
                    var item=new FailureReport(phase,0,"1.0.20261229.18",26200,new string[0]);
                    string encoded=item.Payload(false);
                    valid&=encoded.StartsWith("kind=0&") && !encoded.Contains("&diag=") &&
                        item.Preview(false).Contains("Stage="+phase) && !string.IsNullOrEmpty(Locale.Text("FaultConsent"));
                }
                Assert(valid,"failure feedback text protocol "+Locale.Codes[i]);
            }
            Locale.Index=0;
            var sample=new FailureReport(FailureStage.Runtime,unchecked((int)0xC0000005),"1.0.20261229.18",26200,
                new[]{"20261228110000 ! crash 0xC0000005"});
            string payload=sample.Payload(true);
            string data=payload.Substring(payload.IndexOf("&diag=",StringComparison.Ordinal)+6).Replace('-','+').Replace('_','/');
            var bytes=Convert.FromBase64String(data.PadRight((data.Length+3)/4*4,'='));
            Assert(payload.StartsWith("kind=files0&") && payload.Contains("&count=0&diag=") &&
                System.Text.Encoding.UTF8.GetString(bytes)==sample.Detail && sample.Detail.StartsWith("Windows ") &&
                sample.Preview(true).EndsWith(sample.Detail) && !sample.Preview(false).Contains("! crash"),
                "optional diagnostic file matches preview and mail service header");
            int calls=0;
            using(var form=sample.Dialog(delegate{calls++;return true;}))
            {
                var include=(CheckBox)form.Controls.Find("Include",true)[0];
                var preview=(TextBox)form.Controls.Find("Preview",true)[0];
                bool safe=include.Checked && preview.ReadOnly && preview.Text.Replace("\r\n","\n")==sample.Preview(true) &&
                    form.AcceptButton==null && form.CancelButton!=null;
                include.Checked=false;
                safe&=preview.Text.Replace("\r\n","\n")==sample.Preview(false) && !preview.Text.Contains("Windows ") &&
                    !sample.Payload(false).Contains("&diag=") && !Uri.UnescapeDataString(sample.Payload(false)).Contains("Diagnostics");
                include.Checked=true;
                Assert(safe && preview.Text.Replace("\r\n","\n")==sample.Preview(true) && calls==0,
                    "one diagnostic log selected by default, removable and never sent on preview");
            }
            using(var form=new FailureReport(FailureStage.Runtime,0,"1.0.20261231.23",26200,new string[0]).Dialog(null))
            {
                var include=(CheckBox)form.Controls.Find("Include",true)[0];
                Assert(!include.Checked && !include.Enabled,"no attachment choice without a log");
            }
            using(var form=sample.Dialog(null))
                Assert(!form.Controls.Find("Submit",true)[0].Enabled && calls==0,"close and missing endpoint cannot send");
        }
        finally{Locale.Index=old;}
    }

    static void CheckIncident()
    {
        const string stamp="20261230121926 ";
        const int code=unchecked((int)0x80263001);
        var lines=new System.Collections.Generic.List<string>{
            stamp+"~ Run",stamp+"! media 0x80004005",stamp+"~ Run",
            stamp+"6 1 0x00000000 10",stamp+"~ Error COM 0x80263001",stamp+"! crash 0x80263001",
            stamp+"! exit 0x00004342",stamp+"~ Restored",stamp+"~ Restarting",stamp+"~ Recover",stamp+"~ Ready"};
        var report=new FailureReport(FailureStage.Runtime,code,"1.0.20261231.23",26200,lines.ToArray());
        Assert(!report.Detail.Contains("! media") && report.Detail.Contains("6 1 0x00000000 10") &&
            report.Detail.Contains("~ Error COM") && report.Detail.Contains("~ Restored") && report.Detail.Contains("~ Ready"),
            "crash report isolates the failed run and its recovery");
        lines.RemoveAt(lines.Count-1);
        var initial=new FailureReport(FailureStage.Runtime,code,"1.0.20261231.23",26200,lines.ToArray());
        Assert(!initial.Preview(true).Contains("~ Ready") && !initial.Preview(false).Contains("~ Error") &&
            !initial.Payload(false).Contains("&diag="),"incident without a log retains only the error report");
        using(var form=initial.Dialog(null,delegate{return lines.ToArray();}))
        {
            var include=(CheckBox)form.Controls.Find("Include",true)[0];
            var preview=(TextBox)form.Controls.Find("Preview",true)[0];
            include.Checked=false;
            lines.Add(stamp+"~ Ready");
            include.Checked=true;
            bool ready=preview.Text.Replace("\r\n","\n")==report.Preview(true);
            Assert(initial.Refresh(delegate{return lines.ToArray();})!=null && !initial.Preview(true).Contains("~ Ready") &&
                report.Refresh(delegate{return new string[0];})==null && report.Refresh(delegate{throw new IOException();})==null,
                "incident upload rechecks consent without appending unpreviewed data");
            include.Checked=false;
            lines.Clear();
            include.Checked=true;
            Assert(ready && !include.Checked && !include.Enabled && !preview.Text.Contains("~ Ready"),
                "incident selection refreshes recovery and respects logs cleared while open");
        }
        lines.Add(stamp+"~ Run");
        for(int i=0;i<200;i++)lines.Add(stamp+"# Notice 100 304 OK 0x00000000");
        lines.Add(stamp+"~ Error COM 0x80263001");
        lines.Add(stamp+"! crash 0x80263001");
        lines.Add(stamp+"! exit 0x00004342");
        lines.Add(stamp+"~ RestoreFailed");
        lines.Add(stamp+"~ RestartSkipped");
        lines.Add(stamp+@"~ Frame C:\private\file.txt");
        lines.Add(stamp+"~ Error COM 0x80263001\nprivate");
        string failed=FailureReport.Incident(FailureStage.Runtime,26200,lines.ToArray());
        Assert(failed.Contains("~ RestoreFailed") && failed.Contains("~ RestartSkipped") &&
            !failed.Contains("~ Ready") && !failed.Contains("private") && failed.Contains("~ Error COM") &&
            failed.Length<Diagnostics.MaxDetail,"incident prioritizes evidence over routine events and rejects invalid text");
    }

    static void CheckRuntimeTrace()
    {
        const int hr=unchecked((int)0x80263001);
        var trace=new RuntimeTrace();
        trace.Topology(2);
        trace.Screen(0,2560,1440,125,true,6,1,0);
        trace.Screen(1,1920,1080,100,false,3,4,0);
        var counter=typeof(GC).GetMethod("GetAllocatedBytesForCurrentThread",Type.EmptyTypes);
        if(counter!=null)
        {
            var allocated=(Func<long>)Delegate.CreateDelegate(typeof(Func<long>),counter);
            trace.Mark(DesktopEvent.Display);
            trace.Render(1,3,4,0);
            var timer=System.Diagnostics.Stopwatch.StartNew();
            long before=allocated();
            for(int i=0;i<100000;i++)
            {
                trace.Mark((i&1)==0?DesktopEvent.Display:DesktopEvent.Resume);
                trace.Render(1,3,4,0);
            }
            long bytes=allocated()-before;
            timer.Stop();
            Console.WriteLine("Runtime trace: 100000 event pairs, {0:F2} ms, {1} allocated bytes",timer.Elapsed.TotalMilliseconds,bytes);
            Assert(bytes<4096,"diagnostic ring event cost stays bounded without per-message allocations");
        }
        trace.Mark(DesktopEvent.Lock);
        for(int i=0;i<2000;i++)trace.Mark((i&1)==0?DesktopEvent.Display:DesktopEvent.Resume);
        trace.Render(1,3,9,hr);
        for(int i=0;i<1000;i++)trace.Render(1,3,9,hr);
        trace.Mark(DesktopEvent.Composition);
        trace.Mark(DesktopEvent.FrameLost);
        trace.Mark(DesktopEvent.FrameBack);
        System.Collections.Generic.List<string> captured;
        try{throw new System.Runtime.InteropServices.COMException(@"private C:\private\a.png https://example.test",hr);}
        catch(Exception error){captured=trace.Capture(error);}
        string data=string.Join("\n",captured);
        Assert(captured.FindAll(x=>x.StartsWith("~ Ago ")).Count==32 && !data.Contains(" Lock") &&
            captured.FindAll(x=>x.Contains(" Render ")).Count==1 && data.Contains("FrameLost") && data.Contains("FrameBack"),
            "diagnostic ring bounded and identical render paths coalesced");
        Assert(data.Contains("~ Error COM 0x80263001") && data.Contains("~ Frame Other ") &&
            data.Contains("~ Screen 1 P 2560x1440@125 6/1") && data.Contains("~ Screen 2 S 1920x1080@100 3/9 0x80263001") &&
            data.Contains("~ Process MB=") && !data.Contains("private") && !data.Contains("https") &&
            !data.Contains("CheckRuntimeTrace") && !data.Contains("System."),"sanitized stack, process and per-display failure context");
        var now=DateTime.UtcNow;
        string path=Path.GetTempFileName();
        try
        {
            File.WriteAllText(path,new string('x',32760));
            Diagnostics.WriteEvents(path,now,captured.ToArray());
            Diagnostics.WriteEvents(path,now,new[]{"! crash 0x80263001","! exit 0x00004342","~ Restored",
                "~ Frame External\nsecret","~ Screen PRIVATE","~ Error Folder 0x00000000"});
            var saved=Diagnostics.Recent(path,1,now);
            var report=new FailureReport(FailureStage.Runtime,hr,"1.0.20261231.23",26200,saved);
            Assert(saved.Length==captured.Count+3 && new FileInfo(path).Length<=32768 &&
                report.Preview(true).Contains("~ Error COM") && !report.Preview(false).Contains("~ ") &&
                !File.ReadAllText(path).Contains("secret") &&
                Diagnostics.Recent(path,1,now.AddDays(2)).Length==0,
                "crash evidence survives rotation, stays in one removable log and expires");
            var valid=new System.Collections.Generic.List<string>();
            for(int i=0;i<600;i++)valid.Add(now.ToString("yyyyMMddHHmmss",System.Globalization.CultureInfo.InvariantCulture)+" 6 1 0x00000000 10");
            valid.AddRange(saved);
            File.WriteAllLines(path,valid);
            string[] batch=new string[100];
            for(int i=0;i<batch.Length;i++)batch[i]="# MirrorNotice 100 304 OK 0x00000000";
            for(int i=0;i<3;i++)Diagnostics.WriteEvents(path,now,batch);
            Assert(new FileInfo(path).Length<=32768 && Array.Exists(Diagnostics.Recent(path,1,now),line=>line.Contains("~ Restored")),
                "crash evidence retained when a later write crosses the file limit");
        }
        finally{File.Delete(path);}
        trace.Expire(0);
        Assert(!trace.Capture(null).Exists(x=>x.StartsWith("~ Ago ")),"diagnostic ring forgets expired events");
        trace.Mark(DesktopEvent.Suspend);
        trace.Reset();
        string clean=string.Join("\n",trace.Capture(null));
        Assert(!clean.Contains("~ Ago") && !clean.Contains("~ Screen") && !clean.Contains("~ Error"),
            "diagnostic ring clear discards events and display state");
    }
}
