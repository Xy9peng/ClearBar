using System;
using System.Diagnostics;
using System.Text;
using System.Runtime.InteropServices;

namespace ClearBar {
    internal sealed class Probe {
        private delegate bool Visitor(IntPtr hwnd, IntPtr data);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)]
        private static extern IntPtr FindWindow(string className, string title);
        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out int pid);
        [DllImport("user32.dll")]
        private static extern bool EnumChildWindows(IntPtr parent, Visitor callback, IntPtr data);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hwnd, StringBuilder name, int max);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hwnd, StringBuilder name, int max);

        public int Explorer, Engine, Islands;
        public bool Tap, Hooks, TaskbarDll, Ready;
        public string Version = "", Problem = "";
        public long Handle;
        public bool Attached { get { return Islands==1 ? Tap : (Islands==2 && Hooks); } }
        public bool Supported { get { return (Version??"").StartsWith("2026.4.", StringComparison.Ordinal); } }
        public string Key { get { return Explorer + "/" + Handle + "/" + Islands + "/" + Engine; } }

        public static Probe Read() {
            Probe s = new Probe();
            try {
                IntPtr h = FindWindow("Shell_TrayWnd", null);
                if(h == IntPtr.Zero || GetWindowThreadProcessId(h, out s.Explorer) == 0) {
                    s.Problem = "正在等待 Windows 任务栏"; return s;
                }
                s.Handle = h.ToInt64();
                using(Process shell = Process.GetProcessById(s.Explorer)) {
                    if (!String.Equals(shell.ProcessName,"explorer",StringComparison.OrdinalIgnoreCase)) {
                        s.Problem = "任务栏由其他程序管理"; return s;
                    }
                    foreach(ProcessModule m in shell.Modules) {
                        switch(m.ModuleName.ToLowerInvariant()) {
                            case "explorertap.dll": s.Tap = true; break;
                            case "explorerhooks.dll": s.Hooks = true; break;
                            case "taskbar.dll": s.TaskbarDll = true; break;
                        }
                    }
                }
                EnumChildWindows(h, delegate(IntPtr c, IntPtr ignored) {
                    StringBuilder b = new StringBuilder(128);
                    if(GetClassName(c,b,b.Capacity)>0 && b.ToString()=="Windows.UI.Composition.DesktopWindowContentBridge"
                        && GetWindowText(c,b,b.Capacity)>0 && b.ToString()=="DesktopWindowXamlSource") s.Islands++;
                    return true;
                }, IntPtr.Zero);
                s.Ready = s.TaskbarDll && (s.Islands==1 || s.Islands==2);
                IntPtr app=FindWindow("TrayWindow","TranslucentTB");
                int pid;
                if(app!=IntPtr.Zero && GetWindowThreadProcessId(app,out pid)!=0) {
                    using(Process t=Process.GetProcessById(pid)) {
                        if(String.Equals(t.ProcessName,"TranslucentTB",StringComparison.OrdinalIgnoreCase)) {
                            s.Version=t.MainModule.FileVersionInfo.FileVersion;
                            s.Engine=pid;
                        }
                    }
                }
                if(!s.Ready) s.Problem="尚未识别任务栏布局";
                else if(s.Engine==0) s.Problem="等待 TranslucentTB 启动";
            } catch(Exception e) {
                s.Ready=false;
                s.Problem="检测未完成 · "+e.GetType().Name;
            }
            return s;
        }
        public override string ToString() {
            return String.Format("Explorer={0} TaskbarDll={1} Islands={2} Ready={3} Engine={4} Version={5} TAP={6} Hooks={7} {8}",
                Explorer,TaskbarDll,Islands,Ready,Engine,Version,Tap,Hooks,Problem);
        }
    }
}
