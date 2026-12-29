// 2026/12/28 12:52:10  Xy9peng  缺失媒体提示仅归属于触发它的屏幕。
using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace ClearBar
{
    // 列表使用原文件路径，小图仅供选择时辨认，不生成媒体副本。
    internal sealed class MediaChooser
    {
        readonly Grid overlay,face;
        readonly Button browse,import;
        readonly TextBlock heading,formats,empty,issue;
        readonly ScrollViewer scroll;
        readonly StackPanel list;
        readonly MediaCovers covers;
        readonly Action<int,bool> changed;
        string[] removed {get{return Engine.Editing.Removed;}}
        string inspected;
        int mode,revision;
        bool Picture { get {return mode==Engine.Picture;} }
        internal bool IsOpen { get {return overlay.Visibility==Visibility.Visible;} }
        internal string RemovedName(int selected){return removed[selected==Engine.Picture?1:0];}

        internal MediaChooser(Grid panel,Action<int,bool> changed)
        {
            this.changed=changed;
            overlay=(Grid)panel.FindName("MediaChooser");
            face=(Grid)panel.FindName("Interface");
            heading=(TextBlock)panel.FindName("MediaHeading");
            formats=(TextBlock)panel.FindName("MediaFormats");
            issue=(TextBlock)panel.FindName("MediaIssue");
            empty=(TextBlock)panel.FindName("EmptyMedia");
            scroll=(ScrollViewer)panel.FindName("MediaScroll");
            covers=new MediaCovers(scroll);
            list=(StackPanel)panel.FindName("MediaEntries");
            browse=(Button)panel.FindName("Browse");
            import=(Button)panel.FindName("ImportMedia");
            import.Click+=delegate{Import();};
            ((Button)panel.FindName("CloseMedia")).Click+=delegate{Close();};
            overlay.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e)
            {
                if(e.OriginalSource==overlay){e.Handled=true;Close();}
            };
            overlay.PreviewKeyDown+=delegate(object sender,KeyEventArgs e)
            {
                if(e.Key==Key.Escape){e.Handled=true;Close();}
            };
        }

        internal void Close()
        {
            revision++;
            inspected=null;
            if(!IsOpen) return;
            bool restore=overlay.IsKeyboardFocusWithin;
            overlay.Visibility=Visibility.Collapsed;
            covers.Clear();
            list.Children.Clear();
            Warn("");
            face.IsEnabled=true;
            if(restore && browse.IsVisible) browse.Focus();
        }

        void Warn(string text)
        {
            issue.Text=text;
            HelpTips.Show(issue,text);
            ((Border)issue.Parent).Visibility=text.Length==0?Visibility.Collapsed:Visibility.Visible;
        }

        // 解码失败不代表文件丢失。先在后台确认，再检查当前选中项有没有变化。
        internal async Task VerifyFailure(int selected)
        {
            if(IsOpen || !Engine.IsMedia(selected)) return;
            string path=Engine.MediaFile(selected);
            if(string.IsNullOrEmpty(path) || inspected==path) return;
            inspected=path;
            int stamp=revision;
            bool picture=selected==Engine.Picture;
            var state=await Task.Run(()=>MediaHistory.Inspect(path,picture));
            if(stamp!=revision || state!=MediaHistory.State.Missing || Engine.MediaFile(selected)!=path) return;
            removed[picture?1:0]=Path.GetFileName(path);
            Engine.ForgetMedia(selected,path);
            changed(selected,true);
        }

        // 只在用户打开时检查这一类路径。切换模式、关闭或重新选择都会作废在途结果。
        internal async Task Open(int selected)
        {
            if(!Engine.IsMedia(selected) || IsOpen || !face.IsEnabled) return;
            mode=selected;
            int stamp=++revision;
            face.IsEnabled=false;
            overlay.Visibility=Visibility.Visible;
            heading.Text=Locale.Text(Picture?"ImagePlans":"MotionPlans");
            formats.Text=Picture?"PNG  ·  JPEG  ·  BMP":"GIF  ·  MP4  ·  M4V  ·  WMV";
            string name=RemovedName(selected);
            if(!string.IsNullOrEmpty(name)) Warn(Locale.Text("MediaRemoved")+"\n"+name);
            Render();
            scroll.ScrollToTop();
            if(import.IsVisible) import.Focus();
            await CheckEntries(stamp);
        }

        async Task CheckEntries(int stamp)
        {
            var paths=Engine.RecentMedia.Snapshot(Picture);
            if(paths.Length==0) return;
            bool picture=Picture;
            var missing=await Task.Run(()=>Array.FindAll(paths,p=>MediaHistory.Inspect(p,picture)==MediaHistory.State.Missing));
            if(revision==stamp && missing.Length>0) Forget(missing,true);
        }

        async void Import()
        {
            if(!IsOpen) return;
            // 原生文件对话框仍会分派 WPF 回调。让尚未结束的列表扫描失效，避免覆盖刚选的文件。
            int stamp=++revision;
            var dialog=new Microsoft.Win32.OpenFileDialog {
                Title=Locale.Text("ImportMedia"),
                Filter=Picture?"PNG · JPEG · BMP|*.png;*.jpg;*.jpeg;*.bmp":"GIF · MP4 · M4V · WMV|*.gif;*.mp4;*.m4v;*.wmv",
                CheckFileExists=true,Multiselect=false
            };
            try
            {
                bool selected=dialog.ShowDialog(Window.GetWindow(overlay))==true;
                if(stamp!=revision) return;
                if(selected) await Select(dialog.FileName);
                else await CheckEntries(stamp);
            }
            catch(Exception){if(revision==stamp) Warn(Locale.Text("MediaUnavailable"));}
        }

        internal async Task Select(string path)
        {
            if(!IsOpen) return;
            int stamp=++revision;
            bool picture=Picture;
            var state=await Task.Run(()=>MediaHistory.Inspect(path,picture,true));
            if(stamp!=revision) return;
            if(state==MediaHistory.State.Missing){Forget(new[]{path},true);return;}
            if(state!=MediaHistory.State.Ready){Warn(Locale.Text("MediaUnavailable"));return;}
            inspected=null;
            removed[picture?1:0]=null;
            Engine.SelectMedia(mode,path);
            Close();
            changed(mode,true);
        }

        void Forget(string[] paths,bool missing)
        {
            revision++;
            if(missing) Warn(Locale.Text("MediaRemoved")+"\n"+string.Join(" · ",Array.ConvertAll(paths,Path.GetFileName)));
            int count=Engine.RecentMedia.Count(Picture);
            bool reset=false;
            foreach(string path in paths)
            {
                if(!Engine.ForgetMedia(mode,path)) continue;
                removed[Picture?1:0]=missing?Path.GetFileName(path):null;
                reset=true;
            }
            if(reset || count!=Engine.RecentMedia.Count(Picture)) changed(mode,reset);
            Render();
            if(!overlay.IsKeyboardFocusWithin && import.IsVisible) import.Focus();
        }

        // 长目录优先保留末级文件夹，完整路径在悬停说明里。
        static string Folder(string path)
        {
            string dir=path.Substring(0,Math.Max(3,path.LastIndexOf('\\')));
            if(dir.Length<=22) return dir;
            return dir.Substring(0,3)+"…"+dir.Substring(dir.LastIndexOf('\\'));
        }

        void Render()
        {
            covers.Clear();
            list.Children.Clear();
            foreach(string path in Engine.RecentMedia.Snapshot(Picture))
            {
                bool selected=string.Equals(Engine.MediaFile(mode),path,StringComparison.OrdinalIgnoreCase);
                var row=new DockPanel{Margin=new Thickness(0,0,0,6)};
                var remove=new Button{Width=30,Height=30,Margin=new Thickness(4,0,0,0),Padding=new Thickness(0),
                    FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=14,Content="\uE711",Foreground=new SolidColorBrush(Color.FromRgb(70,93,115))};
                AutomationProperties.SetName(remove,Locale.Text("ForgetMedia")+" · "+Path.GetFileName(path));
                HelpTips.Set(remove,"ForgetMedia");
                remove.Click+=delegate{Forget(new[]{path},false);};
                DockPanel.SetDock(remove,Dock.Right);
                row.Children.Add(remove);
                var content=new DockPanel{Width=282};
                var tile=covers.Add(path,Picture);
                DockPanel.SetDock(tile,Dock.Left);
                content.Children.Add(tile);
                var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
                content.Children.Add(text);
                var label=(selected?"✓  ":"")+Path.GetFileName(path);
                text.Children.Add(new TextBlock{Text=label,FontSize=16,FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis});
                text.Children.Add(new TextBlock{Text=Folder(path),FontSize=13,Foreground=new SolidColorBrush(Color.FromRgb(53,83,106)),
                    Margin=new Thickness(0,2,0,0),TextTrimming=TextTrimming.CharacterEllipsis});
                // 2026/12/29 15:23:23  Xy9peng  媒体列表沿用当前主题的内容底色和选中状态。
                var open=new Button{Content=content,Padding=new Thickness(8)};
                open.SetResourceReference(Control.BackgroundProperty,selected?"MenuSelected":"PanelPaper");
                open.SetResourceReference(Control.ForegroundProperty,selected?"PanelActive":"PanelInk");
                AutomationProperties.SetName(open,label);
                HelpTips.Show(open,Locale.Text("UseMedia")+"\n"+path);
                open.Click+=async delegate{await Select(path);};
                row.Children.Add(open);
                list.Children.Add(row);
            }
            empty.Visibility=list.Children.Count==0?Visibility.Visible:Visibility.Collapsed;
        }
    }
}
