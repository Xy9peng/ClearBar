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
[assembly: AssemblyVersion("1.0.8.0")]
[assembly: AssemblyInformationalVersion("1.0.20261224.08")]
[assembly: AssemblyCompany("Xy9peng")]

namespace ClearBar {
    internal sealed partial class App : Window {
        readonly Forms.NotifyIcon tray=new Forms.NotifyIcon();
        readonly System.Drawing.Icon icon=System.Drawing.Icon.ExtractAssociatedIcon(Forms.Application.ExecutablePath);
        readonly DispatcherTimer timer=new DispatcherTimer();
        readonly DispatcherTimer pointerTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(16)};
        readonly DispatcherTimer saveTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(150)};
        readonly RadioButton[] styles=new RadioButton[Engine.Modes.Length];
        readonly TextBlock status,detail,panelValue,barValue;
        readonly Border tint,badge;
        readonly System.Windows.Shapes.Ellipse dot;
        readonly System.Windows.Shapes.Rectangle strip;
        readonly Canvas island,previewApps,previewTray;
        readonly StackPanel barOptions;
        readonly Stopwatch launch;
        readonly bool atLogin;
        readonly DispatcherTimer desktopWait=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(200)};
        bool waitingForDesktop;
        readonly EventWaitHandle signal;
        readonly Recovery recovery=new Recovery(new Probe());
        readonly Segments segments=new Segments();
        readonly GapMaterial gaps=new GapMaterial();
        readonly TaskbarGuard guard=new TaskbarGuard();
        readonly TaskbarLayer whole;
        readonly NativeTaskbar native=new NativeTaskbar(new NativeTransport());
        readonly TextBlock renderer;
        bool usingFallback;
        IntPtr Controller { get { return new WindowInteropHelper(this).Handle; } }
        bool scanning,preparing,readyLogged;
        bool refreshLayout=true;
        int generation;
        readonly DispatcherTimer applyTimer=new DispatcherTimer();
        readonly Button sample;
        Window swatch;
        readonly SolidColorBrush material=new SolidColorBrush();
        bool allXaml,ending;
        readonly uint taskbarCreated=RegisterWindowMessage("TaskbarCreated");
        int style, untilCheck;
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
        public App(EventWaitHandle show,int initialStyle,bool atLogin,Stopwatch clock)
        {
            signal=show;
            launch=clock;
            this.atLogin=atLogin;
            waitingForDesktop=atLogin;
            whole=new TaskbarLayer(guard,OnFrameLost);
            Title="澄栏  ClearBar";
            Icon=Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
            WindowStartupLocation=WindowStartupLocation.CenterScreen;
            ResizeMode=ResizeMode.CanMinimize;
            WindowStyle=WindowStyle.None;
            SizeToContent=SizeToContent.WidthAndHeight;
            Background=Brushes.Transparent;
            WindowChrome.SetWindowChrome(this,new WindowChrome{GlassFrameThickness=new Thickness(-1),CaptionHeight=0,
                ResizeBorderThickness=new Thickness(0),UseAeroCaptionButtons=false});

            // 只载入编译时嵌入的界面，不从磁盘读取外部 XAML。
            Grid panel;
            using(var stream=typeof(App).Assembly.GetManifestResourceStream("Panel.xaml"))
                panel=(Grid)XamlReader.Load(stream);
            Content=panel;
            panel.MaxHeight=820;
            double scale=Math.Min(1,(SystemParameters.WorkArea.Height-30)/820);
            if(scale<1) panel.LayoutTransform=new ScaleTransform(scale,scale);
            ((Grid)panel.FindName("Header")).MouseLeftButtonDown+=delegate(object s,System.Windows.Input.MouseButtonEventArgs e)
            {
                if(e.LeftButton==System.Windows.Input.MouseButtonState.Pressed) DragMove();
            };
            tint=(Border)panel.FindName("Tint");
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
                ShowPreview();
                if(!IsVisible && swatch!=null)
                {
                    swatch.Close();
                }
            };
            status=(TextBlock)panel.FindName("Status");
            detail=(TextBlock)panel.FindName("Detail");
            renderer=(TextBlock)panel.FindName("Renderer");
            panelValue=(TextBlock)panel.FindName("PanelValue");
            barValue=(TextBlock)panel.FindName("BarValue");
            style=initialStyle;
            for(int i=0;i<styles.Length;i++)
            {
                int index=i;
                styles[i]=(RadioButton)panel.FindName("Style"+i);
                // 键盘、鼠标、辅助功能均经过 Checked，程序同步选择时跳过重复发令。
                styles[i].Checked+=delegate
                {
                    if(style!=index)
                    {
                        Try(delegate{Choose(index);});
                    }
                };
            }

            // 拖动时即时预览，暂停 150 ms 后合并落盘，避免每个像素都触发配置重载。
            barOptions=(StackPanel)panel.FindName("BarOptions");
            Slider panelSlider=(Slider)panel.FindName("PanelSlider");
            Slider barSlider=(Slider)panel.FindName("BarSlider");
            panelSlider.Value=Engine.PanelTransparency;
            barSlider.Value=Engine.BarTransparency;
            panelSlider.ValueChanged+=delegate
            {
                Engine.PanelTransparency=(int)panelSlider.Value;
                DelaySave();
            };
            barSlider.ValueChanged+=delegate
            {
                if(Engine.Material(style)!=1)
                {
                    return;
                }
                Engine.BarTransparency=(int)barSlider.Value;
                gaps.SetColor(Engine.ColorValue(1));
                // 先更新视觉反馈和窗口颜色，延时只影响偏好保存。
                DelaySave();
                if((!allXaml || native.Active) && !applyTimer.IsEnabled)
                {
                    // 连续拖动只处理当前帧的最终值。已知全是独立背景时省去重复跨窗口查询。
                    applyTimer.Interval=TimeSpan.FromMilliseconds(16);
                    applyTimer.Start();
                }
            };
            applyTimer.Tick+=delegate{Try(Check);};
            saveTimer.Tick+=delegate{Try(SaveChanges);};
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
                generation++;
                native.Retry();
                usingFallback=false;
                Try(Check);
            };
            var restart=(CheckBox)panel.FindName("RestartOnCrash");
            restart.IsChecked=Engine.RestartOnCrash;
            restart.Click+=delegate
            {
                // 开关立即落盘，保护进程可在本次运行中读取。保存失败时开关回到原值。
                Try(delegate{Engine.Save(style,restart.IsChecked==true);});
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
            SetupPages(panel);
            ((Button)panel.FindName("Hide")).Click+=delegate{Hide();};
            ((Button)panel.FindName("ClosePanel")).Click+=delegate{Hide();};
            SourceInitialized+=delegate
            {
                // DWMWA_SYSTEMBACKDROP_TYPE=38，3 为桌面亚克力。不可用时保留浅色可读背景。
                var hwnd=new WindowInteropHelper(this).Handle;
                HwndSource.FromHwnd(hwnd).AddHook(OnDesktopMessage);
                // 无边框窗口也需提供 WM_SETICON 大小图标，供任务栏及窗口切换器读取。
                SendMessage(hwnd,0x80,IntPtr.Zero,icon.Handle);
                SendMessage(hwnd,0x80,new IntPtr(1),icon.Handle);
                int acrylic=3,rounded=2;
                glass=DwmSetWindowAttribute(hwnd,38,ref acrylic,4)==0;
                DwmSetWindowAttribute(hwnd,33,ref rounded,4);
                Highlight();
            };
            var menu=new Forms.ContextMenuStrip();
            menu.Items.Add(Locale.Text("Open"),null,delegate{Reveal();});
            menu.Items.Add(new Forms.ToolStripSeparator());
            for(int j=0;j<Engine.Modes.Length;j++) {
                int ix=j;
                menu.Items.Add(Locale.Text(Engine.Modes[j]),null,delegate{Try(delegate{Choose(ix);});});
            }
            menu.Items.Add(Locale.Text("Apply"),null,Reapply);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add(Locale.Text("Quit"),null,delegate{Quit();});
            tray.Icon=icon;tray.Text="澄栏 ClearBar";tray.ContextMenuStrip=menu;
            tray.MouseClick+=delegate(object o,Forms.MouseEventArgs e){if(e.Button==Forms.MouseButtons.Left)Reveal();};
            SetupControls(panel);
            gaps.MediaChanged+=delegate
            {
                ShowMediaSettings();
                untilCheck=1;
            };
            tray.Visible=true;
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
                    refreshLayout=true;
                    untilCheck=1;
                    TaskbarGuard.Log("pointer update",error);
                }
            };
            timer.Interval=TimeSpan.FromSeconds(1);
            timer.Tick+=delegate{
                if(signal.WaitOne(0))Reveal();
                CheckSeason();
                if(!checking && !downloading && schedule.Due(launch.ElapsedMilliseconds,Engine.Notifications,Engine.Notices)!=0)
                {
                    CheckNews(false);
                }
                if(!desktopWait.IsEnabled && --untilCheck<=0)
                {
                    Try(Check);
                }
            };
            desktopWait.Tick+=delegate{desktopWait.Stop();Try(Check);};
            // 首次异步扫描在 WPF 消息循环开始后发起，保证续体在界面线程执行。
            Dispatcher.BeginInvoke(new Action(delegate{Try(Check);}));
            timer.Start();
        }

#if !MSIX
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
                login.SetResourceReference(ToolTipProperty,"CBLogin");
                quickLogin.SetResourceReference(ToolTipProperty,current.Available?"CBQuickHint":"CBLoginError");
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
                login.SetResourceReference(ToolTipProperty,"CBLoginError");
                quickLogin.SetResourceReference(ToolTipProperty,"CBLoginError");
                ShowLoginError("LoginUnknown",ex);
            }
            finally { loginBusy=false; }
        }
#endif

        Button news;
        Updates latest;
        readonly NewsSchedule schedule=new NewsSchedule();
        string noticeETag;
        int newsGeneration;
        bool checking;

        /// <summary>连接 panel 上的通知开关和检查按钮，托盘通知仅在用户点击时显示详情。无返回值。</summary>
        void SetupNews(Grid panel)
        {
            news=(Button)panel.FindName("News");
            ((Button)panel.FindName("Official")).Click+=delegate{OpenReleases();};
            ((Button)panel.FindName("OpenManual")).Click+=delegate{ShowWarning(false);OpenReleases();};
            ((Button)panel.FindName("DismissUpgrade")).Click+=delegate{ShowWarning(false);};
            ((Button)panel.FindName("Install")).Click+=delegate{BeginUpgrade(!Upgrade.Installed);};
            ((Button)panel.FindName("Convert")).Click+=delegate{BeginUpgrade(false);};
            var frequency=(ComboBox)panel.FindName("Frequency");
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
                    newsGeneration++;
                    latest=null;
                    noticeETag=null;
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
                    newsGeneration++;
                    schedule.ReleaseAt=launch.ElapsedMilliseconds+2000;
                    latest=null;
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
            news.Click+=delegate
            {
                if(latest!=null && (latest.NewVersion || latest.Id.Length>0))
                {
                    ShowNews();
                    latest=null;
                    RefreshNews();
                    return;
                }
                CheckNews(true);
            };
            tray.BalloonTipClicked+=delegate
            {
                if(!quitting && !downloading && (Engine.Notifications || Engine.Notices) && latest!=null)
                {
                    Reveal();
                    ShowNews();
                    latest=null;
                    RefreshNews();
                }
            };
        }

        /// <summary>根据当前语言与检查结果刷新入口，托盘通知被系统隐藏时仍可打开。无参数及返回值。</summary>
        void RefreshNews()
        {
            if(news==null){return;}
            news.IsEnabled=!checking;
            string key=checking?"Checking":latest!=null && latest.NewVersion?"Update":
                latest!=null && latest.Id.Length>0?"Notice":"Check";
            news.Content=Locale.Text(key);
        }

        Updates displayed;
        Upgrade pending;
        bool downloading,restoredForUpdate,quitAfterDownload;
        CancellationTokenSource cancelDownload;

        /// <summary>打开固定仓库发布页，失败时显示可复制的网址。不接收远端链接或命令。</summary>
        internal static void OpenReleases()
        {
            try{Process.Start(new ProcessStartInfo(Updates.Page){UseShellExecute=true});}
            catch(Exception){MessageBox.Show(Updates.Page,"ClearBar");}
        }

        /// <summary>在主面板原有毛玻璃内展示最新结果及安装选择，不自动启动下载。</summary>
        void ShowNews(Updates current=null)
        {
            if(downloading){return;}
            displayed=current??latest;
            var panel=(Grid)Content;
            bool bulletin=displayed.Id.Length>0 && !displayed.NewVersion;
            string summary=displayed.Notice;
            bool release=displayed.NewVersion;
            ((Border)panel.FindName("ReleaseBody")).Visibility=release?Visibility.Visible:Visibility.Collapsed;
            ((TextBlock)panel.FindName("ReleaseNotes")).Text=string.IsNullOrWhiteSpace(displayed.Notes)?
                Locale.Text("NoNotes"):displayed.Notes;
            ((TextBlock)panel.FindName("NoticeTitle")).Visibility=release && displayed.Id.Length>0?Visibility.Visible:Visibility.Collapsed;
            if(!displayed.ReleaseRead && !displayed.NoticeRead){summary=Locale.Text("Offline");}
            else if(displayed.FailedChannel!=null)
            {
                summary+=(summary.Length>0?"\n\n":"")+Locale.Text(displayed.FailedChannel)+" · "+Locale.Text("ChannelUnavailable");
            }
            ((TextBlock)panel.FindName("NewsHeading")).Text=bulletin?Locale.Text("Notice"):displayed.NewVersion?
                Locale.Text("Update"):displayed.ReleaseRead?Locale.Text("Current"):Locale.Text("Check");
            ((TextBlock)panel.FindName("NewsVersion")).Text="ClearBar   "+Forms.Application.ProductVersion+
                (displayed.NewVersion?"   →   "+displayed.Tag:"");
            ((TextBlock)panel.FindName("NewsSummary")).Text=summary;
            ((Border)panel.FindName("NewsBody")).Visibility=summary.Length==0?Visibility.Collapsed:Visibility.Visible;
            ((ScrollViewer)panel.FindName("NotesScroll")).ScrollToTop();
            ((ScrollViewer)panel.FindName("NoticeScroll")).ScrollToTop();
            var info=(TextBlock)panel.FindName("InstallInfo");
            var install=(Button)panel.FindName("Install");
            var convert=(Button)panel.FindName("Convert");
            var open=(Button)panel.FindName("Official");
            bool available=displayed.NewVersion && Upgrade.SupportsUpdate;
            bool portable=available && !Upgrade.Installed;
            info.Text=available?Locale.Text("InstallInfo"):"";
            info.Visibility=install.Visibility=available?Visibility.Visible:Visibility.Collapsed;
            info.Foreground=new SolidColorBrush(Color.FromRgb(53,89,119));
            install.Content=Locale.Text(portable?"KeepPortable":"Install");
            convert.Visibility=portable?Visibility.Visible:Visibility.Collapsed;
            open.Visibility=bulletin?Visibility.Collapsed:Visibility.Visible;
            ((ProgressBar)panel.FindName("InstallProgress")).Visibility=Visibility.Collapsed;
            if(page!=4){Navigate(4);}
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

        /// <summary>用户选择更新后按 portable 确定保留便携模式或执行安装。异步下载并验证成功后才退出。</summary>
        async void BeginUpgrade(bool portable)
        {
            if(downloading || quitting || displayed==null || !displayed.NewVersion){return;}
#if !MSIX
            if(changingLogin){return;}
#endif
            var panel=(Grid)Content;
            var progress=(ProgressBar)panel.FindName("InstallProgress");
            var info=(TextBlock)panel.FindName("InstallInfo");
            var update=displayed;
            var source=new CancellationTokenSource();
            cancelDownload=source;
            downloading=true;
            navigate.IsEnabled=false;
            ((Button)panel.FindName("Install")).IsEnabled=false;
            ((Button)panel.FindName("Convert")).IsEnabled=false;
            ((Button)panel.FindName("Official")).IsEnabled=false;
            progress.Visibility=Visibility.Visible;
            progress.Value=0;
            info.Text=Locale.Text("Download")+"…";
            var report=new Progress<int>(delegate(int value)
            {
                if(cancelDownload==source && !quitting)
                {
                    progress.Value=value;
                    info.Text=Locale.Text("Download")+"   "+value+"%";
                }
            });
            try
            {
                var package=await Task.Run(()=>Upgrade.Prepare(update,portable,report,source.Token));
                if(quitting || source.IsCancellationRequested){package.Dispose();}
                else{pending=package;}
            }
            catch(Exception error)
            {
                if(!quitting && !source.IsCancellationRequested)
                {
                    TaskbarGuard.Log("update verification",error);
                    info.Text=Locale.Text("UpgradeFail");
                    info.Foreground=Brushes.Firebrick;
                    ShowWarning(true);
                }
            }
            finally
            {
                cancelDownload=null;
                source.Dispose();
                downloading=false;
                progress.Visibility=Visibility.Collapsed;
                navigate.IsEnabled=true;
                ((Button)panel.FindName("Install")).IsEnabled=true;
                ((Button)panel.FindName("Convert")).IsEnabled=true;
                ((Button)panel.FindName("Official")).IsEnabled=true;
            }
            if((pending!=null || quitAfterDownload) && !quitting){Quit();}
        }

        /// <summary>后台检查最新版本和公告。manual 为真时直接显示结果，否则只提示未读内容。无返回值。</summary>
        async void CheckNews(bool manual)
        {
            if(checking || quitting || (!manual && !Engine.Notifications && !Engine.Notices)){return;}
            int generationAtStart=newsGeneration;
            int channels=manual?3:schedule.Due(launch.ElapsedMilliseconds,Engine.Notifications,Engine.Notices);
            if(channels==0){return;}
            schedule.Start(launch.ElapsedMilliseconds,channels,Engine.ReleaseMinutes);
            checking=true;
            RefreshNews();
            try
            {
                string version=Forms.Application.ProductVersion;
                var seen=System.IO.File.Exists(Engine.NoticeState)?
                    System.IO.File.ReadAllLines(Engine.NoticeState):new string[0];
                string oldTag=seen.Length>0?seen[0]:"",oldId=seen.Length>1?seen[1]:"";
                bool follow=Engine.Notifications;
                string etag=manual?null:noticeETag;
                Updates result;
                bool shown=false;
                if(channels==3)
                {
                    // 不互相等待才发请求。并发时版本只查一次，先成功的手动结果先显示。
                    var releaseTask=Task.Run(()=>Updates.Fetch(version,1,false,oldId,null));
                    var noticeTask=Task.Run(()=>Updates.Fetch(version,2,false,oldId,etag));
                    var first=await Task.WhenAny(releaseTask,noticeTask);
                    result=await first;
                    if(quitting || generationAtStart!=newsGeneration){return;}
                    if(manual && page==1 && !downloading && (result.ReleaseRead || result.Id.Length>0))
                    {
                        ShowNews(result);
                        shown=true;
                    }
                    var remaining=await (first==releaseTask?noticeTask:releaseTask);
                    result.Merge(remaining);
                }
                else
                {
                    result=await Task.Run(()=>Updates.Fetch(version,channels,follow,oldId,etag));
                }
                if(quitting || generationAtStart!=newsGeneration){return;}
                if(result.ReleaseRequested && (channels&1)==0)
                {
                    schedule.Start(launch.ElapsedMilliseconds,1,Engine.ReleaseMinutes);
                }
                if(!manual && !result.Unseen(oldTag,oldId))
                {
                    if(result.NoticeRead){noticeETag=result.NoticeETag;}
                    return;
                }
                if(!manual && result.Id==oldId){result.Id=result.Notice="";}
                // 两个通道可能先后送达。未查看的版本或公告保留到用户点开，避免被另一个通道覆盖。
                if(!manual && latest!=null)
                {
                    if(!result.ReleaseRead && latest.NewVersion)
                    {
                        result.NewVersion=true;
                        result.Tag=latest.Tag;
                        result.Assets=latest.Assets;
                        result.Notes=latest.Notes;
                    }
                    if(result.Id.Length==0 && latest.Id.Length>0)
                    {
                        result.Notice=latest.Notice;
                        result.Id=latest.Id;
                    }
                }
                latest=result;
                if(manual)
                {
                    // 先到的结果已经打开后，不因较慢通道完成而抢回页面。
                    if(!shown || (page==4 && displayed==result)){ShowNews();}
                    latest=null;
                }
                else if(result.NewVersion || result.Id.Length>0)
                {
                    string title=result.NewVersion?Locale.Text("Update")+" · "+result.Tag:Locale.Text("Notice");
                    var body=result.NewVersion?(string.IsNullOrEmpty(result.Notes)?Locale.Text("NoNotes"):result.Notes):result.Notice;
                    tray.ShowBalloonTip(8000,"ClearBar · "+title,body.Length>200?body.Substring(0,200)+"…":body,Forms.ToolTipIcon.Info);
                }
                if(result.NewVersion || result.Id.Length>0)
                {
                    Engine.WriteSettings(Engine.NoticeState,new[]{result.ReleaseRead?result.Tag:oldTag,result.Id.Length>0?result.Id:oldId});
                }
                if(result.NoticeRead){noticeETag=result.NoticeETag;}
            }
            catch(Exception error)
            {
                if(!quitting && generationAtStart==newsGeneration)
                {
                    TaskbarGuard.Log("release check",error);
                    if(manual)
                    {
                        latest=new Updates();
                        ShowNews();
                        latest=null;
                    }
                }
            }
            finally
            {
                checking=false;
                if(!quitting){RefreshNews();}
            }
        }

        /// <summary>按所选语言刷新面板、托盘和状态文字。无参数、无返回值，不重启媒体。</summary>
        void SetLanguage()
        {
            foreach(var item in Locale.Rows)
            {
                Application.Current.Resources["CB"+item.Key]=item.Value[Locale.Index+1];
            }
            var panel=(Grid)Content;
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
            tray.Text=Title;
            ShowMediaSettings();
            RefreshNews();
        }

        /// <summary>显示文件名、比例和文件不可用提示，保留完整路径在本地工具提示中。无参数和返回值。</summary>
        void ShowMediaSettings()
        {
            var panel=(Grid)Content;
            var title=(TextBlock)panel.FindName("FileName");
            ShowPreview();
            string path=Engine.CurrentPath;
            title.ToolTip=path;
            title.Text=path.Length==0?Locale.Text(style==Engine.Picture?"MissingImage":"Missing"):
                gaps.MediaFailed?Locale.Text("MediaError"):path.Substring(path.LastIndexOf('\\')+1);
            ((TextBlock)panel.FindName("PositionValue")).Text=Engine.CurrentPosition+"%";
            ((TextBlock)panel.FindName("SizeValue")).Text=Engine.CurrentScale+"%";
        }

        /// <summary>面板可见时复用任务栏的同一帧源，按预览条尺寸独立限幅。隐藏时解除引用，无参数和返回值。</summary>
        void ShowPreview()
        {
            if(Content==null){return;}
            var image=(Image)((Grid)Content).FindName("MediaPreview");
            var source=IsVisible && page==0 && Engine.IsMedia(style)?gaps.Preview:null;
            image.Source=source;
            if(source==null){return;}
            Rect area=Motion.Fit(420,39,(int)Math.Max(1,source.Width),(int)Math.Max(1,source.Height),Engine.CurrentScale,Engine.CurrentPosition);
            image.Width=area.Width;
            image.Height=area.Height;
            Canvas.SetLeft(image,area.Left);
            Canvas.SetTop(image,103+area.Top);
        }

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
                DelaySave();
                Try(Check);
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
                gaps.ArrangeMedia();
                DelaySave();
            };
            size.ValueChanged+=delegate
            {
                if(syncMedia){return;}
                if(Engine.PictureSelected){Engine.PictureScale=(int)size.Value;}
                else{Engine.Scale=(int)size.Value;}
                gaps.ArrangeMedia();
                DelaySave();
            };
            ((Button)panel.FindName("Browse")).Click+=delegate
            {
                bool picture=style==Engine.Picture;
                var dialog=new Microsoft.Win32.OpenFileDialog
                {
                    Title=Locale.Text(picture?"MissingImage":"Missing"),Filter=picture?"PNG · JPEG · BMP|*.png;*.jpg;*.jpeg;*.bmp":"GIF · MP4 · M4V · WMV|*.gif;*.mp4;*.m4v;*.wmv",CheckFileExists=true
                };
                if(dialog.ShowDialog(this)==true)
                {
                    if(!Motion.Local(dialog.FileName,picture) || (style==Engine.Picture)!=picture || !Engine.IsMedia(style))
                    {
                        MessageBox.Show(this,Locale.Text("MediaError"),"ClearBar");
                        return;
                    }
                    if(picture){Engine.PicturePath=dialog.FileName;}
                    else{Engine.MediaPath=dialog.FileName;}
                    gaps.StopMedia();
                    Try(Check);
                    DelaySave();
                }
            };
            SetupNews(panel);
        }

        /// <summary>监听本窗口 hwnd 的消息 msg，w 和 l 为系统附加信息。合并桌面变更后重检，保持 handled 不变并返回零。</summary>
        IntPtr OnDesktopMessage(IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool handled)
        {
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
            // WM_DISPLAYCHANGE、WM_POWERBROADCAST 恢复事件和桌面重建后，等待任务栏窗口就绪。
            if(!quitting && (msg==0x7E || (msg==0x218 && w.ToInt64()==18) || (taskbarCreated!=0 && msg==taskbarCreated)))
            {
                generation++;
                pointerTimer.Stop();
                native.Restore(hwnd);
                native.Retry();
                usingFallback=false;
                gaps.Dispose();
                whole.Stop();
                refreshLayout=true;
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
            var label=new TextBlock{Text=Locale.Text("Sample")+"  ·  "+Locale.Text(Engine.Modes[style]),Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(12,0,0,0)};
            var close=new Button{Content="×",FontSize=17,Width=30,Height=26,HorizontalAlignment=HorizontalAlignment.Right,
                Foreground=Brushes.White,Background=Brushes.Transparent,BorderThickness=new Thickness(0),ToolTip=Locale.Text("End")};
            close.Click+=delegate{view.Close();};
            var header=new Grid{Height=34,Background=new SolidColorBrush(Color.FromRgb(28,53,79)),VerticalAlignment=VerticalAlignment.Top};
            header.Children.Add(label);
            header.Children.Add(close);
            header.MouseLeftButtonDown+=delegate{view.DragMove();};
            view.Content=new Border{BorderBrush=Brushes.White,BorderThickness=new Thickness(1),Background=material,Child=header};
            if(style==1)
            {
                view.SourceInitialized+=delegate
                {
                    // 只给澄栏新建的试色窗设置近乎无色的磨砂底，窗口销毁时随之释放。
                    var acrylic=new Accent{Mode=4,Flags=2,Color=0x014D3521};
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
            saveTimer.Stop();
            saveTimer.Start();
        }

        /// <summary>停止计时并持久化当前选项。无参数和返回值。</summary>
        void SaveChanges()
        {
            saveTimer.Stop();
            Engine.Save(style,Engine.RestartOnCrash);
        }

        void Try(Action f) {
            try{f();}catch(Exception ex){untilCheck=20;TaskbarGuard.Log("operation",ex);Set(Locale.Text("Error"),Locale.Text("Error"),false);Reveal();}
        }
        void Set(string text,string more,bool ok) {
            int route=!ok?(text==Locale.Text("Wait")?4:5):style==Engine.Split?3:native.Active?1:allXaml?2:6;
            diagnosticRoute=route;
            Diagnostics.Record(style,route,native.LastError);
            if(status.Text==text && detail.Text==more && dot.Fill==(ok?Brushes.MediumSeaGreen:Brushes.DarkOrange))
            {
                return;
            }
            status.Text=text;
            dot.Fill=ok?Brushes.MediumSeaGreen:Brushes.DarkOrange;
            detail.Text=more;
            detail.ToolTip=more;
            badge.ToolTip=more;
            tray.Text="ClearBar · "+text;
            // 只记录本次启动首次完成检查，区分进程启动和真正接管任务栏。
            if(ok && !readyLogged)
            {
                readyLogged=true;
                TaskbarGuard.Log("ready "+text+" "+more+" tray="+tray.Visible+" guard="+guard.Alive+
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
        /// <summary>前景帧中断时撤销材质，并通知用户系统外观已接管。无参数和返回值。</summary>
        void OnFrameLost()
        {
            gaps.Dispose();
            untilCheck=5;
            Set(Locale.Text("Retry"),Locale.Text("Restore"),false);
        }

        /// <summary>后台读取按钮位置，回到界面线程复核模式后更新分段，丢弃切换前的结果。无参数和返回值。</summary>
        async void CheckSegments()
        {
            if(scanning)
            {
                return;
            }
            scanning=true;
            int version=generation;
            try
            {
                bool refresh=refreshLayout;
                refreshLayout=false;
                // 先移除自有材质，让 Windows 在读取布局期间按真实背景刷新自身的磨砂采样。
                // 延后到裁剪时才隐藏会使静止桌面缓存上一种模式的颜色。
                gaps.Hide();
                var layouts=await Task.Run(()=>segments.Scan(refresh));
                if(quitting || generation!=version)
                {
                    return;
                }
                int failed;
                int count=segments.Update(layouts,out failed);
                if(!whole.Stop(true))
                {
                    failed++;
                }
                pointerTimer.IsEnabled=count>0 && failed==0;
                if(failed!=0)
                {
                    Set(Locale.Text("Retry"),Locale.Text("Restore"),false);
                }
                else if(count==0)
                {
                    Set(Locale.Text("Wait"),Locale.Text("NoSpace"),false);
                }
                else
                {
                    bool all=count==layouts.Count;
                    Set(all?Locale.Text("Split"):Locale.Text("Partial"),count+" / "+layouts.Count+" "+Locale.Text("SplitInfo"),all);
                }
            }
            catch(Exception ex)
            {
                Trace.WriteLine(ex.Message);
                if(!quitting && generation==version)
                {
                    pointerTimer.Stop();
                    gaps.Dispose();
                    whole.Stop();
                    int failed;
                    segments.Update(null,out failed);
                    Set(Locale.Text("Retry"),Locale.Text("Restore"),false);
                }
            }
            finally
            {
                scanning=false;
                if(!quitting && version!=generation)
                {
                    Try(Check);
                }
            }
        }

        bool splitPrepared;

        /// <summary>后台读取分段边界后再交给当前渲染器。无参数和返回值，切换期间丢弃过期结果。</summary>
        async void CheckGlassSplit()
        {
            if(scanning){return;}
            scanning=true;
            int version=generation;
            try
            {
                bool refresh=refreshLayout;
                refreshLayout=false;
                var layouts=await Task.Run(()=>segments.Scan(refresh));
                if(quitting || version!=generation){return;}
                if(layouts.Count==0 || layouts.ContainsValue(null))
                {
                    gaps.Hide();
                    Set(Locale.Text("Wait"),Locale.Text("NoSpace"),false);
                    return;
                }
                gaps.SplitAreas=layouts;
                splitPrepared=true;
                Check();
            }
            catch(Exception error)
            {
                TaskbarGuard.Log("split material",error);
                if(!quitting && version==generation){Set(Locale.Text("Retry"),Locale.Text("Restore"),false);}
            }
            finally
            {
                scanning=false;
                splitPrepared=false;
                if(!quitting && version!=generation){Try(Check);}
            }
        }

        /// <summary>为 total 个任务栏异步准备新前景。等待期间仍显示原有分段，只在本次选择仍有效时提交。无返回值。</summary>
        async void CheckWhole(int total)
        {
            preparing=true;
            int version=generation;
            int failed;
            try
            {
                var frames=whole.Prepare(segments.Applied);
                if(frames!=null)
                {
                    // 让合成器与取帧并行准备目标色。系统暂时不响应时保留可操作的面板。
                    gaps.Prepare(style);
                    var completed=await Task.WhenAny(frames,Task.Delay(1400));
                    if(quitting || generation!=version)
                    {
                        return;
                    }
                    if(completed!=frames || Array.IndexOf(await frames,false)>=0)
                    {
                        throw new InvalidOperationException("未能及时取得任务栏前景，正在还原并等待重试。");
                    }
                }
                bool applied=whole.Apply(gaps,style);
                // 图标保持原有位置，整条显示完成后才撤销旧分段。失败也不遗留裁剪。
                segments.Update(null,out failed);
                if(!applied || failed!=0)
                {
                    bool restored=whole.Stop();
                    gaps.Dispose();
                    untilCheck=5;
                    if(failed!=0 || !restored)
                    {
                        Set(Locale.Text("Retry"),Locale.Text("Restore"),false);
                    }
                    else
                    {
                        Set(Locale.Text("Retry"),Locale.Text("Restore"),false);
                    }
                    return;
                }
                if(Engine.IsMedia(style) && (Engine.CurrentPath.Length==0 || gaps.MediaFailed))
                {
                    Set(Locale.Text(Engine.Modes[style]),Locale.Text(gaps.MediaFailed?"MediaError":style==Engine.Picture?"MissingImage":"Missing"),false);
                    return;
                }
                Set(Locale.Text(Engine.Modes[style]),total+" / "+total+" "+
                    (usingFallback?Locale.Text("NativeFallback")+" 0x"+native.LastError.ToString("X8"):Locale.Text("FullInfo")),true);
            }
            catch(Exception ex)
            {
                if(!quitting && version==generation)
                {
                    segments.Update(null,out failed);
                    bool restored=whole.Stop();
                    gaps.Dispose();
                    untilCheck=5;
                    TaskbarGuard.Log("taskbar",ex);
                    Set(Locale.Text("Retry"),failed==0 && restored?Locale.Text("NoBar"):Locale.Text("Restore"),false);
                }
            }
            finally
            {
                preparing=false;
                if(!quitting && version!=generation)
                {
                    // 等待期间的连续选择只执行最后一次。
                    Try(Check);
                }
            }
        }

        /// <summary>从面板或托盘重新检测布局。sender 为命令来源，e 为事件参数。手动操作才重试失败媒体，无返回值。</summary>
        void Reapply(object sender,EventArgs e)
        {
            native.Retry();
            usingFallback=false;
            refreshLayout=true;
            if(gaps.MediaFailed)
            {
                gaps.StopMedia();
            }
            Try(Check);
        }

        // 先确认迟到的端点已全部就绪，再停用合成。实际切换仍须通过每屏确认和失败还原。
        bool CheckNative()
        {
            bool glassSplit=style==Engine.Split && Engine.SplitGlass;
            bool media=Engine.IsMedia(style);
            bool textOnly=style==Engine.Split && !glassSplit && Engine.LetterMode!=0 && !SystemParameters.HighContrast;
            bool custom=glassSplit || media || (style==2 && Engine.DarkTint!=Engine.DefaultDark) ||
                (style==1 && Engine.Tint!=Engine.DefaultTint);
            bool wanted=NativeTransport.Included && Engine.NativePreferred && (NativeTaskbar.Supports(style) || glassSplit || media || textOnly);
            if(!wanted || (usingFallback && native.LateReady())) usingFallback=false;
            if(!wanted || usingFallback)
            {
                if(native.Restore(Controller))
                {
                    renderer.Text=Locale.Text(style==Engine.Split?"Split":"Composite");
                    return false;
                }
                renderer.Text=Locale.Text("Retry");
                Set(Locale.Text("Retry"),Locale.Text("Restore"),false);
                return true;
            }
            // 系统分段保留背景与输入区域，只在已有分段流程内叠加文字样式。
            if(textOnly)
            {
                var ink=native.Apply(Controller,Engine.Split,0);
                renderer.Text=ink==NativeResult.Active?"XAML":Locale.Text("Split");
                usingFallback=ink==NativeResult.Fallback;
                return ink==NativeResult.Restoring;
            }
            pointerTimer.Stop();
            if(whole.Areas.Count!=0 || !custom){gaps.Hide();}
            int failed;
            segments.Update(null,out failed);
            if(!whole.Stop() || failed!=0 || recovery.Restore()!=0 || !guard.EnsureMonitor())
            {
                native.Restore(Controller);
                renderer.Text=Locale.Text("Retry");
                Set(Locale.Text("Retry"),Locale.Text("Restore"),false);
                return true;
            }
            var result=native.Apply(Controller,custom?0:style,Engine.BarTransparency);
            if(result==NativeResult.Active)
            {
                if(custom && !gaps.BehindNative(style))
                {
                    native.Restore(Controller);
                    gaps.Dispose();
                    Set(Locale.Text("Retry"),Locale.Text("Blur"),false);
                    return true;
                }
                renderer.Text="XAML";
                if(media && (Engine.CurrentPath.Length==0 || gaps.MediaFailed))
                {
                    Set(Locale.Text(Engine.Modes[style]),Locale.Text(gaps.MediaFailed?"MediaError":style==Engine.Picture?"MissingImage":"Missing"),false);
                    return true;
                }
                Set(Locale.Text(Engine.Modes[style]),native.Count+" / "+native.Count+" "+Locale.Text("NativeActive"),true);
                return true;
            }
            if(result==NativeResult.Fallback)
            {
                renderer.Text=Locale.Text("Composite");
                usingFallback=true;
                return false;
            }
            if(result==NativeResult.Waiting && native.PollSoon) desktopWait.Start();
            renderer.Text=Locale.Text(result==NativeResult.Waiting?"NativePending":"Retry");
            Set(Locale.Text("Wait"),Locale.Text(result==NativeResult.Waiting?"NativePending":"Restore"),false);
            return true;
        }

        /// <summary>检查系统任务栏可用性，更新每屏外观和面板提示。无参数和返回值。</summary>
        void Check()
        {
            applyTimer.Stop();
            if(preparing || quitting)
            {
                return;
            }
            untilCheck=1;
            if(waitingForDesktop)
            {
                if(new Probe().WaitForDesktop(launch.ElapsedMilliseconds,NativeTransport.Included && Engine.NativePreferred))
                {
                    desktopWait.Start();
                    return;
                }
                desktopWait.Stop();
                waitingForDesktop=false;
                TaskbarGuard.Log("login probe elapsedMs="+launch.ElapsedMilliseconds);
            }
            // 两端磨砂只改变澄栏自有材质的区域。标准分段仍走原有系统背景流程。
            if(style==Engine.Split && Engine.SplitGlass && !splitPrepared)
            {
                CheckGlassSplit();
                return;
            }
            if(CheckNative()) return;
            if(style==Engine.Split && !Engine.SplitGlass)
            {
                if(recovery.Restore()!=0)
                {
                    Set(Locale.Text("Retry"),Locale.Text("Restore"),false);
                    return;
                }
                // 首次以分段启动时也必须先有退出保护。保护丢失时先恢复区域，再重新接管。
                if(!guard.Alive)
                {
                    pointerTimer.Stop();
                    int pending;
                    segments.Update(null,out pending);
                    if(!whole.Stop() || pending!=0 || !guard.EnsureMonitor())
                    {
                        gaps.Dispose();
                        Set(Locale.Text("Retry"),Locale.Text("Restore"),false);
                        return;
                    }
                }
                CheckSegments();
                return;
            }
            int total,xaml;
            int applied=recovery.Apply(style,out total,out xaml);
            allXaml=total>0 && xaml==total;
            pointerTimer.Stop();
            int failed;
            if(!allXaml || segments.Applied.Count==0)
            {
                // 只在初次读取旧记录或切回传统任务栏时先恢复区域。
                segments.Update(null,out failed);
                if(failed!=0)
                {
                    Set(Locale.Text("Retry"),Locale.Text("Restore"),false);
                    return;
                }
            }
            if(allXaml)
            {
                CheckWhole(total);
                if(IsVisible && style==0 && !gaps.Initialized)
                {
                    // 面板已展开且空闲时再创建隐藏的材质目标。托盘启动和分段模式无需预先加载。
                    Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate
                    {
                        if(!quitting && IsVisible && style==0 && !preparing && !gaps.Initialized && whole.Areas.Count!=0)
                        {
                            try
                            {
                                gaps.Update(whole.Areas,0,true);
                            }
                            catch(Exception ex)
                            {
                                Trace.WriteLine(ex.Message);
                            }
                        }
                    }));
                }
                return;
            }
            gaps.Dispose();
            if(!whole.Stop())
            {
                Set(Locale.Text("Retry"),Locale.Text("Restore"),false);
                return;
            }
            untilCheck=total==0?3:20;
            if(total==0 || Engine.IsMedia(style))
            {
                Set(Locale.Text("Wait"),Locale.Text("NoBar"),false);
            }
            else if(applied==0)
            {
                Set(Locale.Text("Wait"),Locale.Text("NoBar"),false);
            }
            else
            {
                Set(applied==total?Locale.Text(Engine.Modes[style]):Locale.Text("Partial"),applied+" / "+total+" "+Locale.Text("Readback"),applied==total);
            }
        }

        /// <summary>切换外观索引 i，更新面板并尝试设置当前系统窗口。无返回值。</summary>
        void Choose(int i)
        {
            generation++;
            if(palette!=null && palette.Visibility==Visibility.Visible){OpenPalette(false);}
            if(i!=style && Engine.IsMedia(style))
            {
                gaps.StopMedia();
            }
            if(Engine.IsMedia(i) && swatch!=null){swatch.Close();}
            if(i==Engine.Split)
            {
                refreshLayout=true;
                if(swatch!=null)
                {
                    swatch.Close();
                }
                Set(Locale.Text("Loading"),Locale.Text("Loading"),false);
            }
            bool recreate=swatch!=null && style!=i;
            style=i;
            Engine.PictureSelected=i==Engine.Picture;
            syncMedia=true;
            var panel=(Grid)Content;
            ((Slider)panel.FindName("PositionSlider")).Value=Engine.CurrentPosition;
            ((Slider)panel.FindName("SizeSlider")).Value=Engine.CurrentScale;
            syncMedia=false;
            // 与滑块共用合并保存。界面立即更新，正常退出时仍会同步写完最后一次选择。
            DelaySave();
            if(IsVisible && page==0){EnterPage((FrameworkElement)panel.FindName("StyleCard"),1);}
            if(recreate)
            {
                ShowSample();
            }
            Check();
        }

        /// <summary>按当前样式更新选中项和两种独立透明度，仅重绘面板。无参数和返回值。</summary>
        void Highlight()
        {
            for(int i=0;i<styles.Length;i++)
            {
                styles[i].IsChecked=i==style;
            }
            int basis=Engine.Material(style);
            barOptions.Visibility=basis==1 || style==2?Visibility.Visible:Visibility.Collapsed;
            var panel=(Grid)Content;
            bool motion=Engine.IsMedia(style);
            syncingBase=true;
            ((ComboBox)panel.FindName("MediaBase")).SelectedIndex=motion?basis:0;
            syncingBase=false;
            ((FrameworkElement)panel.FindName("BarLine")).Visibility=basis==1?Visibility.Visible:Visibility.Collapsed;
            ((FrameworkElement)panel.FindName("BarSlider")).Visibility=basis==1?Visibility.Visible:Visibility.Collapsed;
            ((TextBlock)panel.FindName("ColorLabel")).Text=Locale.Text(style==2?"DarkColor":"Color");
            ((StackPanel)panel.FindName("MediaOptions")).Visibility=motion?Visibility.Visible:Visibility.Collapsed;
            if(motion){ShowMediaSettings();}
            else{ShowPreview();}
            sample.Visibility=style==Engine.Split || motion?Visibility.Collapsed:Visibility.Visible;
            bool split=style==Engine.Split;
            ((Grid)panel.FindName("SplitOptions")).Visibility=split?Visibility.Visible:Visibility.Collapsed;
            foreach(Border piece in island.Children)
            {
                if(Engine.SplitGlass)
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
            Canvas.SetLeft(previewApps,split?22:131);
            Canvas.SetLeft(previewTray,split?239:131);
            panelValue.Text=Engine.PanelTransparency+"%";
            barValue.Text=Engine.BarTransparency+"%";
            bool edge=Engine.ClearGlass && !SystemParameters.HighContrast;
            ApplyLiquid(panel,edge);
            tint.Opacity=glass?1-.88*Engine.PanelTransparency/100.0:1;
            uint selected=style==2?Engine.DarkTint:Engine.Tint;
            ((Border)panel.FindName("TintChip")).Background=new SolidColorBrush(Rgb(selected));
            ((TextBlock)panel.FindName("TintHex")).Text="#"+selected.ToString("X6");
            uint color=Engine.ColorValue(style);
            material.Color=Color.FromArgb((byte)(color>>24),(byte)color,(byte)(color>>8),(byte)(color>>16));
        }

        void Reveal(){Show();WindowState=WindowState.Normal;Activate();}
        void Quit()
        {
            if(quitting) return;
            // 等下载工作释放文件锁、删除临时包后再结束进程，避免把半包留在磁盘上。
            if(downloading)
            {
                quitAfterDownload=true;
                cancelDownload.Cancel();
                return;
            }
#if !MSIX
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
            StopScenes();
            if(cancelDownload!=null){cancelDownload.Cancel();}
            newsGeneration++;
            guard.BeginExit();
            TaskbarGuard.Log(ending?"session ending":"user exit");
            timer.Stop();
            desktopWait.Stop();
            pointerTimer.Stop();
            applyTimer.Stop();
            gaps.Dispose();
            if(saveTimer.IsEnabled)
            {
                try { SaveChanges(); }
                catch(Exception ex) { Trace.WriteLine(ex.Message); }
            }
            while(true)
            {
                int failed;
                bool released=native.Restore(Controller);
                segments.Update(null,out failed);
                bool restored=whole.Stop();
                if(recovery.Restore()+failed==0 && restored && released)
                {
                    guard.CloseMonitor();
                    restoredForUpdate=!ending;
                    break;
                }
                if(ending)
                {
                    break;
                }
                if(MessageBox.Show(this,Locale.Text("Confirm"),"ClearBar",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)
                {
                    break;
                }
            }
            tray.Visible=false;
            tray.Dispose();
            base.OnClosing(e);
        }

        /// <summary>处理启动参数 args 和单实例唤醒，运行桌面消息循环，无返回值。</summary>
        [STAThread] static void Main(string[] args)
        {
#if !MSIX
            // 仅由安装向导在可见的启动选项确认后调用；便携版和日常启动不进入此分支。
            if(args.Length==1 && (args[0]=="--setup-normal" || args[0]=="--setup-quick" || args[0]=="--remove-login"))
            {
                if(!Upgrade.Installed){return;}
                try
                {
                    Engine.ReadStyle();
                    new LoginStartup().Setup(args[0]=="--setup-quick",args[0]=="--remove-login");
                }
                catch(Exception ex){TaskbarGuard.Log("setup login",ex);}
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
            var clock=Stopwatch.StartNew();
            Forms.Application.EnableVisualStyles();
            bool first;
            using(var show=new EventWaitHandle(false,EventResetMode.AutoReset,TaskbarGuard.SignalName,out first))
            {
                if(!first)
                {
                    if(!restarting && !atLogin)
                    {
                        show.Set();
                    }
                    return;
                }
                App app=null;
                AppDomain.CurrentDomain.UnhandledException+=delegate(object sender,UnhandledExceptionEventArgs e)
                {
                    TaskbarGuard.Log("unhandled",e.ExceptionObject as Exception);
                };
                try
                {
                    int initialStyle=Engine.ReadStyle();
                    TaskbarGuard.Log(restarting?"recovered startup":atLogin?"startup login":"startup");
                    Diagnostics.Record(initialStyle,0,0);
                    if(!TaskbarGuard.Recover(0))
                    {
                        MessageBox.Show(Locale.Text("NoBar"),"ClearBar");
                        return;
                    }
                    var application=new Application();
                    app=new App(show,initialStyle,atLogin,clock);
                    app.guard.Restarted=restarting;
                    application.MainWindow=app;
                    if(args.Length==1 && args[0]=="--update-failed")
                    {
                        app.Dispatcher.BeginInvoke(new Action(delegate{app.ShowWarning(true);}));
                    }
                    Task.Delay(4200).ContinueWith(delegate(Task elapsed){Upgrade.CleanOldFiles();},TaskScheduler.Default);
                    application.SessionEnding+=delegate{app.ending=true;app.quitting=true;};
                    if(restarting || atLogin)
                    {
                        new WindowInteropHelper(app).EnsureHandle();
                    }
                    else
                    {
                        app.Show();
                    }
                    application.Run();
                    if(!app.quitting)
                    {
                        TaskbarGuard.Log("unexpected message loop exit");
                        Environment.ExitCode=TaskbarGuard.CrashExit;
                    }
                    app.icon.Dispose();
                    if(app.pending!=null)
                    {
                        using(app.pending)
                        {
                            if(app.restoredForUpdate)
                            {
                                // 程序已关闭、托盘已恢复。释放单实例信号，让安装器和新版本正常启动。
                                show.Dispose();
                                if(!app.pending.Apply()){OfferManualDownload();}
                            }
                            else if(!app.ending){OfferManualDownload();}
                        }
                    }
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
                    if(app==null || !app.guard.Alive)
                    {
                        MessageBox.Show(error.Message,"ClearBar");
                    }
                }
            }
        }
    }
}
