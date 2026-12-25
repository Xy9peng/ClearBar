// 2026/12/25 10:20:38  Xy9peng  卸载时分别核对并移除本路径拥有的登录项，含已禁用的快速任务。
// 2026/12/24 14:09:53  Xy9peng  安装向导仅首次应用已选启动方式；保留升级前设置，不覆盖其他目录。
// 2026/12/24 09:21:44  Xy9peng  使用任务定义中的当前用户身份，依据失败后回读的设置区分提示。
#if !MSIX
using System;
using System.IO;
using System.Security.Principal;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

namespace ClearBar
{
    internal enum LoginMode { Off, Normal, Quick }

    // Read only when the panel is opened. The login process never contacts the scheduler.
    internal class LoginStartup
    {
        const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Marker="Xy9peng.ClearBar.Login.v1";
        const int InteractiveToken=3, LogonTrigger=9, Execute=0, CreateOnly=2;
        static readonly string Exe=Forms.Application.ExecutablePath;
        const string Suffix="\" --login";
        internal static readonly string Command="\""+Exe+Suffix;
        internal LoginMode Mode { get; private set; }
        internal string Previous { get; private set; }
        internal bool Available { get; private set; }
        internal Exception QueryError { get; private set; }
        string run;
        bool scheduled,removing;
        dynamic service,folder;
        string sid,taskName;

        internal virtual string ReadRun()
        {
            using(var key=Registry.CurrentUser.OpenSubKey(RunKey))
            {
                object item=key==null?null:key.GetValue("ClearBar",null,RegistryValueOptions.DoNotExpandEnvironmentNames);
                if(item!=null && key.GetValueKind("ClearBar")!=RegistryValueKind.String)
                    throw new InvalidDataException();
                return (string)item;
            }
        }

        internal virtual void WriteRun(string expected,string value)
        {
            if(ReadRun()!=expected) throw new InvalidOperationException();
            using(var key=Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if(value==null) key.DeleteValue("ClearBar",false);
                else key.SetValue("ClearBar",value,RegistryValueKind.String);
            }
            if(removing && value==null)
            {
                using(var key=Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run",true))
                {
                    if(key!=null && ReadRun()==null){key.DeleteValue("ClearBar",false);}
                }
            }
        }

        internal void Connect()
        {
            if(folder!=null) return;
            using(var identity=WindowsIdentity.GetCurrent()) sid=identity.User.Value;
            taskName="ClearBar Login "+sid;
            service=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service",true));
            service.Connect();
            folder=service.GetFolder(@"\");
        }

        // A visible, interactive task for this user only. No password, elevation or service.
        internal object Definition()
        {
            dynamic definition=service.NewTask(0);
            definition.RegistrationInfo.Source=Marker;
            definition.RegistrationInfo.Description="ClearBar · "+Locale.Text("Login");
            dynamic principal=definition.Principal;
            principal.UserId=sid;
            principal.LogonType=InteractiveToken;
            principal.RunLevel=0;
            dynamic settings=definition.Settings;
            settings.DisallowStartIfOnBatteries=false;
            settings.StopIfGoingOnBatteries=false;
            settings.ExecutionTimeLimit="PT0S";
            settings.MultipleInstances=2; // IgnoreNew
            settings.Hidden=false;
            dynamic trigger=definition.Triggers.Create(LogonTrigger);
            trigger.UserId=sid;
            trigger.Delay="PT0S";
            dynamic action=definition.Actions.Create(Execute);
            action.Path=Exe;
            action.Arguments="--login";
            return definition;
        }

        bool CurrentUser(string account)
        {
            if(string.IsNullOrEmpty(account)) return false;
            if(account==sid) return true;
            return new NTAccount(account).Translate(typeof(SecurityIdentifier)).Value==sid;
        }

        internal bool Matches(dynamic definition)
        {
            if(definition.RegistrationInfo.Source!=Marker || definition.Actions.Count!=1 ||
               definition.Triggers.Count!=1 || definition.Principal.RunLevel!=0 ||
               definition.Principal.LogonType!=InteractiveToken || !CurrentUser(definition.Principal.UserId))
                return false;
            dynamic trigger=definition.Triggers[1];
            dynamic action=definition.Actions[1];
            return trigger.Type==LogonTrigger && trigger.Enabled && CurrentUser(trigger.UserId) && action.Type==Execute &&
                action.Arguments=="--login" && string.Equals((string)action.Path,Exe,StringComparison.OrdinalIgnoreCase);
        }

        internal virtual bool ReadTask()
        {
            Connect();
            dynamic task;
            try { task=folder.GetTask(taskName); }
            catch(Exception ex)
            {
                if(ex.HResult==unchecked((int)0x80070002)) return false;
                throw;
            }
            if(!Matches(task.Definition))
            {
                if(removing){return false;}
                throw new InvalidDataException();
            }
            if(!task.Enabled && !removing){throw new InvalidDataException();}
            return true;
        }

        internal virtual void CreateTask()
        {
            // Principal 和登录触发器已经绑定当前用户 SID。不给注册接口另传覆盖身份或密码。
            // 始终只创建，不覆盖同名任务。失败时由界面回读，不重试写入。
            folder.RegisterTaskDefinition(taskName,Definition(),CreateOnly,null,null,InteractiveToken,null);
        }

        internal virtual void DeleteTask()
        {
            if(!ReadTask()) throw new InvalidOperationException();
            folder.DeleteTask(taskName,0);
        }

        /// <summary>卸载时仅移除本程序的 Run 值和已验证的任务。互不影响，返回两项是否均成功处理。</summary>
        internal bool RemoveOwned()
        {
            bool ok=true;
            try
            {
                string value=ReadRun();
                if(string.Equals(value,Command,StringComparison.OrdinalIgnoreCase))
                {
                    WriteRun(value,null);
                }
            }
            catch(Exception){ok=false;}
            try
            {
                removing=true;
                if(ReadTask()){DeleteTask();}
            }
            catch(Exception){ok=false;}
            finally{removing=false;}
            return ok;
        }

        internal void Read()
        {
            run=ReadRun();
            Previous=null;
            if(run!=null && !string.Equals(run,Command,StringComparison.OrdinalIgnoreCase))
            {
                // Only offer migration of the exact command format used by older copies.
                if(!run.StartsWith("\"") || !run.EndsWith("\\ClearBar.exe"+Suffix,StringComparison.OrdinalIgnoreCase)
                    || run.IndexOf('"',1)!=run.Length-Suffix.Length)
                    throw new InvalidDataException();
                Previous=run.Substring(1,run.Length-Suffix.Length-1);
                if(!Path.IsPathRooted(Previous)) throw new InvalidDataException();
            }
            Available=true;
            QueryError=null;
            try { scheduled=ReadTask(); }
            catch(InvalidDataException) { throw; }
            catch(Exception error)
            {
                Available=false;
                scheduled=false;
                QueryError=error;
                Diagnostics.Fault("readTask",error.HResult);
            }
            if(scheduled && Previous!=null) throw new InvalidDataException();
            Mode=scheduled?LoginMode.Quick:run!=null && Previous==null?LoginMode.Normal:LoginMode.Off;
        }

        // 只在成功创建后短暂等待计划程序回读。缺失或 E_FAIL 时再读一次，
        // 不重新注册，不把访问被拒或同名冲突视为暂时故障。调用端在后台线程执行。
        void VerifyCreated()
        {
            try
            {
                try { if(ReadTask()) return; }
                catch(System.Runtime.InteropServices.COMException error)
                {
                    if(error.HResult!=unchecked((int)0x80004005)) throw;
                }
                System.Threading.Thread.Sleep(200);
                if(!ReadTask()) throw new InvalidOperationException();
            }
            catch(Exception error)
            {
                Diagnostics.Fault("verifyTask",error.HResult);
                throw;
            }
        }

        /// <summary>根据失败的目标 requested 与重新读出的状态返回提示词条。无法确认时不推断是否已启用，无副作用。</summary>
        internal string ChangeErrorKey(LoginMode requested)
        {
            if(!Available || Previous!=null || Mode==requested)
            {
                return "LoginUnknown";
            }
            if(requested==LoginMode.Quick)
            {
                return Mode==LoginMode.Normal?"QuickKept":"QuickOff";
            }
            return "LoginUnchanged";
        }

        /// <summary>按首次安装向导的 quick 选择先启用普通自启，再尝试一次快速启动。off 用于卸载，仅移除本目录条目。返回实际状态。</summary>
        internal LoginMode Setup(bool quick,bool off)
        {
            Read();
            if(Previous!=null){return Mode;}
            if(off)
            {
                if(Mode!=LoginMode.Off)
                {
                    Change(LoginMode.Off,false);
                    Read();
                }
                return Mode;
            }
            if(Mode!=LoginMode.Off){return Mode;}
            Change(LoginMode.Normal,false);
            Read();
            if(quick && Available && Mode==LoginMode.Normal)
            {
                try{Change(LoginMode.Quick,false);}
                catch(Exception error)
                {
                    // 快速启动失败只回读，尊重安全软件的决定，保留已确认的普通启用状态。
                    TaskbarGuard.Log("setup quick unavailable",error);
                }
                Read();
            }
            return Mode;
        }

        // Only from explicit setup choices or the control panel. Never migrate another copy silently.
        // Put the new entry in place first, then retire the old one or undo the new entry.
        internal void Change(LoginMode next,bool confirmed)
        {
            if((Previous!=null && (!confirmed || next==LoginMode.Off)) || (next==LoginMode.Quick && !Available) ||
                run!=ReadRun() || (Available && scheduled!=ReadTask())) throw new InvalidOperationException();
            if(next==LoginMode.Quick)
            {
                if(!scheduled)
                {
                    try { CreateTask(); }
                    catch(Exception error)
                    {
                        Diagnostics.Fault("register",error.HResult);
                        throw;
                    }
                }
                try
                {
                    if(!scheduled) VerifyCreated();
                    else if(!ReadTask()) throw new InvalidOperationException();
                    if(run!=null) WriteRun(run,null);
                }
                catch
                {
                    if(!scheduled)
                    {
                        try { if(ReadTask()) DeleteTask(); }
                        catch(Exception rollback){TaskbarGuard.Log("login rollback",rollback);}
                    }
                    throw;
                }
            }
            else
            {
                string desired=next==LoginMode.Normal?Command:null;
                if(run!=desired) WriteRun(run,desired);
                try { if(scheduled) DeleteTask(); }
                catch
                {
                    if(run!=desired) WriteRun(desired,run);
                    throw;
                }
            }
        }
    }
}
#endif
