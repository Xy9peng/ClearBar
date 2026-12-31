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
    // 开始写入后，网络故障不能证明邮件未送达。每次发送独立记录，不自动重放。
    internal sealed class FeedbackAttempt
    {
        internal volatile string Status="UploadOffline";
        internal void Receipt(string result)
        {
            Status=result=="Busy"?"UploadBusy":result=="Invalid"?"UploadRejected":
                result=="Failed"?"UploadFailed":"UploadUnknown";
        }
    }

    internal static class Feedback
    {
        /// <summary>只编码表单与版本。诊断日志由 IncludeFiles 作为一个可取消的附件添加。</summary>
        internal static string Encode(int type,string title,string body,string contact,string version)
        {
            title=title.Trim();
            body=body.Trim();
            contact=contact.Trim();
            if(type<0 || type>3 || title.Length<1 || title.Length>80 || body.Length<1 || body.Length>3000 ||
                contact.Length>150 || title.IndexOfAny(new[]{'\r','\n'})>=0 ||
                (contact.Length>0 && !System.Text.RegularExpressions.Regex.IsMatch(contact,@"\A[^\s@,;<>]+@[^\s@,;<>]+\.[^\s@,;<>]+\z")))
            {
                return null;
            }
            return "kind="+type+"&title="+Uri.EscapeDataString(title)+"&body="+Uri.EscapeDataString(body)+
                "&contact="+Uri.EscapeDataString(contact)+"&version="+Uri.EscapeDataString(version);
        }

        // 每次只转换 24 KiB，非末块按 3 字节对齐，不为大附件连续分配多份完整的 Base64 字符串。
        static void AppendFile(StringBuilder form,byte[] bytes,char[] block)
        {
            for(int start=0;start<bytes.Length;start+=24576)
            {
                int count=Convert.ToBase64CharArray(bytes,start,Math.Min(24576,bytes.Length-start),block,0);
                while(count>0 && block[count-1]=='=')count--;
                for(int i=0;i<count;i++)
                {
                    if(block[i]=='+')block[i]='-';
                    else if(block[i]=='/')block[i]='_';
                }
                form.Append(block,0,count);
            }
        }

        internal static string IncludeFiles(string form,FeedbackFile[] files,string detail="")
        {
            if(files.Length==0 && detail.Length==0) return form;
            if(!FeedbackFile.Fits(new FeedbackFile[0],files)) throw new InvalidDataException();
            // 旧服务会拒绝新类别前缀，防止忽略小附件却返回纯文本成功。
            int capacity=form.Length+32+detail.Length*2;
            foreach(var item in files)capacity+=32+4*((item.Bytes.Length+2)/3);
            var result=new StringBuilder(capacity);
            var block=new char[32768];
            result.Append(form.Replace("kind=","kind=files"));
            result.Append("&count=").Append(files.Length);
            if(detail.Length!=0)
            {
                byte[] bytes=Encoding.UTF8.GetBytes(detail);
                if(bytes.Length>Diagnostics.MaxDetail) throw new InvalidDataException();
                AppendFile(result.Append("&diag="),bytes,block);
            }
            for(int i=0;i<files.Length;i++)
            {
                var file=files[i];
                if(file.Type!="png" && file.Type!="jpg" && file.Type!="txt") throw new InvalidDataException();
                result.Append("&type").Append(i).Append('=').Append(file.Type);
                AppendFile(result.Append("&file").Append(i).Append('='),file.Bytes,block);
            }
            return result.ToString();
        }

        // 地址只从构建资源读取，不接受外部参数或用户输入。
        internal static bool Domestic(string address,string region)
        {
            return string.Equals(region,"CN",StringComparison.OrdinalIgnoreCase) && address!=null &&
                System.Text.RegularExpressions.Regex.IsMatch(address,@"\Ahttps://(?:[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?\.)+[a-zA-Z]{2,63}/v1/feedback\z");
        }

        /// <summary>按 Windows 地区选择反馈地址。统计始终使用独立的 Google 地址。</summary>
        internal static string Endpoint(bool count=false)
        {
            if(!count)
            {
                using(var local=typeof(Feedback).Assembly.GetManifestResourceStream("FeedbackCN.url"))
                {
                    if(local!=null)
                    {
                        using(var reader=new StreamReader(local))
                        {
                            string address=reader.ReadToEnd().Trim();
                            if(Domestic(address,Delivery.Region()))return address;
                        }
                    }
                }
            }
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
        internal static bool Post(string endpoint,string payload,bool attached=false,bool count=false,CancellationToken stop=default(CancellationToken),FeedbackAttempt attempt=null)
        {
            var watch=System.Diagnostics.Stopwatch.StartNew();
            Step stage=Step.Upload;
            int status=0;
            try
            {
                ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
                var request=(HttpWebRequest)WebRequest.Create(endpoint);
                request.Method="POST";
                request.Timeout=request.ReadWriteTimeout=!attached?16000:payload.Length>1024*1024?90000:30000;
                request.AllowWriteStreamBuffering=false;
                request.ServicePoint.Expect100Continue=false;
                request.AllowAutoRedirect=false;
                request.ContentType="application/x-www-form-urlencoded; charset=UTF-8";
                byte[] data=Encoding.UTF8.GetBytes(payload);
                request.ContentLength=data.Length;
                stop.ThrowIfCancellationRequested();
                using(stop.Register(request.Abort))
                {
                    using(var stream=request.GetRequestStream())
                    {
                        if(attempt!=null)attempt.Status="UploadUnknown";
                        stream.Write(data,0,data.Length);
                    }
                    using(var response=(HttpWebResponse)request.GetResponse())
                    {
                        status=(int)response.StatusCode;
                        if(!count && Domestic(endpoint,"CN"))
                        {
                            stage=Step.Receipt;
                            return ReadReceipt(response,attached,false,attempt,watch,ref stage);
                        }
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
                        {
                            status=(int)reply.StatusCode;
                            return ReadReceipt(reply,attached,count,attempt,watch,ref stage);
                        }
                    }
                }
            }
            catch(Exception error)
            {
                var failure=error as WebException;
                if(attempt!=null && stage==Step.Upload && failure!=null && failure.Status==WebExceptionStatus.Timeout)
                    attempt.Status="UploadTimeout";
                var response=failure==null?null:failure.Response as HttpWebResponse;
                if(response!=null)
                {
                    status=(int)response.StatusCode;
                    response.Close();
                    if(attempt!=null && stage==Step.Upload)
                    {
                        if(status==429)attempt.Status="UploadBusy";
                        if(status==400 || status==413)attempt.Status="UploadRejected";
                    }
                }
                if(!count)Diagnostics.Trace(stage,watch.ElapsedMilliseconds,status,error);
                throw;
            }
        }

        // 两种通道都要求完整、匹配的回执，代理错误页及部分投递不能算成功。
        static bool ReadReceipt(HttpWebResponse reply,bool attached,bool count,FeedbackAttempt attempt,
            System.Diagnostics.Stopwatch watch,ref Step stage)
        {
            using(var reader=new StreamReader(reply.GetResponseStream()))
            {
                var token=new char[32];
                int length=reader.ReadBlock(token,0,token.Length);
                string outcome=length==token.Length?"":new string(token,0,length).Trim();
                if(reply.StatusCode!=HttpStatusCode.OK || !(count?outcome=="ClearBar.Count.OK":Confirmed(outcome,attached)))
                {
                    if(attempt!=null)attempt.Receipt(outcome);
                    if(outcome=="Busy")stage=Step.Busy;
                    if(outcome=="Invalid")stage=Step.Rejected;
                    if(outcome=="Failed")stage=Step.Delivery;
                    throw new InvalidDataException();
                }
                if(!count)Diagnostics.Trace(stage,watch.ElapsedMilliseconds,(int)reply.StatusCode);
                return true;
            }
        }

        internal static bool Confirmed(string reply,bool attached)
        {
            return reply==(attached?"ClearBar.Files.OK":"ClearBar.OK");
        }
    }
}
