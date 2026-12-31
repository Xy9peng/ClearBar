// 2026/12/28 10:44:53  Xy9peng  保留单公钥兼容，更新与公告信任最多两台独立签名设备。
using System;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace ClearBar
{
    internal enum DeliveryMode { Auto, PreferCloud, GitHub }

    // 仅构建时嵌入。没有发行配置的源码构建保持原有 GitHub 行为。
    internal sealed class DeliveryProfile
    {
        internal readonly string Origin,Feeds;
        readonly byte[][] moduli;
        DeliveryProfile(string origin,string feeds,byte[][] keys){Origin=origin;Feeds=feeds;moduli=keys;}

        internal static DeliveryProfile Load()
        {
            try
            {
                using(var source=typeof(DeliveryProfile).Assembly.GetManifestResourceStream("Delivery.public"))
                {
                    if(source==null || source.Length>1280) return null;
                    using(var input=new StreamReader(source)) return Parse(input.ReadToEnd(),!Upgrade.SupportsUpdate);
                }
            }
            catch(Exception error){Diagnostics.Trace(Step.MirrorState,0,0,error);return null;}
        }

        internal static DeliveryProfile Parse(string resource,bool store)
        {
            var parts=(resource??"").Split('|');
            if(parts.Length!=3 ||
                !Regex.IsMatch(parts[0],@"\Ahttps://[a-z0-9][a-z0-9-]{0,48}-[0-9]{5,12}\.cos\.ap-shanghai\.myqcloud\.com\z") ||
                parts[1].Length>1025 ||
                parts[2].Length==0 || !Regex.IsMatch(parts[2],@"\Ar?n?p?\z") || (store && parts[2]!="n"))
                throw new InvalidDataException();
            // 仅从嵌入资源加载信任列表，远端清单不能指定或追加公钥。
            var pins=parts[1].Split(',');
            if(pins.Length>2 || (pins.Length==2 && pins[0]==pins[1])) throw new InvalidDataException();
            var keys=new byte[pins.Length][];
            for(int i=0;i<pins.Length;i++)
            {
                if(!Regex.IsMatch(pins[i],@"\A[A-Za-z0-9+/]{512}\z")) throw new InvalidDataException();
                var bytes=Convert.FromBase64String(pins[i]);
                if(bytes[0]<128 || (bytes[bytes.Length-1]&1)==0) throw new InvalidDataException();
                keys[i]=bytes;
            }
            return new DeliveryProfile(parts[0],parts[2],keys);
        }

        internal bool Verify(byte[] payload,byte[] signature)
        {
            if(signature.Length!=moduli[0].Length) return false;
            foreach(var modulus in moduli)
            {
                using(var rsa=RSA.Create())
                {
                    rsa.ImportParameters(new RSAParameters{Modulus=modulus,Exponent=new byte[]{1,0,1}});
                    if(rsa.VerifyData(payload,signature,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1)) return true;
                }
            }
            return false;
        }

#if !MSIX
        internal string Installer(string tag,ReleaseFile file)
        {
            Updates.ParseVersion(tag);
            var name="ClearBar-"+tag.TrimStart('v')+"-win-x64-Setup.exe";
            if(!Feeds.Contains("p") || file.Name!=name) throw new InvalidDataException();
            return Origin+"/v1/desktop/"+tag.TrimStart('v')+"/"+name;
        }
#endif
    }

    // 信封只负责传送原始签名字节。验证成功之前不解释正文或构造下载路径。
    [DataContract]
    internal sealed class SignedFeed
    {
        internal const int Limit=256*1024;
        [DataContract] sealed class Envelope
        {
            [DataMember(IsRequired=true)] internal string payload {get;set;}
            [DataMember(IsRequired=true)] internal string signature {get;set;}
        }
        [DataMember(IsRequired=true)] internal int schema {get;set;}
        [DataMember(IsRequired=true)] internal string kind {get;set;}
        // serial 为签署时的 UTC Unix 秒，每类清单独立递增。
        [DataMember(IsRequired=true)] internal long serial {get;set;}
        [DataMember(IsRequired=true)] internal long expires {get;set;}
#if !MSIX
        [DataMember] internal Package[] releases {get;set;}
        [DataMember] internal bool complete {get;set;}
#endif
        [DataMember] internal string commit {get;set;}
        [DataMember] internal long changed {get;set;}
        [DataMember] internal string text {get;set;}
        [DataMember] internal bool? withdrawn {get;set;}
        [DataMember] internal int pages {get;set;}
        [DataMember] internal int page {get;set;}
        [DataMember] internal Entry[] entries {get;set;}
        internal string Fingerprint {get;private set;}

#if !MSIX
        [DataContract]
        internal sealed class Package
        {
            [DataMember(IsRequired=true)] internal string tag {get;set;}
            [DataMember(IsRequired=true)] internal string arch {get;set;}
            [DataMember(IsRequired=true)] internal string name {get;set;}
            [DataMember(IsRequired=true)] internal long bytes {get;set;}
            [DataMember(IsRequired=true)] internal string sha256 {get;set;}
            [DataMember] internal string notes {get;set;}

            internal Updates AsRelease(string local,bool previous)
            {
                if(arch!="x64" || (notes??"").Length>800 || !Regex.IsMatch(sha256??"", @"\A[0-9a-f]{64}\z"))
                    throw new InvalidDataException();
                return Updates.FromSigned(tag,notes,new ReleaseFile{
                    Name=name,Size=bytes,State="uploaded",Digest="sha256:"+sha256,
                    Url=Upgrade.Link+tag+"/"+name},local,previous);
            }
        }

#endif
        [DataContract]
        internal sealed class Entry
        {
            [DataMember(IsRequired=true)] internal long time {get;set;}
            [DataMember(IsRequired=true)] internal string text {get;set;}
        }

        static T Decode<T>(byte[] bytes) where T:class
        {
            if(bytes==null || bytes.Length==0 || bytes.Length>Limit) throw new InvalidDataException();
            using(var stream=new MemoryStream(bytes,false))
            {
                var item=(T)new DataContractJsonSerializer(typeof(T)).ReadObject(stream);
                if(item==null) throw new InvalidDataException();
                return item;
            }
        }

        internal static SignedFeed Open(DeliveryProfile profile,byte[] bytes,string expected,long now)
        {
            var phase=NetPoint.FeedSchema;
            return OpenTracked(profile,bytes,expected,now,ref phase);
        }

        internal static SignedFeed OpenTracked(DeliveryProfile profile,byte[] bytes,string expected,long now,ref NetPoint phase)
        {
            phase=NetPoint.FeedSchema;
            var envelope=Decode<Envelope>(bytes);
            var payload=Convert.FromBase64String(envelope.payload??"");
            phase=NetPoint.FeedVerify;
            if(!profile.Verify(payload,Convert.FromBase64String(envelope.signature??""))) throw new InvalidDataException();
            phase=NetPoint.FeedSchema;
            var feed=Decode<SignedFeed>(payload);
            if(feed.kind!=expected || feed.schema!=1) throw new InvalidDataException();
            phase=NetPoint.FeedTime;
            feed.CheckTime(now);
            using(var sha=SHA256.Create())
                feed.Fingerprint=BitConverter.ToString(sha.ComputeHash(payload)).Replace("-","");
            return feed;
        }

        internal void CheckTime(long now)
        {
            if(serial<=0 || serial>now+300 || expires<=now || expires<=serial || expires-serial>31L*86400)
                throw new InvalidDataException();
        }

#if !MSIX
        internal Updates Latest(string local)
        {
            if(kind!="latest" || releases==null || releases.Length!=1 || releases[0]==null) throw new InvalidDataException();
            return releases[0].AsRelease(local,false);
        }

        // 完整索引必须严格降序、覆盖本机版本，先找相邻项再验证附件，失败时不可越过该项。
        internal Updates Previous(string local)
        {
            if(kind!="releases" || !complete || releases==null || releases.Length==0 || releases.Length>200)
                throw new InvalidDataException();
            var installed=Updates.ParseVersion(local);
            Version prior=null;
            int position=-1;
            for(int i=0;i<releases.Length;i++)
            {
                if(releases[i]==null) throw new InvalidDataException();
                var current=Updates.ParseVersion(releases[i].tag);
                if(prior!=null && current>=prior) throw new InvalidDataException();
                if(current==installed) position=i;
                prior=current;
            }
            if(position<0) throw new InvalidDataException();
            return position+1==releases.Length?null:releases[position+1].AsRelease(local,true);
        }

#endif
        static Updates PlainText(string body)
        {
            if(body==null) throw new InvalidDataException();
            var notice=new Updates();
            notice.ReadNotice(new UTF8Encoding(false,true).GetBytes(body));
            return notice;
        }

        internal Updates Notice()
        {
            if(kind!="current" || !Regex.IsMatch(commit??"", @"\A[0-9a-f]{40}\z") || !withdrawn.HasValue ||
                changed<=0 || changed>serial || pages<0 || pages>NoticeHistory.Capacity/NoticeHistory.PageSize)
                throw new InvalidDataException();
            var notice=PlainText(text);
            if(withdrawn.Value!=(notice.Id.Length==0) || (withdrawn.Value && text.Length!=0)) throw new InvalidDataException();
            return notice;
        }

        internal string PagePath(int number)
        {
            if(kind!="current" || number<1 || number>pages || !Regex.IsMatch(commit??"", @"\A[0-9a-f]{40}\z"))
                throw new InvalidDataException();
            return "/v1/notices/"+serial.ToString(CultureInfo.InvariantCulture)+"/"+commit+
                "/page-"+number.ToString(CultureInfo.InvariantCulture)+".json";
        }

        internal NoticeHistory History(SignedFeed current,int number)
        {
            if(kind!="history" || page!=number || commit!=current.commit || serial!=current.serial ||
                number<1 || number>current.pages || entries==null || entries.Length==0 ||
                entries.Length>NoticeHistory.PageSize || (number<current.pages && entries.Length!=NoticeHistory.PageSize))
                throw new InvalidDataException();
            var history=new NoticeHistory{More=number<current.pages};
            long prior=serial;
            foreach(var entry in entries)
            {
                if(entry==null || entry.time<=0 || entry.time>prior) throw new InvalidDataException();
                var item=PlainText(entry.text);
                if(item.Id.Length==0) throw new InvalidDataException();
                history.Add(item,DateTimeOffset.FromUnixTimeSeconds(entry.time).UtcDateTime);
                prior=entry.time;
            }
            return history;
        }
    }
}
