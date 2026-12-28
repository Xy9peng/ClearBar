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
        readonly string title,version,summary;
        internal readonly string Detail;

        internal FailureReport(FailureStage phase,int code,string product,int build,string[] recent)
        {
            stage=phase;
            version=product;
            title=Locale.Text(phase==FailureStage.Startup?"StartupFault":phase==FailureStage.Runtime?"RuntimeFault":"SetupFault");
            summary=string.Format(CultureInfo.InvariantCulture,"ClearBar {0}\nWindows {1}\nStage={2}\n{3}",
                version,build,phase,code==0?"":("Code=0x"+code.ToString("X8",CultureInfo.InvariantCulture))).TrimEnd();
            // 只附上已经过 Diagnostics.Recent 时间和格式白名单过滤的定型事件。
            int count=Math.Min(80,recent.Length);
            Detail=count==0?"":"Windows "+build+"\n"+string.Join("\n",recent,recent.Length-count,count);
        }
        internal string Preview(bool include)
        {
            return title+"\n"+summary+(include && Detail.Length>0?"\n\n"+Detail:"");
        }
        internal string Payload(bool include)
        {
            string form=Feedback.Encode(0,title,"ClearBar / "+stage,"",version,summary);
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
                    using(var form=report.Dialog(endpoint==null?null:new Func<string,bool,CancellationToken,bool>(
                        (body,files,token)=>Feedback.Post(endpoint,body,files,false,token))))
                        form.ShowDialog();
                }
            }
            catch(Exception){/* 报告窗口本身不再次触发报告。 */}
        }

        // 只在用户按下发送后编码并提交当前预览。无自动发送、无自动重试、无本地待发队列。
        internal Form Dialog(Func<string,bool,CancellationToken,bool> send)
        {
            var form=new Form{Text=title,StartPosition=FormStartPosition.CenterScreen,
                AutoScaleMode=AutoScaleMode.Dpi,BackColor=SystemColors.Window,ForeColor=SystemColors.WindowText,
                Font=new Font(Locale.Index<4?"Microsoft YaHei UI":"Segoe UI",10f),ClientSize=new Size(550,416),
                MinimizeBox=false,MaximizeBox=false,ShowIcon=false,FormBorderStyle=FormBorderStyle.FixedDialog};
            var heading=new Label{Text=title,Font=new Font(form.Font.FontFamily,13f,FontStyle.Bold),Dock=DockStyle.Fill,
                TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
            var hint=new Label{Text=Locale.Text("FaultConsent"),Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft};
            var preview=new TextBox{Name="Preview",Multiline=true,ReadOnly=true,WordWrap=false,ScrollBars=ScrollBars.Both,
                Dock=DockStyle.Fill,BackColor=SystemColors.Window,Text=Preview(false).Replace("\n","\r\n"),AccessibleName=Locale.Text("Review")};
            var include=new CheckBox{Name="Include",Text=Locale.Text("IncludeLog"),Dock=DockStyle.Fill,Enabled=Detail.Length>0};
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
            tips.SetToolTip(include,Locale.Text("Review"));
            tips.SetToolTip(close,Locale.Text("Close"));
            include.CheckedChanged+=delegate{preview.Text=Preview(include.Checked).Replace("\n","\r\n");};
            CancellationTokenSource current=null;
            form.FormClosing+=delegate{if(current!=null)current.Cancel();};
            form.Disposed+=delegate{tips.Dispose();heading.Font.Dispose();form.Font.Dispose();};
            form.AutoScaleDimensions=new SizeF(96,96);
            submit.Click+=async delegate
            {
                if(current!=null || send==null || !submit.Enabled)return;
                bool attached=include.Checked;
                submit.Enabled=include.Enabled=false;
                status.Text=Locale.Text("Sending");
                bool ok=false;
                using(var wait=new CancellationTokenSource())
                {
                    current=wait;
                    try
                    {
                        string body=Payload(attached);
                        ok=await Feedback.SendOnce(token=>send(body,attached,token),wait,attached?45000:28000);
                    }
                    catch(Exception){ok=false;}
                    finally{current=null;}
                }
                if(form.IsDisposed || !form.Visible)return;
                status.Text=Locale.Text(ok?"Sent":"NotSent");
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
