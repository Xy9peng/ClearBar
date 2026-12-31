using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace ClearBar
{
    // 与 WPF、任务栏和恢复进程分离，连面板都没创建时也可报告。参数只接收固定阶段和错误码。
    internal enum FailureStage { InstallFiles, InstallFinish, LoginSetup, Startup, Runtime, Update }
    internal sealed class FailureReport
    {
        readonly FailureStage stage;
        readonly int code,build;
        readonly string title,version,problem;
        internal readonly string Detail;

        internal FailureReport(FailureStage phase,int code,string product,int build,string[] recent)
        {
            stage=phase;
            this.code=code;
            this.build=build;
            version=product;
            title=Locale.Text(phase==FailureStage.Startup?"StartupFault":phase==FailureStage.Runtime?"RuntimeFault":"SetupFault");
            problem="Stage="+phase+(code==0?"":"\nCode=0x"+code.ToString("X8",CultureInfo.InvariantCulture));
            Detail=Incident(phase,build,recent);
        }

        // 按本次故障分界，恢复进程的就绪状态可以补入，其他运行的普通历史不混入附件。
        internal static string Incident(FailureStage phase,int build,string[] recent)
        {
            var lines=Array.FindAll(recent,Diagnostics.ValidLine);
            bool crash=phase==FailureStage.Startup || phase==FailureStage.Runtime;
            int fault=crash?Array.FindLastIndex(lines,line=>line.Contains(" ! crash ") || line.Contains(" ! exit ")):-1;
            int start=fault>=0?fault:lines.Length-1;
            while(start>=0 && !lines[start].EndsWith(" ~ Run",StringComparison.Ordinal) &&
                !lines[start].EndsWith(" ~ Recover",StringComparison.Ordinal))start--;
            // 轮换或清空后缺少启动标记时，只取最后一次启动或故障快照之后的记录。
            if(start<0)
            {
                start=0;
                for(int i=fault>=0?fault:lines.Length-1;i>=0;i--)
                {
                    string line=lines[i];
                    if(line.Contains(" ~ Error ") || (line.Length>18 && line[16]==' ' && line[17]=='0'))
                    {
                        start=i;
                        break;
                    }
                }
            }
            var selected=new System.Collections.Generic.List<string>();
            int regular=0,detail=0;
            for(int i=lines.Length-1;i>=start;i--)
            {
                string line=lines[i];
                if(fault>=0 && i>fault)
                {
                    if(line.EndsWith(" ~ Run",StringComparison.Ordinal))return "";
                    if(line[15]!='~')continue;
                }
                // 定型运行链已受 32 KiB 文件和 36 KiB 附件双重限制，不能再次截掉启动和首因。
                if(line[15]!='%' && (line[15]=='~' ? ++detail>80 : ++regular>80))continue;
                selected.Add(line);
            }
            if(selected.Count==0)return "";
            selected.Reverse();
            return Diagnostics.LogText("Windows "+build,selected.ToArray());
        }

        // 特殊情况入口仅提交当前用户最近一次运行的白名单诊断，不附恢复原文、路径、桌面或反馈草稿。
        internal static string QuickPayload(string version,int build,string[] events)
        {
            var valid=Array.FindAll(events,Diagnostics.ValidLine);
            if(valid.Length==0)return null;
            // 恢复实例已启动时，保留最近一次异常及其后的恢复结果。
            int start=Array.FindLastIndex(valid,x=>x.EndsWith(" ~ Run",StringComparison.Ordinal));
            if(start<0)start=0;
            var tail=new string[valid.Length-start];
            Array.Copy(valid,start,tail,0,tail.Length);
            string detail=Diagnostics.LogText("Windows "+build,tail);
            string form=Feedback.Encode(0,"澄栏诊断日志","ClearBar / Diagnostics","",version);
            return Feedback.IncludeFiles(form,new FeedbackFile[0],detail);
        }

        // 清空、关闭、保留期缩短或出现另一次故障后，不能继续发送窗口中已失效的附件。
        // 允许末尾新增恢复结果，但绝不在提交时偷偷追加尚未预览的内容。
        internal FailureReport Refresh(Func<string[]> read)
        {
            if(Detail.Length==0)return null;
            try
            {
                var current=new FailureReport(stage,code,version,build,read());
                return current.Detail==Detail || current.Detail.StartsWith(Detail+"\n",StringComparison.Ordinal)?current:null;
            }
            catch(Exception){return null;}
        }
        internal string Preview(bool include)
        {
            return title+"\nClearBar "+version+"\n"+problem+(include && Detail.Length>0?"\n\n"+Detail:"");
        }
        internal string Payload(bool include)
        {
            string form=Feedback.Encode(0,title,problem,"",version);
            if(form==null)throw new InvalidDataException();
            return Feedback.IncludeFiles(form,new FeedbackFile[0],include?Detail:"");
        }

        internal static bool Parse(string[] args,out FailureStage stage,out int code)
        {
            stage=FailureStage.Startup;code=0;
            return args.Length==3 && args[0]=="--failure-report" && Enum.TryParse(args[1],out stage) &&
                Enum.IsDefined(typeof(FailureStage),stage) && stage.ToString()==args[1] &&
                args[2].Length==8 && int.TryParse(args[2],NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out code);
        }

        internal static void Launch(FailureStage stage,int code)
        {
            try
            {
                using(Process.Start(new ProcessStartInfo(Application.ExecutablePath,
                    "--failure-report "+stage+" "+code.ToString("X8")){UseShellExecute=false})){}
            }
            catch(Exception){/* 不能启动报告进程时，仍须允许保护进程继续还原。 */}
        }

        internal static void Run(string[] args)
        {
            try
            {
                FailureStage stage;
                int code;
                if(!Parse(args,out stage,out code) || !Environment.UserInteractive)return;
                bool first;
                using(var gate=new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\ClearBar.FailureReport.1",out first))
                {
                    if(!first)return;
                    Application.EnableVisualStyles();
                    string[] recent=new string[0];
                    Engine.Logging=false;
                    if(stage!=FailureStage.InstallFiles && stage!=FailureStage.InstallFinish)
                    {
                        try
                        {
                            Engine.ReadReportPreferences();
                            if(Engine.Logging)recent=Diagnostics.ReportEvents();
                        }
                        catch(Exception){Engine.Logging=false;}
                    }
                    var report=new FailureReport(stage,code,Application.ProductVersion,Environment.OSVersion.Version.Build,recent);
                    string endpoint=Feedback.Endpoint();
                    if(endpoint==null && report.Detail.Length!=0)NetTrace.Begin(NetPoint.Incident).Finish(false,NetPoint.MissingService);
                    var attempt=new FeedbackAttempt();
                    using(var form=report.Dialog(endpoint==null?null:new Func<string,bool,CancellationToken,bool>(
                        (body,files,token)=>Feedback.Post(endpoint,body,files,false,token,attempt)),delegate
                        {
                            // 只在勾选时重新取样，此后固定预览。恢复实例可能已就绪，也可能已清空日志。
                            Engine.ReadReportPreferences();
                            return Diagnostics.ReportEvents();
                        },attempt))
                        form.ShowDialog();
                }
            }
            catch(Exception){/* 报告窗口本身不再次触发报告。 */}
        }

        // 只在用户按下发送后编码并提交当前预览。无自动发送、无自动重试、无本地待发队列。
        internal Form Dialog(Func<string,bool,CancellationToken,bool> send,Func<string[]> refresh=null,FeedbackAttempt attempt=null)
        {
            var form=new Form{Text=title,StartPosition=FormStartPosition.CenterScreen,
                AutoScaleMode=AutoScaleMode.Dpi,BackColor=SystemColors.Window,ForeColor=SystemColors.WindowText,
                Font=new Font(Locale.Index<4?"Microsoft YaHei UI":"Segoe UI",10f),ClientSize=new Size(550,416),
                MinimizeBox=false,MaximizeBox=false,ShowIcon=false,FormBorderStyle=FormBorderStyle.FixedDialog};
            var heading=new Label{Text=title,Font=new Font(form.Font.FontFamily,13f,FontStyle.Bold),Dock=DockStyle.Fill,
                TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
            var hint=new Label{Text=Locale.Text("FaultConsent"),Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft};
            var include=new CheckBox{Name="Include",Text=Locale.Text("IncludeLog"),Dock=DockStyle.Fill,
                Enabled=Detail.Length>0,Checked=Detail.Length>0};
            var preview=new TextBox{Name="Preview",Multiline=true,ReadOnly=true,WordWrap=false,ScrollBars=ScrollBars.Both,
                Dock=DockStyle.Fill,BackColor=SystemColors.Window,Text=Preview(include.Checked).Replace("\n","\r\n"),AccessibleName=Locale.Text("Review")};
            var status=new Label{Name="Status",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,
                Text=send==null?Locale.Text("NoService"):""};
            var submit=new Button{Name="Submit",AutoSize=true,MinimumSize=new Size(100,34),Enabled=send!=null,Text=Locale.Text("Submit")};
            if(!SystemInformation.HighContrast)
            {
                heading.ForeColor=Color.FromArgb(15,52,80);
                submit.FlatStyle=FlatStyle.Flat;
                submit.FlatAppearance.BorderSize=0;
                submit.BackColor=Color.FromArgb(0,101,189);
                submit.ForeColor=Color.White;
            }
            var close=new Button{Name="CloseReport",AutoSize=true,MinimumSize=new Size(100,34),Text=Locale.Text("Close"),DialogResult=DialogResult.Cancel};
            var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft};
            buttons.Controls.Add(close);buttons.Controls.Add(submit);
            var layout=new TableLayoutPanel{ColumnCount=1,RowCount=6,Padding=new Padding(17,10,17,12),Dock=DockStyle.Fill};
            foreach(int size in new[]{36,78,0,36,46,46})layout.RowStyles.Add(size==0?
                new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.Absolute,size));
            layout.Controls.Add(heading,0,0);layout.Controls.Add(hint,0,1);layout.Controls.Add(preview,0,2);
            layout.Controls.Add(include,0,3);layout.Controls.Add(status,0,4);layout.Controls.Add(buttons,0,5);
            form.Controls.Add(layout);
            form.CancelButton=close;
            form.ActiveControl=close;
            form.AcceptButton=null;
            var tips=new ToolTip{InitialDelay=500};
            tips.SetToolTip(submit,Locale.Text("FaultConsent"));
            tips.SetToolTip(include,Locale.Text("IncludeLogHint"));
            tips.SetToolTip(close,Locale.Text("Close"));
            FailureReport shown=this;
            include.CheckedChanged+=delegate
            {
                if(include.Checked && refresh!=null)
                {
                    var updated=Refresh(refresh);
                    if(updated==null)
                    {
                        include.Checked=include.Enabled=false;
                        return;
                    }
                    shown=updated;
                }
                preview.Text=shown.Preview(include.Checked).Replace("\n","\r\n");
            };
            CancellationTokenSource current=null;
            form.FormClosing+=delegate{if(current!=null)current.Cancel();};
            form.Disposed+=delegate{tips.Dispose();heading.Font.Dispose();form.Font.Dispose();};
            form.AutoScaleDimensions=new SizeF(96,96);
            submit.Click+=async delegate
            {
                if(current!=null || send==null || !submit.Enabled)return;
                bool attached=include.Checked;
                if(attached && refresh!=null && shown.Refresh(refresh)==null)
                {
                    include.Checked=include.Enabled=false;
                    NetTrace.Begin(NetPoint.Incident).Finish(false,NetPoint.NoSnapshot);
                    status.Text=Locale.Text("NoRecentLog");
                    return;
                }
                var trace=NetTrace.Begin(NetPoint.Incident);
                submit.Enabled=include.Enabled=false;
                if(attempt!=null)attempt.Status="UploadOffline";
                status.Text=Locale.Text("Sending");
                bool ok=false;
                using(var wait=new CancellationTokenSource())
                {
                    current=wait;
                    try
                    {
                        string body=shown.Payload(attached);
                        ok=await Feedback.SendOnce(token=>send(body,attached,token),wait,attached?45000:28000,trace);
                    }
                    catch(Exception error){trace.Mark(NetPoint.TransportFault,0,error);trace.Finish(false);ok=false;}
                    finally{current=null;}
                }
                if(form.IsDisposed || !form.Visible)return;
                status.Text=Locale.Text(ok?"Sent":attempt==null?"NotSent":attempt.Status);
                if(!ok)
                {
                    submit.Text=Locale.Text("RetryAction");
                    submit.Enabled=true;
                    include.Enabled=Detail.Length>0;
                }
            };
            return form;
        }
    }
}
