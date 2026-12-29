// 2026/12/29 17:40:26  Xy9peng  图片和动画按所在任务栏长轴定位，侧栏保留原始宽高比和朝向。
// 2026/12/28 14:31:48  Xy9peng  关闭视频后解除画面和事件引用，按需复用同一界面线程中仍存活的空播放器。
// 2026/12/28 12:52:10  Xy9peng  统一播放按来源复用解码器，暂停或释放单个目标时不干扰其他屏幕。
// 2026/12/24 14:09:53  Xy9peng  为动图和图片保留透明像素，分离媒体窗口和下层材质。
// 2026/12/24 10:08:00  Xy9peng  静态图片与静音动画共用每屏限幅和绘制目标，静态图片不启用时钟。
// 2026/12/23 17:57:18  Xy9peng  以共享静音播放器或单帧动图缓存绘制各屏任务栏背景。
using System;
using System.Collections.Generic;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Drawing=System.Drawing;

namespace ClearBar
{
    // 每屏只保留一个任务栏大小的绘图目标。视频和 GIF 各自只打开一次。
    internal sealed class Motion : IDisposable
    {
        sealed class Target
        {
            internal HwndSource Source;
            internal readonly DrawingVisual Visual=new DrawingVisual();
            internal int Width,Height;
        }

        readonly Dictionary<IntPtr,Target> targets=new Dictionary<IntPtr,Target>();
        readonly DispatcherTimer clock=new DispatcherTimer(DispatcherPriority.Background);
        Action changed;
        readonly DisplayProfile profile;
        readonly string path;
        static readonly List<Motion> active=new List<Motion>();
        readonly HashSet<IntPtr> clients=new HashSet<IntPtr>();
        readonly HashSet<IntPtr> paused=new HashSet<IntPtr>();
        // 与 active 一样只由界面线程访问。弱引用不阻止系统回收，不缓存视频文件或帧。
        static readonly List<WeakReference> available=new List<WeakReference>();
        MediaPlayer player;
        Drawing.Image gif;
        FileStream data;
        WriteableBitmap bitmap;
        DrawingImage video;
        BitmapSource still;
        internal ImageSource Preview {get{return still!=null?still:(video!=null?(ImageSource)video:bitmap);}}
        byte[] delays;
        // 所有播放器共用 8 MiB 预算，按目标像素而非原图大小计算。仅 UI 线程占用与归还。
        const long CacheLimit=8L*1024*1024;
        static long cacheBytes;
        long reserved;
        byte[][] loop;
        int frame,frames,width,height;
        long nextFrame;
        readonly System.Diagnostics.Stopwatch elapsed=new System.Diagnostics.Stopwatch();
        bool closed,opened,parked;
        readonly bool picture;
        internal bool Parked {get{return parked;}}
        internal bool Failed {get;private set;}

        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int w,int h,uint flags);
        [DllImport("user32.dll")]
        static extern IntPtr GetWindow(IntPtr window,uint direction);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr window,out NativeRect rect);
        [StructLayout(LayoutKind.Sequential)]
        struct NativeRect {internal int Left,Top,Right,Bottom;}

        /// <summary>保存状态变更回调 notify。等到任务栏就绪才打开本地文件，无返回值。</summary>
        internal Motion(Action notify,bool stillImage=false,DisplayProfile settings=null)
        {
            profile=settings??Engine.Editing;
            path=profile.MediaFile(stillImage?Engine.Picture:Engine.Motion);
            picture=stillImage;
            changed=notify;
            clock.Tick+=Next;
        }

        /// <summary>判断 settings 的 image 类型及路径是否仍匹配当前播放源，不读取磁盘。</summary>
        internal bool Matches(DisplayProfile settings,bool image)
        {
            return profile==settings && picture==image && path==settings.MediaFile(image?Engine.Picture:Engine.Motion);
        }

        /// <summary>在 UI 线程为 bar 取得 settings 对应的播放器，image 区分图片，notify 接收状态变化。独立设置各有时间轴。</summary>
        internal static Motion Acquire(IntPtr bar,DisplayProfile settings,bool image,Action notify)
        {
            Motion player=active.Find(item=>item.Matches(settings,image));
            if(player==null)
            {
                player=new Motion(delegate{},image,settings);
                active.Add(player);
            }
            if(!player.clients.Add(bar)){throw new InvalidOperationException();}
            player.changed+=notify;
            return player;
        }

        /// <summary>移除 bar 的画布并撤销 notify。最后一屏离开时关闭解码器，剩余屏均暂停时停钟。</summary>
        internal void ReleaseTarget(IntPtr bar,Action notify)
        {
            changed-=notify;
            clients.Remove(bar);
            paused.Remove(bar);
            Detach(bar);
            if(clients.Count==0){active.Remove(this);Dispose();}
            else if(paused.Count==clients.Count){Suspend(true);}
        }

        /// <summary>释放 bar 当前使用的窗口，不影响解码器。</summary>
        void Detach(IntPtr bar)
        {
            Target target;
            if(targets.TryGetValue(bar,out target))
            {
                targets.Remove(bar);
                target.Source.Dispose();
            }
        }

        /// <summary>设置 bar 是否暂停 pause。返回播放器操作结果，仅所有目标暂停时停止共享时钟。</summary>
        internal bool SuspendTarget(IntPtr bar,bool pause)
        {
            if(pause)
            {
                paused.Add(bar);
                Detach(bar);
            }
            else{paused.Remove(bar);}
            return Suspend(paused.Count==clients.Count);
        }

        /// <summary>验证 path 为本机磁盘的 图片、GIF 或视频，不接受网络地址、设备路径和播放列表。无写入。</summary>
        internal static bool SupportedPath(string path,bool picture)
        {
            if(string.IsNullOrEmpty(path) || path.Length<4 || path.Length>32767 ||
                !((path[0]>='A' && path[0]<='Z') || (path[0]>='a' && path[0]<='z')) || path[1]!=':' ||
                path[2]!='\\' || path.IndexOfAny(Path.GetInvalidPathChars())>=0 || path.IndexOf(':',2)>=0 ||
                path.IndexOfAny(new[]{'*','?','/'})>=0)
            {
                return false;
            }
            string ext=Path.GetExtension(path).ToLowerInvariant();
            if(picture?ext!=".png" && ext!=".jpg" && ext!=".jpeg" && ext!=".bmp":ext!=".gif" && ext!=".mp4" && ext!=".m4v" && ext!=".wmv")
            {
                return false;
            }
            return true;
        }

        internal static bool Local(string path,bool picture=false)
        {
            if(!SupportedPath(path,picture)) return false;
            var type=new DriveInfo(path.Substring(0,3)).DriveType;
            return type==DriveType.Fixed || type==DriveType.Removable;
        }

        /// <summary>将源图 sw、sh 按 size 百分比缩入任务栏 w、h，按 position 分配剩余宽度，返回居中且不越界的像素矩形。</summary>
        internal static Rect Fit(int w,int h,int sw,int sh,int size,int position)
        {
            if(w<=0 || h<=0 || sw<=0 || sh<=0){return Rect.Empty;}
            double ratio=Math.Min((double)w/sw,(double)h/sh)*Math.Min(100,Math.Max(5,size))/100;
            int x=Math.Min(w,Math.Max(1,(int)Math.Round(sw*ratio)));
            int y=Math.Min(h,Math.Max(1,(int)Math.Round(sh*ratio)));
            double fraction=Math.Min(100,Math.Max(0,position))/100.0;
            return h>w?new Rect((w-x)/2,(int)Math.Round((h-y)*fraction),x,y):
                new Rect((int)Math.Round((w-x)*fraction),(h-y)/2,x,y);
        }

        /// <summary>创建或校正 bar 对应的无焦点背景，放在 front 下方的 x、y，大小为 w、h。返回物理范围和层级是否正确。</summary>
        internal bool Place(IntPtr bar,IntPtr front,int x,int y,int w,int h)
        {
            Target t;
            bool added=!targets.TryGetValue(bar,out t);
            if(added)
            {
                var settings=new HwndSourceParameters("ClearBar.Motion",w,h);
                settings.WindowStyle=unchecked((int)0x80000000);
                settings.ExtendedWindowStyle=0x080000A0;
                settings.UsesPerPixelOpacity=true;
                settings.PositionX=x;
                settings.PositionY=y;
                t=new Target{Source=new HwndSource(settings)};
                targets.Add(bar,t);
                t.Source.SizeToContent=SizeToContent.Manual;
                t.Source.CompositionTarget.BackgroundColor=Colors.Transparent;
                t.Source.RootVisual=t.Visual;
            }
            if(t.Width!=w || t.Height!=h)
            {
                t.Width=w;
                t.Height=h;
                Arrange();
            }
            var handle=t.Source.Handle;
            NativeRect bounds;
            if(added || !IsWindowVisible(handle) || GetWindow(handle,3)!=front || !GetWindowRect(handle,out bounds) ||
                bounds.Left!=x || bounds.Top!=y || bounds.Right!=x+w || bounds.Bottom!=y+h || !opened)
            {
                if(!SetWindowPos(handle,front,x,y,w,h,0x0250) || !GetWindowRect(handle,out bounds) ||
                    bounds.Left!=x || bounds.Top!=y || bounds.Right!=x+w || bounds.Bottom!=y+h){return false;}
            }
            if(!opened)
            {
                opened=true;
                Open();
            }
            return true;
        }

        /// <summary>返回 bar 对应的自有媒体窗口句柄，供材质排在媒体之后。只在放置成功后调用。</summary>
        internal IntPtr WindowFor(IntPtr bar)
        {
            return targets[bar].Source.Handle;
        }

        // 屏幕模式切换时旧坐标和窗口都可能失效。解码器与绘图目标分开释放。
        internal void DetachTargets()
        {
            foreach(var t in targets.Values){t.Source.Dispose();}
            targets.Clear();
        }

        /// <summary>读取用户选择的本机图片 path，限制输入和解码尺寸，返回与文件脱离的静态帧。失败时抛出格式异常。</summary>
        internal static BitmapSource LoadStill(string path)
        {
            return ReadFrame(path,0);
        }

        // 小图和实际播放共用文件类型及像素上限。仅小图允许读取 GIF 的首帧。
        internal static BitmapSource ReadFrame(string path,int edge)
        {
            bool gif=edge>0 && Path.GetExtension(path).Equals(".gif",StringComparison.OrdinalIgnoreCase);
            if(!Local(path,!gif)){throw new InvalidDataException();}
            using(var file=File.OpenRead(path))
            {
                if(file.Length>32*1024*1024){throw new InvalidDataException();}
                if(gif) CheckGif(file);
                var decoder=BitmapDecoder.Create(file,BitmapCreateOptions.DelayCreation|BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.None);
                if(gif?!(decoder is GifBitmapDecoder):!(decoder is PngBitmapDecoder || decoder is JpegBitmapDecoder || decoder is BmpBitmapDecoder))
                {
                    throw new InvalidDataException();
                }
                var frame=decoder.Frames[0];
                int w=frame.PixelWidth,h=frame.PixelHeight;
                if(w<1 || h<1 || (long)w*h>(gif?4194304:64000000)){throw new InvalidDataException();}
                // 按长宽比选一条限制边，避免把竖图放大，也不保留原始大图。
                file.Position=0;
                var output=new BitmapImage();
                output.BeginInit();
                output.StreamSource=file;
                output.CacheOption=BitmapCacheOption.OnLoad;
                output.CreateOptions=BitmapCreateOptions.IgnoreColorProfile;
                if(edge>0)
                {
                    if(w>=h) output.DecodePixelWidth=Math.Min(w,edge);
                    else output.DecodePixelHeight=Math.Min(h,edge);
                }
                else if(w>32*h){output.DecodePixelWidth=Math.Min(8192,w);}
                else{output.DecodePixelHeight=Math.Min(256,h);}
                output.EndInit();
                output.Freeze();
                return output;
            }
        }

        static void CheckGif(Stream data)
        {
            var raw=new byte[13];
            if(data.Length>24*1024*1024 || data.Read(raw,0,raw.Length)!=raw.Length ||
                raw[0]!=71 || raw[1]!=73 || raw[2]!=70 ||
                (long)BitConverter.ToUInt16(raw,6)*BitConverter.ToUInt16(raw,8)>4194304)
                throw new InvalidDataException();
            data.Position=0;
        }

        /// <summary>仅处理当前播放器 sender 的错误 e，终止失败源并保留其他屏幕播放。</summary>
        void VideoFailed(object sender,ExceptionEventArgs e)
        {
            // WPF 的 sender 可能是内部播放状态对象。每个 Motion 只订阅自身的播放器。
            if(player!=null){Fail(e.ErrorException);}
        }

        /// <summary>收到 sender 的打开事件 e 时校验视频尺寸和时长，创建本屏预览并通知布局。</summary>
        void VideoReady(object sender,EventArgs e)
        {
            if(closed || player==null || Failed){return;}
            width=player.NaturalVideoWidth;
            height=player.NaturalVideoHeight;
            if(width<1 || height<1 || !player.HasVideo || !player.NaturalDuration.HasTimeSpan ||
                player.NaturalDuration.TimeSpan<=TimeSpan.Zero)
            {
                Fail(new InvalidDataException());
                return;
            }
            video=new DrawingImage(new VideoDrawing{Player=player,Rect=new Rect(0,0,width,height)});
            Arrange();
            changed();
        }

        /// <summary>在 sender 的结束事件 e 中重置当前时间轴，暂停时不自行恢复。</summary>
        void VideoEnded(object sender,EventArgs e)
        {
            if(closed || player==null || Failed){return;}
            try
            {
                player.Position=TimeSpan.Zero;
                if(!parked) player.Play();
            }
            catch(Exception error){Fail(error);}
        }

        // 校验视频容器头，避免将改名的播放列表交给系统播放器或缩略图处理程序。
        internal static void CheckVideo(string path)
        {
            using(var stream=File.OpenRead(path))
            using(var reader=new BinaryReader(stream))
            {
                uint first=reader.ReadUInt32(),second=reader.ReadUInt32();
                bool wmv=Path.GetExtension(path).Equals(".wmv",StringComparison.OrdinalIgnoreCase);
                if(wmv?(first!=0x75B22630 || second!=0x11CF668E):second!=0x70797466)
                    throw new InvalidDataException();
            }
        }

        /// <summary>按本地文件类型打开静音视频或动图，文件无效时只保留深色底，无参数及返回值。</summary>
        void Open()
        {
            if(path.Length==0){return;}
            try
            {
                if(picture)
                {
                    still=LoadStill(path);
                    width=still.PixelWidth;
                    height=still.PixelHeight;
                    Arrange();
                    changed();
                    return;
                }
                if(!Local(path) || !File.Exists(path)){throw new InvalidDataException();}
                if(Path.GetExtension(path).Equals(".gif",StringComparison.OrdinalIgnoreCase))
                {
                    // 限制源图，动图只在任务栏像素尺寸内复用帧。
                    data=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
                    CheckGif(data);
                    gif=Drawing.Image.FromStream(data,false,false);
                    if(gif.RawFormat.Guid!=ImageFormat.Gif.Guid){throw new InvalidDataException();}
                    width=gif.Width;
                    height=gif.Height;
                    frames=gif.GetFrameCount(FrameDimension.Time);
                    if(frames>1 && Array.IndexOf(gif.PropertyIdList,0x5100)>=0)
                    {
                        delays=gif.GetPropertyItem(0x5100).Value;
                    }
                    Arrange();
                    elapsed.Start();
                    Next(null,EventArgs.Empty);
                    changed();
                    return;
                }
                CheckVideo(path);
                // WPF 关闭文件后仍可能保留原生播放对象，反复新建会积压解码资源和句柄。
                for(int i=available.Count-1;i>=0;i--)
                {
                    var idle=available[i].Target as MediaPlayer;
                    if(idle!=null && !idle.CheckAccess()){continue;}
                    available.RemoveAt(i);
                    if(idle!=null){player=idle;break;}
                }
                if(player==null){player=new MediaPlayer();}
                player.IsMuted=true;
                player.Volume=0;
                player.MediaFailed+=VideoFailed;
                player.MediaOpened+=VideoReady;
                player.MediaEnded+=VideoEnded;
                player.Open(new Uri(path,UriKind.Absolute));
                player.Play();
            }
            catch(Exception error){Fail(error);}
        }

        /// <summary>按每屏实际比例重排媒体。视频由系统合成，拖动位置不会重新解码或重启播放。无参数及返回值。</summary>
        internal void Arrange()
        {
            foreach(var t in targets.Values)
            {
                if(gif!=null && width>0 && height>0)
                {
                    var max=Fit(t.Width,t.Height,width,height,100,0);
                    if(bitmap==null || bitmap.PixelWidth<max.Width || bitmap.PixelHeight<max.Height)
                    {
                        ClearLoop();
                        bitmap=new WriteableBitmap((int)max.Width,(int)max.Height,96,96,PixelFormats.Pbgra32,null);
                    }
                }
            }
            foreach(var t in targets.Values)
            {
                using(var dc=t.Visual.RenderOpen())
                {
                    // 物理像素统一变换到当前显示器的 WPF 单位，整个背景由原生窗口裁切。
                    dc.PushTransform(new MatrixTransform(t.Source.CompositionTarget.TransformFromDevice));
                    Rect rect=Fit(t.Width,t.Height,width,height,picture?profile.PictureScale:profile.Scale,
                        picture?profile.PicturePosition:profile.Position);
                    if(!rect.IsEmpty && !Failed)
                    {
                        if(player!=null){dc.DrawVideo(player,rect);}
                        else if(still!=null){dc.DrawImage(still,rect);}
                        else if(bitmap!=null){dc.DrawImage(bitmap,rect);}
                    }
                    dc.Pop();
                }
            }
        }

        /// <summary>归还小动图已预留的空间。尺寸变化、暂停和退出均可反复调用。</summary>
        void ClearLoop()
        {
            loop=null;
            cacheBytes-=reserved;
            reserved=0;
        }

        /// <summary>把当前帧绘入已锁定的 bitmap。小动图第二轮起复用像素，长动图继续单帧解码。</summary>
        void DrawFrame()
        {
            int length=bitmap.BackBufferStride*bitmap.PixelHeight;
            long cost=(long)frames*(length+32);
            if(loop==null && frames>1 && cost<=CacheLimit-cacheBytes)
            {
                loop=new byte[frames][];
                reserved=cost;
                cacheBytes+=reserved;
            }
            if(loop!=null && loop[frame]!=null)
            {
                Marshal.Copy(loop[frame],0,bitmap.BackBuffer,length);
                return;
            }
            if(frames>1){gif.SelectActiveFrame(FrameDimension.Time,frame);}
            using(var image=new Drawing.Bitmap(bitmap.PixelWidth,bitmap.PixelHeight,bitmap.BackBufferStride,
                System.Drawing.Imaging.PixelFormat.Format32bppPArgb,bitmap.BackBuffer))
            using(var graphics=Drawing.Graphics.FromImage(image))
            {
                graphics.CompositingMode=System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                graphics.DrawImage(gif,0,0,image.Width,image.Height);
            }
            if(loop!=null)
            {
                loop[frame]=new byte[length];
                Marshal.Copy(bitmap.BackBuffer,loop[frame],0,length);
            }
        }

        /// <summary>按 GIF 的百分之一秒帧时长绘制当前帧，sender 和 e 来自界面时钟。最多约 30 帧每秒，无返回值。</summary>
        void Next(object sender,EventArgs e)
        {
            if(closed || parked || gif==null || Failed){return;}
            try
            {
                bitmap.Lock();
                try
                {
                    DrawFrame();
                    bitmap.AddDirtyRect(new Int32Rect(0,0,bitmap.PixelWidth,bitmap.PixelHeight));
                }
                finally {bitmap.Unlock();}
                if(frames>1)
                {
                    // 短帧或机器繁忙时按时间轴跳过过期帧，避免限频后整段动画变慢。
                    long now=elapsed.ElapsedMilliseconds;
                    if(now-nextFrame>500){nextFrame=now;}
                    do
                    {
                        int delay=delays!=null && frame*4+4<=delays.Length?BitConverter.ToInt32(delays,frame*4):10;
                        nextFrame+=delay>0?Math.Min(65535,delay)*10:100;
                        frame=(frame+1)%frames;
                    }while(nextFrame<now+24);
                    clock.Interval=TimeSpan.FromMilliseconds(Math.Max(33,nextFrame-now));
                    clock.Start();
                }
            }
            catch(Exception error){Fail(error);}
        }

        // 全屏暂停保留帧和播放位置。隐藏本进程的绘图目标，恢复由 Place 校验和定位。
        internal bool Suspend(bool pause)
        {
            if(closed || parked==pause) return true;
            parked=pause;
            if(pause)
            {
                clock.Stop();
                ClearLoop();
                elapsed.Stop();
                foreach(var t in targets.Values)
                {
                    // SWP_HIDEWINDOW | NOACTIVATE | NOZORDER | NOMOVE | NOSIZE
                    if(!SetWindowPos(t.Source.Handle,IntPtr.Zero,0,0,0,0,0x0097)) return false;
                }
            }
            try
            {
                if(player!=null)
                {
                    if(pause) player.Pause();
                    else player.Play();
                }
                if(!pause && gif!=null && frames>1)
                {
                    elapsed.Start();
                    clock.Interval=TimeSpan.FromMilliseconds(Math.Max(1,nextFrame-elapsed.ElapsedMilliseconds));
                    clock.Start();
                }
                return true;
            }
            catch(Exception error){Fail(error);return false;}
        }

        /// <summary>记录 error 类型并释放解码器，避免每次桌面检查重试坏文件。无返回值。</summary>
        void Fail(Exception error)
        {
            if(closed || Failed){return;}
            Failed=true;
            TaskbarGuard.Log("media",error);
            Release();
            Arrange();
            changed();
        }

        /// <summary>释放媒体及其文件句柄，保留背景窗口，无参数及返回值。</summary>
        void Release()
        {
            elapsed.Stop();
            ClearLoop();
            clock.Stop();
            if(player!=null)
            {
                var old=player;
                player=null;
                old.MediaFailed-=VideoFailed;
                old.MediaOpened-=VideoReady;
                old.MediaEnded-=VideoEnded;
                // 先切断旧面板的画面引用，再关文件。尚未打开、失败或冻结的对象不移交新会话。
                var drawing=video==null?null:video.Drawing as VideoDrawing;
                bool reuse=!Failed && drawing!=null && !drawing.IsFrozen;
                if(reuse){drawing.Player=null;}
                old.Close();
                if(reuse){available.Add(new WeakReference(old));}
            }
            if(gif!=null){gif.Dispose();gif=null;}
            if(data!=null){data.Dispose();data=null;}
            still=null;
            video=null;
            bitmap=null;
        }

        /// <summary>切换模式和退出时关闭全部播放目标与解码器，无参数及返回值。</summary>
        public void Dispose()
        {
            closed=true;
            Release();
            DetachTargets();
        }
    }
}
