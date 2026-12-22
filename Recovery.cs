using System;
using System.Runtime.InteropServices;
using System.Diagnostics;

namespace ClearBar {
    // Times use a monotonic clock. One short session, never an endless watchdog.
    internal sealed class Recovery {
        public const int Limit = 120;
        public int Requests;
        public bool Done, Success;
        public string Status = "正在检查";
        private string key;
        private double stableSince, lastSent = -100;
        private bool issued;
        public void Tick(Probe p, double seconds, Func<Probe,bool> refresh) {
            if(Done) return;
            if(seconds >= Limit) { Done=true; Status="检查已超时"; return; }
            if(!p.Ready || p.Engine==0) {
                key=null; Status=p.Problem; return;
            }
            if(!p.Supported) { Done=true; Status="暂不支持此版本"; return; }
            if(p.Attached) { Done=Success=true; Status=Requests==0?"组件已连接":"已检测到连接恢复"; return; }
            if(p.Key!=key) { key=p.Key; stableSince=seconds; }
            double next=Math.Max(stableSince+8, lastSent+(Requests==1?15:25));
            if(seconds<next) {
                Status=Requests==0?"等待任务栏稳定":(issued?"正在复查连接":"稍后重试");
                return;
            }
            if(Requests>=3 || Limit-seconds<8) { Done=true; Status="未检测到连接恢复"; return; }
            Requests++;
            lastSent=seconds;
            issued=refresh(p);
            Status=issued?"已请求刷新":"未能发送请求";
        }
    }

    internal static class Link {
        [DllImport("user32.dll", CharSet=CharSet.Unicode)]
        private static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr h, out int id);
        [DllImport("user32.dll", SetLastError=true)]
        private static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
        // Only our own verified 2026.4 child. Use its reset command without a second-launch balloon.
        public static bool Refresh(Probe previous, bool force) {
            Probe now=Probe.Read();
            if(now.Key!=previous.Key || !now.Ready || !now.Supported || now.Engine==0 || (!force && now.Attached)) return false;
            IntPtr h=FindWindow("TrayWindow","TranslucentTB");
            int id;
            if(h==IntPtr.Zero || GetWindowThreadProcessId(h,out id)==0 || id!=now.Engine) return false;
            return Engine.Ours(id) && PostMessage(h,0x0312,new IntPtr(2),new IntPtr(0x00700007));
        }
    }
}
