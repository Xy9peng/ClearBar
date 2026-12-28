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
        Assert(GlassEffect.Sigma(48)>18 && GlassEffect.Sigma(72)>GlassEffect.Sigma(48) &&
            GlassEffect.Sigma(180)==30,"gaussian uses a separate bounded scale");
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
                bounded&=band.Width>0 && band.Height>0 && band.Y+band.DY>=0 && band.Y+band.DY+band.Height<=h;
                if(band.DX==0)continue;
                bounded&=rows[band.Y]==0 && rows[band.Y+band.Height-1]==0 &&
                    !split.ContainsGap(band.X+band.DX) && !split.ContainsGap(band.X+band.DX+band.Width-1);
            }
        }
        Assert(bounded,"projection stays in bounds and separates side from row samples across all heights");
        CheckSharedEdges();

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

    static void CheckSharedEdges()
    {
        const int w=2560,h=48;
        Assert(Refraction.Overlaps(-w,-h,w,h,-400,-32,300,24) &&
            !Refraction.Overlaps(-w,-h,w,h,0,-32,300,24) &&
            !Refraction.Overlaps(-w,-h,w,h,-400,-300,-2,-48) &&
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
                            clear&=++counts[y*w+x]==1 && (clip==null || (!clip.ContainsGap(x) && !clip.ContainsGap(sx)));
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
            Assert(clear,"shared projection covers every edge once and leaves center and gaps clear "+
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

    static void CheckPanelGlass(Grid panel)
    {
        Assert(PanelGlass.TransitionRate(0)==60 && PanelGlass.TransitionRate(60)==60 &&
            PanelGlass.TransitionRate(144)==144 && PanelGlass.TransitionRate(200)==200 &&
            PanelGlass.TransitionRate(240)==240,"navigation follows the active monitor above 120 Hz");
        var scene=(Grid)panel.FindName("LiquidScene");
        var title=(TextBlock)panel.FindName("Brand");
        var home=(Grid)panel.FindName("HomePage");
        var before=System.Windows.Documents.TextElement.GetForeground(home);
        var status=(TextBlock)panel.FindName("Detail");
        status.Text="1 / 1 "+Locale.Text("NativeActive");
        title.Text="澄栏";
        scene.Visibility=Visibility.Visible;
        PanelGlass.Palette(panel,true);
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
        var ink=(SolidColorBrush)System.Windows.Documents.TextElement.GetForeground(home);
        Assert(ink.Color.R>220 && ink.Color.B>220,"glass ink is light on the dark panel");
        var modeCard=(Border)panel.FindName("ModeCard");
        Point settled=PanelGlass.RestingOffset(modeCard,scene);
        var slide=new TranslateTransform();
        home.RenderTransform=slide;
        slide.BeginAnimation(TranslateTransform.XProperty,
            new System.Windows.Media.Animation.DoubleAnimation(16,16,TimeSpan.FromSeconds(1)));
        Assert(PanelGlass.RestingOffset(modeCard,scene)==settled,"lens sampling ignores in-flight page translation");
        home.ClearValue(UIElement.RenderTransformProperty);
        var tex=PanelGlass.Texture(scene,464,716);
        var bounds=new Int32Rect(22,356,420,180);
        var lens=(ImageBrush)PanelGlass.Refract(tex,464,716,bounds,20,true);
        var pixels=ScenePixels((BitmapSource)lens.ImageSource);
        Assert(lens.IsFrozen && pixels[210]!=pixels[90*420+210] &&
            ((pixels[90*420+210]>>16)&255)<95 && pixels[210]!=pixels[419],
            "rounded glass refracts the blue backdrop and keeps a dark reading area");
        bounds.Y+=80;
        var next=(ImageBrush)PanelGlass.Refract(tex,464,716,bounds,20,true);
        Assert(ScenePixels((BitmapSource)next.ImageSource)[90*420+210]!=pixels[90*420+210],
            "scrolling a panel samples the new backdrop position");
        var tile=new Border{Name="ModeCard",Background=lens};
        foreach(int percent in new[]{0,50,100})
        {
            PanelGlass.Transparency(panel,true,percent,new[]{tile});
            var white=new DrawingVisual();
            using(var dc=white.RenderOpen())dc.DrawRectangle(Brushes.White,null,new Rect(0,0,464,716));
            draw.Render(white);
            draw.Render(panel);
            var buffer=ScenePixels(draw);
            var background=(ImageBrush)tile.Background;
            Assert(((buffer[4*464+5]>>16)&255)<18 && ((buffer[706*464+399]>>16)&255)<18 &&
                background.ImageSource==lens.ImageSource && Math.Abs(background.Opacity-(1-.0024*percent))<.001 &&
                title.Opacity==1 && tile.Opacity==1,"white desktop does not wash out the glass at "+percent+"%");
        }
        PanelGlass.Palette(panel,false);
        scene.Visibility=Visibility.Collapsed;
        PanelGlass.Transparency(panel,true,100,null);
        var tint=(Border)panel.FindName("Tint");
        Assert(Math.Abs(tint.Opacity-.12)<.001 && ((SolidColorBrush)tint.Background).Color.R==240,
            "plain panel restores its original light tint and opacity");
        PanelGlass.Transparency(panel,false,0,null);
        title.Text="";
        panel.UpdateLayout();
        Assert(System.Windows.Documents.TextElement.GetForeground(home)==before,"switching off glass restores the light palette");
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
        CheckPanelGlass(panel);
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
