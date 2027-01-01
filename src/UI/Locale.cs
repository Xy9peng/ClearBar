// 2026/12/23 17:57:18  Xy9peng  内嵌十二种界面语言，按用户偏好切换。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;

namespace ClearBar
{
    internal static class Locale
    {
        internal static readonly string[] Codes={"zh-CN","zh-TW","zh-HK","yue-HK","en-US","en-GB","ja-JP","ko-KR","ru-RU","de-DE","vi-VN","pl-PL"};
        internal static readonly Dictionary<string,string[]> Rows=new Dictionary<string,string[]>();
        internal static int Index;
        static class Faces
        {
            internal static readonly System.Windows.Media.FontFamily SystemFace=
                new System.Windows.Media.FontFamily("Segoe UI Variable Text, Microsoft YaHei UI");
            internal static readonly System.Windows.Media.FontFamily Rounded=
                new System.Windows.Media.FontFamily(new Uri("pack://application:,,,/"),
                    "./fonts/#ClearBar Rounded, Segoe UI Variable Text, Microsoft YaHei UI");
        }
        internal static System.Windows.Media.FontFamily PanelFace {get{return Index<4?Faces.Rounded:Faces.SystemFace;}}
        internal static void Typography(System.Windows.Controls.Grid panel)
        {
            System.Windows.Documents.TextElement.SetFontFamily(panel,PanelFace);
            System.Windows.Documents.TextElement.SetFontWeight(panel,Index<4?System.Windows.FontWeights.Medium:System.Windows.FontWeights.Normal);
            // 资源圆体没有小字号位图。固定使用双轴平滑，避免滑入结束时细笔画跳回整像素。
            System.Windows.Media.TextOptions.SetTextHintingMode(panel,Index<4?
                System.Windows.Media.TextHintingMode.Animated:System.Windows.Media.TextHintingMode.Auto);
            // Popup has a separate visual root. Follow the active panel language.
            panel.Resources["MenuHinting"]=System.Windows.Media.TextOptions.GetTextHintingMode(panel);
        }

        /// <summary>首次使用时解压内嵌词表，按系统界面语言选列。不访问网络或用户文件。</summary>
        static Locale()
        {
            using(var source=typeof(Locale).Assembly.GetManifestResourceStream("Languages.gz"))
            using(var reader=new StreamReader(new GZipStream(source,CompressionMode.Decompress)))
            {
                string line;
                while((line=reader.ReadLine())!=null)
                {
                    if(line.Length==0 || line.StartsWith("#"))
                    {
                        continue;
                    }
                    string[] cells=line.Split('|');
                    if(cells.Length!=Codes.Length+1)
                    {
                        throw new InvalidDataException(cells[0]);
                    }
                    Rows.Add(cells[0],cells);
                }
            }
            Index=Detect(CultureInfo.CurrentUICulture.Name);
        }

        /// <summary>根据语言标签 code 选择本地化列，未知语言使用美式英语。无副作用。</summary>
        internal static int Detect(string code)
        {
            if(code=="zh-MO"){return 2;}
            if(code=="zh-Hant"){return 1;}
            int exact=Array.IndexOf(Codes,code);
            if(exact>=0){return exact;}
            string prefix=code.Split('-')[0]+"-";
            int match=Array.FindIndex(Codes,x=>x.StartsWith(prefix,StringComparison.OrdinalIgnoreCase));
            return match<0?4:match;
        }

        /// <summary>返回 key 对应的当前界面文字，无副作用。</summary>
        internal static string Text(string key)
        {
            return Rows[key][Index+1];
        }
    }
}
