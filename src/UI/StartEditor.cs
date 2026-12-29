// 2026/12/29 10:03:07  Xy9peng  图标和布局选择只启用草稿，明确区分当场应用与旧组件等待登录。
// 2026/12/28 19:41:00  Xy9peng  先预览开始按钮，保存时核验当前显示器，取消不改变正在运行的外观。
using System;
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
        readonly Button open,accept,browse;
        readonly CheckBox enabled,left;
        readonly TextBlock issue;
        readonly RadioButton[] presets=new RadioButton[4];
        readonly Func<DisplayProfile,StartOptions,bool> save;
        readonly Func<bool?> support;
        bool older;
        DisplayProfile target;
        StartOptions icon;
        internal bool IsOpen {get{return overlay.Visibility==Visibility.Visible;}}

        internal StartEditor(Grid panel,Func<DisplayProfile,StartOptions,bool> save,Func<bool?> support=null)
        {
            this.panel=panel;
            this.save=save;
            this.support=support;
            face=(Grid)panel.FindName("Interface");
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
                if(next.Requested && (icon.Style==4 && next.Preview()==null)){issue.Text=Locale.Text("FileError");return;}
                if(target!=Engine.Editing || !save(target,next)){issue.Text=Locale.Text("Error");return;}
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
            var next=new StartOptions(true,false,4,path);
            if(next.Preview()==null){issue.Text=Locale.Text("FileError");return;}
            icon=next;
            enabled.IsChecked=true;
            Draw();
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
            face.IsEnabled=false;
            overlay.Visibility=Visibility.Visible;
            Draw();
            enabled.Focus();
        }

        void Draw()
        {
            for(int i=0;i<presets.Length;i++)presets[i].IsChecked=i==icon.Style;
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
            label.Text=icon.Style==4?System.IO.Path.GetFileName(icon.FileName):Locale.Text("Browse")+"  ·  PNG / ICO";
            AutomationProperties.SetName(browse,Locale.Text("Browse")+" PNG / ICO");
            bool invalid=icon.Style==4 && icon.Preview()==null;
            bool unavailable=!Engine.NativePreferred || SystemParameters.HighContrast;
            bool on=enabled.IsChecked==true;
            bool empty=!moved && icon.Style==0;
            // 旧的任务栏组件会一直驻留到用户下次登录。允许明确保存，不能把保存等同于已应用。
            accept.Content=Locale.Text(on && !older && !unavailable?"StartApply":"StartSave");
            issue.Text=Locale.Text(!on?"StartPreview":invalid?"FileError":unavailable?"StartFallback":
                empty?"StartChoose":older?"StartLegacy":"StartApplyHint");
            accept.IsEnabled=!on || (!invalid && !unavailable && !empty);
            accept.Opacity=accept.IsEnabled?1:.52;
        }

        internal void Close()
        {
            if(!IsOpen)return;
            overlay.Visibility=Visibility.Collapsed;
            ((UniformGrid)panel.FindName("StartPresets")).Children.Clear();
            ((Image)panel.FindName("SketchGlyph")).Source=null;
            ((TextBlock)panel.FindName("StartFile")).Text="";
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
