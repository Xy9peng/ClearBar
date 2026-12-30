// 2026/12/30 16:07:00  Xy9peng  增加两项托盘调色说明和辅助功能描述。
// 2026/12/30 15:17:00  Xy9peng  托盘隐藏时同时更新关闭按钮、底部操作和唤回说明。
// 2026/12/29 17:20:05  Xy9peng  硬件加速提供行提示，面板和自有托盘菜单采用相同的拟态悬停外观。
// 2026/12/29 16:10:09  Xy9peng  为系统图标提供独立的行提示与辅助说明。
// 2026/12/29 14:17:08  Xy9peng  为主题行和下拉框提供同一说明。
// 2026/12/28 12:52:10  Xy9peng  为显示器选择和独立开关提供键盘说明与悬停提示。
using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using Forms=System.Windows.Forms;

namespace ClearBar
{
    // 使用系统悬停服务，不轮询光标。切换语言后，说明和辅助功能帮助随应用资源一起更新。
    internal static class HelpTips
    {
        internal const int Delay=500;
        static System.Windows.Media.FontFamily TipFont {get{return Locale.PanelFace;}}
        static readonly string[] Modes={"ClearHint","FrostHint","DarkHint","SplitHint","MotionHint","PictureHint","LiquidHint","GaussianHint"};
        internal static string UpdateKey {get{return Upgrade.SupportsUpdate?"UpdateHint":"StoreUpdateHint";}}
        static string ReapplyKey {get{return NativeTransport.Included?"RetryHint":"ReapplyHint";}}

        static void Timing(DependencyObject target)
        {
            ToolTipService.SetInitialShowDelay(target,Delay);
            ToolTipService.SetBetweenShowDelay(target,0);
            ToolTipService.SetShowDuration(target,15000);
            ToolTipService.SetShowOnDisabled(target,true);
        }

        internal static void Set(FrameworkElement owner,string key)
        {
            var current=owner.ToolTip as TextBlock;
            string value=Locale.Text(key);
            if(current!=null && (current.Tag as string)==key && current.Text==value) return;
            AutomationProperties.SetHelpText(owner,value);
            owner.ToolTip=new TextBlock{FontFamily=TipFont,FontSize=14,MaxWidth=310,TextWrapping=TextWrapping.Wrap,Tag=key,Text=value};
            Timing(owner);
        }

        // 未展开的工具提示不在窗口可视树内。仅在切换语言时重取现有提示的词条，保留错误/取消等动态状态。
        internal static void Refresh(DependencyObject root)
        {
            var owner=root as FrameworkElement;
            var text=owner==null?null:owner.ToolTip as TextBlock;
            if(text!=null && text.Tag is string) Set(owner,(string)text.Tag);
            foreach(object child in LogicalTreeHelper.GetChildren(root))
                if(child is FrameworkElement || child is FrameworkContentElement) Refresh((DependencyObject)child);
        }

        internal static void Show(FrameworkElement owner,string value)
        {
            var current=owner.ToolTip as TextBlock;
            if(current!=null && current.Tag==null && current.Text==value) return;
            if(current!=null && current.Tag is string) owner.ClearValue(AutomationProperties.HelpTextProperty);
            owner.ToolTip=string.IsNullOrEmpty(value)?null:new TextBlock{FontFamily=TipFont,FontSize=14,Text=value,MaxWidth=330,TextWrapping=TextWrapping.Wrap};
            Timing(owner);
        }

        static void For(Grid panel,string key,params string[] names)
        {
            foreach(string name in names) Set((FrameworkElement)panel.FindName(name),key);
        }

        // 2026/12/29 14:53:04  Xy9peng  同一滑块在切换主题时一起更新行提示和控件提示。
        /// <summary>按 panel 中的 name 查找控件，并用 key 同步控件和父行的提示与辅助功能帮助。</summary>
        internal static void Row(Grid panel,string key,string name)
        {
            var control=(FrameworkElement)panel.FindName(name);
            Set(control,key);
            Set((FrameworkElement)control.Parent,key);
        }

        /// <summary>同步面板收起动作和唤回提示。隐藏托盘图标时保留关闭和退出两个不同入口。</summary>
        internal static void TrayActions(Grid panel,bool hidden)
        {
            string key=hidden?"CBHidePanel":"CBTray";
            ((Button)panel.FindName("Hide")).SetResourceReference(ContentControl.ContentProperty,key);
            ((Button)panel.FindName("ClosePanel")).SetResourceReference(AutomationProperties.NameProperty,key);
            For(panel,hidden?"HiddenTrayHint":"TrayHint","ClosePanel","Hide");
        }

        internal static void Bind(Grid panel)
        {
            TrayActions(panel,Engine.HideTrayIcon);
            Row(panel,"HiddenTrayHint","HideTrayIcon");
            For(panel,"NoticeHint","Inbox","HomeNotice","NoticeButton");
            For(panel,"SampleHint","Sample");
            For(panel,"SceneHint","SwitchScene");
            For(panel,"RuleHint","WindowStateLink","WindowRules");
            For(panel,"DisplayHint","DisplayChoice","Independent","DisplayLabel");
            For(panel,"MaxHint","MaxWindow","MaxWindowLabel");
            For(panel,"FullHint","FullWindow","FullWindowLabel");
            var max=(ComboBox)panel.FindName("MaxWindow");
            for(int i=0;i<Modes.Length;i++)
            {
                For(panel,Modes[i],"Style"+i);
                Set((ComboBoxItem)max.Items[i+1],Modes[i]);
            }
            Set((ComboBoxItem)max.Items[0],"MaxHint");
            foreach(ComboBoxItem choice in ((ComboBox)panel.FindName("FullWindow")).Items) Set(choice,"FullHint");
            Row(panel,"SplitHint","SplitBase");
            var ends=(ComboBox)panel.FindName("SplitBase");
            for(int i=1;i<ends.Items.Count;i++) Set((ComboBoxItem)ends.Items[i],Modes[DisplayProfile.SplitChoices[i]]);
            Row(panel,"BaseHint","MediaBase");
            For(panel,"PlansHint","Browse");
            For(panel,"MediaLocal","ImportMedia");
            For(panel,"DismissHint","CloseMedia","Discard","DismissUpgrade");
            For(panel,"PositionHint","PositionSlider","PositionValue");
            For(panel,"SizeHint","SizeSlider","SizeValue");
            Row(panel,"UntintedHint","Untinted");
            For(panel,"ResetHint","ResetTint");
            For(panel,"TintHint","PickTint","ColorLabel");
            For(panel,"BarHint","BarSlider","BarLine");
            Row(panel,"InkHint","Letters");
            Row(panel,"SystemIconsHint","SystemIcons");
            Row(panel,"InputIndicatorHint","InputIndicator");
            Row(panel,"TrayArrowHint","TrayArrow");
            For(panel,ReapplyKey,"Refresh");
            For(panel,"CountInfo","SkipCount","JoinCount");
            Row(panel,Engine.SoftTheme?"DepthHint":"PanelHint","PanelSlider");
            Row(panel,"PanelThemeHint","ThemeChoice");
            Row(panel,"AccelerationHint","HardwareAcceleration");
            For(panel,"ShellHint","ShellLink");
            Row(panel,"NativeHint","Native");
            Row(panel,"OverflowHint","FollowOverflow");
            Row(panel,"MenuHint","FollowMenu");
            For(panel,"StartHint","StartSettings","StartEnable","StartAccept");
            For(panel,"StartLeft","StartLeft");
            For(panel,"MediaLocal","StartBrowse");
            For(panel,"DismissHint","StartDismiss");
            For(panel,"LoginHint","Login","LoginLabel");
            For(panel,"QuickHint","QuickLogin");
            For(panel,"LoginError","LoginFeedback");
            Row(panel,"CrashHint","RestartOnCrash");
            Row(panel,"AlertsHint","Alerts");
            Row(panel,"IntervalHint","Frequency");
            Row(panel,"NewsHint","NoticeAlerts");
            Row(panel,"DeliveryHint","DeliveryChoice");
            Row(panel,"LanguageHint","Language");
            For(panel,"ThemeHint","Stars","StarsRow","Holiday","HolidayRow");
            For(panel,"AboutHint","About");
            For(panel,"FeedbackHint","Feedback");
            For(panel,"KindHint","Kind0","Kind1","Kind2","Kind3");
            For(panel,"SubjectHint","Subject");
            For(panel,"DetailsHint","Details");
            For(panel,"DropHint","Attach","DropArea");
            For(panel,"ContactHint","Contact");
            Row(panel,"LogHint","Logging");
            For(panel,"KeepHint","Retention");
            For(panel,"ClearLogHint","ClearLog");
            For(panel,"IncludeLogHint","IncludeLog");
            For(panel,"ReviewHint","ReviewLog","Report");
            For(panel,"RemoveScope","Uninstall");
            For(panel,"FeedbackPrivacy","Submit");
            For(panel,"BackHint","BackToFeedback");
            For(panel,UpdateKey,"HomeRelease","News","RetryRelease");
            For(panel,"InstallInfo","Install","Convert");
            For(panel,Upgrade.SupportsUpdate?"WebHint":"StoreWebHint","Official","OpenManual");
            For(panel,"RollbackHint","Rollback");
            For(panel,"CancelHint","CancelTransfer");
            For(panel,"RefreshHint","RefreshNotice");
            For(panel,"ExpandHint","ToggleHistory","MoreHistory");
            For(panel,"NavigateHint","Navigate");
            For(panel,"QuitHint","Quit");
            For(panel,"SpectrumHint","Spectrum");
            For(panel,"HueHint","Hue");
            For(panel,"HexHint","HexValue");
            For(panel,"PickHint","Dropper");
            For(panel,"ApplyHint","AcceptTint");
            var link=(Hyperlink)panel.FindName("RepoLink");
            link.SetResourceReference(Hyperlink.ToolTipProperty,"CBSiteHint");
            Timing(link);
        }

        // 仅澄栏自身的托盘右键菜单使用 WinForms。等待只在菜单项目上开始，离开或关闭时立即停止。
        internal static void BindTray(Forms.ContextMenuStrip menu)
        {
            menu.ShowItemToolTips=false;
            var wait=new Forms.Timer{Interval=Delay};
            Forms.ToolStripItem active=null;
            Forms.ToolTip tip=null;
            ToolTip softTip=null;
            Action clear=delegate
            {
                wait.Stop();
                active=null;
                if(softTip!=null)
                {
                    softTip.IsOpen=false;
                    softTip=null;
                }
                wait.Interval=Delay;
                if(tip!=null && !menu.IsDisposed && menu.IsHandleCreated) tip.Hide(menu);
            };
            foreach(Forms.ToolStripItem item in menu.Items)
            {
                if(item is Forms.ToolStripSeparator) continue;
                item.MouseEnter+=delegate
                {
                    clear();
                    active=item;
                    wait.Start();
                };
                item.MouseLeave+=delegate{if(active==item) clear();};
            }
            wait.Tick+=delegate
            {
                wait.Stop();
                if(softTip!=null)
                {
                    clear();
                    return;
                }
                if(active==null || !menu.Visible || !active.Selected || string.IsNullOrEmpty(active.ToolTipText)) return;
                if(Engine.Look!=PanelLook.Simple && !SystemParameters.HighContrast)
                {
                    // 仅为本程序的菜单显示同一张说明卡。保持系统定位，不轮询鼠标，关闭菜单立即收起。
                    softTip=new ToolTip
                    {
                        Placement=System.Windows.Controls.Primitives.PlacementMode.MousePoint,
                        Content=new TextBlock{FontFamily=TipFont,FontSize=14,MaxWidth=310,
                            TextWrapping=TextWrapping.Wrap,Text=active.ToolTipText}
                    };
                    softTip.IsOpen=true;
                    wait.Interval=15000;
                    wait.Start();
                    return;
                }
                if(tip==null) tip=new Forms.ToolTip{ShowAlways=true};
                tip.Show(active.ToolTipText,menu,15000);
            };
            menu.Closed+=delegate{clear();};
            menu.Disposed+=delegate{clear();wait.Dispose();if(tip!=null) tip.Dispose();};
        }

        internal static void TranslateTray(Forms.ToolStripItemCollection items)
        {
            items[0].ToolTipText=Locale.Text("OpenHint");
            for(int i=0;i<Modes.Length;i++) items[i+2].ToolTipText=Locale.Text(Modes[i]);
            items[2+Modes.Length].ToolTipText=Locale.Text(ReapplyKey);
            items[items.Count-4].ToolTipText=Locale.Text(UpdateKey);
            items[items.Count-3].ToolTipText=Locale.Text("NoticeHint");
            items[items.Count-1].ToolTipText=Locale.Text("QuitHint");
        }
    }
}
