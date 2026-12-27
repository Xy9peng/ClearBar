using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace ClearBar
{
    // 方案列表只在视口内保留静态小图。串行读取，关闭或重建列表后丢弃旧结果。
    internal sealed class MediaCovers
    {
        const int Edge=176;
        readonly Brush placeholder=new SolidColorBrush(Color.FromRgb(224,237,248));
        sealed class Card
        {
            internal string Path;
            internal bool Picture,Visible,Requested;
            internal Border Tile;
        }
        readonly ScrollViewer scroll;
        readonly List<Card> cards=new List<Card>();
        bool running,scheduled;

        internal MediaCovers(ScrollViewer scroll)
        {
            this.scroll=scroll;
            scroll.ScrollChanged+=delegate{Schedule();};
            scroll.SizeChanged+=delegate{Schedule();};
        }

        internal Border Add(string path,bool picture)
        {
            var tile=new Border{Width=88,Height=50,CornerRadius=new CornerRadius(7),Margin=new Thickness(0,0,12,0),
                Background=placeholder,
                Child=new TextBlock{Text=Path.GetExtension(path).Substring(1).ToUpperInvariant(),
                    FontSize=13,FontWeight=FontWeights.SemiBold,Foreground=new SolidColorBrush(Color.FromRgb(53,83,106)),
                    VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center}};
            cards.Add(new Card{Path=path,Picture=picture,Tile=tile});
            Schedule();
            return tile;
        }

        internal void Clear()
        {
            foreach(var card in cards) Hide(card);
            cards.Clear();
        }

        void Hide(Card card)
        {
            card.Visible=card.Requested=false;
            card.Tile.Background=placeholder;
            card.Tile.Child.Visibility=Visibility.Visible;
        }

        void Schedule()
        {
            if(scheduled || cards.Count==0) return;
            scheduled=true;
            scroll.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(Refresh));
        }

        void Refresh()
        {
            scheduled=false;
            foreach(var card in cards)
            {
                double top=card.Tile.TranslatePoint(new Point(),scroll).Y;
                bool visible=card.Tile.ActualHeight>0 && top<scroll.ViewportHeight && top+card.Tile.ActualHeight>0;
                if(!visible && card.Visible) Hide(card);
                card.Visible=visible;
            }
            if(!running) LoadVisible();
        }

        async void LoadVisible()
        {
            running=true;
            try
            {
                Card card;
                while((card=cards.Find(item=>item.Visible && !item.Requested))!=null)
                {
                    card.Requested=true;
                    string path=card.Path;
                    bool picture=card.Picture;
                    var source=await Task.Run(()=>Read(path,picture));
                    if(!card.Visible || source==null) continue;
                    card.Tile.Background=new ImageBrush(source){Stretch=Stretch.UniformToFill};
                    card.Tile.Child.Visibility=Visibility.Hidden;
                }
            }
            finally{running=false;}
        }

        internal static BitmapSource Read(string path,bool picture)
        {
            try
            {
                if(MediaHistory.Inspect(path,picture)!=MediaHistory.State.Ready) return null;
                if(picture || Path.GetExtension(path).Equals(".gif",StringComparison.OrdinalIgnoreCase))
                    return Motion.ReadFrame(path,Edge);
                Motion.CheckVideo(path);
                return Video(path);
            }
            // 预览失败只显示文件类型，不影响列表、正在播放的内容或历史记录。
            catch(Exception){return null;}
        }

        // 仅请求 Windows 的真实视频缩略图，不回退为程序图标，也不创建播放器。
        [ComImport,Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItemImageFactory
        {
            [PreserveSig] int GetImage(System.Drawing.Size size,uint flags,out IntPtr bitmap);
        }
        [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern int SHCreateItemFromParsingName(string path,IntPtr context,ref Guid iid,
            [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory factory);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr handle);

        static BitmapSource Video(string path)
        {
            const uint ThumbnailOnly=8;
            Guid iid=typeof(IShellItemImageFactory).GUID;
            IShellItemImageFactory factory=null;
            IntPtr bitmap=IntPtr.Zero;
            try
            {
                if(SHCreateItemFromParsingName(path,IntPtr.Zero,ref iid,out factory)<0 || factory==null ||
                    factory.GetImage(new System.Drawing.Size(Edge,Edge),ThumbnailOnly,out bitmap)<0 || bitmap==IntPtr.Zero)
                    return null;
                var frame=Imaging.CreateBitmapSourceFromHBitmap(bitmap,IntPtr.Zero,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
                frame.Freeze();
                return frame;
            }
            finally
            {
                if(bitmap!=IntPtr.Zero) DeleteObject(bitmap);
                if(factory!=null) Marshal.ReleaseComObject(factory);
            }
        }
    }
}
