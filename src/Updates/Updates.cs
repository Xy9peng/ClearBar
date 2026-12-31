// 2026/12/25 11:45:31  Xy9peng  独立保存公告联查请求。主路异常时限制备用查询频率，避免缓存延迟漏掉同批发布。
// 2026/12/24 14:09:53  Xy9peng  提取 GitHub 发布正文，公告仅来自独立文件，限制响应时长和展示字数。
// 2026/12/24 11:52:13  Xy9peng  公告每分钟条件查询，版本检测独立计时，新公告优先联查。
// 2026/12/24 10:08:00  Xy9peng  独立读取公告正文和发布版本，单一通道故障不影响另一通道。
// 2026/12/23 17:57:18  Xy9peng  读取仓库最新正式版及内嵌公告，仅提供固定的发布页链接。
using System;
using System.IO;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text.RegularExpressions;

namespace ClearBar
{
    /// <summary>按单调毫秒安排两种检查。通知到达时可提前单独推进版本时钟。</summary>
    internal sealed class NewsSchedule
    {
        internal long ReleaseAt=5000,NoticeAt=5000;
        long followAt=long.MaxValue,confirmAt=long.MaxValue,backupAt;
        int failures,noticeFailures;

        /// <summary>收到新正文时记录单调时刻 now。并发检查结束后仍会补查，重复请求合并。</summary>
        internal void Follow(long now)
        {
            followAt=now;
        }

        /// <summary>关闭版本提醒时撤销尚未开始的联查和缓存复查，无返回值。</summary>
        internal void CancelFollow()
        {
            followAt=confirmAt=long.MaxValue;
        }

        /// <summary>按单调时刻 now 判断能否备用查询。仅主路失败才消耗额度。</summary>
        internal bool AllowBackup(long now)
        {
            return now>=backupAt;
        }

        /// <summary>处理公告结果。now 为完成时刻，success 表示已确认内容，backup 表示已尝试备用源。首次失败提前重试。</summary>
        internal void NoticeResult(long now,bool success,bool backup)
        {
            if(backup){backupAt=now+300000;}
            if(success){noticeFailures=0;}
            else if(++noticeFailures==1){NoticeAt=Math.Min(NoticeAt,now+12000);}
        }
        internal const int NoticeSeconds=60;

        /// <summary>用 now 毫秒、release 和 notice 开关计算到期项，不修改计时器，最低位为更新，其次为公告。</summary>
        internal int Due(long now,bool release,bool notice)
        {
            return (release && (now>=ReleaseAt || now>=followAt || now>=confirmAt)?1:0)|(notice && now>=NoticeAt?2:0);
        }

        /// <summary>从 now 毫秒起重排本轮实际检查的 channels，minutes 是所选版本间隔。无返回值。</summary>
        internal void Start(long now,int channels,int minutes)
        {
            if((channels&1)!=0)
            {
                ReleaseAt=now+60000L*minutes;
            }
            if((channels&2)!=0){NoticeAt=now+1000L*NoticeSeconds;}
        }

        internal bool CheckOrigin(long now){return now>=followAt || now>=confirmAt;}

        /// <summary>仅在真正开始请求时消费联查。now 为启动时刻，minutes 为常规周期。返回是否为联查。</summary>
        internal bool BeginRelease(long now,int minutes)
        {
            Start(now,1,minutes);
            if(now>=confirmAt){confirmAt=long.MaxValue;}
            if(now<followAt){return false;}
            followAt=long.MaxValue;
            confirmAt=now+90000;
            return true;
        }

        // 正式版和备用发布页均失败后限次提前检查，避免一次瞬时断网要等几个小时。
        internal void ReleaseResult(long now,bool success,bool ready=false)
        {
            if(ready){confirmAt=long.MaxValue;}
            if(success){failures=0;return;}
            if(++failures>3){failures=0;return;}
            long retry=failures==1?60000L:failures==2?300000L:900000L;
            ReleaseAt=Math.Min(ReleaseAt,now+retry);
        }
    }

    // 仅解析固定仓库的版本、附件元数据和纯文本公告。
    [DataContract]
    internal sealed class Updates
    {
        internal const string Page="https://github.com/Xy9peng/ClearBar/releases/latest";
        const string Releases="https://api.github.com/repos/Xy9peng/ClearBar/releases";
        const string Endpoint=Releases+"/latest";
        const int Limit=256*1024;
        internal const string NoticeContent="https://api.github.com/repos/Xy9peng/ClearBar/contents/NOTICE.txt?ref=";
        const string Backup=NoticeContent+"main";

        /// <summary>按 UTC 分钟给公告地址 url 分组。返回同一分钟共用的地址，保留条件请求。</summary>
        internal static string MinuteUrl(string url,DateTime utc)
        {
            return url+"?minute="+utc.ToString("yyyyMMddHHmm",System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>主路使用缓存标记 etag，backup 允许失败后读取同一仓库的原始内容。read 供网络和回归测试使用，失败不改已读状态。</summary>
        internal void FetchNotice(string etag,bool backup,Func<string,int,string,Tuple<byte[],string>> read)
        {
            bool empty=false;
            string emptyTag=null;
            try
            {
                var response=read(MinuteUrl(Bulletin,DateTime.UtcNow),4096,etag);
                if(response.Item1!=null)
                {
                    Diagnostics.Measure(Step.Bulletin,delegate{ReadNotice(response.Item1);return true;});
                    // 空响应也可能来自中间代理。通过独立的仓库内容接口确认撤下。
                    if(Id.Length==0){empty=true;emptyTag=response.Item2;NoticeRead=false;throw new InvalidDataException();}
                }
                else if(!string.IsNullOrEmpty(etag) && response.Item2==etag)
                {
                    NoticeRead=NoticeUnchanged=true;
                }
                else{throw new InvalidDataException();}
                NoticeETag=response.Item2;
            }
            catch(Exception error)
            {
                if(!backup || (!(error is WebException) && !(error is IOException) &&
                    !(error is InvalidDataException) && !(error is System.Text.DecoderFallbackException))){throw;}
                BackupTried=true;
                var raw=read(Backup,4096,null);
                if(raw.Item1==null) throw new InvalidDataException();
                ReadNotice(raw.Item1);
                if(!empty && Id.Length==0){NoticeRead=false;throw new InvalidDataException();}
                NoticeETag=empty && Id.Length==0?emptyTag:null;
            }
        }

        [DataMember(Name="tag_name",IsRequired=true)] internal string Tag {get;set;}
        [DataMember(Name="body")] string body {get;set;}
        [DataMember(Name="draft",IsRequired=true)] bool draft {get;set;}
        [DataMember(Name="prerelease",IsRequired=true)] bool preview {get;set;}
        internal string Notice="",Id="",Notes="";
        internal bool NewVersion,ReleaseRead,NoticeRead,NoticeUnchanged;
        internal bool WebOnly,BackupTried,FromReleasePage;
        internal bool PreviousVersion {get;private set;}
        internal long MirrorExpiry {get;set;}
        internal bool Fresh {get{return MirrorExpiry==0 || MirrorExpiry>DateTimeOffset.UtcNow.ToUnixTimeSeconds();}}
        internal string ReleaseHeading
        {
            get { return !ReleaseRead?"Check":NewVersion?"Update":"Current"; }
        }
        // 只有请求过而未成功的通道才提示异常，主动关闭的通道不会被误报为离线。
        internal string FailedChannel,NoticeETag;
        internal bool ReleaseRequested;
        [DataMember(Name="assets")] internal ReleaseFile[] Assets;
        const string Bulletin="https://raw.githubusercontent.com/Xy9peng/ClearBar/main/NOTICE.txt";

        /// <summary>解析手机编辑的 UTF-8 公告 data，按正文去重。空文件表示撤下，不执行内容中的链接。</summary>
        internal void ReadNotice(byte[] data)
        {
            if(data.Length>4096){throw new InvalidDataException();}
            var body=new System.Text.UTF8Encoding(false,true).GetString(data).TrimStart('\ufeff').Replace("\r","").Trim();
            body=Regex.Replace(body,@"[\p{Cf}\x00-\x09\x0b-\x1f]"," ");
            if(body.Length>800){throw new InvalidDataException();}
            Notice=body;
            using(var hash=System.Security.Cryptography.SHA256.Create())
            {
                Id=body.Length==0?"":BitConverter.ToString(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(body))).Replace("-","");
            }
            NoticeRead=true;
        }

        /// <summary>解析版本号 tag，支持可选的 v 前缀和完整八位日期，格式不合规时拒绝比较，无副作用。</summary>
        internal static Version ParseVersion(string tag)
        {
            if(tag==null || !Regex.IsMatch(tag,@"\Av?[0-9]{1,5}\.[0-9]{1,5}\.[0-9]{8}\.[0-9]{1,5}\z"))
            {
                throw new InvalidDataException();
            }
            return new Version(tag.TrimStart('v'));
        }

        /// <summary>从 json 读取正式发布，与本机 local 比较。发布说明为纯文本，过滤旧版嵌入公告，返回结果，不访问网络。</summary>
        internal static Updates Decode(byte[] json,string local)
        {
            if(json.Length>Limit){throw new InvalidDataException();}
            Updates result;
            using(var stream=new MemoryStream(json,false))
            {
                result=(Updates)new DataContractJsonSerializer(typeof(Updates)).ReadObject(stream);
            }
            if(result==null || result.draft || result.preview){throw new InvalidDataException();}
            return NormalizeRelease(result,local);
        }

        static Updates NormalizeRelease(Updates result,string local)
        {
            result.NewVersion=ParseVersion(result.Tag)>ParseVersion(local);
            // 反序列化时不会调用字段初始值。旧版内嵌公告不再作为新版说明或独立公告显示。
            result.Id=result.Notice="";
            string value=(result.body??"").Replace("\r","").Trim();
            int start=value.IndexOf("<!-- ClearBar:",StringComparison.Ordinal);
            while(start>=0)
            {
                const string end="<!-- /ClearBar -->";
                int after=value.IndexOf(end,start,StringComparison.Ordinal);
                value=after<0?value.Substring(0,start):value.Remove(start,after+end.Length-start);
                start=value.IndexOf("<!-- ClearBar:",start,StringComparison.Ordinal);
            }
            if(value.Length>6000){value=value.Substring(0,6000).TrimEnd() + "…";}
            value=Regex.Replace(value,@"[\p{Cf}\x00-\x09\x0b-\x1f]"," ");
            value=Regex.Replace(value,@"(?m)^#{1,6} +","").Replace("**","").Replace("`","");
            result.Notes=value.Trim();
            return result;
        }

#if !MSIX
        internal static Updates FromSigned(string tag,string notes,ReleaseFile file,string local,bool previous)
        {
            var result=NormalizeRelease(new Updates{Tag=tag,body=notes,Assets=new[]{file},ReleaseRequested=true,
                ReleaseRead=true,PreviousVersion=previous},local);
            if(previous) Upgrade.SelectPrevious(result,local);
            else Upgrade.SelectAsset(result);
            return result;
        }

        // 仅在用户点击回滚时读取正式发布列表。按版本比较，不能假定第二项就是本机的上一版。
        // 查不全、版本歧义或上一版附件无效时停止，不能无提示地跳到更旧的版本。
        internal static Updates Previous(string local,Func<string,int,byte[]> read)
        {
            const int pageSize=50, maxPages=4, maxBytes=2*1024*1024;
            var installed=ParseVersion(local);
            Version best=null;
            Updates candidate=null;
            bool ambiguous=false;
            for(int page=1;page<=maxPages;page++)
            {
                string url=Releases+"?per_page=50&page="+page.ToString(System.Globalization.CultureInfo.InvariantCulture);
                var json=read(url,maxBytes);
                if(json==null || json.Length>maxBytes){throw new InvalidDataException();}
                Updates[] entries;
                using(var stream=new MemoryStream(json,false))
                    entries=(Updates[])new DataContractJsonSerializer(typeof(Updates[])).ReadObject(stream);
                if(entries==null || entries.Length>pageSize){throw new InvalidDataException();}
                foreach(var entry in entries)
                {
                    if(entry==null || entry.draft || entry.preview){continue;}
                    Version value;
                    try{value=ParseVersion(entry.Tag);}
                    catch(InvalidDataException){continue;}
                    if(value>=installed || (best!=null && value<best)){continue;}
                    if(value==best){ambiguous=true;continue;}
                    best=value;
                    candidate=entry;
                    ambiguous=false;
                }
                if(entries.Length==pageSize){continue;}
                if(ambiguous){throw new InvalidDataException();}
                if(candidate==null){return null;}
                candidate.PreviousVersion=true;
                Upgrade.SelectPrevious(candidate,local);
                return candidate;
            }
            throw new InvalidDataException();
        }

        internal static Updates FetchPrevious(string local)
        {
            return Previous(local,delegate(string url,int limit)
            {
                string unused;
                return Diagnostics.Measure(Step.Release,()=>Download(url,limit,null,out unused),200);
            });
        }

#endif
        /// <summary>用上次公告 oldId 检查新正文，enabled 控制联查更新。无副作用。</summary>
        internal bool FollowNotice(bool enabled,string oldId)
        {
            return enabled && NoticeRead && Id.Length!=0 && Id!=oldId;
        }

#if !MSIX
        // 版本接口不可用时，只从官方 Latest 页面验证重定向的标签，不跟随任意地址下载程序。
        internal static Updates FromLatestPage(string location,string local)
        {
            const string prefix="https://github.com/Xy9peng/ClearBar/releases/tag/";
            if(location==null || !location.StartsWith(prefix,StringComparison.Ordinal)) throw new InvalidDataException();
            string tag=location.Substring(prefix.Length);
            return new Updates{Tag=tag,ReleaseRead=true,WebOnly=true,NewVersion=ParseVersion(tag)>ParseVersion(local)};
        }

        static Updates ReadLatestPage(string local)
        {
            var clock=System.Diagnostics.Stopwatch.StartNew();
            int status=0;
            try
            {
                var request=(HttpWebRequest)WebRequest.Create(Page);
                request.UserAgent="ClearBar";
                request.AllowAutoRedirect=false;
                request.Timeout=request.ReadWriteTimeout=4500;
                using(var response=(HttpWebResponse)request.GetResponse())
                {
                    status=(int)response.StatusCode;
                    if(status!=302 && status!=303) throw new InvalidDataException();
                    var result=FromLatestPage(response.Headers[HttpResponseHeader.Location],local);
                    Diagnostics.Trace(Step.Latest,clock.ElapsedMilliseconds,status);
                    return result;
                }
            }
            catch(Exception error){Diagnostics.Trace(Step.Latest,clock.ElapsedMilliseconds,status,error);throw;}
        }
#endif
        internal static byte[] ReadHistory(string url,int limit)
        {
            string ignored;
            return Diagnostics.Measure(url.StartsWith("https://api.github.com/",StringComparison.Ordinal)?Step.History:Step.Archive,
                ()=>Download(url,limit,null,out ignored),200);
        }

        /// <summary>按 channels 位读取公告和正式版，与 local 版本及 oldId 比较。follow 允许新公告联查，etag 供后台条件请求。返回分通道结果。</summary>
        internal static Updates Fetch(string local,int channels,bool follow,string oldId,string etag,bool backup=true,bool audit=false)
        {
            var result=new Updates{Tag=""};
            if((channels&2)!=0)
            {
                try
                {
                    result.FetchNotice(etag,backup,delegate(string url,int limit,string tag)
                    {
                        string received=null;
                        var data=Diagnostics.Measure(url==Backup?Step.NoticeBackup:Step.Notice,
                            ()=>Download(url,limit,tag,out received,false,audit),200);
                        return Tuple.Create(data,received);
                    });
                }
                catch(Exception error)
                {
                    result.FailedChannel="Notice";
                    TaskbarGuard.Log("notice read",error);
                }
            }
#if !MSIX
            if((channels&1)!=0 || result.FollowNotice(follow,oldId))
            {
                result.ReleaseRequested=true;
                try
                {
                    string unused;
                    var bytes=Diagnostics.Measure(Step.Release,()=>Download(MinuteUrl(Endpoint,DateTime.UtcNow),Limit,null,out unused,false,audit),200);
                    var release=Diagnostics.Measure(Step.Version,()=>Decode(bytes,local));
                    result.Tag=release.Tag;
                    result.Notes=release.Notes;
                    result.NewVersion=release.NewVersion;
                    result.Assets=release.Assets;
                    result.ReleaseRead=true;
                    if(result.NewVersion && Upgrade.SupportsUpdate)
                    {
                        // 标签和说明可读，安装包可能还没发布或缺乏有效校验信息。
                        try {Diagnostics.Measure(Step.Select,()=>Upgrade.Select(result,local));}
                        catch(InvalidDataException){result.Assets=null;result.WebOnly=true;}
                    }
                }
                catch(Exception error)
                {
                    result.FailedChannel="Update";
                    TaskbarGuard.Log("release read",error);
                    if(audit) return result;
                    try { result.Merge(ReadLatestPage(local));result.FromReleasePage=true;result.FailedChannel=result.NoticeRead || (channels&2)==0?null:"Notice"; }
                    catch(Exception failure){TaskbarGuard.Log("release page",failure);}
                }
            }
#endif
            return result;
        }

        /// <summary>读取一个固定镜像对象，包含响应正文在内最多等待三秒。</summary>
        internal static Tuple<byte[],string> MirrorRead(string url,int limit,string etag)
        {
            string received;
            var bytes=Download(url,limit,etag,out received,true);
            return Tuple.Create(bytes,received);
        }

        // 每个接口独立遵守 Retry-After。只使用固定接口对应的短键，绝不保留实际 URL。
        static readonly System.Collections.Generic.Dictionary<string,DateTime> resume=
            new System.Collections.Generic.Dictionary<string,DateTime>();

        internal static TimeSpan Cooldown(string header,DateTime now)
        {
            int seconds;
            DateTime utc;
            if(int.TryParse(header,out seconds)) return TimeSpan.FromSeconds(Math.Min(86400,Math.Max(0,seconds)));
            if(DateTime.TryParseExact(header,"r",System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AssumeUniversal|System.Globalization.DateTimeStyles.AdjustToUniversal,out utc) && utc>now)
                return utc-now>TimeSpan.FromDays(1)?TimeSpan.FromDays(1):utc-now;
            return TimeSpan.Zero;
        }

        static byte[] Download(string url,int limit,string etag,out string received,bool mirror=false,bool audit=false)
        {
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            bool fromContents=url.StartsWith(NoticeContent,StringComparison.Ordinal);
            bool archiveRaw=url.StartsWith("https://raw.githubusercontent.com/",StringComparison.Ordinal) &&
                !url.StartsWith(Bulletin+"?",StringComparison.Ordinal);
            string lane=mirror?(url.EndsWith("/latest.json")?"latest":url.EndsWith("/current.json")?"current":
                url.EndsWith("/releases.json")?"index":"history"):
                url==Backup?"backup":fromContents?"archive-contents":archiveRaw?"archive-raw":
                url.StartsWith(Bulletin+"?",StringComparison.Ordinal)?"notice":
                url.StartsWith(Endpoint,StringComparison.Ordinal)?"github":url.StartsWith(Releases,StringComparison.Ordinal)?"previous":"archive";
            lock(resume)
            {
                DateTime until;
                if(resume.TryGetValue(lane,out until) && until>DateTime.UtcNow) throw new WebException("Retry-After");
            }
            var request=(HttpWebRequest)WebRequest.Create(url);
            request.UserAgent="ClearBar";
            request.Accept=mirror?"application/json":fromContents?"application/vnd.github.raw+json":url.StartsWith("https://api.github.com/",StringComparison.Ordinal)?"application/vnd.github+json":"text/plain";
            request.AllowAutoRedirect=false;
            request.Timeout=request.ReadWriteTimeout=mirror || audit?3000:limit==Limit?12000:8000;
            request.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            received=null;
            bool notice=url.StartsWith(Bulletin+"?",StringComparison.Ordinal) || fromContents || archiveRaw;
            if((mirror || (url!=Backup && notice)) && !string.IsNullOrEmpty(etag))
            {
                request.Headers[HttpRequestHeader.IfNoneMatch]=etag;
            }
            try
            {
                using(var timer=new System.Threading.Timer(delegate{request.Abort();},null,request.Timeout,System.Threading.Timeout.Infinite))
                using(var response=(HttpWebResponse)request.GetResponse())
                {
                    // .NET Framework 和不同代理可能直接返回 304，也可能通过 WebException 返回。
                    if(response.StatusCode==HttpStatusCode.NotModified && !string.IsNullOrEmpty(etag))
                    {
                        received=etag;
                        return null;
                    }
                    if(response.StatusCode!=HttpStatusCode.OK)
                        throw new WebException("HTTP",null,WebExceptionStatus.ProtocolError,response);
                    if(response.ContentLength>limit || (notice && response.ContentType!=null &&
                        (response.ContentType.StartsWith("text/html",StringComparison.OrdinalIgnoreCase) ||
                        response.ContentType.StartsWith("application/json",StringComparison.OrdinalIgnoreCase))))
                    {
                        throw new InvalidDataException();
                    }
                    using(var stream=response.GetResponseStream())
                    using(var output=new MemoryStream())
                    {
                        byte[] buffer=new byte[8192];
                        int count;
                        while((count=stream.Read(buffer,0,buffer.Length))>0)
                        {
                            if(output.Length+count>limit){throw new InvalidDataException();}
                            output.Write(buffer,0,count);
                        }
                        if(response.ContentLength>=0 && output.Length!=response.ContentLength){throw new EndOfStreamException();}
                        received=response.Headers[HttpResponseHeader.ETag];
                        return output.ToArray();
                    }
                }
            }
            catch(WebException error)
            {
                using(var response=error.Response as HttpWebResponse)
                {
                    if(response!=null && ((int)response.StatusCode==429 || (int)response.StatusCode==503 || (int)response.StatusCode==403))
                    {
                        var wait=Cooldown(response.Headers["Retry-After"],DateTime.UtcNow);
                        if(wait>TimeSpan.Zero) lock(resume) resume[lane]=DateTime.UtcNow+wait;
                    }
                    if(string.IsNullOrEmpty(etag) || response==null || response.StatusCode!=HttpStatusCode.NotModified){throw;}
                    received=etag;
                    return null;
                }
            }
        }

        /// <summary>合并独立完成的通道 other。保留已就绪的版本元数据，公告不改变可安装性，无返回值。</summary>
        internal void Merge(Updates other)
        {
            if(other.ReleaseRead)
            {
                Tag=other.Tag;
                Notes=other.Notes;
                Assets=other.Assets;
                NewVersion=other.NewVersion;
                WebOnly=other.WebOnly;
                ReleaseRead=true;
            }
            if(other.NoticeRead)
            {
                Notice=other.Notice;
                Id=other.Id;
                NoticeETag=other.NoticeETag;
                NoticeUnchanged=other.NoticeUnchanged;
                NoticeRead=true;
            }
            ReleaseRequested|=other.ReleaseRequested;
            if(other.FailedChannel!=null){FailedChannel=other.FailedChannel;}
        }

        /// <summary>与本机上次已提示的版本 tag 和公告 id 比对，返回是否需要托盘提醒，不写入文件。</summary>
        internal bool Unseen(string tag,string id)
        {
            return (NewVersion && Tag!=tag) || (Id.Length>0 && Id!=id);
        }
    }
}
