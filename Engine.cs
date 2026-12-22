using System;
using System.IO;
using System.IO.Compression;
using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using System.Windows.Forms;

namespace ClearBar {
    internal static class Engine {
        public static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ClearBar","2026.4-x64");
        public static string Exe {get{return Path.Combine(Root,"TranslucentTB.exe");}}
        public static string Settings {get{return Path.Combine(Root,"settings.json");}}
        public static readonly string[] Styles={"clear","acrylic","opaque"};
        public static readonly string[] Labels={"全透明","亚克力","深色"};
        const string Digest="7c0007cc1a1a1f6a3124fee3551fc3653a301d3162aeba78ed9ecf4cdd16aea3";
        const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
        static string Command {get{return "\""+Application.ExecutablePath+"\" --login";}}
        public static bool AutoStart {
            get {using(var k=Registry.CurrentUser.OpenSubKey(RunKey)) return k!=null && (string)k.GetValue("ClearBar")==Command;}
            set {using(var k=Registry.CurrentUser.CreateSubKey(RunKey)) {
                if(value) k.SetValue("ClearBar",Command);
                else if((string)k.GetValue("ClearBar")==Command) k.DeleteValue("ClearBar",false);
            }}
        }
        static string Hash(Stream s) {
            using(var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(s)).Replace("-","").ToLowerInvariant();
        }
        public static void Unpack(string directory) {
            using(Stream input=typeof(Engine).Assembly.GetManifestResourceStream("portable.zip")) {
                if(input==null || Hash(input)!=Digest) throw new InvalidDataException("组件校验失败。");
                input.Position=0;
                using(var zip=new ZipArchive(input,ZipArchiveMode.Read)) {
                    foreach(var part in zip.Entries) {
                        if(String.IsNullOrEmpty(part.Name)) continue;
                        string file=Path.GetFullPath(Path.Combine(directory,part.FullName));
                        if(!file.StartsWith(Path.GetFullPath(directory)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException("无效路径");
                        Directory.CreateDirectory(Path.GetDirectoryName(file));
                        if(File.Exists(file)) {
                            using(var disk=File.OpenRead(file)) using(var src=part.Open())
                                if(Hash(src)==Hash(disk)) continue;
                        }
                        using(var src=part.Open()) using(var f=new FileStream(file,FileMode.Create,FileAccess.Write,FileShare.None)) src.CopyTo(f);
                    }
                }
            }
        }
        public static int ReadStyle() {
            if(File.Exists(Settings)) {
                string json=File.ReadAllText(Settings);
                for(int n=0;n<Styles.Length;n++) if(json.Contains("\"accent\":\""+Styles[n]+"\"")) return n;
            }
            return 0;
        }
        public static string Config(int i) {
            string color=new string[]{"#00000000","#6821354D","#FF18283D"}[i];
            return "{\r\n  \"desktop_appearance\":{\"accent\":\""+Styles[i]+"\",\"color\":\""+color+"\",\"show_peek\":false,\"show_line\":false,\"blur_radius\":9.0},\r\n"+
                "  \"visible_window_appearance\":{\"enabled\":false},\"maximized_window_appearance\":{\"enabled\":false},\r\n"+
                "  \"start_opened_appearance\":{\"enabled\":false},\"search_opened_appearance\":{\"enabled\":false},\r\n"+
                "  \"task_view_opened_appearance\":{\"enabled\":false},\"battery_saver_appearance\":{\"enabled\":false},\r\n"+
                "  \"hide_tray\":true,\"disable_saving\":true,\"verbosity\":\"warn\"\r\n}\r\n";
        }
        public static void Save(int i) {
            Directory.CreateDirectory(Root);
            string tmp=Path.Combine(Root,Guid.NewGuid().ToString("N")+".tmp");
            File.WriteAllText(tmp,Config(i),new UTF8Encoding(false));
            if(File.Exists(Settings)) File.Replace(tmp,Settings,null);
            else File.Move(tmp,Settings);
        }
        public static bool Ours(int pid) {
            if(pid==0)return false;
            try {using(var p=Process.GetProcessById(pid))return String.Equals(p.MainModule.FileName,Exe,StringComparison.OrdinalIgnoreCase);}
            catch{return false;}
        }
        // Do not start a competing copy, even if the other app is still initializing.
        public static int Existing() {
            int sid;
            using(var me=Process.GetCurrentProcess()) sid=me.SessionId;
            int result=0;
            foreach(Process p in Process.GetProcessesByName("TranslucentTB"))
                using(p) try {if(p.SessionId==sid && !p.HasExited) result=p.Id;}catch(InvalidOperationException){}
            return result;
        }
        public static void Launch(int style) {
            Unpack(Root);
            using(var license=typeof(Engine).Assembly.GetManifestResourceStream("GPL"))
            using(var target=File.Create(Path.Combine(Root,"GPL-3.0.md"))) license.CopyTo(target);
            File.WriteAllText(Path.Combine(Root,"SOURCE.txt"),
                "TranslucentTB 2026.4 by Charles Milette and contributors (GPL-3.0)\r\n"+
                "https://github.com/TranslucentTB/TranslucentTB/tree/2026.4\r\n"+
                "https://github.com/TranslucentTB/TranslucentTB/releases/tag/2026.4\r\n");
            Save(style);
            if(Existing()!=0)return;
            using(Process p=Process.Start(new ProcessStartInfo(Exe){WorkingDirectory=Root,UseShellExecute=false})){}
        }
        [DllImport("user32.dll", CharSet=CharSet.Unicode)]
        static extern IntPtr FindWindow(string cls,string title);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int id);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,uint msg,IntPtr w,IntPtr l);
        public static bool CloseOwn() {
            int child=Existing();
            if(!Ours(child))return false;
            for(int i=0;i<30 && FindWindow("TrayWindow","TranslucentTB")==IntPtr.Zero;i++)
                System.Threading.Thread.Sleep(100);
            IntPtr h=FindWindow("TrayWindow","TranslucentTB");
            int id;
            if(h==IntPtr.Zero || GetWindowThreadProcessId(h,out id)==0 || !Ours(id)) return false;
            return PostMessage(h,0x10,IntPtr.Zero,IntPtr.Zero);
        }
    }
}
