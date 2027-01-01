// 2026/12/30 16:57:40  Xy9peng  核对四项选色的控件顺序、列位置和本地化标题。
// 2026/12/30 16:40:00  Xy9peng  逐语言实测长短选色项与标题对齐、下拉符号留白及同行高度。
// 2026/12/30 16:20:00  Xy9peng  核对弹窗说明、已生效材质和开始按钮编辑卡的三种主题。
// 2026/12/30 16:07:00  Xy9peng  校验输入法与箭头选项的兼容读取、键盘、翻译和原生传输。
// 2026/12/30 15:17:00  Xy9peng  验证开始按钮历史迁移、缩略图和移除，核对隐藏与恢复托盘入口。
// 2026/12/29 17:40:26  Xy9peng  测量十二种语言的加速提示、悬停模板切换和星空雪景独立动画。
// 2026/12/29 16:17:14  Xy9peng  覆盖图标选色、旧组件协商、有限重试和十二种语言的三档选择。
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
    sealed class ChromeTestFrame : System.Diagnostics.StackFrame
    {
        readonly System.Reflection.MethodBase target;
        internal ChromeTestFrame(System.Reflection.MethodBase target){this.target=target;}
        public override System.Reflection.MethodBase GetMethod(){return target;}
    }

    static void CheckCompositionLoss()
    {
        var worker=typeof(System.Windows.Shell.WindowChrome).Assembly.GetType("System.Windows.Shell.WindowChromeWorker",true);
        var extend=worker.GetMethod("_ExtendGlassFrame",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
        var other=typeof(Tests).GetMethod("CheckCompositionLoss",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
        var error=new System.Runtime.InteropServices.COMException("test",PanelComposition.Disabled);
        var sample=new System.Diagnostics.StackTrace(new ChromeTestFrame(extend));
        bool sameCode=false;
        try{throw error;}
        catch(Exception exception){sameCode=PanelComposition.IsFrameLoss(exception);}
        Assert(PanelComposition.IsFrameLoss(error,sample) && !PanelComposition.ChromeFrame(other) && !sameCode &&
            !PanelComposition.IsFrameLoss(new InvalidOperationException(),sample) &&
            !PanelComposition.IsFrameLoss(new System.Runtime.InteropServices.COMException("other",unchecked((int)0x80004005)),sample),
            "FrameLoss requires the WPF window frame, not an arbitrary exception or HRESULT");
        var state=new PanelComposition();
        Assert(!state.MissingFirstFrame(10000),"hidden login does not trigger panel fallback");
        state.VisibilityChanged(true,5000);
        state.VisibilityChanged(false,6000);
        Assert(!state.MissingFirstFrame(12000),"hidden panel stops first-frame timer");
        state.VisibilityChanged(true,13000);
        Assert(!state.MissingFirstFrame(15999) && state.MissingFirstFrame(16000) && !state.MissingFirstFrame(16001),
            "missing first paint has a single bounded fallback");
        state.VisibilityChanged(true,18000);
        state.Painted();
        Assert(!state.MissingFirstFrame(21000),"normal first frame keeps hardware rendering");
        bool idle=!state.Pending && !state.Due() && !state.Recovered(0);
        bool first=state.Lost() && !state.Lost() && state.Due() && !state.Recovered(PanelComposition.Disabled);
        int calls=0;
        for(int i=0;i<120;i++)if(state.Due())calls++;
        state.Wake();
        Assert(idle && first && calls==7 && state.Pending && state.Due() && state.Recovered(0) && !state.Pending &&
            !state.Due() && !state.Recovered(0),"composition retry backs off, wakes on change and stops on success");
    }

    static void CheckFlyoutSettings()
    {
        var map=new DisplayMap();
        var p=map.Shared;
        var old=new string[32];
        Assert(p.FlyoutFlags==0 && map.Append(old)==old && FlyoutMaterial.Resolve(p,1,false,true,false)==0,
            "flyouts off by default without altering legacy settings");
        string first=new string('a',64),second=new string('c',64);
        p.FollowOverflow=true;
        map.Independent=true;
        var a=map.Resolve(first);
        a.FollowMenu=true;
        var b=map.Resolve(second);
        b.FollowMenu=true;
        b.FollowOverflow=false;
        var copy=new DisplayMap();
        copy.Read(map.Append(old));
        Assert(copy.Shared.FlyoutFlags==1 && copy.Resolve(first).FlyoutFlags==3 && copy.Resolve(second).FlyoutFlags==2 &&
            copy.Resolve(first).IconMode==0 && !copy.Shared.Start.Requested && copy.Shared.Normal==0,
            "popup switches round trip independently from Start button and resident tray icons");
        var restored=copy.Resolve(first);
        restored.FollowMenu=restored.FollowOverflow=false;
        copy.Independent=false;
        var unified=new DisplayMap();
        unified.Read(copy.Append(old));
        bool common=unified.Resolve(first).FlyoutFlags==1 && unified.Resolve(second).FlyoutFlags==1;
        unified.Independent=true;
        Assert(common && unified.Resolve(first).FlyoutFlags==0 && unified.Resolve(second).FlyoutFlags==2,
            "explicit per-display opt-out survives saving while unified mode is selected");
        var malformed=new DisplayMap();
        malformed.Read(new System.Collections.Generic.List<string>(old){"flyouts-v1|shared|4","flyouts-v1|shared|1|1",
            "flyouts-v1|shared|-1","flyouts-v1|"+second+"|3"}.ToArray());
        Assert(malformed.Shared.FlyoutFlags==0,"unknown or corrupt flyout extension cannot enable styling");
        Assert(FlyoutMaterial.Resolve(p,0,false,true,false)==1 && FlyoutMaterial.Resolve(p,0,true,true,false)==0 &&
            FlyoutMaterial.Resolve(b,2,false,true,false)==0 && FlyoutMaterial.Resolve(b,2,true,true,false)==(3L|((long)b.DarkTint<<16)),
            "only the requested flyout follows the physical monitor");
        a.Normal=Engine.Liquid;
        a.DarkTint=0xf12345;
        a.Tint=0xfa1090;
        a.BarTransparency=64;
        a.MotionGlass=true;
        a.SplitMaterial=Engine.Liquid;
        Assert(FlyoutMaterial.Resolve(a,1,true,true,false)==0xfa10902402L &&
            FlyoutMaterial.Resolve(a,Engine.Motion,false,true,false)==0xfa10902402L &&
            FlyoutMaterial.Resolve(a,Engine.Picture,false,true,false)==1 &&
            FlyoutMaterial.Resolve(a,2,true,true,false)==0xf123450003L && a.Normal==Engine.Liquid,
            "effective override and media base use exact tint without modifying normal mode");
        a.AutoAcrylic=true;
        Assert(FlyoutMaterial.Resolve(a,1,true,true,false)==0xff02 && FlyoutMaterial.Resolve(a,Engine.Split,true,true,false)==4 &&
            FlyoutMaterial.Resolve(a,Engine.Liquid,false,true,true)==5 && FlyoutMaterial.Resolve(a,Engine.Gaussian,true,true,false)==5 &&
            FlyoutMaterial.Resolve(a,Engine.Liquid,true,false,false)==0 && FlyoutMaterial.Resolve(a,99,false,true,false)==0,
            "untinted acrylic, split glass, Gaussian fallback and unsupported paths");
    }

    // 2026/12/29 10:04:26  Xy9peng  按钮预览、旧接口保存、仅图标与布局失败后的单次回退。
    static void CheckTrayAndIconHistory()
    {
        var saved=Engine.Encode(Engine.Displays.Shared.Normal,Engine.RestartOnCrash);
        try
        {
            Engine.Decode(new string[0]);
            Assert(!Engine.HideTrayIcon && Engine.RecentMedia.Icons.Length==0,"legacy preferences keep resident tray entry");
            Engine.Editing.Start=new StartOptions(true,false,4,@"C:\icons\first.ico");
            Engine.Source=DeliveryMode.PreferCloud;
            var legacy=Engine.Encode(0,true);
            Engine.Decode(legacy);
            var history=Engine.RecentMedia;
            Assert(history.Icons.Length==1 && history.Icons[0]==Engine.Editing.Start.FileName,
                "recover current Start import on first upgrade without probing the drive");
            history.RememberIcon(@"D:\other\first.ico");
            history.RememberIcon(@"C:\icons\FIRST.ico");
            Assert(history.Icons.Length==2 && history.Icons[0].EndsWith("FIRST.ico") &&
                !history.RememberIcon(@"\\remote\file.png") && !history.RememberIcon(@"C:\file.jpg") &&
                !history.RememberIcon("D:\\a.png\nhide-tray-v1|1"),"local icon paths deduplicate without mixing folders or accepting invalid entries");
            Engine.HideTrayIcon=true;
            Engine.Decode(Engine.Encode(0,true));
            Assert(Engine.HideTrayIcon && Engine.Source==DeliveryMode.PreferCloud && Engine.RestartOnCrash &&
                history.Icons.Length==2 && history.Count(true)==0 && history.Count(false)==0,"hidden tray and Start imports survive restart independently of media and delivery");
            foreach(string path in history.Icons)history.ForgetIcon(path);
            Engine.HideTrayIcon=false;
            Engine.Decode(Engine.Encode(0,true));
            Assert(history.Icons.Length==0 && Engine.Editing.Start.Style==4 && !Engine.HideTrayIcon,
                "empty history stays empty without changing active Start or resurrecting hidden tray");
            for(int i=0;i<MediaHistory.Limit+2;i++)history.RememberIcon(@"C:\icons\"+i+".png");
            Engine.Decode(Engine.Encode(0,true));
            Assert(history.Icons.Length==MediaHistory.Limit && history.Icons[MediaHistory.Limit-1]==@"C:\icons\2.png",
                "icon history is bounded with newest-first ordering");
        }
        finally { Engine.Decode(saved); }
    }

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
        var unified=new DisplayMap();
        unified.Shared.IconMode=2;
        var encoded=unified.Append(new string[32]);
        var restored=new DisplayMap();
        restored.Read(encoded);
        Assert(restored.Shared.IconMode==2 && restored.Shared.LetterMode==0,"icons alone persist in unified mode");
        Assert(restored.Shared.InputMode==0 && restored.Shared.ArrowMode==0,"legacy colors leave tray controls at system defaults");
        var tray=new DisplayMap();
        tray.Shared.ArrowMode=2;
        tray.Shared.InputMode=1;
        var copyTray=new DisplayMap();
        copyTray.Read(tray.Append(new string[32]));
        var invalidTray=new string[35];
        invalidTray[32]="tray-colors-v1|shared|2|3";
        invalidTray[33]="tray-colors-v1|shared|-1|1";
        invalidTray[34]="tray-colors-v1|shared|2";
        copyTray.Read(invalidTray);
        Assert(copyTray.Shared.InputMode==1 && copyTray.Shared.ArrowMode==2 && copyTray.Shared.LetterMode==0 &&
            copyTray.Shared.IconMode==0,"tray-only unified profile round trips and ignores invalid records");
        var broken=new string[36];
        broken[32]="system-icons-v1|shared|3";
        broken[33]="system-icons-v1|shared|1|2";
        broken[34]="system-icons-v1|unverified|1";
        broken[35]="system-icons-v1|shared|-1";
        restored.Read(broken);
        Assert(restored.Shared.IconMode==2 && !restored.Independent,"invalid icon records leave existing profile intact");
        if(SystemParameters.HighContrast)return;
        var api=new TestTransport{Displays=1,Receivers=1,Older=true};
        var native=new NativeTaskbar(api);
        var client=(IntPtr)7;
        Assert(native.Apply(client,1,35,null,profile)==NativeResult.Active && !native.StartApplied && api.Current[(IntPtr)1]==(2|(65<<8)),
            "older receiver keeps requested material without replacing Start");
        Assert(native.LegacyStart && api.StartRequests==1 && native.Apply(client,1,35,null,profile)==NativeResult.Active &&
            api.StartRequests==1 && native.LegacyStart,"older endpoint is pending without repeated probes");
        api.Older=false;
        native.Retry();
        Assert(native.Apply(client,1,35,null,profile)==NativeResult.Active && !native.StartApplied && api.Failures==0,
            "ambiguous button is not a background error");
        api.RecognizeStart=true;
        Assert(native.Apply(client,1,35,null,profile)==NativeResult.Active && !native.StartApplied,
            "failed start does not keep trying each heartbeat");
        native.Retry();
        profile.Start=new StartOptions(true,true,3,"");
        api.RefuseLayout=true;
        int sent=api.StartRequests;
        var original=profile.Start.Packet(0x6401);
        Assert(native.Apply(client,0,0,null,profile)==NativeResult.Active && native.StartApplied && !native.StartMoved &&
            !native.CanMoveStart(profile.Start) && !native.LegacyStart && api.StartRequests==sent+2 && api.StartFlags==2 &&
            original[4]==3 && profile.Start.Left,"layout rejected once, original choice retained and icon applied");
        var iconPacket=profile.Start.Packet(0x6401,false);
        Assert(native.Apply(client,0,0,null,profile)==NativeResult.Active && native.StartApplied && !native.StartMoved &&
            api.StartRequests==sent+3 && api.StartFlags==2 && iconPacket==profile.Start.Packet(0x6401,false),
            "unchanged heartbeats keep icon without repeatedly moving the row");
        api.RefuseLayout=false;
        native.Retry();
        Assert(native.Apply(client,0,0,null,profile)==NativeResult.Active && native.StartMoved && api.StartFlags==3,
            "explicit retry restores full request");
        Assert(native.Apply(client,Engine.Split,0,null,map.Shared)==NativeResult.Active && native.StartMoved &&
            native.Restore(client) && !native.StartMoved && !native.StartApplied,"split request and restore track real button acknowledgement");
        var colors=new DisplayProfile{LetterMode=1,IconMode=2};
        IntPtr first=(IntPtr)1;
        Assert(native.Apply(client,0,0,null,colors)==NativeResult.Active && api.Current[first]==0x16401 &&
            native.LegacyIcons && !native.MissingIcons,"v4 receiver keeps original material and clock, marks icons pending");
        int oldQueries=api.Queries;
        colors.LetterMode=0;
        Assert(native.Apply(client,Engine.Split,0,null,colors)==NativeResult.Active && !api.Current.ContainsKey(first) &&
            api.Queries==oldQueries,"old endpoint restores split without attempting invalid empty command");
        api.Explorer++;
        api.Appearance=0x43490003;
        Assert(native.Apply(client,Engine.Split,0,null,colors)==NativeResult.Active && api.Current[first]==0x80004 &&
            !native.LegacyIcons && !native.MissingIcons,"shell change rechecks capability, icons alone in split");
        colors.IconMode=0;
        colors.InputMode=1;
        Assert(native.Apply(client,Engine.Split,0,null,colors)==NativeResult.Active && api.Current[first]==0x100004,
            "split input alone requests its own foreground");
        colors.InputMode=0;
        colors.ArrowMode=2;
        Assert(native.Apply(client,Engine.Split,0,null,colors)==NativeResult.Active && api.Current[first]==0x800004,
            "split arrow alone restores the input choice");
        colors.IconMode=2;
        colors.InputMode=2;
        colors.ArrowMode=1;
        colors.LetterMode=1;
        colors.Start=new StartOptions(true,true,0,"");
        Assert(native.Apply(client,1,35,null,colors)==NativeResult.Active && api.Current[first]==0x694102 &&
            native.StartMoved && api.StartFlags==1,"independent colors coexist with acrylic and layout packet");
        colors.IconMode=colors.InputMode=colors.ArrowMode=0;
        Assert(native.Apply(client,1,35,null,colors)==NativeResult.Active && api.Current[first]==0x14102 &&
            native.StartMoved,"restore icon selection independently from clock and Start");
        colors.IconMode=1;
        api.Appearance=0x43490002;
        native.Apply(client,0,0,null,colors);
        Assert(native.MissingIcons && !native.LegacyIcons,"unrecognized symbols are not treated as an old receiver");
        api.Appearance=0x43490000;
        native.Apply(client,0,0,null,colors);
        Assert(!native.MissingIcons,"clock-only secondary display has no quick settings to color");
        api.RefuseLayout=true;
        api.Appearance=0x43490603;
        sent=api.StartRequests;
        native.Apply(client,0,0,null,colors);
        api.Now=1400;
        native.Apply(client,0,0,null,colors);
        Assert(!native.StartMoved && api.StartRequests==sent+1,"transient layout retry waits for a settled row");
        api.RefuseLayout=false;
        api.Now=2000;
        Assert(native.Apply(client,0,0,null,colors)==NativeResult.Active && native.StartMoved &&
            api.StartRequests==sent+2,"recovered row applies without re-saving preferences");
        api.RefuseLayout=true;
        sent=api.StartRequests;
        for(int i=0;i<8;i++)
        {
            api.Now+=16000;
            native.Apply(client,0,0,null,colors);
        }
        Assert(!native.StartMoved && api.StartRequests==sent+4 && native.Restore(client),
            "persistent conflict stops after three timed checks, restore still works");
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
            if(Locale.Index==0)RunPanelTask(async delegate
            {
                string fileName=Path.Combine(Path.GetTempPath(),"StartTest-"+Guid.NewGuid().ToString("N")+".ico");
                string other=Path.ChangeExtension(fileName,".png");
                var history=Engine.RecentMedia;
                try
                {
                    using(var f=File.Create(fileName))System.Drawing.SystemIcons.Information.Save(f);
                    using(var f=File.Create(other))
                    {
                        var encoder=new PngBitmapEncoder();
                        encoder.Frames.Add(BitmapFrame.Create(StartOptions.Off.Preview()));
                        encoder.Save(f);
                    }
                    editor.Import(fileName);
                    editor.Import(other);
                    editor.Close();
                    editor.Open();
                    await editor.Loading;
                    var list=(System.Windows.Controls.Primitives.UniformGrid)panel.FindName("StartHistory");
                    var previous=(Button)((DockPanel)list.Children[1]).Children[1];
                    Assert(list.Children.Count==2 && ((Image)((DockPanel)previous.Content).Children[0]).Source!=null &&
                        !current.Start.Requested,"two imported thumbnails reopen after cancel without changing live Start");
                    previous.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert(((TextBlock)panel.FindName("StartFile")).Text.EndsWith(Path.GetFileName(fileName)) &&
                        !current.Start.Requested,"selecting an earlier icon only updates the preview");
                    if(!SystemParameters.HighContrast)
                    {
                        ((Button)panel.FindName("StartAccept")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Assert(current.Start.FileName==fileName && !editor.IsOpen,"saved selection reuses prior ICO");
                        current.Start=StartOptions.Off;
                    }
                    editor.Close();
                    File.WriteAllText(other,"damaged");
                    File.Delete(fileName);
                    editor.Open();
                    await editor.Loading;
                    Assert(history.Icons.Length==1 && history.Icons[0]==other && list.Children.Count==1 &&
                        ((TextBlock)panel.FindName("StartMissing")).Visibility==Visibility.Visible,
                        "missing ICO removed with notice, damaged PNG kept");
                    ((Button)((DockPanel)list.Children[0]).Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert(history.Icons.Length==0 && File.Exists(other),"removing a Start record leaves original file alone");
                }
                finally
                {
                    editor.Close();
                    history.ForgetIcon(fileName);
                    history.ForgetIcon(other);
                    File.Delete(fileName);
                    File.Delete(other);
                    editor.Open();
                }
            });
            var left=(CheckBox)panel.FindName("StartLeft");
            var enabled=(CheckBox)panel.FindName("StartEnable");
            var accept=(Button)panel.FindName("StartAccept");
            var presets=(System.Windows.Controls.Primitives.UniformGrid)panel.FindName("StartPresets");
            var glyph=(Image)panel.FindName("SketchGlyph");
            Assert(((Border)panel.FindName("ShellCard")).Visibility==Visibility.Hidden &&
                ((TextBlock)panel.FindName("StartIssue")).Foreground==((TextBlock)panel.FindName("StartIssue")).FindResource("PanelSubtle"),
                "draft clears the previous card and shows a neutral preview hint "+Locale.Codes[Locale.Index]);
            Assert(enabled.IsChecked==false && presets.Children.Count==4 && glyph.Source!=null &&
                (((Button)panel.FindName("StartSettings")).Visibility==Visibility.Visible)==NativeTransport.Included,
                "start editor defaults and channel "+Locale.Codes[Locale.Index]);
            ((RadioButton)presets.Children[2]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(enabled.IsChecked==true && !current.Start.Requested,"choosing a preset arms only the draft");
            ((RadioButton)presets.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(enabled.IsChecked==false && accept.IsEnabled,"reset can immediately restore the system icon");
            left.IsChecked=true;
            left.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(Canvas.GetLeft(glyph)==9 && enabled.IsChecked==true && !current.Start.Requested,"layout draft has no live effects");
            editor.Close();
            Assert(((Border)panel.FindName("ShellCard")).Visibility==Visibility.Visible,"dismiss restores the original shell card");
            supports=false;
            editor.Open();
            ((RadioButton)presets.Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if(!SystemParameters.HighContrast)
            {
                Assert(accept.IsEnabled && (string)accept.Content==Locale.Text("StartSave") &&
                    ((TextBlock)panel.FindName("StartIssue")).Text==Locale.Text("StartLegacy") &&
                    !current.Start.Requested,"older endpoint clearly offers save for later "+Locale.Codes[Locale.Index]);
                accept.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert(current.Start.Requested && !current.Start.Left && !editor.IsOpen,"save choice for the next compatible session");
                current.Start=StartOptions.Off;
            }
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
            var scroll=(ScrollViewer)panel.FindName("StartScroll");
            var viewport=(Border)scroll.Template.FindName("ScrollViewport",scroll);
            var file=(Button)panel.FindName("StartBrowse");
            var dismiss=(Button)panel.FindName("StartDismiss");
            scroll.ScrollToBottom();
            panel.UpdateLayout();
            var corner=accept.TranslatePoint(new Point(accept.ActualWidth,accept.ActualHeight),viewport);
            var leftEdge=file.TranslatePoint(new Point(),viewport);
            var pairGap=accept.TranslatePoint(new Point(),dismiss).X-dismiss.ActualWidth;
            Assert(viewport.ClipToBounds && leftEdge.X>=9 && viewport.ActualWidth-corner.X>=9 &&
                viewport.ActualHeight-corner.Y>=9 && pairGap>=12 && file.ActualWidth>=370,
                "all four start editor shadows fit without narrowing the content "+Locale.Codes[Locale.Index]);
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
            Engine.Logging=true;
            string report=Diagnostics.Snapshot(Engine.Picture,2,0,
                Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".log")).ToLowerInvariant();
            Assert(report.Contains("picture") && !report.Contains(@"z:\") && !report.Contains("same.jpg") && !report.Contains("a.png") &&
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

    // 2026/12/29 15:34:54  Xy9peng  同一张卡片连续切换检查状态，同时验证正文渐隐不会带走固定栏。
    /// <summary>从内嵌界面 template 建立隔离面板，检查滚动端点、卡片实时高度和用色。只更改测试面板。</summary>
    static void CheckPageSurfaces(string template)
    {
        var panel=(Grid)System.Windows.Markup.XamlReader.Parse(template);
        Locale.Typography(panel);
        var frequencyProbe=(ComboBox)panel.FindName("Frequency");
        frequencyProbe.ApplyTemplate();
        var listProbe=(System.Windows.Controls.Primitives.Popup)frequencyProbe.Template.FindName("PART_Popup",frequencyProbe);
        Assert(!listProbe.IsOpen && System.Windows.Media.TextOptions.GetTextHintingMode(listProbe.Child)==
            System.Windows.Media.TextOptions.GetTextHintingMode(panel),"frequency popup has panel hinting without opening");
        int oldLanguage=Locale.Index;
        try
        {
            foreach(int index in new[]{0,4,1})
            {
                Locale.Index=index;
                Locale.Typography(panel);
                Assert(!listProbe.IsOpen && System.Windows.Media.TextOptions.GetTextHintingMode(listProbe.Child)==
                    (index<4?System.Windows.Media.TextHintingMode.Animated:System.Windows.Media.TextHintingMode.Auto),
                    "frequency popup follows language "+index);
            }
        }
        finally{Locale.Index=oldLanguage;Locale.Typography(panel);}
        if(!SystemParameters.HighContrast)
        {
            var backdrop=(Border)panel.FindName("Tint");
            PanelTheme.Apply(panel,PanelLook.Liquid,true);
            PanelTheme.Adjust(panel,PanelLook.Liquid,false,80);
            Assert(((SolidColorBrush)backdrop.Background).Color==Color.FromRgb(16,24,35) && backdrop.Opacity==1,
                "liquid frame fallback uses the panel's opaque #101823 background");
            PanelTheme.Adjust(panel,PanelLook.Liquid,true,80);
            Assert(backdrop.Opacity<1,"panel restores glass opacity after frame recovery");
        }
        PanelTheme.Apply(panel,PanelLook.Soft);
        ((Grid)panel.FindName("HomePage")).Visibility=Visibility.Collapsed;
        var console=(ScrollViewer)panel.FindName("ConsolePage");
        var sheet=(Border)panel.FindName("ConsoleCard");
        var footer=(Button)panel.FindName("Navigate");
        console.ScrollChanged+=PanelTheme.ScrollEdges;
        console.Visibility=Visibility.Visible;
        // 不依赖当前机器是否开启过彩蛋，固定足够的滚动距离。
        sheet.MinHeight=820;
        panel.Measure(new Size(464,716));
        panel.Arrange(new Rect(0,0,464,716));
        panel.UpdateLayout();
        var fixedAt=footer.TranslatePoint(new Point(),panel);
        var viewport=(Border)console.Template.FindName("ScrollViewport",console);
        var rail=(FrameworkElement)console.Template.FindName("PART_VerticalScrollBar",console);
        var mask=viewport.OpacityMask as LinearGradientBrush;
        Assert(console.ScrollableHeight>80 && mask!=null && mask.GradientStops[3].Offset==0 &&
            mask.GradientStops[4].Offset<1 && rail.OpacityMask==null && console.OpacityMask==null,
            "console top clear, lower edge fades, scroll rail unaffected");
        foreach(double target in new[]{9,70,console.ScrollableHeight-9,console.ScrollableHeight,0})
        {
            console.ScrollToVerticalOffset(target);
            panel.UpdateLayout();
            double top=mask.GradientStops[3].Offset*console.ViewportHeight;
            double bottom=(1-mask.GradientStops[4].Offset)*console.ViewportHeight;
            Assert(Math.Abs(console.VerticalOffset-target)<1 && viewport.OpacityMask==mask &&
                Math.Abs(top-Math.Min(target,30))<1 && Math.Abs(bottom-Math.Min(console.ScrollableHeight-target,30))<1 &&
                footer.TranslatePoint(new Point(),panel)==fixedAt,"scroll fade tracks remaining distance "+target);
        }
        // 2026/12/30 14:42:00  Xy9peng  从中部切换三种主题，检查视口和任务栏偏好均未发生变化。
        var saved=Engine.Encode(2,true);
        console.ScrollToVerticalOffset(70);
        panel.UpdateLayout();
        var face=(PanelTheme.Relief)sheet.Child;
        foreach(var look in new[]{PanelLook.Liquid,PanelLook.Simple,PanelLook.Liquid,PanelLook.Soft})
        {
            PanelTheme.Apply(panel,look,true);
            panel.UpdateLayout();
            Assert(sheet.Child==face && face.Glass==(look==PanelLook.Liquid) && Math.Abs(console.VerticalOffset-70)<1 &&
                footer.TranslatePoint(new Point(),panel)==fixedAt && System.Linq.Enumerable.SequenceEqual(saved,Engine.Encode(2,true)),
                "theme preserves scrolled console and does not write taskbar settings "+look);
        }
        sheet.MinHeight=0;
        sheet.MaxHeight=300;
        panel.UpdateLayout();
        Assert(console.ScrollableHeight==0 && viewport.OpacityMask==null,"fitting content clears both fades");
        console.Visibility=Visibility.Collapsed;

        // 更新结果复用已显示的面板。首帧的阴影必须包住本次内容，不能沿用前一次测量。
        var news=(Border)panel.FindName("NewsPage");
        news.Visibility=Visibility.Visible;
        ((Border)panel.FindName("NewsBody")).Visibility=Visibility.Collapsed;
        var official=(Button)panel.FindName("Official");
        double last=0;
        foreach(int state in new[]{0,1,2,1})
        {
            foreach(string name in new[]{"Install","Convert","ReleaseBody","InstallInfo"})
            {
                ((UIElement)panel.FindName(name)).Visibility=state==2?Visibility.Visible:Visibility.Collapsed;
            }
            official.Visibility=state>0?Visibility.Visible:Visibility.Collapsed;
            ((TextBlock)panel.FindName("NewsHeading")).Text=Locale.Text(state==0?"Checking":"Update");
            ((TextBlock)panel.FindName("ReleaseNotes")).Text=new string('x',6000);
            panel.UpdateLayout();
            Rect ink=VisualTreeHelper.GetContentBounds(news.Child);
            Assert(!ink.IsEmpty && ink.Height>=news.ActualHeight-1 && ink.Height<=news.ActualHeight+18 &&
                Math.Abs(last-news.ActualHeight)>20 && footer.TranslatePoint(new Point(),panel)==fixedAt,
                "update card follows current layout on first draw "+state);
            last=news.ActualHeight;
        }
        foreach(string name in new[]{"NewsPage","NoticesPage","FeedbackPage","AboutPage","LogPage","WarningSheet"})
        {
            var card=(Border)panel.FindName(name);
            Assert(card.Child is PanelTheme.Relief && ((SolidColorBrush)card.Background).Color==Color.FromRgb(230,235,242),
                "soft page uses theme sheet "+name);
        }
        PanelTheme.Apply(panel,PanelLook.Simple);
        panel.UpdateLayout();
        Assert(VisualTreeHelper.GetContentBounds(news.Child).IsEmpty &&
            ((Border)panel.FindName("Veil")).Visibility==Visibility.Visible,"simple theme removes the raised surface");
    }

    // 2026/12/29 14:50:58  Xy9peng  在每种语言和外观下验证切页时左下角按键固定、开关与快速启动保留。
    /// <summary>在已显示的 panel 控制台中测量 locale 的主题选项和标题。切换两种外观后恢复简洁，不写配置。</summary>
    /// <summary>用同一场景的两次离屏绘制核对星光、飘雪和预览确实在变化，停帧后再次绘制不漂移。</summary>
    static void CheckAnimatedScenes()
    {
        foreach(int hz in new[]{75,120,144,240})
        {
            long last=-1;
            int updates=0;
            for(int i=0;i<hz;i++)
            {
                var time=TimeSpan.FromTicks(TimeSpan.TicksPerSecond*i/hz);
                if(NightArt.NextFrame(ref last,time,true,24)){updates++;}
                if(NightArt.NextFrame(ref last,time,true,24)){updates++;}
            }
            Assert(updates==hz,"one scene update per distinct composition frame "+hz);
        }
        foreach(int theme in new[]{1,2})
        foreach(bool small in new[]{false,true})
        {
            bool desktop=small && theme==2;
            int width=small?420:464,height=small?103:716;
            var scene=new NightArt(theme,desktop,small && !desktop);
            var rect=new Rect(0,0,width,height);
            scene.Measure(rect.Size);
            scene.Arrange(rect);
            scene.UpdateLayout();
            Func<int[]> sample=delegate
            {
                var frame=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
                frame.Render(scene);
                var data=new int[width*height];
                frame.CopyPixels(data,width*4,0);
                return data;
            };
            int[] first=sample();
            scene.Animate(desktop?4.2:.83);
            int[] next=sample();
            int changed=0;
            for(int i=0;i<first.Length;i++){if(first[i]!=next[i]){changed++;}}
            Assert(changed>40 && (desktop || changed<first.Length/8) && scene.IsMeasureValid && scene.IsArrangeValid &&
                !scene.IsHitTestVisible && System.Linq.Enumerable.SequenceEqual(next,sample()),
                "localized scene animation, stable paused frame "+theme+" preview="+small);
        }
    }

    static void CheckThemeLayout(Grid panel,string locale)
    {
        var popups=(FrameworkElement)panel.FindName("FlyoutSettings");
        Assert(popups.Visibility==Visibility.Collapsed,"no popup settings until native channel is bound "+locale);
        var console=(ScrollViewer)panel.FindName("ConsolePage");
        var shell=(ScrollViewer)panel.FindName("ShellPage");
        var link=(Button)panel.FindName("ShellLink");
        var start=(Button)panel.FindName("StartSettings");
        var renderer=(TextBlock)panel.FindName("Renderer");
        var nativeLabel=(TextBlock)panel.FindName("NativeLabel");
        Assert(link.Visibility==Visibility.Collapsed && shell.Visibility==Visibility.Collapsed &&
            AutomationProperties.GetHelpText(link)==Locale.Text("ShellHint") && link.Focusable && link.IsTabStop &&
            ToolTipService.GetInitialShowDelay(link)==500,"native settings link is localized and hidden until available "+locale);
        var initial=start.Visibility;
        link.Visibility=start.Visibility=popups.Visibility=Visibility.Visible;
        renderer.Text=Locale.Text("NativePending");
        foreach(string key in new[]{"OverflowResult","MenuResult"})
        {
            var status=(TextBlock)panel.FindName(key);
            status.Text=Locale.Text("FlyoutNeedsNative");
            status.Visibility=Visibility.Visible;
        }
        var combo=(ComboBox)panel.FindName("ThemeChoice");
        var title=(TextBlock)panel.FindName("ThemeLabel");
        var navigation=(Button)panel.FindName("Navigate");
        var quit=(Button)panel.FindName("Quit");
        var native=(CheckBox)panel.FindName("Native");
        var quick=(CheckBox)panel.FindName("QuickLogin");
        Assert(((CheckBox)panel.FindName("IncludeLog")).IsChecked==true,
            "one diagnostic log selected by default in the feedback panel");
        var originalPosition=navigation.TranslatePoint(new Point(),panel);
        var exitPosition=quit.TranslatePoint(new Point(),panel);
        foreach(var look in new[]{PanelLook.Soft,PanelLook.Liquid,PanelLook.Simple})
        {
            bool soft=look==PanelLook.Soft;
            bool glass=look==PanelLook.Liquid;
            combo.SelectedIndex=(int)look;
            PanelTheme.Apply(panel,look);
            panel.UpdateLayout();
            var text=new TextBlock{FontFamily=combo.FontFamily,FontSize=combo.FontSize,
                FontWeight=combo.FontWeight,Text=Locale.Text(soft?"ThemeSoft":glass?"Liquid":"ThemeSimple")};
            text.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
            Assert(text.DesiredSize.Width+34<=combo.ActualWidth && combo.ActualHeight>=28 &&
                title.Text==Locale.Text("PanelTheme") &&
                title.TranslatePoint(new Point(title.ActualWidth,0),panel).X+4<=combo.TranslatePoint(new Point(),panel).X,
                "theme labels fit the rendered console "+locale+" "+look);

            var accelerator=(CheckBox)panel.FindName("HardwareAcceleration");
            Assert(link.ActualHeight>=28 && console.IsAncestorOf(link) && !console.IsAncestorOf(start) &&
                AutomationProperties.GetName(link)==Locale.Text("ShellTitle"),"compact console opens shell settings "+locale+" "+look);
            console.Visibility=Visibility.Collapsed;
            shell.Visibility=Visibility.Visible;
            panel.UpdateLayout();
            Assert(shell.IsAncestorOf(start) && shell.IsAncestorOf(popups) && shell.IsAncestorOf(native) &&
                start.ActualHeight>=46 && start.Focusable && start.IsTabStop && AutomationProperties.GetName(start)==Locale.Text("StartTitle") &&
                nativeLabel.TranslatePoint(new Point(nativeLabel.ActualWidth,0),panel).X<=renderer.TranslatePoint(new Point(),panel).X &&
                native.ActualWidth>=48 && native.ActualHeight>=28 && (native.Template.FindName("Dial",native)!=null)==soft,
                "dedicated Start and flyout page keeps native control reachable "+locale+" "+look);
            var guide=(TextBlock)panel.FindName("FlyoutGuide");
            var sheet=(Border)panel.FindName("StartPanel");
            var sketch=(Border)panel.FindName("StartSketch");
            var surface=(PanelTheme.Relief)sheet.Child;
            Assert(guide.Text==Locale.Text("FlyoutGuide") && guide.ActualHeight>12 && guide.ActualWidth>200 &&
                FlyoutMaterial.Caption(5)==Locale.Text("Gaussian") && FlyoutMaterial.Caption(0xff02)==Locale.Text("Acrylic") &&
                FlyoutMaterial.Caption(0)==Locale.Text("System") && FlyoutMaterial.Caption(4)==Locale.Text("Liquid"),
                "popup guide and actual material names "+locale+" "+look);
            Assert(surface.Glass==glass && surface.Enabled==soft && sketch.Background==sketch.FindResource("PanelControl") &&
                sheet.Background==sheet.FindResource(glass?"CardFace":"PanelSheet"),"Start editor shares theme and preview brushes "+locale+" "+look);
            foreach(string key in new[]{"FollowMenu","FollowOverflow"})
            {
                var toggle=(CheckBox)panel.FindName(key);
                var row=(Grid)toggle.Parent;
                var textArea=(StackPanel)row.Children[1];
                Assert(toggle.ActualWidth>=48 && toggle.ActualHeight>=28 && textArea.ActualWidth>80 &&
                    (toggle.Template.FindName("Dial",toggle)!=null)==soft &&
                    textArea.TranslatePoint(new Point(textArea.ActualWidth,0),row).X+6<=toggle.TranslatePoint(new Point(),row).X &&
                    textArea.ActualHeight<=row.ActualHeight && row.ActualHeight>=43,
                    "flyout status wraps without touching the switch "+key+" "+locale+" "+look);
            }
            shell.Visibility=Visibility.Collapsed;
            console.Visibility=Visibility.Visible;
            panel.UpdateLayout();
            var advice=(TextBlock)panel.FindName("AccelerationAdvice");
            var gpuLabel=(TextBlock)panel.FindName("AccelerationLabel");
            Assert(accelerator.Focusable && accelerator.IsTabStop && accelerator.ActualWidth>=48 && accelerator.ActualHeight>=28 &&
                (accelerator.Template.FindName("Dial",accelerator)!=null)==soft &&
                AutomationProperties.GetName(accelerator)==Locale.Text("Acceleration") &&
                AutomationProperties.GetHelpText(accelerator)==Locale.Text("AccelerationHint") &&
                AutomationProperties.GetHelpText((Grid)panel.FindName("AccelerationRow"))==Locale.Text("AccelerationHint") &&
                gpuLabel.Text==Locale.Text("Acceleration") && advice.Text==Locale.Text("AccelerationAdvice") &&
                advice.TextWrapping==TextWrapping.Wrap && advice.ActualHeight>=12 &&
                advice.TranslatePoint(new Point(advice.ActualWidth,0),panel).X+4<=accelerator.TranslatePoint(new Point(),panel).X,
                "accessible acceleration switch and visible advice "+locale+" "+look);

            // 提示独立于面板可视树。验证自动创建的悬停窗也能找到共享底板，退回简洁后移除样式。
            var tip=new ToolTip{Content=accelerator.ToolTip,PlacementTarget=accelerator};
            tip.Measure(new Size(600,400));
            tip.Arrange(new Rect(tip.DesiredSize));
            tip.UpdateLayout();
            var face=tip.Template==null?null:tip.Template.FindName("TipFace",tip) as Control;
            Assert(soft?tip.Style==panel.Resources["SoftTip"] && face!=null && !face.IsHitTestVisible &&
                face.Template!=null && face.Template==((ResourceDictionary)panel.Resources["SoftPalette"])["Raised"] && tip.ActualWidth<=365 && tip.ActualHeight>=36:
                face==null && !Application.Current.Resources.Contains("ClearBarTipFace") &&
                (glass?tip.Style==panel.Resources["LiquidTip"] && tip.ActualHeight>=36 && tip.ActualWidth<=365:
                !Application.Current.Resources.Contains(typeof(ToolTip))),
                "independent hover follows theme without retaining the previous template "+locale+" "+look);
            tip.Content=null;

            var slider=(Slider)panel.FindName("PanelSlider");
            Assert(AutomationProperties.GetName(slider)==Locale.Text(soft?"Depth":"Panel") &&
                AutomationProperties.GetHelpText(slider)==Locale.Text(soft?"DepthHint":"PanelHint") &&
                ((TextBlock)panel.FindName("PanelLabel")).Text==AutomationProperties.GetName(slider) &&
                slider.Value==Engine.PanelLevel(look),
                "per-theme slider label, help and value "+locale+" "+look);

            // 同产品切页入口一样只换内容，分别量两个标签和旁边的操作键。
            foreach(string label in new[]{"CBHome","CBConsole"})
            {
                navigation.SetResourceReference(ContentControl.ContentProperty,label);
                panel.UpdateLayout();
                Assert(Math.Abs(navigation.ActualWidth-120)<.6 && Math.Abs(navigation.ActualHeight-42)<.6 &&
                    navigation.TranslatePoint(new Point(),panel)==originalPosition &&
                    quit.TranslatePoint(new Point(),panel)==exitPosition &&
                    (string)navigation.Content==(string)panel.FindResource(label),
                    "footer remains stationary "+locale+" "+label+" "+look);
            }
            // 退回简洁后也要有实际模板，避免仍可聚焦但文字或拨钮已经消失。
            Assert(quick.ActualWidth>16 && quick.ActualHeight>=12 && quick.FocusVisualStyle!=null,
                "switch and quick startup stay usable "+locale+" "+look);
        }
        start.Visibility=initial;
        popups.Visibility=link.Visibility=Visibility.Collapsed;
        panel.UpdateLayout();
    }

    static void CheckHelp(Grid panel,string template)
    {
        string locale=Locale.Codes[Locale.Index];
        foreach(bool menu in new[]{false,true})
        {
            var toggle=(CheckBox)panel.FindName(menu?"FollowMenu":"FollowOverflow");
            string title=Locale.Text(menu?"MenuLabel":"OverflowLabel");
            Assert(toggle.Focusable && toggle.IsTabStop && toggle.IsChecked!=true &&
                AutomationProperties.GetName(toggle)==title && !string.IsNullOrWhiteSpace(title) &&
                AutomationProperties.GetHelpText(toggle)==Locale.Text(menu?"MenuHint":"OverflowHint") &&
                ToolTipService.GetInitialShowDelay(toggle)==500,"localized independent popup switch "+title+" "+locale);
        }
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
        // 2026/12/30 14:38:00  Xy9peng  三项主题使用本机语言名称、可访问提示和足够的键盘操作宽度。
        var theme=(ComboBox)panel.FindName("ThemeChoice");
        Assert(theme.Items.Count==3 && theme.Focusable && theme.MinHeight>=28 &&
            (string)((ComboBoxItem)theme.Items[0]).Content==Locale.Text("ThemeSimple") &&
            (string)((ComboBoxItem)theme.Items[1]).Content==Locale.Text("ThemeSoft") &&
            (string)((ComboBoxItem)theme.Items[2]).Content==Locale.Text("Liquid") &&
            AutomationProperties.GetName(theme)==Locale.Text("PanelTheme") &&
            AutomationProperties.GetHelpText(theme)==Locale.Text("PanelThemeHint"),
            "localized three-theme choice and help "+locale);
        var hideTray=(CheckBox)panel.FindName("HideTrayIcon");
        var hide=(Button)panel.FindName("Hide");
        HelpTips.TrayActions(panel,true);
        Assert(AutomationProperties.GetName(hideTray)==Locale.Text("HideTrayIcon") && hideTray.Focusable &&
            AutomationProperties.GetHelpText(hideTray)==Locale.Text("HiddenTrayHint") && ToolTipService.GetInitialShowDelay(hideTray)==500 &&
            (string)hide.Content==Locale.Text("HidePanel") && AutomationProperties.GetHelpText(hide)==Locale.Text("HiddenTrayHint") &&
            AutomationProperties.GetName((Button)panel.FindName("ClosePanel"))==Locale.Text("HidePanel"),
            "hidden tray describes shortcut and executable recovery "+locale);
        HelpTips.TrayActions(panel,false);
        Assert((string)hide.Content==Locale.Text("Tray") && AutomationProperties.GetHelpText(hide)==Locale.Text("TrayHint"),
            "visible tray restores original action "+locale);
        var iconChoice=(ComboBox)panel.FindName("SystemIcons");
        Assert(iconChoice.Items.Count==3 && AutomationProperties.GetName(iconChoice)==Locale.Text("SystemIcons") &&
            AutomationProperties.GetHelpText(iconChoice)==Locale.Text("SystemIconsHint") &&
            (string)((ComboBoxItem)iconChoice.Items[0]).Content==Locale.Text("FollowSystem") &&
            (string)((ComboBoxItem)iconChoice.Items[1]).Content==Locale.Text("White") &&
            (string)((ComboBoxItem)iconChoice.Items[2]).Content==Locale.Text("Black"),
            "localized system icon color control "+locale);
        foreach(string id in new[]{"InputIndicator","TrayArrow"})
        {
            var choice=(ComboBox)panel.FindName(id);
            Assert(choice.Items.Count==3 && AutomationProperties.GetName(choice)==Locale.Text(id) &&
                AutomationProperties.GetHelpText(choice)==Locale.Text(id+"Hint") && ToolTipService.GetInitialShowDelay(choice)==500 &&
                (string)((ComboBoxItem)choice.Items[0]).Content==Locale.Text("FollowSystem") &&
                (string)((ComboBoxItem)choice.Items[1]).Content==Locale.Text("White") &&
                (string)((ComboBoxItem)choice.Items[2]).Content==Locale.Text("Black"),"localized independent color "+id+" "+locale);
        }
        // 在同一行混排长短选项，检查真实文字中线，不能仅比较下拉框宽度。
        var colors=new[]{"TrayArrow","InputIndicator","SystemIcons","Letters"};
        double rowY=0,width=0,previousRight=0;
        for(int i=0;i<colors.Length;i++)
        {
            var box=(ComboBox)panel.FindName(colors[i]);
            int saved=box.SelectedIndex;
            box.SelectedIndex=i%3;
            panel.UpdateLayout();
            var value=(ContentPresenter)box.Template.FindName("SelectedValue",box);
            var title=(Viewbox)((Grid)box.Parent).Children[0];
            double center=box.ActualWidth/2;
            var point=value.TranslatePoint(new Point(value.ActualWidth/2,value.ActualHeight/2),box);
            double y=box.TranslatePoint(point,panel).Y;
            double x=box.TranslatePoint(new Point(),panel).X;
            var columns=(System.Windows.Controls.Primitives.UniformGrid)((Grid)box.Parent).Parent;
            Assert(columns.Children[i]==box.Parent && x>=previousRight && ((TextBlock)title.Child).Text==AutomationProperties.GetName(box),
                "foreground column order and caption "+colors[i]+" "+locale);
            previousRight=x+box.ActualWidth;
            if(i==0) { rowY=y; width=box.ActualWidth; }
            Assert(Math.Abs(point.X-center)<=1 && Math.Abs(title.TranslatePoint(new Point(title.ActualWidth/2,0),box).X-center)<=1 &&
                Math.Abs(rowY-y)<=1 && Math.Abs(width-box.ActualWidth)<=1 && value.ActualWidth>0 &&
                value.ActualWidth<=box.ActualWidth-31,"aligned foreground value and label "+colors[i]+" "+locale);
            box.SelectedIndex=saved;
        }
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
        foreach(string name in new[]{"Navigate","Style1","Native","Letters","SystemIcons","InputIndicator","TrayArrow","SizeSlider","Hide","Refresh"})
        {
            var control=(Control)panel.FindName(name);
            focus&=control.Focusable && control.FocusVisualStyle==style && control.IsTabStop;
        }
        // 2026/12/29 11:48:29  Xy9peng  非编辑控件拿到焦点时不启用输入法，真正的文本框仍能接受输入。
        var feedbackScroll=(ScrollViewer)panel.FindName("FeedbackScroll");
        Assert(feedbackScroll.FocusVisualStyle==null && !feedbackScroll.IsTabStop &&
            ((TextBox)panel.FindName("Subject")).FocusVisualStyle==null,
            "feedback suppresses the default dotted viewport ring, editors use their active border "+locale);
        bool input=true;
        foreach(string name in new[]{"HomeScroll","ConsolePage","PanelSlider","SizeSlider","Letters","SystemIcons","InputIndicator","TrayArrow","Language"})
        {
            var control=(Control)panel.FindName(name);
            input&=control.Focusable && !System.Windows.Input.InputMethod.GetIsInputMethodEnabled(control);
        }
        var option=new ComboBoxItem{Style=(Style)panel.Resources["Choice"]};
        input&=!System.Windows.Input.InputMethod.GetIsInputMethodEnabled(option);
        foreach(string name in new[]{"Subject","Details","Contact","HexValue"})
        {
            var field=(TextBox)panel.FindName(name);
            input&=field.Focusable && !field.IsReadOnly && System.Windows.Input.InputMethod.GetIsInputMethodEnabled(field);
        }
        Assert(input,"scroll, selection and sliders keep focus without starting text input, editors keep IME "+locale);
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
