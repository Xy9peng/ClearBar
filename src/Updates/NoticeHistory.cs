using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;

namespace ClearBar
{
    // 只保存公开公告正文和 UTC 时间，不把提交人或本地历史加入诊断。
    internal sealed class NoticeHistory
    {
        internal const int Capacity=30,PageSize=10;
        internal sealed class Item
        {
            internal string Text,Id;
            internal DateTime Time;
            internal bool Received;
        }
        internal readonly List<Item> Items=new List<Item>();
        internal bool More,Incomplete;

        internal void Add(Updates notice,DateTime when,bool received=false)
        {
            if(!notice.NoticeRead || string.IsNullOrEmpty(notice.Id)) return;
            var existing=Items.Find(x=>x.Id==notice.Id);
            // 暂用接收时间。公开历史到达后优先采用提交时间，避免每次刷新重写日期。
            if(existing!=null && (!existing.Received && received ||
                existing.Received==received && existing.Time>=when)) return;
            if(existing!=null) Items.Remove(existing);
            Items.Add(new Item{Text=notice.Notice,Id=notice.Id,Time=when,Received=received});
            Items.Sort((x,y)=>y.Time.CompareTo(x.Time));
            if(Items.Count>Capacity) Items.RemoveAt(Capacity);
        }

        internal void Merge(NoticeHistory history)
        {
            foreach(var item in history.Items)
            {
                var notice=new Updates();
                notice.ReadNotice(Encoding.UTF8.GetBytes(item.Text));
                Add(notice,item.Time,item.Received);
            }
        }

        internal static readonly string PathName=Path.Combine(Path.GetDirectoryName(Engine.NoticeState),"notice-history.txt");

        internal static NoticeHistory Read(string path)
        {
            var history=new NoticeHistory();
            try
            {
                var file=new FileInfo(path);
                if(!file.Exists || file.Length>192*1024 || (file.Attributes&FileAttributes.ReparsePoint)!=0) return history;
                foreach(var line in File.ReadLines(path))
                {
                    if(history.Items.Count==Capacity) break;
                    DateTime time;
                    if(line.Length<17 || line.Length>5500 || (line[14]!=' ' && line[14]!='~') ||
                        !DateTime.TryParseExact(line.Substring(0,14),"yyyyMMddHHmmss",CultureInfo.InvariantCulture,
                            DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal,out time)) continue;
                    try
                    {
                        var notice=new Updates();
                        notice.ReadNotice(Convert.FromBase64String(line.Substring(15)));
                        history.Add(notice,time,line[14]=='~');
                    }
                    catch(FormatException){}
                    catch(InvalidDataException){}
                    catch(DecoderFallbackException){}
                }
            }
            catch(IOException){}
            catch(UnauthorizedAccessException){}
            return history;
        }

        internal void Save(string path)
        {
            var lines=Items.ConvertAll(x=>x.Time.ToString("yyyyMMddHHmmss",CultureInfo.InvariantCulture)+(x.Received?"~":" ")+
                Convert.ToBase64String(Encoding.UTF8.GetBytes(x.Text)));
            Engine.WriteSettings(path,lines.ToArray());
        }

        [DataContract] sealed class Revision
        {
            [DataMember] internal string sha { get; set; }
            [DataMember] internal Metadata commit { get; set; }
        }
        [DataContract] sealed class Metadata { [DataMember] internal Stamp committer { get; set; } }
        [DataContract] sealed class Stamp { [DataMember] internal string date { get; set; } }

        // 用户主动展开历史后才回溯。每页至多十条，只取固定仓库、通过校验的提交中的 NOTICE.txt。
        internal static NoticeHistory Load(int page,Func<string,int,byte[]> read)
        {
            if(page<1 || page>Capacity/PageSize) throw new ArgumentOutOfRangeException("page");
            const string api="https://api.github.com/repos/Xy9peng/ClearBar/commits?sha=main&path=NOTICE.txt&per_page=10&page=";
            const string raw="https://raw.githubusercontent.com/Xy9peng/ClearBar/";
            var result=new NoticeHistory();
            try
            {
                var data=read(api+page.ToString(CultureInfo.InvariantCulture),256*1024);
                var changes=Diagnostics.Measure(Step.Revisions,delegate
                {
                    using(var stream=new MemoryStream(data,false))
                    {
                        var items=(Revision[])new DataContractJsonSerializer(typeof(Revision[])).ReadObject(stream);
                        if(items==null || items.Length>PageSize) throw new InvalidDataException();
                        return items;
                    }
                });
                result.More=changes.Length==PageSize && page<Capacity/PageSize;
                foreach(var revision in changes)
                {
                    DateTime date;
                    if(revision==null || revision.commit==null || revision.commit.committer==null ||
                        !Regex.IsMatch(revision.sha??"",@"\A[0-9a-f]{40}\z") ||
                        !DateTime.TryParseExact(revision.commit.committer.date,"yyyy-MM-dd'T'HH:mm:ss'Z'",CultureInfo.InvariantCulture,
                            DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out date))
                    {
                        result.Incomplete=true;
                        Diagnostics.Trace(Step.Revisions,0,0,new InvalidDataException());
                        continue;
                    }
                    try
                    {
                        var notice=new Updates();
                        byte[] body;
                        try {body=read(raw+revision.sha+"/NOTICE.txt",4096);}
                        catch(Exception error)
                        {
                            if(!(error is System.Net.WebException) && !(error is IOException) &&
                                !(error is InvalidDataException)) throw;
                            body=read(Updates.NoticeContent+revision.sha,4096);
                        }
                        Diagnostics.Measure(Step.ArchiveText,delegate{notice.ReadNotice(body);return true;});
                        result.Add(notice,date);
                    }
                    catch(InvalidDataException){result.Incomplete=true;}
                    catch(DecoderFallbackException){result.Incomplete=true;}
                    catch(System.Net.WebException error)
                    {
                        result.Incomplete=true;
                        var response=error.Response as System.Net.HttpWebResponse;
                        if(response==null || response.StatusCode!=System.Net.HttpStatusCode.NotFound) break;
                    }
                }
            }
            catch(Exception){result.Incomplete=true;}
            return result;
        }
    }
}
