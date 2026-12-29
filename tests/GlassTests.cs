// 2026/12/29 17:44:02  Xy9peng  对照侧栏与横栏的物理采样范围、边缘留白和中段透明区域。
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ClearBar;

partial class Tests
{
    [System.Runtime.InteropServices.DllImport("gdi32.dll")]
    static extern bool DeleteObject(IntPtr handle);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")]
    static extern bool PtInRegion(IntPtr region,int x,int y);

    static void CheckGlassSettings()
    {
        Engine.Decode(new string[0]);
        string key=new string('b',64);
        var map=Engine.Displays;
        map.Shared.SplitIndex=2;
        map.Shared.Targets[Engine.Liquid]=Engine.Gaussian;
        map.Independent=true;
        var other=map.Resolve(key);
        other.Normal=Engine.Gaussian;
        other.SplitIndex=3;
        other.Targets[Engine.Gaussian]=Engine.Split;
        var saved=Engine.Encode(Engine.Liquid,false);
        Assert(saved[14]=="1" && Engine.Decode(saved)==Engine.Liquid &&
            Engine.Editing.SplitMaterial==Engine.Liquid && Engine.MaximizedFor(Engine.Liquid)==Engine.Gaussian,
            "liquid material roundtrip and backward compatible acrylic flag");
        other=Engine.Displays.Resolve(key);
        Assert(other.Normal==Engine.Gaussian && other.Targets[Engine.Gaussian]==Engine.Split &&
            other.Material(Engine.Split)==Engine.Gaussian && other.SplitIndex==3 &&
            other.ColorValue(Engine.Gaussian)==0 && other.ColorValue(Engine.Liquid)==0,
            "independent split optics without tint");
        int at=Array.IndexOf(saved,"split-material-v1|shared|6");
        saved[at]="split-material-v1|shared|8";
        saved[30]="1,2,3,4,5,0";
        Engine.Decode(saved);
        Assert(Engine.Editing.SplitMaterial==1 && Engine.MaximizedFor(5)==0 && Engine.MaximizedFor(6)==-1 &&
            Engine.MaximizedFor(7)==-1,"old six-mode rules and corrupt extension keep defaults");
        saved[at]="split-material-v1|shared|7";
        saved[14]="0";
        Engine.Decode(saved);
        Assert(!Engine.SplitGlass && Engine.Editing.SplitIndex==0,"transparent split ignores stale material");
        Engine.Decode(new string[0]);

        CheckLiveGlass();

        // 2026/12/29 09:48:51  Xy9peng  测量灰阶阶跃的 10% 到 90% 扩散宽度，确保高斯明显宽于亚克力。
        foreach(int height in new[]{48,72,96,180})
        {
            var gray=new int[640];
            for(int x=320;x<gray.Length;x++)
            {
                gray[x]=0xffffff;
            }
            float sigma=GlassEffect.Sigma(height);
            var diffuse=GlassPreview.Blur(gray,gray.Length,1,sigma);
            int transition=Array.FindIndex(diffuse,pixel=>(pixel&255)>=230)-Array.FindIndex(diffuse,pixel=>(pixel&255)>=26);
            Assert(transition>=Math.Min(216,2.8*height) && sigma<=88 &&
                (diffuse[275]&255)==((diffuse[275]>>8)&255) && (diffuse[275]&255)==((diffuse[275]>>16)&255),
                "wide color-neutral gaussian step response, bounded on high DPI @"+height);
        }

        // 用实际任务栏宽高检查反光覆盖面积。超宽屏和每段自己的长边都应有透明区。
        foreach(int width in new[]{96,384,2560,5120})
        {
            var lights=Refraction.Reflections(width,48);
            bool clear=true;
            int lit=0;
            var edges=new[]{.5,47.5};
            for(int x=0;x<width;x++)
            {
                foreach(double y in edges)
                {
                    double t=(x+.5+Refraction.LightSlope*y)/(width+Refraction.LightSlope*48);
                    int flat=unchecked((int)0xff08152b);
                    int pixel=GlassPreview.Glaze(flat,lights,t);
                    if(pixel!=flat)lit++;
                    if(x>=width*.45 && x<width*.55)clear&=pixel==flat;
                }
            }
            Assert(clear && lit>0 && lit<=240,"reflection fades before the middle and remains local at width "+width);
        }
        // 深色、浅色常量背景在折射后不变。检查原先出现白线的 670 列。
        var wide=Refraction.Reflections(2560,48);
        foreach(int background in new[]{0x08152b,0xf2f6ff})
        {
            bool noWhiteLine=true;
            foreach(double y in new[]{.5,47.5})
            {
                int shadow=GlassPreview.Glaze(background,Refraction.Shadow,y/48);
                for(int x=1170;x<1840;x++)
                {
                    double t=(x+.5+Refraction.LightSlope*y)/(2560+Refraction.LightSlope*48);
                    int pixel=GlassPreview.Glaze(shadow,wide,t);
                    noWhiteLine&=pixel==shadow && (pixel&255)<=(background&255) &&
                        ((pixel>>8)&255)<=((background>>8)&255) && ((pixel>>16)&255)<=((background>>16)&255);
                }
            }
            Assert(noWhiteLine,"flat wallpaper has no bright rails at 2560x48 over "+background);
        }
    }

    // 从 28 到 180 像素逐行检查可见区与取样区。每行只画一次，来源单调不反转。
    static void CheckLiveGlass()
    {
        bool ordered=true,contained=true;
        for(int h=28;h<=180;h++)
        {
            foreach(int length in new[]{h,2*h,40*h,65535})
            {
                var source=new int[h];
                var seen=new bool[h];
                int count=0;
                foreach(var band in Refraction.Bands(length,h))
                {
                    count++;
                    ordered&=band.End>band.First && band.First>=0 && band.End<=h;
                    contained&=band.Scale>=.719 && band.Scale<1 && band.Offset>0 &&
                        length*band.Scale+band.Offset<length;
                    for(int y=band.First;y<band.End;y++)
                    {
                        ordered&=!seen[y];
                        seen[y]=true;
                        source[y]=y+band.Delta;
                    }
                }
                ordered&=count<=41 && source[0]>=Math.Min(18,h*.18) &&
                    source[h/4]>h/4 && source[h/2]==h/2;
                for(int y=0;y<h;y++)
                {
                    ordered&=seen[y] && source[y]+source[h-1-y]==h-1 &&
                        (y==0 || (source[y]>=source[y-1] && source[y]-source[y-1]<=1));
                    contained&=source[y]>=0 && source[y]<h;
                }
            }
        }
        Assert(ordered,"all scales cover the lens exactly once, bend at quarter depth and never reverse HUD text");
        Assert(contained,"magnification stays inside every segment, including the shortest and widest panes");
        foreach(int h in new[]{28,48,60,72,96,180})
        {
            int w=40*h;
            foreach(bool side in new[]{false,true})
            {
                var layout=new Segments.Layout{Width=side?h:w,Height=side?w:h,Left=-w,Top=-h,
                    Start=3*h,End=14*h,SecondStart=25*h,SecondEnd=34*h};
                var axes=layout.Axes;
                foreach(bool square in new[]{false,true})
                {
                    layout.Square=square;
                    bool exact=true;
                    int count=0;
                    var present=new bool[w];
                    foreach(var pane in Refraction.Panes(layout.Width,layout.Height,layout))
                    {
                        var rect=axes.Slice(pane.Left,pane.Right);
                        exact&=pane.Radius==(square?0:Refraction.Radius(h,true)) &&
                            rect.Left>=0 && rect.Right<=layout.Width && rect.Top>=0 && rect.Bottom<=layout.Height &&
                            (side?rect.Width:rect.Height)==h;
                        for(int j=pane.Left;j<pane.Right;j++)
                        {
                            exact&=!present[j];
                            present[j]=true;
                        }
                        count++;
                    }
                    for(int j=0;j<w;j++)exact&=present[j]!=layout.ContainsGap(j);
                    Assert(count==3 && exact,"independent glass pieces preserve both gaps and radii @"+h+
                        " side="+side+" square="+square);
                }
                layout.SecondStart=layout.SecondEnd=0;
                var pair=new System.Collections.Generic.List<Refraction.Pane>(Refraction.Panes(layout.Width,layout.Height,layout));
                Assert(pair.Count==2 && pair[0].Left==0 && pair[0].Right==layout.Start &&
                    pair[1].Left==layout.End && pair[1].Right==w,"two glass pieces follow local axes @"+h+" side="+side);
                layout.SecondStart=layout.End;
                layout.SecondEnd=34*h;
                Assert(!HasGlass(layout.Width,layout.Height,layout) && !HasGlass(layout.Height,layout.Width,layout),
                    "invalid glass layout is never drawn @"+h+" side="+side);
            }
        }
        Assert(!HasGlass(100,48,null) && !HasGlass(2560,0,null) && HasGlass(2560,48,null) &&
            HasGlass(72,3072,null),"glass validates full bars independently on mixed DPI displays");
        CheckGlassPixels();
    }

    static bool HasGlass(int w,int h,Segments.Layout layout)
    {
        foreach(var piece in Refraction.Panes(w,h,layout))return true;
        return false;
    }

    // 连续复用缓冲区。检查画面折返、换色时的边缘位置、轮廓对比度和残影。
    static void CheckGlassPixels()
    {
        const int w=360,h=48;
        int dark=unchecked((int)0xff0f0b51),light=unchecked((int)0xffea3633);
        var scene=new int[w*h];
        var scratch=new int[scene.Length];
        var output=new int[scene.Length];
        bool tracking=true;
        double bend=0;
        foreach(int x in new[]{25,170,286,145,148,25,274})
        {
            for(int y=0;y<h;y++)
                for(int j=0;j<w;j++)
                    scene[y*w+j]=y>=5 && y<h-5 && j>=x && j<x+36?light:dark;
            GlassPreview.LensPane(scene,scratch,output,w,0,w,0,h);
            foreach(var band in Refraction.Bands(w,h))
                for(int y=band.First;y<band.End;y++)
                {
                    int background=(GlassPreview.Glaze(dark,Refraction.Sheen,(y+.5)/h)>>16)&255;
                    double weight=0,center=0;
                    int sharp=0;
                    for(int j=0;j<w;j++)
                    {
                        int red=((output[y*w+j]>>16)&255)-background;
                        double u=(j+.5)*band.Scale+band.Offset;
                        if(u<x-4 || u>x+40)tracking&=red==0;
                        if(red>=180)sharp++;
                        if(red>0){weight+=red;center+=red*(j+.5);}
                    }
                    tracking&=weight>6100 && sharp>=32 && sharp<44 &&
                        Math.Abs(center/weight*band.Scale+band.Offset-(x+18))<.65;
                    if(y==0)bend=Math.Max(bend,Math.Abs(center/weight-(x+18)));
                }
        }
        Assert(tracking && bend>9,"preview bends a moving strip without blurring away its outline or leaving a second strip");
        foreach(int color in new[]{unchecked((int)0xffc17c39),unchecked((int)0xff888889),dark,light})
        {
            for(int i=0;i<scene.Length;i++)scene[i]=color;
            GlassPreview.LensPane(scene,scratch,output,w,0,w,0,h);
            bool flat=true;
            for(int i=0;i<scene.Length;i++)
                flat&=output[i]==GlassPreview.Glaze(color,Refraction.Sheen,(i/w+.5)/h);
            Assert(flat,"uniform cut removes the previous scene with only the intended highlights "+color);
        }
        for(int i=0;i<scene.Length;i++)scene[i]=(i/w==21 || i/w==26)?light:dark;
        GlassPreview.LensPane(scene,scratch,output,w,0,w,0,h);
        bool clear=true;
        for(int x=0;x<w;x++)
        {
            foreach(int row in new[]{21,26})
            {
                int middle=(output[row*w+x]>>16)&255;
                clear&=middle>125 && middle<175;
            }
            foreach(int row in new[]{0,1,46,47})
                clear&=output[row*w+x]==GlassPreview.Glaze(dark,Refraction.Sheen,(row+.5)/h);
        }
        Assert(clear,"one-pixel central HUD rules stay distinct and do not repeat at the rim");
        for(int i=0;i<scene.Length;i++)scene[i]=output[i]=i%w<108?dark:(i%w>=222?light:0);
        GlassPreview.LensPane(scene,scratch,output,w,0,108,0,h);
        GlassPreview.LensPane(scene,scratch,output,w,222,w,0,h);
        clear=true;
        for(int i=0;i<scene.Length;i++)
            clear&=output[i]==(scene[i]==0?0:GlassPreview.Glaze(scene[i],Refraction.Sheen,(i/w+.5)/h));
        Assert(clear,"glass edges do not import adjacent colors or bridge a transparent gap");
    }

    static int[] ScenePixels(BitmapSource image)
    {
        int[] data=new int[image.PixelWidth*image.PixelHeight];
        image.CopyPixels(data,4*image.PixelWidth,0);
        return data;
    }
    static bool UsesFace(Drawing source,string file)
    {
        var run=source as GlyphRunDrawing;
        if(run!=null)
        {
            var uri=run.GlyphRun.GlyphTypeface.FontUri;
            return uri.Scheme=="pack" && uri.AbsolutePath.EndsWith("/fonts/"+file+".ttf",StringComparison.OrdinalIgnoreCase);
        }
        var group=source as DrawingGroup;
        if(group!=null)foreach(var child in group.Children)if(UsesFace(child,file))return true;
        return false;
    }

    static bool RoundedLabel(DependencyObject root,string label,string face)
    {
        var text=root as TextBlock;
        if(text!=null && text.Text==label && UsesFace(VisualTreeHelper.GetDrawing(text),face))return true;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
            if(RoundedLabel(VisualTreeHelper.GetChild(root,i),label,face))return true;
        return false;
    }

    // 2026/12/29 14:17:08  Xy9peng  验证两种主题、底色、显示缩放及页面缓存，任务栏光学测试独立保留。
    /// <summary>在内存中的 panel 两种主题间往返，检查图层、字体、输入和切页结果，最后恢复简洁。</summary>
    static void CheckPanelThemes(Grid panel)
    {
        // 2026/12/29 10:37:38  Xy9peng  仅非编辑控件跳过输入法。保留反馈和颜色编辑框的正常输入上下文。
        Assert(!System.Windows.Input.InputMethod.GetIsInputMethodEnabled(panel) &&
            !System.Windows.Input.InputMethod.GetIsInputMethodEnabled((Button)panel.FindName("Navigate")) &&
            System.Windows.Input.InputMethod.GetIsInputMethodEnabled((TextBox)panel.FindName("Subject")) &&
            System.Windows.Input.InputMethod.GetIsInputMethodEnabled((TextBox)panel.FindName("Details")) &&
            System.Windows.Input.InputMethod.GetIsInputMethodEnabled((TextBox)panel.FindName("Contact")) &&
            System.Windows.Input.InputMethod.GetIsInputMethodEnabled((TextBox)panel.FindName("HexValue")),
            "panel skips input service on navigation while preserving IME in editable fields");
        Assert(PanelTheme.TransitionRate(0)==60 && PanelTheme.TransitionRate(60)==60 &&
            PanelTheme.TransitionRate(144)==144 && PanelTheme.TransitionRate(200)==200 &&
            PanelTheme.TransitionRate(240)==240,"navigation follows the active monitor above 120 Hz");
        var title=(TextBlock)panel.FindName("Brand");
        var home=(Grid)panel.FindName("HomePage");
        var before=System.Windows.Documents.TextElement.GetForeground(home);
        var status=(TextBlock)panel.FindName("Detail");
        status.Text="1 / 1 "+Locale.Text("NativeActive");
        title.Text="澄栏";
        PanelTheme.Apply(panel,true);
        panel.Measure(new Size(464,716));
        panel.Arrange(new Rect(0,0,464,716));
        panel.UpdateLayout();
        var draw=new RenderTargetBitmap(464,716,96,96,PixelFormats.Pbgra32);
        draw.Render(panel);
        var note=(TextBlock)panel.FindName("LoginAdvice");
        var sample=new TextBlock{Text=note.Text,FontFamily=note.FontFamily,FontSize=note.FontSize,
            FontWeight=note.FontWeight,TextWrapping=TextWrapping.Wrap};
        sample.Measure(new Size(382,double.PositiveInfinity));
        Assert(status.ActualHeight>0 && status.ActualHeight<30 && sample.DesiredSize.Height<30 &&
            TextOptions.GetTextHintingMode(panel)==TextHintingMode.Animated,
            "native status and login note stay on one line in the Chinese panel");
        status.SetResourceReference(TextBlock.TextProperty,"CBLoading");
        Assert(RoundedLabel(title,"澄栏","bold") &&
            RoundedLabel((TextBlock)panel.FindName("EnglishBrand"),"ClearBar","medium") &&
            RoundedLabel((RadioButton)panel.FindName("Style6"),Locale.Text("Liquid"),"medium") &&
            RoundedLabel((Button)panel.FindName("Navigate"),Locale.Text("Console"),"bold"),
            "rendered brand, mode and navigation glyphs use the bundled rounded faces");
        var mode=(Border)panel.FindName("ModeCard");
        var page=(Grid)panel.FindName("Interface");
        var relief=mode.Child;
        var choice=(ComboBox)panel.FindName("ThemeChoice");
        var theme=(ResourceDictionary)panel.Resources["SoftPalette"];
        var tint=(Border)panel.FindName("Tint");
        var detail=(TextBox)panel.FindName("Details");
        detail.Text="test draft";
        Assert(choice.Items.Count==2 && choice.Focusable && choice.SelectedIndex==0 &&
            panel.FindName("LiquidScene")==null && panel.FindName("GlassMode")==null &&
            page.Resources.MergedDictionaries.Contains(theme) && Engine.Modes.Length==8 &&
            Engine.Modes[Engine.Liquid]=="Liquid","two panel themes remain independent of all eight taskbar modes");
        double width=mode.ActualWidth,height=mode.ActualHeight;
        int[] baseline=ScenePixels(draw);
        foreach(bool soft in new[]{false,true,true,false})
        {
            PanelTheme.Apply(panel,soft);
            panel.UpdateLayout();
            Assert(mode.Child==relief && detail.Text=="test draft" && mode.ActualWidth==width && mode.ActualHeight==height &&
                page.Resources.MergedDictionaries.Count== (soft?1:0) &&
                ((SolidColorBrush)System.Windows.Documents.TextElement.GetForeground(home)).Color.R<64,
                "theme preserves text, content, layout and one palette "+soft);
            if(!soft)
            {
                var simple=new RenderTargetBitmap(464,716,96,96,PixelFormats.Pbgra32);
                simple.Render(panel);
                var plain=ScenePixels(simple);
                int changed=0;
                for(int i=0;i<plain.Length;i++){if(plain[i]!=baseline[i]){changed++;}}
                Assert(changed>30000,"soft and simple panels draw distinct pixels");
            }
            foreach(int percent in new[]{0,50,100})
            {
                // 2026/12/29 14:53:04  Xy9peng  拟态无论层次多高均不透光，简洁按原公式调背景。
                PanelTheme.Adjust(panel,soft,true,percent);
                double expected=soft?1:1-.0088*percent;
                Assert(Math.Abs(tint.Opacity-expected)<.001 && title.Opacity==1 && mode.Opacity==1 &&
                    ((TextBlock)panel.FindName("PanelValue")).Text==percent+"%",
                    "panel tint does not fade content "+soft+" "+percent);
            }
            PanelTheme.Adjust(panel,soft,false,100);
            Assert(tint.Opacity==1,"unavailable backdrop keeps opaque panel "+soft);
        }
        detail.Text="";
        // 快速折返只保留最后一次位移。完成时不保留动画缓存和非整数偏移。
        var edge=new Border();
        RunPanelTask(async delegate
        {
            PanelTheme.Slide(edge,18,0,75,true);
            PanelTheme.Slide(edge,-18,0,165,true);
            var cache=edge.CacheMode as BitmapCache;
            Assert(cache!=null && !cache.SnapsToDevicePixels && edge.IsHitTestVisible,
                "in-flight page can move by a fraction of a pixel");
            while(edge.CacheMode!=null){await System.Threading.Tasks.Task.Delay(8);}
            Assert(edge.Opacity==1 && ((TranslateTransform)edge.RenderTransform).X==0,
                "latest page settles and releases its cache");
        });
        PanelTheme.Adjust(panel,false,true,100);
        Assert(Math.Abs(tint.Opacity-.12)<.001 && ((SolidColorBrush)tint.Background).Color.R==240,
            "plain panel restores its original light tint and opacity");
        PanelTheme.Adjust(panel,false,false,0);
        title.Text="";
        panel.UpdateLayout();
        Assert(System.Windows.Documents.TextElement.GetForeground(home)==before,"return to the simple palette");
    }

    static void AwaitPreview(Image strip)
    {
        RunPanelTask(async delegate
        {
            while(strip.Source==null)await System.Threading.Tasks.Task.Delay(5);
        });
    }

    static void CheckOpticalPreview(Grid panel)
    {
        var face=new FontFamily(new Uri("pack://application:,,,/"),"./fonts/#ClearBar Rounded");
        foreach(var weight in new[]{FontWeights.Medium,FontWeights.Bold})
        {
            var type=new Typeface(face,FontStyles.Normal,weight,FontStretches.Normal);
            GlyphTypeface actual;
            bool embedded=type.TryGetGlyphTypeface(out actual) && actual.Weight==weight &&
                actual.FontUri.Scheme=="pack" && actual.CharacterToGlyphMap.ContainsKey('澄') &&
                actual.CharacterToGlyphMap.ContainsKey('X') && actual.CharacterToGlyphMap.ContainsKey('1') &&
                actual.CharacterToGlyphMap.ContainsKey('·');
            if(embedded)
                foreach(var row in Locale.Rows.Values)
                    for(int i=0;i<4;i++)
                        foreach(char c in row[i+1])
                            if(c>=0x3400 && c<=0x9fff && !actual.CharacterToGlyphMap.ContainsKey(c))embedded=false;
            Assert(embedded,"packaged rounded font covers four Chinese locales "+weight);
        }
        CheckPanelThemes(panel);
        var strip=(Image)panel.FindName("OpticalPreview");
        var toggle=(Button)panel.FindName("SwitchScene");
        GlassPreview.Show(panel,Engine.Liquid,false);
        if(!SystemParameters.HighContrast)
        {
            Assert(strip.Source==null,"cold preview generation yields to the UI thread");
            AwaitPreview(strip);
            var original=strip.Source;
            GlassPreview.Show(panel,Engine.Liquid,false);
            Assert(original!=null && original==strip.Source && strip.Source.IsFrozen && !strip.IsHitTestVisible &&
                toggle.Visibility==Visibility.Visible,"static preview reuses frozen frame");
            GlassPreview.Show(panel,Engine.Gaussian,false);
            GlassPreview.Show(panel,Engine.Liquid,true);
            GlassPreview.Show(panel,Engine.Gaussian,false);
            AwaitPreview(strip);
            Assert(strip.Source!=original && strip.Source!=null &&
                Canvas.GetTop((Canvas)panel.FindName("PreviewApps"))==73,"gaussian preview keeps icons on the lens");
            var cachedGaussian=strip.Source;
            GlassPreview.Show(panel,Engine.Liquid,true);
            GlassPreview.Show(panel,Engine.Liquid,false);
            Assert(strip.Source==original,"cached liquid preview available immediately during another request");
            GlassPreview.Show(panel,Engine.Liquid,true);
            AwaitPreview(strip);
            GlassPreview.Show(panel,Engine.Gaussian,false);
            Assert(strip.Source==cachedGaussian,"back navigation reuses the frozen gaussian frame");

            // 2026/12/29 11:25:35  Xy9peng  收起时释放画面，快速重开复用同一帧。隐藏时切换材质不会带回旧图。
            var preview=(GlassPreview.PreviewFrames)strip.Tag;
            preview.Trim();
            Assert(strip.Source==null,"hidden panel detaches the displayed preview");
            preview.Warm();
            Assert(strip.Source==cachedGaussian,"quick reopen reuses the available matching preview");
            preview.Trim();
            GlassPreview.Show(panel,Engine.Liquid,false);
            preview.Warm();
            Assert(strip.Source==null,"a hidden material change cannot reuse a stale preview");
            AwaitPreview(strip);
            Assert(strip.Source!=cachedGaussian && strip.Source.IsFrozen,"reopening builds the newly selected material");
            preview.Trim();
            GlassPreview.Show(panel,0,false);
            preview.Warm();
            Assert(strip.Source==null,"clear style leaves the large optical preview detached");
        }
        GlassPreview.Show(panel,1,false);
        Assert(strip.Source==null && strip.Visibility==Visibility.Collapsed && toggle.Visibility==Visibility.Collapsed &&
            Canvas.GetTop((Canvas)panel.FindName("PreviewApps"))==114,
            "preview clears on switching back to acrylic");

        var normal=ScenePixels(GlassPreview.Create(true,false,true,false,false));
        var moved=ScenePixels(GlassPreview.Create(true,false,true,true,false));
        var gaussian=ScenePixels(GlassPreview.Create(false,false,true,true,false));
        int intact=0,bent=0,center=0;
        for(int y=0;y<284;y++)for(int x=0;x<840;x++)
        {
            int p=y*840+x;
            bool gap=(x>=112 && x<338) || (x>=504 && x<646);
            if((y<206 || gap) && moved[p]!=gaussian[p])intact++;
            if(y>=206 && x<72 && moved[p]!=gaussian[p])bent++;
            if(y>=206 && x>=338 && x<504 && moved[p]!=normal[p])center++;
        }
        Assert(intact==0 && bent>1000 && center>5000,"two clear gaps and independent center material when start moves");
        foreach(bool night in new[]{false,true})
        {
            var lens=ScenePixels(GlassPreview.Create(true,night,false,false,false));
            int changed=0,curved=0,change=0;
            for(int x=270;x<570;x++)
            {
                for(int y=150;y<178;y++)
                {
                    int pixel=lens[y*840+x],raw=GlassPreview.Pixel(x,y,840,284,night);
                    int difference=0;
                    for(int bit=0;bit<=16;bit+=8)
                        difference=Math.Max(difference,Math.Abs(((pixel>>bit)&255)-((raw>>bit)&255)));
                    if(difference>=4)changed++;
                    change+=difference;
                }
                for(int y=115;y<125;y++)
                    if(lens[y*840+x]!=GlassPreview.Pixel(x,y,840,284,night))curved++;
            }
            Assert(changed>500 && change<8400*24 && curved>1000,
                "preview changes central detail without losing the scene or bevel, night="+night);
        }
        int[] impulse=new int[33*33];
        impulse[544]=0xffffff;
        int[] blurred=GlassPreview.Blur(impulse,33,33,2);
        Assert(blurred[544]>blurred[546] && blurred[546]==blurred[542] && blurred[546]==blurred[478] &&
            blurred[546]>blurred[552],"separable gaussian impulse symmetry");
    }
}
