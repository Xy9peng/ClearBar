// 2026/12/29 17:42:03  Xy9peng  侧栏独立取样，不把分离的屏幕区域并入同一张大表面。
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Threading;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ClearBar
{
    // 系统放大控件在销毁后仍可能投递原生回调。每组启用折射的任务栏只持有
    // 一个临时进程和一个固定布局。故障只撤下该层，不影响前景及退出保护。
    internal sealed class EdgeWorker : IDisposable
    {
        // 2026/12/29 10:34:18  Xy9peng  相邻任务栏共用一个受限的系统源。每屏单独定位和裁剪，异常时先拆回独立源。
        internal sealed class Target
        {
            internal IntPtr Bar,Front,Material;
            internal Rectangle Bounds;
            internal Segments.Layout Clip;

            /// <summary>将当前屏的窗口、物理坐标和分段信息编码成一行中的一项，只交给匿名管道。</summary>
            internal string Encode()
            {
                var layout=Clip??new Segments.Layout();
                return string.Join(" ",Array.ConvertAll(new long[]{Bar.ToInt64(),Front.ToInt64(),Material.ToInt64(),
                    Bounds.X,Bounds.Y,Bounds.Width,Bounds.Height,layout.Start,layout.End,layout.SecondStart,
                    layout.SecondEnd,layout.Square?1:0},v=>v.ToString(CultureInfo.InvariantCulture)));
            }

            /// <summary>按 line 解出一屏，核对材质窗标题与共同的宿主进程 pid。无效输入返回 null，不改窗口。</summary>
            internal static Target Read(string line,ref int pid)
            {
                string[] fields=line.Split(' ');
                if(fields.Length!=12){return null;}
                var item=new Target{
                    Bar=new IntPtr(long.Parse(fields[0],CultureInfo.InvariantCulture)),
                    Front=new IntPtr(long.Parse(fields[1],CultureInfo.InvariantCulture)),
                    Material=new IntPtr(long.Parse(fields[2],CultureInfo.InvariantCulture))};
                int[] v=new int[12];
                for(int i=3;i<v.Length;i++){v[i]=int.Parse(fields[i],CultureInfo.InvariantCulture);}
                item.Bounds=new Rectangle(v[3],v[4],v[5],v[6]);
                int owner;
                var title=new StringBuilder(64);
                if(!Valid(item.Bounds) || item.Bar==IntPtr.Zero || item.Front==IntPtr.Zero ||
                    GetWindowThreadProcessId(item.Material,out owner)==0 || (pid!=0 && pid!=owner) ||
                    GetWindowText(item.Material,title,64)==0 || title.ToString()!="ClearBar.Material")
                {
                    return null;
                }
                if(v[7]!=0)
                {
                    item.Clip=new Segments.Layout{Width=v[5],Height=v[6],Start=v[7],End=v[8],
                        SecondStart=v[9],SecondEnd=v[10],Square=v[11]!=0};
                }
                pid=owner;
                return item;
            }

            /// <summary>检查 pid 仍拥有本屏可见的材质，矩形仍在系统任务栏范围内。只读，变化时返回 false。</summary>
            internal bool Current(int pid)
            {
                int current;
                Box box;
                return GetWindowThreadProcessId(Material,out current)!=0 && current==pid &&
                    IsWindowVisible(Material) && GetWindowRect(Material,out box) &&
                    box.L==Bounds.Left && box.T==Bounds.Top && box.R==Bounds.Right && box.B==Bounds.Bottom &&
                    GetWindowRect(Bar,out box) && (Bounds.Height>Bounds.Width?
                        box.T<=Bounds.Top && box.B>=Bounds.Bottom && box.L==Bounds.Left && box.R==Bounds.Right:
                        box.L<=Bounds.Left && box.R>=Bounds.Right && box.T==Bounds.Top && box.B==Bounds.Bottom);
            }
        }

        /// <summary>检查任务栏矩形 r 的尺寸及右下角都可用整数表示，拒绝溢出的坐标。</summary>
        static bool Valid(Rectangle r)
        {
            return new BarAxes(r.Width,r.Height).Valid(65536) &&
                r.X<=int.MaxValue-r.Width && r.Y<=int.MaxValue-r.Height;
        }

        /// <summary>仅允许横向相接的窄条 a、b 共用合成源。限制跨度和空白开销，无法节省资源的布局返回 false。</summary>
        internal static bool CanShare(Rectangle a,Rectangle b)
        {
            if(!Valid(a) || !Valid(b) || a.Height>a.Width || b.Height>b.Width || (a.Right!=b.Left && b.Right!=a.Left)){return false;}
            long w=a.Width+b.Width,h=(long)Math.Max(a.Bottom,b.Bottom)-Math.Min(a.Top,b.Top);
            return w<=8192 && h<=384 && w*h<=2097152 && w*h<=6L*(a.Width*a.Height+b.Width*b.Height);
        }

        // 下列登记表只由主界面线程读写。等这次布局的各个屏幕都登记完，再启动对应的小组。
        static readonly List<EdgeWorker> active=new List<EdgeWorker>();
        Target target;
        EdgeWorker peer;
        bool single,failed;
        Process process;
        Task<string> ready;
        Stopwatch clock;
        internal bool Ready {get{return ready!=null && ready.Status==TaskStatus.RanToCompletion && ready.Result=="ready";}}

        internal bool Matches(IntPtr bar,IntPtr foreground,int left,int top,int w,int h)
        {
            return target!=null && target.Bar==bar && target.Front==foreground && target.Bounds==new Rectangle(left,top,w,h);
        }

        internal bool Place(IntPtr bar,IntPtr foreground,IntPtr material,int left,int top,int w,int h,Segments.Layout clip)
        {
            if(target==null)
            {
                target=new Target{Bar=bar,Front=foreground,Material=material,Bounds=new Rectangle(left,top,w,h),Clip=clip};
                active.Add(this);
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background,new Action(Start));
                return true;
            }
            if(failed){return false;}
            if(process==null){return true;}
            if(TaskbarGuard.WaitForSingleObject(process.SafeHandle,0)==258 &&
                (Ready || (!ready.IsCompleted && clock.ElapsedMilliseconds<3000))){return true;}
            if(peer==null){return false;}
            // 共用失败不牵连另一屏。保持独立，直至本屏材质或位置重新创建。
            single=peer.single=true;
            Disconnect();
            Start();
            return !failed;
        }

        /// <summary>在调度器空闲时启动本次固定布局。选择至多一个兼容邻屏，启动失败回到各屏独立验证。</summary>
        void Start()
        {
            if(target==null || process!=null || failed){return;}
            EdgeWorker other=single?null:active.Find(p=>p!=this && p.peer==null && !p.failed && !p.single &&
                p.target.Bar!=target.Bar && CanShare(target.Bounds,p.target.Bounds));
            if(other!=null)
            {
                other.Disconnect();
                other.peer=this;
                peer=other;
            }
            try
            {
                var message=target.Encode();
                if(other!=null){message+=";"+other.target.Encode();}
                clock=Stopwatch.StartNew();
                process=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--glass-edge"){
                    UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true});
                if(process==null){throw new InvalidOperationException();}
                ready=process.StandardOutput.ReadLineAsync();
                process.StandardInput.WriteLine(message);
                process.StandardInput.Flush();
                if(other!=null)
                {
                    other.clock=clock;
                    other.process=process;
                    other.ready=ready;
                }
            }
            catch(Exception error)
            {
                TaskbarGuard.Log("glass start",error);
                if(other==null){failed=true;}
                else{single=other.single=true;}
                Disconnect();
                if(!failed){Start();}
            }
        }

        /// <summary>关闭当前管道并解除组内关联。仍在使用的邻屏在本次调度结束后重新选择独立或共用源。</summary>
        void Disconnect()
        {
            if(peer!=null)
            {
                var other=peer;
                peer=other.peer=null;
                other.process=null;
                other.ready=null;
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background,new Action(other.Start));
            }
            if(process==null){return;}
            try{process.StandardInput.Close();}
            catch(IOException){}
            finally{process.Dispose();process=null;ready=null;}
        }

        public void Dispose()
        {
            active.Remove(this);
            target=null;
            Disconnect();
        }

        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out int id);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd,StringBuilder value,int count);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out Box box);
        [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
        [StructLayout(LayoutKind.Sequential)]struct Box{internal int L,T,R,B;}

        // 只接受匿名父管道中的一行，并核对实际材质窗的进程、标题和物理边界。
        // 不读取本地配置，不控制系统窗口，不启动保护或崩溃重启。
        internal static void Run()
        {
            try
            {
                if(!Console.IsInputRedirected || !Console.IsOutputRedirected)return;
                if(SetThreadDpiAwarenessContext(new IntPtr(-4))==IntPtr.Zero)return;
                string line=Console.ReadLine();
                if(line==null || line.Length>401){return;}
                string[] items=line.Split(';');
                if(items.Length>2){return;}
                int pid=0;
                var firstBar=Target.Read(items[0],ref pid);
                if(firstBar==null){return;}
                Target secondBar=null;
                if(items.Length==2)
                {
                    secondBar=Target.Read(items[1],ref pid);
                    if(secondBar==null || firstBar.Bar==secondBar.Bar || firstBar.Material==secondBar.Material ||
                        !CanShare(firstBar.Bounds,secondBar.Bounds)){return;}
                }
                using(var parent=Process.GetProcessById(pid))
                using(var edge=new Refraction())
                using(var timer=new Timer{Interval=15})
                using(var ui=new WindowsFormsSynchronizationContext())
                {
                    if(!string.Equals(parent.MainModule.FileName,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase))return;
                    // 2026/12/29 11:05:50  Xy9peng  复用已核对的澄栏父进程句柄，每帧仍要核对管道和两屏窗口归属。
                    var owner=parent.SafeHandle;
                    var done=Task.Run(()=>Console.ReadLine());
                    Func<bool> current=()=>!done.IsCompleted && TaskbarGuard.WaitForSingleObject(owner,0)==258 &&
                        firstBar.Current(pid) &&
                        (secondBar==null || secondBar.Current(pid));
                    if(!current() || !edge.Prepare(firstBar,secondBar) || !current()){return;}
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
                            if(!current() || !edge.Place(firstBar.Material)){Application.ExitThread();return;}
                            if(first)
                            {
                                // 首次进入消息循环后才解除整层隐藏，旧请求不能抢在新模式前显示。
                                if(!edge.Reveal(current)){Application.ExitThread();return;}
                                first=false;
                                // 2026/12/29 09:22:30  Xy9peng  固定窗口内的视频只换像素，没有移动事件。
                                // 定期刷新本屏窄带，消除旧版最长半秒的边沿滞后。
                                timer.Interval=32;
                                Console.WriteLine("ready");
                                Console.Out.Flush();
                            }
                            else if(!edge.Refresh(false))
                            {
                                Application.ExitThread();
                            }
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
