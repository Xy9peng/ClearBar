// 2026/12/30 14:59:00  Xy9peng  新增任务栏与菜单二级页，返回时还原入口焦点。
// 2026/12/29 17:23:43  Xy9peng  样张完全遮住星空预览时暂停其动画，切回后继续原进度。
// 2026/12/28 13:48:05  Xy9peng  只展示用户已解锁的背景，取消定时切换。
// 2026/12/28 12:52:10  Xy9peng  切换显示器时仅回填控件，避免改动另一屏的分段与配色。
// 2026/12/25 12:01:40  Xy9peng  提交时固定操作区，保留滚动和预览操作。允许取消等待，超时后保留草稿。
// 2026/12/25 10:17:06  Xy9peng  两种选择等权展示，未决定不发送，反馈和卸载操作分开。
// 2026/12/24 14:09:53  Xy9peng  绑定反馈日志、版面过渡和玻璃取色器。
// 2026/12/24 11:52:13  Xy9peng  节日自动切换，本年手动选择独立保存，隐藏窗口暂停动画。
// 2026/12/24 10:12:12  Xy9peng  同一面板的控制台导航、调色与分类反馈。
using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Forms=System.Windows.Forms;

namespace ClearBar
{
    internal sealed partial class App
    {

        readonly Sequence sequence=new Sequence();
        Window show;
        NightArt sky,landscape;
        EventHandler sceneClock;
        readonly Stopwatch sceneTime=new Stopwatch();
        Grid background;
        FrameworkElement face;
        TransformGroup effects=new TransformGroup();

        /// <summary>绑定 panel 的主题按钮和窗口内序列。只在主页响应，离开窗口或收起后清空进度。</summary>
        void SetupScenes(Grid panel)
        {
            background=(Grid)panel.FindName("Night");
            ((Grid)panel.FindName("NightPreview")).IsVisibleChanged+=delegate{UpdateAnimation();};
            face=(FrameworkElement)panel.FindName("Interface");
            effects.Children.Add(new ScaleTransform());
            effects.Children.Add(new RotateTransform());
            effects.Children.Add(new TranslateTransform());
            face.RenderTransform=effects;
            foreach(string key in new[]{"Stars","Holiday"})
            {
                var toggle=(CheckBox)panel.FindName(key);
                toggle.Click+=delegate
                {
                    int theme=key=="Stars"?1:2;
                    SetTheme(toggle.IsChecked==true?theme:0,false);
                };
            }
            Deactivated+=delegate{sequence.Reset();};
            IsVisibleChanged+=delegate
            {
                sequence.Reset();
                UpdateAnimation();
            };
            StateChanged+=delegate{UpdateAnimation();};
            PreviewKeyDown+=delegate(object sender,System.Windows.Input.KeyEventArgs e)
            {
                // 选屏图的方向键用于移动焦点，不能被隐藏主题序列拦截。
                if(page!=0 || !face.IsEnabled || e.IsRepeat || quitting || (displayPlan!=null && displayPlan.IsVisible)){return;}
                var key=e.Key;
                if((System.Windows.Input.Keyboard.Modifiers&~System.Windows.Input.ModifierKeys.Shift)!=0)
                {
                    sequence.Reset();
                    return;
                }
                if(key==System.Windows.Input.Key.LeftShift || key==System.Windows.Input.Key.RightShift){return;}
                int signal=sequence.Push(key,launch.ElapsedMilliseconds);
                if(signal==0){return;}
                e.Handled=true;
                if(signal==2){SetTheme(2,true);return;}
                AnimateKey(key);
                if(signal==1){SetTheme(1,true);}
            };
            RenderTheme(Engine.Theme);
        }

        /// <summary>仅在面板可见且未最小化时运行背景，在其他页面停止缩略图动画，无参数及返回值。</summary>
        void UpdateAnimation()
        {
            // 仅主界面铺设节日背景，控制台、更新与反馈使用透明面板，避免雪景穿过正文。
            bool home=page==0;
            bool visible=home && IsVisible && WindowState!=WindowState.Minimized && !quitting && !Suspended;
            background.Visibility=home?Visibility.Visible:Visibility.Collapsed;
            var panel=(Grid)Content;
            UpdateHeader(panel);
            if(Engine.Look==PanelLook.Liquid){SyncPanelGlass(Controller);}
            if(sky!=null){sky.Running=visible;}
            if(landscape!=null){landscape.Running=visible && landscape.IsVisible;}
        }

        void UpdateHeader(Grid panel)
        {
            // 2026/12/30 14:35:00  Xy9peng  玻璃面板的页眉、页脚和节日背景都需要浅色文字。
            bool liquid=Engine.Look==PanelLook.Liquid && !SystemParameters.HighContrast;
            bool night=liquid || (page==0 && sky!=null);
            ((TextBlock)panel.FindName("Brand")).Foreground=!night?new SolidColorBrush(Color.FromRgb(21,42,66)):Brushes.White;
            ((TextBlock)panel.FindName("EnglishBrand")).Foreground=!night?new SolidColorBrush(Color.FromRgb(81,104,125)):Brushes.LightCyan;
            // 2026/12/29 14:43:02  Xy9peng  星空背景保持关闭键的对比度，返回普通页面时重新跟随主题。
            var close=(Button)panel.FindName("ClosePanel");
            if(night && !liquid)
            {
                close.Background=new SolidColorBrush(Color.FromArgb(220,198,219,244));
            }
            else
            {
                close.SetResourceReference(Control.BackgroundProperty,"PanelDarkChip");
            }
            ((Button)panel.FindName("Quit")).Foreground=!night?new SolidColorBrush(Color.FromRgb(163,55,68)):Brushes.MistyRose;
        }

        /// <summary>为首次序列匹配的按键 key 执行单次轻量变换，替换未完成的同类动画，不改变窗口边界。</summary>
        void AnimateKey(System.Windows.Input.Key key)
        {
            var scale=(ScaleTransform)effects.Children[0];
            var rotate=(RotateTransform)effects.Children[1];
            var move=(TranslateTransform)effects.Children[2];
            var motion=new System.Windows.Media.Animation.DoubleAnimation{From=0,Duration=TimeSpan.FromMilliseconds(110),
                AutoReverse=true,FillBehavior=System.Windows.Media.Animation.FillBehavior.Stop,DecelerationRatio=.65};
            int rate=AnimationRate();
            System.Windows.Media.Animation.Timeline.SetDesiredFrameRate(motion,rate);
            if(key==System.Windows.Input.Key.Enter)
            {
                var pulse=new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames();
                int i=0;
                foreach(double size in new[]{1,.76,1.37,.96,1})
                {
                    pulse.KeyFrames.Add(new System.Windows.Media.Animation.EasingDoubleKeyFrame(size,
                        System.Windows.Media.Animation.KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(new[]{0,155,385,580,720}[i++])),
                        new System.Windows.Media.Animation.SineEase()));
                }
                System.Windows.Media.Animation.Timeline.SetDesiredFrameRate(pulse,rate);
                pulse.FillBehavior=System.Windows.Media.Animation.FillBehavior.Stop;
                scale.BeginAnimation(ScaleTransform.ScaleXProperty,pulse);
                scale.BeginAnimation(ScaleTransform.ScaleYProperty,pulse);
            }
            else if(key==System.Windows.Input.Key.A || key==System.Windows.Input.Key.B)
            {
                motion.To=key==System.Windows.Input.Key.A?13:-13;
                rotate.BeginAnimation(RotateTransform.AngleProperty,motion);
            }
            else
            {
                motion.To=key==System.Windows.Input.Key.Left || key==System.Windows.Input.Key.Up?-13:13;
                move.BeginAnimation(key==System.Windows.Input.Key.Left || key==System.Windows.Input.Key.Right?
                    TranslateTransform.XProperty:TranslateTransform.YProperty,motion);
            }
        }

        /// <summary>切换 theme 对应的背景，unlock 表示刚完成彩蛋。保存解锁位，只有完整圣诞序列会启动桌面动画。</summary>
        void SetTheme(int theme,bool unlock)
        {
            if(unlock){Engine.Unlocked|=theme;}
            Engine.Theme=theme;
            RenderTheme(theme);
            Try(SaveChanges);
            if(unlock && theme==2){Try(Christmas);}
        }

        /// <summary>设置显示主题 theme，更新开关和预览画布。无返回值，不改写配置。</summary>
        void RenderTheme(int theme)
        {
            var panel=(Grid)Content;
            ((FrameworkElement)panel.FindName("Themes")).Visibility=Engine.Unlocked!=0?Visibility.Visible:Visibility.Collapsed;
            ((FrameworkElement)panel.FindName("StarsRow")).Visibility=(Engine.Unlocked&1)!=0?Visibility.Visible:Visibility.Collapsed;
            ((FrameworkElement)panel.FindName("HolidayRow")).Visibility=(Engine.Unlocked&2)!=0?Visibility.Visible:Visibility.Collapsed;
            ((CheckBox)panel.FindName("Stars")).IsChecked=theme==1;
            ((CheckBox)panel.FindName("Holiday")).IsChecked=theme==2;
            StopScenes();
            background.Children.Clear();
            var preview=(Grid)panel.FindName("NightPreview");
            preview.Children.Clear();
            ((FrameworkElement)panel.FindName("OriginalScene")).Visibility=theme==2?Visibility.Hidden:Visibility.Visible;
            ((FrameworkElement)panel.FindName("PreviewFrame")).Height=theme==2?204:142;
            ShowUntintedPreview(panel,Engine.AutoAcrylic && (normalStyle==1 || (normalStyle==Engine.Split && Engine.Editing.SplitMaterial==1)));
            if(theme!=0)
            {
                sky=new NightArt(theme,false,false);
                background.Children.Add(sky);
                if(theme==1)
                {
                    landscape=new NightArt(theme,false,true);
                    preview.Children.Add(landscape);
                }
            }
            UpdateAnimation();
        }

        /// <summary>在主屏创建不激活、鼠标穿透的透明夜景。无参数和返回值，不修改显示器亮度或桌面。</summary>
        void Christmas()
        {
            var art=new NightArt(2,true,false);
            var bounds=Forms.Screen.PrimaryScreen.Bounds;
            show=new Window{ShowActivated=false,ShowInTaskbar=false,WindowStyle=WindowStyle.None,Topmost=true,
                AllowsTransparency=true,Background=Brushes.Transparent,ResizeMode=ResizeMode.NoResize,Focusable=false,
                IsHitTestVisible=false,Content=art,WindowStartupLocation=WindowStartupLocation.Manual,Left=0,Top=0};
            var handle=new System.Windows.Interop.WindowInteropHelper(show).EnsureHandle();
            // WS_EX_TRANSPARENT | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW，只修饰本程序的短时动画窗口。
            int mask=GetWindowLong(handle,-20)|0x080000A0;
            SetWindowLong(handle,-20,mask);
            if((GetWindowLong(handle,-20)&0x080000A0)!=0x080000A0)
            {
                show.Close();
                show=null;
                return;
            }
            show.Show();
            if(!SetWindowPos(handle,new IntPtr(-1),bounds.Left,bounds.Top,bounds.Width,bounds.Height,0x0010))
            {
                show.Close();
                show=null;
                return;
            }
            sceneTime.Restart();
            long lastFrame=-1;
            sceneClock=delegate(object sender,EventArgs args)
            {
                if(!NightArt.NextFrame(ref lastFrame,((RenderingEventArgs)args).RenderingTime,Engine.HardwareAcceleration,30)){return;}
                double time=sceneTime.Elapsed.TotalSeconds;
                if(time>=NightArt.Length)
                {
                    CompositionTarget.Rendering-=sceneClock;
                    sceneTime.Stop();
                    show.Close();
                    show=null;
                    sceneClock=null;
                    return;
                }
                art.Animate(time);
            };
            CompositionTarget.Rendering+=sceneClock;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern int GetWindowLong(IntPtr hwnd,int index);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern int SetWindowLong(IntPtr hwnd,int index,int value);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,int flags);

        /// <summary>停掉当前主题的时钟和浮层，切换、关闭或退出时均可调用。无参数及返回值。</summary>
        void StopScenes()
        {
            if(sceneClock!=null){CompositionTarget.Rendering-=sceneClock;sceneClock=null;}
            sceneTime.Stop();
            if(show!=null){show.Close();show=null;}
            if(sky!=null){sky.Running=false;sky=null;}
            if(landscape!=null){landscape.Running=false;landscape=null;}
        }

        bool syncMedia,sending,feedbackCancelled;
        System.Threading.CancellationTokenSource cancelFeedback;
        int diagnosticRoute;
        string diagnosticFile="";
        CheckBox includeLog;

        void ExpireReport()
        {
            if(diagnosticFile.Length==0) return;
            if(page==3 || page==5) RefreshReport();
            else
            {
                diagnosticFile="";
                ((TextBox)((Grid)Content).FindName("Report")).Clear();
            }
        }

        /// <summary>固定本次随表单提交的诊断文本，同时刷新预览。不读取表单或屏幕。</summary>
        void RefreshReport(bool submitting=false)
        {
            if(!Engine.Logging) includeLog.IsChecked=false;
            // 进入表单时不读磁盘。预览或实际提交才取样，已预览的快照保留到发出或主动清理。
            diagnosticFile=includeLog.IsChecked==true && (page==5 || submitting)?
                Diagnostics.Snapshot(style,diagnosticRoute,editing.RouteError):"";
            // 预览页隐藏时不解析长文本、不滚动，避免在首次输入时争用 UI 线程。
            var preview=(TextBox)((Grid)Content).FindName("Report");
            if(page==5)
            {
                preview.Text=diagnosticFile;
                preview.ScrollToHome();
            }
            else if(preview.Text.Length!=0){preview.Clear();}
        }

        /// <summary>绑定 panel 中的日志开关及保留期。用户主动关闭或清理时移除历史，失败时提示。</summary>
        void SetupReports(Grid panel)
        {
            var enabled=(CheckBox)panel.FindName("Logging");
            var keep=(ComboBox)panel.FindName("Retention");
            var state=(TextBlock)panel.FindName("SendState");
            includeLog=(CheckBox)panel.FindName("IncludeLog");
            includeLog.IsChecked=Engine.Logging;
            includeLog.Click+=delegate{RefreshReport();};
            enabled.IsChecked=Engine.Logging;
            keep.SelectedIndex=Array.IndexOf(Engine.Retention,Engine.KeepDays);
            Action store=delegate
            {
                bool old=Engine.Logging;
                int days=Engine.KeepDays;
                Engine.Logging=enabled.IsChecked==true;
                Engine.KeepDays=Engine.Retention[keep.SelectedIndex];
                try
                {
                    SaveChanges();
                    state.Text=Diagnostics.Clean(false)?"":Locale.Text("Error");
                    if(!old && Engine.Logging)
                    {
                        Diagnostics.Milestone(RunState.Run);
                        RenderTrace.Host(false);
                        CaptureDisplayState();
                        includeLog.IsChecked=true;
                    }
                }
                catch(Exception)
                {
                    Engine.Logging=old;
                    Engine.KeepDays=days;
                    enabled.IsChecked=old;
                    keep.SelectedIndex=Array.IndexOf(Engine.Retention,days);
                    state.Text=Locale.Text("Error");
                }
                RefreshReport();
            };
            enabled.Click+=delegate{store();};
            keep.SelectionChanged+=delegate
            {
                if(keep.SelectedIndex>=0 && Engine.KeepDays!=Engine.Retention[keep.SelectedIndex]){store();}
            };
            ((Button)panel.FindName("ClearLog")).Click+=delegate
            {
                state.Text=Locale.Text(Diagnostics.Clean(true)?"Cleared":"Error");
                CaptureDisplayState();
                includeLog.IsChecked=false;
                RefreshReport();
            };
            ((Button)panel.FindName("ReviewLog")).Click+=delegate{Navigate(5);};
            ((Button)panel.FindName("BackToFeedback")).Click+=delegate{Navigate(3);};
        }
        /// <summary>为主界面 panel 初始化安装统计选择。登录静默启动不弹窗，已同意的待发送记录随启动补发。</summary>
        async void SetupParticipation(Grid panel)
        {
            string endpoint=Feedback.Endpoint(true);
            if(endpoint==null){return;}
            string file=System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Engine.Regions),"participation.txt");
            var consent=new Participation(file,payload=>Feedback.Post(endpoint,payload,false,true));
            if(!consent.NeedsChoice)
            {
                await consent.SendPending();
                return;
            }
            var offer=(Border)panel.FindName("CountOffer");
            var settings=(FrameworkElement)panel.FindName("HomeScroll");
            offer.Visibility=Visibility.Visible;
            settings.IsEnabled=false;
            ((Border)panel.FindName("HomeNews")).IsEnabled=false;
            var join=(Button)panel.FindName("JoinCount");
            RoutedEventHandler choose=async delegate(object sender,RoutedEventArgs e)
            {
                if(!consent.Choose(sender==join))
                {
                    MessageBox.Show(this,Locale.Text("Error"),"ClearBar");
                    return;
                }
                offer.Visibility=Visibility.Collapsed;
                settings.IsEnabled=true;
                ((Border)panel.FindName("HomeNews")).IsEnabled=true;
                if(sender==join){await consent.SendPending();}
            };
            join.Click+=choose;
            ((Button)panel.FindName("SkipCount")).Click+=choose;
        }

        int page;
        FrameworkElement[] pages;
        Button navigate;

        /// <summary>绑定 panel 内部页面、颜色、分段和反馈命令，初始化不写偏好，无返回值。</summary>
        void SetupPages(Grid panel)
        {
            pages=new FrameworkElement[8];
            int n=0;
            foreach(string name in new[]{"HomePage","ConsolePage","AboutPage","FeedbackPage","NewsPage","LogPage","NoticesPage","ShellPage"})
            {
                pages[n++]=(FrameworkElement)panel.FindName(name);
            }
            navigate=(Button)panel.FindName("Navigate");
            navigate.Click+=delegate{Navigate(page==1?0:1);};
            var shell=(Button)panel.FindName("ShellLink");
            shell.Visibility=NativeTransport.Included?Visibility.Visible:Visibility.Collapsed;
            shell.Click+=delegate{Navigate(7);};
            pages[7].PreviewKeyDown+=delegate(object sender,System.Windows.Input.KeyEventArgs e)
            {
                if(e.Key==System.Windows.Input.Key.Escape && !startEditor.IsOpen)
                {
                    e.Handled=true;
                    Navigate(1);
                }
            };
            ((Button)panel.FindName("About")).Click+=delegate{Navigate(2);};
            ((Button)panel.FindName("Feedback")).Click+=delegate{Navigate(3);};
            SetupParticipation(panel);
#if MSIX
            ((Button)panel.FindName("Uninstall")).Visibility=Visibility.Collapsed;
#else
            ((Button)panel.FindName("Uninstall")).Click+=delegate{RequestRemoval();};
#endif
            ((Button)panel.FindName("Submit")).Click+=delegate
            {
                if(cancelFeedback!=null){feedbackCancelled=true;cancelFeedback.Cancel();}
                else{SendFeedback(panel);}
            };
            SetupAttachments(panel);
            foreach(string field in new[]{"Subject","Details","Contact"})
            {
                ((TextBox)panel.FindName(field)).TextChanged+=delegate
                {
                    if(!sending){((TextBlock)panel.FindName("SendState")).Text="";}
                };
            }
            ((TextBlock)panel.FindName("AboutVersion")).Text="ClearBar   "+Forms.Application.ProductVersion+"   ·   Windows 11 x64";
            ((Hyperlink)panel.FindName("RepoLink")).RequestNavigate+=delegate(object sender,System.Windows.Navigation.RequestNavigateEventArgs e)
            {
                e.Handled=true;
                Try(delegate{Process.Start(new ProcessStartInfo("https://github.com/Xy9peng/ClearBar"){UseShellExecute=true});});
            };
            var ends=(ComboBox)panel.FindName("SplitBase");
            ends.SelectedIndex=Engine.Editing.SplitIndex;
            ends.SelectionChanged+=delegate
            {
                if(syncDisplay){return;}
                if(ends.SelectedIndex<0)return;
                Engine.Editing.SplitIndex=ends.SelectedIndex;
                DelaySave();
                Try(Check);
            };
            ((Button)panel.FindName("ResetTint")).Click+=delegate{Tint(normalStyle==2?Engine.DefaultDark:Engine.DefaultTint);};
            SetupReports(panel);
            SetupAppearance(panel);
            SetupScenes(panel);
        }

        bool editorsPrepared;

        // 首次进入控制台后利用本窗口的空闲时间准备编辑模板和输入上下文。不夺取焦点或切换输入法。
        void PrepareEditors()
        {
            if(editorsPrepared || quitting || !IsVisible || (page!=1 && page!=3))return;
            editorsPrepared=true;
            var panel=(Grid)Content;
            foreach(string field in new[]{"Subject","Details","Contact"})
            {
                var entry=(TextBox)panel.FindName(field);
                entry.ApplyTemplate();
                entry.Measure(new Size(370,double.PositiveInfinity));
            }
            try
            {
                var method=System.Windows.Input.InputMethod.Current;
                if(method!=null){var state=method.ImeState;}
            }
            catch(System.Runtime.InteropServices.COMException){/* 系统输入服务暂不可用时让文本框正常按需初始化。 */}
        }

        /// <summary>切换到编号 next 所指的面板，保留未提交的反馈并避免页外按键触发彩蛋，无返回值。</summary>
        void Navigate(int next)
        {
            ShowDisplayPlan(false);
            if(startEditor!=null) startEditor.Close();
            if(mediaChooser!=null) mediaChooser.Close();
            if(palette!=null && palette.Visibility==Visibility.Visible){OpenPalette(false);}
            int previous=page;
            page=next;
            if(page==3 && previous!=5 && !sending){RefreshReport();}
            if(page==5)
            {
                if(Engine.Logging && includeLog.IsChecked==true && diagnosticFile.Length>0)((TextBox)((Grid)Content).FindName("Report")).Text=diagnosticFile;
                else RefreshReport();
            }
            if(previous==5 && page!=5){((TextBox)((Grid)Content).FindName("Report")).Clear();}
            if(page==1 && !editorsPrepared)
            {
                Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ContextIdle,new Action(PrepareEditors));
            }
            sequence.Reset();
            UpdateAnimation();
            for(int i=0;i<pages.Length;i++)
            {
                pages[i].Visibility=i==page?Visibility.Visible:Visibility.Collapsed;
            }
            if(next==7)
            {
                ((ScrollViewer)pages[7]).ScrollToTop();
                var start=(Button)((Grid)Content).FindName("StartSettings");
                if(!start.Focus()){((CheckBox)((Grid)Content).FindName("Native")).Focus();}
            }
            else if(previous==7 && next==1){((Button)((Grid)Content).FindName("ShellLink")).Focus();}
            if(previous!=next && IsVisible && WindowState!=WindowState.Minimized &&
                SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast)
            {
                // 切换只移动当前页，卡片与内容同时进入，无需等待另一层窗口。
                PanelTheme.Slide(pages[next],next>previous?18:-18,0,AnimationRate(),true);
            }
            navigate.SetResourceReference(ContentControl.ContentProperty,page==1?"CBHome":"CBConsole");
            ShowPreview();
#if !MSIX
            if(page==1){UpdateLogin(null);}
#endif
            // 2026/12/29 10:37:50  Xy9peng  只有焦点随旧页面消失时才归还窗口，保留导航按钮的键盘焦点。
            var focused=System.Windows.Input.Keyboard.FocusedElement as UIElement;
            if(focused!=null && !focused.IsVisible && Window.GetWindow(focused)==this)
            {
                System.Windows.Input.Keyboard.ClearFocus();
                Focus();
            }
        }

        /// <summary>将 RGB 色值 value 同步到预览、已创建的每屏画刷和偏好，重检渲染路径，无返回值。</summary>
        void Tint(uint value)
        {
            if(normalStyle==2){Engine.DarkTint=value;}
            else{Engine.Tint=value;}
            foreach(var view in screens)
            {
                if(view.profile==Engine.Editing){view.gaps.SetColor(Engine.ColorValue(Engine.Material(view.style)));}
            }
            DelaySave();
            Try(Check);
        }

        readonly System.Collections.Generic.List<FeedbackFile> feedbackFiles=new System.Collections.Generic.List<FeedbackFile>();
        bool addingFile;

        void SetupAttachments(Grid panel)
        {
            var area=pages[3];
            var zone=(Border)panel.FindName("DropArea");
            var normal=zone.BorderBrush;
            area.AllowDrop=true;
            DragEventHandler over=delegate(object sender,DragEventArgs e)
            {
                try
                {
                    if(!FeedbackFile.CanRead(e.Data)) return;
                    e.Effects=!sending && !addingFile && (e.AllowedEffects&DragDropEffects.Copy)!=0?
                        DragDropEffects.Copy:DragDropEffects.None;
                    zone.BorderBrush=e.Effects==DragDropEffects.Copy?Brushes.DodgerBlue:normal;
                    e.Handled=true;
                }
                catch(Exception error){Diagnostics.Trace(Step.Attach,0,0,error);}
            };
            area.PreviewDragEnter+=over;
            area.PreviewDragOver+=over;
            area.PreviewDragLeave+=delegate{zone.BorderBrush=normal;};
            area.PreviewDrop+=delegate(object sender,DragEventArgs e)
            {
                zone.BorderBrush=normal;
                if((e.AllowedEffects&DragDropEffects.Copy)==0 || !AddFrom(panel,e.Data)) return;
                e.Effects=DragDropEffects.Copy;
                e.Handled=true;
            };
            ((Button)panel.FindName("Attach")).Click+=delegate
            {
                var picker=new Microsoft.Win32.OpenFileDialog{Title=Locale.Text("Attach"),Multiselect=true,
                    Filter="PNG, JPG, BMP, TXT, LOG|*.png;*.jpg;*.jpeg;*.bmp;*.txt;*.log"};
                if(picker.ShowDialog(this)==true) AddFrom(panel,new DataObject(DataFormats.FileDrop,picker.FileNames));
            };
            // 仅在用户于反馈页主动粘贴时取数据。普通文字仍按文本框原有方式处理。
            PreviewKeyDown+=delegate(object sender,System.Windows.Input.KeyEventArgs e)
            {
                if(page!=3 || sending || addingFile) return;
                var mods=System.Windows.Input.Keyboard.Modifiers;
                if((e.Key==System.Windows.Input.Key.V && mods==System.Windows.Input.ModifierKeys.Control) ||
                    (e.Key==System.Windows.Input.Key.Insert && mods==System.Windows.Input.ModifierKeys.Shift))
                {
                    try {e.Handled=AddFrom(panel,Clipboard.GetDataObject());}
                    catch(Exception error){AttachmentProblem(panel,error);}
                }
            };
            DataObject.AddPastingHandler(area,delegate(object sender,DataObjectPastingEventArgs e)
            {
                if(!e.IsDragDrop && AddFrom(panel,e.SourceDataObject)) e.CancelCommand();
            });
        }

        void AttachmentProblem(Grid panel,Exception error)
        {
            if(error!=null) Diagnostics.Trace(Step.Attach,0,0,error);
            var hint=(TextBlock)panel.FindName("AttachmentError");
            hint.SetResourceReference(TextBlock.TextProperty,"CBFileError");
            hint.Visibility=Visibility.Visible;
        }

        bool AddFrom(Grid panel,IDataObject data)
        {
            try
            {
                if(sending || addingFile || !FeedbackFile.CanRead(data)) return false;
                int remaining=FeedbackFile.MaxBytes;
                foreach(var file in feedbackFiles)remaining-=file.Bytes.Length;
                var read=FeedbackFile.Prepare(data,FeedbackFile.MaxCount-feedbackFiles.Count,remaining);
                AddFiles(panel,read);
            }
            catch(Exception error){AttachmentProblem(panel,error);}
            return true;
        }

        async void AddFiles(Grid panel,Func<FeedbackFile[]> read)
        {
            addingFile=true;
            var list=(StackPanel)panel.FindName("AttachmentList");
            var attach=(Button)panel.FindName("Attach");
            var submit=(Button)panel.FindName("Submit");
            list.IsEnabled=attach.IsEnabled=submit.IsEnabled=false;
            ((TextBlock)panel.FindName("SendState")).Text="…";
            ((TextBlock)panel.FindName("AttachmentError")).Visibility=Visibility.Collapsed;
            var watch=Stopwatch.StartNew();
            try
            {
                var added=await Task.Run(read);
                if(!FeedbackFile.Fits(feedbackFiles,added)) throw new System.IO.InvalidDataException();
                feedbackFiles.AddRange(added);
                ShowAttachments(panel);
                Diagnostics.Trace(Step.Attach,watch.ElapsedMilliseconds,0);
            }
            catch(Exception error)
            {
                Diagnostics.Trace(Step.Attach,watch.ElapsedMilliseconds,0,error);
                AttachmentProblem(panel,null);
            }
            finally
            {
                addingFile=false;
                ((TextBlock)panel.FindName("SendState")).Text="";
                list.IsEnabled=attach.IsEnabled=submit.IsEnabled=true;
            }
        }

        void ShowAttachments(Grid panel)
        {
            var list=(StackPanel)panel.FindName("AttachmentList");
            list.Children.Clear();
            ((TextBlock)panel.FindName("AttachmentError")).Visibility=Visibility.Collapsed;
            ((TextBlock)panel.FindName("SendState")).Text="";
            foreach(var file in feedbackFiles)
            {
                var row=new DockPanel{Margin=new Thickness(0,6,0,0)};
                var remove=new Button{Content="×",FontSize=16,Padding=new Thickness(8,3,8,3)};
                HelpTips.Set(remove,"RemoveFile");
                remove.SetResourceReference(System.Windows.Automation.AutomationProperties.NameProperty,"CBRemoveFile");
                remove.Click+=delegate{feedbackFiles.Remove(file);ShowAttachments(panel);};
                DockPanel.SetDock(remove,Dock.Right);
                row.Children.Add(remove);
                if(file.Thumbnail!=null) row.Children.Add(new Image{Source=file.Thumbnail,Width=44,Height=36});
                var size=new TextBlock{Text=((file.Bytes.Length+1023)/1024)+" KB",FontSize=14,Margin=new Thickness(4),
                    VerticalAlignment=VerticalAlignment.Center};
                DockPanel.SetDock(size,Dock.Right);
                row.Children.Add(size);
                row.Children.Add(new TextBlock{Text=file.Name,TextTrimming=TextTrimming.CharacterEllipsis,FontSize=14,
                    VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(5,0,0,0)});
                list.Children.Add(row);
            }
        }

        /// <summary>从 panel 收集用户填写的表单。提交期间仍能滚动和预览，仅在确认送达且内容未变时清空草稿，无返回值。</summary>
        async void SendFeedback(Grid panel)
        {
            if(sending || addingFile || downloading || quitting){return;}
            int type=0;
            for(int i=1;i<4;i++)
            {
                if(((RadioButton)panel.FindName("Kind"+i)).IsChecked==true){type=i;}
            }
            var title=(TextBox)panel.FindName("Subject");
            var body=(TextBox)panel.FindName("Details");
            var contact=(TextBox)panel.FindName("Contact");
            var state=(TextBlock)panel.FindName("SendState");
            string payload=Feedback.Encode(type,title.Text,body.Text,contact.Text,Forms.Application.ProductVersion);
            if(payload==null)
            {
                state.SetResourceReference(TextBlock.TextProperty,"CBIncomplete");
                return;
            }
            var trace=new NetTrace();
            string endpoint=Feedback.Endpoint();
            if(endpoint==null)
            {
                trace.Mark(NetPoint.Form);
                trace.Finish(false,NetPoint.MissingService);
                state.SetResourceReference(TextBlock.TextProperty,"CBNoService");
                return;
            }
            var files=feedbackFiles.ToArray();
            if(includeLog.IsChecked==true && diagnosticFile.Length==0)RefreshReport(true);
            string detail=includeLog.IsChecked==true && Engine.Logging?diagnosticFile:"";
            if(includeLog.IsChecked==true && detail.Length==0)
            {
                trace.Mark(NetPoint.Form);
                trace.Finish(false,NetPoint.NoSnapshot);
                state.SetResourceReference(TextBlock.TextProperty,"CBNoRecentLog");
                return;
            }
            bool attached=files.Length!=0 || detail.Length!=0;
            trace.Mark(NetPoint.Form);
            var submit=(Button)panel.FindName("Submit");
            var progress=(ProgressBar)panel.FindName("SendProgress");
            var stop=new System.Threading.CancellationTokenSource();
            cancelFeedback=stop;
            sending=true;
            // 只锁定附件增删。正文仍可选择和修改，提交成功也不覆盖新的输入。
            ((Border)panel.FindName("DropArea")).IsEnabled=false;
            progress.Visibility=Visibility.Visible;
            submit.SetResourceReference(ContentControl.ContentProperty,"CBCancelSend");
            HelpTips.Set(submit,"CancelSendHint");
            state.SetResourceReference(TextBlock.TextProperty,"CBSending");
            string originalTitle=title.Text,originalBody=body.Text,originalContact=contact.Text;
            bool ok=false;
            var attempt=new FeedbackAttempt();
            bool cancelled=false;
            try
            {
                ok=await Feedback.SendOnce(token=>Feedback.Post(endpoint,
                    Feedback.IncludeFiles(payload,files,detail),attached,false,token,attempt),stop,
                    files.Length>0?105000:attached?45000:28000,trace);
            }
            catch(Exception error){trace.Finish(false);TaskbarGuard.Log("feedback transport",error);}
            finally
            {
                cancelled=feedbackCancelled;
                feedbackCancelled=false;
                sending=false;
                cancelFeedback=null;
                stop.Cancel();
                stop.Dispose();
                progress.Visibility=Visibility.Collapsed;
                ((Border)panel.FindName("DropArea")).IsEnabled=true;
                submit.SetResourceReference(ContentControl.ContentProperty,"CBSubmit");
                HelpTips.Set(submit,"FeedbackPrivacy");
            }
            if(quitting){return;}
            if(ok && originalTitle==title.Text && originalBody==body.Text && originalContact==contact.Text &&
                ((RadioButton)panel.FindName("Kind"+type)).IsChecked==true && detail==(includeLog.IsChecked==true?diagnosticFile:""))
            {
                title.Clear();
                body.Clear();
                contact.Clear();
                feedbackFiles.Clear();
                ShowAttachments(panel);
                includeLog.IsChecked=Engine.Logging;
                RefreshReport();
            }
            state.SetResourceReference(TextBlock.TextProperty,ok?"CBSent":cancelled?"CBUploadCancelled":"CB"+attempt.Status);
        }
    }
}
