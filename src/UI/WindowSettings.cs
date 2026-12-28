// 2026/12/28 15:06:28  Xy9peng  单屏隐藏分屏入口并恢复模式卡高度，不修改显示器偏好。
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ClearBar
{
    // 下拉选项仅改对应规则，绝不把临时生效的样式保存成常规样式。
    internal sealed class WindowSettings
    {
        /// <summary>根据活动桌面数量 count 和分屏偏好 split 调整首页 panel 的入口及模式卡布局，不修改偏好。</summary>
        internal static void ShowDisplaySelector(Grid panel,int count,bool split)
        {
            // 复制屏共享一个桌面源。曾经启用分屏也不能让单屏出现不可用的入口。
            bool multiple=count>1;
            ((FrameworkElement)panel.FindName("DisplayRow")).Visibility=multiple?Visibility.Visible:Visibility.Collapsed;
            ((FrameworkElement)panel.FindName("ModesGrid")).Height=multiple?110:128;
            ((Button)panel.FindName("DisplayChoice")).IsEnabled=multiple && split;
            ((FrameworkElement)panel.FindName("DisplayArrow")).Visibility=multiple && split?Visibility.Visible:Visibility.Hidden;
        }

        /// <summary>只模糊首页静态山景的任务栏区域，图标和媒体始终位于独立的上层。</summary>
        internal static void ShowUntintedPreview(Grid panel,bool active,bool split)
        {
            var layer=(Canvas)panel.FindName("UntintedPreview");
            var scene=(Canvas)panel.FindName("OriginalScene");
            // 圣诞主题在面板背后绘制动画，不采样或缓存动画帧。
            if(!active || scene.Visibility!=Visibility.Visible || SystemParameters.HighContrast)
            {
                if(layer.Visibility==Visibility.Collapsed) return;
                layer.Visibility=Visibility.Collapsed;
                layer.CacheMode=null;
                layer.Children.Clear();
                layer.Clip=null;
                return;
            }
            var island=(Canvas)panel.FindName("Island");
            bool third=island.Children[0].Visibility==Visibility.Visible;
            if(layer.Visibility==Visibility.Visible && split==(layer.Clip!=null) &&
                (!split || ((GeometryGroup)layer.Clip).Children.Count==(third?3:2))) return;
            if(layer.Children.Count==0)
            {
                // 多取一圈像素，左右和下侧镜像延伸，防止高斯模糊产生透明边缘。
                const double margin=20;
                var crop=new Rect(0,Canvas.GetTop(layer)-margin,layer.Width,layer.Height+margin);
                var brush=new VisualBrush(scene){AutoLayoutContent=false,TileMode=TileMode.FlipXY,
                    ViewboxUnits=BrushMappingMode.Absolute,Viewbox=crop,
                    ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(margin,0,crop.Width,crop.Height)};
                var blurred=new System.Windows.Shapes.Rectangle{Width=layer.Width+2*margin,Height=layer.Height+2*margin,
                    Fill=brush,Effect=new System.Windows.Media.Effects.BlurEffect{Radius=margin}};
                Canvas.SetLeft(blurred,-margin);
                Canvas.SetTop(blurred,-margin);
                layer.Children.Add(blurred);
                layer.CacheMode=new BitmapCache();
            }
            layer.Clip=null;
            if(split)
            {
                var ends=new GeometryGroup();
                foreach(Border piece in island.Children)
                {
                    if(piece.Visibility!=Visibility.Visible)continue;
                    double x=Canvas.GetLeft(piece);
                    bool left=double.IsNaN(x) || x==0;
                    double r=left?piece.CornerRadius.TopRight:piece.CornerRadius.TopLeft;
                    ends.Children.Add(new RectangleGeometry(new Rect(left?-r:x,0,piece.Width+(piece==island.Children[0]?0:r),piece.Height),r,r));
                }
                ends.Freeze();
                layer.Clip=ends;
            }
            layer.Visibility=Visibility.Visible;
        }

        readonly ComboBox max;
        readonly TextBlock maxLabel,fullLabel;
        readonly ComboBox full;
        int normal;
        internal WindowSettings(Grid panel,int initialMode,Action changed)
        {
            full=(ComboBox)panel.FindName("FullWindow");
            max=(ComboBox)panel.FindName("MaxWindow");
            maxLabel=(TextBlock)panel.FindName("MaxWindowLabel");
            fullLabel=(TextBlock)panel.FindName("FullWindowLabel");
            var clear=(CheckBox)panel.FindName("Untinted");
            full.SelectedIndex=(int)Engine.Fullscreen;
            SelectMode(initialMode);
            clear.IsChecked=Engine.AutoAcrylic;
            full.SelectionChanged+=delegate
            {
                if(full.SelectedIndex<0 || full.SelectedIndex>2) return;
                Engine.Fullscreen=(FullscreenAction)full.SelectedIndex;
                changed();
            };
            max.SelectionChanged+=delegate
            {
                int target=max.SelectedIndex-1;
                if(target< -1 || target>=Engine.Modes.Length || target==Engine.MaximizedFor(normal)) return;
                Engine.SetMaximized(normal,target);
                changed();
            };
            clear.Click+=delegate
            {
                Engine.AutoAcrylic=clear.IsChecked==true;
                changed();
            };
        }

        // 切换首页或托盘模式时只读回该模式的设置，不能触发保存或修改全屏策略。
        internal void SelectMode(int mode)
        {
            normal=mode;
            max.SelectedIndex=Engine.MaximizedFor(normal)+1;
            maxLabel.Text=Locale.Text(Engine.Modes[normal])+" · "+Locale.Text("MaxWindow");
            fullLabel.Text=Locale.Text("GlobalScope")+" · "+Locale.Text("FullWindow");
            System.Windows.Automation.AutomationProperties.SetName(max,maxLabel.Text);
            System.Windows.Automation.AutomationProperties.SetName(full,fullLabel.Text);
        }
    }
}
