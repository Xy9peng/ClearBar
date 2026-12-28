using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace ClearBar
{
    // 面板的光源只来自内置的矢量图。深色调色板以页面为界，避免影响浅色弹窗和编辑框。
    internal static class PanelGlass
    {
        internal static int TransitionRate(int hz)
        {
            return hz>1 && hz<=1000?hz:60;
        }

        // 只给高刷屏上正在平移的面板临时缓存图层。重复进入时，旧动画不能清除新缓存。
        internal static void Slide(FrameworkElement element,double x,double y,int rate)
        {
            var move=new TranslateTransform();
            element.RenderTransform=move;
            var shift=new DoubleAnimation(x!=0?x:y,0,TimeSpan.FromMilliseconds(140))
            {
                EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut},
                FillBehavior=FillBehavior.Stop
            };
            Timeline.SetDesiredFrameRate(shift,rate);
            if(rate>120)
            {
                var cache=new BitmapCache{SnapsToDevicePixels=false,EnableClearType=false};
                element.CacheMode=cache;
                shift.Completed+=delegate
                {
                    if(element.CacheMode==cache)element.ClearValue(UIElement.CacheModeProperty);
                };
            }
            move.BeginAnimation(x!=0?TranslateTransform.XProperty:TranslateTransform.YProperty,shift);
        }

        // 滑块仅调节材质。卡片复用现有折射图，图标、文字和按钮保持不透明。
        internal static void Transparency(Grid panel,bool acrylic,int percent,Border[] lenses)
        {
            double t=Math.Max(0,Math.Min(100,percent))*.01;
            var scene=(Grid)panel.FindName("LiquidScene");
            bool night=scene.Visibility==Visibility.Visible;
            var tint=(Border)panel.FindName("Tint");
            tint.Opacity=acrylic?1-t*(night?.09:.88):1;
            scene.Opacity=night?1-.19*t:1;
            if(!night || lenses==null)return;
            foreach(var lens in lenses)
            {
                var brush=lens.Background as ImageBrush;
                if(brush==null || !Dark(lens))continue;
                if(brush.IsFrozen)
                {
                    brush=new ImageBrush(brush.ImageSource){Stretch=Stretch.Fill};
                    lens.Background=brush;
                }
                brush.Opacity=1-.24*t;
            }
        }

        internal static void Palette(Grid panel,bool enabled)
        {
            ((Border)panel.FindName("Tint")).Background=new SolidColorBrush(
                enabled?Color.FromRgb(2,8,23):Color.FromRgb(240,246,255));
            var colors=(ResourceDictionary)panel.Resources["NightPalette"];
            foreach(string name in new[]{"Header","HomePage","ConsolePage","StartEditor","Footer"})
            {
                var layers=((FrameworkElement)panel.FindName(name)).Resources.MergedDictionaries;
                if(!enabled)layers.Remove(colors);
                else if(!layers.Contains(colors))layers.Add(colors);
            }
            ((Border)panel.FindName("Veil")).Opacity=enabled?0:1;
        }

        // 折射图跟随最终布局。滑入中的短时位移不写入缓存，仍保留滚动位置。
        internal static Point RestingOffset(Border lens,Grid scene)
        {
            Point offset=lens.TranslatePoint(new Point(),scene);
            for(DependencyObject node=lens;node!=null && node!=scene.Parent;node=VisualTreeHelper.GetParent(node))
            {
                var control=node as FrameworkElement;
                if(control==null)continue;
                var shift=control.RenderTransform as TranslateTransform;
                if(shift!=null && shift.HasAnimatedProperties)
                    offset.Offset(-shift.X,-shift.Y);
            }
            return offset;
        }

        internal static bool Dark(Border lens)
        {
            return lens.Name=="ModeCard" || lens.Name=="StyleCard" || lens.Name=="DisplayRow" ||
                lens.Name=="HomeNews" || lens.Name=="ConsoleCard" || lens.Name=="StartPanel";
        }

        internal static int[] Texture(Grid scene,int w,int h)
        {
            var map=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            var source=new DrawingVisual();
            using(var dc=source.RenderOpen())
                dc.DrawRectangle(new VisualBrush(scene.Children[0]),null,new Rect(-1,-1,w+2,h+2));
            source.Effect=new System.Windows.Media.Effects.BlurEffect{Radius=7};
            map.Render(source);
            var result=new int[w*h];
            map.CopyPixels(result,w*4,0);
            return result;
        }

        static int Channel(int c,double gain,double light,int baseColor)
        {
            return Math.Min(255,(int)((c&255)*gain+light+baseColor));
        }

        // 用布局位置采样，滚动时保持色带连续。平坦区不计算曲面，只在圆角边缘移动采样点。
        internal static Brush Refract(int[] pixels,int w,int h,Int32Rect rect,double radius,bool dark)
        {
            int width=rect.Width,height=rect.Height;
            if(width<48 || height<28 || width>520 || height>2048)return dark?Brushes.MidnightBlue:Brushes.White;
            radius=Math.Min(radius,Math.Floor((height-1)/2.0));
            var output=new int[width*height];
            for(int y=0;y<height;y++)
            {
                for(int x=0;x<width;x++)
                {
                    int sx=rect.X+x,sy=rect.Y+y;
                    double bend=0,light=0;
                    if(y<radius || y>=height-radius || x<radius || x>=width-radius)
                    {
                        double nx=x<radius?x-radius:x>=width-radius?x-width+radius+1:0;
                        double ny=y<radius?y-radius:y>=height-radius?y-height+radius+1:0;
                        double length=Math.Sqrt(nx*nx+ny*ny);
                        double depth=Math.Max(0,radius-length);
                        double t=Math.Max(0,1-depth/16);
                        bend=t*t;
                        double shift=bend*25/Math.Max(1,length);
                        sx-=(int)Math.Round(nx*shift);
                        sy-=(int)Math.Round(ny*shift);
                        double angle=(nx*.62+ny*.78)/Math.Max(1,length);
                        light=(Math.Max(0,1-depth/2)*68+14*bend)*Math.Abs(angle);
                    }
                    int p=pixels[Math.Max(0,Math.Min(h-1,sy))*w+Math.Max(0,Math.Min(w-1,sx))];
                    double gain=(dark?.36+.43*bend:.15+.42*bend)*255/Math.Max(1,(int)((uint)p>>24));
                    if(!dark)light+=211-108*bend;
                    int r=Channel(p>>16,gain,light,dark?2:0);
                    int g=Channel(p>>8,gain,light,dark?9:3);
                    int b=Channel(p,gain,light,dark?29:6);
                    output[y*width+x]=((dark?255:(int)(231+24*bend))<<24)|(r<<16)|(g<<8)|b;
                }
            }
            var source=BitmapSource.Create(width,height,96,96,PixelFormats.Bgra32,null,output,width*4);
            source.Freeze();
            var brush=new ImageBrush(source){Stretch=Stretch.Fill};
            brush.Freeze();
            return brush;
        }
    }
}
