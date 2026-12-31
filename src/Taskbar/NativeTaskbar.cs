// 2026/12/31 10:18:00  Xy9peng  旧材质交接前核对新端点的实际响应，保留旧通道完成撤销。
// 2026/12/30 16:49:00  Xy9peng  v15 隔离已驻留的旧版输入法反色逻辑。
// 2026/12/30 16:40:00  Xy9peng  v14 将输入法描边修正与驻留的旧版任务栏组件分开。
// 2026/12/30 16:07:00  Xy9peng  v13 在原有前景位之后分别发送输入法和托盘箭头颜色。
// 2026/12/30 15:28:00  Xy9peng  任务栏调色使用独立 v12 端点，避免继续命中旧版，原有命令和弹窗端点不变。
// 2026/12/29 17:37:33  Xy9peng  按 v10 端点校验本屏应用行变化通知，旧组件仍能独立接管。
// 2026/12/29 16:36:12  Xy9peng  按 v7 通道重新发现当前组件，不复用旧版占用的窗口或要求重启桌面。
// 2026/12/29 16:15:15  Xy9peng  按端点协商系统图标能力。只有已明确拒绝布局的新组件才做有限次延时复核。
// 2026/12/29 10:03:07  Xy9peng  分屏记录图标与布局的独立确认，冲突时只重试一次图标。
// 2026/12/28 12:52:10  Xy9peng  逐屏校验原生端点，复用同一资源管理器正在进行的连接。
// 2026/12/24 14:09:53  Xy9peng  渲染命令分离背景和文字，记录失败码并允许启动阶段的短暂就绪延迟。
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace ClearBar
{
    // No arbitrary process, path, XAML or command is accepted from settings or the command line.
    internal class NativeTransport
    {
        const string Channel="ClearBar.TaskbarBrush.v15";
        static readonly Guid Component=new Guid("c5c2988b-f365-4d8c-949d-d135a0a73753");
        static readonly IntPtr MessageOnly=new IntPtr(-3);
        readonly Probe probe;
        static Task<int> pending;
        static uint pendingShell;
        static int connectedAt,pendingAttempt;
        internal RenderTrace Log {get;set;}
        int lastMatch=-1,lastOld=-1;
        internal void Generation(bool changed)
        {
            if(Log==null || !Engine.Logging)return;
            if(changed || Log.Attempt==0)Log.Attempt=RenderTrace.Next();
            lastMatch=lastOld=-1;
            if(changed)Log.Write("Module Changed");
        }
        void Match(bool old,int n,int same,int count,int foreign,int outcome)
        {
            if(Log==null || !Engine.Logging)return;
            int key=n|(same<<5)|(count<<10)|(foreign<<12)|(outcome<<17);
            if(key==(old?lastOld:lastMatch))return;
            if(old)lastOld=key;else lastMatch=key;
            Log.Write(string.Format(CultureInfo.InvariantCulture,"Match {0} {1}/{2} {3} {4} {5}",
                old?10:15,same,n,count,foreign,outcome==4?"Owner":outcome==3?"Limit":outcome==2?"Many":outcome==1?"One":"None"));
        }
        internal static string Phase(int slot,int id,string stage,int elapsed,int ready,int total,int code)
        {
            return RenderTrace.Row(slot,id,string.Format(CultureInfo.InvariantCulture,"{0} {1} {2}/{3} {4}",stage,
                Math.Min(999999,Math.Max(0,elapsed)),Math.Min(99,ready),Math.Min(99,total),RenderTrace.Code(code)));
        }

#if TASKBAR_XAML
        // 只读输出。即使收到损坏、过期或其他进程的状态也不参与客户端渲染决策。
        internal static string[] DecodeTap(int[] data,uint pid,int attempt,int elapsed)
        {
            string[] names={"Unknown","Site","Queued","Advise","Subscribed","Cancelled","SiteError","AdviseError","Detached"};
            if(data==null || data.Length!=13 || data[12]<0 || (data[12]&~510)!=0 || data[0]!=0x43420101 || (uint)data[1]!=pid ||
                data[2]<1 || data[2]>=names.Length)return null;
            for(int i=4;i<=10;i++)if(data[i]<0 || data[i]>999999)return null;
            var inv=CultureInfo.InvariantCulture;
            return new[]{
                RenderTrace.Row(0,attempt,string.Format(inv,"Tap {0} {1} {2}",names[data[2]],elapsed,RenderTrace.Code(data[3]))),
                RenderTrace.Row(0,attempt,string.Format(inv,"Islands {0} {1} {2}",data[4],data[5],data[6])),
                RenderTrace.Row(0,attempt,string.Format(inv,"Register {0} {1} {2}",data[7],data[8],data[9])),
                RenderTrace.Row(0,attempt,string.Format(inv,"Reject {0} 0x{1:X8}",data[10],data[11])),
                RenderTrace.Row(0,attempt,string.Format(inv,"Reached {0:X3}",data[12]))};
        }
        static int[] Tap(string token)
        {
            using(var map=System.IO.MemoryMappedFiles.MemoryMappedFile.OpenExisting(@"Local\ClearBar.Ob1."+token,
                System.IO.MemoryMappedFiles.MemoryMappedFileRights.Read))
            using(var view=map.CreateViewAccessor(0,64,System.IO.MemoryMappedFiles.MemoryMappedFileAccess.Read))
            {
                var data=new int[13];
                view.ReadArray(0,data,0,13);
                long pair=view.ReadInt64(8);
                data[2]=(int)pair;data[3]=(int)(pair>>32);
                return data;
            }
        }
        string Module(uint pid,string path)
        {
            try
            {
                if(Shell!=pid)return "Changed";
                using(var shell=Process.GetProcessById((int)pid))
                using(var me=Process.GetCurrentProcess())
                {
                    if(shell.SessionId!=me.SessionId || !string.Equals(shell.MainModule.FileName,
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),
                        StringComparison.OrdinalIgnoreCase))return "Changed";
                    bool same=false,other=false;
                    foreach(ProcessModule m in shell.Modules)
                    {
                        if(!string.Equals(m.ModuleName,"ClearBar.Xaml.dll",StringComparison.OrdinalIgnoreCase))continue;
                        if(string.Equals(m.FileName,path,StringComparison.OrdinalIgnoreCase))same=true;else other=true;
                    }
                    return same?(other?"Both":"SamePath"):(other?"OtherPath":"Absent");
                }
            }catch(Exception){return "Unknown";}
        }
        async Task Observe(uint pid,string token,int id,int start,string path,int epoch)
        {
            try
            {
                string previous=null;
                foreach(int delay in new[]{150,1350,6100,4500})
                {
                    await Task.Delay(delay).ConfigureAwait(false);
                    if(!Diagnostics.Current(epoch) || id!=System.Threading.Volatile.Read(ref pendingAttempt))return;
                    if(Shell!=pid){Diagnostics.RenderAt(epoch,RenderTrace.Row(0,id,"Module Changed"));return;}
                    int elapsed=Math.Min(999999,Math.Max(0,unchecked(Ticks-start)));
                    string[] lines=null;
                    string state="Unknown";
                    int error=0;
                    try
                    {
                        lines=DecodeTap(Tap(token),pid,id,elapsed);
                        if(lines==null){state="Invalid";error=unchecked((int)0x8007000d);}
                    }
                    catch(UnauthorizedAccessException denied){state="Denied";error=denied.HResult;}
                    catch(Exception e){error=e.HResult;}
                    if(lines==null)
                    {
                        lines=new[]{RenderTrace.Row(0,id,"Tap "+state+" "+elapsed.ToString(CultureInfo.InvariantCulture)+" "+RenderTrace.Code(error))};
                        if(delay==6100)Diagnostics.RenderAt(epoch,RenderTrace.Row(0,id,"Module "+Module(pid,path)));
                    }
                    string key=string.Join(" ",lines);
                    int at=key.IndexOf(" "+elapsed.ToString(CultureInfo.InvariantCulture)+" ",key.IndexOf(" Tap ",StringComparison.Ordinal),StringComparison.Ordinal);
                    if(at>=0)key=key.Remove(at,key.IndexOf(' ',at+1)-at);
                    if(previous!=key){Diagnostics.RenderAt(epoch,lines);previous=key;}
                }
            }catch(Exception){}
        }
#endif

        /// <summary>绑定任务栏枚举范围 windows，测试和旧调用默认枚举全部。</summary>
        internal NativeTransport(Probe windows=null){probe=windows??new Probe();}
        uint acrylicReadyShell;

        [DllImport("user32.dll")]
        static extern IntPtr GetShellWindow();
        [DllImport("user32.dll",SetLastError=true)]
        static extern IntPtr SendMessageTimeout(IntPtr window,uint message,IntPtr client,IntPtr value,
            uint flags,uint timeout,out IntPtr reply);
        [DllImport("Windows.UI.Xaml.dll",ExactSpelling=true,CharSet=CharSet.Unicode)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int InitializeXamlDiagnosticsEx(string endpoint,uint pid,string diagnostics,
            string component,Guid clsid,string data);

        internal static readonly bool Included=typeof(NativeTransport).Assembly.GetManifestResourceInfo("ClearBar.Xaml.dll")!=null;

        // Keep different builds separate. Never replace a library still in use by the shell.
        // Read back, compare with the embedded image, and hold a read-only lock while connecting.
        internal static FileStream OpenComponent(string root)
        {
            byte[] image;
            using(var input=typeof(NativeTransport).Assembly.GetManifestResourceStream("ClearBar.Xaml.dll"))
            {
                if(input==null) throw new FileNotFoundException();
                using(var buffer=new MemoryStream())
                {
                    input.CopyTo(buffer);
                    image=buffer.ToArray();
                }
            }
            string id;
            using(var sha=SHA256.Create()){id=BitConverter.ToString(sha.ComputeHash(image)).Replace("-","");}
            string dir=Path.Combine(root,"Xaml",id);
            Directory.CreateDirectory(dir);
            string file=Path.Combine(dir,"ClearBar.Xaml.dll");
            if(!File.Exists(file))
            {
                string temp=Path.Combine(dir,Guid.NewGuid().ToString("N")+".tmp");
                try
                {
                    using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                        output.Write(image,0,image.Length);
                    File.Move(temp,file);
                }
                finally { if(File.Exists(temp)) File.Delete(temp); }
            }
            var locked=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read);
            try
            {
                if(locked.Length!=image.Length) throw new InvalidDataException();
                for(int i=0;i<image.Length;i++)
                    if(locked.ReadByte()!=image[i]) throw new InvalidDataException();
                locked.Position=0;
                return locked;
            }
            catch { locked.Dispose(); throw; }
        }

        internal virtual uint Shell { get { return probe.Owner(GetShellWindow()); } }
        internal virtual int Ticks { get { return Environment.TickCount; } }
        internal virtual void Trace(NativeStage stage,int elapsed,int ready,int total,int code)
        {
            if(Log!=null && Engine.Logging)
                Diagnostics.RenderBatch(Phase(Log.Slot,Log.Attempt,stage.ToString(),elapsed,ready,total,code));
            else if(Log==null)Diagnostics.Native(stage,elapsed,ready,total,code);
        }
        internal virtual void Report(int error){TaskbarGuard.Log("native unavailable 0x"+error.ToString("X8"));}
        internal virtual List<IntPtr> Bars() { return probe.Read(); }

        internal virtual bool HasBridge(IntPtr bar)
        {
            uint shell=Shell;
            return shell!=0 && probe.Owner(bar)==shell && probe.HasBridge(bar);
        }

        // .18 正式版只支持旧的前景协议。仅在新组件初始化成功、等候超时后核实已有的材质端点。
        internal bool Previous;
        internal virtual IntPtr CurrentReceiver(IntPtr bar){return FindReceiver(bar,Channel);}

        // 交接前只读探测，保持 Previous 不变，撤销仍走原通道。连续无响应时限制探测频率。
        internal bool CurrentReady(IntPtr bar)
        {
            IntPtr receiver=CurrentReceiver(bar);
            return receiver!=IntPtr.Zero && ReadAppearance(receiver,32)>0 && CurrentReceiver(bar)==receiver;
        }
        internal virtual IntPtr Receiver(IntPtr bar)
        {
            return FindReceiver(bar,Previous?"ClearBar.TaskbarBrush.v10":Channel);
        }

        IntPtr FindReceiver(IntPtr bar,string channel)
        {
            uint shell=Shell;
            bool old=channel!=Channel;
            if(shell==0 || probe.Owner(bar)!=shell){Match(old,0,0,0,0,4);return IntPtr.Zero;}
            int same=0,foreign=0;
            // 原生端按父子句柄发布端点。标题可能尚未设置，且第一个桥接窗口不一定有端点。
            // 只接受同一 shell 下唯一匹配的直系桥接窗口，合成取帧仍使用原有严格检查。
            IntPtr child=IntPtr.Zero,match=IntPtr.Zero;
            for(int i=0;i<16;i++)
            {
                child=Probe.FindWindowEx(bar,child,Probe.BridgeClass,null);
                if(child==IntPtr.Zero)
                {
                    int count=match==IntPtr.Zero?0:1;
                    Match(old,i,same,count,foreign,count);
                    return match;
                }
                if(probe.Owner(child)!=shell) continue;
                same++;
                string name=bar.ToInt64().ToString(CultureInfo.InvariantCulture)+"."+child.ToInt64().ToString(CultureInfo.InvariantCulture);
                IntPtr window=Probe.FindWindowEx(MessageOnly,IntPtr.Zero,channel,name);
                if(window==IntPtr.Zero)continue;
                if(probe.Owner(window)!=shell){foreign++;continue;}
                if(match!=IntPtr.Zero){Match(old,i+1,same,2,foreign,2);return IntPtr.Zero;}
                match=window;
            }
            Match(old,16,same,match==IntPtr.Zero?0:1,foreign,3);
            return IntPtr.Zero;
        }

        // The first AcrylicBrush can take longer than a regular UI update to initialize.
        // Keep the normal bound for tint changes, heartbeats and restoration.
        internal uint ReplyTimeout(int command,uint shell)
        {
            return (command & 255)==2 && shell!=acrylicReadyShell?350u:100u;
        }

        internal virtual bool Send(IntPtr bar,IntPtr receiver,IntPtr client,int command)
        {
            if(receiver==IntPtr.Zero || Receiver(bar)!=receiver) return false;
            uint shell=(command & 255)==2?Shell:0;
            IntPtr reply;
            if(SendMessageTimeout(receiver,0x8357,client,new IntPtr(command),0x22,ReplyTimeout(command,shell),out reply)==IntPtr.Zero)
            {
                int code=Marshal.GetLastWin32Error();
                if(Log!=null && Engine.Logging)Log.Write("Reply TimeoutOrError 0x"+code.ToString("X8",CultureInfo.InvariantCulture));
                return false;
            }
            if(reply.ToInt64()!=0x4342)
            {
                if(Log!=null && Engine.Logging)Log.Write(reply.ToInt64()==0x4343?"Reply Busy":"Reply Rejected");
                return false;
            }
            if(shell!=0) acrylicReadyShell=shell;
            return true;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct CopyData
        {
            internal IntPtr Tag;
            internal int Count;
            internal IntPtr Bytes;
        }

        // 只在打开编辑器时查询已有端点。没有端点或超时是未知状态，交给正常应用流程核验。
        internal virtual bool? StartSupport(IntPtr bar)
        {
            IntPtr endpoint=Receiver(bar),reply;
            if(endpoint==IntPtr.Zero || SendMessageTimeout(endpoint,0x8358,IntPtr.Zero,IntPtr.Zero,
                0x22,100,out reply)==IntPtr.Zero)return null;
            return reply.ToInt64()==0x43425331;
        }

        /// <summary>只读核对 bar 的 receiver 是否支持独立图标及布局回执。旧版返回 0，超时或端点变化返回负数。</summary>
        internal virtual int AppearanceStatus(IntPtr bar,IntPtr receiver)
        {
            return receiver==IntPtr.Zero || Receiver(bar)!=receiver?-1:ReadAppearance(receiver,100);
        }

        // 仅查询已确认归属的端点。无效回复返回 0，超时返回负数。
        internal virtual int ReadAppearance(IntPtr receiver,uint timeout)
        {
            IntPtr reply;
            if(SendMessageTimeout(receiver,0x8359,IntPtr.Zero,IntPtr.Zero,0x22,timeout,out reply)==IntPtr.Zero)return -1;
            long state=reply.ToInt64();
            return state>=0x43490000 && state<=0x4349ffff?(int)state:0;
        }

        // 只给已匹配的任务栏端点发送定长像素，没有确认时回到原来的材质请求。
        internal virtual bool SendStart(IntPtr bar,IntPtr receiver,IntPtr client,byte[] data,out bool applied)
        {
            applied=false;
            if(receiver==IntPtr.Zero || Receiver(bar)!=receiver)return false;
            var pinned=GCHandle.Alloc(data,GCHandleType.Pinned);
            IntPtr address=IntPtr.Zero;
            try
            {
                var copy=new CopyData{Tag=(IntPtr)0x43425331,Count=data.Length,Bytes=pinned.AddrOfPinnedObject()};
                address=Marshal.AllocHGlobal(Marshal.SizeOf(copy));
                Marshal.StructureToPtr(copy,address,false);
                IntPtr reply;
                if(SendMessageTimeout(receiver,0x004a,client,address,0x22,350,out reply)==IntPtr.Zero)return false;
                applied=reply.ToInt64()==0x4344;
                return applied || reply.ToInt64()==0x4342;
            }
            finally
            {
                if(address!=IntPtr.Zero)Marshal.FreeHGlobal(address);
                pinned.Free();
            }
        }

        // The only entry point is Microsoft's XAML Diagnostics API. A worker can discover
        // islands but never change a brush. Only the current UI generation can request that.
        internal virtual Task<int> Connect(uint expected)
        {
            // 连接绑定资源管理器而非单个屏幕。同一次桌面发现只发起一个连接，失败仍允许原有重试。
            if(pending!=null && pendingShell==expected && (!pending.IsCompleted ||
                (pending.Result>=0 && unchecked((uint)(Ticks-connectedAt))<7500)))
            {
                if(Log!=null)
                {
                    Log.Write("Link "+pendingAttempt.ToString(CultureInfo.InvariantCulture));
                    Log.Attempt=pendingAttempt;Log.Write("Share 0 0/0 OK 0x00000000");
                }
                return pending;
            }
            int id=RenderTrace.Next(),epoch=Diagnostics.Epoch;
            pendingAttempt=id;
            if(Log!=null)
            {
                Log.Write("Link "+id.ToString(CultureInfo.InvariantCulture));
                Log.Attempt=id;
            }
            var done=new TaskCompletionSource<int>();
            pendingShell=expected;
            connectedAt=Ticks;
            pending=done.Task;
            var thread=new Thread(delegate()
            {
                int start=Ticks;
                NativeStage stage=NativeStage.Verify;
                int result=unchecked((int)0x80070490);
                try
                {
                    if(expected==0 || expected!=Shell || new Probe().Read().Count==0)
                    {
                        Diagnostics.RenderAt(epoch,RenderTrace.Row(0,id,expected!=Shell?"Module Changed":"Empty Bar"));
                        return;
                    }
                    using(var explorer=Process.GetProcessById((int)expected))
                    using(var me=Process.GetCurrentProcess())
                    {
                        bool same=explorer.SessionId==me.SessionId;
                        if(!same)Diagnostics.RenderAt(epoch,RenderTrace.Row(0,id,"Shell 0 0 Unknown"));
                        if(!same ||
                           !string.Equals(explorer.MainModule.FileName,
                            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),
                            StringComparison.OrdinalIgnoreCase))
                            throw new InvalidOperationException();
                        stage=NativeStage.Open;
                        if(Diagnostics.Current(epoch))
                        {
#if TASKBAR_XAML
                            string info="Shell 1 0 Unknown";
                            try
                            {
                                using(var handle=OpenProcess(0x1000,false,expected))
                                if(!handle.IsInvalid)info="Shell 1 "+RenderTrace.Integrity(handle.DangerousGetHandle())+" "+
                                    RenderTrace.Arch(handle.DangerousGetHandle(),false);
                            }catch(Exception){}
                            Diagnostics.RenderAt(epoch,RenderTrace.Row(0,id,info));
#endif
                            Diagnostics.RenderAt(epoch,Phase(0,id,"OpenBegin",unchecked(Ticks-start),0,0,0));
                        }
                        using(var component=OpenComponent(Path.GetDirectoryName(Engine.Regions)))
                        {
                            if(explorer.HasExited || Shell!=expected) throw new InvalidOperationException();
                            string token=null;
                            if(Diagnostics.Current(epoch))
                            {
                                try
                                {
                                    Diagnostics.RenderAt(epoch,Phase(0,id,"Open",unchecked(Ticks-start),0,0,0),
                                        RenderTrace.Row(0,id,"Image 15 "+Path.GetFileName(Path.GetDirectoryName(component.Name)).Substring(0,12)),
                                        Phase(0,id,"InitBegin",unchecked(Ticks-start),0,0,0));
#if TASKBAR_XAML
                                    token=Guid.NewGuid().ToString("N");
                                    var observation=Observe(expected,token,id,start,component.Name,epoch);
                                    GC.KeepAlive(observation);
#endif
                                }catch(Exception){token=null;}
                            }
                            stage=NativeStage.Init;
                            result=InitializeXamlDiagnosticsEx("VisualDiagConnection1",expected,null,component.Name,Component,token);
                        }
                    }
                }
                catch(Exception error){result=error.HResult;}
                finally
                {
                    try{Diagnostics.RenderAt(epoch,Phase(0,id,stage.ToString(),unchecked(Ticks-start),0,0,result));}
                    finally{done.TrySetResult(result);}
                }
            });
            thread.IsBackground=true;
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
            return done.Task;
        }

#if TASKBAR_XAML
        // 开始菜单的 CoreWindow 不在 Explorer 里。只允许本会话中 Windows 自带的
        // 开始菜单包，不能从偏好、窗口标题、参数或其他宿主指定目标程序。
        static readonly string StartHostPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            "SystemApps","Microsoft.Windows.StartMenuExperienceHost_cw5n1h2txyewy","StartMenuExperienceHost.exe");

        [DllImport("kernel32.dll")] static extern Microsoft.Win32.SafeHandles.SafeProcessHandle OpenProcess(uint access,bool inherit,uint pid);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(
            Microsoft.Win32.SafeHandles.SafeProcessHandle process,uint flags,System.Text.StringBuilder path,ref int size);
        [DllImport("kernel32.dll")] static extern bool ProcessIdToSessionId(uint pid,out uint session);
        [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();

        // 发现窗口时只查候选进程的映像和会话。避免在 UI 线程逐个读取 ProcessName 时反复枚举全机进程。
        internal static bool IsStartWindowOwner(uint pid)
        {
            uint session,current;
            if(pid==0 || !ProcessIdToSessionId(pid,out session) ||
                !ProcessIdToSessionId(GetCurrentProcessId(),out current) || session!=current)return false;
            using(var handle=OpenProcess(0x1000,false,pid)) // PROCESS_QUERY_LIMITED_INFORMATION
            {
                if(handle.IsInvalid)return false;
                var path=new System.Text.StringBuilder(StartHostPath.Length+1);
                int size=path.Capacity;
                return QueryFullProcessImageName(handle,0,path,ref size) &&
                    string.Equals(path.ToString(),StartHostPath,StringComparison.OrdinalIgnoreCase);
            }
        }

        // 真正连接前仍用已打开的进程再次核实，避免沿用旧宿主。
        internal static bool IsStartHost(Process host)
        {
            using(var me=Process.GetCurrentProcess())
            {
                return host.SessionId==me.SessionId && !host.HasExited &&
                    string.Equals(host.MainModule.FileName,StartHostPath,StringComparison.OrdinalIgnoreCase);
            }
        }

        internal static Task<int> ConnectMenu(IntPtr menu,uint expected)
        {
            return Task.Run(delegate
            {
                try
                {
                    using(var host=Process.GetProcessById((int)expected))
                    {
                        if(!IsStartHost(host))return unchecked((int)0x80070005);
                        using(var component=OpenComponent(Path.GetDirectoryName(Engine.Regions)))
                        {
                            if(host.HasExited || !FlyoutService.IsMenu(menu,expected))return unchecked((int)0x80070490);
                            return InitializeXamlDiagnosticsEx("VisualDiagConnection1",expected,null,component.Name,Component,null);
                        }
                    }
                }
                catch(Exception error){return error.HResult;}
            });
        }
#endif
    }

    internal enum NativeResult { Waiting, Active, Fallback, Restoring }
    internal enum NativeStage { Verify, Open, Init, Bridge, Connect, Retry, Wait, Partial, Send, Ready, Late, Compatible }

    // All-or-nothing across displays. A timeout may have applied a brush, so track even
    // the last unacknowledged endpoint until it explicitly resets or disappears.
    internal sealed class NativeTaskbar
    {
        readonly NativeTransport api;
        readonly Dictionary<IntPtr,IntPtr> targets=new Dictionary<IntPtr,IntPtr>();
        Task<int> connect;
        uint shell;
        const int DiscoveryMs=7500;
        static readonly int[] LateChecks={2000,5000,12000};
        int started,retryAt,lateStart,lateIndex;
        int? lastProbe;
        bool discovering,blocked,retried;
        // 2026/12/29 17:47:09  Xy9peng  记录阻塞阶段。仅在合成也不可用、系统组件已就绪时重新交接。
        NativeStage failureStage;
        bool reclaimed;
        NativeStage? previous;
        internal int LastError { get; private set; }
        internal NativeTaskbar(NativeTransport transport){api=transport;}
        internal bool? StartSupport(IntPtr bar){return api.Previous?false:api.StartSupport(bar);}
        StartOptions refused,layoutRefused;
        // 绑定当前屏幕的原生接收窗口。旧版只发旧命令，不因图标请求放弃整条任务栏。
        IntPtr iconReceiver;
        bool supportsIcons;
        internal bool LegacyIcons {get;private set;}
        internal bool MissingIcons {get;private set;}
        StartOptions retryChoice;
        int retryLayoutAt,attempts;
        static readonly int[] LayoutDelays={1500,5000,15000};
        internal bool LegacyStart {get;private set;}

        /// <summary>按本屏冲突记录 choice 的布局不可用。保留单独替换图标的机会，纯布局请求则停止重试。</summary>
        internal void DeclineLayout(StartOptions choice)
        {
            retryChoice=null;
            layoutRefused=choice;
            if(choice.Style==0)refused=choice;
        }

        /// <summary>判断本屏是否仍应尝试移动 choice 指定的按钮，不修改设置。</summary>
        internal bool CanMoveStart(StartOptions choice)
        {
            bool due=retryChoice==choice && unchecked(api.Ticks-retryLayoutAt)>=0;
            return !api.Previous && choice.Left && choice.Requested && !System.Windows.SystemParameters.HighContrast &&
                (due || (choice!=layoutRefused && choice!=refused));
        }

        bool CanStart(StartOptions choice)
        {
            return choice.Requested && choice!=refused && !System.Windows.SystemParameters.HighContrast;
        }
        internal StartOptions AppliedStart {get;private set;}
        internal bool StartApplied {get{return AppliedStart!=null;}}
        internal bool StartMoved {get;private set;}
        internal const int RowChanged=0x8000+0x35b;

        /// <summary>只接受当前已应用布局的 bar 和接收端 receiver，忽略旧组件排队中的通知。</summary>
        internal bool OwnsLayout(IntPtr bar,IntPtr receiver)
        {
            IntPtr active;
            return StartMoved && targets.TryGetValue(bar,out active) && active==receiver;
        }
        internal bool Compatibility {get{return Active && api.Previous;}}
        internal bool Active { get { return targets.Count>0; } }
        internal bool PollSoon { get { return discovering && unchecked(api.Ticks-started)<DiscoveryMs; } }
        internal int Count { get { return targets.Count; } }
        internal static bool Supports(int style){return style>=0 && style<=2;}
        internal void Retry()
        {
            lastProbe=null;
            if(!Active)api.Previous=false;
            refused=layoutRefused=null;
            retryChoice=null;
            attempts=0;
            iconReceiver=IntPtr.Zero;
            LegacyIcons=MissingIcons=false;
            LegacyStart=false;
            blocked=reclaimed=false;
            LastError=0;
            if(connect!=null && connect.IsCompleted) connect=null;
            discovering=false;
            previous=null;
            lateIndex=LateChecks.Length;
        }

        // 只有在新的桌面恢复事件到达后，才允许失败的屏幕再次发现。权限和文件校验错误仍须手动处理。
        internal bool CanRediscover
        {
            get{return blocked && (LastError==258 || failureStage==NativeStage.Send || Transient(LastError));}
        }

        // 仅观察迟到的端点。全屏就绪前不停止合成，不重复初始化已成功或仍在进行的连接。
        internal bool LateReady(bool missingFrame=false)
        {
            if(!blocked || Active) return false;
            int elapsed=unchecked(api.Ticks-lateStart);
            bool due=lateIndex<LateChecks.Length && elapsed>=LateChecks[lateIndex];
            // 初始化返回异常时也可能已有同一 Explorer 创建的接收端。只核对现有回执，不再次初始化。
            bool existing=failureStage==NativeStage.Connect && LastError==unchecked((int)0x8000FFFF);
            bool recover=missingFrame && !reclaimed && (CanRediscover || existing);
            if(!due && !recover) return false;
            if(due) lateIndex++;
            uint current=api.Shell;
            if(current==0) return false;
            if(current!=shell)
            {
                if(!missingFrame || existing) return false;
                Retry();
                return true;
            }
            var bars=api.Bars();
            if(bars.Count==0) return false;
            // 唤醒时桌面窗口可能比桥接层先出现。只有此前缺失的桥接层已建好才恢复发现。
            bool bridge=recover && failureStage==NativeStage.Bridge && bars.TrueForAll(api.HasBridge);
            if(!bridge)
            {
                foreach(var bar in bars)
                {
                    var receiver=api.Receiver(bar);
                    if(receiver==IntPtr.Zero || (recover && api.AppearanceStatus(bar,receiver)<=0)) return false;
                }
            }
            api.Trace(NativeStage.Late,elapsed,bridge?0:bars.Count,bars.Count,0);
            Retry();
            // 同一轮恢复只重交一次，永久拒绝的端点仍由显式重试或下一次桌面重建处理。
            reclaimed=recover;
            return true;
        }

        internal bool Restore(IntPtr client,Predicate<IntPtr> keep=null)
        {
            if(!Active) return true;
            bool restored=true;
            foreach(var bar in new List<IntPtr>(targets.Keys))
            {
                var receiver=targets[bar];
                if(api.Receiver(bar)==receiver)
                {
                    if(keep!=null && keep(bar)) continue;
                    if(!api.Send(bar,receiver,client,0)){restored=false;continue;}
                }
                targets.Remove(bar);
            }
            if(!Active){AppliedStart=null;StartMoved=false;api.Previous=false;}
            if(api.Log!=null && Engine.Logging)api.Log.Write("Revoke "+(restored?"1":"0")+(Active?"1":"0")+(api.Previous?"1":"0"));
            return restored;
        }

        NativeResult Fail(IntPtr client,int error,NativeStage stage,int ready,int total)
        {
            LastError=error;
            api.Trace(stage,discovering?unchecked(api.Ticks-started):0,ready,total,error);
            api.Report(error);
            blocked=true;
            failureStage=stage;
            lateStart=api.Ticks;
            if(error==258)
            {
                lateIndex=0;
            }
            return Restore(client)?NativeResult.Fallback:NativeResult.Restoring;
        }

        static bool Transient(int code)
        {
            // 仅处理桌面尚未就绪、RPC 暂忙或已返回的超时。权限、校验失败均不重试。
            return code==unchecked((int)0x80070490) || code==unchecked((int)0x8001010A) ||
                code==unchecked((int)0x800705B4);
        }

        NativeResult Discover(IntPtr client,List<IntPtr> bars,int ready)
        {
            if(!discovering)
            {
                discovering=true;
                started=api.Ticks;
                retried=false;
                retryAt=0;
                previous=null;
            }
            int elapsed=unchecked(api.Ticks-started);
            NativeStage stage;
            if(ready>0) stage=NativeStage.Partial;
            else if(!bars.TrueForAll(api.HasBridge)) stage=NativeStage.Bridge;
            else
            {
                if(connect==null && elapsed>=retryAt && elapsed<DiscoveryMs)
                    connect=api.Connect(shell);
                stage=connect==null?NativeStage.Retry:NativeStage.Connect;
                if(connect!=null && connect.IsCompleted)
                {
                    int code=connect.Result;
                    if(code<0)
                    {
                        if(retried || !Transient(code) || elapsed+800>=DiscoveryMs)
                            return Fail(client,code,NativeStage.Connect,ready,bars.Count);
                        retried=true;
                        retryAt=elapsed+800;
                        connect=null;
                        stage=NativeStage.Retry;
                        api.Trace(stage,elapsed,ready,bars.Count,code);
                        previous=stage;
                    }
                    else stage=NativeStage.Wait;
                }
            }
            if(elapsed>=DiscoveryMs) return Fail(client,258,stage,ready,bars.Count);
            if(stage!=previous)
            {
                api.Trace(stage,elapsed,ready,bars.Count,0);
                previous=stage;
            }
            return NativeResult.Waiting;
        }

        internal NativeResult Apply(IntPtr client,int style,int transparency,
            IReadOnlyDictionary<IntPtr,Segments.Layout> splitAreas=null,DisplayProfile profile=null)
        {
            profile=profile??Engine.Editing;
            bool experiment=profile.Start.Requested && !System.Windows.SystemParameters.HighContrast;
            bool labels=style==Engine.Split && (profile.HasForeground || experiment);
            if((!Supports(style) && !labels) || transparency<0 || transparency>100 || client==IntPtr.Zero)
                throw new ArgumentOutOfRangeException();
            uint current=api.Shell;
            if(current!=shell)
            {
                if(!Restore(client)) return NativeResult.Restoring;
                api.Generation(shell!=0);
                shell=current;
                connect=null;
                Retry();
            }
            if(blocked) return Restore(client)?NativeResult.Fallback:NativeResult.Restoring;
            var bars=api.Bars();
            if(splitAreas!=null)
            {
                // 只处理本轮有有效布局的分段，避免反复将缺失布局的任务栏设为透明再撤销。
                bars=bars.FindAll(delegate(IntPtr bar)
                {
                    Segments.Layout layout;
                    return splitAreas.TryGetValue(bar,out layout) && layout!=null;
                });
                if(targets.Count>0 && !Restore(client,bars.Contains)) return NativeResult.Restoring;
            }
            if(bars.Count==0 || shell==0)
            {
                if(api.Log!=null)api.Log.Empty(shell==0);
                return Restore(client)?NativeResult.Waiting:NativeResult.Restoring;
            }
            if(api.Log!=null)api.Log.NoTarget=0;
            // 单屏会话各自交接。新接收端迟到时，先通过原通道撤销，避免两个画刷互相覆盖。
            if(api.Previous)
            {
                bool switchChannel=labels || bars.Count!=1;
                if(!switchChannel && (!lastProbe.HasValue || unchecked(api.Ticks-lastProbe.Value)>=2000))
                {
                    switchChannel=api.CurrentReady(bars[0]);
                    lastProbe=switchChannel?(int?)null:api.Ticks;
                }
                if(switchChannel)
                {
                    if(!Restore(client))return NativeResult.Restoring;
                    Retry();
                }
            }
            var receivers=new Dictionary<IntPtr,IntPtr>();
            foreach(var bar in bars)
            {
                var receiver=api.Receiver(bar);
                if(receiver!=IntPtr.Zero) receivers.Add(bar,receiver);
            }
            bool changed=false;
            foreach(var target in targets)
            {
                IntPtr actual;
                if(!receivers.TryGetValue(target.Key,out actual) || actual!=target.Value)
                {
                    changed=true;
                    break;
                }
            }
            if(changed)
            {
                bool legacy=api.Previous;
                if(!Restore(client)){return NativeResult.Restoring;}
                Retry();
                // 原接收端消失或被替换，不得向刚枚举的旧句柄发送新版前景命令。
                if(legacy)return NativeResult.Waiting;
            }
            if(receivers.Count!=bars.Count)
            {
                if(!Restore(client)) return NativeResult.Restoring;
                // 仅限已完成初始化却未收到端点的本屏。拒绝访问、未知版本和未完成的连接均不尝试。
                if(labels || bars.Count!=1 || !discovering || previous!=NativeStage.Wait ||
                    unchecked(api.Ticks-started)<DiscoveryMs || !api.HasBridge(bars[0]))
                    return Discover(client,bars,receivers.Count);
                lastProbe=null;
                api.Previous=true;
                var legacy=api.Receiver(bars[0]);
                if(legacy==IntPtr.Zero || api.AppearanceStatus(bars[0],legacy)<=0)
                {
                    api.Previous=false;
                    return Discover(client,bars,receivers.Count);
                }
                receivers.Add(bars[0],legacy);
                api.Trace(NativeStage.Compatible,unchecked(api.Ticks-started),1,1,0);
            }
            // 分段只请求前景。高对比度下四组都交还 Windows。
            bool contrast=api.Previous || System.Windows.SystemParameters.HighContrast;
            int letters=contrast?0:profile.LetterMode;
            int icons=contrast?0:profile.IconMode;
            int input=contrast?0:profile.InputMode;
            int arrow=contrast?0:profile.ArrowMode;
            LegacyIcons=MissingIcons=false;
            if(icons!=0)
            {
                foreach(var bar in bars)
                {
                    var receiver=receivers[bar];
                    if(iconReceiver!=receiver)
                    {
                        int status=api.AppearanceStatus(bar,receiver);
                        iconReceiver=status<0?IntPtr.Zero:receiver;
                        supportsIcons=status>0;
                    }
                    if(!supportsIcons)
                    {
                        LegacyIcons=iconReceiver!=IntPtr.Zero;
                        MissingIcons=!LegacyIcons;
                        icons=0;
                        break;
                    }
                }
            }
            // 沿用 v4 的无着色标记，不改变其余材质或文字位。
            int strength=style==1 && profile.AutoAcrylic ? 0xff : 100-transparency;
            int command=(labels?4:(style+1)|(strength<<8)) | (letters<<16) | (icons<<18) | (input<<20) | (arrow<<22);
            bool wasActive=Active;
            var choice=profile.Start;
            if(choice!=retryChoice)
            {
                attempts=0;
                retryChoice=null;
            }
            bool move=!api.Previous && CanMoveStart(choice);
            if(move && choice==retryChoice)
            {
                layoutRefused=refused=null;
                retryChoice=null;
            }
            byte[] packet=!api.Previous && CanStart(choice)?choice.Packet(command,move):null;
            if(choice!=refused)LegacyStart=false;
            bool all=packet!=null;
            foreach(var bar in bars)
            {
                targets[bar]=receivers[bar];
                bool applied;
                if(packet!=null)
                {
                    bool received=api.SendStart(bar,receivers[bar],client,packet,out applied);
                    // 只有确认恢复了原布局才允许重试；启动、增减按钮或动画期间的临时拒绝不会锁死本次登录。
                    if(received && !applied && move && bars.Count==1)
                    {
                        int state=api.AppearanceStatus(bar,receivers[bar]);
                        DeclineLayout(choice);
                        if(state>0 && ((state>>8)&127)!=0 && attempts<LayoutDelays.Length)
                        {
                            retryChoice=choice;
                            retryLayoutAt=unchecked(api.Ticks+LayoutDelays[attempts++]);
                        }
                        if(choice.Style!=0)
                        {
                            move=false;
                            received=api.SendStart(bar,receivers[bar],client,choice.Packet(command,false),out applied);
                        }
                    }
                    if(received)
                    {
                        all&=applied;
                        continue;
                    }
                    LegacyStart|=api.StartSupport(bar)==false;
                }
                all=false;
                // 没有文字和自定义按钮的分段只需要撤销原生接管。
                if(!api.Send(bar,receivers[bar],client,command==4?0:command))
                    return Fail(client,unchecked((int)0x80004005),NativeStage.Send,receivers.Count,bars.Count);
            }
            if(icons!=0)
            {
                // 某些副屏只有时钟，没有快捷设置组。仅在确认有该组却无法改色时报告未应用。
                foreach(var bar in bars)
                {
                    int state=api.AppearanceStatus(bar,receivers[bar]);
                    MissingIcons|=state<=0 || (state&3)==2;
                }
            }
            // 旧组件、超时及未知端点不重复移动。主动重试或 Explorer 更换后重新协商。
            if(experiment && !all && !api.Previous)refused=choice;
            AppliedStart=all?choice:null;
            StartMoved=all && move;
            // A later topology change gets its own discovery window.
            if(!wasActive || discovering)
                api.Trace(NativeStage.Ready,discovering?unchecked(api.Ticks-started):0,bars.Count,bars.Count,0);
            discovering=false;
            if(connect!=null && connect.IsCompleted) connect=null;
            reclaimed=false;
            LastError=0;
            return NativeResult.Active;
        }
    }
}
