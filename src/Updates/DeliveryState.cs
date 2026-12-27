using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace ClearBar
{
    // 仅存版本、序号、时间和摘要。序号写入失败时不使用镜像，仍允许官方查询。
    internal sealed class DeliveryState
    {
        readonly string path;
        readonly object gate=new object();
        readonly long[] serial=new long[3];
        readonly string[] fingerprint={"","",""};
        string tag="",digest="",officialId="";
        long size,observed;
        bool unavailable,blocked;

        internal DeliveryState(string file)
        {
            path=file;
            if(path==null) return;
            try
            {
                var info=new FileInfo(path);
                if(!info.Exists) return;
                if(info.Length>2048 || (info.Attributes&FileAttributes.ReparsePoint)!=0) throw new InvalidDataException();
                var lines=File.ReadAllLines(path);
                if(lines.Length!=13 || lines[0]!="delivery-v1" || (lines[12]!="0" && lines[12]!="1"))
                    throw new InvalidDataException();
                for(int i=0;i<serial.Length;i++)
                {
                    serial[i]=Number(lines[1+2*i]);
                    fingerprint[i]=lines[2+2*i];
                    if(serial[i]==0?fingerprint[i]!="":!IsHash(fingerprint[i])) throw new InvalidDataException();
                }
                tag=lines[7];digest=lines[8];size=Number(lines[9]);officialId=lines[10];observed=Number(lines[11]);
                blocked=lines[12]=="1";
                if(tag.Length>0) Updates.ParseVersion(tag);
                if((digest!="" && (!IsHash(digest) || size==0 || tag=="")) || (digest=="" && size!=0) ||
                    (officialId!="" && officialId!="-" && !IsHash(officialId))) throw new InvalidDataException();
            }
            catch(Exception error)
            {
                unavailable=true;
                Diagnostics.Trace(Step.MirrorState,0,0,error);
            }
        }

        static long Number(string value){return long.Parse(value,NumberStyles.None,CultureInfo.InvariantCulture);}
        static bool IsHash(string value){return Regex.IsMatch(value,@"\A[0-9A-F]{64}\z");}
        static string Format(long number){return number.ToString(CultureInfo.InvariantCulture);}

        void Save()
        {
            if(path==null) return;
            try
            {
                if(File.Exists(path) && (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0) throw new IOException();
                Engine.WriteSettings(path,new[]{ "delivery-v1",Format(serial[0]),fingerprint[0],Format(serial[1]),fingerprint[1],
                    Format(serial[2]),fingerprint[2],tag,digest,Format(size),officialId,Format(observed),blocked?"1":"0" });
            }
            catch(Exception error)
            {
                unavailable=true;
                Diagnostics.Trace(Step.MirrorState,0,0,error);
            }
        }

        bool Validate(SignedFeed feed,int slot)
        {
            if(unavailable || feed.serial<serial[slot] ||
                (feed.serial==serial[slot] && fingerprint[slot]!=feed.Fingerprint)) throw new InvalidDataException();
            return feed.serial>serial[slot];
        }

        void Advance(SignedFeed feed,int slot)
        {
            serial[slot]=feed.serial;
            fingerprint[slot]=feed.Fingerprint;
            Save();
            if(unavailable) throw new IOException();
        }

#if !MSIX
        // 旧窗口和已排队的通知也必须服从最新核验结果。
        internal bool Permits(Updates release)
        {
            lock(gate)
            {
                if(release.PreviousVersion && release.MirrorExpiry==0 && (tag=="" ||
                    Updates.ParseVersion(release.Tag)!=Updates.ParseVersion(tag))) return true;
                if(unavailable) return release.MirrorExpiry==0 && !blocked;
                if(blocked) return false;
                if(tag=="" || (release.PreviousVersion && Updates.ParseVersion(release.Tag)!=Updates.ParseVersion(tag))) return true;
                if(Updates.ParseVersion(release.Tag)!=Updates.ParseVersion(tag) || digest=="") return false;
                try
                {
                    var file=Upgrade.SelectAsset(release);
                    return size==file.Size && string.Equals(file.Digest,"sha256:"+digest,StringComparison.OrdinalIgnoreCase);
                }
                catch(InvalidDataException){return false;}
            }
        }

        void Reject(bool official)
        {
            if(official && !blocked){blocked=true;Save();}
            throw new InvalidDataException();
        }

        // 一份已确认的附件在相同版本下不能被另一来源替换。仅标签的备用页不能抹掉已确认的摘要。
        internal void Release(Updates release,SignedFeed feed)
        {
            lock(gate)
            {
                if(unavailable && feed==null) return;
                bool advance=feed!=null && Validate(feed,0);
                var version=Updates.ParseVersion(release.Tag);
                int comparison=tag.Length==0?1:version.CompareTo(Updates.ParseVersion(tag));
                if(comparison<0) Reject(feed==null);
                ReleaseFile file=null;
                if(!release.WebOnly && release.Assets!=null)
                {
                    try{file=Upgrade.SelectAsset(release);}
                    catch(InvalidDataException){if(feed!=null) throw;}
                }
                string hash=file==null?"":file.Digest.Substring(7).ToUpperInvariant();
                if(comparison==0 && file!=null && digest.Length>0 && (hash!=digest || size!=file.Size))
                    Reject(feed==null);
                // 冲突后只接受 GitHub 明确确认原附件或更高版本的有效附件。
                if(blocked && (feed!=null || file==null)) throw new InvalidDataException();
                bool changed=blocked || comparison>0 || (digest.Length==0 && file!=null);
                blocked=false;
                if(changed){tag=release.Tag;digest=hash;size=file==null?0:file.Size;}
                if(advance) Advance(feed,0);
                else if(changed) Save();
            }
        }

        internal void Index(SignedFeed feed)
        {
            lock(gate)
            {
                if(blocked) throw new InvalidDataException();
                bool advance=Validate(feed,1);
                var top=feed.releases[0];
                if(tag.Length>0)
                {
                    var head=Updates.ParseVersion(tag);
                    if(Updates.ParseVersion(top.tag)<head) throw new InvalidDataException();
                    bool present=false;
                    foreach(var item in feed.releases)
                    {
                        if(Updates.ParseVersion(item.tag)!=head) continue;
                        present=true;
                        if(digest!="" && (item.bytes!=size || !string.Equals(item.sha256,digest,StringComparison.OrdinalIgnoreCase)))
                            throw new InvalidDataException();
                    }
                    if(!present) throw new InvalidDataException();
                }
                if(advance) Advance(feed,1);
            }
        }

#endif
        // GitHub 确认的撤下或不同正文形成时间下界。单纯重签旧提交不能把旧公告重新置顶。
        internal void Notice(Updates notice,SignedFeed feed,long now)
        {
            string id=notice.Id==""?"-":notice.Id;
            lock(gate)
            {
                if(feed==null)
                {
                    if(unavailable || notice.NoticeUnchanged || officialId==id && observed!=0) return;
                    officialId=id;
                    observed=now;
                    Save();
                    return;
                }
                bool advance=Validate(feed,2);
                if(officialId!="" && id!=officialId && feed.changed<=observed) throw new InvalidDataException();
                if(advance)
                {
                    if(id!=officialId || feed.changed>observed){officialId=id;observed=feed.changed;}
                    Advance(feed,2);
                }
            }
        }
    }
}
