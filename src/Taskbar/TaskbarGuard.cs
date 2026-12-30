// 2026/12/28 12:52:10  Xy9peng  合并多屏保护记录，退出一屏合成时保留其他屏幕和崩溃恢复能力。
// 2026/12/24 14:09:53  Xy9peng  遵守日志开关，恢复任务栏所需的撤销记录保持独立。
// 2026/12/24 09:21:44  Xy9peng  先取走保护进程句柄，再通知和等待，避免重入时释放同一实例。
// 2026/12/23 16:27:55  Xy9peng  恢复外观后再核对用户的自动重启偏好。
// 2026/12/23 16:19:17  Xy9peng  记录退出原因，核对恢复结果并限制崩溃重启频率。
// 2026/12/23 14:06:56  Xy9peng  四种外观复用同一退出保护，分段中断也按控制进程编号核对恢复。
// 2026/12/23 12:48:34  Xy9peng  独立记录任务栏显示状态，正常退出、进程中断或下次启动时精确撤销。
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ClearBar
{
    internal sealed class TaskbarGuard
    {
        const int Layered=0x80000;
        const int ExStyle=-20;
        static readonly string Journal=Path.Combine(Path.GetDirectoryName(Engine.Regions),"foreground.txt");
        readonly Probe probe=new Probe();
        Process monitor;
        readonly Dictionary<IntPtr,string> registered=new Dictionary<IntPtr,string>();

        // 2026/12/29 11:05:50  Xy9peng  保护进程和两个折射助手共用零等待的存活检查。
        /// <summary>查询澄栏进程的安全句柄 handle，milliseconds 为等待上限。零等待时返回 258 表示仍在运行。</summary>
        [DllImport("kernel32.dll")]
        internal static extern uint WaitForSingleObject(Microsoft.Win32.SafeHandles.SafeProcessHandle handle,uint milliseconds);

        [DllImport("user32.dll")]
        static extern int GetWindowLong(IntPtr window,int index);
        [DllImport("user32.dll")]
        static extern int SetWindowLong(IntPtr window,int index,int value);
        [DllImport("user32.dll")]
        static extern bool GetLayeredWindowAttributes(IntPtr window,out uint color,out byte alpha,out uint flags);
        [DllImport("user32.dll")]
        static extern bool SetLayeredWindowAttributes(IntPtr window,uint color,byte alpha,uint flags);

        /// <summary>检查 window 的显示属性是否未被其他程序接管，返回能否首次启用，无副作用。</summary>
        internal static bool Available(IntPtr window)
        {
            return window!=IntPtr.Zero && (GetWindowLong(window,ExStyle)&Layered)==0;
        }

        /// <summary>回读 window，返回其是否仍精确匹配本程序设置。无副作用。</summary>
        internal static bool Matches(IntPtr window)
        {
            uint key,flags;
            byte alpha;
            return !Available(window) && GetLayeredWindowAttributes(window,out key,out alpha,out flags) &&
                key==0 && flags==2 && alpha==1;
        }

        /// <summary>对已经登记的 window 启用分层合成。每层保留最小非零输入值，返回是否通过回读，失败撤销本次修改。</summary>
        static bool Enable(IntPtr window)
        {
            int style=GetWindowLong(window,ExStyle);
            if((style&Layered)!=0 || SetWindowLong(window,ExStyle,style|Layered)!=style)
            {
                return false;
            }
            if(SetLayeredWindowAttributes(window,0,1,2) && Matches(window))
            {
                return true;
            }
            if(GetWindowLong(window,ExStyle)==(style|Layered))
            {
                SetWindowLong(window,ExStyle,style);
            }
            return false;
        }

        /// <summary>仅去掉本程序在 window 新增的分层标记，保留系统同时改变的其他样式，返回是否已撤销或不再归本程序控制。</summary>
        static bool RestoreFlag(IntPtr window)
        {
            if(!Matches(window))
            {
                return true;
            }
            SetWindowLong(window,ExStyle,GetWindowLong(window,ExStyle)&~Layered);
            return Available(window);
        }

        /// <summary>按已记录的桌面、进程、窗口及精确属性恢复。expected 为监护的澄栏进程号，0 表示启动时回收。按 scope 保留未参与的窗口，成功时返回真。</summary>
        internal static bool Recover(int expected,IntPtr scope=default(IntPtr))
        {
            try
            {
                string[] entries=File.ReadAllLines(Journal);
                int session;
                if(entries.Length==0 || !int.TryParse(entries[0],out session) || (expected!=0 && session!=expected))
                {
                    return false;
                }
                var windows=new Probe();
                var bars=windows.Read();
                bool complete=true;
                var remaining=new List<string>{entries[0]};
                for(int i=1;i<entries.Length;i++)
                {
                    string[] parts=entries[i].Split(' ');
                    long barId,childId;
                    uint owner;
                    if(parts.Length!=3 || !long.TryParse(parts[0],out barId) || !long.TryParse(parts[1],out childId) ||
                        !uint.TryParse(parts[2],out owner) || barId<=0 || childId<=0 || barId==childId || owner==0)
                    {
                        return false;
                    }
                    var bar=new IntPtr(barId);
                    var child=new IntPtr(childId);
                    if(scope!=IntPtr.Zero && bar!=scope)
                    {
                        remaining.Add(entries[i]);
                        continue;
                    }
                    if(windows.Owner(bar)!=owner)
                    {
                        continue;
                    }
                    if(!bars.Contains(bar))
                    {
                        complete=false;
                        continue;
                    }
                    // 恢复父窗口后再撤销仍属于它的内容层。被系统重新创建的窗口不写入。
                    complete&=RestoreFlag(bar);
                    if(windows.Content(bar)==child && windows.Owner(child)==owner)
                    {
                        complete&=RestoreFlag(child);
                    }
                }
                if(complete)
                {
                    if(remaining.Count==1){File.Delete(Journal);}
                    else{Engine.WriteSettings(Journal,remaining.ToArray());}
                }
                return complete;
            }
            catch(FileNotFoundException){return true;}
            catch(DirectoryNotFoundException){return true;}
            catch(IOException){return false;}
            catch(UnauthorizedAccessException){return false;}
        }

        internal const string SignalName=@"Local\ClearBar.Show.15C09FD6";
        internal const int CrashExit=0x4342;
        internal bool Restarted=false;

        /// <summary>读取 index 对应的系统指标。SM_SHUTTINGDOWN 为 0x2000，非零表示会话即将结束。无副作用。</summary>
        [DllImport("user32.dll")]
        static extern int GetSystemMetrics(int index);

        /// <summary>把 eventName 和可选异常 error 的类型、调用位置写到本机限长日志。不记录任务栏内容，写入失败不影响恢复，无返回值。</summary>
        internal static void Log(string eventName,Exception error=null)
        {
            try
            {
                if(!Engine.Logging){return;}
                var folder=Path.GetDirectoryName(Journal);
                Directory.CreateDirectory(folder);
                var file=new FileInfo(Path.Combine(folder,"recovery.log"));
                if(file.Exists && (file.Attributes&FileAttributes.ReparsePoint)!=0){return;}
                if(error!=null)
                {
                    // 不记录可能夹带用户数据的异常消息或文件路径。
                    if(eventName=="main failure" || eventName=="unhandled")Diagnostics.CaptureCrash(error);
                    Diagnostics.Fault(eventName,error.HResult);
                    var frames=new StackTrace(error,false);
                    eventName+=" "+error.GetType().FullName+" 0x"+error.HResult.ToString("X8");
                    for(int i=0;i<Math.Min(6,frames.FrameCount);i++)
                    {
                        var method=frames.GetFrame(i).GetMethod();
                        if(method!=null)
                        {
                            eventName+=" "+method.DeclaringType+"."+method.Name;
                        }
                    }
                }
                using(var self=Process.GetCurrentProcess())
                using(var writer=new StreamWriter(file.FullName,!file.Exists || file.Length<131072))
                {
                    writer.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                        "{0:yyyy-MM-dd HH:mm:ss.fff} [{1}] {2}",DateTime.Now,self.Id,eventName));
                }
            }
            catch(Exception) { /* 故障记录不能中断退出或再次触发异常。 */ }
        }

        /// <summary>按退出码 code、是否已重启 restarted、运行时长 uptime 和关机状态 ending 判断是否允许重启。无副作用。</summary>
        internal static bool ShouldRestart(int code,bool restarted,TimeSpan uptime,bool ending)
        {
            if(ending || (restarted && uptime<TimeSpan.FromMinutes(5)))
            {
                return false;
            }
            // 仅接受主循环报告的故障或明确的 CLR、访问冲突、栈溢出、快速失败和堆损坏码。
            // 手动终止或未知退出码只撤销外观，不推测用户意图。
            return code==CrashExit || code==unchecked((int)0xE0434352) || code==unchecked((int)0xC0000005) ||
                code==unchecked((int)0xC00000FD) || code==unchecked((int)0xC0000409) || code==unchecked((int)0xC0000374) ||
                code==unchecked((int)0xC000041D);
        }

        // 仅补充受控异常的阶段及数值码，不传异常消息、调用栈或路径。
        internal void NotifyFault(bool started,int error)
        {
            try
            {
                monitor.StandardInput.WriteLine((started?"run ":"start ")+error.ToString("X8"));
                monitor.StandardInput.Flush();
            }
            catch(IOException){}
            catch(InvalidOperationException){}
        }

        internal static bool Reportable(int code,bool closing,bool restarted,TimeSpan uptime,bool ending)
        {
            return !closing && ShouldRestart(code,restarted,uptime,ending);
        }

        /// <summary>监护同路径同会话的 parentId，restarted 表示其是否由恢复进程启动。先还原任务栏，再按崩溃类型决定是否重启至托盘，无返回值。</summary>
        internal static void Watch(int parentId,bool restarted)
        {
            FailureStage? report=null;
            int reportCode=0;
            bool attempting=false;
            try
            {
                using(var parent=Process.GetProcessById(parentId))
                {
                    if(parent.SessionId!=Process.GetCurrentProcess().SessionId ||
                        !string.Equals(parent.MainModule.FileName,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase))
                    {
                        return;
                    }
                    // 就绪前持有进程句柄，父进程消失后仍能读取同一实例的退出码。
                    if(parent.Handle==IntPtr.Zero)
                    {
                        return;
                    }
                    var started=parent.StartTime.ToUniversalTime();
                    Console.WriteLine("ClearBar.Ready");
                    Console.Out.Flush();
                    var message=Console.ReadLine();
                    bool closing=message=="closing";
                    if(closing)
                    {
                        message=Console.ReadLine();
                    }
                    if(message=="restored" || !parent.WaitForExit(4000))
                    {
                        return;
                    }
                    int failed;
                    bool restored;
                    try
                    {
                        new Segments(expectedController:parentId).Update(null,out failed);
                    }
                    finally
                    {
                        // 分段和整条可能同时有记录，两者都必须成功还原才能重启。
                        restored=Recover(parentId);
                    }
                    var code=parent.ExitCode;
                    var uptime=DateTime.UtcNow-started;
                    bool recovered=restored && failed==0;
                    bool ending=GetSystemMetrics(0x2000)!=0;
                    try{Engine.ReadStyle();}
                    catch(Exception){Engine.Logging=false;Engine.RestartOnCrash=false;}
                    // 2026/12/29 12:17:18  Xy9peng  无关闭通知时零退出码也可能伴随托盘失联。只记固定分类与数值，不据此推测原因或重启。
                    if(!closing && (code!=0 || !ending))
                    {
                        Diagnostics.Fault("unexpected exit",code);
                    }
                    if(Reportable(code,closing,restarted,uptime,ending))
                    {
                        int error=code;
                        bool early=uptime<TimeSpan.FromSeconds(12);
                        int parsed;
                        if(code==CrashExit && message!=null && (message.StartsWith("start ",StringComparison.Ordinal) ||
                            message.StartsWith("run ",StringComparison.Ordinal)) && int.TryParse(message.Substring(message.IndexOf(' ')+1),
                            System.Globalization.NumberStyles.AllowHexSpecifier,System.Globalization.CultureInfo.InvariantCulture,out parsed))
                        {
                            early=message[0]=='s';
                            error=parsed;
                        }
                        report=early?FailureStage.Startup:FailureStage.Runtime;
                        reportCode=error;
                        Diagnostics.Milestone(recovered?RunState.Restored:RunState.RestoreFailed);
                    }
                    Log("parent="+parentId+" exit=0x"+code.ToString("X8")+" restored="+recovered+
                        " uptime="+(long)uptime.TotalSeconds+" closing="+closing+" sessionEnding="+ending);
                    if(!recovered || closing || !ShouldRestart(code,restarted,uptime,GetSystemMetrics(0x2000)!=0))
                    {
                        if(report.HasValue)Diagnostics.Milestone(RunState.RestartSkipped);
                        Log("restart skipped");
                        return;
                    }

                    // 主进程可能在保护启动后调整开关。还原完成后才读取最终偏好，关闭时仅停止重启。
                    if(!Engine.RestartOnCrash)
                    {
                        Diagnostics.Milestone(RunState.RestartOff);
                        Log("restart disabled");
                        return;
                    }

                    // 留出系统恢复和用户手动启动的时间。已有实例或会话结束时不重复拉起。
                    System.Threading.Thread.Sleep(1200);
                    System.Threading.EventWaitHandle existing;
                    if(System.Threading.EventWaitHandle.TryOpenExisting(SignalName,out existing))
                    {
                        existing.Dispose();
                        Diagnostics.Milestone(RunState.RestartSkipped);
                        Log("restart skipped: instance active");
                        return;
                    }
                    if(GetSystemMetrics(0x2000)==0)
                    {
                        attempting=true;
                        Diagnostics.Milestone(RunState.Restarting);
                        using(var next=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--recover"){UseShellExecute=false}))
                        {
                            Diagnostics.Milestone(RunState.Launched);
                            attempting=false;
                            Log("restart pid="+next.Id);
                        }
                    }
                    else Diagnostics.Milestone(RunState.RestartSkipped);
                }
            }
            catch(Exception error)
            {
                if(attempting)Diagnostics.Milestone(RunState.RestartFailed);
                Log("recovery failed",error);
            }
            finally
            {
                if(report.HasValue)FailureReport.Launch(report.Value,reportCode);
            }
        }

        /// <summary>通知当前保护进程用户或系统要求退出。无参数、无返回值，若后续清理失败仍允许恢复外观。</summary>
        internal void BeginExit()
        {
            try
            {
                if(Alive)
                {
                    monitor.StandardInput.WriteLine("closing");
                    monitor.StandardInput.Flush();
                }
            }
            catch(IOException error) { Log("exit notification",error); }
            catch(InvalidOperationException error) { Log("exit notification",error); }
        }

        // WAIT_TIMEOUT 表示子进程仍在运行，不为每个显示器反复复制句柄。
        internal bool Alive { get { return monitor!=null && WaitForSingleObject(monitor.SafeHandle,0)==258; } }

        /// <summary>首次接管或保护丢失时才启动同路径子进程，等待就绪消息。切换模式不重启。无参数，成功返回真。</summary>
        internal bool EnsureMonitor()
        {
            if(Alive)
            {
                return true;
            }
            CloseMonitor();
            int process=Process.GetCurrentProcess().Id;
            // 匿名标准管道不监听网络端口，正常退出后保护进程随之结束。
            monitor=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--restore-on-exit "+process+(Restarted?" --recover":""))
            {
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true
            });
            var ready=monitor.StandardOutput.ReadLineAsync();
            if(!ready.Wait(3500) || ready.Result!="ClearBar.Ready" || !Alive)
            {
                CloseMonitor();
                return false;
            }
            return true;
        }

        /// <summary>登记 layouts 的系统原始窗口，验证保护仍有效后启用前景合成，返回是否全部成功。</summary>
        internal bool Start(Dictionary<IntPtr,Segments.Layout> layouts)
        {
            if(layouts.Count==0 || !EnsureMonitor() || (registered.Count==0 && !Recover(0)))
            {
                return false;
            }
            int process=Process.GetCurrentProcess().Id;
            var entries=new Dictionary<IntPtr,string>(registered);
            foreach(var pair in layouts)
            {
                var item=pair.Value;
                if(entries.ContainsKey(pair.Key) || !Available(pair.Key) || !Available(item.Content) || probe.Content(pair.Key)!=item.Content ||
                    probe.Owner(pair.Key)!=item.Owner || probe.Owner(item.Content)!=item.Owner)
                {
                    return false;
                }
                entries.Add(pair.Key,string.Join(" ",pair.Key.ToInt64(),item.Content.ToInt64(),item.Owner));
            }
            var records=new List<string>{process.ToString()};
            records.AddRange(entries.Values);
            Engine.WriteSettings(Journal,records.ToArray());
            foreach(var pair in layouts){registered.Add(pair.Key,entries[pair.Key]);}
            foreach(var pair in layouts)
            {
                var item=pair.Value;
                if(probe.Content(pair.Key)!=item.Content || probe.Owner(pair.Key)!=item.Owner ||
                    probe.Owner(item.Content)!=item.Owner || !Enable(item.Content) || !Enable(pair.Key))
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>还原 scope 所属任务栏，零表示全部。返回是否成功，保留其他屏和失败项的保护记录。</summary>
        internal bool Stop(IntPtr scope=default(IntPtr))
        {
            if(registered.Count==0 || (scope!=IntPtr.Zero && !registered.ContainsKey(scope)))
            {
                return true;
            }
            if(!Recover(Process.GetCurrentProcess().Id,scope))
            {
                return false;
            }
            if(scope==IntPtr.Zero){registered.Clear();}else{registered.Remove(scope);}
            return true;
        }

        /// <summary>退出时通知保护进程本轮已经还原，并释放管道与进程句柄。无参数和返回值。</summary>
        internal void CloseMonitor()
        {
            // 等待期间若再次进入，嵌套调用看不到已交给外层处置的进程。
            using(var current=System.Threading.Interlocked.Exchange(ref monitor,null))
            {
                if(current==null) return;
                try
                {
                    if(WaitForSingleObject(current.SafeHandle,0)==258)
                    {
                        current.StandardInput.WriteLine("restored");
                        current.StandardInput.Close();
                        current.WaitForExit(800);
                    }
                }
                catch(IOException){ }
                catch(InvalidOperationException){ }
            }
        }
    }
}
