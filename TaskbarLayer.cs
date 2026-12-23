// 2026/12/23 12:49:24  Xy9peng  分离系统任务栏自身前景，原生窗口保留输入。每屏独立取帧，只使用内存。
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Threading;

namespace ClearBar
{
    internal sealed class TaskbarLayer
    {
        readonly Probe probe=new Probe();
        readonly TaskbarGuard guard=new TaskbarGuard();
        readonly Dictionary<IntPtr,BarImage> bars=new Dictionary<IntPtr,BarImage>();
        readonly Dictionary<IntPtr,Segments.Layout> areas=new Dictionary<IntPtr,Segments.Layout>();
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

        /// <summary>创建界面更新计时器。failed 在前景失效且恢复后通知面板，不立刻更改桌面。无返回值。</summary>
        internal TaskbarLayer(Action failed)
        {
            interrupted=failed;
            refresh.Interval=TimeSpan.FromMilliseconds(16);
            refresh.Tick+=Tick;
        }

        /// <summary>按实际窗口、缩放和布局更新全宽显示。gaps 为自有底色层，style 为模式。失败请求还原并返回假。</summary>
        internal bool Apply(GapMaterial gaps,int style)
        {
            var previous=BarImage.SetThreadDpiAwarenessContext(new IntPtr(-4));
            if(previous==IntPtr.Zero)
            {
                return false;
            }
            bool ok=false;
            try
            {
                var current=probe.Read();
                if(current.Count==0)
                {
                    return false;
                }
                if(bars.Count>0)
                {
                    bool valid=guard.Alive && current.Count==bars.Count;
                    foreach(var bar in current)
                    {
                        BarImage window;
                        if(!bars.TryGetValue(bar,out window) || !window.Check(true))
                        {
                            valid=false;
                            break;
                        }
                    }
                    if(!valid && !Stop())
                    {
                        return false;
                    }
                }
                if(bars.Count==0)
                {
                    if(!TaskbarGuard.Recover(0))
                    {
                        return false;
                    }
                    // 全屏准备完备再改变系统显示，任一屏不兼容即整体还原。
                    foreach(var bar in current)
                    {
                        var frame=new BarImage(bar);
                        bars.Add(bar,frame);
                        areas.Add(bar,frame.Prepare());
                    }
                    if(!guard.Start(areas))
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
                }
                ok=gaps.Update(areas,style);
                if(ok)
                {
                    refresh.Start();
                }
                return ok;
            }
            finally
            {
                if(!ok)
                {
                    gaps.Dispose();
                    Stop();
                }
                BarImage.SetThreadDpiAwarenessContext(previous);
            }
        }

        /// <summary>处理计时器 sender 的事件 e。鼠标靠近任务栏或前台切换时优先刷新，其余时间降低取帧频率，无返回值。</summary>
        void Tick(object sender,EventArgs e)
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
            foreach(var image in bars.Values)
            {
                if(moved && image.Near(pos))
                {
                    activeUntil=unchecked(now+360);
                }
                if(image.Failed || !guard.Alive)
                {
                    Stop();
                    interrupted();
                    return;
                }
            }
            // 时钟跨秒立即刷新。指针静止时不持续以动画频率重绘全部图标。
            int current=DateTime.Now.Second;
            bool active=second!=current || unchecked(activeUntil-now)>0;
            second=current;
            foreach(var image in bars.Values)
            {
                image.Queue(now,active);
            }
        }

        /// <summary>暂停取帧，原生窗口还原后销毁前景。无参数，返回还原是否已确认。</summary>
        internal bool Stop()
        {
            refresh.Stop();
            bool restored=guard.Stop();
            foreach(var image in bars.Values)
            {
                image.Dispose();
            }
            areas.Clear();
            bars.Clear();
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
        readonly int[] pixels;
        readonly int[] histogram=new int[256];
        IntPtr dc,bmp,bits,old;
        int[] extra;
        int lastExtra,lastFrame,failures;
        bool busy,closed,enabled;
        internal bool Failed {get;private set;}

        /// <summary>只读取当前系统任务栏 window 的物理尺寸与内容层，拒绝异常布局或已有外观。无返回值。</summary>
        internal BarImage(IntPtr window)
        {
            bar=window;
            owner=probe.Owner(bar);
            child=probe.Content(bar);
            if(owner==0 || child==IntPtr.Zero || !GetWindowRect(bar,out area) || !Check(false) ||
                !TaskbarGuard.Available(bar) || !TaskbarGuard.Available(child))
            {
                throw new InvalidOperationException("任务栏正由其他外观程序管理或不可用。");
            }
            width=area.r-area.l;
            height=area.b-area.t;
            if(height<28 || height>180 || width<8*height || width>16384)
            {
                throw new InvalidOperationException("当前任务栏尺寸不支持整条显示。");
            }
            pixels=new int[width*height];
        }

        /// <summary>检查前景所在的物理位置、归属和样式，active 表示已经启用。返回是否有效，必要时调整本程序窗口层级。</summary>
        internal bool Check(bool active)
        {
            Bounds a,b;
            if(probe.Owner(bar)!=owner || probe.Content(bar)!=child || probe.Owner(child)!=owner ||
                !IsWindowVisible(bar) || !IsWindowVisible(child) || IsHungAppWindow(bar) ||
                !GetWindowRect(bar,out a) || !GetWindowRect(child,out b) || !a.Equals(area) || !b.Equals(area))
            {
                return false;
            }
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
            return pos.X>=area.l && pos.X<area.r && pos.Y>=area.t-height/2 && pos.Y<area.b+height/2;
        }

        /// <summary>为本屏创建不激活且鼠标穿透的前景，返回底色层使用的全宽布局。无参数，失败抛异常以撤销本轮。</summary>
        internal Segments.Layout Prepare()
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
            if(!Read() || !Present() || !SetWindowPos(Handle,bar,area.l,area.t,width,height,0x0250))
            {
                throw new InvalidOperationException("无法识别系统任务栏前景。");
            }
            return new Segments.Layout{Owner=owner,Content=child,Width=width,Height=height,Start=0,End=width,Front=Handle};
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

        /// <summary>将前景从系统提供的任务栏像素 data 中分离。w、h 是物理宽高，hist 用于统计中性底色。原地输出预乘色，返回前景是否可识别。</summary>
        internal static bool Separate(int[] data,int w,int h,int[] hist)
        {
            Array.Clear(hist,0,hist.Length);
            // 从每屏实际中性色估计基底，排除 XAML 顶部分隔线和轻微噪点。
            for(int i=2*w;i<data.Length;i+=4)
            {
                int p=data[i],r=(p>>16)&255,g=(p>>8)&255,b=p&255;
                if(Math.Abs(r-b)<3 && Math.Abs(r-g)<3)
                {
                    hist[g]++;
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
            if(mid<14 || mid>250 || hist[mid]<data.Length/80)
            {
                return false;
            }
            int foreground=0;
            int skip=w*Math.Max(1,(h+24)/48);
            for(int i=0;i<data.Length;i++)
            {
                int p=data[i],r=(p>>16)&255,g=(p>>8)&255,b=p&255;
                int high=Math.Max(Math.Max(r,g),b),low=Math.Min(Math.Min(r,g),b);
                if(i<skip || (Math.Max(high-mid,mid-low)<=5 && high-low<=3))
                {
                    data[i]=0;
                    continue;
                }
                // 保留有色图标实心区域，文字的抗锯齿边沿按亮度差反算不透明度。
                foreground++;
                int alpha=Math.Max((high-mid)*255/(255-mid),(mid-low)*255/mid);
                if(high-low>40 || alpha>220)
                {
                    alpha=255;
                }
                int basePart=(mid*(255-alpha)+127)/255;
                data[i]=(alpha<<24)|(Math.Min(alpha,Math.Max(r-basePart,0))<<16)|
                    (Math.Min(alpha,Math.Max(g-basePart,0))<<8)|Math.Min(alpha,Math.Max(b-basePart,0));
            }
            return foreground>h && foreground<data.Length/2;
        }

        /// <summary>只读取系统自己的任务栏子窗口到内存，合并系统父层提供的附属控件。无参数，返回是否获取了有效帧。</summary>
        bool Read()
        {
            Bounds box;
            if(probe.Owner(bar)!=owner || probe.Owner(child)!=owner || probe.Content(bar)!=child ||
                !GetWindowRect(child,out box) || !box.Equals(area) || IsHungAppWindow(bar) || !PrintWindow(child,dc,2))
            {
                return false;
            }
            GdiFlush();
            Marshal.Copy(bits,pixels,0,pixels.Length);
            if(!Separate(pixels,width,height,histogram))
            {
                return false;
            }
            int tick=Environment.TickCount;
            if(enabled && (lastExtra==0 || unchecked(tick-lastExtra)>=450))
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
            if(extra!=null)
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

        /// <summary>在界面线程提交已经分离的前景，不接收鼠标事件。无参数，返回系统合成结果。</summary>
        bool Present()
        {
            var point=new Point(area.l,area.t);
            var size=new Size(width,height);
            var origin=new Point();
            var blend=new Blend{alpha=255,format=1};
            return UpdateLayeredWindow(Handle,IntPtr.Zero,ref point,ref size,dc,ref origin,0,ref blend,2);
        }

        /// <summary>按 now 计时与 active 活跃状态申请一帧。每屏至多一个在途任务，失败停止过期前景。无返回值。</summary>
        internal async void Queue(int now,bool active)
        {
            if(busy || closed || (!active && unchecked(now-lastFrame)<410))
            {
                if(busy && unchecked(now-lastFrame)>1400)
                {
                    Failed=true;
                }
                return;
            }
            busy=true;
            lastFrame=now;
            try
            {
                // 只在后台采样。桌面缩放上下文是线程属性，离开前必须恢复。
                bool ready=await Task.Run(delegate
                {
                    IntPtr previous=SetThreadDpiAwarenessContext(new IntPtr(-4));
                    if(previous==IntPtr.Zero)
                    {
                        return false;
                    }
                    try
                    {
                        return Read();
                    }
                    finally
                    {
                        SetThreadDpiAwarenessContext(previous);
                    }
                });
                if(!closed)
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
            finally
            {
                busy=false;
                if(closed)
                {
                    ReleasePixels();
                }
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
            if(!busy)
            {
                ReleasePixels();
            }
        }
    }
}
