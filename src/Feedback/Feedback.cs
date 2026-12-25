// 2026/12/25 12:01:40  Xy9peng  上传和回执共用取消信号。限制用户等待时间，不自动重发已提交的反馈。
// 2026/12/25 10:16:42  Xy9peng  共用 Google HTTPS 通道，分离统计回执及反馈诊断。
// 2026/12/24 14:09:53  Xy9peng  全部反馈使用同一份可预览诊断快照，经原服务正文传输。
// 2026/12/24 10:12:12  Xy9peng  只传输用户明确提交的分类、表单和版本。
using System;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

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
            // 纯文字反馈保留原协议，四种类别都必须含诊断。
            body+="\n\n── ClearBar Diagnostics ──\n"+snapshot;
            if(body.Length>3000){return null;}
            return "kind="+type+"&title="+Uri.EscapeDataString(title)+"&body="+Uri.EscapeDataString(body)+
                "&contact="+Uri.EscapeDataString(contact)+"&version="+Uri.EscapeDataString(version);
        }

        static string WebSafe(byte[] bytes)
        {
            return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+','-').Replace('/','_');
        }

        internal static string IncludeFiles(string form,FeedbackFile[] files,string detail="")
        {
            if(files.Length==0 && detail.Length==0) return form;
            if(!FeedbackFile.Fits(new FeedbackFile[0],files)) throw new InvalidDataException();
            // 旧服务会拒绝新类别前缀，防止忽略小附件却返回纯文本成功。
            var result=new StringBuilder(form.Replace("kind=","kind=files"));
            result.Append("&count=").Append(files.Length);
            if(detail.Length!=0)
            {
                byte[] bytes=Encoding.UTF8.GetBytes(detail);
                if(bytes.Length>Diagnostics.MaxDetail) throw new InvalidDataException();
                result.Append("&diag=").Append(WebSafe(bytes));
            }
            for(int i=0;i<files.Length;i++)
            {
                var file=files[i];
                if(file.Type!="png" && file.Type!="jpg" && file.Type!="txt") throw new InvalidDataException();
                result.Append("&type").Append(i).Append('=').Append(file.Type);
                result.Append("&file").Append(i).Append('=').Append(WebSafe(file.Bytes));
            }
            return result.ToString();
        }

        /// <summary>只使用构建时配置的 Google 部署地址，count 指定统计通道，返回地址或空值，不接受外部路径。</summary>
        internal static string Endpoint(bool count=false)
        {
            using(var stream=typeof(Feedback).Assembly.GetManifestResourceStream(count?"Count.url":"Feedback.url"))
            {
                if(stream==null){return null;}
                using(var reader=new StreamReader(stream))
                {
                    string url=reader.ReadToEnd().Trim();
                    return System.Text.RegularExpressions.Regex.IsMatch(url,@"\Ahttps://script\.google\.com/macros/s/[\w-]+/exec\z")?url:null;
                }
            }
        }

        /// <summary>在工作线程执行一次 send。stop 由界面取消，milliseconds 限制总等待时长。取消和超时均保留草稿。</summary>
        internal static async Task<bool> SendOnce(Func<CancellationToken,bool> send,CancellationTokenSource stop,int milliseconds)
        {
            var token=stop.Token;
            var work=Task.Run(delegate
            {
                try
                {
                    token.ThrowIfCancellationRequested();
                    return send(token);
                }
                catch(Exception error)
                {
                    if(!token.IsCancellationRequested){TaskbarGuard.Log("feedback transport",error);}
                    return false;
                }
            });
            var elapsed=Task.Delay(milliseconds,token);
            if(await Task.WhenAny(work,elapsed).ConfigureAwait(false)==work)
            {
                return await work.ConfigureAwait(false);
            }
            bool timeout=!token.IsCancellationRequested;
            stop.Cancel();
            if(timeout){Diagnostics.Trace(Step.Upload,milliseconds,0,new TimeoutException());}
            return false;
        }

        /// <summary>向部署地址 endpoint 一次性发送 payload。只对 Google 内容域发起无正文的结果查询，attached 指明有附件，count 选择独立安装回执并跳过反馈日志，返回是否确认。</summary>
        internal static bool Post(string endpoint,string payload,bool attached=false,bool count=false,CancellationToken stop=default(CancellationToken))
        {
            var watch=System.Diagnostics.Stopwatch.StartNew();
            Step stage=Step.Upload;
            int status=0;
            try
            {
                ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
                var request=(HttpWebRequest)WebRequest.Create(endpoint);
                request.Method="POST";
                request.Timeout=request.ReadWriteTimeout=attached?30000:16000;
                request.ServicePoint.Expect100Continue=false;
                request.AllowAutoRedirect=false;
                request.ContentType="application/x-www-form-urlencoded; charset=UTF-8";
                byte[] data=Encoding.UTF8.GetBytes(payload);
                request.ContentLength=data.Length;
                stop.ThrowIfCancellationRequested();
                using(stop.Register(request.Abort))
                {
                    using(var stream=request.GetRequestStream()){stream.Write(data,0,data.Length);}
                    using(var response=(HttpWebResponse)request.GetResponse())
                    {
                        status=(int)response.StatusCode;
                        Uri result;
                        if(((int)response.StatusCode!=302 && (int)response.StatusCode!=303) ||
                            !Uri.TryCreate(response.Headers["Location"],UriKind.Absolute,out result) ||
                            result.Scheme!="https" || result.Host!="script.googleusercontent.com" || !result.IsDefaultPort)
                        {
                            throw new InvalidDataException();
                        }
                        if(!count){Diagnostics.Trace(stage,watch.ElapsedMilliseconds,status);}
                        stage=Step.Receipt;
                        watch.Restart();
                        status=0;
                        var read=(HttpWebRequest)WebRequest.Create(result);
                        read.AllowAutoRedirect=false;
                        read.Timeout=read.ReadWriteTimeout=12000;
                        stop.ThrowIfCancellationRequested();
                        using(stop.Register(read.Abort))
                        using(var reply=(HttpWebResponse)read.GetResponse())
                        using(var reader=new StreamReader(reply.GetResponseStream()))
                        {
                            var token=new char[32];
                            int length=reader.ReadBlock(token,0,token.Length);
                            status=(int)reply.StatusCode;
                            string outcome=new string(token,0,length).Trim();
                            if(reply.StatusCode!=HttpStatusCode.OK || !(count?outcome=="ClearBar.Count.OK":Confirmed(outcome,attached)))
                            {
                                if(outcome=="Busy") stage=Step.Busy;
                                if(outcome=="Invalid") stage=Step.Rejected;
                                if(outcome=="Failed") stage=Step.Delivery;
                                throw new InvalidDataException();
                            }
                            if(!count){Diagnostics.Trace(stage,watch.ElapsedMilliseconds,status);}
                            return true;
                        }
                    }
                }
            }
            catch(Exception error){if(!count){Diagnostics.Trace(stage,watch.ElapsedMilliseconds,status,error);}throw;}
        }

        internal static bool Confirmed(string reply,bool attached)
        {
            return reply==(attached?"ClearBar.Files.OK":"ClearBar.OK");
        }
    }
}
