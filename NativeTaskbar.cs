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
        const string Channel="ClearBar.TaskbarBrush.v3";
        static readonly Guid Component=new Guid("c5c2988b-f365-4d8c-949d-d135a0a73753");
        static readonly IntPtr MessageOnly=new IntPtr(-3);
        readonly Probe probe=new Probe();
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
        internal virtual void Report(int error){TaskbarGuard.Log("native unavailable 0x"+error.ToString("X8"));}
        internal virtual List<IntPtr> Bars() { return probe.Read(); }

        internal virtual IntPtr Receiver(IntPtr bar)
        {
            uint shell=Shell;
            IntPtr child=probe.Content(bar);
            if(shell==0 || probe.Owner(bar)!=shell || child==IntPtr.Zero || probe.Owner(child)!=shell)
                return IntPtr.Zero;
            string name=bar.ToInt64().ToString(CultureInfo.InvariantCulture)+"."+child.ToInt64().ToString(CultureInfo.InvariantCulture);
            IntPtr window=Probe.FindWindowEx(MessageOnly,IntPtr.Zero,Channel,name);
            return window!=IntPtr.Zero && probe.Owner(window)==shell?window:IntPtr.Zero;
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

        // The only entry point is Microsoft's XAML Diagnostics API. A worker can discover
        // islands but never change a brush. Only the current UI generation can request that.
        internal virtual Task<int> Connect()
        {
            uint expected=Shell;
            var done=new TaskCompletionSource<int>();
            var thread=new Thread(delegate()
            {
                try
                {
                    if(expected==0 || expected!=Shell || probe.Read().Count==0)
                    {
                        done.TrySetResult(unchecked((int)0x80070490));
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
                        using(var component=OpenComponent(Path.GetDirectoryName(Engine.Regions)))
                        {
                            if(explorer.HasExited || Shell!=expected) throw new InvalidOperationException();
                            int result=InitializeXamlDiagnosticsEx("VisualDiagConnection1",expected,null,component.Name,Component,null);
                            done.TrySetResult(result);
                        }
                    }
                }
                catch(Exception error){done.TrySetResult(error.HResult);}
            });
            thread.IsBackground=true;
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
            return done.Task;
        }
    }

    internal enum NativeResult { Waiting, Active, Fallback, Restoring }

    // All-or-nothing across displays. A timeout may have applied a brush, so track even
    // the last unacknowledged endpoint until it explicitly resets or disappears.
    internal sealed class NativeTaskbar
    {
        readonly NativeTransport api;
        readonly Dictionary<IntPtr,IntPtr> targets=new Dictionary<IntPtr,IntPtr>();
        Task<int> connect;
        uint shell;
        int started;
        bool attempted,blocked;
        internal int LastError { get; private set; }
        internal NativeTaskbar(NativeTransport transport){api=transport;}
        internal bool Active { get { return targets.Count>0; } }
        internal int Count { get { return targets.Count; } }
        internal static bool Supports(int style){return style>=0 && style<=2;}
        internal void Retry()
        {
            blocked=false;
            if(connect==null || connect.IsCompleted){attempted=false;connect=null;}
            started=Environment.TickCount;
        }

        internal bool Restore(IntPtr client)
        {
            if(!Active) return true;
            foreach(var bar in new List<IntPtr>(targets.Keys))
            {
                var receiver=targets[bar];
                if(api.Receiver(bar)!=receiver || api.Send(bar,receiver,client,0)) targets.Remove(bar);
            }
            return !Active;
        }

        NativeResult Fail(IntPtr client,int error)
        {
            LastError=error;
            if(!blocked) api.Report(error);
            blocked=true;
            return Restore(client)?NativeResult.Fallback:NativeResult.Restoring;
        }

        internal NativeResult Apply(IntPtr client,int style,int transparency)
        {
            bool labels=style==Engine.Split && Engine.LetterMode!=0;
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
                if(!attempted)
                {
                    attempted=true;
                    started=Environment.TickCount;
                    if(receivers.Count==0) connect=api.Connect();
                }
                if(connect!=null && connect.IsCompleted && connect.Result<0)
                    return Fail(client,connect.Result);
                if(unchecked(Environment.TickCount-started)>=7500) return Fail(client,258);
                return NativeResult.Waiting;
            }
            // 分段保留系统背景时仅请求文字；高对比度以系统可读性为准。
            int letters=System.Windows.SystemParameters.HighContrast?0:Engine.LetterMode;
            int command=(labels?4:(style+1)|((100-transparency)<<8)) | (letters<<16);
            foreach(var bar in bars)
            {
                targets[bar]=receivers[bar];
                if(!api.Send(bar,receivers[bar],client,command)) return Fail(client,unchecked((int)0x80004005));
            }
            // A later topology change gets its own discovery window.
            attempted=false;
            connect=null;
            LastError=0;
            return NativeResult.Active;
        }
    }
}
