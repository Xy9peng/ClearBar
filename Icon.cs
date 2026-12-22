using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
class Badge {
    static void Main() {
        using(var bitmap=new Bitmap(64,64))
        using(var g=Graphics.FromImage(bitmap))
        using(var path=new GraphicsPath())
        using(var fill=new LinearGradientBrush(new Rectangle(0,0,64,64),Color.FromArgb(16,64,103),Color.FromArgb(13,174,160),60f))
        using(var png=new MemoryStream()) {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            path.AddArc(1,1,26,26,180,90);path.AddArc(37,1,26,26,270,90);
            path.AddArc(37,37,26,26,0,90);path.AddArc(1,37,26,26,90,90);path.CloseFigure();
            g.FillPath(fill,path);g.FillEllipse(Brushes.LightGoldenrodYellow,35,11,16,16);
            using(var w=new Pen(Color.White,5)){w.StartCap=w.EndCap=LineCap.Round;
                g.DrawBezier(w,12,36,26,19,36,50,52,31);g.DrawLine(w,13,48,51,48);}
            bitmap.Save(png,ImageFormat.Png);
            using(var b=new BinaryWriter(File.Create("ClearBar.ico"))){
                b.Write(new byte[]{0,0,1,0,1,0,64,64,0,0,1,0,32,0});
                b.Write((int)png.Length);b.Write(22);b.Write(png.ToArray());
            }
        }
    }
}
