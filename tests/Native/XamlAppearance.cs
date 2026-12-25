// 2026/12/23 11:18:21  Xy9peng  原生 XAML 背景及边线按控件撤销，保留主题、绑定和当前基值。
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Windows.System;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Animation;
using Windows.UI.Xaml.Shapes;

namespace ClearBar
{
    // 仅在持有真实控件的 XAML 线程使用。HWND 和 UI 自动化元素都不能替代 Rectangle。
    internal sealed class XamlAppearance : IDisposable
    {
        readonly Rectangle background,border;
        readonly DispatcherQueue queue;
        readonly Process controller;
        Storyboard changes;
        Brush surface,line;
        long backgroundToken,borderToken;
        int requested=-1;
        double tint;
        Segments.Layout gap;
        bool waiting,changing,closed;
        volatile bool stopping;

        /// <summary>在当前 XAML 线程跟踪 fill 及可选的 stroke。owner 为可选的独立控制进程，由调用者持有。订阅卸载和退出事件，无返回值。</summary>
        internal XamlAppearance(Rectangle fill,Rectangle stroke,Process owner)
        {
            queue=DispatcherQueue.GetForCurrentThread();
            if(queue==null || fill==null || fill.XamlRoot==null || fill==stroke || (stroke!=null && fill.XamlRoot!=stroke.XamlRoot))
            {
                throw new ArgumentException("需要同一个 XAML 宿主内的背景及可选边线。");
            }
            background=fill;
            border=stroke;
            controller=owner;
            if(controller!=null)
            {
                // 先安装退出通知，再检查是否已经结束，避免在两个操作之间漏掉退出。
                controller.EnableRaisingEvents=true;
                controller.Exited+=OwnerEnded;
                if(controller.HasExited)
                {
                    stopping=true;
                }
            }
            queue.ShutdownStarting+=QueueClosing;
            background.Unloaded+=Removed;
            if(border!=null)
            {
                border.Unloaded+=Removed;
            }
        }

        /// <summary>订阅或移除尚未初始化的画刷回调。enable 为真时等待，撤销时释放订阅，无返回值。</summary>
        void WaitForFill(bool enable)
        {
            if(enable==waiting)
            {
                return;
            }
            waiting=enable;
            if(enable)
            {
                backgroundToken=background.RegisterPropertyChangedCallback(Shape.FillProperty,Ready);
                if(border!=null)
                {
                    borderToken=border.RegisterPropertyChangedCallback(Shape.FillProperty,Ready);
                }
            }
            else
            {
                background.UnregisterPropertyChangedCallback(Shape.FillProperty,backgroundToken);
                if(border!=null)
                {
                    border.UnregisterPropertyChangedCallback(Shape.FillProperty,borderToken);
                }
            }
        }

        /// <summary>收到 sender 的 property 初始化通知后，只重试最后一次请求。无返回值。</summary>
        void Ready(DependencyObject sender,DependencyProperty property)
        {
            if(waiting && !changing && !stopping && requested>=0)
            {
                Apply(requested,tint,gap);
            }
        }

        /// <summary>把 target 的填充临时设为 brush，加入本次组动画 group。不修改本地值，无返回值。</summary>
        static void AddFill(Storyboard group,Rectangle target,Brush brush)
        {
            var animation=new ObjectAnimationUsingKeyFrames{EnableDependentAnimation=true};
            animation.KeyFrames.Add(new DiscreteObjectKeyFrame{KeyTime=TimeSpan.Zero,Value=brush});
            Storyboard.SetTarget(animation,target);
            Storyboard.SetTargetProperty(animation,"Fill");
            group.Children.Add(animation);
        }

        /// <summary>判断 shape 的当前画刷与未动画时的基值是否一致。不抢占其他动画，返回能否接管，无副作用。</summary>
        static bool Available(Rectangle shape)
        {
            return shape.Fill!=null && shape.Fill==shape.GetAnimationBaseValue(Shape.FillProperty);
        }

        /// <summary>读取当前背景及边线，只有两者仍为本次写入的对象时才返回真。无参数和副作用。</summary>
        internal bool Applied
        {
            get
            {
                return changes!=null && background.Fill==surface && (border==null || border.Fill==line);
            }
        }

        /// <summary>将 style 指定的外观应用到原生控件，opacity 是 0 到 1 的亚克力着色强度，split 指明已验证的分段位置。读回成功返回真，原值未到时等待回调。</summary>
        internal bool Apply(int style,double opacity,Segments.Layout split=null)
        {
            if(stopping || changing || style<0 || style>Engine.Split || !(opacity>=0 && opacity<=1))
            {
                return false;
            }
            if(style==Engine.Split && (split==null || split.Start<=0 || split.Start>=split.End || split.End>=split.Width))
            {
                return false;
            }
            changing=true;
            try
            {
                requested=style;
                tint=opacity;
                gap=split;
                // 拖动只更新自己的画刷，不重建动画，也不改变系统设置或原始颜色。
                var acrylic=surface as AcrylicBrush;
                if(style==1 && acrylic!=null && Applied)
                {
                    acrylic.TintOpacity=opacity;
                    return Applied && Math.Abs(acrylic.TintOpacity-opacity)<0.0001;
                }
                if(!StopChanges())
                {
                    return false;
                }
                if(background.Fill==null || (border!=null && border.Fill==null))
                {
                    WaitForFill(true);
                    return false;
                }
                WaitForFill(false);
                if(!Available(background) || (border!=null && !Available(border)))
                {
                    return false;
                }
                // 颜色沿用澄栏的 ABGR 配置。亚克力的染色强度单独设置，避免重复乘 Alpha。
                uint value=Engine.ColorValue(style==Engine.Split?2:style);
                var color=Color.FromArgb(style==1?(byte)255:(byte)(value>>24),(byte)value,(byte)(value>>8),(byte)(value>>16));
                if(style==1)
                {
                    surface=new AcrylicBrush{BackgroundSource=AcrylicBackgroundSource.Backdrop,TintColor=color,TintOpacity=opacity};
                }
                else if(style==Engine.Split)
                {
                    // 只让背景画刷中间的色带透明，矩形和输入区域始终完整。物理边界换算成相对位置。
                    double left=(double)split.Start/split.Width;
                    double right=(double)split.End/split.Width;
                    var band=new LinearGradientBrush{StartPoint=new Windows.Foundation.Point(0,0),EndPoint=new Windows.Foundation.Point(1,0)};
                    band.GradientStops.Add(new GradientStop{Offset=left,Color=color});
                    band.GradientStops.Add(new GradientStop{Offset=left,Color=Colors.Transparent});
                    band.GradientStops.Add(new GradientStop{Offset=right,Color=Colors.Transparent});
                    band.GradientStops.Add(new GradientStop{Offset=right,Color=color});
                    surface=band;
                }
                else
                {
                    surface=new SolidColorBrush(color);
                }
                changes=new Storyboard();
                AddFill(changes,background,surface);
                if(border!=null)
                {
                    line=new SolidColorBrush(Colors.Transparent);
                    AddFill(changes,border,line);
                }
                // 一次提交背景和边线，跳到保持状态后立即核验，失败则整组撤销。
                changes.Begin();
                changes.SkipToFill();
                if(Applied)
                {
                    return true;
                }
                StopChanges();
                return false;
            }
            catch(COMException)
            {
                StopChanges();
                return false;
            }
            finally
            {
                changing=false;
            }
        }

        /// <summary>仅停止自己的动画，保留绑定、主题切换及外部更改。返回本次画刷是否已完全退出，无参数。</summary>
        bool StopChanges()
        {
            if(changes==null)
            {
                return true;
            }
            try
            {
                bool ownedBackground=background.Fill==surface;
                bool ownedBorder=border!=null && border.Fill==line;
                // 停止时由 XAML 重新求值，避免把启动时的过期颜色写回控件。
                changes.Stop();
                if((ownedBackground && background.Fill!=background.GetAnimationBaseValue(Shape.FillProperty)) ||
                    (ownedBorder && border.Fill!=border.GetAnimationBaseValue(Shape.FillProperty)) ||
                    background.Fill==surface || (border!=null && border.Fill==line))
                {
                    return false;
                }
                changes=null;
                surface=null;
                line=null;
                return true;
            }
            catch(COMException)
            {
                // 控件仍可访问时允许宿主再次尝试恢复。
                return false;
            }
        }

        /// <summary>取消未完成请求并撤销当前材质，返回背景与边线是否都已释放。无参数。</summary>
        internal bool Restore()
        {
            requested=-1;
            gap=null;
            WaitForFill(false);
            return StopChanges();
        }

        /// <summary>控制进程 sender 退出后禁止新写入并投递到 XAML 线程。args 为退出事件，无返回值。</summary>
        void OwnerEnded(object sender,EventArgs args)
        {
            stopping=true;
            queue.TryEnqueue(Dispose);
        }

        /// <summary>在 XAML 调度队列 sender 停止接受任务前撤销材质。args 为关闭通知，无返回值。</summary>
        void QueueClosing(DispatcherQueue sender,DispatcherQueueShutdownStartingEventArgs args)
        {
            Dispose();
        }

        /// <summary>在控件 sender 卸载时撤销同组外观。args 为卸载事件，无返回值。</summary>
        void Removed(object sender,RoutedEventArgs args)
        {
            Dispose();
        }

        /// <summary>关闭本组外观并解绑事件。仅由 XAML 线程调用，无参数和返回值，可重复调用。</summary>
        public void Dispose()
        {
            if(closed)
            {
                return;
            }
            stopping=true;
            if(controller!=null)
            {
                controller.Exited-=OwnerEnded;
            }
            queue.ShutdownStarting-=QueueClosing;
            background.Unloaded-=Removed;
            if(border!=null)
            {
                border.Unloaded-=Removed;
            }
            closed=Restore();
        }
    }
}
