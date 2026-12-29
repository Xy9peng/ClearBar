using System;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace ClearBar
{
    // 独立的 40 位材质请求。只使用本屏当前的基底，绝不传递媒体路径、图标或 XAML。
    internal static class FlyoutMaterial
    {
        internal static long Resolve(DisplayProfile profile,int style,bool menu,bool available,bool degraded)
        {
            if(!available || profile==null || style<0 || style>=Engine.Modes.Length ||
                !(menu?profile.FollowMenu:profile.FollowOverflow))return 0;
            switch(profile.Material(style))
            {
                case 0:return 1;
                case 1:
                    if(profile.AutoAcrylic)return 2|(255L<<8);
                    if(profile.BarTransparency<0 || profile.BarTransparency>100 || profile.Tint>0xffffff)return 0;
                    return 2L|((long)(100-profile.BarTransparency)<<8)|((long)profile.Tint<<16);
                case 2:return profile.DarkTint<=0xffffff?3L|((long)profile.DarkTint<<16):0;
                case Engine.Liquid:return degraded?5:4;
                case Engine.Gaussian:return 5;
                default:return 0;
            }
        }
    }

#if TASKBAR_XAML
    // 与原生接收端一致，仅返回模板就绪程度。未知回执不能充当应用成功。
    internal enum FlyoutReadiness
    {
        Unknown=0, Ready=0x43460001, InUse, InvalidHost, NoRoot, NoScope, Missing, WrongType, Ambiguous,
        Limit, OtherTree, Empty, Animated, OverlayAnimated, Contrast, NoSize, Graph, Error
    }

    internal enum FlyoutReply { Failed, Applied=0x4346, Preparing=0x4347 }

    // 只在有启用项时监听弹窗可见性。事件在本进程外接收，普通窗口不触发重新应用任务栏。
    internal sealed class FlyoutService : IDisposable
    {
        const string Overflow="TopLevelWindowForOverflowXamlIsland",Menu="Windows.UI.Core.CoreWindow";
        const string Channel="ClearBar.Flyout.v5";
        const uint Request=0x8380,Readiness=0x8381;
        readonly NativeTransport transport=new NativeTransport();
        static readonly Probe windows=new Probe();
        readonly Func<IntPtr,bool,long> resolve;
        readonly Action changed;
        readonly IntPtr controller;
        readonly Dispatcher dispatcher;
        readonly DispatcherTimer discover=new DispatcherTimer(DispatcherPriority.Background);
        readonly Notify notify;
        IntPtr show,cloak,focus;
        bool queued,disposed,updating;
        int enabled;
        readonly Slot tray=new Slot(false),start=new Slot(true);
        delegate void Notify(IntPtr hook,uint kind,IntPtr window,int obj,int child,uint thread,uint time);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint first,uint last,IntPtr module,Notify fn,uint pid,uint thread,uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,StringBuilder text,int count);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd,int key,out int value,int bytes);
        [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr window,uint msg,IntPtr client,IntPtr data,
            uint flags,uint timeout,out IntPtr reply);

        sealed class Slot
        {
            internal readonly bool Menu;
            internal IntPtr Window,Receiver,Monitor,LastMonitor;
            internal uint Owner,Connecting;
            internal int Attempted,Opened;
            internal Task<int> Connection;
            internal long LastMaterial;
            internal string Result;
            internal Slot(bool menu){Menu=menu;}
        }

        internal FlyoutService(IntPtr client,Func<IntPtr,bool,long> lookup,Action refresh)
        {
            controller=client;
            resolve=lookup;
            changed=refresh;
            dispatcher=Dispatcher.CurrentDispatcher;
            notify=OnEvent;
            discover.Interval=TimeSpan.FromMilliseconds(80);
            discover.Tick+=delegate{discover.Stop();Update(enabled);};
        }

        static bool Visible(IntPtr window)
        {
            int hidden;
            return IsWindowVisible(window) && DwmGetWindowAttribute(window,14,out hidden,4)==0 && hidden==0;
        }

        static string WindowClass(IntPtr window)
        {
            var name=new StringBuilder(80);
            return GetClassName(window,name,name.Capacity)==0?"":name.ToString();
        }

        internal static bool IsMenu(IntPtr window,uint pid)
        {
            return window!=IntPtr.Zero && pid!=0 && windows.Owner(window)==pid && WindowClass(window)==Menu;
        }

        // FindWindowEx 也能找到系统包的 CoreWindow。忽略搜索、快捷设置、通知中心与其他应用。
        IntPtr Find(Slot slot,out uint owner)
        {
            owner=0;
            IntPtr found=IntPtr.Zero,window=IntPtr.Zero;
            string kind=slot.Menu?Menu:Overflow;
            for(int n=0;n<128;n++)
            {
                window=Probe.FindWindowEx(IntPtr.Zero,window,kind,null);
                if(window==IntPtr.Zero)return found;
                if(!Visible(window))continue;
                uint pid=windows.Owner(window);
                if(pid==0)continue;
                if(slot.Menu)
                {
                    try
                    {
                        using(var host=Process.GetProcessById((int)pid))
                            if(!string.Equals(host.ProcessName,"StartMenuExperienceHost",StringComparison.OrdinalIgnoreCase) ||
                               !NativeTransport.IsStartHost(host))continue;
                    }
                    catch(Exception){continue;}
                }
                else if(pid!=transport.Shell)continue;
                if(found!=IntPtr.Zero)return IntPtr.Zero;
                found=window;
                owner=pid;
            }
            return IntPtr.Zero;
        }

        internal static IntPtr Endpoint(IntPtr host,uint owner)
        {
            uint pid;
            uint thread=GetWindowThreadProcessId(host,out pid);
            if(thread==0 || pid!=owner)return IntPtr.Zero;
            string name=host.ToInt64().ToString(CultureInfo.InvariantCulture);
            IntPtr target=Probe.FindWindowEx(new IntPtr(-3),IntPtr.Zero,Channel,name);
            return target!=IntPtr.Zero && GetWindowThreadProcessId(target,out pid)==thread && pid==owner?target:IntPtr.Zero;
        }

        // 显式诊断时调用。常规发现与心跳不重复遍历系统弹窗。
        internal static FlyoutReadiness Inspect(IntPtr receiver)
        {
            IntPtr reply;
            if(receiver==IntPtr.Zero || SendMessageTimeout(receiver,Readiness,IntPtr.Zero,IntPtr.Zero,
                0x22,120,out reply)==IntPtr.Zero)return FlyoutReadiness.Unknown;
            return ReadinessCode(reply.ToInt64());
        }

        static FlyoutReadiness ReadinessCode(long code)
        {
            return code>=(int)FlyoutReadiness.Ready && code<=(int)FlyoutReadiness.Error?
                (FlyoutReadiness)code:FlyoutReadiness.Unknown;
        }

        internal static FlyoutReply RequestBrush(IntPtr receiver,IntPtr client,long value,out FlyoutReadiness reason)
        {
            reason=FlyoutReadiness.Unknown;
            IntPtr reply;
            if(receiver==IntPtr.Zero || client==IntPtr.Zero ||
                SendMessageTimeout(receiver,Request,client,new IntPtr(value),0x22,120,out reply)==IntPtr.Zero)
                return FlyoutReply.Failed;
            if(reply.ToInt64()==(int)FlyoutReply.Applied)return FlyoutReply.Applied;
            reason=ReadinessCode(reply.ToInt64());
            return value!=0 && reply.ToInt64()==(int)FlyoutReply.Preparing?FlyoutReply.Preparing:FlyoutReply.Failed;
        }

        internal static bool Send(IntPtr receiver,IntPtr client,long value)
        {
            FlyoutReadiness reason;
            return RequestBrush(receiver,client,value,out reason)==FlyoutReply.Applied;
        }

        // 弹出动画可能先于布局完成。只短暂重试已确认归属且仍在初始化的目标。
        internal static bool Initializing(FlyoutReadiness reason,uint elapsed)
        {
            return elapsed<960 && (reason==FlyoutReadiness.NoRoot || reason==FlyoutReadiness.NoSize ||
                reason==FlyoutReadiness.Animated || reason==FlyoutReadiness.OverlayAnimated);
        }

        bool Release(Slot slot)
        {
            if(slot.Receiver!=IntPtr.Zero && Endpoint(slot.Window,slot.Owner)==slot.Receiver &&
                !Send(slot.Receiver,controller,0))return false;
            slot.Window=slot.Monitor=slot.Receiver=IntPtr.Zero;
            slot.Owner=0;
            return true;
        }

        void Report(Slot slot,IntPtr monitor,long material,string key)
        {
            if(slot.LastMonitor==monitor && slot.LastMaterial==material && slot.Result==key)return;
            slot.LastMonitor=monitor;
            slot.LastMaterial=material;
            slot.Result=key;
            changed();
        }

        internal string Status(IntPtr monitor,bool menu,long material)
        {
            var slot=menu?start:tray;
            if(slot.LastMonitor!=monitor || slot.LastMaterial!=material || slot.Result==null)return "FlyoutIdle";
            return slot.Result;
        }

        void Apply(Slot slot,bool wanted)
        {
            uint owner=0;
            IntPtr window=wanted?Find(slot,out owner):IntPtr.Zero;
            IntPtr monitor=window==IntPtr.Zero?IntPtr.Zero:DisplayTarget.MonitorFromWindow(window,0);
            long material=monitor==IntPtr.Zero?0:resolve(monitor,slot.Menu);
            if(window!=slot.Window || owner!=slot.Owner || monitor!=slot.Monitor || material==0)
            {
                if(!Release(slot))return;
                // 在模板准备期间就关闭的弹窗，下次打开时重新判断，不能一直显示加载中。
                if(!wanted || (material==0 && slot.Result=="Loading"))
                {
                    bool pending=slot.Result!=null;
                    slot.Result=null;
                    if(pending)changed();
                }
                if(material==0)return;
                slot.Window=window;
                slot.Monitor=monitor;
                slot.Owner=owner;
                slot.Opened=Environment.TickCount;
            }
            IntPtr receiver=Endpoint(window,owner);
            if(receiver==IntPtr.Zero)
            {
                int now=Environment.TickCount;
                if(slot.Connecting!=owner || (slot.Connection!=null && slot.Connection.IsCompleted &&
                    unchecked((uint)(now-slot.Attempted))>=30000))
                {
                    slot.Connecting=owner;
                    slot.Attempted=now;
                    slot.Connection=slot.Menu?NativeTransport.ConnectMenu(window,owner):transport.Connect(owner);
                }
                bool waiting=unchecked((uint)(now-slot.Attempted))<2400 &&
                    (slot.Connection==null || !slot.Connection.IsCompleted ||
                    (slot.Connection.Status==TaskStatus.RanToCompletion && slot.Connection.Result>=0));
                if(waiting)discover.Start();
                else if(Engine.Logging && slot.Result!="FlyoutUnavailable")
                    TaskbarGuard.Log((slot.Menu?"Start menu ":"Tray overflow ")+"NoReceiver");
                Report(slot,monitor,material,waiting?"Loading":"FlyoutUnavailable");
                return;
            }
            // 包括超时的请求也必须跟踪，退出或换屏时主动尝试撤销。
            slot.Receiver=receiver;
            FlyoutReadiness reason=FlyoutReadiness.Unknown;
            var reply=Visible(window) && DisplayTarget.MonitorFromWindow(window,0)==monitor &&
                Endpoint(window,owner)==receiver?RequestBrush(receiver,controller,material,out reason):FlyoutReply.Failed;
            if(reply==FlyoutReply.Preparing || Initializing(reason,unchecked((uint)(Environment.TickCount-slot.Opened))))
            {
                discover.Start();
                Report(slot,monitor,material,"Loading");
                return;
            }
            if(reply!=FlyoutReply.Applied)
            {
                // 使用本次请求的固定结果，不另行连接，不记录窗口、标题或用户内容。
                if(Engine.Logging && (slot.Result!="FlyoutUnavailable" || slot.LastMaterial!=material || slot.LastMonitor!=monitor))
                    TaskbarGuard.Log((slot.Menu?"Start menu ":"Tray overflow ")+reason);
                // 原生端给出失败原因时已撤销动画。保留本次打开时间，不能让每次心跳重启重试期。
                // 超时或未知回执仍需主动撤销。
                if(reason==FlyoutReadiness.Unknown)Release(slot);
                Report(slot,monitor,material,"FlyoutUnavailable");
                return;
            }
            // 只在结果改变时记录固定回执，避免把连接、编译或准备状态当成已应用。
            if(Engine.Logging && (slot.Result!="FlyoutApplied" || slot.LastMaterial!=material || slot.LastMonitor!=monitor))
                TaskbarGuard.Log((slot.Menu?"Start menu ":"Tray overflow ")+"Applied");
            Report(slot,monitor,material,"FlyoutApplied");
        }

        void OnEvent(IntPtr hook,uint kind,IntPtr window,int obj,int child,uint thread,uint time)
        {
            if(disposed || queued || enabled==0 || window==IntPtr.Zero || obj!=0 || child!=0)return;
            if(window!=tray.Window && window!=start.Window)
            {
                string name=WindowClass(window);
                if(!((enabled&1)!=0 && name==Overflow) && !((enabled&2)!=0 && name==Menu))return;
            }
            queued=true;
            dispatcher.BeginInvoke(DispatcherPriority.Normal,new Action(delegate
            {
                queued=false;
                if(!disposed)Update(enabled);
            }));
        }

        static void Stop(ref IntPtr hook)
        {
            if(hook!=IntPtr.Zero){UnhookWinEvent(hook);hook=IntPtr.Zero;}
        }

        internal void Update(int flags)
        {
            if(updating || disposed)return;
            updating=true;
            try
            {
                if(enabled==0 && flags!=0)
                {
                    show=SetWinEventHook(0x8002,0x8003,IntPtr.Zero,notify,0,0,2);
                    cloak=SetWinEventHook(0x8017,0x8018,IntPtr.Zero,notify,0,0,2);
                    focus=SetWinEventHook(3,3,IntPtr.Zero,notify,0,0,2);
                }
                enabled=flags;
                if(flags==0)
                {
                    Stop(ref show);Stop(ref cloak);Stop(ref focus);
                    discover.Stop();
                }
                Apply(tray,(flags&1)!=0);
                Apply(start,(flags&2)!=0);
            }
            finally{updating=false;}
        }

        internal bool Restore()
        {
            Stop(ref show);Stop(ref cloak);Stop(ref focus);
            discover.Stop();
            enabled=0;
            return Release(tray) & Release(start);
        }
        public void Dispose(){disposed=true;Restore();}
    }
#endif
}
