using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ClearBar
{
    // 系统放大控件在销毁后仍可能投递原生回调。每个启用折射的屏幕只持有
    // 一个临时进程和一个固定布局。故障只撤下该层，不影响前景、监护和其他屏。
    internal sealed class EdgeWorker : IDisposable
    {
        Process process;
        Task<string> ready;
        readonly Stopwatch clock=new Stopwatch();
        internal bool Ready {get{return ready!=null && ready.Status==TaskStatus.RanToCompletion && ready.Result=="ready";}}
        IntPtr owner,front;
        int x,y,width,height;

        internal bool Matches(IntPtr bar,IntPtr foreground,int left,int top,int w,int h)
        {
            return owner==bar && front==foreground && x==left && y==top && width==w && height==h;
        }

        internal bool Place(IntPtr bar,IntPtr foreground,IntPtr material,int left,int top,int w,int h,Segments.Layout clip)
        {
            if(process!=null)
            {
                if(process.HasExited)return false;
                if(!ready.IsCompleted)return clock.ElapsedMilliseconds<3000;
                return Ready;
            }
            owner=bar;front=foreground;x=left;y=top;width=w;height=h;
            var layout=clip??new Segments.Layout();
            var message=string.Join(" ",Array.ConvertAll(new long[]{bar.ToInt64(),foreground.ToInt64(),material.ToInt64(),
                left,top,w,h,layout.Start,layout.End,layout.SecondStart,layout.SecondEnd,layout.Square?1:0},v=>v.ToString(CultureInfo.InvariantCulture)));
            clock.Start();
            process=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--glass-edge"){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true});
            if(process==null)return false;
            ready=process.StandardOutput.ReadLineAsync();
            process.StandardInput.WriteLine(message);
            process.StandardInput.Flush();
            return true;
        }

        public void Dispose()
        {
            if(process==null)return;
            try{process.StandardInput.Close();}
            catch(IOException){}
            finally{process.Dispose();process=null;ready=null;}
        }

        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out int id);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd,StringBuilder value,int count);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out Box box);
        [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
        [StructLayout(LayoutKind.Sequential)]struct Box{internal int L,T,R,B;}

        static bool Owns(IntPtr material,int pid,int x,int y,int w,int h)
        {
            int current;
            Box bounds;
            return GetWindowThreadProcessId(material,out current)!=0 && current==pid &&
                IsWindowVisible(material) && GetWindowRect(material,out bounds) && bounds.L==x && bounds.T==y &&
                bounds.R==x+w && bounds.B==y+h;
        }

        // 只接受匿名父管道中的一行，并核对实际材质窗的进程、标题和物理边界。
        // 不读取本地配置，不控制系统窗口，不启动保护或崩溃重启。
        internal static void Run()
        {
            try
            {
                if(!Console.IsInputRedirected || !Console.IsOutputRedirected)return;
                if(SetThreadDpiAwarenessContext(new IntPtr(-4))==IntPtr.Zero)return;
                string line=Console.ReadLine();
                if(line==null || line.Length>200)return;
                string[] parts=line.Split(' ');
                if(parts.Length!=12)return;
                IntPtr bar=new IntPtr(long.Parse(parts[0],CultureInfo.InvariantCulture)),
                    front=new IntPtr(long.Parse(parts[1],CultureInfo.InvariantCulture)),
                    material=new IntPtr(long.Parse(parts[2],CultureInfo.InvariantCulture));
                int[] values=new int[12];
                for(int i=3;i<values.Length;i++)values[i]=int.Parse(parts[i],CultureInfo.InvariantCulture);
                int x=values[3],y=values[4],w=values[5],h=values[6],pid;
                if(w<224 || w>65536 || h<28 || h>180 || bar==IntPtr.Zero || front==IntPtr.Zero ||
                    GetWindowThreadProcessId(material,out pid)==0 || !Owns(material,pid,x,y,w,h))return;
                var title=new StringBuilder(64);
                if(GetWindowText(material,title,64)==0 || title.ToString()!="ClearBar.Material")return;
                using(var parent=Process.GetProcessById(pid))
                using(var edge=new Refraction())
                using(var timer=new Timer{Interval=15})
                using(var ui=new WindowsFormsSynchronizationContext())
                {
                    if(!string.Equals(parent.MainModule.FileName,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase))return;
                    Segments.Layout clip=values[7]==0?null:new Segments.Layout{Width=w,Height=h,
                        Start=values[7],End=values[8],SecondStart=values[9],SecondEnd=values[10],Square=values[11]!=0};
                    var done=Task.Run(()=>Console.ReadLine());
                    Func<bool> current=()=>!done.IsCompleted && !parent.HasExited && Owns(material,pid,x,y,w,h);
                    if(!current() || !edge.Prepare(bar,front,material,x,y,w,h,clip) || !current())return;
                    // 父管道关闭时立即让本进程的消息循环退出，不等待下一次布局轮询。
                    done.ContinueWith(t=>
                    {
                        try{ui.Post(_=>Application.ExitThread(),null);}
                        catch(InvalidOperationException){}
                    },TaskScheduler.Default);
                    bool first=true;
                    timer.Tick+=delegate
                    {
                        try
                        {
                            if(!current() || !edge.Place(material)){Application.ExitThread();return;}
                            if(first)
                            {
                                // 首次进入消息循环后才解除整层隐藏，旧请求不能抢在新模式前显示。
                                if(!edge.Reveal(current)){Application.ExitThread();return;}
                                first=false;
                                timer.Interval=500;
                                Console.WriteLine("ready");
                                Console.Out.Flush();
                            }
                            else if(!edge.Refresh())Application.ExitThread();
                        }
                        catch(Exception){Application.ExitThread();}
                    };
                    timer.Start();
                    Application.Run();
                }
            }
            catch(Exception){/* 父进程按未就绪或退出处理，自动切换高斯。 */}
            finally{Refraction.Shutdown();}
        }
    }
}
