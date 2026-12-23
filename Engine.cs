// 2026/12/23 16:27:55  Xy9peng  偏好第四行记录异常重启开关，兼容旧版配置。
// 2026/12/23 12:50:48  Xy9peng  统一整条效果的托盘名称。
// 2026/12/23 12:11:01  Xy9peng  面板、托盘统一注明 XAML 任务栏的局部效果。
// 2026/12/23 11:25:50  Xy9peng  原子写入使用目标所在目录，隔离测试恢复记录与用户偏好。
// 2026/12/23 10:33:11  Xy9peng  增加分段透明选项，保留原三种外观的偏好编号。
// 2026/12/23 10:18:56  Xy9peng  打包版本不编译便携版的自启注册表逻辑。
// 2026/12/23 09:53:15  Xy9peng  使用独立本地偏好，直接构造窗口色值，不再加载外部渲染程序。
using System;
using System.IO;
using Microsoft.Win32;
using System.Windows.Forms;

namespace ClearBar
{
    internal static class Engine
    {
        static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ClearBar");
        static readonly string Preferences=Path.Combine(Root,"appearance.txt");
        internal static readonly string Regions=Path.Combine(Root,"segments.txt");
        public static int PanelTransparency=55, BarTransparency=60;
        internal static bool RestartOnCrash=true;
        internal const int Split=3;
        public static readonly string[] Labels={"全透明","亚克力","深色","分段透明"};
#if !MSIX
        const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
        static string Command {get{return "\""+Application.ExecutablePath+"\" --login";}}
        public static bool AutoStart {
            get {using(var k=Registry.CurrentUser.OpenSubKey(RunKey)) return k!=null && (string)k.GetValue("ClearBar")==Command;}
            set {using(var k=Registry.CurrentUser.CreateSubKey(RunKey)) {
                if(value) k.SetValue("ClearBar",Command);
                else if((string)k.GetValue("ClearBar")==Command) k.DeleteValue("ClearBar",false);
            }}
        }

#endif
        /// <summary>校验 lines 中的透明度、样式和重启开关，更新偏好并返回样式索引。旧版没有第四行时保留自动重启。</summary>
        internal static int Decode(string[] lines)
        {
            int panel,bar,style;
            RestartOnCrash=lines.Length<4 || lines[3]=="1";
            PanelTransparency=55;
            BarTransparency=60;
            if(lines.Length>=2 && int.TryParse(lines[0],out panel) && int.TryParse(lines[1],out bar)
                && panel>=0 && panel<=100 && bar>=0 && bar<=100)
            {
                PanelTransparency=panel;
                BarTransparency=bar;
            }
            if(lines.Length>=3 && int.TryParse(lines[2],out style) && style>=0 && style<Labels.Length)
            {
                return style;
            }
            return 0;
        }

        /// <summary>读取本机偏好，返回上次选中的外观并恢复两个滑块。无参数。</summary>
        public static int ReadStyle()
        {
            return Decode(File.Exists(Preferences)?File.ReadAllLines(Preferences):new string[0]);
        }

        /// <summary>保存样式索引 i、透明度和重启设置 restartOnCrash。写入成功后更新内存，不改变登录设置，无返回值。</summary>
        public static void Save(int i,bool restartOnCrash)
        {
            WriteSettings(Preferences,new[]{PanelTransparency.ToString(),BarTransparency.ToString(),i.ToString(),restartOnCrash?"1":"0"});
            RestartOnCrash=restartOnCrash;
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
            if(i==0 || i==Split)
            {
                return 0;
            }
            if(i==2)
            {
                return 0xFF3D2818;
            }
            uint alpha=(uint)((255*(100-BarTransparency)+50)/100);
            return (alpha<<24)|0x004D3521;
        }
    }
}
