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
[assembly: AssemblyVersion("1.0.4.0")]
[assembly: AssemblyInformationalVersion("1.0.20261224.04")]
[assembly: AssemblyCompany("Xy9peng")]

namespace ClearBar {
    internal sealed class App : Window {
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
        bool quitting, glass;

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
            ((Image)panel.FindName("Logo")).Source=Icon;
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
                if(style!=1)
                {
                    return;
                }
                Engine.BarTransparency=(int)barSlider.Value;
                gaps.SetColor(Engine.ColorValue(style));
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
            ((Border)panel.FindName("LoginDivider")).Visibility=Visibility.Collapsed;
#else
            SetupLogin(panel);
#endif
            ((Button)panel.FindName("Refresh")).Click+=Reapply;
            ((Button)panel.FindName("Quit")).Click+=delegate{Quit();};
            ((Button)panel.FindName("About")).Click+=delegate{About();};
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
                if(Engine.Notifications && !checking && --nextCheck<=0){CheckNews(false);}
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
        LoginStartup startup;
        bool loginBusy,changingLogin,quitAfterLogin;

        void SetupLogin(Grid panel)
        {
            login=(CheckBox)panel.FindName("Login");
            quickLogin=(CheckBox)panel.FindName("QuickLogin");
            login.IsEnabled=quickLogin.IsEnabled=false;
            IsVisibleChanged+=delegate { if(IsVisible) UpdateLogin(null); };
            login.Click+=delegate { UpdateLogin(login.IsChecked==true?LoginMode.Normal:LoginMode.Off); };
            quickLogin.Click+=delegate { UpdateLogin(quickLogin.IsChecked==true?LoginMode.Quick:LoginMode.Normal); };
        }

        // Never register at startup or while refreshing the panel. Recheck both entries
        // after a click and keep scheduler RPC off the taskbar heartbeat thread.
        async void UpdateLogin(LoginMode? requested)
        {
            if(loginBusy || quitting) return;
            loginBusy=true;
            login.IsEnabled=quickLogin.IsEnabled=false;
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
                            TaskbarGuard.Log("login change",ex);
                            if(!quitting) MessageBox.Show(this,Locale.Text("LoginError"),"ClearBar");
                        }
                        finally { changingLogin=false; }
                        if(quitAfterLogin){Quit();return;}
                    }
                }
                var current=new LoginStartup();
                await Task.Run(()=>current.Read());
                startup=current;
                login.IsChecked=current.Mode!=LoginMode.Off;
                quickLogin.IsChecked=current.Mode==LoginMode.Quick;
                login.IsEnabled=true;
                quickLogin.IsEnabled=current.Available;
                login.SetResourceReference(ToolTipProperty,"CBLogin");
                quickLogin.SetResourceReference(ToolTipProperty,current.Available?"CBQuickHint":"CBLoginError");
            }
            catch(Exception ex)
            {
                TaskbarGuard.Log("login query",ex);
                login.IsChecked=quickLogin.IsChecked=null;
                login.SetResourceReference(ToolTipProperty,"CBLoginError");
                quickLogin.SetResourceReference(ToolTipProperty,"CBLoginError");
            }
            finally { loginBusy=false; }
        }
#endif

        Button news;
        Updates latest;
        int nextCheck=30,newsGeneration;
        bool checking;

        /// <summary>连接 panel 上的通知开关和检查按钮，托盘通知仅在用户点击时显示详情。无返回值。</summary>
        void SetupNews(Grid panel)
        {
            news=(Button)panel.FindName("News");
            var alerts=(CheckBox)panel.FindName("Alerts");
            alerts.IsChecked=Engine.Notifications;
            alerts.Click+=delegate
            {
                bool previous=Engine.Notifications;
                Engine.Notifications=alerts.IsChecked==true;
                try
                {
                    SaveChanges();
                    newsGeneration++;
                    nextCheck=2;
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
                if(!quitting && Engine.Notifications && latest!=null)
                {
                    Reveal();
                    ShowNews();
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

        /// <summary>显示纯文本摘要。只有用户确认后才在默认浏览器中打开固定仓库发布页。无参数及返回值。</summary>
        void ShowNews()
        {
            var view=new Window
            {
                Owner=this,Title="ClearBar",Icon=Icon,ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.CenterOwner,
                ResizeMode=ResizeMode.NoResize,SizeToContent=SizeToContent.WidthAndHeight,
                Background=new SolidColorBrush(Color.FromRgb(240,246,255)),
                Content=new
                {
                    Heading=latest.NewVersion?Locale.Text("Update")+" · "+latest.Tag:Locale.Text("Current"),
                    Summary=(latest.Id.Length>0?Locale.Text("Notice")+"\n"+latest.Notice+"\n\n":"")+Updates.Page
                },
                ContentTemplate=(DataTemplate)((Grid)Content).FindResource("NewsCard")
            };
            view.AddHandler(Button.ClickEvent,new RoutedEventHandler(delegate(object sender,RoutedEventArgs args)
            {
                var button=args.OriginalSource as Button;
                if(button!=null && object.Equals(button.Tag,"Release"))
                {
                    view.Close();
                    Try(delegate{Process.Start(new ProcessStartInfo(Updates.Page){UseShellExecute=true});});
                }
            }));
            view.ShowDialog();
        }

        /// <summary>后台检查最新版本和公告。manual 为真时直接显示结果，否则只提示未读内容。无返回值。</summary>
        async void CheckNews(bool manual)
        {
            if(checking || quitting || (!manual && !Engine.Notifications)){return;}
            int generationAtStart=newsGeneration;
            nextCheck=6*60*60;
            checking=true;
            RefreshNews();
            try
            {
                string version=Forms.Application.ProductVersion;
                var result=await Task.Run(()=>Updates.Fetch(version));
                if(quitting || generationAtStart!=newsGeneration){return;}
                latest=result;
                if(manual)
                {
                    ShowNews();
                }
                else if(result.NewVersion || result.Id.Length>0)
                {
                    string[] seen=System.IO.File.Exists(Engine.NoticeState)?
                        System.IO.File.ReadAllLines(Engine.NoticeState):new string[0];
                    if(!result.Unseen(seen.Length>0?seen[0]:"",seen.Length>1?seen[1]:"")){return;}
                    string title=result.NewVersion?Locale.Text("Update")+" · "+result.Tag:Locale.Text("Notice");
                    var body=result.Notice.Length>0?result.Notice:Updates.Page;
                    tray.ShowBalloonTip(8000,"ClearBar · "+title,body.Length>200?body.Substring(0,200)+"…":body,Forms.ToolTipIcon.Info);
                }
                if(result.NewVersion || result.Id.Length>0)
                {
                    Engine.WriteSettings(Engine.NoticeState,new[]{result.Tag,result.Id});
                }
            }
            catch(Exception error)
            {
                if(!quitting && generationAtStart==newsGeneration)
                {
                    TaskbarGuard.Log("release check",error);
                    if(manual){MessageBox.Show(this,Locale.Text("Offline"),"ClearBar");}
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
            title.ToolTip=Engine.MediaPath;
            title.Text=Engine.MediaPath.Length==0?Locale.Text("Missing"):
                gaps.MediaFailed?Locale.Text("MediaError"):Engine.MediaPath.Substring(Engine.MediaPath.LastIndexOf('\\')+1);
            ((TextBlock)panel.FindName("PositionValue")).Text=Engine.Position+"%";
            ((TextBlock)panel.FindName("SizeValue")).Text=Engine.Scale+"%";
        }

        /// <summary>面板可见时复用任务栏的同一帧源，按预览条尺寸独立限幅。隐藏时解除引用，无参数和返回值。</summary>
        void ShowPreview()
        {
            if(Content==null){return;}
            var image=(Image)((Grid)Content).FindName("MediaPreview");
            var source=IsVisible && style==Engine.Motion?gaps.Preview:null;
            image.Source=source;
            if(source==null){return;}
            Rect area=Motion.Fit(420,39,(int)Math.Max(1,source.Width),(int)Math.Max(1,source.Height),Engine.Scale,Engine.Position);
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
            position.Value=Engine.Position;
            size.Value=Engine.Scale;
            position.ValueChanged+=delegate
            {
                Engine.Position=(int)position.Value;
                gaps.ArrangeMedia();
                DelaySave();
            };
            size.ValueChanged+=delegate
            {
                Engine.Scale=(int)size.Value;
                gaps.ArrangeMedia();
                DelaySave();
            };
            ((Button)panel.FindName("Browse")).Click+=delegate
            {
                var dialog=new Microsoft.Win32.OpenFileDialog
                {
                    Title=Locale.Text("Missing"),Filter="GIF · MP4 · M4V · WMV|*.gif;*.mp4;*.m4v;*.wmv",CheckFileExists=true
                };
                if(dialog.ShowDialog(this)==true)
                {
                    if(!Motion.Local(dialog.FileName))
                    {
                        MessageBox.Show(this,Locale.Text("MediaError"),"ClearBar");
                        return;
                    }
                    Engine.MediaPath=dialog.FileName;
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
                if(!quitting && version!=generation && style==Engine.Split)
                {
                    Try(Check);
                }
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
                if(style==Engine.Motion && (Engine.MediaPath.Length==0 || gaps.MediaFailed))
                {
                    Set(Locale.Text("Motion"),Locale.Text(gaps.MediaFailed?"MediaError":"Missing"),false);
                    return;
                }
                Set(Locale.Text(Engine.Modes[style]),total+" / "+total+" "+
                    Locale.Text(usingFallback?"NativeFallback":"FullInfo"),true);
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

        // Stop the compositor before the native renderer can take over. On failure the
        // fallback stays active until a manual retry or a desktop change.
        bool CheckNative()
        {
            bool wanted=NativeTransport.Included && Engine.NativePreferred && NativeTaskbar.Supports(style);
            if(!wanted) usingFallback=false;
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
            pointerTimer.Stop();
            if(whole.Areas.Count!=0) gaps.Dispose();
            int failed;
            segments.Update(null,out failed);
            if(!whole.Stop() || failed!=0 || recovery.Restore()!=0 || !guard.EnsureMonitor())
            {
                native.Restore(Controller);
                renderer.Text=Locale.Text("Retry");
                Set(Locale.Text("Retry"),Locale.Text("Restore"),false);
                return true;
            }
            var result=native.Apply(Controller,style,Engine.BarTransparency);
            if(result==NativeResult.Active)
            {
                renderer.Text="XAML";
                Set(Locale.Text(Engine.Modes[style]),native.Count+" / "+native.Count+" "+Locale.Text("NativeActive"),true);
                return true;
            }
            if(result==NativeResult.Fallback)
            {
                renderer.Text=Locale.Text("Composite");
                usingFallback=true;
                return false;
            }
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
                if(new Probe().WaitForDesktop(launch.ElapsedMilliseconds))
                {
                    desktopWait.Start();
                    return;
                }
                desktopWait.Stop();
                waitingForDesktop=false;
                TaskbarGuard.Log("login probe elapsedMs="+launch.ElapsedMilliseconds);
            }
            if(CheckNative()) return;
            if(style==Engine.Split)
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
            if(total==0 || style==Engine.Motion)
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
            if(i!=Engine.Motion)
            {
                gaps.StopMedia();
            }
            if(i==Engine.Motion && swatch!=null){swatch.Close();}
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
            // 与滑块共用合并保存。界面立即更新，正常退出时仍会同步写完最后一次选择。
            DelaySave();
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
            barOptions.Visibility=style==1?Visibility.Visible:Visibility.Collapsed;
            var panel=(Grid)Content;
            bool motion=style==Engine.Motion;
            ((StackPanel)panel.FindName("MediaOptions")).Visibility=motion?Visibility.Visible:Visibility.Collapsed;
            if(motion){ShowMediaSettings();}
            else{ShowPreview();}
            sample.Visibility=style==Engine.Split || motion?Visibility.Collapsed:Visibility.Visible;
            bool split=style==Engine.Split;
            island.Visibility=split?Visibility.Visible:Visibility.Collapsed;
            Canvas.SetLeft(previewApps,split?22:131);
            Canvas.SetLeft(previewTray,split?239:131);
            panelValue.Text=Engine.PanelTransparency+"%";
            barValue.Text=Engine.BarTransparency+"%";
            tint.Opacity=glass?1-Engine.PanelTransparency/100.0:1;
            uint color=Engine.ColorValue(style);
            material.Color=Color.FromArgb((byte)(color>>24),(byte)color,(byte)(color>>8),(byte)(color>>16));
        }

        void Reveal(){Show();WindowState=WindowState.Normal;Activate();}
        /// <summary>显示带项目链接的模态关于窗口。仅在用户激活链接时调用默认浏览器，无参数、无返回值。</summary>
        void About()
        {
            var view=new Window
            {
                Owner=this,Title=Locale.Text("About"),Icon=Icon,ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.CenterOwner,
                ResizeMode=ResizeMode.NoResize,SizeToContent=SizeToContent.WidthAndHeight,
                Background=new SolidColorBrush(Color.FromRgb(240,246,255)),Content=Forms.Application.ProductVersion,
                ContentTemplate=(DataTemplate)((Grid)Content).FindResource("AboutCard")
            };
            view.AddHandler(System.Windows.Documents.Hyperlink.RequestNavigateEvent,new RequestNavigateEventHandler(delegate(object sender,RequestNavigateEventArgs e)
            {
                e.Handled=true;
                // 地址来自内嵌面板，交给系统已注册的 HTTPS 处理程序。
                try
                {
                    Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri){UseShellExecute=true});
                }
                catch(System.ComponentModel.Win32Exception)
                {
                    MessageBox.Show(view,Locale.Text("Browser")+" "+e.Uri.AbsoluteUri,"ClearBar");
                }
            }));
            view.ShowDialog();
        }

        void Quit()
        {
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
                TaskbarGuard.Log(restarting?"recovered startup":atLogin?"startup login":"startup");
                try
                {
                    int initialStyle=Engine.ReadStyle();
                    if(!TaskbarGuard.Recover(0))
                    {
                        MessageBox.Show(Locale.Text("NoBar"),"ClearBar");
                        return;
                    }
                    var application=new Application();
                    app=new App(show,initialStyle,atLogin,clock);
                    app.guard.Restarted=restarting;
                    application.MainWindow=app;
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
