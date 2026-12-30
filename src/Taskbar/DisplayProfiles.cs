// 2026/12/30 16:07:00  Xy9peng  输入法和托盘箭头独立按屏保存。旧配置缺少项时沿用系统原色。
// 2026/12/29 16:10:09  Xy9peng  系统图标独立按屏保存，旧配置默认保留系统颜色。
// 2026/12/28 13:50:23  Xy9peng  按 Windows 活动桌面源定位和缩放屏幕，复制组与独立设备分开记忆。
// 2026/12/28 12:52:10  Xy9peng  保存统一与逐屏外观，按显示器接口身份绑定，不记录设备名或位置。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Forms=System.Windows.Forms;

namespace ClearBar
{
    internal sealed class DisplayProfile
    {
        internal int Normal,BarTransparency=60,Position=50,Scale=100,PicturePosition=50,PictureScale=100,LetterMode;
        internal int IconMode,InputMode,ArrowMode;
        internal bool HasTrayColors {get{return InputMode!=0 || ArrowMode!=0;}}
        internal bool HasForeground {get{return LetterMode!=0 || IconMode!=0 || HasTrayColors;}}
        internal bool FollowOverflow,FollowMenu;
        internal int FlyoutFlags {get{return (FollowOverflow?1:0)|(FollowMenu?2:0);}}
        internal StartOptions Start=StartOptions.Off;
        internal string MediaPath="",PicturePath="";
        internal uint Tint=Engine.DefaultTint,DarkTint=Engine.DefaultDark;
        internal bool AutoAcrylic,MotionGlass,PictureGlass;
        internal int SplitMaterial;
        internal bool SplitGlass {get{return SplitMaterial!=0;} set{SplitMaterial=value?1:0;}}
        internal static readonly int[] SplitChoices={0,1,Engine.Liquid,Engine.Gaussian};
        internal int SplitIndex
        {
            get{return Array.IndexOf(SplitChoices,SplitMaterial);}
            set{if(value>=0 && value<SplitChoices.Length) SplitMaterial=SplitChoices[value];}
        }
        internal string[] Removed=new string[2];
        internal int[] Targets=Array.ConvertAll(Engine.Modes,mode=>-1);

        /// <summary>复制当前外观和各模式规则，返回可独立编辑的副本，不复制媒体文件。</summary>
        internal DisplayProfile Copy()
        {
            var copy=(DisplayProfile)MemberwiseClone();
            copy.Removed=new string[2];
            copy.Targets=(int[])Targets.Clone();
            return copy;
        }

        /// <summary>返回 mode 对应的本地路径，不打开文件。</summary>
        internal string MediaFile(int mode){return mode==Engine.Picture?PicturePath:MediaPath;}

        /// <summary>返回 style 对应的基底，不影响当前编辑目标。</summary>
        internal int Material(int style)
        {
            if(style==Engine.Motion){return MotionGlass?1:0;}
            if(style==Engine.Picture){return PictureGlass?1:0;}
            if(style==Engine.Split){return SplitMaterial;}
            return style;
        }

        /// <summary>返回 style 对应的窗口色值，不依赖面板选择。</summary>
        internal uint ColorValue(int style)
        {
            if(Engine.IsMedia(style)){style=Material(style);}
            if(Engine.Optical(style) || style==0 || style==Engine.Split || (style==1 && AutoAcrylic)){return 0;}
            uint rgb=style==2?DarkTint:Tint;
            uint alpha=style==2?255u:(uint)((255*(100-BarTransparency)+50)/100);
            return (alpha<<24)|((rgb&255)<<16)|(rgb&0xff00)|(rgb>>16);
        }

        /// <summary>把 key 对应的设置编码为单行。路径仅存在本机偏好，竖线不能出现在 Windows 文件名中。</summary>
        internal string Encode(string key)
        {
            int flags=(AutoAcrylic?1:0)|(SplitGlass?2:0)|(MotionGlass?4:0)|(PictureGlass?8:0);
            return string.Join("|","screen-v1",key,Normal,BarTransparency,Position,Scale,PicturePosition,PictureScale,
                LetterMode,Tint,DarkTint,flags,string.Join(",",Targets),MediaPath,PicturePath);
        }

        /// <summary>验证 parts 的范围与路径，返回外观或空值。损坏的一屏不影响其他屏幕。</summary>
        internal static DisplayProfile Parse(string[] parts)
        {
            if(parts.Length!=15 || parts[0]!="screen-v1" || !DisplayMap.ValidKey(parts[1])){return null;}
            int[] values=new int[10];
            int[] max={Engine.Modes.Length-1,100,100,100,100,100,2,0xFFFFFF,0xFFFFFF,15};
            for(int i=0;i<values.Length;i++)
            {
                if(!int.TryParse(parts[i+2],NumberStyles.None,CultureInfo.InvariantCulture,out values[i]) || values[i]>max[i])
                {
                    return null;
                }
            }
            if(values[3]<5 || values[5]<5 || (parts[13]!="" && !Motion.SupportedPath(parts[13],false)) ||
                (parts[14]!="" && !Motion.SupportedPath(parts[14],true))){return null;}
            var result=new DisplayProfile{Normal=values[0],BarTransparency=values[1],Position=values[2],Scale=values[3],
                PicturePosition=values[4],PictureScale=values[5],LetterMode=values[6],Tint=(uint)values[7],DarkTint=(uint)values[8],
                AutoAcrylic=(values[9]&1)!=0,SplitGlass=(values[9]&2)!=0,MotionGlass=(values[9]&4)!=0,PictureGlass=(values[9]&8)!=0,
                MediaPath=parts[13],PicturePath=parts[14]};
            string[] rules=parts[12].Split(',');
            for(int i=0;i<rules.Length && i<result.Targets.Length;i++)
            {
                int target;
                if(int.TryParse(rules[i],out target) && target>=0 && target<Engine.Modes.Length){result.Targets[i]=target;}
            }
            return result;
        }
    }

    internal sealed class DisplayMap
    {
        internal readonly DisplayProfile Shared=new DisplayProfile();
        readonly Dictionary<string,DisplayProfile> saved=new Dictionary<string,DisplayProfile>();
        internal bool Independent;
        internal string Selected="";

        /// <summary>判断 key 是否为本机生成的完整摘要，无副作用。</summary>
        internal static bool ValidKey(string key)
        {
            if(key==null || key.Length!=64){return false;}
            foreach(char c in key){if(!Uri.IsHexDigit(c)){return false;}}
            return true;
        }

        /// <summary>按 key 查找外观。首次启用独立设置时继承统一值，身份不明时不写入任何已有设置。</summary>
        internal DisplayProfile Resolve(string key)
        {
            if(!Independent){return Shared;}
            if(!ValidKey(key)){return Shared.Copy();}
            DisplayProfile profile;
            if(!saved.TryGetValue(key,out profile)){saved.Add(key,profile=Shared.Copy());}
            return profile;
        }

        /// <summary>读取 lines 的扩展部分，不改动旧版字段或脱离连接的屏幕记录。</summary>
        internal void Read(string[] lines)
        {
            for(int i=32;i<lines.Length;i++)
            {
                if(lines[i].StartsWith("displays-v1|",StringComparison.Ordinal))
                {
                    string[] state=lines[i].Split('|');
                    if(state.Length!=3){continue;}
                    Independent=state[1]=="1";
                    Selected=ValidKey(state[2])?state[2]:"";
                }
                else if(lines[i].StartsWith("split-material-v1|",StringComparison.Ordinal))
                {
                    // 原来的磨砂开关仍供 .15 读取。扩展值无效时保持旧版行为。
                    string[] fields=lines[i].Split('|');
                    DisplayProfile p;
                    if(fields.Length!=3 || (fields[2]!="6" && fields[2]!="7"))continue;
                    if(fields[1]=="shared")p=Shared;
                    else if(!saved.TryGetValue(fields[1],out p))continue;
                    if(p.SplitGlass)p.SplitMaterial=fields[2]=="6"?Engine.Liquid:Engine.Gaussian;
                }
                else if(lines[i].StartsWith("flyouts-v1|",StringComparison.Ordinal))
                {
                    string[] fields=lines[i].Split('|');
                    DisplayProfile profile;
                    if(fields.Length!=3 || (fields[2]!="1" && fields[2]!="2" && fields[2]!="3"))continue;
                    if(fields[1]=="shared")profile=Shared;
                    else if(!saved.TryGetValue(fields[1],out profile))continue;
                    profile.FollowOverflow=fields[2]!="2";
                    profile.FollowMenu=fields[2]!="1";
                }
                else if(lines[i].StartsWith("system-icons-v1|",StringComparison.Ordinal))
                {
                    // 只关联已知屏幕。旧的 screen-v1 行和文字颜色字段不变。
                    string[] fields=lines[i].Split('|');
                    DisplayProfile profile;
                    if(fields.Length!=3 || (fields[2]!="1" && fields[2]!="2")){continue;}
                    if(fields[1]=="shared"){profile=Shared;}
                    else if(!saved.TryGetValue(fields[1],out profile)){continue;}
                    profile.IconMode=fields[2]=="1"?1:2;
                }
                else if(lines[i].StartsWith("tray-colors-v1|",StringComparison.Ordinal))
                {
                    string[] fields=lines[i].Split('|');
                    if(fields.Length!=4 || fields[2].Length!=1 || fields[3].Length!=1 ||
                        fields[2][0]<'0' || fields[2][0]>'2' || fields[3][0]<'0' || fields[3][0]>'2')continue;
                    DisplayProfile profile;
                    if(fields[1]=="shared")profile=Shared;
                    else if(!saved.TryGetValue(fields[1],out profile))continue;
                    profile.InputMode=fields[2][0]-'0';
                    profile.ArrowMode=fields[3][0]-'0';
                }
                else if(lines[i].StartsWith("start-v1|",StringComparison.Ordinal))
                {
                    string[] fields=lines[i].Split('|');
                    DisplayProfile profile;
                    if(fields[1]=="shared") Shared.Start=StartOptions.Parse(fields);
                    else if(saved.TryGetValue(fields[1],out profile)) profile.Start=StartOptions.Parse(fields);
                }
                else if(lines[i].StartsWith("screen-v1|",StringComparison.Ordinal))
                {
                    string[] parts=lines[i].Split('|');
                    var item=DisplayProfile.Parse(parts);
                    if(item!=null){saved[parts[1]]=item;}
                }
            }
        }

        /// <summary>在 lines 的历史记录后追加逐屏外观并返回，保留旧版可读的统一设置。</summary>
        internal string[] Append(string[] lines)
        {
            if(!Independent && saved.Count==0 && Shared.IconMode==0 && !Shared.HasTrayColors && Shared.FlyoutFlags==0 && Shared.Start==StartOptions.Off &&
                !Engine.Optical(Shared.SplitMaterial)){return lines;}
            var result=new List<string>(lines);
            result.Add("displays-v1|"+(Independent?"1":"0")+"|"+Selected);
            if(Engine.Optical(Shared.SplitMaterial))result.Add("split-material-v1|shared|"+Shared.SplitMaterial);
            if(Shared.IconMode!=0){result.Add("system-icons-v1|shared|"+Shared.IconMode);}
            if(Shared.HasTrayColors)result.Add("tray-colors-v1|shared|"+Shared.InputMode+"|"+Shared.ArrowMode);
            if(Shared.FlyoutFlags!=0)result.Add("flyouts-v1|shared|"+Shared.FlyoutFlags);
            if(Shared.Start!=StartOptions.Off)result.Add(Shared.Start.Encode("shared"));
            foreach(var entry in saved)
            {
                result.Add(entry.Value.Encode(entry.Key));
                if(Engine.Optical(entry.Value.SplitMaterial))result.Add("split-material-v1|"+entry.Key+"|"+entry.Value.SplitMaterial);
                if(entry.Value.IconMode!=0){result.Add("system-icons-v1|"+entry.Key+"|"+entry.Value.IconMode);}
                if(entry.Value.HasTrayColors)result.Add("tray-colors-v1|"+entry.Key+"|"+entry.Value.InputMode+"|"+entry.Value.ArrowMode);
                if(entry.Value.FlyoutFlags!=0)result.Add("flyouts-v1|"+entry.Key+"|"+entry.Value.FlyoutFlags);
                if(entry.Value.Start!=StartOptions.Off)result.Add(entry.Value.Start.Encode(entry.Key));
            }
            return result.ToArray();
        }
    }

    // 所有渲染路径都再次核验任务栏归属。空句柄只表示该屏没有可用任务栏。
    internal sealed class DisplayProbe : Probe
    {
        internal readonly DisplayTarget Target;

        /// <summary>固定 target 的屏幕与任务栏配对，不改动系统。</summary>
        internal DisplayProbe(DisplayTarget target){Target=target;}

        /// <summary>返回当前仍属于该显示器的系统任务栏。无法匹配时返回空列表。</summary>
        internal override List<IntPtr> Read()
        {
            var bars=base.Read();
            bars.RemoveAll(bar=>bar!=Target.Bar || DisplayTarget.MonitorFromWindow(bar,0)!=Target.Monitor);
            return bars;
        }
    }

    internal sealed class DisplayTarget
    {
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct Device
        {
            internal int Size;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] internal string Name;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] internal string Description;
            internal int Flags;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] internal string Path;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] internal string Registry;
        }
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern bool EnumDisplayDevices(string source,uint index,ref Device device,uint flags);
        [DllImport("user32.dll")] internal static extern IntPtr MonitorFromWindow(IntPtr window,uint flags);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(System.Drawing.Point point,uint flags);

        internal string Key,Name;
        internal bool Primary,Mirrored;
        internal int Left,Top,Width,Height,Refresh;
        internal IntPtr Monitor,Bar;

        // DEVMODEW 只读取当前模式的 dmDisplayFrequency，不修改系统设置。
        [StructLayout(LayoutKind.Explicit,Size=220)]
        struct Mode
        {
            [FieldOffset(68)] internal ushort Size;
            [FieldOffset(184)] internal int Frequency;
        }

        /// <summary>读取 source 的当前模式 index，填充 mode，成功返回 true。</summary>
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern bool EnumDisplaySettings(string source,int index,ref Mode mode);

        /// <summary>为一个 Windows 桌面源的活动路径 paths 生成稳定键，副本顺序不影响结果，歧义时返回空。</summary>
        internal static string SourceKey(List<string> paths)
        {
            if(paths.Count==0){return "";}
            var ordered=paths.ToArray();
            Array.Sort(ordered,StringComparer.OrdinalIgnoreCase);
            for(int i=0;i<ordered.Length;i++)
            {
                if(string.IsNullOrWhiteSpace(ordered[i]) || ordered[i].Length>=127 ||
                    (i>0 && string.Equals(ordered[i-1],ordered[i],StringComparison.OrdinalIgnoreCase))){return "";}
            }
            // 单设备保持旧键。复制组只有一个逻辑任务栏，恢复扩展后仍可找回各自设置。
            string path=string.Join("\0",ordered);
            using(var hash=SHA256.Create())
            {
                return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(path.ToUpperInvariant()))).Replace("-","");
            }
        }

        /// <summary>读取 Name 所属活动设备，更新本对象的身份、复制状态和面板动画目标频率。</summary>
        void Identify()
        {
            var paths=new List<string>();
            var device=new Device{Size=Marshal.SizeOf(typeof(Device))};
            for(uint i=0;EnumDisplayDevices(Name,i,ref device,1);i++)
            {
                if((device.Flags&1)!=0){paths.Add(device.Path);}
            }
            Mirrored=paths.Count>1;
            Key=SourceKey(paths);
            var mode=new Mode{Size=(ushort)Marshal.SizeOf(typeof(Mode))};
            Refresh=EnumDisplaySettings(Name,-1,ref mode) && mode.Frequency>1?mode.Frequency:0;
        }

        /// <summary>将活动桌面 sources 等比居中映射到 width、height 范围。按输入顺序返回矩形，不改变主屏、编号和方向。</summary>
        internal static System.Windows.Rect[] Layout(List<DisplayTarget> sources,double width,double height)
        {
            var bounds=System.Windows.Rect.Empty;
            var slots=new System.Windows.Rect[sources.Count];
            for(int i=0;i<sources.Count;i++)
            {
                var s=sources[i];
                slots[i]=new System.Windows.Rect(s.Left,s.Top,Math.Max(1,s.Width),Math.Max(1,s.Height));
                bounds.Union(slots[i]);
            }
            if(bounds.IsEmpty){return slots;}
            double scale=Math.Min(width/bounds.Width,height/bounds.Height);
            for(int i=0;i<slots.Length;i++)
            {
                slots[i].Offset(-bounds.X,-bounds.Y);
                slots[i].Scale(scale,scale);
                slots[i].Offset((width-bounds.Width*scale)/2,(height-bounds.Height*scale)/2);
            }
            return slots;
        }

        /// <summary>在物理像素上下文读取屏幕与 bars 的关系，返回主屏优先列表。只在拓扑变化时查询设备。</summary>
        internal static List<DisplayTarget> Read(List<IntPtr> bars)
        {
            var result=new List<DisplayTarget>();
            var previous=BarImage.SetThreadDpiAwarenessContext(new IntPtr(-4));
            try
            {
                var seen=new Dictionary<string,DisplayTarget>();
                foreach(var screen in Forms.Screen.AllScreens)
                {
                    var bounds=screen.Bounds;
                    var center=new System.Drawing.Point(bounds.Left+bounds.Width/2,bounds.Top+bounds.Height/2);
                    var item=new DisplayTarget{Name=screen.DeviceName,Primary=screen.Primary,
                        Left=bounds.Left,Top=bounds.Top,Width=bounds.Width,Height=bounds.Height,Monitor=MonitorFromPoint(center,0)};
                    item.Identify();
                    DisplayTarget duplicate;
                    if(seen.TryGetValue(item.Key,out duplicate)){duplicate.Key=item.Key="";}
                    else{seen.Add(item.Key,item);}
                    if(item.Monitor==IntPtr.Zero){item.Key="";}
                    else{item.Bar=bars.Find(bar=>MonitorFromWindow(bar,0)==item.Monitor);}
                    if(item.Primary){result.Insert(0,item);}else{result.Add(item);}
                }
            }
            finally{if(previous!=IntPtr.Zero){BarImage.SetThreadDpiAwarenessContext(previous);}}
            return result;
        }
    }
}
