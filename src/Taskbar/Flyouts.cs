// 2026/12/30 16:20:00  Xy9peng  弹窗通道升级至 v19，设置页按真实命令说明背景效果。
using System;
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
        /// <summary>按实际下发的背景命令给出显示名称，媒体只跟随底色，液态玻璃降级时显示高斯模糊。</summary>
        internal static string Caption(long material)
        {
            switch(material & 255)
            {
                case 1:return Locale.Text("Clear");
                case 2:return Locale.Text("Acrylic");
                case 3:return Locale.Text("Dark");
                case 4:return Locale.Text("Liquid");
                case 5:return Locale.Text("Gaussian");
                default:return Locale.Text("System");
            }
        }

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
        const string Channel="ClearBar.Flyout.v19";
        const uint Request=0x8380,Readiness=0x8381,Park=0x8382,Shared=0x8383,Stage=0x8384;
        readonly NativeTransport transport=new NativeTransport();
        static readonly Probe windows=new Probe();
        readonly Func<IntPtr,bool,long> resolve;
        readonly Func<bool,long> sharedMaterial;
        readonly Action changed;
        readonly IntPtr controller;
        readonly Dispatcher dispatcher;
        readonly DispatcherTimer discover=new DispatcherTimer(DispatcherPriority.Background);
        readonly Notify notify;
        IntPtr show,cloak,focus;
        bool disposed,updating;
        int enabled,queued;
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
            internal bool Retried,RetriedHidden;
            internal Task<int> Connection;
            internal long LastMaterial,Primed;
            internal int LastPrime;
            internal string Result,PrimeIssue;
            internal Slot(bool menu){Menu=menu;}
        }

        internal FlyoutService(IntPtr client,Func<IntPtr,bool,long> lookup,Func<bool,long> shared,Action refresh)
        {
            controller=client;
            resolve=lookup;
            sharedMaterial=shared;
            changed=refresh;
            dispatcher=Dispatcher.CurrentDispatcher;
            notify=OnEvent;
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
        IntPtr Find(Slot slot,bool includeHidden,out uint owner,out bool hidden)
        {
            owner=0;
            hidden=false;
            IntPtr found=IntPtr.Zero,window=IntPtr.Zero,standby=IntPtr.Zero;
            uint standbyOwner=0;
            bool ambiguous=false;
            string kind=slot.Menu?Menu:Overflow;
            for(int n=0;n<128;n++)
            {
                window=Probe.FindWindowEx(IntPtr.Zero,window,kind,null);
                if(window==IntPtr.Zero)
                {
                    if(found!=IntPtr.Zero || ambiguous || standby==IntPtr.Zero)return found;
                    owner=standbyOwner;
                    hidden=true;
                    return standby;
                }
                int cloaked=0;
                bool shown=IsWindowVisible(window);
                if(shown && DwmGetWindowAttribute(window,14,out cloaked,4)!=0)continue;
                shown=shown && cloaked==0;
                if(!shown && (!includeHidden || found!=IntPtr.Zero || ambiguous))continue;
                uint pid=windows.Owner(window);
                if(pid==0)continue;
                if(slot.Menu?!NativeTransport.IsStartWindowOwner(pid):pid!=transport.Shell)continue;
                // 只预置唯一、身份确认的隐藏宿主。可见弹窗始终优先。
                if(!shown)
                {
                    ambiguous=standby!=IntPtr.Zero;
                    standby=window;
                    standbyOwner=pid;
                    continue;
                }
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
            return Submit(receiver,client,value,false,false,out reason);
        }

        internal static FlyoutReply Submit(IntPtr receiver,IntPtr client,long value,bool common,bool hidden,out FlyoutReadiness reason)
        {
            reason=FlyoutReadiness.Unknown;
            IntPtr reply;
            // 已挂起的系统宿主不应拖住另一个弹窗或控制台。
            if(receiver==IntPtr.Zero || client==IntPtr.Zero || (hidden && !common) ||
                SendMessageTimeout(receiver,hidden?Stage:common?Shared:Request,client,new IntPtr(value),0x22,hidden?16u:120u,out reply)==IntPtr.Zero)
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

        // 同一次打开沿用原来的 30 秒间隔。重新展开时，等上次诊断连接的复用期结束即可再试。
        internal static bool RetryConnection(uint sinceAttempt,uint sinceOpen)
        {
            return sinceAttempt>=30000 || (sinceAttempt>=7500 && sinceAttempt>sinceOpen);
        }

        // 初次连接完成后，开始菜单宿主可能还未创建接收端。仅允许在原冷却期后补一次隐藏连接。
        internal static bool RetryHiddenMenu(bool menu,bool retried,uint sinceAttempt)
        {
            return menu && !retried && sinceAttempt>=7500;
        }

        // 刚弹出时尽早接住异步编译的首帧。长时间未就绪则降回原来的检查频率。
        internal static int RetryDelay(uint elapsed)
        {
            return elapsed<96?8:elapsed<320?24:80;
        }

        // 已确认挂载的同一材质由系统自行显隐。入场和退场期间跳过重复请求，
        // 连续开关仍在原生端 5 秒失联保护前留出续期时间。
        internal static bool KeepAttached(uint sinceChange,uint sinceReply,bool hidden)
        {
            return sinceReply<3000 && (sinceChange<450 || (hidden && sinceReply<1500));
        }

        void RetrySoon(uint elapsed)
        {
            var delay=TimeSpan.FromMilliseconds(RetryDelay(elapsed));
            if(discover.IsEnabled && discover.Interval<=delay)return;
            discover.Interval=delay;
            discover.Start();
        }

        internal static bool ParkBrush(IntPtr receiver,IntPtr client)
        {
            IntPtr reply;
            return receiver!=IntPtr.Zero && client!=IntPtr.Zero &&
                SendMessageTimeout(receiver,Park,client,IntPtr.Zero,0x22,120,out reply)!=IntPtr.Zero &&
                reply.ToInt64()==(int)FlyoutReply.Applied;
        }

        bool Release(Slot slot,bool closing=false)
        {
            if(slot.Receiver!=IntPtr.Zero && Endpoint(slot.Window,slot.Owner)==slot.Receiver &&
                !(closing?ParkBrush(slot.Receiver,controller):Send(slot.Receiver,controller,0)))return false;
            slot.Retried=false;
            slot.Window=slot.Monitor=slot.Receiver=IntPtr.Zero;
            slot.Owner=0;
            slot.PrimeIssue=null;
            slot.Primed=0;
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
            long common=wanted?sharedMaterial(slot.Menu):0;
            uint owner=0;
            bool hidden=false;
            IntPtr window=wanted?Find(slot,common!=0,out owner,out hidden):IntPtr.Zero;
            IntPtr monitor=window==IntPtr.Zero || hidden?IntPtr.Zero:DisplayTarget.MonitorFromWindow(window,0);
            long material=hidden?common:monitor==IntPtr.Zero?0:resolve(monitor,slot.Menu);
            bool shared=common!=0 && material==common;
            bool changedHost=window!=slot.Window || owner!=slot.Owner;
            // 同一宿主在统一材质下展开或收起时保留原树，不能先拆再挂。
            if(changedHost || material==0 || (!shared && monitor!=slot.Monitor))
            {
                if(!Release(slot,wanted && window==IntPtr.Zero))return;
            }
            if(!wanted || ((hidden || material==0) && slot.Result=="Loading"))
            {
                bool pending=slot.Result!=null;
                slot.Result=null;
                if(pending)changed();
            }
            if(material==0)return;
            if(window!=slot.Window || monitor!=slot.Monitor)
            {
                slot.Window=window;
                slot.Monitor=monitor;
                slot.Owner=owner;
                slot.Opened=Environment.TickCount;
                slot.PrimeIssue=null;
                slot.Retried=false;
            }
            IntPtr receiver=Endpoint(window,owner);
            if(!shared || receiver!=slot.Receiver || slot.Primed!=material)slot.Primed=0;
            if(slot.Primed!=0)
            {
                int now=Environment.TickCount;
                if(KeepAttached(unchecked((uint)(now-slot.Opened)),unchecked((uint)(now-slot.LastPrime)),hidden))return;
            }
            if(receiver==IntPtr.Zero)
            {
                int now=Environment.TickCount;
                uint sinceOpen=unchecked((uint)(now-slot.Opened));
                uint sinceAttempt=unchecked((uint)(now-slot.Attempted));
                if(slot.Connecting!=owner || (slot.Connection!=null && slot.Connection.IsCompleted &&
                    (hidden?RetryHiddenMenu(slot.Menu,slot.RetriedHidden,sinceAttempt):RetryConnection(sinceAttempt,sinceOpen))))
                {
                    slot.RetriedHidden=hidden && slot.Connecting==owner;
                    slot.Connecting=owner;
                    slot.Attempted=now;
                    slot.Connection=slot.Menu?NativeTransport.ConnectMenu(window,owner):transport.Connect(owner);
                }
                bool waiting=(sinceOpen<2400 || unchecked((uint)(now-slot.Attempted))<2400) &&
                    (slot.Connection==null || !slot.Connection.IsCompleted ||
                    (slot.Connection.Status==TaskStatus.RanToCompletion && slot.Connection.Result>=0));
                if(hidden)
                {
                    if(waiting)RetrySoon(Math.Min(sinceOpen,unchecked((uint)(now-slot.Attempted))));
                    return;
                }
                if(waiting)RetrySoon(sinceOpen);
                else if(Engine.Logging && slot.Result!="FlyoutUnavailable")
                {
                    RenderTrace.Flyout(slot.Menu,"NoReceiver");
                    TaskbarGuard.Log((slot.Menu?"Start menu ":"Tray overflow ")+"NoReceiver");
                }
                Report(slot,monitor,material,waiting?"Loading":"FlyoutUnavailable");
                return;
            }
            // 包括超时的请求也必须跟踪，退出或换屏时主动尝试撤销。
            slot.Receiver=receiver;
            FlyoutReadiness reason=FlyoutReadiness.Unknown;
            bool current=Endpoint(window,owner)==receiver &&
                (hidden? !Visible(window):Visible(window) && DisplayTarget.MonitorFromWindow(window,0)==monitor);
            var reply=current?Submit(receiver,controller,material,shared,hidden,out reason):FlyoutReply.Failed;
            uint elapsed=unchecked((uint)(Environment.TickCount-slot.Opened));
            if(shared && reply==FlyoutReply.Applied)
            {
                if(hidden && Engine.Logging && slot.Primed!=material)
                    TaskbarGuard.Log((slot.Menu?"Start menu ":"Tray overflow ")+"Primed");
                slot.PrimeIssue=null;
                slot.Primed=material;
                slot.LastPrime=Environment.TickCount;
            }
            else slot.Primed=0;
            if(hidden)
            {
                // 预置仅说明隐藏模板已就绪，不更新用户看到的实际应用状态。
                if(reply!=FlyoutReply.Applied)
                {
                    if(!current || (reply==FlyoutReply.Preparing && elapsed<240))RetrySoon(elapsed);
                    else if(Engine.Logging)
                    {
                        string issue=reply==FlyoutReply.Preparing?"Deferred":reason.ToString();
                        if(slot.PrimeIssue!=issue)TaskbarGuard.Log((slot.Menu?"Start menu ":"Tray overflow ")+"Prime "+issue);
                        slot.PrimeIssue=issue;
                    }
                }
                return;
            }
            // 弹窗可能在检测和回执之间收起。此时撤销材质，保留真实失败的报告。
            if(reply==FlyoutReply.Failed && reason==FlyoutReadiness.Unknown && !Visible(window))
            {
                // 检测后立即收起，统一材质仍属同一宿主。下次按实际显隐复核，不在退场时拆背景。
                if(shared){RetrySoon(0);return;}
                if(Release(slot,true) && slot.Result=="Loading"){slot.Result=null;changed();}
                return;
            }
            // 入场或切换焦点时偶发超时。仍是原窗口、原屏和原接收端才补一次，避免立刻拆掉已生效的背景。
            bool retry=reply==FlyoutReply.Failed && reason==FlyoutReadiness.Unknown && !slot.Retried &&
                Visible(window) && DisplayTarget.MonitorFromWindow(window,0)==monitor && Endpoint(window,owner)==receiver;
            if(reply==FlyoutReply.Preparing || Initializing(reason,elapsed) || retry)
            {
                slot.Retried=retry;
                RetrySoon(retry?0:elapsed);
                Report(slot,monitor,material,"Loading");
                return;
            }
            slot.Retried=false;
            if(reply!=FlyoutReply.Applied)
            {
                // 使用本次请求的固定结果，不另行连接，不记录窗口、标题或用户内容。
                if(Engine.Logging && (slot.Result!="FlyoutUnavailable" || slot.LastMaterial!=material || slot.LastMonitor!=monitor))
                {
                    RenderTrace.Flyout(slot.Menu,reason.ToString());
                    TaskbarGuard.Log((slot.Menu?"Start menu ":"Tray overflow ")+reason);
                }
                // 原生端给出失败原因时已撤销动画。保留本次打开时间，不能让每次心跳重启重试期。
                // 超时或未知回执仍需主动撤销。
                if(reason==FlyoutReadiness.Unknown)Release(slot);
                Report(slot,monitor,material,"FlyoutUnavailable");
                return;
            }
            // 只在结果改变时记录固定回执，避免把连接、编译或准备状态当成已应用。
            if(Engine.Logging && (slot.Result!="FlyoutApplied" || slot.LastMaterial!=material || slot.LastMonitor!=monitor))
            {
                RenderTrace.Flyout(slot.Menu,"Applied");
                TaskbarGuard.Log((slot.Menu?"Start menu ":"Tray overflow ")+"Applied");
            }
            Report(slot,monitor,material,"FlyoutApplied");
        }

        void OnEvent(IntPtr hook,uint kind,IntPtr window,int obj,int child,uint thread,uint time)
        {
            if(disposed || enabled==0 || window==IntPtr.Zero || obj!=0 || child!=0)return;
            string name=window==tray.Window?Overflow:window==start.Window?Menu:WindowClass(window);
            int mask=enabled&(name==Overflow?1:name==Menu?2:0);
            if(mask==0)return;
            // 两类通知可在同一轮到达。只处理相应弹窗，避免托盘操作等待开始菜单。
            if(queued!=0){queued|=mask;return;}
            queued=mask;
            dispatcher.BeginInvoke(DispatcherPriority.Normal,new Action(delegate
            {
                int pending=queued;
                queued=0;
                if(!disposed && enabled!=0)Update(enabled,pending);
            }));
        }

        static void Stop(ref IntPtr hook)
        {
            if(hook!=IntPtr.Zero){UnhookWinEvent(hook);hook=IntPtr.Zero;}
        }

        internal void Update(int flags,int mask=3)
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
                if((mask&1)!=0)Apply(tray,(flags&1)!=0);
                if((mask&2)!=0)Apply(start,(flags&2)!=0);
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
