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
    // 只接受最新正式版的版本号与纯文本公告，不读取下载地址、命令或脚本。
    [DataContract]
    internal sealed class Updates
    {
        internal const string Page="https://github.com/Xy9peng/ClearBar/releases/latest";
        const string Endpoint="https://api.github.com/repos/Xy9peng/ClearBar/releases/latest";
        const int Limit=256*1024;

        [DataMember(Name="tag_name",IsRequired=true)] internal string Tag {get;set;}
        [DataMember(Name="body")] string body {get;set;}
        [DataMember(Name="draft",IsRequired=true)] bool draft {get;set;}
        [DataMember(Name="prerelease",IsRequired=true)] bool preview {get;set;}
        internal string Notice="",Id="";
        internal bool NewVersion,ReleaseRead,NoticeRead;
        // 只有请求过而未成功的通道才提示异常，主动关闭的通道不会被误报为离线。
        internal string FailedChannel;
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

        /// <summary>从 json 读取正式发布，与本机 local 比较。只识别发布说明内的限长公告，返回结果，不访问网络。</summary>
        internal static Updates Decode(byte[] json,string local)
        {
            if(json.Length>Limit){throw new InvalidDataException();}
            Updates result;
            using(var stream=new MemoryStream(json,false))
            {
                result=(Updates)new DataContractJsonSerializer(typeof(Updates)).ReadObject(stream);
            }
            if(result==null || result.draft || result.preview){throw new InvalidDataException();}
            result.NewVersion=ParseVersion(result.Tag)>ParseVersion(local);
            // 反序列化时不会调用字段初始值。无标记的旧版仍可检查更新。
            result.Id=result.Notice="";
            var match=Regex.Match(result.body??"",@"<!-- ClearBar:([A-Za-z0-9_-]{1,48}) -->([\s\S]{1,800}?)<!-- /ClearBar -->",RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(200));
            if(match.Success)
            {
                result.Notice=Regex.Replace(match.Groups[2].Value,@"[\p{Cc}\p{Cf}]+"," ").Trim();
                if(result.Notice.Length!=0){result.Id=match.Groups[1].Value;}
            }
            return result;
        }

        /// <summary>在后台读取固定 GitHub 端点，限制超时、重定向及响应大小。local 为本机产品版本，返回解析结果。</summary>
        internal static Updates Fetch(string local,bool releases,bool notices)
        {
            Updates result=new Updates{Tag=""};
            if(releases)
            {
                try
                {
                    result=Decode(Download(Endpoint,Limit),local);
                    result.ReleaseRead=true;
                    result.Id=result.Notice="";
                }
                catch(Exception error){result.FailedChannel="Update";TaskbarGuard.Log("release read",error);}
            }
            if(notices)
            {
                try {result.ReadNotice(Download(Bulletin,4096));}
                catch(Exception error){result.FailedChannel="Notice";TaskbarGuard.Log("notice read",error);}
            }
            if(!result.ReleaseRead && !result.NoticeRead){throw new InvalidDataException();}
            return result;
        }

        /// <summary>从固定的 url 读取最多 limit 字节。禁用重定向，返回响应字节，不访问磁盘。</summary>
        static byte[] Download(string url,int limit)
        {
            // 旧框架默认只启用早期 TLS。本进程使用 TLS 1.2，保留系统证书校验。
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            var request=(HttpWebRequest)WebRequest.Create(url);
            request.UserAgent="ClearBar";
            request.Accept=url==Endpoint?"application/vnd.github+json":"text/plain";
            request.AllowAutoRedirect=false;
            request.Timeout=12000;
            request.ReadWriteTimeout=12000;
            using(var response=(HttpWebResponse)request.GetResponse())
            using(var stream=response.GetResponseStream())
            using(var output=new MemoryStream())
            {
                if(response.StatusCode!=HttpStatusCode.OK || response.ContentLength>limit){throw new InvalidDataException();}
                byte[] buffer=new byte[8192];
                int count;
                while((count=stream.Read(buffer,0,buffer.Length))>0)
                {
                    if(output.Length+count>limit){throw new InvalidDataException();}
                    output.Write(buffer,0,count);
                }
                return output.ToArray();
            }
        }

        /// <summary>与本机上次已提示的版本 tag 和公告 id 比对，返回是否需要托盘提醒，不写入文件。</summary>
        internal bool Unseen(string tag,string id)
        {
            return (NewVersion && Tag!=tag) || (Id.Length>0 && Id!=id);
        }
    }
}
