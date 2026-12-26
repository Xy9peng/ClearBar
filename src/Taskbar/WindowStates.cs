using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Threading;

namespace ClearBar
{
    internal enum Scene { Desktop, Visible, Maximized, Start, Search, TaskView }

    internal sealed class StyleRules
    {
        internal bool Enabled;
        // 桌面沿用原来的第三行。其他状态 -1 表示继续匹配。
        internal readonly int[] Overrides={-1,1,-1,-1,-1};
        internal bool NeedsObserver
        {
            get {return Enabled && Array.Exists(Overrides,mode=>mode>=0);}
        }

        internal void Load(string[] lines)
        {
            Enabled=lines.Length==0 || (lines.Length>29 && lines[28]=="1");
            string[] values=lines.Length>29?lines[29].Split(','):null;
            for(int i=0;i<Overrides.Length;i++)
            {
                int mode;
                Overrides[i]=values==null?(i==1?1:-1):
                    (i<values.Length && int.TryParse(values[i],out mode) && mode>=0 && mode<Engine.Modes.Length?mode:-1);
            }
        }

        internal Scene Resolve(Scene window,Scene overlay)
        {
            if(!Enabled) return Scene.Desktop;
            if(overlay>=Scene.Start && Overrides[(int)overlay-1]>=0) return overlay;
            if(window==Scene.Maximized && Overrides[1]>=0) return Scene.Maximized;
            if(window!=Scene.Desktop && Overrides[0]>=0) return Scene.Visible;
            return Scene.Desktop;
        }
    }

    // 只在同一显示器内比较优先级。每轮重新收集，避免移屏、最小化或关闭后残留旧状态。
    internal sealed class DisplayScenes
    {
        readonly Dictionary<IntPtr,Scene> windows=new Dictionary<IntPtr,Scene>();
        IntPtr overlayDisplay;
        Scene overlay;

        internal void Observe(IntPtr display,Scene scene)
        {
            if(display==IntPtr.Zero || scene==Scene.Desktop) return;
            if(scene>=Scene.Start)
            {
                overlayDisplay=display;
                overlay=scene;
                return;
            }
            Scene previous;
            if(!windows.TryGetValue(display,out previous) || scene>previous) windows[display]=scene;
        }

        internal Scene Resolve(IntPtr display,StyleRules rules)
        {
            Scene window;
            windows.TryGetValue(display,out window);
            return rules.Resolve(window,display==overlayDisplay?overlay:Scene.Desktop);
        }

        internal BarStyles Bind(StyleRules rules,int desktop,IEnumerable<IntPtr> bars,Func<IntPtr,IntPtr> monitor)
        {
            var styles=new BarStyles(desktop);
            foreach(var bar in bars)
            {
                var scene=Resolve(monitor(bar),rules);
                styles.Add(bar,scene==Scene.Desktop?desktop:rules.Overrides[(int)scene-1]);
            }
            return styles;
        }
    }

    // 固定本轮每个任务栏窗口的样式，异步渲染期间不依赖面板所在位置。
    internal sealed class BarStyles
    {
        readonly Dictionary<IntPtr,int> modes=new Dictionary<IntPtr,int>();
        readonly int desktop;
        internal BarStyles(int desktopStyle){desktop=desktopStyle;}
        internal void Add(IntPtr bar,int mode){modes.Add(bar,mode);}
        internal int For(IntPtr bar)
        {
            int mode;
            return modes.TryGetValue(bar,out mode)?mode:desktop;
        }
        internal bool SameAs(BarStyles other)
        {
            if(other==null || desktop!=other.desktop || modes.Count!=other.modes.Count) return false;
            foreach(var item in modes)
                if(!other.modes.ContainsKey(item.Key) || other.For(item.Key)!=item.Value) return false;
            return true;
        }
        internal bool Has(int mode){return modes.Count==0?desktop==mode:modes.ContainsValue(mode);}
        internal bool Only(int mode)
        {
            foreach(int value in modes.Values) if(value!=mode) return false;
            return modes.Count!=0 || desktop==mode;
        }
        internal static bool Custom(int mode)
        {
            return Engine.IsMedia(mode) || (mode==Engine.Split && Engine.SplitGlass) ||
                (mode==2 && Engine.DarkTint!=Engine.DefaultDark) ||
                (mode==1 && !Engine.AutoAcrylic && Engine.Tint!=Engine.DefaultTint);
        }
        internal bool HasCustom
        {
            get
            {
                foreach(int mode in modes.Values) if(Custom(mode)) return true;
                return modes.Count==0 && Custom(desktop);
            }
        }
        internal bool SystemSplit(IntPtr bar){return !Engine.SplitGlass && For(bar)==Engine.Split;}

        internal bool MissingSplit(Dictionary<IntPtr,Segments.Layout> layouts)
        {
            if(!Has(Engine.Split)) return false;
            if(layouts==null || layouts.Count==0 || layouts.ContainsValue(null)) return true;
            foreach(var pair in modes)
                if(pair.Value==Engine.Split && !layouts.ContainsKey(pair.Key)) return true;
            return false;
        }
    }

    // 仅观察顶层窗口，不读取标题、文本或键盘输入。回调与扫描都在 WPF 消息线程。
    internal sealed class WindowStates : IDisposable
    {
        delegate bool Visit(IntPtr hwnd,IntPtr data);
        delegate void WinEvent(IntPtr hook,uint id,IntPtr hwnd,int obj,int child,uint thread,uint time);
        [StructLayout(LayoutKind.Sequential)]
        struct Rect { public int Left,Top,Right,Bottom; }
        [DllImport("user32.dll")] static extern bool EnumWindows(Visit visit,IntPtr data);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hwnd,int command);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out Rect rect);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr hwnd,uint flags);
        internal static IntPtr DisplayFor(IntPtr hwnd){return MonitorFromWindow(hwnd,2);}
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd,int index);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,StringBuilder name,int length);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd,int attribute,out int value,int size);
        [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access,bool inherit,uint pid);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr process,uint flags,StringBuilder path,ref int size);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint first,uint last,IntPtr module,WinEvent callback,uint process,uint thread,uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);

        readonly uint self=GetCurrentProcessId();
        readonly WinEvent callback;
        readonly List<IntPtr> hooks=new List<IntPtr>();
        readonly DispatcherTimer pending=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(55)};
        readonly StringBuilder name=new StringBuilder(256);
        bool watching;

        internal WindowStates(Action changed)
        {
            callback=OnEvent;
            pending.Tick+=delegate{pending.Stop();if(watching) changed();};
        }

        void OnEvent(IntPtr hook,uint id,IntPtr hwnd,int obj,int child,uint thread,uint time)
        {
            if(!watching || pending.IsEnabled || hwnd==IntPtr.Zero || obj!=0 || child!=0) return;
            if(id==0x800B && hwnd!=GetForegroundWindow()) return;
            Schedule();
        }

        internal void Schedule()
        {
            if(watching && !pending.IsEnabled) pending.Start();
        }

        void Subscribe(uint first,uint last)
        {
            // OUTOFCONTEXT | SKIPOWNPROCESS，注册失败时由已有秒级检查补漏。
            IntPtr hook=SetWinEventHook(first,last,IntPtr.Zero,callback,0,0,2);
            if(hook!=IntPtr.Zero) hooks.Add(hook);
        }

        internal void Watch(bool enabled)
        {
            if(watching==enabled) return;
            watching=enabled;
            if(!enabled)
            {
                pending.Stop();
                foreach(IntPtr hook in hooks) UnhookWinEvent(hook);
                hooks.Clear();
                return;
            }
            Subscribe(3,3);             // foreground
            Subscribe(0x16,0x17);       // minimize start/end
            Subscribe(0x8001,0x8003);   // destroy/show/hide
            Subscribe(0x800B,0x800B);   // foreground resize
            Subscribe(0x8017,0x8018);   // cloak/uncloak
        }

        public void Dispose(){Watch(false);}

        static string ProcessName(uint pid)
        {
            IntPtr process=OpenProcess(0x1000,false,pid);
            if(process==IntPtr.Zero) return "";
            try
            {
                int size=1024;
                var path=new StringBuilder(size);
                return QueryFullProcessImageName(process,0,path,ref size)?Path.GetFileName(path.ToString()):"";
            }
            finally {CloseHandle(process);}
        }

        internal static Scene ShellScene(string cls,string image)
        {
            if(string.Equals(image,"StartMenuExperienceHost.exe",StringComparison.OrdinalIgnoreCase)) return Scene.Start;
            if(string.Equals(image,"SearchHost.exe",StringComparison.OrdinalIgnoreCase) ||
               string.Equals(image,"SearchApp.exe",StringComparison.OrdinalIgnoreCase)) return Scene.Search;
            if((cls=="XamlExplorerHostIslandWindow" || cls=="MultitaskingViewFrame" || cls=="Windows.UI.Core.CoreWindow") &&
               string.Equals(image,"explorer.exe",StringComparison.OrdinalIgnoreCase)) return Scene.TaskView;
            return Scene.Desktop;
        }

        internal static bool AppWindow(string cls,int exStyle,bool owned)
        {
            if((exStyle & 0x08000080)!=0 || (owned && (exStyle & 0x40000)==0)) return false;
            switch(cls)
            {
                case "": case "Progman": case "WorkerW": case "Shell_TrayWnd": case "Shell_SecondaryTrayWnd":
                case "Windows.UI.Core.CoreWindow": case "XamlExplorerHostIslandWindow": case "MultitaskingViewFrame":
                case "Shell_InputSwitchTopLevelWindow": case "Windows.UI.Composition.DesktopWindowContentBridge":
                case "tooltips_class32": case "#32768": case "TaskListThumbnailWnd": case "NotifyIconOverflowWindow":
                    return false;
                default: return true;
            }
        }

        static bool OnDesktop(IntPtr hwnd)
        {
            int cloaked;
            Rect rect;
            return GetWindowRect(hwnd,out rect) &&
                rect.Right>rect.Left && rect.Bottom>rect.Top &&
                DwmGetWindowAttribute(hwnd,14,out cloaked,4)==0 && cloaked==0;
        }

        string ClassName(IntPtr hwnd)
        {
            return GetClassName(hwnd,name,name.Capacity)>0?name.ToString():"";
        }

        internal DisplayScenes Read(StyleRules rules)
        {
            var scenes=new DisplayScenes();
            if(!rules.NeedsObserver) return scenes;
            var modes=rules.Overrides;
            if(modes[2]>=0 || modes[3]>=0 || modes[4]>=0)
            {
                IntPtr focus=GetForegroundWindow();
                uint pid;
                if(focus!=IntPtr.Zero && GetWindowThreadProcessId(focus,out pid)!=0 && pid!=self &&
                   IsWindowVisible(focus) && !IsIconic(focus) && OnDesktop(focus))
                    scenes.Observe(MonitorFromWindow(focus,0),ShellScene(ClassName(focus),ProcessName(pid)));
            }
            if(modes[0]>=0 || modes[1]>=0)
            {
                EnumWindows(delegate(IntPtr hwnd,IntPtr unused)
                {
                    uint pid;
                    bool maximized=IsZoomed(hwnd);
                    if((!maximized && modes[0]<0) || !IsWindowVisible(hwnd) || IsIconic(hwnd) || GetWindowThreadProcessId(hwnd,out pid)==0 || pid==self ||
                       !AppWindow(ClassName(hwnd),GetWindowLong(hwnd,-20),GetWindow(hwnd,4)!=IntPtr.Zero) || !OnDesktop(hwnd)) return true;
                    scenes.Observe(MonitorFromWindow(hwnd,0),maximized?Scene.Maximized:Scene.Visible);
                    return true;
                },IntPtr.Zero);
            }
            return scenes;
        }
    }
}
