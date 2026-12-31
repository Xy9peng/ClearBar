using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace ClearBar
{
    // 与更新、公告两个原有时钟分离。没有后台测速、定位服务或额外常驻线程。
    internal sealed class Delivery
    {
        readonly DeliveryProfile profile;
        readonly DeliveryState state;
        readonly Func<string,int,string,Tuple<byte[],string>> read;
        readonly Func<long> clock;
        readonly Func<string> region;
        const long AuditSeconds=6*3600;
        long auditRelease,auditNotice;
        string mirrorTag,githubTag;
        Updates githubNotice;
        volatile SignedFeed current;

        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern int GetUserDefaultGeoName(StringBuilder value,int length);
        internal static string Region()
        {
            try
            {
                var name=new StringBuilder(16);
                return GetUserDefaultGeoName(name,name.Capacity)>0?name.ToString():"";
            }
            catch(EntryPointNotFoundException){return "";}
            catch(DllNotFoundException){return "";}
        }

        internal static Delivery Create()
        {
            var config=DeliveryProfile.Load();
            var path=config==null?null:Path.Combine(Path.GetDirectoryName(Engine.NoticeState),"delivery-state.txt");
            return new Delivery(config,new DeliveryState(path),Updates.MirrorRead,
                ()=>DateTimeOffset.UtcNow.ToUnixTimeSeconds(),Region);
        }

        internal Delivery(DeliveryProfile config,DeliveryState ledger,Func<string,int,string,Tuple<byte[],string>> fetch,
            Func<long> time,Func<string> country)
        {
            profile=config;state=ledger;read=fetch;clock=time;region=country;
            auditRelease=auditNotice=clock()+AuditSeconds;
        }

        internal bool Configured {get{return profile!=null;}}
        internal bool Use(DeliveryMode mode,string feed)
        {
            return profile!=null && profile.Feeds.Contains(feed) &&
                (mode==DeliveryMode.PreferCloud || (mode==DeliveryMode.Auto &&
                string.Equals(region(),"CN",StringComparison.OrdinalIgnoreCase)));
        }

#if !MSIX
        internal DeliveryProfile Installer(DeliveryMode mode)
        {
            return Upgrade.SupportsUpdate && Use(mode,"p")?profile:null;
        }

        internal bool Permits(Updates release)
        {
            return release!=null && (release.MirrorExpiry==0 || release.MirrorExpiry>clock()) &&
                (profile==null || !profile.Feeds.Contains("r") || state.Permits(release));
        }

#endif
        // 单次记录含下载、验签与业务校验的结果。校验失败的正文不得进入条件请求缓存。
        T Load<T>(string relative,string kind,Step step,Func<SignedFeed,T> accept) where T:class
        {
            var watch=System.Diagnostics.Stopwatch.StartNew();
            bool conditional=kind=="current" && current!=null && !string.IsNullOrEmpty(mirrorTag);
            int status=0;
            try
            {
                var response=read(profile.Origin+relative,SignedFeed.Limit,conditional?mirrorTag:null);
                SignedFeed item;
                if(response.Item1==null)
                {
                    if(!conditional || response.Item2!=mirrorTag) throw new InvalidDataException();
                    status=304;
                    item=current;
                    item.CheckTime(clock());
                }
                else
                {
                    status=200;
                    item=SignedFeed.Open(profile,response.Item1,kind,clock());
                }
                var result=accept(item);
                if(kind=="current")
                {
                    current=item;
                    mirrorTag=response.Item2;
                }
                Diagnostics.Trace(step,watch.ElapsedMilliseconds,status);
                return result;
            }
            catch(Exception error)
            {
                if(kind=="current") mirrorTag=null;
                Diagnostics.Trace(step,watch.ElapsedMilliseconds,status,error);
                return null;
            }
        }

#if !MSIX
        internal Updates Release(string local,DeliveryMode mode,bool manual,Func<bool,Updates> github)
        {
            if(!Upgrade.SupportsUpdate) throw new InvalidOperationException();
            Updates mirror=null;
            if(Use(mode,"r"))
            {
                mirror=Load("/v1/desktop/latest.json","latest",Step.MirrorRelease,feed=>
                {
                    var candidate=feed.Latest(local);
                    if(Updates.ParseVersion(candidate.Tag)<Updates.ParseVersion(local)) throw new InvalidDataException();
                    state.Release(candidate,feed);
                    candidate.MirrorExpiry=feed.expires;
                    return candidate;
                });
                if(mirror!=null && !manual && clock()<auditRelease) return mirror;
            }
            auditRelease=clock()+AuditSeconds;
            Updates official;
            try{official=github(mirror!=null);}
            catch(Exception error){Diagnostics.Trace(Step.Release,0,0,error);official=new Updates();}
            if(mirror!=null && !Permits(mirror)) mirror=null;
            if(!official.ReleaseRead) return mirror??official;
            if(profile!=null && profile.Feeds.Contains("r")) state.Release(official,null);
            if(mirror!=null && official.WebOnly &&
                Updates.ParseVersion(official.Tag)==Updates.ParseVersion(mirror.Tag)) return mirror;
            return official;
        }

#endif
        internal Updates Notice(DeliveryMode mode,bool manual,Func<string,bool,Updates> github)
        {
            Updates mirror=null;
            if(Use(mode,"n"))
            {
                mirror=Load("/v1/notices/current.json","current",Step.MirrorNotice,feed=>
                {
                    var candidate=feed.Notice();
                    state.Notice(candidate,feed,clock());
                    return candidate;
                });
                if(mirror!=null && !manual && clock()<auditNotice) return mirror;
            }
            auditNotice=clock()+AuditSeconds;
            Updates official;
            try{official=github(manual?null:githubTag,mirror!=null);}
            catch(Exception error){Diagnostics.Trace(Step.Notice,0,0,error);official=new Updates();}
            if(!official.NoticeRead)
            {
                if(mirror!=null && current.expires<=clock()) mirror=null;
                if(mirror!=null) mirror.BackupTried=official.BackupTried;
                return mirror??official;
            }
            // 304 只指向所属来源的已验证正文，不能沿用另一来源正展示的消息。
            if(official.NoticeUnchanged)
            {
                if(githubNotice==null || manual || string.IsNullOrEmpty(githubTag)) throw new InvalidDataException();
                official=new Updates{NoticeRead=true,Notice=githubNotice.Notice,Id=githubNotice.Id,NoticeETag=githubTag};
            }
            else
            {
                githubTag=official.NoticeETag;
                githubNotice=official;
            }
            if(profile!=null && profile.Feeds.Contains("n")) state.Notice(official,null,clock());
            if(current!=null && current.Notice().Id!=official.Id){current=null;mirrorTag=null;}
            return official;
        }

#if !MSIX
        internal Updates Previous(string local,DeliveryMode mode,Func<Updates> github)
        {
            if(!Upgrade.SupportsUpdate) throw new InvalidOperationException();
            if(Use(mode,"r"))
            {
                var previous=Load("/v1/desktop/releases.json","releases",Step.MirrorIndex,feed=>
                {
                    var result=feed.Previous(local);
                    // 索引止于本机版本时由官方完整列表确认，避免把截断误报成无上一版。
                    if(result==null) throw new InvalidDataException();
                    state.Index(feed);
                    result.MirrorExpiry=feed.expires;
                    return result;
                });
                if(previous!=null) return previous;
            }
            return github();
        }

#endif
        internal NoticeHistory History(int number,DeliveryMode mode,Func<NoticeHistory> github)
        {
            if(number<1 || number>NoticeHistory.Capacity/NoticeHistory.PageSize) throw new ArgumentOutOfRangeException("number");
            var snapshot=current;
            if(Use(mode,"n") && snapshot!=null && snapshot.pages>=number)
            {
                try
                {
                    snapshot.CheckTime(clock());
                    state.Notice(snapshot.Notice(),snapshot,clock());
                    var page=Load(snapshot.PagePath(number),"history",Step.MirrorArchive,history=>
                    {
                        if(!object.ReferenceEquals(snapshot,current)) throw new InvalidDataException();
                        snapshot.CheckTime(clock());
                        return history.History(snapshot,number);
                    });
                    if(page!=null) return page;
                }
                catch(Exception error){Diagnostics.Trace(Step.MirrorArchive,0,0,error);}
            }
            return github();
        }
    }
}
