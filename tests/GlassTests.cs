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
        var firstReturn=new GlassReturn();
        var secondReturn=new GlassReturn();
        Assert(!firstReturn.Change(false) && !firstReturn.Change(true) && firstReturn.Change(false),"only a fullscreen exit starts glass recovery");
        int ticket=firstReturn.Epoch;
        Assert(!firstReturn.Change(false) && firstReturn.Current(ticket) && !secondReturn.Change(true) &&
            firstReturn.Current(ticket),"same state and another display preserve glass recovery");
        Assert(!firstReturn.Change(true) && !firstReturn.Current(ticket) && firstReturn.Change(false) &&
            !firstReturn.Current(ticket) && firstReturn.Current(firstReturn.Epoch),"reentry invalidates both old glass refreshes");
        var edgeLog=new GlassTransition();
        Assert(!edgeLog.Record(false,0) && edgeLog.Record(true,1000) && !edgeLog.Record(true,2000) &&
            edgeLog.Record(false,3000),"glass foreground changes only");
        for(int t=4000;t<=8000;t+=2000)
            Assert(edgeLog.Record(true,t) && edgeLog.Record(false,t+1000),"brief switches visible");
        Assert(!edgeLog.Record(true,10000) && !edgeLog.Record(false,11000) &&
            edgeLog.Record(true,61000) && edgeLog.Record(false,62000),"bounded glass transition pairs");
        Assert(RenderTrace.Valid("%1 1 1 Glass Leave Live") && RenderTrace.Valid("%1 2 9 Glass Enter Worker") &&
            RenderTrace.Valid("%1 1 1 Glass Early Bound") && RenderTrace.Valid("%1 1 1 Glass Late Failed") &&
            !RenderTrace.Valid("%1 1 1 Glass Leave title"),"glass diagnostic whitelist");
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

        // 2026/12/29 10:37:26  Xy9peng  负坐标、混合缩放、反向屏序和超大桌面下都不能取到相邻画面。
        var mainBar=new System.Drawing.Rectangle(-3072,1848,3072,72);
        var sideBar=new System.Drawing.Rectangle(0,1589,1920,48);
        var union=System.Drawing.Rectangle.Union(mainBar,sideBar);
        Assert(EdgeWorker.CanShare(mainBar,sideBar) && EdgeWorker.CanShare(sideBar,mainBar) &&
            union.Width==4992 && union.Height==331,"dual bar source accepts adjoining mixed DPI in either order");
        Assert(!EdgeWorker.CanShare(mainBar,mainBar) &&
            !EdgeWorker.CanShare(mainBar,new System.Drawing.Rectangle(4,1848,1920,48)) &&
            !EdgeWorker.CanShare(mainBar,new System.Drawing.Rectangle(0,300,1920,48)) &&
            !EdgeWorker.CanShare(mainBar,new System.Drawing.Rectangle(0,1848,6144,48)) &&
            !EdgeWorker.CanShare(sideBar,new System.Drawing.Rectangle(1920,int.MaxValue,1000,48)) &&
            !EdgeWorker.CanShare(mainBar,new System.Drawing.Rectangle(0,int.MinValue,1000,48)),
            "cloned, gapped, tall, oversized or invalid rectangles keep separate sources");
        foreach(var bar in new[]{mainBar,sideBar})
        {
            var ranges=new Segments.Layout{Width=bar.Width,Height=bar.Height,Start=200,End=620,SecondStart=990,SecondEnd=1270};
            foreach(var layout in new[]{null,ranges})
            {
                var slices=Refraction.Bands(bar.Width,bar.Height,layout);
                var original=slices.ToArray();
                bool exact=slices.Count>0 && Refraction.Offset(slices,bar,union);
                for(int i=0;i<slices.Count;i++)
                {
                    var band=slices[i];
                    var source=new EdgeProjection.SourceRect(band);
                    exact&=source.Left+union.Left==bar.Left+original[i].X+original[i].DX &&
                        source.Top+union.Top==bar.Top+original[i].Y+original[i].DY &&
                        source.Right+union.Left<=bar.Right && source.Bottom+union.Top<=bar.Bottom &&
                        band.X==original[i].X && band.Y==original[i].Y;
                }
                Assert(exact,"shared bands confined to one physical bar "+bar.Height+" split="+(layout!=null));
            }
        }
        var unsafeBands=Refraction.Bands(mainBar.Width,mainBar.Height,null);
        unsafeBands.Add(new Refraction.Band(0,0,1,1,-1,0));
        Assert(!Refraction.Offset(unsafeBands,mainBar,union),"deny sampling outside the bar before showing any pixels");

        foreach(int h in new[]{28,48,60,72,96,180})
        {
            int w=40*h;
            var split=new Segments.Layout{Width=w,Height=h,Start=3*h,End=14*h,SecondStart=25*h,SecondEnd=34*h};
            bool safe=true;
            var bands=Refraction.Bands(w,h,split);
            foreach(var part in bands)
            {
                int x=part.X+part.DX,y=part.Y+part.DY;
                safe&=x>=0 && y>=0 && x+part.Width<=w && y+part.Height<=h && part.Width>0 && part.Height>0;
                if(part.DX!=0) safe&=!split.ContainsGap(x) && !split.ContainsGap(x+part.Width-1);
            }
            var upright=new Segments.Layout{Width=h,Height=w,Start=split.Start,End=split.End,
                SecondStart=split.SecondStart,SecondEnd=split.SecondEnd};
            var sideBands=Refraction.Bands(h,w,upright);
            bool transposed=sideBands.Count==bands.Count && sideBands.Count>0;
            for(int i=0;transposed && i<bands.Count;i++)
            {
                var a=bands[i];
                var b=sideBands[i];
                transposed=b.X==a.Y && b.Y==a.X && b.Width==a.Height && b.Height==a.Width &&
                    b.DX==a.DY && b.DY==a.DX && b.X+b.DX>=0 && b.X+b.DX+b.Width<=h &&
                    b.Y+b.DY>=0 && b.Y+b.DY+b.Height<=w;
            }
            Assert(transposed,"vertical refraction keeps bands and samples on the same monitor "+h);
            var plain=Refraction.Bands(w,h,null);
            int[] shifts=Refraction.RowOffsets(h);
            foreach(var b in plain)
                for(int y=b.Y;y<b.Y+b.Height;y++)safe&=b.DY==shifts[y];
            for(int y=1;y<h/2;y++)safe&=Math.Abs((y+shifts[y])-(y-1+shifts[y-1]))<=3;
            for(int y=0;y<h/2;y++)
                safe&=shifts[y]==-shifts[h-1-y] && shifts[y]>=shifts[y+1] && (y<h*3/8 || shifts[y]==0);
            Assert(safe && shifts[0]>0 && shifts[Math.Min(16,h/4)]>0 && bands.Count==plain.Count+16 &&
                plain.Count>=8 && bands.Count<=64,
                "liquid bounded edge bands with left start at height "+h);
            foreach(bool square in new[]{false,true})
            {
                upright.Square=square;
                IntPtr sideShape=Refraction.Outline(h,w,upright);
                IntPtr sideEdge=Refraction.EdgeRegion(h,w,upright,sideBands);
                try
                {
                    Assert(sideShape!=IntPtr.Zero && sideEdge!=IntPtr.Zero &&
                        PtInRegion(sideShape,h/2,h) && !PtInRegion(sideShape,h/2,5*h) &&
                        !PtInRegion(sideEdge,h/2,h) && PtInRegion(sideEdge,0,h) && !PtInRegion(sideEdge,0,5*h),
                        "side glass preserves middle and both gaps "+square+" @"+h);
                }
                finally
                {
                    if(sideShape!=IntPtr.Zero){DeleteObject(sideShape);}
                    if(sideEdge!=IntPtr.Zero){DeleteObject(sideEdge);}
                }
                split.Square=square;
                IntPtr shape=Refraction.Outline(w,h,split);
                try
                {
                    bool valid=shape!=IntPtr.Zero && PtInRegion(shape,0,0)==square &&
                        PtInRegion(shape,split.End,0)==square && !PtInRegion(shape,w,h/2);
                    for(int x=0;x<w;x++)
                        valid&=PtInRegion(shape,x,h/2)!=split.ContainsGap(x);
                    Assert(valid,"projection follows the material at both gaps "+square+" @"+h);
                }
                finally{DeleteObject(shape);}
            }
            split.SecondStart=split.End;
            Assert(Refraction.Bands(w,h,split).Count==0,"reject overlapping gaps at height "+h);
        }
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
        bool bounded=true;
        for(int h=28;h<=180;h++)
        {
            var rows=Refraction.RowOffsets(h);
            var split=new Segments.Layout{Width=h*12,Height=h,Start=h,End=3*h,SecondStart=5*h,SecondEnd=11*h};
            var bands=Refraction.Bands(split.Width,h,split);
            bounded&=bands.Count<=64;
            foreach(var band in bands)
            {
                var source=new EdgeProjection.SourceRect(band);
                bounded&=source.Left>=0 && source.Right<=split.Width && source.Top>=0 && source.Bottom<=h &&
                    source.Left-band.DX==band.X && source.Right-band.DX==band.X+band.Width &&
                    source.Top-band.DY==band.Y && source.Bottom-band.DY==band.Y+band.Height;
                // 2026/12/29 09:22:30  Xy9peng  边带不能采到自身，否则实机会出现整行近黑的横带。
                if(band.DY!=0)
                {
                    bounded&=rows[(int)source.Top]==0 && rows[(int)source.Bottom-1]==0;
                }
                bounded&=band.Width>0 && band.Height>0 && band.Y+band.DY>=0 && band.Y+band.DY+band.Height<=h;
                if(band.DX==0)continue;
                bounded&=rows[band.Y]==0 && rows[band.Y+band.Height-1]==0 &&
                    !split.ContainsGap(band.X+band.DX) && !split.ContainsGap(band.X+band.DX+band.Width-1);
            }
        }
        Assert(bounded,"projection stays in bounds and separates side from row samples across all heights");
        // 覆盖双屏实际高度和侧边加宽的高缩放场景。
        foreach(int height in new[]{48,72,96})
        {
            CheckSharedEdges(height);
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

    /// <summary>用任务栏物理高度 h 检查四种投影遮罩和取样范围，断言失败时报告布局，使用后释放区域句柄。</summary>
    static void CheckSharedEdges(int h)
    {
        const int w=2560;
        Assert(Refraction.Overlaps(-w,-h,w,h,-400,-32,300,24) &&
            !Refraction.Overlaps(-w,-h,w,h,0,-32,300,24) &&
            !Refraction.Overlaps(-w,-h,w,h,-400,-300,-2,-h) &&
            !Refraction.Overlaps(0,0,w,h,150,12,150,16),
            "background movement observes physical overlap on negative-coordinate monitors");
        IntPtr moving=new IntPtr(3),last=IntPtr.Zero;
        Assert(!Refraction.AffectsSource(ref last,moving,false) &&
            Refraction.AffectsSource(ref last,moving,true) && Refraction.AffectsSource(ref last,moving,true) &&
            !Refraction.AffectsSource(ref last,new IntPtr(4),false) &&
            Refraction.AffectsSource(ref last,moving,false) && !Refraction.AffectsSource(ref last,moving,false),
            "refresh while moving under glass and once after leaving the taskbar");

        foreach(var clip in new Segments.Layout[]{null,
            new Segments.Layout{Width=w,Height=h,Start=338,End=1978},
            new Segments.Layout{Width=w,Height=h,Start=116,End=710,SecondStart=1180,SecondEnd=2030},
            new Segments.Layout{Width=w,Height=h,Start=116,End=710,SecondStart=1180,SecondEnd=2030,Square=true}})
        {
            var bands=Refraction.Bands(w,h,clip);
            var region=Refraction.EdgeRegion(w,h,clip,bands);
            var counts=new byte[w*h];
            bool clear=region!=IntPtr.Zero;
            try
            {
                foreach(var band in bands)
                {
                    var source=new EdgeProjection.SourceRect(band);
                    for(int sy=(int)source.Top;sy<source.Bottom;sy++)
                        for(int sx=(int)source.Left;sx<source.Right;sx++)
                        {
                            int x=sx-band.DX,y=sy-band.DY;
                            if(!PtInRegion(region,x,y))continue;
                            clear&=!PtInRegion(region,sx,sy) && ++counts[y*w+x]==1 && (clip==null || (!clip.ContainsGap(x) && !clip.ContainsGap(sx)));
                        }
                }
                var rows=Refraction.RowOffsets(h);
                foreach(var pane in Refraction.Panes(w,h,clip))
                {
                    int middle=(pane.Left+pane.Right)/2;
                    for(int y=0;y<h;y++)
                        clear&=counts[y*w+middle]==(rows[y]==0?0:1) &&
                            PtInRegion(region,middle,y)==(rows[y]!=0);
                    clear&=counts[h/2*w+pane.Left]==1 && counts[h/2*w+pane.Right-1]==1;
                }
                for(int x=0;x<w;x++)
                    if(clip!=null && clip.ContainsGap(x))
                        for(int y=0;y<h;y++)clear&=!PtInRegion(region,x,y);
            }
            finally{if(region!=IntPtr.Zero)DeleteObject(region);}
            Assert(clear,"edge samples avoid projected pixels, center and gaps remain clear @"+h+" "+
                (clip==null?"whole":clip.SecondStart==0?"two":clip.Square?"square three":"round three"));
        }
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

    // 2026/12/30 15:00:00  Xy9peng  以多种物理带宽验证窗口四边向内折射、中央直通。真实背景由合成器读取。
    static void CheckPanelLens()
    {
        foreach(float width in new[]{30f,38f,45f,60f})
        {
            float previous=-1;
            bool valid=true;
            for(int i=0;i<=width;i++)
            {
                float n=i+PanelLens.Normal(width,i);
                valid&=n>=i && n>previous && n<=width && PanelLens.Bend(width,i)>=0;
                previous=n;
            }
            Assert(valid && previous==width && PanelLens.Bend(width,width)==0,
                "panel edge is monotonic and converges to the live center "+width);
        }
    }

    // 2026/12/29 14:17:08  Xy9peng  验证两种主题、底色、显示缩放及页面缓存，任务栏光学测试独立保留。
    /// <summary>在内存中的 panel 三种主题间往返，检查图层、字体、输入和切页结果，最后恢复简洁。</summary>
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
        PanelTheme.Apply(panel,PanelLook.Soft);
        panel.Measure(new Size(464,716));
        panel.Arrange(new Rect(0,0,464,716));
        panel.UpdateLayout();
        var draw=new RenderTargetBitmap(464,716,96,96,PixelFormats.Pbgra32);
        draw.Render(panel);
        CheckPanelLens();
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
        Assert(choice.Items.Count==3 && choice.Focusable && choice.SelectedIndex==0 &&
            panel.FindName("LiquidScene")==null && panel.FindName("GlassMode")==null &&
            page.Resources.MergedDictionaries.Contains(theme) && Engine.Modes.Length==8 &&
            Engine.Modes[Engine.Liquid]=="Liquid","three panel themes remain independent of all eight taskbar modes");
        double width=mode.ActualWidth,height=mode.ActualHeight;
        int[] baseline=ScenePixels(draw);
        foreach(bool soft in new[]{false,true,true,false})
        {
            PanelTheme.Apply(panel,soft?PanelLook.Soft:PanelLook.Simple);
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
                PanelTheme.Adjust(panel,soft?PanelLook.Soft:PanelLook.Simple,true,percent);
                double expected=soft?1:1-.0088*percent;
                Assert(Math.Abs(tint.Opacity-expected)<.001 && title.Opacity==1 && mode.Opacity==1 &&
                    ((TextBlock)panel.FindName("PanelValue")).Text==percent+"%",
                    "panel tint does not fade content "+soft+" "+percent);
            }
            PanelTheme.Adjust(panel,soft?PanelLook.Soft:PanelLook.Simple,false,100);
            Assert(tint.Opacity==1,"unavailable backdrop keeps opaque panel "+soft);
        }
        // 2026/12/30 15:00:00  Xy9peng  玻璃不再显示静态场景，透明度调节、重入和离开都不重挂内容。
        PanelTheme.Apply(panel,PanelLook.Liquid,true);
        panel.UpdateLayout();
        var veil=(Border)panel.FindName("Veil");
        var face=(PanelTheme.Relief)relief;
        var scope=(StackPanel)panel.FindName("HomeSettings");
        var colors=(ResourceDictionary)panel.Resources["LiquidPalette"];
        Assert(veil.Visibility==Visibility.Collapsed && !(veil.Background is ImageBrush) && face.Glass && scope.Resources.MergedDictionaries.Contains(colors) &&
            !page.Resources.MergedDictionaries.Contains(theme) && detail.Text=="test draft" &&
            mode.ActualWidth==width && mode.ActualHeight==height,"glass uses scoped dark ink and retains card geometry and draft");
        var frame=new RenderTargetBitmap(464,716,96,96,PixelFormats.Pbgra32);
        frame.Render(panel);
        var pixels=ScenePixels(frame);
        int different=0;
        for(int i=0;i<pixels.Length;i++){if(pixels[i]!=baseline[i]){different++;}}
        Assert(different>120000 && PanelLens.Normal(30,0)==15 && PanelLens.Normal(45,0)==22.75 && PanelLens.Normal(60,0)==30 &&
            PanelLens.Normal(30,30)==0 && PanelLens.Bend(30,30)==0 && Math.Abs(PanelLens.Bend(30,0)-4.95)<.001,
            "liquid panel renders a transparent surface and matches glass-v1 popup refraction endpoints");
        PanelTheme.Apply(panel,PanelLook.Liquid,true);
        PanelTheme.Adjust(panel,PanelLook.Liquid,true,100);
        Assert(face.Glass && veil.Visibility==Visibility.Collapsed && Math.Abs(tint.Opacity-80.0/255)<.001 && title.Opacity==1 &&
            mode.Opacity==1 && scope.Resources.MergedDictionaries.Count==1,"glass keeps the clear center and does not fade controls");
        PanelTheme.Adjust(panel,PanelLook.Liquid,false,100);
        Assert(tint.Opacity==1 && veil.Opacity==1,"glass stays opaque without desktop transparency");
        PanelTheme.Apply(panel,PanelLook.Soft);
        Assert(!face.Glass && !(veil.Background is ImageBrush) && !scope.Resources.MergedDictionaries.Contains(colors) &&
            detail.Text=="test draft","glass to soft removes material and palette");
        PanelTheme.Apply(panel,PanelLook.Simple);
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
        PanelTheme.Adjust(panel,PanelLook.Simple,true,100);
        Assert(Math.Abs(tint.Opacity-.12)<.001 && ((SolidColorBrush)tint.Background).Color.R==240,
            "plain panel restores its original light tint and opacity");
        PanelTheme.Adjust(panel,PanelLook.Simple,false,0);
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
            bool clear=true;
            int curved=0;
            for(int x=270;x<570;x++)
            {
                for(int y=150;y<178;y++)
                    clear&=lens[y*840+x]==GlassPreview.Pixel(x,y,840,284,night);
                for(int y=115;y<125;y++)
                    if(lens[y*840+x]!=GlassPreview.Pixel(x,y,840,284,night))curved++;
            }
            Assert(clear && curved>1000,"clear center and refracted background inside bevel, night="+night);
        }
        int[] impulse=new int[33*33];
        impulse[544]=0xffffff;
        int[] blurred=GlassPreview.Blur(impulse,33,33,2);
        Assert(blurred[544]>blurred[546] && blurred[546]==blurred[542] && blurred[546]==blurred[478] &&
            blurred[546]>blurred[552],"separable gaussian impulse symmetry");
    }
}
