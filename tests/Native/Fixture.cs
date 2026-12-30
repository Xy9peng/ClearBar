// 2026/12/30 16:49:00  Xy9peng  验证 v15 着色组件不会连接上一版。
// 2026/12/30 16:40:00  Xy9peng  核对 v14 独立端点及旧组件隔离。
// 2026/12/30 16:07:00  Xy9peng  验证四组颜色的合法值和 v13 端点隔离。
// 2026/12/29 17:25:46  Xy9peng  验证应用增减后的重新排列无需控制端轮询，仍遵守心跳失联时限。
// 2026/12/29 16:36:12  Xy9peng  验证新版只使用自身端点，旧通道保留给回退版本。
// 2026/12/29 16:17:14  Xy9peng  在独立诊断窗口验证图标位、非法参数和布局受阻回执。
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using ClearBar;

// Only exercises a private, hidden island in the NativeTests child we started.
// No shell windows or production component are used by this executable.
static class Fixture
{
    [DllImport("user32.dll")]
    static extern bool PostMessage(IntPtr window,uint message,IntPtr wp,IntPtr lp);
    [DllImport("user32.dll")]
    static extern bool IsWindowVisible(IntPtr window);
    [DllImport("Windows.UI.Xaml.dll",ExactSpelling=true,CharSet=CharSet.Unicode)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    static extern int InitializeXamlDiagnosticsEx(string endpoint,uint pid,string diagnostics,
        string component,Guid clsid,string data);

    // 等待隔离宿主的合成器编译完成。第一次收到准备回执不能算作已应用。
    static bool Glass(IntPtr target,IntPtr client,bool hidden=false)
    {
        var timer=Stopwatch.StartNew();
        do
        {
            FlyoutReadiness reason;
            var result=FlyoutService.Submit(target,client,4,hidden,hidden,out reason);
            if(result!=FlyoutReply.Preparing)return result==FlyoutReply.Applied;
            Thread.Sleep(15);
        }while(timer.ElapsedMilliseconds<3000);
        return false;
    }

    static bool SetPopups(Process child,IntPtr bar,bool show,string expected)
    {
        if(!PostMessage(bar,0x8000+99,new IntPtr(show?1:0),IntPtr.Zero))return false;
        var status=child.StandardOutput.ReadLineAsync();
        return status.Wait(2000) && status.Result==expected;
    }

    [STAThread]
    static int Main()
    {
        string dir=AppDomain.CurrentDomain.BaseDirectory;
        using(var client=new Form())
        using(var child=Process.Start(new ProcessStartInfo(Path.Combine(dir,"NativeTests.exe"),"--island")
        {
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true
        }))
        {
            var line=child.StandardOutput.ReadLineAsync();
            if(!line.Wait(6000) || string.IsNullOrEmpty(line.Result)) return 2;
            var ids=line.Result.Split(' ');
            var bar=new IntPtr(long.Parse(ids[0]));
            var bridge=new IntPtr(long.Parse(ids[1]));
            var overflow=new IntPtr(long.Parse(ids[2]));
            var menu=new IntPtr(long.Parse(ids[3]));
            var probe=new Probe();
            if(probe.Owner(bar)!=child.Id || probe.Owner(bridge)!=child.Id ||
                probe.Owner(menu)!=child.Id || probe.Owner(overflow)!=child.Id) return 3;
            try
            {
                int result=InitializeXamlDiagnosticsEx("VisualDiagConnection1",(uint)child.Id,null,
                    Path.Combine(dir,"Fixture.dll"),new Guid("c5c2988b-f365-4d8c-949d-d135a0a73753"),null);
                Console.WriteLine("Owned XAML diagnostics 0x{0:X8}",result);
                if(result<0) return 4;
                var transport=new FixtureTransport((uint)child.Id);
                if(probe.Content(bar)!=bridge) return 10;
                var strip=Probe.FindWindowEx(bar,IntPtr.Zero,"STATIC","ClearBar.TestBattery");
                if(strip==IntPtr.Zero || !IsWindowVisible(strip)) return 11;
                bool acknowledged=false;
                for(int attempts=0;attempts<100 && !child.HasExited;attempts++)
                {
                    var receiver=transport.Receiver(bar);
                    if(receiver!=IntPtr.Zero)
                    {
                        var trayTarget=FlyoutService.Endpoint(overflow,(uint)child.Id);
                        var menuTarget=FlyoutService.Endpoint(menu,(uint)child.Id);
                        if(trayTarget==IntPtr.Zero || menuTarget==IntPtr.Zero){Thread.Sleep(50);continue;}
                        foreach(var popup in new[]{overflow,menu})
                        {
                            string title=popup.ToInt64().ToString(System.Globalization.CultureInfo.InvariantCulture);
                            IntPtr previous=Probe.FindWindowEx(new IntPtr(-3),IntPtr.Zero,"ClearBar.Flyout.v2",title);
                            IntPtr legacy=Probe.FindWindowEx(new IntPtr(-3),IntPtr.Zero,"ClearBar.Flyout.v3",title);
                            IntPtr held=Probe.FindWindowEx(new IntPtr(-3),IntPtr.Zero,"ClearBar.Flyout.v4",title);
                            IntPtr glass=Probe.FindWindowEx(new IntPtr(-3),IntPtr.Zero,"ClearBar.Flyout.v5",title);
                            IntPtr archived=Probe.FindWindowEx(new IntPtr(-3),IntPtr.Zero,"ClearBar.Flyout.v6",title);
                            IntPtr early=Probe.FindWindowEx(new IntPtr(-3),IntPtr.Zero,"ClearBar.Flyout.v7",title);
                            IntPtr docked=Probe.FindWindowEx(new IntPtr(-3),IntPtr.Zero,"ClearBar.Flyout.v8",title);
                            IntPtr parked=Probe.FindWindowEx(new IntPtr(-3),IntPtr.Zero,"ClearBar.Flyout.v9",title);
                            IntPtr delayed=Probe.FindWindowEx(new IntPtr(-3),IntPtr.Zero,"ClearBar.Flyout.v10",title);
                            IntPtr stepped=Probe.FindWindowEx(new IntPtr(-3),IntPtr.Zero,"ClearBar.Flyout.v11",title);
                            IntPtr visibleOnly=Probe.FindWindowEx(new IntPtr(-3),IntPtr.Zero,"ClearBar.Flyout.v12",title);
                            IntPtr firstShared=Probe.FindWindowEx(new IntPtr(-3),IntPtr.Zero,"ClearBar.Flyout.v13",title);
                            IntPtr fullBlur=Probe.FindWindowEx(new IntPtr(-3),IntPtr.Zero,"ClearBar.Flyout.v14",title);
                            IntPtr fullMenu=Probe.FindWindowEx(new IntPtr(-3),IntPtr.Zero,"ClearBar.Flyout.v15",title);
                            IntPtr polledMenu=Probe.FindWindowEx(new IntPtr(-3),IntPtr.Zero,"ClearBar.Flyout.v16",title);
                            IntPtr stagedMenu=Probe.FindWindowEx(new IntPtr(-3),IntPtr.Zero,"ClearBar.Flyout.v17",title);
                            IntPtr oldBlur=Probe.FindWindowEx(new IntPtr(-3),IntPtr.Zero,"ClearBar.Flyout.v18",title);
                            IntPtr current=Probe.FindWindowEx(new IntPtr(-3),IntPtr.Zero,"ClearBar.Flyout.v19",title);
                            if(previous==IntPtr.Zero || probe.Owner(previous)!=child.Id || previous==current ||
                                legacy==IntPtr.Zero || probe.Owner(legacy)!=child.Id || legacy==current ||
                                held==IntPtr.Zero || probe.Owner(held)!=child.Id || held==current ||
                                glass==IntPtr.Zero || probe.Owner(glass)!=child.Id || glass==current ||
                                archived==IntPtr.Zero || probe.Owner(archived)!=child.Id || archived==current ||
                                early==IntPtr.Zero || probe.Owner(early)!=child.Id || early==current ||
                                docked==IntPtr.Zero || probe.Owner(docked)!=child.Id || docked==current ||
                                parked==IntPtr.Zero || probe.Owner(parked)!=child.Id || parked==current ||
                                delayed==IntPtr.Zero || probe.Owner(delayed)!=child.Id || delayed==current ||
                                stepped==IntPtr.Zero || probe.Owner(stepped)!=child.Id || stepped==current ||
                                visibleOnly==IntPtr.Zero || probe.Owner(visibleOnly)!=child.Id || visibleOnly==current ||
                                firstShared==IntPtr.Zero || probe.Owner(firstShared)!=child.Id || firstShared==current ||
                                fullBlur==IntPtr.Zero || probe.Owner(fullBlur)!=child.Id || fullBlur==current ||
                                fullMenu==IntPtr.Zero || probe.Owner(fullMenu)!=child.Id || fullMenu==current ||
                                polledMenu==IntPtr.Zero || probe.Owner(polledMenu)!=child.Id || polledMenu==current ||
                                stagedMenu==IntPtr.Zero || probe.Owner(stagedMenu)!=child.Id || stagedMenu==current ||
                                oldBlur==IntPtr.Zero || probe.Owner(oldBlur)!=child.Id || oldBlur==current || current==IntPtr.Zero ||
                                current!=FlyoutService.Endpoint(popup,(uint)child.Id))return 46;
                        }
                        Console.WriteLine("OK flyout v19 ignores v2 through v18 receivers still present");
                        if(NativeTransport.IsStartWindowOwner(0) || NativeTransport.IsStartWindowOwner((uint)child.Id))return 59;
                        Console.WriteLine("OK popup discovery rejects a non-system Start owner");
                        if(!FlyoutService.KeepAttached(0,1600,false) || !FlyoutService.KeepAttached(449,2999,true) ||
                            FlyoutService.KeepAttached(450,1600,false) || FlyoutService.KeepAttached(0,3000,true) ||
                            !FlyoutService.KeepAttached(500,1499,true) || FlyoutService.KeepAttached(500,1500,true))return 60;
                        Console.WriteLine("OK warm popup transitions skip repeated requests without starving the watchdog");
                        if(FlyoutService.RetryDelay(0)!=8 || FlyoutService.RetryDelay(95)!=8 ||
                            FlyoutService.RetryDelay(96)!=24 || FlyoutService.RetryDelay(319)!=24 ||
                            FlyoutService.RetryDelay(320)!=80)return 52;
                        Console.WriteLine("OK popup preparation retries early and returns to the discovery interval");
                        if(!FlyoutService.Initializing(FlyoutReadiness.NoSize,0) ||
                            !FlyoutService.Initializing(FlyoutReadiness.Animated,959) ||
                            FlyoutService.Initializing(FlyoutReadiness.OverlayAnimated,960) ||
                            FlyoutService.Initializing(FlyoutReadiness.Graph,0) ||
                            FlyoutService.Initializing(FlyoutReadiness.Ambiguous,1))return 47;
                        Console.WriteLine("OK only pending popup layout and animation use bounded retries");
                        if(FlyoutService.RetryHiddenMenu(false,false,30000) || FlyoutService.RetryHiddenMenu(true,true,30000) ||
                            FlyoutService.RetryHiddenMenu(true,false,7499) || !FlyoutService.RetryHiddenMenu(true,false,7500))return 61;
                        Console.WriteLine("OK only Start may retry a missing hidden receiver once after cooldown");
                        if(FlyoutService.RetryConnection(7499,0) || !FlyoutService.RetryConnection(7500,0) ||
                            !FlyoutService.RetryConnection(7742,180) || FlyoutService.RetryConnection(7500,7500) ||
                            FlyoutService.RetryConnection(29999,35000) || !FlyoutService.RetryConnection(30000,35000))
                            return 51;
                        Console.WriteLine("OK a reopened popup can reconnect after the discovery cooldown without polling a held popup");
                        foreach(int sized in new[]{0,1})
                        {
                            if(!PostMessage(bar,0x8000+98,new IntPtr(sized),IntPtr.Zero))return 48;
                            var layout=child.StandardOutput.ReadLineAsync();
                            if(!layout.Wait(2000) || layout.Result!="sized")return 49;
                            if(sized==0)
                            {
                                FlyoutReadiness reason;
                                if(FlyoutService.RequestBrush(menuTarget,client.Handle,4,out reason)!=FlyoutReply.Failed ||
                                    reason!=FlyoutReadiness.NoSize)return 50;
                            }
                        }
                        Console.WriteLine("OK empty popup layout returns a reason without changing the system brush");
                        if(FlyoutService.Inspect(trayTarget)!=FlyoutReadiness.Ready ||
                            FlyoutService.Inspect(menuTarget)!=FlyoutReadiness.Ready ||
                            FlyoutService.Inspect(receiver)!=FlyoutReadiness.Unknown)return 44;
                        if(trayTarget==menuTarget || FlyoutService.Endpoint(bar,(uint)child.Id)!=IntPtr.Zero ||
                            FlyoutService.Send(receiver,client.Handle,1) || transport.Send(bar,trayTarget,client.Handle,1) ||
                            FlyoutService.Send(trayTarget,client.Handle,6) ||
                            FlyoutService.Send(menuTarget,client.Handle,0x10000000001L))return 39;
                        if(!FlyoutService.Send(trayTarget,client.Handle,1) || !Glass(menuTarget,client.Handle) ||
                            FlyoutService.Inspect(menuTarget)!=FlyoutReadiness.InUse ||
                            !FlyoutService.Send(menuTarget,client.Handle,0) || !FlyoutService.Send(trayTarget,client.Handle,0))return 40;
                        if(FlyoutService.Inspect(menuTarget)!=FlyoutReadiness.Ready ||
                            FlyoutService.Inspect(trayTarget)!=FlyoutReadiness.Ready)return 45;
                        Console.WriteLine("OK flyout capability check is read-only, recognizes active owners and ignores taskbar");
                        Console.WriteLine("OK flyout endpoints isolate tray popup, Start menu and taskbar");
                        foreach(var popup in new[]{trayTarget,menuTarget})
                        {
                            if(!Glass(popup,client.Handle) || !FlyoutService.ParkBrush(popup,client.Handle) ||
                                FlyoutService.Inspect(popup)!=FlyoutReadiness.Ready)return 53;
                            FlyoutReadiness reopened;
                            if(FlyoutService.RequestBrush(popup,client.Handle,4,out reopened)!=FlyoutReply.Applied ||
                                !FlyoutService.Send(popup,client.Handle,0))return 54;
                        }
                        Console.WriteLine("OK both popups release on hide and reopen in one request");
                        if(!SetPopups(child,bar,false,"system") || IsWindowVisible(overflow) || IsWindowVisible(menu) ||
                            FlyoutService.Send(trayTarget,client.Handle,4) || FlyoutService.Send(menuTarget,client.Handle,4))return 55;
                        // 单次预置后立即撤销。迟到的合成回调不能让已关闭的样式重新挂上。
                        FlyoutReadiness pendingReason;
                        if(FlyoutService.Submit(menuTarget,client.Handle,4,true,true,out pendingReason)==FlyoutReply.Failed ||
                            !FlyoutService.Send(menuTarget,client.Handle,0))return 62;
                        Thread.Sleep(100);
                        if(!SetPopups(child,bar,false,"system"))return 63;
                        Console.WriteLine("OK canceled Start preparation cannot reattach after its commit");
                        // 只发一次开始菜单预置请求，之后只检查测试窗口，不再用控制端驱动编译。
                        if(!Glass(trayTarget,client.Handle,true) ||
                            FlyoutService.Submit(menuTarget,client.Handle,4,true,true,out pendingReason)==FlyoutReply.Failed)return 56;
                        Thread.Sleep(650);
                        if(!SetPopups(child,bar,false,"glass"))return 64;
                        Console.WriteLine("OK a single hidden Start request finishes without controller retries");
                        for(int n=0;n<3;n++)
                        {
                            if(!SetPopups(child,bar,true,"glass") || !SetPopups(child,bar,false,"glass"))return 57;
                        }
                        if(!FlyoutService.Send(trayTarget,client.Handle,0) || !FlyoutService.Send(menuTarget,client.Handle,0) ||
                            !SetPopups(child,bar,true,"system"))return 58;
                        Console.WriteLine("OK both hidden flyouts show glass before the first visible request and restore on disable");
                        if(!PostMessage(bar,0x8000+92,IntPtr.Zero,IntPtr.Zero)) return 18;
                        var renamed=child.StandardOutput.ReadLineAsync();
                        if(!renamed.Wait(2000) || renamed.Result!="renamed" || probe.Content(bar)!=IntPtr.Zero ||
                            !transport.HasBridge(bar) || transport.Receiver(bar)!=receiver) return 19;
                        Console.WriteLine("OK matching XAML receiver survives changed bridge title");
                        string name=bar.ToInt64().ToString(System.Globalization.CultureInfo.InvariantCulture)+"."+
                            bridge.ToInt64().ToString(System.Globalization.CultureInfo.InvariantCulture);
                        if(Probe.FindWindowEx(new IntPtr(-3),IntPtr.Zero,"ClearBar.TaskbarBrush.v15",name)!=receiver ||
                            Probe.FindWindowEx(new IntPtr(-3),IntPtr.Zero,"ClearBar.TaskbarBrush.v14",name)!=IntPtr.Zero ||
                            Probe.FindWindowEx(new IntPtr(-3),IntPtr.Zero,"ClearBar.TaskbarBrush.v13",name)!=IntPtr.Zero ||
                            Probe.FindWindowEx(new IntPtr(-3),IntPtr.Zero,"ClearBar.TaskbarBrush.v12",name)!=IntPtr.Zero ||
                            Probe.FindWindowEx(new IntPtr(-3),IntPtr.Zero,"ClearBar.TaskbarBrush.v11",name)!=IntPtr.Zero ||
                            Probe.FindWindowEx(new IntPtr(-3),IntPtr.Zero,"ClearBar.TaskbarBrush.v10",name)!=IntPtr.Zero ||
                            Probe.FindWindowEx(new IntPtr(-3),IntPtr.Zero,"ClearBar.TaskbarBrush.v9",name)!=IntPtr.Zero ||
                            Probe.FindWindowEx(new IntPtr(-3),IntPtr.Zero,"ClearBar.TaskbarBrush.v8",name)!=IntPtr.Zero ||
                            Probe.FindWindowEx(new IntPtr(-3),IntPtr.Zero,"ClearBar.TaskbarBrush.v7",name)!=IntPtr.Zero ||
                            Probe.FindWindowEx(new IntPtr(-3),IntPtr.Zero,"ClearBar.TaskbarBrush.v6",name)!=IntPtr.Zero ||
                            Probe.FindWindowEx(new IntPtr(-3),IntPtr.Zero,"ClearBar.TaskbarBrush.v5",name)!=IntPtr.Zero ||
                            Probe.FindWindowEx(new IntPtr(-3),IntPtr.Zero,"ClearBar.TaskbarBrush.v4",name)!=IntPtr.Zero ||
                            Probe.FindWindowEx(new IntPtr(-3),IntPtr.Zero,"ClearBar.TaskbarBrush.v3",name)!=IntPtr.Zero) return 20;
                        Console.WriteLine("OK fixture advertises only the v15 brush channel");
                        if(transport.StartSupport(bar)!=true) return 31;
                        Console.WriteLine("OK read-only start capability on matched v15 endpoint");
                        if(transport.AppearanceStatus(bar,receiver)!=0x43490000){return 33;}
                        Console.WriteLine("OK independent system icon capability, no owner or foreground side effects");
                        foreach(int invalid in new[]{0xff01,0x6502,0xfe02,0xff03,0x1ff04,0x30001,0xc0001,0x300001,0xc00001,0x1000001,0x40000,0x40104})
                            if(transport.Send(bar,receiver,client.Handle,invalid)) return 21;
                        Console.WriteLine("OK untinted marker restricted to acrylic");
                        bool applied;
                        byte[] start=new StartOptions(true,true,0,"").Packet(1);
                        if(transport.SendStart(bar,receiver,client.Handle,new byte[12],out applied) ||
                            !transport.SendStart(bar,receiver,client.Handle,start,out applied) || applied) return 22;
                        Console.WriteLine("OK invalid packet rejected and missing Start falls back to original island");
                        start[4]=2;
                        if(transport.SendStart(bar,receiver,client.Handle,start,out applied)) return 23;
                        Console.WriteLine("OK transparent icon rejected at native boundary");
                        foreach(int command in new[]{1,0x100004,0x800004,0x690001,0x40004,0x90001,0x60001,2|(25<<8),0xff02,2|(75<<8),3,0,0xff02})
                        {
                            uint timeout=transport.ReplyTimeout(command,transport.Shell);
                            if(timeout!=(command==(2|(25<<8))?350u:100u)) return 16;
                            if(!transport.Send(bar,receiver,client.Handle,command))
                            {
                                Console.Error.WriteLine("Island command {0} failed (timeout {1} ms)",command,timeout);
                                return 6;
                            }
                            if(!IsWindowVisible(strip) || !TaskbarGuard.Available(bar) || !TaskbarGuard.Available(bridge))
                                return 12;
                            Console.WriteLine("OK island command "+command);
                        }
                        if(transport.ReplyTimeout(2,transport.Shell+1)!=350u) return 17;
                        Console.WriteLine("OK extra time only for first acrylic initialization per shell");
                        Console.WriteLine("OK layered battery fixture visible and both parent styles unchanged");
                        if(!PostMessage(bar,0x8000+93,IntPtr.Zero,IntPtr.Zero)) return 24;
                        var ready=child.StandardOutput.ReadLineAsync();
                        if(!ready.Wait(2000) || ready.Result!="identified") return 25;
                        var packet=new StartOptions(true,true,2,"").Packet(1);
                        if(!PostMessage(bar,0x8000+95,(IntPtr)1,IntPtr.Zero))return 29;
                        var blocked=child.StandardOutput.ReadLineAsync();
                        if(!blocked.Wait(2000) || blocked.Result!="clear" ||
                            !transport.SendStart(bar,receiver,client.Handle,packet,out applied) || applied) return 30;
                        if((transport.AppearanceStatus(bar,receiver)&0x7f00)==0){return 34;}
                        if(!PostMessage(bar,0x8000+95,IntPtr.Zero,IntPtr.Zero))return 31;
                        var clear=child.StandardOutput.ReadLineAsync();
                        if(!clear.Wait(2000) || clear.Result!="clear")return 32;
                        Console.WriteLine("OK overlapping native battery window restores Start before returning");
                        if(!transport.SendStart(bar,receiver,client.Handle,packet,out applied) || !applied) return 26;
                        if((transport.AppearanceStatus(bar,receiver)&0x7f00)!=0){return 35;}
                        if(!PostMessage(bar,0x8000+94,IntPtr.Zero,IntPtr.Zero)) return 27;
                        var moved=child.StandardOutput.ReadLineAsync();
                        if(!moved.Wait(2000) || moved.Result!="changed") return 28;
                        Console.WriteLine("OK start layout and icon acknowledged across the private test processes");
                        if(!FlyoutService.Send(trayTarget,client.Handle,0x18283d0003L) ||
                            !FlyoutService.Send(menuTarget,client.Handle,0x21354d3202L))return 41;
                        var silence=Stopwatch.StartNew();
                        foreach(int change in new[]{1,0,2,3,2,1,0})
                        {
                            int add=change&1;
                            if(!PostMessage(bar,0x8000+96+(uint)(change>>1),(IntPtr)add,IntPtr.Zero))return 36;
                            var answer=child.StandardOutput.ReadLineAsync();
                            if(!answer.Wait(1800) || answer.Result==null)return 37;
                            Console.WriteLine("Layout without heartbeat "+change+" "+answer.Result+" ms");
                            if(!answer.Result.StartsWith("aligned ",StringComparison.Ordinal))return 38;
                        }
                        Console.WriteLine("OK centered and leading rows recenter without a heartbeat or an intermediate reset");
                        Thread.Sleep(Math.Max(0,5800-(int)silence.ElapsedMilliseconds));
                        if(!PostMessage(bar,0x8000+91,IntPtr.Zero,IntPtr.Zero)) return 13;
                        var idle=child.StandardOutput.ReadLineAsync();
                        if(!idle.Wait(2000) || idle.Result!="restored") return 14;
                        Console.WriteLine("OK missed heartbeat restores original brushes");
                        if(!transport.SendStart(bar,receiver,client.Handle,packet,out applied) || !applied) return 15;
                        // 失联时即使弹窗始终收起也应还原。
                        if(!SetPopups(child,bar,false,"system") || !Glass(trayTarget,client.Handle,true) ||
                            !Glass(menuTarget,client.Handle,true))return 42;
                        client.Dispose();
                        Thread.Sleep(1200);
                        acknowledged=true;
                        break;
                    }
                    if(attempts==99) return 7;
                    Thread.Sleep(50);
                }
                if(!acknowledged) return 9;
            }
            finally
            {
                if(!child.HasExited && probe.Owner(bar)==child.Id)
                    PostMessage(bar,0x10,IntPtr.Zero,IntPtr.Zero);
            }
            if(!child.WaitForExit(4000) || child.ExitCode!=0) return 8;
            Console.WriteLine("OK controller exit restores the hidden island");
            return 0;
        }
    }

    sealed class FixtureTransport : NativeTransport
    {
        readonly uint pid;
        internal FixtureTransport(uint child){pid=child;}
        internal override uint Shell {get {return pid;}}
    }
}
