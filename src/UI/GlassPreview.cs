// 2026/12/29 15:33:10  Xy9peng  大幅预览只供可见主页使用。离开光学模式后解除缓存并丢弃过期结果。
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ClearBar
{
    // 只生成面板上的示例图。任务栏材质从不以示例图、壁纸或图标为输入。
    internal static class GlassPreview
    {
        static readonly BitmapSource[] tiles=new BitmapSource[2];
        static int RGB(int r,int g,int b)
        {
            return unchecked((int)0xff000000)|(Math.Min(255,r)<<16)|(Math.Min(255,g)<<8)|Math.Min(255,b);
        }
        static int Blend(int a,int b,double t)
        {
            return RGB((int)(((a>>16)&255)*(1-t)+((b>>16)&255)*t),
                (int)(((a>>8)&255)*(1-t)+((b>>8)&255)*t),(int)((a&255)*(1-t)+(b&255)*t));
        }
        internal static int Pixel(double x,double y,int w,int h,bool night)
        {
            double p=x/w,q=y/h;
            if(night)
            {
                double d=q-.58+.34*Math.Sin((p-.6)*3.1);
                double glow=Math.Exp(-Math.Abs(d)*10),line=Math.Exp(-Math.Abs(d-.23)*135);
                int blue=Blend(0x061027,0x1652AC,Math.Min(1,q));
                return Blend(Blend(blue,0x49C9FF,glow),0x9FECFF,line);
            }
            double v=(p+.29*q)*5.5,phase=v-Math.Floor(v);
            double hue=Math.Min(1,v/7);
            int c=hue<.5?Blend(0x6635BA,0xCF176F,hue*2):Blend(0xCF176F,0xFFBC41,2*hue-1);
            // 条纹自身做一个像素宽的覆盖率平滑。
            double white=Math.Abs(phase-.0425),black=Math.Abs(phase-.503);
            if(white<.0425+3.0/w)c=Blend(c,0xFFF7EE,Math.Min(1,(.0425-white)*w/6+.5));
            else if(black<.023+3.0/w)c=Blend(c,0x21112D,Math.Min(1,(.023-black)*w/6+.5));
            return Blend(c,0x041C46,Math.Max(0,Math.Min(1,Math.Max(.36-q,q-.80)*4.8)));
        }

        // 可分离高斯。离屏按物理像素计算，边缘复制，避免透明黑边。
        internal static int[] Blur(int[] src,int w,int h,double sigma)
        {
            int r=(int)Math.Ceiling(3*sigma);
            var kernel=new double[r+1];
            double sum=0;
            for(int i=0;i<=r;i++)
            {
                kernel[i]=Math.Exp(-i*i/(2*sigma*sigma));
                sum+=kernel[i]*(i==0?1:2);
            }
            for(int i=0;i<=r;i++)kernel[i]/=sum;
            for(int pass=0;pass<2;pass++)
            {
                var result=new int[w*h];
                for(int y=0;y<h;y++)for(int x=0;x<w;x++)
                {
                    double red=0,green=0,blue=0;
                    for(int j=-r;j<=r;j++)
                    {
                        int index=pass==0?y*w+Math.Min(w-1,Math.Max(0,x+j)):Math.Min(h-1,Math.Max(0,y+j))*w+x;
                        int c=src[index];
                        double k=kernel[Math.Abs(j)];
                        red+=((c>>16)&255)*k;green+=((c>>8)&255)*k;blue+=(c&255)*k;
                    }
                    result[y*w+x]=RGB((int)(red+.5),(int)(green+.5),(int)(blue+.5));
                }
                src=result;
            }
            return src;
        }
        // 只在绘制静态样张时使用。大半径高斯先对 4×4 方块取均值，再做两遍卷积。
        static int[] Diffuse(int[] src,int w,int h,int depth)
        {
            int sw=w/4,sh=h/4;
            var small=new int[sw*sh];
            for(int j=0;j<sh;j++)for(int i=0;i<sw;i++)
            {
                int r=0,g=0,b=0;
                for(int dy=0;dy<4;dy++)for(int dx=0;dx<4;dx++)
                {
                    int p=src[(4*j+dy)*w+4*i+dx];
                    r+=(p>>16)&255;g+=(p>>8)&255;b+=p&255;
                }
                small[j*sw+i]=RGB(r/16,g/16,b/16);
            }
            return Blur(small,sw,sh,GlassEffect.Sigma(ReferenceHeight)*depth/(4*ReferenceHeight));
        }

        static int Sample(int[] src,int w,int h,double x,double y)
        {
            x=Math.Max(0,Math.Min(w-1.001,x));
            y=Math.Max(0,Math.Min(h-1.001,y));
            int p=(int)y*w+(int)x;
            return Blend(Blend(src[p],src[p+1],x-(int)x),
                Blend(src[p+w],src[p+w+1],x-(int)x),y-(int)y);
        }

        internal static int Glaze(int color,Refraction.Stop[] stops,double t)
        {
            t=Math.Max(0,Math.Min(1,t));
            int index=0;
            while(index<stops.Length-2 && t>stops[index+1].Position)index++;
            double from=stops[index].Position;
            double fraction=(t-from)/(stops[index+1].Position-from);
            uint a=stops[index].Color,b=stops[index+1].Color;
            double alpha=((a>>24)*(1-fraction)+(b>>24)*fraction)/255;
            if(alpha==0)return color;
            return Blend(color,Blend((int)a,(int)b,fraction),alpha);
        }

        // 以 48 像素高的任务栏作示例。投影行、侧边、色标共用桌面实现，只对缩放后的坐标做插值。
        const int ReferenceHeight=48;
        static readonly int[] rows=Refraction.RowOffsets(ReferenceHeight);
        static readonly Refraction.Band[] sides=new System.Collections.Generic.List<Refraction.Band>(
            Refraction.Sides(ReferenceHeight)).ToArray();
        static double SmoothShift(int row)
        {
            // 放大显示时对取样位置做三点插值，避免把单个物理像素放大成台阶。
            if(row==0 || row==ReferenceHeight-1)return rows[row];
            return (rows[row-1]+2*rows[row]+rows[row+1])*.25;
        }
        static int Lens(int[] src,int w,int h,int x,int y,int left,int right,int top,int depth,double d,
            Dictionary<int,Refraction.Stop[]> lights)
        {
            double scale=depth/(double)ReferenceHeight;
            double px=(x+.5-left)/(right-left),py=(y+.5-top)/depth;
            double row=Math.Max(0,Math.Min(ReferenceHeight-1.001,py*ReferenceHeight-.5));
            int iy=(int)row;
            double dy=SmoothShift(iy)*(1+iy-row)+SmoothShift(iy+1)*(row-iy),dx=0;
            double fromSide=Math.Min(x+.5-left,right-x-.5)/scale;
            // 示例图高于物理任务栏，在采样列的中心之间插值，避免放大离散的台阶。
            var edge=sides[0];
            double column=Math.Max(0,fromSide/edge.Width-.5);
            if(column<sides.Length)
            {
                int i=(int)column;
                double next=i+1<sides.Length?sides[i+1].DX:0;
                double shift=sides[i].DX*(1+i-column)+next*(column-i);
                double weight=Math.Min(row-edge.Y+1,edge.Y+edge.Height-row);
                dx=(px<.5?shift:-shift)*Math.Max(0,Math.Min(1,weight));
            }
            int value=dx==0 && dy==0?src[y*w+x]:Sample(src,w,h,x+dx*scale,y+dy*scale);
            double dist=d/scale;
            if(dist<Refraction.ShadowWidth)value=Glaze(value,Refraction.Shadow,py);
            if(dist<Refraction.LightWidth)
            {
                int width=right-left;
                Refraction.Stop[] stops;
                if(!lights.TryGetValue(width,out stops))
                    lights[width]=stops=Refraction.Reflections(width,depth);
                double k=Refraction.LightSlope;
                value=Glaze(value,stops,(x+.5-left+k*(y+.5-top))/(width+k*depth));
            }
            return value;
        }

        internal static BitmapSource Create(bool liquid,bool night,bool split,bool moved,bool tile)
        {
            bool floating=!tile && !split && !moved;
            int w=tile?144:840,h=tile?40:284,depth=tile?h:floating?116:78;
            int top=floating?106:h-depth;
            var pixels=new int[w*h];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)pixels[y*w+x]=Pixel(x,y,w,h,night);
            var input=liquid?(int[])pixels.Clone():Diffuse(pixels,w,h,depth);
            var lights=liquid?new Dictionary<int,Refraction.Stop[]>():null;
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            {
                if(!floating && y<top)continue;
                int l=floating?216:0,r=floating?w-216:w;
                if(split)
                {
                    if(x<(moved?112:268))r=moved?112:268;
                    else if(x>=646)l=646;
                    else if(moved && x>=338 && x<504){l=338;r=504;}
                    else continue;
                }
                double radius=Refraction.Radius(ReferenceHeight,split)*depth/(double)ReferenceHeight;
                double u=x+.5-(l+r)*.5,v=y+.5-top-depth*.5;
                double a=Math.Abs(u)-(r-l)*.5+radius,b=Math.Abs(v)-depth*.5+radius;
                double dx=Math.Max(0,a),dy=Math.Max(0,b);
                double length=Math.Sqrt(dx*dx+dy*dy);
                double distance=radius-length-Math.Min(0,Math.Max(a,b));
                int dest=y*w+x;
                if(distance<0)
                {
                    if(tile)pixels[dest]=0;
                    else if(floating && distance>-33)
                        pixels[dest]=Blend(pixels[dest],0x04091D,(.28+.14*Math.Tanh(v/26))*Math.Exp(distance/11));
                    continue;
                }
                if(!liquid)
                {
                    pixels[dest]=Sample(input,w/4,h/4,(x-1.5)/4,(y-1.5)/4);
                    continue;
                }
                pixels[dest]=Lens(input,w,h,x,y,l,r,top,depth,distance,lights);
            }
            var result=BitmapSource.Create(w,h,192,192,PixelFormats.Bgra32,null,pixels,w*4);
            result.Freeze();
            return result;
        }
        internal static void Bind(Grid panel)
        {
            for(int i=0;i<2;i++)
            {
                var image=(Image)((RadioButton)panel.FindName("Style"+(Engine.Liquid+i))).Tag;
                image.Source=tiles[i]??(tiles[i]=Create(i==0,false,false,false,true));
            }
            var button=(Button)panel.FindName("SwitchScene");
            var layer=(Image)panel.FindName("OpticalPreview");
            var cache=new PreviewFrames(layer);
            layer.Tag=cache;
            // 2026/12/29 10:38:06  Xy9peng  静默登录只保存预览选择，不提前生成大图。
            var home=(FrameworkElement)panel.FindName("HomePage");
            if(Window.GetWindow(panel)!=null && !home.IsVisible){cache.Trim();}
            home.IsVisibleChanged+=delegate
            {
                if(!home.IsVisible)
                {
                    cache.Trim();
                    return;
                }
                // 此处仅接回已有样张或安排后台绘制，切页动画不用等待整图生成。
                if(!SystemParameters.HighContrast)
                {
                    cache.Warm();
                }
            };
            button.Click+=delegate
            {
                button.Tag=!(button.Tag is bool && (bool)button.Tag);
                Show(panel,Engine.Material(Engine.Editing.Normal),Engine.Editing.Normal==Engine.Split);
            };
        }
        // 每个可见主页最多保留四张冻结的样图。快速切换只保留最后一次请求，
        // 非光学模式不再持有这些位图，迟到的结果也不补回缓存。
        internal sealed class PreviewFrames
        {
            readonly Image layer;
            readonly Dictionary<int,BitmapSource> frames=new Dictionary<int,BitmapSource>();
            readonly List<int> recent=new List<int>();
            const int Split=8,Moved=16,Night=32;
            int wanted=-1,previousKey=-1;
            bool busy,trimmed;
            WeakReference<BitmapSource> previous;

            internal PreviewFrames(Image layer){this.layer=layer;}

            // 2026/12/29 11:24:14  Xy9peng  只在面板可见时生成所选样张，快速重开可复用尚未回收的同一张图。
            /// <summary>重新显示当前预览。不保留已失效的样张，缓存未命中时才异步绘制。无参数及返回值。</summary>
            internal void Warm()
            {
                trimmed=false;
                if(busy || wanted<0 || frames.ContainsKey(wanted)){return;}
                BitmapSource bitmap;
                if(previousKey==wanted && previous!=null && previous.TryGetTarget(out bitmap))
                {
                    frames.Add(wanted,bitmap);
                    recent.Add(wanted);
                    layer.Source=bitmap;
                    return;
                }
                Generate(wanted);
            }

            /// <summary>收起面板时清空可见图和强引用。系统可随时回收最后一张预览，无参数及返回值。</summary>
            internal void Trim()
            {
                trimmed=true;
                BitmapSource bitmap;
                if(frames.TryGetValue(wanted,out bitmap))
                {
                    previousKey=wanted;
                    previous=new WeakReference<BitmapSource>(bitmap);
                }
                layer.Source=null;
                recent.Clear();
                frames.Clear();
            }

            internal void Select(int mode,bool split,bool moved,bool night)
            {
                if(mode<0)
                {
                    wanted=-1;
                    layer.Source=null;
                    frames.Clear();
                    recent.Clear();
                    return;
                }
                wanted=mode|(split?Split:0)|(moved?Moved:0)|(night?Night:0);
                BitmapSource found;
                if(frames.TryGetValue(wanted,out found))
                {
                    recent.Remove(wanted);
                    recent.Add(wanted);
                    layer.Source=found;
                    return;
                }
                layer.Source=null;
                if(!trimmed && !busy){Generate(wanted);}
            }

            void Generate(int key)
            {
                busy=true;
                var dispatcher=layer.Dispatcher;
                Task.Run(delegate
                {
                    BitmapSource frame=null;
                    try{frame=Create((key&7)==Engine.Liquid,(key&Night)!=0,(key&Split)!=0,(key&Moved)!=0,false);}
                    catch(Exception error){TaskbarGuard.Log("optical preview",error);}
                    if(dispatcher.HasShutdownStarted)return;
                    dispatcher.BeginInvoke(new Action(delegate
                    {
                        busy=false;
                        if(trimmed || wanted<0){return;}
                        if(frame!=null)
                        {
                            if(recent.Count==4){frames.Remove(recent[0]);recent.RemoveAt(0);}
                            frames.Add(key,frame);
                            recent.Add(key);
                            if(key==wanted)layer.Source=frame;
                        }
                        if(wanted!=key && !frames.ContainsKey(wanted))Generate(wanted);
                    }));
                });
            }
        }

        internal static void Show(Grid panel,int mode,bool split)
        {
            var layer=(Image)panel.FindName("OpticalPreview");
            var button=(Button)panel.FindName("SwitchScene");
            bool enabled=Engine.Optical(mode) && !SystemParameters.HighContrast;
            button.Visibility=layer.Visibility=enabled?Visibility.Visible:Visibility.Collapsed;
            bool moved=((Canvas)panel.FindName("Island")).Children[0].Visibility==Visibility.Visible;
            // 只放大单块材质示例。分段、开始键左移均保留整条布局，图标始终在独立的前景层。
            double row=enabled && !split && !moved?73:114;
            Canvas.SetTop((Canvas)panel.FindName("PreviewApps"),row);
            Canvas.SetTop((Canvas)panel.FindName("PreviewTray"),row);
            var cache=layer.Tag as PreviewFrames;
            if(cache==null)layer.Tag=cache=new PreviewFrames(layer);
            bool night=button.Tag is bool && (bool)button.Tag;
            cache.Select(enabled?mode:-1,split,moved,night);
        }
    }
}
