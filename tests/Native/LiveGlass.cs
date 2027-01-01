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
    static byte[] Read(Direct3D11CaptureFramePool pool,int timeout,int width=W,int height=H)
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
                    if(b.PixelWidth!=width || b.PixelHeight!=height)throw new Exception("dimensions");
                    byte[] m=new byte[width*height*4];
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

    // 移动竖线穿过任务栏时，原来的曲面只改变纵坐标。任何横向错位都属于时序误差。
    static int FirstMismatch(byte[] pixels)
    {
        double center=Position(pixels,Center);
        for(int y=Top;y<=Bottom;y++)
            if(Math.Abs(Position(pixels,y)-center)>=.5)return y;
        return -1;
    }

    // 只捕获自建视觉树。先看见遮挡帧，随后立即比较首个露出的合成帧。
    static void Reveal(ClearBar.LiveEdges layer,Compositor c,ContainerVisual root,Direct3D11CaptureFramePool pool,SpriteVisual stripe)
    {
        using(var shade=c.CreateColorBrush(Rgb(0,0,0)))
        using(var cover=Create(c,root,0,0,W,H,shade))
        {
            try
            {
                byte[] previous=null;
                for(int turn=0;turn<12;turn++)
                {
                    bool covered=turn%2==1;
                    if(covered)
                    {
                        cover.Opacity=1;
                        Publish(c);
                        var watch=Stopwatch.StartNew();
                        while(Read(pool,2000)[Pixel(40,3)+2]!=0)
                            Require(watch.ElapsedMilliseconds<2000,"Cover never presented");
                        stripe.Offset=new Vector3(380,0,0);
                        Publish(c);
                        Thread.Sleep(80);
                    }
                    int x=80+turn*48;
                    stripe.Offset=new Vector3(x,0,0);
                    if(covered && turn>=6)Require(layer.Rebind(),"Backdrop renewal failed");
                    cover.Opacity=0;
                    Publish(c);
                    var timer=Stopwatch.StartNew();
                    while(true)
                    {
                        var image=Read(pool,2000);
                        Require(timer.ElapsedMilliseconds<2000,"Reveal timed out");
                        if(image[Pixel(40,3)+2]==0)continue;
                        double reference=Position(image,3);
                        if(!covered && Math.Abs(reference-x-17.5)>=.5)continue;
                        Require(Math.Abs(reference-Position(image,Center))<.5,"Reference and center disagree");
                        int row=FirstMismatch(image);
                        Require(row<0,"First divergence turn "+turn+" covered="+covered+" row="+row+" reference="+reference);
                        if(previous!=null)
                        {
                            var injected=(byte[])image.Clone();
                            int edge=covered?Top:Bottom;
                            System.Buffer.BlockCopy(previous,Pixel(0,edge),injected,Pixel(0,edge),W*4);
                            Require(FirstMismatch(injected)==edge,"Stale-row control failed");
                        }
                        previous=image;
                        break;
                    }
                }
                Console.WriteLine("OK 6 private reveals and 6 controls, both stale-edge controls detected");
            }
            finally{root.Children.Remove(cover);}
        }
    }

    static void Motion(Compositor c,Direct3D11CaptureFramePool pool,SpriteVisual stripe)
    {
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
                for(int i=0;i<48;i++)
                {
                    double at=Position(p,Top+i);
                    double diff=Math.Abs(at-x);
                    worst=Math.Max(diff,worst);
                    arc=Math.Max(arc,Math.Abs(at-center));
                    Require(diff<.5,"Position error "+diff+" px at "+i+" input "+x+" actual "+at);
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
            Require(arc<.5,"Rows moved out of sync");
            Console.WriteLine("OK live glass both directions, {0} frames, {1:F1}px travel, max timing error {2:F3}px",n,hi-lo,worst);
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
                        int expected=color.R<<16|color.G<<8|color.B;
                        for(int k=0;k<3;k++)worst=Math.Max(worst,Math.Abs(p[px+k]-((expected>>(k*8))&255)));
                    }
                break;
            }
        }
        Require(worst<=1 && step<=1,"Stale colors or seams after a cut");
        Console.WriteLine("OK live glass survives scene cuts and an empty frame, max color error {0}/255, row step {1}/255",worst,step);
    }

    static void Split(Compositor c,Direct3D11CaptureFramePool pool,ContainerVisual glass,
        SpriteVisual stripe,CompositionColorBrush background)
    {
        var layout=new ClearBar.Segments.Layout{Width=W,Height=48,Start=130,End=265,SecondStart=590,SecondEnd=738};
        using(var pieces=new ClearBar.LiveEdges(c,glass,W,48,layout))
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

    // 用正反两条灰阶检查每行取色，中央的一像素竖线应保留原对比度。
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
        var offsets=ClearBar.Refraction.RowOffsets(48);
        for(int i=0;i<48;i++)
        {
            response=Math.Max(response,Math.Abs(values[i]-(i+.5+offsets[i]-24)));
            mirror=Math.Max(mirror,Math.Abs(values[i]+values[47-i]));
        }
        double bend=(47+values[0]-values[47])*.5;
        double inner=(23+values[12]-values[35])*.5;
        Console.WriteLine("Lens response {0:F2}px edge, {1:F2}px at quarter, central line {2}/219, error {3:F2}px, symmetry {4:F2}px",
            bend,inner,core,response,mirror);
        Require(Math.Abs(bend-26)<.4 && Math.Abs(inner-3)<.4 && core>=218 && response<.35 && mirror<.4,
            "Check edge displacement, symmetry and one-pixel detail");
        Console.WriteLine("OK full-depth refraction preserves fine detail and follows the geometric curve");
    }

    // 竖栏使用物理像素验证转置。只点亮三段中央的取样区，四边应折入同一色块。
    static void Vertical(Compositor c,IDirect3DDevice device)
    {
        var layout=new ClearBar.Segments.Layout{Width=48,Height=W,Start=130,End=265,SecondStart=590,SecondEnd=738};
        using(var root=c.CreateContainerVisual())
        using(var glass=c.CreateContainerVisual())
        using(var key=c.CreateColorBrush(Rgb(54,82,67)))
        using(var dark=c.CreateColorBrush(Rgb(15,11,81)))
        {
            root.Size=new Vector2(H,W);
            Create(c,root,0,0,H,W,dark);
            foreach(var pane in ClearBar.Refraction.Panes(48,W,layout))
                Create(c,root,Top+14,pane.Left+4,20,pane.Right-pane.Left-8,key);
            glass.Offset=new Vector3(Top,0,0);
            glass.Size=new Vector2(48,W);
            root.Children.InsertAtTop(glass);
            using(var edges=new ClearBar.LiveEdges(c,glass,48,W,layout))
            using(var pool=Direct3D11CaptureFramePool.CreateFreeThreaded(device,
                DirectXPixelFormat.B8G8R8A8UIntNormalized,2,new SizeInt32{Width=H,Height=W}))
            using(var session=pool.CreateCaptureSession(GraphicsCaptureItem.CreateFromVisual(root)))
            {
                Publish(c);
                while(edges.Pending && edges.Healthy){Thread.Sleep(10);Publish(c);}
                Require(edges.Healthy && !edges.Pending,"Vertical graph failed");
                session.StartCapture();
                key.Color=Rgb(208,82,67);
                Publish(c);
                byte[] pixels;
                var timer=Stopwatch.StartNew();
                do
                {
                    pixels=Read(pool,2000,H,W);
                    Require(timer.ElapsedMilliseconds<2000,"No vertical reference");
                }while(pixels[(70*H+Center)*4+2]!=208);
                Func<int,int,int> red=(x,y)=>pixels[(y*H+x)*4+2];
                foreach(var pane in ClearBar.Refraction.Panes(48,W,layout))
                {
                    int middle=(pane.Left+pane.Right)/2;
                    for(int x=Top;x<=Bottom;x++)Require(red(x,middle)==208,"Missing vertical long edge");
                    for(int y=pane.Left;y<pane.Right;y++)Require(red(Center,y)==208,"Missing vertical end cap");
                    Require(red(Top,pane.Left)==15 && red(Bottom,pane.Right-1)==15,"Square corner leak");
                    Require(red(Top-1,middle)==15 && red(Bottom+1,middle)==15,"Outside vertical glass");
                }
                for(int y=0;y<W;y++)if(layout.ContainsGap(y))
                    for(int x=Top;x<=Bottom;x++)Require(red(x,y)==15,"Painted a vertical gap");
                Console.WriteLine("OK vertical live glass preserves end caps, corners and both gaps");
            }
        }
    }

    // 对每一种支持的物理高度核对两侧像素中心，特别检查最后一行和镜像的舍入。
    static void CheckMapping()
    {
        for(int h=28;h<=180;h++)
        {
            int[] rows=ClearBar.Refraction.RowOffsets(h),caps=new int[ClearBar.Refraction.SideWidth(h)];
            foreach(var cap in ClearBar.Refraction.Sides(h))
                for(int j=0;j<cap.Width;j++)caps[cap.X+j]=cap.DX;
            int layers=0;
            foreach(var offsets in new[]{rows,caps})
            {
                int next=0;
                foreach(var run in ClearBar.LiveEdges.Runs(offsets))
                {
                    Require(run.Start==next && run.Count>0 && run.Rows>0,"Gap in projected rows");
                    for(int j=0;j<run.Count;j++)
                    {
                        int wanted=next+offsets[next];
                        double sample=run.Source+.5+j*run.Rate;
                        Require(Math.Floor(sample)==wanted && Math.Floor(h-sample)==h-1-wanted,
                            "Fold changed at height "+h+" row "+next);
                        next++;
                    }
                    layers+=2;
                }
                Require(next==(offsets==rows?Array.IndexOf(rows,0):caps.Length),"Incomplete fold");
            }
            Require(layers<=Array.IndexOf(rows,0)+4,"Too many background layers at "+h);
            if(h==48 || h==72)Console.WriteLine("Glass {0}px: {1} layers per pane",h,layers);
        }
        Console.WriteLine("OK grouped sampling matches every original row and end cap from 28 to 180 px");
    }

    // 相邻色条反差足够大，能暴露同一源行被放大后在边界误取下一行的问题。
    static void RowColors(Compositor c,IDirect3DDevice device,int h)
    {
        const int w=1440;
        using(var root=c.CreateContainerVisual())
        using(var glass=c.CreateContainerVisual())
        {
            root.Size=new Vector2(w,h+32); glass.Size=new Vector2(w,h);
            for(int i=0;i<h;i++)
                Create(c,root,0,i,w,1,c.CreateColorBrush(Rgb((byte)(11+i*103%236),11,81)));
            for(int i=0;i<20;i++)foreach(int x in new[]{i,w-1-i})
                Create(c,root,x,0,1,h,c.CreateColorBrush(Rgb((byte)(11+i*67%236),11,81)));
            root.Children.InsertAtTop(glass);
            using(var pool=Direct3D11CaptureFramePool.CreateFreeThreaded(device,DirectXPixelFormat.B8G8R8A8UIntNormalized,2,new SizeInt32{Width=w,Height=h+32}))
            using(var session=pool.CreateCaptureSession(GraphicsCaptureItem.CreateFromVisual(root)))
            using(var layer=new ClearBar.LiveEdges(c,glass,w,h,null))
            {
                Publish(c);
                while(layer.Pending && layer.Healthy){Thread.Sleep(10);Publish(c);}
                Require(layer.Healthy,"composition failed");
                session.StartCapture();
                Create(c,root,1,h+1,2,2,c.CreateColorBrush(Rgb(129,136,192)));
                Publish(c);
                var pixels=Read(pool,3200,w,h+32);
                var offsets=ClearBar.Refraction.RowOffsets(h);
                for(int i=0;i<h;i++)
                {
                    int got=pixels[4*(i*w+w/2)+2];
                    int want=11+(i+offsets[i])*103%236;
                    Require(Math.Abs(got-want)<=1,"h="+h+" at "+i+" expected "+want+" actual "+got);
                }
                foreach(var band in ClearBar.Refraction.Sides(h))
                for(int x=band.X;x<band.X+band.Width;x++)
                foreach(int index in new[]{x,w-1-x})
                {
                    int got=pixels[4*(h/2*w+index)+2];
                    int want=11+(x+band.DX)*67%236;
                    Require(Math.Abs(got-want)<=1,"h="+h+" cap="+index+" expected "+want+" actual "+got);
                }
                Console.WriteLine("OK live glass verifies individual rows and end caps at height "+h);
            }
        }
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
                    using(var layer=new ClearBar.LiveEdges(c,glass,W,48,null))
                    {
                        Publish(c);
                        while(layer.Pending && layer.Healthy){Thread.Sleep(10);Publish(c);}
                        Require(layer.Healthy && !layer.Pending,"Private graph failed to compile");
                        session.StartCapture();
                        Motion(c,pool,stripe);
                        Reveal(layer,c,root,pool,stripe);
                        Cuts(c,pool,background,stripe);
                        Profile(c,pool,field,stripe);
                        Require(!layer.Pending && layer.Healthy,"Private graph failed");
                    }
                    Split(c,pool,glass,stripe,background);
                }
            }
            Require(glass.Children.Count==0,"Leaked visual");
            // 取消后立即重建，旧图层不得迟到或继续显示。
            using(var canceled=new ClearBar.LiveEdges(c,glass,W,48,null)){}
            using(var layer=new ClearBar.LiveEdges(c,glass,W,48,null))
            {
                Publish(c);
                while(layer.Pending && layer.Healthy){Thread.Sleep(15);Publish(c);}
                Require(layer.Healthy && !layer.Pending,"Glass reapply failed to compile");
            }
            Require(glass.Children.Count==0,"Leaked rebuilt visual");
            Console.WriteLine("OK live glass cancels, reapplies and detaches");
            Vertical(c,device);
            foreach(int height in new[]{40,48,60,72,96,180})RowColors(c,device,height);
        }
    }

    [STAThread]
    static int Main()
    {
        IntPtr ctrl=IntPtr.Zero;
        try
        {
            Marshal.ThrowExceptionForHR(CreateDispatcherQueueController(new Options{size=12,thread=2,apartment=2},out ctrl));
            CheckMapping();
            using(var c=new Compositor())Verify(c);
            return 0;
        }
        catch(Exception ex){Console.WriteLine("FAIL "+ex);return 2;}
        finally{if(ctrl!=IntPtr.Zero)Marshal.Release(ctrl);}
    }
}
