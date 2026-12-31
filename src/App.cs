// 2026/12/31 12:01:00  Xy9peng  更新桌面版产品版本及程序集版本至 .23。
// 2026/12/30 17:03:00  Xy9peng  将桌面版正式版本定为 1.0.20261230.21。
// 2026/12/30 15:17:00  Xy9peng  托盘可选隐藏。保留单实例唤回，隐藏期间不尝试发送气泡。
// 2026/12/30 14:58:00  Xy9peng  同步玻璃层的移动、显隐、最小化和退出。
// 2026/12/30 14:35:00  Xy9peng  进入 .20 面板主题试验版。滑块只写入当前主题，系统外观变化时同步页眉。
// 2026/12/29 18:29:00  Xy9peng  更新 GitHub 桌面发行版本为 1.0.20261229.18。
// 2026/12/29 14:17:08  Xy9peng  主面板只更新本窗底色，保留任务栏独立折射。
// 2026/12/29 14:11:25  Xy9peng  切换到 .17 候选，桌面和商店使用同一产品版本。
// 2026/12/28 13:48:05  Xy9peng  停用节日轮询，模式切换先显示选择动画再刷新目标任务栏。
// 2026/12/28 12:52:10  Xy9peng  单个面板按编辑目标分发操作，逐屏接管、回读和退出。
// 2026/12/25 12:00:21  Xy9peng  澄栏 .11，公告和更新各自保留未读入口，并发检查后补查版本。
// 2026/12/25 10:20:38  Xy9peng  澄栏 .10。卸载与更新互斥，待任务栏完全还原后再交给已验证的卸载器。
// 2026/12/24 14:09:53  Xy9peng  接入独立更新说明、任务栏文字、媒体底色和反馈诊断。
// 2026/12/24 11:52:13  Xy9peng  分开调度版本与公告检查，在毛玻璃面板内选择手动下载或验证后更新。
// 2026/12/24 10:08:00  Xy9peng  整合六种外观、可选分段磨砂、主题和同窗控制台，复用现有恢复流程。
// 2026/12/24 09:21:44  Xy9peng  退出时只清理一次，登录设置失败后回读实际状态并在原位置提示。
// 2026/12/23 17:57:18  Xy9peng  运行时同步语言、媒体布局、托盘和恢复提示。
// 2026/12/23 16:41:53  Xy9peng  同步 1.0.20261223.02 产品版本及数字构建号。
// 2026/12/23 16:27:55  Xy9peng  立即保存崩溃重启开关，关于窗口支持用默认浏览器访问仓库。
// 2026/12/23 16:19:17  Xy9peng  隔离指针跟踪错误，异常退出交由保护进程恢复，自动启动时仅回到托盘。
// 2026/12/23 15:19:38  Xy9peng  关于窗口显示项目采用的 MIT 许可证。
// 2026/12/23 14:59:28  Xy9peng  首发使用完整日期产品版本，程序集与 MSIX 单独使用数字构建号。
// 2026/12/23 14:21:52  Xy9peng  分段交接先撤下自有材质，两端由 Windows 直接绘制，预览只表示保留范围。
// 2026/12/23 14:07:57  Xy9peng  保护实例随应用复用，分段和整条显示先完成目标画面，再交接原生区域。
// 2026/12/23 13:03:18  Xy9peng  修复跨屏点击只激活无边框面板、未解除最小化的情况。
// 2026/12/23 12:50:48  Xy9peng  接入整条实时前景、退出保护和原生任务栏输入。
// 2026/12/23 12:01:10  Xy9peng  四种模式共用空白扫描，主副屏同步着色，保留系统点击区域。
// 2026/12/23 10:57:43  Xy9peng  从托盘切换或重启后同步全部四个模式的选中状态。
// 2026/12/23 10:33:11  Xy9peng  异步检测分段位置，切换、退出时同步恢复原始区域。
// 2026/12/23 10:16:45  Xy9peng  桌面实景试色、显示器重检、合并连续调色和退出核验。
// 2026/12/23 09:53:15  Xy9peng  单进程运行，区分本地预览和系统任务栏状态。
// 2026/12/23 09:24:08  Xy9peng  WPF 毛玻璃面板与实时预览，保留托盘及连接检查。
using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Navigation;
using System.Windows.Shell;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

[assembly: AssemblyTitle("澄栏 ClearBar")]
[assembly: AssemblyProduct("ClearBar")]
[assembly: AssemblyVersion("1.0.24.0")]
[assembly: AssemblyInformationalVersion("1.0.20261231.24")]
[assembly: AssemblyCompany("Xy9peng")]

namespace ClearBar {
    internal sealed partial class App : Window {
        readonly Forms.NotifyIcon tray=new Forms.NotifyIcon();
        readonly System.Drawing.Icon icon=System.Drawing.Icon.ExtractAssociatedIcon(Forms.Application.ExecutablePath);
        readonly DispatcherTimer timer=new DispatcherTimer();
        readonly DispatcherTimer pointerTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(16)};
        readonly DispatcherTimer saveTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(150)};
        readonly RadioButton[] styles=new RadioButton[Engine.Modes.Length];
        readonly TextBlock status,detail,barValue;
        readonly Border badge;
        readonly System.Windows.Shapes.Ellipse dot;
        readonly System.Windows.Shapes.Rectangle strip;
        readonly Canvas island,previewApps,previewTray;
        readonly StartEditor startEditor;
        readonly StackPanel barOptions;
        readonly Stopwatch launch;
        readonly bool atLogin;
        readonly DispatcherTimer desktopWait=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(200)};
        bool waitingForDesktop;
        readonly EventWaitHandle signal;
        ExitCommand exitCommand;
        bool commandExit,saveFailed;
        readonly Segments segments=new Segments();
        readonly TaskbarGuard guard;
        readonly TextBlock renderer;
        IntPtr Controller { get { return new WindowInteropHelper(this).Handle; } }
        bool readyLogged;
        readonly DispatcherTimer applyTimer=new DispatcherTimer();
        readonly Button sample;
        Window swatch;
        readonly SolidColorBrush material=new SolidColorBrush();
        bool ending;
        readonly uint taskbarCreated=RegisterWindowMessage("TaskbarCreated");
        int untilCheck;
        bool quitting, exitStarted, glass;

        /// <summary>设置窗口 h 的 DWM 属性 key，传入 value 及字节数 size，返回 HRESULT。</summary>
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr h,int key,ref int value,int size);

        /// <summary>注册 name 指定的系统广播名称，返回消息编号，失败为零。</summary>
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern uint RegisterWindowMessage(string name);

        // 2026/12/23 09:34:36  Xy9peng  窗口图标、组件状态说明与亚克力实时预览。
        /// <summary>为本窗口 h 同步发送消息 msg，参数为图标类型 kind 和图标句柄 image，返回旧图标句柄。</summary>
        [DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr h,uint msg,IntPtr kind,IntPtr image);

        /// <summary>初始化面板与托盘。登录时从主入口起计时，有限等待任务栏内容层。</summary>
        public App(EventWaitHandle show,int initialStyle,bool atLogin,Stopwatch clock,TaskbarGuard monitor,bool safe)
        {
            safePanel=safe;
            // 2026/12/29 10:37:50  Xy9peng  未编辑时不为窗口本身创建输入上下文，输入框在面板中显式启用。
            System.Windows.Input.InputMethod.SetIsInputMethodEnabled(this,false);
            guard=monitor;
            signal=show;
            launch=clock;
            this.atLogin=atLogin;
            waitingForDesktop=atLogin;
            InitializeDisplays(initialStyle);
            Title="澄栏  ClearBar";
            Icon=Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
            WindowStartupLocation=WindowStartupLocation.CenterScreen;
            ResizeMode=ResizeMode.CanMinimize;
            WindowStyle=WindowStyle.None;
            SizeToContent=SizeToContent.Manual;
            Background=Brushes.Transparent;
            bool compositionReady=!safePanel && PanelComposition.Available();
            if(!safePanel && !compositionReady)composition.Lost();
            WindowChrome.SetWindowChrome(this,new WindowChrome{GlassFrameThickness=new Thickness(compositionReady?-1:0),CaptionHeight=0,
                ResizeBorderThickness=new Thickness(0),UseAeroCaptionButtons=false});

            // 只载入编译时嵌入的界面，不从磁盘读取外部 XAML。
            Grid panel;
            using(var stream=typeof(App).Assembly.GetManifestResourceStream("Panel.xaml"))
                panel=(Grid)XamlReader.Load(stream);
            Content=panel;
            // 2026/12/29 15:23:23  Xy9peng  只处理正文视口，固定栏、滚动条及输入框保留完整对比度。
            foreach(string name in new[]{"HomeScroll","ConsolePage","ShellPage","FeedbackScroll","HistoryScroll","NotesScroll","MediaScroll","StartScroll"})
            {
                ((ScrollViewer)panel.FindName(name)).ScrollChanged+=PanelTheme.ScrollEdges;
            }
            GlassPreview.Bind(panel);
            double scale=Math.Min(1,Math.Max(0.1,Math.Min((SystemParameters.WorkArea.Height-30)/panel.Height,
                (SystemParameters.WorkArea.Width-20)/panel.Width)));
            Width=Math.Ceiling(panel.Width*scale);
            Height=Math.Ceiling(panel.Height*scale);
            if(scale<1) panel.LayoutTransform=new ScaleTransform(scale,scale);
            ((Grid)panel.FindName("Header")).MouseLeftButtonDown+=delegate(object s,System.Windows.Input.MouseButtonEventArgs e)
            {
                if(e.LeftButton==System.Windows.Input.MouseButtonState.Pressed) DragMove();
            };
            ContentRendered+=OnFirstPaint;
            StateChanged+=delegate
            {
                composition.VisibilityChanged(IsVisible && WindowState!=WindowState.Minimized,launch.ElapsedMilliseconds);
                if(Engine.Look==PanelLook.Liquid){SyncPanelGlass(Controller);}
            };
            badge=(Border)panel.FindName("Badge");
            dot=(System.Windows.Shapes.Ellipse)panel.FindName("Dot");
            strip=(System.Windows.Shapes.Rectangle)panel.FindName("Strip");
            island=(Canvas)panel.FindName("Island");
            previewApps=(Canvas)panel.FindName("PreviewApps");
            previewTray=(Canvas)panel.FindName("PreviewTray");
            strip.Fill=material;
            sample=(Button)panel.FindName("Sample");
            sample.Click+=delegate
            {
                if(swatch==null)
                {
                    Try(ShowSample);
                }
                else
                {
                    swatch.Close();
                }
            };
            IsVisibleChanged+=delegate
            {
                composition.VisibilityChanged(IsVisible && WindowState!=WindowState.Minimized,launch.ElapsedMilliseconds);
                Diagnostics.Mark(IsVisible?DesktopEvent.PanelShow:DesktopEvent.PanelHide);
                if(Engine.Look==PanelLook.Liquid){SyncPanelGlass(Controller);}
                if(!IsVisible && mediaChooser!=null) mediaChooser.Close();
                if(!IsVisible && startEditor!=null) startEditor.Close();
                if(IsVisible && Engine.IsMedia(normalStyle)) ShowMediaSettings();
                else ShowPreview();
                if(!IsVisible && swatch!=null)
                {
                    swatch.Close();
                }
            };
            status=(TextBlock)panel.FindName("Status");
            detail=(TextBlock)panel.FindName("Detail");
            renderer=(TextBlock)panel.FindName("Renderer");
            barValue=(TextBlock)panel.FindName("BarValue");
            for(int i=0;i<styles.Length;i++)
            {
                int index=i;
                styles[i]=(RadioButton)panel.FindName("Style"+i);
                // 键盘、鼠标、辅助功能均经过 Checked，程序同步选择时跳过重复发令。
                styles[i].Checked+=delegate
                {
                    if(normalStyle!=index)
                    {
                        Try(delegate{Choose(index);});
                    }
                };
            }

            // 拖动时即时预览，暂停 150 ms 后合并落盘，避免每个像素都触发配置重载。
            barOptions=(StackPanel)panel.FindName("BarOptions");
            Slider panelSlider=(Slider)panel.FindName("PanelSlider");
            Slider barSlider=(Slider)panel.FindName("BarSlider");
            barSlider.Value=Engine.BarTransparency;
            // 2026/12/29 14:53:04  Xy9peng  切主题时滑块只回填已保存值。拖动只更新当前主题，不重载任务栏。
            panelSlider.ValueChanged+=delegate
            {
                int value=(int)panelSlider.Value;
                if(value==Engine.PanelLevel(Engine.Look))
                {
                    return;
                }
                if(Engine.SoftTheme)
                {
                    Engine.PanelDepth=value;
                }
                else if(Engine.Look==PanelLook.Liquid)
                {
                    bool toggle=(Engine.GlassTransparency==0)!=(value==0);
                    Engine.GlassTransparency=value;
                    if(toggle){SyncPanelGlass(Controller);}
                }
                else
                {
                    Engine.PanelTransparency=value;
                }
                PanelTheme.Adjust(panel,Engine.Look,glass,value);
                ScheduleSave();
            };
            barSlider.ValueChanged+=delegate
            {
                if(syncDisplay || Engine.Material(normalStyle)!=1 || Engine.AutoAcrylic)
                {
                    return;
                }
                Engine.BarTransparency=(int)barSlider.Value;
                foreach(var view in screens)
                {
                    if(view.profile!=Engine.Editing || view.profile.Material(view.style)!=1){continue;}
                    view.gaps.SetColor(Engine.ColorValue(1));
                    view.Dirty=true;
                }
                // 标记本轮实际目标。切换编辑器时未到期的帧仍只属于刚刚调整的屏幕。
                DelaySave();
                if(!applyTimer.IsEnabled)
                {
                    // 连续拖动只处理当前帧的最终值。已知全是独立背景时省去重复跨窗口查询。
                    applyTimer.Interval=TimeSpan.FromMilliseconds(16);
                    applyTimer.Start();
                }
            };
            applyTimer.Tick+=delegate{applyTimer.Stop();Try(ApplyDisplays);};
            saveTimer.Tick+=delegate{Try(SaveChanges);};
            startEditor=new StartEditor(panel,delegate(DisplayProfile target,StartOptions choice)
            {
                if(Engine.Editing!=target || editing==null || !CanEdit(editing))return false;
                var old=target.Start;
                target.Start=choice;
                try { SaveChanges(); }
                catch(Exception error)
                {
                    target.Start=old;
                    TaskbarGuard.Log("start settings",error);
                    return false;
                }
                Try(delegate{Highlight();Check();});
                return true;
            },delegate{return editing==null || !NativeTransport.Included || !Engine.NativePreferred?
                (bool?)null:editing.native.StartSupport(editing.target.Bar);},ScheduleSave);
            var nativeOption=(CheckBox)panel.FindName("Native");
            if(!NativeTransport.Included)
            {
                ((Grid)panel.FindName("NativeRow")).Visibility=Visibility.Collapsed;
                ((Border)panel.FindName("NativeDivider")).Visibility=Visibility.Collapsed;
            }
            nativeOption.IsChecked=Engine.NativePreferred;
            nativeOption.Click+=delegate
            {
                bool previous=Engine.NativePreferred;
                Engine.NativePreferred=nativeOption.IsChecked==true;
                try { SaveChanges(); }
                catch(Exception error)
                {
                    nativeOption.IsChecked=Engine.NativePreferred=previous;
                    TaskbarGuard.Log("renderer settings",error);
                    MessageBox.Show(this,Locale.Text("Error"),"ClearBar");
                    return;
                }
                Try(delegate{RefreshDisplays(true);});
            };
            var restart=(CheckBox)panel.FindName("RestartOnCrash");
            restart.IsChecked=Engine.RestartOnCrash;
            restart.Click+=delegate
            {
                // 开关立即落盘，保护进程可在本次运行中读取。保存失败时开关回到原值。
                Try(delegate{Engine.Save(normalStyle,restart.IsChecked==true);});
                restart.IsChecked=Engine.RestartOnCrash;
            };
#if MSIX
            // 包内程序路径会随更新变化，测试包不访问便携版的启动项。
            ((Grid)panel.FindName("LoginRow")).Visibility=Visibility.Collapsed;
            ((TextBlock)panel.FindName("LoginAdvice")).Visibility=Visibility.Collapsed;
            ((Border)panel.FindName("LoginDivider")).Visibility=Visibility.Collapsed;
#else
            SetupLogin(panel);
#endif
            ((Button)panel.FindName("Refresh")).Click+=Reapply;
            ((Button)panel.FindName("Quit")).Click+=delegate{Quit();};
            SetupWindowBehavior(panel);
            SetupPages(panel);
            ((Button)panel.FindName("Hide")).Click+=delegate{Hide();};
            ((Button)panel.FindName("ClosePanel")).Click+=delegate{Hide();};
            SourceInitialized+=delegate
            {
                // DWMWA_SYSTEMBACKDROP_TYPE=38，3 为桌面亚克力。不可用时保留浅色可读背景。
                var hwnd=new WindowInteropHelper(this).Handle;
                HwndSource.FromHwnd(hwnd).AddHook(OnDesktopMessage);
                TrackSession(hwnd,true);
                // 无边框窗口也需提供 WM_SETICON 大小图标，供任务栏及窗口切换器读取。
                SendMessage(hwnd,0x80,IntPtr.Zero,icon.Handle);
                SendMessage(hwnd,0x80,new IntPtr(1),icon.Handle);
                int rounded=2;
                SetBackdrop(hwnd);
                PanelTheme.Adjust(panel,Engine.Look,glass,Engine.PanelLevel(Engine.Look));
                DwmSetWindowAttribute(hwnd,33,ref rounded,4);
                Highlight();
            };
            var menu=new Forms.ContextMenuStrip();
            menu.Items.Add(Locale.Text("Open"),null,delegate{Reveal();});
            menu.Items.Add(new Forms.ToolStripSeparator());
            for(int j=0;j<Engine.Modes.Length;j++) {
                int ix=j;
                menu.Items.Add(Locale.Text(Engine.Modes[j]),null,delegate{Try(delegate{TrayMode(ix);});});
            }
            menu.Items.Add(Locale.Text("Apply"),null,delegate{Try(delegate{TrayMode(-1);});});
            menu.Opening+=delegate{TargetTray(menu);};
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add(Locale.Text("Check"),null,delegate{if(!downloading){Reveal();CheckRelease(true);}});
            menu.Items.Add(Locale.Text("History"),null,delegate{if(!downloading){Reveal();OpenNotices();}});
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add(Locale.Text("Quit"),null,delegate{Quit();});
            HelpTips.BindTray(menu);
            tray.Icon=icon;tray.Text="澄栏 ClearBar";tray.ContextMenuStrip=menu;
            tray.MouseClick+=delegate(object o,Forms.MouseEventArgs e){if(e.Button==Forms.MouseButtons.Left)Reveal();};
            SetupControls(panel);
            BindFlyouts(panel);
            BindDisplays(panel);
            var hideTray=(CheckBox)panel.FindName("HideTrayIcon");
            hideTray.IsChecked=Engine.HideTrayIcon;
            tray.Visible=!Engine.HideTrayIcon;
            hideTray.Click+=delegate
            {
                bool previous=Engine.HideTrayIcon;
                Engine.HideTrayIcon=hideTray.IsChecked==true;
                try { SaveChanges(); }
                catch(Exception error)
                {
                    hideTray.IsChecked=Engine.HideTrayIcon=previous;
                    TaskbarGuard.Log("tray setting",error);
                    MessageBox.Show(this,Locale.Text("Error"),"ClearBar");
                    return;
                }
                // 只撤销自己的图标。快捷方式和直接运行仍向原有实例发出显示信号。
                if(Engine.HideTrayIcon)alertsQueue.Finish(launch.ElapsedMilliseconds,false);
                tray.Visible=!Engine.HideTrayIcon;
                HelpTips.TrayActions(panel,Engine.HideTrayIcon);
            };
            // 光标在外部时仅读取坐标，不处理任何按键。只有存在空白时才启动。
            pointerTimer.Tick+=delegate
            {
                try
                {
                    segments.FollowPointer();
                }
                catch(Exception error)
                {
                    // 窗口被重建时暂停高频更新，交给原有布局检查重新识别。
                    pointerTimer.Stop();
                    foreach(var view in screens){view.Invalidate(false);}
                    untilCheck=1;
                    TaskbarGuard.Log("pointer update",error);
                }
            };
            timer.Interval=TimeSpan.FromSeconds(1);
            timer.Tick+=delegate{
                if(exitCommand!=null && exitCommand.Take(ExitBlocked))
                {
                    commandExit=true;
                    Quit();
                    return;
                }
                if(signal.WaitOne(0))
                {
                    if(safeRequest!=null && safeRequest.WaitOne(0)){UseSafePanel();}
                    Reveal();
                }
                if(composition.MissingFirstFrame(launch.ElapsedMilliseconds)){UseSafePanel();}
                if(composition.Pending)RetryFrame();
                if(Diagnostics.Maintain() && !sending) ExpireReport();
                if(!downloading)
                {
                    int due=schedule.Due(launch.ElapsedMilliseconds,DesktopAlerts,Engine.Notices);
                    if((due&1)!=0) CheckRelease(false);
                    if((due&2)!=0) CheckNotice(false);
                    PumpAlerts();
                }
                Try(TickDisplays);
#if !MSIX
                if(cleanup!=null)CheckCleanup();
#endif
            };
            desktopWait.Tick+=delegate{desktopWait.Stop();Try(RetryPending);};
            // 首次异步扫描在 WPF 消息循环开始后发起，保证续体在界面线程执行。
            Dispatcher.BeginInvoke(new Action(delegate
            {
                if(quitting) return;
                Try(delegate{RefreshDisplays(false);});
            }));
            timer.Start();
        }

#if !MSIX
        string removal;

        /// <summary>解释本地清理范围并请求首次确认。安装版在 Inno 内再次确认，便携版在退出前单独确认。无返回值。</summary>
        void RequestRemoval()
        {
            try
            {
                if(quitting || changingLogin || sending || addingFile || downloading || pending!=null)
                {
                    MessageBox.Show(this,Locale.Text("RemoveBusy"),"ClearBar");
                    return;
                }
                string path=Upgrade.Uninstaller();
                bool portable=path.Length==0;
                string title=Locale.Text("Uninstall");
                string details=Locale.Text("RemoveScope")+"\n\n"+Locale.Text(portable?"RemovePortable":"RemoveSetup")+
                    "\n\n"+System.IO.Path.GetDirectoryName(Forms.Application.ExecutablePath);
                if(MessageBox.Show(this,details,title,MessageBoxButton.YesNo,MessageBoxImage.Warning,
                    MessageBoxResult.No)!=MessageBoxResult.Yes){return;}
                if(portable && MessageBox.Show(this,Locale.Text("RemoveFinal"),title,MessageBoxButton.YesNo,
                    MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes){return;}
                if(quitting || pending!=null || downloading || changingLogin || path!=Upgrade.Uninstaller()){return;}
                removal=path;
                Quit();
            }
            catch(Exception){MessageBox.Show(this,Locale.Text("RemoveFailed"),"ClearBar");}
        }

        /// <summary>退出完成后复核已选卸载器 path，空串代表便携。只启动已登记的程序，不执行注册表中的参数。</summary>
        static void FinishRemoval(string path)
        {
            try
            {
                if(path!=Upgrade.Uninstaller()){throw new InvalidOperationException();}
                if(path.Length==0)
                {
                    bool ok=RemoveLocalData();
                    Upgrade.RemovePortable();
                    if(!ok){MessageBox.Show(Locale.Text("RemovePartial"),"ClearBar");}
                    return;
                }
                using(var process=Process.Start(new ProcessStartInfo(path,"/FromClearBar=1")
                {
                    WorkingDirectory=System.IO.Path.GetDirectoryName(path),UseShellExecute=false
                }))
                {
                    if(process==null){throw new InvalidOperationException();}
                }
            }
            catch(Exception){MessageBox.Show(Locale.Text(path.Length==0?"RemovePartial":"RemoveFailed"),"ClearBar");}
        }

        /// <summary>在二次确认和退出后清除本程序登录设置和本地文件。返回是否全部完成，不删除个人素材。</summary>
        static bool RemoveLocalData()
        {
            bool ok=new LoginStartup().RemoveOwned();
            Upgrade.CleanOldFiles(true);
            try{return Upgrade.RemoveProfile(System.IO.Path.GetDirectoryName(Engine.Regions)) && ok;}
            catch(Exception){return false;}
        }

        CheckBox login,quickLogin;
        TextBlock loginNotice,loginCode;
        LoginStartup startup;
        bool loginBusy,changingLogin,quitAfterLogin;

        void SetupLogin(Grid panel)
        {
            login=(CheckBox)panel.FindName("Login");
            quickLogin=(CheckBox)panel.FindName("QuickLogin");
            loginNotice=(TextBlock)panel.FindName("LoginNotice");
            loginCode=(TextBlock)panel.FindName("LoginCode");
            login.IsEnabled=quickLogin.IsEnabled=false;
            IsVisibleChanged+=delegate { if(IsVisible && page==1) UpdateLogin(null); };
            login.Click+=delegate { UpdateLogin(login.IsChecked==true?LoginMode.Normal:LoginMode.Off); };
            quickLogin.Click+=delegate { UpdateLogin(quickLogin.IsChecked==true?LoginMode.Quick:LoginMode.Normal); };
        }

        /// <summary>按 key 显示本地化说明和 error 的错误码，传入空值时隐藏提示。不写入登录设置，无返回值。</summary>
        void ShowLoginError(string key,Exception error)
        {
            if(error!=null)
            {
                loginNotice.SetResourceReference(TextBlock.TextProperty,"CB"+key);
                loginCode.Text="0x"+error.HResult.ToString("X8");
            }
            ((FrameworkElement)loginNotice.Parent).Visibility=error==null?Visibility.Collapsed:Visibility.Visible;
        }

        // Never register at startup or while refreshing the panel. Recheck both entries
        // after a click and keep scheduler RPC off the taskbar heartbeat thread.
        async void UpdateLogin(LoginMode? requested)
        {
            if(loginBusy || quitting) return;
            loginBusy=true;
            login.IsEnabled=quickLogin.IsEnabled=false;
            Exception changeError=null;
            ShowLoginError(null,null);
            try
            {
                if(requested.HasValue && startup!=null)
                {
                    bool migrate=startup.Previous!=null;
                    string prompt=Locale.Text("MoveLogin")+"\n\n"+startup.Previous+"\n→ "+Forms.Application.ExecutablePath;
                    if(!migrate || MessageBox.Show(this,prompt,"ClearBar",MessageBoxButton.YesNo,
                        MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes)
                    {
                        changingLogin=true;
                        try { await Task.Run(()=>startup.Change(requested.Value,migrate)); }
                        catch(Exception ex)
                        {
                            // 不在失败时弹窗阻塞回读，也不根据刚点击的开关猜测实际状态。
                            TaskbarGuard.Log("login change "+requested.Value,ex);
                            changeError=ex;
                        }
                        finally { changingLogin=false; }
                        if(quitAfterLogin){Quit();return;}
                    }
                }
                if(quitting){return;}
                var current=new LoginStartup();
                await Task.Run(()=>current.Read());
                if(quitting) return;
                startup=current;
                login.IsChecked=!current.Available && current.Mode==LoginMode.Off?(bool?)null:current.Mode!=LoginMode.Off;
                quickLogin.IsChecked=current.Available?(bool?)(current.Mode==LoginMode.Quick):null;
                login.IsEnabled=true;
                // 注册失败后只回读，不自动重试，也不改成另一种启动入口。
                quickLogin.IsEnabled=current.Available;
                quickLogin.Opacity=current.Available?1:.55;
                HelpTips.Set(login,current.Available?"LoginHint":"LoginError");
                HelpTips.Set(quickLogin,current.Available?"QuickHint":"LoginError");
                if(changeError!=null)
                {
                    ShowLoginError(current.ChangeErrorKey(requested.Value),changeError);
                }
                else if(current.QueryError!=null)
                {
                    ShowLoginError("LoginUnknown",current.QueryError);
                }
            }
            catch(Exception ex)
            {
                TaskbarGuard.Log("login query",ex);
                startup=null;
                login.IsChecked=quickLogin.IsChecked=null;
                HelpTips.Set(login,"LoginError");
                HelpTips.Set(quickLogin,"LoginError");
                ShowLoginError("LoginUnknown",ex);
            }
            finally { loginBusy=false; }
        }
#endif

        Button news,noticeButton;
        Updates lastRelease=null,lastNotice;
        readonly NewsAlerts alertsQueue=new NewsAlerts();
        NoticeHistory history;
        readonly NewsSchedule schedule=new NewsSchedule();
        readonly Delivery delivery=Delivery.Create();
        static bool DesktopAlerts {get{return Upgrade.SupportsUpdate && Engine.Notifications;}}
        int sourceGeneration;
        int releaseGeneration,noticeGeneration,historyPage=1;
        long lastReleaseCheck=-30000;
        bool checkingRelease=false,checkingNotice,checkingPrevious=false;
        bool historyLoaded,historyFailed,noticeFailed,loadingHistory,noticeChecked;
        NoticeReader reader;
        /// <summary>连接 panel 上的通知开关和检查按钮，托盘通知仅在用户点击时显示详情。无返回值。</summary>
        void SetupNews(Grid panel)
        {
            news=(Button)panel.FindName("News");
            noticeButton=(Button)panel.FindName("NoticeButton");
            history=NoticeHistory.Read(NoticeHistory.PathName);
            try
            {
                var file=new System.IO.FileInfo(Engine.NoticeState);
                if(file.Exists && file.Length<4096 && (file.Attributes&System.IO.FileAttributes.ReparsePoint)==0)
                {
                    alertsQueue.Load(System.IO.File.ReadAllLines(file.FullName),Forms.Application.ProductVersion);
                }
            }
            catch(Exception error){Diagnostics.Trace(Step.State,0,0,error);}
#if !MSIX
            ((Button)panel.FindName("RetryRelease")).Click+=delegate{CheckRelease(true);};
            ((Button)panel.FindName("Rollback")).Click+=delegate{ChoosePrevious();};
            ((Button)panel.FindName("CancelTransfer")).Click+=delegate
            {
                if(cancelDownload!=null){cancelDownload.Cancel();}
            };
#endif
            reader=new NoticeReader(panel,delegate
            {
                if(reader.Expanded && !historyLoaded && !loadingHistory) LoadHistory();
                else RenderNotices();
            });
            ((Button)panel.FindName("MoreHistory")).Click+=delegate{LoadHistory();};
            ((Button)panel.FindName("RefreshNotice")).Click+=delegate
            {
                if(loadingHistory || checkingNotice) return;
                historyPage=1;
                historyLoaded=historyFailed=false;
                CheckNotice(true);
            };
#if !MSIX
            var official=(Button)panel.FindName("Official");
            official.Click+=delegate{OpenReleases();};
            ((Button)panel.FindName("OpenManual")).Click+=delegate{ShowWarning(false);OpenReleases();};
            ((Button)panel.FindName("DismissUpgrade")).Click+=delegate{ShowWarning(false);};
            ((Button)panel.FindName("Install")).Click+=delegate{BeginUpgrade(!Upgrade.Installed);};
            ((Button)panel.FindName("Convert")).Click+=delegate{BeginUpgrade(false);};
#endif
            var frequency=(ComboBox)panel.FindName("Frequency");
            if(!Upgrade.SupportsUpdate)
            {
                foreach(string name in new[]{"AlertsRow","AlertsBreak","FrequencyRow","FrequencyBreak"})
                    ((FrameworkElement)panel.FindName(name)).Visibility=Visibility.Collapsed;
            }
            var choice=(ComboBox)panel.FindName("DeliveryChoice");
            choice.SelectedIndex=delivery.Configured?(int)Engine.Source:(int)DeliveryMode.GitHub;
            choice.IsEnabled=delivery.Configured;
            if(!delivery.Configured)
            {
                HelpTips.Set(choice,"DeliveryDisabled");
                HelpTips.Set((FrameworkElement)choice.Parent,"DeliveryDisabled");
            }
            bool reverting=false;
            choice.SelectionChanged+=delegate
            {
                if(!delivery.Configured || reverting || choice.SelectedIndex<0) return;
                var before=Engine.Source;
                Engine.Source=(DeliveryMode)choice.SelectedIndex;
                try{SaveChanges();}
                catch(Exception error)
                {
                    Engine.Source=before;
                    reverting=true;
                    try{choice.SelectedIndex=(int)before;}finally{reverting=false;}
                    TaskbarGuard.Log("source settings",error);
                    MessageBox.Show(this,Locale.Text("Error"),"ClearBar");
                    return;
                }
                sourceGeneration++;
                if(lastRelease!=null && lastRelease.MirrorExpiry!=0) lastRelease=null;
                historyPage=1;
                historyLoaded=historyFailed=false;
                schedule.ReleaseAt=schedule.NoticeAt=launch.ElapsedMilliseconds+2000;
                RefreshNews();
            };
            frequency.SelectedIndex=Array.IndexOf(Engine.Intervals,Engine.ReleaseMinutes);
            frequency.SelectionChanged+=delegate
            {
                if(frequency.SelectedIndex<0){return;}
                Engine.ReleaseMinutes=Engine.Intervals[frequency.SelectedIndex];
                schedule.Start(launch.ElapsedMilliseconds,1,Engine.ReleaseMinutes);
                DelaySave();
            };
            var alerts=(CheckBox)panel.FindName("Alerts");
            alerts.IsChecked=Engine.Notifications;
            var notices=(CheckBox)panel.FindName("NoticeAlerts");
            notices.IsChecked=Engine.Notices;
            notices.Click+=delegate
            {
                bool before=Engine.Notices;
                Engine.Notices=notices.IsChecked==true;
                try
                {
                    SaveChanges();
                    noticeGeneration++;
                    if(!Engine.Notices){schedule.CancelFollow();}
                    alertsQueue.Notice.Armed=false;
                    schedule.NoticeAt=launch.ElapsedMilliseconds+2000;
                    RefreshNews();
                }
                catch(Exception ex)
                {
                    Engine.Notices=before;
                    notices.IsChecked=before;
                    TaskbarGuard.Log("notice settings",ex);
                }
            };
            alerts.Click+=delegate
            {
                bool previous=Engine.Notifications;
                Engine.Notifications=alerts.IsChecked==true;
                try
                {
                    SaveChanges();
                    releaseGeneration++;
                    schedule.CancelFollow();
                    alertsQueue.Release.Armed=false;
                    schedule.ReleaseAt=launch.ElapsedMilliseconds+2000;
                    RefreshNews();
                }
                catch(Exception error)
                {
                    Engine.Notifications=previous;
                    alerts.IsChecked=previous;
                    TaskbarGuard.Log("notification settings",error);
                    MessageBox.Show(this,Locale.Text("Error"),"ClearBar");
                }
            };
            // 首页和控制台使用同一个版本入口，已读但尚未安装的版本仍可打开。
            RoutedEventHandler showVersion=delegate
            {
                if(lastRelease!=null && lastRelease.NewVersion && lastRelease.Tag==alertsQueue.Release.Id && !lastRelease.WebOnly && lastRelease.Fresh)
                    ShowNews(lastRelease,false);
                else CheckRelease(true);
            };
            news.Click+=showVersion;
            ((Button)panel.FindName("HomeRelease")).Click+=showVersion;
            ((Button)panel.FindName("HomeNotice")).Click+=delegate{OpenNotices();};
            var home=(FrameworkElement)panel.FindName("HomePage");
            var settings=(FrameworkElement)panel.FindName("HomeSettings");
            var card=(Border)panel.FindName("HomeNews");
            SizeChangedEventHandler arrange=delegate
            {
                double free=home.ActualHeight-settings.ActualHeight;
                card.Height=Math.Max(64,Math.Min(104,free-16));
                ((TextBlock)panel.FindName("HomeSummary")).MaxHeight=card.Height>=85?40:20;
            };
            home.SizeChanged+=arrange;
            settings.SizeChanged+=arrange;
            noticeButton.Click+=delegate{OpenNotices();};
            ((Button)panel.FindName("Inbox")).Click+=delegate
            {
                if(downloading){return;}
                if(DesktopAlerts && (alertsQueue.Release.Unread ||
                    (!(Engine.Notices && alertsQueue.Notice.Unread) && lastRelease!=null && lastRelease.NewVersion)))
                {
                    if(lastRelease!=null && lastRelease.Fresh && lastRelease.Tag==alertsQueue.Release.Id){ShowNews(lastRelease,false);}
                    else{CheckRelease(true);}
                }
                else{OpenNotices();}
            };
            IsVisibleChanged+=delegate{ReadVisibleNews();};
            StateChanged+=delegate{ReadVisibleNews();};
            tray.BalloonTipShown+=delegate{ConfirmAlert();};
            tray.BalloonTipClosed+=delegate{EndAlert(true);};
            tray.BalloonTipClicked+=delegate
            {
                if(quitting || !tray.Visible) return;
                ConfirmAlert();
                var item=alertsQueue.Click(launch.ElapsedMilliseconds);
                if(downloading || item==null) return;
                if(item==alertsQueue.Release && DesktopAlerts)
                {
                    Reveal();
                    if(lastRelease!=null && lastRelease.NewVersion && lastRelease.Fresh) ShowNews(lastRelease,false);
                    else CheckRelease(true);
                }
                else if(item==alertsQueue.Notice && Engine.Notices){Reveal();OpenNotices();}
            };
            RefreshNews();
        }

        void RefreshNews()
        {
            if(news==null) return;
            var panel=(Grid)Content;
            ((FrameworkElement)panel.FindName("ReleaseDot")).Visibility=DesktopAlerts && alertsQueue.Release.Unread?Visibility.Visible:Visibility.Collapsed;
            ((FrameworkElement)panel.FindName("NoticeDot")).Visibility=Engine.Notices && alertsQueue.Notice.Unread?Visibility.Visible:Visibility.Collapsed;
            bool hasRelease=DesktopAlerts && alertsQueue.Release.Unread;
            bool hasNotice=Engine.Notices && alertsQueue.Notice.Unread;
            bool available=DesktopAlerts && lastRelease!=null && lastRelease.NewVersion;
            ((TextBlock)panel.FindName("CheckLabel")).SetResourceReference(TextBlock.TextProperty,available?"CBUpdate":"CBCheck");
            string summary=lastNotice!=null?lastNotice.Notice:"";
            if(summary.Length==0 && history!=null)
            {
                var cached=history.Items.Find(x=>x.Id==alertsQueue.Notice.Id);
                if(cached!=null){summary=cached.Text;}
            }
            var snippet=(TextBlock)panel.FindName("HomeSummary");
            snippet.Text=summary.Length==0?Locale.Text(noticeFailed?"HistoryOffline":checkingNotice?"Checking":
                noticeChecked?"NoNotice":"Notice"):
                (lastNotice==null || noticeFailed?Locale.Text("CachedNotice")+" · ":"")+
                System.Text.RegularExpressions.Regex.Replace(summary,@"\s+"," ").Trim();
            ((TextBlock)panel.FindName("HomeReleaseState")).Text=Locale.Text(available?"Update":
                checkingRelease?"Checking":lastRelease==null || !lastRelease.Fresh || !DesktopAlerts?"Check":"Current");
            ((TextBlock)panel.FindName("HomeVersion")).Text=available?lastRelease.Tag:Forms.Application.ProductVersion;
            ((FrameworkElement)panel.FindName("HomeNoticeDot")).Visibility=hasNotice?Visibility.Visible:Visibility.Collapsed;
            ((FrameworkElement)panel.FindName("HomeReleaseDot")).Visibility=hasRelease?Visibility.Visible:Visibility.Collapsed;
            var inbox=(Button)panel.FindName("Inbox");
            inbox.Visibility=(hasRelease || hasNotice || available) && !downloading?Visibility.Visible:Visibility.Collapsed;
            bool releaseInbox=hasRelease || (!hasNotice && available);
            HelpTips.Set(inbox,releaseInbox?HelpTips.UpdateKey:"NoticeHint");
            System.Windows.Automation.AutomationProperties.SetName(inbox,Locale.Text(releaseInbox?"Update":"Notice"));
            var menu=tray.ContextMenuStrip.Items;
            menu[menu.Count-4].Text=(hasRelease?"●  ":"")+Locale.Text(hasRelease || available?"Update":"Check");
            menu[menu.Count-3].Text=(hasNotice?"●  ":"")+Locale.Text("History");
            bool ready=!checkingRelease && !checkingPrevious && !downloading;
            ((Button)panel.FindName("RetryRelease")).IsEnabled=ready;
            ((Button)panel.FindName("Rollback")).IsEnabled=ready;
            ((TextBlock)panel.FindName("RollbackLabel")).Text=Locale.Text(checkingPrevious?"Checking":"Rollback");
            ((Button)panel.FindName("Install")).IsEnabled=((Button)panel.FindName("Convert")).IsEnabled=ready;
        }
        Updates displayed=null;
        bool downloading=false,restoredForUpdate;
#if !MSIX
        Upgrade pending;
        Upgrade.Cleanup cleanup=new Upgrade.Cleanup();
        bool cleanupRetry;

        // 在原有低频状态检查后确认整组任务栏完成接管。文件访问留在后台，最多尝试两次。
        async void CheckCleanup()
        {
            bool ready=readyLogged && !quitting && !downloading && pending==null && !saveFailed &&
                screens.Count>0 && screens.TrueForAll(view=>view.ok && !view.Retired && !view.Suspended &&
                    !view.Fallback && !view.native.Compatibility && !view.Pending && view.route!=Diagnostics.GaussianFallback);
            if(!cleanup.Due(launch.ElapsedMilliseconds,ready,cleanupRetry))return;
            cleanup=null;
            if(!await Task.Run(()=>Upgrade.CleanOldFiles()) && !cleanupRetry && !quitting)
            {
                cleanupRetry=true;
                cleanup=new Upgrade.Cleanup();
            }
        }
        bool quitAfterDownload;
        CancellationTokenSource cancelDownload;

        /// <summary>打开固定仓库发布页，失败时显示可复制的网址。不接收远端链接或命令。</summary>
        internal static void OpenReleases()
        {
            try{Process.Start(new ProcessStartInfo(Updates.Page){UseShellExecute=true});}
            catch(Exception){MessageBox.Show(Updates.Page,"ClearBar");}
        }

        /// <summary>在主面板原有毛玻璃内展示最新结果及安装选择，不自动启动下载。</summary>
        void ShowNews(Updates current,bool loading)
        {
            if(downloading) return;
            displayed=loading?new Updates():current;
            RefreshNews();
            var panel=(Grid)Content;
            bool release=displayed.ReleaseRead && displayed.NewVersion;
            string summary=loading?"":!displayed.ReleaseRead?Locale.Text("VersionUnavailable"):
                displayed.WebOnly && release?Locale.Text("WebOnly"):"";
            ((Border)panel.FindName("ReleaseBody")).Visibility=release &&
                (!displayed.WebOnly || !string.IsNullOrEmpty(displayed.Notes))?Visibility.Visible:Visibility.Collapsed;
            ((TextBlock)panel.FindName("ReleaseNotes")).Text=string.IsNullOrWhiteSpace(displayed.Notes)?
                Locale.Text("NoNotes"):displayed.Notes;
            ((TextBlock)panel.FindName("NewsHeading")).Text=Locale.Text(loading?"Checking":displayed.ReleaseHeading);
            ((TextBlock)panel.FindName("NewsVersion")).Text="ClearBar   "+Forms.Application.ProductVersion+
                (release?"   →   "+displayed.Tag:"");
            ((TextBlock)panel.FindName("NewsSummary")).Text=summary;
            ((Border)panel.FindName("NewsBody")).Visibility=summary.Length==0?Visibility.Collapsed:Visibility.Visible;
            ((ScrollViewer)panel.FindName("NotesScroll")).ScrollToTop();
            var info=(TextBlock)panel.FindName("InstallInfo");
            var install=(Button)panel.FindName("Install");
            var convert=(Button)panel.FindName("Convert");
            var open=(Button)panel.FindName("Official");
            bool available=release && !displayed.WebOnly && displayed.Assets!=null && Upgrade.SupportsUpdate;
            bool portable=available && !Upgrade.Installed;
            info.Text=available?Locale.Text("InstallInfo"):"";
            info.Visibility=install.Visibility=available?Visibility.Visible:Visibility.Collapsed;
            info.Foreground=new SolidColorBrush(Color.FromRgb(53,89,119));
            install.Content=Locale.Text(portable?"KeepPortable":"Install");
            convert.Visibility=portable?Visibility.Visible:Visibility.Collapsed;
            open.Visibility=loading?Visibility.Collapsed:Visibility.Visible;
            ((Button)panel.FindName("RetryRelease")).Visibility=loading?Visibility.Collapsed:Visibility.Visible;
            ((Button)panel.FindName("Rollback")).Visibility=loading || !Upgrade.SupportsUpdate?Visibility.Collapsed:Visibility.Visible;
            ((ProgressBar)panel.FindName("InstallProgress")).Visibility=Visibility.Collapsed;
            if(page!=4){Navigate(4);}
            if(release && Reading(4)) ReadAlert(alertsQueue.Release,displayed.Tag);
        }

        /// <summary>按 visible 显示或收起毛玻璃更新失败提示，隔离底层按钮焦点，不自动打开浏览器。</summary>
        void ShowWarning(bool visible)
        {
            var panel=(Grid)Content;
            ((FrameworkElement)panel.FindName("Interface")).IsEnabled=!visible;
            ((Grid)panel.FindName("UpdateWarning")).Visibility=visible?Visibility.Visible:Visibility.Collapsed;
            if(visible)
            {
                if(!IsVisible || WindowState==WindowState.Minimized){Reveal();}
                ((Button)panel.FindName("DismissUpgrade")).Focus();
            }
            else{navigate.Focus();}
        }

        /// <summary>窗口已经销毁且无法重启时才使用系统提示，用户确认后打开 GitHub。无参数和返回值。</summary>
        static void OfferManualDownload()
        {
            if(MessageBox.Show(Locale.Text("UpgradeFail")+"\n\n"+Locale.Text("ManualDownload")+"?",
                "ClearBar",MessageBoxButton.YesNo,MessageBoxImage.Warning)==MessageBoxResult.Yes)
            {
                OpenReleases();
            }
        }

        // 只从更新详情页主动进入。保留原来的最新版本结果，旧版本不进入提醒队列。
        async void ChoosePrevious()
        {
            if(!Upgrade.SupportsUpdate || checkingPrevious || checkingRelease || downloading || quitting || !Reading(4)) return;
            var origin=displayed;
            var local=Forms.Application.ProductVersion;
            var panel=(Grid)Content;
            var info=(TextBlock)panel.FindName("InstallInfo");
            checkingPrevious=true;
            RefreshNews();
            Updates previous=null;
            try
            {
                var mode=Engine.Source;
                int revision=sourceGeneration;
                var network=new NetTrace();
                previous=await Task.Run(()=>delivery.Previous(local,mode,()=>Updates.FetchPrevious(local),network));
                if(revision!=sourceGeneration){network.Mark(NetPoint.SourceChanged);return;}
            }
            catch(Exception error)
            {
                Diagnostics.Trace(Step.Select,0,0,error);
                if(!quitting && displayed==origin && Reading(4))
                {
                    info.Visibility=Visibility.Visible;
                    info.Foreground=Brushes.Firebrick;
                    info.Text=Locale.Text("RollbackUnavailable");
                }
                return;
            }
            finally
            {
                checkingPrevious=false;
                if(!quitting){RefreshNews();}
            }
            if(quitting || displayed!=origin || !Reading(4) || downloading || pending!=null) return;
            if(previous==null)
            {
                info.Visibility=Visibility.Visible;
                info.Foreground=new SolidColorBrush(Color.FromRgb(53,89,119));
                info.Text=Locale.Text("NoPrevious");
                return;
            }
            string message="ClearBar   "+local+"   →   "+previous.Tag+"\n\n"+Locale.Text("RollbackConfirm");
            if(MessageBox.Show(this,message,Locale.Text("Rollback"),MessageBoxButton.YesNo,
                MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes) return;
            if(!quitting && displayed==origin && Reading(4) && pending==null)
                BeginUpgrade(!Upgrade.Installed,previous);
        }

        /// <summary>回滚目标只能由回滚确认入口提供。常规更新保留原来的版本限制。</summary>
        async void BeginUpgrade(bool portable,Updates previous=null)
        {
            if(sending){MessageBox.Show(this,Locale.Text("Sending"),"ClearBar");return;}
            bool rollback=previous!=null;
            if(downloading || checkingPrevious || checkingRelease || quitting || displayed==null || pending!=null){return;}
            if(rollback?!previous.PreviousVersion:(!displayed.NewVersion || displayed.WebOnly)){return;}
#if !MSIX
            if(changingLogin){return;}
#endif
            var panel=(Grid)Content;
            var progress=(ProgressBar)panel.FindName("InstallProgress");
            var info=(TextBlock)panel.FindName("InstallInfo");
            var update=previous??displayed;
            var source=new CancellationTokenSource();
            cancelDownload=source;
            downloading=true;
            navigate.IsEnabled=false;
            RefreshNews();
            ((Button)panel.FindName("Official")).IsEnabled=false;
            ((Button)panel.FindName("CancelTransfer")).Visibility=Visibility.Visible;
            ((Button)panel.FindName("Rollback")).Visibility=Visibility.Collapsed;
            ((Button)panel.FindName("RetryRelease")).Visibility=Visibility.Collapsed;
            info.Visibility=Visibility.Visible;
            info.Foreground=new SolidColorBrush(Color.FromRgb(53,89,119));
            string target=rollback?update.Tag+"   ":"";
            progress.Visibility=Visibility.Visible;
            progress.Value=0;
            info.Text=target+Locale.Text("Download")+"…";
            var report=new Progress<int>(delegate(int value)
            {
                if(cancelDownload==source && !quitting)
                {
                    progress.Value=Math.Max(0,value);
                    info.Text=target+(value<0?Locale.Text("Retry")+"   "+(-value)+"/2":Locale.Text("Download")+"   "+value+"%");
                }
            });
            try
            {
                var mode=Engine.Source;
                RenderTrace.Life(rollback?"Rollback":"Update");
                if(!delivery.Permits(update)) throw new System.IO.InvalidDataException();
                var package=await Task.Run(()=>Upgrade.Prepare(update,portable,report,source.Token,rollback,delivery.Installer(mode)));
                if(quitting || source.IsCancellationRequested){package.Dispose();}
                else{pending=package;RenderTrace.Life("Prepared");}
            }
            catch(Exception error)
            {
                if(!quitting && !source.IsCancellationRequested)
                {
                    TaskbarGuard.Log("update verification",error);
                    info.Text=Locale.Text(rollback?"RollbackUnavailable":"UpgradeFail");
                    info.Foreground=Brushes.Firebrick;
                    if(!rollback){ShowWarning(true);}
                }
            }
            finally
            {
                bool canceled=source.IsCancellationRequested;
                cancelDownload=null;
                source.Dispose();
                downloading=false;
                progress.Visibility=Visibility.Collapsed;
                ((Button)panel.FindName("CancelTransfer")).Visibility=Visibility.Collapsed;
                ((Button)panel.FindName("Rollback")).Visibility=Upgrade.SupportsUpdate?Visibility.Visible:Visibility.Collapsed;
                ((Button)panel.FindName("RetryRelease")).Visibility=Visibility.Visible;
                navigate.IsEnabled=true;
                RefreshNews();
                ((Button)panel.FindName("Official")).IsEnabled=true;
                if(canceled && !quitting && !quitAfterDownload){ShowNews(displayed,false);}
            }
            if((pending!=null || quitAfterDownload) && !quitting){Quit();}
        }
#else
        void ShowNews(Updates current,bool loading){CheckRelease(true);}
#endif

        bool Reading(int index){return page==index && IsVisible && WindowState!=WindowState.Minimized;}

        void ReadVisibleNews()
        {
            if(quitting) return;
            if(Reading(4) && displayed!=null && displayed.NewVersion) ReadAlert(alertsQueue.Release,displayed.Tag);
            if(Reading(6) && alertsQueue.Notice.Unread && reader!=null && reader.VisibleId==alertsQueue.Notice.Id)
                ReadAlert(alertsQueue.Notice,alertsQueue.Notice.Id);
        }

        void SaveNewsState()
        {
            try{Engine.WriteSettings(Engine.NoticeState,alertsQueue.Encode());}
            catch(Exception error){Diagnostics.Trace(Step.State,0,0,error);}
        }

        void ReadAlert(NewsItem item,string id)
        {
            if(!item.View(id)) return;
            Diagnostics.Trace(item==alertsQueue.Release?Step.VersionRead:Step.NoticeRead,0,0);
            SaveNewsState();
            RefreshNews();
        }

        void ConfirmAlert()
        {
            long now=launch.ElapsedMilliseconds;
            if(quitting || !tray.Visible || !alertsQueue.Shown(now)) return;
            Diagnostics.Trace(alertsQueue.Active==alertsQueue.Release?Step.VersionShown:Step.NoticeShown,
                now-alertsQueue.Started,0);
            SaveNewsState();
        }

        void EndAlert(bool closed)
        {
            if(quitting || alertsQueue.Active==null) return;
            long now=launch.ElapsedMilliseconds;
            if(!alertsQueue.Confirmed)
                Diagnostics.Trace(alertsQueue.Active==alertsQueue.Release?Step.VersionShown:Step.NoticeShown,
                    now-alertsQueue.Started,0,new TimeoutException());
            alertsQueue.Finish(now,closed);
        }

        // 由现有秒定时器驱动。两个结果均就绪时版本优先，通知失败保留红点，重试不打断用户。
        void PumpAlerts()
        {
            if(!tray.Visible)return; // 隐藏期间只保留面板未读标记，不消耗气泡提醒次数。
            long now=launch.ElapsedMilliseconds;
            if(alertsQueue.Expired(now)) EndAlert(false);
            var item=alertsQueue.Begin(now,DesktopAlerts && lastRelease!=null && lastRelease.NewVersion,
                Engine.Notices && lastNotice!=null,checkingRelease && now-lastReleaseCheck<15000);
            if(item==null) return;
            bool version=item==alertsQueue.Release;
            Step stage=version?Step.VersionAlert:Step.NoticeAlert;
            try
            {
                string title=version?Locale.Text("Update")+" · "+lastRelease.Tag:Locale.Text("Notice");
                string text=version?lastRelease.Notes:lastNotice.Notice;
                if(string.IsNullOrEmpty(text)) text=Locale.Text("NoNotes");
                tray.ShowBalloonTip(8000,"ClearBar · "+title,text.Length>200?text.Substring(0,200)+"…":text,Forms.ToolTipIcon.Info);
                Diagnostics.Trace(stage,launch.ElapsedMilliseconds-now,0);
            }
            catch(Exception error)
            {
                Diagnostics.Trace(stage,launch.ElapsedMilliseconds-now,0,error);
                alertsQueue.Finish(launch.ElapsedMilliseconds,false);
            }
        }
        // 版本检查不等公告，不用公告的结果覆盖安装元数据。用户离开后不切回原页面。
#if MSIX
        void CheckRelease(bool manual)
        {
            if(!manual || quitting) return;
            const string store="ms-windows-store://downloadsandupdates";
            try{Process.Start(new ProcessStartInfo(store){UseShellExecute=true});}
            catch(Exception){MessageBox.Show(this,store,"Microsoft Store");}
        }
#else
        async void CheckRelease(bool manual)
        {
            if(quitting || downloading || (checkingPrevious && !manual)) return;
            if(manual)
            {
                ShowNews(lastRelease,true);
            }
            if(checkingRelease || (!manual && !DesktopAlerts)) return;
            checkingRelease=true;
            lastReleaseCheck=launch.ElapsedMilliseconds;
            int generation=releaseGeneration;
            bool review=manual || schedule.CheckOrigin(lastReleaseCheck);
            if(schedule.BeginRelease(lastReleaseCheck,Engine.ReleaseMinutes))
            {
                Diagnostics.Trace(Step.FollowRelease,0,0);
            }
            RefreshNews();
            try
            {
                string version=Forms.Application.ProductVersion;
                var mode=Engine.Source;
                int revision=sourceGeneration;
                var network=new NetTrace();
                var result=await Task.Run(()=>delivery.Release(version,mode,review,audit=>Updates.Fetch(version,1,false,"",null,true,audit),network));
                if(revision!=sourceGeneration){network.Mark(NetPoint.SourceChanged);return;}
                bool viewing=Reading(4);
                if(quitting || (generation!=releaseGeneration && !viewing)){network.Mark(quitting?NetPoint.Closing:NetPoint.Superseded);return;}
                bool complete=result.ReleaseRead && !(result.WebOnly && result.NewVersion && Upgrade.SupportsUpdate);
                schedule.ReleaseResult(launch.ElapsedMilliseconds,complete,complete && result.NewVersion);
                // 正式版提醒已经展示过但更新未完成时，保留同版本入口，避免每次公告重复弹窗。
                if(result.ReleaseRead && lastRelease!=null && lastRelease.Tag==result.Tag &&
                    lastRelease.Assets!=null && result.WebOnly && delivery.Permits(lastRelease)){result=lastRelease;}
                if(result.ReleaseRead)
                {
                    lastRelease=result;
                    Diagnostics.Trace(result.NewVersion?Step.NewVersion:Step.UpToDate,0,0);
                    if(alertsQueue.Release.Observe(result.NewVersion?result.Tag:"",Engine.Notifications && !viewing))
                        SaveNewsState();
                }
                if(page==4 && !downloading) ShowNews(result,false);
            }
            catch(Exception error)
            {
                schedule.ReleaseResult(launch.ElapsedMilliseconds,false);
                if(lastRelease!=null && !lastRelease.WebOnly && !delivery.Permits(lastRelease)) lastRelease=null;
                Diagnostics.Trace(Step.Display,0,0,error);
                TaskbarGuard.Log("release check",error);
                if(!quitting && page==4) ShowNews(new Updates(),false);
            }
            finally
            {
                checkingRelease=false;
                if(!quitting) RefreshNews();
            }
        }

#endif
        void StoreHistory()
        {
            try { history.Save(NoticeHistory.PathName); }
            catch(Exception error) { Diagnostics.Trace(Step.State,0,0,error); }
        }

        void OpenNotices()
        {
            reader.SetExpanded(false);
            Navigate(6);
            RenderNotices();
            CheckNotice(true);
        }

        async void CheckNotice(bool manual)
        {
            if(checkingNotice || quitting || downloading || (!manual && !Engine.Notices)) return;
            checkingNotice=true;
            int generation=noticeGeneration;
            schedule.Start(launch.ElapsedMilliseconds,2,Engine.ReleaseMinutes);
            var mode=Engine.Source;
            int revision=sourceGeneration;
            string oldId=alertsQueue.Notice.Id;
            RefreshNews();
            if(page==6) RenderNotices();
            try
            {
                bool backup=schedule.AllowBackup(launch.ElapsedMilliseconds);
                var network=new NetTrace();
                var result=await Task.Run(()=>delivery.Notice(mode,manual,(etag,audit)=>Updates.Fetch("",2,false,oldId,etag,backup,audit),network));
                if(revision!=sourceGeneration){network.Mark(NetPoint.SourceChanged);return;}
                if(quitting || (generation!=noticeGeneration && page!=6)){network.Mark(quitting?NetPoint.Closing:NetPoint.Superseded);return;}
                schedule.NoticeResult(launch.ElapsedMilliseconds,result.NoticeRead,result.BackupTried);
                noticeFailed=!result.NoticeRead;
                if(!result.NoticeRead) return;
                noticeChecked=true;
                if(result.NoticeUnchanged) return;
                lastNotice=result.Id.Length==0?null:result;
                bool changed=alertsQueue.Notice.Observe(result.Id,Engine.Notices && !Reading(6));
                if(changed) SaveNewsState();
                if(result.Id.Length==0) return;
                if(changed || !history.Items.Exists(x=>x.Id==result.Id))
                {
                    history.Add(result,DateTime.UtcNow,true);
                    StoreHistory();
                }
                if(changed && DesktopAlerts && Engine.Notices)
                {
                    schedule.Follow(launch.ElapsedMilliseconds);
                    if(!checkingRelease){CheckRelease(false);}
                }
            }
            catch(Exception error){noticeFailed=true;Diagnostics.Trace(Step.Display,0,0,error);}
            finally
            {
                checkingNotice=false;
                if(!quitting)
                {
                    RefreshNews();
                    if(page==6)
                    {
                        RenderNotices();
                        if(reader.Expanded && !historyLoaded && !historyFailed && revision==sourceGeneration) LoadHistory();
                    }
                }
            }
        }

        async void LoadHistory()
        {
            if(!reader.Expanded || page!=6 || checkingNotice || loadingHistory || quitting ||
                historyPage>NoticeHistory.Capacity/NoticeHistory.PageSize) return;
            loadingHistory=true;
            RenderNotices();
            try
            {
                int number=historyPage;
                var mode=Engine.Source;
                int revision=sourceGeneration;
                var network=new NetTrace();
                var batch=await Task.Run(()=>delivery.History(number,mode,()=>NoticeHistory.Load(number,Updates.ReadHistory),network));
                if(quitting || revision!=sourceGeneration){network.Mark(quitting?NetPoint.Closing:NetPoint.SourceChanged);return;}
                history.Merge(batch);
                if(batch.Items.Count!=0) StoreHistory();
                historyFailed=batch.Incomplete;
                historyLoaded=!historyFailed || (batch.More && batch.Items.Count>0);
                if(historyLoaded)
                {
                    historyPage=batch.More?number+1:1+NoticeHistory.Capacity/NoticeHistory.PageSize;
                }
            }
            finally
            {
                loadingHistory=false;
                if(!quitting && page==6) RenderNotices();
            }
        }

        void RenderNotices()
        {
            reader.Render(history,alertsQueue.Notice.Id,lastNotice,checkingNotice,noticeFailed,
                loadingHistory,historyFailed,historyPage<=NoticeHistory.Capacity/NoticeHistory.PageSize,historyFailed && !historyLoaded);
            ReadVisibleNews();
        }
        /// <summary>按所选语言刷新面板、托盘和状态文字。无参数、无返回值，不重启媒体。</summary>
        void SetLanguage()
        {
            foreach(var item in Locale.Rows)
            {
                Application.Current.Resources["CB"+item.Key]=item.Value[Locale.Index+1];
            }
            var panel=(Grid)Content;
            Locale.Typography(panel);
            string name=Locale.Index==0?"澄栏":Locale.Index<4?"澄欄":"ClearBar";
            Title=Locale.Index<4?name+"  ClearBar":name;
            ((TextBlock)panel.FindName("Brand")).Text=name;
            ((TextBlock)panel.FindName("EnglishBrand")).Visibility=Locale.Index<4?Visibility.Visible:Visibility.Collapsed;
            if(swatch!=null)
            {
                swatch.Close();
            }
            var menu=tray.ContextMenuStrip.Items;
            menu[0].Text=Locale.Text("Open");
            for(int i=0;i<styles.Length;i++)
            {
                menu[2+i].Text=Locale.Text(Engine.Modes[i]);
            }
            menu[2+styles.Length].Text=Locale.Text("Apply");
            menu[menu.Count-1].Text=Locale.Text("Quit")+" · ClearBar";
            HelpTips.TranslateTray(menu);
            tray.Text=Title;
            RefreshFlyoutSettings();
            windowSettings.SelectMode(normalStyle);
            RefreshRuleHint();
            ShowMediaSettings();
            RefreshNews();
        }

        /// <summary>显示文件名、比例和文件不可用提示，保留完整路径在本地工具提示中。无参数和返回值。</summary>
        async void ShowMediaSettings()
        {
            var panel=(Grid)Content;
            var title=(TextBlock)panel.FindName("FileName");
            ShowPreview();
            string path=Engine.CurrentPath;
            string removed=mediaChooser==null?null:mediaChooser.RemovedName(normalStyle);
            bool failed=style==normalStyle && gaps.MediaFailed;
            if(path.Length==0 && !string.IsNullOrEmpty(removed))
            {
                title.Text=Locale.Text("MediaRemoved")+" "+removed;
                HelpTips.Show(title,title.Text);
            }
            else
            {
                if(path.Length==0) HelpTips.Set(title,"PlansHint");
                else HelpTips.Show(title,path);
                title.Text=path.Length==0?Locale.Text(normalStyle==Engine.Picture?"MissingImage":"Missing"):
                    failed?Locale.Text("MediaError"):path.Substring(path.LastIndexOf('\\')+1);
            }
            ((TextBlock)panel.FindName("PositionValue")).Text=Engine.CurrentPosition+"%";
            ((TextBlock)panel.FindName("SizeValue")).Text=Engine.CurrentScale+"%";
            if(!quitting && failed && IsVisible && page==0 && mediaChooser!=null) await mediaChooser.VerifyFailure(normalStyle);
        }

        /// <summary>面板可见时复用任务栏的同一帧源，按预览条尺寸独立限幅。隐藏时解除引用，无参数和返回值。</summary>
        void ShowPreview()
        {
            if(Content==null){return;}
            var image=(Image)((Grid)Content).FindName("MediaPreview");
            var source=IsVisible && page==0 && !Suspended && style==normalStyle && Engine.IsMedia(style)?gaps.Preview:null;
            image.Source=source;
            if(source==null){return;}
            Rect area=Motion.Fit(420,39,(int)Math.Max(1,source.Width),(int)Math.Max(1,source.Height),Engine.CurrentScale,Engine.CurrentPosition);
            image.Width=area.Width;
            image.Height=area.Height;
            Canvas.SetLeft(image,area.Left);
            Canvas.SetTop(image,103+area.Top);
        }

        /// <summary>按当前编辑的媒体类型更新播放窗口。统一设置中即使主屏因窗口规则暂停，副屏仍能实时调整。</summary>
        void ArrangeDisplayedMedia()
        {
            foreach(var view in screens)
            {
                if(view.profile==Engine.Editing && view.style==normalStyle && !view.Suspended && view.gaps.Preview!=null)
                {
                    // 同一外观的同一媒体共用解码器，Arrange 会一次更新其所有显示目标。
                    view.gaps.ArrangeMedia();
                    break;
                }
            }
        }

        MediaChooser mediaChooser;
        /// <summary>为 panel 绑定语言选择、媒体文件、水平位置和等比缩放。只在用户操作时保存，无返回值。</summary>
        void SetupControls(Grid panel)
        {
            var languages=(ComboBox)panel.FindName("Language");
            for(int i=1;i<Locale.Rows["Name"].Length;i++)
            {
                languages.Items.Add(Locale.Rows["Name"][i]);
            }
            languages.SelectedIndex=Locale.Index;
            SetLanguage();
            languages.SelectionChanged+=delegate
            {
                Locale.Index=languages.SelectedIndex;
                SetLanguage();
                HelpTips.Refresh(panel);
                DelaySave();
                DisplayChoices();
                Try(delegate{RefreshDisplays(false);});
            };
            var position=(Slider)panel.FindName("PositionSlider");
            var size=(Slider)panel.FindName("SizeSlider");
            position.Value=Engine.CurrentPosition;
            size.Value=Engine.CurrentScale;
            position.ValueChanged+=delegate
            {
                if(syncMedia){return;}
                if(Engine.PictureSelected){Engine.PicturePosition=(int)position.Value;}
                else{Engine.Position=(int)position.Value;}
                ArrangeDisplayedMedia();
                DelaySave();
            };
            size.ValueChanged+=delegate
            {
                if(syncMedia){return;}
                if(Engine.PictureSelected){Engine.PictureScale=(int)size.Value;}
                else{Engine.Scale=(int)size.Value;}
                ArrangeDisplayedMedia();
                DelaySave();
            };
            mediaChooser=new MediaChooser(panel,delegate(int mode,bool reload)
            {
                if(quitting) return;
                Try(delegate
                {
                    DelaySave();
                    // 最大化规则可能正在显示另一种样式，不能影响它的媒体播放。
                    if(reload)
                    {
                        foreach(var view in screens)
                        {
                            if(view.profile!=Engine.Editing || view.style!=mode){continue;}
                            view.gaps.StopMedia();
                            view.Invalidate(false);
                        }
                        ApplyDisplays();
                    }
                });
            });
            ((Button)panel.FindName("Browse")).Click+=async delegate
            {
                await mediaChooser.Open(normalStyle);
            };
            HelpTips.Bind(panel);
            SetupNews(panel);
        }

        [DllImport("wtsapi32.dll")]
        static extern bool WTSRegisterSessionNotification(IntPtr hwnd,int flags);
        [DllImport("wtsapi32.dll")]
        static extern bool WTSUnRegisterSessionNotification(IntPtr hwnd);
        bool sessionEvents;

        // 仅当前会话，忽略会话号。通知不可用不影响应用启动。
        void TrackSession(IntPtr hwnd,bool enabled)
        {
            if(hwnd==IntPtr.Zero || enabled==sessionEvents)return;
            try
            {
                if(enabled)sessionEvents=WTSRegisterSessionNotification(hwnd,0);
                else if(WTSUnRegisterSessionNotification(hwnd))sessionEvents=false;
            }
            catch(DllNotFoundException){}
            catch(EntryPointNotFoundException){}
        }

        /// <summary>监听本窗口 hwnd 的消息 msg，w 和 l 为系统附加信息。合并桌面变更后重检，保持 handled 不变并返回零。</summary>
        IntPtr OnDesktopMessage(IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool handled)
        {
            if(!quitting && (msg==0x031E || msg==0x007E || msg==0x0218 || msg==0x02B1 ||
                msg==0x031A || (taskbarCreated!=0 && msg==taskbarCreated)))
            {
                if(msg==0x031E || msg==0x0218 || msg==0x02B1)composition.Wake();
                // 解锁、重新连接和桌面合成重建时，仅唤醒当前失败的屏幕。通知本身不读取会话信息。
                long reason=w.ToInt64();
                if(msg==0x031E || (msg==0x0218 && (reason==7 || reason==18)) || (msg==0x02B1 && (reason==1 || reason==3 || reason==8)))
                {
                    composition.VisibilityChanged(IsVisible && WindowState!=WindowState.Minimized,launch.ElapsedMilliseconds);
                    foreach(var view in screens){view.DesktopReturned();}
                    untilCheck=1;
                }
                if(Engine.Logging)Diagnostics.DesktopMessage(msg,w.ToInt64(),taskbarCreated);
            }
            // WM_WINDOWPOSCHANGED 在移动、显隐、层级或大小变更时同步，无需常驻轮询。
            if(msg==0x0047 && Engine.Look==PanelLook.Liquid && !exitStarted){SyncPanelGlass(hwnd);}
            // 跨屏点击有时只发 WM_ACTIVATE，不发 SC_RESTORE。让系统先处理激活，再补回仍最小化的可见面板。
            if(msg==0x0006 && (w.ToInt64()&0xffff)!=0 && !quitting && WindowState==WindowState.Minimized)
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate
                {
                    if(!quitting && IsVisible && IsActive && WindowState==WindowState.Minimized)
                    {
                        WindowState=WindowState.Normal;
                    }
                }));
            }
            // 2026/12/29 10:12:35  Xy9peng  系统更改高对比度、透明效果或桌面合成后，刷新面板而不改用户开关。
            if(!quitting && (msg==0x001A || msg==0x031A || msg==0x031E))
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate
                {
                    if(quitting || Controller!=hwnd){return;}
                    var panel=(Grid)Content;
                    SetBackdrop(hwnd);
                    PanelTheme.Apply(panel,Engine.Look,glass);
                    UpdateHeader(panel);
                }));
            }
            // 2026/12/29 17:37:33  Xy9peng  普通整条由原生端点就地重排，仅分段需按本屏新按钮位置重测。
            if(!quitting && msg==NativeTaskbar.RowChanged)
            {
                var changed=screens.Find(view=>view.style==Engine.Split && view.native.OwnsLayout(w,l));
                if(changed!=null)
                {
                    Dispatcher.BeginInvoke(DispatcherPriority.Normal,new Action(delegate
                    {
                        if(quitting || changed.Retired || changed.style!=Engine.Split || !changed.native.OwnsLayout(w,l)){return;}
                        changed.Invalidate(false);
                        changed.Try(changed.Check);
                    }));
                }
            }
            // WM_DISPLAYCHANGE、WM_POWERBROADCAST 恢复事件和桌面重建后，等待任务栏窗口就绪。
            if(!quitting && (msg==0x7E || (msg==0x218 && (w.ToInt64()==18 || w.ToInt64()==7 || w.ToInt64()==6)) ||
                (taskbarCreated!=0 && msg==taskbarCreated)))
            {
                topologyDirty=true;
                reconnect|=msg!=0x7E;
                foreach(var view in screens){view.Invalidate(false);}
                untilCheck=1;
            }
            return IntPtr.Zero;
        }

        /// <summary>在工作区内打开仅属于澄栏的材质样窗，使用当前色刷。无参数和返回值，不覆盖任务栏。</summary>
        void ShowSample()
        {
            var area=Forms.Screen.FromHandle(new WindowInteropHelper(this).Handle).WorkingArea;
            var transform=PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice;
            Point min=transform.Transform(new Point(area.Left,area.Top));
            Point max=transform.Transform(new Point(area.Right,area.Bottom));
            double x=swatch==null?Left+ActualWidth+14:swatch.Left;
            double y=swatch==null?Top+76:swatch.Top;
            if(swatch!=null)
            {
                swatch.Close();
            }
            else if(x+292>max.X)
            {
                x=Left-306;
            }
            // 色刷只控制着色。样窗失焦后仍需透出桌面，避免 DWM 临时窗口材质退回纯色。
            var view=new Window{Title=Locale.Text("Sample"),Owner=this,ShowInTaskbar=false,ShowActivated=false,
                Width=292,Height=148,Left=Math.Max(min.X,Math.Min(x,max.X-292)),Top=Math.Max(min.Y,Math.Min(y,max.Y-148)),
                WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,Background=Brushes.Transparent};
            var label=new TextBlock{Text=Locale.Text("Sample")+"  ·  "+Locale.Text(Engine.Modes[normalStyle]),Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(12,0,0,0)};
            var close=new Button{Content="×",FontSize=17,Width=30,Height=26,HorizontalAlignment=HorizontalAlignment.Right,
                Foreground=Brushes.White,Background=Brushes.Transparent,BorderThickness=new Thickness(0),ToolTip=Locale.Text("End")};
            close.Click+=delegate{view.Close();};
            var header=new Grid{Height=34,Background=new SolidColorBrush(Color.FromRgb(28,53,79)),VerticalAlignment=VerticalAlignment.Top};
            HelpTips.Set(close,"DismissHint");
            close.FocusVisualStyle=(Style)((Grid)Content).Resources["KeyboardFocus"];
            header.Children.Add(label);
            header.Children.Add(close);
            header.MouseLeftButtonDown+=delegate{view.DragMove();};
            view.Content=new Border{BorderBrush=Brushes.White,BorderThickness=new Thickness(1),Background=material,Child=header};
            if(normalStyle==1)
            {
                view.SourceInitialized+=delegate
                {
                    // 只给澄栏新建的试色窗设置近乎无色的磨砂底，窗口销毁时随之释放。
                    var acrylic=new Accent{Mode=4,Flags=2,Color=Engine.AutoAcrylic?0x01000000u:0x014D3521u};
                    object enabled=Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","EnableTransparency",1);
                    if(SystemParameters.HighContrast || object.Equals(enabled,0) ||
                        !new Probe().Access(new WindowInteropHelper(view).Handle,ref acrylic,true))
                    {
                        label.Text=Locale.Text("Blur");
                    }
                };
            }
            view.Closed+=delegate{swatch=null;sample.SetResourceReference(ContentControl.ContentProperty,"CBSample");};
            view.Show();
            swatch=view;
            sample.Content=Locale.Text("End");
        }

        /// <summary>即时重绘面板并将连续的偏好写入合并。无参数和返回值。</summary>
        void DelaySave()
        {
            Highlight();
            ScheduleSave();
        }

        void ScheduleSave()
        {
            saveTimer.Stop();
            saveTimer.Start();
        }

        /// <summary>停止计时并持久化当前选项。无参数和返回值。</summary>
        void SaveChanges()
        {
            saveTimer.Stop();
            // 定时写入遇到文件占用时保留未保存标记，正常退出前再试一次。
            bool retry=saveFailed;
            saveFailed=true;
            try { Engine.Save(normalStyle,Engine.RestartOnCrash); }
            catch(Exception error){RenderTrace.Settings("SaveFail",error.HResult);throw;}
            saveFailed=false;
            if(retry)RenderTrace.Settings("Saved",0);
        }

        void Try(Action f) {
            try{f();}catch(Exception ex){untilCheck=20;TaskbarGuard.Log("operation",ex);Set(Locale.Text("Error"),Locale.Text("Error"),false);Reveal();}
        }
        void Set(string text,string more,bool ok) {
            diagnosticRoute=editing.route;
            if(status.Text==text && detail.Text==more && dot.Fill==(ok?Brushes.MediumSeaGreen:Brushes.DarkOrange))
            {
                return;
            }
            status.Text=text;
            dot.Fill=ok?Brushes.MediumSeaGreen:Brushes.DarkOrange;
            detail.Text=more;
            HelpTips.Show(detail,more);
            HelpTips.Show(badge,more);
            tray.Text="ClearBar · "+text;
            // 只记录本次启动首次完成检查，区分进程启动和真正接管任务栏。
            if(ok && !Suspended && !readyLogged)
            {
                readyLogged=true;
                bool partial=screens.Exists(view=>view.Suspended || view.Fallback || view.route==Diagnostics.GaussianFallback ||
                    view.AppearanceWarning!="");
                Diagnostics.Milestone(partial?RunState.ReadyFallback:RunState.Ready);
                TaskbarGuard.Log("ready route="+diagnosticRoute+" tray="+tray.Visible+" guard="+guard.Alive+
                    " elapsedMs="+launch.ElapsedMilliseconds+(atLogin?LoginShellAge():""));
            }
        }

        // A timestamp for comparison with startup logs. Shell process creation is only
        // an approximation of the moment the desktop became visible.
        static string LoginShellAge()
        {
            try
            {
                var probe=new Probe();
                var bars=probe.Read();
                if(bars.Count!=0)
                {
                    using(var shell=Process.GetProcessById((int)probe.Owner(bars[0])))
                        return " shellAgeMs="+(long)(DateTime.UtcNow-shell.StartTime.ToUniversalTime()).TotalMilliseconds;
                }
            }
            catch(Exception) { /* Timing is optional, even when the desktop is replaced. */ }
            return "";
        }
        /// <summary>响应 sender 的手动重试事件 e。重试当前选择下的原生连接与媒体。</summary>
        void Reapply(object sender,EventArgs e)
        {
            Diagnostics.Mark(DesktopEvent.Reapply);
            Try(delegate
            {
                foreach(var view in screens)
                {
                    if(view.profile==Engine.Editing){view.Invalidate(true);}
                }
                ApplyDisplays();
            });
        }

        /// <summary>切换外观索引 i，更新面板并尝试设置当前系统窗口。无返回值。</summary>
        void Choose(int i)
        {
            Diagnostics.Mark(DesktopEvent.ModeChange);
            if(startEditor!=null) startEditor.Close();
            if(mediaChooser!=null) mediaChooser.Close();
            if(palette!=null && palette.Visibility==Visibility.Visible){OpenPalette(false);}
            // 首页与托盘只改常规样式，最大化的临时选择由控制台单独管理。
            if((Engine.IsMedia(i) || Engine.Optical(i)) && swatch!=null){swatch.Close();}
            if(i==Engine.Split)
            {
                if(swatch!=null)
                {
                    swatch.Close();
                }
                Set(Locale.Text("Loading"),Locale.Text("Loading"),false);
            }
            int previous=normalStyle;
            bool recreate=swatch!=null && previous!=i;
            Engine.Editing.Normal=i;
            windowSettings.SelectMode(normalStyle);
            Engine.PictureSelected=i==Engine.Picture;
            ReadWindows();
            syncMedia=true;
            var panel=(Grid)Content;
            ((Slider)panel.FindName("PositionSlider")).Value=Engine.CurrentPosition;
            ((Slider)panel.FindName("SizeSlider")).Value=Engine.CurrentScale;
            syncMedia=false;
            // 与滑块共用合并保存。界面立即更新，正常退出时仍会同步写完最后一次选择。
            DelaySave();
            if(IsVisible && page==0)
            {
                // 按八种样式在两行四列中的相对位置切入新设置，不移动选项本身。
                int column=i%4-previous%4;
                var card=(FrameworkElement)panel.FindName("StyleCard");
                EnterPage(card,Math.Sign(column)*12,column==0?Math.Sign(i-previous)*9:0);
            }
            if(recreate)
            {
                ShowSample();
            }
            if(IsVisible && page==0)
            {
                // 先交付选中状态和首帧，再处理已标记屏幕。期间切换编辑目标不改变本次实际作用范围。
                InvalidateEditing();
                Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{Try(ApplyDisplays);}));
            }
            else{Check();}
        }

        /// <summary>按当前样式更新选中项和两种独立透明度，仅重绘面板。无参数和返回值。</summary>
        void Highlight()
        {
            for(int i=0;i<styles.Length;i++)
            {
                styles[i].IsChecked=i==normalStyle;
            }
            int basis=Engine.Material(normalStyle);
            barOptions.Visibility=basis==1 || normalStyle==2?Visibility.Visible:Visibility.Collapsed;
            var panel=(Grid)Content;
            bool motion=Engine.IsMedia(normalStyle);
            syncingBase=true;
            ((ComboBox)panel.FindName("MediaBase")).SelectedIndex=motion?basis:0;
            syncingBase=false;
            bool manual=basis==1 && !Engine.AutoAcrylic;
            ((FrameworkElement)panel.FindName("UntintedRow")).Visibility=basis==1?Visibility.Visible:Visibility.Collapsed;
            ((FrameworkElement)panel.FindName("TintRow")).Visibility=manual || normalStyle==2?Visibility.Visible:Visibility.Collapsed;
            ((FrameworkElement)panel.FindName("BarLine")).Visibility=manual?Visibility.Visible:Visibility.Collapsed;
            ((FrameworkElement)panel.FindName("BarSlider")).Visibility=manual?Visibility.Visible:Visibility.Collapsed;
            ((TextBlock)panel.FindName("ColorLabel")).Text=Locale.Text(normalStyle==2?"DarkColor":"Color");
            ((StackPanel)panel.FindName("MediaOptions")).Visibility=motion?Visibility.Visible:Visibility.Collapsed;
            if(motion){ShowMediaSettings();}
            else{ShowPreview();}
            sample.Visibility=normalStyle==Engine.Split || motion || Engine.Optical(normalStyle)?Visibility.Collapsed:Visibility.Visible;
            bool split=normalStyle==Engine.Split;
            ((Grid)panel.FindName("SplitOptions")).Visibility=split?Visibility.Visible:Visibility.Collapsed;
            foreach(Border piece in island.Children)
            {
                if(Engine.Optical(basis)) piece.Background=Brushes.Transparent;
                else if(Engine.SplitGlass)
                {
                    uint value=Engine.ColorValue(1);
                    piece.Background=new SolidColorBrush(Color.FromArgb((byte)(value>>24),(byte)value,(byte)(value>>8),(byte)(value>>16)));
                    piece.Opacity=1;
                }
                else
                {
                    piece.SetResourceReference(Border.BackgroundProperty,SystemColors.ControlBrushKey);
                    piece.Opacity=.28;
                }
            }
            island.Visibility=split?Visibility.Visible:Visibility.Collapsed;
            ShowAppliedStart();
            barValue.Text=Engine.BarTransparency+"%";
            uint selected=normalStyle==2?Engine.DarkTint:Engine.Tint;
            ((Border)panel.FindName("TintChip")).Background=new SolidColorBrush(Rgb(selected));
            ((TextBlock)panel.FindName("TintHex")).Text="#"+selected.ToString("X6");
            ShowUntintedPreview(panel,Engine.AutoAcrylic && (normalStyle==1 || (normalStyle==Engine.Split && Engine.Editing.SplitMaterial==1)));
            GlassPreview.Show(panel,basis,split);
            uint color=Engine.ColorValue(normalStyle);
            material.Color=Color.FromArgb((byte)(color>>24),(byte)color,(byte)(color>>8),(byte)(color>>16));
        }

        // 主页只展示该屏已经确认的按钮。未应用的图标和布局只存在于草稿预览中。
        void ShowAppliedStart()
        {
            bool split=normalStyle==Engine.Split;
            bool acknowledged=editing!=null && editing.native.AppliedStart==Engine.Editing.Start &&
                NativeTransport.Included && Engine.NativePreferred && !SystemParameters.HighContrast;
            // 2026/12/29 10:03:07  Xy9peng  原生端只确认图标时保留系统布局的预览。
            StartEditor.Preview(Engine.Editing.Start,previewApps,island,split,acknowledged,acknowledged && editing.native.StartMoved);
            Canvas.SetLeft(previewTray,split?239:Canvas.GetLeft(previewApps));
        }

        void OnFirstPaint(object sender,EventArgs e)
        {
            ContentRendered-=OnFirstPaint;
            composition.Painted();
            Diagnostics.Mark(DesktopEvent.FirstPaint);
        }

        void Reveal(){Show();WindowState=WindowState.Normal;Activate();}
        // 后台退出不能隐式丢弃草稿、确认对话框或中断安装和自启设置。
        bool ExitBlocked()
        {
            if(quitting || downloading || sending || addingFile ||
                feedbackFiles.Count!=0 || ComponentDispatcher.IsThreadModal || (mediaChooser!=null && mediaChooser.IsOpen) || (startEditor!=null && startEditor.IsOpen)) return true;
#if !MSIX
            if(changingLogin || removal!=null || pending!=null) return true;
#endif
            var panel=(Grid)Content;
            foreach(string field in new[]{"Subject","Details","Contact"})
                if(((TextBox)panel.FindName(field)).Text.Length!=0) return true;
            return false;
        }

        void Quit()
        {
            if(quitting) return;
#if !MSIX
            // 等下载工作释放文件锁、删除临时包后再结束进程，避免把半包留在磁盘上。
            if(downloading)
            {
                quitAfterDownload=true;
                cancelDownload.Cancel();
                return;
            }
            if(changingLogin){quitAfterLogin=true;return;}
#endif
            quitting=true;
            Close();
        }

        /// <summary>参数 e 指示是否取消关闭。普通关闭收起面板，退出时清理本进程的资源，无返回值。</summary>
        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if(!quitting)
            {
                e.Cancel=true;
                Hide();
                return;
            }
            // WPF 在等待保护进程时仍会分派关闭消息。只允许外层退出流程还原任务栏和释放托盘。
            if(exitStarted)
            {
                e.Cancel=true;
                return;
            }
            exitStarted=true;
            if(sessionEvents)TrackSession(Controller,false);
            ReleasePanelGlass();
            if(startEditor!=null) startEditor.Close();
            if(mediaChooser!=null) mediaChooser.Close();
            windows.Dispose();
            StopScenes();
#if !MSIX
            if(cancelDownload!=null){cancelDownload.Cancel();}
#endif
            if(cancelFeedback!=null){cancelFeedback.Cancel();}
            releaseGeneration++;
            noticeGeneration++;
            guard.BeginExit();
            RenderTrace.Life(ending?"End":commandExit?"Command":"Exit");
            TaskbarGuard.Log(ending?"session ending":commandExit?"command exit":"user exit");
            timer.Stop();
            desktopWait.Stop();
            pointerTimer.Stop();
            applyTimer.Stop();
            if(saveTimer.IsEnabled || saveFailed)
            {
                try { SaveChanges(); }
                catch(Exception) { saveFailed=true; }
            }
            while(true)
            {
                if(ReleaseDisplays())
                {
                    guard.CloseMonitor();
                    RenderTrace.Life("Restored");
                    restoredForUpdate=!ending;
                    break;
                }
                RenderTrace.Life("Unrestored");
                if(ending || commandExit)
                {
                    // 命令行不弹模态窗口。未完成的恢复由保护进程接手，并向调用方返回失败。
                    break;
                }
                if(MessageBox.Show(this,Locale.Text("Confirm"),"ClearBar",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)
                {
                    break;
                }
            }
            tray.Visible=false;
            if(tray.ContextMenuStrip!=null) tray.ContextMenuStrip.Dispose();
            tray.Dispose();
            base.OnClosing(e);
        }

        /// <summary>处理启动参数 args 和单实例唤醒，运行桌面消息循环，无返回值。</summary>
        [STAThread] static void Main(string[] args)
        {
            if(args.Length>0 && args[0]=="--failure-report"){FailureReport.Run(args);return;}
            if(args.Length==1 && args[0]=="--glass-edge"){EdgeWorker.Run();return;}
            // 必须先于单实例唤醒、偏好读取和任何窗口创建。未运行时退出命令不启动应用。
            if(args.Length>0 && args[0]=="--exit")
            {
                Environment.ExitCode=args.Length==1?
                    ExitCommand.Send(ExitCommand.Name,TaskbarGuard.SignalName,12000):ExitCommand.Unavailable;
                return;
            }
#if !MSIX
            // 仅由安装向导在可见的启动选项确认后调用；便携版和日常启动不进入此分支。
            if(args.Length==1 && (args[0]=="--setup-normal" || args[0]=="--setup-quick" || args[0]=="--remove-login"))
            {
                if(!Upgrade.Installed){return;}
                try
                {
                    Engine.ReadStyle();
                    if(args[0]=="--remove-login")
                    {
                        // 只有已通过 Inno 确认的卸载阶段才允许清理数据，单独运行旧参数不能删除偏好。
                        EventWaitHandle uninstall;
                        if(EventWaitHandle.TryOpenExisting(@"Local\ClearBar.Uninstall.BD54A542",out uninstall))
                        {
                            using(uninstall)
                            {
                                if(uninstall.WaitOne(0) && !RemoveLocalData()){MessageBox.Show(Locale.Text("RemovePartial"),"ClearBar");}
                            }
                        }
                        else{new LoginStartup().Setup(false,true);}
                    }
                    else{new LoginStartup().Setup(args[0]=="--setup-quick",false);}
                }
                catch(Exception ex){TaskbarGuard.Log("setup login",ex);if(args[0]!="--remove-login")FailureReport.Launch(FailureStage.LoginSetup,ex.HResult);}
                return;
            }
#endif
            // 保护实例不创建面板、托盘或启动项，主实例退出后自动结束。
            if(args.Length>0 && args[0]=="--restore-on-exit")
            {
                int id;
                if((args.Length==2 || (args.Length==3 && args[2]=="--recover")) && int.TryParse(args[1],out id) && id>0)
                {
                    TaskbarGuard.Watch(id,args.Length==3);
                }
                return;
            }
            bool restarting=args.Length==1 && args[0]=="--recover";
            bool atLogin=args.Length>0 && args[0]=="--login";
            bool safe=args.Length==1 && args[0]=="--safe-panel";
            var clock=Stopwatch.StartNew();
            Forms.Application.EnableVisualStyles();
            bool first;
            using(var safeSignal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\ClearBar.SafePanel.1"))
            using(var show=new EventWaitHandle(false,EventResetMode.AutoReset,TaskbarGuard.SignalName,out first))
            {
                if(!first)
                {
                    if(!restarting && !atLogin)
                    {
                        if(safe)safeSignal.Set();
                        show.Set();
                    }
                    return;
                }
                App app=null;
                var monitor=new TaskbarGuard{Restarted=restarting};
                bool started=false;
                AppDomain.CurrentDomain.UnhandledException+=delegate(object sender,UnhandledExceptionEventArgs e)
                {
                    TaskbarGuard.Log("unhandled",e.ExceptionObject as Exception);
                };
                try
                {
                    int initialStyle=Engine.ReadStyle();
                    Diagnostics.Maintain();
                    Diagnostics.Milestone(restarting?RunState.Recover:RunState.Run);
                    RenderTrace.Host(false);
                    RenderTrace.Settings(Engine.ReadFormat,0);
                    TaskbarGuard.Log(restarting?"recovered startup":atLogin?"startup login":"startup");
                    Diagnostics.Record(initialStyle,0,0);
                    if(!TaskbarGuard.Recover(0))
                    {
                        RenderTrace.Life("StartupFailed");
                        MessageBox.Show(Locale.Text("NoBar"),"ClearBar");
                        return;
                    }
                    RenderTrace.Life("StartupRestore");
                    // 在载入主界面前复用还原监护，覆盖 XAML、字体及首次渲染故障。
                    try{monitor.EnsureMonitor();}
                    catch(Exception error){TaskbarGuard.Log("early monitor",error);}
                    // 2026/12/29 11:09:42  Xy9peng  WPF 窗口统一用轻量绘制，切换媒体不再另开一套界面设备。视频仍由系统播放器解码。
                    // 2026/12/29 17:20:05  Xy9peng  在创建窗口前读入面板渲染偏好，不改变视频解码和任务栏的路径。
                    PanelTheme.SetAcceleration(Engine.HardwareAcceleration);
                    var application=new Application();
                    if(safe)RenderOptions.ProcessRenderMode=RenderMode.SoftwareOnly;
                    app=new App(show,initialStyle,atLogin,clock,monitor,safe);
                    app.safeRequest=safeSignal;
                    application.DispatcherUnhandledException+=delegate(object sender,DispatcherUnhandledExceptionEventArgs e)
                    {
                        if(!started || app.quitting || app.exitStarted || !PanelComposition.IsFrameLoss(e.Exception))return;
                        app.LoseFrame(DesktopEvent.FrameLost);
                        e.Handled=true;
                    };
                    try { app.exitCommand=new ExitCommand(ExitCommand.Name); }
                    catch(UnauthorizedAccessException ex){TaskbarGuard.Log("exit event",ex);}
                    catch(WaitHandleCannotBeOpenedException ex){TaskbarGuard.Log("exit event",ex);}
                    application.MainWindow=app;
#if !MSIX
                    if(args.Length==1 && args[0]=="--update-failed")
                    {
                        app.Dispatcher.BeginInvoke(new Action(delegate{app.ShowWarning(true);}));
                        FailureReport.Launch(FailureStage.Update,0);
                    }
#endif
                    application.SessionEnding+=delegate{app.ending=true;app.quitting=true;};
                    if(restarting || atLogin)
                    {
                        new WindowInteropHelper(app).EnsureHandle();
                    }
                    else
                    {
                        app.Show();
                    }
                    // 2026/12/29 12:17:18  Xy9peng  无关闭通知时，记录 CLR 是否仍执行了托管退出。强制终止可能跳过此事件。
                    AppDomain.CurrentDomain.ProcessExit+=delegate
                    {
                        Diagnostics.Flush();
                        if(!app.exitStarted)
                        {
                            TaskbarGuard.Log("managed exit without close request="+app.quitting+" sessionEnding="+app.ending);
                        }
                    };
                    started=true;
                    application.Run();
                    if(!app.quitting)
                    {
                        TaskbarGuard.Log("unexpected message loop exit");
                        Environment.ExitCode=TaskbarGuard.CrashExit;
                    }
                    app.icon.Dispose();
                    Diagnostics.Flush();
                    if(app.commandExit)
                    {
                        show.Dispose();
                        app.exitCommand.Finish(app.restoredForUpdate && !app.saveFailed);
                        return;
                    }
#if !MSIX
                    if(app.removal!=null && !app.ending)
                    {
                        if(app.restoredForUpdate)
                        {
                            show.Dispose();
                            FinishRemoval(app.removal);
                        }
                        else{MessageBox.Show(Locale.Text("RemoveFailed"),"ClearBar");}
                        return;
                    }
                    if(app.pending!=null)
                    {
                        using(app.pending)
                        {
                            if(app.restoredForUpdate && !app.saveFailed)
                            {
                                // 程序已关闭、托盘已恢复。释放单实例信号，让安装器和新版本正常启动。
                                show.Dispose();
                                RenderTrace.Life("HandOff");
                                Diagnostics.Flush();
                                if(!app.pending.Apply()){RenderTrace.Life("Refused");OfferManualDownload();}
                            }
                            else if(!app.ending){RenderTrace.Life("Aborted");OfferManualDownload();}
                        }
                    }
#endif
                }
                catch(Exception error)
                {
                    // 已接管任务栏时不能用模态错误框阻塞监护进程。退出后由它读取退出码并先还原。
                    TaskbarGuard.Log("main failure",error);
                    Environment.ExitCode=TaskbarGuard.CrashExit;
                    if(app!=null)
                    {
                        // 主循环已经结束，尽量撤销旧实例图标。任务栏样式仍由保护进程独立恢复。
                        try { app.tray.Dispose(); }
                        catch(Exception cleanupError) { TaskbarGuard.Log("tray cleanup",cleanupError); }
                    }
                    if(app==null || !app.ending)
                    {
                        if(monitor.Alive)monitor.NotifyFault(started,error.HResult);
                        else if(!restarting)FailureReport.Launch(started?FailureStage.Runtime:FailureStage.Startup,error.HResult);
                    }
                }
                finally
                {
                    if(app!=null && app.exitCommand!=null) app.exitCommand.Dispose();
                }
            }
        }
    }
}
