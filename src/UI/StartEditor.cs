// 2026/12/30 16:20:00  Xy9peng  编辑开始按钮时保留真实面板底色并隔离上一层文字。
// 2026/12/30 15:17:00  Xy9peng  导入记录独立于各屏草稿，切换样式后仍能按缩略图重新选择。
// 2026/12/29 10:03:07  Xy9peng  图标和布局选择只启用草稿，明确区分当场应用与旧组件等待登录。
// 2026/12/28 19:41:00  Xy9peng  先预览开始按钮，保存时核验当前显示器，取消不改变正在运行的外观。
using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Controls.Primitives;

namespace ClearBar
{
    internal sealed class StartEditor
    {
        readonly Grid panel,overlay,face;
        readonly Border shellCard;
        readonly Button open,accept,browse;
        readonly CheckBox enabled,left;
        readonly TextBlock issue,missing;
        readonly UniformGrid entries;
        readonly Action historyChanged;
        int revision;
        internal Task Loading {get;private set;}
        readonly RadioButton[] presets=new RadioButton[4];
        readonly Func<DisplayProfile,StartOptions,bool> save;
        readonly Func<bool?> support;
        bool older;
        DisplayProfile target;
        StartOptions icon;
        internal bool IsOpen {get{return overlay.Visibility==Visibility.Visible;}}

        internal StartEditor(Grid panel,Func<DisplayProfile,StartOptions,bool> save,Func<bool?> support=null,Action historyChanged=null)
        {
            this.panel=panel;
            this.save=save;
            this.support=support;
            this.historyChanged=historyChanged;
            entries=(UniformGrid)panel.FindName("StartHistory");
            missing=(TextBlock)panel.FindName("StartMissing");
            face=(Grid)panel.FindName("Interface");
            shellCard=(Border)panel.FindName("ShellCard");
            overlay=(Grid)panel.FindName("StartEditor");
            open=(Button)panel.FindName("StartSettings");
            open.Visibility=NativeTransport.Included?Visibility.Visible:Visibility.Collapsed;
            enabled=(CheckBox)panel.FindName("StartEnable");
            left=(CheckBox)panel.FindName("StartLeft");
            issue=(TextBlock)panel.FindName("StartIssue");
            accept=(Button)panel.FindName("StartAccept");
            browse=(Button)panel.FindName("StartBrowse");
            open.Click+=delegate{Open();};
            enabled.Click+=delegate{Draw();};
            left.Click+=delegate
            {
                enabled.IsChecked=left.IsChecked==true || icon.Style!=0;
                Draw();
            };
            ((Button)panel.FindName("StartDismiss")).Click+=delegate{Close();};
            accept.Click+=delegate
            {
                if(!accept.IsEnabled)return;
                var next=new StartOptions(enabled.IsChecked==true,left.IsChecked==true,icon.Style,icon.FileName);
                if(next.Requested && (icon.Style==4 && next.Preview()==null)){ShowIssue("FileError",true);return;}
                if(target!=Engine.Editing || !save(target,next)){ShowIssue("Error",true);return;}
                Close();
            };
            browse.Click+=delegate
            {
                var file=new Microsoft.Win32.OpenFileDialog{Filter="PNG, ICO|*.png;*.ico",CheckFileExists=true};
                if(file.ShowDialog(Window.GetWindow(panel))==true && IsOpen) Import(file.FileName);
            };
            overlay.PreviewKeyDown+=delegate(object sender,KeyEventArgs e)
            {
                if(e.Key==Key.Escape){e.Handled=true;Close();}
            };
            overlay.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e)
            {
                if(e.OriginalSource==overlay){e.Handled=true;Close();}
            };
        }

        internal void Import(string path)
        {
            if(!IsOpen)return;
            var next=new StartOptions(true,false,4,path);
            if(next.Preview()==null){ShowIssue("FileError",true);return;}
            if(Engine.RecentMedia.RememberIcon(path))
            {
                if(historyChanged!=null)historyChanged();
                missing.Visibility=Visibility.Collapsed;
                ShowHistory();
            }
            icon=next;
            enabled.IsChecked=true;
            Draw();
        }

        /// <summary>在开始按钮弹层内列出已导入的图标。选择只改变预览，移除只更新历史。</summary>
        void ShowHistory()
        {
            int stamp=++revision;
            var paths=Engine.RecentMedia.Icons;
            entries.Children.Clear();
            ((StackPanel)panel.FindName("StartLibrary")).Visibility=paths.Length==0?Visibility.Collapsed:Visibility.Visible;
            ((ScrollViewer)panel.FindName("StartHistoryScroll")).ScrollToTop();
            foreach(string file in paths)
            {
                string path=file;
                string name=Path.GetFileName(path);
                var row=new DockPanel{Tag=path,Margin=new Thickness(2,2,2,3),Height=43};
                var remove=new Button{Content="×",Width=28,Height=30,Padding=new Thickness(0),FontSize=18};
                AutomationProperties.SetName(remove,Locale.Text("ForgetMedia")+" · "+name);
                HelpTips.Set(remove,"ForgetMedia");
                DockPanel.SetDock(remove,Dock.Right);
                remove.Click+=delegate
                {
                    if(Engine.RecentMedia.ForgetIcon(path) && historyChanged!=null)historyChanged();
                    ShowHistory();
                    Draw();
                    browse.Focus();
                };
                row.Children.Add(remove);
                var content=new DockPanel{Width=124};
                content.Children.Add(new Image{Width=26,Height=26,Margin=new Thickness(0,0,7,0)});
                content.Children.Add(new TextBlock{Text=name,FontSize=14,TextTrimming=TextTrimming.CharacterEllipsis,
                    VerticalAlignment=VerticalAlignment.Center});
                var select=new Button{Content=content,Padding=new Thickness(5,0,5,0)};
                AutomationProperties.SetName(select,Locale.Text("UseMedia")+" · "+name);
                HelpTips.Show(select,Locale.Text("UseMedia")+"\n"+path);
                select.Click+=delegate
                {
                    var choice=new StartOptions(true,false,4,path);
                    if(choice.Preview()==null)
                    {
                        ShowIssue("MediaUnavailable",true);
                        ShowHistory();
                        MarkSelection();
                        return;
                    }
                    icon=choice;
                    enabled.IsChecked=true;
                    Draw();
                };
                row.Children.Add(select);
                entries.Children.Add(row);
            }
            Loading=LoadHistory(paths,stamp);
        }

        /// <summary>后台逐张生成冻结缩略图，关闭或再次导入后丢弃旧批次。仅删除本地磁盘已确认丢失的路径。</summary>
        async Task LoadHistory(string[] paths,int stamp)
        {
            string absent="";
            int index=0;
            foreach(string path in paths)
            {
                var state=MediaHistory.State.Unavailable;
                var source=await Task.Run(delegate
                {
                    state=MediaHistory.Inspect(path,true,false,true);
                    return state==MediaHistory.State.Ready?new StartOptions(true,false,4,path).Preview():null;
                });
                if(stamp!=revision)return;
                var row=(DockPanel)entries.Children[index];
                if(state==MediaHistory.State.Missing)
                {
                    if(Engine.RecentMedia.ForgetIcon(path) && historyChanged!=null)historyChanged();
                    entries.Children.RemoveAt(index);
                    if(entries.Children.Count==0)((StackPanel)panel.FindName("StartLibrary")).Visibility=Visibility.Collapsed;
                    absent+=(absent.Length==0?"":" · ")+Path.GetFileName(path);
                    missing.Text=Locale.Text("MediaRemoved")+" "+absent;
                    missing.Visibility=Visibility.Visible;
                    continue;
                }
                var select=(Button)row.Children[1];
                ((Image)((DockPanel)select.Content).Children[0]).Source=source;
                if(source==null)HelpTips.Show(select,Locale.Text("MediaUnavailable")+"\n"+path);
                index++;
            }
        }

        /// <summary>按草稿路径更新选中状态，不重新解码列表。</summary>
        void MarkSelection()
        {
            foreach(DockPanel row in entries.Children)
            {
                bool selected=icon.Style==4 && string.Equals((string)row.Tag,icon.FileName,StringComparison.OrdinalIgnoreCase);
                var select=(Button)row.Children[1];
                select.SetResourceReference(Control.BackgroundProperty,selected?"PanelPrimary":"PanelControl");
                select.SetResourceReference(Control.ForegroundProperty,selected?"PanelPrimaryText":"PanelInk");
            }
        }

        /// <summary>仅错误或需处理的状态使用警示色，正常的关闭和预览说明跟随当前主题。</summary>
        void ShowIssue(string key,bool warning)
        {
            issue.SetResourceReference(TextBlock.ForegroundProperty,warning?"PanelWarn":"PanelSubtle");
            issue.Text=Locale.Text(key);
        }

        internal void Open()
        {
            target=Engine.Editing;
            older=support!=null && support()==false;
            enabled.IsChecked=target.Start.Enabled;
            left.IsChecked=target.Start.Left;
            icon=target.Start;
            var list=(UniformGrid)panel.FindName("StartPresets");
            list.Children.Clear();
            string[] names={"Reset","StartTile","StartTide","StartStar"};
            for(int i=0;i<presets.Length;i++)
            {
                var choice=new StartOptions(true,false,i,"");
                var item=new RadioButton{Content=Locale.Text(names[i]),GroupName="StartPresets",FontSize=15,
                    Margin=new Thickness(1),Height=68,Padding=new Thickness(0),
                    Tag=new Image{Source=choice.Preview(),Height=30,Width=30,Margin=new Thickness(0,0,0,4)}};
                HelpTips.Set(item,names[i]);
                item.Click+=delegate
                {
                    icon=choice;
                    enabled.IsChecked=choice.Style!=0 || left.IsChecked==true;
                    Draw();
                };
                presets[i]=item;
                list.Children.Add(item);
            }
            // 玻璃主题下隐藏上一张卡片的文字，保留原有滚动位置、页眉和真实桌面背景。
            shellCard.Visibility=Visibility.Hidden;
            face.IsEnabled=false;
            overlay.Visibility=Visibility.Visible;
            ((ScrollViewer)panel.FindName("StartScroll")).ScrollToTop();
            ShowHistory();
            Draw();
            enabled.Focus();
        }

        void Draw()
        {
            for(int i=0;i<presets.Length;i++)presets[i].IsChecked=i==icon.Style;
            MarkSelection();
            bool moved=left.IsChecked==true;
            var glyph=(Image)panel.FindName("SketchGlyph");
            glyph.Source=icon.Preview()??StartOptions.Off.Preview();
            Canvas.SetLeft(glyph,moved?9:122);
            Canvas.SetLeft((Canvas)panel.FindName("SketchApps"),moved?138:153);
            ((Border)panel.FindName("SketchLeft")).Visibility=moved?Visibility.Visible:Visibility.Collapsed;
            var center=(Border)panel.FindName("SketchCenter");
            center.Width=moved?116:144;
            Canvas.SetLeft(center,moved?120:106);
            var label=(TextBlock)panel.FindName("StartFile");
            label.Text=Locale.Text("ImportMedia")+"  ·  "+(icon.Style==4?Path.GetFileName(icon.FileName):"PNG / ICO");
            AutomationProperties.SetName(browse,Locale.Text("Browse")+" PNG / ICO");
            bool invalid=icon.Style==4 && icon.Preview()==null;
            bool unavailable=!Engine.NativePreferred || SystemParameters.HighContrast;
            bool on=enabled.IsChecked==true;
            bool empty=!moved && icon.Style==0;
            // 旧的任务栏组件会一直驻留到用户下次登录。允许明确保存，不能把保存等同于已应用。
            accept.Content=Locale.Text(on && !older && !unavailable?"StartApply":"StartSave");
            ShowIssue(!on?"StartPreview":invalid?"FileError":unavailable?"StartFallback":
                empty?"StartChoose":older?"StartLegacy":"StartApplyHint",on && (invalid || unavailable || empty || older));
            accept.IsEnabled=!on || (!invalid && !unavailable && !empty);
            accept.Opacity=accept.IsEnabled?1:.52;
        }

        internal void Close()
        {
            if(!IsOpen)return;
            revision++;
            entries.Children.Clear();
            missing.Text="";
            missing.Visibility=Visibility.Collapsed;
            overlay.Visibility=Visibility.Collapsed;
            ((UniformGrid)panel.FindName("StartPresets")).Children.Clear();
            ((Image)panel.FindName("SketchGlyph")).Source=null;
            ((TextBlock)panel.FindName("StartFile")).Text="";
            shellCard.Visibility=Visibility.Visible;
            face.IsEnabled=true;
            target=null;
            icon=null;
            if(open.IsVisible)open.Focus();
        }

        internal static void Preview(StartOptions options,Canvas apps,Canvas island,bool split,bool available,bool layout=true)
        {
            var image=(Image)apps.Children[0];
            image.Source=available && options.Enabled && options.Style!=0?options.Preview():null;
            bool moved=available && layout && options.Enabled && options.Left && (options.Style==0 || image.Source!=null);
            image.Visibility=image.Source==null?Visibility.Collapsed:Visibility.Visible;
            apps.Children[1].Visibility=image.Source==null?Visibility.Visible:Visibility.Collapsed;
            double origin=moved?(split?147:112):(split?22:131);
            Canvas.SetLeft(apps,origin);
            Canvas.SetLeft(image,moved?18-origin:0);
            Canvas.SetLeft(apps.Children[1],moved?18-origin:0);
            island.Children[0].Visibility=moved?Visibility.Visible:Visibility.Collapsed;
            ((Border)island.Children[1]).Width=moved?56:134;
        }
    }
}
