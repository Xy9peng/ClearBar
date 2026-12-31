// 2026/12/30 15:17:00  Xy9peng  托盘默认可见，显式隐藏时才追加设置，保留旧版媒体及来源字段。
// 2026/12/30 14:35:00  Xy9peng  新增液态玻璃软件主题，原两项偏好保留原位，玻璃面板单独记忆透明度。
// 2026/12/29 16:10:09  Xy9peng  系统图标与任务栏文字分别使用当前屏幕的三档颜色。
// 2026/12/29 14:17:08  Xy9peng  保留面板偏好的旧位置。开启的旧样式迁移为拟态，其余使用简洁。
// 2026/12/28 13:48:05  Xy9peng  停用日期触发主题，保留旧配置槽位和用户解锁的选择。
// 2026/12/28 12:52:10  Xy9peng  统一设置沿用旧格式，逐屏配置附加到历史之后，发送更新时不涉及任何设备路径。
// 2026/12/24 14:09:53  Xy9peng  保存深色、独立媒体底色、文字、玻璃界面和诊断偏好，保留旧配置索引。
// 2026/12/24 11:52:13  Xy9peng  按分钟保存版本检查频率，兼容旧配置。
// 2026/12/24 10:08:00  Xy9peng  增量保存图片布局、磨砂着色、分段、公告与已解锁主题，不迁移旧版自启。
// 2026/12/23 17:57:18  Xy9peng  保留前四行配置，扩展语言、媒体位置、大小及通知选择。
// 2026/12/23 16:27:55  Xy9peng  偏好第四行记录异常重启开关，兼容旧版配置。
// 2026/12/23 12:50:48  Xy9peng  统一整条效果的托盘名称。
// 2026/12/23 12:11:01  Xy9peng  面板、托盘统一注明 XAML 任务栏的局部效果。
// 2026/12/23 11:25:50  Xy9peng  原子写入使用目标所在目录，隔离测试恢复记录与用户偏好。
// 2026/12/23 10:33:11  Xy9peng  增加分段透明选项，保留原三种外观的偏好编号。
// 2026/12/23 10:18:56  Xy9peng  打包版本不编译便携版的自启注册表逻辑。
// 2026/12/23 09:53:15  Xy9peng  使用独立本地偏好，直接构造窗口色值，不再加载外部渲染程序。
using System;
using System.IO;

namespace ClearBar
{
    // 0、1 保留原偏好和下拉顺序。面板外观与任务栏材质、节日背景分别保存。
    internal enum PanelLook { Simple, Soft, Liquid }

    internal static class Engine
    {
        static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ClearBar");
        static readonly string Preferences=Path.Combine(Root,"appearance.txt");
        internal static readonly string Regions=Path.Combine(Root,"segments.txt");
        // 2026/12/29 14:53:04  Xy9peng  简洁和拟态的滑块各记一项，保留旧版透明度所在行。
        public static int PanelTransparency=55;
        internal static int PanelDepth=50;
        const string DepthPrefix="panel-depth-v1|";
        // 2026/12/29 17:20:05  Xy9peng  默认允许面板硬件加速，只在用户关闭时追加偏好，旧版字段不移位。
        const string SoftwareFlag="panel-gpu-v1|0";
        internal static bool HardwareAcceleration=true;
        const string HiddenTrayFlag="hide-tray-v1|1";
        internal static bool HideTrayIcon;
        internal static bool RestartOnCrash=true;
        internal const int Split=3,Motion=4,Picture=5,Liquid=6,Gaussian=7;
        internal static bool Optical(int style){return style==Liquid || style==Gaussian;}
        internal static readonly string[] Modes={"Clear","Acrylic","Dark","Split","Motion","Picture","Liquid","Gaussian"};
        internal static DisplayMap Displays=new DisplayMap();
        internal static DisplayProfile Editing=Displays.Shared;
        internal static int BarTransparency {get{return Editing.BarTransparency;} set{Editing.BarTransparency=value;}}
        internal static int Position {get{return Editing.Position;} set{Editing.Position=value;}}
        internal static int Scale {get{return Editing.Scale;} set{Editing.Scale=value;}}
        internal static int PicturePosition {get{return Editing.PicturePosition;} set{Editing.PicturePosition=value;}}
        internal static int PictureScale {get{return Editing.PictureScale;} set{Editing.PictureScale=value;}}
        internal static int LetterMode {get{return Editing.LetterMode;} set{Editing.LetterMode=value;}}
        internal static int IconMode {get{return Editing.IconMode;} set{Editing.IconMode=value;}}
        internal static uint Tint {get{return Editing.Tint;} set{Editing.Tint=value;}}
        internal static uint DarkTint {get{return Editing.DarkTint;} set{Editing.DarkTint=value;}}
        internal static bool AutoAcrylic {get{return Editing.AutoAcrylic;} set{Editing.AutoAcrylic=value;}}
        internal static bool MotionGlass {get{return Editing.MotionGlass;} set{Editing.MotionGlass=value;}}
        internal static bool PictureGlass {get{return Editing.PictureGlass;} set{Editing.PictureGlass=value;}}
        internal static bool SplitGlass {get{return Editing.SplitGlass;} set{Editing.SplitGlass=value;}}
        internal static string MediaPath {get{return Editing.MediaPath;} set{Editing.MediaPath=value;}}
        internal static string PicturePath {get{return Editing.PicturePath;} set{Editing.PicturePath=value;}}
        internal static readonly MediaHistory RecentMedia=new MediaHistory();
        internal const uint DefaultTint=0x21354D;
        // 只记住用户选择的常规样式和全屏策略，运行时的临时切换不写入常规样式。
        internal static FullscreenAction Fullscreen;
        // 按首页的常规模式索引。临时显示的样式不会再次触发其他模式的规则。
        static int[] maximizedStyles {get{return Editing.Targets;}}
        internal static int MaximizedFor(int normal){return maximizedStyles[normal];}
        internal static void SetMaximized(int normal,int target)
        {
            maximizedStyles[normal]=target>=0 && target<Modes.Length?target:-1;
        }
        internal static bool WatchWindows(int normal)
        {
            int target=MaximizedFor(normal);
            return Fullscreen!=FullscreenAction.Keep || (target>=0 && target!=normal);
        }
        internal static string MediaFile(int mode){return mode==Picture?PicturePath:MediaPath;}
        internal static void SelectMedia(int mode,string path)
        {
            if(!IsMedia(mode) || !RecentMedia.Remember(path,mode==Picture)) return;
            if(mode==Picture) PicturePath=path; else MediaPath=path;
        }

        // 仅移除路径。只有移除当前项才需要释放对应的渲染器。
        internal static bool ForgetMedia(int mode,string path)
        {
            if(!IsMedia(mode)) return false;
            RecentMedia.Remove(path,mode==Picture);
            if(!string.Equals(MediaFile(mode),path,StringComparison.OrdinalIgnoreCase)) return false;
            if(mode==Picture) PicturePath=""; else MediaPath="";
            return true;
        }
        internal static bool Notices;
        internal static readonly int[] Intervals={10,30,120,360,1440};
        internal static int ReleaseMinutes=360;
        internal static DeliveryMode Source;
        internal static int Theme,Unlocked;
        internal static bool PictureSelected;
        internal static string CurrentPath { get {return PictureSelected?PicturePath:MediaPath;} }
        internal static int CurrentScale { get {return PictureSelected?PictureScale:Scale;} }
        internal static int CurrentPosition { get {return PictureSelected?PicturePosition:Position;} }

        /// <summary>判断 style 是否使用同一套媒体布局，返回判断结果，不改变选择。</summary>
        internal static bool IsMedia(int style)
        {
            return style==Motion || style==Picture;
        }
        internal static bool Notifications;
        internal const uint DefaultDark=0x18283D;
        internal static bool NativePreferred=true;
        internal static PanelLook Look;
        internal static bool SoftTheme { get { return Look==PanelLook.Soft; } }
        internal static int GlassTransparency=55;
        const string GlassPrefix="panel-glass-v1|";

        /// <summary>按面板主题 look 返回独立保存的滑块值，不改变当前外观。</summary>
        internal static int PanelLevel(PanelLook look)
        {
            return look==PanelLook.Soft?PanelDepth:look==PanelLook.Liquid?GlassTransparency:PanelTransparency;
        }
        internal static volatile bool Logging=true;
        internal static readonly int[] Retention={1,7,30};
        internal static int KeepDays=7;

        /// <summary>按模式 style 返回实际底色模式，图片与动画独立保存，分段可见区域共用所选材质。无副作用。</summary>
        internal static int Material(int style)
        {
            return Editing.Material(style);
        }
        internal static readonly string NoticeState=Path.Combine(Root,"notifications.txt");

        /// <summary>从偏好 lines 的 index 行读取百分比。小于 minimum 或大于 100 时返回 fallback，不改动原值。</summary>
        static int Percent(string[] lines,int index,int minimum,int fallback)
        {
            int value;
            return lines.Length>index && int.TryParse(lines[index],out value) && value>=minimum && value<=100?value:fallback;
        }
        /// <summary>校验 lines 中的透明度、样式和重启开关，更新偏好并返回样式索引。旧版没有第四行时保留自动重启。</summary>
        internal static int Decode(string[] lines)
        {
            Displays=new DisplayMap();
            Editing=Displays.Shared;
            SplitGlass=lines.Length>14 && lines[14]=="1";
            Displays.Read(lines);
            int panel,bar,style;
            RestartOnCrash=lines.Length<4 || lines[3]=="1";
            Locale.Index=Locale.Detect(lines.Length>4?lines[4]:System.Globalization.CultureInfo.CurrentUICulture.Name);
            MediaPath=lines.Length>5?lines[5]:"";
            Position=Percent(lines,6,0,50);
            Scale=Percent(lines,7,5,100);
            Notifications=lines.Length<9 || lines[8]=="1";
            // 无渲染偏好的首次安装优先使用系统 XAML，明确关闭的旧配置保持不变。
            NativePreferred=lines.Length<10 || lines[9]=="1";
            // 旧配置保留前十行。公告继承原总开关，单独关闭更新后仍可保留公告。
            PicturePath=lines.Length>10?lines[10]:"";
            RecentMedia.Read(lines,MediaPath,PicturePath);
            // 追加到媒体列表尾部，旧版忽略未知行。地区只在请求时从本机读取。
            string last=lines.Length>32?lines[lines.Length-1]:"";
            Source=last=="delivery-v1|cloud"?DeliveryMode.PreferCloud:
                last=="delivery-v1|github"?DeliveryMode.GitHub:DeliveryMode.Auto;
            PicturePosition=Percent(lines,11,0,50);
            PictureScale=Percent(lines,12,5,100);
            if(lines.Length<=13 || lines[13].Length!=6 || !uint.TryParse(lines[13],
                System.Globalization.NumberStyles.AllowHexSpecifier,System.Globalization.CultureInfo.InvariantCulture,out Editing.Tint))
            {
                Tint=DefaultTint;
            }
            Notices=lines.Length<=15?Notifications:lines[15]=="1";
            int minutes;
            ReleaseMinutes=lines.Length>18 && int.TryParse(lines[18],out minutes) && Array.IndexOf(Intervals,minutes)>=0?minutes:360;
            Unlocked=Percent(lines,16,0,0)&3;
            Theme=Percent(lines,17,0,0);
            if(Theme>2 || (Unlocked&Theme)==0){Theme=0;}
            // 旧格式第 19 项仅对当年的节日生效，不提升为永久解锁。
            if(lines.Length<=20 || lines[20].Length!=6 || !uint.TryParse(lines[20],
                System.Globalization.NumberStyles.AllowHexSpecifier,System.Globalization.CultureInfo.InvariantCulture,out Editing.DarkTint))
            {
                DarkTint=DefaultDark;
            }
            MotionGlass=lines.Length>21 && lines[21]=="1";
            PictureGlass=lines.Length>22 && lines[22]=="1";
            LetterMode=Percent(lines,23,0,0);
            if(LetterMode>2){LetterMode=0;}
            string look=lines.Length>24?lines[24]:"";
            Look=look=="2"?PanelLook.Liquid:look=="1"?PanelLook.Soft:PanelLook.Simple;
            GlassTransparency=55;
            PanelDepth=50;
            HideTrayIcon=lines.Length>32 && Array.IndexOf(lines,HiddenTrayFlag,32)>=0;
            HardwareAcceleration=lines.Length<=32 || Array.IndexOf(lines,SoftwareFlag,32)<0;
            // 从扩展区读取，忽略未知或损坏的值，媒体和屏幕记录仍在原位置。
            for(int n=32;n<lines.Length;n++)
            {
                string prefix=lines[n].StartsWith(DepthPrefix,StringComparison.Ordinal)?DepthPrefix:
                    lines[n].StartsWith(GlassPrefix,StringComparison.Ordinal)?GlassPrefix:null;
                int value;
                if(prefix!=null && int.TryParse(lines[n].Substring(prefix.Length),out value) && value>=0 && value<=100)
                {
                    if(prefix==DepthPrefix){PanelDepth=value;}
                    else{GlassTransparency=value;}
                }
            }
            Logging=lines.Length<26 || lines[25]=="1";
            int days=Percent(lines,26,1,7);
            KeepDays=Array.IndexOf(Retention,days)<0?7:days;
            // 仅显式启用无着色磨砂。旧版默认色、手动配色及透明度均保持原样。
            AutoAcrylic=lines.Length>27 && lines[27]=="1";
            Fullscreen=lines.Length>28 && lines[28]=="1"?FullscreenAction.Pause:
                lines.Length>28 && lines[28]=="2"?FullscreenAction.Stop:FullscreenAction.Keep;
            // 早期 .12 只有一个全局目标，首次读取时继承到六种模式。新版逐项容错。
            string[] targets=lines.Length>30?lines[30].Split(','):null;
            for(int mode=0;mode<Modes.Length;mode++)
            {
                string value=targets==null?(mode<Liquid && lines.Length>29?lines[29]:null):
                    (mode<targets.Length?targets[mode]:null);
                int target;
                SetMaximized(mode,int.TryParse(value,out target) && (targets!=null || target<Liquid)?target:-1);
            }
            PictureSelected=false;
            PanelTransparency=55;
            BarTransparency=60;
            if(lines.Length>=2 && int.TryParse(lines[0],out panel) && int.TryParse(lines[1],out bar)
                && panel>=0 && panel<=100 && bar>=0 && bar<=100)
            {
                PanelTransparency=panel;
                BarTransparency=bar;
            }
            if(lines.Length>=3 && int.TryParse(lines[2],out style) && style>=0 && style<Modes.Length)
            {
                PictureSelected=style==Picture;
                Editing.Normal=style;
                return style;
            }
            return 0;
        }

        // 故障窗口不运行完整的偏好、媒体或显示器解析。无法确认原设置时不读取历史。
        internal static void ReadReportPreferences()
        {
            Logging=false;
            if(!File.Exists(Preferences))return;
            var file=new FileInfo(Preferences);
            if(file.Length>1024*1024 || (file.Attributes&FileAttributes.ReparsePoint)!=0)return;
            using(var stream=new StreamReader(Preferences))
            {
                var lines=new string[27];
                for(int i=0;i<lines.Length;i++)lines[i]=stream.ReadLine();
                if(lines[4]!=null)Locale.Index=Locale.Detect(lines[4]);
                int days;
                KeepDays=int.TryParse(lines[26],out days) && Array.IndexOf(Retention,days)>=0?days:7;
                Logging=lines[25]=="1";
                if(Logging)Diagnostics.BindLog();
            }
        }

        /// <summary>读取本机偏好，返回上次选中的外观并恢复两个滑块。无参数。</summary>
        internal static string ReadFormat="New";
        public static int ReadStyle()
        {
            var lines=File.Exists(Preferences)?File.ReadAllLines(Preferences):new string[0];
            ReadFormat=lines.Length==0?"New":lines.Length<32?"Legacy":"Read";
            return Decode(lines);
        }

        /// <summary>保存样式索引 i、透明度和重启设置 restartOnCrash。写入成功后更新内存，不改变登录设置，无返回值。</summary>
        public static void Save(int i,bool restartOnCrash)
        {
            Editing.Normal=i;
            WriteSettings(Preferences,Encode(Displays.Shared.Normal,restartOnCrash));
            RestartOnCrash=restartOnCrash;
        }

        internal static string[] Encode(int i,bool restartOnCrash)
        {
            var profile=Displays.Shared;
            var fields=new[]{PanelTransparency.ToString(),profile.BarTransparency.ToString(),i.ToString(),restartOnCrash?"1":"0",
                Locale.Codes[Locale.Index],profile.MediaPath,profile.Position.ToString(),profile.Scale.ToString(),Notifications?"1":"0",
                NativePreferred?"1":"0",profile.PicturePath,profile.PicturePosition.ToString(),profile.PictureScale.ToString(),profile.Tint.ToString("X6"),
                profile.SplitGlass?"1":"0",Notices?"1":"0",Unlocked.ToString(),Theme.ToString(),ReleaseMinutes.ToString(),"0",
                profile.DarkTint.ToString("X6"),profile.MotionGlass?"1":"0",profile.PictureGlass?"1":"0",profile.LetterMode.ToString(),
                ((int)Look).ToString(System.Globalization.CultureInfo.InvariantCulture),Logging?"1":"0",KeepDays.ToString(),profile.AutoAcrylic?"1":"0",
                // 旧候选版仍可读回最后一次常规模式对应的选择。
                ((int)Fullscreen).ToString(),profile.Targets[i].ToString(),string.Join(",",profile.Targets)};
            string[] lines=RecentMedia.Append(fields,profile.MediaPath,profile.PicturePath);
            lines=Displays.Append(lines);
            // 只追加非默认值，并让来源选择始终是最后一行，兼容旧版本读取。
            if(PanelDepth!=50)
            {
                Array.Resize(ref lines,lines.Length+1);
                lines[lines.Length-1]=DepthPrefix+PanelDepth.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            if(GlassTransparency!=55)
            {
                Array.Resize(ref lines,lines.Length+1);
                lines[lines.Length-1]=GlassPrefix+GlassTransparency.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            if(!HardwareAcceleration)
            {
                Array.Resize(ref lines,lines.Length+1);
                lines[lines.Length-1]=SoftwareFlag;
            }
            if(HideTrayIcon)
            {
                Array.Resize(ref lines,lines.Length+1);
                lines[lines.Length-1]=HiddenTrayFlag;
            }
            if(Source!=DeliveryMode.Auto)
            {
                Array.Resize(ref lines,lines.Length+1);
                lines[lines.Length-1]=Source==DeliveryMode.PreferCloud?"delivery-v1|cloud":"delivery-v1|github";
            }
            return lines;
        }

        /// <summary>在澄栏目录内原子写入 path 的各行 lines。写入失败清理本次临时文件，无返回值。</summary>
        internal static void WriteSettings(string path,string[] lines)
        {
            string directory=Path.GetDirectoryName(path);
            Directory.CreateDirectory(directory);
            string temp=Path.Combine(directory,Guid.NewGuid().ToString("N")+".tmp");
            try
            {
                File.WriteAllLines(temp,lines);
                if(File.Exists(path))
                {
                    File.Replace(temp,path,null);
                }
                else
                {
                    File.Move(temp,path);
                }
            }
            finally
            {
                if(File.Exists(temp))
                {
                    File.Delete(temp);
                }
            }
        }

        /// <summary>按索引 i 返回 Windows 窗口的 AABBGGRR 色值。无副作用。</summary>
        public static uint ColorValue(int i)
        {
            return Editing.ColorValue(i);
        }
    }
}
