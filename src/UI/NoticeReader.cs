using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ClearBar
{
    // 当前公告以 NOTICE.txt 的内容编号为准。历史提交时间或本地接收时间不能决定哪条是最新公告。
    internal sealed class NoticeReader
    {
        readonly StackPanel list;
        readonly TextBlock heading,status;
        readonly Button toggle,more,refresh;
        readonly ScrollViewer scroll;
        internal bool Expanded {get; private set;}
        internal string VisibleId {get; private set;}

        internal NoticeReader(Grid panel,Action load)
        {
            list=(StackPanel)panel.FindName("Bulletins");
            heading=(TextBlock)panel.FindName("NoticeHeading");
            status=(TextBlock)panel.FindName("HistoryState");
            scroll=(ScrollViewer)panel.FindName("HistoryScroll");
            toggle=(Button)panel.FindName("ToggleHistory");
            more=(Button)panel.FindName("MoreHistory");
            refresh=(Button)panel.FindName("RefreshNotice");
            toggle.Click+=delegate
            {
                SetExpanded(!Expanded);
                load();
            };
            SetExpanded(false);
        }

        internal void SetExpanded(bool expanded)
        {
            Expanded=expanded;
            toggle.SetResourceReference(ContentControl.ContentProperty,expanded?"CBCollapseHistory":"CBExpandHistory");
            HelpTips.Set(toggle,expanded?"CollapseHint":"ExpandHint");
            if(!expanded) scroll.ScrollToTop();
        }

        internal void Render(NoticeHistory history,string currentId,Updates live,bool checking,bool offline,
            bool loading,bool failed,bool hasMore,bool retry=false)
        {
            // 即使较晚返回的历史请求成功，也不自动展开。离线时仅使用上次确认的同一编号。
            var latest=history.Items.Find(x=>x.Id==currentId);
            if(latest==null && live!=null && live.Id==currentId && !string.IsNullOrEmpty(currentId))
                latest=new NoticeHistory.Item{Text=live.Notice,Id=currentId};
            string id=latest==null?"":latest.Id;
            if(id!=VisibleId) scroll.ScrollToTop();
            VisibleId=id;
            string title=Locale.Text(latest!=null && (offline || live==null)?"CachedNotice":"LatestNotice");
            // 展开后标题栏保持中性，即使滚动越过当前卡片，也不会把下方旧正文标为最新。
            heading.Text=Expanded?Locale.Text("Notice"):title;
            status.Text=checking || (Expanded && loading)?Locale.Text("Checking"):
                offline && latest==null?Locale.Text("Offline"):offline || (Expanded && failed)?Locale.Text("HistoryOffline"):
                latest==null?Locale.Text(Expanded?"NoCurrent":"NoNotice"):"";
            more.Visibility=Expanded && hasMore?Visibility.Visible:Visibility.Collapsed;
            more.IsEnabled=!loading && !checking;
            more.Content=Locale.Text(retry?(loading?"Retry":"RetryAction"):"Older");
            refresh.IsEnabled=!checking && !loading;
            list.Children.Clear();
            if(latest!=null) AddCard(latest,true,Expanded?title:"");
            if(!Expanded) return;
            if(latest!=null)
                list.Children.Add(new Border{Height=1,Background=new SolidColorBrush(Color.FromRgb(214,226,238)),
                    Margin=new Thickness(4,3,8,13)});
            bool found=false;
            foreach(var entry in history.Items)
            {
                if(entry.Id==id) continue;
                found=true;
                AddCard(entry,false,Locale.Text("ArchivedNotice"));
            }
            if(!found && !loading && !failed && !hasMore)
                list.Children.Add(new TextBlock{Text=Locale.Text("NoOlder"),FontSize=15,Foreground=new SolidColorBrush(Color.FromRgb(50,76,101)),
                    TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,10)});
        }

        void AddCard(NoticeHistory.Item entry,bool latest,string label)
        {
            var item=new StackPanel();
            if(entry.Time!=default(DateTime))
                label+=(label.Length>0?"   ·   ":"")+(entry.Received?"≈ ":"")+entry.Time.ToLocalTime().ToString("yyyy-MM-dd  HH:mm");
            if(label.Length>0)
                item.Children.Add(new TextBlock{Text=label,TextWrapping=TextWrapping.Wrap,FontSize=14,
                    Foreground=latest?Brushes.Teal:new SolidColorBrush(Color.FromRgb(50,76,101)),FontWeight=FontWeights.SemiBold});
            item.Children.Add(new TextBlock{Text=entry.Text,TextWrapping=TextWrapping.Wrap,FontSize=15,
                LineHeight=23,Margin=new Thickness(0,5,0,0)});
            // 2026/12/29 15:23:23  Xy9peng  已经展开的历史公告也跟随主题更新，保留当前公告的强调边线。
            var card=new Border{CornerRadius=new CornerRadius(14),BorderThickness=new Thickness(latest?1:0),
                Padding=new Thickness(14),Margin=new Thickness(0,0,4,10),Child=item};
            card.SetResourceReference(Border.BackgroundProperty,"PanelPaper");
            card.SetResourceReference(Border.BorderBrushProperty,"NoticeRim");
            list.Children.Add(card);
        }
    }
}
