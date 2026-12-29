// 2026/12/29 17:40:26  Xy9peng  侧栏沿纵向识别留白，区域、指针命中像素和恢复校验都使用本屏坐标。
// 2026/12/28 12:52:10  Xy9peng  分段扫描缓存逐屏隔离，原子恢复文件仍由同一个界面线程管理。
// 2026/12/23 14:07:05  Xy9peng  明确分段恢复记录的控制进程，切换时向整条前景提供已核验的圆角边界。
// 2026/12/23 12:50:48  Xy9peng  区分原生分段和整条显示所用的前景窗口。
// 2026/12/23 11:59:50  Xy9peng  只调整内容子窗口的空白区域，原位恢复并兼容旧版父窗口记录。
// 2026/12/23 11:25:50  Xy9peng  先保留仍属原进程的恢复记录，待任务栏枚举恢复后再核对区域。
// 2026/12/23 10:42:09  Xy9peng  启动时核对中断前的分段形状，正常还原后清除记录。
// 2026/12/23 10:33:11  Xy9peng  按每屏实际控件位置裁去任务栏空白，保留图标及系统托盘。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;

namespace ClearBar
{
    internal sealed class Segments
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Bounds
        {
            public int Left,Top,Right,Bottom;
        }

        [DllImport("user32.dll")]
        static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr window,out Bounds rect);
        [DllImport("user32.dll")]
        static extern int GetWindowLong(IntPtr window,int index);
        [DllImport("user32.dll")]
        static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")]
        static extern int GetWindowRgn(IntPtr window,IntPtr region);
        [DllImport("user32.dll")]
        static extern int SetWindowRgn(IntPtr window,IntPtr region,bool redraw);
        [DllImport("gdi32.dll")]
        static extern IntPtr CreateRectRgn(int x,int y,int right,int bottom);
        [DllImport("gdi32.dll")]
        static extern IntPtr CreateRoundRectRgn(int x,int y,int right,int bottom,int cx,int cy);
        [DllImport("gdi32.dll")]
        static extern bool EqualRgn(IntPtr first,IntPtr second);
        [DllImport("gdi32.dll")]
        static extern int CombineRgn(IntPtr dest,IntPtr first,IntPtr second,int mode);
        [DllImport("gdi32.dll")]
        static extern bool DeleteObject(IntPtr region);

        [StructLayout(LayoutKind.Sequential)]
        struct Position
        {
            internal int X,Y;
        }

        [DllImport("user32.dll")]
        static extern bool GetCursorPos(out Position position);
        [DllImport("gdi32.dll")]
        static extern int GetRgnBox(IntPtr region,out Bounds box);
        [DllImport("gdi32.dll")]
        static extern bool PtInRegion(IntPtr region,int x,int y);

        internal sealed class Layout
        {
            internal uint Owner;
            internal IntPtr Content,Front;
            internal bool NoRegion,Square;
            internal int Width,Height,Start,End,SecondStart,SecondEnd;
            internal BarAxes Axes {get{return new BarAxes(Width,Height);}}
            double firstApp=double.MaxValue,lastApp;
            internal bool ValidGaps()
            {
                var axes=Axes;
                int span=axes.Length,depth=axes.Thickness;
                return Start>=depth && End<=span-depth && End>Start && End-Start>=2*depth &&
                    ((SecondStart==0 && SecondEnd==0) ||
                    (SecondStart>=End+2*depth && SecondEnd<=span-depth && SecondEnd>SecondStart &&
                    SecondEnd-SecondStart>=2*depth));
            }

            internal bool ContainsGap(int x)
            {
                return (x>=Start && x<End) || (x>=SecondStart && x<SecondEnd);
            }
            internal bool GapAt(int x,int y)
            {
                return x>=0 && x<Width && y>=0 && y<Height && ContainsGap(Axes.Vertical?y:x);
            }

            internal int Left,Top,PointX=-1,PointY;
            readonly List<Rect> occupied=new List<Rect>();
            bool frame,apps,tray;
            int leftStarts;

            /// <summary>收集相对任务栏的控件边界 box 和类名 name。不读取控件文本，无返回值。</summary>
            internal void Add(string name,Rect box)
            {
                if(box.IsEmpty || box.Width<=0 || box.Height<=0){return;}
                var axes=Axes;
                if(axes.Vertical){box=new Rect(box.Top,box.Left,box.Height,box.Width);}
                if(box.Bottom<=0 || box.Top>=axes.Thickness)
                {
                    return;
                }
                // 只排除覆盖整条任务栏的布局容器。其他未知控件也预留位置，例如硬件监视器。
                if(name=="Taskbar.TaskbarFrameAutomationPeer")
                {
                    frame=box.Left<=1 && box.Right>=axes.Length-1;
                    return;
                }
                if(name=="Windows.UI.Input.InputSite.WindowClass" || box.Right<=0 || box.Left>=axes.Length)
                {
                    return;
                }
                if(name=="StartButton" && box.Left>=-1 && box.Left<axes.Thickness && box.Width<=2*axes.Thickness)leftStarts++;
                if(name=="Taskbar.TaskListButtonAutomationPeer")
                {
                    apps=true;
                    firstApp=Math.Min(firstApp,box.Left);
                    lastApp=Math.Max(lastApp,box.Right);
                }
                tray|=name=="TrayNotifyWnd" || name.StartsWith("SystemTray.",StringComparison.Ordinal);
                occupied.Add(box);
            }

            /// <summary>保留未知控件周围的安全区。仅在原生端确认开始按钮左移后，分别查找应用组两侧空隙。</summary>
            internal bool FindGap(bool separate=false)
            {
                var axes=Axes;
                int depth=axes.Thickness;
                // 变换后再由 UI 自动化确认开始按钮和应用组，避免旧坐标把真实图标裁去。
                if(separate && (leftStarts!=1 || firstApp<depth || lastApp<axes.Length/2-depth))return false;
                if(!frame || !apps || !tray || !axes.Valid())
                {
                    return false;
                }
                occupied.Sort(delegate(Rect a,Rect b){return a.Left.CompareTo(b.Left);});
                Start=End=SecondStart=SecondEnd=0;
                int right=0;
                foreach(Rect box in occupied)
                {
                    // 两侧各留一倍栏厚，容纳相邻按钮动画和下次检查前新开的应用。
                    int left=(int)Math.Floor(box.Left);
                    if(separate && right>=lastApp && left-right>=4*depth && left-right-2*depth>SecondEnd-SecondStart)
                    {
                        SecondStart=right+depth;
                        SecondEnd=left-depth;
                    }
                    else if(right>0 && (!separate || left<=firstApp) && left-right-2*depth>End-Start)
                    {
                        Start=right+depth;
                        End=left-depth;
                    }
                    right=Math.Max(right,(int)Math.Ceiling(box.Right));
                }
                if(End-Start<2*depth)
                {
                    Start=SecondStart;
                    End=SecondEnd;
                    SecondStart=SecondEnd=0;
                }
                return ValidGaps();
            }

            /// <summary>根据 cropped 生成原始矩形或内侧圆角的分段区域，返回需释放或移交系统的句柄。失败返回零。</summary>
            internal IntPtr Region(bool cropped)
            {
                IntPtr full=CreateRectRgn(0,0,Width,Height);
                if(!cropped || full==IntPtr.Zero)
                {
                    return full;
                }
                if(!ValidGaps() || !Cut(full,Start,End) || (SecondStart!=0 && !Cut(full,SecondStart,SecondEnd)))
                {
                    DeleteObject(full);
                    return IntPtr.Zero;
                }
                return full;
            }

            bool Cut(IntPtr full,int start,int end)
            {
                var axes=Axes;
                if(Square)
                {
                    var gap=axes.Slice(start,end);
                    IntPtr blank=CreateRectRgn(gap.Left,gap.Top,gap.Right,gap.Bottom);
                    bool cut=blank!=IntPtr.Zero && CombineRgn(full,full,blank,4)==3;
                    DeleteObject(blank);
                    return cut;
                }
                int diameter=axes.Thickness/2;
                var first=axes.Slice(-diameter,start);
                var last=axes.Slice(end,axes.Length+diameter);
                IntPtr left=CreateRoundRectRgn(first.Left,first.Top,first.Right+1,first.Bottom+1,diameter,diameter);
                IntPtr right=CreateRoundRectRgn(last.Left,last.Top,last.Right+1,last.Bottom+1,diameter,diameter);
                // RGN_OR=2 合并两侧，RGN_AND=1 裁回原始边界。结果必须为复杂区域。
                bool ok=left!=IntPtr.Zero && right!=IntPtr.Zero &&
                    CombineRgn(left,left,right,2)==3 && CombineRgn(full,full,left,1)==3;
                DeleteObject(left);
                DeleteObject(right);
                return ok;
            }
        }

        readonly Probe probe;
        readonly string regions;
        readonly Dictionary<IntPtr,Layout> active=new Dictionary<IntPtr,Layout>();
        string[] recorded;
        readonly int expectedController;
        static readonly int Controller=System.Diagnostics.Process.GetCurrentProcess().Id;

        // 只在界面线程交接已写入的区域，不把未完成的后台扫描当作当前状态。
        internal IReadOnlyDictionary<IntPtr,Layout> Applied { get { return active; } }

        /// <summary>解析本地记录 line，输出待核对的窗口 window 并返回上次形状。无效记录返回空，不访问系统。</summary>
        internal static Layout Decode(string line,out IntPtr window)
        {
            window=IntPtr.Zero;
            string[] fields=line.Split(' ');
            long handle;
            int controller;
            var item=new Layout();
            if((fields.Length!=6 && fields.Length!=9 && fields.Length!=10 && fields.Length!=12) ||
                (fields.Length>=10 && (!int.TryParse(fields[fields.Length-1],out controller) || controller<=0)) ||
                !long.TryParse(fields[0],out handle) || handle<=0 ||
                !uint.TryParse(fields[1],out item.Owner) || item.Owner==0 ||
                !int.TryParse(fields[2],out item.Width) || !int.TryParse(fields[3],out item.Height) ||
                !int.TryParse(fields[4],out item.Start) || !int.TryParse(fields[5],out item.End) ||
                !item.Axes.Valid() ||
                (fields.Length==12 && (!int.TryParse(fields[9],out item.SecondStart) || item.SecondStart==0 ||
                !int.TryParse(fields[10],out item.SecondEnd))) || !item.ValidGaps())
            {
                return null;
            }
            // 六字段是旧版的父窗口记录，只允许撤销。新格式同时记住子窗口、原区域类型和边缘形状。
            if(fields.Length>=9)
            {
                long child;
                if(!long.TryParse(fields[6],out child) || child<=0 || child==handle ||
                    (fields[7]!="0" && fields[7]!="1") || (fields[8]!="0" && fields[8]!="1"))
                {
                    return null;
                }
                item.Content=new IntPtr(child);
                // 上次中断时光标所在的单个输入像素不落盘，首次接管时重新核验。
                item.PointX=-2;
                item.NoRegion=fields[7]=="1";
                item.Square=fields[8]=="1";
            }
            window=new IntPtr(handle);
            return item;
        }

        /// <summary>用 windows 枚举窗口，使用 path 保存分段记录。保护进程传入 expectedController 限定恢复对象，零表示主程序。构造时不读写文件，无返回值。</summary>
        internal Segments(Probe windows=null,string path=null,int expectedController=0)
        {
            this.expectedController=expectedController;
            probe=windows ?? new Probe();
            regions=path ?? Engine.Regions;
        }

        /// <summary>首次更新前读取上次中断记录。无参数，读取失败返回假，保留文件并等待下次重试。</summary>
        bool LoadRegions()
        {
            try
            {
                recorded=File.ReadAllLines(regions);
            }
            catch(FileNotFoundException) { recorded=new string[0]; }
            catch(DirectoryNotFoundException) { recorded=new string[0]; }
            catch(IOException) { return false; }
            catch(UnauthorizedAccessException) { return false; }
            // 六、九字段旧记录仍允许主程序启动时恢复。子进程只撤销精确匹配的本次记录。
            if(expectedController!=0 && recorded.Any(line=>(line.Split(' ').Length!=10 && line.Split(' ').Length!=12) ||
                !line.EndsWith(" "+expectedController,StringComparison.Ordinal)))
            {
                recorded=null;
                return false;
            }
            foreach(string line in recorded)
            {
                IntPtr window;
                Layout item=Decode(line,out window);
                // 桌面正在重建时，任务栏枚举可能暂时为空。这里只收回记录，不依据文件写入窗口。
                // Update 再次检查系统任务栏列表，Change 还会核对原进程、尺寸及当前形状。
                if(item!=null && item.Owner==probe.Owner(window))
                {
                    active[window]=item;
                }
            }
            return true;
        }

        /// <summary>只在实际形状变化时更新恢复记录，不保存窗口内容。无参数，返回是否写入成功。</summary>
        bool SaveRegions()
        {
            var lines=new List<string>();
            foreach(var entry in active)
            {
                var item=entry.Value;
                string record=string.Join(" ",entry.Key.ToInt64(),item.Owner,item.Width,item.Height,item.Start,item.End);
                if(item.Content!=IntPtr.Zero)
                {
                    record+=string.Format(" {0} {1} {2}",item.Content.ToInt64(),item.NoRegion?1:0,item.Square?1:0);
                    if(item.SecondStart!=0){record+=" "+item.SecondStart+" "+item.SecondEnd;}
                    record+=" "+Controller;
                }
                lines.Add(record);
            }
            if(recorded.SequenceEqual(lines))
            {
                return true;
            }
            try
            {
                if(lines.Count==0)
                {
                    File.Delete(regions);
                }
                else
                {
                    Engine.WriteSettings(regions,lines.ToArray());
                }
                recorded=lines.ToArray();
                return true;
            }
            catch(IOException) { return false; }
            catch(UnauthorizedAccessException) { return false; }
        }
        // 缓存仅由单个扫描线程访问。界面线程收到的 Layout 不再修改。
        sealed class Buttons
        {
            internal int Time;
            internal IntPtr Site;
            internal Bounds Bar;
            internal List<Rect> Native;
            internal readonly List<KeyValuePair<string,Rect>> Items=new List<KeyValuePair<string,Rect>>();
        }
        readonly Dictionary<IntPtr,Buttons> cache=new Dictionary<IntPtr,Buttons>();

        /// <summary>读取任务栏 window 除 bridge 外的可见子窗口，按 bounds 转为相对边界。返回布局列表，失败返回空引用，无副作用。</summary>
        static List<Rect> ReadNative(IntPtr window,IntPtr bridge,Bounds bounds)
        {
            var native=new List<Rect>();
            var seen=new HashSet<IntPtr>();
            IntPtr child=IntPtr.Zero;
            while((child=Probe.FindWindowEx(window,child,null,null))!=IntPtr.Zero)
            {
                if(!seen.Add(child))
                {
                    return null;
                }
                if(child==bridge || !IsWindowVisible(child))
                {
                    continue;
                }
                Bounds rect;
                if(!GetWindowRect(child,out rect))
                {
                    return null;
                }
                if(rect.Right>rect.Left && rect.Bottom>rect.Top)
                {
                    native.Add(new Rect(rect.Left-bounds.Left,rect.Top-bounds.Top,rect.Right-rect.Left,rect.Bottom-rect.Top));
                }
            }
            return native;
        }

        /// <summary>在线程池读取各屏物理边界。refresh 强制重查按钮。返回窗口到布局的映射，值为空时不裁剪。只更新内存缓存。</summary>
        internal Dictionary<IntPtr,Layout> Scan(bool refresh,bool separate=false)
        {
            var result=new Dictionary<IntPtr,Layout>();
            IntPtr previous=SetThreadDpiAwarenessContext(new IntPtr(-4));
            if(previous==IntPtr.Zero)
            {
                return result;
            }
            try
            {
                var request=new CacheRequest{AutomationElementMode=AutomationElementMode.None};
                request.Add(AutomationElement.ClassNameProperty);
                if(separate)request.Add(AutomationElement.AutomationIdProperty);
                request.Add(AutomationElement.BoundingRectangleProperty);
                var windows=probe.Read();
                foreach(IntPtr previousWindow in new List<IntPtr>(cache.Keys))
                {
                    if(refresh || separate || !windows.Contains(previousWindow))
                    {
                        cache.Remove(previousWindow);
                    }
                }
                foreach(IntPtr window in windows)
                {
                    result[window]=null;
                    Bounds bounds;
                    // WS_EX_LAYOUTRTL 的区域原点方向不同，暂不裁剪。
                    IntPtr bridge=probe.Content(window);
                    if(bridge==IntPtr.Zero || !IsWindowVisible(window) || (GetWindowLong(window,-20)&0x00400000)!=0 ||
                        !GetWindowRect(window,out bounds))
                    {
                        continue;
                    }
                    var layout=new Layout{Content=bridge,Owner=probe.Owner(window),Left=bounds.Left,Top=bounds.Top,
                        Width=bounds.Right-bounds.Left,Height=bounds.Bottom-bounds.Top};
                    var native=ReadNative(window,bridge,bounds);
                    IntPtr site=Probe.FindWindowEx(bridge,IntPtr.Zero,"Windows.UI.Input.InputSite.WindowClass",null);
                    if(native==null || site==IntPtr.Zero)
                    {
                        cache.Remove(window);
                        continue;
                    }
                    foreach(Rect area in native)
                    {
                        layout.Add("native",area);
                    }
                    try
                    {
                        // 本机新增应用会同步改变 ReBar/WorkerW 的尺寸。位置不变时每五秒复查一次 XAML。
                        Buttons buttons;
                        if(!cache.TryGetValue(window,out buttons) || buttons.Site!=site || !buttons.Bar.Equals(bounds) ||
                            !buttons.Native.SequenceEqual(native) || unchecked(Environment.TickCount-buttons.Time)>=5000)
                        {
                            cache.Remove(window);
                            buttons=new Buttons{Site=site,Native=native,Bar=bounds,Time=Environment.TickCount};
                            var root=AutomationElement.FromHandle(site);
                            using(request.Activate())
                            {
                                foreach(AutomationElement node in root.FindAll(TreeScope.Descendants,System.Windows.Automation.Condition.TrueCondition))
                                {
                                    var rect=node.Cached.BoundingRectangle;
                                    if(!rect.IsEmpty)
                                    {
                                        rect.Offset(-bounds.Left,-bounds.Top);
                                        string name=separate && node.Cached.AutomationId=="StartButton"?"StartButton":node.Cached.ClassName;
                                        buttons.Items.Add(new KeyValuePair<string,Rect>(name,rect));
                                    }
                                }
                            }
                            if(!separate)cache[window]=buttons;
                        }
                        foreach(var item in buttons.Items)
                        {
                            layout.Add(item.Key,item.Value);
                        }
                        if(layout.FindGap(separate))
                        {
                            result[window]=layout;
                        }
                    }
                    catch(ElementNotAvailableException) { continue; }
                    catch(COMException) { continue; }
                    // 单个窗口的自动化提供程序在枚举期间失效，保留其他屏本次扫描结果。
                    catch(InvalidOperationException) { cache.Remove(window); }
                    catch(ArgumentException) { cache.Remove(window); }
                }
                return result;
            }
            finally
            {
                SetThreadDpiAwarenessContext(previous);
            }
        }

        // 2026/12/23 12:11:01  Xy9peng  在指针尖端保留一个原生命中像素，让空白处仍由系统处理右键。
        /// <summary>核对 current 与 layout 对应的标准分段 shape。只接受完全一致或空白内多一个像素，返回是否匹配，无副作用。</summary>
        internal static bool Matches(IntPtr current,IntPtr shape,Layout layout)
        {
            if(EqualRgn(current,shape))
            {
                return true;
            }
            if(layout.Content==IntPtr.Zero)
            {
                return false;
            }
            IntPtr difference=CreateRectRgn(0,0,0,0);
            if(difference==IntPtr.Zero)
            {
                return false;
            }
            try
            {
                Bounds box;
                // RGN_XOR 只容许空白处新增一个输入点，不能放过图标区的缺口或第三方形状。
                return CombineRgn(difference,current,shape,3)==2 && GetRgnBox(difference,out box)==2 &&
                    box.Right==box.Left+1 && box.Bottom==box.Top+1 && layout.GapAt(box.Left,box.Top) && PtInRegion(current,box.Left,box.Top);
            }
            finally
            {
                DeleteObject(difference);
            }
        }

        /// <summary>在当前光标下保留原生内容的输入点，移开即撤销。只调整已经验证的空白，不读取按键或写文件。无参数和返回值。</summary>
        internal void FollowPointer()
        {
            // 区域读写与指针使用同一物理坐标系，避免副屏按主屏缩放重算。
            IntPtr previous=SetThreadDpiAwarenessContext(new IntPtr(-4));
            if(previous==IntPtr.Zero)
            {
                return;
            }
            try
            {
                Position point;
                if(active.Count==0 || !GetCursorPos(out point))
                {
                    return;
                }
                foreach(var pair in active)
                {
                    Layout area=pair.Value;
                    if(area.Content==IntPtr.Zero)
                    {
                        continue;
                    }
                    int x=point.X-area.Left,y=point.Y-area.Top;
                    if(!area.GapAt(x,y))
                    {
                        x=-1;
                        y=0;
                    }
                    if(x==area.PointX && y==area.PointY)
                    {
                        continue;
                    }
                    // 原任务栏接收空白处点击，但 XAML 菜单需要命中内容子窗口。仅保留指针热点。
                    if(probe.Owner(pair.Key)!=area.Owner || probe.Content(pair.Key)!=area.Content || probe.Owner(area.Content)!=area.Owner)
                    {
                        continue;
                    }
                    IntPtr shape=area.Region(true);
                    IntPtr current=CreateRectRgn(0,0,0,0);
                    try
                    {
                        if(shape==IntPtr.Zero || current==IntPtr.Zero || GetWindowRgn(area.Content,current)!=3 ||
                            !Matches(current,shape,area))
                        {
                            continue;
                        }
                        if(x>=0)
                        {
                            IntPtr dot=CreateRectRgn(x,y,x+1,y+1);
                            bool added=dot!=IntPtr.Zero && CombineRgn(shape,shape,dot,2)==3;
                            DeleteObject(dot);
                            if(!added)
                            {
                                continue;
                            }
                        }
                        if(!EqualRgn(current,shape))
                        {
                            if(SetWindowRgn(area.Content,shape,true)==0)
                            {
                                continue;
                            }
                            shape=IntPtr.Zero;
                        }
                        area.PointX=x;
                        area.PointY=y;
                    }
                    finally
                    {
                        DeleteObject(current);
                        if(shape!=IntPtr.Zero)
                        {
                            DeleteObject(shape);
                        }
                    }
                }
            }
            finally
            {
                SetThreadDpiAwarenessContext(previous);
            }
        }

        /// <summary>对任务栏 window 的内容子窗口应用 next，空值表示恢复。校验进程和已写形状，返回是否读回成功。</summary>
        bool Change(IntPtr window,Layout next)
        {
            Layout old;
            active.TryGetValue(window,out old);
            if(old==null && next==null)
            {
                return true;
            }
            uint owner=probe.Owner(window);
            IntPtr child=probe.Content(window);
            IntPtr target=(next ?? old).Content;
            // 旧版只还原父窗口。新写入必须确认内容窗口仍属于本次扫描的任务栏。
            if(next!=null && (target==IntPtr.Zero || target==window || target!=child || owner!=next.Owner))
            {
                return false;
            }
            if(target==IntPtr.Zero)
            {
                target=window;
            }
            else if(child!=target)
            {
                if(probe.Owner(target)==owner)
                {
                    return false;
                }
                active.Remove(window);
                return next==null;
            }
            Bounds bounds,bar;
            if(owner==0 || probe.Owner(target)!=owner || !GetWindowRect(target,out bounds) ||
                (old!=null && old.Owner!=owner))
            {
                return false;
            }
            var full=new Layout{Owner=owner,Width=bounds.Right-bounds.Left,Height=bounds.Bottom-bounds.Top};
            if(next!=null && (!GetWindowRect(window,out bar) || !bounds.Equals(bar) ||
                full.Width!=next.Width || full.Height!=next.Height))
            {
                return false;
            }
            // 只对安全余量以内的微小变化保持旧边界，防止硬件监控数字更新引起闪烁。
            if(next!=null && old!=null && next.Square==old.Square && next.Width==old.Width && next.Height==old.Height &&
                next.SecondStart==old.SecondStart && next.SecondEnd==old.SecondEnd &&
                Math.Abs(next.Start-old.Start)<=next.Axes.Thickness/3 && Math.Abs(next.End-old.End)<=next.Axes.Thickness/3)
            {
                next=old;
            }
            IntPtr current=CreateRectRgn(0,0,0,0);
            IntPtr original=full.Region(false);
            IntPtr last=old==null?IntPtr.Zero:old.Region(true);
            IntPtr desired=next==null?original:next.Region(true);
            try
            {
                if(current==IntPtr.Zero || original==IntPtr.Zero || desired==IntPtr.Zero || (old!=null && last==IntPtr.Zero))
                {
                    return false;
                }
                int kind=GetWindowRgn(target,current);
                if(old!=null && (kind==0 || !Matches(current,last,old)))
                {
                    // 系统已清除区域或其他软件已接管，不覆盖第三方设置。
                    active.Remove(window);
                    old=null;
                    if(next==null)
                    {
                        return true;
                    }
                }
                if(next!=null)
                {
                    if(old==null && kind!=0 && !EqualRgn(current,original))
                    {
                        return false;
                    }
                    next.NoRegion=old==null?kind==0:old.NoRegion;
                    next.Left=bounds.Left;
                    next.Top=bounds.Top;
                    if(old!=null && Matches(current,desired,next))
                    {
                        old.Left=bounds.Left;
                        old.Top=bounds.Top;
                        return true;
                    }
                }
                // 默认无区域时必须用 NULL 还原，固定大小的矩形会影响后续显示器缩放。
                bool clear=next==null && old.NoRegion;
                IntPtr copy=IntPtr.Zero;
                if(!clear)
                {
                    copy=CreateRectRgn(0,0,0,0);
                    if(copy==IntPtr.Zero || CombineRgn(copy,desired,IntPtr.Zero,5)==0)
                    {
                        DeleteObject(copy);
                        return false;
                    }
                }
                if(probe.Owner(target)!=owner || (target!=window && probe.Content(window)!=target) ||
                    SetWindowRgn(target,copy,true)==0)
                {
                    if(copy!=IntPtr.Zero)
                    {
                        DeleteObject(copy);
                    }
                    return false;
                }
                if(next!=null)
                {
                    next.PointX=-1;
                    next.PointY=0;
                    active[window]=next;
                }
                int read=GetWindowRgn(target,current);
                if(probe.Owner(target)!=owner || (clear?read!=0:read==0 || !EqualRgn(current,desired)))
                {
                    return false;
                }
                if(next==null)
                {
                    active.Remove(window);
                }
                return true;
            }
            finally
            {
                DeleteObject(current);
                DeleteObject(original);
                DeleteObject(last);
                if(next!=null)
                {
                    DeleteObject(desired);
                }
            }
        }

        /// <summary>在界面线程应用 scan 中的布局。传空还原所有已改动的窗口。返回成功分段数，failed 返回未恢复的窗口数。</summary>
        internal int Update(Dictionary<IntPtr,Layout> scan,out int failed,IntPtr scope=default(IntPtr))
        {
            failed=0;
            if(recorded==null && !LoadRegions())
            {
                // 记录被占用时禁止覆盖，退出或切换模式时也要明确提示未确认恢复。
                failed=1;
                return 0;
            }
            if(active.Count==0 && scan==null && recorded.Length==0)
            {
                return 0;
            }
            int applied=0;
            IntPtr previous=SetThreadDpiAwarenessContext(new IntPtr(-4));
            if(previous==IntPtr.Zero)
            {
                failed=active.Count;
                return 0;
            }
            try
            {
                var windows=probe.Read();
                foreach(IntPtr window in new List<IntPtr>(active.Keys))
                {
                    if(scope!=IntPtr.Zero && window!=scope){continue;}
                    if(probe.Owner(window)!=active[window].Owner)
                    {
                        active.Remove(window);
                        continue;
                    }
                    // 后台扫描与实际应用之间也可能丢失枚举结果，保留记录到下轮。
                    if(!windows.Contains(window))
                    {
                        failed++;
                        continue;
                    }
                    if(scan==null || !scan.ContainsKey(window) || scan[window]==null ||
                        active[window].Content!=scan[window].Content)
                    {
                        if(!Change(window,null))
                        {
                            failed++;
                        }
                    }
                }
                if(scan!=null)
                {
                    foreach(IntPtr window in windows)
                    {
                        if(scope!=IntPtr.Zero && window!=scope){continue;}
                        Layout layout;
                        Layout previousLayout;
                        if(scan.TryGetValue(window,out layout) && layout!=null &&
                            (!active.TryGetValue(window,out previousLayout) || previousLayout.Content==layout.Content) && Change(window,layout))
                        {
                            // 材质使用核验后的实际边界，避免扫描结果与抗抖后留下的区域错位。
                            scan[window]=active[window];
                            applied++;
                        }
                        else
                        {
                            // 这轮提交时布局已过期，及时撤回该屏的旧剪裁。新发现的任务栏也计入总数。
                            if(layout!=null && active.TryGetValue(window,out previousLayout) &&
                                previousLayout.Content==layout.Content && !Change(window,null)) failed++;
                            scan[window]=null;
                        }
                    }
                }
                if(!SaveRegions() && active.Count>0)
                {
                    // 无法保证下次接管时撤销本轮分段，避免遗留不可识别的裁剪区域。
                    foreach(IntPtr window in new List<IntPtr>(active.Keys))
                    {
                        if(!windows.Contains(window) || !Change(window,null))
                        {
                            failed++;
                        }
                    }
                    return 0;
                }
                return applied;
            }
            finally
            {
                SetThreadDpiAwarenessContext(previous);
            }
        }
    }
}
