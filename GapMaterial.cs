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
        [DllImport("user32.dll")]
        static extern IntPtr GetWindow(IntPtr window,uint direction);

        sealed class Surface : NativeWindow,IDisposable
        {
            DesktopWindowTarget target;
            SpriteVisual root,tint;
            CompositionBackdropBrush blur;

            /// <summary>在本进程创建不激活的材质窗口。owner 提供共享画刷和合成器，w 和 h 是物理像素尺寸。无返回值。</summary>
            internal void Create(GapMaterial owner,int w,int h)
            {
                // 不创建重定向位图，不抢焦点，不加入任务栏。材质窗口只放在系统任务栏之后。
                CreateHandle(new CreateParams{Caption="ClearBar.Material",Style=unchecked((int)0x80000000),
                    ExStyle=0x082000A0,Width=w,Height=h});
                if(owner.current==1)
                {
                    // DWMWA_USE_HOSTBACKDROPBRUSH 允许合成器直接采样本窗口后方的实时内容。
                    int enable=1;
                    Marshal.ThrowExceptionForHR(DwmSetWindowAttribute(Handle,17,ref enable,4));
                }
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
                if(owner.current==1)
                {
                    // 背后画面与窗口绑定，逐屏创建采样画刷。主副屏只共享前景色及其提交时机。
                    blur=owner.compositor.CreateHostBackdropBrush();
                    root.Brush=blur;
                }
                tint=owner.compositor.CreateSpriteVisual();
                tint.RelativeSizeAdjustment=Vector2.One;
                tint.Brush=owner.color;
                root.Children.InsertAtTop(tint);
                target.Root=root;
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
        int current=-1;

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

        /// <summary>按屏幕布局 layouts 和模式 style 更新实时材质，核对实际位置后返回是否成功。失败清除自有材质。</summary>
        internal bool Update(Dictionary<IntPtr,Segments.Layout> layouts,int style)
        {
            if(current!=style)
            {
                Dispose();
            }
            if(style!=1 && style!=2)
            {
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
                if(compositor==null)
                {
                    Initialize();
                    current=style;
                    SetColor(Engine.ColorValue(style));
                }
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
                    Surface surface;
                    if(!surfaces.TryGetValue(bar,out surface))
                    {
                        surface=new Surface();
                        surfaces.Add(bar,surface);
                        surface.Create(this,w,h);
                    }
                    if(!surface.Place(gap.Front==IntPtr.Zero?bar:gap.Front,x,y,w,h))
                    {
                        return false;
                    }
                }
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
