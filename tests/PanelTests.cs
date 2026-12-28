using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ClearBar;

partial class Tests
{
    static void CheckStartSettings()
    {
        var map=new DisplayMap();
        Assert(!map.Shared.Start.Requested && map.Shared.Start.Packet(1)==null,"defaults do not send start requests");
        string id=new string('a',64);
        map.Shared.Start=new StartOptions(true,true,0,"");
        map.Independent=true;
        var profile=map.Resolve(id);
        profile.Start=new StartOptions(true,false,2,"");
        var copy=new DisplayMap();
        copy.Read(map.Append(new string[32]));
        Assert(copy.Shared.Start.Left && !copy.Resolve(id).Start.Left && copy.Resolve(id).Start.Style==2 &&
            copy.Resolve(id).Start.Requested,"left layout and icon round-trip per display");
        Assert(!StartOptions.Parse("start-v1|shared|1|1|4|https://invalid/x.png".Split('|')).Requested &&
            !StartOptions.Parse("start-v1|shared|1|1|5|".Split('|')).Requested &&
            !StartOptions.Parse(@"start-v1|shared|1|0|4|\\remote\folder\icon.ico".Split('|')).Requested,
            "invalid icon config stays off");
        for(int i=1;i<=3;i++)
        {
            var style=new StartOptions(true,true,i,"");
            var packet=style.Packet(0x123);
            Assert(packet!=null && packet.Length==9224 && packet[4]==3 && BitConverter.ToInt32(packet,0)==0x123 &&
                style.Preview().IsFrozen,"preset produces fixed BGRA packet "+i);
        }
        string path=Path.Combine(Path.GetTempPath(),"Start-"+Guid.NewGuid().ToString("N")+".png");
        string ico=Path.ChangeExtension(path,".ico");
        try
        {
            using(var file=File.Create(path))
            {
                var encoder=new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(StartOptions.Off.Preview()));
                encoder.Save(file);
            }
            using(var file=File.Create(ico)) System.Drawing.SystemIcons.Information.Save(file);
            var png=new StartOptions(true,false,4,path);
            var icon=new StartOptions(true,false,4,ico);
            Assert(png.Packet(2)!=null && png.Packet(2)[4]==2 && icon.Packet(3)!=null,"PNG and ICO imported as pixels only");
            File.WriteAllText(path,"invalid");
            Assert(new StartOptions(true,true,4,path).Packet(1)==null,"damaged import blocks both changes");
            File.Delete(path);
            Assert(new StartOptions(true,true,4,path).Packet(1)==null,"missing import retains system button");
        }
        finally {File.Delete(path);File.Delete(ico);}
        if(SystemParameters.HighContrast)return;
        var api=new TestTransport{Displays=1,Receivers=1,Older=true};
        var native=new NativeTaskbar(api);
        var client=(IntPtr)7;
        Assert(native.Apply(client,1,35,null,profile)==NativeResult.Active && !native.StartApplied && api.Current[(IntPtr)1]==(2|(65<<8)),
            "older receiver keeps requested material without replacing Start");
        api.Older=false;
        native.Retry();
        Assert(native.Apply(client,1,35,null,profile)==NativeResult.Active && !native.StartApplied && api.Failures==0,
            "ambiguous button is not a background error");
        api.RecognizeStart=true;
        Assert(native.Apply(client,1,35,null,profile)==NativeResult.Active && !native.StartApplied,
            "failed start does not keep trying each heartbeat");
        native.Retry();
        Assert(native.Apply(client,Engine.Split,0,null,map.Shared)==NativeResult.Active && native.StartMoved &&
            native.Restore(client) && !native.StartMoved && !native.StartApplied,"split request and restore track real button acknowledgement");
    }

    static void CheckStartEditor(Grid panel)
    {
        var old=Engine.Editing;
        bool preferred=Engine.NativePreferred;
        var current=new DisplayProfile();
        Engine.Editing=current;
        Engine.NativePreferred=true;
        try
        {
            bool? supports=null;
            var editor=new StartEditor(panel,delegate(DisplayProfile target,StartOptions choice)
            {
                target.Start=choice;
                return true;
            },delegate{return supports;});
            editor.Open();
            var left=(CheckBox)panel.FindName("StartLeft");
            var enabled=(CheckBox)panel.FindName("StartEnable");
            var accept=(Button)panel.FindName("StartAccept");
            var presets=(System.Windows.Controls.Primitives.UniformGrid)panel.FindName("StartPresets");
            var glyph=(Image)panel.FindName("SketchGlyph");
            Assert(enabled.IsChecked==false && presets.Children.Count==4 && glyph.Source!=null &&
                (((Button)panel.FindName("StartSettings")).Visibility==Visibility.Visible)==NativeTransport.Included,
                "start editor defaults and channel "+Locale.Codes[Locale.Index]);
            left.IsChecked=true;
            ((RadioButton)presets.Children[2]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(Canvas.GetLeft(glyph)==9 && !current.Start.Requested,"draft has no live effects");
            editor.Close();
            supports=false;
            editor.Open();
            enabled.IsChecked=true;
            ((RadioButton)presets.Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(!accept.IsEnabled && ((TextBlock)panel.FindName("StartIssue")).Text==Locale.Text("StartLegacy") &&
                !current.Start.Requested,"old endpoint blocks only applying experimental changes "+Locale.Codes[Locale.Index]);
            editor.Close();
            supports=true;
            editor.Open();
            Assert(left.IsChecked==false && Canvas.GetLeft(glyph)>100,"dismiss rolls back start preview");
            enabled.IsChecked=true;
            left.IsChecked=true;
            ((RadioButton)presets.Children[3]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            panel.Measure(new Size(464,716));
            panel.Arrange(new Rect(0,0,464,716));
            panel.UpdateLayout();
            Assert(accept.ActualWidth>80 && enabled.ActualWidth>15 && glyph.ActualWidth>15,
                "localized start controls fit "+Locale.Codes[Locale.Index]);
            if(!SystemParameters.HighContrast)
            {
                accept.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert(current.Start.Left && current.Start.Style==3 && !editor.IsOpen,"start editor commits explicit selection");
            }
            editor.Close();
        }
        finally {Engine.Editing=old;Engine.NativePreferred=preferred;}
    }

    static void CheckRecentMedia()
    {
        string[] saved=Engine.Encode(0,Engine.RestartOnCrash);
        try
        {
            string[] legacy=new string[31];
            Array.Copy(saved,legacy,31);
            legacy[5]=@"Z:\media\a.gif";
            legacy[10]=@"Z:\图片\a.PNG";
            Engine.Decode(legacy);
            Assert(Engine.RecentMedia.Snapshot(false)[0]==legacy[5] && Engine.RecentMedia.Snapshot(true)[0]==legacy[10],
                "legacy animation and image are available without reading the drive");
            Engine.SelectMedia(Engine.Motion,@"Z:\media\b.mp4");
            Engine.SelectMedia(Engine.Picture,@"Z:\b\same.jpg");
            Engine.SelectMedia(Engine.Picture,@"Z:\a\same.jpg");
            Engine.SelectMedia(Engine.Picture,@"z:\B\SAME.JPG");
            string[] recent=Engine.RecentMedia.Snapshot(true);
            Assert(recent.Length==3 && recent[0]==@"z:\B\SAME.JPG" && recent[1]==@"Z:\a\same.jpg" &&
                Engine.RecentMedia.Snapshot(false).Length==2,"recent files separate by type, deduplicate paths and promote on reuse");
            var lines=Engine.Encode(Engine.Picture,true);
            Engine.Decode(lines);
            Assert(lines.Length==35 && lines[31]=="media-v1" && lines[5]==@"Z:\media\b.mp4" &&
                lines[10]==recent[0] && Engine.RecentMedia.Snapshot(true)[2]==legacy[10] &&
                Engine.RecentMedia.Snapshot(false)[1]==legacy[5],"recent paths round trip with .12 slots intact");
            string detail;
            string summary=Diagnostics.Snapshot(Engine.Picture,2,0,true,out detail,
                Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".log"));
            string report=(summary+detail).ToLowerInvariant();
            Assert(!report.Contains(@"z:\") && !report.Contains("same.jpg") && !report.Contains("a.png") &&
                !report.Contains("b.mp4") && !report.Contains("a.gif"),"diagnostic text excludes active and recent media paths");
            Assert(!Engine.ForgetMedia(Engine.Picture,recent[1]) && Engine.PicturePath==recent[0] &&
                Engine.ForgetMedia(Engine.Picture,recent[0]) && Engine.PicturePath=="" && Engine.MediaPath==lines[5],
                "removing a different preset does not stop the active file");
            Engine.Decode(Engine.Encode(Engine.Picture,true));
            Assert(Engine.PicturePath=="" && Engine.RecentMedia.Snapshot(true).Length==1,
                "removing the active preset does not choose a replacement on restart");
            foreach(string path in new[]{@"\\host\photo.png",@"\\?\Z:\photo.png","https://example.invalid/x.png",
                @"Z:\a.gif",@"Z:\file:stream.png","Z:\\a\r\nb.png",@"Z:\*.png","relative.png"})
                Engine.SelectMedia(Engine.Picture,path);
            Assert(Engine.PicturePath=="" && Engine.RecentMedia.Snapshot(true).Length==1,
                "recent files reject device, network, malformed and wrong-type paths");
            for(int i=0;i<MediaHistory.Limit+7;i++)
            {
                Engine.SelectMedia(Engine.Motion,@"Z:\m\"+i+".gif");
                Engine.SelectMedia(Engine.Picture,@"Z:\p\"+i+".png");
            }
            Engine.Decode(Engine.Encode(Engine.Picture,true));
            var motion=Engine.RecentMedia.Snapshot(false);
            var pictures=Engine.RecentMedia.Snapshot(true);
            Assert(motion.Length==MediaHistory.Limit && pictures.Length==MediaHistory.Limit &&
                motion[motion.Length-1]==@"Z:\m\7.gif" && pictures[pictures.Length-1]==@"Z:\p\7.png",
                "recent media bounded separately after restart");
            Array.Resize(ref lines,39);
            lines[35]="M|https://example.invalid/m.mp4";
            lines[36]="X|Z:\\bad.png";
            lines[37]="P|Z:\\file.m4v";
            lines[38]="P|";
            Engine.Decode(lines);
            Assert(Engine.RecentMedia.Snapshot(true).Length==3 && Engine.RecentMedia.Snapshot(false).Length==2,
                "broken recent entries do not corrupt good selections");
        }
        finally{Engine.Decode(saved);}
    }

    static void CheckHelp(Grid panel,string template)
    {
        string locale=Locale.Codes[Locale.Index];
        int count=0;
        foreach(Match control in Regex.Matches(template,"<(?:Button|RadioButton|CheckBox|Slider|ComboBox|TextBox)\\s+[^>]*?x:Name=\"(\\w+)\""))
        {
            string name=control.Groups[1].Value;
            var owner=(FrameworkElement)panel.FindName(name);
            var tip=owner.ToolTip as TextBlock;
            if(tip==null || string.IsNullOrWhiteSpace(tip.Text) || tip.Text!=Locale.Text((string)tip.Tag) ||
                tip.Text!=AutomationProperties.GetHelpText(owner) || ToolTipService.GetInitialShowDelay(owner)!=500 ||
                ToolTipService.GetBetweenShowDelay(owner)!=0 || tip.TextWrapping!=TextWrapping.Wrap)
                throw new InvalidDataException("Missing help for "+name+" in "+locale);
            count++;
        }
        Assert(count>=65,"500 ms localized hover and accessibility help for "+count+" controls "+locale);
        // 只构造菜单项并检查本地化，不显示菜单、不创建托盘图标。
        using(var menu=new System.Windows.Forms.ContextMenuStrip())
        {
            for(int i=0;i<16;i++)
            {
                if(i==1 || i==11 || i==14) menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
                else menu.Items.Add("item");
            }
            HelpTips.BindTray(menu);
            HelpTips.TranslateTray(menu.Items);
            Assert(menu.Items[0].ToolTipText==Locale.Text("OpenHint") && menu.Items[6].ToolTipText==Locale.Text("MotionHint") &&
                menu.Items[2+8].ToolTipText==Locale.Text(NativeTransport.Included?"RetryHint":"ReapplyHint") &&
                menu.Items[2+10].ToolTipText==Locale.Text(Upgrade.SupportsUpdate?"UpdateHint":"StoreUpdateHint") &&
                menu.Items[2+11].ToolTipText==Locale.Text("NoticeHint") &&
                menu.Items[2+13].ToolTipText==Locale.Text("QuitHint"),"ClearBar tray menu explains modes and both news actions "+locale);
        }
        bool focus=true;
        var style=(Style)panel.Resources["KeyboardFocus"];
        foreach(string name in new[]{"Navigate","Style1","Native","Letters","SizeSlider","Hide","Refresh"})
        {
            var control=(Control)panel.FindName(name);
            focus&=control.Focusable && control.FocusVisualStyle==style && control.IsTabStop;
        }
        var templateSetter=(Setter)style.Setters[0];
        var outline=(Border)((ControlTemplate)templateSetter.Value).LoadContent();
        Assert(focus && outline.CornerRadius.TopLeft>0 && outline.BorderThickness.Left>0 && !outline.IsHitTestVisible,
            "keyboard navigation keeps a solid rounded focus indicator "+locale);
        var target=(FrameworkElement)panel.FindName("Style1");
        int original=Locale.Index;
        Locale.Index=original==0?4:0;
        HelpTips.Refresh(panel);
        bool switched=((TextBlock)target.ToolTip).Text==Locale.Text("FrostHint") &&
            AutomationProperties.GetHelpText((FrameworkElement)panel.FindName("Native"))==Locale.Text("NativeHint");
        Locale.Index=original;
        HelpTips.Refresh(panel);
        Assert(switched && ((TextBlock)target.ToolTip).Text==Locale.Text("FrostHint"),
            "hover text follows a language change "+locale);
    }

    static void CheckBulletins(Grid panel,double footerTop)
    {
        string locale=Locale.Codes[Locale.Index];
        int clicks=0;
        var view=new NoticeReader(panel,delegate{clicks++;});
        var list=(StackPanel)panel.FindName("Bulletins");
        var heading=(TextBlock)panel.FindName("NoticeHeading");
        var toggle=(Button)panel.FindName("ToggleHistory");
        var more=(Button)panel.FindName("MoreHistory");
        var history=new NoticeHistory();
        var current=new Updates();
        var old=new Updates();
        current.ReadNotice(Encoding.UTF8.GetBytes(new string('x',760)));
        old.ReadNotice(Encoding.UTF8.GetBytes("Earlier post"));
        var time=new DateTime(2026,1,2,0,0,0,DateTimeKind.Utc);
        history.Add(current,time);
        history.Add(old,time.AddHours(1),true);
        view.Render(history,current.Id,current,false,false,false,false,true);
        Assert(!view.Expanded && clicks==0 && list.Children.Count==1 && view.VisibleId==current.Id &&
            heading.Text==Locale.Text("LatestNotice") && more.Visibility==Visibility.Collapsed &&
            (string)toggle.Content==Locale.Text("ExpandHistory"),"latest notice is chosen by ID before loading older posts "+locale);
        toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        view.Render(history,current.Id,current,false,false,false,false,true);
        panel.UpdateLayout();
        var first=(StackPanel)((Border)list.Children[0]).Child;
        var last=(StackPanel)((Border)list.Children[2]).Child;
        Assert(clicks==1 && view.Expanded && list.Children.Count==3 && ((TextBlock)first.Children[1]).Text==current.Notice &&
            ((TextBlock)last.Children[1]).Text==old.Notice && (string)toggle.Content==Locale.Text("CollapseHistory") &&
            heading.Text==Locale.Text("Notice") && ((TextBlock)first.Children[0]).Text.StartsWith(Locale.Text("LatestNotice")) &&
            ((TextBlock)last.Children[0]).Text.StartsWith(Locale.Text("ArchivedNotice")) &&
            more.Visibility==Visibility.Visible && toggle.ActualHeight>20 &&
            toggle.TranslatePoint(new Point(0,toggle.ActualHeight),panel).Y<=footerTop,
            "expanded history is distinct, deduplicated and keeps its collapse button visible "+locale);
        view.Render(history,current.Id,current,false,false,false,true,true,true);
        Assert(more.IsEnabled && more.Visibility==Visibility.Visible && (string)more.Content==Locale.Text("RetryAction") &&
            list.Children.Count==3,"archive failure preserves latest and offers a manual retry "+locale);
        view.Render(history,current.Id,current,false,false,true,true,true,true);
        Assert(!more.IsEnabled && (string)more.Content==Locale.Text("Retry"),"archive retry progress is only shown while loading "+locale);
        toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        view.Render(history,current.Id,null,false,true,false,true,true);
        Assert(!view.Expanded && list.Children.Count==1 && heading.Text==Locale.Text("CachedNotice") &&
            more.Visibility==Visibility.Collapsed,"late history result cannot reopen an offline reader "+locale);
        view.Render(history,"",null,false,false,false,false,false);
        Assert(view.VisibleId=="" && list.Children.Count==0 &&
            ((TextBlock)panel.FindName("HistoryState")).Text==Locale.Text("NoNotice"),
            "withdrawn announcement does not promote an old post "+locale);
        view.SetExpanded(true);
        view.Render(history,"",null,false,false,false,false,false);
        Assert(list.Children.Count==2 && list.Children[0] is Border && view.VisibleId=="" &&
            ((TextBlock)panel.FindName("HistoryState")).Text==Locale.Text("NoCurrent"),
            "archive remains accessible when no current notice exists "+locale);
        view.SetExpanded(false);
    }

    // 只调度内存面板的异步回调。测试不显示窗口，不连接外网，也不操作真实用户文件。
    static void RunPanelTask(Func<Task> run)
    {
        var frame=new DispatcherFrame();
        Exception failure=null;
        var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(12)};
        timer.Tick+=delegate{failure=new TimeoutException("media chooser");frame.Continue=false;};
        Dispatcher.CurrentDispatcher.BeginInvoke(new Action(async delegate
        {
            try{await run();}
            catch(Exception error){failure=error;}
            finally{frame.Continue=false;}
        }));
        timer.Start();
        try{Dispatcher.PushFrame(frame);}
        finally{timer.Stop();}
        if(failure!=null) throw new InvalidOperationException("media chooser",failure);
    }

    static Border CoverAt(StackPanel list,int index)
    {
        var row=(DockPanel)list.Children[index];
        var content=(DockPanel)((Button)row.Children[1]).Content;
        return (Border)content.Children[0];
    }

    static async Task WaitForCover(Border tile)
    {
        for(int i=0;i<100 && !(tile.Background is ImageBrush);i++) await Task.Delay(20);
    }

    static async Task CheckCovers(Grid panel,MediaChooser chooser,StackPanel list,string dir)
    {
        var files=new System.Collections.Generic.List<string>();
        try
        {
            byte[] pixels=new byte[320*180*3];
            for(int i=0;i<pixels.Length;i+=3){pixels[i]=225;pixels[i+1]=126;pixels[i+2]=20;}
            var bitmap=BitmapSource.Create(320,180,96,96,PixelFormats.Bgr24,null,pixels,320*3);
            var formats=new BitmapEncoder[]{new PngBitmapEncoder(),new BmpBitmapEncoder(),new JpegBitmapEncoder(),new GifBitmapEncoder()};
            string[] suffix={".png",".bmp",".jpg",".gif"};
            for(int i=0;i<formats.Length;i++)
            {
                string file=Path.Combine(dir,"缩略图"+suffix[i]);
                files.Add(file);
                var encoder=formats[i];
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using(var stream=File.Create(file)) encoder.Save(stream);
                bool picture=i!=3;
                var image=await Task.Run(()=>MediaCovers.Read(file,picture));
                bool valid=image!=null && image.IsFrozen && image.PixelWidth==176 && Math.Abs(image.PixelHeight-99)<=1;
                if(valid)
                {
                    var sample=new FormatConvertedBitmap(image,PixelFormats.Bgr32,null,0);
                    var color=new byte[4];
                    sample.CopyPixels(new Int32Rect(80,40,1,1),color,4,0);
                    valid=color[0]>180 && color[1]>90 && color[2]<65;
                }
                using(File.Open(file,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
                    Assert(valid,"actual reduced pixels, frozen and detached "+suffix[i]);
            }
            string bad=Path.Combine(dir,"broken.mp4");
            files.Add(bad);
            File.WriteAllText(bad,"not a video");
            Assert(MediaCovers.Read(bad,false)==null && MediaCovers.Read(files[0],false)==null &&
                MediaCovers.Read("https://example.invalid/movie.mp4",false)==null,"invalid or remote media needs no preview handler");
            using(File.Open(files[0],FileMode.Open,FileAccess.ReadWrite,FileShare.None))
                Assert(await Task.Run(()=>MediaCovers.Read(files[0],true))==null,"locked media falls back to its format");

            Engine.RecentMedia.Read(new string[0],"","");
            for(int i=0;i<10;i++)
            {
                string file=Path.Combine(dir,i+".png");
                files.Add(file);
                File.Copy(files[0],file);
                Engine.SelectMedia(Engine.Picture,file);
            }
            int count=Directory.GetFiles(dir).Length;
            await chooser.Open(Engine.Picture);
            panel.UpdateLayout();
            var first=CoverAt(list,0);
            var last=CoverAt(list,9);
            await WaitForCover(first);
            Assert(first.Background is ImageBrush && !(last.Background is ImageBrush) &&
                first.Child.Visibility==Visibility.Hidden && last.Child.Visibility==Visibility.Visible,
                "the viewport gets covers and distant entries retain their placeholders");
            ((ScrollViewer)panel.FindName("MediaScroll")).ScrollToEnd();
            panel.UpdateLayout();
            await WaitForCover(last);
            Assert(!(first.Background is ImageBrush) && last.Background is ImageBrush,
                "scrolling loads visible rows and releases offscreen covers");
            chooser.Close();
            Engine.SelectMedia(Engine.Motion,files[3]);
            await chooser.Open(Engine.Motion);
            panel.UpdateLayout();
            var motion=CoverAt(list,0);
            await WaitForCover(motion);
            Assert(motion.Background is ImageBrush && !(last.Background is ImageBrush) && list.Children.Count==1,
                "switching tabs cannot put an old picture into an animation row");
            chooser.Close();
            Assert(!(motion.Background is ImageBrush) && list.Children.Count==0 && Directory.GetFiles(dir).Length==count,
                "closing releases previews and adds no files beside originals");
        }
        finally
        {
            chooser.Close();
            foreach(var file in files) File.Delete(file);
        }
    }

    static void CheckMediaPanel(Grid panel)
    {
        string locale=Locale.Codes[Locale.Index];
        string[] saved=Engine.Encode(0,Engine.RestartOnCrash);
        int changes=0,reloads=0;
        var chooser=new MediaChooser(panel,delegate(int mode,bool reload){changes++;if(reload)reloads++;});
        var face=(Grid)panel.FindName("Interface");
        var heading=(TextBlock)panel.FindName("MediaHeading");
        var issue=(TextBlock)panel.FindName("MediaIssue");
        var entries=(StackPanel)panel.FindName("MediaEntries");
        var import=(Button)panel.FindName("ImportMedia");
        Assert(System.Windows.Documents.TextElement.GetFontSize(panel)==16 && ((TextBlock)panel.FindName("LoginAdvice")).FontSize>=13 &&
            panel.UseLayoutRounding && panel.SnapsToDevicePixels && TextOptions.GetTextFormattingMode(panel)==TextFormattingMode.Ideal,
            "readable panel type sizes and device pixel alignment "+locale);
        try
        {
            Engine.RecentMedia.Read(new string[0],"","");
            RunPanelTask(async delegate
            {
                await chooser.Open(Engine.Picture);
                panel.UpdateLayout();
                Assert(chooser.IsOpen && !face.IsEnabled && heading.Text==Locale.Text("ImagePlans") &&
                    entries.Children.Count==0 && import.ActualHeight>20 && import.TranslatePoint(new Point(0,import.ActualHeight),panel).Y<716,
                    "image chooser fits the panel "+locale);
                chooser.Close();
                await chooser.Open(Engine.Motion);
                Assert(heading.Text==Locale.Text("MotionPlans") && changes==0,
                    "opening animation presets does not change preferences "+locale);
                chooser.Close();
                if(Locale.Index!=0) return;
                string dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"ClearBar-"+Guid.NewGuid().ToString("N"))).FullName;
                string valid=Path.Combine(dir,"图 片.png"),lost=Path.Combine(dir,"gone.png"),moved=Path.Combine(dir,"other.jpg");
                try
                {
                    File.WriteAllText(valid,"stand-in for an unreadable image");
                    Engine.SelectMedia(Engine.Picture,lost);
                    Engine.SelectMedia(Engine.Picture,valid);
                    await chooser.Open(Engine.Picture);
                    Assert(entries.Children.Count==1 && changes==1 && reloads==0 && Engine.PicturePath==valid &&
                        issue.Text.Contains("gone.png") && !issue.Text.Contains(dir),"missing inactive path is reported without exposing its directory");
                    await chooser.Select("https://example.invalid/file.png");
                    Assert(chooser.IsOpen && changes==1 && issue.Text==Locale.Text("MediaUnavailable"),
                        "unsupported location leaves the current file in place");
                    using(File.Open(valid,FileMode.Open,FileAccess.Read,FileShare.None))
                        await chooser.Select(valid);
                    Assert(chooser.IsOpen && changes==1 && Engine.PicturePath==valid && entries.Children.Count==1 &&
                        issue.Text==Locale.Text("MediaUnavailable"),"exclusive lock preserves the entry without restarting playback");
                    await chooser.Select(valid);
                    Assert(!chooser.IsOpen && face.IsEnabled && changes==2 && reloads==1 && Directory.GetFiles(dir).Length==1,
                        "using the original path closes the chooser and creates no copy");
                    await chooser.VerifyFailure(Engine.Picture);
                    Assert(Engine.PicturePath==valid && Engine.RecentMedia.Snapshot(true).Length==1,
                        "an unreadable image that still exists is retained");
                    await chooser.Open(Engine.Picture);
                    var row=(DockPanel)entries.Children[0];
                    ((Button)row.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert(reloads==2 && entries.Children.Count==0 && File.Exists(valid) && Engine.PicturePath=="",
                        "forgetting the current item keeps the original file");
                    chooser.Close();
                    Engine.SelectMedia(Engine.Picture,lost);
                    Task pending=chooser.Open(Engine.Picture);
                    chooser.Close();
                    await pending;
                    Assert(Engine.PicturePath==lost && !chooser.IsOpen && face.IsEnabled && changes==3,
                        "late scan cannot alter a closed chooser");
                    await chooser.VerifyFailure(Engine.Picture);
                    Assert(Engine.PicturePath=="" && chooser.RemovedName(Engine.Picture)=="gone.png" && reloads==3,
                        "confirmed missing active file gives a named notice and clears only its entry");
                    Engine.SelectMedia(Engine.Picture,valid);
                    await chooser.Open(Engine.Picture);
                    File.Move(valid,moved);
                    await chooser.Select(valid);
                    Assert(chooser.IsOpen && issue.Text.Contains("图 片.png") && entries.Children.Count==0 &&
                        File.Exists(moved) && reloads==4,"path moved after opening is rechecked before use");
                    chooser.Close();
                    Engine.SelectMedia(Engine.Picture,lost);
                    Task scan=chooser.Open(Engine.Picture);
                    Task select=chooser.Select(moved);
                    await Task.WhenAll(scan,select);
                    Assert(!chooser.IsOpen && Engine.PicturePath==moved && File.Exists(moved),
                        "choosing a new file wins over a concurrent stale scan");
                    Task validation=chooser.Open(Engine.Picture);
                    Task late=chooser.Select(moved);
                    chooser.Close();
                    int before=changes;
                    await Task.WhenAll(validation,late);
                    Assert(!chooser.IsOpen && changes==before && Engine.PicturePath==moved,
                        "closing during validation prevents late changes");
                    await CheckCovers(panel,chooser,entries,dir);
                }
                finally
                {
                    chooser.Close();
                    File.Delete(valid);
                    File.Delete(moved);
                    RemoveTestDirectory(dir);
                }
            });
        }
        finally{chooser.Close();Engine.Decode(saved);}
    }
}
