// 2026/12/25 11:45:31  Xy9peng  记录公告备用请求、联查及下载重试阶段，不记录地址和正文。
// 2026/12/24 14:09:53  Xy9peng  仅在本机记录有界的渲染事件，用户提交反馈时附上所见快照。
using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace ClearBar
{
    internal enum Step { Release, Version, Latest, Notice, Bulletin, History, Revisions, Archive, ArchiveText,
        State, Display, Select, Package, Verify, Attach, Upload, Receipt, Busy, Rejected, Delivery,
        NewVersion, UpToDate, VersionAlert, NoticeAlert, VersionShown, NoticeShown, VersionRead, NoticeRead, NoticeBackup, FollowRelease, DownloadRetry,
        MirrorRelease, MirrorNotice, MirrorIndex, MirrorArchive, MirrorPackage, MirrorState }
    internal static class Diagnostics
    {
        internal const int GaussianFallback=9;
        const int MaxFile=32768;
        internal const int MaxDetail=36*1024;
        static readonly string Folder=Path.GetDirectoryName(Engine.Regions);
        static readonly string FileName=Path.Combine(Folder,"diagnostics.log");
        static readonly object Gate=new object();
        static readonly RuntimeTrace runtime=new RuntimeTrace();
        static int lastMode=-1,lastState=-1,lastError,lastPreference=-1;
        static long cleanup,lastFaultTime;
        static string lastFault,lastNotice,lastBulletin,lastMirror;
        static long lastNoticeTime,lastBulletinTime,lastMirrorTime;

        /// <summary>查询窗口线程的 DPI 上下文。context 为物理像素模式或先前上下文，返回旧值。</summary>
        [DllImport("user32.dll")]
        static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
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
                if(!ValidLine(line)){continue;}
                DateTime time;
                if(DateTime.TryParseExact(line.Substring(0,14),"yyyyMMddHHmmss",CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out time) &&
                    time<=now && time>now.AddDays(-days)){data.Add(line);}
            }
            return data.ToArray();
        }

        internal static string[] ReportEvents()
        {
            lock(Gate)return Engine.Logging?Recent(FileName,Engine.KeepDays,DateTime.UtcNow):new string[0];
        }

        internal static bool ValidLine(string line)
        {
            return line!=null && line.Length<=72 && (Allowed.IsMatch(line) ||
                (line.Length>17 && line[14]==' ' && line[15]=='~' && Timestamp.IsMatch(line) &&
                 RuntimeTrace.Valid(line.Substring(15))));
        }
        static readonly Regex Timestamp=new Regex(@"\A[0-9]{14} ");

        internal static void Milestone(RunState state)
        {
            if(Engine.Logging)Append(DateTime.UtcNow,"~ "+state);
        }

        internal static void Mark(DesktopEvent kind)
        {
            if(!Engine.Logging)return;
            lock(runtime)if(Engine.Logging)runtime.Mark(kind);
        }

        internal static void DesktopMessage(int msg,long reason,uint shell)
        {
            if(msg==0x031E)Mark(DesktopEvent.Composition);
            else if(msg==0x031A)Mark(DesktopEvent.Theme);
            else if(msg==0x007E)Mark(DesktopEvent.Display);
            else if(msg==0x0218)
            {
                if(reason==4)Mark(DesktopEvent.Suspend);
                if(reason==6 || reason==7 || reason==18)Mark(DesktopEvent.Resume);
            }
            else if(msg==0x02B1)
            {
                if(reason==7)Mark(DesktopEvent.Lock);
                if(reason==8)Mark(DesktopEvent.Unlock);
                if(reason==1 || reason==3)Mark(DesktopEvent.Connect);
                if(reason==2 || reason==4)Mark(DesktopEvent.Disconnect);
            }
            else if(shell!=0 && msg==shell)Mark(DesktopEvent.Shell);
        }

        internal static void Topology(int screens)
        {
            lock(runtime)runtime.Topology(Engine.Logging?screens:0);
        }

        internal static void ScreenState(int slot,DisplayTarget target,int mode,int route,int error)
        {
            if(!Engine.Logging)return;
            uint x=0,y;
            IntPtr previous=IntPtr.Zero;
            try
            {
                previous=SetThreadDpiAwarenessContext(new IntPtr(-4));
                if(target.Monitor!=IntPtr.Zero && GetDpiForMonitor(target.Monitor,0,out x,out y)!=0)x=0;
            }
            catch(Exception){x=0;}
            finally{if(previous!=IntPtr.Zero)SetThreadDpiAwarenessContext(previous);}
            lock(runtime)if(Engine.Logging)runtime.Screen(slot,target.Width,target.Height,(int)((x*100+48)/96),
                target.Primary,mode,route,error);
        }

        internal static void RenderState(int slot,int mode,int route,int error)
        {
            if(!Engine.Logging)return;
            lock(runtime)if(Engine.Logging)runtime.Render(slot,mode,route,error);
        }

        // 正常运行不落盘。未处理的托管异常在退出前一次性保存固定字段，原始恢复日志从不作为附件。
        internal static void CaptureCrash(Exception error)
        {
            if(!Engine.Logging || error==null)return;
            try
            {
                string[] lines;
                lock(runtime)lines=runtime.Capture(error).ToArray();
                lock(Gate)if(Engine.Logging)WriteEvents(FileName,DateTime.UtcNow,lines);
            }
            catch(Exception){/* 诊断不能阻止保护进程还原。 */}
        }

        static readonly Regex Allowed=new Regex(
            @"\A[0-9]{14} (?:(?:[0-7] [0-8]|[36] 9) 0x[A-F0-9]{8} [01][0-2]|"+
            @"! (?:login|readTask|register|verifyTask|media|update|notice|feedback|crash|exit|app|taskbar) 0x[A-F0-9]{8}|"+
            @"@ (?:Verify|Open|Init|Bridge|Connect|Retry|Wait|Partial|Send|Ready|Late|Compatible) [0-9]{1,5} [0-9]{1,2}/[0-9]{1,2} 0x[A-F0-9]{8}|"+
            @"# ("+string.Join("|",Enum.GetNames(typeof(Step)))+@") [0-9]{1,6} [0-5][0-9]{2} "+
            @"(?:OK|DNS|Timeout|TLS|Proxy|HTTP|Connect|Closed|Network|Format|IO|Denied|State|Cancel|Other) 0x[A-F0-9]{8})\z");

        internal static string Event(Step step,long elapsed,int http,Exception error)
        {
            string reason="OK";
            if(error!=null)
            {
                var web=error as WebException;
                if(web!=null)
                {
                    var response=web.Response as HttpWebResponse;
                    if(response!=null) http=(int)response.StatusCode;
                    switch(web.Status)
                    {
                        case WebExceptionStatus.NameResolutionFailure: reason="DNS";break;
                        case WebExceptionStatus.ProxyNameResolutionFailure: reason="Proxy";break;
                        case WebExceptionStatus.ConnectFailure: reason="Connect";break;
                        case WebExceptionStatus.ConnectionClosed: reason="Closed";break;
                        case WebExceptionStatus.RequestCanceled: reason="Cancel";break;
                        case WebExceptionStatus.Timeout: reason="Timeout";break;
                        case WebExceptionStatus.SecureChannelFailure: case WebExceptionStatus.TrustFailure: reason="TLS";break;
                        case WebExceptionStatus.ProtocolError: reason="HTTP";break;
                        default: reason="Network";break;
                    }
                }
                else if(error is InvalidDataException || error is FormatException || error is DecoderFallbackException ||
                    error is System.Runtime.Serialization.SerializationException) reason="Format";
                else if(error is TimeoutException) reason="Timeout";
                else if(error is OperationCanceledException) reason="Cancel";
                else if(error is UnauthorizedAccessException) reason="Denied";
                else if(error is IOException) reason="IO";
                else if(error is InvalidOperationException) reason="State";
                else reason="Other";
            }
            return string.Format(CultureInfo.InvariantCulture,"# {0} {1} {2:D3} {3} 0x{4:X8}",step,
                Math.Max(0,Math.Min(999999,elapsed)),Math.Max(0,Math.Min(599,http)),reason,error==null?0:error.HResult);
        }

        // 不记录异常文本、地址或用户内容。诊断自身失败不得改变业务结果。
        internal static void Trace(Step step,long elapsed,int http,Exception error=null)
        {
            if(!Engine.Logging) return;
            try{Append(DateTime.UtcNow,Event(step,elapsed,http,error));}catch(Exception){}
        }

        internal static T Measure<T>(Step step,Func<T> work,int success=0)
        {
            var watch=System.Diagnostics.Stopwatch.StartNew();
            try
            {
                T result=work();
                if(step!=Step.Archive && step!=Step.ArchiveText)
                    Trace(step,watch.ElapsedMilliseconds,step==Step.Notice && (object)result==null?304:success);
                return result;
            }
            catch(Exception error){Trace(step,watch.ElapsedMilliseconds,0,error);throw;}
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
            if(keep.Count==0) file.Delete();
            else if(keep.Count!=lines.Length){Engine.WriteSettings(path,keep.ToArray());}
        }

        // 只操作两个自有文件。测试传入独立目录，用户选择的附件、偏好和恢复状态永不参与清理。
        internal static void Retain(string directory,int days,bool purge,DateTime now)
        {
            string events=Path.Combine(directory,"diagnostics.log"),legacy=Path.Combine(directory,"recovery.log");
            if(purge)
            {
                foreach(string path in new[]{events,legacy})
                    if(File.Exists(path) && (File.GetAttributes(path)&FileAttributes.ReparsePoint)==0) File.Delete(path);
                return;
            }
            if(File.Exists(events) && (File.GetAttributes(events)&FileAttributes.ReparsePoint)==0)
            {
                var keep=Recent(events,days,now);
                if(keep.Length==0) File.Delete(events);
                else Engine.WriteSettings(events,keep);
            }
            TrimRecovery(legacy,now.AddDays(-days).ToLocalTime());
        }

        internal static bool Clean(bool purge)
        {
            lock(Gate)
            {
                var now=DateTime.UtcNow;
                try
                {
                    purge|=!Engine.Logging;
                    lock(runtime)
                    {
                        if(purge)runtime.Reset();
                        else runtime.Expire(Engine.KeepDays);
                    }
                    Retain(Folder,Engine.KeepDays,purge,now);
                    if(purge)
                    {
                        lastMode=-1;
                        lastFault=lastNotice=lastBulletin=lastMirror=null;
                    }
                    cleanup=now.AddHours(1).Ticks;
                    return true;
                }
                catch(Exception){cleanup=now.AddMinutes(5).Ticks;return false;}
            }
        }

        // 主进程启动、运行时和睡眠恢复后共用此节拍。稳定的任务栏也会执行清理。
        internal static bool Maintain()
        {
            if(DateTime.UtcNow.Ticks<System.Threading.Interlocked.Read(ref cleanup)) return false;
            Clean(false);
            return true;
        }

        internal static void Record(int mode,int state,int error)
        {
            if(!Engine.Logging){return;}
            var now=DateTime.UtcNow;
            int preference=(Engine.NativePreferred?4:0)|Engine.LetterMode;
            if(lastMode==mode && lastState==state && lastError==error && lastPreference==preference){return;}
            lastPreference=preference;
            lastMode=mode;
            lastState=state;
            lastError=error;
            Append(now,string.Format(CultureInfo.InvariantCulture,"{0} {1} 0x{2:X8} {3}{4}",mode,state,error,
                Engine.NativePreferred?1:0,Engine.LetterMode));
        }

        // 同屏仅在原因变化时记录枚举值。原始位图、句柄和窗口名称不进入日志。
        internal static void CaptureIssue(FrameIssue issue)
        {
            if(Engine.Logging && Enum.IsDefined(typeof(FrameIssue),issue))
                Append(DateTime.UtcNow,"~ Capture "+issue);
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
                case "notification settings": case "release check": case "release read": case "release page":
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
                // 公告按分钟轮询。相同状态每小时至多记一次，故障或恢复即时记录。
                if(item.StartsWith("# Notice ",StringComparison.Ordinal) &&
                    RepeatedPoll(item,now,ref lastNotice,ref lastNoticeTime)) return;
                if(item.StartsWith("# Bulletin ",StringComparison.Ordinal) &&
                    RepeatedPoll(item,now,ref lastBulletin,ref lastBulletinTime)) return;
                if(item.StartsWith("# MirrorNotice ",StringComparison.Ordinal) &&
                    RepeatedPoll(item,now,ref lastMirror,ref lastMirrorTime)) return;
                if(item[0]=='!')
                {
                    if(item==lastFault && now.Ticks-lastFaultTime<5*TimeSpan.TicksPerMinute){return;}
                    lastFault=item;
                    lastFaultTime=now.Ticks;
                }
                try
                {
                    WriteEvents(FileName,now,new[]{item});
                }
                catch(Exception){/* 诊断失败不能干扰任务栏。 */}
            }
        }

        // 轮换时保留最近半份日志，避免崩溃后追加的退出码挤掉现场。仅内部使用的 ASCII 定型记录。
        internal static void WriteEvents(string path,DateTime now,string[] items)
        {
            var file=new FileInfo(path);
            if(file.Exists && (file.Attributes&FileAttributes.ReparsePoint)!=0)return;
            string stamp=now.ToString("yyyyMMddHHmmss ",CultureInfo.InvariantCulture);
            var block=new StringBuilder();
            foreach(string item in items)
            {
                string line=stamp+item;
                if(ValidLine(line) && block.Length+line.Length+2<=MaxFile/2)block.AppendLine(line);
            }
            if(block.Length==0)return;
            Directory.CreateDirectory(file.DirectoryName);
            if(file.Exists && file.Length+block.Length>MaxFile)
            {
                var tail=Recent(path,Engine.KeepDays,now);
                int first=tail.Length,bytes=0;
                while(first>0 && (bytes+=tail[first-1].Length+2)<=MaxFile/2)first--;
                if(first<tail.Length)block.Insert(0,string.Join(Environment.NewLine,tail,first,tail.Length-first)+Environment.NewLine);
                File.WriteAllText(path,block.ToString());
            }
            else File.AppendAllText(path,block.ToString());
        }

        static bool RepeatedPoll(string item,DateTime now,ref string previous,ref long time)
        {
            string status=item.Substring(item.IndexOf(' ',item.IndexOf(' ',2)+1)+1);
            if(status==previous && now.Ticks>=time && now.Ticks-time<TimeSpan.TicksPerHour) return true;
            previous=status;
            time=now.Ticks;
            return false;
        }

        // 两种反馈共用同一份可预览日志。正文不再携带第二份诊断。
        internal static string LogText(string header,string[] lines)
        {
            var result=new StringBuilder(header);
            result.Append("\nmode 0=clear 1=acrylic 2=dark 3=split 4=motion 5=picture 6=liquid 7=gaussian");
            result.Append("\npath 0=starting 1=XAML 2=composite 3=split 4=pending 5=error 6=legacy 7=paused 8=stopped 9=gaussian-fallback");
            result.Append("\nUTC / mode / path / HRESULT / XAML+ink   (! fault)\n@ XAML stage / ms / ready:total / HRESULT");
            result.Append("\n# stage / ms / HTTP (000=none) / result / HRESULT");
            result.Append("\n~ Ago = seconds before snapshot | screen = slot primary/secondary pixels@scale% mode/path HRESULT");
            // 事件经白名单验证后均为 ASCII。保留最近的完整行，不截断多字节文本。
            int first=lines.Length,bytes=Encoding.UTF8.GetByteCount(result.ToString());
            while(first>0 && (bytes+=lines[first-1].Length+1)<=MaxDetail)first--;
            for(int i=first;i<lines.Length;i++)result.Append('\n').Append(lines[i]);
            return result.ToString();
        }

        internal static string Snapshot(int mode,int route,int error,string path=null)
        {
            if(!Engine.Logging)return "";
            try
            {
                string[] lines;
                lock(Gate)lines=Recent(path??FileName,Engine.KeepDays,DateTime.UtcNow);
                var result=new StringBuilder();
                result.AppendFormat(CultureInfo.InvariantCulture,"Windows {0} | {1} | XAML={2} | path={3} | hr=0x{4:X8}\n",
                    Environment.OSVersion.Version.Build,Engine.Modes[mode],Engine.NativePreferred?1:0,route,error);
                result.AppendFormat(CultureInfo.InvariantCulture,"letters={0} | base={1} | transparency={2}% | contrast={3}",
                    Engine.LetterMode,Engine.Material(mode),Engine.BarTransparency,SystemInformation.HighContrast?1:0);
                if(path==null)
                {
                    lock(runtime)
                    {
                        if(!Engine.Logging)return "";
                        foreach(string line in runtime.Capture(null))result.Append('\n').Append(line);
                    }
                }
                return Engine.Logging?LogText(result.ToString(),lines):"";
            }
            catch(Exception){return "";}
        }
    }
}
