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
        internal bool NewVersion;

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
        internal static Updates Fetch(string local)
        {
            // 旧框架默认只启用早期 TLS。本进程使用 TLS 1.2，保留系统证书校验。
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            var request=(HttpWebRequest)WebRequest.Create(Endpoint);
            request.UserAgent="ClearBar";
            request.Accept="application/vnd.github+json";
            request.AllowAutoRedirect=false;
            request.Timeout=12000;
            request.ReadWriteTimeout=12000;
            using(var response=(HttpWebResponse)request.GetResponse())
            using(var stream=response.GetResponseStream())
            using(var output=new MemoryStream())
            {
                if(response.StatusCode!=HttpStatusCode.OK || response.ContentLength>Limit){throw new InvalidDataException();}
                byte[] buffer=new byte[8192];
                int count;
                while((count=stream.Read(buffer,0,buffer.Length))>0)
                {
                    if(output.Length+count>Limit){throw new InvalidDataException();}
                    output.Write(buffer,0,count);
                }
                return Decode(output.ToArray(),local);
            }
        }

        /// <summary>与本机上次已提示的版本 tag 和公告 id 比对，返回是否需要托盘提醒，不写入文件。</summary>
        internal bool Unseen(string tag,string id)
        {
            return (NewVersion && Tag!=tag) || (Id.Length>0 && Id!=id);
        }
    }
}
