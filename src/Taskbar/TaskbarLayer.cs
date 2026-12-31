// 2026/12/30 16:07:00  Xy9peng  合成模式按四组独立选色处理前景，仅启用输入法或箭头选色时查询对应范围。
// 2026/12/30 15:30:00  Xy9peng  兼容合成沿用现有后台查询，仅给确认的托盘展开按钮和输入指示器的中性像素上色。
// 2026/12/29 18:10:54  Xy9peng  原生背景刚退出时，只给空白首帧两次重取机会，常规取帧频率不变。
// 2026/12/29 17:40:26  Xy9peng  从物理边缘识别分隔线与托盘，侧栏按行处理，避免旋转画面或分配额外帧。
// 2026/12/29 16:16:35  Xy9peng  兼容合成复用时钟的后台查询，严格按相邻快捷设置按钮的边界给中性图标着色。
// 2026/12/28 12:52:10  Xy9peng  合成前景、文字和恢复操作仅针对本屏。
// 2026/12/24 14:09:53  Xy9peng  按系统时钟控件的实际范围处理子像素边缘，保留彩色图标和文字的连续覆盖率。
// 2026/12/23 18:13:23  Xy9peng  空闲时合并图标刷新，鼠标靠近后保持原交互帧率。
// 2026/12/23 16:19:17  Xy9peng  前景刷新失败时停帧并还原，交给现有检查逻辑重试。
// 2026/12/23 14:07:28  Xy9peng  分段切回前先备好完整图标与材质，一次检查保护状态，避免逐屏重复等待。
// 2026/12/23 12:49:24  Xy9peng  分离系统任务栏自身前景，原生窗口保留输入。每屏独立取帧，只使用内存。
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Threading;
using UIA=System.Windows.Automation;

namespace ClearBar
{
    // 仅供当前屏的首帧失败和恢复记录使用，不记录窗口标识或画面。
    internal enum FrameIssue { None, Geometry, InUse, Size, Changed, Print, Foreground, Deadline, Apply, Prepare,
        MissingChild, OwnerChanged, Hidden, Hung, BoundsChanged, Dpi, NoNeutralBase, SparseInk, DenseInk }

    internal sealed class TaskbarLayer
    {
        internal FrameIssue Issue
        {
            get
            {
                foreach(var bar in bars.Values)if(bar.Issue!=FrameIssue.None)return bar.Issue;
                return FrameIssue.Foreground;
            }
        }

        // 连续失败时释放旧画面并退避，桌面变化或用户重新应用会立即唤醒该屏。
        internal static int RetrySeconds(int previous)
        {
            return previous<=0?5:Math.Min(30,previous*2);
        }

        internal RenderTrace Trace {get;set;}
        readonly Probe probe;
        readonly DisplayProfile profile;
        readonly IntPtr scope;
        readonly TaskbarGuard guard;
        readonly Dictionary<IntPtr,BarImage> bars=new Dictionary<IntPtr,BarImage>();
        readonly Dictionary<IntPtr,Segments.Layout> areas=new Dictionary<IntPtr,Segments.Layout>();
        // 仅供界面线程在面板空闲时预备隐藏材质，不暴露前景像素。
        internal IReadOnlyDictionary<IntPtr,Segments.Layout> Areas { get { return areas; } }
        readonly DispatcherTimer refresh=new DispatcherTimer(DispatcherPriority.Background);
        readonly Action interrupted;
        IntPtr previousFocus;
        int activeUntil;
        Point pointer;
        int second=-1;

        [DllImport("user32.dll")]
        static extern bool GetPhysicalCursorPos(out Point position);
        [DllImport("user32.dll")]
        static extern IntPtr GetForegroundWindow();

        /// <summary>使用 protection 共享退出保护。failed 在前景失效且恢复后通知面板。仅创建计时器，构造时不更改桌面。</summary>
        internal TaskbarLayer(TaskbarGuard protection,Action failed,DisplayProbe windows,DisplayProfile settings)
        {
            guard=protection;
            probe=windows;
            scope=windows.Target.Bar;
            profile=settings;
            interrupted=failed;
            refresh.Interval=TimeSpan.FromMilliseconds(16);
            refresh.Tick+=Tick;
        }

        /// <summary>capture 读取一帧，current 核对请求是否仍有效。短暂空白时异步补采，取得首个有效帧即返回真。</summary>
        internal static async Task<bool> FirstFrame(Func<Task<bool>> capture,Func<bool> current)
        {
            if(await capture()){return true;}
            // 原生画刷已恢复时合成器仍可能给出全黑或过渡帧。沿用外层 1400 ms 总期限。
            for(int retry=0;retry<2;retry++)
            {
                if(!current()){return false;}
                await Task.Delay(retry==0?80:240);
                if(!current()){return false;}
                if(await capture()){return true;}
            }
            return false;
        }

        /// <summary>按 split 准备各屏首帧，currentRequest 校验会话。返回后台取帧任务，整条模式已运行时返回空。只在界面线程操作窗口。</summary>
        internal Task<bool[]> Prepare(IReadOnlyDictionary<IntPtr,Segments.Layout> split,Func<bool> currentRequest)
        {
            var previous=BarImage.SetThreadDpiAwarenessContext(new IntPtr(-4));
            if(previous==IntPtr.Zero)
            {
                throw new InvalidOperationException("无法核实任务栏像素位置。");
            }
            try
            {
                var current=probe.Read();
                if(current.Count==0)
                {
                    throw new InvalidOperationException("等待系统任务栏就绪。");
                }
                if(bars.Count>0)
                {
                    // 隐藏的窗口也要核对位置和归属，防止资源管理器重建后沿用旧位置。
                    bool valid=guard.Alive && current.Count==bars.Count;
                    foreach(var bar in current)
                    {
                        BarImage window;
                        if(!bars.TryGetValue(bar,out window) || !window.Check(refresh.IsEnabled))
                        {
                            valid=false;
                            break;
                        }
                    }
                    if(!valid && !Stop())
                    {
                        throw new InvalidOperationException("原始任务栏暂时无法还原。");
                    }
                }
                if(refresh.IsEnabled)
                {
                    return null;
                }
                if(!guard.EnsureMonitor())
                {
                    throw new InvalidOperationException("正在等待任务栏保护就绪。");
                }
                if(Trace!=null)Trace.BeginFrame();
                var frames=new List<Task<bool>>();
                foreach(var bar in current)
                {
                    BarImage frame;
                    if(!bars.TryGetValue(bar,out frame))
                    {
                        frame=new BarImage(bar,profile);
                        bars.Add(bar,frame);
                        if(frame.Issue!=FrameIssue.None)
                        {
                            if(Trace!=null && Trace.Detail)frame.Invalid(Trace);
                            return Task.FromResult(new[]{false});
                        }
                        areas.Add(bar,frame.Create());
                    }
                    // 分段期间不采样。切回时两屏独立读取最新内容，不显示上次隐藏前的画面。
                    Segments.Layout before;
                    split.TryGetValue(bar,out before);
                    frame.Begin(Trace);
                    frames.Add(FirstFrame(()=>frame.Capture(before),currentRequest));
                }
                return Task.WhenAll(frames);
            }
            finally
            {
                // 必须在调用者让出界面线程之前恢复其缩放上下文。
                BarImage.SetThreadDpiAwarenessContext(previous);
            }
        }

        /// <summary>在两屏有效首帧就绪后提交前景和 style 指定的 gaps 材质。返回成功状态，失败由调用方统一还原。</summary>
        internal bool Apply(GapMaterial gaps,int style)
        {
            var previous=BarImage.SetThreadDpiAwarenessContext(new IntPtr(-4));
            if(previous==IntPtr.Zero)
            {
                return false;
            }
            try
            {
                if(refresh.IsEnabled)
                {
                    return gaps.Update(areas,style);
                }
                foreach(var bar in bars.Values)
                {
                    if(!bar.Reveal())
                    {
                        return false;
                    }
                }
                if(bars.Count==0 || !gaps.Update(areas,style) || !guard.Start(areas))
                {
                    return false;
                }
                foreach(var bar in bars.Values)
                {
                    if(!bar.Check(true))
                    {
                        return false;
                    }
                }
                activeUntil=unchecked(Environment.TickCount+1000);
                refresh.Start();
                return true;
            }
            finally
            {
                BarImage.SetThreadDpiAwarenessContext(previous);
            }
        }

        /// <summary>处理计时器 sender 的事件 e。鼠标靠近任务栏或前台切换时优先刷新，其余时间降低取帧频率，无返回值。</summary>
        void Tick(object sender,EventArgs e)
        {
            try
            {
                RefreshFrames();
            }
            catch(Exception error)
            {
                TaskbarGuard.Log("frame update",error);
                Stop();
                interrupted();
            }
        }

        /// <summary>按光标活动和时钟变化给各屏排队取帧，已有帧异常时停止合成并通知主窗口。无参数和返回值。</summary>
        void RefreshFrames()
        {
            int now=Environment.TickCount;
            Point pos;
            bool hasPoint=GetPhysicalCursorPos(out pos);
            var focus=GetForegroundWindow();
            if(focus!=previousFocus)
            {
                previousFocus=focus;
                activeUntil=unchecked(now+550);
            }
            bool moved=hasPoint && pos!=pointer;
            pointer=pos;
            bool protectedNow=guard.Alive;
            foreach(var image in bars.Values)
            {
                if(moved && image.Near(pos))
                {
                    activeUntil=unchecked(now+360);
                }
                if(image.Failed || !protectedNow)
                {
                    if(!protectedNow)RenderTrace.Guard("Lost");
                    FrameIssue cause=image.Issue==FrameIssue.None?FrameIssue.Apply:image.Issue;
                    bool restored=Stop();
                    if(Trace!=null && Engine.Logging)
                    {
                        string loss=Trace.Loss(cause,5,restored,Environment.TickCount,Trace.Frame);
                        if(loss!=null)Diagnostics.RenderBatch(loss);
                    }
                    interrupted();
                    return;
                }
            }
            // 时钟跨秒立即刷新。指针静止时不持续以动画频率重绘全部图标。
            int current=DateTime.Now.Second;
            bool interactive=unchecked(activeUntil-now)>0;
            // 静止时仅轮询位置，跨秒更新时钟；播放画面由独立背景提供，不需要重取系统图标。
            var interval=TimeSpan.FromMilliseconds(interactive?16:32);
            if(refresh.Interval!=interval){refresh.Interval=interval;}
            bool active=second!=current || interactive;
            second=current;
            foreach(var image in bars.Values)
            {
                image.Queue(now,active);
            }
        }

        /// <summary>停帧并还原原生窗口。切入分段时传入 park 以保留隐藏的画布；退出、异常或变更显示器时释放。返回是否已还原。</summary>
        internal bool Stop(bool park=false)
        {
            refresh.Stop();
            bool restored=scope==IntPtr.Zero || guard.Stop(scope);
            foreach(var image in bars.Values)
            {
                if(park && restored)
                {
                    image.Hide();
                }
                else
                {
                    image.Dispose();
                }
            }
            if(!park || !restored)
            {
                areas.Clear();
                bars.Clear();
            }
            return restored;
        }
    }

    internal sealed class BarImage : NativeWindow,IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] internal struct Bounds {internal int l,t,r,b;}
        [StructLayout(LayoutKind.Sequential)] struct Blend {internal byte op,flags,alpha,format;}
        [StructLayout(LayoutKind.Sequential)] struct BitmapInfo {internal int size,w,h;internal ushort planes,depth;internal int compression,image,x,y,used,important;}
        [DllImport("user32.dll")] internal static extern IntPtr SetThreadDpiAwarenessContext(IntPtr dpi);
        [DllImport("user32.dll")] internal static extern bool GetWindowRect(IntPtr h,out Bounds r);
        /// <summary>按 command 切换自有前景窗口 h 的可见性，返回切换前的显示状态。</summary>
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int command);
        [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h,IntPtr dc,uint flags);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr w,IntPtr after,int x,int y,int width,int height,uint flags);
        [DllImport("user32.dll",SetLastError=true)] static extern bool UpdateLayeredWindow(IntPtr w,IntPtr dst,ref Point pt,ref Size size,IntPtr src,ref Point origin,uint color,ref Blend blend,uint flags);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc,ref BitmapInfo info,int kind,out IntPtr bits,IntPtr file,int offset);
        [DllImport("gdi32.dll")] static extern bool GdiFlush();
        [DllImport("user32.dll")]
        static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")]
        static extern bool IsHungAppWindow(IntPtr h);
        [DllImport("user32.dll")]
        static extern int GetWindowLong(IntPtr h,int index);
        [DllImport("user32.dll")]
        static extern IntPtr GetWindow(IntPtr h,uint direction);

        readonly Probe probe=new Probe();
        readonly IntPtr bar,child;
        readonly uint owner;
        readonly Bounds area;
        readonly int width,height;
        readonly BarAxes axes;
        readonly bool leading;
        readonly int[] captured,pixels;
        readonly int[] histogram=new int[256];
        TrayBounds tray;
        int lastTray;
        Task<TrayBounds> trayLookup;
        IntPtr dc,bmp,bits,old;
        int[] extra;
        int lastExtra,lastFrame,failures;
        Task<bool> pending;
        volatile bool closed;
        volatile bool enabled;
        internal bool Failed {get;private set;}
        internal volatile FrameIssue Issue;
        bool parentFrame,triedParent;
        int slot,attempt,frameNumber,order,epoch;
        internal void Begin(RenderTrace trace)
        {
            order=0;
            epoch=Diagnostics.Epoch;
            frameNumber=trace!=null && trace.Detail?trace.Frame:0;
            if(frameNumber!=0){slot=trace.Slot;attempt=trace.Attempt;}
        }
        internal void Invalid(RenderTrace trace)
        {
            Diagnostics.RenderBatch(new FrameSample().Lines(trace.Slot,trace.Attempt,trace.Frame,1,false,false,
                Math.Max(0,area.r-area.l),Math.Max(0,area.b-area.t),Issue,0));
        }

        readonly DisplayProfile profile;
        /// <summary>绑定 settings，读取系统任务栏 window 的物理尺寸和内容层，拒绝异常布局或已有外观。</summary>
        internal BarImage(IntPtr window,DisplayProfile settings=null)
        {
            profile=settings??Engine.Editing;
            bar=window;
            owner=probe.Owner(bar);
            child=probe.Content(bar);
            if(owner==0)Issue=FrameIssue.OwnerChanged;
            else if(child==IntPtr.Zero)Issue=FrameIssue.MissingChild;
            else if(!GetWindowRect(bar,out area))Issue=FrameIssue.Geometry;
            else Issue=GeometryIssue();
            if(Issue!=FrameIssue.None)return;
            if(!TaskbarGuard.Available(bar) || !TaskbarGuard.Available(child))
            {
                Issue=FrameIssue.InUse;
                return;
            }
            width=area.r-area.l;
            height=area.b-area.t;
            axes=new BarAxes(width,height);
            if(!axes.Valid(16384))
            {
                Issue=FrameIssue.Size;
                return;
            }
            leading=axes.LeadingEdge(area.l,area.t,Screen.FromHandle(bar).Bounds);
            captured=new int[width*height];
            pixels=new int[captured.Length];
        }

        FrameIssue GeometryIssue()
        {
            Bounds a,b;
            if(probe.Owner(bar)!=owner || probe.Content(bar)!=child || probe.Owner(child)!=owner)return FrameIssue.OwnerChanged;
            if(!IsWindowVisible(bar) || !IsWindowVisible(child))return FrameIssue.Hidden;
            if(IsHungAppWindow(bar))return FrameIssue.Hung;
            if(!GetWindowRect(bar,out a) || !GetWindowRect(child,out b))return FrameIssue.Geometry;
            return a.Equals(area) && b.Equals(area)?FrameIssue.None:FrameIssue.BoundsChanged;
        }

        /// <summary>检查前景所在的物理位置、归属和样式，active 表示已经启用。返回是否有效，必要时调整本程序窗口层级。</summary>
        internal bool Check(bool active)
        {
            if(GeometryIssue()!=FrameIssue.None)return false;
            if(active)
            {
                if(!TaskbarGuard.Matches(bar) || !TaskbarGuard.Matches(child))
                {
                    return false;
                }
                enabled=true;
                if(GetWindow(Handle,3)!=bar && !SetWindowPos(Handle,bar,area.l,area.t,width,height,0x0250))
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>根据物理坐标 pos 判断指针是否接近本屏任务栏，返回是否加速刷新，无副作用。</summary>
        internal bool Near(Point pos)
        {
            return axes.Vertical?
                pos.Y>=area.t && pos.Y<area.b && pos.X>=area.l-width/2 && pos.X<area.r+width/2:
                pos.X>=area.l && pos.X<area.r && pos.Y>=area.t-height/2 && pos.Y<area.b+height/2;
        }

        /// <summary>为当前任务栏创建隐藏的鼠标穿透窗口和缓冲区。无参数，返回材质层需要的布局。</summary>
        internal Segments.Layout Create()
        {
            dc=CreateCompatibleDC(IntPtr.Zero);
            var info=new BitmapInfo{size=40,w=width,h=-height,planes=1,depth=32};
            bmp=CreateDIBSection(dc,ref info,0,out bits,IntPtr.Zero,0);
            if(dc==IntPtr.Zero || bmp==IntPtr.Zero || bits==IntPtr.Zero)
            {
                throw new InvalidOperationException("无法创建前景缓冲区。");
            }
            old=SelectObject(dc,bmp);
            if(old==IntPtr.Zero || old==new IntPtr(-1))
            {
                throw new InvalidOperationException("无法准备前景画布。");
            }
            CreateHandle(new CreateParams{Caption="ClearBar.Foreground",Style=unchecked((int)0x80000000),
                ExStyle=0x080800A0,X=area.l,Y=area.t,Width=width,Height=height});
            return new Segments.Layout{Owner=owner,Content=child,Width=width,Height=height,Start=0,End=axes.Length,Front=Handle};
        }

        /// <summary>复查窗口归属，提交刚刚读取的新帧并显示在原生任务栏后方。无参数，返回是否成功。</summary>
        internal bool Reveal()
        {
            if(closed || pending!=null || !Check(false) || !Present() ||
                !SetWindowPos(Handle,bar,area.l,area.t,width,height,0x0250))
            {
                return false;
            }
            failures=0;
            Failed=false;
            lastExtra=0;
            triedParent=false;
            return true;
        }

        /// <summary>隐藏本程序自己的前景，禁止在途采样再次显示它。无参数及返回值。</summary>
        internal void Hide()
        {
            if(enabled)
            {
                enabled=false;
                ShowWindow(Handle,0);
            }
        }

        /// <summary>检查系统任务栏中是否存在额外可见分层控件，如硬件监视器。返回是否需要补充父层，不访问外部应用内容。</summary>
        bool HasExtra()
        {
            IntPtr sibling=IntPtr.Zero;
            for(int i=0;i<64;i++)
            {
                sibling=Probe.FindWindowEx(bar,sibling,null,null);
                if(sibling==IntPtr.Zero)
                {
                    break;
                }
                Bounds box;
                if(sibling!=child && IsWindowVisible(sibling) && (GetWindowLong(sibling,-20)&0x80000)!=0 &&
                    GetWindowRect(sibling,out box) && box.r>box.l && box.b>box.t &&
                    box.l>=area.l && box.r<=area.r && box.t>=area.t && box.b<=area.b)
                {
                    return true;
                }
            }
            return false;
        }

        // 单一灰底只能反推覆盖率下界。图标内部的渐变、浅色底板及其分界已是最终 RGB，
        // 再扣除灰底会让桌面颜色穿进实心部分。只用相邻像素判断位置，不对图像做平滑。
        static bool Ink(int p,int mid)
        {
            if(p==0) return false;
            int r=(p>>16)&255,g=(p>>8)&255,b=p&255;
            int high=Math.Max(r,Math.Max(g,b)),low=Math.Min(r,Math.Min(g,b));
            int distance=Math.Max(high-mid,mid-low);
            // 中性的系统悬停底板仍需透出背景，带有轻微色调的浅灰图标则可作为实心参照。
            return high-low>=12 || distance>=56 || (high!=low && distance>=8);
        }

        static bool Similar(int p,int mid,int r,int g,int b)
        {
            return Math.Abs(((p>>16)&255)-r)<=8 && Math.Abs(((p>>8)&255)-g)<=8 &&
                Math.Abs((p&255)-b)<=8 && Ink(p,mid);
        }

        static bool Tinted(int p){return ((p^(p>>8))&0xffff)!=0;}

        // 一条水平或垂直的细线不足以确定原色，要求它至少组成一个 2×2 的同色块。
        static bool SolidBlock(int[] source,int i,int w,int p)
        {
            bool left=source[i-1]==p,right=source[i+1]==p;
            if(!left && !right) return false;
            return (source[i-w]==p && ((left && source[i-w-1]==p) || (right && source[i-w+1]==p))) ||
                (source[i+w]==p && ((left && source[i+w-1]==p) || (right && source[i+w+1]==p)));
        }

        static bool FilledSide(int[] source,int i,int step,int mid)
        {
            int p=source[i+step];
            // 浅色底板上的深色图案会经过接近灰底的过渡色，仅跨过一个仍有色调的中间像素。
            return Ink(p,mid) || (Tinted(p) && Ink(source[i+2*step],mid));
        }

        static bool SaturatedEdge(int p,int mid)
        {
            int r=(p>>16)&255,g=(p>>8)&255,b=p&255;
            int low=Math.Min(r,Math.Min(g,b));
            return (mid*(255-Math.Max(r,Math.Max(g,b))+low)+127)/255==low;
        }

        static bool Interior(int[] source,int i,int w,int mid,int r,int g,int b)
        {
            if(FilledSide(source,i,-1,mid) && FilledSide(source,i,1,mid) &&
               FilledSide(source,i,-w,mid) && FilledSide(source,i,w,mid)) return true;
            // 靠近轮廓时，至少要有向内延伸的二维色块。单行文字和抗锯齿过渡仍走覆盖率估计。
            if(!Ink(source[i],mid)) return false;
            int dx=Similar(source[i-1],mid,r,g,b)?-1:Similar(source[i+1],mid,r,g,b)?1:0;
            if(dx==0) return false;
            return (Similar(source[i-w],mid,r,g,b) && Similar(source[i-w+dx],mid,r,g,b)) ||
                   (Similar(source[i+w],mid,r,g,b) && Similar(source[i+w+dx],mid,r,g,b));
        }

        // 边缘用内侧颜色推算覆盖率，三个通道均需符合相同覆盖率。
        static int ColorCoverage(int[] source,int i,int step,int cross,int mid,int r,int g,int b,int minimum)
        {
            // 只在边缘外侧能找到底色时才扣底。跨两像素采样，避免把第一层半透明边当成底板。
            int outside=source[i-2*step];
            if(outside!=0 && (outside&0xffffff)!=mid*0x010101) return 256;
            // 内部细线与外部灰底之间若还隔着另一种颜色，就不能把灰底当作这条细线的背景。
            int adjacent=source[i-step];
            if(adjacent!=0 && (Math.Abs(((adjacent>>16)&255)-mid)>Math.Abs(r)+1 ||
                Math.Abs(((adjacent>>8)&255)-mid)>Math.Abs(g)+1 || Math.Abs((adjacent&255)-mid)>Math.Abs(b)+1))
                return 256;
            int sample=source[i+2*step];
            if(sample!=source[i+2*step+cross] && sample!=source[i+2*step-cross]) return 256;
            int dr=((sample>>16)&255)-mid,dg=((sample>>8)&255)-mid,db=(sample&255)-mid;
            // 浅灰图标的饱和度可能很低，只要求内侧参照有色调并且与底色有足够的距离。
            // 完全中性的参照可能是悬停底板或文字，此时不推断它原本不透明。
            if(dr==dg && dg==db) return 256;
            int length=dr*dr+dg*dg+db*db;
            if(length<100) return 256;
            int a=((r*dr+g*dg+b*db)*255+length/2)/length;
            if(a<0 || a>255 || Math.Abs(255*r-a*dr)>255 || Math.Abs(255*g-a*dg)>255 ||
                Math.Abs(255*b-a*db)>255) return 256;
            return Math.Max(minimum,a);
        }

        static int EdgeCoverage(int[] source,int i,int w,int mid,int r,int g,int b,int minimum)
        {
            int horizontal=Math.Min(ColorCoverage(source,i,1,w,mid,r,g,b,minimum),
                ColorCoverage(source,i,-1,w,mid,r,g,b,minimum));
            int vertical=Math.Min(ColorCoverage(source,i,w,1,mid,r,g,b,minimum),
                ColorCoverage(source,i,-w,1,mid,r,g,b,minimum));
            return Math.Min(horizontal,vertical);
        }

        /// <summary>将 data 的 w×h 任务栏前景分离到 output，hist 统计中性底色，split 标明裁剪区。
        /// clockStart 至 clockEnd 使用 letters，iconStart 至 iconEnd 使用 icons。input 和 arrow 分别作用于 marks 已核验的语言和展开按钮。范围沿长边计，leading 表示顶部或左侧，返回能否可靠分离。</summary>
        internal static bool Separate(int[] data,int w,int h,int[] hist,Segments.Layout split=null,
            int clockStart=0,int clockEnd=0,int letters=0,int[] output=null,int iconStart=0,int iconEnd=0,int icons=0,bool leading=false,
            TrayBounds marks=default(TrayBounds),int input=0,int arrow=0)
        {
            return SeparateResult(data,w,h,hist,split,clockStart,clockEnd,letters,output,iconStart,iconEnd,icons,
                leading,marks,input,arrow)==FrameIssue.None;
        }

        internal static FrameIssue SeparateResult(int[] data,int w,int h,int[] hist,Segments.Layout split=null,
            int clockStart=0,int clockEnd=0,int letters=0,int[] output=null,int iconStart=0,int iconEnd=0,int icons=0,bool leading=false,
            TrayBounds marks=default(TrayBounds),int input=0,int arrow=0,FrameSample sample=null)
        {
            var axes=new BarAxes(w,h);
            if(output==null){output=data;data=(int[])data.Clone();}
            if(split!=null)
            {
                // 系统会把被裁去的像素交回成实黑。沿圆角向两侧最多扩展一个半径，仍在布局预留的安全余量内。
                int radius=split.Square?0:(axes.Thickness+3)/4;
                if(split.Width!=w || split.Height!=h || !split.ValidGaps())
                {
                    return FrameIssue.Changed;
                }
                if(axes.Vertical)
                {
                    Array.Clear(data,(split.Start-radius)*w,(split.End-split.Start+2*radius)*w);
                    if(split.SecondStart!=0)
                        Array.Clear(data,(split.SecondStart-radius)*w,(split.SecondEnd-split.SecondStart+2*radius)*w);
                }
                else
                {
                    for(int y=0;y<h;y++)
                    {
                        Array.Clear(data,y*w+split.Start-radius,split.End-split.Start+2*radius);
                        if(split.SecondStart!=0)
                            Array.Clear(data,y*w+split.SecondStart-radius,split.SecondEnd-split.SecondStart+2*radius);
                    }
                }
            }
            Array.Clear(hist,0,hist.Length);
            // 靠桌面一侧的分隔线随停靠方向变化，行内只扫描有效列。
            int edge=Math.Max(1,(axes.Thickness+24)/48);
            int first=!axes.Vertical && !leading?w*edge:0,last=data.Length-(!axes.Vertical && leading?w*edge:0);
            int left=axes.Vertical && !leading?edge:0,right=w-(axes.Vertical && leading?edge:0);
            for(int row=first;row<last;row+=w)
            {
                for(int i=row+left;i<row+right;i+=4)
                {
                    int p=data[i],r=(p>>16)&255,g=(p>>8)&255,b=p&255;
                    if(sample!=null){sample.Samples++;if(p==0)sample.Zero++;}
                    if(p!=0 && Math.Abs(r-b)<3 && Math.Abs(r-g)<3){hist[g]++;}
                }
            }
            int mid=0;
            for(int i=1;i<256;i++)
            {
                if(hist[i]>hist[mid])
                {
                    mid=i;
                }
            }
            if(sample!=null)sample.Histogram(hist,mid,data.Length,axes.Thickness);
            if(mid<14 || mid>250 || hist[mid]<data.Length/80)
            {
                return FrameIssue.NoNeutralBase;
            }
            int foreground=0;
            bool clock=clockStart>=0 && clockStart<clockEnd && clockEnd<=axes.Length;
            bool tintIcons=clock && (icons==1 || icons==2) && iconStart>=0 && iconStart<iconEnd && iconEnd<=clockStart;
            bool tintArrow=clock && (arrow==1 || arrow==2) && marks.ArrowRight>marks.ArrowLeft && marks.ArrowRight<=clockStart;
            bool tintInput=clock && (input==1 || input==2) && marks.InputRight>marks.InputLeft && marks.InputRight<=clockStart;
            // 副屏时钟可能整体半透明。只有指定颜色时，才按多处相同的笔画实心值校准覆盖率。
            int full=mid<128?255-mid:mid;
            int spanText=full;
            if(letters!=0 && clock)
            {
                int peak=0,repeated=0;
                int begin=axes.Vertical?clockStart*w:first,stop=axes.Vertical?clockEnd*w:last;
                int x1=axes.Vertical?left:clockStart,x2=axes.Vertical?right:clockEnd;
                for(int row=begin;row<stop;row+=w)
                {
                    for(int x=x1;x<x2;x++)
                    {
                        int pixel=data[row+x];
                        if(pixel==0){continue;}
                        int gray=(((pixel>>16)&255)+2*((pixel>>8)&255)+(pixel&255)+2)>>2;
                        int strength=mid<128?gray-mid:mid-gray;
                        if(strength>peak)
                        {
                            peak=strength;
                            repeated=0;
                        }
                        if(strength==peak){repeated++;}
                    }
                }
                // 不放大低对比噪点或孤立的抗锯齿像素。中间灰阶连续映射，不将边缘拉成实心。
                if(repeated>=4 && peak*3>=2*full){spanText=peak;}
            }
            // 在原位行走，竖栏的图标和时钟区间直接乘物理行宽。未命中的像素仍写零，避免复用旧帧。
            if(first>0){Array.Clear(output,0,first);}
            if(last<data.Length){Array.Clear(output,last,data.Length-last);}
            int unit=axes.Vertical?w:1;
            if(!clock){clockStart=clockEnd=0;}
            for(int row=first;row<last;row+=w)
            {
                int offset=axes.Vertical?0:row;
                int start=offset+clockStart*unit,end=offset+clockEnd*unit;
                int iconFirst=offset+iconStart*unit,iconLast=offset+iconEnd*unit;
                int arrowFirst=offset+marks.ArrowLeft*unit,arrowLast=offset+marks.ArrowRight*unit;
                int inputFirst=offset+marks.InputLeft*unit,inputLast=offset+marks.InputRight*unit;
                if(left>0){Array.Clear(output,row,left);}
                if(right<w){Array.Clear(output,row+right,w-right);}
                for(int i=row+left;i<row+right;i++)
                {
                    int p=data[i],r=(p>>16)&255,g=(p>>8)&255,b=p&255;
                    int high=Math.Max(Math.Max(r,g),b),low=Math.Min(Math.Min(r,g),b);
                    if(p==0 || (high==mid && low==mid))
                    {
                        output[i]=0;
                        continue;
                    }
                    bool inside=i>=2*w && i<data.Length-2*w && i>=row+2 && i<row+w-2;
                    bool noise=Math.Max(high-mid,mid-low)<=5 && high-low<=3;
                    if(noise && (!inside || (i>=start && i<end) ||
                        (high==low && !Tinted(data[i-2]) && !Tinted(data[i+2]) && !Tinted(data[i-2*w]) && !Tinted(data[i+2*w]))))
                    {
                        output[i]=0;
                        continue;
                    }
                    if(!noise) foreground++;
                    if(i>=start && i<end)
                    {
                        // 在时钟的小字号文字内合并 ClearType 三个通道的覆盖率，避免明暗背景切换时留下红蓝轮廓。
                        int luminance=(r+2*g+b+2)>>2;
                        bool light=luminance>mid;
                        int span=light?255-mid:mid;
                        if(light==(mid<128)){span=spanText;}
                        int coverage=(Math.Abs(luminance-mid)*255+span/2)/span;
                        bool white=letters==0?light:letters==1;
                        output[i]=(coverage<<24)|(white?coverage*0x010101:0);
                        continue;
                    }
                    // 灰底给 RGB 三通道增加同一数值。若按色差反算的底色恰好等于最低通道，
                    // 色差就是饱和图标的覆盖率，避免用接近 0 的分母放大取整误差。
                    int alpha=high-low;
                    int basePart=(mid*(255-alpha)+127)/255;
                    bool colored=inside && alpha>0 && alpha<255;
                    if(colored && !noise && SolidBlock(data,i,w,p))
                    {
                        output[i]=p|unchecked((int)0xff000000);
                        continue;
                    }
                    bool saturated=basePart==low && !noise;
                    if(!saturated) alpha=Math.Max((high-mid)*255/(255-mid),(mid-low)*255/mid);
                    if(inside && alpha<255)
                    {
                        int inferred=EdgeCoverage(data,i,w,mid,r-mid,g-mid,b-mid,alpha);
                        if(inferred<=255) alpha=inferred;
                        // 单点满足饱和色方程，也可能只是渐变中的一次取整。两侧同样满足才保留连续斜坡。
                        else if(colored && Interior(data,i,w,mid,r,g,b) && (!saturated ||
                            (!(SaturatedEdge(data[i-1],mid) && SaturatedEdge(data[i+1],mid)) &&
                             !(SaturatedEdge(data[i-w],mid) && SaturatedEdge(data[i+w],mid))))) alpha=255;
                        else if(noise){output[i]=0;continue;}
                    }
                    // 保持原有抗锯齿覆盖率。彩色状态层、通知图标和时钟均不走该分支。
                    int ink=tintInput && i>=inputFirst && i<inputLast?input:
                        tintArrow && i>=arrowFirst && i<arrowLast?arrow:
                        tintIcons && i>=iconFirst && i<iconLast?icons:0;
                    if(ink!=0 && high-low<=20)
                    {
                        output[i]=(alpha<<24)|(ink==1?alpha*0x010101:0);
                        continue;
                    }
                    basePart=(mid*(255-alpha)+127)/255;
                    output[i]=(alpha<<24)|(Math.Min(alpha,Math.Max(r-basePart,0))<<16)|
                        (Math.Min(alpha,Math.Max(g-basePart,0))<<8)|Math.Min(alpha,Math.Max(b-basePart,0));
                }
            }
            if(sample!=null)sample.Ink=foreground;
            if(foreground<=axes.Thickness)return FrameIssue.SparseInk;
            return foreground>=data.Length/2?FrameIssue.DenseInk:FrameIssue.None;
        }

        // 兼容合成分别识别系统时钟、快捷设置、输入指示器和展开按钮，不把中间的空隙或应用图标并入。
        internal struct TrayBounds
        {
            internal int ClockLeft,ClockRight,IconLeft,IconRight;
            internal int ArrowLeft,ArrowRight,InputLeft,InputRight;
            Rectangle left,middle,right;
            bool ambiguousArrow,ambiguousInput;

            /// <summary>仅比对 Windows 通知区自身的普通按钮。名称只用于本次匹配，不保留名称或输入法信息。</summary>
            internal static string Indicator(string id,string name)
            {
                if(id!="SystemTrayIcon" || string.IsNullOrEmpty(name))return "";
                switch(name)
                {
                    case "显示隐藏的图标":case "显示隐藏图标":case "顯示隱藏的圖示":case "顯示隱藏的圖標":
                    case "Show hidden icons":case "隠れているインジケーターを表示します":case "숨겨진 아이콘 표시":
                    case "Отображать скрытые значки":case "Ausgeblendete Symbole einblenden":
                    case "Hiển thị biểu tượng ẩn":case "Pokaż ukryte ikony":return "Arrow";
                }
                foreach(string caption in InputCaptions)
                    if(name.IndexOf(caption,StringComparison.OrdinalIgnoreCase)>=0)return "Input";
                return "";
            }

            static readonly string[] InputCaptions={"输入指示器","輸入指示器","Input indicator","入力インジケーター",
                "입력 도구 모음","입력 표시기","Индикатор ввода","Eingabeindikator","Chỉ báo nhập","Wskaźnik wprowadzania"};

            /// <summary>只记录已筛选的系统按钮 kind 与沿栏区间 x、end。width、height 表示栏长和厚度。</summary>
            internal void Add(string kind,int x,int end,int width,int height)
            {
                if(x<0 || end<=x || end>width || width-end>height*7){return;}
                int size=end-x;
                if(kind=="SystemTray.OmniButton")
                {
                    if(size>=height*.85 && size<=height*3 && width-end<=height*1.5 && end>ClockRight)
                    {
                        ClockLeft=x;
                        ClockRight=end;
                    }
                    return;
                }
                if(size<height*.24 || size>height*1.5){return;}
                if(kind=="Arrow")
                {
                    if(ArrowRight!=0)ambiguousArrow=true;
                    ArrowLeft=x;
                    ArrowRight=end;
                    return;
                }
                if(kind=="Input")
                {
                    if(InputRight==0){InputLeft=x;InputRight=end;}
                    else if(InputRight==x){InputRight=end;}
                    else if(InputLeft==end){InputLeft=x;}
                    else{ambiguousInput=true;}
                    return;
                }
                var box=new Rectangle(x,0,size,height);
                if(kind=="SystemTray.OmniButtonRight"){right=box;}
                else if(kind=="SystemTray.OmniButtonCenter"){middle=box;}
                else if(kind=="SystemTray.OmniButtonLeft" || kind=="SystemTray.AccentButton"){left=box;}
            }

            /// <summary>只接受紧邻时钟的连续二至三枚原生按钮，有间断时不推断位置。</summary>
            internal void Resolve()
            {
                if(ambiguousArrow || ArrowRight>ClockLeft)ArrowLeft=ArrowRight=0;
                if(ambiguousInput || InputRight>ClockLeft)InputLeft=InputRight=0;
                if(ArrowRight>InputLeft && InputRight>ArrowLeft)ArrowLeft=ArrowRight=InputLeft=InputRight=0;
                IconLeft=IconRight=0;
                if(ClockRight==0 || left.IsEmpty || right.IsEmpty || right.Right>ClockLeft ||
                    ClockLeft-right.Right>right.Height/3){return;}
                if((middle.IsEmpty && Math.Abs(left.Right-right.Left)>2) ||
                    (!middle.IsEmpty && (Math.Abs(left.Right-middle.Left)>2 || Math.Abs(middle.Right-right.Left)>2))){return;}
                IconLeft=left.Left;
                IconRight=right.Right;
            }
        }

        /// <summary>在同一次后台查询读取系统按钮边界。仅普通系统按钮需要核对固定的辅助功能词条。</summary>
        TrayBounds LocateTray()
        {
            IntPtr previous=SetThreadDpiAwarenessContext(new IntPtr(-4));
            if(previous==IntPtr.Zero){return new TrayBounds();}
            try
            {
                if(probe.Owner(bar)!=owner || probe.Owner(child)!=owner){return new TrayBounds();}
                IntPtr site=Probe.FindWindowEx(child,IntPtr.Zero,"Windows.UI.Input.InputSite.WindowClass",null);
                var root=UIA.AutomationElement.FromHandle(site==IntPtr.Zero?bar:site);
                string[] names={"SystemTray.OmniButton","SystemTray.OmniButtonLeft","SystemTray.OmniButtonCenter",
                    "SystemTray.OmniButtonRight","SystemTray.AccentButton"};
                if(profile.HasTrayColors)
                {
                    Array.Resize(ref names,names.Length+1);
                    names[names.Length-1]="SystemTray.NormalButton";
                }
                var query=new UIA.OrCondition(Array.ConvertAll(names,
                    name=>(UIA.Condition)new UIA.PropertyCondition(UIA.AutomationElement.ClassNameProperty,name)));
                var bounds=new TrayBounds();
                foreach(UIA.AutomationElement item in root.FindAll(UIA.TreeScope.Descendants,query))
                {
                    var box=item.Current.BoundingRectangle;
                    if(box.IsEmpty){continue;}
                    string kind=item.Current.ClassName;
                    if(kind=="SystemTray.NormalButton")
                    {
                        string id=item.Current.AutomationId;
                        kind=TrayBounds.Indicator(id,id=="SystemTrayIcon"?item.Current.Name:null);
                        if(kind=="")continue;
                    }
                    if(axes.Vertical)
                    {
                        if(box.Left<area.l || box.Right>area.r || box.Width<width*.5){continue;}
                        bounds.Add(kind,(int)Math.Round(box.Top-area.t),(int)Math.Round(box.Bottom-area.t),height,width);
                    }
                    else
                    {
                        if(box.Top<area.t || box.Bottom>area.b || box.Height<height*.5){continue;}
                        bounds.Add(kind,(int)Math.Round(box.Left-area.l),(int)Math.Round(box.Right-area.l),width,height);
                    }
                }
                bounds.Resolve();
                return bounds;
            }
            catch(Exception){return new TrayBounds();}
            finally{SetThreadDpiAwarenessContext(previous);}
        }

        // 仅在子层取帧或分离失败后的首帧重试使用父层。位置变化、裁剪和已显示的任务栏不切换来源。
        internal static bool TryParent(FrameIssue issue,bool active,bool tried,bool split)
        {
            return !active && !tried && !split && (issue==FrameIssue.Print || issue==FrameIssue.Foreground ||
                issue==FrameIssue.NoNeutralBase || issue==FrameIssue.SparseInk || issue==FrameIssue.DenseInk);
        }

        /// <summary>只读取任务栏窗口到内存，合并父层的附属控件。split 提供首帧上仍在裁剪的区域。返回是否获取了有效帧。</summary>
        bool Read(Segments.Layout split)
        {
            if(!TryParent(Issue,enabled,triedParent,split!=null))return ReadSource(split,false);
            return RetryFirst(split);
        }

        bool RetryFirst(Segments.Layout split)
        {
            return RetrySource(parent=>ReadSource(split,parent),
                ()=>!closed && TryParent(Issue,enabled,triedParent,split!=null));
        }

        // 父层补采不占用子层的重试机会。先复查子层，失效、换屏或已取得首帧时不再读取父层。
        internal static bool RetrySource(Func<bool,bool> read,Func<bool> allowed)
        {
            return read(false) || (allowed() && read(true));
        }

        bool ReadSource(Segments.Layout split,bool tryParent)
        {
            if(enabled || frameNumber==0 || !Engine.Logging || order>=4)return ReadSource(split,tryParent,null);
            int index=++order,start=Environment.TickCount;
            var sample=new FrameSample();
            try{return ReadSource(split,tryParent,sample);}
            finally
            {
                if(!closed)Diagnostics.RenderAt(epoch,sample.Lines(slot,attempt,frameNumber,index,tryParent,
                    split!=null,width,height,Issue,unchecked(Environment.TickCount-start)));
            }
        }

        bool ReadSource(Segments.Layout split,bool tryParent,FrameSample sample)
        {
            // 物理矩形校验和 PrintWindow 必须在同一缩放上下文，不能依赖线程池上一次使用的 DPI。
            IntPtr previous=SetThreadDpiAwarenessContext(new IntPtr(-4));
            if(previous==IntPtr.Zero){Issue=FrameIssue.Dpi;return false;}
            try
            {
                Issue=FrameIssue.Changed;
                if(split!=null && (split.Content!=child || split.Owner!=owner))
                {
                    return false;
                }
                Bounds box;
                if(probe.Owner(bar)!=owner || probe.Owner(child)!=owner || probe.Content(bar)!=child)
                    {Issue=FrameIssue.OwnerChanged;return false;}
                if(!GetWindowRect(child,out box)){Issue=FrameIssue.Geometry;return false;}
                if(!box.Equals(area)){Issue=FrameIssue.BoundsChanged;return false;}
                if(IsHungAppWindow(bar)){Issue=FrameIssue.Hung;return false;}
                // 同屏首帧仅允许补采一次父层，不读取桌面。
                // 重新检查物理边界和所有权，清除上次残帧。成功后沿用一个来源，不逐帧双采。
                bool parent=enabled?parentFrame:tryParent;
                if(parent || !enabled)
                {
                    if(!enabled && parent)triedParent=true;
                    Array.Clear(captured,0,captured.Length);
                    Marshal.Copy(captured,0,bits,captured.Length);
                }
                if(parent)
                {
                    if(!GetWindowRect(bar,out box)){Issue=FrameIssue.Geometry;return false;}
                    if(!box.Equals(area)){Issue=FrameIssue.BoundsChanged;return false;}
                    if(!IsWindowVisible(bar) || !IsWindowVisible(child)){Issue=FrameIssue.Hidden;return false;}
                    if(!enabled && HasExtra()){Issue=FrameIssue.InUse;return false;}
                }
                Issue=FrameIssue.Print;
                if(sample!=null)sample.Calls=1;
                if(!PrintWindow(parent?bar:child,dc,2))return false;
                bool flushed=GdiFlush();
                if(sample!=null)sample.Calls=flushed?3:2;
                Marshal.Copy(bits,captured,0,captured.Length);
                // 沿用每屏单个后台查询，图标和时钟共用结果，避免逐帧请求辅助功能接口。
                int now=Environment.TickCount;
                if(trayLookup!=null && trayLookup.IsCompleted)
                {
                    tray=trayLookup.Result;
                    trayLookup=null;
                }
                bool contrast=SystemInformation.HighContrast;
                int icons=contrast?0:profile.IconMode;
                int letters=contrast?0:profile.LetterMode;
                int input=contrast?0:profile.InputMode;
                int arrow=contrast?0:profile.ArrowMode;
                if(trayLookup==null && (lastTray==0 || unchecked(now-lastTray)>=(contrast || !profile.HasForeground?10000:3000)))
                {
                    lastTray=now;
                    trayLookup=Task.Run((Func<TrayBounds>)LocateTray);
                }
                Issue=SeparateResult(captured,width,height,histogram,split,tray.ClockLeft,tray.ClockRight,
                    letters,pixels,tray.IconLeft,tray.IconRight,icons,leading,tray,input,arrow,sample);
                if(Issue!=FrameIssue.None)return false;
                if(!enabled)parentFrame=parent;
                int tick=Environment.TickCount;
                if(enabled && !parent && (lastExtra==0 || unchecked(tick-lastExtra)>=450))
                {
                    lastExtra=tick;
                    if(!HasExtra())
                    {
                        extra=null;
                    }
                    else
                    {
                        if(!PrintWindow(bar,dc,2))
                        {
                            return false;
                        }
                        GdiFlush();
                        if(extra==null)
                        {
                            extra=new int[pixels.Length];
                        }
                        Marshal.Copy(bits,extra,0,extra.Length);
                    }
                }
                // 复用缓冲区，分段切回时首帧跳过旧数据。Reveal 清零刷新时刻，下一帧重新读取监控数字。
                if(enabled && !parent && extra!=null)
                {
                    for(int j=0;j<extra.Length;j++)
                    {
                        int p=extra[j]&0xffffff;
                        if(p<=0x010101)
                        {
                            continue;
                        }
                        int intensity=Math.Max((p>>16)&255,Math.Max((p>>8)&255,p&255));
                        if(intensity>3)
                        {
                            pixels[j]=p|(Math.Min(255,(intensity*255+105)/210)<<24);
                        }
                    }
                }
                Marshal.Copy(pixels,0,bits,pixels.Length);
                return true;
            }
            finally{SetThreadDpiAwarenessContext(previous);}
        }

        /// <summary>在界面线程提交已经分离的前景，不接收鼠标事件。无参数，返回系统合成结果。</summary>
        bool Present()
        {
            var point=new Point(area.l,area.t);
            var size=new Size(width,height);
            var origin=new Point();
            var blend=new Blend{alpha=255,format=1};
            return UpdateLayeredWindow(Handle,IntPtr.Zero,ref point,ref size,dc,ref origin,0,ref blend,2);
        }

        /// <summary>等待上一次取帧释放画布，再从任务栏读一帧。split 是首次读取时的裁剪范围，返回有效性。关闭后只释放资源。</summary>
        internal async Task<bool> Capture(Segments.Layout split)
        {
            if(pending!=null)
            {
                await pending;
            }
            if(closed)
            {
                return false;
            }
            var request=Task.Run(()=>Read(split));
            pending=request;
            try
            {
                return await request && !closed;
            }
            finally
            {
                // 同一屏同一时刻仅一帧写入。若等待中的新请求已接手，最后一次完成时再释放。
                if(pending==request)
                {
                    pending=null;
                    if(closed)
                    {
                        ReleasePixels();
                    }
                }
            }
        }

        /// <summary>按 now 计时与 active 活跃状态申请一帧。每屏至多一个在途任务，失败停止过期前景。无返回值。</summary>
        internal async void Queue(int now,bool active)
        {
            if(pending!=null || closed || (!active && unchecked(now-lastFrame)<510))
            {
                if(pending!=null && unchecked(now-lastFrame)>1400)
                {
                    Failed=true;
                }
                return;
            }
            lastFrame=now;
            try
            {
                bool ready=await Capture(null);
                if(!closed && enabled)
                {
                    IntPtr previous=SetThreadDpiAwarenessContext(new IntPtr(-4));
                    try
                    {
                        failures=ready && previous!=IntPtr.Zero && Present()?0:failures+1;
                        Failed=failures>=3;
                    }
                    finally
                    {
                        if(previous!=IntPtr.Zero)
                        {
                            SetThreadDpiAwarenessContext(previous);
                        }
                    }
                }
            }
            catch(Exception)
            {
                Failed=true;
            }
        }

        /// <summary>在最后一个采样结束后释放本屏内存和图形对象。无参数无返回值。</summary>
        void ReleasePixels()
        {
            if(dc!=IntPtr.Zero && old!=IntPtr.Zero)
            {
                SelectObject(dc,old);
            }
            if(bmp!=IntPtr.Zero)
            {
                DeleteObject(bmp);
            }
            if(dc!=IntPtr.Zero)
            {
                DeleteDC(dc);
            }
            dc=bmp=bits=old=IntPtr.Zero;
        }

        /// <summary>停止接收新帧，销毁自有前景，正在采样时延后释放缓冲区。无参数和返回值。</summary>
        public void Dispose()
        {
            if(closed)
            {
                return;
            }
            closed=true;
            if(Handle!=IntPtr.Zero)
            {
                DestroyHandle();
            }
            if(pending==null)
            {
                ReleasePixels();
            }
        }
    }
}
