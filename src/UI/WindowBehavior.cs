using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace ClearBar
{
    internal sealed partial class App
    {
        int normalStyle;
        WindowPolicy windows;
        WindowSettings windowSettings;
        FullscreenAction fullscreenAction;
        bool overrideActive,renderingParked;
        bool Suspended {get{return fullscreenAction!=FullscreenAction.Keep;}}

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
                    generation++;
                    refreshLayout=true;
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
            link.Visibility=overrideActive && !Suspended?Visibility.Visible:Visibility.Collapsed;
            ((TextBlock)panel.FindName("WindowStateText")).Text=Locale.Text("MaxWindow")+" · "+
                Locale.Text(Engine.Modes[style])+"   /   "+Locale.Text("NormalEditor")+"   ›";
        }

        // 只在启用规则时查询。事件漏报、全屏游戏抢占显示器或切换虚拟桌面时由原有秒钟兜底。
        bool ReadWindows()
        {
            int target=Engine.MaximizedFor(normalStyle);
            windows.Watch(Engine.WatchWindows(normalStyle));
            var next=windows.Read(target>=0 && target!=normalStyle);
            var decision=WindowDecision.Resolve(next,normalStyle,target,Engine.Fullscreen,overrideActive);
            bool changed=style!=decision.Style || fullscreenAction!=decision.Action;
            if(changed || overrideActive!=decision.Override)
            {
                int previous=style;
                style=decision.Style;
                overrideActive=decision.Override;
                fullscreenAction=decision.Action;
                if(changed)
                {
                    generation++;
                    refreshLayout=true;
                    renderingParked=false;
                    if(previous!=style && Engine.IsMedia(previous)) gaps.StopMedia();
                    // 全屏不改变接入状态。保留已有回退，由 LateReady、桌面重建或手动重试解除。
                    UpdateAnimation();
                    ShowPreview();
                }
                RefreshRuleHint();
            }
            return changed;
        }

        bool PollWindows()
        {
            if(quitting || !Engine.WatchWindows(normalStyle)) return false;
            try
            {
                if(!ReadWindows()) return false;
                Check();
                return true;
            }
            catch(Exception error)
            {
                untilCheck=1;
                TaskbarGuard.Log("window policy",error);
                return false;
            }
        }

        void SuspendRendering()
        {
            // 还给系统的是真实、可交互的任务栏，不能将旧时钟或电量留成冻结的图像。
            desktopWait.Stop();
            pointerTimer.Stop();
            bool park=fullscreenAction==FullscreenAction.Pause;
            if(!renderingParked)
            {
                int failed;
                bool restored=native.Restore(Controller);
                segments.Update(null,out failed);
                restored&=whole.Stop(park);
                restored&=recovery.Restore()==0;
                if(park) gaps.Park(); else gaps.Dispose();
                if(!restored || failed!=0)
                {
                    untilCheck=1;
                    Set(Locale.Text("Retry"),Locale.Text("Restore"),false);
                    return;
                }
                renderingParked=true;
                ShowPreview();
            }
            untilCheck=20;
            renderer.Text=Locale.Text("System");
            Set(Locale.Text(park?"PauseDraw":"StopDraw"),Locale.Text("FullWindow"),true);
        }
    }
}
