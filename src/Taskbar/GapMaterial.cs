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
    // 相同样式复用色刷和媒体解码器，只有实际使用该样式的任务栏参与绘制。
    internal sealed class TaskbarMaterials : IDisposable
    {
        readonly GapMaterial[] groups=new GapMaterial[Engine.Modes.Length];
        internal event Action MediaChanged=delegate{};
        internal Dictionary<IntPtr,Segments.Layout> SplitAreas {get;set;}
        internal TaskbarMaterials()
        {
            for(int i=0;i<groups.Length;i++)
            {
                groups[i]=new GapMaterial();
                groups[i].MediaChanged+=delegate{MediaChanged();};
            }
        }
        GapMaterial Selected {get{return groups[Engine.PictureSelected?Engine.Picture:Engine.Motion];}}
        internal System.Windows.Media.ImageSource Preview {get{return Selected.Preview;}}
        internal bool MediaFailed {get{return Selected.MediaFailed;}}
        internal bool FailedFor(int mode){return groups[mode].MediaFailed;}
        internal void RetryFailed(){foreach(var group in groups) if(group.MediaFailed) group.StopMedia();}
        internal void StopMedia(){Selected.StopMedia();}
        internal void ArrangeMedia(){Selected.ArrangeMedia();}
        internal void Hide(){foreach(var group in groups) group.Hide();}
        public void Dispose(){foreach(var group in groups) group.Dispose();}
        internal void RefreshColors()
        {
            for(int i=1;i<groups.Length;i++) groups[i].SetColor(Engine.ColorValue(Engine.Material(i)));
        }
        internal bool Initialized {get{return groups[1].Initialized;}}
        internal void Warm(IReadOnlyDictionary<IntPtr,Segments.Layout> areas){groups[1].Update(areas,0,true);}
        internal void Prepare(BarStyles styles)
        {
            if(styles.Has(1)) groups[1].Prepare(1);
            if(styles.Has(2)) groups[2].Prepare(2);
        }
        internal bool BehindNative(BarStyles styles)
        {
            var areas=GapMaterial.NativeAreas();
            return areas!=null && areas.Count>0 && Update(areas,styles,true);
        }

        internal static Dictionary<int,Dictionary<IntPtr,Segments.Layout>> Group(
            IReadOnlyDictionary<IntPtr,Segments.Layout> areas,BarStyles styles,bool native,
            Dictionary<IntPtr,Segments.Layout> splits=null)
        {
            var result=new Dictionary<int,Dictionary<IntPtr,Segments.Layout>>();
            foreach(var pair in areas)
            {
                int mode=styles.For(pair.Key);
                if(mode==0 || styles.SystemSplit(pair.Key) || (native && !BarStyles.Custom(mode))) continue;
                // 分段坐标可能在异步扫描后失效。只撤下该屏的磨砂，其他屏继续绘制。
                if(mode==Engine.Split)
                {
                    Segments.Layout clip;
                    if(splits==null || !splits.TryGetValue(pair.Key,out clip) || clip==null) continue;
                    if(pair.Value==null || clip.Width!=pair.Value.Width || clip.Height!=pair.Value.Height)
                    {
                        splits[pair.Key]=null;
                        continue;
                    }
                }
                Dictionary<IntPtr,Segments.Layout> bars;
                if(!result.TryGetValue(mode,out bars)) result.Add(mode,bars=new Dictionary<IntPtr,Segments.Layout>());
                bars.Add(pair.Key,pair.Value);
            }
            return result;
        }

        internal bool Update(IReadOnlyDictionary<IntPtr,Segments.Layout> areas,BarStyles styles,bool native=false)
        {
            var active=Group(areas,styles,native,SplitAreas);
            for(int i=1;i<groups.Length;i++) if(!active.ContainsKey(i)) groups[i].Hide();
            foreach(var pair in active)
            {
                var group=groups[pair.Key];
                group.SplitAreas=SplitAreas;
                if(!group.Update(pair.Value,pair.Key)) return false;
            }
            return true;
        }
    }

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
            int left=-1,right,span,depth;

            /// <summary>按 layout 只裁剪自有磨砂窗口，空值恢复整条。返回区域设置结果，不裁剪系统输入窗口。</summary>
            internal bool Clip(Segments.Layout layout)
            {
                if(layout==null)
                {
                    if(left>=0 && SetWindowRgn(Handle,IntPtr.Zero,true)==0){return false;}
                    left=-1;
                    return true;
                }
                if(left==layout.Start && right==layout.End && span==layout.Width && depth==layout.Height){return true;}
                IntPtr region=layout.Region(true);
                if(region==IntPtr.Zero){return false;}
                if(SetWindowRgn(Handle,region,true)==0)
                {
                    DeleteObject(region);
                    return false;
                }
                left=layout.Start;
                right=layout.End;
                span=layout.Width;
                depth=layout.Height;
                return true;
            }

            /// <summary>在本进程创建不激活的材质窗口。owner 提供共享画刷和合成器，w 和 h 是物理像素尺寸。无返回值。</summary>
            internal void Create(GapMaterial owner,int w,int h)
            {
                // 不创建重定向位图，不抢焦点，不加入任务栏。材质窗口只放在系统任务栏之后。
                CreateHandle(new CreateParams{Caption="ClearBar.Material",Style=unchecked((int)0x80000000),
                    ExStyle=0x082000A0,Width=w,Height=h});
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
            internal void SetMode(Compositor compositor,int style)
            {
                if(style==1 && blur==null)
                {
                    // DWMWA_USE_HOSTBACKDROPBRUSH 只作用于澄栏自己的材质窗口。
                    int enable=1;
                    Marshal.ThrowExceptionForHR(DwmSetWindowAttribute(Handle,17,ref enable,4));
                    blur=compositor.CreateHostBackdropBrush();
                }
                root.Brush=style==1?blur:null;
                // 隐藏窗口时移除旧画面，下一次出现时只会显示新选择的材质。
                target.Root=style==0?null:root;
                if(style==0 && IsWindowVisible(Handle))
                {
                    ShowWindow(Handle,0);
                }
            }

            /// <summary>将本窗口放在 bar 后方，x、y 为物理坐标，w、h 为物理宽高。回读位置与尺寸，返回是否符合预期。</summary>
            internal bool Place(IntPtr bar,int x,int y,int w,int h)
            {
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
        readonly Probe probe=new Probe();
        DispatcherQueueController controller;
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
                motion.Dispose();
                motion=null;
                MediaChanged();
            }
        }

        int current=-1;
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

        /// <summary>更新同一样式下各屏共享画刷的 AABBGGRR 色值，不读取布局或保存文件。</summary>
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
                SetColor(Engine.ColorValue(style));
                foreach(var surface in surfaces.Values)
                {
                    surface.SetMode(compositor,style);
                }
                current=style;
            }
        }

        /// <summary>隐藏此前材质，解除实时模糊并保留空闲窗口供下次使用。无参数及返回值。</summary>
        internal void Hide()
        {
            StopMedia();
            if(current>0)
            {
                foreach(var surface in surfaces.Values)
                {
                    surface.SetMode(compositor,0);
                }
                current=0;
            }
        }

        internal IReadOnlyDictionary<IntPtr,Segments.Layout> SplitAreas {get;set;}

        /// <summary>读取每个原生任务栏的物理尺寸，供自有材质按屏分配。</summary>
        internal static Dictionary<IntPtr,Segments.Layout> NativeAreas()
        {
            var probe=new Probe();
            var areas=new Dictionary<IntPtr,Segments.Layout>();
            IntPtr previous=SetThreadDpiAwarenessContext(new IntPtr(-4));
            if(previous==IntPtr.Zero){return null;}
            try
            {
                foreach(var bar in probe.Read())
                {
                    Bounds box;
                    if(!GetWindowRect(bar,out box)){return null;}
                    int width=box.Right-box.Left;
                    areas[bar]=new Segments.Layout{Width=width,End=width,Height=box.Bottom-box.Top,
                        Owner=probe.Owner(bar),Content=probe.Content(bar)};
                }
                return areas;
            }
            finally {SetThreadDpiAwarenessContext(previous);}
        }

        /// <summary>按 layouts 和 style 更新材质，返回是否成功。预备参数 warm 只允许创建隐藏目标，失败清除自有材质。</summary>
        internal bool Update(IReadOnlyDictionary<IntPtr,Segments.Layout> layouts,int style,bool warm=false)
        {
            bool picture=style==Engine.Picture;
            bool split=style==Engine.Split;
            bool hasMedia=Engine.IsMedia(style);
            style=split?1:Engine.Material(style);
            if(!warm && style==0 && !hasMedia)
            {
                Hide();
                return true;
            }
            if(style==1 && (SystemParameters.HighContrast ||
                object.Equals(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","EnableTransparency",1),0)))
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
                    if(motion==null){motion=new Motion(MediaChanged,picture);}
                    motion.Prune(layouts);
                }
                else{StopMedia();}
                if((style!=0 || warm) && compositor==null){Initialize();}
                // 更改媒体底色不重新打开文件。撤掉材质时保留播放位置。
                if(current!=0 && style==0)
                {
                    foreach(var layer in surfaces.Values){layer.SetMode(compositor,0);}
                }
                if(style!=0){SetColor(Engine.ColorValue(style));}
                foreach(IntPtr bar in new List<IntPtr>(surfaces.Keys))
                {
                    if(!layouts.ContainsKey(bar) || layouts[bar]==null)
                    {
                        surfaces[bar].Dispose();
                        surfaces.Remove(bar);
                    }
                }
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
                        return false;
                    }
                    int x=box.Left+gap.Start,y=box.Top,w=gap.End-gap.Start,h=gap.Height;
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
                    Surface surface;
                    bool added=!surfaces.TryGetValue(bar,out surface);
                    if(added)
                    {
                        surface=new Surface();
                        surfaces.Add(bar,surface);
                        surface.Create(this,w,h);
                    }
                    if(added || current!=style)
                    {
                        surface.SetMode(compositor,style);
                    }
                    Segments.Layout clip=null;
                    if(split && (SplitAreas==null || !SplitAreas.TryGetValue(bar,out clip) || clip==null ||
                        clip.Width!=gap.Width || clip.Height!=gap.Height)){return false;}
                    if(!surface.Clip(clip)){return false;}
                    if(!warm && !surface.Place(front,x,y,w,h))
                    {
                        return false;
                    }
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
        }
    }
}
