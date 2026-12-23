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
        bool armed;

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

        /// <summary>按已记录的桌面、进程、窗口及精确属性恢复。expected 为监护的澄栏进程号，0 表示启动时回收。成功删除记录并返回真。</summary>
        internal static bool Recover(int expected)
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
                    File.Delete(Journal);
                }
                return complete;
            }
            catch(FileNotFoundException){return true;}
            catch(DirectoryNotFoundException){return true;}
            catch(IOException){return false;}
            catch(UnauthorizedAccessException){return false;}
        }

        /// <summary>同一 EXE 的退出保护入口。parentId 须为同路径同会话实例。只等待父实例关闭管道，不绘制或读取屏幕，无返回值。</summary>
        internal static void Watch(int parentId)
        {
            try
            {
                using(var parent=Process.GetProcessById(parentId))
                {
                    if(parent.SessionId!=Process.GetCurrentProcess().SessionId ||
                        !string.Equals(parent.MainModule.FileName,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase))
                    {
                        return;
                    }
                    Console.WriteLine("ClearBar.Ready");
                    Console.Out.Flush();
                    if(Console.ReadLine()!="restored" && parent.WaitForExit(4000))
                    {
                        Recover(parentId);
                    }
                }
            }
            catch(ArgumentException){return;}
            catch(InvalidOperationException){return;}
            catch(System.ComponentModel.Win32Exception){return;}
            catch(IOException){return;}
        }

        /// <summary>先登记所有 layouts 对应的系统原始窗口，再启动本程序的退出保护。只在其就绪后启用前景合成。返回是否全部就绪。</summary>
        internal bool Start(Dictionary<IntPtr,Segments.Layout> layouts)
        {
            if(armed || layouts.Count==0 || !Recover(0))
            {
                return false;
            }
            int process=Process.GetCurrentProcess().Id;
            var records=new List<string>{process.ToString()};
            foreach(var pair in layouts)
            {
                var item=pair.Value;
                if(!Available(pair.Key) || !Available(item.Content) || probe.Content(pair.Key)!=item.Content ||
                    probe.Owner(pair.Key)!=item.Owner || probe.Owner(item.Content)!=item.Owner)
                {
                    return false;
                }
                records.Add(string.Join(" ",pair.Key.ToInt64(),item.Content.ToInt64(),item.Owner));
            }
            Engine.WriteSettings(Journal,records.ToArray());
            armed=true;
            // 匿名标准管道不监听网络端口，正常退出后保护进程随之结束。
            monitor=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--restore-on-exit "+process)
            {
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true
            });
            var ready=monitor.StandardOutput.ReadLineAsync();
            if(!ready.Wait(3500) || ready.Result!="ClearBar.Ready" || !Alive)
            {
                return false;
            }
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

        internal bool Alive { get { return monitor!=null && !monitor.HasExited; } }

        /// <summary>按记录还原，成功后关闭本次退出保护。无参数，失败保留记录与保护进程供重试。</summary>
        internal bool Stop()
        {
            if(!armed)
            {
                return true;
            }
            if(!Recover(Process.GetCurrentProcess().Id))
            {
                return false;
            }
            armed=false;
            if(monitor!=null)
            {
                try
                {
                    if(!monitor.HasExited)
                    {
                        monitor.StandardInput.WriteLine("restored");
                        monitor.StandardInput.Close();
                        monitor.WaitForExit(800);
                    }
                }
                catch(IOException){ }
                catch(InvalidOperationException){ }
                finally
                {
                    monitor.Dispose();
                    monitor=null;
                }
            }
            return true;
        }
    }
}
