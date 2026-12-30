// 2026/12/30 14:57:00  Xy9peng  独立无输入合成层紧贴 WPF 面板后面，避免把面板控件当作背景再次折射。
using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Windows.System;
using Windows.UI.Composition;
using Windows.UI.Composition.Desktop;

namespace ClearBar
{
    internal sealed class PanelBackdrop : NativeWindow,IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Options { internal int Size,Thread,Apartment; }
        [StructLayout(LayoutKind.Sequential)]
        struct Bounds { internal int X,Y,Width,Height; }

        [ComImport,Guid("29E691FA-4567-4DCA-B319-D0F207EB6807"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface DesktopInterop
        {
            void CreateDesktopWindowTarget(IntPtr hwnd,[MarshalAs(UnmanagedType.Bool)]bool topmost,out IntPtr target);
        }

        [DllImport("CoreMessaging.dll")] static extern int CreateDispatcherQueueController(Options options,out IntPtr controller);
        [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hwnd,out Bounds box);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr hwnd,ref Bounds origin);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hwnd,int cmd);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hwnd,uint direction);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int w,int h,uint flags);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int key,ref int value,int size);

        static DispatcherQueueController queue;
        Compositor compositor;
        DesktopWindowTarget target;
        PanelLens lens;
        Bounds last;
        bool placing;
        int built;

        /// <summary>只为自己的背景窗口创建桌面合成目标。box 为当前面板客户区的屏幕物理坐标。</summary>
        void Create(Bounds box)
        {
            if(queue==null && DispatcherQueue.GetForCurrentThread()==null)
            {
                IntPtr controller;
                var options=new Options{Size=Marshal.SizeOf(typeof(Options)),Thread=2,Apartment=2};
                Marshal.ThrowExceptionForHR(CreateDispatcherQueueController(options,out controller));
                try{queue=(DispatcherQueueController)Marshal.GetObjectForIUnknown(controller);}
                finally{Marshal.Release(controller);}
            }
            compositor=new Compositor();
            // 无重定向位图、无激活、鼠标穿透、工具窗口。该层只在澄栏面板后方出现。
            CreateHandle(new CreateParams{Caption="ClearBar.PanelGlass",Style=unchecked((int)0x80000000),
                ExStyle=0x082000A0,X=box.X,Y=box.Y,Width=box.Width,Height=box.Height});
            int disable=1;
            DwmSetWindowAttribute(Handle,3,ref disable,4);
            IntPtr raw;
            ((DesktopInterop)(object)compositor).CreateDesktopWindowTarget(Handle,false,out raw);
            try{target=(DesktopWindowTarget)Marshal.GetObjectForIUnknown(raw);}
            finally{Marshal.Release(raw);}
        }

        /// <summary>按 owner 的显隐和客户区同步位置。仅尺寸变化时重建光学图，普通平移只移动窗口。失败由调用方释放并退回实色。</summary>
        internal void Sync(IntPtr owner)
        {
            if(placing){return;}
            if(owner==IntPtr.Zero || !IsWindowVisible(owner) || IsIconic(owner))
            {
                Hide();
                return;
            }
            placing=true;
            IntPtr before=SetThreadDpiAwarenessContext(new IntPtr(-4));
            try
            {
                Bounds box;
                if(!GetClientRect(owner,out box) || !ClientToScreen(owner,ref box) || box.Width<48 || box.Height<48)
                {
                    Hide();
                    return;
                }
                if(Handle==IntPtr.Zero){Create(box);}
                if(lens==null || last.Width!=box.Width || last.Height!=box.Height)
                {
                    var next=new PanelLens(compositor,box.Width,box.Height,box.Width/464f);
                    try{target.Root=next.Root;}
                    catch{next.Dispose();throw;}
                    if(lens!=null){lens.Dispose();}
                    lens=next;
                    built=Environment.TickCount;
                }
                if(!lens.Ready && unchecked((uint)(Environment.TickCount-built))>3000)
                {
                    throw new TimeoutException("Panel effect timeout");
                }
                // GW_HWNDPREV 必须是面板自身。保持后置、无焦点，不调整其他窗口的先后次序。
                if(last.X!=box.X || last.Y!=box.Y || last.Width!=box.Width || last.Height!=box.Height ||
                    !IsWindowVisible(Handle) || GetWindow(Handle,3)!=owner)
                {
                    if(!SetWindowPos(Handle,owner,box.X,box.Y,box.Width,box.Height,0x0250))
                    {
                        throw new InvalidOperationException("Panel positioning failed");
                    }
                    last=box;
                }
            }
            finally
            {
                SetThreadDpiAwarenessContext(before);
                placing=false;
            }
        }

        /// <summary>收起时立即停止显示，不再合成背景。再次展开复用同尺寸图层。</summary>
        internal void Hide()
        {
            if(Handle!=IntPtr.Zero && IsWindowVisible(Handle)){ShowWindow(Handle,0);}
        }

        /// <summary>只处理本层的命中和激活消息 m。内容、焦点和交互始终属于前方的 WPF 窗口。</summary>
        protected override void WndProc(ref Message m)
        {
            if(m.Msg==0x84){m.Result=new IntPtr(-1);return;}
            if(m.Msg==0x21){m.Result=new IntPtr(3);return;}
            base.WndProc(ref m);
        }

        /// <summary>离开主题或关闭程序时先撤下显示，再断开合成树并销毁窗口。</summary>
        public void Dispose()
        {
            Hide();
            try
            {
                if(target!=null){target.Root=null;}
            }
            finally
            {
                try
                {
                    if(target!=null){target.Dispose();target=null;}
                    if(lens!=null){lens.Dispose();lens=null;}
                    if(compositor!=null){compositor.Dispose();compositor=null;}
                }
                finally{if(Handle!=IntPtr.Zero){DestroyHandle();}}
            }
        }
    }
}
