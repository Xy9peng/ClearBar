// 2026/12/31 10:51:00  Xy9peng  应用退出后限时重试文件交接，每次重试重新确认备份和目标。
// 2026/12/31 10:20:00  Xy9peng  新旧组件按随包摘要交接，接管稳定后清理，保留最近的上版主程序。
// 2026/12/25 12:00:58  Xy9peng  对限时下载中的网络中断做有界重试。权限、证书、摘要和安装失败不重试。
// 2026/12/25 10:19:41  Xy9peng  校验本目录卸载器。区分正常清旧与已确认卸载，保留其他文件。
// 2026/12/24 11:58:33  Xy9peng  用户主动更新，固定仓库附件、校验、原位替换、失败恢复及定向清理。
using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Runtime.Serialization;
using System.Security.Cryptography;
using System.Threading;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

namespace ClearBar
{
    [DataContract]
    internal sealed class ReleaseFile
    {
        [DataMember(Name="name")] internal string Name {get;set;}
        [DataMember(Name="digest")] internal string Digest {get;set;}
        [DataMember(Name="size")] internal long Size {get;set;}
        [DataMember(Name="state")] internal string State {get;set;}
        [DataMember(Name="browser_download_url")] internal string Url {get;set;}
    }

#if MSIX
    // 商店程序不编译桌面下载器、回滚、启动安装包或操作卸载登记的实现。
    internal static class Upgrade
    {
        internal static bool SupportsUpdate {get{return false;}}
    }
#else
    // 不接收外部命令行传入的安装路径、URL 或校验值。仅接受已选的 GitHub 正式版。
    internal sealed class Upgrade : IDisposable
    {
        const string Key=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\{BD54A542-56A1-4A5E-AFA1-C192FF39A684}_is1";
        internal const string Link="https://github.com/Xy9peng/ClearBar/releases/download/";
        internal const string Reporter="特殊情况日志上传反馈点这个.exe";
        const long MaxSize=32L*1024*1024;
        static readonly string Program=Forms.Application.ExecutablePath;
        static readonly string DirectoryName=Path.GetDirectoryName(Program);
        static readonly string Cache=Path.Combine(Path.GetDirectoryName(Engine.Regions),"Updates");
        readonly string folder,setup,version;
        readonly bool portable,wasInstalled;
        FileStream verified;
        NetTrace network;

        /// <summary>记录 version、portable 及 installed 对应的升级选择，分配本次专用目录名；下载前不写文件。</summary>
        Upgrade(string version,bool portable,bool installed)
        {
            this.version=version;
            this.portable=portable;
            wasInstalled=installed;
            folder=Path.Combine(Cache,"ClearBar-"+Guid.NewGuid().ToString("N"));
            setup=Path.Combine(folder,"ClearBar-Setup.exe");
        }

        internal static bool SupportsUpdate {get{return true;}}

        /// <summary>只读当前用户的安装登记，未安装返回空字符串；注册项损坏时拒绝推断路径。</summary>
        static string RegisteredFolder()
        {
            using(var key=Registry.CurrentUser.OpenSubKey(Key))
            {
                if(key==null){return "";}
                string value=key.GetValue("InstallLocation") as string;
                if(string.IsNullOrEmpty(value) || !Path.IsPathRooted(value)){throw new InvalidDataException();}
                return Path.GetFullPath(value).TrimEnd('\\');
            }
        }

        internal static bool Installed
        {
            get
            {
                try{return string.Equals(RegisteredFolder(),DirectoryName,StringComparison.OrdinalIgnoreCase);}
                catch(Exception){return false;}
            }
        }

        /// <summary>校验当前安装目录 folder 的登记值 command。只返回无参数且不经过链接的 Inno 卸载器路径，不执行命令。</summary>
        internal static string ValidateUninstaller(string folder,string command)
        {
            if(string.IsNullOrEmpty(command) || Linked(folder)){throw new InvalidDataException();}
            string path=command;
            if(command.Length>2 && command[0]=='"' && command[command.Length-1]=='"')
            {
                path=command.Substring(1,command.Length-2);
            }
            string name=Path.GetFileName(path);
            string data=Path.ChangeExtension(path,".dat");
            if(!System.Text.RegularExpressions.Regex.IsMatch(name,@"\Aunins[0-9]{3}\.exe\z",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase) ||
                !string.Equals(Path.Combine(folder,name),path,StringComparison.OrdinalIgnoreCase) ||
                !File.Exists(path) || !File.Exists(data) || Linked(path) || Linked(data))
            {
                throw new InvalidDataException();
            }
            return path;
        }

        /// <summary>只读当前用户的澄栏登记。返回卸载器，独立便携副本返回空串。遇到损坏登记或其他副本停止操作。</summary>
        internal static string Uninstaller()
        {
            string folder=RegisteredFolder();
            if(Linked(DirectoryName) || Linked(Program) ||
                !string.Equals(Path.GetFileName(Program),"ClearBar.exe",StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException();
            }
            if(folder.Length==0 && Directory.GetFiles(DirectoryName,"unins*.dat").Length==0){return "";}
            if(!string.Equals(folder,DirectoryName,StringComparison.OrdinalIgnoreCase)){throw new InvalidDataException();}
            using(var key=Registry.CurrentUser.OpenSubKey(Key))
            {
                if(key==null){throw new InvalidDataException();}
                return ValidateUninstaller(DirectoryName,key.GetValue("UninstallString",null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string);
            }
        }

        /// <summary>只对本便携副本请求系统回收，保留所在目录及无关文件。失败交由界面提示手动移除。</summary>
        internal static void RemovePortable()
        {
            if(Uninstaller().Length!=0){throw new InvalidOperationException();}
            string license=Path.Combine(DirectoryName,"ClearBar.LICENSE.txt");
            if(File.Exists(license) && !Linked(license) && new FileInfo(license).Length<65536 &&
                File.ReadAllText(license).Contains("Xy9peng"))
            {
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(license,Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                    Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            }
            Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(Program,Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
        }

        /// <summary>按本机版本 local 筛选 release 唯一的同版本 x64 安装包。缺少 GitHub SHA-256、跨仓库、非升级或超限时抛出异常。</summary>
        internal static ReleaseFile Select(Updates release,string local)
        {
            if(!release.NewVersion || release.PreviousVersion || Updates.ParseVersion(release.Tag)<=Updates.ParseVersion(local))
            {
                throw new InvalidDataException();
            }
            return SelectAsset(release);
        }

        // 只有独立的上版查询会设置 PreviousVersion，常规检查和网页备用结果都不能触发降级。
        internal static ReleaseFile SelectPrevious(Updates release,string local)
        {
            if(!release.PreviousVersion || release.NewVersion || Updates.ParseVersion(release.Tag)>=Updates.ParseVersion(local))
                throw new InvalidDataException();
            return SelectAsset(release);
        }

        internal static ReleaseFile SelectAsset(Updates release)
        {
            if(release.WebOnly || release.Assets==null){throw new InvalidDataException();}
            string name="ClearBar-"+release.Tag.TrimStart('v')+"-win-x64-Setup.exe";
            ReleaseFile selected=null;
            foreach(var item in release.Assets)
            {
                if(item==null || item.Name!=name){continue;}
                if(selected!=null || item.State!="uploaded" || item.Url!=Link+release.Tag+"/"+name ||
                    item.Size<=0 || item.Size>MaxSize || item.Digest==null ||
                    !System.Text.RegularExpressions.Regex.IsMatch(item.Digest,@"\Asha256:[a-fA-F0-9]{64}\z"))
                {
                    throw new InvalidDataException();
                }
                selected=item;
            }
            if(selected==null){throw new InvalidDataException();}
            return selected;
        }

        /// <summary>校验 GitHub 下载重定向 uri 的协议、主机和端口，拒绝账号字段。无副作用。</summary>
        internal static bool TrustedAsset(Uri uri)
        {
            return uri!=null && uri.IsAbsoluteUri && uri.Scheme=="https" && uri.IsDefaultPort && uri.UserInfo.Length==0 &&
                (uri.Host=="release-assets.githubusercontent.com" || uri.Host=="objects.githubusercontent.com" ||
                uri.Host=="github-releases.githubusercontent.com");
        }

        /// <summary>计算流 file 的完整 SHA-256，返回大写十六进制并将游标复位，调用方保持文件锁。</summary>
        internal static string Hash(Stream file)
        {
            file.Position=0;
            using(var sha=SHA256.Create())
            {
                string value=BitConverter.ToString(sha.ComputeHash(file)).Replace("-","");
                file.Position=0;
                return value;
            }
        }

        /// <summary>验证 package 与目标 version、元数据 item 完全一致。成功返回只读锁，失败释放锁并抛出异常。</summary>
        internal static FileStream Verify(string package,ReleaseFile item,string version)
        {
            var handle=File.Open(package,FileMode.Open,FileAccess.Read,FileShare.Read);
            try
            {
                if(handle.Length!=item.Size || !string.Equals("sha256:"+Hash(handle),item.Digest,StringComparison.OrdinalIgnoreCase) ||
                    (FileVersionInfo.GetVersionInfo(package).ProductVersion??"").Trim()!=version)
                {
                    throw new InvalidDataException();
                }
                return handle;
            }
            catch
            {
                handle.Dispose();
                throw;
            }
        }

        /// <summary>检查 error 是否为临时网络错误。拒绝访问、TLS 故障、格式和校验失败均返回假。</summary>
        internal static bool Temporary(Exception error)
        {
            if(error is EndOfStreamException){return true;}
            var web=error as WebException;
            if(web==null){return false;}
            switch(web.Status)
            {
                case WebExceptionStatus.ConnectFailure:
                case WebExceptionStatus.Timeout:
                case WebExceptionStatus.ConnectionClosed:
                case WebExceptionStatus.NameResolutionFailure:
                case WebExceptionStatus.KeepAliveFailure:
                case WebExceptionStatus.ReceiveFailure:
                case WebExceptionStatus.SendFailure:
                    return true;
                case WebExceptionStatus.ProtocolError:
                    var response=web.Response as HttpWebResponse;
                    if(response==null || response.Headers["Retry-After"]!=null){return false;}
                    int code=(int)response.StatusCode;
                    return code==408 || code==500 || code==502 || code==503 || code==504;
                default:return false;
            }
        }

        /// <summary>执行下载 fetch。重试前将序号交给 retry，stop 可中断等待。成功后不再重复，不在这里执行安装或校验。</summary>
        internal static void Transfer(Action fetch,Action<int> retry,CancellationToken stop)
        {
            TransferSources(delegate(bool cloud){fetch();},retry,stop,false);
        }

        // 两条线路共用三次机会，权限未开放、限流或文件缺失时不在同一镜像上重试。
        internal static void TransferSources(Action<bool> fetch,Action<int> retry,CancellationToken stop,bool preferCloud,NetTrace trace=null)
        {
            bool cloud=preferCloud;
            for(int attempt=0;;attempt++)
            {
                stop.ThrowIfCancellationRequested();
                try
                {
                    if(trace!=null)trace.Mark(cloud?NetPoint.MirrorDownload:NetPoint.OfficialDownload);
                    fetch(cloud);
                    stop.ThrowIfCancellationRequested();
                    return;
                }
                catch(Exception error)
                {
                    var web=error as WebException;
                    var response=web==null?null:web.Response as HttpWebResponse;
                    int status=response==null?0:(int)response.StatusCode;
                    bool unavailable=cloud && web!=null && web.Status==WebExceptionStatus.ProtocolError &&
                        (status==403 || status==404 || status==429 || status==503);
                    if(trace!=null)trace.Mark(NetPoint.DownloadFault,status,error);
                    if(unavailable) preferCloud=false;
                    bool again=attempt<2 && (unavailable || Temporary(error));
                    if(web!=null && web.Response!=null){web.Response.Close();}
                    stop.ThrowIfCancellationRequested();
                    if(!again){throw;}
                    Diagnostics.Trace(Step.DownloadRetry,0,0,error);
                    if(trace!=null)trace.Mark(attempt==0?NetPoint.RetrySecond:NetPoint.RetryThird);
                    retry(attempt+1);
                    cloud=preferCloud && !cloud;
                }
            }
        }

        /// <summary>下载已选 item 到本次临时位置，progress 接收百分比，stop 取消工作。最多跟随三次受信重定向，失败不运行安装器。</summary>
        void Download(ReleaseFile item,IProgress<int> progress,CancellationToken stop,DeliveryProfile mirror)
        {
            var uri=new Uri(mirror==null?item.Url:mirror.Installer(version,item));
            var watch=Stopwatch.StartNew();
            for(int redirects=0;redirects<=3;redirects++)
            {
                stop.ThrowIfCancellationRequested();
                var request=(HttpWebRequest)WebRequest.Create(uri);
                request.UserAgent="ClearBar";
                request.Timeout=mirror==null?30000:8000;
                request.ReadWriteTimeout=30000;
                request.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
                request.AllowAutoRedirect=false;
                using(stop.Register(request.Abort))
                using(var response=(HttpWebResponse)request.GetResponse())
                {
                    int code=(int)response.StatusCode;
                    if(code==301 || code==302 || code==303 || code==307 || code==308)
                    {
                        if(mirror!=null || !Uri.TryCreate(response.Headers["Location"],UriKind.Absolute,out uri) || !TrustedAsset(uri))
                        {
                            throw new InvalidDataException();
                        }
                        continue;
                    }
                    if(code!=200 || (response.ContentLength>=0 && response.ContentLength!=item.Size)){throw new InvalidDataException();}
                    using(var source=response.GetResponseStream())
                    using(var output=new FileStream(setup,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    {
                        var block=new byte[65536];
                        int read,last=-1;
                        while(true)
                        {
                            try{read=source.Read(block,0,block.Length);}
                            catch(IOException error)
                            {
                                throw new WebException("Interrupted",error,WebExceptionStatus.ReceiveFailure,null);
                            }
                            if(read==0){break;}
                            stop.ThrowIfCancellationRequested();
                            if(output.Length+read>item.Size || watch.Elapsed.TotalMinutes>3){throw new InvalidDataException();}
                            output.Write(block,0,read);
                            int percent=(int)(output.Length*100/item.Size);
                            if(percent!=last){progress.Report(percent);last=percent;}
                        }
                        if(output.Length!=item.Size){throw new EndOfStreamException();}
                    }
                    return;
                }
            }
            throw new InvalidDataException();
        }

        /// <summary>用户确认后为 release 准备安装，portable 表示保持便携，progress 报进度，stop 支持取消；返回持有安装包只读锁的事务。</summary>
        internal static Upgrade Prepare(Updates release,bool portable,IProgress<int> progress,CancellationToken stop,
            bool rollback=false,DeliveryProfile mirror=null)
        {
            var trace=NetTrace.Begin(rollback?NetPoint.Rollback:NetPoint.Upgrade);
            try{return PrepareCore(release,portable,progress,stop,rollback,mirror,trace);}
            catch(Exception error)
            {
                trace.Mark(stop.IsCancellationRequested?NetPoint.PrepareCancelled:
                    error is OperationCanceledException?NetPoint.PrepareDeadline:NetPoint.PrepareFailed,0,error);
                throw;
            }
        }

        static Upgrade PrepareCore(Updates release,bool portable,IProgress<int> progress,CancellationToken stop,
            bool rollback,DeliveryProfile mirror,NetTrace trace)
        {
            if(!SupportsUpdate || (release.MirrorExpiry!=0 && release.MirrorExpiry<=DateTimeOffset.UtcNow.ToUnixTimeSeconds()))
                throw new InvalidOperationException();
            string local=Forms.Application.ProductVersion;
            var file=Diagnostics.Measure(Step.Select,()=>rollback?SelectPrevious(release,local):Select(release,local));
            trace.Mark(NetPoint.Selected);
            bool installed=Diagnostics.Measure(Step.State,delegate
            {
                string registered=RegisteredFolder();
                bool current=string.Equals(registered,DirectoryName,StringComparison.OrdinalIgnoreCase);
                if(!SupportsUpdate || !string.Equals(Path.GetFileName(Program),"ClearBar.exe",StringComparison.OrdinalIgnoreCase) ||
                    Program.StartsWith(@"\\") || DirectoryName.Contains("{") || DirectoryName.Length<4 ||
                    (rollback && (portable==current || (Uninstaller().Length==0)!=portable)) ||
                    (portable && current) || (!portable && !current && registered.Length>0))
                    throw new InvalidOperationException();
                return current;
            });
            var upgrade=new Upgrade(release.Tag.TrimStart('v'),portable,installed);
            upgrade.network=trace;
            trace.Mark(portable?NetPoint.Portable:installed?NetPoint.Installed:NetPoint.Convert);
            try
            {
                Directory.CreateDirectory(upgrade.folder);
                if(Linked(Cache) || Linked(upgrade.folder) || Linked(DirectoryName)){throw new IOException();}
                using(var deadline=CancellationTokenSource.CreateLinkedTokenSource(stop))
                {
                    deadline.CancelAfter(180000);
                    TransferSources(delegate(bool cloud)
                    {
                        Diagnostics.Measure(cloud?Step.MirrorPackage:Step.Package,delegate
                        {
                            upgrade.Download(file,progress,deadline.Token,cloud?mirror:null);
                            return true;
                        },200);
                    },delegate(int attempt)
                    {
                        progress.Report(-attempt);
                        if(deadline.Token.WaitHandle.WaitOne(attempt==1?1200:4000)){deadline.Token.ThrowIfCancellationRequested();}
                        if(Linked(Cache) || Linked(upgrade.folder)){throw new IOException();}
                        if(File.Exists(upgrade.setup))
                        {
                            if(Linked(upgrade.setup)){throw new IOException();}
                            File.Delete(upgrade.setup);
                        }
                    },deadline.Token,mirror!=null,trace);
                }
                stop.ThrowIfCancellationRequested();
                if(!release.Fresh) throw new InvalidDataException();
                trace.Mark(NetPoint.VerifyFile);
                upgrade.verified=Diagnostics.Measure(Step.Verify,()=>Verify(upgrade.setup,file,upgrade.version));
                trace.Mark(NetPoint.Prepared);
                return upgrade;
            }
            catch
            {
                upgrade.Dispose();
                throw;
            }
        }

        /// <summary>判断 path 是否是重解析点，清理或覆盖前跳过软链接和联接。</summary>
        static bool Linked(string path)
        {
            return (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0;
        }

        /// <summary>确认 path 仍是澄栏主程序且版本为 expected，缺失或不匹配返回假。无写操作。</summary>
        static bool Product(string path,string expected)
        {
            if(!File.Exists(path) || Linked(path)){return false;}
            var meta=FileVersionInfo.GetVersionInfo(path);
            return meta.ProductName=="ClearBar" && meta.CompanyName=="Xy9peng" && meta.ProductVersion==expected;
        }

        // 仅供退出后的本地交接使用。只重试 Windows 暂时拒绝、共享冲突或字节锁，不重跑安装器。
        static void RetryFile(Action operation,NetTrace trace=null)
        {
            var clock=Stopwatch.StartNew();
            for(int delay=100;;delay=Math.Min(800,delay*2))
            {
                try{operation();return;}
                catch(Exception error)
                {
                    int code=error.HResult&65535;
                    if(!(error is IOException || error is UnauthorizedAccessException) ||
                        (code!=5 && code!=32 && code!=33) || clock.ElapsedMilliseconds>=3000)throw;
                    if(trace!=null && delay==100)trace.Mark(NetPoint.FileRetry,0,error);
                }
                Thread.Sleep(delay);
            }
        }

        // 旧版本不会清理比自己新的备份。回滚后重新升级再回滚时，只复用本次主程序的同摘要备份名。
        internal static string BackupPath(string program)
        {
            string digest;
            using(var original=File.OpenRead(program)){digest=Hash(original);}
            string backup=program+".update-"+digest+".old";
            if(File.Exists(backup))
            {
                if(Linked(backup) || new FileInfo(backup).Length>MaxSize){throw new InvalidDataException();}
                using(var old=File.Open(backup,FileMode.Open,FileAccess.Read,FileShare.None))
                    if(Hash(old)!=digest){throw new InvalidDataException();}
                File.Delete(backup);
            }
            return backup;
        }

        // 安装版把同包工具暂移出可执行路径。目标若是没有工具的旧版，不会留下新版上传入口。
        internal static string StageReporter(string file,string digest)
        {
            string backup=null;
            RetryFile(delegate
            {
                if(!File.Exists(file) || Linked(file) || new FileInfo(file).Length>MaxSize)return;
                using(var read=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.None))
                    if(Hash(read)!=digest)return;
                string path=BackupPath(file);
                if(path!=file+".update-"+digest+".old")throw new InvalidDataException();
                File.Move(file,path);
                backup=path;
            });
            return backup;
        }

        // 成功后只丢弃本事务暂存的工具，失败时仅还原到空位或本次安装器写出的工具位置。
        internal static void FinishReporter(string file,string backup,string target,bool success)
        {
            if(backup==null || !File.Exists(backup) || Linked(backup) || new FileInfo(backup).Length>MaxSize)return;
            if(!success)
            {
                RestoreBackup(file,backup,target,true);
                return;
            }
            using(var read=File.OpenRead(backup))
                if(backup!=file+".update-"+Hash(read)+".old")return;
            File.Delete(backup);
        }

        // 安装器异常退出时也可能已经写入了目标文件。只允许还原本次备份，不覆盖未知文件。
        internal static void RestoreBackup(string program,string backup,string target,bool reporter=false)
        {
            RetryFile(delegate
            {
                if(!File.Exists(backup) || Linked(backup) || new FileInfo(backup).Length>MaxSize)return;
                using(var read=File.OpenRead(backup))
                    if(backup!=program+".update-"+Hash(read)+".old")return;
                if(!File.Exists(program)){File.Move(backup,program);return;}
                if(Product(program,target) && (!reporter ||
                    FileVersionInfo.GetVersionInfo(program).FileDescription=="ClearBar QuickReport"))
                    File.Replace(backup,program,null);
            });
        }

        /// <summary>主窗口和单实例信号释放后启动已核验的安装器。原文件在同目录暂存，失败尝试回滚；成功重启后返回真。</summary>
        internal bool Apply()
        {
            var trace=network??new NetTrace();
            trace.Mark(NetPoint.Handoff);
            string rollback=null,toolBackup=null;
            string tool=Path.Combine(DirectoryName,Reporter);
            bool moved=false,changed=false,confirmed=false;
            FileStream installedFile=null;
            try
            {
                if(verified==null || !Product(Program,Forms.Application.ProductVersion) || Installed!=wasInstalled)
                {
                    throw new InvalidOperationException();
                }
                string mode=portable?"portable":wasInstalled?"installed":"convert";
                string options="/SILENT /SUPPRESSMSGBOXES /NORESTART /NOCLOSEAPPLICATIONS /NORESTARTAPPLICATIONS "+
                    "/ClearBarMode="+mode+" /DIR=\""+DirectoryName+"\"";
                if(wasInstalled && !portable)
                {
                    trace.Mark(NetPoint.ReporterStage);
                    using(var input=typeof(Upgrade).Assembly.GetManifestResourceStream("QuickReport.sha256"))
                    using(var reader=new StreamReader(input))
                        toolBackup=StageReporter(tool,reader.ReadToEnd());
                }
                RetryFile(delegate
                {
                    rollback=BackupPath(Program);
                    File.Move(Program,rollback);
                },trace);
                moved=true;
                trace.Mark(NetPoint.Backup);
                using(var child=Process.Start(new ProcessStartInfo(setup,options){UseShellExecute=false,WorkingDirectory=folder}))
                {
                    trace.Mark(NetPoint.InstallerStart);
                    child.WaitForExit();
                    trace.Mark(child.ExitCode==0?NetPoint.InstallerOK:NetPoint.InstallerFail);
                    if(child.ExitCode!=0 || Installed==portable)
                    {
                        throw new InvalidDataException();
                    }
                }
                // Win32 可能按运行中的旧程序路径缓存版本信息。持有新文件的只读锁，使用本次专用副本核对真实版本。
                RetryFile(delegate{installedFile=File.Open(Program,FileMode.Open,FileAccess.Read,FileShare.Read);},trace);
                if(installedFile.Length>MaxSize || Linked(Program)){throw new InvalidDataException();}
                string check=Path.Combine(folder,"ClearBar.product");
                using(var copy=new FileStream(check,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {
                    installedFile.CopyTo(copy);
                }
                trace.Mark(NetPoint.CheckVersion);
                try{changed=Product(check,version);}
                finally{try{File.Delete(check);}catch(IOException){}catch(UnauthorizedAccessException){}}
                if(!changed){throw new InvalidDataException();}
                confirmed=true;
                trace.Mark(NetPoint.VersionOK);
            }
            catch(Exception error)
            {
                trace.Mark(NetPoint.InstallFault,0,error);
                TaskbarGuard.Log("update install",error);
                try
                {
                    if(installedFile!=null){installedFile.Dispose();installedFile=null;}
                    if(moved){trace.Mark(NetPoint.RestoreBegin);RestoreBackup(Program,rollback,version);}
                    // 失败后仅重新启动与本次暂存摘要一致的旧程序，避免运行安装意外留下的文件。
                    if(File.Exists(Program) && !Linked(Program) && !changed)
                    {
                        using(var read=File.OpenRead(Program))
                        {
                            confirmed=moved?rollback==Program+".update-"+Hash(read)+".old":Product(Program,Forms.Application.ProductVersion);
                        }
                    }
                    if(moved)trace.Mark(confirmed?NetPoint.RestoreOK:NetPoint.RestoreFailed);
                }
                catch(Exception fault){trace.Mark(NetPoint.RestoreFailed,0,fault);TaskbarGuard.Log("update restore",fault);}
            }
            try{FinishReporter(tool,toolBackup,version,changed);}
            catch(Exception error){trace.Mark(NetPoint.ReporterFailed,0,error);TaskbarGuard.Log("update report tool",error);}
            try
            {
                if(!confirmed){trace.Mark(NetPoint.Unconfirmed);return false;}
                using(var child=Process.Start(new ProcessStartInfo(Program,changed?"":"--update-failed")
                    {UseShellExecute=false,WorkingDirectory=DirectoryName}))
                {
                    // 子进程存活不能证明已接管任务栏。就绪由新实例单独报告。
                    trace.Mark(changed?NetPoint.LaunchNew:NetPoint.LaunchPrior);
                    bool running=child!=null && !child.WaitForExit(1800);
                    trace.Mark(running?NetPoint.StillRunning:NetPoint.EarlyExit);
                    return running;
                }
            }
            catch(Exception fault)
            {
                trace.Mark(NetPoint.LaunchFailed,0,fault);
                TaskbarGuard.Log("update relaunch",fault);
                return false;
            }
            finally{if(installedFile!=null){installedFile.Dispose();}}
        }

        /// <summary>结束本次事务，释放锁后只删除本次安装文件和空目录；文件占用时保留，不递归。</summary>
        public void Dispose()
        {
            if(verified!=null){verified.Dispose();verified=null;}
            try
            {
                if(Directory.Exists(folder) && !Linked(Cache) && !Linked(folder))
                {
                    if(File.Exists(setup) && !Linked(setup)){File.Delete(setup);}
                    Directory.Delete(folder,false);
                }
            }
            catch(Exception error){TaskbarGuard.Log("update cleanup",error);}
        }

        /// <summary>清理 dir 里的已验证旧组件。current 保留当前摘要，name 为唯一允许删除的组件名，保留链接和非空目录，文件被占用返回假。</summary>
        internal static bool CleanComponents(string dir,string current,string name)
        {
            if(!Directory.Exists(dir) || Linked(dir)){return true;}
            bool ok=true;
            foreach(string sub in Directory.GetDirectories(dir))
            {
                try
                {
                    string id=Path.GetFileName(sub);
                    if(id==current || id.Length!=64 || Linked(sub)){continue;}
                    string file=Path.Combine(sub,name);
                    if(!File.Exists(file) || Linked(file) || new FileInfo(file).Length>MaxSize){continue;}
                    using(var read=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.None))
                    {
                        if(Hash(read)!=id){continue;}
                    }
                    File.Delete(file);
                    if(Directory.GetFileSystemEntries(sub).Length==0){Directory.Delete(sub,false);}
                }
                catch(IOException){ok=false;}
                catch(UnauthorizedAccessException){ok=false;}
            }
            return ok;
        }

        // 连续五秒各屏都正常才允许清理。占用时仅再等一次，避免常驻程序反复扫描磁盘。
        internal sealed class Cleanup
        {
            long since=-1;
            internal bool Due(long now,bool ready,bool retry)
            {
                if(!ready){since=-1;return false;}
                if(since<0)since=now;
                return now-since>=(retry?60000:5000);
            }
        }

        // 保留版本最接近的已验证旧主程序。回滚后较新的备份原样保留，不把本地文件当作可执行的回滚来源。
        internal static void CleanBackups(string program,string current,bool uninstall)
        {
            string dir=Path.GetDirectoryName(program);
            if(Linked(dir))return;
            Version active=Updates.ParseVersion(current),best=null;
            string keep=null;
            foreach(string path in Directory.GetFiles(dir,"ClearBar.exe.update-*.old"))
            {
                try
                {
                    if(Linked(path) || new FileInfo(path).Length>MaxSize)continue;
                    string older=FileVersionInfo.GetVersionInfo(path).ProductVersion;
                    if(older==null || !Product(path,older))continue;
                    Version version=Updates.ParseVersion(older);
                    if(!uninstall && version>=active)continue;
                    using(var old=File.OpenRead(path))
                        if(path!=program+".update-"+Hash(old)+".old")continue;
                    string remove=path;
                    if(!uninstall && (best==null || version>best))
                    {
                        remove=keep;
                        keep=path;
                        best=version;
                    }
                    if(remove!=null && !Linked(remove))
                    {
                        using(var old=File.Open(remove,FileMode.Open,FileAccess.Read,FileShare.None))
                            if(remove!=program+".update-"+Hash(old)+".old")continue;
                        File.Delete(remove);
                    }
                }
                catch(IOException){}
                catch(UnauthorizedAccessException){}
                catch(InvalidDataException){}
            }
        }

        // 只清理澄栏备份、下载缓存和已释放的组件，遇到占用返回假，卸载不保留版本备份。
        internal static bool CleanOldFiles(bool uninstall=false)
        {
            try
            {
                if(Linked(DirectoryName))return true;
                CleanBackups(Program,Forms.Application.ProductVersion,uninstall);
                string root=Path.GetDirectoryName(Engine.Regions);
                if(!Directory.Exists(root) || Linked(root))return true;
                CleanDownloads(Cache,DateTime.UtcNow.AddDays(-1));
                using(var library=typeof(Upgrade).Assembly.GetManifestResourceStream("ClearBar.Xaml.dll"))
                {
                    return library==null || CleanComponents(Path.Combine(root,"Xaml"),Hash(library),"ClearBar.Xaml.dll");
                }
            }
            catch(Exception error){TaskbarGuard.Log("old version cleanup",error);return false;}
        }

        /// <summary>在 cache 专用下载目录移除 cutoff 之前的已知临时文件，不访问链接。返回是否清理成功。</summary>
        static bool CleanDownloads(string cache,DateTime cutoff)
        {
            bool ok=true;
            if(Directory.Exists(cache) && !Linked(cache))
            {
                foreach(string dir in Directory.GetDirectories(cache,"ClearBar-*"))
                {
                    try
                    {
                        Guid id;
                        string name=Path.GetFileName(dir);
                        if(name.Length!=41 || !Guid.TryParseExact(name.Substring(9),"N",out id) || Linked(dir) ||
                            Directory.GetLastWriteTimeUtc(dir)>cutoff){continue;}
                        foreach(string known in new[]{"ClearBar-Setup.exe","ClearBar.product"})
                        {
                            string file=Path.Combine(dir,known);
                            if(File.Exists(file) && !Linked(file) && new FileInfo(file).Length<=MaxSize){File.Delete(file);}
                        }
                        if(Directory.GetFileSystemEntries(dir).Length==0){Directory.Delete(dir,false);}
                    }
                    catch(IOException){ok=false;}
                    catch(UnauthorizedAccessException){ok=false;}
                }
            }
            return ok;
        }

        /// <summary>仅当 dir 是真正的空目录时移除它，不递归删除。</summary>
        static void RemoveEmpty(string dir)
        {
            if(Directory.Exists(dir) && !Linked(dir) && Directory.GetFileSystemEntries(dir).Length==0)
            {
                Directory.Delete(dir,false);
            }
        }

        /// <summary>清理 root 中本程序自有的设置、日志、通知和已校验缓存。返回是否完整，不沿用户指定的媒体路径删除。</summary>
        internal static bool RemoveProfile(string root)
        {
            if(!Directory.Exists(root)){return true;}
            if(Linked(root)){return false;}
            bool ok=true;
            foreach(string name in new[]{"appearance.txt","notifications.txt","notice-history.txt","delivery-state.txt","segments.txt",
                "foreground.txt","diagnostics.log","recovery.log","participation.txt"})
            {
                try
                {
                    string file=Path.Combine(root,name);
                    if(File.Exists(file) && !Linked(file)){File.Delete(file);}
                }
                catch(IOException){ok=false;}
                catch(UnauthorizedAccessException){ok=false;}
            }
            string legacy=Path.Combine(root,"2026.4-x64");
            if(Directory.Exists(legacy) && !Linked(legacy))
            {
                string file=Path.Combine(legacy,"appearance.txt");
                if(File.Exists(file) && !Linked(file)){File.Delete(file);}
                RemoveEmpty(legacy);
            }
            string cache=Path.Combine(root,"Updates"),xaml=Path.Combine(root,"Xaml");
            ok&=CleanDownloads(cache,DateTime.MaxValue);
            RemoveEmpty(cache);
            ok&=CleanComponents(xaml,null,"ClearBar.Xaml.dll");
            RemoveEmpty(xaml);
            RemoveEmpty(root);
            return ok;
        }
    }
#endif
}
