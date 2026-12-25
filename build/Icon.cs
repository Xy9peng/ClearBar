// 2026/12/25 09:43:43  Xy9peng  在生成器所在的中间目录创建图标，根目录不写构建产物。
// 2026/12/23 10:20:09  Xy9peng  复用原图标生成 MSIX 清单所需的 PNG。
// 2026/12/23 09:34:36  Xy9peng  为不同 DPI 的任务栏及窗口生成多尺寸应用图标。
using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
class Badge {
    /// <summary>绘制边长 size 像素的原有澄栏标识，返回 PNG 数据，不写磁盘。</summary>
    static byte[] DrawIcon(int size)
    {
        using(var bitmap=new Bitmap(size,size))
        using(var g=Graphics.FromImage(bitmap))
        using(var path=new GraphicsPath())
        using(var fill=new LinearGradientBrush(new Rectangle(0,0,64,64),Color.FromArgb(16,64,103),Color.FromArgb(13,174,160),60f))
        using(var png=new MemoryStream()) {
            g.ScaleTransform(size/64f,size/64f);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            path.AddArc(1,1,26,26,180,90);path.AddArc(37,1,26,26,270,90);
            path.AddArc(37,37,26,26,0,90);path.AddArc(1,37,26,26,90,90);path.CloseFigure();
            g.FillPath(fill,path);g.FillEllipse(Brushes.LightGoldenrodYellow,35,11,16,16);
            using(var w=new Pen(Color.White,5)){w.StartCap=w.EndCap=LineCap.Round;
                g.DrawBezier(w,12,36,26,19,36,50,52,31);g.DrawLine(w,13,48,51,48);}
            bitmap.Save(png,ImageFormat.Png);
            return png.ToArray();
        }
    }

    /// <summary>无参数写入 ICO；args 指定打包目录时仅写入 PNG。无返回值。</summary>
    static void Main(string[] args)
    {
        if(args.Length==1)
        {
            foreach(int size in new[]{44,50,150})
            {
                File.WriteAllBytes(Path.Combine(args[0],"Logo"+size+".png"),DrawIcon(size));
            }
            return;
        }
        int[] sizes={16,20,24,32,40,48,64,96,128,256};
        byte[][] icons=Array.ConvertAll(sizes,DrawIcon);
        using(var b=new BinaryWriter(File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ClearBar.ico"))))
        {
            // 文件头 6 字节，每个目录项 16 字节，256 像素按 ICO 约定编码为 0。
            int offset=6+16*sizes.Length;
            b.Write((ushort)0);
            b.Write((ushort)1);
            b.Write((ushort)sizes.Length);
            for(int i=0;i<sizes.Length;i++)
            {
                byte edge=(byte)(sizes[i]%256);
                b.Write(new byte[]{edge,edge,0,0,1,0,32,0});
                b.Write(icons[i].Length);
                b.Write(offset);
                offset+=icons[i].Length;
            }
            foreach(byte[] image in icons)
            {
                b.Write(image);
            }
        }
    }
}
