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
        MirrorRelease, MirrorNotice, MirrorIndex, MirrorArchive, MirrorPackage, MirrorState, RouteRelay, RouteScript }
    internal static class Diagnostics
    {
        internal const int GaussianFallback=9;
        const int MaxFile=32768;
        internal const int MaxDetail=36*1024;
        static readonly string Folder=Path.GetDirectoryName(Engine.Regions);
        static readonly string FileName=Path.Combine(Folder,"diagnostics.log");
        static readonly object Gate=new object();

        // 只在当前偏好目录内协调三个进程。固定标志和清理代数不含用户、运行标识或日志正文。
        static readonly string SyncPath=Path.Combine(Folder,"diagnostics.sync");
        static long generation=-1;
        const int Magic=0x43424C31;
        static FileStream Lease(bool purge=false,bool flush=false)
        {
            if(!Engine.Logging && !purge)return null;
            int start=Environment.TickCount;
            bool ui=!flush && !purge && System.Threading.Thread.CurrentThread.GetApartmentState()==System.Threading.ApartmentState.STA;
            for(;;)
            {
                FileStream handle=null;
                try
                {
                    Directory.CreateDirectory(Folder);
                    bool exists=File.Exists(SyncPath);
                    if(exists && (File.GetAttributes(SyncPath)&FileAttributes.ReparsePoint)!=0)return null;
                    handle=new FileStream(SyncPath,exists?FileMode.Open:FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None);
                    if((File.GetAttributes(SyncPath)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
                    int value=0;
                    if(exists)
                    {
                        var bytes=new byte[8];
                        if(handle.Length!=8 || handle.Read(bytes,0,8)!=8 || BitConverter.ToInt32(bytes,0)!=Magic)
                            throw new InvalidDataException();
                        value=BitConverter.ToInt32(bytes,4);
                    }
                    long prior=System.Threading.Interlocked.CompareExchange(ref generation,value,-1);
                    if(prior!=-1 && prior!=value){handle.Dispose();return null;}
                    if(!exists || purge)
                    {
                        if(purge)value=value==int.MaxValue?0:value+1;
                        handle.Position=0;
                        handle.Write(BitConverter.GetBytes(Magic),0,4);
                        handle.Write(BitConverter.GetBytes(value),0,4);
                        handle.Flush();
                        System.Threading.Interlocked.Exchange(ref generation,value);
                    }
                    return handle;
                }
                catch(IOException error)
                {
                    if(handle!=null)handle.Dispose();
                    int code=error.HResult&65535;
                    if((code!=32 && code!=80 && code!=183) || unchecked((uint)(Environment.TickCount-start))>=(ui?2u:250u))return null;
                    if(ui || unchecked((uint)(Environment.TickCount-start))<2)System.Threading.Thread.Yield();else System.Threading.Thread.Sleep(1);
                }
                catch(Exception){if(handle!=null)handle.Dispose();return null;}
            }
        }
        internal static void BindLog()
        {
            if(!Engine.Logging || System.Threading.Interlocked.Read(ref generation)!=-1)return;
            using(var lease=Lease()){}
        }
        internal static void RecoveryLine(string path,string line)
        {
            if(!Engine.Logging)return;
            using(var lease=Lease())
            {
                if(lease==null || !Engine.Logging)return;
                var file=new FileInfo(path);
                if(file.Exists && (file.Attributes&FileAttributes.ReparsePoint)!=0)return;
                using(var writer=new StreamWriter(path,!file.Exists || file.Length+Encoding.UTF8.GetByteCount(line)+2<=131072))
                    writer.WriteLine(line);
            }
        }
        static void Persist(DateTime now,string[] items,bool flush=false)
        {
            using(var lease=Lease(false,flush))
                if(lease!=null && Engine.Logging)WriteEvents(FileName,now,items);
        }
        static string[] ReadLocal()
        {
            using(var lease=Lease())
                return lease!=null && Engine.Logging?Recent(FileName,Engine.KeepDays,DateTime.UtcNow):new string[0];
        }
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
            lock(Gate){Drain();return ReadLocal();}
        }

        internal static bool ValidLine(string line)
        {
            if(line!=null && line.Length<=72 && line.Length>18 && line[15]=='%' && Timestamp.IsMatch(line))
                return RenderTrace.Valid(line.Substring(15));
            return line!=null && line.Length<=72 && (Allowed.IsMatch(line) ||
                (line.Length>17 && line[14]==' ' && line[15]=='~' && Timestamp.IsMatch(line) &&
                 RuntimeTrace.Valid(line.Substring(15))));
        }
        static readonly Regex Timestamp=new Regex(@"\A[0-9]{14} ");

        // 新版只接收定型数值记录，与崩溃快照、附件共用同一开关、白名单和轮转。
        static int revision=1;
        internal static int Epoch { get{return Engine.Logging?System.Threading.Volatile.Read(ref revision):0;} }
        internal static bool Current(int value){return value!=0 && value==Epoch;}
        static readonly string run=Guid.NewGuid().ToString("N").Substring(0,8).ToUpperInvariant();
        static readonly System.Diagnostics.Stopwatch uptime=System.Diagnostics.Stopwatch.StartNew();
        static readonly System.Collections.Generic.Queue<string[]> queue=new System.Collections.Generic.Queue<string[]>();
        static bool scheduled;
        internal static void RenderBatch(params string[] items){RenderAt(Epoch,items);}
        internal static void RenderAt(int epoch,params string[] items)
        {
            if(!Current(epoch))return;
            try
            {
                lock(queue)
                {
                    if(!Current(epoch) || queue.Count>=96)return;
                    var block=new string[items.Length+1];
                    block[0]=RenderTrace.Row(0,0,"Clock "+run+" "+uptime.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture));
                    Array.Copy(items,0,block,1,items.Length);
                    queue.Enqueue(block);
                    if(!scheduled)scheduled=System.Threading.ThreadPool.QueueUserWorkItem(delegate
                    {
                        lock(Gate)
                        {
                            lock(queue)scheduled=false;
                            Drain();
                        }
                    });
                }
            }catch(Exception){}
        }
        // 持有 Gate 时交换小批次，写盘时不占用生产者锁。关停、导出和崩溃优先排空。
        static void Drain(bool flush=false)
        {
            try
            {
                System.Collections.Generic.List<string> block;
                lock(queue)
                {
                    if(queue.Count==0)return;
                    block=new System.Collections.Generic.List<string>();
                    while(queue.Count!=0)block.AddRange(queue.Dequeue());
                }
                if(!Engine.Logging)return;
                for(int i=0;i<block.Count;i+=180)
                    Persist(DateTime.UtcNow,block.GetRange(i,Math.Min(180,block.Count-i)).ToArray(),flush);
            }catch(Exception){}
        }
        internal static void Flush(){lock(Gate)Drain(true);}
        internal static void Invalidate()
        {
            lock(queue){System.Threading.Interlocked.Increment(ref revision);queue.Clear();}
        }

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
            int scale=Scale(target);
            lock(runtime)if(Engine.Logging)runtime.Screen(slot,target.Width,target.Height,scale,
                target.Primary,mode,route,error);
        }

        internal static int Scale(DisplayTarget target)
        {
            uint x=0,y;
            IntPtr previous=IntPtr.Zero;
            try
            {
                previous=SetThreadDpiAwarenessContext(new IntPtr(-4));
                if(target.Monitor!=IntPtr.Zero && GetDpiForMonitor(target.Monitor,0,out x,out y)!=0)x=0;
            }
            catch(Exception){x=0;}
            finally{if(previous!=IntPtr.Zero)SetThreadDpiAwarenessContext(previous);}
            return (int)((x*100+48)/96);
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
                lock(Gate)if(Engine.Logging){Drain(true);Persist(DateTime.UtcNow,lines,true);}
            }
            catch(Exception){/* 诊断不能阻止保护进程还原。 */}
        }

        static readonly Regex Allowed=new Regex(
            @"\A[0-9]{14} (?:(?:[0-7] [0-8]|[36] 9) 0x[A-F0-9]{8} [01][0-2]|"+
            @"! (?:login|readTask|register|verifyTask|media|update|notice|feedback|crash|exit|app|taskbar|panelGlass|panelCleanup|glassHelper|splitSurface|splitScan|display|monitor) 0x[A-F0-9]{8}|"+
            @"@ (?:Verify|Open|Init|Bridge|Connect|Retry|Wait|Partial|Send|Ready|Late|Compatible) [0-9]{1,5} [0-9]{1,2}/[0-9]{1,2} 0x[A-F0-9]{8}|"+
            @"# (?:(?:"+string.Join("|",Enum.GetNames(typeof(Step)))+@")|N[A-F0-9]{4} (?:"+
            string.Join("|",Enum.GetNames(typeof(NetPoint)))+@")) [0-9]{1,6} [0-5][0-9]{2} "+
            @"(?:OK|DNS|Timeout|TLS|Proxy|HTTP|Connect|Closed|Network|Format|IO|Denied|State|Cancel|Other) 0x[A-F0-9]{8})\z");

        internal static string Event(Step step,long elapsed,int http,Exception error)
        {
            return FormatEvent(step.ToString(),elapsed,http,error);
        }

        internal static string NetworkEvent(int number,NetPoint point,long elapsed,int http,Exception error)
        {
            return FormatEvent("N"+(number&65535).ToString("X4",CultureInfo.InvariantCulture)+" "+point,elapsed,http,error);
        }

        internal static void Network(int number,NetPoint point,long elapsed,int http,Exception error,int epoch)
        {
            if(!Current(epoch))return;
            try {RenderAt(epoch,NetworkEvent(number,point,elapsed,http,error));}
            catch(Exception){}
        }

        static string FormatEvent(string step,long elapsed,int http,Exception error)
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
                    if(purge)Invalidate();
                    lock(runtime)
                    {
                        if(purge)runtime.Reset();
                        else runtime.Expire(Engine.KeepDays);
                    }
                    if(!purge || File.Exists(SyncPath) || File.Exists(FileName) || File.Exists(Path.Combine(Folder,"recovery.log")))
                    {
                        using(var lease=Lease(purge))
                        {
                            if(lease==null){cleanup=now.AddSeconds(5).Ticks;return false;}
                            Retain(Folder,Engine.KeepDays,purge,now);
                        }
                    }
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
                case "panel glass":group="panelGlass";break;
                case "panel glass cleanup":group="panelCleanup";break;
                case "glass start":group="glassHelper";break;
                case "split surface":group="splitSurface";break;
                case "split material":group="splitScan";break;
                case "display render":group="display";break;
                case "early monitor":group="monitor";break;
                case "notification settings": case "release check": case "release read": case "release page":
                case "update verification": case "update install": case "update restore":
                case "update relaunch": case "update cleanup": case "old version cleanup": group="update"; break;
                case "notice settings": case "notice read": group="notice"; break;
                case "feedback transport": group="feedback"; break;
                case "main failure": case "unhandled": group="crash"; break;
                case "unexpected exit": group="exit"; break;
                case "renderer settings": case "pointer update": case "taskbar":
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
                    Drain();
                    Persist(now,new[]{item});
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
                // 保留当前运行的版本边界、首个原生超时/拒绝和首个合成失败。禁止跨运行拼接。
                int start=Array.FindLastIndex(tail,x=>x.EndsWith(" ~ Run",StringComparison.Ordinal) || x.EndsWith(" ~ Recover",StringComparison.Ordinal));
                var prefix=new StringBuilder();
                if(start>=0 && start<first)
                {
                    prefix.Append(Retained(tail,start,first));
                }
                if(first<tail.Length)prefix.AppendLine(string.Join(Environment.NewLine,tail,first,tail.Length-first));
                if(prefix.Length+block.Length<=MaxFile)block.Insert(0,prefix.ToString());
                else if(first<tail.Length)block.Insert(0,string.Join(Environment.NewLine,tail,first,tail.Length-first)+Environment.NewLine);
                File.WriteAllText(path,block.ToString());
            }
            else File.AppendAllText(path,block.ToString());
        }

        // 为异常和最新终态预留空间，再按时间补充前因。每个保留块都带自己的单调时钟。
        static string Retained(string[] lines,int start,int end)
        {
            var early=new System.Collections.Generic.Dictionary<string,int>();
            var late=new System.Collections.Generic.Dictionary<string,int>();
            var priority=new System.Collections.Generic.List<int>();
            var clock=new int[end];
            int current=-1;
            for(int i=start;i<end;i++)
            {
                string line=lines[i];
                if(line[15]!='%')continue;
                var parts=line.Split(' ');
                string kind=parts[4],key=parts[2]+" "+kind;
                if(kind=="Clock"){current=i;continue;}
                clock[i]=current;
                if(kind=="Route" || kind=="Back" || kind=="Release" || kind=="Tap" || kind=="Register" ||
                    kind=="Loss" || kind=="Reached" || kind=="Module" || kind=="Life")late[key]=i;
                if(!Anchor(kind,line) || early.ContainsKey(key))continue;
                early[key]=i;
                if(kind=="Host" || kind=="System" || kind=="Loss" || kind=="Wait" || kind=="Send" ||
                    kind=="Connect" || kind=="Open" || kind=="Init" || kind=="Screen")priority.Add(i);
            }
            var selected=new System.Collections.Generic.SortedSet<int>{start};
            priority.AddRange(late.Values);
            priority.AddRange(early.Values);
            foreach(int i in priority)
            {
                if(selected.Count>=82)break;
                if(clock[i]>=0)selected.Add(clock[i]);
                selected.Add(i);
            }
            var result=new StringBuilder();
            foreach(int i in selected)result.AppendLine(lines[i]);
            return result.ToString();
        }

        static bool Anchor(string kind,string line)
        {
            switch(kind)
            {
                case "Host":case "System":case "Image":case "Screen":case "Loss":case "Base":case "Peak":
                case "Source":case "Init":case "Module":case "Register":case "Tap":case "Match":case "Link":case "Reached":
                case "Islands":case "Shell":case "Reject":case "Size":return true;
                case "Wait":case "Connect":case "Send":case "Open":return !line.EndsWith(" 0x00000000",StringComparison.Ordinal);
                default:return false;
            }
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
            result.Append("\n# Nxxxx = operation | EndConfirmed = receipt only");
            result.Append("\n%1 screen / attempt / event (0=shared) | Clock run ms | Link shared attempt");
            result.Append("\nSource frame order C=child/P=parent + split + print(0=skip 1=fail 2=flush-fail 3=ok) reason ms");
            result.Append("\nBase frame order samples zero neutral reject(1=low 2=high 4=weak) | Peak hits required | Ink count min max");
            result.Append("\nLoss/Back frame reason count seconds delay restored | Register new reused removed | Route mode path fallback+ok hr");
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
                lock(Gate){if(path==null)Drain();lines=path==null?ReadLocal():Recent(path,Engine.KeepDays,DateTime.UtcNow);}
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
