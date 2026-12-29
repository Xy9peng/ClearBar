// 2026/12/29 17:40:26  Xy9peng  横栏与侧栏统一沿长轴测量，窗口、图像和恢复记录仍使用实际物理宽高。
// 2026/12/23 11:59:50  Xy9peng  定位内容子窗口，保留父任务栏的输入范围。
// 2026/12/23 10:16:45  Xy9peng  集中窗口读写，允许离线测试提供独立的双屏环境。
// 2026/12/23 09:53:15  Xy9peng  只识别系统任务栏窗口，不读取外部程序的模块。
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace ClearBar
{
    // Length 表示从开始按钮指向托盘的长度，Thickness 表示跨栏厚度。这里只变换坐标，图像保持正立。
    internal struct BarAxes
    {
        internal readonly bool Vertical;
        internal readonly int Length,Thickness;

        internal BarAxes(int width,int height)
        {
            Vertical=height>width;
            Length=Vertical?height:width;
            Thickness=Vertical?width:height;
        }

        internal bool Valid(int maximum=65535)
        {
            return Thickness>=28 && Thickness<=180 && Length>=8*Thickness && Length<=maximum;
        }

        /// <summary>把沿栏范围 [start,end) 映射到本地物理矩形，不改变屏幕原点。</summary>
        internal System.Drawing.Rectangle Slice(int start,int end)
        {
            return Vertical?new System.Drawing.Rectangle(0,start,Thickness,end-start):
                new System.Drawing.Rectangle(start,0,end-start,Thickness);
        }

        /// <summary>按该栏相对所属屏幕的位置识别左边或顶部；窗口可处在负坐标屏幕。</summary>
        internal bool LeadingEdge(int left,int top,System.Drawing.Rectangle screen)
        {
            return Vertical?(long)left-screen.Left<screen.Width/2:(long)top-screen.Top<screen.Height/2;
        }
    }

    internal class Probe
    {
        [StructLayout(LayoutKind.Sequential)]
        struct AttributeData
        {
            public int Attribute;
            public IntPtr Buffer;
            public UIntPtr Size;
        }

        [DllImport("user32.dll")]
        static extern bool GetWindowCompositionAttribute(IntPtr window,ref AttributeData data);
        [DllImport("user32.dll")]
        static extern bool SetWindowCompositionAttribute(IntPtr window,ref AttributeData data);

        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        internal static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string name,string title);
        [DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
        [DllImport("user32.dll")]
        static extern IntPtr GetShellWindow();

        /// <summary>读取或写入 window 的颜色策略。write 为真时使用 value 写入，否则用它接收原值。返回接口是否成功。</summary>
        internal virtual bool Access(IntPtr window,ref Accent value,bool write)
        {
            int bytes=Marshal.SizeOf(typeof(Accent));
            var data=new AttributeData{Attribute=19,Size=(UIntPtr)bytes,Buffer=Marshal.AllocHGlobal(bytes)};
            try
            {
                // 19 为 WCA_ACCENT_POLICY。读取失败时不得将缓冲区内容用作还原值。
                Marshal.StructureToPtr(value,data.Buffer,false);
                if(write)
                {
                    return SetWindowCompositionAttribute(window,ref data);
                }
                if(!GetWindowCompositionAttribute(window,ref data) || data.Size!=(UIntPtr)bytes)
                {
                    return false;
                }
                value=(Accent)Marshal.PtrToStructure(data.Buffer,typeof(Accent));
                return value.Mode>=0 && value.Mode<=5;
            }
            catch(EntryPointNotFoundException)
            {
                return false;
            }
            finally
            {
                Marshal.FreeHGlobal(data.Buffer);
            }
        }

        /// <summary>取得 window 所属进程编号，失败返回零。无副作用。</summary>
        internal virtual uint Owner(IntPtr window)
        {
            uint pid;
            return GetWindowThreadProcessId(window,out pid)==0?0:pid;
        }

        /// <summary>枚举与系统桌面属于同一进程的主副任务栏。返回窗口句柄列表，无参数和副作用。</summary>
        internal virtual List<IntPtr> Read()
        {
            var result=new List<IntPtr>();
            uint shell=Owner(GetShellWindow());
            if(shell==0)
            {
                return result;
            }
            foreach(string name in new[]{"Shell_TrayWnd","Shell_SecondaryTrayWnd"})
            {
                var seen=new HashSet<IntPtr>();
                IntPtr window=IntPtr.Zero;
                while((window=FindWindowEx(IntPtr.Zero,window,name,null))!=IntPtr.Zero && seen.Add(window))
                {
                    if(Owner(window)==shell)
                    {
                        result.Add(window);
                    }
                }
            }
            return result;
        }

        internal const string BridgeClass="Windows.UI.Composition.DesktopWindowContentBridge";

        /// <summary>返回 window 直接持有的任务栏内容窗口。不存在时返回零，无副作用。</summary>
        internal virtual IntPtr Content(IntPtr window)
        {
            return FindWindowEx(window,IntPtr.Zero,BridgeClass,"DesktopWindowXamlSource");
        }

        internal virtual bool HasBridge(IntPtr window)
        {
            var child=FindWindowEx(window,IntPtr.Zero,BridgeClass,null);
            return child!=IntPtr.Zero && Owner(child)==Owner(window);
        }

        /// <summary>检查 window 下是否有独立 XAML 内容层，返回检测结果。无副作用。</summary>
        internal virtual bool HasXaml(IntPtr window)
        {
            return Content(window)!=IntPtr.Zero;
        }

        // Early logon can precede the bridge by several seconds. Do not mistake a
        // partially built XAML taskbar for a legacy taskbar or write its accent.
        internal bool WaitForDesktop(long elapsedMs,bool native=false)
        {
            if(elapsedMs>=10000) return false;
            var bars=Read();
            if(bars.Count==0) return true;
            return native?!bars.TrueForAll(HasBridge):!bars.TrueForAll(HasXaml);
        }
    }
}
