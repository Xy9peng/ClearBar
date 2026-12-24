// 2026/12/24 14:09:53  Xy9peng  全部反馈使用同一份可预览诊断快照，经原服务正文传输。
// 2026/12/24 10:12:12  Xy9peng  只传输用户明确提交的分类、表单和版本。
using System;
using System.IO;
using System.Net;
using System.Text;

namespace ClearBar
{
    internal static class Feedback
    {
        /// <summary>验证类别 type、标题 title、详情 body、可选回复地址 contact 、版本 version 及确认的诊断 snapshot。返回表单或空值，不读取设备标识。</summary>
        internal static string Encode(int type,string title,string body,string contact,string version,string snapshot)
        {
            title=title.Trim();
            body=body.Trim();
            contact=contact.Trim();
            if(string.IsNullOrWhiteSpace(snapshot) || snapshot.Length>Diagnostics.MaxReport){return null;}
            if(type<0 || type>3 || title.Length<1 || title.Length>80 || body.Length<1 || body.Length>3000 ||
                contact.Length>150 || title.IndexOfAny(new[]{'\r','\n'})>=0 ||
                (contact.Length>0 && !System.Text.RegularExpressions.Regex.IsMatch(contact,@"\A[^\s@,;<>]+@[^\s@,;<>]+\.[^\s@,;<>]+\z")))
            {
                return null;
            }
            // 使用旧服务已支持的正文格式，不启用额外上传通道，四种类别都必须含诊断。
            body+="\n\n── ClearBar Diagnostics ──\n"+snapshot;
            if(body.Length>3000){return null;}
            return "kind="+type+"&title="+Uri.EscapeDataString(title)+"&body="+Uri.EscapeDataString(body)+
                "&contact="+Uri.EscapeDataString(contact)+"&version="+Uri.EscapeDataString(version);
        }

        /// <summary>只使用构建时配置的 Google 部署地址，返回地址或空值。不接受配置文件指定收件人，无参数。</summary>
        internal static string Endpoint()
        {
            using(var stream=typeof(Feedback).Assembly.GetManifestResourceStream("Feedback.url"))
            {
                if(stream==null){return null;}
                using(var reader=new StreamReader(stream))
                {
                    string url=reader.ReadToEnd().Trim();
                    return System.Text.RegularExpressions.Regex.IsMatch(url,@"\Ahttps://script\.google\.com/macros/s/[\w-]+/exec\z")?url:null;
                }
            }
        }

        /// <summary>向部署地址 endpoint 一次性发送 payload。只对 Google 内容域发起无正文的结果查询，返回收件服务确认。</summary>
        internal static bool Post(string endpoint,string payload)
        {
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            var request=(HttpWebRequest)WebRequest.Create(endpoint);
            request.Method="POST";
            request.Timeout=request.ReadWriteTimeout=18000;
            request.AllowAutoRedirect=false;
            request.ContentType="application/x-www-form-urlencoded; charset=UTF-8";
            byte[] data=Encoding.UTF8.GetBytes(payload);
            request.ContentLength=data.Length;
            using(var stream=request.GetRequestStream()){stream.Write(data,0,data.Length);}
            using(var response=(HttpWebResponse)request.GetResponse())
            {
                Uri result;
                if(((int)response.StatusCode!=302 && (int)response.StatusCode!=303) ||
                    !Uri.TryCreate(response.Headers["Location"],UriKind.Absolute,out result) ||
                    result.Scheme!="https" || result.Host!="script.googleusercontent.com" || !result.IsDefaultPort)
                {
                    return false;
                }
                var read=(HttpWebRequest)WebRequest.Create(result);
                read.AllowAutoRedirect=false;
                read.Timeout=read.ReadWriteTimeout=12000;
                using(var reply=(HttpWebResponse)read.GetResponse())
                using(var reader=new StreamReader(reply.GetResponseStream()))
                {
                    var token=new char[32];
                    int count=reader.ReadBlock(token,0,token.Length);
                    return reply.StatusCode==HttpStatusCode.OK && new string(token,0,count).Trim()=="ClearBar.OK";
                }
            }
        }
    }
}
