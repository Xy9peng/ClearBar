// 2026/12/29 10:03:07  Xy9peng  同一材质心跳复用只读位图包，允许只请求图标。
// 2026/12/28 19:36:00  Xy9peng  开始按钮按显示器保存选择，导入文件仅在澄栏解码。
using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ClearBar
{
    internal sealed class StartOptions
    {
        internal const int Size=48;
        internal static readonly StartOptions Off=new StartOptions(false,false,0,"");
        internal readonly bool Enabled,Left;
        internal readonly int Style;
        internal readonly string FileName;
        internal bool Requested {get{return Enabled && (Left || Style!=0);}}
        BitmapSource bitmap;
        byte[] pixels,packet;
        bool loaded;

        internal StartOptions(bool enabled,bool left,int style,string fileName)
        {
            Enabled=enabled;
            Left=left;
            Style=style;
            FileName=fileName;
        }

        internal string Encode(string key)
        {
            return string.Join("|","start-v1",key,Enabled?"1":"0",Left?"1":"0",Style,FileName);
        }

        internal static StartOptions Parse(string[] fields)
        {
            if(fields.Length!=6 || fields[0]!="start-v1" || (fields[2]!="1" && fields[2]!="0") ||
                (fields[3]!="1" && fields[3]!="0") || fields[4].Length!=1 || fields[4][0]<'0' || fields[4][0]>'4')
                return Off;
            int style=fields[4][0]-'0';
            if(style==4?!Supported(fields[5]):fields[5]!="")return Off;
            return new StartOptions(fields[2]=="1",fields[3]=="1",style,fields[5]);
        }

        internal static bool Supported(string path)
        {
            return path!=null && path.Length>4 &&
                (path.EndsWith(".png",StringComparison.OrdinalIgnoreCase) || path.EndsWith(".ico",StringComparison.OrdinalIgnoreCase)) &&
                Motion.SupportedPath(path.Substring(0,path.Length-4)+".png",true);
        }

        // 只读取本地小型 PNG 或 ICO，不向系统组件传递路径，拒绝透明空图和异常尺寸。
        static BitmapSource Read(string path)
        {
            if(!Supported(path))return null;
            var type=new DriveInfo(path.Substring(0,3)).DriveType;
            if(type!=DriveType.Fixed && type!=DriveType.Removable)return null;
            using(var input=File.OpenRead(path))
            {
                if(input.Length>2*1024*1024 || input.Length<16)return null;
                bool png=path.EndsWith(".png",StringComparison.OrdinalIgnoreCase);
                BitmapDecoder decoder=png?
                    (BitmapDecoder)new PngBitmapDecoder(input,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None):
                    new IconBitmapDecoder(input,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
                if(decoder.Frames.Count>64)return null;
                BitmapFrame best=null;
                foreach(BitmapFrame frame in decoder.Frames)
                {
                    int w=frame.PixelWidth,h=frame.PixelHeight;
                    if(w<1 || h<1 || w>1024 || h>1024 || w>4*h || h>4*w)return null;
                    if(best==null || (best.PixelWidth<Size?w>best.PixelWidth:w>=Size && w<best.PixelWidth))best=frame;
                }
                if(best==null)return null;
                var copy=new WriteableBitmap(best);
                copy.Freeze();
                return copy;
            }
        }

        internal BitmapSource Preview()
        {
            if(loaded)return bitmap;
            loaded=true;
            try
            {
                var visual=new DrawingVisual();
                using(var drawing=visual.RenderOpen())
                {
                    if(Style==4)
                    {
                        var source=Read(FileName);
                        if(source==null)return null;
                        double scale=Size/(double)Math.Max(source.PixelWidth,source.PixelHeight);
                        double w=source.PixelWidth*scale,h=source.PixelHeight*scale;
                        drawing.DrawImage(source,new Rect((Size-w)/2,(Size-h)/2,w,h));
                    }
                    else if(Style==0 || Style==1)
                    {
                        for(int i=0;i<4;i++)
                        {
                            Brush face=Style==0?(Brush)new SolidColorBrush(Color.FromRgb(0,133,226)):
                                new LinearGradientBrush(Color.FromRgb((byte)(187-40*(i%2)),(byte)(255-i*16),255),
                                    Color.FromRgb(15,(byte)(162-i*32),251),65);
                            drawing.DrawRoundedRectangle(face,null,new Rect(2+24*(i%2),2+24*(i/2),20,20),Style*6,Style*6);
                        }
                    }
                    else if(Style==2)
                    {
                        var tide=new LinearGradientBrush(Color.FromRgb(11,64,122),Color.FromRgb(0,214,197),56);
                        drawing.DrawRoundedRectangle(tide,null,new Rect(1,1,46,46),14,14);
                        drawing.DrawGeometry(Brushes.White,null,Geometry.Parse("M8,27 Q14,16 24,22 T40,17 L40,24 Q34,35 24,29 T8,34 Z"));
                        drawing.DrawEllipse(Brushes.LemonChiffon,null,new Point(30,13),5,5);
                    }
                    else if(Style==3)
                    {
                        var light=new LinearGradientBrush(Color.FromRgb(255,242,151),Color.FromRgb(255,100,69),83);
                        drawing.DrawGeometry(light,null,Geometry.Parse("M20,3 Q23,21 40,26 Q23,29 20,47 Q17,29 0,26 Q17,21 20,3 Z"));
                        drawing.DrawGeometry(Brushes.Gold,null,Geometry.Parse("M38,0 Q39,8 47,10 Q39,11 38,20 Q36,11 28,10 Q36,8 38,0 Z"));
                    }
                    else return null;
                }
                var result=new RenderTargetBitmap(Size,Size,96,96,PixelFormats.Pbgra32);
                result.Render(visual);
                result.Freeze();
                var data=new byte[Size*Size*4];
                result.CopyPixels(data,Size*4,0);
                int visible=0;
                for(int i=3;i<data.Length;i+=4)if(data[i]>=64)visible++;
                if(visible<32)return null;
                pixels=data;
                bitmap=result;
            }
            catch(Exception){return null;}
            return bitmap;
        }

        /// <summary>把材质 command 和已解码的图标组成只读请求。layout 为假时不移动按钮。无有效变化返回空，相同请求复用上一包。</summary>
        internal byte[] Packet(int command,bool layout=true)
        {
            bool move=Left && layout;
            if(!Enabled || (Style==0?!move:Preview()==null))return null;
            byte flags=(byte)((move?1:0)|(Style!=0?2:0));
            if(packet!=null && packet[4]==flags && BitConverter.ToInt32(packet,0)==command)return packet;
            byte[] data=new byte[8+Size*Size*4];
            BitConverter.GetBytes(command).CopyTo(data,0);
            data[4]=flags;
            if(Style!=0)pixels.CopyTo(data,8);
            packet=data;
            return data;
        }
    }
}
