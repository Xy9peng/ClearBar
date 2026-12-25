using System;
using System.IO;
using System.Text.RegularExpressions;

namespace ClearBar
{
    // 发现、Windows 确认显示、用户打开详情是三件不同的事。网络成功不能消掉未读标记。
    internal sealed class NewsItem
    {
        internal string Id="",Shown="",Read="";
        internal bool Armed;
        int attempts;
        long next;

        internal bool Unread { get {return Id.Length!=0 && Read!=Id;} }
        internal bool Observe(string id,bool automatic)
        {
            if(Id==id)
            {
                Armed|=automatic;
                return false;
            }
            Id=id;
            Shown=Read="";
            attempts=0;
            next=0;
            Armed=automatic;
            return true;
        }

        internal bool View(string id)
        {
            if(!Unread || Id!=id) return false;
            Read=id;
            return true;
        }

        internal bool Due(long now)
        {
            return Armed && Unread && Shown!=Id && attempts<3 && now>=next;
        }

        internal void Attempt(long now)
        {
            attempts++;
            next=now+(attempts==1?60000L:300000L);
        }
    }

    // 同一托盘图标的回调没有消息编号。一次只交给系统一条，关闭或点击后再取下一条。
    internal sealed class NewsAlerts
    {
        internal readonly NewsItem Release=new NewsItem(),Notice=new NewsItem();
        internal NewsItem Active {get;private set;}
        internal string ActiveId {get;private set;}
        internal long Started {get;private set;}
        internal bool Confirmed {get;private set;}
        long deadline,quietUntil;
        NewsItem closing;

        internal string[] Encode()
        {
            // 前两行兼容旧版。只保存公开版本号、公告哈希及其显示和阅读状态。
            return new[]{Release.Id,Notice.Id,Release.Shown,Notice.Shown,Release.Read,Notice.Read};
        }

        internal void Load(string[] state,string local)
        {
            if(state.Length>0 && state[0].Length!=0)
            {
                try
                {
                    if(Updates.ParseVersion(state[0])>Updates.ParseVersion(local)) Release.Id=state[0];
                }
                catch(InvalidDataException){}
            }
            if(state.Length>1 && Regex.IsMatch(state[1],@"\A[A-F0-9]{64}\z")) Notice.Id=state[1];
            if(state.Length>=6)
            {
                if(state[2]==Release.Id) Release.Shown=Release.Id;
                if(state[3]==Notice.Id) Notice.Shown=Notice.Id;
                if(state[4]==Release.Id) Release.Read=Release.Id;
                if(state[5]==Notice.Id) Notice.Read=Notice.Id;
            }
            else
            {
                // 旧程序提前写入版本号。仍比本机新的版本待联网确认后补提醒，旧公告不重复推送。
                Notice.Shown=Notice.Read=Notice.Id;
            }
        }

        internal NewsItem Begin(long now,bool version,bool notice,bool checkingVersion)
        {
            if(Active!=null || now<quietUntil) return null;
            NewsItem item=version && Release.Due(now)?Release:
                notice && Notice.Due(now) && !checkingVersion?Notice:null;
            if(item==null) return null;
            closing=null;
            Active=item;
            ActiveId=item.Id;
            Confirmed=false;
            Started=now;
            deadline=now+30000;
            item.Attempt(now);
            return item;
        }

        internal bool Shown(long now)
        {
            if(Active==null || Confirmed) return false;
            Confirmed=true;
            deadline=now+60000;
            if(Active.Id!=ActiveId) return false;
            Active.Shown=ActiveId;
            return true;
        }

        internal bool Expired(long now){return Active!=null && now>=deadline;}

        internal void Finish(long now,bool allowLateClick)
        {
            if(Active==null) return;
            closing=allowLateClick?Active:null;
            Active=null;
            quietUntil=now+2000;
        }

        internal NewsItem Click(long now)
        {
            var target=Active??(now<quietUntil?closing:null);
            Finish(now,false);
            closing=null;
            return target;
        }
    }
}
