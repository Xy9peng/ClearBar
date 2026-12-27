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
using System.Windows.Media.Animation;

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
            EnterPage(palette,1);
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

        // 2026/12/24 14:59:15  Xy9peng  以应用内部的渐变曲面作为玻璃背板，卡片按圆角法线折射。
        Grid liquidScene;
        Border[] lenses;
        bool liquidPending;
        readonly RadialGradientBrush glint=new RadialGradientBrush(Colors.White,Color.FromArgb(45,255,255,255))
        {
            Center=new Point(.18,.04),GradientOrigin=new Point(.18,.04),RadiusX=.86,RadiusY=.55
        };

        /// <summary>在 panel 内切换玻璃状态 enabled。关闭时释放折射图，并恢复 XAML 原始材质。</summary>
        void ApplyLiquid(Grid panel,bool enabled)
        {
            if(liquidScene==null){return;}
            liquidScene.Opacity=.91-Engine.PanelTransparency*.004;
            if(enabled==(liquidScene.Visibility==Visibility.Visible)){return;}
            Tag=enabled?"liquid":null;
            liquidScene.Visibility=enabled?Visibility.Visible:Visibility.Collapsed;
            ((Border)panel.FindName("Veil")).Opacity=enabled?.14:1;
            foreach(Border plate in lenses)
            {
                if(enabled)
                {
                    plate.BorderBrush=glint;
                }
                else
                {
                    var old=(object[])plate.Tag;
                    plate.Background=(Brush)old[0];
                    plate.BorderBrush=(Brush)old[1];
                    plate.BorderThickness=(Thickness)old[2];
                    plate.CornerRadius=(CornerRadius)old[3];
                }
            }
            QueueRefraction();
        }

        /// <summary>仅在界面可见且布局改变时合并重绘请求。隐藏到托盘后停止，不读取桌面。</summary>
        void QueueRefraction()
        {
            if(liquidPending || !liquidScene.IsVisible){return;}
            liquidPending=true;
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,new Action(delegate
            {
                liquidPending=false;
                if(!liquidScene.IsVisible){return;}
                int w=(int)Math.Ceiling(liquidScene.ActualWidth),h=(int)Math.Ceiling(liquidScene.ActualHeight);
                if(w<1 || h<1 || w>520 || h>900){return;}
                try
                {
                    // 使用内部光源的位图快照。面板、文字、用户媒体与桌面均不在取样树内。
                    var map=new System.Windows.Media.Imaging.RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
                    var source=new DrawingVisual();
                    using(var dc=source.RenderOpen())
                    {
                        dc.DrawRectangle(new VisualBrush(liquidScene),null,new Rect(-1,-1,w+2,h+2));
                    }
                    // 软化内部色带，外部曲线保持锐利，文字和控件不参加模糊。
                    source.Effect=new System.Windows.Media.Effects.BlurEffect{Radius=14};
                    map.Render(source);
                    int[] pixels=new int[w*h];
                    map.CopyPixels(pixels,w*4,0);
                    foreach(Border plate in lenses)
                    {
                        if(!plate.IsVisible){continue;}
                        Point origin=plate.TranslatePoint(new Point(),liquidScene);
                        plate.Background=Refract(pixels,w,h,(int)Math.Round(origin.Y),
                            (int)Math.Round(plate.ActualWidth),(int)Math.Round(plate.ActualHeight));
                    }
                }
                catch(Exception error){TaskbarGuard.Log("panel glass",error);}
            }));
        }

        /// <summary>对宽 w 高 h 的背板 pixels 采样。卡片自 top 起，大小为 width、height。返回冻结画刷，不修改输入。</summary>
        static Brush Refract(int[] pixels,int w,int h,int top,int width,int height)
        {
            if(width<48 || height<48){return Brushes.White;}
            int[] output=new int[width*height];
            int left=(w-width)/2;
            for(int y=0;y<height;y++)
            {
                for(int x=0;x<width;x++)
                {
                    // 圆角矩形的边界法线。内部为均匀透射区，仅弯曲的窄边缘移动采样位置。
                    double nx=x<24?x-24:x>=width-24?x-width+25:0;
                    double ny=y<24?y-24:y>=height-24?y-height+25:0;
                    double length=Math.Sqrt(nx*nx+ny*ny);
                    double depth=Math.Max(0,24-length);
                    double bend=Math.Max(0,1-depth/13);
                    double shift=bend*bend*18/Math.Max(1,length);
                    int sx=Math.Max(0,Math.Min(w-1,left+x-(int)Math.Round(nx*shift)));
                    int sy=Math.Max(0,Math.Min(h-1,top+y-(int)Math.Round(ny*shift)));
                    int p=pixels[sy*w+sx];
                    // 入射角控制透射率和两道相对的反光。只处理底材，前景字体保持原始分辨率。
                    double angle=(nx*.55+ny*.84)/Math.Max(1,length);
                    double light=Math.Max(0,1-depth/3)*Math.Abs(angle);
                    double clear=.18+.64*bend*bend;
                    double shade=1-.075*Math.Max(0,1-Math.Abs(depth-4)/4)*(.6+.4*angle);
                    double gain=clear*(1-light)*shade*255/Math.Max(1,(int)((uint)p>>24));
                    double white=255*(light+(1-light)*(1-clear)*shade);
                    int r=Math.Min(255,(int)(((p>>16)&255)*gain+white));
                    int g=Math.Min(255,(int)(((p>>8)&255)*gain+white));
                    int b=Math.Min(255,(int)((p&255)*gain+white));
                    int alpha=(int)(212+40*bend);
                    output[y*width+x]=(alpha<<24)|(r<<16)|(g<<8)|b;
                }
            }
            var source=System.Windows.Media.Imaging.BitmapSource.Create(width,height,96,96,PixelFormats.Bgra32,null,output,width*4);
            source.Freeze();
            var brush=new ImageBrush(source){Stretch=Stretch.Fill};
            brush.Freeze();
            return brush;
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
            var letters=(ComboBox)panel.FindName("Letters");
            letters.SelectedIndex=Engine.LetterMode;
            letters.SelectionChanged+=delegate
            {
                if(letters.SelectedIndex<0){return;}
                Engine.LetterMode=letters.SelectedIndex;
                DelaySave();
                Try(Check);
            };
            var clear=(CheckBox)panel.FindName("GlassMode");
            clear.IsChecked=Engine.ClearGlass;
            liquidScene=(Grid)panel.FindName("LiquidScene");
            string[] names={"ModeCard","StyleCard","HomeNews","ConsoleCard","AboutPage","FeedbackPage","LogPage","NewsPage","NoticesPage"};
            lenses=new Border[names.Length];
            for(int i=0;i<names.Length;i++)
            {
                var plate=(Border)panel.FindName(names[i]);
                lenses[i]=plate;
                plate.Tag=new object[]{plate.Background,plate.BorderBrush,plate.BorderThickness,plate.CornerRadius};
                plate.SizeChanged+=delegate{QueueRefraction();};
                plate.IsVisibleChanged+=delegate{QueueRefraction();};
                plate.MouseMove+=delegate(object sender,MouseEventArgs args)
                {
                    if(!liquidScene.IsVisible || !SystemParameters.ClientAreaAnimation){return;}
                    Point p=args.GetPosition(plate);
                    Point focus=new Point(p.X/plate.ActualWidth,p.Y/plate.ActualHeight);
                    if((glint.Center-focus).LengthSquared>.0009){glint.GradientOrigin=glint.Center=focus;}
                };
            }
            liquidScene.SizeChanged+=delegate{QueueRefraction();};
            liquidScene.IsVisibleChanged+=delegate{QueueRefraction();};
            ApplyLiquid(panel,Engine.ClearGlass && !SystemParameters.HighContrast);
            clear.Click+=delegate
            {
                Engine.ClearGlass=clear.IsChecked==true;
                DelaySave();
            };
            AddHandler(ButtonBase.ClickEvent,new RoutedEventHandler(delegate(object sender,RoutedEventArgs args)
            {
                var control=args.OriginalSource as ButtonBase;
                if(!(control is Button || control is RadioButton || control is CheckBox) ||
                    !control.IsVisible || !SystemParameters.ClientAreaAnimation || SystemParameters.HighContrast){return;}
                var zoom=new ScaleTransform();
                control.RenderTransformOrigin=new Point(.5,.5);
                control.RenderTransform=zoom;
                var pop=new DoubleAnimation(.94,1,TimeSpan.FromMilliseconds(205))
                    {EasingFunction=new BackEase{Amplitude=.65,EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};
                zoom.BeginAnimation(ScaleTransform.ScaleXProperty,pop);
                zoom.BeginAnimation(ScaleTransform.ScaleYProperty,pop);
            }),true);
        }

        /// <summary>对 element 播放 direction 所指的短距离滑入与渐显。关闭系统动画时立即展示。</summary>
        static void EnterPage(FrameworkElement element,int direction)
        {
            if(!SystemParameters.ClientAreaAnimation || SystemParameters.HighContrast){return;}
            var move=new TranslateTransform();
            element.RenderTransform=move;
            var enter=new DoubleAnimation(direction*18,0,TimeSpan.FromMilliseconds(196))
                {EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};
            move.BeginAnimation(TranslateTransform.XProperty,enter);
            element.BeginAnimation(OpacityProperty,new DoubleAnimation(.35,1,TimeSpan.FromMilliseconds(155))
                {FillBehavior=FillBehavior.Stop});
        }
    }
}
