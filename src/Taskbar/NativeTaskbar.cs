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
        const string Channel="ClearBar.TaskbarBrush.v4";
        static readonly Guid Component=new Guid("c5c2988b-f365-4d8c-949d-d135a0a73753");
        static readonly IntPtr MessageOnly=new IntPtr(-3);
        readonly Probe probe;
        static Task<int> pending;
        static uint pendingShell;
        static int connectedAt;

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
            Diagnostics.Native(stage,elapsed,ready,total,code);
        }
        internal virtual void Report(int error){TaskbarGuard.Log("native unavailable 0x"+error.ToString("X8"));}
        internal virtual List<IntPtr> Bars() { return probe.Read(); }

        internal virtual bool HasBridge(IntPtr bar)
        {
            uint shell=Shell;
            return shell!=0 && probe.Owner(bar)==shell && probe.HasBridge(bar);
        }

        internal virtual IntPtr Receiver(IntPtr bar)
        {
            uint shell=Shell;
            if(shell==0 || probe.Owner(bar)!=shell) return IntPtr.Zero;
            // 原生端按父子句柄发布端点。标题可能尚未设置，且第一个桥接窗口不一定有端点。
            // 只接受同一 shell 下唯一匹配的直系桥接窗口，合成取帧仍使用原有严格检查。
            IntPtr child=IntPtr.Zero,match=IntPtr.Zero;
            for(int i=0;i<16;i++)
            {
                child=Probe.FindWindowEx(bar,child,Probe.BridgeClass,null);
                if(child==IntPtr.Zero) return match;
                if(probe.Owner(child)!=shell) continue;
                string name=bar.ToInt64().ToString(CultureInfo.InvariantCulture)+"."+child.ToInt64().ToString(CultureInfo.InvariantCulture);
                IntPtr window=Probe.FindWindowEx(MessageOnly,IntPtr.Zero,Channel,name);
                if(window==IntPtr.Zero || probe.Owner(window)!=shell) continue;
                if(match!=IntPtr.Zero) return IntPtr.Zero;
                match=window;
            }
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
            if(SendMessageTimeout(receiver,0x8357,client,new IntPtr(command),0x22,ReplyTimeout(command,shell),out reply)==IntPtr.Zero
                || reply.ToInt64()!=0x4342) return false;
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
        internal bool? StartSupport(IntPtr bar)
        {
            IntPtr endpoint=Receiver(bar),reply;
            if(endpoint==IntPtr.Zero || SendMessageTimeout(endpoint,0x8358,IntPtr.Zero,IntPtr.Zero,
                0x22,100,out reply)==IntPtr.Zero)return null;
            return reply.ToInt64()==0x43425331;
        }

        // 只给已匹配的任务栏端点发送定长像素。旧组件没有确认时回到原来的 v4 材质请求。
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
                (pending.Result>=0 && unchecked((uint)(Ticks-connectedAt))<7500))){return pending;}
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
                        return;
                    }
                    using(var explorer=Process.GetProcessById((int)expected))
                    using(var me=Process.GetCurrentProcess())
                    {
                        if(explorer.SessionId!=me.SessionId ||
                           !string.Equals(explorer.MainModule.FileName,
                            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),
                            StringComparison.OrdinalIgnoreCase))
                            throw new InvalidOperationException();
                        stage=NativeStage.Open;
                        using(var component=OpenComponent(Path.GetDirectoryName(Engine.Regions)))
                        {
                            if(explorer.HasExited || Shell!=expected) throw new InvalidOperationException();
                            Trace(stage,unchecked(Ticks-start),0,0,0);
                            stage=NativeStage.Init;
                            result=InitializeXamlDiagnosticsEx("VisualDiagConnection1",expected,null,component.Name,Component,null);
                        }
                    }
                }
                catch(Exception error){result=error.HResult;}
                finally
                {
                    done.TrySetResult(result);
                    Trace(stage,unchecked(Ticks-start),0,0,result);
                }
            });
            thread.IsBackground=true;
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
            return done.Task;
        }
    }

    internal enum NativeResult { Waiting, Active, Fallback, Restoring }
    internal enum NativeStage { Verify, Open, Init, Bridge, Connect, Retry, Wait, Partial, Send, Ready, Late }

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
        bool discovering,blocked,retried;
        NativeStage? previous;
        internal int LastError { get; private set; }
        internal NativeTaskbar(NativeTransport transport){api=transport;}
        internal bool? StartSupport(IntPtr bar){return api.StartSupport(bar);}
        StartOptions refused;
        internal void DeclineStart(StartOptions choice){refused=choice;}
        internal bool CanStart(StartOptions choice)
        {
            return choice.Requested && choice!=refused && !System.Windows.SystemParameters.HighContrast;
        }
        internal StartOptions AppliedStart {get;private set;}
        internal bool StartApplied {get{return AppliedStart!=null;}}
        internal bool StartMoved {get;private set;}
        internal bool Active { get { return targets.Count>0; } }
        internal bool PollSoon { get { return discovering && unchecked(api.Ticks-started)<DiscoveryMs; } }
        internal int Count { get { return targets.Count; } }
        internal static bool Supports(int style){return style>=0 && style<=2;}
        internal void Retry()
        {
            refused=null;
            blocked=false;
            LastError=0;
            if(connect!=null && connect.IsCompleted) connect=null;
            discovering=false;
            previous=null;
            lateIndex=LateChecks.Length;
        }

        // 仅观察迟到的端点。全屏就绪前不停止合成，不重复初始化已成功或仍在进行的连接。
        internal bool LateReady()
        {
            if(!blocked || Active || lateIndex>=LateChecks.Length) return false;
            int elapsed=unchecked(api.Ticks-lateStart);
            if(elapsed<LateChecks[lateIndex]) return false;
            lateIndex++;
            if(api.Shell!=shell) return false;
            var bars=api.Bars();
            if(bars.Count==0 || !bars.TrueForAll(bar=>api.Receiver(bar)!=IntPtr.Zero)) return false;
            api.Trace(NativeStage.Late,elapsed,bars.Count,bars.Count,0);
            Retry();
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
            if(!Active){AppliedStart=null;StartMoved=false;}
            return restored;
        }

        NativeResult Fail(IntPtr client,int error,NativeStage stage,int ready,int total)
        {
            LastError=error;
            api.Trace(stage,discovering?unchecked(api.Ticks-started):0,ready,total,error);
            api.Report(error);
            blocked=true;
            if(error==258)
            {
                lateStart=api.Ticks;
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
            bool labels=style==Engine.Split && (profile.LetterMode!=0 || experiment);
            if((!Supports(style) && !labels) || transparency<0 || transparency>100 || client==IntPtr.Zero)
                throw new ArgumentOutOfRangeException();
            uint current=api.Shell;
            if(current!=shell)
            {
                if(!Restore(client)) return NativeResult.Restoring;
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
                return Restore(client)?NativeResult.Waiting:NativeResult.Restoring;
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
            if(changed && !Restore(client)) return NativeResult.Restoring;
            if(receivers.Count!=bars.Count)
            {
                if(!Restore(client)) return NativeResult.Restoring;
                return Discover(client,bars,receivers.Count);
            }
            // 分段保留系统背景时仅请求文字；高对比度以系统可读性为准。
            int letters=System.Windows.SystemParameters.HighContrast?0:profile.LetterMode;
            // v4 仅为亚克力保留独立的无着色标记，不改变其余材质或文字位。
            int strength=style==1 && profile.AutoAcrylic ? 0xff : 100-transparency;
            int command=(labels?4:(style+1)|(strength<<8)) | (letters<<16);
            bool wasActive=Active;
            byte[] packet=CanStart(profile.Start)?profile.Start.Packet(command):null;
            bool all=packet!=null;
            foreach(var bar in bars)
            {
                targets[bar]=receivers[bar];
                bool applied;
                if(packet!=null && api.SendStart(bar,receivers[bar],client,packet,out applied))
                {
                    all&=applied;
                    continue;
                }
                all=false;
                // 没有文字和自定义按钮的分段只需要撤销原生接管。
                if(!api.Send(bar,receivers[bar],client,command==4?0:command))
                    return Fail(client,unchecked((int)0x80004005),NativeStage.Send,receivers.Count,bars.Count);
            }
            // 一屏失败后不在每次心跳重复移动。用户重新应用、重新选择或 Explorer 换代后再验证。
            if(experiment && !all)DeclineStart(profile.Start);
            AppliedStart=all?profile.Start:null;
            StartMoved=all && profile.Start.Left;
            // A later topology change gets its own discovery window.
            if(!wasActive || discovering)
                api.Trace(NativeStage.Ready,discovering?unchecked(api.Ticks-started):0,bars.Count,bars.Count,0);
            discovering=false;
            if(connect!=null && connect.IsCompleted) connect=null;
            LastError=0;
            return NativeResult.Active;
        }
    }
}
