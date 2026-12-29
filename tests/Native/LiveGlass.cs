using System;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using Windows.Graphics;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Graphics.Imaging;
using Windows.UI;
using Windows.UI.Composition;
using Windows.Storage.Streams;

// Only the unattached test visual below can be read. This executable never targets
// a display, desktop window or application and is not part of the product.
static class LiveGlass
{
    [DllImport("CoreMessaging.dll")]
    static extern int CreateDispatcherQueueController(Options options,out IntPtr controller);
    [StructLayout(LayoutKind.Sequential)]
    struct Options {public int size,thread,apartment;}
    [DllImport("d3d11.dll")]
    static extern int D3D11CreateDevice(IntPtr adapter,int driver,IntPtr module,uint flags,IntPtr levels,
        uint count,uint sdk,out IntPtr device,out int level,out IntPtr context);
    [DllImport("d3d11.dll")]
    static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgiDevice,out IntPtr device);
    static IDirect3DDevice Device()
    {
        IntPtr device,context,dxgi=IntPtr.Zero,obj=IntPtr.Zero;int level;
        int hr=D3D11CreateDevice(IntPtr.Zero,1,IntPtr.Zero,32,IntPtr.Zero,0,7,out device,out level,out context);
        if(hr<0)Marshal.ThrowExceptionForHR(D3D11CreateDevice(IntPtr.Zero,5,IntPtr.Zero,32,IntPtr.Zero,0,7,
            out device,out level,out context));
        try
        {
            Guid iid=new Guid("54EC77FA-1377-44E6-8C32-88FD5F44C84C");
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(device,ref iid,out dxgi));
            Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(dxgi,out obj));
            return (IDirect3DDevice)Marshal.GetObjectForIUnknown(obj);
        }
        finally
        {
            if(obj!=IntPtr.Zero)Marshal.Release(obj);
            if(dxgi!=IntPtr.Zero)Marshal.Release(dxgi);
            Marshal.Release(device);Marshal.Release(context);
        }
    }
    const int W=888,H=96,Top=24,Bottom=71,Center=48;
    static Color Rgb(byte r,byte g,byte b){return Color.FromArgb(255,r,g,b);}
    static SpriteVisual Create(Compositor c,ContainerVisual parent,int x,int y,int w,int h,CompositionBrush brush)
    {
        var v=c.CreateSpriteVisual();
        v.Size=new Vector2(w,h);v.Offset=new Vector3(x,y,0);v.Brush=brush;
        parent.Children.InsertAtTop(v);return v;
    }
    static byte[] Read(Direct3D11CaptureFramePool pool,int timeout)
    {
        var timer=Stopwatch.StartNew();
        while(timer.ElapsedMilliseconds<timeout)
        {
            using(var f=pool.TryGetNextFrame())if(f!=null)
            {
                var op=SoftwareBitmap.CreateCopyFromSurfaceAsync(f.Surface);
                Wait(op);
                using(var b=op.GetResults())
                {
                    if(b.PixelWidth!=W || b.PixelHeight!=H)throw new Exception("dimensions");
                    byte[] m=new byte[W*H*4];
                    var buf=new Windows.Storage.Streams.Buffer((uint)m.Length);
                    b.CopyToBuffer(buf);
                    using(var reader=DataReader.FromBuffer(buf))reader.ReadBytes(m);
                    return m;
                }
            }
            Thread.Sleep(5);
        }
        throw new TimeoutException("No test visual frame");
    }
    static void Wait(Windows.Foundation.IAsyncInfo op)
    {
        var timer=Stopwatch.StartNew();
        while(op.Status==Windows.Foundation.AsyncStatus.Started && timer.ElapsedMilliseconds<3000)
        {
            System.Windows.Forms.Application.DoEvents();
            Thread.Sleep(2);
        }
        if(op.Status==Windows.Foundation.AsyncStatus.Started)throw new TimeoutException("Compositor timeout");
    }

    static void Publish(Compositor c)
    {
        var op=c.RequestCommitAsync();
        Wait(op);
        op.GetResults();
    }

    static void Require(bool ok,string message)
    {
        if(!ok)throw new InvalidOperationException(message);
    }

    static int Difference(byte[] p,int a,int b)
    {
        int max=0;
        for(int i=0;i<3;i++)max=Math.Max(max,Math.Abs(p[a+i]-p[b+i]));
        return max;
    }

    static int Pixel(int x,int y){return (y*W+x)*4;}

    static double Position(byte[] p,int y)
    {
        int origin=p[Pixel(40,y)+2],total=0,weighted=0,peak=0;
        for(int x=40;x<W-40;x++)
        {
            int red=p[Pixel(x,y)+2]-origin;
            if(red<=4)continue;
            total+=red;
            weighted+=red*x;
            peak=Math.Max(peak,red);
        }
        Require(peak>170 && total>5600,"Missing glass response at row "+y+" peak "+peak+" sum "+total);
        return weighted/(double)total;
    }

    // 玻璃外留出原色条作同帧参照。先把折射后的重心还原到背景坐标，
    // 再检查整条曲线的时序，避免把设计中的弧度误报成一帧的拖尾。
    static void Motion(Compositor c,Direct3D11CaptureFramePool pool,SpriteVisual stripe)
    {
        var bands=new ClearBar.Refraction.Band[Bottom-Top+1];
        foreach(var band in ClearBar.Refraction.Bands(W,bands.Length))
            for(int i=band.First;i<band.End;i++)bands[i]=band;
        using(var move=c.CreateScalarKeyFrameAnimation())
        using(var linear=c.CreateLinearEasingFunction())
        {
            move.InsertKeyFrame(0,64,linear);
            move.InsertKeyFrame(.5f,W-100,linear);
            move.InsertKeyFrame(1,64,linear);
            move.Duration=TimeSpan.FromMilliseconds(620);
            move.IterationBehavior=AnimationIterationBehavior.Forever;
            stripe.StartAnimation("Offset.X",move);
            Publish(c);
            var timer=Stopwatch.StartNew();
            int n=0,left=0,right=0;
            double worst=0,previous=0,lo=W,hi=0,arc=0;
            do
            {
                byte[] p=Read(pool,2000);
                double x=Position(p,3);
                double center=Position(p,Center);
                for(int i=0;i<bands.Length;i++)
                {
                    double at=Position(p,Top+i);
                    double diff=Math.Abs((at+.5)*bands[i].Scale+bands[i].Offset-.5-x);
                    worst=Math.Max(diff,worst);
                    arc=Math.Max(arc,Math.Abs(at-center));
                    Require(diff<=1.05,"Position error "+diff+" px at "+i+" input "+x+" actual "+at);
                }
                if(n!=0 && x<previous-2)left++;
                if(n!=0 && x>previous+2)right++;
                previous=x;
                lo=Math.Min(lo,x);
                hi=Math.Max(hi,x);
                n++;
            }while(timer.ElapsedMilliseconds<3500 && (n<32 || left<5 || right<5 || hi-lo<480));
            stripe.StopAnimation("Offset.X");
            Require(n>=24 && left>=5 && right>=5 && hi-lo>=480,"Insufficient horizontal animation sample");
            Require(arc>8 && arc<14,"Motion did not pass through a curved lens");
            Console.WriteLine("OK live glass both directions, {0} frames, {1:F1}px travel, {2:F2}px bend, max timing error {3:F3}px",n,hi-lo,arc,worst);
        }
    }

    static void Cuts(Compositor c,Direct3D11CaptureFramePool pool,CompositionColorBrush background,SpriteVisual stripe)
    {
        int worst=0,step=0;
        stripe.Offset=new Vector3(60,0,0);
        stripe.Size=new Vector2(8,4);
        foreach(var color in new[]{Rgb(177,112,58),Rgb(122,122,122),Rgb(3,6,17),
            Rgb(216,245,252),Color.FromArgb(0,0,0,0),Rgb(14,63,86)})
        {
            background.Color=color;
            Publish(c);
            var timer=Stopwatch.StartNew();
            while(true)
            {
                var p=Read(pool,2000);
                int i=Pixel(W/2,3);
                if(p[i+3]!=color.A || Math.Abs(p[i+2]-color.R)>2 ||
                    Math.Abs(p[i+1]-color.G)>2 || Math.Abs(p[i]-color.B)>2)
                {
                    Require(timer.ElapsedMilliseconds<2000,"Scene cut timed out");
                    continue;
                }
                foreach(int x in new[]{64,W/2,W-64})
                    for(int y=Top;y<=Bottom;y++)
                    {
                        int px=Pixel(x,y);
                        Require(p[px+3]==color.A,"Wrong opacity at "+y+" expected "+color.A+" found "+p[px+3]);
                        if(y>Top)step=Math.Max(step,Difference(p,px,px-4*W));
                        if(color.A==0)continue;
                        int rgb=color.R<<16|color.G<<8|color.B;
                        int expected=ClearBar.GlassPreview.Glaze(rgb,ClearBar.Refraction.Sheen,(y-Top+.5)/48);
                        for(int k=0;k<3;k++)worst=Math.Max(worst,Math.Abs(p[px+k]-((expected>>(k*8))&255)));
                    }
                break;
            }
        }
        Require(worst<=5 && step<=7,"Stale colors or seams after a cut");
        Console.WriteLine("OK live glass survives scene cuts and an empty frame, max color error {0}/255, row step {1}/255",worst,step);
    }

    static void Split(Compositor c,Direct3D11CaptureFramePool pool,ContainerVisual glass,
        SpriteVisual stripe,CompositionColorBrush background)
    {
        var layout=new ClearBar.Segments.Layout{Width=W,Height=48,Start=130,End=265,SecondStart=590,SecondEnd=738};
        using(var pieces=new ClearBar.EdgeProjection(c,glass,W,48,layout))
        {
            background.Color=Rgb(15,11,81);
            stripe.Size=new Vector2(W,38);
            stripe.Offset=new Vector3(0,Top+5,0);
            Publish(c);
            var p=Read(pool,2000);
            foreach(int x in new[]{70,200,435,665,820})
            {
                Require(p[Pixel(x,Center)+2]>=225,"Glass obscured the middle");
                foreach(int y in new[]{Top,Bottom})
                {
                    int red=p[Pixel(x,y)+2];
                    Require(layout.ContainsGap(x)?red==15:red>190,"Missing or misplaced glass in split mode");
                }
            }
            Console.WriteLine("OK live glass isolates three segments and both gaps");
        }
    }

    // 测量 48 像素栏的等效取色位移。两个相反方向的灰阶抵消底色，
    // 另外使用中央的一像素竖线，防止只有两条边带在绘制。
    static void Profile(Compositor c,Direct3D11CaptureFramePool pool,SpriteVisual field,SpriteVisual stripe)
    {
        var saved=field.Brush;
        stripe.Opacity=0;
        int x=W/2;
        var values=new double[48];
        for(int direction=1;direction>=-1;direction-=2)
        {
            using(var gradient=c.CreateLinearGradientBrush())
            {
                gradient.StartPoint=Vector2.Zero;
                gradient.EndPoint=Vector2.UnitY;
                gradient.InterpolationSpace=CompositionColorSpace.Rgb;
                foreach(int y in new[]{Top,Bottom+1})
                {
                    byte gray=(byte)(128+(y-Center)*4*direction);
                    gradient.ColorStops.Add(c.CreateColorGradientStop(y/(float)H,Rgb(gray,gray,gray)));
                }
                field.Brush=gradient;
                Publish(c);
                var watch=Stopwatch.StartNew();
                byte[] data;
                do
                {
                    data=Read(pool,2000);
                    Require(watch.ElapsedMilliseconds<2000,"Timed out waiting for the gradient");
                }while(Math.Abs(data[Pixel(x,2)]-(128-96*direction))>1);
                for(int i=0;i<48;i++)values[i]+=direction*data[Pixel(x,Top+i)]/8.0;
                field.Brush=saved;
            }
        }
        stripe.Size=new Vector2(1,48);
        stripe.Offset=new Vector3(x,Top,0);
        stripe.Opacity=1;
        ((CompositionColorBrush)saved).Color=Rgb(15,11,81);
        Publish(c);
        var image=Read(pool,2000);
        int core=image[Pixel(x,Center)+2]-image[Pixel(x+16,Center)+2];
        double response=0,mirror=0;
        // 正反灰阶消去反光的加色分量，再补偿光泽渐变造成的少量对比度变化。
        for(int i=0;i<48;i++)
        {
            double v=(i+.5)/48;
            double span=(ClearBar.GlassPreview.Glaze(0xffffff,ClearBar.Refraction.Sheen,v)&255)-
                (ClearBar.GlassPreview.Glaze(0,ClearBar.Refraction.Sheen,v)&255);
            values[i]*=255/span;
        }
        foreach(var band in ClearBar.Refraction.Bands(W,48))
            for(int i=band.First;i<band.End;i++)
            {
                response=Math.Max(response,Math.Abs(values[i]-(i+.5+band.Delta-24)));
                mirror=Math.Max(mirror,Math.Abs(values[i]+values[47-i]));
                if(i>0)Require(values[i]>=values[i-1]-.32 && values[i]-values[i-1]<1.5,
                    "Reversed or discontinuous lens profile at row "+i);
            }
        double bend=(47+values[0]-values[47])*.5;
        double inner=(23+values[12]-values[35])*.5;
        Console.WriteLine("Lens response {0:F2}px edge, {1:F2}px at quarter, central line {2}/219, error {3:F2}px, symmetry {4:F2}px",
            bend,inner,core,response,mirror);
        Require(bend>9 && bend<11 && inner>2 && inner<4 && core>110 && core<170 && response<.85 && mirror<.6,
            "Check edge displacement, symmetry and one-pixel detail");
        Console.WriteLine("OK full-depth refraction preserves fine detail and follows the geometric curve");
    }

    static void Verify(Compositor c)
    {
        using(var device=Device())
        using(var root=c.CreateContainerVisual())
        using(var background=c.CreateColorBrush(Rgb(15,11,81)))
        using(var key=c.CreateColorBrush(Rgb(234,54,51)))
        using(var glass=c.CreateContainerVisual())
        {
            root.Size=new Vector2(W,H);
            var field=Create(c,root,0,0,W,H,background);
            var stripe=Create(c,root,64,0,36,H,key);
            glass.Size=new Vector2(W,48);
            glass.Offset=new Vector3(0,Top,0);
            root.Children.InsertAtTop(glass);
            {
                var target=GraphicsCaptureItem.CreateFromVisual(root);
                using(var pool=Direct3D11CaptureFramePool.CreateFreeThreaded(device,
                    DirectXPixelFormat.B8G8R8A8UIntNormalized,2,new SizeInt32{Width=W,Height=H}))
                using(var session=pool.CreateCaptureSession(target))
                {
                    using(var layer=new ClearBar.EdgeProjection(c,glass,W,48,null))
                    {
                        Publish(c);
                        while(layer.Pending && layer.Healthy){Thread.Sleep(10);Publish(c);}
                        Require(layer.Healthy && !layer.Pending,"Private graph failed to compile");
                        session.StartCapture();
                        Motion(c,pool,stripe);
                        Cuts(c,pool,background,stripe);
                        Profile(c,pool,field,stripe);
                        Require(!layer.Pending && layer.Healthy,"Private graph failed");
                    }
                    Split(c,pool,glass,stripe,background);
                }
            }
            Require(glass.Children.Count==0,"Leaked visual");
            // 取消后立即重建，旧图层不得迟到或继续显示。
            using(var canceled=new ClearBar.EdgeProjection(c,glass,W,48,null)){}
            using(var layer=new ClearBar.EdgeProjection(c,glass,W,48,null))
            {
                Publish(c);
                while(layer.Pending && layer.Healthy){Thread.Sleep(15);Publish(c);}
                Require(layer.Healthy && !layer.Pending,"Glass reapply failed to compile");
            }
            Require(glass.Children.Count==0,"Leaked rebuilt visual");
            Console.WriteLine("OK live glass cancels, reapplies and detaches");
        }
    }

    [STAThread]
    static int Main()
    {
        IntPtr ctrl=IntPtr.Zero;
        try
        {
            Marshal.ThrowExceptionForHR(CreateDispatcherQueueController(new Options{size=12,thread=2,apartment=2},out ctrl));
            using(var c=new Compositor())Verify(c);
            return 0;
        }
        catch(Exception ex){Console.WriteLine("FAIL "+ex);return 2;}
        finally{if(ctrl!=IntPtr.Zero)Marshal.Release(ctrl);}
    }
}
