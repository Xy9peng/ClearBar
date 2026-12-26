using System;
using System.Runtime.InteropServices;
using System.Text;

namespace ClearBar
{
    internal enum FullscreenAction { Keep, Pause, Stop }
    internal enum WindowCondition { Normal, Maximized, Fullscreen }

    // 不修改常规设置。全屏优先，最大化规则只用于任务栏仍可见的桌面。
    internal struct WindowDecision
    {
        internal int Style;
        internal FullscreenAction Action;
        internal bool Override;

        internal static WindowDecision Resolve(WindowCondition observed,int normal,int maximized,FullscreenAction policy,bool previousOverride=false)
        {
            // 全屏保持之前的播放源。退出后重新判断是否仍有最大化窗口。
            bool use=(observed==WindowCondition.Maximized || (observed==WindowCondition.Fullscreen && previousOverride))
                && maximized>=0 && maximized<Engine.Modes.Length && maximized!=normal;
            return new WindowDecision{
                Style=use?maximized:normal,Override=use,
                Action=observed==WindowCondition.Fullscreen?policy:FullscreenAction.Keep
            };
        }
    }

    // 不采集标题、按键或进程文件名。事件仅用于唤起判断，不改图标取帧或媒体时钟。
    internal sealed class WindowPolicy : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        internal struct Box
        {
            internal int Left,Top,Right,Bottom;
            internal Box(int left,int top,int right,int bottom)
            {Left=left;Top=top;Right=right;Bottom=bottom;}
            internal bool Valid {get{return Right>Left && Bottom>Top;}}
        }

        [StructLayout(LayoutKind.Sequential)]
        struct MonitorInfo {internal int Size;internal Box Screen,Work;internal uint Flags;}
        delegate bool Visit(IntPtr window,IntPtr param);
        delegate void Notify(IntPtr hook,uint kind,IntPtr window,int obj,int child,uint thread,uint time);
        [DllImport("user32.dll")] static extern bool EnumWindows(Visit callback,IntPtr data);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr window);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr window,int index);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr window,StringBuilder name,int capacity);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
        [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window,out Box rect);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr window,uint flags);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr monitor,ref MonitorInfo info);
        [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")] static extern int Bounds(IntPtr hwnd,int key,out Box rect,int bytes);
        [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")] static extern int Cloak(IntPtr hwnd,int key,out int value,int bytes);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint first,uint last,IntPtr module,Notify fn,uint pid,uint thread,uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);

        readonly uint self=GetCurrentProcessId();
        readonly StringBuilder name=new StringBuilder(192);
        readonly Notify notify;
        readonly Action update;
        readonly Visit visit;
        readonly Probe probe=new Probe();
        readonly IntPtr[] hooks=new IntPtr[4];
        bool enabled,maxFound,watchMaximized;
        WindowCondition foregroundState;
        IntPtr foreground;

        internal WindowPolicy(Action changed)
        {
            update=changed;
            notify=Event;
            visit=FindMaximized;
        }

        internal static bool IsApplication(string cls,int flags)
        {
            if((flags & 0x08000080)!=0) return false; // 非激活窗口、工具浮层
            switch(cls)
            {
                case "":case "Progman":case "WorkerW":case "Shell_TrayWnd":case "Shell_SecondaryTrayWnd":
                case "NotifyIconOverflowWindow":case "#32768":case "tooltips_class32":
                case "MultitaskingViewFrame":case "XamlExplorerHostIslandWindow":
                case "TaskListThumbnailWnd":case "Windows.UI.Composition.DesktopWindowContentBridge":
                    return false;
            }
            return true;
        }

        // 使用可见外框，避开 GetWindowRect 的隐形缩放边框。负坐标和跨屏窗口均按物理像素计算。
        internal static WindowCondition Classify(Box bounds,Box screen,bool maximized,bool taskbarVisible)
        {
            if(!bounds.Valid || !screen.Valid || bounds.Top>=screen.Bottom || bounds.Bottom<=screen.Top ||
                bounds.Left>=screen.Right || bounds.Right<=screen.Left) return WindowCondition.Normal;
            if(bounds.Left<=screen.Left+1 && bounds.Top<=screen.Top+1 &&
                bounds.Right>=screen.Right-1 && bounds.Bottom>=screen.Bottom-1) return WindowCondition.Fullscreen;
            return maximized && taskbarVisible?WindowCondition.Maximized:WindowCondition.Normal;
        }

        bool TaskbarVisible(IntPtr monitor,Box screen)
        {
            foreach(var bar in probe.Read())
            {
                Box area;
                if(IsWindowVisible(bar) && MonitorFromWindow(bar,0)==monitor && GetWindowRect(bar,out area) &&
                    Math.Min(screen.Right,area.Right)-Math.Max(screen.Left,area.Left)>2 &&
                    Math.Min(screen.Bottom,area.Bottom)-Math.Max(screen.Top,area.Top)>2) return true;
            }
            return false;
        }

        WindowCondition Inspect(IntPtr hwnd,bool checkMaximized)
        {
            uint process;
            int hidden;
            Box rect;
            if(hwnd==IntPtr.Zero || !IsWindowVisible(hwnd) || IsIconic(hwnd) ||
                GetWindowThreadProcessId(hwnd,out process)==0 || process==self ||
                GetClassName(hwnd,name,name.Capacity)==0 || !IsApplication(name.ToString(),GetWindowLong(hwnd,-20)) ||
                Cloak(hwnd,14,out hidden,4)!=0 || hidden!=0) return WindowCondition.Normal;
            IntPtr monitor=MonitorFromWindow(hwnd,0);
            var info=new MonitorInfo{Size=Marshal.SizeOf(typeof(MonitorInfo))};
            if(monitor==IntPtr.Zero || !GetMonitorInfo(monitor,ref info) ||
                (Bounds(hwnd,9,out rect,16)!=0 && !GetWindowRect(hwnd,out rect))) return WindowCondition.Normal;
            var state=Classify(rect,info.Screen,checkMaximized && IsZoomed(hwnd),true);
            if(state==WindowCondition.Maximized && !TaskbarVisible(monitor,info.Screen)) return WindowCondition.Normal;
            return state;
        }

        bool FindMaximized(IntPtr hwnd,IntPtr unused)
        {
            if(hwnd!=foreground && IsZoomed(hwnd) && Inspect(hwnd,true)==WindowCondition.Maximized)
            {
                maxFound=true;
                return false;
            }
            return true;
        }

        internal WindowCondition Read(bool checkMaximized)
        {
            if(!enabled) return WindowCondition.Normal;
            foreground=GetForegroundWindow();
            watchMaximized=checkMaximized;
            var state=foregroundState=Inspect(foreground,checkMaximized);
            if(state!=WindowCondition.Normal || !checkMaximized) return state;
            maxFound=false;
            EnumWindows(visit,IntPtr.Zero);
            return maxFound?WindowCondition.Maximized:WindowCondition.Normal;
        }

        void Event(IntPtr hook,uint kind,IntPtr hwnd,int obj,int child,uint thread,uint time)
        {
            if(!enabled || hwnd==IntPtr.Zero || obj!=0 || child!=0) return;
            if(kind==0x800B)
            {
                if(hwnd!=GetForegroundWindow()) return;
                // 普通窗口移动时也能产生大量位置事件。同类移动无需再枚举所有窗口。
                if(hwnd==foreground && Inspect(hwnd,watchMaximized)==foregroundState) return;
            }
            update();
        }

        internal void Watch(bool active)
        {
            if(enabled==active) return;
            enabled=active;
            if(!active)
            {
                for(int i=0;i<hooks.Length;i++)
                {
                    if(hooks[i]!=IntPtr.Zero) UnhookWinEvent(hooks[i]);
                    hooks[i]=IntPtr.Zero;
                }
                return;
            }
            // 仅接收进程外通知。事件到达后立即处理，系统拒绝监听时由已有秒钟补检。
            hooks[0]=SetWinEventHook(3,3,IntPtr.Zero,notify,0,0,2); // 前台切换
            hooks[1]=SetWinEventHook(0x16,0x17,IntPtr.Zero,notify,0,0,2); // 最小化和还原
            hooks[2]=SetWinEventHook(0x800B,0x800B,IntPtr.Zero,notify,0,0,2); // 无边框、F11
            hooks[3]=SetWinEventHook(0x000B,0x000B,IntPtr.Zero,notify,0,0,2); // 结束移动或调整大小
        }

        public void Dispose(){Watch(false);}
    }
}
