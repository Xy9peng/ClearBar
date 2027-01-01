// 2026/12/28 12:52:10  Xy9peng  保留共用全屏策略，按每个显示器的常规样式选择最大化效果。
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace ClearBar
{
    internal sealed partial class App
    {
        int normalStyle {get{return Engine.Editing.Normal;}}
        WindowPolicy windows;
        WindowSettings windowSettings;
        bool Suspended {get{return editing.Suspended;}}
        int style {get{return editing.style;}}
        GapMaterial gaps {get{return editing.gaps;}}
        NativeTaskbar native {get{return editing.native;}}

        void SetupWindowBehavior(Grid panel)
        {
            windows=new WindowPolicy(delegate
            {
                // 在窗口事件回调之外切换。没有定时合并，图标和托盘数据仍由原来的时钟更新。
                if(!quitting && !Dispatcher.HasShutdownStarted)
                    Dispatcher.BeginInvoke(DispatcherPriority.Normal,new Action(delegate{PollWindows();}));
            });
            windowSettings=new WindowSettings(panel,normalStyle,delegate
            {
                Try(delegate
                {
                    if(palette!=null && palette.Visibility==Visibility.Visible) OpenPalette(false);
                    DelaySave();
                    ReadWindows();
                    Check();
                });
            });
            ((Button)panel.FindName("WindowStateLink")).Click+=delegate
            {
                ((FrameworkElement)panel.FindName("WindowRules")).BringIntoView();
                ((ComboBox)panel.FindName("MaxWindow")).Focus();
            };
        }

        void RefreshRuleHint()
        {
            var panel=(Grid)Content;
            var link=(Button)panel.FindName("WindowStateLink");
            link.Visibility=editing.overrideActive && !Suspended?Visibility.Visible:Visibility.Collapsed;
            ((TextBlock)panel.FindName("WindowStateText")).Text=Locale.Text("MaxWindow")+" · "+
                Locale.Text(Engine.Modes[style])+"   /   "+Locale.Text("NormalEditor")+"   ›";
        }

        /// <summary>启用规则后每轮只扫描一次桌面。按屏幕更新临时模式，不写入偏好。</summary>
        void ReadWindows()
        {
            bool maximized=screens.Exists(view=>view.profile.Targets[view.profile.Normal]>=0 &&
                view.profile.Targets[view.profile.Normal]!=view.profile.Normal);
            bool full=Engine.Fullscreen!=FullscreenAction.Keep;
            bool glass=!full && screens.Exists(v=>v.style==Engine.Liquid || v.profile.Normal==Engine.Liquid);
            windows.Watch(maximized || full || glass);
            windows.Read(maximized,full && screens.Count>1);
            foreach(var view in screens)
            {
                if(view.Decide(maximized || full?windows.ForMonitor(view.target.Monitor):WindowCondition.Normal) && view==editing)
                {
                    UpdateAnimation();
                    ShowPreview();
                    RefreshRuleHint();
                }
                if(glass || view.HasGlassObservation)
                    view.ObserveGlass(glass,windows.Coverage);
            }
        }

        /// <summary>处理窗口事件，仅重绘规则判定发生变化的任务栏。</summary>
        void PollWindows()
        {
            if(quitting || topologyDirty){return;}
            Try(delegate
            {
                ReadWindows();
                ApplyDisplays();
            });
        }
    }
}
