// 2026/12/29 17:42:03  Xy9peng  竖栏只对调边带几何和采样方向，保留桌面原像素朝向。
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ClearBar
{
    // 2026/12/29 09:50:27  Xy9peng  面板和任务栏复用系统合成的背景表面，分开管理可见范围及生命周期。
    // 输出按各屏分别裁剪，面板始终单独取样。不回读像素，不改变输入或系统放大设置。
    internal sealed class Refraction : NativeWindow, IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Box
        {
            internal int L,T,R,B;
            internal Box(int x,int y,int w,int h){L=x;T=y;R=x+w;B=y+h;}

            // 2026/12/29 11:05:50  Xy9peng  每屏每帧比较四个物理边界，避免值类型装箱。
            /// <summary>只比较本矩形和 other 的坐标，四边完全相同时返回 true。</summary>
            internal bool Equals(Box other)
            {
                return L==other.L && T==other.T && R==other.R && B==other.B;
            }
        }
        internal struct Band
        {
            internal int X,Y,Width,Height,DX,DY;
            internal Band(int x,int y,int w,int h,int dx,int dy)
            {X=x;Y=y;Width=w;Height=h;DX=dx;DY=dy;}
            internal Band Transposed(){return new Band(Y,X,Height,Width,DY,DX);}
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
        [DllImport("user32.dll")] static extern int GetWindowRgn(IntPtr hwnd,IntPtr region);
        [DllImport("gdi32.dll")] static extern bool EqualRgn(IntPtr a,IntPtr b);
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
            var axes=new BarAxes(w,h);
            if(clip==null){yield return new Pane(0,axes.Length,Radius(axes.Thickness,false));yield break;}
            int r=clip.Square?0:Radius(axes.Thickness,true);
            yield return new Pane(0,clip.Start,r);
            if(clip.SecondStart>0)yield return new Pane(clip.End,clip.SecondStart,r);
            yield return new Pane(clip.SecondStart>0?clip.SecondEnd:clip.End,axes.Length,r);
        }
        internal static IntPtr Outline(int w,int h,Segments.Layout clip)
        {
            IntPtr region=CreateRectRgn(0,0,0,0);
            if(region==IntPtr.Zero)return region;
            foreach(var p in Panes(w,h,clip))
            {
                int d=p.Radius*2;
                var a=new BarAxes(w,h).Slice(p.Left,p.Right);
                IntPtr part=d==0?CreateRectRgn(a.Left,a.Top,a.Right,a.Bottom):
                    CreateRoundRectRgn(a.Left,a.Top,a.Right+1,a.Bottom+1,d,d);
                bool ok=part!=IntPtr.Zero && CombineRgn(region,region,part,2)>1;
                if(part!=IntPtr.Zero)DeleteObject(part);
                if(!ok){DeleteObject(region);return IntPtr.Zero;}
            }
            return region;
        }

        // 2026/12/29 09:21:02  Xy9peng  折射只采样未绘制的中段，避免投影回读导致暗带。
        /// <summary>按任务栏高度 h 计算上下对称的行位移，输出数组中零值保持透明。只在布局变化时计算。</summary>
        internal static int[] RowOffsets(int h)
        {
            var offsets=new int[h];
            int depth=Math.Min(20,(h*7+24)/25);
            for(int y=0;y<depth;y++)
            {
                // 靠近外缘时折返更快，在相接处落回第一条直通行。
                offsets[y]=Fold(depth,y);
                offsets[h-1-y]=-offsets[y];
            }
            return offsets;
        }

        /// <summary>用曲面宽度 depth 和距边缘的物理像素 index 计算朝内的位移，保证采样落在直通区。</summary>
        internal static int Fold(int depth,int index)
        {
            double t=(depth-1-index)/(double)depth;
            return depth+(int)Math.Round(depth*t*(.5+.44*t))-index;
        }

        internal static List<Band> Bands(int width,int height,Segments.Layout clip)
        {
            var list=new List<Band>();
            var axes=new BarAxes(width,height);
            if(!axes.Valid(65536) ||
                (clip!=null && (clip.Width!=width || clip.Height!=height || !clip.ValidGaps())))return list;
            width=axes.Length;
            height=axes.Thickness;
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
            if(axes.Vertical)
            {
                for(int i=0;i<list.Count;i++){list[i]=list[i].Transposed();}
            }
            return list;
        }
        const int SideBands=4;
        internal static int SideWidth(int height){return SideBands*(height>=96?2:1);}
        internal static IEnumerable<Band> Sides(int h)
        {
            // 只在上下曲面之间向内取样，防止相邻控件重叠时在圆角处出现锯齿。
            int inset=Array.IndexOf(RowOffsets(h),0);
            int unit=SideWidth(h)/SideBands;
            // 采样距离为 7、4、2、1 个单位，避免在角部突然跳到很远处的纹理。
            for(int i=0;i<SideBands;i++)
            {
                int remaining=SideBands-i;
                int shift=1+(remaining-1)*remaining/2;
                yield return new Band(i*unit,inset,unit,h-2*inset,shift*unit,0);
            }
        }
        /// <summary>把物理矩形 [l,r) × [t,b) 加入输出区域 shape，释放临时句柄，返回合并是否成功。</summary>
        internal static bool IncludeBand(IntPtr shape,int l,int t,int r,int b,bool vertical=false)
        {
            IntPtr part=vertical?CreateRectRgn(t,l,b,r):CreateRectRgn(l,t,r,b);
            if(part==IntPtr.Zero)return false;
            try{return CombineRgn(shape,shape,part,2)>1;}
            finally{DeleteObject(part);}
        }
        // 窗口区域只限制最终输出。中央不绘制、也不覆盖系统的透视区域。
        internal static IntPtr EdgeRegion(int w,int h,Segments.Layout clip,List<Band> bands)
        {
            IntPtr shape=CreateRectRgn(0,0,0,0);
            if(shape==IntPtr.Zero)return IntPtr.Zero;
            try
            {
                // 同一投影层内，边带的源和输出不能相交。四角保留底图和轮廓高光，
                // 纵向采样止于侧带之前，横向采样限于上下折射区之间。
                bool vertical=h>w;
                int inset=0,side=0,depth=Math.Min(w,h);
                foreach(var physical in bands)
                {
                    var band=vertical?physical.Transposed():physical;
                    if(band.DY>0)inset=Math.Max(inset,band.Y+band.Height);
                    if(band.DX>0)side=Math.Max(side,SideBands*band.Width);
                }
                if(inset==0 || side==0)return IntPtr.Zero;
                foreach(var pane in Panes(w,h,clip))
                {
                    int l=pane.Left,r=pane.Right;
                    if(!IncludeBand(shape,l+side,0,r-side,inset,vertical) ||
                        !IncludeBand(shape,l+side,depth-inset,r-side,depth,vertical) ||
                        !IncludeBand(shape,l,inset,l+side,depth-inset,vertical) ||
                        !IncludeBand(shape,r-side,inset,r,depth-inset,vertical))return IntPtr.Zero;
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

        // 2026/12/29 10:35:20  Xy9peng  一个固定的合成矩形最多服务两条相邻任务栏，分别限制源和输出。
        Refraction neighbor;
        IntPtr neighborMaterial;
        Box combined;
        Box SourceBox {get{return neighbor==null?area:combined;}}

        /// <summary>为第一屏 first 和可选邻屏 second 准备独立输出，共用一个合成源。尚未解除隐藏，失败返回 false。</summary>
        internal bool Prepare(EdgeWorker.Target first,EdgeWorker.Target second)
        {
            var excluded=new List<IntPtr>();
            var a=PrepareBar(first,excluded);
            if(a==null){return false;}
            if(second==null){return OpenSource(first.Material,excluded,a,null);}
            if(!EdgeWorker.CanShare(first.Bounds,second.Bounds)){return false;}
            neighbor=new Refraction();
            neighborMaterial=second.Material;
            var b=neighbor.PrepareBar(second,excluded);
            if(b==null){return false;}
            var union=System.Drawing.Rectangle.Union(first.Bounds,second.Bounds);
            combined=new Box(union.X,union.Y,union.Width,union.Height);
            // 只平移源坐标。两块屏幕的输出及折射曲线仍按各自原始像素计算。
            return Offset(a,first.Bounds,union) && Offset(b,second.Bounds,union) && OpenSource(first.Material,excluded,a,b);
        }

        /// <summary>把本屏 local 的 bands 就地转为共用源 bounds 内的采样坐标。越过本屏的采样一律拒绝。</summary>
        internal static bool Offset(List<Band> bands,System.Drawing.Rectangle local,System.Drawing.Rectangle bounds)
        {
            if(!bounds.Contains(local)){return false;}
            for(int i=0;i<bands.Count;i++)
            {
                var band=bands[i];
                int l=band.X+band.DX,t=band.Y+band.DY;
                if(l<0 || t<0 || l+band.Width>local.Width || t+band.Height>local.Height){return false;}
                band.DX+=local.Left-bounds.Left;
                band.DY+=local.Top-bounds.Top;
                bands[i]=band;
            }
            return true;
        }

        /// <summary>依照任务栏 item 创建隐藏的裁剪层，登记排除窗口 excluded。返回本屏折射带，失败返回 null。</summary>
        List<Band> PrepareBar(EdgeWorker.Target item,List<IntPtr> excluded)
        {
            var r=item.Bounds;
            var bands=Bands(r.Width,r.Height,item.Clip);
            if(bands.Count==0 || !Output(r.X,r.Y,r.Width,r.Height,EdgeRegion(r.Width,r.Height,item.Clip,bands))){return null;}
            excluded.Add(item.Bar);
            if(item.Front!=item.Bar){excluded.Add(item.Front);}
            excluded.Add(item.Material);
            excluded.Add(Handle);
            return bands;
        }

        /// <summary>为独立面板 material 在坐标 x、y、物理尺寸 w、h 处建立 bands 投影，接管 shape。成功返回 true。</summary>
        internal bool OpenPanel(IntPtr material,int x,int y,int w,int h,List<Band> bands,IntPtr shape)
        {
            return Output(x,y,w,h,shape) && OpenSource(material,new List<IntPtr>{material,Handle},bands,null);
        }

        /// <summary>在屏幕 x、y 处创建 w×h 的隐藏输出，接管 shape。未成功设置区域或隐藏时返回 false。</summary>
        bool Output(int x,int y,int w,int h,IntPtr shape)
        {
            if(shape==IntPtr.Zero){return false;}
            try
            {
                if(Handle!=IntPtr.Zero || (!initialized && !(initialized=MagInitialize()))){return false;}
                area=new Box(x,y,w,h);
                CreateHandle(new CreateParams{Caption="ClearBar.Edge",Style=unchecked((int)0x80000000),
                    ExStyle=0x082000A0,X=x,Y=y,Width=w,Height=h});
                if(SetWindowRgn(Handle,shape,false)==0){return false;}
                shape=IntPtr.Zero;
                return SetCloak(Handle,true);
            }
            finally
            {
                if(shape!=IntPtr.Zero){DeleteObject(shape);}
            }
        }

        /// <summary>为共用源 window 设置两条任务栏的精确并集，回验不符即失败。Windows 接管已提交的区域。</summary>
        bool ClipSource(IntPtr window)
        {
            var b=neighbor.area;
            IntPtr mask=CreateRectRgn(0,0,0,0),copy=CreateRectRgn(0,0,0,0),check=CreateRectRgn(0,0,0,0);
            try
            {
                if(mask==IntPtr.Zero || copy==IntPtr.Zero || check==IntPtr.Zero ||
                    !IncludeBand(mask,area.L-combined.L,area.T-combined.T,area.R-combined.L,area.B-combined.T) ||
                    !IncludeBand(mask,b.L-combined.L,b.T-combined.T,b.R-combined.L,b.B-combined.T) ||
                    CombineRgn(copy,mask,IntPtr.Zero,5)<=1 || SetWindowRgn(window,copy,false)==0){return false;}
                copy=IntPtr.Zero;
                return GetWindowRgn(window,check)>1 && EqualRgn(mask,check);
            }
            finally
            {
                if(mask!=IntPtr.Zero){DeleteObject(mask);}
                if(copy!=IntPtr.Zero){DeleteObject(copy);}
                if(check!=IntPtr.Zero){DeleteObject(check);}
            }
        }

        /// <summary>把隐藏源放到 material 后方，排除 excluded 窗口，按 a 和可选的 b 独立投影。失败不显示任何输出。</summary>
        bool OpenSource(IntPtr material,List<IntPtr> excluded,List<Band> a,List<Band> b)
        {
            Box rect=SourceBox;
            int x=rect.L,y=rect.T,w=rect.R-x,h=rect.B-y;
            source.CreateHandle(new CreateParams{Caption="ClearBar.EdgeSource",Style=unchecked((int)0x82000000),
                ExStyle=0x080800A0,X=x,Y=y,Width=w,Height=h});
            if(!SetCloak(source.Handle,true) || !SetLayeredWindowAttributes(source.Handle,0,255,2) ||
                (neighbor!=null && !ClipSource(source.Handle))){return false;}
            lens=CreateWindowEx(0,"Magnifier","",0x50000000,0,0,w,h,
                source.Handle,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
            excluded.Add(source.Handle);
            // 只有母窗和控件两道裁剪都生效后，才允许系统设置取样矩形。
            if(lens==IntPtr.Zero || (neighbor!=null && !ClipSource(lens)) ||
                !MagSetWindowFilterList(lens,0,excluded.Count,excluded.ToArray()) || !MagSetWindowSource(lens,rect) ||
                !SetWindowPos(source.Handle,new IntPtr(1),x,y,w,h,0x0250) || !Refresh(true) || DwmFlush()!=0){return false;}
            projection.Attach(Handle,source.Handle,a);
            if(neighbor!=null){neighbor.projection.Attach(neighbor.Handle,source.Handle,b);}
            return Place(material) && IsCloaked(Handle) && (neighbor==null || IsCloaked(neighbor.Handle));
        }

        /// <summary>在面板滚动后原位换用 bands 和区域 shape。按物理宽高 w、h 调整取样窗口，失败则由调用方撤销整层。</summary>
        internal bool Replace(List<Band> bands,IntPtr shape,int w,int h)
        {
            if(shape==IntPtr.Zero)return false;
            try
            {
                if(area.R-area.L!=w || area.B-area.T!=h)
                {
                    area=new Box(area.L,area.T,w,h);
                    if(!SetWindowPos(source.Handle,IntPtr.Zero,0,0,w,h,0x0016) ||
                        !SetWindowPos(lens,IntPtr.Zero,0,0,w,h,0x0016))return false;
                }
                projection.Draw(bands);
                if(SetWindowRgn(Handle,shape,true)==0)return false;
                shape=IntPtr.Zero;
                return true;
            }
            finally
            {
                if(shape!=IntPtr.Zero)DeleteObject(shape);
            }
        }

        // 2026/12/29 12:45:52  Xy9peng  移动时由合成层自己撤下投影，避免在旧坐标同步重画。
        /// <summary>暂停当前面板的边带，保留已经初始化的控件。无参数，返回隐藏是否成功。</summary>
        internal bool ParkPanel()
        {
            var output=Handle;
            return output==IntPtr.Zero || SetCloak(output,true);
        }

        // 2026/12/29 13:16:01  Xy9peng  将准备和揭示分开，让系统提交与面板动画并行。
        /// <summary>在窗口 window 的物理坐标 x、y 准备隐藏边带，返回系统是否已提交。此处不会显示边带。</summary>
        internal bool PreparePanel(IntPtr window,int x,int y)
        {
            area=new Box(x,y,area.R-area.L,area.B-area.T);
            return Place(window) && IsCloaked(Handle) && Refresh(true) && DwmFlush()==0;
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

        /// <summary>最后核对 stillCurrent 后显示投影，返回是否成功。panelReady 仅用于已在隐藏时完成提交的面板，任务栏仍先刷新再监听。</summary>
        internal bool Reveal(Func<bool> stillCurrent,bool panelReady=false)
        {
            if(!IsCloaked(Handle) || (!panelReady && (!Refresh(true) || DwmFlush()!=0)) || !stillCurrent() ||
                !IsCloaked(source.Handle) || !SetCloak(Handle,false))return false;
            if(neighbor!=null && (!stillCurrent() || !SetCloak(neighbor.Handle,false)))
            {
                SetCloak(Handle,true);
                return false;
            }
            // 面板仅由自己的可见状态和位置驱动，不订阅其他窗口事件。
            if(panelReady){return true;}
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

        /// <summary>只核对可见窗口 bounds 是否接触本条任务栏，跳过两屏之间未使用的区域。</summary>
        bool Touches(Box bounds)
        {
            return Overlaps(area.L,area.T,area.R-area.L,area.B-area.T,bounds.L,bounds.T,bounds.R,bounds.B);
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
                    (Touches(bounds) || (neighbor!=null && neighbor.Touches(bounds)));
                if(kind==0x8003)
                {
                    if(window!=lastOverlap && !overlaps)return;
                    if(window==lastOverlap)lastOverlap=IntPtr.Zero;
                }
                else if(!AffectsSource(ref lastOverlap,window,overlaps))return;
            }
            if(MagSetWindowSource(lens,SourceBox))InvalidateRect(lens,IntPtr.Zero,false);
        }

        // 2026/12/29 09:28:47  Xy9peng  仅在准备和首帧揭示时同步提交源矩形，后续刷新交给消息循环合并。
        /// <summary>刷新本屏背景源，immediate 为真时等待绘制，否则只请求重绘。失败返回 false，由调用方撤下投影。</summary>
        internal bool Refresh(bool immediate)
        {
            if(lens==IntPtr.Zero)
            {
                return false;
            }
            if(!immediate)
            {
                return InvalidateRect(lens,IntPtr.Zero,false);
            }
            return MagSetWindowSource(lens,SourceBox) &&
                RedrawWindow(lens,IntPtr.Zero,IntPtr.Zero,0x0121); // INVALIDATE | NOERASE | UPDATENOW
        }

        internal bool Place(IntPtr material)
        {
            return IsCloaked(source.Handle) && Position(material) && (neighbor==null || neighbor.Position(neighborMaterial));
        }

        /// <summary>维持本屏投影位于各自的材质窗 material 之后，只有层级或边界变化时才移动，返回是否到位。</summary>
        bool Position(IntPtr material)
        {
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
            if(neighbor!=null){neighbor.Dispose();neighbor=null;}
            if(Handle!=IntPtr.Zero)DestroyHandle();
            projection.Dispose();
            lens=IntPtr.Zero;
            if(source.Handle!=IntPtr.Zero)source.DestroyHandle();
        }
    }
}
