// 2026/12/30 16:20:00  Xy9peng  分别说明托盘与开始菜单的实际背景和最近一次应用状态。
using System;
using System.Windows;
using System.Windows.Controls;

namespace ClearBar
{
    internal sealed partial class App
    {
#if TASKBAR_XAML
        FlyoutService flyouts;
        StackPanel flyoutSettings;
        CheckBox followOverflow,followMenu;
        TextBlock overflowResult,menuResult;

        void BindFlyouts(Grid panel)
        {
            flyoutSettings=(StackPanel)panel.FindName("FlyoutSettings");
            followOverflow=(CheckBox)panel.FindName("FollowOverflow");
            followMenu=(CheckBox)panel.FindName("FollowMenu");
            overflowResult=(TextBlock)panel.FindName("OverflowResult");
            menuResult=(TextBlock)panel.FindName("MenuResult");
            followOverflow.Click+=delegate{ChangeFlyout(false);};
            followMenu.Click+=delegate{ChangeFlyout(true);};
            flyoutSettings.Visibility=Visibility.Visible;
        }

        void ChangeFlyout(bool menu)
        {
            if(syncDisplay || editing==null || !CanEdit(editing))return;
            var profile=editing.profile;
            bool old=menu?profile.FollowMenu:profile.FollowOverflow;
            if(menu)profile.FollowMenu=followMenu.IsChecked==true;
            else profile.FollowOverflow=followOverflow.IsChecked==true;
            try{SaveChanges();}
            catch(Exception error)
            {
                if(menu)profile.FollowMenu=old;
                else profile.FollowOverflow=old;
                RefreshFlyoutSettings();
                TaskbarGuard.Log("flyout settings",error);
                MessageBox.Show(this,Locale.Text("Error"),"ClearBar");
                return;
            }
            UpdateFlyouts();
        }

        // 不使用面板当前编辑目标。菜单的实际窗口可能在另一块采用临时最大化规则的屏幕上。
        long CurrentFlyout(IntPtr monitor,bool menu)
        {
            if(quitting || topologyDirty || monitor==IntPtr.Zero || !Engine.NativePreferred || !GapMaterial.BlurAvailable)return 0;
            var view=screens.Find(s=>s.target.Monitor==monitor);
            if(view==null || view.Retired || view.Suspended || view.target.Bar==IntPtr.Zero || !CanEdit(view) ||
                DisplayTarget.MonitorFromWindow(view.target.Bar,0)!=monitor)return 0;
            return FlyoutMaterial.Resolve(view.profile,view.style,menu,view.ok,view.gaps.Degraded);
        }

        // 收起时窗口位置可能仍指向上一次的屏幕。各屏必须都允许跟随、
        // 都已就绪且实际材质相同，否则等展开后按所属屏幕处理。
        long SharedFlyout(bool menu)
        {
            long common=0;
            foreach(var view in screens)
            {
                long value=CurrentFlyout(view.target.Monitor,menu);
                if(value==0 || (common!=0 && value!=common))return 0;
                common=value;
            }
            return common;
        }

        void ShowFlyoutStatus(TextBlock label,bool menu,bool wanted,bool available)
        {
            if(!wanted)
            {
                label.Text=Locale.Text("System");
                return;
            }
            IntPtr monitor=editing.target.Monitor;
            long material=available?CurrentFlyout(monitor,menu):0;
            string key=!available?"FlyoutNeedsNative":material==0?"System":
                flyouts==null?"FlyoutIdle":flyouts.Status(monitor,menu,material);
            string state=Locale.Text(key);
            label.Text=material==0?state:FlyoutMaterial.Caption(material)+" · "+state;
        }

        void RefreshFlyoutSettings()
        {
            if(flyoutSettings==null || editing==null)return;
            var p=editing.profile;
            flyoutSettings.IsEnabled=CanEdit(editing);
            followOverflow.IsChecked=p.FollowOverflow;
            followMenu.IsChecked=p.FollowMenu;
            bool available=p.FlyoutFlags!=0 && Engine.NativePreferred && GapMaterial.BlurAvailable;
            ShowFlyoutStatus(overflowResult,false,p.FollowOverflow,available);
            ShowFlyoutStatus(menuResult,true,p.FollowMenu,available);
        }

        void UpdateFlyouts()
        {
            int flags=0;
            if(!quitting && !topologyDirty && Engine.NativePreferred)
                foreach(var s in screens)
                    if(!s.Retired && !s.Suspended && CanEdit(s))flags|=s.profile.FlyoutFlags;
            if(flags!=0 && (!GapMaterial.BlurAvailable || Controller==IntPtr.Zero))flags=0;
            if(flags!=0 && flyouts==null)flyouts=new FlyoutService(Controller,CurrentFlyout,SharedFlyout,RefreshFlyoutSettings);
            if(flyouts!=null)flyouts.Update(flags);
            RefreshFlyoutSettings();
        }

        bool ReleaseFlyouts()
        {
            if(flyouts==null)return true;
            if(!flyouts.Restore())return false;
            flyouts.Dispose();
            flyouts=null;
            return true;
        }
#else
        void BindFlyouts(Grid panel){}
        void RefreshFlyoutSettings(){}
        void UpdateFlyouts(){}
        bool ReleaseFlyouts(){return true;}
#endif
    }
}
