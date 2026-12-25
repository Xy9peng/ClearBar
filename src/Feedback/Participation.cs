// 2026/12/25 10:16:42  Xy9peng  首次征询，旧用户随新版补记。仅在同意后产生一次性随机编号。
using System;
using System.IO;
using System.Threading.Tasks;

namespace ClearBar
{
    internal sealed class Participation
    {
        readonly string path;
        readonly Func<string,bool> submit;
        bool running;

        /// <summary>使用 file 保存本地选择，post 接收唯一表单字段并返回是否确认。构造时不读设备信息或联网。</summary>
        internal Participation(string file,Func<string,bool> post)
        {
            path=file;
            submit=post;
        }

        /// <summary>返回是否尚未作出选择。文件异常时保守处理，不覆盖已有状态。</summary>
        internal bool NeedsChoice
        {
            get {return !File.Exists(path);}
        }

        /// <summary>首次按 accept 写入选择，成功返回真。拒绝时不生成编号，不发起请求。</summary>
        internal bool Choose(bool accept)
        {
            try
            {
                if(!NeedsChoice){return false;}
                Engine.WriteSettings(path,new[]{accept?Guid.NewGuid().ToString("N"):"off"});
                return true;
            }
            catch(IOException){return false;}
            catch(UnauthorizedAccessException){return false;}
        }

        /// <summary>一次启动最多尝试一次。仅发送同意后的待确认编号，成功后清除编号，失败留待下次启动。返回异步任务。</summary>
        internal async Task SendPending()
        {
            if(running || NeedsChoice){return;}
            running=true;
            try
            {
                var file=new FileInfo(path);
                if(file.Length>64 || (file.Attributes&FileAttributes.ReparsePoint)!=0){return;}
                string token=File.ReadAllText(path).Trim();
                Guid id;
                if(!Guid.TryParseExact(token,"N",out id) || id==Guid.Empty){return;}
                if(await Task.Run(()=>submit("install="+id.ToString("N"))) &&
                    File.Exists(path) && File.ReadAllText(path).Trim()==token)
                {
                    Engine.WriteSettings(path,new[]{"done"});
                }
            }
            catch(Exception)
            {
                // 网络故障或退出时本地文件已被清理，静默结束，不记入反馈日志。
            }
        }
    }
}
