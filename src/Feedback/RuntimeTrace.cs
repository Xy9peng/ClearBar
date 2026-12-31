using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace ClearBar
{
    // 启动和恢复边界随诊断日志保存。桌面消息只保留在内存，故障或勾选附件时才生成文本。
    internal enum RunState { Run, Recover, Ready, ReadyFallback, Restored, RestoreFailed, Restarting, Launched,
        RestartOff, RestartSkipped, RestartFailed }
    internal enum DesktopEvent { Display, Shell, Suspend, Resume, Lock, Unlock, Connect, Disconnect,
        Composition, FrameLost, AttributeLost, FrameBack, Theme, PanelShow, PanelHide,
        PanelTheme, Acceleration, ModeChange, Reapply, SafePanel, FirstPaint, Render }

    internal sealed class RuntimeTrace
    {
        const int Capacity=32, MaxDisplays=16;
        struct Entry
        {
            internal long At;
            internal DesktopEvent Kind;
            internal int Screen,Mode,Route;
        }
        struct Display
        {
            internal int Width,Height,Scale,Mode,Route,Error;
            internal bool Primary;
        }
        readonly Entry[] entries=new Entry[Capacity];
        readonly Display[] displays=new Display[MaxDisplays];
        int count,next,total;
        static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
        static readonly Regex Schema=new Regex(
            @"\A~ (?:(?:"+string.Join("|",Enum.GetNames(typeof(RunState)))+@")|"+
            @"Capture (?:"+string.Join("|",Enum.GetNames(typeof(FrameIssue)))+@")|"+
            @"Error (?:COM|Memory|Access|IO|State|Argument|Null|Native|Other) 0x[A-F0-9]{8}|"+
            @"Frame (?:DwmExtend|DwmCheck|Chrome|Dispatcher|WPF|External|(?:Panel|Taskbar|App|Other) [A-F0-9]{8}\+[A-F0-9]{8})|"+
            @"Panel (?:Simple|Soft|Liquid) GPU=[01] XAML=[01] Screens=[0-9]{1,2}|"+
            @"Process MB=[0-9]{1,6} Handles=[0-9]{1,7} CPUms=[0-9]{1,12}|"+
            @"Screen [0-9]{1,2} [PS] [0-9]{1,5}x[0-9]{1,5}@[0-9]{1,3} [0-7]/[0-9] 0x[A-F0-9]{8}|"+
            @"Ago [0-9]{1,8}s (?:(?:"+string.Join("|",Enum.GetNames(typeof(DesktopEvent)))+@")|Render [0-9]{1,2} [0-7]/[0-9]))\z");

        internal static bool Valid(string text)
        {
            return text!=null && text.Length<=57 && Schema.IsMatch(text);
        }

        internal void Reset()
        {
            count=next=total=0;
            Array.Clear(entries,0,entries.Length);
            Array.Clear(displays,0,displays.Length);
        }

        internal void Expire(int days)
        {
            long cutoff=Stopwatch.GetTimestamp()-days*86400L*Stopwatch.Frequency;
            while(count>0)
            {
                int oldest=(next+Capacity-count)%Capacity;
                if(entries[oldest].At>cutoff)break;
                entries[oldest]=new Entry();
                count--;
            }
        }

        // 由显示器重建和实际渲染状态变化触发。序号仅在本次拓扑中有效，绝不接收设备名或配置键。
        internal void Topology(int screens)
        {
            total=Math.Max(0,Math.Min(99,screens));
            Array.Clear(displays,0,displays.Length);
        }
        internal void Screen(int slot,int width,int height,int scale,bool primary,int mode,int route,int error)
        {
            if(slot<0 || slot>=total || slot>=MaxDisplays)return;
            displays[slot]=new Display{Width=width,Height=height,Scale=scale,Primary=primary,Mode=mode,Route=route,Error=error};
        }
        internal void Render(int slot,int mode,int route,int error)
        {
            if(slot<0 || slot>=total || slot>=MaxDisplays)return;
            var d=displays[slot];
            if(d.Mode==mode && d.Route==route && d.Error==error)return;
            displays[slot].Mode=mode;
            displays[slot].Route=route;
            displays[slot].Error=error;
            Mark(DesktopEvent.Render,slot+1,mode,route);
        }
        internal void Mark(DesktopEvent kind,int screen=0,int mode=0,int route=0)
        {
            long now=Stopwatch.GetTimestamp();
            if(count>0)
            {
                var last=entries[(next+Capacity-1)%Capacity];
                if(last.Kind==kind && last.Screen==screen && last.Mode==mode && last.Route==route &&
                    now-last.At<Stopwatch.Frequency)return;
            }
            entries[next]=new Entry{At=now,Kind=kind,Screen=screen,Mode=mode,Route=route};
            next=(next+1)%Capacity;
            if(count<Capacity)count++;
        }

        static string Category(Exception ex)
        {
            if(ex is COMException)return "COM";
            if(ex is OutOfMemoryException)return "Memory";
            if(ex is UnauthorizedAccessException)return "Access";
            if(ex is System.IO.IOException)return "IO";
            if(ex is InvalidOperationException)return "State";
            if(ex is ArgumentException)return "Argument";
            if(ex is NullReferenceException)return "Null";
            if(ex is ExternalException)return "Native";
            return "Other";
        }

        // 仅映射固定的系统调用。自身程序集只记录方法令牌和 IL 偏移，可用同版构建还原。
        static string Frame(StackFrame frame)
        {
            var method=frame.GetMethod();
            Type type=method==null?null:method.DeclaringType;
            if(type==null)return "External";
            if(type.Assembly==typeof(System.Windows.Shell.WindowChrome).Assembly)
            {
                if(type.FullName=="Standard.NativeMethods" && method.Name=="DwmExtendFrameIntoClientArea")return "DwmExtend";
                if(type.FullName=="Standard.NativeMethods" && method.Name=="DwmIsCompositionEnabled")return "DwmCheck";
                return type.FullName=="System.Windows.Shell.WindowChromeWorker"?"Chrome":"WPF";
            }
            if(type==typeof(System.Windows.Threading.Dispatcher))return "Dispatcher";
            if(type.Assembly!=typeof(Engine).Assembly)return "External";
            while(type.DeclaringType!=null && type.Name.StartsWith("<",StringComparison.Ordinal))type=type.DeclaringType;
            string area=type.Name=="App"?"App":type.Name=="BarSession" || type.Name=="TaskbarLayer"?"Taskbar":
                type.Name=="PanelBackdrop" || type.Name=="PanelTheme"?"Panel":"Other";
            return string.Format(Inv,"{0} {1:X8}+{2:X8}",area,method.MetadataToken,frame.GetILOffset());
        }

        internal List<string> Capture(Exception error)
        {
            var lines=new List<string>();
            if(error!=null)
            {
                lines.Add(string.Format(Inv,"~ Error {0} 0x{1:X8}",Category(error),error.HResult));
                try
                {
                    var stack=new StackTrace(error,false);
                    for(int i=0;i<Math.Min(10,stack.FrameCount);i++)lines.Add("~ Frame "+Frame(stack.GetFrame(i)));
                }
                catch(Exception){/* 缺少元数据不影响其余诊断。 */}
            }
            lines.Add(string.Format(Inv,"~ Panel {0} GPU={1} XAML={2} Screens={3}",Engine.Look,
                Engine.HardwareAcceleration?1:0,Engine.NativePreferred?1:0,total));
            try
            {
                using(var p=Process.GetCurrentProcess())
                    lines.Add(string.Format(Inv,"~ Process MB={0} Handles={1} CPUms={2}",p.PrivateMemorySize64/1048576,
                        p.HandleCount,(long)p.TotalProcessorTime.TotalMilliseconds));
            }
            catch(Exception){/* 只在生成报告时读取自身累计值。 */}
            for(int i=0;i<Math.Min(total,MaxDisplays);i++)
            {
                var d=displays[i];
                lines.Add(string.Format(Inv,"~ Screen {0} {1} {2}x{3}@{4} {5}/{6} 0x{7:X8}",i+1,d.Primary?"P":"S",
                    d.Width,d.Height,d.Scale,d.Mode,d.Route,d.Error));
            }
            long now=Stopwatch.GetTimestamp();
            for(int i=count;i>0;i--)
            {
                var entry=entries[(next+Capacity-i)%Capacity];
                long seconds=(now-entry.At)/Stopwatch.Frequency;
                if(seconds>=Engine.KeepDays*86400L)continue;
                string state=entry.Kind==DesktopEvent.Render?
                    string.Format(Inv,"Render {0} {1}/{2}",entry.Screen,entry.Mode,entry.Route):entry.Kind.ToString();
                lines.Add(string.Format(Inv,"~ Ago {0}s {1}",seconds,state));
            }
            lines.RemoveAll(line=>!Valid(line));
            return lines;
        }
    }
}
