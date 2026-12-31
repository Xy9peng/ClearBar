// 2026/12/28 14:52:09  Xy9peng  验证候选版遇到旧镜像及接收后续签名更新的连续过程。
// 2026/12/28 10:46:51  Xy9peng  检查双公钥、旧单公钥、撤销和拒绝未知签名。
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using ClearBar;

partial class Tests
{
    const string TestOrigin="https://test-00000.cos.ap-shanghai.myqcloud.com";
    const string Version14="1.0.20261228.14",Version13="1.0.20261227.13";

    static int CheckEmbeddedFeed(string root,string candidate)
    {
        try
        {
            const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Static;
            var exe=System.Reflection.Assembly.Load(File.ReadAllBytes(candidate));
            var config=exe.GetType("ClearBar.DeliveryProfile",true);
            var feed=exe.GetType("ClearBar.SignedFeed",true);
            var profile=config.GetMethod("Load",flags).Invoke(null,null);
            bool store=feed.GetMethod("Latest",flags)==null;
            var notice=File.ReadAllBytes(Path.Combine(root,"v1/notices/current.json"));
            long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var parsed=feed.GetMethod("Open",flags).Invoke(null,new object[]{profile,notice,"current",now});
            Assert((string)config.GetField("Feeds",flags).GetValue(profile)==(store?"n":"rnp") &&
                feed.GetMethod("Notice",flags).Invoke(parsed,null)!=null,"embedded delivery profile authenticates a shared notice");
            if(!store)
            {
                var release=File.ReadAllBytes(Path.Combine(root,"v1/desktop/latest.json"));
                var latest=feed.GetMethod("Open",flags).Invoke(null,new object[]{profile,release,"latest",now});
                var decoded=feed.GetMethod("Latest",flags).Invoke(latest,new object[]{Version13});
                Assert((string)decoded.GetType().GetProperty("Tag",flags).GetValue(decoded,null)==Version14,
                    "embedded desktop profile authenticates a version check");
            }
        }
        catch(Exception e){Console.WriteLine("FAIL embedded delivery profile: "+e.GetType().Name);return 1;}
        return failures;
    }

    // 发行脚本和 .NET Framework 客户端使用不同的 JSON 及签名实现，两端须能互通。
    static int CheckDeliveryFixtures(string root,string candidate)
    {
        try
        {
            long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var resource=File.ReadAllText(Path.Combine(root,"Delivery.public"));
            var profile=DeliveryProfile.Parse(resource,false);
            Func<string,byte[]> read=path=>File.ReadAllBytes(Path.Combine(root,path.TrimStart('/')));
            Func<string,string,SignedFeed> open=(path,kind)=>SignedFeed.Open(profile,read(path),kind,now);
            var latest=open("v1/desktop/latest.json","latest").Latest(Version13);
            var installer=Upgrade.Select(latest,Version13);
            using(var input=new MemoryStream(read("fixture.bin")))
                Assert(latest.Tag==Version14 && latest.Notes=="离线验证 · Test" && input.Length==installer.Size &&
                    string.Equals(installer.Digest,"sha256:"+Upgrade.Hash(input),StringComparison.OrdinalIgnoreCase),
                    "PowerShell release signature, UTF-8 notes, size and SHA-256");
            var previous=open("v1/desktop/releases.json","releases").Previous(Version14);
            Assert(previous.Tag==Version13 && previous.PreviousVersion,"PowerShell complete previous-version index");
            var head=open("v1/notices/current.json","current");
            var body=head.Notice();
            var one=open(head.PagePath(1),"history").History(head,1);
            var two=open(head.PagePath(2),"history").History(head,2);
            Assert(body.Notice=="离线验证" && one.Items.Count==10 && one.More && !two.More &&
                two.Items.Count==2 && two.Items[1].Text=="离线历史 12","PowerShell notice and two pinned pages");
            Assert(open("withdrawal.json","current").Notice().Id=="","PowerShell signed withdrawal");
            var broken=read("v1/desktop/latest.json");
            int start=Encoding.ASCII.GetString(broken).IndexOf("payload\":\"",StringComparison.Ordinal)+10;
            broken[start]=(byte)(broken[start]=='A'?'B':'A');
            Assert(InvalidFeed(()=>SignedFeed.Open(profile,broken,"latest",now)),"modified envelope cannot verify");
            // 同时从候选程序直接调用纯解析方法，不创建窗口、不启动应用或访问网络。
            var exe=System.Reflection.Assembly.Load(File.ReadAllBytes(candidate));
            var config=exe.GetType("ClearBar.DeliveryProfile",true);
            var feed=exe.GetType("ClearBar.SignedFeed",true);
            const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Static;
            bool store=feed.GetMethod("Latest",flags)==null;
            var pinned=config.GetMethod("Parse",flags).Invoke(null,new object[]{store?resource.Replace("|rnp","|n"):resource,store});
            var parsed=feed.GetMethod("Open",flags).Invoke(null,new object[]{pinned,read("v1/notices/current.json"),"current",now});
            var result=feed.GetMethod("Notice",flags).Invoke(parsed,null);
            Assert((string)result.GetType().GetField("Notice",flags).GetValue(result)==body.Notice,
                (store?"Store":"desktop")+" executable verifies the same public notice fixture");
        }
        catch(Exception e){Console.WriteLine("FAIL delivery fixtures: "+e.GetType().Name);return 1;}
        return failures;
    }

    static byte[] SignFeed(RSA rsa,string payload)
    {
        var bytes=Encoding.UTF8.GetBytes(payload);
        var signature=rsa.SignData(bytes,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
        return Encoding.UTF8.GetBytes("{\"payload\":\""+Convert.ToBase64String(bytes)+
            "\",\"signature\":\""+Convert.ToBase64String(signature)+"\"}");
    }

    static string Feed(string kind,long time,string data)
    {
        return "{\"schema\":1,\"kind\":\""+kind+"\",\"serial\":"+time+",\"expires\":"+(time+7200)+","+data+"}";
    }

    static string Package14(string tag)
    {
        return "{\"tag\":\""+tag+"\",\"arch\":\"x64\",\"name\":\"ClearBar-"+tag+
            "-win-x64-Setup.exe\",\"bytes\":1024,\"sha256\":\""+new string('b',64)+"\",\"notes\":\"A short change\"}";
    }

    static bool InvalidFeed(Action action)
    {
        try{action();return false;}
        catch(InvalidDataException){return true;}
    }

    // 只用临时密钥和内存响应。没有生产密钥、网络请求或对用户安装目录的写入。
    // No external transport. Gates let the caller finish before an old worker returns.
    static void CheckNetworkDiagnostics()
    {
        const string lure=@"PRIVATE https://example.invalid/secret C:\private\data a@example.invalid";
        var timeout=new WebException(lure,WebExceptionStatus.Timeout);
        const string prefix="20261231120000 ";
        foreach(NetPoint point in Enum.GetValues(typeof(NetPoint)))
        {
            string line=prefix+Diagnostics.NetworkEvent(65537,point,long.MaxValue,999,timeout);
            Assert(line.Length<=72 && Diagnostics.ValidLine(line) && line.Contains("N0001 ") &&
                line.Contains("999999 599 Timeout") && !line.Contains("PRIVATE") && !line.Contains("example") &&
                !line.Contains("private"),"bounded network field "+point);
            Assert(!Diagnostics.ValidLine(line+" "+lure),"no arbitrary suffix");
        }
        Assert(!Diagnostics.ValidLine(prefix+Diagnostics.NetworkEvent(1,(NetPoint)999,0,0,null)) &&
            Diagnostics.ValidLine(prefix+Diagnostics.Event(Step.Upload,0,200,null)),"closed format, accepts legacy lines");
        // The reviewed snapshot is the only diagnostic payload, even if new events arrive later.
        string path=Path.Combine(Path.GetTempPath(),"ClearBar-test-"+Guid.NewGuid().ToString("N"),"events.log");
        try
        {
            var now=DateTime.UtcNow;
            var sample=new string[96];
            for(int n=0;n<sample.Length;n++)sample[n]=Diagnostics.NetworkEvent(n,NetPoint.Writing,10,0,timeout);
            for(int n=0;n<16;n++)Diagnostics.WriteEvents(path,now,sample);
            Diagnostics.WriteEvents(path,now,new[]{lure,Diagnostics.NetworkEvent(7,NetPoint.EndUnknown,10,0,null)});
            var valid=Diagnostics.Recent(path,1,now);
            Assert(valid.Length>0 && new FileInfo(path).Length<=32768 && !File.ReadAllText(path).Contains("PRIVATE") &&
                valid[valid.Length-1].Contains("EndUnknown"),"rotation keeps complete allowlisted events");
            var report=new FailureReport(FailureStage.Update,0,Version14,26200,new[]{valid[valid.Length-1]});
            string reviewed=report.Payload(true);
            string lateLine=prefix+Diagnostics.NetworkEvent(7,NetPoint.LateReceipt,11,200,null);
            Assert(report.Refresh(()=>new[]{valid[valid.Length-1],lateLine})!=null &&
                report.Payload(true)==reviewed && !report.Preview(true).Contains("LateReceipt") &&
                report.Refresh(()=>new string[0])==null,"recheck never appends unreviewed data");
            var many=new string[2000];
            for(int n=0;n<many.Length;n++)many[n]=valid[n%valid.Length];
            string detail=Diagnostics.LogText("Windows 26200",many);
            Assert(Encoding.UTF8.GetByteCount(detail)<=36*1024 && detail.EndsWith(many[many.Length-1]),
                "export bounded with complete last line");
        }
        finally
        {
            if(File.Exists(path))File.Delete(path);
            if(Directory.Exists(Path.GetDirectoryName(path)))Directory.Delete(Path.GetDirectoryName(path));
        }
        var points=new List<NetPoint>();
        var trace=new NetTrace(points.Add);
        using(var stop=new CancellationTokenSource())
        {
            Assert(!Feedback.SendOnce(token=>{throw timeout;},stop,5000,trace).GetAwaiter().GetResult() &&
                string.Join(",",points)=="Preparing,RequestTimeout,EndUnsent","failed before write");
            trace.Finish(true);
            trace.Mark(NetPoint.AwaitResponse);
            Assert(points.Count==3 && Feedback.Active==null,"one terminal and no thread context leak");
        }
        points.Clear();
        using(var stop=new CancellationTokenSource())
        {
            stop.Cancel();
            int calls=0;
            Assert(!Feedback.SendOnce(token=>{calls++;return true;},stop,5000,new NetTrace(p=>{
                lock(points)points.Add(p);
            })).GetAwaiter().GetResult() && calls==0,"cancel before preparing");
            lock(points)Assert(points.Contains(NetPoint.Cancelled) && points.Contains(NetPoint.EndUnsent),"explicit cancel");
        }
        foreach(bool cancel in new[]{true,false})
        {
            var first=new List<NetPoint>();
            int calls=0;
            using(var entered=new ManualResetEventSlim())
            using(var resume=new ManualResetEventSlim())
            using(var late=new ManualResetEventSlim())
            using(var stop=new CancellationTokenSource())
            {
                var sharedStatus=new FeedbackAttempt();
                var attempt=new NetTrace(p=>{first.Add(p);if(p==NetPoint.LateReceipt)late.Set();});
                var task=Feedback.SendOnce(token=>{
                    Interlocked.Increment(ref calls);
                    Feedback.Active.Mark(NetPoint.RouteScript);
                    Feedback.Active.Mark(NetPoint.Writing);
                    Feedback.Active.Mark(NetPoint.AwaitResponse);
                    Feedback.Active.Mark(NetPoint.ReceiptQuery,302);
                    entered.Set();
                    bool result=resume.Wait(10000);
                    sharedStatus.Receipt("Invalid");
                    return result;
                },stop,cancel?8000:700,attempt);
                try
                {
                    Assert(entered.Wait(5000),"mock transport started");
                    if(cancel)stop.Cancel();
                    Assert(!task.GetAwaiter().GetResult() && calls==1 && first[first.Count-1]==NetPoint.EndUnknown &&
                        first.Contains(cancel?NetPoint.Cancelled:NetPoint.Deadline),"no resend on receipt loss");
                    var second=new List<NetPoint>();
                    using(var retry=new CancellationTokenSource())
                    {
                        Assert(Feedback.SendOnce(token=>{
                            Interlocked.Increment(ref calls);
                            Feedback.Active.Mark(NetPoint.RouteRelay);
                            Feedback.Active.Mark(NetPoint.Writing);
                            Feedback.Active.Mark(NetPoint.ReadReceipt,200);
                            sharedStatus.Status="UploadUnknown";
                            return Feedback.Confirmed("ClearBar.Files.OK",true);
                        },retry,5000,new NetTrace(second.Add)).GetAwaiter().GetResult() &&
                            string.Join(",",second)=="Preparing,RouteRelay,Writing,ReadReceipt,EndConfirmed",
                            "new manual attempt gets independent receipt");
                    }
                }
                finally{resume.Set();}
                Assert(late.Wait(5000) && sharedStatus.Status=="UploadUnknown" && calls==2 && first.FindAll(p=>p.ToString().StartsWith("End")).Count==1 &&
                    !first.Contains(NetPoint.EndConfirmed),"late success cannot replace terminal or trigger a send");
            }
        }
        foreach(int code in new[]{400,413,429,503})
        {
            var events=new List<NetPoint>();
            trace=new NetTrace(events.Add);
            trace.Mark(NetPoint.Writing);
            trace.Fault(Step.Upload,code,new WebException(lure,WebExceptionStatus.ProtocolError));
            trace.Finish(false);
            Assert(events[2]==(code==503?NetPoint.EndUnknown:NetPoint.EndRefused),"explicit refusal versus unknown");
        }
        using(var stop=new CancellationTokenSource())
            Assert(Feedback.SendOnce(token=>true,stop,5000,new NetTrace(p=>{throw new IOException(lure);}))
                .GetAwaiter().GetResult(),"diagnostic failure does not change result");
        var client=new Delivery(null,null,null,()=>10,()=>"CN");
        var routes=new List<NetPoint>();
        trace=new NetTrace(routes.Add);
        client.Notice(DeliveryMode.GitHub,false,(tag,quick)=>new Updates{NoticeRead=true,NoticeETag="test"},trace);
        client.Notice(DeliveryMode.GitHub,false,(tag,quick)=>new Updates{NoticeRead=true,NoticeUnchanged=true},trace);
        client.Notice(DeliveryMode.GitHub,true,(tag,quick)=>new Updates{NoticeRead=true,BackupTried=true},trace);
        Assert(routes.Contains(NetPoint.UseOfficial) && routes.Contains(NetPoint.UseCache) &&
            routes.Contains(NetPoint.UseBackup),"actual notice source");
        int emitted=0;
        for(int i=0;i<10000;i++)if(client.ReportNotice(NetPoint.UseMirror,100+i/10))emitted++;
        Assert(emitted==1 && client.ReportNotice(NetPoint.UseMirror,3700) &&
            client.ReportNotice(NetPoint.UseBackup,3701),"stable automatic source limited to hourly");
        var key=new byte[384];
        key[0]=128;key[383]=1;
        var profile=DeliveryProfile.Parse(TestOrigin+"|"+Convert.ToBase64String(key)+"|n",true);
        var invalid=Encoding.UTF8.GetBytes("{\"payload\":\"e30=\",\"signature\":\"AA==\"}");
        var mirror=new Delivery(profile,new DeliveryState(null),(url,size,etag)=>Tuple.Create(invalid,"tag"),()=>10,()=>"CN");
        routes.Clear();
        mirror.Notice(DeliveryMode.Auto,false,(tag,quick)=>new Updates(),trace);
        Assert(routes.Contains(NetPoint.FeedVerify) && routes.Contains(NetPoint.OfficialFallback) &&
            routes.Contains(NetPoint.NoResult),"invalid signed envelope never selected");
        routes.Clear();
        for(int i=0;i<20;i++)mirror.Notice(DeliveryMode.Auto,false,(tag,quick)=>new Updates(),new NetTrace(routes.Add));
        Assert(routes.Count==0,"repeated automatic failure does not flood the log");
        mirror.Notice(DeliveryMode.Auto,false,(tag,quick)=>new Updates{NoticeRead=true},new NetTrace(routes.Add));
        Assert(routes.Contains(NetPoint.UseOfficial),"recovery visible immediately");
#if !MSIX
        routes.Clear();
        int downloads=0;
        Upgrade.TransferSources(cloud=>{if(++downloads<3)throw timeout;},i=>{},CancellationToken.None,true,trace);
        Assert(string.Join(",",routes)=="MirrorDownload,DownloadFault,RetrySecond,OfficialDownload,DownloadFault,RetryThird,MirrorDownload",
            "record first download failure and bounded failover");
        routes.Clear();
        client.Release("1.0.20261231.24",DeliveryMode.GitHub,true,quick=>new Updates{ReleaseRead=true,FromReleasePage=true},trace);
        Assert(routes.Contains(NetPoint.UsePage),"release page fallback attributed");
#endif
    }

    static void CheckMirror()
    {
        CheckNetworkDiagnostics();
        var prefs=Engine.Encode(0,Engine.RestartOnCrash);
        try
        {
            Engine.Source=DeliveryMode.PreferCloud;
            var encoded=Engine.Encode(0,Engine.RestartOnCrash);
            Engine.Decode(encoded);
            Assert(Engine.Source==DeliveryMode.PreferCloud && encoded[31]=="media-v1","delivery preference preserves the media extension");
            Engine.Source=DeliveryMode.GitHub;
            Engine.Decode(Engine.Encode(0,true));
            Assert(Engine.Source==DeliveryMode.GitHub,"GitHub override survives restart");
            Engine.Decode(new string[0]);
            Assert(Engine.Source==DeliveryMode.Auto,"older settings default to regional routing");
        }
        finally{Engine.Decode(prefs);}
        using(var rsa=new RSACng(3072))
        {
            var key=Convert.ToBase64String(rsa.ExportParameters(false).Modulus);
            var config=TestOrigin+"|"+key+"|rnp";
            var profile=DeliveryProfile.Parse(config,false);
            Assert(InvalidFeed(()=>DeliveryProfile.Parse(config,true)) &&
                DeliveryProfile.Parse(TestOrigin+"|"+key+"|n",true).Feeds=="n","Store profile accepts notices only");
            foreach(string host in new[]{TestOrigin+"/",TestOrigin+"@example.com",TestOrigin+":443",TestOrigin+"?id=1",
                TestOrigin.Replace("https:","http:"),TestOrigin+".example.org",TestOrigin.Replace("shanghai","beijing")})
                Assert(InvalidFeed(()=>DeliveryProfile.Parse(host+"|"+key+"|n",false)),"reject unapproved origin");
            long time=1800000000;
            const DeliveryMode auto=DeliveryMode.Auto;
            int cloud=0,official=0;
            string region="CN",url="",sentTag=null;
            var latest=Feed("latest",time,"\"releases\":["+Package14(Version14)+"]");
            var response=SignFeed(rsa,latest);
            using(var second=new RSACng(3072))
            using(var unknown=new RSACng(3072))
            {
                var b=Convert.ToBase64String(second.ExportParameters(false).Modulus);
                var paired=DeliveryProfile.Parse(TestOrigin+"|"+key+","+b+"|rnp",false);
                var onlyB=DeliveryProfile.Parse(TestOrigin+"|"+b+"|rnp",false);
                var next=SignFeed(second,latest);
                Assert(SignedFeed.Open(paired,response,"latest",time)!=null &&
                    SignedFeed.Open(paired,next,"latest",time)!=null,"either approved device can sign the same release");
                Assert(InvalidFeed(()=>SignedFeed.Open(profile,next,"latest",time)) &&
                    InvalidFeed(()=>SignedFeed.Open(onlyB,response,"latest",time)) &&
                    SignedFeed.Open(onlyB,next,"latest",time)!=null,"single-key clients reject the other identity");
                Assert(InvalidFeed(()=>SignedFeed.Open(paired,SignFeed(unknown,latest),"latest",time)),
                    "unknown publisher rejected by paired client");
                foreach(var pins in new[]{key+","+key,key+","+b+","+key,key+",",","+b,b+",invalid"})
                    Assert(InvalidFeed(()=>DeliveryProfile.Parse(TestOrigin+"|"+pins+"|n",true)),
                        "invalid or duplicate verification keys rejected");
            }
            Func<string,int,string,Tuple<byte[],string>> read=delegate(string address,int limit,string validator)
            {
                cloud++;url=address;sentTag=validator;
                return Tuple.Create(response,"\"test-cloud\"");
            };
            Func<bool,Updates> fallback=delegate{official++;return new Updates();};
            var client=new Delivery(profile,new DeliveryState(null),read,()=>time,()=>region);
            var info=client.Release(Version13,auto,false,fallback);
            Assert(cloud==1 && official==0 && info.NewVersion && info.ReleaseRead && info.Tag==Version14 &&
                info.Notes=="A short change" && url==TestOrigin+"/v1/desktop/latest.json","CN signed release works without GitHub");
            var file=Upgrade.Select(info,Version13);
            Assert(file.Digest=="sha256:"+new string('b',64) &&
                profile.Installer(Version14,file)==TestOrigin+"/v1/desktop/"+Version14+"/"+file.Name,
                "signed release pins canonical name, digest and mirror URL");
            foreach(var country in new[]{"US","TW","HK","MO","",null})
            {
                region=country;
                client.Release(Version13,auto,false,fallback);
                Assert(client.Installer(auto)==null && !client.Use(auto,"n"),"outside CN and unknown regions use GitHub only");
            }
            Assert(cloud==1 && official==6 && client.Use(DeliveryMode.PreferCloud,"r"),"manual mode overrides Windows region");
            region="CN";
            Assert(!client.Use(DeliveryMode.GitHub,"n") && client.Installer(DeliveryMode.GitHub)==null,"GitHub only is absolute");
            var basic=new Delivery(null,new DeliveryState(null),read,()=>time,()=>{throw new Exception();});
            Assert(!basic.Use(auto,"r") && !basic.Use(DeliveryMode.PreferCloud,"n"),"no config never queries a region or mirror");
            Assert(InvalidFeed(()=>SignedFeed.Open(profile,response,"current",time)) &&
                InvalidFeed(()=>SignedFeed.Open(profile,response,"latest",time+7200)) &&
                InvalidFeed(()=>SignedFeed.Open(profile,response,"latest",time-301)),"kind, expiry and future issue time checked");
            var bad=Encoding.UTF8.GetString(response);
            int at=bad.IndexOf("signature\":\"",StringComparison.Ordinal)+12;
            response=Encoding.UTF8.GetBytes(bad.Substring(0,at)+(bad[at]=='A'?"B":"A")+bad.Substring(at+1));
            Assert(InvalidFeed(()=>SignedFeed.Open(profile,response,"latest",time)),"tampered signature refused");
            official=0;
            var invalidRoute=new List<NetPoint>();
            client.Release(Version13,auto,false,fallback,new NetTrace(invalidRoute.Add));
            Assert(official==1 && invalidRoute.Contains(NetPoint.FeedVerify) && invalidRoute.Contains(NetPoint.OfficialFallback),
                "invalid signature uses independent official source");
            response=SignFeed(rsa,latest.Replace("x64","arm64"));
            client.Release(Version13,auto,false,fallback);
            Assert(official==2,"wrong architecture cannot be selected");
            response=SignFeed(rsa,latest.Replace(new string('b',64),new string('e',64)));
            client.Release(Version13,auto,false,fallback);
            Assert(official==3,"same sequence with different signed content is rejected");
            response=SignFeed(rsa,Feed("latest",time+1,"\"releases\":["+Package14(Version14).Replace("1024","1025")+"]"));
            client.Release(Version13,auto,false,fallback);
            Assert(official==4,"new serial cannot change same-version size");
            string list="\"complete\":true,\"releases\":["+Package14(Version14)+","+Package14(Version13)+"]";
            response=SignFeed(rsa,Feed("releases",time,list));
            var old=client.Previous(Version14,auto,()=>fallback(false));
            Assert(old.PreviousVersion && Upgrade.SelectPrevious(old,Version14).Name.Contains(Version13) &&
                url.EndsWith("desktop/releases.json") && official==4,"rollback uses a complete signed descending index");
            foreach(var invalid in new[]{list.Replace("true","false"),list.Replace(Version13,Version14),list.Replace(Version14,Version13),
                list.Replace(Version14,"1.0.20261229.15"),list.Replace("Setup.exe","bad.exe")})
            {
                response=SignFeed(rsa,Feed("releases",time+1,invalid));
                client.Previous(Version14,auto,()=>fallback(false));
            }
            Assert(official==9,"partial, ambiguous or missing rollback target falls back");
            string commit=new string('c',40);
            string notice="\"commit\":\""+commit+"\",\"changed\":"+time+",\"text\":\"Hello\",\"withdrawn\":false,\"pages\":1";
            response=SignFeed(rsa,Feed("current",time,notice));
            Func<string,bool,Updates> failed=delegate{return fallback(false);};
            var first=client.Notice(auto,false,failed);
            Assert(first.Notice=="Hello" && sentTag==null && official==9 && url.EndsWith("notices/current.json"),
                "current and release validators are isolated");
            response=null;
            var same=client.Notice(auto,false,failed);
            Assert(sentTag=="\"test-cloud\"" && same.Id==first.Id && official==9,"mirror 304 reuses validated body only");
            response=SignFeed(rsa,Feed("history",time,"\"commit\":\""+commit+"\",\"page\":1,\"entries\":[{\"time\":"+
                (time-2)+",\"text\":\"Older\"}]"));
            var archive=client.History(1,auto,()=>new NoticeHistory());
            Assert(archive.Items.Count==1 && archive.Items[0].Text=="Older" && !archive.More && sentTag==null &&
                url.EndsWith("/"+time+"/"+commit+"/page-1.json"),"history loaded on demand and pinned to current signature");
            time+=7200;
            response=null;
            client.Notice(auto,false,failed);
            Assert(official==10,"304 does not extend validity");
            response=SignFeed(rsa,Feed("current",time,notice.Replace("Hello","").Replace("false","true").Replace("1800000000","1800007200")));
            var removed=client.Notice(auto,false,failed);
            Assert(removed.NoticeRead && removed.Id=="" && official==10,"explicit signed withdrawal clears current notice");
            response=SignFeed(rsa,Feed("current",time+1,notice));
            client.Notice(auto,false,failed);
            Assert(official==11,"re-signing stale text cannot revive withdrawn notice");
            var onlyNotice=DeliveryProfile.Parse(TestOrigin+"|"+key+"|n",true);
            var noticeClient=new Delivery(onlyNotice,new DeliveryState(null),read,()=>time,()=>"CN");
            Assert(noticeClient.Use(auto,"n") && !noticeClient.Use(auto,"r") && noticeClient.Installer(auto)==null,
                "notice-only routing leaves installer and desktop metadata untouched");
            var packageClient=new Delivery(DeliveryProfile.Parse(TestOrigin+"|"+key+"|p",false),
                new DeliveryState(null),read,()=>time,()=>"CN");
            Assert(packageClient.Installer(auto)!=null && !packageClient.Use(auto,"r") && !packageClient.Use(auto,"n"),
                "installer can be routed independently of metadata and notices");
            bool auditShort=false;
            int audited=0;
            time+=21601;
            response=SignFeed(rsa,Feed("latest",time,"\"releases\":["+Package14(Version14)+"]"));
            var checkedRelease=client.Release(Version13,auto,false,quick=>{
                auditShort=quick;audited++;return Official14(new string('b',64));});
            client.Release(Version13,auto,false,quick=>{audited++;return new Updates();});
            Assert(audited==1 && auditShort && checkedRelease.MirrorExpiry==0,
                "background audit runs once after six hours and prefers official metadata");
            response=SignFeed(rsa,Feed("releases",time,"\"complete\":true,\"releases\":["+Package14(Version14)+"]"));
            client.Previous(Version14,auto,()=>{audited++;return null;});
            Assert(audited==2,"an index truncated at the installed release needs an official check");
            // 只使用临时签名。候选版比正式版新时应复核，不允许因旧清单提示降级。
            const string installed="1.0.20261228.15",future="1.0.20261229.16";
            var candidate=new Delivery(profile,new DeliveryState(null),read,()=>time,()=>"CN");
            response=SignFeed(rsa,Feed("latest",time,"\"releases\":["+Package14(Version13)+"]"));
            var stale=candidate.Release(installed,auto,false,fallback);
            Assert(!stale.ReleaseRead && !stale.NewVersion && official==12,".15 checks GitHub for a stale .13 mirror without downgrading");
            // 同一进程在镜像追平后不应重复回源，下一版通过镜像完成选包与摘要检查。
            response=SignFeed(rsa,Feed("latest",++time,"\"releases\":["+Package14(installed)+"]"));
            var equal=candidate.Release(installed,auto,false,fallback);
            Assert(equal.ReleaseRead && !equal.NewVersion && official==12,".15 accepts a matching mirror without an alert");
            response=SignFeed(rsa,Feed("latest",++time,"\"releases\":["+Package14(future)+"]"));
            var update=candidate.Release(installed,auto,false,fallback);
            var nextFile=Upgrade.Select(update,installed);
            Assert(update.NewVersion && update.Tag==future && candidate.Permits(update) && official==12 &&
                candidate.Installer(auto).Installer(future,nextFile)==TestOrigin+"/v1/desktop/"+future+"/"+nextFile.Name,
                ".15 selects a later signed update and mirror installer without GitHub");
            CheckDeliveryLedger(rsa,profile);
            CheckSourceFailures(profile);
        }
    }

    static Updates Official14(string digest)
    {
        var release=Updates.FromSigned(Version14,"",new ReleaseFile{
            Name="ClearBar-"+Version14+"-win-x64-Setup.exe",Size=1024,State="uploaded",Digest="sha256:"+digest,
            Url=Upgrade.Link+Version14+"/ClearBar-"+Version14+"-win-x64-Setup.exe"},Version13,false);
        return release;
    }

    static void CheckDeliveryLedger(RSA rsa,DeliveryProfile profile)
    {
        long stamp=1800000000,now=stamp;
        var path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ledger-"+Guid.NewGuid().ToString("N")+".txt");
        var content="\"releases\":["+Package14(Version14)+"]";
        var bytes=SignFeed(rsa,Feed("latest",stamp,content));
        const DeliveryMode auto=DeliveryMode.Auto;
        int reads=0;
        Func<Delivery> restart=()=>new Delivery(profile,new DeliveryState(path),delegate{
            reads++;return Tuple.Create(bytes,"\"cloud\"");},()=>now,()=>"CN");
        bool limited=false;
        Func<bool,Updates> offline=audit=>{limited=audit;return new Updates();};
        try
        {
            var client=restart();
            var confirmed=client.Release(Version13,auto,true,offline);
            Assert(limited && client.Permits(confirmed) && File.Exists(path),"manual mirror audit uses a short official timeout");
            var original=File.ReadAllText(path);
            Assert(!original.Contains(TestOrigin) && !original.Contains("A short change"),"ledger omits endpoints and public text");
            bytes=SignFeed(rsa,Feed("latest",stamp-1,content));
            client=restart();
            Assert(!client.Release(Version13,auto,false,offline).ReleaseRead && !limited,"older release replay rejected after restart");
            bytes=SignFeed(rsa,Feed("latest",stamp,content));
            Assert(InvalidFeed(()=>client.Release(Version13,auto,true,audit=>Official14(new string('c',64)))) &&
                !client.Permits(confirmed),"conflicting official digest locks pending install");
            client=restart();
            Assert(!client.Release(Version13,auto,false,offline).ReleaseRead && !client.Permits(confirmed),
                "conflict lock survives restart and a valid but disputed mirror");
            var match=client.Release(Version13,auto,true,audit=>Official14(new string('b',64)));
            Assert(client.Permits(match) && match.MirrorExpiry==0,"trusted confirmation recovers release checks");
            var expired=client.Release(Version13,auto,true,audit=>{now+=7200;return new Updates();});
            Assert(!expired.ReleaseRead && !client.Permits(confirmed),"a failed cross-check cannot extend signed validity");
            string item="\"commit\":\""+new string('a',40)+"\",\"changed\":"+now+",\"text\":\"Public text\",\"withdrawn\":false,\"pages\":0";
            bytes=SignFeed(rsa,Feed("current",now,item));
            var first=client.Notice(auto,false,(tag,audit)=>new Updates());
            Assert(first.Notice=="Public text","valid new notice after a release conflict");
            now++;
            var withdrawn=client.Notice(auto,true,(tag,audit)=>{
                var n=new Updates{NoticeETag="\"github\"",BackupTried=true};n.ReadNotice(new byte[0]);return n;});
            Assert(withdrawn.NoticeRead && withdrawn.Id=="","GitHub withdrawal supersedes signed mirror");
            bytes=SignFeed(rsa,Feed("current",++now,item));
            string validator=null;
            var recheck=client.Notice(auto,false,(tag,audit)=>{
                validator=tag;return new Updates{NoticeRead=true,NoticeUnchanged=true};});
            Assert(validator=="\"github\"" && recheck.Id=="" && !recheck.BackupTried,
                "304 from GitHub never reuses a mirror body or restarts a previous backup cooldown");
            client=restart();
            Assert(!client.Notice(auto,false,(tag,audit)=>new Updates()).NoticeRead,"withdrawal survives restart and a newly signed old commit");
            bytes=SignFeed(rsa,Feed("current",now,item.Replace("1800007200",now.ToString()).Replace("Public text","A new message")));
            Assert(client.Notice(auto,false,(tag,audit)=>new Updates()).Notice=="A new message","a later commit can announce again");
            int before=reads;
            client.Notice(DeliveryMode.GitHub,true,(tag,audit)=>new Updates());
            Assert(reads==before,"manual GitHub-only action makes no mirror request");
            File.WriteAllText(path,"truncated");
            client=restart();
            Assert(client.Release(Version13,auto,false,audit=>Official14(new string('b',64))).MirrorExpiry==0 &&
                !client.Permits(confirmed),"damaged ledger disables the mirror but not the official service");
        }
        finally {if(File.Exists(path)) File.Delete(path);}
    }

    static void CheckSourceFailures(DeliveryProfile profile)
    {
        var confirmed=new Updates();
        int attempts=0;
        confirmed.FetchNotice(null,true,(url,limit,tag)=>Tuple.Create(new byte[0],++attempts==1?"raw":"backup"));
        Assert(confirmed.NoticeRead && confirmed.Notice=="" && confirmed.NoticeETag=="raw" && attempts==2,
            "double-confirmed empty announcement retains its own ETag");
        var denied=new Updates();
        Assert(InvalidFeed(()=>denied.FetchNotice(null,true,(url,limit,tag)=>{
            if(url.Contains("raw.githubusercontent")) throw new WebException();
            return Tuple.Create(new byte[0],"empty");
        })) && !denied.NoticeRead,"an empty fallback after a timeout cannot withdraw an announcement");
        Assert(InvalidFeed(()=>new Updates().FetchNotice("one",false,(url,limit,tag)=>Tuple.Create((byte[])null,"two"))),
            "mispaired validators rejected");
        var order=new List<bool>();
        Upgrade.TransferSources(cloud=>{
            order.Add(cloud);
            if(order.Count<3) throw new WebException("offline",WebExceptionStatus.Timeout);
        },n=>{},CancellationToken.None,true);
        Assert(order.Count==3 && order[0] && !order[1] && order[2],"transient timeouts alternate sources within one budget");
        order.Clear();
        using(var stop=new CancellationTokenSource())
        {
            try{Upgrade.TransferSources(cloud=>{order.Add(cloud);throw new EndOfStreamException();},n=>stop.Cancel(),stop.Token,true);}
            catch(OperationCanceledException){}
            Assert(order.Count==1 && stop.IsCancellationRequested,"cancellation prevents a second source request");
        }
        foreach(var error in new Exception[]{new InvalidDataException(),new WebException("TLS",WebExceptionStatus.TrustFailure)})
        {
            order.Clear();
            try{Upgrade.TransferSources(cloud=>{order.Add(cloud);throw error;},n=>{},CancellationToken.None,true);}
            catch(Exception actual){if(actual!=error) throw;}
            Assert(order.Count==1,"security failures do not trigger a second download");
        }
        var now=DateTime.UtcNow;
        Assert(Updates.Cooldown("120",now)==TimeSpan.FromMinutes(2) && Updates.Cooldown("999999",now)==TimeSpan.FromDays(1)
            && Updates.Cooldown("ignored",now)==TimeSpan.Zero,"bounded Retry-After interval");
        var schedule=new NewsSchedule();
        int[] seconds={60,300,900,21600};
        for(int i=0;i<seconds.Length;i++)
        {
            schedule.BeginRelease(5000,360);
            schedule.ReleaseResult(5000,false);
            Assert(schedule.ReleaseAt==5000+1000*seconds[i],"retry budget step "+(i+1));
        }
        long time=1800000000;
        var offline=new Delivery(profile,new DeliveryState(null),delegate{throw new WebException();},()=>time,()=>"CN");
        int official=0;
        var release=offline.Release(Version13,DeliveryMode.Auto,false,audit=>{official++;return Official14(new string('b',64));});
        var message=offline.Notice(DeliveryMode.Auto,false,(tag,audit)=>{official++;var n=new Updates();n.ReadNotice(Encoding.UTF8.GetBytes("A"));return n;});
        Assert(release.NewVersion && message.Notice=="A" && official==2,"two independent cloud failures recover on GitHub");
        var scheduleOff=new NewsSchedule();
        Assert(scheduleOff.Due(10000,false,false)==0 && scheduleOff.Due(10000,true,false)==1 &&
            scheduleOff.Due(10000,false,true)==2,"disabled channels stay idle independently");
    }
}
