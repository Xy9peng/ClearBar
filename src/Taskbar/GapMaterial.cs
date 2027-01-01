// 2026/12/29 17:40:26  Xy9peng  按实际栏厚设置磨砂与玻璃，沿屏幕长边放置竖向分段材质。
// 2026/12/29 15:33:10  Xy9peng  短时切换复用材质，连续闲置后归还该屏的隐藏窗口与合成器。
// 2026/12/28 12:52:10  Xy9peng  按屏管理合成目标和媒体租用，切换屏幕编辑目标不重新打开文件。
// 2026/12/24 14:09:53  Xy9peng  按系统图标、透明媒体、可选磨砂的顺序排列自有图层。
// 2026/12/24 10:08:00  Xy9peng  保留自绘窗口的两端磨砂、中央透明，原生透明模式下复用相同材质。
// 2026/12/23 17:57:18  Xy9peng  动画沿用深色背景的窗口定位和原生前景检查，退出及时释放解码器。
// 2026/12/23 14:08:34  Xy9peng  复用两屏的材质目标和色刷，隐藏时解除背景采样，避免每次切换重建合成器。
// 2026/12/23 12:50:48  Xy9peng  整条材质放在真实前景后面，保持两屏共享底色。
// 2026/12/23 12:14:06  Xy9peng  用同一个 Windows 合成器和色刷控制主副屏任务栏的空白区。
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Forms;
using Windows.System;
using Windows.UI.Composition;
using Windows.UI.Composition.Desktop;

namespace ClearBar
{
    internal sealed class GapMaterial : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Bounds
        {
            public int Left,Top,Right,Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct QueueOptions
        {
            internal int Size,ThreadType,ApartmentType;
        }

        [ComImport,Guid("29E691FA-4567-4DCA-B319-D0F207EB6807"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface DesktopInterop
        {
            /// <summary>只在澄栏自己的 window 上创建目标 target。topmost 控制与子窗口的顺序，失败抛出系统异常，无返回值。</summary>
            void CreateDesktopWindowTarget(IntPtr window,[MarshalAs(UnmanagedType.Bool)]bool topmost,out IntPtr target);
        }

        [DllImport("CoreMessaging.dll")]
        static extern int CreateDispatcherQueueController(QueueOptions options,out IntPtr controller);
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr window,int key,ref int value,int length);
        [DllImport("user32.dll")]
        static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr window,out Bounds rect);
        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int width,int height,uint flags);
        [DllImport("user32.dll")]
        static extern bool IsWindowVisible(IntPtr window);
        /// <summary>按 command 控制自有 window 的可见性，返回原先是否可见。</summary>
        [DllImport("user32.dll")]
        static extern bool ShowWindow(IntPtr window,int command);
        [DllImport("user32.dll")]
        static extern IntPtr GetWindow(IntPtr window,uint direction);

        [DllImport("user32.dll")]
        static extern int SetWindowRgn(IntPtr window,IntPtr region,bool redraw);
        [DllImport("gdi32.dll")]
        static extern bool DeleteObject(IntPtr region);

        sealed class Surface : NativeWindow,IDisposable
        {
            DesktopWindowTarget target;
            SpriteVisual root,tint;
            CompositionBackdropBrush blur;
            CompositionEffectBrush filter;
            ShapeVisual rim;
            readonly List<CompositionObject> optics=new List<CompositionObject>();
            LiveEdges live;
            EdgeWorker edges;
            Timer backdropTimer;
            bool degraded;
            int mode,glassHeight,glassWidth;
            internal LiveEdges Live {get{return live;}}
            internal string GlassPath
            {
                get{return degraded?"Fallback":Pending?"Pending":live!=null?"Live":edges!=null?"Worker":"None";}
            }
            internal bool Degraded {get{return degraded;}}
            internal bool Pending {get{return live!=null?live.Pending:edges!=null && !edges.Ready;}}
            void ClearOptics()
            {
                if(live!=null){live.Dispose();live=null;}
                if(edges!=null){edges.Dispose();edges=null;}
                if(rim!=null){if(rim.Parent!=null)root.Children.Remove(rim);rim.Dispose();rim=null;}
                foreach(var item in optics)item.Dispose();
                optics.Clear();
                if(filter!=null){root.Brush=null;filter.Dispose();filter=null;}
                degraded=false;
                glassHeight=0;
            }
            CompositionLinearGradientBrush Gradient(Compositor c,Vector2 end,Refraction.Stop[] colors)
            {
                var brush=c.CreateLinearGradientBrush();
                optics.Add(brush);
                brush.MappingMode=CompositionMappingMode.Absolute;
                brush.StartPoint=Vector2.Zero;
                brush.EndPoint=end;
                foreach(var color in colors)
                {
                    uint v=color.Color;
                    var stop=c.CreateColorGradientStop(color.Position,
                        Windows.UI.Color.FromArgb((byte)(v>>24),(byte)(v>>16),(byte)(v>>8),(byte)v));
                    brush.ColorStops.Add(stop);
                    optics.Add(stop);
                }
                return brush;
            }
            void Contour(Compositor c,Refraction.Pane pane,CompositionBrush stroke,float thickness)
            {
                var outline=c.CreateRoundedRectangleGeometry();
                optics.Add(outline);
                float inset=thickness*.5f;
                outline.Offset=new Vector2(inset,inset);
                var box=new BarAxes(glassWidth,glassHeight).Slice(pane.Left,pane.Right);
                outline.Size=new Vector2(box.Width-thickness,box.Height-thickness);
                outline.CornerRadius=new Vector2(Math.Max(0,pane.Radius-inset));
                var band=c.CreateSpriteShape(outline);
                optics.Add(band);
                band.Offset=new Vector2(box.Left,box.Top);
                band.StrokeBrush=stroke;
                band.StrokeThickness=thickness;
                rim.Shapes.Add(band);
            }
            // 用每段自己的像素坐标布光。只画窄阴影与局部反光，中央完全透出背景。
            void Highlight(Compositor c,Segments.Layout clip)
            {
                rim=c.CreateShapeVisual();
                rim.Size=new Vector2(glassWidth,glassHeight);
                var axes=new BarAxes(glassWidth,glassHeight);
                int depth=axes.Thickness;
                var shadow=Gradient(c,axes.Vertical?new Vector2(depth,0):new Vector2(0,depth),Refraction.Shadow);
                float unit=Refraction.StrokeUnit(depth);
                foreach(var pane in Refraction.Panes(glassWidth,glassHeight,clip))
                {
                    float w=pane.Right-pane.Left,k=Refraction.LightSlope;
                    // 沿 (1,k) 的投影，渐变位置为 (x+k*y)/(w+k*h)。
                    float length=(w+k*depth)/(1+k*k);
                    var direction=axes.Vertical?new Vector2(k*length,length):new Vector2(length,k*length);
                    var light=Gradient(c,direction,Refraction.Reflections(w,depth));
                    Contour(c,pane,shadow,unit*Refraction.ShadowWidth);
                    Contour(c,pane,light,unit*Refraction.LightWidth);
                }
                root.Children.InsertAtTop(rim);
            }
            internal void Optics(Compositor c,IntPtr bar,IntPtr front,int x,int y,int w,int h,Segments.Layout clip)
            {
                if(mode!=Engine.Liquid || degraded)return;
                if(live!=null)
                {
                    if(live.Healthy)return;
                    live.Dispose();
                    live=null;
                }
                // 本屏编译失败时沿用独立折射源。两条路径不会同时绘制边带。
                if(edges!=null && !edges.Matches(bar,front,x,y,w,h)){edges.Dispose();edges=null;}
                if(edges==null)edges=new EdgeWorker();
                try{if(edges.Place(bar,front,Handle,x,y,w,h,clip))return;}
                catch(System.ComponentModel.Win32Exception){}
                catch(System.IO.IOException){}
                catch(DllNotFoundException){}
                catch(EntryPointNotFoundException){}
                catch(InvalidOperationException){}
                // 系统不支持边缘投影时，明确回退到纯高斯，保留原选择。
                ClearOptics();
                SetMode(c,Engine.Gaussian,h,w);
                degraded=true;
                if(Engine.Logging)Diagnostics.RenderBatch("%1 0 0 Glass EdgeFallback");
            }
            int left=-1,right,secondLeft,secondRight,span,depth;
            bool square;
            bool SameClip(Segments.Layout layout)
            {
                return layout==null?left<0:left==layout.Start && right==layout.End &&
                    secondLeft==layout.SecondStart && secondRight==layout.SecondEnd &&
                    square==layout.Square && span==layout.Width && depth==layout.Height;
            }

            /// <summary>按 layout 只裁剪自有磨砂窗口，空值恢复整条。返回区域设置结果，不裁剪系统输入窗口。</summary>
            internal bool Clip(Segments.Layout layout)
            {
                if(layout==null)
                {
                    if(left>=0 && edges!=null){edges.Dispose();edges=null;}
                    if(left>=0 && SetWindowRgn(Handle,IntPtr.Zero,true)==0){return false;}
                    left=-1;
                    return true;
                }
                if(SameClip(layout))return true;
                if(edges!=null){edges.Dispose();edges=null;}
                IntPtr region=layout.Region(true);
                if(region==IntPtr.Zero){return false;}
                if(SetWindowRgn(Handle,region,true)==0)
                {
                    DeleteObject(region);
                    return false;
                }
                left=layout.Start;
                right=layout.End;
                secondLeft=layout.SecondStart;
                secondRight=layout.SecondEnd;
                square=layout.Square;
                span=layout.Width;
                depth=layout.Height;
                return true;
            }

            // 2026/12/29 11:08:50  Xy9peng  首帧建立桌面合成目标前即定位到本屏，避免先在主屏建立副屏材质。
            /// <summary>使用 owner 的合成器，在物理坐标 x、y 创建宽 w、高 h 的隐藏材质窗，无返回值。</summary>
            internal void Create(GapMaterial owner,int x,int y,int w,int h)
            {
                // 不创建重定向位图，不抢焦点，不加入任务栏。材质窗口只放在系统任务栏之后。
                CreateHandle(new CreateParams{Caption="ClearBar.Material",Style=unchecked((int)0x80000000),
                    ExStyle=0x082000A0,X=x,Y=y,Width=w,Height=h});
                IntPtr ptr;
                ((DesktopInterop)(object)owner.compositor).CreateDesktopWindowTarget(Handle,false,out ptr);
                try
                {
                    target=(DesktopWindowTarget)Marshal.GetObjectForIUnknown(ptr);
                }
                finally
                {
                    Marshal.Release(ptr);
                }
                root=owner.compositor.CreateSpriteVisual();
                root.Size=new Vector2(w,h);
                tint=owner.compositor.CreateSpriteVisual();
                tint.RelativeSizeAdjustment=Vector2.One;
                tint.Brush=owner.color;
                root.Children.InsertAtTop(tint);
                target.Root=root;
            }

            /// <summary>按 style 调整本屏的实时模糊。compositor 提供背景画刷。首次启用亚克力时才创建一次，其他模式不采样。无返回值。</summary>
            internal void SetMode(Compositor compositor,int style,int height=0,int width=0,Segments.Layout clip=null)
            {
                if(style==mode && glassHeight==height && Engine.Optical(style) &&
                    glassWidth==width && (style==Engine.Gaussian || SameClip(clip)))return;
                ClearOptics();
                if(backdropTimer!=null && style!=1 && style!=Engine.Gaussian){backdropTimer.Stop();}
                mode=style;
                if((style==1 || style==Engine.Gaussian) && blur==null)
                {
                    // DWMWA_USE_HOSTBACKDROPBRUSH 只作用于澄栏自己的材质窗口。
                    int enable=1;
                    Marshal.ThrowExceptionForHR(DwmSetWindowAttribute(Handle,17,ref enable,4));
                    blur=compositor.CreateHostBackdropBrush();
                }
                if(Engine.Optical(style))
                {
                    int thickness=Math.Min(width,height);
                    if(thickness<28 || thickness>180)throw new InvalidOperationException();
                    glassWidth=width;
                    glassHeight=height;
                    // HostBackdrop 已有系统模糊。液态模式只将当前帧的窄带绘制在原高光下。
                    if(style==Engine.Liquid)
                    {
                        root.Brush=null;
                        try{live=new LiveEdges(compositor,root,width,height,clip);}
                        catch(COMException){}
                        catch(ArgumentException){}
                        catch(InvalidOperationException){}
                        catch(NotImplementedException){}
                        try{Highlight(compositor,clip);}
                        catch(COMException)
                        {
                            SetMode(compositor,Engine.Gaussian,height,width);
                            degraded=true;
                            if(Engine.Logging)Diagnostics.RenderBatch("%1 0 0 Glass HighlightFallback");
                        }
                    }
                    else
                    {
                        filter=GlassEffect.Blur(compositor,blur,GlassEffect.Sigma(thickness));
                        root.Brush=filter;
                    }
                }
                else root.Brush=style==1?blur:null;
                // 隐藏窗口时移除旧画面，下一次出现时只会显示新选择的材质。
                target.Root=style==0?null:root;
                if(style==0 && IsWindowVisible(Handle))
                {
                    ShowWindow(Handle,0);
                }
            }

            // 2026/12/29 12:00:05  Xy9peng  副屏静止后系统有时不再更新背景画刷。只更新本进程的磨砂窗，不移动系统任务栏。
            /// <summary>由计时器 sender 在 Tick 事件 e 中更新副屏背景。位置立即复原，失败则隐藏材质等待重新定位，无返回值。</summary>
            void RefreshBackdrop(object sender,EventArgs e)
            {
                if(Handle==IntPtr.Zero || !IsWindowVisible(Handle))
                {
                    backdropTimer.Stop();
                    return;
                }
                IntPtr previous=SetThreadDpiAwarenessContext(new IntPtr(-4));
                if(previous==IntPtr.Zero){return;}
                try
                {
                    Bounds box;
                    if(!GetWindowRect(Handle,out box) || box.Right<=box.Left){return;}
                    // 仅改变系统合成的取样原点，两次调用都禁止重绘、激活、改变大小、排列顺序及发送位置预告。
                    const uint flags=0x061D;
                    if(!SetWindowPos(Handle,IntPtr.Zero,box.Left+1,box.Top,0,0,flags)){return;}
                    Bounds actual;
                    if(!SetWindowPos(Handle,IntPtr.Zero,box.Left,box.Top,0,0,flags) ||
                        !GetWindowRect(Handle,out actual) || actual.Left!=box.Left || actual.Top!=box.Top)
                    {
                        backdropTimer.Stop();
                        ShowWindow(Handle,0);
                    }
                }
                finally{SetThreadDpiAwarenessContext(previous);}
            }

            /// <summary>将本窗口放在 bar 后方，x、y 为物理坐标，w、h 为物理宽高。仅 secondary 副屏按需刷新磨砂，返回位置是否正确。</summary>
            internal bool Place(IntPtr bar,int x,int y,int w,int h,bool secondary)
            {
                bool refresh=secondary && (mode==1 || mode==Engine.Gaussian);
                if(refresh && backdropTimer==null)
                {
                    // 合并迟到的时钟消息，不在 UI 忙碌时追帧。液态玻璃由桌面合成器更新。
                    backdropTimer=new Timer{Interval=88};
                    backdropTimer.Tick+=RefreshBackdrop;
                }
                if(backdropTimer!=null){backdropTimer.Enabled=refresh;}
                Bounds box;
                if(IsWindowVisible(Handle) && GetWindow(Handle,3)==bar && GetWindowRect(Handle,out box) &&
                    box.Left==x && box.Top==y && box.Right==x+w && box.Bottom==y+h)
                {
                    return true;
                }
                root.Size=new Vector2(w,h);
                // SWP_SHOWWINDOW | NOACTIVATE | NOOWNERZORDER，保持原生任务栏优先接收输入。
                return SetWindowPos(Handle,bar,x,y,w,h,0x0250) && GetWindowRect(Handle,out box) &&
                    box.Left==x && box.Top==y && box.Right==x+w && box.Bottom==y+h;
            }

            /// <summary>释放本屏合成对象并销毁自有窗口，保留其他屏幕共用的画刷。无参数和返回值。</summary>
            public void Dispose()
            {
                if(backdropTimer!=null){backdropTimer.Dispose();backdropTimer=null;}
                ClearOptics();
                if(target!=null)
                {
                    target.Root=null;
                    target.Dispose();
                }
                if(tint!=null)
                {
                    tint.Dispose();
                }
                if(root!=null)
                {
                    root.Dispose();
                }
                if(blur!=null)
                {
                    blur.Dispose();
                }
                if(Handle!=IntPtr.Zero)
                {
                    DestroyHandle();
                }
            }
        }

        readonly Dictionary<IntPtr,Surface> surfaces=new Dictionary<IntPtr,Surface>();
        readonly Probe probe;
        readonly DisplayProfile profile;
        readonly IntPtr barHandle;

        /// <summary>为 windows 和 settings 保存本屏渲染范围，未使用前不创建合成器。</summary>
        internal GapMaterial(DisplayProbe windows=null,DisplayProfile settings=null)
        {
            probe=windows??new Probe();
            barHandle=windows==null?IntPtr.Zero:windows.Target.Bar;
            profile=settings??Engine.Editing;
        }

        /// <summary>通知订阅者当前媒体已变化，不影响其他播放器。</summary>
        void Notify(){MediaChanged();}
        static DispatcherQueueController controller;
        Compositor compositor;
        CompositionColorBrush color;
        Motion motion;
        internal event Action MediaChanged=delegate{};
        internal System.Windows.Media.ImageSource Preview {get{return motion==null?null:motion.Preview;}}
        internal bool MediaFailed {get{return motion!=null && motion.Failed;}}

        /// <summary>只更新正在播放的各屏矩形，不改变窗口层级，无参数和返回值。</summary>
        internal void ArrangeMedia()
        {
            if(motion!=null){motion.Arrange();}
        }

        /// <summary>离开动画或更换文件时释放所有媒体资源。无参数和返回值。</summary>
        internal void StopMedia()
        {
            if(motion!=null)
            {
                motion.ReleaseTarget(barHandle,Notify);
                motion=null;
                MediaChanged();
            }
        }

        int current=-1;
        int hiddenAt;
        internal bool Initialized { get { return compositor!=null; } }

        /// <summary>在当前界面线程首次准备 Windows 合成器。线程队列与应用同寿命，无参数和返回值。</summary>
        void Initialize()
        {
            if(controller==null && DispatcherQueue.GetForCurrentThread()==null)
            {
                var options=new QueueOptions{Size=Marshal.SizeOf(typeof(QueueOptions)),ThreadType=2,ApartmentType=2};
                IntPtr ptr;
                Marshal.ThrowExceptionForHR(CreateDispatcherQueueController(options,out ptr));
                try
                {
                    controller=(DispatcherQueueController)Marshal.GetObjectForIUnknown(ptr);
                }
                finally
                {
                    Marshal.Release(ptr);
                }
            }
            compositor=new Compositor();
            color=compositor.CreateColorBrush();
        }

        /// <summary>更新共享画刷的 AABBGGRR 色值 value，两屏由合成器一并提交。无返回值，不读取布局或保存文件。</summary>
        internal void SetColor(uint value)
        {
            if(color!=null)
            {
                var next=Windows.UI.Color.FromArgb((byte)(value>>24),(byte)value,(byte)(value>>8),(byte)(value>>16));
                if(!color.Color.Equals(next))
                {
                    color.Color=next;
                }
            }
        }

        /// <summary>按 style 提前更新隐藏窗口中的色刷。仅在首帧准备期间使用，不显示窗口，无返回值。</summary>
        internal void Prepare(int style)
        {
            if(current==0 && (style==1 || style==2))
            {
                SetColor(profile.ColorValue(style));
                foreach(var surface in surfaces.Values)
                {
                    surface.SetMode(compositor,style);
                }
                current=style;
            }
        }

        /// <summary>隐藏此前材质，解除实时模糊并保留空闲窗口供下次使用。无参数及返回值。</summary>
        internal void Park()
        {
            if(motion!=null && !motion.SuspendTarget(barHandle,true)) StopMedia();
            HideSurfaces();
        }

        /// <summary>停止本屏媒体并隐藏材质。复用已有外观检查，在连续闲置十秒后释放隐藏目标，不另设定时器。</summary>
        internal void Hide()
        {
            StopMedia();
            HideSurfaces();
            if(current==0 && compositor!=null && unchecked((uint)(Environment.TickCount-hiddenAt))>=10000u)
            {
                ReleaseSurfaces();
            }
        }

        void HideSurfaces()
        {
            Pending=false;
            if(current>0)
            {
                foreach(var surface in surfaces.Values)
                {
                    surface.SetMode(compositor,0);
                }
                // 只记实际隐藏的时刻。后续的原生外观检查不能不断把回收时间推后。
                hiddenAt=Environment.TickCount;
                current=0;
            }
        }

        internal IReadOnlyDictionary<IntPtr,Segments.Layout> SplitAreas {get;set;}
        internal bool Degraded {get;private set;}
        internal bool Pending {get;private set;}
        internal int SplitApplied {get;private set;}
        internal int SplitTotal {get;private set;}
        internal LiveEdges ActiveGlass(IntPtr bar)
        {
            Surface surface;
            return surfaces.TryGetValue(bar,out surface)?surface.Live:null;
        }
        internal string GlassPath(IntPtr bar)
        {
            Surface surface;
            return surfaces.TryGetValue(bar,out surface)?surface.GlassPath:"None";
        }
        internal bool HasSplit(IntPtr bar){return surfaces.ContainsKey(bar);}

        // 扫描和提交分属两个时刻。句柄复用、缩放和移屏都可能让旧边界失效。
        internal static Segments.Layout SplitClip(IReadOnlyDictionary<IntPtr,Segments.Layout> scan,
            IntPtr bar,Segments.Layout frame,int left,int top)
        {
            Segments.Layout clip;
            if(scan==null || frame==null || !scan.TryGetValue(bar,out clip) || clip==null ||
                clip.Owner==0 || clip.Content==IntPtr.Zero || clip.Owner!=frame.Owner || clip.Content!=frame.Content ||
                clip.Width!=frame.Width || clip.Height!=frame.Height || clip.Left!=left || clip.Top!=top ||
                !clip.Axes.Valid() ||
                !clip.ValidGaps()) return null;
            return clip;
        }

        void DropSurface(IntPtr bar)
        {
            Surface surface;
            if(!surfaces.TryGetValue(bar,out surface)) return;
            surfaces.Remove(bar);
            surface.Dispose();
        }

        /// <summary>在原生透明背景后放置 style 的自有材质，返回是否成功。保留系统图标和点击范围。</summary>
        internal bool BehindNative(int style)
        {
            var areas=new Dictionary<IntPtr,Segments.Layout>();
            IntPtr previous=SetThreadDpiAwarenessContext(new IntPtr(-4));
            if(previous==IntPtr.Zero){return false;}
            try
            {
                foreach(var bar in probe.Read())
                {
                    Bounds box;
                    if(!GetWindowRect(bar,out box))
                    {
                        if(style!=Engine.Split) return false;
                        areas[bar]=null;
                        continue;
                    }
                    int width=box.Right-box.Left,height=box.Bottom-box.Top;
                    areas[bar]=new Segments.Layout{Width=width,End=Math.Max(width,height),Height=height,
                        Owner=probe.Owner(bar),Content=probe.Content(bar)};
                }
                return areas.Count>0 && Update(areas,style);
            }
            finally {SetThreadDpiAwarenessContext(previous);}
        }

        // 高对比度或关闭系统透明时，已有原生路径不额外启用多屏磨砂层。
        internal static bool BlurAvailable
        {
            get
            {
                return !SystemParameters.HighContrast &&
                    !object.Equals(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","EnableTransparency",1),0);
            }
        }

        /// <summary>按 layouts 和 style 更新材质，返回是否成功。预备参数 warm 只允许创建隐藏目标，失败清除自有材质。</summary>
        internal bool Update(IReadOnlyDictionary<IntPtr,Segments.Layout> layouts,int style,bool warm=false)
        {
            bool split=style==Engine.Split;
            SplitTotal=split?layouts.Count:0;
            SplitApplied=0;
            bool picture=style==Engine.Picture;
            // 2026/12/29 11:09:42  Xy9peng  空路径只保留用户选择的基底，不分配播放器和透明媒体窗口。
            bool hasMedia=Engine.IsMedia(style) && !string.IsNullOrEmpty(profile.MediaFile(style));
            Pending=Degraded=false;
            style=profile.Material(style);
            if(!warm && style==0 && !hasMedia)
            {
                Hide();
                return true;
            }
            if((style==1 || Engine.Optical(style)) && !BlurAvailable)
            {
                Dispose();
                return false;
            }
            IntPtr previous=SetThreadDpiAwarenessContext(new IntPtr(-4));
            if(previous==IntPtr.Zero)
            {
                Dispose();
                return false;
            }
            bool success=false;
            try
            {
                if(hasMedia)
                {
                    if(motion!=null && !motion.Matches(profile,picture)){StopMedia();}
                    if(motion==null){motion=Motion.Acquire(barHandle,profile,picture,Notify);}
                    else if(!motion.SuspendTarget(barHandle,false)){return false;}
                }
                else{StopMedia();}
                if((style!=0 || warm) && compositor==null){Initialize();}
                // 更改媒体底色不重新打开文件。撤掉材质时保留播放位置。
                if(current!=0 && style==0)
                {
                    foreach(var layer in surfaces.Values){layer.SetMode(compositor,0);}
                }
                if(style!=0){SetColor(profile.ColorValue(style));}
                foreach(IntPtr bar in new List<IntPtr>(surfaces.Keys))
                {
                    if(!layouts.ContainsKey(bar) || layouts[bar]==null)
                    {
                        DropSurface(bar);
                    }
                }
                var display=probe as DisplayProbe;
                bool secondary=display!=null && !display.Target.Primary;
                foreach(var item in layouts)
                {
                    IntPtr bar=item.Key;
                    var gap=item.Value;
                    if(gap==null)
                    {
                        continue;
                    }
                    Bounds box;
                    if(probe.Owner(bar)!=gap.Owner || probe.Content(bar)!=gap.Content || !IsWindowVisible(bar) ||
                        !GetWindowRect(bar,out box) || box.Right-box.Left!=gap.Width || box.Bottom-box.Top!=gap.Height)
                    {
                        if(split){DropSurface(bar);continue;}
                        return false;
                    }
                    Segments.Layout clip=split?SplitClip(SplitAreas,bar,gap,box.Left,box.Top):null;
                    if(split && clip==null)
                    {
                        // 只撤下该屏旧材质，避免缺失坐标被当作整条磨砂或影响其他屏。
                        DropSurface(bar);
                        continue;
                    }
                    var rect=gap.Axes.Slice(gap.Start,gap.End);
                    int x=box.Left+rect.Left,y=box.Top+rect.Top,w=rect.Width,h=rect.Height;
                    IntPtr front=gap.Front==IntPtr.Zero?bar:gap.Front;
                    if(hasMedia)
                    {
                        if(!motion.Place(bar,front,x,y,w,h))
                        {
                            return false;
                        }
                        if(style==0){continue;}
                        front=motion.WindowFor(bar);
                    }
                    try
                    {
                        Surface surface;
                        bool added=!surfaces.TryGetValue(bar,out surface);
                        if(added)
                        {
                            surface=new Surface();
                            surfaces.Add(bar,surface);
                            surface.Create(this,x,y,w,h);
                        }
                        if(added || current!=style || (Engine.Optical(style) && !surface.Degraded))
                            surface.SetMode(compositor,style,h,w,clip);
                        if(!surface.Clip(clip) || (!warm && !surface.Place(front,x,y,w,h,secondary)))
                        {
                            if(split){DropSurface(bar);continue;}
                            return false;
                        }
                        if(!warm && style==Engine.Liquid)
                        {
                            surface.Optics(compositor,bar,front,x,y,w,h,clip);
                            Degraded|=surface.Degraded;
                            Pending|=surface.Pending;
                        }
                    }
                    catch(Exception error)
                    {
                        // 只隔离本屏窗口和合成目标的可恢复错误。公共合成器异常仍走整体恢复。
                        if(!split || !(error is COMException || error is System.ComponentModel.Win32Exception ||
                            error is InvalidOperationException || error is ArgumentException)) throw;
                        DropSurface(bar);
                        TaskbarGuard.Log("split surface",error);
                        continue;
                    }
                    if(split && !warm) SplitApplied++;
                }
                current=style;
                success=true;
                return true;
            }
            finally
            {
                SetThreadDpiAwarenessContext(previous);
                if(!success)
                {
                    Dispose();
                }
            }
        }

        /// <summary>先释放目标窗口，再释放共用色刷和合成器。无参数与返回值，可重复执行。</summary>
        public void Dispose()
        {
            StopMedia();
            ReleaseSurfaces();
        }

        internal void ParkForDisplayChange()
        {
            if(motion!=null)
            {
                if(!motion.SuspendTarget(barHandle,true)){StopMedia();}
            }
            ReleaseSurfaces();
        }

        void ReleaseSurfaces()
        {
            foreach(var surface in surfaces.Values)
            {
                surface.Dispose();
            }
            surfaces.Clear();
            if(color!=null)
            {
                color.Dispose();
                color=null;
            }
            if(compositor!=null)
            {
                compositor.Dispose();
                compositor=null;
            }
            current=-1;
            Pending=Degraded=false;
        }
    }
}
