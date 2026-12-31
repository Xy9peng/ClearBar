// 2026/12/30 16:07:00  Xy9peng  四项前景颜色分别绑定到当前编辑屏幕。
// 2026/12/30 14:58:00  Xy9peng  液态玻璃关闭系统模糊，窗口后方独立合成。高对比度、关闭透明或硬件加速时保留实色。
// 2026/12/30 14:35:00  Xy9peng  第三项主题沿用系统底板，切换仅刷新面板并延时保存。
// 2026/12/29 17:20:05  Xy9peng  硬件加速只更改面板绘制，切换时保留当前任务栏和播放状态。
// 2026/12/29 16:10:09  Xy9peng  单独保存并即时应用系统图标选色，不覆盖文字偏好。
// 2026/12/28 13:50:42  Xy9peng  复用背板与卡片折射结果，切页和按压动画跟随面板所在屏幕的刷新率。
// 2026/12/28 12:52:10  Xy9peng  切换编辑屏幕时只回填颜色与媒体基底。
// 2026/12/25 12:04:31  Xy9peng  玻璃切换只改变材质与反光，不改变卡片和控件几何尺寸。
// 2026/12/24 14:09:53  Xy9peng  面板玻璃高光、六种模式交互、取色器和无障碍动画。
using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace ClearBar
{
    internal sealed partial class App
    {
        Grid palette;
        Slider hue;
        TextBox hex;
        Canvas spectrum;
        double saturation,brightness;
        uint chosen;
        bool painting;
        bool darkPicker;
        bool syncingBase;

        void ShowUntintedPreview(Grid panel,bool active)
        {
            WindowSettings.ShowUntintedPreview(panel,active,normalStyle==Engine.Split);
        }

        /// <summary>把 rgb 转成 WPF 不透明颜色，不改变偏好。</summary>
        static Color Rgb(uint rgb)
        {
            return Color.FromRgb((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb);
        }

        /// <summary>根据色调 h、饱和度 s、明度 v 返回 24 位 RGB，输入来自选色面板。无副作用。</summary>
        internal static uint Hsv(double h,double s,double v)
        {
            double chroma=s*v;
            double sector=h/60.0;
            double mid=chroma*(1-Math.Abs(sector%2-1));
            double a=0,b=0,c=0;
            switch((int)sector%6)
            {
                case 0:a=chroma;b=mid;break;
                case 1:a=mid;b=chroma;break;
                case 2:b=chroma;c=mid;break;
                case 3:b=mid;c=chroma;break;
                case 4:a=mid;c=chroma;break;
                default:a=chroma;c=mid;break;
            }
            double min=v-chroma;
            return ((uint)Math.Round((a+min)*255)<<16)|((uint)Math.Round((b+min)*255)<<8)|(uint)Math.Round((c+min)*255);
        }

        /// <summary>让光谱、色样与十六进制框反映当前选择。writeText 为假时保留输入位置，不落盘。</summary>
        void PaintChoice(bool writeText)
        {
            var panel=(Grid)Content;
            spectrum.Background=new SolidColorBrush(Rgb(Hsv(hue.Value,1,1)));
            var dotView=(FrameworkElement)panel.FindName("Marker");
            Canvas.SetLeft(dotView,Math.Max(0,Math.Min(311,327*saturation-8)));
            Canvas.SetTop(dotView,Math.Max(0,Math.Min(141,157*(1-brightness)-8)));
            ((Border)panel.FindName("SelectedSwatch")).Background=new SolidColorBrush(Rgb(chosen));
            if(writeText)
            {
                painting=true;
                hex.Text="#"+chosen.ToString("X6");
                painting=false;
            }
            ((Button)panel.FindName("AcceptTint")).IsEnabled=true;
            hex.BorderBrush=Brushes.LightSteelBlue;
        }

        /// <summary>从色样 rgb 还原光谱，update 决定是否覆盖编辑框，不更改任务栏。</summary>
        void SelectColor(uint rgb,bool update)
        {
            chosen=rgb&0xffffff;
            var color=System.Drawing.Color.FromArgb(unchecked((int)(chosen|0xff000000)));
            int top=Math.Max((int)color.R,Math.Max(color.G,color.B));
            int bottom=Math.Min((int)color.R,Math.Min(color.G,color.B));
            painting=true;
            if(top!=bottom){hue.Value=color.GetHue();}
            brightness=top/255.0;
            saturation=top==0?0:1-bottom/(double)top;
            painting=false;
            PaintChoice(update);
        }

        /// <summary>用光谱内的坐标 pos 更新待确认的颜色，不访问屏幕。</summary>
        void PickSpectrum(Point pos)
        {
            saturation=Math.Min(1,Math.Max(0,pos.X/spectrum.ActualWidth));
            brightness=1-Math.Min(1,Math.Max(0,pos.Y/spectrum.ActualHeight));
            chosen=Hsv(hue.Value,saturation,brightness);
            PaintChoice(true);
        }

        /// <summary>在用户松开吸管时读取光标 point 的物理位置，成功返回真。</summary>
        [DllImport("user32.dll")]
        static extern bool GetPhysicalCursorPos(out System.Drawing.Point point);
        /// <summary>为 window 取得临时绘图上下文，零表示桌面；调用方负责释放。</summary>
        [DllImport("user32.dll")]
        static extern IntPtr GetDC(IntPtr window);
        /// <summary>释放 window 对应的 dc，返回非零表示成功。</summary>
        [DllImport("user32.dll")]
        static extern int ReleaseDC(IntPtr window,IntPtr dc);
        /// <summary>读取 dc 上 x、y 的单个颜色，失败返回无效值。</summary>
        [DllImport("gdi32.dll")]
        static extern uint GetPixel(IntPtr dc,int x,int y);

        /// <summary>只在用户按住吸管并松开时取一个像素，不缓存屏幕、不监听全局输入。</summary>
        void PickPixel()
        {
            System.Drawing.Point pt;
            if(!GetPhysicalCursorPos(out pt)){return;}
            IntPtr dc=GetDC(IntPtr.Zero);
            if(dc==IntPtr.Zero){return;}
            try
            {
                uint pixel=GetPixel(dc,pt.X,pt.Y);
                if(pixel!=0xffffffff){SelectColor(((pixel&255)<<16)|(pixel&0xff00)|(pixel>>16),true);}
            }
            finally{ReleaseDC(IntPtr.Zero,dc);}
        }

        /// <summary>按 open 控制取色卡并隔离底层输入；关闭时丢弃未确认的临时色值。</summary>
        void OpenPalette(bool open)
        {
            if(!open && Mouse.Captured!=null && palette.IsMouseCaptureWithin){Mouse.Capture(null);}
            palette.Visibility=open?Visibility.Visible:Visibility.Collapsed;
            face.IsEnabled=!open;
            if(!open){Focus();return;}
            darkPicker=normalStyle==2;
            ((TextBlock)((Grid)Content).FindName("PickerTitle")).Text=Locale.Text(darkPicker?"DarkColor":"Color");
            SelectColor(darkPicker?Engine.DarkTint:Engine.Tint,true);
            EnterPage(palette,16);
            hex.Focus();
        }

        /// <summary>绑定 panel 的色板与吸管。输入无效时禁用确认，取消不改变已应用颜色。</summary>
        void SetupPalette(Grid panel)
        {
            palette=(Grid)panel.FindName("Palette");
            hex=(TextBox)panel.FindName("HexValue");
            spectrum=(Canvas)panel.FindName("Spectrum");
            hue=(Slider)panel.FindName("Hue");
            ((Button)panel.FindName("PickTint")).Click+=delegate{OpenPalette(true);};
            ((Button)panel.FindName("Discard")).Click+=delegate{OpenPalette(false);};
            ((Button)panel.FindName("AcceptTint")).Click+=delegate
            {
                OpenPalette(false);
                if(darkPicker==(normalStyle==2)){Tint(chosen);}
            };
            PreviewKeyDown+=delegate(object sender,KeyEventArgs args)
            {
                if(palette.Visibility==Visibility.Visible && args.Key==Key.Escape)
                {
                    args.Handled=true;
                    OpenPalette(false);
                }
            };
            var presets=(UniformGrid)panel.FindName("Presets");
            foreach(uint rgb in new uint[]{0x101318,0x264363,0x267784,0x1774DB,0x764BD4,0xDD627E,0xF3B359,0xFFFFFF})
            {
                var item=new Button{Background=new SolidColorBrush(Rgb(rgb)),
                    Width=28,Height=28,Padding=new Thickness(0)};
                HelpTips.Show(item,"#"+rgb.ToString("X6"));
                item.Click+=delegate{SelectColor(rgb,true);};
                presets.Children.Add(item);
            }
            hex.TextChanged+=delegate
            {
                if(painting){return;}
                string value=hex.Text.Trim();
                if(value.StartsWith("#")){value=value.Substring(1);}
                uint color;
                if(value.Length==6 && uint.TryParse(value,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out color))
                {
                    SelectColor(color,false);
                }
                else
                {
                    hex.BorderBrush=Brushes.IndianRed;
                    ((Button)panel.FindName("AcceptTint")).IsEnabled=false;
                }
            };
            hue.ValueChanged+=delegate
            {
                if(painting){return;}
                chosen=Hsv(hue.Value,saturation,brightness);
                PaintChoice(true);
            };
            spectrum.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs args)
            {
                spectrum.CaptureMouse();
                PickSpectrum(args.GetPosition(spectrum));
            };
            spectrum.MouseMove+=delegate(object sender,MouseEventArgs args)
            {
                if(spectrum.IsMouseCaptured){PickSpectrum(args.GetPosition(spectrum));}
            };
            spectrum.MouseLeftButtonUp+=delegate{spectrum.ReleaseMouseCapture();};
            var dropper=(Button)panel.FindName("Dropper");
            dropper.PreviewMouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs args)
            {
                args.Handled=true;
                dropper.CaptureMouse();
            };
            dropper.PreviewMouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs args)
            {
                if(!dropper.IsMouseCaptured){return;}
                args.Handled=true;
                dropper.ReleaseMouseCapture();
                PickPixel();
            };
        }

        readonly PanelComposition composition=new PanelComposition();
        bool safePanel;
        System.Threading.EventWaitHandle safeRequest;

        // 只改变本次进程的控制面板。硬件加速偏好和各屏任务栏均保留。
        void UseSafePanel()
        {
            if(quitting || safePanel)return;
            safePanel=true;
            SetBackdrop(Controller);
            var panel=(Grid)Content;
            var source=System.Windows.Interop.HwndSource.FromHwnd(Controller);
            if(source!=null && !source.IsDisposed && source.CompositionTarget!=null)
                source.CompositionTarget.RenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
            PanelTheme.Adjust(panel,Engine.Look,false,Engine.PanelLevel(Engine.Look));
            panel.InvalidateMeasure();
            panel.InvalidateVisual();
            Diagnostics.Mark(DesktopEvent.SafePanel);
        }

        // WPF 窗口钩子中只作标记，在消息返回后再撤销面板材质，避免重入。
        void LoseFrame(DesktopEvent reason)
        {
            if(!composition.Lost())return;
            glass=false;
            Diagnostics.Mark(reason);
            Dispatcher.BeginInvoke(new Action(delegate
            {
                if(quitting || !composition.Pending)return;
                ReleasePanelGlass();
                PanelTheme.Adjust((Grid)Content,Engine.Look,false,Engine.PanelLevel(Engine.Look));
                InvalidateVisual();
            }));
        }

        void RetryFrame()
        {
            if(quitting || safePanel || !composition.Due())return;
            var hwnd=Controller;
            var source=System.Windows.Interop.HwndSource.FromHwnd(hwnd);
            if(source==null || source.IsDisposed || source.CompositionTarget==null)return;
            if(!composition.Recovered(PanelComposition.Extend(hwnd)))return;
            var chrome=System.Windows.Shell.WindowChrome.GetWindowChrome(this);
            if(chrome!=null && chrome.GlassFrameThickness.Left==0)chrome.GlassFrameThickness=new Thickness(-1);
            source.CompositionTarget.BackgroundColor=Colors.Transparent;
            SetBackdrop(hwnd);
            if(composition.Pending)return;
            Diagnostics.Mark(DesktopEvent.FrameBack);
            PanelTheme.Adjust((Grid)Content,Engine.Look,glass,Engine.PanelLevel(Engine.Look));
        }

        // 2026/12/29 14:17:08  Xy9peng  两个面板主题共用系统底色，无需单独取景、定位或等待窗口移动。
        // 2026/12/29 14:53:04  Xy9peng  拟态使用实色底板，切换时也关闭系统的桌面亚克力。
        /// <summary>根据当前主题和系统透明选项设置 hwnd 的系统底板，更新本窗口可用的透明能力。</summary>
        void SetBackdrop(IntPtr hwnd)
        {
            bool liquid=Engine.Look==PanelLook.Liquid;
            int type=safePanel || SystemParameters.HighContrast || Engine.SoftTheme || liquid?1:3;
            glass=false;
            int hr=hwnd==IntPtr.Zero || composition.Pending?-1:DwmSetWindowAttribute(hwnd,38,ref type,4);
            if(hr==PanelComposition.Disabled)LoseFrame(DesktopEvent.AttributeLost);
            if(safePanel || hr!=0 ||
                SystemParameters.HighContrast || Engine.SoftTheme || (liquid && !Engine.HardwareAcceleration))
            {
                ReleasePanelGlass();
                return;
            }
            try
            {
                glass=!object.Equals(Microsoft.Win32.Registry.GetValue(
                    @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","EnableTransparency",1),0);
            }
            catch(System.Security.SecurityException){}
            catch(UnauthorizedAccessException){}
            catch(System.IO.IOException){}
            if(!liquid || !glass){ReleasePanelGlass();}
            else{SyncPanelGlass(hwnd);}
        }

        PanelBackdrop panelGlass;

        /// <summary>按面板 hwnd 的实际可见区域调整实时折射。隐藏、最小化、零透光或节日首页暂停，异常时还原为中性实色。</summary>
        void SyncPanelGlass(IntPtr hwnd)
        {
            if(exitStarted || !glass || Engine.Look!=PanelLook.Liquid){return;}
            try
            {
                if(!IsVisible || WindowState==WindowState.Minimized || Engine.GlassTransparency==0 || (page==0 && sky!=null))
                {
                    if(panelGlass!=null){panelGlass.Hide();}
                    return;
                }
                if(panelGlass==null){panelGlass=new PanelBackdrop();}
                panelGlass.Sync(hwnd);
            }
            catch(Exception error)
            {
                glass=false;
                ReleasePanelGlass();
                PanelTheme.Adjust((Grid)Content,Engine.Look,false,Engine.GlassTransparency);
                TaskbarGuard.Log("panel glass",error);
            }
        }

        /// <summary>切换到其他材质或退出时销毁自有背景窗口，避免在桌面遗留画面。</summary>
        void ReleasePanelGlass()
        {
            if(panelGlass==null){return;}
            try{panelGlass.Dispose();}
            catch(Exception error){TaskbarGuard.Log("panel glass cleanup",error);}
            finally{panelGlass=null;}
        }

        /// <summary>将颜色选项绑定到当前编辑屏幕。切屏回填时不写偏好，只响应用户的有效选择。</summary>
        void BindInk(Grid panel,string name,int mode,Action<int> save)
        {
            var box=(ComboBox)panel.FindName(name);
            box.SelectedIndex=mode;
            box.SelectionChanged+=delegate
            {
                if(syncDisplay || box.SelectedIndex<0){return;}
                save(box.SelectedIndex);
                DelaySave();
                Try(Check);
            };
        }

        /// <summary>配置 panel 上的文字及材质偏好和局部按压反馈，仅在用户操作时写入设置。</summary>
        void SetupAppearance(Grid panel)
        {
            SetupPalette(panel);
            var mediaBase=(ComboBox)panel.FindName("MediaBase");
            mediaBase.SelectionChanged+=delegate
            {
                if(syncingBase || mediaBase.SelectedIndex<0 || !Engine.IsMedia(normalStyle)){return;}
                if(normalStyle==Engine.Picture){Engine.PictureGlass=mediaBase.SelectedIndex==1;}
                else{Engine.MotionGlass=mediaBase.SelectedIndex==1;}
                DelaySave();
                Try(Check);
            };
            BindInk(panel,"Letters",Engine.LetterMode,value=>Engine.LetterMode=value);
            BindInk(panel,"SystemIcons",Engine.IconMode,value=>Engine.IconMode=value);
            BindInk(panel,"InputIndicator",Engine.Editing.InputMode,value=>Engine.Editing.InputMode=value);
            BindInk(panel,"TrayArrow",Engine.Editing.ArrowMode,value=>Engine.Editing.ArrowMode=value);
            var acceleration=(CheckBox)panel.FindName("HardwareAcceleration");
            acceleration.IsChecked=Engine.HardwareAcceleration;
            acceleration.Click+=delegate
            {
                Diagnostics.Mark(DesktopEvent.Acceleration);
                bool wasSafe=safePanel;
                safePanel=false;
                PanelTheme.SetAcceleration(acceleration.IsChecked==true,this);
                if(wasSafe || Engine.Look==PanelLook.Liquid)
                {
                    if(wasSafe)composition.Lost();
                    SetBackdrop(Controller);
                    PanelTheme.Adjust(panel,Engine.Look,glass,Engine.PanelLevel(Engine.Look));
                }
                DelaySave();
            };
            var theme=(ComboBox)panel.FindName("ThemeChoice");
            theme.SelectedIndex=(int)Engine.Look;
            PanelTheme.Apply(panel,Engine.Look,glass);
            theme.SelectionChanged+=delegate
            {
                // 语言刷新期间可能暂时没有选中项，不能把它当成用户切回简洁。
                if(theme.SelectedIndex<0 || (int)Engine.Look==theme.SelectedIndex){return;}
                Diagnostics.Mark(DesktopEvent.PanelTheme);
                Engine.Look=(PanelLook)theme.SelectedIndex;
                SetBackdrop(Controller);
                PanelTheme.Apply(panel,Engine.Look,glass);
                UpdateHeader(panel);
                DelaySave();
            };
        }

        /// <summary>按面板所在显示器返回动画目标频率，窗口未创建时用 60。只在交互开始时查询位置。</summary>
        int AnimationRate()
        {
            IntPtr monitor=DisplayTarget.MonitorFromWindow(Controller,2);
            foreach(var screen in screens)
            {
                if(screen.target.Monitor==monitor){return PanelTheme.TransitionRate(screen.target.Refresh);}
            }
            return 60;
        }

        /// <summary>由相对位移 x、y 滑入 element。使用合成动画，不修改布局或启动常驻计时器。</summary>
        void EnterPage(FrameworkElement element,double x,double y=0)
        {
            if(!SystemParameters.ClientAreaAnimation || SystemParameters.HighContrast){return;}
            PanelTheme.Slide(element,x,y,AnimationRate());
        }
    }
}
