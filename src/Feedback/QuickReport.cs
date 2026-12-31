// 2026/12/31 09:36:00  Xy9peng  安装目录内由用户主动运行的一次性诊断工具，不启动 WPF 面板或任务栏。
using System;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyProduct("ClearBar")]
[assembly: System.Reflection.AssemblyCompany("Xy9peng")]
[assembly: System.Reflection.AssemblyTitle("ClearBar QuickReport")]

namespace ClearBar
{
    internal static class QuickReport
    {
        // 只接受双击启动，无路径、收件人或服务地址参数。关闭进度窗可停止等待。
        [STAThread]
        static void Main(string[] args)
        {
            if(args.Length!=0 || !Environment.UserInteractive)return;
            bool first;
            using(var gate=new Mutex(false,@"Local\ClearBar.QuickReport.1",out first))
            {
                if(!first)return;
                Application.EnableVisualStyles();
                using(var stop=new CancellationTokenSource())
                using(var form=new Form{Text="澄栏 ClearBar",Width=420,Height=165,AutoScaleMode=AutoScaleMode.Dpi,
                    StartPosition=FormStartPosition.CenterScreen,FormBorderStyle=FormBorderStyle.FixedDialog,
                    MaximizeBox=false,MinimizeBox=false})
                {
                    var status=new Label{Dock=DockStyle.Fill,Padding=new Padding(16),TextAlign=System.Drawing.ContentAlignment.MiddleCenter};
                    form.Controls.Add(status);
                    form.FormClosing+=delegate{stop.Cancel();};
                    form.Shown+=async delegate
                    {
                        var attempt=new FeedbackAttempt();
                        try
                        {
                            Engine.ReadReportPreferences();
                            string endpoint=Feedback.Endpoint();
                            string body=FailureReport.QuickPayload(Application.ProductVersion,
                                Environment.OSVersion.Version.Build,Diagnostics.ReportEvents());
                            if(body==null || endpoint==null)
                            {
                                if(body!=null)NetTrace.Begin(NetPoint.Quick).Finish(false,NetPoint.MissingService);
                                status.Text=Locale.Text(body==null?"NoRecentLog":"NoService");
                                return;
                            }
                            var trace=NetTrace.Begin(NetPoint.Quick);
                            status.Text=Locale.Text("Sending");
                            bool ok=await Feedback.SendOnce(token=>Feedback.Post(endpoint,body,true,false,token,attempt),stop,45000,trace);
                            if(!form.IsDisposed)status.Text=Locale.Text(ok?"Sent":attempt.Status);
                        }
                        catch(Exception)
                        {
                            if(!form.IsDisposed)status.Text=Locale.Text("NotSent");
                        }
                    };
                    Application.Run(form);
                }
            }
        }
    }
}
