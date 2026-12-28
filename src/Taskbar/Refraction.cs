using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ClearBar
{
    // 只在液态玻璃模式创建本屏的实时背景源。系统控件仅覆盖任务栏矩形，
    // 不回读像素，不改变输入、全屏放大或系统任务栏窗口。
    internal sealed class Refraction : NativeWindow, IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Box
        {
            internal int L,T,R,B;
            internal Box(int x,int y,int w,int h){L=x;T=y;R=x+w;B=y+h;}
        }
        internal struct Band
        {
            internal int X,Y,Width,Height,DX,DY;
            internal Band(int x,int y,int w,int h,int dx,int dy)
            {X=x;Y=y;Width=w;Height=h;DX=dx;DY=dy;}
        }
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport("Magnification.dll")] static extern bool MagInitialize();
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport("Magnification.dll")] static extern bool MagUninitialize();
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport("Magnification.dll")] static extern bool MagSetWindowSource(IntPtr window,Box area);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport("Magnification.dll")] static extern bool MagSetWindowFilterList(IntPtr window,int mode,int count,[In] IntPtr[] excluded);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern IntPtr CreateWindowEx(int ex,string type,string title,int style,int x,int y,int w,int h,
            IntPtr parent,IntPtr menu,IntPtr module,IntPtr parameter);
        [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr hwnd,uint key,byte alpha,uint flags);
        [DllImport("user32.dll")] static extern bool RedrawWindow(IntPtr hwnd,IntPtr rect,IntPtr region,uint flags);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int key,ref int value,int bytes);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd,int key,out int value,int bytes);
        [DllImport("dwmapi.dll")] static extern int DwmFlush();
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd,uint kind);
        [DllImport("user32.dll")] static extern bool InvalidateRect(IntPtr hwnd,IntPtr rect,bool erase);
        delegate void Notify(IntPtr hook,uint kind,IntPtr window,int obj,int child,uint thread,uint time);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint first,uint last,IntPtr module,Notify fn,uint pid,uint thread,uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int w,int h,uint flags);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hwnd,uint direction);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out Box box);
        [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr hwnd,IntPtr region,bool redraw);
        [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int x,int y,int right,int bottom);
        [DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int x,int y,int right,int bottom,int cx,int cy);
        [DllImport("gdi32.dll")] static extern int CombineRgn(IntPtr dest,IntPtr a,IntPtr b,int mode);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr region);

        // 每个临时折射进程只创建一个控件，消息循环停止后才释放系统接口。
        static bool initialized;
        internal static void Shutdown()
        {
            if(initialized){MagUninitialize();initialized=false;}
        }
        readonly NativeWindow source=new NativeWindow();
        readonly EdgeProjection projection=new EdgeProjection();
        IntPtr lens;
        Box area;
        Notify notify;
        IntPtr location,visibility,focus,lastOverlap;
        // 材质和辅助进程共用边界。只裁自己的投影，不修改系统任务栏和命中区域。
        internal struct Pane
        {
            internal int Left,Right,Radius;
            internal Pane(int left,int right,int radius){Left=left;Right=right;Radius=radius;}
        }
        // 无底色。暗部只在边沿内侧，反光仅落在左上、右下两小段，宽屏不拉伸光斑。
        internal struct Stop
        {
            internal readonly float Position;
            internal readonly uint Color;
            internal Stop(float position,uint color){Position=position;Color=color;}
        }
        internal static readonly Stop[] Shadow={
            new Stop(0,0x0908111C),new Stop(.42f,0x0308111C),new Stop(1,0x1B08111C)
        };
        internal const float LightSlope=1.4f;
        internal static Stop[] Reflections(float width,float height)
        {
            float range=Math.Min(width*.43f,height*1.85f)/(width+LightSlope*height);
            return new[]{
                new Stop(0,0x13EFFAFF),new Stop(.22f*range,0x39EFFAFF),
                new Stop(.52f*range,0x16EFFAFF),new Stop(range,0x00EFFAFF),
                new Stop(1-range,0x00F6FBFF),new Stop(1-.46f*range,0x11F6FBFF),
                new Stop(1-.18f*range,0x26F6FBFF),new Stop(1,0x0CF6FBFF)
            };
        }
        internal static float StrokeUnit(int height){return Math.Max(1,Math.Min(2,height/48f));}
        internal const float ShadowWidth=2.8f,LightWidth=.95f;
        internal static int Radius(int h,bool split){return split?h/4:(int)Math.Round(.355*h);}
        internal static IEnumerable<Pane> Panes(int w,int h,Segments.Layout clip)
        {
            if(clip==null){yield return new Pane(0,w,Radius(h,false));yield break;}
            int r=clip.Square?0:Radius(h,true);
            yield return new Pane(0,clip.Start,r);
            if(clip.SecondStart>0)yield return new Pane(clip.End,clip.SecondStart,r);
            yield return new Pane(clip.SecondStart>0?clip.SecondEnd:clip.End,w,r);
        }
        internal static IntPtr Outline(int w,int h,Segments.Layout clip)
        {
            IntPtr region=CreateRectRgn(0,0,0,0);
            if(region==IntPtr.Zero)return region;
            foreach(var p in Panes(w,h,clip))
            {
                int d=p.Radius*2;
                IntPtr part=d==0?CreateRectRgn(p.Left,0,p.Right,h):
                    CreateRoundRectRgn(p.Left,0,p.Right+1,h+1,d,d);
                bool ok=part!=IntPtr.Zero && CombineRgn(region,region,part,2)>1;
                if(part!=IntPtr.Zero)DeleteObject(part);
                if(!ok){DeleteObject(region);return IntPtr.Zero;}
            }
            return region;
        }

        // 曲面法线在边缘倾斜，向内逐渐回正。只在布局变化时计算折射表。
        static double Bend(double distance,int height)
        {
            double q=Math.Max(0,1-distance/Math.Min(25,height*.355));
            double sine=q*(.27+.73*q*q);
            double deflection=Math.Asin(sine)-Math.Asin(sine/1.49);
            return Math.Min(59,height*.86)*Math.Tan(deflection);
        }
        internal static int[] RowOffsets(int h)
        {
            var offsets=new int[h];
            int depth=h*3/8;
            for(int y=depth-1;y>=0;y--)
            {
                // 避免最外两行跳过大块背景。中间零位移的区域完全不创建投影。
                int shift=Math.Min(offsets[y+1]+4,(int)Math.Round(Bend(y+.5,h)));
                offsets[y]=shift;
                offsets[h-1-y]=-shift;
            }
            return offsets;
        }

        internal static List<Band> Bands(int width,int height,Segments.Layout clip)
        {
            var list=new List<Band>();
            if(height<28 || height>180 || width<8*height ||
                (clip!=null && (clip.Width!=width || clip.Height!=height || !clip.ValidGaps())))return list;
            var offsets=RowOffsets(height);
            for(int y=0;y<height/2 && offsets[y]>0;)
            {
                int dy=offsets[y],end=y+1;
                while(end<height/2 && offsets[end]==dy)end++;
                list.Add(new Band(0,y,width,end-y,0,dy));
                list.Add(new Band(0,height-end,width,end-y,0,-dy));
                y=end;
            }
            foreach(var pane in Panes(width,height,clip))
                foreach(var side in Sides(height))
                {
                    list.Add(new Band(pane.Left+side.X,side.Y,side.Width,side.Height,side.DX,0));
                    list.Add(new Band(pane.Right-side.X-side.Width,side.Y,side.Width,side.Height,-side.DX,0));
                }
            return list;
        }
        internal static IEnumerable<Band> Sides(int h)
        {
            // 只在上下曲面之间向内取样，防止相邻控件重叠时在圆角处出现锯齿。
            int inset=Array.IndexOf(RowOffsets(h),0);
            int unit=h>=96?2:1;
            // 采样距离为 7、4、2、1 个单位，避免在角部突然跳到很远处的纹理。
            for(int i=0;i<4;i++)
            {
                int shift=1+(3-i)*(4-i)/2;
                yield return new Band(i*unit,inset,unit,h-2*inset,shift*unit,0);
            }
        }
        // 窗口区域只限制最终输出。中央不绘制、也不覆盖系统的透视区域。
        internal static IntPtr EdgeRegion(int w,int h,Segments.Layout clip,List<Band> bands)
        {
            IntPtr shape=CreateRectRgn(0,0,0,0);
            if(shape==IntPtr.Zero)return IntPtr.Zero;
            try
            {
                foreach(var band in bands)
                {
                    IntPtr part=CreateRectRgn(band.X,band.Y,band.X+band.Width,band.Y+band.Height);
                    if(part==IntPtr.Zero)return IntPtr.Zero;
                    try{if(CombineRgn(shape,shape,part,2)<=1)return IntPtr.Zero;}
                    finally{DeleteObject(part);}
                }
                IntPtr ends=Outline(w,h,clip);
                if(ends==IntPtr.Zero)return IntPtr.Zero;
                try{if(CombineRgn(shape,shape,ends,1)<=1)return IntPtr.Zero;}
                finally{DeleteObject(ends);}
                IntPtr result=shape;
                shape=IntPtr.Zero;
                return result;
            }
            finally{if(shape!=IntPtr.Zero)DeleteObject(shape);}
        }

        internal bool Prepare(IntPtr bar,IntPtr front,IntPtr material,int x,int y,int w,int h,Segments.Layout clip)
        {
            var bands=Bands(w,h,clip);
            if(bands.Count==0 || Handle!=IntPtr.Zero)return false;
            if(!initialized && !(initialized=MagInitialize()))return false;
            area=new Box(x,y,w,h);
            // 输出没有窗口底刷。从创建到完成整棵合成树之前都不显示。
            CreateHandle(new CreateParams{Caption="ClearBar.Edge",Style=unchecked((int)0x80000000),
                ExStyle=0x082000A0,X=x,Y=y,Width=w,Height=h});
            IntPtr shape=EdgeRegion(w,h,clip,bands);
            if(shape==IntPtr.Zero)return false;
            if(SetWindowRgn(Handle,shape,false)==0){DeleteObject(shape);return false;}

            // 将分层源隐藏在 DWM 中，保留实际尺寸和系统重绘能力。不能把这一层
            // 直接摆到桌面上，也不能移到屏外或用零尺寸来代替隐匿。
            source.CreateHandle(new CreateParams{Caption="ClearBar.EdgeSource",Style=unchecked((int)0x82000000),
                ExStyle=0x080800A0,X=x,Y=y,Width=w,Height=h});
            if(!SetCloak(source.Handle,true) || !SetCloak(Handle,true) ||
                !SetLayeredWindowAttributes(source.Handle,0,255,2))return false;
            lens=CreateWindowEx(0,"Magnifier","",0x50000000,0,0,w,h,
                source.Handle,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
            var excluded=front==bar?new[]{bar,material,Handle,source.Handle}:new[]{bar,front,material,Handle,source.Handle};
            if(lens==IntPtr.Zero || !MagSetWindowFilterList(lens,0,excluded.Length,excluded) ||
                !MagSetWindowSource(lens,area) || !SetWindowPos(source.Handle,new IntPtr(1),x,y,w,h,0x0250) ||
                !Refresh() || DwmFlush()!=0)return false;
            projection.Attach(Handle,source.Handle,bands);
            return Place(material) && IsCloaked(Handle);
        }

        // 只检查本程序设置的 DWMWA_CLOAKED_APP 位。其他虚拟桌面的系统隐藏状态由系统管理。
        static bool IsCloaked(IntPtr window,bool expected=true)
        {
            int flags;
            return DwmGetWindowAttribute(window,14,out flags,4)==0 && ((flags&1)!=0)==expected;
        }

        static bool SetCloak(IntPtr window,bool hide)
        {
            int value=hide?1:0;
            return DwmSetWindowAttribute(window,13,ref value,4)==0 && IsCloaked(window,hide);
        }

        // 消息循环启动后再刷新一遍。等待期间可能已切换模式、移动任务栏或退出。
        internal bool Reveal(Func<bool> stillCurrent)
        {
            if(!IsCloaked(Handle) || !Refresh() || DwmFlush()!=0 || !stillCurrent() ||
                !IsCloaked(source.Handle) || !SetCloak(Handle,false))return false;
            notify=BackgroundChanged;
            // 仅在折射进程内接收进程外通知。拒绝监听时仍由定时复核刷新。
            location=SetWinEventHook(0x800B,0x800B,IntPtr.Zero,notify,0,0,2);
            visibility=SetWinEventHook(0x8002,0x8003,IntPtr.Zero,notify,0,0,2);
            focus=SetWinEventHook(3,3,IntPtr.Zero,notify,0,0,2);
            return true;
        }

        internal static bool AffectsSource(ref IntPtr previous,IntPtr changed,bool overlaps)
        {
            // 需要采样移出后的第一帧。此后在任务栏之外继续拖动不再触发重绘。
            if(overlaps){previous=changed;return true;}
            if(previous!=changed)return false;
            previous=IntPtr.Zero;
            return true;
        }

        internal static bool Overlaps(int x,int y,int w,int h,int l,int t,int r,int b)
        {
            return l<r && t<b && l<x+w && r>x && t<y+h && b>y;
        }

        // 只观察顶层窗口的物理边界。拖入、移出及遮挡顺序变化都让系统重新
        // 绘制同一个源，不能让边缘停留在开玻璃时的背景。回调中不等待合成。
        void BackgroundChanged(IntPtr hook,uint kind,IntPtr window,int obj,int child,uint thread,uint time)
        {
            if(lens==IntPtr.Zero || obj!=0 || child!=0 || window==IntPtr.Zero)return;
            if(kind!=3)
            {
                Box bounds;
                bool overlaps=GetAncestor(window,2)==window && GetWindowRect(window,out bounds) &&
                    Overlaps(area.L,area.T,area.R-area.L,area.B-area.T,bounds.L,bounds.T,bounds.R,bounds.B);
                if(kind==0x8003)
                {
                    if(window!=lastOverlap && !overlaps)return;
                    if(window==lastOverlap)lastOverlap=IntPtr.Zero;
                }
                else if(!AffectsSource(ref lastOverlap,window,overlaps))return;
            }
            if(MagSetWindowSource(lens,area))InvalidateRect(lens,IntPtr.Zero,false);
        }

        // 位置不变时也重新提交源矩形。刷新时不擦背景，
        // 所有视觉对象继续引用同一张分层表面，避免上下边缘逐行换帧。
        internal bool Refresh()
        {
            return lens!=IntPtr.Zero && MagSetWindowSource(lens,area) &&
                RedrawWindow(lens,IntPtr.Zero,IntPtr.Zero,0x0121); // INVALIDATE | NOERASE | UPDATENOW
        }

        internal bool Place(IntPtr material)
        {
            if(!IsCloaked(source.Handle))return false;
            Box box;
            if(GetWindow(Handle,3)==material && IsWindowVisible(Handle) && GetWindowRect(Handle,out box) &&
                box.Equals(area))return true;
            return SetWindowPos(Handle,material,area.L,area.T,area.R-area.L,area.B-area.T,0x0250) &&
                GetWindowRect(Handle,out box) && box.Equals(area);
        }

        public void Dispose()
        {
            if(location!=IntPtr.Zero){UnhookWinEvent(location);location=IntPtr.Zero;}
            if(visibility!=IntPtr.Zero){UnhookWinEvent(visibility);visibility=IntPtr.Zero;}
            if(focus!=IntPtr.Zero){UnhookWinEvent(focus);focus=IntPtr.Zero;}
            if(Handle!=IntPtr.Zero)DestroyHandle();
            projection.Dispose();
            lens=IntPtr.Zero;
            if(source.Handle!=IntPtr.Zero)source.DestroyHandle();
        }
    }
}
