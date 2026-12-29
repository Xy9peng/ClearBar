// 2026/12/29 17:20:05  Xy9peng  面板可选硬件加速，拟态提示沿用按键的底色、光影和层次。
// 2026/12/29 15:23:23  Xy9peng  依本次排版绘制整张卡片，滚动边缘只渐隐仍有后续内容的方向。
// 2026/12/29 14:53:04  Xy9peng  简洁保留透明度，拟态以实色衬底和可调光影表现层次。
// 2026/12/29 14:43:02  Xy9peng  拟态的底板、按键、凹槽共用光源。光影只绘制在文字后面。
// 2026/12/29 14:17:08  Xy9peng  面板只用自身布局和静态画刷。两种主题复用控件，切换时保留焦点、输入和滚动位置。
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace ClearBar
{
    internal static class PanelTheme
    {
        /// <summary>按 enabled 设置 WPF 绘制偏好。启动时不传 window，运行中同步当前窗口并保留系统软件回退。</summary>
        internal static void SetAcceleration(bool enabled,Window window=null)
        {
            var mode=enabled?RenderMode.Default:RenderMode.SoftwareOnly;
            var source=window==null?null:PresentationSource.FromVisual(window) as HwndSource;
            RenderOptions.ProcessRenderMode=mode;
            if(source!=null && source.CompositionTarget!=null)
            {
                source.CompositionTarget.RenderMode=mode;
            }
            Engine.HardwareAcceleration=enabled;
        }

        /// <summary>按当前显示器刷新率 hz 返回动画节奏，未知或无效时使用 60 Hz。只影响临时动画。</summary>
        internal static int TransitionRate(int hz)
        {
            return hz>1 && hz<=1000?hz:60;
        }

        // 2026/12/29 13:13:55  Xy9peng  切页与选屏共用一次性缓存。页面用连续的亚像素平移，完成时恢复静态字形。
        /// <summary>让 element 从位移 x 或 y 滑入。rate 为目标刷新率，page 指示整页切换。动画结束后释放临时缓存。</summary>
        internal static void Slide(FrameworkElement element,double x,double y,int rate,bool page=false)
        {
            var move=new TranslateTransform();
            element.RenderTransform=move;
            var shift=new DoubleAnimation(x!=0?x:y,0,TimeSpan.FromMilliseconds(page?165:140))
            {
                EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut},
                FillBehavior=FillBehavior.Stop
            };
            Timeline.SetDesiredFrameRate(shift,rate);
            bool software=RenderOptions.ProcessRenderMode==System.Windows.Interop.RenderMode.SoftwareOnly;
            if(software || rate>120)
            {
                element.CacheMode=new BitmapCache{SnapsToDevicePixels=software && !page,EnableClearType=false};
            }
            if(page)
            {
                // 新页首帧即可操作，不把上一页或桌面内容留在缓存中。
                var fade=new DoubleAnimation(.8,1,TimeSpan.FromMilliseconds(110))
                {
                    EasingFunction=new SineEase{EasingMode=EasingMode.EaseOut},
                    FillBehavior=FillBehavior.Stop
                };
                Timeline.SetDesiredFrameRate(fade,rate);
                element.BeginAnimation(UIElement.OpacityProperty,fade);
            }
            shift.Completed+=delegate
            {
                if(element.RenderTransform==move){element.ClearValue(UIElement.CacheModeProperty);}
            };
            move.BeginAnimation(x!=0?TranslateTransform.XProperty:TranslateTransform.YProperty,shift);
        }

        // 2026/12/29 09:53:17  Xy9peng  只调背景透光率，不改变文字、按钮及图标透明度。
        /// <summary>在 panel 上更新当前读数 percent。只有简洁且系统支持 acrylic 时透光，拟态 soft 始终不透明。</summary>
        internal static void Adjust(Grid panel,bool soft,bool acrylic,int percent)
        {
            double t=!soft && acrylic?Math.Max(0,Math.Min(100,percent))*.01:0;
            ((Border)panel.FindName("Tint")).Opacity=1-t*.88;
            ((TextBlock)panel.FindName("PanelValue")).Text=percent+"%";
        }

        // 2026/12/29 15:33:36  Xy9peng  只在滚动区域首次溢出时分配画刷，接近端点时按实际剩余距离收窄渐隐。
        /// <summary>为一个滚动视口创建上下对称的透明度曲线。无参数，返回由该视口复用的画刷。</summary>
        static LinearGradientBrush ScrollFade()
        {
            var mask=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(0,1)};
            foreach(byte alpha in new byte[]{0,42,211,255,255,211,42,0})
            {
                mask.GradientStops.Add(new GradientStop(Color.FromArgb(alpha,0,0,0),0));
            }
            return mask;
        }

        /// <summary>按 sender 当前滚动范围更新内容遮罩，忽略 e 中嵌套的编辑框事件。到达端点时恢复该侧清晰显示。</summary>
        internal static void ScrollEdges(object sender,ScrollChangedEventArgs e)
        {
            var view=(ScrollViewer)sender;
            if(e.OriginalSource!=view || view.Template==null)
            {
                return;
            }
            // 遮罩固定在视口上，避免被可滚动内容的完整高度拉伸到视口外。
            var body=view.Template.FindName("ScrollViewport",view) as Border;
            if(body==null)
            {
                return;
            }
            double height=view.ViewportHeight;
            if(SystemParameters.HighContrast || view.ScrollableHeight<=.5 || height<=0)
            {
                body.OpacityMask=null;
                return;
            }
            // 两边各留最多 30 个逻辑像素。只在接近首尾时移动渐变点，中段滚动不重绘画刷。
            double span=Math.Min(height*.1,30);
            double top=Math.Min(span,Math.Max(0,view.VerticalOffset))/height;
            double bottom=Math.Min(span,Math.Max(0,view.ScrollableHeight-view.VerticalOffset))/height;
            var mask=body.OpacityMask as LinearGradientBrush;
            if(mask==null)
            {
                mask=ScrollFade();
                body.OpacityMask=mask;
            }
            var stops=mask.GradientStops;
            if(stops[3].Offset!=top)
            {
                stops[1].Offset=top*.24;
                stops[2].Offset=top*.72;
                stops[3].Offset=top;
            }
            if(stops[4].Offset!=1-bottom)
            {
                stops[4].Offset=1-bottom;
                stops[5].Offset=1-bottom*.72;
                stops[6].Offset=1-bottom*.24;
                stops[7].Offset=1;
            }
        }

        static readonly string[] Cards={"DisplayRow","ModeCard","StyleCard","HomeNews","ConsoleCard",
            "StartPanel","AboutPage","FeedbackPage","LogPage","NewsPage","NoticesPage","CountSheet","MediaSheet","ColorSheet","WarningSheet"};

        /// <summary>给 panel 应用拟态 soft 或简洁，并按系统底板 acrylic 回填对应滑块、文字和提示，不写入偏好。</summary>
        internal static void Apply(Grid panel,bool soft,bool acrylic=false)
        {
            var slider=(Slider)panel.FindName("PanelSlider");
            string label=soft?"CBDepth":"CBPanel";
            ((TextBlock)panel.FindName("PanelLabel")).SetResourceReference(TextBlock.TextProperty,label);
            slider.SetResourceReference(System.Windows.Automation.AutomationProperties.NameProperty,label);
            HelpTips.Row(panel,soft?"DepthHint":"PanelHint","PanelSlider");
            int value=soft?Engine.PanelDepth:Engine.PanelTransparency;
            slider.Value=value;
            Adjust(panel,soft,acrylic,value);

            // 高对比度不绘制阴影。记录的选择和两个数值都保留，系统恢复后重新应用。
            soft=soft && !SystemParameters.HighContrast;
            var palette=(ResourceDictionary)panel.Resources["SoftPalette"];
            var depth=new System.Windows.Data.Binding("Value"){Source=slider,Mode=System.Windows.Data.BindingMode.OneWay};
            // 只在第一次启用时创建小型控件背景。模板由当前面板持有，简洁主题不实例化阴影。
            if(soft && !palette.Contains("Raised"))
            {
                panel.AddHandler(System.Windows.Controls.Primitives.ButtonBase.ClickEvent,new RoutedEventHandler(Press),true);
                foreach(string kind in new[]{"Raised","Recessed","TrackBed","SwitchOnBed","SelectedKey","Field"})
                {
                    var drawing=new FrameworkElementFactory(typeof(Relief));
                    drawing.SetValue(FrameworkElement.TagProperty,kind);
                    drawing.SetBinding(Relief.DepthProperty,depth);
                    palette[kind]=new ControlTemplate(typeof(Control)){VisualTree=drawing};
                }
            }
            // 悬停窗与托盘菜单不在面板的可视树中。只在拟态下提供隐式样式，切回简洁或高对比度时交还系统。
            if(Application.Current!=null)
            {
                var resources=Application.Current.Resources;
                if(soft)
                {
                    resources["ClearBarTipFace"]=palette["Raised"];
                    resources[typeof(ToolTip)]=panel.Resources["SoftTip"];
                }
                else if(resources.Contains("ClearBarTipFace"))
                {
                    resources.Remove(typeof(ToolTip));
                    resources.Remove("ClearBarTipFace");
                }
            }
            foreach(string name in new[]{"Interface","StartEditor","MediaChooser","Palette","UpdateWarning"})
            {
                var dictionaries=((FrameworkElement)panel.FindName(name)).Resources.MergedDictionaries;
                if(soft && !dictionaries.Contains(palette))
                {
                    dictionaries.Add(palette);
                }
                else if(!soft && dictionaries.Contains(palette))
                {
                    dictionaries.Remove(palette);
                }
            }
            ((Border)panel.FindName("Tint")).SetResourceReference(Border.BackgroundProperty,soft?"SoftBase":"SimpleBase");
            // 拟态底板已经完全不透明，无需再覆盖一层同色全窗渐变。
            ((Border)panel.FindName("Veil")).Visibility=soft?Visibility.Collapsed:Visibility.Visible;
            foreach(string name in Cards)
            {
                var card=(Border)panel.FindName(name);
                var relief=card.Child as Relief;
                if(relief==null)
                {
                    // 只在初始化时包一层背景。后续切换不重新挂接输入框或正在使用的下拉框。
                    UIElement contents=card.Child;
                    card.Child=null;
                    relief=new Relief{Child=contents};
                    relief.SetBinding(Relief.DepthProperty,depth);
                    card.Child=relief;
                }
                if(relief.Enabled!=soft)
                {
                    relief.Enabled=soft;
                    relief.InvalidateVisual();
                }
            }
        }

        // 2026/12/29 14:48:16  Xy9peng  只对真实点击做局部位移，读入偏好、切页和键盘焦点均不启动动画。
        /// <summary>sender 是面板，e 标识实际操作的控件。开关沿槽滑动，按键轻弹复位，不改变任何布局尺寸。</summary>
        static void Press(object sender,RoutedEventArgs e)
        {
            var button=e.OriginalSource as System.Windows.Controls.Primitives.ButtonBase;
            if(button==null || !button.IsVisible || button.Template==null ||
                !SystemParameters.ClientAreaAnimation || SystemParameters.HighContrast)
            {
                return;
            }
            var check=button as CheckBox;
            var part=button.Template.FindName(check!=null?"Dial":"Spring",button) as FrameworkElement;
            if(part==null || (check==null && part.TryFindResource("Raised")==null))
            {
                return;
            }
            // 开关切换后，布局已将圆钮放到另一端。快速折返时把尚未完成的位移计入起点。
            double offset=check==null?1.6:part.RenderTransform.Value.OffsetX+(check.IsChecked==true?-20:20);
            var travel=new TranslateTransform();
            part.RenderTransform=travel;
            var settle=new DoubleAnimation(offset,0,TimeSpan.FromMilliseconds(check==null?150:185))
            {
                EasingFunction=new BackEase{Amplitude=check==null ? .7 : .22,EasingMode=EasingMode.EaseOut},
                FillBehavior=FillBehavior.Stop
            };
            Timeline.SetDesiredFrameRate(settle,120);
            travel.BeginAnimation(check==null?TranslateTransform.YProperty:TranslateTransform.XProperty,settle);
        }

        // 卡片保留原容器的布局。模板里的小型控件只画背景，不占用焦点或拦截点击。
        public sealed class Relief : Decorator
        {
            internal bool Enabled;
            internal static readonly DependencyProperty DepthProperty=DependencyProperty.Register(
                "Depth",typeof(double),typeof(Relief),new FrameworkPropertyMetadata(50d,FrameworkPropertyMetadataOptions.AffectsRender));
            static readonly LinearGradientBrush Channel=new LinearGradientBrush(
                Color.FromRgb(47,82,123),Color.FromRgb(91,140,181),new Point(.12,0),new Point(.92,1));
            static readonly Brush Selected=new SolidColorBrush(Color.FromRgb(218,232,244));
            static readonly Brush Field=new SolidColorBrush(Color.FromRgb(227,234,242));
            static readonly SolidColorBrush Light=new SolidColorBrush(Color.FromArgb(36,255,255,255));
            static readonly SolidColorBrush Shade=new SolidColorBrush(Color.FromArgb(12,80,96,121));
            static readonly Pen InnerLight=new Pen(Light,16);
            static readonly Pen InnerShade=new Pen(Shade,16);
            static readonly LinearGradientBrush Plane=new LinearGradientBrush(
                Color.FromRgb(234,238,244),Color.FromRgb(226,232,240),new Point(.12,0),new Point(.88,1));
            static readonly LinearGradientBrush Well=new LinearGradientBrush(
                Color.FromRgb(217,224,234),Color.FromRgb(232,237,244),new Point(.2,0),new Point(.8,1));

            /// <summary>冻结公共底色与内阴影笔，避免为每个控件重复创建画刷。</summary>
            static Relief()
            {
                Channel.Freeze();
                Selected.Freeze();
                Field.Freeze();
                InnerLight.Freeze();
                InnerShade.Freeze();
                Plane.Freeze();
                Well.Freeze();
            }

            /// <summary>忽略 point 对背景和阴影的命中并返回空。原控件独立命中。</summary>
            protected override HitTestResult HitTestCore(PointHitTestParameters point)
            {
                return null;
            }

            /// <summary>卡片阴影延伸到父容器留白，layoutSlotSize 与绘制大小仅有像素取整误差时不裁剪。真正溢出仍交给 WPF 限制。</summary>
            protected override Geometry GetLayoutClip(Size layoutSlotSize)
            {
                if(Enabled && !ClipToBounds && RenderSize.Width<=layoutSlotSize.Width+1 && RenderSize.Height<=layoutSlotSize.Height+1)
                {
                    return null;
                }
                return base.GetLayoutClip(layoutSlotSize);
            }

            /// <summary>按实际尺寸在 dc 上绘制底板或按键。凸起面向右下投影，凹槽只在轮廓内向左上投影。</summary>
            protected override void OnRender(DrawingContext dc)
            {
                var card=Parent as Border;
                var box=new Rect(RenderSize);
                string kind=Tag as string;
                bool field=kind=="Field";
                bool groove=kind=="TrackBed";
                bool inset=kind=="Recessed" || groove || field || kind=="SwitchOnBed" || kind=="SelectedKey";
                double radius=Math.Min(field?11:15,Math.Min(box.Width,box.Height)*.5);
                double depth=groove ? .95 : field?1.18:2.05;
                if(card!=null)
                {
                    if(!Enabled)
                    {
                        return;
                    }
                    // WPF 先排子元素再提交父卡片尺寸。父级 ActualHeight 此时仍可能是“检查中”的旧高度。
                    var p=card.Padding;
                    var b=card.BorderThickness;
                    box=new Rect(-p.Left-b.Left,-p.Top-b.Top,box.Width+p.Left+p.Right+b.Left+b.Right,
                        box.Height+p.Top+p.Bottom+b.Top+b.Bottom);
                    radius=card.CornerRadius.TopLeft;
                    depth=2.9;
                }
                if(box.Width<2 || box.Height<2)
                {
                    return;
                }
                // 50% 还原柔和的双向光影。0% 仍用底色区分选中状态，100% 也不让光影越过留白。
                double strength=(double)GetValue(DepthProperty)/50;
                int steps=(int)Math.Round(11*strength);
                depth=Math.Min(2.9,depth*(.55+.45*strength));
                if(inset)
                {
                    Brush fill=kind=="SwitchOnBed"?Channel:kind=="SelectedKey"?Selected:field?Field:Well;
                    dc.DrawRoundedRectangle(fill,null,box,radius,radius);
                    dc.PushClip(new RectangleGeometry(box,radius,radius));
                }
                // 浅浮雕仅覆盖边缘。宽底板使用描边，避免在每个层级重涂整张卡片。
                bool outline=card!=null && radius>=14 && box.Height>=32 && box.Width>=32;
                bool stroke=inset || outline;
                for(int i=0;i<steps;i++)
                {
                    double u=steps==1?0:1-2.0*i/(steps-1);
                    double spread=depth*(1.225*u+.5*u*u*u);
                    spread+=inset?8:outline?-8:0;
                    spread=Math.Max(-radius+.1,spread);
                    var ring=box;
                    ring.Inflate(spread,spread);
                    ring.Offset(depth,depth);
                    double round=radius+spread;
                    dc.DrawRoundedRectangle(stroke?null:Shade,stroke?InnerShade:null,ring,round,round);
                    ring.Offset(-2*depth,-2*depth);
                    dc.DrawRoundedRectangle(stroke?null:Light,stroke?InnerLight:null,ring,round,round);
                }
                if(inset)
                {
                    dc.Pop();
                }
                else
                {
                    dc.DrawRoundedRectangle(Plane,null,box,radius,radius);
                }
            }
        }
    }
}
