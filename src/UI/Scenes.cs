// 2026/12/29 17:23:43  Xy9peng  星光和灯串改用画刷透明度，保留场景图元，只更新亮度和落雪位移。
// 2026/12/24 11:52:13  Xy9peng  绘制 60 帧冬夜雪景，缓存静态图形，保留原有彩蛋动画。
// 2026/12/24 10:14:10  Xy9peng  窗口内按键序列、星空与圣诞夜矢量场景。
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace ClearBar
{
    internal sealed class Sequence
    {
        static readonly Key[] Sky={Key.Up,Key.Up,Key.Down,Key.Down,Key.Left,Key.Right,Key.Left,Key.Right,Key.B,Key.A,Key.B,Key.A,Key.Return};
        static readonly Key[] Snow={Key.H,Key.J,Key.J,Key.S,Key.D,Key.K,Key.L};
        Key[] active;
        int next;
        long last;

        /// <summary>忘记当前序列和时间，不保留输入记录。无参数和返回值。</summary>
        internal void Reset()
        {
            active=null;
            next=0;
            last=0;
        }

        /// <summary>检查本次 key 和单调毫秒 now。返回 0 表示普通输入，-1 表示方向序列反馈，1 或 2 表示完成对应主题。</summary>
        internal int Push(Key key,long now)
        {
            if(active!=null && (now-last>10000 || now<last || key!=active[next])){Reset();}
            if(active==null)
            {
                if(key==Key.Up){active=Sky;}
                else if(key==Key.H){active=Snow;}
                else{return 0;}
            }
            last=now;
            next++;
            if(next<active.Length){return active==Sky?-1:0;}
            int theme=active==Sky?1:2;
            Reset();
            return theme;
        }
    }

    internal sealed class NightArt : FrameworkElement
    {
        internal const double Length=9.5;
        internal double Time;
        readonly bool holiday,desktop,preview;
        readonly System.Diagnostics.Stopwatch clock=new System.Diagnostics.Stopwatch();
        static readonly Dictionary<string,Geometry> paths=new Dictionary<string,Geometry>();
        static readonly Dictionary<uint,SolidColorBrush> colors=new Dictionary<uint,SolidColorBrush>();

        /// <summary>初始化 theme 场景。overlay 为桌面短片，small 为预览区。只在可见面板计时，无系统输入。</summary>
        internal NightArt(int theme,bool overlay,bool small)
        {
            holiday=theme==2;
            desktop=overlay;
            preview=small;
            IsHitTestVisible=false;
            ClipToBounds=true;
            bool winter=holiday && !desktop && !preview;
            lights=new Starlight[winter?snowfall.Length:16];
            for(int i=0;i<lights.Length;i++)
            {
                lights[i]=new Starlight(winter);
            }
        }

        internal bool Running
        {
            set
            {
                if(desktop || value==clock.IsRunning){return;}
                if(value)
                {
                    clock.Start();
                    lastFrame=-1;
                    CompositionTarget.Rendering+=Frame;
                }
                else
                {
                    CompositionTarget.Rendering-=Frame;
                    clock.Stop();
                }
            }
        }

        /// <summary>按 rgb 复用冻结的场景色刷，只缓存固定调色板。</summary>
        static SolidColorBrush Ink(uint rgb)
        {
            SolidColorBrush brush;
            if(!colors.TryGetValue(rgb,out brush))
            {
                brush=new SolidColorBrush(Color.FromRgb((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb));
                brush.Freeze();
                colors.Add(rgb,brush);
            }
            return brush;
        }

        /// <summary>将固定路径 path 以 color 绘入 dc，stroke 非零时描边。复用冻结几何，无返回值。</summary>
        static void Shape(DrawingContext dc,uint color,string path,double stroke=0)
        {
            Geometry g;
            if(!paths.TryGetValue(path,out g))
            {
                g=Geometry.Parse(path);
                g.Freeze();
                paths.Add(path,g);
            }
            if(stroke==0){dc.DrawGeometry(Ink(color),null,g);}
            else{dc.DrawGeometry(null,new Pen(Ink(color),stroke){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round},g);}
        }

        /// <summary>绘制 x、y 为中心、半径 r 的圆到 dc。color 为调色板值，无返回值。</summary>
        static void Dot(DrawingContext dc,uint color,double x,double y,double r)
        {
            dc.DrawEllipse(Ink(color),null,new Point(x,y),r,r);
        }

        /// <summary>在 dc 内绘制带雪帽、灯串和星顶的松树，t 为时间秒数，原点在树根，无返回值。</summary>
        static void Tree(DrawingContext dc,double t,SolidColorBrush[] lamps=null)
        {
            dc.DrawRoundedRectangle(Ink(0x713F3D),null,new Rect(-12,-43,24,44),4,4);
            for(int i=0;i<4;i++)
            {
                dc.PushTransform(new TranslateTransform(0,-22-38*i));
                dc.PushTransform(new ScaleTransform(1-i*.17,1-i*.09));
                Shape(dc,0x07515A,"M0,-103 Q-28,-54 -83,-5 Q-50,5 0,-1 Q41,9 83,-5 Q25,-55 0,-103Z");
                Shape(dc,0x158074,"M0,-103 Q-18,-57 -66,-17 Q-24,-30 0,-17 Q-10,-50 0,-103Z");
                Shape(dc,0xE0FAFF,"M-83,-5 Q-38,4 0,-8 Q49,3 83,-5 Q49,16 0,1 Q-46,14 -83,-5Z");
                Shape(dc,0xFFCA66,"M-52,-33 Q0,-9 52,-33",1.8);
                for(int j=0;j<7;j++)
                {
                    // 每盏灯只有一个圆，直接调节画刷，避免为一个小点分配整个面板的中间图层。
                    var bulb=Ink((i+j)%3==0?0xFF5664u:0xFFDA68u).Clone();
                    if(lamps!=null){lamps[i*7+j]=bulb;}
                    bulb.Opacity=.77+.23*Math.Sin(t*3+i+j);
                    dc.DrawEllipse(bulb,null,new Point(-48+j*16,-20-(j-3)*(j-3)),4.7,4.7);
                }
                dc.Pop();dc.Pop();
            }
            Shape(dc,0xFFE079,"M0,-236 L6,-222 21,-222 9,-212 13,-198 0,-206 -13,-198 -9,-212 -21,-222 -6,-222Z");
        }

        /// <summary>在 dc 局部坐标系绘制驯鹿。phase 控制腾跃、前后腿错相和缰绳，无返回值。</summary>
        static void Deer(DrawingContext dc,double phase)
        {
            dc.PushTransform(new TranslateTransform(0,4*Math.Sin(phase)));
            for(int j=0;j<4;j++)
            {
                int side=j%2==0?-1:1;
                dc.PushTransform(new TranslateTransform(side*20,3));
                dc.PushTransform(new RotateTransform(side*-26+21*Math.Sin(phase+(j/2)*Math.PI)));
                Shape(dc,j<2?0x663C34u:0xB4663Fu,"M0,0 L-3,13 6,28",6);
                Shape(dc,0x322939,"M6,28 L11,28",6);
                dc.Pop();dc.Pop();
            }
            Shape(dc,0xFFF3D5,"M-26,-8 Q-45,-21 -39,-9 Q-33,-1 -22,-2Z");
            dc.DrawEllipse(Ink(0xBF7544),null,new Point(0,0),31,15);
            Shape(dc,0xC7814B,"M11,5 L23,-36 38,-30 29,4Z");
            Shape(dc,0xFFE6C0,"M17,9 Q31,2 33,-27 L37,-25 Q33,9 17,9Z");
            Shape(dc,0xF4C27A,"M29,-37 Q17,-45 16,-64 M19,-49 L9,-52 7,-59 M17,-54 L23,-60 M31,-39 Q43,-52 38,-67 M40,-55 L48,-60 M39,-58 L33,-64",3.5);
            Shape(dc,0xAD5F3B,"M24,-30 L13,-41 Q29,-44 31,-32Z");
            dc.DrawEllipse(Ink(0xCB8651),null,new Point(33,-31),14,12);
            dc.DrawEllipse(Ink(0xFFE6BD),null,new Point(44,-27),12,6);
            Dot(dc,0x291F33,36,-35,2.5);
            Dot(dc,0xFF454F,55,-30,4);
            Shape(dc,0xBC182C,"M21,-22 L34,-16",6);
            Dot(dc,0xFFDA74,28,-14,4);
            dc.Pop();
        }

        /// <summary>在 dc 绘制雪橇和正面挥手的圣诞老人，t 为经过秒数，无返回值。</summary>
        static void Sleigh(DrawingContext dc,double t)
        {
            Shape(dc,0xFFE9A6,"M93,-9 Q150,21 192,-21 Q243,7 283,-21",2);
            for(int j=0;j<2;j++)
            {
                dc.PushTransform(new TranslateTransform(164+j*92,-7-j*5));
                Deer(dc,6*t+2*j);
                dc.Pop();
            }
            dc.DrawEllipse(Ink(0x86364B),null,new Point(-29,-24),33,40);
            Shape(dc,0xFFC458,"M-51,-53 L-60,-75 -37,-68 -25,-84 -23,-53Z");
            Shape(dc,0xE33443,"M-20,6 Q-27,-51 12,-54 Q46,-57 50,1Z");
            Shape(dc,0xFFF9ED,"M13,-43 L17,-2",7);
            Shape(dc,0x812D45,"M-14,-16 L45,-20",8);
            dc.PushTransform(new RotateTransform(28*Math.Sin(8*t),33,-37));
            Shape(dc,0xCD2036,"M29,-35 Q52,-26 62,-59",15);
            Shape(dc,0xFFF9ED,"M53,-59 L68,-53",8);
            Dot(dc,0x127868,65,-68,10);
            Dot(dc,0x127868,56,-66,5);
            dc.Pop();
            Dot(dc,0xFFFCF0,11,-64,26);
            Dot(dc,0xFFBF8D,12,-68,20);
            Shape(dc,0xDE2C42,"M-12,-80 Q-7,-119 -39,-101 Q6,-136 35,-80Z");
            Shape(dc,0xFFFDF1,"M-13,-82 Q11,-88 34,-81",9);
            Dot(dc,0xFFFFFF,-39,-101,8);
            Shape(dc,0xFFFAEA,"M-11,-68 Q9,-42 34,-68 Q37,-36 9,-30 Q-12,-35 -11,-68Z");
            Shape(dc,0x492835,"M1,-70 Q4,-74 8,-70 M17,-70 Q21,-74 24,-70",2);
            Dot(dc,0xD04A47,13,-56,4);
            Dot(dc,0xF27C5B,13,-63,5);
            Shape(dc,0xFACC66,"M-48,26 L-38,39 M67,21 L58,39 M-75,39 H74 Q107,40 110,20 Q110,14 103,16",5);
            Shape(dc,0xB71837,"M-78,-25 Q-33,3 63,-4 Q83,-8 93,-20 L85,4 Q76,27 48,27 H-39 Q-77,27 -78,-25Z");
            Shape(dc,0xF9B44F,"M-78,-25 Q-36,1 63,-4 Q83,-8 93,-20",6);
            Shape(dc,0xFFE68A,"M12,1 L17,8 26,9 20,15 21,22 12,18 3,22 5,14 -2,9 8,8Z");
        }

        /// <summary>在 dc 上绘制雪人、围巾和圣诞帽，局部原点在脚下。无返回值。</summary>
        static void Snowman(DrawingContext dc)
        {
            Shape(dc,0x643C35,"M-16,-26 L-36,-41 M-31,-37 L-32,-45 M16,-26 L33,-42 M27,-36 L36,-37",3);
            Dot(dc,0xBEDBF6,0,-21,23);
            Dot(dc,0xF8FCFF,-3,-24,20);
            Shape(dc,0xB12443,"M-15,-44 Q0,-38 16,-43 L15,-35 Q-3,-30 -16,-37Z M9,-39 L17,-38 22,-17 14,-15Z");
            Shape(dc,0xFFCB66,"M15,-21 L20,-22",2);
            Dot(dc,0xD1E7FF,0,-55,18);
            Dot(dc,0xFEFEFF,-2,-57,16);
            Dot(dc,0x15213D,-10,-57,2.1);
            Dot(dc,0x15213D,3,-57,2.1);
            Dot(dc,0xFFADB0,10,-51,3);
            Shape(dc,0xF78532,"M-4,-55 L-22,-51 -4,-50Z");
            Shape(dc,0x334264,"M-7,-46 Q-2,-42 5,-48",1.6);
            Shape(dc,0xDF2346,"M-17,-68 Q-9,-102 12,-91 Q26,-88 30,-73 L17,-81 16,-65Z");
            Shape(dc,0xFF6171,"M-14,-69 Q-7,-94 9,-89 L-1,-67Z");
            Shape(dc,0xFFFFFF,"M-17,-67 Q-2,-73 17,-65",8);
            Dot(dc,0xFFFDF7,29,-74,6);
            Dot(dc,0x284365,-3,-25,2.6);
            Dot(dc,0x284365,-3,-13,2.6);
        }

        /// <summary>按 w、h 将静态冬夜、雪地、树和雪人缓存为冻结图层，返回图层供逐帧复用。</summary>
        static DrawingGroup WinterStill(double w,double h)
        {
            var scene=new DrawingGroup();
            using(var dc=scene.Open())
            {
                var dark=new LinearGradientBrush(Color.FromRgb(2,4,10),Color.FromRgb(11,25,53),90);
                dc.DrawRectangle(dark,null,new Rect(0,0,w,h));
                var glow=new RadialGradientBrush(Color.FromArgb(170,29,76,127),Colors.Transparent);
                dc.DrawEllipse(glow,null,new Point(231,189),286,144);
                Shape(dc,0x3B577E,"M0,188 Q53,171 124,200 T304,196 Q392,168 464,182 V256 H0Z");
                Shape(dc,0xADC9E4,"M0,203 Q50,186 140,205 T356,196 Q407,190 464,205 V248 H0Z");
                Shape(dc,0xF1F9FF,"M0,198 C70,182 159,218 234,209 S350,192 464,203 V229 H0Z");
                Shape(dc,0x162D4B,"M0,229 H464 V268 H0Z");
                dc.DrawEllipse(Ink(0xBAD2EA),null,new Point(195,217),72,5.5);
                dc.DrawEllipse(Ink(0xBAD2EA),null,new Point(308,218),29,4);
                dc.PushTransform(new TranslateTransform(192,218));
                dc.PushTransform(new ScaleTransform(.82,.74));
                Tree(dc,0);
                dc.Pop();dc.Pop();
                dc.PushTransform(new TranslateTransform(309,217));
                Snowman(dc);
                dc.Pop();
                var halo=new RadialGradientBrush(Color.FromArgb(140,255,193,56),Colors.Transparent);
                dc.DrawEllipse(halo,null,new Point(192,54),25,25);
                // 树下礼盒，所有图形手绘，不加载外部纹理。
                dc.DrawRoundedRectangle(Ink(0xE24050),null,new Rect(127,198,29,19),3,3);
                dc.DrawRectangle(Ink(0xFFDD79),null,new Rect(138,198,5,19));
                dc.DrawRectangle(Ink(0xFAC259),null,new Rect(125,198,33,4));
                dc.DrawRoundedRectangle(Ink(0x029F9A),null,new Rect(152,204,19,16),2,2);
                dc.DrawRectangle(Ink(0xB3FFF8),null,new Rect(159,204,4,16));
                dc.DrawRectangle(Ink(0xC4F5FF),null,new Rect(152,207,19,3));
            }
            scene.Freeze();
            return scene;
        }

        // 同一相位的星光共用三支本场景私有的画刷。全局调色板始终冻结，预览暂停不影响背景。
        sealed class Starlight
        {
            internal readonly SolidColorBrush Cool,Warm,Ray=Brushes.White.Clone();

            /// <summary>按 winter 选用雪景或星空的两种色温，仅分配可独立修改的画刷。</summary>
            internal Starlight(bool winter)
            {
                Cool=Ink(winter?0xE2F5FFu:0xDBF8FFu).Clone();
                Warm=Ink(winter?0xFFE5A6u:0xFFEABBu).Clone();
            }
        }
        readonly Starlight[] lights;
        readonly TranslateTransform[] snowfall=new TranslateTransform[6];
        long lastFrame=-1;

        /// <summary>使用合成帧时间去重。硬件加速时跟随当前屏幕，软件绘制时保留原有的负载上限。</summary>
        internal static bool NextFrame(ref long last,TimeSpan time,bool accelerated,int softwareRate)
        {
            long frame=accelerated?time.Ticks:(long)Math.Round(time.TotalSeconds*softwareRate);
            if(last==frame){return false;}
            last=frame;
            return true;
        }

        /// <summary>只处理当前可见场景的新合成帧，暂停后不补画离开期间的帧。</summary>
        void Frame(object sender,EventArgs args)
        {
            if(!NextFrame(ref lastFrame,((RenderingEventArgs)args).RenderingTime,Engine.HardwareAcceleration,
                holiday && !preview?60:24)){return;}
            Animate(clock.Elapsed.TotalSeconds);
        }

        /// <summary>按经过的秒数 seconds 更新本场景的星光和雪层，不请求重新布局或重建画面。</summary>
        internal void Animate(double seconds)
        {
            Time=seconds;
            if(desktop && flight!=null){MoveFlight(seconds);}
            bool winter=holiday && !desktop && !preview;
            for(int i=0;i<lights.Length;i++)
            {
                var star=lights[i];
                double alpha=winter?.60+.39*Math.Sin(seconds*(1.1+i*.18)+i*9):
                    .64+.35*Math.Sin(seconds*1.45+i*Math.PI/8);
                // 显示亮度没有跨过下一个色阶时，不让星光引发整组图元失效。
                alpha=Math.Round(alpha*255)/255;
                if(star.Cool.Opacity!=alpha){star.Cool.Opacity=star.Warm.Opacity=star.Ray.Opacity=alpha;}
                if(winter && snowfall[i]!=null)
                {
                    snowfall[i].X=12*Math.Sin(seconds*.85+i);
                    snowfall[i].Y=236*((seconds*(.063+.022*i))%1);
                }
            }
        }

        /// <summary>向 dc 绘制宽 w、高 h 的静态冬夜，分层保存星光和循环雪花。仅在初次显示、布局尺寸变化时构造。</summary>
        void Winter(DrawingContext dc,double w,double h)
        {
            dc.DrawDrawing(WinterStill(w,h));
            dc.PushClip(new RectangleGeometry(new Rect(0,0,w,229)));
            for(int layer=0;layer<lights.Length;layer++)
            {
                var star=lights[layer];
                for(int i=layer;i<66;i+=lights.Length)
                {
                    double x=w*((.15+i*.61803399)%1),y=184*((.21+i*i*.019328)%1);
                    if((x>145 && x<240 && y>68) || (x<193 && y<50) || (x>310 && y<50)){continue;}
                    double radius=i%8==0?1.5:.85;
                    dc.DrawEllipse(i%5==0?star.Warm:star.Cool,null,new Point(x,y),radius,radius);
                    if(i%8==0)
                    {
                        dc.DrawRectangle(star.Ray,null,new Rect(x-.4,y-3.5,.8,7));
                        dc.DrawRectangle(star.Ray,null,new Rect(x-3.5,y-.4,7,.8));
                    }
                }
                snowfall[layer]=new TranslateTransform();
                dc.PushTransform(snowfall[layer]);
                // 上下两个周期拼接，使图层回绕时没有断帧。
                for(int i=layer;i<62;i+=snowfall.Length)
                {
                    double x=(w+32)*((i*.6180339+.24)%1)-16;
                    for(int row=-1;row<=0;row++)
                    {
                        double y=236*((i*.73642)%1+row);
                        if(i%9==0)
                        {
                            dc.DrawRectangle(Brushes.White,null,new Rect(x-.45,y-3.2,.9,6.4));
                            dc.DrawRectangle(Brushes.White,null,new Rect(x-3.2,y-.45,6.4,.9));
                        }
                        Dot(dc,0xECF8FF,x,y,.65+i%5*.29);
                    }
                }
                dc.Pop();
            }
            dc.Pop();
        }

        /// <summary>将进度 p 平滑限制在零至一，返回无突变的缓入缓出系数。</summary>
        static double Ease(double p)
        {
            p=Math.Min(1,Math.Max(0,p));
            return p*p*(3-2*p);
        }

        /// <summary>在 dc 上按单调时间绘制夜空、月光、飞行和落雪。桌面短片总时长 9.5 秒，无输入或亮度操作。</summary>
        protected override void OnRender(DrawingContext dc)
        {
            double w=ActualWidth,h=ActualHeight,t=Time;
            if(w<=0 || h<=0){return;}
            if(holiday && !desktop && !preview)
            {
                Winter(dc,w,h);
                Animate(t);
                return;
            }
            if(desktop)
            {
                var scene=new DrawingGroup();
                using(var drawing=scene.Open()){DrawSky(drawing,w,h,t);}
                dc.DrawDrawing(scene);
                overlay=scene;
            }
            else{DrawSky(dc,w,h,t);}
            Animate(t);
        }

        /// <summary>绘制一次天空与短片各层，画面尺寸变化时由 WPF 重新构造。</summary>
        void DrawSky(DrawingContext dc,double w,double h,double t)
        {
            double u=Math.Min(w/1440,h/840);
            var night=new LinearGradientBrush(Color.FromRgb(10,21,60),holiday?Color.FromRgb(19,99,120):Color.FromRgb(64,58,132),90);
            night.Opacity=desktop?.36:1;
            dc.DrawRectangle(night,null,new Rect(0,0,w,h));
            var aura=new RadialGradientBrush(Color.FromArgb(112,69,200,221),Colors.Transparent);
            dc.DrawEllipse(aura,null,new Point(.3*w,.54*h),w*.65,h*.5);
            for(int i=0;i<(desktop?124:65);i++)
            {
                double x=w*((.13+i*.61803399)%1),y=h*((.71+i*i*.019328)%1);
                double size=(.65+.38*(i%4))*(desktop?Math.Max(1,u):.85);
                // 将原有相位就近分到 16 组，保留每颗星的位置、大小、色温和闪烁周期。
                var star=lights[(int)Math.Round(i*43*8/Math.PI)%lights.Length];
                dc.DrawEllipse(i%4==0?star.Warm:star.Cool,null,new Point(x,y),size,size);
                if(i%9==0)
                {
                    dc.DrawRectangle(star.Ray,null,new Rect(x-.45,y-size*3,.9,size*6));
                    dc.DrawRectangle(star.Ray,null,new Rect(x-size*3,y-.45,size*6,.9));
                }
            }
            double mx=.83*w,my=desktop?.18*h:.29*h,r=desktop?63*u:Math.Min(32,h*.21);
            var moon=new DrawingGroup();
            using(var layer=moon.Open())
            {
                layer.DrawEllipse(new RadialGradientBrush(Color.FromArgb(175,255,227,156),Colors.Transparent),null,new Point(mx,my),r*2.7,r*2.7);
                Dot(layer,0xFFF4CC,mx,my,r);
                Dot(layer,0xF6E6BB,mx-.34*r,my+.21*r,r*.17);
                Dot(layer,0xF6E6BB,mx+.2*r,my-.46*r,r*.1);
            }
            dc.DrawDrawing(moon);
            if(desktop){moonlight=moon;}
            if(preview)
            {
                dc.PushTransform(new ScaleTransform(w/420,h/103));
                Shape(dc,0x294770,"M0,80 L53,53 80,73 169,22 276,86 328,69 420,87 V103 H0Z");
                Shape(dc,0xCBE3F1,"M113,54 L169,22 218,51 180,39 165,48 158,39Z");
                Shape(dc,0x122942,"M0,78 Q120,118 222,85 T420,70 V103 H0Z");
                dc.Pop();
            }
            if(holiday)
            {
                dc.PushTransform(new TranslateTransform(w*.10,h*.988));
                dc.PushTransform(new ScaleTransform(desktop?u:.34,desktop?u:.34));
                if(desktop){bulbs=new SolidColorBrush[28];}
                Tree(dc,t,bulbs);
                dc.Pop();dc.Pop();
                if(desktop)
                {
                    flight=new DrawingGroup();
                    dc.DrawDrawing(flight);
                    snow=new DrawingGroup();
                    flakes=new TranslateTransform[155];
                    using(var layer=snow.Open())
                    {
                        for(int i=0;i<flakes.Length;i++)
                        {
                            flakes[i]=new TranslateTransform();
                            layer.PushTransform(flakes[i]);
                            Dot(layer,0xE9FCFF,w*((i*.6180339+.17)%1),0,(1+i%4*.55)*Math.Max(.8,u));
                            layer.Pop();
                        }
                    }
                    dc.DrawDrawing(snow);
                }
                else
                {
                    for(int i=0;i<38;i++)
                    {
                        double x=w*((i*.6180339+.17)%1)+14*Math.Sin(t+i);
                        double y=(h+8)*((i*.73642+t*(.056+.019*(i%6)))%1)-4;
                        Dot(dc,0xE9FCFF,x,y,(1+i%4*.55)*.62);
                    }
                }
            }
        }

        DrawingGroup overlay,moonlight,flight,snow;
        SolidColorBrush[] bulbs;
        TranslateTransform[] flakes;

        /// <summary>按短片时间 t 更新已有图元，只有动作变化的雪橇需要重绘，不再每帧重建全屏背景。</summary>
        void MoveFlight(double t)
        {
            double w=ActualWidth,h=ActualHeight,u=Math.Min(w/1440,h/840);
            overlay.Opacity=.88*Ease(t/.65)*Ease((Length-t)/.8);
            moonlight.Opacity=Ease((t-.25)/1.2);
            snow.Opacity=Ease((t-.68)/1.3);
            for(int i=0;i<bulbs.Length;i++)
            {
                bulbs[i].Opacity=.77+.23*Math.Sin(t*3+i/7+i%7);
            }
            for(int i=0;i<flakes.Length;i++)
            {
                flakes[i].X=14*Math.Sin(t+i);
                flakes[i].Y=(h+8)*((i*.73642+t*(.056+.019*(i%6)))%1)-4;
            }
            if(t<=1.15 || t>=8.85)
            {
                if(flight.Children.Count!=0){flight.Children.Clear();}
                return;
            }
            double fly=Ease((t-1.15)/7.65),end=Ease((t-6.25)/2.5);
            double x=(-.22+.96*fly+.09*end)*w,y=(.88-.7*fly-.12*Math.Sin(fly*Math.PI))*h;
            double k=u*(.86+.48*Math.Sin(fly*Math.PI))*(1-end);
            flight.Opacity=1-end;
            using(var dc=flight.Open())
            {
                dc.PushTransform(new TranslateTransform(x,y+Math.Sin(4*t)*6*u));
                dc.PushTransform(new ScaleTransform(k,k));
                dc.PushTransform(new RotateTransform(-9-13*end));
                Sleigh(dc,t);
                dc.Pop();dc.Pop();dc.Pop();
            }
        }
    }
}
