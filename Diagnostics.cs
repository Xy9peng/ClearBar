// 2026/12/24 14:09:53  Xy9peng  仅在本机记录有界的渲染事件，用户提交反馈时附上所见快照。
using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace ClearBar
{
    internal static class Diagnostics
    {
        internal const int MaxReport=960;
        const int MaxFile=32768;
        static readonly string Folder=Path.GetDirectoryName(Engine.Regions);
        static readonly string FileName=Path.Combine(Folder,"diagnostics.log");
        static readonly object Gate=new object();
        static int lastMode=-1,lastState=-1,lastError,lastPreference=-1;
        static long cleanup,lastFaultTime;
        static string lastFault;

        /// <summary>查询窗口线程的 DPI 上下文。context 为物理像素模式或先前上下文，返回旧值。</summary>
        [DllImport("user32.dll")]
        static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
        /// <summary>根据 point 的物理坐标和 flags 取得显示器，失败返回空句柄。</summary>
        [DllImport("user32.dll")]
        static extern IntPtr MonitorFromPoint(System.Drawing.Point point,uint flags);
        /// <summary>读取 monitor 对应 type 的 DPI 到 x、y，返回系统结果码。</summary>
        [DllImport("shcore.dll")]
        static extern int GetDpiForMonitor(IntPtr monitor,int type,out uint x,out uint y);

        /// <summary>读取 path 中仍在 days 天内的定型事件，now 为当前 UTC 时间。丢弃其他文本，不修改文件。</summary>
        internal static string[] Recent(string path,int days,DateTime now)
        {
            var data=new System.Collections.Generic.List<string>();
            var file=new FileInfo(path);
            if(!file.Exists || file.Length>MaxFile || (file.Attributes&FileAttributes.ReparsePoint)!=0)
            {
                return data.ToArray();
            }
            foreach(string line in File.ReadAllLines(path))
            {
                // 只接受时间、已知状态和固定宽度错误码，拒绝文件路径、自由文本和旧日志。
                if(line.Length>48 || !System.Text.RegularExpressions.Regex.IsMatch(line,
                    @"\A[0-9]{14} (?:[0-5] [0-6] 0x[A-F0-9]{8} [01][0-2]|! (?:login|readTask|register|verifyTask|media|update|notice|feedback|crash|exit|app|taskbar) 0x[A-F0-9]{8}|@ (?:Verify|Open|Init|Bridge|Connect|Retry|Wait|Partial|Send|Ready|Late) [0-9]{1,5} [0-9]{1,2}/[0-9]{1,2} 0x[A-F0-9]{8})\z")){continue;}
                DateTime time;
                if(DateTime.TryParseExact(line.Substring(0,14),"yyyyMMddHHmmss",CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out time) &&
                    time<=now && time>now.AddDays(-days)){data.Add(line);}
            }
            return data.ToArray();
        }

        /// <summary>按本地时间 cutoff 清理旧版恢复日志 path。保留新记录，不将该文件用于反馈。无返回值。</summary>
        internal static void TrimRecovery(string path,DateTime cutoff)
        {
            var file=new FileInfo(path);
            if(!file.Exists || (file.Attributes&FileAttributes.ReparsePoint)!=0){return;}
            if(file.Length>132096 || file.LastWriteTime<cutoff)
            {
                file.Delete();
                return;
            }
            var lines=File.ReadAllLines(path);
            var keep=new System.Collections.Generic.List<string>();
            foreach(string entry in lines)
            {
                DateTime time;
                if(entry.Length>=23 && DateTime.TryParseExact(entry.Substring(0,23),"yyyy-MM-dd HH:mm:ss.fff",
                    CultureInfo.InvariantCulture,DateTimeStyles.None,out time) && time>=cutoff)
                {
                    keep.Add(entry);
                }
            }
            if(keep.Count!=lines.Length){Engine.WriteSettings(path,keep.ToArray());}
        }

        /// <summary>按 purge 清空历史或按保留期整理，仅处理两份诊断文件，不碰任务栏恢复记录。成功返回真。</summary>
        internal static bool Clean(bool purge)
        {
            lock(Gate)
            {
                try
                {
                    var now=DateTime.UtcNow;
                    var legacy=Path.Combine(Folder,"recovery.log");
                    if(purge || !Engine.Logging)
                    {
                        if(File.Exists(FileName)){File.Delete(FileName);}
                        if(File.Exists(legacy)){File.Delete(legacy);}
                        lastMode=-1;
                        lastFault=null;
                    }
                    else
                    {
                        if(File.Exists(FileName))
                        {
                            Engine.WriteSettings(FileName,Recent(FileName,Engine.KeepDays,now));
                        }
                        // 新的启动事件会刷新文件时间，按记录时间逐条淘汰以保证保留天数有效。
                        TrimRecovery(legacy,now.AddDays(-Engine.KeepDays).ToLocalTime());
                    }
                    cleanup=now.AddHours(1).Ticks;
                    return true;
                }
                catch(Exception){return false;}
            }
        }

        /// <summary>记录模式 mode、渲染状态 state 与数值错误码 error。稳定状态只做内存比较，清理沿用现有检查节拍。</summary>
        internal static void Record(int mode,int state,int error)
        {
            if(!Engine.Logging){return;}
            var now=DateTime.UtcNow;
            if(now.Ticks>=cleanup)
            {
                cleanup=now.AddHours(1).Ticks;
                Clean(false);
            }
            int preference=(Engine.NativePreferred?4:0)|Engine.LetterMode;
            if(lastMode==mode && lastState==state && lastError==error && lastPreference==preference){return;}
            lastPreference=preference;
            lastMode=mode;
            lastState=state;
            lastError=error;
            Append(now,string.Format(CultureInfo.InvariantCulture,"{0} {1} 0x{2:X8} {3}{4}",mode,state,error,
                Engine.NativePreferred?1:0,Engine.LetterMode));
        }

        // 只记录阶段变化，不保存窗口、设备标识、路径或任务栏内容。
        internal static void Native(NativeStage stage,int elapsed,int ready,int total,int code)
        {
            if(!Engine.Logging || !Enum.IsDefined(typeof(NativeStage),stage)) return;
            Append(DateTime.UtcNow,string.Format(CultureInfo.InvariantCulture,"@ {0} {1} {2}/{3} 0x{4:X8}",
                stage,Math.Min(99999,Math.Max(0,elapsed)),Math.Min(99,ready),Math.Min(99,total),code));
        }

        /// <summary>将本机事件 source 归为固定分类，仅写入数值 code。相同故障五分钟内去重，不发送异常消息。</summary>
        internal static void Fault(string source,int code)
        {
            if(!Engine.Logging){return;}
            string group;
            switch(source)
            {
                case "login change Normal": case "login change Quick": case "login change Off":
                case "setup login": case "login query": case "login rollback": case "setup quick unavailable": group="login"; break;
                case "readTask": case "register": case "verifyTask": group=source; break;
                case "media": group="media"; break;
                case "notification settings": case "release check": case "release read":
                case "update verification": case "update install": case "update restore":
                case "update relaunch": case "update cleanup": case "old version cleanup": group="update"; break;
                case "notice settings": case "notice read": group="notice"; break;
                case "feedback transport": group="feedback"; break;
                case "main failure": case "unhandled": group="crash"; break;
                case "unexpected exit": group="exit"; break;
                case "renderer settings": case "pointer update": case "taskbar": case "split material":
                case "frame update": case "recovery failed": group="taskbar"; break;
                default: group="app"; break;
            }
            Append(DateTime.UtcNow,"! "+group+" 0x"+code.ToString("X8",CultureInfo.InvariantCulture));
        }

        /// <summary>按 UTC 时间 now 追加固定格式的记录 item，锁内校验日志开关和文件上限。无返回值。</summary>
        static void Append(DateTime now,string item)
        {
            lock(Gate)
            {
                if(!Engine.Logging){return;}
                if(item[0]=='!')
                {
                    if(item==lastFault && now.Ticks-lastFaultTime<5*TimeSpan.TicksPerMinute){return;}
                    lastFault=item;
                    lastFaultTime=now.Ticks;
                }
                try
                {
                    Directory.CreateDirectory(Folder);
                    var file=new FileInfo(FileName);
                    if(file.Exists && (file.Attributes&FileAttributes.ReparsePoint)!=0){return;}
                    using(var writer=new StreamWriter(FileName,!file.Exists || file.Length<MaxFile-52))
                    {
                        writer.WriteLine(now.ToString("yyyyMMddHHmmss",CultureInfo.InvariantCulture)+" "+item);
                    }
                }
                catch(Exception){/* 诊断失败不能干扰任务栏。 */}
            }
        }

        /// <summary>构造 mode、route、error 的只读诊断预览。只获取系统版本与显示尺寸，不截屏或读取设备名。</summary>
        internal static string Snapshot(int mode,int route,int error)
        {
            var result=new StringBuilder();
            result.AppendFormat(CultureInfo.InvariantCulture,"Windows {0} | {1} | XAML={2} | path={3} | hr=0x{4:X8}\n",
                Environment.OSVersion.Version.Build,Engine.Modes[mode],Engine.NativePreferred?1:0,route,error);
            result.AppendFormat("letters={0} | base={1} | transparency={2}% | contrast={3}\n",
                Engine.LetterMode,Engine.Material(mode),Engine.BarTransparency,SystemInformation.HighContrast?1:0);
            IntPtr before=SetThreadDpiAwarenessContext(new IntPtr(-4));
            try
            {
                foreach(var screen in Screen.AllScreens)
                {
                    var box=screen.Bounds;
                    uint x,y;
                    if(GetDpiForMonitor(MonitorFromPoint(box.Location,2),0,out x,out y)!=0){x=0;}
                    result.AppendFormat("{0}x{1} @{2}%  ",box.Width,box.Height,(x*100+48)/96);
                    if(result.Length>=300){break;}
                }
            }
            catch(Exception){result.Append("DPI unavailable");}
            finally{if(before!=IntPtr.Zero){SetThreadDpiAwarenessContext(before);}}
            result.Append("\nmode 0=clear 1=acrylic 2=dark 3=split 4=motion 5=picture");
            result.Append("\npath 0=starting 1=XAML 2=composite 3=split 4=pending 5=error 6=legacy");
            if(Engine.Logging)
            {
                try
                {
                    string[] lines=Recent(FileName,Engine.KeepDays,DateTime.UtcNow);
                    result.Append("\nUTC / mode / path / HRESULT / XAML+ink   (! fault)\n@ XAML stage / ms / ready:total / HRESULT");
                    for(int i=lines.Length-1;i>=0 && result.Length+1+lines[i].Length<=MaxReport;i--)
                    {
                        result.Append('\n').Append(lines[i]);
                    }
                }
                catch(Exception){/* 无历史时仍提供当前快照。 */}
            }
            return result.ToString();
        }
    }
}
