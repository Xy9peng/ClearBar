using System;
using System.Security.Principal;
using System.Threading;

namespace ClearBar
{
    // 仅限当前登录用户及会话。使用现有的界面秒钟处理请求，不注册窗口消息或额外轮询线程。
    internal sealed class ExitCommand : IDisposable
    {
        internal static string Name
        {
            get
            {
                using(var user=WindowsIdentity.GetCurrent())
                    return @"Local\ClearBar.Exit.1."+user.User.Value;
            }
        }

        internal const int Success=0,Unavailable=2,Busy=3,Timeout=4,Incomplete=5;
        readonly string name;
        readonly EventWaitHandle request;
        internal ExitCommand(string channel)
        {
            name=channel;
            request=new EventWaitHandle(false,EventResetMode.AutoReset,name);
        }

        // 调用方持有回执。调用方超时或消失后，不再执行尚未受理的退出。
        internal bool Take(Func<bool> blocked)
        {
            if(!request.WaitOne(0)) return false;
            EventWaitHandle busy;
            if(!EventWaitHandle.TryOpenExisting(name+".Busy",out busy)) return false;
            using(busy)
            {
                if(!blocked()) return true;
                busy.Set();
                return false;
            }
        }

        internal void Finish(bool restored)
        {
            EventWaitHandle response;
            if(EventWaitHandle.TryOpenExisting(name+(restored?".Done":".Failed"),out response))
                using(response) response.Set();
        }

        internal static int Send(string channel,string running,int waitMs)
        {
            try
            {
                EventWaitHandle target;
                if(!EventWaitHandle.TryOpenExisting(channel,out target))
                {
                    EventWaitHandle existing;
                    if(!EventWaitHandle.TryOpenExisting(running,out existing)) return Success;
                    existing.Dispose();
                    return Unavailable;
                }
                bool first;
                using(target)
                using(var busy=new EventWaitHandle(false,EventResetMode.ManualReset,channel+".Busy",out first))
                {
                    if(!first) return Busy;
                    using(var done=new EventWaitHandle(false,EventResetMode.ManualReset,channel+".Done"))
                    using(var failed=new EventWaitHandle(false,EventResetMode.ManualReset,channel+".Failed"))
                    {
                        target.Set();
                        int index=WaitHandle.WaitAny(new WaitHandle[]{done,busy,failed},waitMs);
                        if(index==0) return Success;
                        if(index==1) return Busy;
                        if(index==2) return Incomplete;
                        target.Reset();
                        return Timeout;
                    }
                }
            }
            catch(UnauthorizedAccessException){return Unavailable;}
            catch(WaitHandleCannotBeOpenedException){return Unavailable;}
        }

        public void Dispose(){request.Dispose();}
    }
}
