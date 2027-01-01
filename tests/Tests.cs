// 2026/12/30 17:03:00  Xy9peng  核对 .18 直升 .21、体验版升级与回滚目标。
// 2026/12/30 16:07:00  Xy9peng  回放独立输入法与箭头调色、半透明笔画及分屏重连。
// 2026/12/29 18:29:00  Xy9peng  核对 .15 正式版和 .17 候选升级到 .18，回滚只选择已发布的版本。
// 2026/12/29 17:40:26  Xy9peng  回放四边任务栏的物理坐标、分段裁剪、合成前景、媒体定位及唤醒恢复。
// 2026/12/29 16:17:14  Xy9peng  检查图标颜色的配置兼容、双屏隔离及合成路径，模拟不同代的原生端点。
// 2026/12/29 14:11:25  Xy9peng  核对 .17 版本、跨版升级与按实际正式记录回滚。
// 2026/12/28 15:06:28  Xy9peng  覆盖单屏、独立设置下断屏及恢复扩展后的首页入口。
// 2026/12/28 13:48:05  Xy9peng  验证主题迁移、拓扑布局和屏幕选择控件。
// 2026/12/28 12:52:10  Xy9peng  覆盖新旧偏好往返、逐屏规则、媒体时钟和原生路径隔离。
// 2026/12/25 12:00:21  Xy9peng  验证 .11 的公告恢复、升级重试、提交取消和固定尺寸。
// 2026/12/25 10:22:11  Xy9peng  同步 .10 发行断言及本地卸载、统计测试。
// 2026/12/25 09:43:43  Xy9peng  测试程序放入 obj，临时文件随测试程序创建，保留独立目录验包能力。
// 2026/12/24 14:09:53  Xy9peng  覆盖 .07 反馈、独立说明、材质与日志隐私边界。
// 2026/12/24 11:52:13  Xy9peng  核对版本检查时钟、节日偏好、安装包限制和 .06 程序版本。
// 2026/12/24 10:08:00  Xy9peng  验证六模式布局、偏好兼容和可选收件服务。
// 2026/12/24 09:24:02  Xy9peng  回归保护进程重复释放、登录任务注册失败和多语言提示布局。
// 2026/12/23 17:57:18  Xy9peng  核对程序资源、语言、动画边界和发布通知。
// 2026/12/23 16:41:53  Xy9peng  同步 1.0.20261223.02 产品版本及数字构建号。
// 2026/12/23 16:27:55  Xy9peng  验证新旧偏好和自动重启开关互不影响。
// 2026/12/23 16:19:17  Xy9peng  核对崩溃重试范围，禁止正常退出、关机、未知终止和连续崩溃时误重启。
// 2026/12/23 14:59:28  Xy9peng  分别核对内部构建号和面向用户的完整版本号。
// 2026/12/23 14:11:47  Xy9peng  验证分段首帧、恢复记录兼容性及保护进程归属。
// 2026/12/23 12:50:48  Xy9peng  核对独立整条版本和系统引用。
// 2026/12/23 12:02:00  Xy9peng  验证内容窗口、父窗口和两种原始区域的独立恢复。
// 2026/12/23 11:19:57  Xy9peng  可选原生 XAML 控件与控制进程中断测试。
// 2026/12/23 10:49:04  Xy9peng  构建时检查候选文件，单独运行时优先检查已发布的程序。
// 2026/12/23 10:33:11  Xy9peng  验证分段边界、实机双屏布局、控件移动和缺失保护。
// 2026/12/23 10:18:56  Xy9peng  验证双屏外观、重建、外部变更和失败恢复。
// 2026/12/23 09:53:15  Xy9peng  独立构建检查，不访问用户配置，不改任务栏。
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Windows;
using ClearBar;
using Key=System.Windows.Input.Key;
#if NATIVE_XAML
using NativeBrush=Windows.UI.Xaml.Media.SolidColorBrush;
using NativeRectangle=Windows.UI.Xaml.Shapes.Rectangle;
#endif

partial class Tests
{
    static int failures;

    /// <summary>核对条件 ok，打印名称 title 并累计失败数。无返回值。</summary>
    static void Assert(bool ok,string title)
    {
        Console.WriteLine((ok?"OK ":"FAIL ")+title);
        if(!ok)
        {
            failures++;
        }
    }

    sealed class Desktop : Probe
    {
        internal uint OwnerId=8;
        internal bool Unavailable,Unreadable,IgnoreWrite;
        internal int XamlCount,Writes;
        internal Accent[] Colors={new Accent{Mode=3},new Accent{Mode=1,Flags=7}};

        /// <summary>返回本轮可枚举的测试窗口。无参数和副作用。</summary>
        internal override List<IntPtr> Read()
        {
            return Unavailable?new List<IntPtr>():new List<IntPtr>{(IntPtr)1,(IntPtr)2};
        }

        /// <summary>返回测试窗口 window 的桌面进程编号，不访问系统。</summary>
        internal override uint Owner(IntPtr window)
        {
            return OwnerId;
        }

        /// <summary>按测试窗口 window 编号判断是否为独立背景，无副作用。</summary>
        internal override bool HasXaml(IntPtr window)
        {
            return window.ToInt32()<=XamlCount;
        }
        internal override bool HasBridge(IntPtr window){return !Unavailable;}

        /// <summary>按 write 方向交换测试窗口 window 的色值 value，累计写入次数，返回模拟调用结果。</summary>
        internal override bool Access(IntPtr window,ref Accent value,bool write)
        {
            int index=window.ToInt32()-1;
            if(!write)
            {
                value=Colors[index];
                return !Unreadable;
            }
            Writes++;
            if(!IgnoreWrite)
            {
                Colors[index]=value;
            }
            return true;
        }
    }

    /// <summary>模拟双屏生命周期，累计断言结果。无参数和返回值。</summary>
    static void CheckRecovery()
    {
        int total,xaml;
        var desktop=new Desktop{XamlCount=2};
        var recovery=new Recovery(desktop);
        var original=(Accent[])desktop.Colors.Clone();
        Assert(recovery.Apply(0,out total,out xaml)==0 && total==2 && xaml==2 && desktop.Writes==0,"XAML untouched");
        desktop.XamlCount=1;
        Assert(recovery.Apply(Engine.Split,out total,out xaml)==0 && total==2 && xaml==1 && desktop.Writes==0,
            "no whole-bar fallback reported as split material on a legacy monitor");
        desktop.Unreadable=true;
        Assert(recovery.Apply(0,out total,out xaml)==0 && desktop.Writes==0,"no write without snapshot");
        desktop.Unreadable=false;
        Assert(recovery.Apply(0,out total,out xaml)==1 && xaml==1 && desktop.Writes==1,"mixed desktop");
        desktop.XamlCount=0;
        Assert(recovery.Apply(0,out total,out xaml)==2 && desktop.Writes==2,"skip identical requests");
        Engine.AutoAcrylic=true;
        Assert(recovery.Apply(1,out total,out xaml)==2 && desktop.Colors[0].Mode==4 &&
            desktop.Colors[0].Color==0x01000000 && desktop.Colors[0].Equals(desktop.Colors[1]),
            "legacy accent keeps acrylic enabled with the minimum alpha");
        Engine.AutoAcrylic=false;
        Engine.BarTransparency=5;
        recovery.Apply(1,out total,out xaml);
        Engine.BarTransparency=90;
        Assert(recovery.Apply(1,out total,out xaml)==2 && desktop.Colors[0].Color==0x1A4D3521 && desktop.Colors[0].Equals(desktop.Colors[1]),"latest tint on both screens");
        recovery.Apply(2,out total,out xaml);
        desktop.Unavailable=true;
        Assert(recovery.Restore()==2,"enumeration gap retains originals");
        desktop.Unavailable=false;
        desktop.IgnoreWrite=true;
        Assert(recovery.Restore()==2,"restore requires readback");
        desktop.IgnoreWrite=false;
        Assert(recovery.Restore()==0 && original[0].Equals(desktop.Colors[0]) && original[1].Equals(desktop.Colors[1]),"retry restores each original");
        recovery.Apply(0,out total,out xaml);
        desktop.Colors[0]=new Accent{Mode=5};
        Assert(recovery.Restore()==0 && desktop.Colors[0].Mode==5,"respect external change");
        recovery.Apply(2,out total,out xaml);
        desktop.OwnerId++;
        int writes=desktop.Writes;
        Assert(recovery.Restore()==0 && desktop.Writes==writes,"never restore a recycled handle");
        desktop.IgnoreWrite=true;
        Assert(recovery.Apply(0,out total,out xaml)==0,"write success alone is insufficient");
    }

    /// <summary>按本机主副屏物理尺寸模拟控件位置，检查裁剪边界。无参数和返回值。</summary>
    static void CheckSegments()
    {
        CheckSplitIsolation();
        IntPtr window;
        var previous=Segments.Decode("42 8 3072 72 974 1797",out window);
        Assert(previous!=null && window.ToInt64()==42 && previous.Owner==8 && previous.Start==974,"resume previous shape");
        Assert(Segments.Decode("42 8 3072 72 10 1797",out window)==null,"reject cut over start button");
        Assert(Segments.Decode("42 8 3072 72 974 4000",out window)==null,"reject cut beyond tray");
        Assert(Segments.Decode("42 8 3072 72 974 -2147483648",out window)==null,"reject inverted range before subtraction");
        Assert(Segments.Decode("invalid",out window)==null,"ignore broken recovery record");
        const string childRecord="42 8 3072 72 974 1797 90 1 0";
        Assert(Segments.Decode(childRecord,out window)!=null,"legacy child record readable");
        Assert(Segments.Decode(childRecord+" 234",out window)!=null,"owned child record readable");
        Assert(Segments.Decode(childRecord+" 0",out window)==null && Segments.Decode(childRecord+" -2",out window)==null,
            "reject invalid controller id");
        Assert(Segments.Decode("42 0 3072 72 974 1797",out window)==null,"reject unknown owner");
        // 侧栏占用区和材料窗口保持物理宽高，留白在纵轴；故意使用负屏幕坐标。
        var side=new Segments.Layout{Width=72,Height=1600,Left=-72,Top=-60,Content=(IntPtr)17,Owner=7};
        side.Add("Taskbar.TaskbarFrameAutomationPeer",new Rect(0,0,72,1600));
        side.Add("StartButton",new Rect(0,4,72,72));
        side.Add("Taskbar.TaskListButtonAutomationPeer",new Rect(0,680,72,240));
        side.Add("TrayNotifyWnd",new Rect(0,1360,72,240));
        Assert(side.FindGap(true) && side.Start==148 && side.End==608 && side.SecondStart==992 && side.SecondEnd==1288,
            "vertical 150 percent bar protects Start, centered apps and tray");
        var verticalRecord=Segments.Decode("42 7 72 1600 148 608 17 1 0 992 1288 234",out window);
        Assert(verticalRecord!=null && verticalRecord.SecondEnd==1288 && window==(IntPtr)42 &&
            Segments.Decode("42 7 72 1600 148 608 17 1 0 992 1610 234",out window)==null,
            "vertical restore accepts only gaps inside the original height");
        foreach(bool square in new[]{false,true})
        {
            side.Square=square;
            IntPtr region=side.Region(true);
            try
            {
                Assert(region!=IntPtr.Zero && PtInRegion(region,36,38) && !PtInRegion(region,36,300) &&
                    PtInRegion(region,36,800) && !PtInRegion(region,36,1100) && PtInRegion(region,36,1400),
                    "side bar clips only the two vertical gaps "+square);
            }
            finally{if(region!=IntPtr.Zero)DeleteObject(region);}
        }
        var glass=new Dictionary<IntPtr,Segments.Layout>{{(IntPtr)42,side}};
        Assert(GapMaterial.SplitClip(glass,(IntPtr)42,side,-72,-60)==side &&
            GapMaterial.SplitClip(glass,(IntPtr)42,side,0,-60)==null,"vertical clip checks physical position");
        var topMedia=Motion.Fit(72,1600,100,50,100,0);
        var bottomMedia=Motion.Fit(72,1600,100,50,100,100);
        Assert(topMedia.Top==0 && topMedia.Width==72 && topMedia.Height==36 && bottomMedia.Bottom==1600,
            "vertical media stays upright and follows position along the bar");
        var main=new Segments.Layout{Width=3072,Height=72};
        main.Add("Taskbar.TaskbarFrameAutomationPeer",new Rect(0,0,3072,72));
        main.Add("Windows.UI.Input.InputSite.WindowClass",new Rect(0,0,2048,48));
        main.Add("Taskbar.TaskListButtonAutomationPeer",new Rect(836,0,66,72));
        Assert(!main.FindGap(),"missing tray blocks clipping");
        main.Add("TrayNotifyWnd",new Rect(2607,0,465,72));
        main.Add("ArgusTaskbarMonitor",new Rect(1869,0,732,72));
        Assert(main.FindGap() && main.Start==974 && main.End==1797,"keep monitor and tray at 150 percent");
        main.Add("Taskbar.TaskListButtonAutomationPeer",new Rect(902,0,66,72));
        Assert(main.FindGap() && main.Start==1040,"new app shifts left edge");
        main.Add("custom",new Rect(940,0,920,72));
        Assert(!main.FindGap(),"overlapping controls block clipping");
        var second=new Segments.Layout{Width=1920,Height=48};
        second.Add("SystemTray.OmniButton",new Rect(1826,0,78,48));
        second.Add("Taskbar.TaskListButtonAutomationPeer",new Rect(557,0,44,48));
        Assert(!second.FindGap(),"missing taskbar frame");
        second.Add("Taskbar.TaskbarFrameAutomationPeer",new Rect(0,0,1920,48));
        Assert(second.FindGap() && second.Start==649 && second.End==1778,"secondary 100 percent");
        second.Add("unknown",new Rect(1150.5,0,59.2,48));
        Assert(second.FindGap() && second.Start==1258 && second.End==1778,"round outward around unknown controls");
        var trio=new Segments.Layout{Width=1920,Height=48};
        trio.Add("Taskbar.TaskbarFrameAutomationPeer",new Rect(0,0,1920,48));
        trio.Add("Taskbar.TaskListButtonAutomationPeer",new Rect(840,0,240,48));
        trio.Add("TrayNotifyWnd",new Rect(1660,0,260,48));
        Assert(!trio.FindGap(true),"unverified start cannot trigger three islands");
        trio.Add("StartButton",new Rect(4,0,48,48));
        Assert(trio.FindGap(true) && trio.Start==100 && trio.End==792 && trio.SecondStart==1128 &&
            trio.SecondEnd==1612 && trio.ContainsGap(300) && trio.ContainsGap(1400) &&
            !trio.ContainsGap(41) && !trio.ContainsGap(906) && !trio.ContainsGap(1720),
            "three islands protect start, centered apps and tray");
        trio.Add("battery",new Rect(1390,0,70,48));
        Assert(trio.FindGap(true) && !trio.ContainsGap(1400) && !trio.ContainsGap(1464),"unknown monitor keeps a margin");
        Assert(trio.FindGap() && trio.SecondStart==0 && trio.SecondEnd==0,"disabled layout uses one gap");
        Assert(Segments.Decode(childRecord+" 1700 2222 11",out window)==null &&
            Segments.Decode(childRecord+" 2147483647 2222 11",out window)==null &&
            Segments.Decode(childRecord+" 2000 2120 11",out window)==null,"invalid second cut cannot be restored");
        var thin=new Segments.Layout{Width=1920,Height=2};
        thin.Add("Taskbar.TaskbarFrameAutomationPeer",new Rect(0,0,1920,2));
        thin.Add("Taskbar.TaskListButtonAutomationPeer",new Rect(0,0,60,2));
        thin.Add("TrayNotifyWnd",new Rect(1800,0,120,2));
        Assert(!thin.FindGap(),"ignore collapsed taskbar");
    }

    // 只验证屏幕选择和过期布局拒绝，不使用真实任务栏句柄。
    static void CheckSplitIsolation()
    {
        IntPtr first=(IntPtr)1,second=(IntPtr)2;
        var a=new Segments.Layout{Owner=7,Content=(IntPtr)11,Width=1920,Height=48,Top=1032};
        var b=new Segments.Layout{Owner=7,Content=(IntPtr)12,Width=2560,Height=72,Left=-2560,Top=1368};
        var left=new Segments.Layout{Owner=a.Owner,Content=a.Content,Width=a.Width,Height=a.Height,
            Left=a.Left,Top=a.Top,Start=900,End=1600};
        var right=new Segments.Layout{Owner=b.Owner,Content=b.Content,Width=b.Width,Height=b.Height,
            Left=b.Left,Top=b.Top,Start=1240,End=2200};
        var scan=new Dictionary<IntPtr,Segments.Layout>{{first,left},{second,null}};
        Func<bool> primary=()=>GapMaterial.SplitClip(scan,first,a,a.Left,a.Top)==left;
        Func<bool> secondary=()=>GapMaterial.SplitClip(scan,second,b,b.Left,b.Top)==right;
        Assert(primary() && !secondary(),"glass split keeps one screen when another has no gap");
        scan.Remove(second);
        Assert(primary() && !secondary(),"glass split keeps one screen during missing secondary scan");
        scan[second]=right;
        Assert(primary() && secondary(),"glass split resumes valid secondary with negative desktop origin");
        b.Width++;
        Assert(primary() && !secondary(),"glass split rejects stale width only on changed screen");
        b.Width--;
        b.Height++;
        Assert(primary() && !secondary(),"glass split rejects stale height");
        b.Height--;
        b.Top++;
        Assert(primary() && !secondary(),"glass split rejects same-size taskbar moved after scan");
        b.Top--;
        b.Owner++;
        Assert(primary() && !secondary(),"glass split rejects previous Explorer");
        b.Owner--;
        b.Content=(IntPtr)13;
        Assert(primary() && !secondary(),"glass split rejects replaced taskbar content");
        b.Content=right.Content;
        right.End=right.Start+1;
        Assert(primary() && !secondary(),"glass split rejects collapsed gap before drawing");
        right.End=2200;
        scan[first]=null;
        Assert(!primary() && secondary(),"glass split isolates a primary failure too");
        scan[first]=left;
        Assert(primary() && secondary() && GapMaterial.SplitClip(null,first,a,0,1032)==null,
            "glass split recovers after rescan and ignores missing input");
    }

#if NATIVE_XAML
    /// <summary>处理测试线程的消息直到 condition 为真或超时。返回条件最终结果，不访问任务栏。</summary>
    static bool PumpUntil(Func<bool> condition)
    {
        var timer=System.Diagnostics.Stopwatch.StartNew();
        while(!condition() && timer.ElapsedMilliseconds<2000)
        {
            System.Windows.Forms.Application.DoEvents();
            System.Threading.Thread.Sleep(5);
        }
        return condition();
    }

    sealed class TestWindows : Probe
    {
        internal IntPtr Window,Child;
        internal bool Missing;

        /// <summary>读取测试父窗口 window 的内容子窗口句柄，返回值不访问桌面，无副作用。</summary>
        internal override IntPtr Content(IntPtr window)
        {
            return window==Window?Child:IntPtr.Zero;
        }

        /// <summary>按 Missing 模拟一次任务栏暂不可见，返回本进程唯一的隐藏测试窗口。不读取桌面，无参数。</summary>
        internal override List<IntPtr> Read()
        {
            return Missing?new List<IntPtr>():new List<IntPtr>{Window};
        }
    }

    /// <summary>在隐藏测试窗口上模拟分段中断、记录被占用和枚举恢复。仅写入独立临时文件，无参数和返回值。</summary>
    static void CheckRegionRecovery()
    {
        string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ClearBar-"+Guid.NewGuid().ToString("N")+".txt");
        try
        {
            using(var form=new System.Windows.Forms.Form())
            {
                form.FormBorderStyle=System.Windows.Forms.FormBorderStyle.None;
                form.ClientSize=new System.Drawing.Size(1280,120);
                form.Region=new System.Drawing.Region(new System.Drawing.Rectangle(0,0,1280,120));
                var child=new System.Windows.Forms.Panel{Bounds=new System.Drawing.Rectangle(0,0,1280,120)};
                form.Controls.Add(child);
                var probe=new TestWindows{Window=form.Handle,Child=child.Handle};
                var gap=new Segments.Layout{Content=child.Handle,Owner=probe.Owner(form.Handle),Width=1280,Height=120,Start=300,End=860};
                var scan=new Dictionary<IntPtr,Segments.Layout>{{form.Handle,gap}};
                int failed;
                var active=new Segments(probe,path);
                Assert(active.Update(scan,out failed)==1 && failed==0 && File.Exists(path),"region saved for owned test window");
                string record=File.ReadAllText(path);
                IntPtr recorded;
                var restored=Segments.Decode(record.Trim(),out recorded);
                Assert(restored!=null && restored.NoRegion && restored.Content==child.Handle && recorded==form.Handle,"child region tracks original unset state");
                Assert(Segments.Decode("42 8 3072 72 974 1797 42 1 0",out recorded)==null,"reject parent as its own child");
                Assert(Segments.Decode("42 8 3072 72 974 1797 90 9 0",out recorded)==null,"reject invalid restoration flag");
                // 模拟上一实例留下的保护进程，必须原样保留新实例的记录。
                var previous=new Segments(probe,path,System.Diagnostics.Process.GetCurrentProcess().Id+1);
                previous.Update(null,out failed);
                Assert(failed==1 && File.ReadAllText(path)==record,"unrelated guard leaves child record intact");
                // 丢弃原管理对象，保留窗口和记录，验证重新启动时的恢复。
                var restart=new Segments(probe,path);
                using(var locked=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.None))
                {
                    restart.Update(null,out failed);
                    Assert(failed==1,"locked recovery file blocks new changes");
                }
                probe.Missing=true;
                restart.Update(null,out failed);
                Assert(failed==1 && File.ReadAllText(path)==record,"missing enumeration preserves journal");
                restart.Update(scan,out failed);
                Assert(failed==1 && File.ReadAllText(path)==record,"stale scan cannot clear pending restore");
                probe.Missing=false;
                restart.Update(null,out failed);
                Assert(failed==0 && !File.Exists(path),"restored after enumeration resumes");
                Assert(restart.Update(scan,out failed)==1 && failed==0,"original region can be reused");
                restart.Update(null,out failed);
                Assert(failed==0 && !File.Exists(path),"second cycle clears only the test journal");
                foreach(bool square in new[]{false,true})
                {
                    var areas=new Segments.Layout{Content=child.Handle,Owner=probe.Owner(form.Handle),Width=1280,Height=120,
                        Start=172,End=455,SecondStart=812,SecondEnd=1080,Square=square};
                    scan[form.Handle]=areas;
                    Assert(restart.Update(scan,out failed)==1 && failed==0,"owned window accepts two gaps");
                    var loaded=Segments.Decode(File.ReadAllText(path).Trim(),out recorded);
                    Assert(loaded!=null && loaded.SecondStart==812 && loaded.SecondEnd==1080 &&
                        loaded.Square==square,"two gap journal preserves shape");
                    var restoredGuard=new Segments(probe,path,System.Diagnostics.Process.GetCurrentProcess().Id);
                    restoredGuard.Update(null,out failed);
                    Assert(failed==0 && !File.Exists(path),"same controller recovers three islands");
                    restart=new Segments(probe,path);
                }
                scan[form.Handle]=gap;
                child.Region=new System.Drawing.Region(new System.Drawing.Rectangle(0,0,1280,120));
                gap.Square=true;
                Assert(restart.Update(scan,out failed)==1 && !gap.NoRegion,"square mode preserves original rectangle");
                // 加入鼠标尖端的一个原生像素，重启仍应能够识别和还原。
                var tip=new System.Drawing.Region(new System.Drawing.Rectangle(0,0,1280,120));
                tip.Exclude(new System.Drawing.Rectangle(300,0,560,120));
                tip.Union(new System.Drawing.Rectangle(500,50,1,1));
                child.Region=tip;
                var next=new Segments(probe,path);
                next.Update(null,out failed);
                Assert(failed==0 && !File.Exists(path),"square mode restores after restart");
                Assert(next.Update(scan,out failed)==1 && !gap.NoRegion,"recover input point after restart");
                var larger=tip.Clone();
                larger.Union(new System.Drawing.Rectangle(501,50,1,1));
                child.Region=larger;
                next.Update(null,out failed);
                Assert(next.Update(scan,out failed)==0,"preserve unrelated two-pixel customization");
                child.Region=null;
                gap.Content=form.Handle;
                scan[form.Handle]=gap;
                Assert(next.Update(scan,out failed)==0 && !File.Exists(path),"never clip taskbar parent on invalid scan");
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [ComImport,Guid("3cbcf1bf-2f76-4e9c-96ab-e84b37972554"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDesktopWindowXamlSourceNative
    {
        /// <summary>将测试宿主关联到本进程的父窗口 parent。无返回值。</summary>
        void AttachToWindow(IntPtr parent);
        IntPtr WindowHandle { get; }
    }

    /// <summary>为隐藏的控件测试窗口 window 设置 x、y、width、height 及重绘标志 redraw。返回是否成功。</summary>
    [DllImport("user32.dll")]
    static extern bool MoveWindow(IntPtr window,int x,int y,int width,int height,bool redraw);

    /// <summary>渲染本进程的原生控件 grid，返回 240 × 48 逻辑单位对应的 BGRA 物理像素。仅在已关联窗口的 XAML 宿主上调用。</summary>
    static byte[] Pixels(Windows.UI.Xaml.Controls.Grid grid)
    {
        var image=new Windows.UI.Xaml.Media.Imaging.RenderTargetBitmap();
        var render=image.RenderAsync(grid,240,48);
        if(!PumpUntil(()=>render.Status!=Windows.Foundation.AsyncStatus.Started))
        {
            throw new TimeoutException("XAML render");
        }
        render.GetResults();
        var read=image.GetPixelsAsync();
        if(!PumpUntil(()=>read.Status!=Windows.Foundation.AsyncStatus.Started))
        {
            throw new TimeoutException("XAML pixels");
        }
        var buffer=read.GetResults();
        var bytes=new byte[buffer.Length];
        using(var reader=Windows.Storage.Streams.DataReader.FromBuffer(buffer))
        {
            reader.ReadBytes(bytes);
        }
        return bytes;
    }

    /// <summary>在原生宿主 grid 的画刷 effect 后放置红蓝色块。比较分界线及远端的真实色差，检查浓淡往返，无返回值。</summary>
    static void CheckAcrylic(Windows.UI.Xaml.Controls.Grid grid,XamlAppearance effect)
    {
        var red=new NativeRectangle{Width=120,HorizontalAlignment=Windows.UI.Xaml.HorizontalAlignment.Left,Fill=new NativeBrush(Windows.UI.Colors.Red)};
        var blue=new NativeRectangle{Width=120,HorizontalAlignment=Windows.UI.Xaml.HorizontalAlignment.Right,Fill=new NativeBrush(Windows.UI.Colors.Blue)};
        grid.Children.Insert(0,red);
        grid.Children.Insert(1,blue);
        try
        {
            grid.UpdateLayout();
            int width=(int)Math.Round(240*grid.XamlRoot.RasterizationScale);
            int height=(int)Math.Round(48*grid.XamlRoot.RasterizationScale);
            int middle=4*((height/4)*width+width/2);
            var contrast=new int[3];
            int[] steps={20,85,20};
            for(int i=0;i<steps.Length;i++)
            {
                // 等待原生材质的过渡完成，避免把切换前一帧当成测量值。
                bool applied=effect.Apply(1,steps[i]/100.0);
                var elapsed=System.Diagnostics.Stopwatch.StartNew();
                PumpUntil(()=>elapsed.ElapsedMilliseconds>=350);
                var frame=Pixels(grid);
                // BGRA 中红色位于偏移 2，蓝色为 0。对称取样，计算两侧红蓝通道差。
                int near=frame[middle-12+2]-frame[middle+12+2]+frame[middle+12]-frame[middle-12];
                int far=frame[middle-width+2]-frame[middle+width+2]+frame[middle+width]-frame[middle-width];
                contrast[i]=far;
                Assert(applied && far>40 && Math.Abs(near)*2<far,
                    "XAML acrylic tint "+steps[i]+"% near="+near+" far="+far+" (requires live blur)");
            }
            Assert(contrast[0]>contrast[1]+60 && contrast[2]>contrast[1]+60,"XAML tint changes rendered contrast in both directions");
        }
        finally
        {
            grid.Children.Remove(red);
            grid.Children.Remove(blue);
        }
    }

    /// <summary>在 grid 中逐列记录中央水平线最前方被命中的控件，返回 240 个对象用于比较。不发送鼠标输入。</summary>
    static Windows.UI.Xaml.UIElement[] HitMap(Windows.UI.Xaml.Controls.Grid grid)
    {
        var result=new Windows.UI.Xaml.UIElement[240];
        for(int x=0;x<result.Length;x++)
        {
            var point=new Windows.Foundation.Point(x+0.5,24);
            var elements=Windows.UI.Xaml.Media.VisualTreeHelper.FindElementsInHostCoordinates(point,grid);
            result[x]=System.Linq.Enumerable.FirstOrDefault(elements);
        }
        return result;
    }

    /// <summary>用本进程隐藏窗口检验像素、命中范围和资源释放。无参数和返回值，不覆盖任何桌面区域。</summary>
    static void CheckPixels()
    {
        using(var form=new System.Windows.Forms.Form())
        using(var source=new Windows.UI.Xaml.Hosting.DesktopWindowXamlSource())
        {
            var native=(IDesktopWindowXamlSourceNative)(object)source;
            native.AttachToWindow(form.Handle);
            var grid=new Windows.UI.Xaml.Controls.Grid{Width=240,Height=48};
            var back=new NativeRectangle{Fill=new NativeBrush(Windows.UI.Colors.Blue)};
            var front=new NativeRectangle{Width=20,Height=20,Fill=new NativeBrush(Windows.UI.Colors.White)};
            var edge=new NativeRectangle{Height=1,VerticalAlignment=Windows.UI.Xaml.VerticalAlignment.Top,Fill=new NativeBrush(Windows.UI.Colors.Red)};
            grid.Children.Add(back);
            grid.Children.Add(edge);
            grid.Children.Add(front);
            source.Content=grid;
            // 子窗口尺寸和渲染缓冲区采用物理像素，XAML 布局与命中坐标使用逻辑单位。
            double scale=grid.XamlRoot.RasterizationScale;
            int width=(int)Math.Round(240*scale),height=(int)Math.Round(48*scale);
            if(!MoveWindow(native.WindowHandle,0,0,width,height,true))
            {
                throw new InvalidOperationException("XAML host size");
            }
            grid.Measure(new Windows.Foundation.Size(240,48));
            grid.Arrange(new Windows.Foundation.Rect(0,0,240,48));
            grid.UpdateLayout();
            if(!PumpUntil(()=>grid.IsLoaded))
            {
                throw new TimeoutException("XAML host load");
            }
            var baseline=Pixels(grid);
            var hits=HitMap(grid);
            int middle=4*((height/2)*width+width/2);
            int sample=4*width*(height/4);
            Assert(baseline.Length==4*width*height && hits[40]==back && hits[120]==front &&
                BitConverter.ToUInt32(baseline,0)==0xFFFF0000 && BitConverter.ToUInt32(baseline,sample)==0xFF0000FF,"XAML pixel baseline and hit targets");
            using(var effect=new XamlAppearance(back,edge,null))
            {
                Assert(effect.Apply(0,0),"XAML clear commit");
                var clear=Pixels(grid);
                int transparent=0,white=0;
                for(int i=3;i<clear.Length;i+=4)
                {
                    if(clear[i]==0)
                    {
                        transparent++;
                    }
                    else if(BitConverter.ToUInt32(clear,i-3)==0xFFFFFFFF)
                    {
                        white++;
                    }
                }
                int side=(int)Math.Round(20*scale);
                Assert(transparent==width*height-side*side && white==side*side && BitConverter.ToUInt32(clear,middle)==0xFFFFFFFF,
                    "XAML "+transparent+" transparent pixels and "+white+" white foreground pixels");
                Assert(System.Linq.Enumerable.SequenceEqual(hits,HitMap(grid)),"XAML clear same 240 hit targets");
                Assert(effect.Apply(2,0),"XAML dark commit");
                Assert(System.Linq.Enumerable.SequenceEqual(hits,HitMap(grid)),"XAML dark same 240 hit targets");
                var dark=Pixels(grid);
                Assert(BitConverter.ToUInt32(dark,sample)==0xFF18283D && BitConverter.ToUInt32(dark,middle)==0xFFFFFFFF,"XAML dark pixel and white foreground");
                var split=new Segments.Layout{Width=240,Height=48,Start=60,End=180};
                Assert(effect.Apply(Engine.Split,0,split),"XAML split brush commit");
                var band=Pixels(grid);
                Assert(band[middle-4*(width/6)+3]==0 && band[middle+4*(width/6)+3]==0 && band[middle-4*(width/3)+3]==255 &&
                    band[middle+4*(width/3)+3]==255 && band[middle+3]==255,"XAML split gap with intact foreground");
                Assert(System.Linq.Enumerable.SequenceEqual(hits,HitMap(grid)),"XAML split same 240 hit targets");
                Assert(effect.Apply(1,0.2) && System.Linq.Enumerable.SequenceEqual(hits,HitMap(grid)),"XAML acrylic same 240 hit targets");
                CheckAcrylic(grid,effect);
                Assert(effect.Restore() && System.Linq.Enumerable.SequenceEqual(baseline,Pixels(grid)),"XAML restores all "+(width*height)+" pixels");
                Assert(effect.Apply(2,0),"XAML before unload");
                source.Content=null;
                Assert(PumpUntil(()=>!effect.Applied) && ((NativeBrush)back.Fill).Color==Windows.UI.Colors.Blue,"XAML unload restores and detaches");
            }
        }
    }

    /// <summary>为本机原生 XAML 控件测试延迟初始化、画刷复用及恢复。仅创建进程内的宿主，不显示窗口，无参数和返回值。</summary>
    static void CheckNativeXaml()
    {
        using(var manager=Windows.UI.Xaml.Hosting.WindowsXamlManager.InitializeForCurrentThread())
        using(var first=new Windows.UI.Xaml.Hosting.DesktopWindowXamlSource())
        using(var second=new Windows.UI.Xaml.Hosting.DesktopWindowXamlSource())
        {
            CheckRegionRecovery();
            CheckPixels();
            var blue=new NativeBrush(Windows.UI.Colors.Blue);
            var green=new NativeBrush(Windows.UI.Colors.Green);
            var white=new NativeBrush(Windows.UI.Colors.White);
            var back=new NativeRectangle();
            var edge=new NativeRectangle();
            var other=new NativeRectangle{Fill=green};
            var grid=new Windows.UI.Xaml.Controls.Grid();
            grid.Children.Add(back);
            grid.Children.Add(edge);
            first.Content=grid;
            second.Content=other;
            bool rejected=false;
            try
            {
                using(var invalid=new XamlAppearance(back,other,null))
                {
                    invalid.Apply(2,0);
                }
            }
            catch(ArgumentException) { rejected=true; }
            Assert(rejected && other.Fill==green,"XAML reject cross-host border");
            using(var primary=new XamlAppearance(back,edge,null))
            using(var secondary=new XamlAppearance(other,null,null))
            {
                Assert(!primary.Apply(0,0) && !primary.Applied,"XAML no write before initialization");
                back.Fill=blue;
                Assert(back.Fill==blue && !primary.Apply(2,0) && back.Fill==blue,"XAML wait for border, keep latest request");
                edge.Fill=white;
                Assert(primary.Applied && ((NativeBrush)back.Fill).Color==Windows.UI.Color.FromArgb(255,24,40,61),"XAML dark after last ready");
                Assert(((NativeBrush)edge.Fill).Color.A==0 && other.Fill==green,"XAML separate border and other host");
                Assert(secondary.Apply(0,0) && ((NativeBrush)other.Fill).Color.A==0 && other.IsHitTestVisible,"XAML clear preserves hit test flag");
                Assert(primary.Apply(1,0.6),"XAML acrylic");
                var brush=back.Fill as Windows.UI.Xaml.Media.AcrylicBrush;
                bool continuous=brush!=null;
                for(int i=0;i<=100;i++)
                {
                    double opacity=1-i/100.0;
                    continuous&=primary.Apply(1,opacity) && brush!=null && back.Fill==brush && Math.Abs(brush.TintOpacity-opacity)<0.0001;
                }
                Assert(continuous,"XAML 101 live tint updates reuse brush");
                Assert(back.ReadLocalValue(NativeRectangle.FillProperty)==blue && edge.ReadLocalValue(NativeRectangle.FillProperty)==white,"XAML base values intact");
                // 控件换主题时允许基值更新，退出后应恢复最新值而非接管前的旧颜色。
                back.Fill=green;
                edge.Fill=blue;
                Assert(primary.Restore() && back.Fill==green && edge.Fill==blue && secondary.Applied,"XAML restore updated theme on one host");
                Assert(secondary.Restore() && other.Fill==green && secondary.Restore(),"XAML independent idempotent restore");
                Assert(primary.Apply(0,0) && primary.Apply(2,0) && !primary.Apply(Engine.Split,0) && primary.Applied,"XAML switch and reject invalid request");
            }
            Assert(back.Fill==green && edge.Fill==blue,"XAML dispose restores both objects");
            back.ClearValue(NativeRectangle.FillProperty);
            using(var cancelled=new XamlAppearance(back,edge,null))
            {
                Assert(!cancelled.Apply(0,0) && cancelled.Restore(),"XAML cancel pending");
                back.Fill=white;
                Assert(!cancelled.Applied && back.Fill==white,"XAML late initialization after cancel is harmless");
            }
            // 样式继承的值必须保持 UnsetValue，不能被恢复成一个永久的本地值。
            var style=new Windows.UI.Xaml.Style(typeof(NativeRectangle));
            style.Setters.Add(new Windows.UI.Xaml.Setter(NativeRectangle.FillProperty,blue));
            other.ClearValue(NativeRectangle.FillProperty);
            other.Style=style;
            using(var inherited=new XamlAppearance(other,null,null))
            {
                Assert(inherited.Apply(0,0) && inherited.Restore() && other.Fill==blue &&
                    other.ReadLocalValue(NativeRectangle.FillProperty)==Windows.UI.Xaml.DependencyProperty.UnsetValue,"XAML inherited style remains inherited");
            }
            // 通过属性绑定改变基值，退出后再改一次，确认没有用一支固定的刷子取代绑定表达式。
            var binding=new Windows.UI.Xaml.Data.Binding
            {
                Source=other,
                Path=new Windows.UI.Xaml.PropertyPath("Fill"),
                Mode=Windows.UI.Xaml.Data.BindingMode.OneWay
            };
            back.SetBinding(NativeRectangle.FillProperty,binding);
            using(var bound=new XamlAppearance(back,edge,null))
            {
                Assert(back.Fill==blue && bound.Apply(0,0),"XAML bound brush before takeover");
                other.Fill=green;
                Assert(bound.Restore() && PumpUntil(()=>back.Fill==green),"XAML restore binding changed while active");
                other.Fill=white;
                Assert(PumpUntil(()=>back.Fill==white),"XAML binding still receives later updates");
            }
            // 子进程只等待标准输入关闭，直接结束且不发清理通知。父进程继续持有真实 XAML 对象。
            var start=new System.Diagnostics.ProcessStartInfo(Assembly.GetExecutingAssembly().Location,"--test-owner");
            start.UseShellExecute=false;
            start.CreateNoWindow=true;
            start.RedirectStandardInput=true;
            using(var owner=System.Diagnostics.Process.Start(start))
            using(var watched=new XamlAppearance(back,edge,owner))
            {
                Assert(watched.Apply(1,0.5) && watched.Applied,"XAML controller alive");
                owner.StandardInput.Close();
                Assert(PumpUntil(()=>owner.HasExited && !watched.Applied) && owner.ExitCode==37 && back.Fill==white && edge.Fill==blue,
                    "XAML controller exit restores on UI thread");
                Assert(!watched.Apply(2,0),"XAML exited owner blocks further writes");
            }
            first.Content=null;
            second.Content=null;
        }
        System.Windows.Forms.Application.DoEvents();
    }
#endif

    // 在已知底色上生成彩色图标的亚像素边界。换底后也必须接近原图，不能只检查同底色的回放。
    static void CheckColorEdges()
    {
        foreach(int width in new[]{1920,2560,3840})
        {
            int height=width==1920?48:width==2560?60:96;
            int[] data=new int[width*height],hist=new int[256];
            foreach(int mid in new[]{33,235})
            {
                for(int i=0;i<data.Length;i++) data[i]=mid*0x010101;
                int offset=width*10;
                for(int channel=0;channel<3;channel++)
                {
                    for(int a=0;a<256;a++)
                    {
                        int bg=(mid*(255-a)+127)/255;
                        data[offset+channel*width+a]=bg*0x010101+(a<<(channel*8));
                    }
                }
                Assert(BarImage.Separate(data,width,height,hist),"RGB ramp accepted "+width);
                int largest=0,step=0,delta=0;
                bool valid=true;
                for(int channel=0;channel<3;channel++)
                {
                    int previous=0;
                    for(int a=0;a<256;a++)
                    {
                        int p=data[offset+channel*width+a],alpha=(int)((uint)p>>24);
                        largest=Math.Max(largest,Math.Abs(alpha-a));
                        step=Math.Max(step,Math.Abs(alpha-previous));
                        valid&=alpha>=previous;
                        previous=alpha;
                        for(int c=0;c<3;c++)
                        {
                            int value=(p>>(c*8))&255,refValue=c==channel?a:0;
                            valid&=value<=alpha;
                            delta=Math.Max(delta,Math.Max(Math.Abs(value-refValue),
                                Math.Abs(value+255-alpha-(refValue+255-a))));
                        }
                    }
                }
                Console.WriteLine("RGB {0}x{1} mid={2} alpha40/41={3}/{4} maxStep={5} maxDelta={6}",
                    width,height,mid,(uint)data[offset+40]>>24,(uint)data[offset+41]>>24,step,delta);
                Assert(valid && largest<=4 && step<=5 && delta<=4,"continuous premultiplied RGB over black and white "+width+" "+mid);
            }
        }
    }

    // 非饱和品牌色没有 0/255 通道。色块中心不能透底，四条边必须按同一比例过渡。
    static void CheckSolidIcons()
    {
        const int w=1920,h=48;
        foreach(int mid in new[]{33,235})
        {
            int[] data=new int[w*h];
            for(int i=0;i<data.Length;i++) data[i]=mid*0x010101;
            int center=w*22+880,ink=0x3676C2;
            for(int y=-6;y<=6;y++)
                for(int x=-6;x<=6;x++) data[center+y*w+x]=ink;
            foreach(int step in new[]{1,-1,w,-w})
                data[center+7*step]=((54+mid+1)/2<<16)|((118+mid+1)/2<<8)|((194+mid+1)/2);
            Assert(BarImage.Separate(data,w,h,new int[256]) && data[center]==(ink|unchecked((int)0xff000000)),
                "opaque muted icon center "+mid);
            foreach(int step in new[]{1,-1,w,-w})
            {
                int p=data[center+7*step];
                Assert(Math.Abs(((int)((uint)p>>24))-128)<=2 && Math.Abs((p&255)-97)<=2 &&
                    Math.Abs(((p>>16)&255)-27)<=2,"half-covered muted icon "+mid+" direction "+step);
            }
        }
        // 渐变、浅灰底板及图案内的细线不能被当成透明边。只使用合成色块。
        foreach(int mid in new[]{33,217,235})
        {
            int[] source=new int[w*h],dest=new int[w*h];
            for(int i=0;i<source.Length;i++) source[i]=mid*0x010101;
            int origin=18*w+420;
            for(int y=0;y<14;y++)
            {
                int row=origin+y*w;
                for(int x=0;x<14;x++)
                {
                    int offset=x+y-12;
                    source[row+x]=((62-offset)<<16)|((193-offset)<<8)|(247-offset/2);
                    source[row+32+x]=0xf1f2f3;
                    source[row+64+x]=0x3676c2;
                    source[row+96+x]=0x999999;
                }
                source[row+38]=0x383a3d;
                source[row+39]=0x717375;
                for(int a=0;a<256;a++)
                    source[row+128+a]=((mid*(255-a)+127)/255)*0x010101+(a<<8);
                for(int x=0;x<2;x++)
                {
                    int a=x==0?192:64;
                    source[row+78+x]=((54*a+mid*(255-a)+127)/255<<16)|
                        ((118*a+mid*(255-a)+127)/255<<8)|((194*a+mid*(255-a)+127)/255);
                }
            }
            Assert(BarImage.Separate(source,w,h,new int[256],output:dest),"gradient foreground "+mid);
            bool exact=true,ramp=true;
            for(int y=2;y<12;y++)
            {
                int row=origin+y*w;
                for(int x=2;x<12;x++)
                {
                    foreach(int index in new[]{row+x,row+32+x})
                        exact&=dest[index]==(source[index]|unchecked((int)0xff000000));
                }
                for(int a=0;a<256;a++)
                    ramp&=Math.Abs((int)((uint)dest[row+128+a]>>24)-a)<=4;
            }
            Assert(exact,"opaque gradient and near-neutral tile keep original RGB "+mid);
            Assert(ramp,"2D saturated alpha ramp stays continuous "+mid);
            int edge=origin+6*w+78;
            Assert(Math.Abs((int)((uint)dest[edge]>>24)-192)<=2 && Math.Abs((int)((uint)dest[edge+1]>>24)-64)<=2,
                "two-pixel muted fringe retains fractional alpha "+mid);
            Assert((uint)dest[origin+6*w+102]>>24<255,"neutral hover backing stays translucent "+mid);
        }
    }

    // 已知圆心和半径，可直接对照每个弧形边缘的覆盖率。样本不含用户截图或应用图标。
    static void CheckCurvedEdges()
    {
        const int w=256,h=64;
        var data=new int[w*h];
        var output=new int[w*h];
        var expected=new int[w*h];
        var histogram=new int[256];
        foreach(int mid in new[]{33,217,235})
        foreach(int rgb in new[]{0x3676c2,0x1cb35a,0x459fba,0x90b1d3,0x7b6b60,0xf1f2f3,0x323130,0x88ee02,0x00d34d,0x1c96ff,0x3690d0})
        {
            int background=mid*0x010101|unchecked((int)0xff000000);
            for(int i=0;i<data.Length;i++) data[i]=background;
            int cx=32;
            foreach(int size in new[]{16,20,24,32,36})
            {
                for(int y=-size/2-1;y<=size/2+1;y++)
                for(int x=-size/2-1;x<=size/2+1;x++)
                {
                    double dx=x+.35,dy=y+.8;
                    int a=Math.Max(0,Math.Min(255,(int)Math.Round((size/2.0+.5-Math.Sqrt(dx*dx+dy*dy))*255)));
                    int index=(h/2+y)*w+cx+x;
                    expected[index]=a;
                    int color=unchecked((int)0xff000000);
                    for(int shift=0;shift<24;shift+=8)
                        color|=((((rgb>>shift)&255)*a+(255-a)*mid+127)/255)<<shift;
                    data[index]=color;
                }
                cx+=48;
            }
            bool valid=BarImage.Separate(data,w,h,histogram,output:output);
            int largest=0;
            for(int i=0;i<data.Length;i++)
            {
                int alpha=(int)((uint)output[i]>>24);
                if(expected[i]==255) valid&=output[i]==data[i];
                else if(expected[i]==0) valid&=output[i]==0;
                else largest=Math.Max(largest,Math.Abs(alpha-expected[i]));
                for(int shift=0;shift<24;shift+=8) valid&=((output[i]>>shift)&255)<=alpha;
            }
            Assert(valid && largest<=16,"16-36px round icons "+rgb.ToString("X6")+" matte="+mid+" max edge error="+largest);
        }
    }

    // 可选内存压测。复用两屏缓冲区，计时不含取帧、窗口和系统合成，不采集真实屏幕。
    static int MeasureForeground()
    {
        int[] widths={1920,2560},heights={48,60};
        int[][] frames=new int[2][],output=new int[2][];
        int[] histogram=new int[256];
        for(int s=0;s<2;s++)
        {
            int w=widths[s],h=heights[s],mid=s==0?33:235;
            frames[s]=new int[w*h];
            output[s]=new int[w*h];
            for(int i=0;i<w*h;i++) frames[s][i]=mid*0x010101;
            for(int n=0;n<24;n++)
            {
                int color=n%2==0?0x3676c2:0x31ac77;
                for(int y=12;y<h-12;y++)
                    for(int x=0;x<24;x++) frames[s][y*w+300+44*n+x]=color;
            }
        }
        long[] ticks=new long[1000];
        int gc=0;
        for(int n=-20;n<ticks.Length;n++)
        {
            if(n==0) gc=GC.CollectionCount(0);
            long start=System.Diagnostics.Stopwatch.GetTimestamp();
            for(int s=0;s<2;s++)
            {
                if(!BarImage.Separate(frames[s],widths[s],heights[s],histogram,output:output[s])) return 1;
            }
            if(n>=0) ticks[n]=System.Diagnostics.Stopwatch.GetTimestamp()-start;
        }
        int collections=GC.CollectionCount(0)-gc;
        Array.Sort(ticks);
        double scale=1000.0/System.Diagnostics.Stopwatch.Frequency;
        Console.WriteLine("1920x48 + 2560x60, 1000 pairs: median={0:F3} ms p95={1:F3} ms Gen0={2}",
            ticks[499]*scale,ticks[949]*scale,collections);
        return 0;
    }

    // 2026/12/23 12:56:44  Xy9peng  在内存中检查两种主题、图标实色、透明噪点与无效输入。
    /// <summary>用符合实际任务栏尺寸的测试色列验证前景识别。只改测试数组，不访问真实窗口，无参数和返回值。</summary>
    static void CheckForeground()
    {
        int[] data=new int[1920*48];
        var histogram=new int[256];
        Assert(!BarImage.Separate(data,1920,48,histogram),"empty capture rejected");
        Assert(BarImage.TryParent(FrameIssue.Foreground,false,false,false) &&
            BarImage.TryParent(FrameIssue.Print,false,false,false) &&
            !BarImage.TryParent(FrameIssue.Geometry,false,false,false) &&
            !BarImage.TryParent(FrameIssue.Print,false,true,false) &&
            !BarImage.TryParent(FrameIssue.Print,true,false,false) &&
            !BarImage.TryParent(FrameIssue.Print,false,false,true),"one verified parent retry only on missing first frame");
        var synthetic=new int[1920*48];
        Assert(BarImage.SeparateResult(synthetic,1920,48,histogram)==FrameIssue.NoNeutralBase,"blank DIB has no neutral base");
        for(int i=0;i<synthetic.Length;i++)synthetic[i]=0x303030;
        Assert(BarImage.SeparateResult(synthetic,1920,48,histogram)==FrameIssue.SparseInk,"uniform background has no ink");
        for(int i=0;i<synthetic.Length;i++)synthetic[i]=i%4==0?0x303030:0x008b99;
        Assert(BarImage.SeparateResult(synthetic,1920,48,histogram)==FrameIssue.DenseInk,"opaque foreground rejected");
        foreach(var reason in new[]{FrameIssue.NoNeutralBase,FrameIssue.SparseInk,FrameIssue.DenseInk})
            Assert(BarImage.TryParent(reason,false,false,false) && !BarImage.TryParent(reason,false,true,false) &&
                Diagnostics.ValidLine("20261231093000 ~ Capture "+reason),"bounded parent retry and fixed reason "+reason);
        foreach(var reason in new[]{FrameIssue.MissingChild,FrameIssue.OwnerChanged,FrameIssue.Hidden,
            FrameIssue.Hung,FrameIssue.BoundsChanged,FrameIssue.Dpi})
            Assert(!BarImage.TryParent(reason,false,false,false) && Diagnostics.ValidLine("20261231093000 ~ Capture "+reason),
                "geometry never redirects capture "+reason);
        // 第二次只有子层短暂恢复。父层为空时也不能占用原有的子层补采机会。
        int childReads=0,parentReads=0;
        Func<bool,bool> sample=parent=>{
            if(parent)parentReads++;else childReads++;
            return !parent && childReads==2;
        };
        bool recovered=Task.Run(()=>TaskbarLayer.FirstFrame(
            ()=>Task.FromResult(childReads==0?sample(false):BarImage.RetrySource(sample,()=>true)),()=>true)).Result;
        Assert(recovered && childReads==2 && parentReads==0,"transient child recovery precedes parent fallback");
        Assert(BarImage.RetrySource(parent=>parent,()=>true),"parent fallback after repeated child failure");
        Assert(!BarImage.RetrySource(parent=>parent,()=>false),"invalidated child prevents parent fallback");
        int delay=0;
        foreach(int expected in new[]{5,10,20,30,30})
        {
            delay=TaskbarLayer.RetrySeconds(delay);
            Assert(delay==expected,"bounded missing frame retry "+expected);
        }
        Assert(Diagnostics.ValidLine("20261231093000 ~ Capture Foreground") &&
            !Diagnostics.ValidLine("20261231093000 ~ Capture Foreground other") &&
            Diagnostics.ValidLine("20261231093000 @ Compatible 7700 1/1 0x00000000"),"fixed capture diagnostics without raw input");
        // 在不带 UI 同步上下文的线程回放首帧，空帧和过期会话都不能提交旧画面。
        int samples=0,checks=0;
        Func<int,int,bool> readFirst=(validAt,expireAt)=>Task.Run(()=>TaskbarLayer.FirstFrame(
            ()=>Task.FromResult(++samples==validAt),()=>++checks<expireAt)).Result;
        Assert(readFirst(1,1) && samples==1 && checks==0,"valid first frame avoids waits and repeat capture");
        samples=checks=0;
        Assert(readFirst(3,5) && samples==3,"two transient frames recover without changing the normal cadence");
        samples=checks=0;
        Assert(!readFirst(2,2) && samples==1,"display session discarded during delay never resamples");
        samples=checks=0;
        Assert(!readFirst(4,5) && samples==3,"persistent blank frame has a bounded retry budget");
        foreach(int mid in new[]{33,235})
        {
            for(int i=0;i<data.Length;i++)
            {
                int shade=mid+(i%5)-2;
                data[i]=unchecked((int)0xff000000)|(shade*0x10101);
            }
            int row=10*1920;
            for(int i=row;i<row+80;i++)
            {
                data[i]=unchecked((int)0xff008b99);
            }
            data[row+80]=unchecked((int)0xffffffff);
            data[row+81]=unchecked((int)0xff000000);
            data[row+82]=unchecked((int)0xff888888);
            Assert(BarImage.Separate(data,1920,48,histogram),"recognizes theme "+mid);
            Assert(data[0]==0 && data[40000]==0,"transparent noise and border "+mid);
            Assert(data[row]==unchecked((int)0xff008b99) && data[row+80]==-1 && data[row+81]==unchecked((int)0xff000000),
                "foreground icon and black and white glyphs "+mid);
            int edge=data[row+82],alpha=(edge>>24)&255;
            Assert(alpha>0 && alpha<255 && (edge&255)<=alpha,"premultiplied edge "+mid);
        }
        for(int i=0;i<data.Length;i++)
        {
            data[i]=0x212121;
        }
        Assert(!BarImage.Separate(data,1920,48,histogram),"blank foreground rejected");
        // Separate 会就地清除上一帧的空白色，重新填入真实底色再绘制本帧。
        for(int i=0;i<data.Length;i++)
        {
            data[i]=i>=10*1920 && i<10*1920+96?0x008b99:0x212121;
        }
        data[10*1920+1820]=0x41302a;
        data[10*1920+1810]=0xc2def2;
        data[10*1920+1500]=0xeeeeee;
        Assert(BarImage.Separate(data,1920,48,histogram,null,1800,1900,1) &&
            data[10*1920]==unchecked((int)0xff008b99) && ((uint)data[10*1920+1500]>>24)<255,
            "1920x48 antialias preserves chromatic icons and high coverage");
        int glyph=data[10*1920+1810];
        Assert((glyph&255)==((glyph>>16)&255) && (glyph&255)==(int)((uint)glyph>>24) &&
            (glyph&255)<255 && (glyph&255)>0,"clock has no subpixel tint in white mode");

        // 模拟副屏时钟统一降低到 80% 不透明度，跟随系统保持原值，指定颜色才还原笔画。
        foreach(int letters in new[]{0,1,2})
        {
            for(int i=0;i<data.Length;i++)
            {
                data[i]=0x212121;
            }
            int solid=10*1920+1800;
            for(int i=0;i<60;i++){data[solid+i]=0xd3d3d3;}
            data[solid+60]=0x7a7a7a;
            bool captured=BarImage.Separate(data,1920,48,histogram,null,1800,1900,letters);
            int a=(int)((uint)data[solid]>>24),edge=(int)((uint)data[solid+60]>>24);
            Assert(captured && a==(letters==0?204:255) && Math.Abs(2*edge-a)<=1 &&
                (data[solid]&255)==(letters==2?0:a),"secondary text full stroke and half coverage "+letters);
        }

        // 按本机 150% 的实际宽度构造快捷设置组，使用相反的文字和图标颜色。
        var tray=new BarImage.TrayBounds();
        tray.Add("SystemTray.OmniButton",2937,3054,3072,72);
        tray.Add("SystemTray.OmniButtonRight",2895,2937,3072,72);
        tray.Add("SystemTray.AccentButton",2817,2859,3072,72);
        tray.Resolve();
        Assert(tray.IconRight==0 && tray.ClockLeft==2937,"tray: missing middle cannot tint a stranger");
        tray.Add("SystemTray.OmniButtonCenter",2859,2895,3072,72);
        tray.Resolve();
        Assert(tray.IconLeft==2817 && tray.IconRight==2937 && tray.ClockLeft==2937 && tray.ClockRight==3054,
            "tray: verified quick settings next to a separate clock");
        var ids=new BarImage.TrayBounds();
        string arrow=BarImage.TrayBounds.Indicator("SystemTrayIcon","显示隐藏的图标");
        string inputKind=BarImage.TrayBounds.Indicator("SystemTrayIcon","ENG · 输入指示器");
        Assert(arrow=="Arrow" && inputKind=="Input" && BarImage.TrayBounds.Indicator("NotifyItemIcon","输入指示器")=="" &&
            BarImage.TrayBounds.Indicator("SystemTrayIcon","other")=="" &&
            BarImage.TrayBounds.Indicator("SystemTrayIcon","Show hidden icons")==arrow,
            "tray: only known system indicator identifiers match");
        ids.Add("SystemTray.OmniButton",1800,1900,1920,48);
        ids.Add(arrow,1560,1592,1920,48);
        ids.Add(inputKind,1620,1652,1920,48);
        ids.Add(inputKind,1652,1696,1920,48);
        ids.Resolve();
        Assert(ids.ArrowLeft==1560 && ids.ArrowRight==1592 && ids.InputLeft==1620 && ids.InputRight==1696,
            "tray: two input indicators merge without crossing a neighbor");
        var invalid=ids;
        invalid.Add(arrow,1592,1624,1920,48);
        invalid.Add(inputKind,1710,1730,1920,48);
        invalid.Resolve();
        Assert(invalid.ArrowRight==0 && invalid.InputRight==0,"tray: ambiguous and disjoint controls retain system colors");
        for(int i=0;i<data.Length;i++){data[i]=0x212121;}
        for(int i=1530;i<1860;i++){data[10*1920+i]=0xffffff;}
        Assert(BarImage.Separate(data,1920,48,histogram,null,1800,1900,2,null,1700,1800,2,false,ids) &&
            data[10*1920+1575]==-1 && data[10*1920+1625]==-1 && (data[10*1920+1720]&0xffffff)==0,
            "composite: black text and system icons leave input and arrow at system defaults");
        foreach(int mode in new[]{1,2})
        {
            for(int i=0;i<data.Length;i++){data[i]=0x212121;}
            int row=10*1920;
            for(int i=1530;i<1860;i++)data[row+i]=0xffffff;
            data[row+1640]=0x00ff00;
            data[row+1632]=0x909090;
            Assert(BarImage.Separate(data,1920,48,histogram,null,1800,1900,mode,null,1700,1800,3-mode,false,ids,3-mode,mode) &&
                (data[row+1575]&0xffffff)==(mode==1?0xffffff:0) && (data[row+1625]&0xffffff)==(mode==1?0:0xffffff) &&
                Math.Abs(((uint)data[row+1632]>>24)-127.5)<=1 && data[row+1640]==unchecked((int)0xff00ff00) && data[row+1600]==-1,
                "composite: input and chevron follow separate controls while colored state and neighbor remain "+mode);
            for(int i=0;i<data.Length;i++){data[i]=0x212121;}
            for(int i=1650;i<1860;i++){data[row+i]=0xffffff;}
            data[row+1740]=0x909090;
            data[row+1750]=0x00ff00;
            Assert(BarImage.Separate(data,1920,48,histogram,null,1800,1900,3-mode,null,1700,1800,mode) &&
                data[row+1699]==-1 && (data[row+1720]&0xffffff)==(mode==1?0xffffff:0) &&
                (data[row+1810]&0xffffff)==(mode==1?0:0xffffff) && (data[row+1750]&0xffffff)==0x00ff00 &&
                Math.Abs(((uint)data[row+1740]>>24)-127.5)<=1,
                "composite: separate clock and icons, preserved antialiasing, charge and neighbor "+mode);
        }

        // 副屏中段超过总宽度一半，裁掉的黑块不能成为基色，也不能抹掉边上的黑色图标。
        var gap=new Segments.Layout{Width=1920,Height=48,Start=400,End=1700};
        for(int i=0;i<data.Length;i++)
        {
            int x=i%1920;
            data[i]=x>=388 && x<1712 ? unchecked((int)0xff000000) : unchecked((int)0xff212121);
            if(x==100 || x==1800)
            {
                data[i]=x==100 ? unchecked((int)0xff000000) : -1;
            }
        }
        Assert(BarImage.Separate(data,1920,48,histogram,gap),"clipped first frame uses only visible background");
        int line=1920*10;
        Assert(data[line+100]==unchecked((int)0xff000000) && data[line+1800]==-1 && data[line+500]==0 && data[line+388]==0,
            "retains glyphs on both sides without black cutout");
        gap.Width--;
        Assert(!BarImage.Separate(data,1920,48,histogram,gap),"reject stale split dimensions");
        foreach(bool vertical in new[]{false,true})
        foreach(bool leading in new[]{false,true})
        {
            int w=vertical?72:1600,h=vertical?1600:72;
            var axes=new BarAxes(w,h);
            var screen=new System.Drawing.Rectangle(-2560,-1600,2560,1600);
            string edge=vertical?(leading?"left":"right"):(leading?"top":"bottom");
            Assert(axes.Valid(16384) && axes.Length==1600 && axes.Thickness==72 &&
                axes.LeadingEdge(vertical && !leading?-72:-2560,!vertical && !leading?-72:-1600,screen)==leading,
                "negative monitor placement "+edge);
            var split=new Segments.Layout{Width=w,Height=h,Start=280,End=650,SecondStart=970,SecondEnd=1300};
            var input=new int[w*h];
            var output=new int[w*h];
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
            {
                int along=vertical?y:x,cross=vertical?x:y;
                int c=split.ContainsGap(along)?0:0x212121;
                if((leading?cross>=70:cross<2)){c=0x888888;}
                else if(cross>=10 && cross<30)
                {
                    if(along>=60 && along<90)c=0x00aaff;
                    if(along>=1380 && along<1400)c=0xffffff;
                    if(along>=1400 && along<1410)c=0x00ff00;
                    if(along>=1510 && along<1530)c=0xd3d3d3;
                }
                input[y*w+x]=c|unchecked((int)0xff000000);
                output[y*w+x]=-1;
            }
            Func<int,int,int> at=(along,cross)=>output[vertical?along*w+cross:cross*w+along];
            Assert(BarImage.Separate(input,w,h,histogram,split,1500,1590,1,output,1360,1500,2,leading) &&
                at(400,24)==0 && at(1200,24)==0 && at(800,leading?71:0)==0 &&
                at(70,24)==unchecked((int)0xff00aaff) && at(1390,24)==unchecked((int)0xff000000) &&
                at(1404,24)==unchecked((int)0xff00ff00) && at(1520,24)==-1,
                "physical composite masks, separator, clock, independent icons and color "+edge);
            Assert(!BarImage.Separate(new int[w*h],w,h,histogram,output:output,leading:leading),
                "empty foreground still rejected "+edge);
        }
    }

    // 在山景底部添加已知明暗条纹。离屏核对模糊强度、分段边界、前景和关闭后的恢复。
    static void CheckUntintedPreview()
    {
        System.Windows.Controls.Grid panel;
        using(var stream=typeof(Tests).Assembly.GetManifestResourceStream("Panel.xaml"))
            panel=(System.Windows.Controls.Grid)System.Windows.Markup.XamlReader.Load(stream);
        var scene=(System.Windows.Controls.Canvas)panel.FindName("OriginalScene");
        var layer=(System.Windows.Controls.Canvas)panel.FindName("UntintedPreview");
        for(int x=0;x<420;x+=4)
        {
            var band=new System.Windows.Shapes.Rectangle{Width=4,Height=39,
                Fill=x%8==0?System.Windows.Media.Brushes.Black:System.Windows.Media.Brushes.White};
            System.Windows.Controls.Canvas.SetLeft(band,x);
            System.Windows.Controls.Canvas.SetTop(band,103);
            scene.Children.Add(band);
        }
        Func<int[]> render=delegate
        {
            panel.Measure(new Size(464,716));
            panel.Arrange(new Rect(0,0,464,716));
            panel.UpdateLayout();
            var map=new System.Windows.Media.Imaging.RenderTargetBitmap(464,716,96,96,System.Windows.Media.PixelFormats.Pbgra32);
            map.Render(panel);
            Point pos=scene.TranslatePoint(new Point(),panel);
            int[] pixels=new int[420*142];
            map.CopyPixels(new Int32Rect((int)Math.Round(pos.X),(int)Math.Round(pos.Y),420,142),pixels,420*4,0);
            return pixels;
        };
        Func<int[],int,int> contrast=delegate(int[] pixels,int x)
        {
            int i=109*420+x;
            return Math.Abs((pixels[i]&255)-(pixels[i+4]&255));
        };
        int[] original=render();
        WindowSettings.ShowUntintedPreview(panel,true,false);
        if(SystemParameters.HighContrast)
        {
            Assert(layer.Visibility==Visibility.Collapsed,"high contrast suppresses decorative preview");
            return;
        }
        int[] full=render();
        Assert(contrast(original,42)>220 && contrast(original,202)>220 && contrast(original,362)>220 &&
            contrast(full,42)<50 && contrast(full,202)<50 && contrast(full,362)<50 &&
            (full[122*420+42]&255)>40 && (full[122*420+42]&255)<215,
            "untinted preview actually softens background pixels");
        Assert(full[76*420+108]==original[76*420+108] && full[117*420+134]==original[117*420+134] &&
            !layer.IsHitTestVisible,"untinted preview preserves landscape outside bar and foreground icon");
        WindowSettings.ShowUntintedPreview(panel,true,true);
        int[] split=render();
        Assert(contrast(split,42)<50 && contrast(split,202)>220 && contrast(split,362)<50,
            "split acrylic preview blurs only both ends");
        var apps=(System.Windows.Controls.Canvas)panel.FindName("PreviewApps");
        var islands=(System.Windows.Controls.Canvas)panel.FindName("Island");
        StartEditor.Preview(new StartOptions(true,true,1,""),apps,islands,true,true);
        WindowSettings.ShowUntintedPreview(panel,true,true);
        var three=render();
        Assert(contrast(three,22)<50 && contrast(three,122)>200 && contrast(three,202)<50 &&
            contrast(three,302)>200 && contrast(three,362)<50,"three island acrylic masks refresh when already split");
        StartEditor.Preview(new StartOptions(true,true,3,""),apps,islands,false,true,false);
        Assert(System.Windows.Controls.Canvas.GetLeft(apps)==131 && apps.Children[0].Visibility==Visibility.Visible &&
            islands.Children[0].Visibility==Visibility.Collapsed,"only approved icon appears on the unmoved row");
        StartEditor.Preview(StartOptions.Off,apps,islands,false,true);
        WindowSettings.ShowUntintedPreview(panel,false,false);
        Assert(layer.CacheMode==null && layer.Children.Count==0 && layer.Clip==null &&
            System.Linq.Enumerable.SequenceEqual(original,render()),"manual mode removes preview and restores original pixels");
        scene.Visibility=Visibility.Hidden;
        WindowSettings.ShowUntintedPreview(panel,true,false);
        Assert(layer.Visibility==Visibility.Collapsed && layer.Children.Count==0,"holiday background never captured by preview");
    }

    /// <summary>离线测量十二种界面，验证各词条、工具提示和常用按钮。只创建内存中的控件，无参数和返回值。</summary>
    static void CheckLanguages()
    {
        var app=new Application();
        CheckAnimatedScenes();
        string template;
        using(var reader=new StreamReader(typeof(Tests).Assembly.GetManifestResourceStream("Panel.xaml")))
        {
            template=reader.ReadToEnd();
        }
        foreach(System.Text.RegularExpressions.Match key in System.Text.RegularExpressions.Regex.Matches(template,@"DynamicResource CB(\w+)"))
        {
            if(!Locale.Rows.ContainsKey(key.Groups[1].Value)){throw new InvalidDataException(key.Value);}
        }
        Assert(!template.Contains("CBPerMinute") && template.Contains("CBNoticeToggle") && NewsSchedule.NoticeSeconds==60,
            "announcement switch hides cadence without changing polling");
        for(int index=0;index<Locale.Codes.Length;index++)
        {
            Locale.Index=index;
            foreach(string origin in new[]{"DeliveryCloud","DeliveryHint","DeliveryDisabled"})
            {
                string wording=Locale.Text(origin);
                Assert(!string.IsNullOrWhiteSpace(wording) &&
                    wording.IndexOf("Tencent",StringComparison.OrdinalIgnoreCase)<0 &&
                    !wording.Contains("腾讯") && !wording.Contains("騰訊"),"provider-neutral delivery label "+origin+" "+Locale.Codes[index]);
            }
            bool complete=Locale.Detect(Locale.Codes[index])==index;
            foreach(var row in Locale.Rows)
            {
                complete&=!string.IsNullOrWhiteSpace(Locale.Text(row.Key));
                app.Resources["CB"+row.Key]=Locale.Text(row.Key);
            }
            var panel=(System.Windows.Controls.Grid)System.Windows.Markup.XamlReader.Parse(template);
            Locale.Typography(panel);
            GlassPreview.Bind(panel);
            if(index==0)
            {
                CheckOpticalPreview(panel);
                CheckPageSurfaces(template);
            }
            HelpTips.Bind(panel);
            CheckWindowControls(panel);
            ((FrameworkElement)panel.FindName("MediaOptions")).Visibility=Visibility.Visible;
            panel.Measure(new Size(464,double.PositiveInfinity));
            panel.Arrange(new Rect(panel.DesiredSize));
            panel.UpdateLayout();
            CheckHelp(panel,template);
            // 2026/12/28 17:30:48  Xy9peng  各语言下两个媒体滑块独立分行，保留数值与可点击行程。
            var positionTrack=(System.Windows.Controls.Slider)panel.FindName("PositionSlider");
            var sizeTrack=(System.Windows.Controls.Slider)panel.FindName("SizeSlider");
            Assert(positionTrack.ActualWidth>150 && sizeTrack.ActualWidth==positionTrack.ActualWidth &&
                positionTrack.TranslatePoint(new Point(0,positionTrack.ActualHeight),panel).Y<=sizeTrack.TranslatePoint(new Point(),panel).Y &&
                positionTrack.Minimum==0 && sizeTrack.Minimum==5 && sizeTrack.Maximum==100 &&
                sizeTrack.TranslatePoint(new Point(sizeTrack.ActualWidth,0),panel).X<=
                ((FrameworkElement)panel.FindName("SizeValue")).TranslatePoint(new Point(),panel).X,
                "separate media sliders "+Locale.Codes[index]);
            CheckStartEditor(panel);
            for(int i=0;i<Engine.Modes.Length;i++)
            {
                var button=(System.Windows.Controls.RadioButton)panel.FindName("Style"+i);
                complete&=(string)button.Content==Locale.Text(Engine.Modes[i]);
            }
            var exit=(FrameworkElement)panel.FindName("Quit");
            var hide=(FrameworkElement)panel.FindName("Hide");
            double right=exit.TranslatePoint(new Point(exit.ActualWidth,0),panel).X;
            double left=hide.TranslatePoint(new Point(),panel).X;
            var combo=(FrameworkElement)panel.FindName("Language");
            var news=(FrameworkElement)panel.FindName("News");
            var historyButton=(FrameworkElement)panel.FindName("NoticeButton");
            var offer=(FrameworkElement)panel.FindName("CountOffer");
            var preview=(FrameworkElement)panel.FindName("PreviewFrame");
            offer.Visibility=Visibility.Visible;
            preview.Visibility=Visibility.Collapsed;
            panel.Measure(new Size(464,double.PositiveInfinity));
            panel.Arrange(new Rect(panel.DesiredSize));
            panel.UpdateLayout();
            Assert(panel.DesiredSize.Height<=820 && offer.ActualHeight>80 &&
                ((FrameworkElement)panel.FindName("SkipCount")).ActualHeight>20 &&
                ((FrameworkElement)panel.FindName("JoinCount")).ActualHeight>20 &&
                (string)((System.Windows.Controls.Button)panel.FindName("Uninstall")).Content==Locale.Text("Uninstall"),
                "consent and removal "+Locale.Codes[index]+" height="+panel.DesiredSize.Height);
            offer.Visibility=Visibility.Collapsed;
            preview.Visibility=Visibility.Visible;
            ((FrameworkElement)panel.FindName("HomePage")).Visibility=Visibility.Collapsed;
            ((FrameworkElement)panel.FindName("ConsolePage")).Visibility=Visibility.Visible;
            ((FrameworkElement)panel.FindName("Themes")).Visibility=Visibility.Visible;
            panel.Measure(new Size(464,double.PositiveInfinity));
            panel.Arrange(new Rect(panel.DesiredSize));
            panel.UpdateLayout();
            // 2026/12/28 17:30:48  Xy9peng  校验滚动条完整命中区，不仅检查可见细线。
            var consoleViewport=(System.Windows.Controls.ScrollViewer)panel.FindName("ConsolePage");
            var rail=(FrameworkElement)consoleViewport.Template.FindName("PART_VerticalScrollBar",consoleViewport);
            var sheet=(FrameworkElement)panel.FindName("ConsoleCard");
            var clip=(FrameworkElement)((FrameworkElement)consoleViewport.Parent).Parent;
            Assert(rail.ActualWidth>=10 && sheet.TranslatePoint(new Point(sheet.ActualWidth,0),consoleViewport).X+2<=
                rail.TranslatePoint(new Point(),consoleViewport).X &&
                rail.TranslatePoint(new Point(rail.ActualWidth,0),clip).X<=clip.ActualWidth+.01,
                "console scroll hit area clears card and stays within clip "+Locale.Codes[index]);
            CheckThemeLayout(panel,Locale.Codes[index]);
            complete&=news.ActualHeight>0 && historyButton.ActualHeight>0 &&
                combo.TranslatePoint(new Point(0,combo.ActualHeight),panel).Y<=news.TranslatePoint(new Point(),panel).Y &&
                news.TranslatePoint(new Point(news.ActualWidth,0),panel).X<=historyButton.TranslatePoint(new Point(),panel).X;
            var login=(FrameworkElement)panel.FindName("LoginLabel");
            var quick=(FrameworkElement)panel.FindName("QuickLogin");
            complete&=login.TranslatePoint(new Point(login.ActualWidth,0),panel).X<=quick.TranslatePoint(new Point(),panel).X;
            Assert(complete && right<=left && panel.DesiredSize.Height<=820,"UI "+Locale.Codes[index]+" height="+panel.DesiredSize.Height+" margin="+(left-right));
            // 同时展开媒体选项和登录错误，防止错误码或底部操作被裁切。
            var feedback=(FrameworkElement)panel.FindName("LoginFeedback");
            var notice=(System.Windows.Controls.TextBlock)panel.FindName("LoginNotice");
            var code=(System.Windows.Controls.TextBlock)panel.FindName("LoginCode");
            bool fits=feedback.Visibility==Visibility.Collapsed;
            feedback.Visibility=Visibility.Visible;
            code.Text="0x80004005";
            foreach(string key in new[]{"QuickKept","QuickOff","LoginUnchanged","LoginUnknown"})
            {
                notice.SetResourceReference(System.Windows.Controls.TextBlock.TextProperty,"CB"+key);
                panel.Measure(new Size(464,double.PositiveInfinity));
                panel.Arrange(new Rect(panel.DesiredSize));
                panel.UpdateLayout();
                fits&=notice.Text==Locale.Text(key) && code.ActualWidth>0 && notice.ActualHeight>0 &&
                    notice.TranslatePoint(new Point(notice.ActualWidth,0),panel).X<=code.TranslatePoint(new Point(),panel).X &&
                    panel.DesiredSize.Height<=820;
            }
            Assert(fits,"login message layout "+Locale.Codes[index]+" height="+panel.DesiredSize.Height);
            var frequency=(System.Windows.Controls.ComboBox)panel.FindName("Frequency");
            var choice=(System.Windows.Controls.ComboBox)panel.FindName("DeliveryChoice");
            bool sources=choice.Items.Count==3;
            int option=0;
            foreach(var key in new[]{"DeliveryAuto","DeliveryCloud","DeliveryGitHub"})
            {
                var item=(System.Windows.Controls.ComboBoxItem)choice.Items[option++];
                var label=new System.Windows.Controls.TextBlock{Text=Locale.Text(key),FontFamily=choice.FontFamily,FontSize=choice.FontSize};
                label.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
                sources&=Convert.ToString(item.Content)==label.Text && label.DesiredSize.Width<=choice.Width-36;
            }
            Assert(sources,"delivery selector fits "+Locale.Codes[index]);
            fits=frequency.Items.Count==Engine.Intervals.Length;
            string[] periods={"Every10","Every30","Every2","Every6","Every24"};
            for(int n=0;n<periods.Length;n++)
            {
                var item=(System.Windows.Controls.ComboBoxItem)frequency.Items[n];
                fits&=Convert.ToString(item.Content)==Locale.Text(periods[n]);
            }
            ((FrameworkElement)panel.FindName("ConsolePage")).Visibility=Visibility.Collapsed;
            ((FrameworkElement)panel.FindName("NewsPage")).Visibility=Visibility.Visible;
            ((System.Windows.Controls.TextBlock)panel.FindName("NewsHeading")).Text=Locale.Text("Update");
            ((System.Windows.Controls.TextBlock)panel.FindName("NewsVersion")).Text="ClearBar   1.0.20261224.05   →   1.0.20261224.06";
            ((FrameworkElement)panel.FindName("NewsBody")).Visibility=Visibility.Collapsed;
            ((FrameworkElement)panel.FindName("ReleaseBody")).Visibility=Visibility.Visible;
            ((System.Windows.Controls.TextBlock)panel.FindName("ReleaseNotes")).Text=new string('x',6000);
            ((System.Windows.Controls.TextBlock)panel.FindName("InstallInfo")).Text=Locale.Text("InstallInfo");
            ((System.Windows.Controls.Button)panel.FindName("Install")).Content=Locale.Text("KeepPortable");
            panel.Measure(new Size(464,double.PositiveInfinity));
            panel.Arrange(new Rect(panel.DesiredSize));
            panel.UpdateLayout();
            var last=(FrameworkElement)panel.FindName("Official");
            Assert(fits && panel.DesiredSize.Height<=820 && last.ActualHeight>0 &&
                last.TranslatePoint(new Point(0,last.ActualHeight),panel).Y<panel.DesiredSize.Height,
                "check intervals and portable update layout "+Locale.Codes[index]+" height="+panel.DesiredSize.Height);
            var retry=(FrameworkElement)panel.FindName("RetryRelease");
            var foot=(FrameworkElement)panel.FindName("Navigate");
            double footerTop=foot.TranslatePoint(new Point(),panel).Y;
            Assert(retry.TranslatePoint(new Point(0,retry.ActualHeight),panel).Y<=footerTop &&
                Locale.Text("Install").Contains(index>=4?"ClearBar":index==0?"澄栏":"澄欄"),
                "retry clear of footer and explicit app name "+Locale.Codes[index]);
            ((FrameworkElement)panel.FindName("NewsPage")).Visibility=Visibility.Collapsed;
            foreach(string name in new[]{"NoticesPage","FeedbackPage","AboutPage","LogPage"})
            {
                var view=(FrameworkElement)panel.FindName(name);
                view.Visibility=Visibility.Visible;
                panel.Measure(new Size(464,double.PositiveInfinity));
                panel.Arrange(new Rect(panel.DesiredSize));
                panel.UpdateLayout();
                Assert(panel.DesiredSize.Width==464 && panel.DesiredSize.Height==716 &&
                    foot.TranslatePoint(new Point(),panel).Y==footerTop,"stable footer "+name+" "+Locale.Codes[index]);
                if(name=="NoticesPage") CheckBulletins(panel,footerTop);
                if(name=="FeedbackPage")
                {
                    var scroller=(System.Windows.Controls.ScrollViewer)panel.FindName("FeedbackScroll");
                    var send=(FrameworkElement)panel.FindName("Submit");
                    var details=(System.Windows.Controls.TextBox)panel.FindName("Details");
                    var pos=send.TranslatePoint(new Point(),panel);
                    double width=details.ActualWidth;
                    details.Text=new string('A',1900);
                    scroller.ScrollToEnd();
                    panel.UpdateLayout();
                    Assert(scroller.VerticalOffset>0 && pos==send.TranslatePoint(new Point(),panel) &&
                        pos.Y+send.ActualHeight<=footerTop && width==details.ActualWidth,
                        "feedback scroll retains width and action bar "+Locale.Codes[index]);
                }
                if(name=="AboutPage" || name=="LogPage"){view.Visibility=Visibility.Collapsed;continue;}
                var control=(System.Windows.Controls.Button)panel.FindName(name=="FeedbackPage"?"Attach":"RefreshNotice");
                Assert(panel.DesiredSize.Height<=820 && control.ActualHeight>0 && control.ActualWidth>0 &&
                    (string)control.Content==Locale.Text(name=="FeedbackPage"?"Attach":"Refresh"),name+" "+Locale.Codes[index]);
                view.Visibility=Visibility.Collapsed;
            }
            CheckMediaPanel(panel);
        }
        Assert(Locale.Detect("zh-MO")==2 && Locale.Detect("zh-Hant")==1 && Locale.Detect("fr-FR")==4,"locale fallback");
    }

    /// <summary>核对配置兼容、宽高上限、位置边界和网络通知判定。使用内存样本，不修改桌面或访问 GitHub。</summary>
    static void CheckExitCommand()
    {
        // 使用独立随机名称，测试永不触碰真实澄栏实例。
        string name=@"Local\ClearBar.Test.Exit."+Guid.NewGuid().ToString("N");
        string running=name+".Running";
        Func<int> send=()=>ExitCommand.Send(name,running,3000);
        Assert(send()==ExitCommand.Success,"exit with no running instance is a silent no-op");
        using(var show=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,running))
        {
            Assert(send()==ExitCommand.Unavailable && !show.WaitOne(0),"legacy instance not woken by unsupported exit");
            using(var server=new ExitCommand(name))
            {
                Assert(ExitCommand.Send(name,running,15)==ExitCommand.Timeout && !server.Take(()=>false),
                    "unhandled exit request expires before later UI work");
                foreach(int result in new[]{ExitCommand.Busy,ExitCommand.Incomplete,ExitCommand.Success})
                {
                    var reply=System.Threading.Tasks.Task.Run(send);
                    bool checkedState=false,accepted=false;
                    var clock=System.Diagnostics.Stopwatch.StartNew();
                    while(!checkedState && !reply.IsCompleted && clock.ElapsedMilliseconds<2500)
                    {
                        accepted=server.Take(delegate{checkedState=true;return result==ExitCommand.Busy;});
                        if(!checkedState) System.Threading.Thread.Sleep(2);
                    }
                    if(accepted)
                    {
                        Assert(!reply.IsCompleted && ExitCommand.Send(name,running,50)==ExitCommand.Busy,
                            "parallel exit cannot steal the pending acknowledgement");
                        server.Finish(result==ExitCommand.Success);
                    }
                    Assert(checkedState && accepted==(result!=ExitCommand.Busy) && reply.Result==result && !show.WaitOne(0),
                        "background exit returns the actual shutdown result "+result);
                }
            }
        }
    }

    // 仅使用离屏帧缓存和两个单色 GIF 帧，不创建媒体窗口，不访问用户的媒体。
    static void CheckPausedMedia()
    {
        string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,Guid.NewGuid().ToString("N")+".gif");
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        var type=typeof(Motion);
        try
        {
            // 显式设置循环和 100 ms 的帧延时，避免静态编码器省略 GIF 时间维度。
            File.WriteAllBytes(path,new byte[]{
                71,73,70,56,57,97,1,0,1,0,128,0,0,0,0,0,255,255,255,
                33,255,11,78,69,84,83,67,65,80,69,50,46,48,3,1,0,0,0,
                33,249,4,0,10,0,0,0,44,0,0,0,0,1,0,1,0,0,2,2,68,1,0,
                33,249,4,0,10,0,0,0,44,0,0,0,0,1,0,1,0,0,2,2,76,1,0,59});
            Engine.MediaPath=path;
            Engine.Logging=false;
            using(var player=new Motion(delegate{}))
            {
                var bitmap=new System.Windows.Media.Imaging.WriteableBitmap(1,1,96,96,System.Windows.Media.PixelFormats.Pbgra32,null);
                type.GetField("bitmap",flags).SetValue(player,bitmap);
                type.GetMethod("Open",flags).Invoke(player,null);
                var timer=(System.Windows.Threading.DispatcherTimer)type.GetField("clock",flags).GetValue(player);
                var elapsed=(System.Diagnostics.Stopwatch)type.GetField("elapsed",flags).GetValue(player);
                var frameIndex=type.GetField("frame",flags);
                Assert(!player.Failed && timer.IsEnabled && elapsed.IsRunning &&
                    (int)type.GetField("frames",flags).GetValue(player)==2,"animated GIF starts with an offscreen timeline");
                var budget=type.GetField("cacheBytes",BindingFlags.Static|BindingFlags.NonPublic);
                Assert((long)budget.GetValue(null)>0 && (long)budget.GetValue(null)<=8*1024*1024,
                    "small GIF reserves bounded taskbar-sized pixel cache");
                int[] first=new int[1],second=new int[1],repeat=new int[1];
                bitmap.CopyPixels(first,4,0);
                var advance=type.GetMethod("Next",flags);
                advance.Invoke(player,new object[]{null,EventArgs.Empty});
                bitmap.CopyPixels(second,4,0);
                advance.Invoke(player,new object[]{null,EventArgs.Empty});
                bitmap.CopyPixels(repeat,4,0);
                Assert(first[0]!=second[0] && first[0]==repeat[0],"GIF cache replays the same pixels in order");
                Assert(player.Suspend(true) && !timer.IsEnabled && !elapsed.IsRunning,"pausing stops GIF timer and timeline");
                Assert((long)budget.GetValue(null)==0,"pausing returns the GIF cache budget");
                var previousFrame=frameIndex.GetValue(player);
                var ticks=elapsed.ElapsedTicks;
                player.DetachTargets();
                type.GetMethod("Next",flags).Invoke(player,new object[]{null,EventArgs.Empty});
                Assert(elapsed.ElapsedTicks==ticks && previousFrame.Equals(frameIndex.GetValue(player)) && player.Preview==bitmap,
                    "late tick and detached targets leave paused frame intact");
                Assert(player.Suspend(false) && timer.IsEnabled && elapsed.IsRunning && player.Preview==bitmap,
                    "resuming preserves the decoded GIF");
                player.Dispose();
                Assert(!timer.IsEnabled && !elapsed.IsRunning && player.Preview==null,"stop releases GIF and timers");
                using(var file=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.None))
                    Assert(file.Length>0,"stop releases the media handle");
            }
        }
        finally
        {
            Engine.Decode(new string[0]);
            if(File.Exists(path)) File.Delete(path);
        }
    }

    /// <summary>用两块逻辑显示器验证身份、目标选择、规则、媒体和配置兼容性，不修改桌面或读写用户文件。</summary>
    static void CheckDisplays()
    {
        string a=new string('A',64),b=new string('B',64);
        var mirrors=DisplayTarget.SourceKey(new System.Collections.Generic.List<string>{"source-b","source-a"});
        Assert(DisplayMap.ValidKey(mirrors) && mirrors==DisplayTarget.SourceKey(new System.Collections.Generic.List<string>{"SOURCE-A","SOURCE-B"}) &&
            mirrors!=DisplayTarget.SourceKey(new System.Collections.Generic.List<string>{"source-a"}),"mirrored target has stable identity independent of order");
        Assert(DisplayTarget.SourceKey(new System.Collections.Generic.List<string>{"unknown",""})=="" &&
            DisplayTarget.SourceKey(new System.Collections.Generic.List<string>{"a","A"})=="","do not persist ambiguous or incomplete identities");
        var monitors=new System.Collections.Generic.List<DisplayTarget>{
            new DisplayTarget{Left=0,Top=0,Width=1920,Height=1080,Primary=true},
            new DisplayTarget{Left=-1920,Top=0,Width=1920,Height=1080},
            new DisplayTarget{Left=0,Top=-1080,Width=1920,Height=1080}};
        var plan=DisplayTarget.Layout(monitors,396,120);
        Assert(plan[1].Right==plan[0].Left && plan[2].Bottom==plan[0].Top && plan[0].Width==plan[2].Width &&
            plan[1].Left>=0 && plan[0].Right<=396 && plan[2].Top>=0,"three equal displays keep negative coordinates, alignment and primary placement");
        monitors.RemoveAt(2);
        monitors[0].Width=3072;
        monitors[0].Height=1920;
        monitors[1].Left=3072;
        monitors[1].Top=557;
        plan=DisplayTarget.Layout(monitors,396,120);
        Assert(plan[0].Right==plan[1].Left && plan[0].Top<plan[1].Top && plan[1].Width==120,"mixed DPI desktop keeps physical aspect and vertical offset");
        monitors.RemoveAt(0);
        Assert(DisplayTarget.Layout(monitors,396,120).Length==1,"one active Windows source gives one target");
        string[] legacy={"40","70","1","0","en-GB",@"C:\media\shared.gif","22","87","0","1"};
        int original=Engine.Decode(legacy);
        var map=Engine.Displays;
        Assert(original==1 && !map.Independent && map.Resolve(a)==map.Resolve(b) && !Engine.RestartOnCrash,
            "displays: old settings stay unified by default");
        map.Independent=true;
        var left=map.Resolve(a);
        var right=map.Resolve(b);
        Assert(left!=right && left.MediaPath==legacy[5] && right.BarTransparency==70 && left.Normal==original,
            "displays: inherit unified settings on first use");
        left.Targets[1]=2;
        left.Normal=Engine.Picture;
        left.PicturePath=@"C:\media\湖面.png";
        left.PicturePosition=14;
        left.PictureScale=53;
        left.PictureGlass=true;
        left.AutoAcrylic=true;
        left.DarkTint=0x884455;
        left.LetterMode=1;
        Assert(map.Shared.IconMode==0 && left.IconMode==0 && right.IconMode==0,"legacy profiles follow system icon colors");
        left.IconMode=2;
        right.IconMode=1;
        left.InputMode=2;
        right.ArrowMode=2;
        map.Shared.InputMode=1;
        left.Targets[Engine.Picture]=Engine.Motion;
        left.SplitGlass=true;
        right.Normal=Engine.Motion;
        right.MediaPath=@"C:\media\right.gif";
        right.PicturePath=@"C:\media\photo.png";
        right.Targets[Engine.Motion]=0;
        right.Position=75;
        right.Scale=38;
        right.MotionGlass=true;
        Assert(right.Targets[1]==-1 && map.Shared.Targets[1]==-1 && !map.Shared.AutoAcrylic,
            "displays: per-mode targets and colors are deep copies");
        var unknown=map.Resolve("");
        unknown.Normal=Engine.Split;
        Assert(map.Resolve("").Normal==1 && map.Resolve(b)==right && map.Shared.Normal==1,
            "displays: ambiguous identity cannot overwrite a profile");
        Engine.Editing=right;
        map.Selected=b;
        Engine.Source=DeliveryMode.PreferCloud;
        Engine.Fullscreen=FullscreenAction.Pause;
        var saved=Engine.Encode(map.Shared.Normal,false);
        Assert(saved[2]=="1" && saved[5]==legacy[5] && saved[6]=="22" && saved[7]=="87" &&
            saved[saved.Length-1]=="delivery-v1|cloud","displays: downgrade preserves unified values and delivery");
        int decoded=Engine.Decode(saved);
        map=Engine.Displays;
        right=map.Resolve(b);
        left=map.Resolve(a);
        Assert(left.InputMode==2 && left.ArrowMode==0 && right.InputMode==0 && right.ArrowMode==2 &&
            map.Shared.InputMode==1 && map.Shared.ArrowMode==0,"displays: tray selections follow display identity on reconnect");
        Assert(left.IconMode==2 && right.IconMode==1 && map.Shared.IconMode==0 && left.LetterMode==1,
            "displays: system icon colors round-trip independently of clock and display order");
        Assert(decoded==1 && map.Independent && map.Selected==b && Engine.Source==DeliveryMode.PreferCloud &&
            Engine.Fullscreen==FullscreenAction.Pause && right.Normal==Engine.Motion && left.Normal==Engine.Picture &&
            right.Position==75 && right.Scale==38 && right.MotionGlass && left.PicturePosition==14 && left.PictureScale==53 &&
            left.PictureGlass && left.AutoAcrylic && left.SplitGlass && left.LetterMode==1 && left.DarkTint==0x884455 &&
            left.PicturePath==@"C:\media\湖面.png" && right.MediaPath==@"C:\media\right.gif" && left.MediaPath==legacy[5],
            "displays: reconnect in reverse order after restart keeps independent files and geometry");
        var leftDecision=WindowDecision.Resolve(WindowCondition.Maximized,left.Normal,left.Targets[left.Normal],Engine.Fullscreen);
        var rightDecision=WindowDecision.Resolve(WindowCondition.Fullscreen,right.Normal,right.Targets[right.Normal],Engine.Fullscreen);
        Assert(leftDecision.Style==Engine.Motion && leftDecision.Override && leftDecision.Action==FullscreenAction.Keep &&
            rightDecision.Style==Engine.Motion && !rightDecision.Override && rightDecision.Action==FullscreenAction.Pause,
            "displays: maximized and fullscreen remain independent");
        map.Independent=false;
        map.Shared.Normal=2;
        Engine.Decode(Engine.Encode(2,true));
        map=Engine.Displays;
        Assert(map.Resolve(a)==map.Resolve(b) && map.Shared.Normal==2,"displays: unified temporarily takes precedence");
        map.Independent=true;
        Assert(map.Resolve(a).Normal==Engine.Picture && map.Resolve(b).Normal==Engine.Motion,
            "displays: offline preferences retained across unified edits");
        var corrupt=Array.ConvertAll(saved,row=>row.StartsWith("screen-v1|"+a+"|")?"screen-v1|"+a+"|999":row);
        Engine.Decode(corrupt);
        Assert(Engine.Displays.Resolve(a).Normal==1 && Engine.Displays.Resolve(b).Normal==Engine.Motion,
            "displays: damaged record isolated to one monitor");

        Action noOp=delegate{};
        // 2026/12/29 11:09:42  Xy9peng  未选文件时不分配媒体资源，图片、共享视频与独立视频不改变全局渲染方式。
        using(var blank=new GapMaterial(null,new DisplayProfile{MotionGlass=false,PictureGlass=false}))
        {
            var empty=new Dictionary<IntPtr,Segments.Layout>();
            var media=typeof(GapMaterial).GetField("motion",BindingFlags.Instance|BindingFlags.NonPublic);
            Assert(blank.Update(empty,Engine.Motion) && media.GetValue(blank)==null &&
                blank.Update(empty,Engine.Picture) && media.GetValue(blank)==null && !blank.Initialized,
                "empty animation and image with clear base do not allocate a player, window or compositor");
        }
        var beforeMode=System.Windows.Media.RenderOptions.ProcessRenderMode;
        System.Windows.Media.RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
        var pictureOnly=Motion.Acquire((IntPtr)4,map.Shared,true,noOp);
        Assert(System.Windows.Media.RenderOptions.ProcessRenderMode==System.Windows.Interop.RenderMode.SoftwareOnly,
            "static images do not request a continuous playback device");
        var first=Motion.Acquire((IntPtr)1,map.Shared,false,noOp);
        var second=Motion.Acquire((IntPtr)2,map.Shared,false,noOp);
        var other=Motion.Acquire((IntPtr)3,right,false,noOp);
        Assert(first==second && other!=first && first.SuspendTarget((IntPtr)1,true) && !second.Parked && !other.Parked,
            "displays: unified decoder shared and single-screen pause leaves others playing");
        second.ReleaseTarget((IntPtr)2,noOp);
        Assert(first.Parked && first.SuspendTarget((IntPtr)1,false) && !first.Parked,
            "displays: shared decoder parks only when all remaining screens pause");
        first.ReleaseTarget((IntPtr)1,noOp);
        Assert(System.Windows.Media.RenderOptions.ProcessRenderMode==System.Windows.Interop.RenderMode.SoftwareOnly,
            "independent media does not start a second interface rendering device");
        other.ReleaseTarget((IntPtr)3,noOp);
        Assert(System.Windows.Media.RenderOptions.ProcessRenderMode==System.Windows.Interop.RenderMode.SoftwareOnly,
            "leaving the last video preserves lightweight rendering when a photo remains");
        pictureOnly.ReleaseTarget((IntPtr)4,noOp);
        System.Windows.Media.RenderOptions.ProcessRenderMode=beforeMode;
        var apiA=new TestTransport{Displays=1};
        var apiB=new TestTransport{Displays=1};
        var one=new NativeTaskbar(apiA);
        var two=new NativeTaskbar(apiB);
        IntPtr client=(IntPtr)123;
        var front=one.Apply(client,1,67,null,left);
        var back=two.Apply(client,2,44,null,right);
        Assert(front==NativeResult.Active && back==NativeResult.Active &&
            (apiA.Current[(IntPtr)1]&0xffff)==0xff02 && (apiB.Current[(IntPtr)1]&0xffff)==0x3803,
            "displays: command built from the target profile rather than the editor");
        apiA.HoldRestore=true;
        Assert(!one.Restore(client) && two.Active && apiB.Current.Count==1,
            "displays: missing restore acknowledgement does not interrupt the other display");
        apiA.HoldRestore=false;
        Assert(one.Restore(client) && two.Restore(client),"displays: restore both endpoints independently");
        Engine.Decode(new string[0]);
    }

    static void CheckWindowPolicies()
    {
        Engine.Decode(new string[0]);
        Assert(!Engine.WatchWindows(0) && !Engine.AutoAcrylic && Engine.MaximizedFor(0)==-1 &&
            Engine.Fullscreen==FullscreenAction.Keep,"new and existing users opt in to window effects");
        var old=Engine.Encode(Engine.Picture,false);
        Array.Resize(ref old,27);
        Assert(Engine.Decode(old)==Engine.Picture && !Engine.WatchWindows(Engine.Picture) && !Engine.AutoAcrylic &&
            !Engine.RestartOnCrash,".11 settings keep normal mode without enabling window monitoring");
        var legacy=Engine.Encode(Engine.Split,true);
        Array.Resize(ref legacy,30);
        legacy[28]="2";
        legacy[29]="1";
        Assert(Engine.Decode(legacy)==Engine.Split && Engine.Fullscreen==FullscreenAction.Stop,
            "first .12 profile retains normal style and global fullscreen action");
        for(int n=0;n<Engine.Modes.Length;n++)
            Assert(Engine.MaximizedFor(n)==(n<Engine.Liquid?1:-1),"previous global target initializes legacy mode "+n);
        Engine.SetMaximized(Engine.Motion,2);
        Engine.SetMaximized(Engine.Split,-1);
        var snapshot=Engine.Encode(Engine.Motion,true);
        Engine.Decode(new string[0]);
        Assert(snapshot[29]=="2" && Engine.Decode(snapshot)==Engine.Motion && Engine.MaximizedFor(0)==1 &&
            Engine.MaximizedFor(Engine.Split)==-1 && Engine.MaximizedFor(Engine.Motion)==2 &&
            Engine.MaximizedFor(Engine.Picture)==1 && Engine.Fullscreen==FullscreenAction.Stop,
            "mode edits survive restart independently, last ordinary mode remains readable by first .12");
        legacy[28]="-1";
        legacy[29]="6";
        Assert(Engine.Decode(legacy)==Engine.Split && !Engine.WatchWindows(Engine.Split),"invalid legacy policies fail closed");
        snapshot[30]="1,9,2,garbage,-1";
        snapshot[28]="0";
        Engine.Decode(snapshot);
        Assert(Engine.MaximizedFor(0)==1 && Engine.MaximizedFor(1)==-1 && Engine.MaximizedFor(2)==2 &&
            Engine.MaximizedFor(3)==-1 && Engine.MaximizedFor(4)==-1 && Engine.MaximizedFor(5)==-1,
            "malformed or truncated target resets only its own rule");
        Assert(Engine.WatchWindows(0) && !Engine.WatchWindows(1) && !Engine.WatchWindows(2) &&
            !WindowDecision.Resolve(WindowCondition.Maximized,2,Engine.MaximizedFor(2),Engine.Fullscreen).Override,
            "inactive rules and same-style targets do not register unnecessary monitoring");
        Engine.Decode(new string[0]);
        using(var watcher=new WindowPolicy(delegate{throw new Exception("unexpected event");}))
        {
            watcher.Watch(false);
            Assert(watcher.Read(true)==WindowCondition.Normal,"disabled policy does not inspect the desktop");
        }
        var screen=new WindowPolicy.Box(0,0,1920,1080);
        var work=new WindowPolicy.Box(0,0,1920,1032);
        var left=new WindowPolicy.Box(-1920,-100,0,980);
        Assert(WindowPolicy.Classify(screen,screen,false,false)==WindowCondition.Fullscreen &&
            WindowPolicy.Classify(screen,screen,true,true)==WindowCondition.Fullscreen,
            "borderless and maximized fullscreen take precedence");
        Assert(WindowPolicy.Classify(new WindowPolicy.Box(-1919,-100,0,979),left,false,true)==WindowCondition.Fullscreen &&
            WindowPolicy.Classify(new WindowPolicy.Box(0,0,1910,1080),screen,false,true)==WindowCondition.Normal,
            "physical bounds tolerate one pixel only");
        Assert(WindowPolicy.Classify(work,screen,true,true)==WindowCondition.Maximized &&
            WindowPolicy.Classify(work,screen,true,false)==WindowCondition.Normal &&
            WindowPolicy.Classify(work,screen,false,true)==WindowCondition.Normal,
            "visible taskbar and actual maximization required, snapped window ignored");
        Assert(WindowPolicy.Classify(left,screen,true,true)==WindowCondition.Normal &&
            WindowPolicy.Classify(new WindowPolicy.Box(),screen,true,true)==WindowCondition.Normal,
            "offscreen and empty windows do not trigger rules");
        Assert(!WindowPolicy.IsApplication("WorkerW",0) && !WindowPolicy.IsApplication("Shell_TrayWnd",0) &&
            !WindowPolicy.IsApplication("Overlay",0x80) && !WindowPolicy.IsApplication("Panel",0x08000000) &&
            WindowPolicy.IsApplication("GameWindow",0),"desktop, taskbar and tool overlays are excluded");
        for(int mode=0;mode<Engine.Modes.Length;mode++)
        {
            int normal=(mode+1)%Engine.Modes.Length;
            Engine.SetMaximized(normal,mode);
            Engine.Fullscreen=FullscreenAction.Pause;
            var saved=Engine.Encode(normal,true);
            var max=WindowDecision.Resolve(WindowCondition.Maximized,normal,mode,Engine.Fullscreen);
            var back=WindowDecision.Resolve(WindowCondition.Normal,normal,mode,Engine.Fullscreen,true);
            Assert(max.Style==mode && max.Override && max.Action==FullscreenAction.Keep &&
                back.Style==normal && !back.Override && back.Action==FullscreenAction.Keep &&
                Engine.Decode(saved)==normal && Engine.MaximizedFor(normal)==mode &&
                Engine.Fullscreen==FullscreenAction.Pause && Engine.WatchWindows(normal),"temporary style restores normal mode "+mode);
        }
        var allModes=Engine.Encode(Engine.Motion,false);
        Engine.Decode(new string[0]);
        Engine.Decode(allModes);
        for(int source=0;source<Engine.Modes.Length;source++)
        {
            int target=Engine.MaximizedFor(source);
            var decision=WindowDecision.Resolve(WindowCondition.Maximized,source,target,Engine.Fullscreen);
            var fullscreen=WindowDecision.Resolve(WindowCondition.Fullscreen,source,target,Engine.Fullscreen,decision.Override);
            Assert(target==(source+Engine.Modes.Length-1)%Engine.Modes.Length && decision.Style==target && decision.Override && fullscreen.Style==target &&
                fullscreen.Action==FullscreenAction.Pause,"all distinct targets persist without chaining "+source);
        }
        foreach(FullscreenAction policy in Enum.GetValues(typeof(FullscreenAction)))
        {
            var initial=WindowDecision.Resolve(WindowCondition.Fullscreen,Engine.Motion,Engine.Picture,policy);
            var current=WindowDecision.Resolve(WindowCondition.Fullscreen,Engine.Motion,Engine.Picture,policy,true);
            var reset=WindowDecision.Resolve(WindowCondition.Fullscreen,Engine.Motion,-1,policy,true);
            Assert(initial.Style==Engine.Motion && !initial.Override && initial.Action==policy &&
                current.Style==Engine.Picture && current.Override && current.Action==policy &&
                reset.Style==Engine.Motion && !reset.Override,"fullscreen preserves source and honors "+policy);
        }
        Engine.MediaPath="movie.gif";
        Engine.PicturePath="photo.png";
        Engine.PictureSelected=true;
        Assert(Engine.CurrentPath=="photo.png" && Engine.MediaFile(Engine.Motion)=="movie.gif" &&
            Engine.MediaFile(Engine.Picture)=="photo.png","normal media editor does not change active media path");
        using(var player=new Motion(delegate{}))
        {
            Assert(player.Suspend(true) && player.Parked && player.Suspend(true) && player.Suspend(false) &&
                !player.Parked && player.Suspend(false),"media pause and resume are repeatable before first frame");
        }
        using(var material=new GapMaterial())
        {
            material.Park();
            material.ParkForDisplayChange();
            material.Park();
            Assert(!material.Initialized && material.Preview==null,"idle pause does not allocate taskbar rendering objects");
        }
        Engine.Decode(new string[0]);
    }

    static void CheckWindowControls(System.Windows.Controls.Grid panel)
    {
        int changed=0;
        var rules=new WindowSettings(panel,0,delegate{changed++;});
        var full=(System.Windows.Controls.ComboBox)panel.FindName("FullWindow");
        var max=(System.Windows.Controls.ComboBox)panel.FindName("MaxWindow");
        var untinted=(System.Windows.Controls.CheckBox)panel.FindName("Untinted");
        bool valid=full.SelectedIndex==0 && max.SelectedIndex==0 && untinted.IsChecked==false &&
            changed==0 && full.Items.Count==3 && max.Items.Count==Engine.Modes.Length+1;
        var names=new[]{"KeepEffect","PauseDraw","StopDraw"};
        for(int i=0;i<full.Items.Count;i++)
        {
            full.SelectedIndex=i;
            valid&=(string)((System.Windows.Controls.ComboBoxItem)full.Items[i]).Content==Locale.Text(names[i]) &&
                (int)Engine.Fullscreen==i && Engine.WatchWindows(0)==(i!=0);
        }
        full.SelectedIndex=0;
        for(int i=0;i<max.Items.Count;i++)
        {
            max.SelectedIndex=i;
            valid&=(string)((System.Windows.Controls.ComboBoxItem)max.Items[i]).Content==Locale.Text(i==0?"UseNormal":Engine.Modes[i-1]) &&
                Engine.MaximizedFor(0)==i-1 && Engine.WatchWindows(0)==(i>1);
        }
        max.SelectedIndex=0;
        untinted.IsChecked=true;
        untinted.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        valid&=Engine.AutoAcrylic;
        untinted.IsChecked=false;
        untinted.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        Assert(valid && !Engine.AutoAcrylic && !Engine.WatchWindows(0) && changed==Engine.Modes.Length+6,"localized window controls "+Locale.Codes[Locale.Index]);
        var section=(FrameworkElement)panel.FindName("WindowRules");
        var home=(FrameworkElement)panel.FindName("HomeSettings");
        var console=(FrameworkElement)panel.FindName("ConsolePage");
        var label=(System.Windows.Controls.TextBlock)panel.FindName("MaxWindowLabel");
        var shared=(System.Windows.Controls.TextBlock)panel.FindName("FullWindowLabel");
        Assert(home.IsAncestorOf(section) && section.IsAncestorOf(full) && section.IsAncestorOf(max) &&
            !console.IsAncestorOf(section) && shared.Text.Contains(Locale.Text("GlobalScope")),
            "window rules on home page with global fullscreen scope "+Locale.Codes[Locale.Index]);
        full.SelectedIndex=2;
        for(int i=0;i<Engine.Modes.Length;i++)
        {
            int before=changed;
            rules.SelectMode(i);
            valid&=max.SelectedIndex==0 && changed==before;
            max.SelectedIndex=(i+1)%Engine.Modes.Length+1;
            valid&=changed==before+1;
        }
        int edits=changed;
        for(int i=Engine.Modes.Length-1;i>=0;i--)
        {
            rules.SelectMode(i);
            valid&=max.SelectedIndex==(i+1)%Engine.Modes.Length+1 && label.Text.Contains(Locale.Text(Engine.Modes[i])) &&
                full.SelectedIndex==2 && Engine.Fullscreen==FullscreenAction.Stop && changed==edits;
        }
        Assert(valid,"switching modes restores each dropdown without writes or fullscreen changes "+Locale.Codes[Locale.Index]);
        for(int i=0;i<Engine.Modes.Length;i++) Engine.SetMaximized(i,-1);
        rules.SelectMode(0);
        full.SelectedIndex=0;
        panel.Measure(new Size(464,double.PositiveInfinity));
        panel.Arrange(new Rect(panel.DesiredSize));
        panel.UpdateLayout();
        var row=(FrameworkElement)panel.FindName("DisplayRow");
        var choice=(System.Windows.Controls.Button)panel.FindName("DisplayChoice");
        var separate=(System.Windows.Controls.CheckBox)panel.FindName("Independent");
        var labelScreen=(System.Windows.Controls.TextBlock)panel.FindName("DisplayLabel");
        var grid=(FrameworkElement)panel.FindName("ModesGrid");
        bool single=row.Visibility==Visibility.Collapsed;
        WindowSettings.ShowDisplaySelector(panel,2,false);
        bool uniform=row.Visibility==Visibility.Visible && !choice.IsEnabled;
        WindowSettings.ShowDisplaySelector(panel,2,true);
        bool expanded=choice.IsEnabled && grid.Height==110;
        WindowSettings.ShowDisplaySelector(panel,1,true);
        Assert(uniform && expanded && row.Visibility==Visibility.Collapsed && !choice.IsEnabled && grid.Height==128,
            "single display hides selector after disconnect "+Locale.Codes[Locale.Index]);
        WindowSettings.ShowDisplaySelector(panel,2,true);
        string title="★ "+Locale.Text("DisplayName")+" 2";
        var displayTitle=(System.Windows.Controls.TextBlock)panel.FindName("DisplayTitle");
        displayTitle.Text=title;
        panel.Measure(new Size(464,double.PositiveInfinity));
        panel.Arrange(new Rect(panel.DesiredSize));
        panel.UpdateLayout();
        var text=new System.Windows.Media.FormattedText(title,System.Globalization.CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,new System.Windows.Media.Typeface(choice.FontFamily,choice.FontStyle,choice.FontWeight,choice.FontStretch),
            choice.FontSize,System.Windows.Media.Brushes.Black,1.0);
        Assert(single && row.Visibility==Visibility.Visible && choice.IsEnabled && labelScreen.Text==Locale.Text("Independent") && separate.Focusable && choice.Focusable &&
            displayTitle.ActualWidth>=text.Width && choice.ActualHeight>=28 && row.ActualWidth<=421 &&
            System.Windows.Controls.ToolTipService.GetInitialShowDelay(choice)==500,
            "multi-display selector: focus, hint and width "+Locale.Codes[Locale.Index]);
        displayTitle.Text="";
        WindowSettings.ShowDisplaySelector(panel,1,false);
        panel.Measure(new Size(464,double.PositiveInfinity));
        panel.Arrange(new Rect(panel.DesiredSize));
        panel.UpdateLayout();
        var view=(System.Windows.Controls.ScrollViewer)panel.FindName("HomeScroll");
        double free=((FrameworkElement)panel.FindName("HomePage")).ActualHeight-home.ActualHeight;
        Assert(section.ActualHeight>0 && max.ActualHeight>=28 && full.ActualHeight>=28 &&
            full.TranslatePoint(new Point(0,full.ActualHeight),view).Y<=view.ActualHeight &&
            label.TranslatePoint(new Point(label.ActualWidth,0),panel).X<=max.TranslatePoint(new Point(),panel).X &&
            shared.TranslatePoint(new Point(shared.ActualWidth,0),panel).X<=full.TranslatePoint(new Point(),panel).X,
            "homepage window rules visible and labels fit "+Locale.Codes[Locale.Index]+" remaining="+free);
        var news=(FrameworkElement)panel.FindName("HomeNews");
        var settings=(FrameworkElement)panel.FindName("MediaOptions");
        var options=(FrameworkElement)panel.FindName("BarOptions");
        var preview=(FrameworkElement)panel.FindName("PreviewFrame");
        bool visible=view.IsAncestorOf(news) && news.ActualHeight>=64 && free>=74 &&
            news.TranslatePoint(new Point(0,news.ActualHeight),view).Y<=view.ActualHeight+1;
        settings.Visibility=options.Visibility=Visibility.Visible;
        preview.Height=204;
        panel.Measure(new Size(464,double.PositiveInfinity));
        panel.Arrange(new Rect(panel.DesiredSize));
        panel.UpdateLayout();
        visible&=view.ScrollableHeight>0 && news.TranslatePoint(new Point(),home).Y>=home.ActualHeight;
        view.ScrollToEnd();
        panel.UpdateLayout();
        visible&=news.TranslatePoint(new Point(0,news.ActualHeight),view).Y<=view.ActualHeight+1 &&
            ((FrameworkElement)panel.FindName("HomeRelease")).ActualHeight>0 &&
            ((FrameworkElement)panel.FindName("HomeNotice")).ActualHeight>0;
        Assert(visible,"home release and announcement remain accessible when media expands "+Locale.Codes[Locale.Index]);
        view.ScrollToTop();
        options.Visibility=settings.Visibility=Visibility.Collapsed;
        preview.Height=142;
    }

    static void CheckNewOptions()
    {
        Assert(Engine.Decode(new[]{"100","67","4","0","yue-HK","test.gif","13","64","0"})==Engine.Motion &&
            Engine.MediaPath=="test.gif" && Engine.Position==13 && Engine.Scale==64 && !Engine.Notifications &&
            !Engine.RestartOnCrash && Locale.Index==3,"media and language preferences");
        Assert(Engine.Decode(new[]{"90","50","0","0"})==0 && Engine.Notifications && !Engine.RestartOnCrash &&
            Engine.Position==50 && Engine.Scale==100 && Engine.MediaPath=="","upgrade preserves settings and enables notices");
        Engine.Decode(new[]{"100","60","4","1","en-GB","","-1","200","1"});
        Assert(Engine.Position==50 && Engine.Scale==100 && Locale.Index==5,"layout preference bounds");
        Assert(Engine.ColorValue(Engine.Motion)==0,"animation defaults to a transparent base");
        Assert(Motion.Fit(3072,72,360,72,100,0)==new Rect(0,0,360,72),"animation left");
        Assert(Motion.Fit(1920,48,360,72,50,100)==new Rect(1800,12,120,24),"animation right and scaled");
        Assert(Motion.Fit(120,48,8000,10,110,110)==new Rect(0,23,120,1),"panoramic frame clamped");
        Assert(Motion.Fit(1,0,100,100,100,10).IsEmpty,"invalid surface");
        bool bounded=true;
        foreach(int pos in new[]{-1,0,33,50,99,100,101})
        foreach(int scale in new[]{-50,5,55,100,101})
        foreach(int width in new[]{1,72,500,7680})
        foreach(int height in new[]{1,24,1080})
        {
            var r=Motion.Fit(1920,48,width,height,scale,pos);
            bounded&=r.Left>=0 && r.Right<=1920 && r.Top>=0 && r.Bottom<=48 && r.Width>0 && r.Height>0;
        }
        Assert(bounded,"588 media bounds combinations");
        Assert(!Motion.Local(@"\\server\share\danger.gif") && !Motion.Local("https://example.com/a.mp4") &&
            !Motion.Local(@"C:\foo.m3u") && !Motion.Local(@"C:\file.exe:stream.gif"),"reject remote paths, playlists and streams");

        var sample=System.Text.Encoding.UTF8.GetBytes("{\"tag_name\":\"v1.0.20261223.10\",\"draft\":false,\"prerelease\":false,"+
            "\"body\":\"<!-- ClearBar:n1 -->测试公告<!-- /ClearBar -->\"}");
        var result=Updates.Decode(sample,"1.0.20261223.02");
        Assert(result.NewVersion && result.Id=="" && result.Notice=="" && result.Notes=="","strip legacy inline announcement");
        result.ReadNotice(System.Text.Encoding.UTF8.GetBytes("n1"));
        Assert(result.Unseen("","") && !result.Unseen(result.Tag,result.Id) && result.Unseen(result.Tag,"old"),"deduplicate notifications");
        result=Updates.Decode(sample,"1.0.20261224.01");
        result.ReadNotice(System.Text.Encoding.UTF8.GetBytes("n1"));
        Assert(!result.NewVersion && result.Unseen("","") && !result.Unseen("",result.Id),"new notice without upgrade");
        Assert(Updates.ParseVersion("1.0.20261223.02")==Updates.ParseVersion("v1.0.20261223.2"),"numeric versions");
        bool rejected=false;
        try {Updates.ParseVersion("1.0.20261223.01/other");}catch(InvalidDataException){rejected=true;}
        Assert(rejected,"reject malformed tag");
        rejected=false;
        try {Updates.Decode(new byte[262145],"1.0.20261223.02");}catch(InvalidDataException){rejected=true;}
        Assert(rejected,"reject oversized response");
        rejected=false;
        try {Updates.Decode(System.Text.Encoding.UTF8.GetBytes("{\"tag_name\":\"1.0.20261223.05\",\"draft\":false,\"prerelease\":true}"),"1.0.20261223.02");}
        catch(InvalidDataException){rejected=true;}
        Assert(rejected,"reject preview");
    }

    sealed class TestTransport : NativeTransport
    {
        internal uint Explorer=42;
        internal int Receivers=2,Displays=2,Connects,Failures;
        // 2026/12/29 10:04:26  Xy9peng  单独模拟仅布局被拒，记录真实发包次数。
        internal bool RejectSecond,HoldRestore,RecognizeStart,Older,RefuseLayout;
        internal int StartRequests,StartFlags;
        internal int Appearance,Queries;
        /// <summary>只对测试任务栏 bar 的当前 receiver 返回合成状态并统计查询数，无系统访问。</summary>
        internal override int AppearanceStatus(IntPtr bar,IntPtr receiver)
        {
            Queries++;
            return Receiver(bar)==receiver?Appearance:-1;
        }
        internal bool Recycled;
        internal override int ReadAppearance(IntPtr receiver,uint timeout)
        {
            Queries++;
            int status=CurrentReceiver((IntPtr)1)==receiver?Appearance:-1;
            if(Recycled)Receivers=0;
            return status;
        }
        /// <summary>返回测试任务栏 bar 的能力，测试不连接系统任务栏。</summary>
        internal override bool? StartSupport(IntPtr bar){return !Older;}
        internal override bool SendStart(IntPtr bar,IntPtr receiver,IntPtr client,byte[] data,out bool applied)
        {
            StartRequests++;
            StartFlags=data[4];
            applied=!Older && RecognizeStart && (!RefuseLayout || (data[4]&1)==0);
            return !Older && Send(bar,receiver,client,BitConverter.ToInt32(data,0));
        }
        internal bool Bridge=true,HasPrevious;
        internal override IntPtr CurrentReceiver(IntPtr bar)
        {
            return (int)bar<=Receivers?(IntPtr)(Explorer*100+(int)bar):IntPtr.Zero;
        }
        internal int Now,Result=unchecked((int)0x80070005);
        internal System.Threading.Tasks.Task<int> Pending;
        internal List<NativeStage> Stages=new List<NativeStage>();
        internal override int Ticks { get { return Now; } }
        internal override bool HasBridge(IntPtr bar){return Bridge;}
        internal override void Trace(NativeStage stage,int elapsed,int ready,int total,int code){Stages.Add(stage);}
        internal Dictionary<IntPtr,int> Current=new Dictionary<IntPtr,int>();
        internal override uint Shell { get { return Explorer; } }
        internal override List<IntPtr> Bars()
        {
            var bars=new List<IntPtr>();
            for(int i=1;i<=Displays;i++) bars.Add((IntPtr)i);
            return bars;
        }
        internal override IntPtr Receiver(IntPtr bar)
        {
            if(Previous)return HasPrevious?(IntPtr)(Explorer*100+50+(int)bar):IntPtr.Zero;
            return CurrentReceiver(bar);
        }
        internal override bool Send(IntPtr bar,IntPtr receiver,IntPtr client,int command)
        {
            if(receiver!=Receiver(bar)) throw new Exception("stale endpoint");
            if(command==0)
            {
                if(HoldRestore) return false;
                Current.Remove(bar);
                return true;
            }
            Current[bar]=command;
            return !(RejectSecond && bar==(IntPtr)2);
        }
        internal override void Report(int error){Failures++;}
        internal override System.Threading.Tasks.Task<int> Connect(uint expected)
        {
            if(expected!=Explorer) throw new Exception("stale shell");
            Connects++;
            return Pending??System.Threading.Tasks.Task.FromResult(Result);
        }
    }

    static void CheckDiscovery()
    {
        var client=(IntPtr)7;
        var api=new TestTransport{Receivers=0,Bridge=false,Result=unchecked((int)0x80070490)};
        var native=new NativeTaskbar(api);
        Func<NativeResult> apply=()=>native.Apply(client,0,0);
        Assert(apply()==NativeResult.Waiting && api.Connects==0 && api.Stages[0]==NativeStage.Bridge,
            "wait for taskbar bridge before opening XAML");
        api.Now=200;
        api.Bridge=true;
        Assert(apply()==NativeResult.Waiting && api.Connects==1,"transient connection failure waits");
        api.Now=999;
        Assert(apply()==NativeResult.Waiting && api.Connects==1,"retry respects backoff");
        api.Now=1000;
        api.Result=0;
        Assert(apply()==NativeResult.Waiting && api.Connects==2 && api.Stages.Contains(NativeStage.Retry),
            "single bounded XAML retry");
        api.Now=7499;
        api.Receivers=1;
        Assert(apply()==NativeResult.Waiting && !native.Active,"partial discovery leaves both displays alone");
        api.Now=7500;
        Assert(apply()==NativeResult.Fallback && native.LastError==258 && api.Connects==2 &&
            api.Stages[api.Stages.Count-1]==NativeStage.Partial,"7.5 second deadline includes retry and partial receivers");
        api.Now=9500;
        Assert(!native.LateReady(),"late partial result keeps compositor active");
        api.Receivers=2;
        api.Now=12499;
        Assert(!native.LateReady(),"no continuous retry during fallback");
        api.Now=12500;
        Assert(native.LateReady() && apply()==NativeResult.Active && api.Connects==2 && native.LastError==0 &&
            api.Stages.Contains(NativeStage.Late),"all late receivers activate without another connection");
        int count=api.Stages.Count;
        for(int i=0;i<600;i++) apply();
        Assert(api.Stages.Count==count && api.Connects==2,"steady heartbeats produce no new traces or connections");
        api.Current.Remove((IntPtr)2);
        api.Displays=api.Receivers=1;
        Assert(apply()==NativeResult.Active && native.Count==1,"unplug releases missing display");
        api.Displays=2;
        Assert(apply()==NativeResult.Waiting && api.Current.Count==0,"replug restores primary until both are ready");
        api.Receivers=2;
        Assert(apply()==NativeResult.Active && native.Count==2 && api.Connects==2,"replug reuses both receivers");
        native.Restore(client);
        native.Retry();
        api.Now+=3600000;
        api.Displays=0;
        Assert(apply()==NativeResult.Waiting && !native.PollSoon && !native.Active,"resume with no taskbar does not busy poll");
        api.Displays=2;
        Assert(apply()==NativeResult.Active && native.Count==2,"resume reacquires both displays");
        native.Restore(client);
        api=new TestTransport{Receivers=0,Result=0};
        native=new NativeTaskbar(api);
        apply();
        api.Now=7500;
        Assert(apply()==NativeResult.Fallback && api.Stages[api.Stages.Count-1]==NativeStage.Wait &&
            native.LastError==258,"completed API with missing endpoints reports Wait timeout");
        api.Now+=2000;
        api.Receivers=2;
        Assert(native.LateReady() && apply()==NativeResult.Active && api.Connects==1,"late XAML after 0x102 avoids duplicate initialization");
        native.Restore(client);
        // 升级后初始化成功，但新端点迟迟未出现。只借用同一任务栏已验证的旧材质，随后先还原再交接。
        api=new TestTransport{Displays=1,Receivers=0,Result=0,HasPrevious=true,Appearance=0x43490000};
        native=new NativeTaskbar(api);
        var requested=new DisplayProfile{InputMode=1,ArrowMode=2,LetterMode=2,IconMode=1};
        Assert(apply()==NativeResult.Waiting && !api.Previous,"new endpoint has priority during discovery");
        api.Now=7800;
        Assert(native.Apply(client,0,0,null,requested)==NativeResult.Active && native.Compatibility &&
            api.Current[(IntPtr)1]==(1|(100<<8)) && api.StartRequests==0 && api.Connects==1,
            "reuse verified previous material after a successful init and a missing receiver");
        api.Receivers=1;
        api.Appearance=-1;
        Assert(apply()==NativeResult.Active && native.Compatibility && api.Current.Count==1,
            "keep working material until a late current receiver acknowledges");
        int probes=api.Queries;
        Assert(apply()==NativeResult.Active && api.Queries==probes,"do not probe a hung replacement on every frame");
        api.Now+=2200;
        api.Appearance=0;
        Assert(apply()==NativeResult.Active && native.Compatibility,"ignore unrecognized current endpoint");
        api.Now+=2200;
        api.Appearance=0x43490000;
        api.Recycled=true;
        Assert(apply()==NativeResult.Active && native.Compatibility,"a receiver lost during negotiation cannot take ownership");
        api.Recycled=false;
        api.Receivers=1;
        api.Now+=2200;
        api.HoldRestore=true;
        Assert(apply()==NativeResult.Restoring && api.Previous,"never layer generations on failed restore");
        api.HoldRestore=false;
        Assert(native.Apply(client,0,0,null,requested)==NativeResult.Active && !native.Compatibility &&
            api.Connects==1 && (api.Current[(IntPtr)1]>>20)==9,"prefer late current endpoint after releasing old material");
        native.Restore(client);
        api=new TestTransport{Displays=1,Receivers=0,Result=0,HasPrevious=true,Appearance=-1};
        native=new NativeTaskbar(api);
        apply();
        api.Now=7800;
        Assert(apply()==NativeResult.Fallback && !api.Previous && api.Current.Count==0,
            "no compatibility writes without a response from the previous receiver");
        var source=new System.Threading.Tasks.TaskCompletionSource<int>();
        api=new TestTransport{Receivers=0,Pending=source.Task,Now=int.MaxValue-100};
        native=new NativeTaskbar(api);
        apply();
        native.Retry();
        apply();
        api.Now=unchecked(api.Now+7500);
        Assert(apply()==NativeResult.Fallback && api.Connects==1 && api.Stages[api.Stages.Count-1]==NativeStage.Connect,
            "pending worker is not duplicated across a manual retry or clock wrap");
        source.SetResult(0);
        foreach(int wait in new[]{2000,3000,7000}){api.Now+=wait;native.LateReady();}
        api.Receivers=2;
        Assert(!native.LateReady() && apply()==NativeResult.Fallback,"late checks stop after three probes");
        // 桌面恢复过慢时，三次短检查结束才出现端点。正常合成不受影响，双路径都失败时读取就绪回执。
        api.Appearance=-1;
        Assert(!native.LateReady(true) && api.Connects==1,"a hung endpoint cannot replace a missing composite");
        api.Appearance=0x43490000;
        Assert(native.LateReady(true) && apply()==NativeResult.Active && api.Connects==1,
            "failed composite can reclaim a verified endpoint after the late window");
        native.Restore(client);
        api=new TestTransport{Receivers=0,Bridge=false};
        native=new NativeTaskbar(api);
        apply();
        api.Now=7500;
        Assert(apply()==NativeResult.Fallback && !native.LateReady(true) && api.Connects==0,
            "resume without a XAML bridge does not start diagnostics");
        api.Bridge=true;
        api.Result=0;
        Assert(native.LateReady(true) && apply()==NativeResult.Waiting && api.Connects==1,
            "resume starts discovery when the previously missing bridge is actually available");
        api.Receivers=2;
        Assert(apply()==NativeResult.Active,"reconnected island recovers without application restart");
        api.RejectSecond=true;
        api.Appearance=0x43490000;
        Assert(apply()==NativeResult.Fallback && !native.LateReady(false) && native.LateReady(true) &&
            apply()==NativeResult.Fallback && !native.LateReady(true) && api.Failures==3,
            "same permanently rejecting endpoint is not repeatedly reapplied");
        api.RejectSecond=false;
        api.Explorer++;
        Assert(apply()==NativeResult.Active && native.LastError==0,"new Explorer clears old timeout");
        api=new TestTransport{Receivers=0,Result=unchecked((int)0x8001010A)};
        native=new NativeTaskbar(api);
        apply();
        api.Now=800;
        Assert(apply()==NativeResult.Fallback && apply()==NativeResult.Fallback && api.Connects==2 &&
            !native.LateReady() && api.Failures==1,"repeat RPC failure stops after one retry");
        Assert(native.CanRediscover,"desktop recovery may retry a transient failure");
        api=new TestTransport{Receivers=0,Result=unchecked((int)0x8000FFFF)};
        native=new NativeTaskbar(api);
        Assert(apply()==NativeResult.Fallback && !native.CanRediscover && !native.LateReady(true),
            "unexpected initialization failure does not loop");
        api.Receivers=2;
        api.Appearance=-1;
        Assert(!native.LateReady(true),"ignore a late receiver without a valid appearance response");
        api.Appearance=0x43490000;
        Assert(!native.LateReady() && native.LateReady(true) && apply()==NativeResult.Active && api.Connects==1,
            "a healthy existing XAML receiver can replace failed capture without another initialization");
        native.Restore(client);
        api=new TestTransport{Receivers=0,Result=unchecked((int)0x80070005)};
        native=new NativeTaskbar(api);
        Assert(apply()==NativeResult.Fallback && !native.CanRediscover,"permission failure remains a hard failure");
        api.Receivers=2;
        api.Appearance=0x43490000;
        Assert(!native.LateReady(true) && api.Connects==1 && api.Queries==0,"failed composite never overrides a permission failure");
    }

    /// <summary>验证独立图片设置、按键超时与重置、公告去重、邮件编码和桌面短片的时限。仅使用内存或本次临时图片，无参数及返回值。</summary>
    static void CheckExpansion()
    {
        Engine.Decode(new[]{"55","60","4","1","en-US","movie.gif","81","73","0"});
        Assert(!Engine.Notices && !Engine.SplitGlass && Engine.Tint==Engine.DefaultTint,"no unexpected upgrade opt-ins");
        Engine.PicturePath="photo.png";
        Engine.PictureScale=35;
        Engine.PicturePosition=91;
        Engine.Tint=0xEB6B26;
        Engine.SplitGlass=Engine.Notices=true;
        Engine.Unlocked=3;
        Engine.Theme=1;
        var saved=Engine.Encode(Engine.Picture,true);
        Assert(Engine.Decode(saved)==5 && Engine.CurrentPath=="photo.png" && Engine.CurrentPosition==91 &&
            Engine.CurrentScale==35 && Engine.Scale==73 && Engine.Position==81 && Engine.MediaPath=="movie.gif","separate image and movie profiles");
        Assert(Engine.SplitGlass && Engine.Notices && !Engine.Notifications && Engine.Theme==1 && Engine.Unlocked==3,"independent preferences");
        Assert(Engine.ColorValue(1)==0x66266BEB && Engine.ColorValue(5)==0,"RGB tint and image backing");
        saved[13]="bad";
        saved[17]="7";
        Engine.Decode(saved);
        Assert(Engine.Tint==Engine.DefaultTint && Engine.Theme==0,"malformed theme or tint");
        Assert(!Motion.Local(@"C:\demo.mp4",true) && !Motion.Local(@"\\server\test.jpg",true) &&
            !Motion.Local(@"C:\demo.png") && !Motion.Local(@"C:\demo.exe:photo.bmp",true),"media filters and network rejection");
        string file=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".png");
        try
        {
            using(var image=new System.Drawing.Bitmap(1920,1080))
            {
                image.SetPixel(0,0,System.Drawing.Color.Teal);
                image.Save(file,System.Drawing.Imaging.ImageFormat.Png);
            }
            var still=Motion.LoadStill(file);
            File.Delete(file);
            Assert(still.IsFrozen && still.PixelHeight==256 && still.PixelWidth<=456,"static decode bounded and file unlocked");
        }
        finally {if(File.Exists(file)){File.Delete(file);}}
        var seq=new Sequence();
        long now=0;
        int signal=0,feedback=0;
        foreach(var key in new[]{Key.Up,Key.Up,Key.Down,Key.Down,Key.Left,Key.Right,Key.Left,Key.Right,Key.B,Key.A,Key.B,Key.A,Key.Return})
        {
            signal=seq.Push(key,now+=10000);
            if(signal<0){feedback++;}
        }
        Assert(signal==1 && feedback==12,"star unlock and inclusive ten-second intervals");
        seq.Push(Key.Up,now);
        Assert(seq.Push(Key.X,now)==0 && seq.Push(Key.Down,now)==0,"wrong key clears progress");
        seq.Push(Key.H,now);
        foreach(var key in new[]{Key.J,Key.J,Key.S,Key.D,Key.K,Key.L}){signal=seq.Push(key,now+=10001);}
        Assert(signal==0,"timeout prevents partial activation");
        feedback=0;
        foreach(var key in new[]{Key.H,Key.J,Key.J,Key.S,Key.D,Key.K,Key.L})
        {
            signal=seq.Push(key,now+=100);
            if(signal!=0){feedback++;}
        }
        Assert(signal==2 && feedback==1 && NightArt.Length<10,"Christmas only signals on completion");
        var notice=new Updates();
        notice.ReadNotice(System.Text.Encoding.UTF8.GetBytes("Hello\n公告"));
        string first=notice.Id;
        notice.ReadNotice(System.Text.Encoding.UTF8.GetBytes(" Hello\r\n公告  "));
        Assert(!notice.Unseen("",first) && notice.Notice=="Hello\n公告","phone editing dedupe");
        notice.ReadNotice(System.Text.Encoding.UTF8.GetBytes("New"));
        Assert(notice.Unseen("",first),"announcement independent of release");
        notice.ReadNotice(new byte[0]);
        Assert(notice.Id=="" && !notice.Unseen("",first),"withdraw notice silently");
        bool rejected=false;
        try {notice.ReadNotice(new byte[4097]);}catch(InvalidDataException){rejected=true;}
        Assert(rejected,"oversized bulletin rejected");
        for(int index=0;index<4;index++)
        {
            var form=Feedback.Encode(index,"A&B","测试\n• +","","1.0.20261224.07");
            Assert(Uri.UnescapeDataString(form).Contains("&body=测试\n• +&contact=") && !form.Contains("&diag="),
                "no hidden diagnosis in feedback body for category "+index);
            Assert(form.StartsWith("kind="+index+"&title=A%26B") && form.Contains("%0A") &&
                !form.Contains("Users") && !form.Contains("Gmail"),"private feedback category "+index);
        }
        Assert(Feedback.Encode(4,"title","body","","1")==null && Feedback.Encode(0,"a\nb","x","","1")==null &&
            Feedback.Encode(0,"title","x","bad","1")==null && Feedback.Encode(0," ","x","","1")==null,
            "reject invalid categories, headers, contacts and empty title");
        foreach(double second in new[]{0.0,1.5,4.2,7.7,9.3})
        {
            var art=new NightArt(2,true,false){Time=second};
            art.Measure(new Size(800,450));
            art.Arrange(new Rect(0,0,800,450));
            var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(800,450,96,96,System.Windows.Media.PixelFormats.Pbgra32);
            bitmap.Render(art);
            Assert(!art.IsHitTestVisible && bitmap.PixelWidth==800,"transparent holiday frame "+second);
        }
    }

    /// <summary>用模拟时钟、旧设置和内存公告核对频率与节日边界。仅修改测试进程中的偏好，无参数或返回值。</summary>
    static void CheckCalendar()
    {
        Engine.Decode(new string[0]);
        var clock=new NewsSchedule();
        Assert(Engine.ReleaseMinutes==360 && clock.Due(4999,true,true)==0 && clock.Due(5000,true,true)==3,
            "default interval and delayed first check");
        foreach(int minutes in new[]{10,30,120,360,1440})
        {
            Engine.ReleaseMinutes=minutes;
            var settings=Engine.Encode(0,true);
            Engine.Decode(settings);
            clock.Start(30000,3,Engine.ReleaseMinutes);
            long next=30000+60000L*minutes;
            Assert(Engine.ReleaseMinutes==minutes && clock.Due(89999,true,true)==0 &&
                clock.Due(90000,true,true)==2 && clock.Due(next-1,true,false)==0 &&
                clock.Due(next,true,false)==1 && clock.Due(next,false,false)==0,"schedule minutes "+minutes);
        }
        var prior=Engine.Encode(0,true);
        prior[18]="1";
        Engine.Decode(prior);
        Assert(Engine.ReleaseMinutes==360,"unsupported interval fallback");
        Array.Resize(ref prior,18);
        Engine.Decode(prior);
        Assert(Engine.ReleaseMinutes==360 && Engine.Encode(0,true)[19]=="0",".05 settings compatible");
        var notice=new Updates();
        notice.ReadNotice(new byte[]{65});
        Assert(notice.FollowNotice(true,"") && !notice.FollowNotice(false,"") &&
            !notice.FollowNotice(true,notice.Id),"only newly received announcements trigger enabled release checks");
        notice.ReadNotice(new byte[0]);
        Assert(!notice.FollowNotice(true,"old"),"withdrawn bulletin does not request a release");
        clock.Start(95000,1,30);
        Assert(clock.NoticeAt==90000 && clock.ReleaseAt==1895000,"follow up leaves announcement schedule intact");
        var seasonal=Engine.Encode(0,true);
        seasonal[16]="0";
        seasonal[17]="2";
        seasonal[19]="20262";
        Engine.Decode(seasonal);
        Assert(Engine.Theme==0 && Engine.Unlocked==0 && Engine.Encode(0,true)[19]=="0","legacy automatic holiday expires without unlocking Christmas");
        seasonal[16]="2";
        Engine.Decode(seasonal);
        Assert(Engine.Theme==2 && Engine.Unlocked==2,"explicit holiday unlock and selection survive upgrade");
        seasonal[17]="0";
        Engine.Decode(seasonal);
        Assert(Engine.Theme==0 && Engine.Unlocked==2,"disabled holiday stays disabled but available");
        seasonal[16]=seasonal[17]="1";
        Engine.Decode(seasonal);
        Assert(Engine.Theme==1 && Engine.Unlocked==1,"independent star theme retained");
        Engine.Decode(new string[0]);
    }

    /// <summary>用模拟时钟、内存请求和合成日志验证超时与并发。只写测试结果，不访问网络或启动安装器。</summary>
    static void CheckDelivery()
    {
        var clock=new NewsSchedule();
        clock.BeginRelease(5000,360);
        clock.Follow(5100);
        clock.ReleaseResult(5800,true);
        Assert(clock.CheckOrigin(5800),"a follow-up checks the official version even with a warm mirror");
        Assert(clock.Due(5800,true,false)==1 && clock.BeginRelease(5801,360),"notice during a pending release query queues a follow-up");
        clock.ReleaseResult(6000,true);
        Assert(clock.Due(95800,true,false)==0 && clock.Due(95801,true,false)==1,"one follow-up after stale release cache");
        Assert(!clock.CheckOrigin(95800) && clock.CheckOrigin(95801),"the delayed confirmation also checks for mirror lag");
        Assert(!clock.BeginRelease(95801,360) && clock.Due(195801,true,false)==0,"cache retry does not loop");
        clock.Follow(195805);
        clock.Follow(195806);
        Assert(clock.BeginRelease(195807,360),"coalesced alerts still check without a 30 second exclusion");
        clock.ReleaseResult(195810,true,true);
        Assert(clock.Due(295807,true,false)==0,"ready installer cancels stale cache check");
        clock.Follow(296000);
        clock.CancelFollow();
        Assert(clock.Due(296001,true,false)==0 && !clock.CheckOrigin(296001),"turning off alerts cancels queued follow-up");
        clock.Start(10000,2,10);
        clock.NoticeResult(15500,false,true);
        Assert(clock.NoticeAt==27500 && !clock.AllowBackup(315499) && clock.AllowBackup(315500),"fast first retry with independent API cooldown");
        clock.Start(27500,2,10);
        clock.NoticeResult(30000,false,false);
        Assert(clock.NoticeAt==87500,"persistent failure respects normal polling");
        var news=new Updates();
        int calls=0;
        news.FetchNotice("old",true,delegate(string url,int limit,string tag)
        {
            calls++;
            if(calls==1){throw new System.Net.WebException("timeout",System.Net.WebExceptionStatus.Timeout);}
            Assert(url=="https://api.github.com/repos/Xy9peng/ClearBar/contents/NOTICE.txt?ref=main" &&
                tag==null && limit==4096,"fallback only reads the original public notice");
            return Tuple.Create(System.Text.Encoding.UTF8.GetBytes("notice"),"api");
        });
        Assert(calls==2 && news.NoticeRead && news.Notice=="notice" && news.NoticeETag==null && news.BackupTried,"notice recovered without mixing validators");
        news=new Updates();
        news.FetchNotice("unchanged",true,(url,limit,tag)=>Tuple.Create((byte[])null,tag));
        Assert(news.NoticeUnchanged && !news.BackupTried,"304 does not requeue a notice");
        Assert(!Upgrade.Temporary(new InvalidDataException()) && !Upgrade.Temporary(new UnauthorizedAccessException()) &&
            !Upgrade.Temporary(new System.Net.WebException("TLS",System.Net.WebExceptionStatus.TrustFailure)),"no retry on trust, digest or access failure");
        var token=System.Threading.CancellationToken.None;
        int attempts=0,retries=0;
        Upgrade.Transfer(delegate
        {
            if(++attempts==1){throw new System.Net.WebException("timeout",System.Net.WebExceptionStatus.Timeout);}
        },attempt=>retries++,token);
        Assert(attempts==2 && retries==1,"first network timeout then successful transfer");
        attempts=retries=0;
        try{Upgrade.Transfer(delegate{attempts++;throw new EndOfStreamException();},attempt=>retries++,token);}
        catch(EndOfStreamException){}
        Assert(attempts==3 && retries==2,"truncated package never retries without bound");
        using(var cancel=new System.Threading.CancellationTokenSource())
        {
            attempts=0;
            try{Upgrade.Transfer(delegate{attempts++;throw new EndOfStreamException();},attempt=>cancel.Cancel(),cancel.Token);}
            catch(OperationCanceledException){}
            Assert(attempts==1 && cancel.IsCancellationRequested,"cancel during download retry");
        }
        using(var stopped=new System.Threading.CancellationTokenSource())
        {
            stopped.Cancel();
            Assert(!Feedback.SendOnce(t=>true,stopped,30000).GetAwaiter().GetResult(),"cancelled feedback is never sent");
        }
        using(var timeout=new System.Threading.CancellationTokenSource())
        {
            Assert(!Feedback.SendOnce(t=>{System.Threading.Thread.Sleep(120);return true;},timeout,15).GetAwaiter().GetResult() &&
                timeout.IsCancellationRequested,"feedback deadline ignores late completion");
        }
        string log="Windows 11 synthetic";
        string form=Feedback.Encode(0,"Bug","details","","1.0.20261225.11");
        Assert(Feedback.IncludeFiles(form,new FeedbackFile[0],log).Contains("&contact=&version=1.0.20261225.11&count=0&diag="),"empty email plus previewed diagnostic attachment");
    }

    // 使用模拟时钟、内存状态和托盘回调。不会弹出通知、联网或访问本机设置。
    static void CheckNewsAlerts()
    {
        const string local="1.0.20261224.09",tag="1.0.20261224.10",newer="1.0.20261224.11";
        string id=new string('A',64);
        var q=new NewsAlerts();
        q.Load(new[]{local,id},local);
        Assert(!q.Release.Unread && !q.Notice.Unread && q.Begin(1,true,true,false)==null,
            "same version does not cause a notification during migration");
        q=new NewsAlerts();
        q.Load(new[]{tag,id},local);
        Assert(q.Release.Unread && !q.Notice.Unread && q.Begin(1,true,true,false)==null,
            "legacy premature receipt waits for a fresh version check");
        q.Release.Observe(tag,true);
        Assert(q.Begin(2,false,true,false)==null && q.Begin(2,true,true,false)==q.Release,
            "disabled version channel stays quiet, enabled confirmed update requests a banner");
        q.Finish(3,false);
        Assert(q.Release.Unread && q.Release.Shown=="" && q.Begin(60001,true,true,false)==null &&
            q.Begin(60002,true,true,false)==q.Release,"failed banner retains dot and retries after one minute");
        Assert(!q.Expired(90001) && q.Expired(90002),"missing display acknowledgement times out");
        q.Finish(90002,false);
        Assert(q.Begin(360001,true,true,false)==null && q.Begin(360002,true,true,false)==q.Release,
            "unconfirmed banner retries once more in five minutes");
        q.Finish(360003,false);
        q.Release.Observe(tag,true);
        Assert(q.Begin(9999999,true,true,false)==null && q.Release.Unread,"no unbounded repeat attempts on polling");
        var restored=new NewsAlerts();
        restored.Load(q.Encode(),local);
        restored.Release.Observe(tag,true);
        Assert(restored.Release.Unread && restored.Begin(0,true,true,false)==restored.Release,
            "unconfirmed version survives restart and retries");
        Assert(restored.Shown(100) && !restored.Shown(105) && restored.Release.Unread,"displayed is distinct from read");
        var shown=new NewsAlerts();
        shown.Load(restored.Encode(),local);
        shown.Release.Observe(tag,true);
        Assert(shown.Release.Unread && shown.Begin(80000,true,true,false)==null,"restart restores dot without repeating displayed banner");
        Assert(!shown.Release.View(newer) && shown.Release.View(tag) && !shown.Release.Unread,"only opening matching version clears dot");
        q=new NewsAlerts();
        q.Load(shown.Encode(),local);
        q.Release.Observe(tag,true);
        Assert(!q.Release.Unread && q.Begin(0,true,true,false)==null,"opened release stays read on restart");
        q.Release.Observe(newer,true);
        q.Notice.Observe(new string('B',64),true);
        Assert(q.Begin(10,true,true,false)==q.Release && q.Shown(20) &&
            q.Begin(25,true,true,false)==null && q.Click(50)==q.Release,"simultaneous version and notice click goes to version first");
        Assert(q.Begin(500,true,true,false)==null && q.Begin(2050,true,true,false)==q.Notice,
            "grace period before pending notice");
        q.Shown(2051);
        q.Finish(2200,true);
        Assert(q.Click(2210)==q.Notice && q.Click(2220)==null,"late click after close routed once to matching notice");
        q=new NewsAlerts();
        q.Notice.Observe(id,true);
        Assert(q.Begin(5,true,true,true)==null && q.Begin(10,true,true,false)==q.Notice,
            "notice waits briefly for concurrent version check");
        q.Release.Observe(tag,true);
        Assert(q.Begin(15,true,true,false)==null && q.Click(16)==q.Notice &&
            q.Begin(2016,true,true,false)==q.Release,"version cannot overwrite active notice click");
        q.Release.Observe(newer,true);
        Assert(!q.Shown(2100) && q.Release.Shown=="" && q.Release.Unread,"obsolete callback never acknowledges newer version");
        q.Finish(2200,true);
        Assert(q.Begin(4200,true,true,false)==q.Release && q.ActiveId==newer,"new tag gets its own attempt budget");
        var manual=new NewsAlerts();
        manual.Release.Observe(tag,false);
        Assert(manual.Release.View(tag) && manual.Begin(0,true,true,false)==null,"manual review suppresses duplicate balloon");
        manual.Notice.Observe(id,true);
        manual.Notice.Observe("",true);
        Assert(!manual.Notice.Unread && manual.Begin(0,true,true,false)==null,"withdrawn bulletin clears pending alert");
        var clock=new NewsSchedule();
        clock.Start(0,1,360);
        clock.ReleaseResult(500,false);
        Assert(clock.ReleaseAt==60500 && clock.NoticeAt==5000,"release failure schedules independent short retry");
        clock.Start(60500,1,360);
        clock.ReleaseResult(61000,false);
        Assert(clock.ReleaseAt==361000,"second release failure schedules five-minute retry");
        clock.Start(361000,1,360);
        clock.ReleaseResult(362000,false);
        Assert(clock.ReleaseAt==362000+900000L,"offline recovery does not wait the full six hours");
        clock.Start(400000,1,10);
        clock.ReleaseResult(402000,true);
        Assert(clock.ReleaseAt==1000000,"successful release preserves selected interval");
        Assert(Diagnostics.Event(Step.VersionShown,30000,0,new TimeoutException()).Contains(" Timeout "),
            "missing tray confirmation has a distinct diagnostic");
    }

    // 版本列表通过内存注入，不访问 GitHub，不启动任何安装程序。
    static void CheckRollback()
    {
        const string local="1.0.20261226.12",prior="1.0.20261225.11",old="1.0.20261225.10",later="1.0.20261227.13";
        Func<string,string> entry=delegate(string tag)
        {
            string name="ClearBar-"+tag.TrimStart('v')+"-win-x64-Setup.exe";
            return "{\"tag_name\":\""+tag+"\",\"draft\":false,\"prerelease\":false,\"assets\":[{\"name\":\""+name+
                "\",\"size\":56789,\"state\":\"uploaded\",\"digest\":\"sha256:"+new string('a',64)+
                "\",\"browser_download_url\":\"https://github.com/Xy9peng/ClearBar/releases/download/"+tag+"/"+name+"\"}]}";
        };
        Func<string,byte[]> list=value=>System.Text.Encoding.UTF8.GetBytes("["+value+"]");
        Func<string,Updates> find=value=>Updates.Previous(local,(url,limit)=>list(value));
        string sequence=entry(later)+","+entry(local)+","+entry(old)+","+entry(prior);
        var previous=find(sequence);
        Assert(previous.Tag==prior && previous.PreviousVersion && !previous.NewVersion &&
            Upgrade.SelectPrevious(previous,local).Name=="ClearBar-"+prior+"-win-x64-Setup.exe",
            "rollback uses the nearest stable version strictly below installed, even if newer releases exist");
        Assert(find(entry(prior).Replace("draft\":false","draft\":true")+","+entry(old)).Tag==old &&
            find(entry(prior).Replace("prerelease\":false","prerelease\":true")+","+entry(old)).Tag==old &&
            find(entry("nightly")+","+entry("v"+prior)).Tag=="v"+prior,"rollback skips drafts, previews and non-version tags");
        Assert(find(entry(later)+","+entry(local))==null && find("")==null,"rollback unavailable when no older release exists");
        bool blocked=false;
        try{Upgrade.Select(previous,local);}catch(InvalidDataException){blocked=true;}
        Assert(blocked,"ordinary upgrade cannot use a rollback target");
        blocked=false;
        try{Upgrade.SelectPrevious(new Updates{Tag=prior,Assets=previous.Assets},local);}catch(InvalidDataException){blocked=true;}
        Assert(blocked,"ordinary release checks cannot authorize rollback");
        foreach(string version in new[]{old,prior})
        {
            blocked=false;
            try{Upgrade.SelectPrevious(previous,version);}catch(InvalidDataException){blocked=true;}
            Assert(blocked,"rollback rejects equal or newer target from "+version);
        }
        string candidate=entry(prior);
        foreach(string invalid in new[]{candidate.Replace("sha256:","sha1:"),candidate.Replace("github.com/","bad.example/"),
            candidate.Replace("56789","0"),candidate.Replace("uploaded","new"),candidate+","+entry("v"+prior)})
        {
            blocked=false;
            try{find(entry(old)+","+invalid);}catch(InvalidDataException){blocked=true;}
            Assert(blocked,"invalid previous release cannot silently skip to an older installer");
        }
        int pages=0;
        var page=list(string.Join(",",Array.ConvertAll(new string[50],x=>entry(later))));
        var result=Updates.Previous(local,delegate(string url,int limit)
        {
            pages++;
            Assert(url=="https://api.github.com/repos/Xy9peng/ClearBar/releases?per_page=50&page="+pages &&
                limit==2*1024*1024,"rollback history fixed repo and page limit "+pages);
            return pages==1?page:list(entry(prior));
        });
        Assert(pages==2 && result.Tag==prior,"rollback scans beyond the first page");
        blocked=false;
        try{Updates.Previous(local,(url,limit)=>page);}catch(InvalidDataException){blocked=true;}
        Assert(blocked,"rollback stops on incomplete history");
        Assert(Updates.Decode(System.Text.Encoding.UTF8.GetBytes(entry(local)),old).NewVersion &&
            Updates.FromLatestPage("https://github.com/Xy9peng/ClearBar/releases/tag/"+local,old).NewVersion,
            "an older installation can update directly to the latest without intermediate releases");
        // 用同一条正式记录覆盖 API、网页回退和已验签的镜像输入，中间没有 .16 或 .17 正式包。
        const string stable="1.0.20261228.15",target="1.0.20261229.18";
        var incoming=Updates.Decode(System.Text.Encoding.UTF8.GetBytes(entry(target)),stable);
        var mirror=Updates.FromSigned(target,"",incoming.Assets[0],stable,false);
        Assert(incoming.NewVersion && mirror.NewVersion &&
            Upgrade.Select(incoming,stable).Name=="ClearBar-"+target+"-win-x64-Setup.exe" &&
            Upgrade.Select(mirror,stable).Name==Upgrade.Select(incoming,stable).Name &&
            Updates.FromLatestPage("https://github.com/Xy9peng/ClearBar/releases/tag/"+target,stable).NewVersion,
            "stable .15 can select .18 directly from release, mirror or web fallback");
        Assert(Updates.Decode(System.Text.Encoding.UTF8.GetBytes(entry(target)),"1.0.20261229.17").NewVersion,
            "local .17 candidate recognizes the public .18 update");
        // 回滚只依据实际存在的发行记录，已装 .18 不重复提示。
        var rollback=Updates.Previous(target,(url,limit)=>list(entry(target)+","+entry(stable)+","+entry(later)));
        Assert(rollback.Tag==stable && Upgrade.SelectPrevious(rollback,target).Name=="ClearBar-"+stable+"-win-x64-Setup.exe" &&
            !Updates.Decode(System.Text.Encoding.UTF8.GetBytes(entry(target)),target).NewVersion,
            "rollback from .18 selects .15 without intermediate candidates or repeat prompts");
        const string current="1.0.20261230.21";
        var update=Updates.Decode(System.Text.Encoding.UTF8.GetBytes(entry(current)),target);
        var signed=Updates.FromSigned(current,"",update.Assets[0],target,false);
        Assert(update.NewVersion && signed.NewVersion &&
            Upgrade.Select(update,target).Name=="ClearBar-"+current+"-win-x64-Setup.exe" &&
            Upgrade.Select(signed,target).Name==Upgrade.Select(update,target).Name &&
            Updates.FromLatestPage("https://github.com/Xy9peng/ClearBar/releases/tag/"+current,target).NewVersion &&
            Updates.Decode(System.Text.Encoding.UTF8.GetBytes(entry(current)),"1.0.20261230.20").NewVersion,
            "stable .18 and local .20 recognize .21");
        var previousStable=Updates.Previous(current,(url,limit)=>list(entry(current)+","+entry(target)+","+entry(stable)));
        Assert(previousStable.Tag==target && Upgrade.SelectPrevious(previousStable,current).Name=="ClearBar-"+target+"-win-x64-Setup.exe" &&
            !Updates.Decode(System.Text.Encoding.UTF8.GetBytes(entry(current)),current).NewVersion,
            ".21 rolls back to .18 and does not prompt again");
        const string nextStable="1.0.20261230.22";
        var rollback22=Updates.Previous(nextStable,(url,limit)=>list(entry(nextStable)+","+entry(current)+","+entry(target)));
        Assert(Updates.Decode(System.Text.Encoding.UTF8.GetBytes(entry(nextStable)),current).NewVersion &&
            rollback22.Tag==current && Upgrade.SelectPrevious(rollback22,nextStable)!=null,".21 upgrades to .22 and remains the rollback target");
        const string stable23="1.0.20261231.23";
        var rollback23=Updates.Previous(stable23,(url,limit)=>list(entry(stable23)+","+entry(nextStable)+","+entry(current)));
        Assert(Updates.Decode(System.Text.Encoding.UTF8.GetBytes(entry(stable23)),nextStable).NewVersion &&
            rollback23.Tag==nextStable && Upgrade.SelectPrevious(rollback23,stable23)!=null,".22 upgrades to .23 and remains the rollback target");
        const string stable24="1.0.20261231.24";
        var rollback24=Updates.Previous(stable24,(url,limit)=>list(entry(stable24)+","+entry(stable23)+","+entry(nextStable)));
        Assert(Updates.Decode(System.Text.Encoding.UTF8.GetBytes(entry(stable24)),stable23).NewVersion &&
            rollback24.Tag==stable23 && Upgrade.SelectPrevious(rollback24,stable24)!=null,".23 upgrades to .24 and remains the rollback target");
        const string stable25="1.0.20270102.25";
        var rollback25=Updates.Previous(stable25,(url,limit)=>list(entry(stable23)+","+entry(stable25)+","+entry(stable24)));
        Assert(Updates.Decode(System.Text.Encoding.UTF8.GetBytes(entry(stable25)),stable24).NewVersion &&
            rollback25.Tag==stable24 && Upgrade.SelectPrevious(rollback25,stable25)!=null,".24 upgrades to .25 across year and remains the rollback target");
    }

    // 用隔离的候选文件回放升级、撤销与降级。不会启动日志工具、安装器或读取真实设置。
    static void CheckHandoff(string path,Assembly app)
    {
        var wait=new Upgrade.Cleanup();
        Assert(!wait.Due(1000,true,false) && !wait.Due(5999,true,false) && !wait.Due(6000,false,false)
            && !wait.Due(7000,true,false) && wait.Due(12000,true,false),"require five stable seconds after the last interruption");
        wait=new Upgrade.Cleanup();
        Assert(!wait.Due(0,true,true) && !wait.Due(59999,true,true) && wait.Due(60000,true,true),
            "defer a busy component retry for one minute");
        string folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"rb-"+Guid.NewGuid().ToString("N").Substring(0,8));
        Directory.CreateDirectory(folder);
        string original=Path.Combine(Path.GetDirectoryName(path),Upgrade.Reporter);
        string tool=Path.Combine(folder,Upgrade.Reporter),exe=Path.Combine(folder,"ClearBar.exe");
        string digest;
        using(var reader=new StreamReader(app.GetManifestResourceStream("QuickReport.sha256")))digest=reader.ReadToEnd();
        using(var read=File.OpenRead(original))Assert(digest==Upgrade.Hash(read),"candidate bound to the exact report tool");
        var reportVersion=System.Diagnostics.FileVersionInfo.GetVersionInfo(original);
        Assert(reportVersion.FileVersion==app.GetName().Version.ToString() &&
            reportVersion.ProductVersion==System.Diagnostics.FileVersionInfo.GetVersionInfo(path).ProductVersion,
            "report tool and application have matching file and product versions");
        string current=System.Diagnostics.FileVersionInfo.GetVersionInfo(path).ProductVersion;
        try
        {
            File.WriteAllText(tool,"unrelated");
            Assert(Upgrade.StageReporter(tool,digest)==null && File.ReadAllText(tool)=="unrelated","leave unknown tool unchanged");
            File.Copy(original,tool,true);
            // 模拟实时扫描短暂占用。只允许在同份文件解锁后继续交接。
            string backup=null;
            using(var held=File.OpenRead(tool))
            {
                var unlock=Task.Run(delegate{System.Threading.Thread.Sleep(180);held.Dispose();});
                try{backup=Upgrade.StageReporter(tool,digest);}catch(IOException){}
                finally{unlock.Wait();}
            }
            Assert(backup!=null && !File.Exists(tool),"short reporter lock is retried before upgrade");
            if(backup==null)backup=Upgrade.StageReporter(tool,digest);
            Assert(backup!=null && !File.Exists(tool),"temporarily retire matched reporter before replacing application");
            using(var held=File.Open(backup,FileMode.Open,FileAccess.Read,FileShare.None))
            {
                var unlock=Task.Run(delegate{System.Threading.Thread.Sleep(180);held.Dispose();});
                try{Upgrade.FinishReporter(tool,backup,current,false);}catch(IOException){}
                finally{unlock.Wait();}
            }
            Assert(File.Exists(tool) && !File.Exists(backup),"restore retries a temporarily locked backup");
            if(!File.Exists(tool))Upgrade.FinishReporter(tool,backup,current,false);
            Assert(File.Exists(tool) && !File.Exists(backup),"failed downgrade restores helper");
            backup=Upgrade.StageReporter(tool,digest);
            File.Copy(path,tool);
            Upgrade.FinishReporter(tool,backup,current,false);
            Assert(File.Exists(backup) && new FileInfo(tool).Length==new FileInfo(path).Length,
                "helper restore never overwrites an unrelated executable");
            File.Delete(tool);
            Upgrade.FinishReporter(tool,backup,current,true);
            Assert(!File.Exists(tool) && !File.Exists(backup),"old package without a reporter leaves no newer uploader");
            File.Copy(path,exe);
            backup=Upgrade.BackupPath(exe);
            File.Move(exe,backup);
            string other=exe+".update-"+new string('A',64)+".old";
            File.Copy(path,other);
            Upgrade.CleanBackups(exe,"1.0.20270101.1",false);
            Assert(File.Exists(backup) && File.Exists(other),"retain closest prior package and preserve misnamed backup");
            Upgrade.CleanBackups(exe,"1.0.20261229.18",false);
            Assert(File.Exists(backup),"downgrade leaves the newer recovery copy intact");
            Upgrade.CleanBackups(exe,current,true);
            Assert(!File.Exists(backup) && File.Exists(other),"explicit removal only disposes verified backups");
        }
        finally
        {
            foreach(string file in Directory.GetFiles(folder))File.Delete(file);
            RemoveTestDirectory(folder);
        }
    }

    /// <summary>用候选程序 path 的本地样本校验附件选择、完整性与版本约束。无网络访问，不执行或修改安装包。</summary>
    static void CheckUpgrade(string path)
    {
        CheckRollback();
        const string next="1.0.20270102.25",before="1.0.20261231.24";
        string name="ClearBar-"+next+"-win-x64-Setup.exe";
        string url="https://github.com/Xy9peng/ClearBar/releases/download/"+next+"/"+name;
        var file=new ReleaseFile{Name=name,State="uploaded",Url=url,Size=new FileInfo(path).Length};
        using(var stream=File.OpenRead(path)){file.Digest="sha256:"+Upgrade.Hash(stream);}
        var release=new Updates{Tag=next,NewVersion=true,Assets=new[]{file}};
        Assert(Upgrade.Select(release,before)==file,"exact-version setup selected");
        using(var handle=Upgrade.Verify(path,file,next))
        {
            Assert(handle.CanRead && !handle.CanWrite,"verified package held read-only");
        }
        string staging=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"rb-"+Guid.NewGuid().ToString("N").Substring(0,12));
        Directory.CreateDirectory(staging);
        try
        {
            string exe=Path.Combine(staging,"ClearBar.exe");
            File.WriteAllText(exe,"current");
            string backup=Upgrade.BackupPath(exe);
            File.Copy(exe,backup);
            Assert(Upgrade.BackupPath(exe)==backup && !File.Exists(backup),"repeat downgrade reuses only byte-identical backup");
            File.Move(exe,backup);
            Upgrade.RestoreBackup(exe,backup,next);
            Assert(File.ReadAllText(exe)=="current","restore original if installer never wrote target");
            File.Move(exe,backup);
            File.Copy(path,exe);
            Upgrade.RestoreBackup(exe,backup,next);
            Assert(File.ReadAllText(exe)=="current","restore original on failed install after target write");
            File.Move(exe,backup);
            File.WriteAllText(exe,"unrelated");
            Upgrade.RestoreBackup(exe,backup,next);
            Assert(File.ReadAllText(exe)=="unrelated" && File.Exists(backup),"failed install never overwrites unrelated file");
            File.WriteAllText(exe,"current");
            File.WriteAllText(backup,"unknown");
            bool collision=false;
            try{Upgrade.BackupPath(exe);}catch(InvalidDataException){collision=true;}
            Assert(collision && File.ReadAllText(backup)=="unknown","mismatched backup preserved");
            File.Delete(exe);
            Upgrade.RestoreBackup(exe,backup,next);
            Assert(!File.Exists(exe),"modified backup never promoted");
        }
        finally
        {
            foreach(string temp in Directory.GetFiles(staging,"ClearBar.exe*")){File.Delete(temp);}
            RemoveTestDirectory(staging);
        }
        Assert(Upgrade.TrustedAsset(new Uri("https://release-assets.githubusercontent.com/example")) &&
            !Upgrade.TrustedAsset(new Uri("http://release-assets.githubusercontent.com/test")) &&
            !Upgrade.TrustedAsset(new Uri("https://release-assets.githubusercontent.com.invalid/test")) &&
            !Upgrade.TrustedAsset(new Uri("https://example.com@objects.githubusercontent.com/test")),"fixed HTTPS redirect hosts");
        bool rejected=false;
        try{using(Upgrade.Verify(path,file,before)){}}
        catch(InvalidDataException){rejected=true;}
        Assert(rejected,"mismatched file product version rejected");
        file.Digest="sha256:"+new string('0',64);
        rejected=false;
        try{using(Upgrade.Verify(path,file,next)){}}
        catch(InvalidDataException){rejected=true;}
        Assert(rejected,"mismatched digest rejected");
        foreach(string risk in new[]{"same","duplicated","redirect","oversize","missing digest","bad tag","draft"})
        {
            file.Digest="sha256:"+new string('0',64);
            file.Url=risk=="redirect"?"https://example.com/"+name:url;
            file.Size=risk=="oversize"?33554433:1000;
            if(risk=="missing digest"){file.Digest=null;}
            release.Assets=risk=="duplicated"?new[]{file,file}:new[]{file};
            release.Tag=risk=="bad tag"?next+"/test":next;
            release.NewVersion=risk!="draft";
            rejected=false;
            try{Upgrade.Select(release,risk=="same"?next:before);}
            catch(InvalidDataException){rejected=true;}
            Assert(rejected,"update declined "+risk);
        }
    }

    /// <summary>用隔离文件和内存数据测试日志过滤、更新说明和新偏好，不读本机历史。</summary>
    static void CheckIteration()
    {
        Engine.Decode(new string[0]);
        Assert(Engine.Logging && Engine.KeepDays==7 && Engine.NativePreferred,"fresh install logging and XAML");
        Engine.Logging=false;
        Engine.KeepDays=30;
        Engine.DarkTint=0x113355;
        Engine.LetterMode=1;
        // 2026/12/29 14:17:08  Xy9peng  旧开关沿用原位，切换面板后媒体和任务栏仍独立往返。
        Engine.PictureGlass=true;
        Engine.Look=PanelLook.Soft;
        var lines=Engine.Encode(2,true);
        Engine.Decode(lines);
        Assert(!Engine.Logging && Engine.KeepDays==30 && Engine.SoftTheme && Engine.LetterMode==1 &&
            Engine.ColorValue(2)==0xff553311 && Engine.ColorValue(1)==0x664d3521,"custom dark independent of acrylic");
        Assert(Engine.Material(4)==0 && Engine.Material(5)==1 && Engine.ColorValue(5)==Engine.ColorValue(1),"independent media glass");
        Assert(lines[24]=="1","existing enabled panel preference selects the soft theme");
        Assert(Engine.HardwareAcceleration && Array.IndexOf(lines,"panel-gpu-v1|0")<0,
            "an existing profile without a GPU setting allows acceleration by default");
        var legacy=(string[])lines.Clone();
        PanelTheme.SetAcceleration(false);
        var software=Engine.Encode(2,true);
        Engine.Decode(software);
        Assert(!Engine.HardwareAcceleration && System.Windows.Media.RenderOptions.ProcessRenderMode==System.Windows.Interop.RenderMode.SoftwareOnly &&
            software.Length==legacy.Length+1 && Array.IndexOf(software,"panel-gpu-v1|0")>=32 &&
            Engine.SoftTheme && Engine.PictureGlass && Engine.LetterMode==1 && Engine.NativePreferred==(legacy[9]=="1"),
            "software rendering survives restart without changing taskbar or theme");
        PanelTheme.SetAcceleration(true);
        Assert(Engine.HardwareAcceleration && System.Windows.Media.RenderOptions.ProcessRenderMode==System.Windows.Interop.RenderMode.Default &&
            System.Linq.Enumerable.SequenceEqual(legacy,Engine.Encode(2,true)),
            "enabling acceleration restores legacy-compatible settings");
        // 2026/12/29 14:53:04  Xy9peng  拟态层次扩展不占用透明度，也不改变外观、来源和旧字段。
        Assert(Engine.PanelDepth==50,"existing settings use the original soft depth");
        Engine.PanelTransparency=73;
        Engine.Source=DeliveryMode.GitHub;
        foreach(int depth in new[]{0,100,50,27})
        {
            Engine.PanelDepth=depth;
            Engine.HardwareAcceleration=depth!=27;
            var profile=Engine.Encode(2,true);
            Engine.Decode(profile);
            Assert(Engine.HardwareAcceleration==(depth!=27) && Engine.PanelDepth==depth && Engine.PanelTransparency==73 && Engine.SoftTheme &&
                profile[0]=="73" && profile[24]=="1" && Engine.PictureGlass && Engine.Source==DeliveryMode.GitHub &&
                profile[profile.Length-1]=="delivery-v1|github","independent panel settings and source "+depth);
        }
        foreach(string invalid in new[]{"-1","101","NaN",""})
        {
            var broken=new System.Collections.Generic.List<string>(lines);
            broken.Add("panel-depth-v1|"+invalid);
            Engine.Decode(broken.ToArray());
            Assert(Engine.PanelDepth==50 && Engine.SoftTheme,"ignore invalid panel depth "+invalid);
        }
        lines[24]="0";
        Engine.Decode(lines);
        Assert(!Engine.SoftTheme && Engine.Encode(2,true)[24]=="0" && Engine.PictureGlass && Engine.LetterMode==1,
            "simple panel theme leaves taskbar and media preferences intact");
        lines[24]="2";
        Engine.Decode(lines);
        Assert(Engine.Look==PanelLook.Liquid && Engine.GlassTransparency==55 && Engine.HardwareAcceleration,
            "liquid panel has its own default without changing hardware preferences");
        Engine.GlassTransparency=81;
        Engine.PanelDepth=23;
        var liquid=Engine.Encode(2,true);
        Engine.Decode(liquid);
        Assert(Engine.Look==PanelLook.Liquid && liquid[24]=="2" && Engine.GlassTransparency==81 && Engine.PanelDepth==23 &&
            liquid[0]==lines[0] && Engine.PictureGlass && Engine.LetterMode==1,
            "glass opacity survives restart alongside simple, soft, media and taskbar choices");
        var brokenGlass=new System.Collections.Generic.List<string>(lines);
        brokenGlass.Add("panel-glass-v1|101");
        Engine.Decode(brokenGlass.ToArray());
        Assert(Engine.GlassTransparency==55 && Engine.Look==PanelLook.Liquid,"invalid glass value affects only panel opacity");
        lines[24]="invalid";
        Engine.Decode(lines);
        Assert(Engine.Look==PanelLook.Simple,"unknown panel theme defaults to simple");
        Engine.Decode(new string[0]);
        Assert(Engine.Look==PanelLook.Simple && Engine.HardwareAcceleration,"new install uses the simple panel theme with GPU acceleration");
        lines[24]="1";
        Engine.Decode(lines);
        var text=Diagnostics.Snapshot(2,1,0);
        Assert(text=="","disabled logging omits the current snapshot and all events");
        Assert(Feedback.Encode(0,"t",new string('测',3000),"","1")!=null &&
            Feedback.Encode(0,"t",new string('x',3001),"","1")==null,"feedback transport limit");
        string path=Path.GetTempFileName();
        try
        {
            var now=new DateTime(2026,12,24,12,0,0,DateTimeKind.Utc);
            string valid="20261224110000 1 2 0x80004005 11";
            File.WriteAllLines(path,new[]{"20261221110000 1 1 0x00000000 11",valid,"user@invalid.example",
                @"C:\private\demo.gif","20261226110000 2 2 0x00000000 11"});
            var recent=Diagnostics.Recent(path,1,now);
            Assert(recent.Length==1 && recent[0]==valid && Diagnostics.Recent(path,7,now).Length==2,
                "purge expired, future and untrusted log text");
            File.WriteAllLines(path,new[]{valid.Replace(" 1 2 "," 1 7 "),valid.Replace(" 1 2 "," 1 8 "),valid.Replace(" 1 2 "," 1 9 ")});
            Assert(Diagnostics.Recent(path,1,now).Length==2,"paused and stopped paths recorded without accepting unknown states");
            File.WriteAllLines(path,new[]{valid.Replace(" 1 2 "," 6 9 "),valid.Replace(" 1 2 "," 3 9 "),valid.Replace(" 1 2 "," 7 9 ")});
            Assert(Diagnostics.Recent(path,1,now).Length==2,"only liquid and split report refraction fallback");
            // 2026/12/29 12:17:18  Xy9peng  零码失联可供本地预览，关闭通知、会话状态等本地细节不进入反馈。
            const string lost="20261224110100 ! exit 0x00000000";
            File.WriteAllLines(path,new[]{lost,lost+" closing=False",lost+" sessionEnding=False"});
            recent=Diagnostics.Recent(path,7,now);
            Assert(recent.Length==1 && recent[0]==lost,"zero exit without close retains only the fixed diagnostic");
            const string failure="20261224110100 ! login 0x80004005";
            File.WriteAllLines(path,new[]{failure,"20261224110100 ! private 0x80004005",failure+" file.txt",valid+" user"});
            recent=Diagnostics.Recent(path,7,now);
            Assert(recent.Length==1 && recent[0]==failure,"only allow listed error categories and fixed codes");
            string stage="20261224110100 @ Partial 7500 1/2 0x00000102";
            string task="20261224110100 ! register 0x80004005";
            File.WriteAllLines(path,new[]{stage,task,stage+" path",stage.Replace("Partial","example"),
                stage.Replace("7500","123456"),stage.Replace("1/2","user"),task+" invalid"});
            recent=Diagnostics.Recent(path,7,now);
            Assert(recent.Length==2 && recent[0]==stage && recent[1]==task,"only bounded fixed-format XAML and task events");
            // 最近写过的文件也应淘汰内部的旧记录。
            string current=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff",System.Globalization.CultureInfo.InvariantCulture)+" [1] startup";
            File.WriteAllLines(path,new[]{"2020-01-01 08:00:00.000 [1] old",current});
            Diagnostics.TrimRecovery(path,DateTime.Now.AddDays(-1));
            Assert(File.ReadAllLines(path).Length==1 && File.ReadAllLines(path)[0]==current,"periodic cleanup of mixed recovery log");
        }
        finally{File.Delete(path);}
        string release="{\"tag_name\":\"1.0.20261224.07\",\"draft\":false,\"prerelease\":false,"+
            "\"body\":\"### Improvements\\n- **Speed**\\n<!-- ClearBar:id -->old<!-- /ClearBar -->\"}";
        var entry=Updates.Decode(System.Text.Encoding.UTF8.GetBytes(release),"1.0.20261224.06");
        var bulletin=new Updates();
        bulletin.ReadNotice(System.Text.Encoding.UTF8.GetBytes("announcement"));
        entry.ReleaseRead=true;
        bulletin.Merge(entry);
        Assert(bulletin.NewVersion && bulletin.ReleaseRead && bulletin.Notes=="Improvements\n- Speed" &&
            bulletin.Notice=="announcement" && bulletin.Id!="","independent update notes and bulletin");
        Engine.Decode(new string[0]);
    }

    static void CheckFeedbackAndHistory()
    {
        bool logging=Engine.Logging;
        Engine.Logging=false;
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".log");
        try
        {
            // 内存数据对象，不访问系统剪贴板或发送网络请求。
            var pixels=System.Windows.Media.Imaging.BitmapSource.Create(2,1,96,96,System.Windows.Media.PixelFormats.Bgra32,
                null,new byte[]{31,32,33,255,91,92,93,255},8);
            var data=new DataObject(DataFormats.Bitmap,pixels);
            var bitmap=FeedbackFile.Prepare(data,1);
            var image=System.Threading.Tasks.Task.Run(bitmap).Result[0];
            Assert(FeedbackFile.CanRead(data) && image.Thumbnail.IsFrozen && image.Type=="png" && image.Bytes[0]==137 &&
                !FeedbackFile.CanRead(new DataObject(DataFormats.UnicodeText,"text")),"paste bitmap off thread, leave text alone");
            using(var stream=new MemoryStream(image.Bytes))
            {
                var read=FeedbackFile.Prepare(new DataObject("PNG",stream),1);
                Assert(System.Threading.Tasks.Task.Run(read).Result[0].Thumbnail.PixelWidth==2,"clipboard PNG payload");
            }
            using(var stream=new MemoryStream())
            using(var writer=new BinaryWriter(stream))
            {
                writer.Write(40);writer.Write(2);writer.Write(1);
                writer.Write((ushort)1);writer.Write((ushort)32);
                writer.Write(new byte[24]);
                writer.Write(new byte[]{0,0,255,0,255,0,0,0});
                var dib=new DataObject();
                dib.SetData(DataFormats.Dib,stream,false);
                var read=FeedbackFile.Prepare(dib,1);
                Assert(System.Threading.Tasks.Task.Run(read).Result[0].Thumbnail.PixelWidth==2,"clipboard bitmap without PNG");
            }
            File.WriteAllText(path,"test log");
            var files=new DataObject(DataFormats.FileDrop,new[]{path});
            var log=FeedbackFile.Prepare(files,1)()[0];
            Assert(log.Type=="txt" && log.Bytes.Length==8 && FeedbackFile.CanRead(files),"local file drop");
            var pair=new[]{image,log};
            var twenty=Array.ConvertAll(new int[20],i=>log);
            Assert(FeedbackFile.Fits(new FeedbackFile[0],twenty) && !FeedbackFile.Fits(twenty,new[]{image}) &&
                Feedback.IncludeFiles("kind=0",twenty).Contains("&count=20&type0=txt") &&
                FeedbackFile.Fits(new FeedbackFile[0],new[]{new FeedbackFile{Bytes=new byte[16*1024*1024]}}) &&
                FeedbackFile.Fits(pair,pair) && FeedbackFile.Fits(pair,new[]{image}) &&
                !FeedbackFile.Fits(pair,new[]{new FeedbackFile{Bytes=new byte[FeedbackFile.MaxBytes]}}),"attachment limits");
            string encoded=Feedback.Encode(0,"test","body","","1.0.20261224.09");
            string sent=Feedback.IncludeFiles(encoded,pair);
            Assert(sent.StartsWith("kind=files0&") && sent.Contains("&count=2&type0=png&file0=") &&
                sent.EndsWith("&type1=txt&file1=dGVzdCBsb2c") && !sent.Contains(log.Name) &&
                Feedback.IncludeFiles(encoded,new FeedbackFile[0])==encoded,"versioned form without attachment names");
            foreach(int length in new[]{24575,24576,24577,49154})
            {
                byte[] raw=new byte[length];
                new Random(2026).NextBytes(raw);
                string file=Feedback.IncludeFiles(encoded,new[]{new FeedbackFile{Type="png",Bytes=raw}});
                Assert(file.EndsWith("&file0="+Convert.ToBase64String(raw).TrimEnd('=').Replace('+','-').Replace('/','_')),
                    "unbroken web-safe attachment across block "+length);
            }
            var attempt=new FeedbackAttempt();
            foreach(var pairStatus in new[]{"Busy:UploadBusy","Failed:UploadFailed","Invalid:UploadRejected","ClearBar.OK:UploadUnknown"})
            {
                var parts=pairStatus.Split(':');
                attempt.Receipt(parts[0]);
                Assert(attempt.Status==parts[1],"unconfirmed receipt "+parts[1]);
            }
            Assert(Feedback.Domestic("https://example.invalid/v1/feedback","CN") &&
                !Feedback.Domestic("https://example.invalid/v1/feedback","HK") &&
                !Feedback.Domestic("https://example.invalid/v1/feedback?to=elsewhere","CN") &&
                !Feedback.Domestic("http://example.invalid/v1/feedback","CN") &&
                !Feedback.Domestic(null,"CN"),"feedback selects a fixed CN service independently of downloads");
            Assert(Feedback.Confirmed("ClearBar.OK",false) && !Feedback.Confirmed("ClearBar.OK",true) &&
                Feedback.Confirmed("ClearBar.Files.OK",true) && !Feedback.Confirmed("Invalid",true),"no partial feedback success");
            bool rejected=false;
            try {FeedbackFile.Read(path+".exe");} catch(InvalidDataException){rejected=true;}
            Assert(rejected,"unsupported attachment rejected");
            File.WriteAllBytes(path,new byte[]{0,255,255});
            rejected=false;
            try {FeedbackFile.Read(path);} catch(ArgumentException){rejected=true;} catch(InvalidDataException){rejected=true;}
            Assert(rejected,"binary text rejected");

            const string tag="1.0.20261224.08",old="1.0.20261224.07";
            const string prefix="https://github.com/Xy9peng/ClearBar/releases/tag/";
            var release=Updates.FromLatestPage(prefix+tag,old);
            Assert(release.ReleaseHeading=="Update" && release.WebOnly && release.Assets==null &&
                Updates.FromLatestPage(prefix+tag,tag).ReleaseHeading=="Current","official release fallback without installer");
            var failed=new Updates{FailedChannel="Update"};
            failed.ReadNotice(new byte[]{65});
            Assert(failed.ReleaseHeading=="Check" && !failed.NewVersion,"notice plus failed release never advertises update");
            rejected=false;
            try {Updates.FromLatestPage(prefix.Replace("github.com","github.com.invalid")+tag,old);}
            catch(InvalidDataException){rejected=true;}
            Assert(rejected,"fallback rejects foreign host");
            Func<char,string,string> entry=(key,date)=>"{\"sha\":\""+new string(key,40)+
                "\",\"commit\":{\"committer\":{\"date\":\"2026-12-"+date+"T12:00:00Z\"}}}";
            string json="["+entry('a',"24")+","+entry('b',"23")+","+entry('c',"22")+","+entry('d',"21")+"]";
            var utf8=System.Text.Encoding.UTF8;
            var history=NoticeHistory.Load(1,delegate(string url,int max)
            {
                if(url.StartsWith("https://api.github.com/")) return utf8.GetBytes(json);
                if(url.Contains(new string('b',40))) return utf8.GetBytes("second");
                if(url.Contains(new string('c',40))) return utf8.GetBytes("  ");
                return utf8.GetBytes("first");
            });
            Assert(!history.Incomplete && !history.More && history.Items.Count==2 && history.Items[0].Time.Day==24 &&
                history.Items[1].Text=="second","history sorted without duplicates or blank posts");
            int revisionReads=0;
            var recovered=NoticeHistory.Load(1,delegate(string url,int max)
            {
                revisionReads++;
                if(url.Contains("/commits?")) return utf8.GetBytes("["+entry('e',"25")+"]");
                if(url.StartsWith("https://raw.githubusercontent.com/")) throw new System.Net.WebException();
                if(url==Updates.NoticeContent+new string('e',40) && max==4096) return utf8.GetBytes("archived");
                throw new InvalidDataException();
            });
            Assert(revisionReads==3 && !recovered.Incomplete && recovered.Items.Count==1 &&
                recovered.Items[0].Text=="archived","history falls back to the same immutable GitHub revision");
            history.Save(path);
            File.AppendAllText(path,"20261221110000 //?\nnot a date\n");
            var cached=NoticeHistory.Read(path);
            var offline=NoticeHistory.Load(1,delegate{throw new System.Net.WebException();});
            cached.Merge(offline);
            Assert(offline.Incomplete && cached.Items.Count==2 && cached.Items[0].Text=="first","offline history tolerates damaged lines");
            for(int n=0;n<=NoticeHistory.Capacity;n++)
            {
                var one=new Updates();
                one.ReadNotice(utf8.GetBytes("item "+n));
                cached.Add(one,new DateTime(2027,1,1).AddHours(n));
            }
            Assert(cached.Items.Count==NoticeHistory.Capacity && cached.Items[0].Text=="item 30","bounded history");
            var now=new DateTime(2026,12,24,12,0,0,DateTimeKind.Utc);
            const string stamp="20261224110100 ";
            var failedEvent=stamp+Diagnostics.Event(Step.Release,8001,0,
                new System.Net.WebException(path,System.Net.WebExceptionStatus.Timeout));
            var parse=stamp+Diagnostics.Event(Step.Version,3,0,new InvalidDataException(path));
            var response=stamp+Diagnostics.Event(Step.Upload,12,403,
                new System.Net.WebException(path,System.Net.WebExceptionStatus.ProtocolError));
            var records=new List<string>{failedEvent,parse,response,failedEvent+" path",parse.Replace("Version","Unknown")};
            for(int n=0;n<25;n++) records.Add(stamp+Diagnostics.Event(Step.Notice,n,304,null));
            File.WriteAllLines(path,records.ToArray());
            var recent=Diagnostics.Recent(path,7,now);
            string sample=Diagnostics.LogText("Windows 26200",recent);
            Assert(recent.Length==28 && !sample.Contains(path) && sample.Contains("Release 8001 000 Timeout") &&
                sample.Contains("Version 3 000 Format") && sample.Contains("Upload 12 403 HTTP") &&
                sample.Length<=Diagnostics.MaxDetail,"single log preserves stage, timing, HTTP and failures");
        }
        finally{Engine.Logging=logging;if(File.Exists(path)) File.Delete(path);}
    }

    static void CheckLogAttachment()
    {
        var folder=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"ClearBar-"+Guid.NewGuid().ToString("N")));
        string events=Path.Combine(folder.FullName,"diagnostics.log"),legacy=Path.Combine(folder.FullName,"recovery.log");
        string personal=Path.Combine(folder.FullName,"chosen.log");
        bool logging=Engine.Logging;
        try
        {
            Engine.Logging=true;
            var now=DateTime.UtcNow;
            var culture=System.Globalization.CultureInfo.InvariantCulture;
            Func<DateTime,string> line=time=>time.ToString("yyyyMMddHHmmss",culture)+" # Release 123 200 OK 0x00000000";
            Func<DateTime,string> local=time=>time.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss.fff",culture)+" [1] startup";
            File.WriteAllText(personal,"leave this file alone");
            foreach(int days in new[]{1,7,30})
            {
                var old=now.AddDays(-days).AddSeconds(-5);
                File.WriteAllLines(events,new[]{line(old),line(now),"personal data"});
                File.WriteAllLines(legacy,new[]{local(old),local(now)});
                Diagnostics.Retain(folder.FullName,days,false,now);
                Assert(File.ReadAllText(events).Trim()==line(now) && File.ReadAllText(legacy).Trim()==local(now),
                    "automatic retention "+days+" days, both logs");
            }
            var data=new List<string>();
            for(int i=500;i>0;i--) data.Add(line(now.AddSeconds(-i)));
            data.Add("sensitive text");
            data.Add(line(now.AddDays(-32)));
            File.WriteAllLines(events,data);
            string detail=Diagnostics.Snapshot(1,1,0,events);
            Assert(detail.Length<=Diagnostics.MaxDetail && detail.Contains("XAML=") &&
                detail.Contains(data[0]) && detail.Contains(data[499]) && !detail.Contains(data[501]) &&
                !detail.Contains("sensitive") && detail.StartsWith("Windows "),"diagnostic attachment contains only retained structured events");
            var form=Feedback.Encode(0,"test","test","","1.0.20261224.09");
            var packet=Feedback.IncludeFiles(form,new FeedbackFile[0],detail);
            string encoded=packet.Substring(packet.IndexOf("&diag=",StringComparison.Ordinal)+6).Replace('-','+').Replace('_','/');
            encoded=encoded.PadRight((encoded.Length+3)/4*4,'=');
            Assert(packet.StartsWith("kind=files0&") && packet.Contains("&count=0&diag=") &&
                System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(encoded))==detail,
                "diagnostic-only upload identical to preview");
            Assert(Feedback.IncludeFiles(form,new FeedbackFile[0],"")==form && !form.Contains("Windows"),
                "removing the log sends only the form");
            Engine.Logging=false;
            Assert(Diagnostics.Snapshot(1,1,0,events)=="","disabled logging excludes attachment");
            Diagnostics.Retain(folder.FullName,7,true,now);
            Assert(!File.Exists(events) && !File.Exists(legacy) &&
                File.ReadAllText(personal)=="leave this file alone","purge spares selected files");
        }
        finally
        {
            Engine.Logging=logging;
            foreach(string path in new[]{events,legacy,personal}) if(File.Exists(path)) File.Delete(path);
            RemoveTestDirectory(folder.FullName);
        }
    }

    static void CheckAcrylicPreferences()
    {
        Engine.Decode(new string[0]);
        Assert(!Engine.AutoAcrylic && Engine.ColorValue(1)==0x664D3521,"fresh install preserves manual acrylic");
        var legacy=new string[27];
        Array.Copy(Engine.Encode(1,true),legacy,legacy.Length);
        Engine.AutoAcrylic=true;
        Assert(Engine.Decode(legacy)==1 && !Engine.AutoAcrylic && Engine.ColorValue(1)==0x664D3521,
            "upgrade keeps default blue at sixty percent");
        legacy[1]="37";
        legacy[13]="113355";
        Assert(Engine.Decode(legacy)==1 && !Engine.AutoAcrylic && Engine.Tint==0x113355 &&
            Engine.BarTransparency==37,"upgrade keeps custom color and strength");
        uint color=Engine.ColorValue(1),dark=Engine.ColorValue(2);
        Engine.AutoAcrylic=true;
        var enabled=Engine.Encode(1,true);
        Assert(enabled[27]=="1" && Engine.Decode(enabled)==1 && Engine.AutoAcrylic && Engine.ColorValue(1)==0 &&
            Engine.ColorValue(2)==dark && Engine.Tint==0x113355 && Engine.BarTransparency==37,
            "automatic acrylic survives save without erasing manual controls");
        Engine.PictureGlass=true;
        Assert(Engine.ColorValue(Engine.Picture)==0 && Engine.Material(Engine.Picture)==1,
            "untinted picture base retains blur");
        enabled[27]="invalid";
        Engine.Decode(enabled);
        Assert(!Engine.AutoAcrylic && Engine.ColorValue(1)==color,"bad automatic mode restores manual settings");
    }

    static void CheckNative()
    {
        CheckAcrylicPreferences();
        Engine.Decode(new[]{"98","76","1","0","de-DE","saved.gif","25","55","0"});
        Assert(Engine.NativePreferred,"no previous renderer setting prefers native");
        Engine.NativePreferred=true;
        var settings=Engine.Encode(1,false);
        Assert(settings.Length>=28 && settings[27]=="0" && Engine.Decode(settings)==1 && Engine.NativePreferred && !Engine.RestartOnCrash &&
            Engine.MediaPath=="saved.gif" && Engine.BarTransparency==76 && !Engine.Notifications,"renderer preference round trip");
        settings[9]="0";
        Engine.Decode(settings);
        Assert(!Engine.NativePreferred,"explicit opt-out remains off");
        settings[9]="true";
        Engine.Decode(settings);
        Assert(!Engine.NativePreferred,"malformed renderer preference stays off");
        Assert(NativeTaskbar.Supports(0) && NativeTaskbar.Supports(1) && NativeTaskbar.Supports(2) &&
            !NativeTaskbar.Supports(Engine.Split) && !NativeTaskbar.Supports(Engine.Motion),"split and media keep dedicated paths");
        var api=new TestTransport();
        var native=new NativeTaskbar(api);
        var client=(IntPtr)7;
        Assert(native.Apply(client,0,67)==NativeResult.Active && native.Count==2 && api.Connects==0,"two existing XAML sources");
        var regions=new Dictionary<IntPtr,Segments.Layout>{{(IntPtr)1,new Segments.Layout()},{(IntPtr)2,null}};
        api.RejectSecond=true;
        Assert(native.Apply(client,0,67,regions)==NativeResult.Active && api.Failures==0 && native.Count==1 &&
            !api.Current.ContainsKey((IntPtr)2),"skip invalid split before sending any transparent command");
        api.Receivers=1;
        Assert(native.Apply(client,0,67,regions)==NativeResult.Active && native.Count==1 && api.Connects==0,
            "missing endpoint on skipped split leaves working taskbar active");
        regions.Clear();
        Assert(native.Apply(client,0,67,regions)==NativeResult.Waiting && api.Current.Count==0,
            "all layouts lost between scan and command restore previous native effects");
        api.Receivers=2;
        api.RejectSecond=false;
        Assert(native.Apply(client,0,67)==NativeResult.Active && native.Count==2,"whole style unaffected by split scope");
        api.HoldRestore=true;
        Assert(!native.Restore(client,bar=>bar==(IntPtr)1) && native.Count==2,"failed partial restore stays tracked for retry");
        api.HoldRestore=false;
        Assert(native.Restore(client,bar=>bar==(IntPtr)1) && native.Count==1 &&
            api.Current.Count==1 && api.Current.ContainsKey((IntPtr)1),"release only the screen missing its split material");
        Assert(native.Apply(client,0,67)==NativeResult.Active && native.Count==2 && api.Current.Count==2,
            "recovered split layout can rejoin the existing native session");
        Engine.AutoAcrylic=true;
        Assert(native.Apply(client,1,67)==NativeResult.Active && api.Current[(IntPtr)1]==0xff02 &&
            api.Current[(IntPtr)2]==0xff02 && native.Apply(client,1,100)==NativeResult.Active &&
            api.Current[(IntPtr)1]==0xff02,"v4 acrylic marker ignores saved manual slider");
        Assert(native.Apply(client,2,67)==NativeResult.Active && api.Current[(IntPtr)1]==(3|(33<<8)) &&
            native.Apply(client,0,67)==NativeResult.Active && api.Current[(IntPtr)1]==(1|(33<<8)),
            "automatic acrylic marker never reaches solid or clear styles");
        Engine.AutoAcrylic=false;
        Assert(native.Apply(client,1,67)==NativeResult.Active && api.Current[(IntPtr)1]==(2|(33<<8)) &&
            api.Current[(IntPtr)2]==(2|(33<<8)),"same tint on both screens");
        api.RejectSecond=true;
        Assert(native.Apply(client,2,0)==NativeResult.Fallback && api.Current.Count==0 && !native.Active,
            "partial native failure rolls back even a lost acknowledgement");
        Assert(native.Apply(client,0,0)==NativeResult.Fallback && api.Failures==1,"no repeat attempts while blocked");
        native.Retry();
        api.HoldRestore=true;
        Assert(native.Apply(client,2,0)==NativeResult.Restoring && native.Active,"do not start compositor during incomplete restore");
        api.HoldRestore=false;
        Assert(native.Apply(client,2,0)==NativeResult.Fallback && !native.Active && api.Current.Count==0,"complete pending restoration");
        api.RejectSecond=false;
        api.Explorer++;
        Assert(native.Apply(client,2,0)==NativeResult.Active && native.Count==2,"new Explorer re-enables discovery");
        api.Receivers=1;
        api.Current.Remove((IntPtr)2);
        Assert(native.Apply(client,0,0)==NativeResult.Waiting && !native.Active && api.Current.Count==0,
            "lost screen releases other before retry");
        api.Receivers=2;
        Assert(native.Apply(client,0,0)==NativeResult.Active && native.Restore(client) && native.Restore(client) &&
            api.Current.Count==0,"reconnect and idempotent disable");
        api.Receivers=0;
        api.Explorer++;
        Assert(native.Apply(client,0,0)==NativeResult.Fallback && native.Apply(client,0,0)==NativeResult.Fallback &&
            api.Connects==1 && !native.Active,"denied session falls back once");
#if TASKBAR_XAML
        string dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ClearBar-test-"+Guid.NewGuid().ToString("N"));
        string path;
        using(var stream=NativeTransport.OpenComponent(dir))
        {
            path=stream.Name;
            Assert(stream.ReadByte()=='M' && stream.ReadByte()=='Z',"native resource materialized");
        }
        using(var stream=NativeTransport.OpenComponent(dir)) Assert(path==stream.Name,"reuse verified image");
        string cache=Path.Combine(dir,"Xaml"),current=Path.GetFileName(Path.GetDirectoryName(path));
        Upgrade.CleanComponents(cache,current,"ClearBar.Xaml.dll");
        Assert(File.Exists(path),"cleanup keeps current renderer");
        // 模拟旧版组件被占用、可清理及被本地替换三种情况。
        using(var live=File.OpenRead(path))
        {
            Assert(!Upgrade.CleanComponents(cache,"other","ClearBar.Xaml.dll") && File.Exists(path),
                "cleanup defers in-use renderer for retry");
        }
        string unrelated=Path.Combine(Path.GetDirectoryName(path),"photo.png");
        File.WriteAllBytes(unrelated,new byte[]{70});
        Upgrade.CleanComponents(cache,"other","ClearBar.Xaml.dll");
        Assert(!File.Exists(path) && File.Exists(unrelated),"cleanup only removes verified unused renderer");
        File.Delete(unrelated);
        using(var old=NativeTransport.OpenComponent(dir))
            Assert(old.Name==path && Upgrade.Hash(old)==current,"rollback rematerializes the exact old embedded renderer");
        File.WriteAllBytes(path,new byte[]{1,2,3});
        Upgrade.CleanComponents(cache,"other","ClearBar.Xaml.dll");
        Assert(File.Exists(path),"cleanup keeps unknown files");
        bool rejected=false;
        try {using(var stream=NativeTransport.OpenComponent(dir)){}}
        catch(InvalidDataException){rejected=true;}
        Assert(rejected,"do not use a modified component");
        File.Delete(path);
        RemoveTestDirectory(Path.GetDirectoryName(path));
        RemoveTestDirectory(Path.Combine(dir,"Xaml"));
        RemoveTestDirectory(dir);
#endif
    }

    // Windows may keep test files pending deletion briefly. Only retry the
    // original empty directory, never remove unexpected children.
    static void RemoveTestDirectory(string path)
    {
        for(int attempt=0;;attempt++)
        {
            try { Directory.Delete(path); return; }
            catch(IOException ex)
            {
                int code=ex.HResult & 0xffff;
                if(attempt>=10 || (code!=145 && code!=32)) throw;
                System.Threading.Thread.Sleep(50*(attempt+1));
            }
        }
    }
    /// <summary>在释放回调中再次请求关闭，检查同一句柄只处置一次。无参数、无返回值，不启动真实进程。</summary>
    static void CheckRepeatedClose()
    {
        var guard=new TaskbarGuard();
        var process=new System.Diagnostics.Process();
        var field=typeof(TaskbarGuard).GetField("monitor",BindingFlags.NonPublic|BindingFlags.Instance);
        field.SetValue(guard,process);
        int disposed=0;
        bool detached=false;
        process.Disposed+=delegate
        {
            detached=field.GetValue(guard)==null;
            if(++disposed==1)
            {
                guard.CloseMonitor();
            }
        };
        guard.CloseMonitor();
        guard.CloseMonitor();
        Assert(detached && disposed==1 && !guard.Alive,"reentrant monitor cleanup owns a single handle");
    }

    // All writes in the ordinary login tests go to these in-memory fields.
    sealed class FakeLogin : LoginStartup
    {
        internal string Run;
        internal Exception CreateError;
        internal Exception FirstReadError;
        internal bool Delayed;
        internal int Creations,PostReads;
        internal bool Registered,FailWrite,FailDelete,FailCreate,Unavailable;
        internal int Writes;
        internal override string ReadRun(){return Run;}
        internal override bool ReadTask()
        {
            if(Unavailable) throw new UnauthorizedAccessException();
            if(Registered && ++PostReads==1)
            {
                if(FirstReadError!=null) throw FirstReadError;
                if(Delayed) return false;
            }
            return Registered;
        }
        internal override void WriteRun(string old,string value)
        {
            if(FailWrite || old!=Run) throw new InvalidOperationException();
            Writes++;
            Run=value;
        }
        internal override void CreateTask()
        {
            Creations++;
            if(CreateError!=null)
            {
                throw CreateError;
            }
            if(FailCreate || Registered) throw new InvalidOperationException();
            Writes++;
            Registered=true;
        }
        internal override void DeleteTask()
        {
            if(FailDelete || !Registered) throw new InvalidOperationException();
            Writes++;
            Registered=false;
        }
        internal bool Refused(LoginMode mode)
        {
            try { Change(mode,false); return false; }
            catch(InvalidOperationException) { return true; }
        }
    }

    /// <summary>在新建临时目录测试选择、回执丢失、升级去重、卸载路径及清理边界。不联网，不读写真实自启。</summary>
    static void CheckParticipationAndRemoval()
    {
        string root=Path.Combine(Path.GetTempPath(),"ClearBar-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            string file=Path.Combine(root,"participation.txt");
            var sent=new List<string>();
            Func<string,bool> post=delegate(string value)
            {
                sent.Add(value);
                return sent.Count==2;
            };
            var consent=new Participation(file,post);
            consent.SendPending().GetAwaiter().GetResult();
            Assert(consent.NeedsChoice && sent.Count==0 && !File.Exists(file),"waiting for consent stays offline");
            Assert(consent.Choose(false) && !consent.Choose(true),"refusal persists");
            new Participation(file,post).SendPending().GetAwaiter().GetResult();
            Assert(sent.Count==0 && File.ReadAllText(file).Trim()=="off","no id or post when declined");
            File.WriteAllText(file,"unexpected");
            new Participation(file,post).SendPending().GetAwaiter().GetResult();
            Assert(sent.Count==0,"malformed choice stays offline");
            File.Delete(file);
            Assert(consent.Choose(true),"explicit opt in");
            consent.SendPending().GetAwaiter().GetResult();
            consent.SendPending().GetAwaiter().GetResult();
            Assert(sent.Count==1 && sent[0]=="install="+File.ReadAllText(file).Trim() &&
                sent[0].Length==40,"only the pending random identifier is sent");
            new Participation(file,post).SendPending().GetAwaiter().GetResult();
            new Participation(file,post).SendPending().GetAwaiter().GetResult();
            Assert(sent.Count==2 && sent[0]==sent[1] && File.ReadAllText(file).Trim()=="done","retry reuses ID and stops after confirmation");

            string exe=Path.Combine(root,"unins000.exe");
            File.WriteAllText(exe,"fake");
            File.WriteAllText(Path.ChangeExtension(exe,"dat"),"fake");
            Assert(Upgrade.ValidateUninstaller(root,"\""+exe+"\"")==exe,"valid registration in same folder");
            foreach(string value in new[]{exe+" /silent",Path.Combine(root,"xxx.exe"),Path.Combine(root,"..","unins000.exe"),"unins000.exe",""})
            {
                bool rejected=false;
                try{Upgrade.ValidateUninstaller(root,value);}
                catch(InvalidDataException){rejected=true;}
                Assert(rejected,"refuse untrusted removal command");
            }
            string media=Path.Combine(root,"my-photo.jpg");
            File.WriteAllText(media,"keep");
            foreach(string name in new[]{"appearance.txt","diagnostics.log","notifications.txt","recovery.log","segments.txt","foreground.txt","notice-history.txt"})
            {
                File.WriteAllText(Path.Combine(root,name),media);
            }
            string downloads=Path.Combine(root,"Updates","ClearBar-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(downloads);
            File.WriteAllText(Path.Combine(downloads,"ClearBar-Setup.exe"),"cached");
            string legacy=Path.Combine(root,"2026.4-x64");
            Directory.CreateDirectory(legacy);
            File.WriteAllText(Path.Combine(legacy,"appearance.txt"),"old");
            File.WriteAllText(Path.Combine(root,"delivery-state.txt"),"obsolete");
            string id;
            using(var bytes=new MemoryStream(new byte[]{1,2,3})){id=Upgrade.Hash(bytes);}
            string dll=Path.Combine(root,"Xaml",id,"ClearBar.Xaml.dll");
            Directory.CreateDirectory(Path.GetDirectoryName(dll));
            File.WriteAllBytes(dll,new byte[]{1,2,3});
            using(var locked=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.None))
            {
                Assert(!Upgrade.RemoveProfile(root) && File.Exists(file),"locked file reported");
            }
            Assert(Upgrade.RemoveProfile(root) && !File.Exists(file) && !Directory.Exists(downloads) &&
                !Directory.Exists(legacy) && !File.Exists(dll),"all known data removed including the current component");
            Assert(File.ReadAllText(media)=="keep" && Directory.GetFileSystemEntries(root).Length==3,"unrelated data and installer preserved");
            File.Delete(media);
            File.Delete(exe);
            File.Delete(Path.ChangeExtension(exe,"dat"));
            Assert(Upgrade.RemoveProfile(root) && !Directory.Exists(root) && Upgrade.RemoveProfile(root),"remove only empty folder, repeat safely");
            var login=new FakeLogin{Run="another",Registered=true};
            Assert(login.RemoveOwned() && !login.Registered && login.Run=="another","other startup value survives");
            var owned=new FakeLogin{Run=LoginStartup.Command,Registered=true};
            Assert(owned.RemoveOwned() && owned.Run==null && !owned.Registered,"remove owned run entry and task");
            var denied=new FakeLogin{Unavailable=true,Run=LoginStartup.Command};
            Assert(!denied.RemoveOwned() && denied.Writes==1 && denied.Run==null,"scheduler access failure remains visible");
        }
        finally
        {
            if(Directory.Exists(root)){Directory.Delete(root,true);}
        }
    }

    static void CheckLogin()
    {
        // 假计划任务的异常不能进入用户真实诊断文件。
        bool logging=Engine.Logging;
        Engine.Logging=false;
        var defaults=new FakeLogin();
        Assert(defaults.Setup(true,false)==LoginMode.Quick && defaults.Run==null && defaults.Registered,
            "interactive setup selects a single quick entry");
        Assert(defaults.Setup(false,true)==LoginMode.Off && !defaults.Registered,"remove only our login entry");
        var refused=new FakeLogin{FailCreate=true};
        Assert(refused.Setup(true,false)==LoginMode.Normal && refused.Writes==1 && refused.Run==LoginStartup.Command,
            "blocked quick keeps normal without retries");
        Assert(refused.Setup(true,false)==LoginMode.Normal && refused.Writes==1,"existing normal is respected");
        var unavailable=new FakeLogin{Unavailable=true};
        Assert(unavailable.Setup(true,false)==LoginMode.Normal && unavailable.Writes==1,"scheduler unavailable keeps normal");
        Assert(unavailable.QueryError is UnauthorizedAccessException,"unreadable task is distinct from disabled task");
        foreach(bool delayed in new[]{true,false})
        {
            var deferred=new FakeLogin{Run=LoginStartup.Command,Delayed=delayed};
            if(!delayed) deferred.FirstReadError=new COMException("test",unchecked((int)0x80004005));
            deferred.Read();
            deferred.Change(LoginMode.Quick,false);
            Assert(deferred.Registered && deferred.Run==null && deferred.PostReads==2 &&
                deferred.Creations==1 && deferred.Writes==2,"one read-only verification retry after "+(delayed?"delayed task":"E_FAIL"));
        }
        var desktop=new Desktop{Unavailable=true};
        Assert(desktop.WaitForDesktop(50),"login waits for shell");
        desktop.Unavailable=false;
        desktop.XamlCount=1;
        Assert(desktop.WaitForDesktop(9200) && !desktop.WaitForDesktop(10000),"bound cold login polling");
        Assert(!desktop.WaitForDesktop(200,true) && desktop.WaitForDesktop(200),"native login accepts an untitled bridge without weakening capture checks");
        desktop.XamlCount=2;
        Assert(!desktop.WaitForDesktop(220) && desktop.Writes==0,"early desktop ready without accent writes");
        // 复现系统返回 E_FAIL 的两个入口。回读必须反映真实状态，不能擅自打开普通自启。
        foreach(string entry in new[]{LoginStartup.Command,null})
        {
            var broken=new FakeLogin{Run=entry,CreateError=new COMException("test",unchecked((int)0x80004005))};
            broken.Read();
            int errors=0;
            for(int attempt=0;attempt<2;attempt++)
            {
                try { broken.Change(LoginMode.Quick,false); }
                catch(COMException ex)
                {
                    if(ex.HResult==unchecked((int)0x80004005)) errors++;
                }
                broken.Read();
            }
            Assert(errors==2 && broken.Creations==2 && broken.Writes==0 && broken.Run==entry && !broken.Registered &&
                broken.ChangeErrorKey(LoginMode.Quick)==(entry==null?"QuickOff":"QuickKept"),
                "repeat scheduler E_FAIL preserves "+broken.Mode);
            broken.Unavailable=true;
            broken.Read();
            Assert(broken.ChangeErrorKey(LoginMode.Quick)=="LoginUnknown","no false confirmation after unreadable scheduler");
        }
        var login=new FakeLogin{Run=LoginStartup.Command};
        login.Read();
        Assert(login.Writes==0 && login.Mode==LoginMode.Normal,"reading settings preserves existing startup");
        login.FailCreate=true;
        Assert(login.Refused(LoginMode.Quick) && login.Run==LoginStartup.Command,"scheduler error preserves startup");
        login.FailCreate=false;
        login.FailWrite=true;
        Assert(login.Refused(LoginMode.Quick) && !login.Registered && login.Run==LoginStartup.Command,
            "roll back task on registry failure");
        login.FailWrite=false;
        login.Change(LoginMode.Quick,false);
        login.Read();
        Assert(login.Mode==LoginMode.Quick && login.Run==null && login.Registered,"quick login has one trigger");
        login.FailDelete=true;
        Assert(login.Refused(LoginMode.Normal) && login.Run==null && login.Registered,"roll back duplicate run entry");
        login.FailDelete=false;
        login.Change(LoginMode.Normal,false);
        login.Read();
        Assert(login.Run==LoginStartup.Command && !login.Registered,"return to ordinary login");
        login.Change(LoginMode.Off,false);
        login.Read();
        Assert(login.Mode==LoginMode.Off && login.Run==null,"disable normal login");
        login.Change(LoginMode.Quick,false);
        login.Read();
        login.Change(LoginMode.Off,false);
        Assert(!login.Registered && login.Run==null,"disable quick login");
        login=new FakeLogin{Run="\"D:\\Two words\\ClearBar.exe\" --login"};
        login.Read();
        Assert(login.Previous==@"D:\Two words\ClearBar.exe" && login.Refused(LoginMode.Quick) &&
            login.Writes==0,"different copy needs confirmation");
        login.Change(LoginMode.Quick,true);
        Assert(login.Registered && login.Run==null,"explicit migration to current copy");
        login=new FakeLogin{Unavailable=true,Run=LoginStartup.Command};
        login.Read();
        Assert(!login.Available && login.Refused(LoginMode.Quick) && login.Writes==0,"no quick login without scheduler");
        login.Run="another program";
        Assert(login.Refused(LoginMode.Off) && login.Writes==0,"concurrent change protected");
        bool conflict=false;
        try { login.Read(); } catch(InvalidDataException) { conflict=true; }
        Assert(conflict && login.Writes==0,"foreign startup value protected");
        Engine.Logging=logging;
    }

    // Build an in-memory definition through Windows COM. Never register, delete or run a task.
    static void CheckScheduler()
    {
        var startup=new LoginStartup();
        startup.Connect();
        dynamic definition=startup.Definition();
        Assert(startup.Matches(definition),"Windows scheduler recognizes own interactive definition");
        dynamic settings=definition.Settings;
        Assert(!settings.Hidden && !settings.DisallowStartIfOnBatteries && !settings.StopIfGoingOnBatteries &&
            settings.ExecutionTimeLimit=="PT0S" && settings.MultipleInstances==2 &&
            definition.Triggers[1].Delay=="PT0S","no login delay, battery restriction or execution time limit");
        definition.Actions[1].Arguments="--invalid";
        Assert(!startup.Matches(definition),"ignore modified task");
    }

    static bool ContainsLocalPath(string text,string directory)
    {
        text=text.Replace('/','\\');
        return text.IndexOf(@":\Users\",StringComparison.OrdinalIgnoreCase)>=0 ||
            text.IndexOf(directory.Replace('/','\\'),StringComparison.OrdinalIgnoreCase)>=0;
    }

    /// <summary>验证偏好、外观及程序集。args 含 --candidate 时只检查构建候选文件，返回失败数。</summary>
    [STAThread]
    static int Main(string[] args)
    {
        if(args.Length==3 && args[0]=="--delivery-fixtures") return CheckDeliveryFixtures(args[1],args[2]);
        if(args.Length==3 && args[0]=="--delivery-embedded") return CheckEmbeddedFeed(args[1],args[2]);
        if(args.Length==1 && args[0]=="--render-sample"){Console.WriteLine(RenderSample());return 0;}
        if(Array.IndexOf(args,"--bench")>=0) return MeasureForeground();
        if(Array.IndexOf(args,"--scheduler")>=0)
        {
            try { CheckScheduler(); }
            catch(Exception ex) { Console.WriteLine(ex);return 1; }
            return failures;
        }
#if NATIVE_XAML
        if(Array.IndexOf(args,"--test-owner")>=0)
        {
            Console.ReadLine();
            return 37;
        }
        try
        {
            if(Array.IndexOf(args,"--native")>=0)
            {
                CheckNativeXaml();
            }
        }
        catch(Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
#endif
        Assert(Engine.Decode(new[]{"81","63","1","0"})==1 && !Engine.RestartOnCrash &&
            Engine.PanelTransparency==81 && Engine.BarTransparency==63,"disable restart without changing acrylic");
        Assert(Engine.Decode(new[]{"81","63","3"})==3 && Engine.RestartOnCrash,"legacy profile keeps restart enabled");
        Assert(Engine.Decode(new[]{"27","54","2","invalid"})==2 && !Engine.RestartOnCrash,"unknown flag skips restart");
        Assert(Engine.Decode(new[]{"81","63","1","1"})==1 && Engine.RestartOnCrash,"enable restart");
        Assert(Engine.Decode(new string[0])==0 && Engine.RestartOnCrash,"initial mode and restart");
        Assert(Engine.PanelTransparency==55 && Engine.BarTransparency==60,"initial values");
        Assert(Engine.Decode(new[]{"100","69"})==0 && Engine.BarTransparency==69,"legacy preferences");
        Assert(Engine.Decode(new[]{"0","100","1"})==1 && Engine.PanelTransparency==0,"acrylic selection");
        Assert(Engine.Decode(new[]{"90","45","2"})==2 && Engine.PanelTransparency==90,"dark selection");
        Assert(Engine.Decode(new[]{"100","41","3"})==Engine.Split && Engine.BarTransparency==41,"split preference");
        Assert(Engine.Decode(new[]{"20","99","8"})==0,"invalid index");
        Engine.Decode(new[]{"101","-1","0"});
        Assert(Engine.PanelTransparency==55 && Engine.BarTransparency==60,"range check");
        Engine.Decode(new[]{"invalid"});
        Assert(Engine.PanelTransparency==55,"malformed settings");
        Assert(Marshal.SizeOf(typeof(Accent))==16,"accent size");
        Assert(Accent.ForStyle(0).Mode==2 && Engine.ColorValue(0)==0,"clear");
        Assert(Accent.ForStyle(2).Mode==1 && Engine.ColorValue(2)==0xFF3D2818,"dark blue");
        Assert(Accent.ForStyle(1).Mode==4 && Engine.ColorValue(1)==0x664D3521,"acrylic");
        Engine.BarTransparency=0;
        Assert(Engine.ColorValue(1)==0xFF4D3521,"solid tint");
        Engine.BarTransparency=100;
        Assert(Engine.ColorValue(1)==0x004D3521,"zero tint");
        Assert(Engine.ColorValue(0)==0 && Engine.ColorValue(2)==0xFF3D2818,"independent modes");
        Assert(Engine.ColorValue(Engine.Split)==0,"no application tint on native segments");
        // 仅核对退出决策，不真实结束桌面进程。
        var shortRun=TimeSpan.FromSeconds(10);
        Assert(TaskbarGuard.ShouldRestart(TaskbarGuard.CrashExit,false,shortRun,false),"main loop crash restarts");
        Assert(TaskbarGuard.ShouldRestart(unchecked((int)0xE0434352),false,shortRun,false),"CLR crash restarts");
        Assert(TaskbarGuard.ShouldRestart(unchecked((int)0xC0000005),false,shortRun,false),"native crash restarts");
        Assert(!TaskbarGuard.ShouldRestart(0,false,shortRun,false),"normal exit stays stopped");
        // 2026/12/29 12:17:18  Xy9peng  未收到关闭通知不能单凭退出码 0 判崩溃，也不能覆盖主动退出。
        Assert(!TaskbarGuard.Reportable(0,false,false,TimeSpan.FromSeconds(195),false),"zero exit without close never opens a crash report");
        Assert(!TaskbarGuard.Reportable(TaskbarGuard.CrashExit,true,false,shortRun,false),"explicit close blocks crash prompts");
        Assert(!TaskbarGuard.ShouldRestart(1,false,shortRun,false),"unknown termination stays stopped");
        Assert(!TaskbarGuard.ShouldRestart(TaskbarGuard.CrashExit,false,shortRun,true),"shutdown stays stopped");
        Assert(!TaskbarGuard.ShouldRestart(TaskbarGuard.CrashExit,true,TimeSpan.FromSeconds(299),false),"crash loop blocked");
        Assert(TaskbarGuard.ShouldRestart(TaskbarGuard.CrashExit,true,TimeSpan.FromMinutes(5),false),"stable instance can recover again");
        CheckExitCommand();
        CheckWindowPolicies();
        CheckDisplays();
        CheckPausedMedia();
        CheckNewOptions();
        CheckCalendar();
        CheckNewsAlerts();
        bool loggingBeforeDelivery=Engine.Logging;
        Engine.Logging=false;
        try{CheckDelivery();CheckMirror();}
        finally{Engine.Logging=loggingBeforeDelivery;}
        CheckExpansion();
        CheckRepeatedClose();
        CheckLogin();
        CheckParticipationAndRemoval();
        CheckNative();
        CheckDiscovery();
        CheckIteration();
        CheckFeedbackAndHistory();
        CheckLogAttachment();
        CheckRecentMedia();
        CheckLanguages();
        CheckUntintedPreview();
        CheckRecovery();
        CheckSegments();
        CheckTrayAndIconHistory();
        CheckStartSettings();
        CheckFlyoutSettings();
        CheckGlassSettings();
        CheckFailureReport();
        CheckRenderTrace();
        CheckForeground();
        CheckColorEdges();
        CheckSolidIcons();
        CheckCurvedEdges();
        // 构建时只取同渠道 bin 下的程序。单独验包时仍读取与测试程序同目录的文件。
        var folder=new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
        string root=folder.FullName;
        if(folder.Name.Equals("obj",StringComparison.OrdinalIgnoreCase) && folder.Parent!=null)
        {
            root=folder.Parent.FullName;
        }
        string path=Path.Combine(root,"ClearBar.exe");
        if(Array.IndexOf(args,"--candidate")>=0 || !File.Exists(path))
        {
            path=Path.Combine(root,@"bin\ClearBar.exe");
        }
        if(!File.Exists(path))
        {
            Assert(false,"missing executable: "+path);
            return failures;
        }
        // Scan the complete candidate, including the embedded native component.
        if(folder.Parent!=null && folder.Parent.Parent!=null && folder.Parent.Parent.Name=="artifacts" &&
            folder.Parent.Parent.Parent!=null) root=folder.Parent.Parent.Parent.FullName;
        var image=File.ReadAllBytes(path);
        Assert(!ContainsLocalPath(System.Text.Encoding.UTF8.GetString(image),root) &&
            !ContainsLocalPath(System.Text.Encoding.Unicode.GetString(image),root) &&
            !ContainsLocalPath(System.Text.Encoding.Unicode.GetString(image,1,image.Length-1),root),
            "no local profile or workspace path in executable");
        var app=Assembly.ReflectionOnlyLoadFrom(path);
        var resources=app.GetManifestResourceNames();
        bool storeBuild=Array.IndexOf(args,"--store")>=0;
        var upgradeType=app.GetType("ClearBar.Upgrade",true);
        const BindingFlags methods=BindingFlags.Static|BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
        foreach(var method in new[]{"Prepare","TransferSources","Download","Apply","RemovePortable","Uninstaller"})
            Assert((upgradeType.GetMethod(method,methods)!=null)==!storeBuild,"desktop-only installation path: "+method);
        Assert((app.GetType("ClearBar.Updates",true).GetMethod("FetchPrevious",methods)!=null)==!storeBuild,
            "desktop-only rollback listing");
        if(Array.IndexOf(args,"--store")>=0)
            Assert(Array.IndexOf(resources,"Count.url")<0 && Array.IndexOf(resources,"ClearBar.Xaml.dll")<0,
                "store excludes desktop count endpoint and native extension");
        Assert((Array.IndexOf(resources,"QuickReport.sha256")>=0)==!storeBuild,"only desktop binds a report tool digest");
        int channels=(storeBuild?0:1)+(Array.IndexOf(resources,"FeedbackCN.url")>=0?1:0)+
            (Array.IndexOf(resources,"Feedback.url")>=0?1:0)+(Array.IndexOf(resources,"Count.url")>=0?1:0)
            +(Array.IndexOf(resources,"Delivery.public")>=0?1:0);
        Assert(Array.IndexOf(resources,"Panel.xaml")>=0 && Array.IndexOf(resources,"Languages.gz")>=0,"panel and compressed languages embedded");
        Assert(Array.IndexOf(resources,"ClearBar.g.resources")>=0 && Array.IndexOf(resources,"ClearBar.Rounded.OFL.txt")>=0,
            "rounded fonts and OFL notice in both channels");
#if TASKBAR_XAML
        Assert(resources.Length==5+channels && Array.IndexOf(resources,"ClearBar.Xaml.dll")>=0,"fixed XAML extension embedded");
#else
        Assert(resources.Length==4+channels && !NativeTransport.Included,"no native component in composite-only builds");
#endif
        CheckUpgrade(path);
        if(!storeBuild)CheckHandoff(path,app);
        Assert(app.GetName().Name=="ClearBar","assembly identity");
        Assert(app.GetName().Version.ToString()=="1.0.25.0","candidate version");
        Assert(System.Diagnostics.FileVersionInfo.GetVersionInfo(path).ProductVersion=="1.0.20270102.25","candidate product version");
        foreach(var item in app.GetReferencedAssemblies())
        {
            Assert(item.Name=="mscorlib" || item.Name=="WindowsBase" || item.Name=="PresentationCore" ||
                item.Name=="PresentationFramework" || item.Name=="System" || item.Name=="System.Core" || item.Name=="Microsoft.CSharp" || item.Name=="Microsoft.VisualBasic" ||
                item.Name=="System.Runtime.WindowsRuntime" || item.Name=="System.Numerics" ||
                ((item.Name=="Windows.System" || item.Name=="Windows.UI" || item.Name=="Windows.Foundation" || item.Name=="Windows.Graphics") && item.ContentType==AssemblyContentType.WindowsRuntime) ||
                item.Name=="UIAutomationClient" || item.Name=="UIAutomationTypes" ||
                item.Name=="System.Runtime.Serialization" || item.Name=="System.Xaml" || item.Name=="System.Drawing" || item.Name=="System.Windows.Forms",item.Name);
        }
        return failures;
    }
}
