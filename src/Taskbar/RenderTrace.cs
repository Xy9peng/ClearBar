// 定型本地诊断。屏号只在本次拓扑内有效，轮次只在进程内有效。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace ClearBar
{
    // 仅首帧最多四次采样。正常刷新不分配记录，不再扫描像素。
    internal sealed class FrameSample
    {
        internal int Calls,Samples,Zero,Neutral,Peak,Required,Ink,Thickness,Half,Reject;
        internal void Histogram(int[] hist,int mid,int length,int thickness)
        {
            for(int i=0;i<hist.Length;i++)Neutral+=hist[i];
            Peak=hist[mid];Required=length/80;
            Thickness=thickness;Half=length/2;
            Reject=(mid<14?1:0)|(mid>250?2:0)|(Peak<Required?4:0);
        }
        internal string[] Lines(int slot,int attempt,int frame,int index,bool parent,bool split,int w,int h,FrameIssue issue,int elapsed)
        {
            string id=frame.ToString(CultureInfo.InvariantCulture)+" "+index.ToString(CultureInfo.InvariantCulture);
            var lines=new List<string>();
            lines.Add(RenderTrace.Row(slot,attempt,string.Format(CultureInfo.InvariantCulture,
                "Source {0} {1}{2}{3} {4} {5}",id,parent?"P":"C",split?1:0,Calls,issue,Math.Min(99999999,(uint)elapsed))));
            if(index==1)lines.Add(RenderTrace.Row(slot,attempt,string.Format(CultureInfo.InvariantCulture,"Size {0} {1}x{2}",frame,w,h)));
            if(Samples>0)
            {
                lines.Add(RenderTrace.Row(slot,attempt,string.Format(CultureInfo.InvariantCulture,
                    "Base {0} {1} {2} {3} {4}",id,Samples,Zero,Neutral,Reject)));
                lines.Add(RenderTrace.Row(slot,attempt,string.Format(CultureInfo.InvariantCulture,
                    "Peak {0} {1} {2}",id,Peak,Required)));
                if(Reject==0)lines.Add(RenderTrace.Row(slot,attempt,string.Format(CultureInfo.InvariantCulture,
                    "Ink {0} {1} {2} {3}",id,Ink,Thickness,Half)));
            }
            return lines.ToArray();
        }
    }

    // 仅记录前台覆盖范围的变化，不推断任务栏可见性或帧是否同步。
    internal sealed class GlassTransition
    {
        bool inside,reported;
        int start,count;
        internal bool Record(bool full,int now)
        {
            if(full==inside)return false;
            inside=full;
            if(!full)return reported;
            if(count==0 || unchecked((uint)(now-start))>=60000){count=0;start=now;}
            reported=count<4;
            if(reported)count++;
            return reported;
        }
    }

    internal sealed class RenderTrace
    {
        static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
        static readonly string Issues=string.Join("|",Enum.GetNames(typeof(FrameIssue)));
        const string Result=@" (?:OK|Success|Timeout|Denied|Missing|Busy|Failed) 0x[A-F0-9]{8}";
        static readonly Regex Schema=new Regex(
            @"\A%1 [0-9]{1,2} [0-9]{1,9} (?:"+
            @"Host (?:Main|Guard) (?:Desktop|Store) [0-9.]{1,22} [A-F0-9]{8}|"+
            @"System [0-9]{1,6}\.[0-9]{1,8} (?:x64|ARM64|x86|Unknown) [0-5]|"+
            @"Clock [A-F0-9]{8} [0-9]{1,12}|Settings (?:New|Legacy|Read|Saved|SaveFail|ScanFail)"+Result+@"|"+
            @"Flyout (?:Menu|Tray) (?:Applied|NoReceiver|Unknown|Ready|InUse|InvalidHost|NoRoot|NoScope|Missing|WrongType|Ambiguous|Limit|OtherTree|Empty|Animated|OverlayAnimated|Contrast|NoSize|Graph|Error)|"+
            @"Media (?:Empty|Failed|Ready)|Glass (?:EdgeFallback|HighlightFallback|(?:Early|Late) (?:Bound|Skipped|Failed)|(?:Enter|Leave) (?:Live|Worker|Pending|Fallback|None))|"+
            @"Reply (?:Busy|Rejected|TimeoutOrError 0x[A-F0-9]{8})|Empty (?:Shell|Bar)|Link [0-9]{1,5}|"+
            @"Guard (?:Lost|Failed|Ready|Ending)|Life (?:Exit|End|Command|Restored|Unrestored|Update|Rollback|Prepared|HandOff|Aborted|Refused|StartupRestore|StartupFailed)|"+
            @"Screen [0-9]{1,2} [PS] [0-9]{1,5}x[0-9]{1,5}@[0-9]{1,4} [0-7] [0-2] [0-2] [01]{4}|"+
            @"Route [0-7] [0-9] [01]{2} 0x[A-F0-9]{8}|"+
            @"Shell [012] [0-5] (?:x64|ARM64|x86|Unknown)|"+
            @"Image 15 [A-F0-9]{12}|Module (?:SamePath|OtherPath|Both|Absent|Unknown|Changed)|"+
            @"Match (?:10|15) [0-9]{1,2}/[0-9]{1,2} [012] [0-9]{1,2} (?:None|One|Many|Limit|Owner)|"+
            @"(?:Verify|Open|Init|Bridge|Connect|Retry|Wait|Partial|Send|Ready|Late|Compatible|Share|Restore|InitBegin|OpenBegin) [0-9]{1,9} [0-9]{1,2}/[0-9]{1,2}"+Result+@"|"+
            @"Tap (?:Site|Queued|Advise|Subscribed|Cancelled|SiteError|AdviseError|Detached|Unknown|Invalid|Denied) [0-9]{1,6}"+Result+@"|"+
            @"Reached [0-1][A-F0-9]{2}|Islands(?: [0-9]{1,6}){3}|Register(?: [0-9]{1,6}){3}|Reject [0-9]{1,6} 0x[A-F0-9]{8}|"+
            @"Source [0-9]{1,5} [1-4] [CP][01][0-3] (?:"+Issues+@") [0-9]{1,8}|"+
            @"Size [0-9]{1,5} [0-9]{1,5}x[0-9]{1,5}|"+
            @"Base [0-9]{1,5} [1-4](?: [0-9]{1,8}){3} [0-7]|"+
            @"Peak [0-9]{1,5} [1-4](?: [0-9]{1,8}){2}|Ink [0-9]{1,5} [1-4](?: [0-9]{1,8}){3}|"+
            @"(?:Loss|Back) [0-9]{1,9} (?:"+Issues+@") [0-9]{1,9} [0-9]{1,9} [0-9]{1,2} [01]|"+
            @"(?:Release|Revoke) [01]{3})\z");
        internal static bool Valid(string item){return item!=null && item.Length<=57 && Schema.IsMatch(item);}
        static int serial;
        internal static int Next(){return (Interlocked.Increment(ref serial)&0x7fffffff)%99999+1;}
        internal static string Row(int slot,int attempt,string text)
        {
            return string.Format(Inv,"%1 {0} {1} {2}",Math.Max(0,Math.Min(99,slot)),attempt,text);
        }
        internal static int RouteError(bool passed,bool active,int error){return passed && !active?0:error;}
        internal static string Code(int code)
        {
            string kind=code==0?"OK":code==258 || code==unchecked((int)0x800705b4)?"Timeout":
                code==unchecked((int)0x80070005)?"Denied":code==unchecked((int)0x80070490)?"Missing":
                code==unchecked((int)0x8001010a)?"Busy":code<0?"Failed":"Success";
            return kind+" 0x"+code.ToString("X8",Inv);
        }

        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")] static extern bool IsWow64Process2(IntPtr proc,out ushort machine,out ushort os);
        [DllImport("advapi32.dll")] static extern bool OpenProcessToken(IntPtr proc,uint access,out Microsoft.Win32.SafeHandles.SafeAccessTokenHandle token);
        [DllImport("advapi32.dll")] static extern bool GetTokenInformation(Microsoft.Win32.SafeHandles.SafeAccessTokenHandle token,int type,IntPtr data,int size,out int length);
        [DllImport("advapi32.dll")] static extern IntPtr GetSidSubAuthority(IntPtr sid,uint index);
        internal static string Arch(IntPtr process,bool os)
        {
            try
            {
                ushort image,system;
                if(IsWow64Process2(process,out image,out system))
                    switch(os || image==0?system:image){case 0x8664:return "x64";case 0xaa64:return "ARM64";case 332:return "x86";}
            }catch(Exception){}
            return "Unknown";
        }
        // TokenIntegrityLevel 是单个完整性 RID，只保留未知、低、中、高、系统、其他等级。
        internal static int Integrity(IntPtr process)
        {
            try
            {
                Microsoft.Win32.SafeHandles.SafeAccessTokenHandle token;
                if(!OpenProcessToken(process,8,out token))return 0;
                using(token)
                {
                    IntPtr data=Marshal.AllocHGlobal(128);
                    try
                    {
                        int length;
                        if(!GetTokenInformation(token,25,data,128,out length) || length<IntPtr.Size+12)return 0;
                        int rid=Marshal.ReadInt32(GetSidSubAuthority(Marshal.ReadIntPtr(data),0));
                        return rid<8192?1:rid<12288?2:rid<16384?3:rid==16384?4:5;
                    }
                    finally{Marshal.FreeHGlobal(data);}
                }
            }catch(Exception){return 0;}
        }
        internal static void Host(bool guard)
        {
            if(!Engine.Logging)return;
            try
            {
                var assembly=typeof(RenderTrace).Assembly;
                var v=(System.Reflection.AssemblyInformationalVersionAttribute)Attribute.GetCustomAttribute(assembly,typeof(System.Reflection.AssemblyInformationalVersionAttribute));
                int ubr=0;
                try{ubr=(int)Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion","UBR",0);}catch(Exception){}
#if MSIX
                const string channel="Store";
#else
                const string channel="Desktop";
#endif
                Diagnostics.RenderBatch(Row(0,0,string.Format(Inv,"Host {0} {1} {2} {3}",guard?"Guard":"Main",channel,
                    v==null?"0":v.InformationalVersion,assembly.ManifestModule.ModuleVersionId.ToString("N").Substring(0,8).ToUpperInvariant())),
                    Row(0,0,string.Format(Inv,"System {0}.{1} {2} {3}",Environment.OSVersion.Version.Build,ubr,
                    Arch(GetCurrentProcess(),true),Integrity(GetCurrentProcess()))));
            }catch(Exception){}
        }
        internal static void Settings(string kind,int hr){if(Engine.Logging)Diagnostics.RenderBatch(Row(0,0,"Settings "+kind+" "+Code(hr)));}
        internal static void Flyout(bool menu,string reason)
        {
            if(Engine.Logging)Diagnostics.RenderBatch(Row(0,0,"Flyout "+(menu?"Menu ":"Tray ")+reason));
        }
        internal static void Guard(string step){if(Engine.Logging)Diagnostics.RenderBatch(Row(0,0,"Guard "+step));}
        internal static void Life(string step){if(Engine.Logging)Diagnostics.RenderBatch(Row(0,0,"Life "+step));}
        internal int Slot,Attempt,NoTarget;
        internal void Empty(bool shell)
        {
            int key=shell?1:2;
            if(NoTarget==key)return;
            NoTarget=key;
            Write(shell?"Empty Shell":"Empty Bar");
        }
        internal void Write(string text){if(Engine.Logging)Diagnostics.RenderBatch(Row(Slot,Attempt,text));}
        internal int Frame;
        internal bool Detail;
        internal void BeginFrame()
        {
            Frame=Next();
            Detail=Engine.Logging && Due(Environment.TickCount);
        }
        internal void Recovered()
        {
            string line=Back(Environment.TickCount,Frame);
            if(line!=null && Engine.Logging)Diagnostics.RenderBatch(line);
        }
        int screenMode=-1,selectedEpoch;
        internal void Select(int slot,int count,DisplayTarget target,int mode,FullscreenAction active,bool wanted,bool custom,bool text)
        {
            if(!Engine.Logging)return;
            int state=mode+8*((int)active+4*(int)Engine.Fullscreen)+(wanted?128:0)+(custom?256:0)+(text?512:0)+(Engine.NativePreferred?1024:0);
            if(Slot==slot && state==screenMode && selectedEpoch==Diagnostics.Epoch)return;
            selectedEpoch=Diagnostics.Epoch;
            if(Attempt==0)Attempt=Next();
            Slot=slot;
            screenMode=state;
            Write(string.Format(Inv,"Screen {0} {1} {2}x{3}@{4} {5} {6} {7} {8}{9}{10}{11}",Math.Min(99,count),
                target.Primary?"P":"S",target.Width,target.Height,Diagnostics.Scale(target),mode,(int)Engine.Fullscreen,(int)active,
                Engine.NativePreferred?1:0,wanted?1:0,custom?1:0,text?1:0));
        }
        static int Seconds(int now,int start){return (int)(unchecked((uint)(now-start))/1000);}
        int lostAt,last,count,failureEpoch;
        FrameIssue reason;
        internal bool Due(int now)
        {
            if(failureEpoch!=Diagnostics.Epoch){failureEpoch=Diagnostics.Epoch;count=0;}
            return count==0 || Seconds(now,last)>=300;
        }
        internal string Loss(FrameIssue issue,int delay,bool restored,int now,int frame)
        {
            bool publish=Due(now) || issue!=reason;
            if(count==0)lostAt=now;
            if(count<999999)count++;
            reason=issue;
            if(!publish)return null;
            last=now;
            return Summary("Loss",now,delay,restored,frame);
        }
        internal string Back(int now,int frame)
        {
            if(count==0 || failureEpoch!=Diagnostics.Epoch)return null;
            var result=Summary("Back",now,0,true,frame);
            count=0;
            return result;
        }
        string Summary(string kind,int now,int delay,bool restored,int frame)
        {
            return Row(Slot,Attempt,string.Format(Inv,"{0} {1} {2} {3} {4} {5} {6}",kind,frame,reason,count,Math.Min(999999,Seconds(now,lostAt)),delay,restored?1:0));
        }
    }
}
