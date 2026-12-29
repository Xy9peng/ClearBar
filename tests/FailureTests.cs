// 2026/12/29 18:29:00  Xy9peng  核对 .18 故障报告中的产品版本。
// 2026/12/29 14:11:25  Xy9peng  用 .17 版本验证十二种语言的故障反馈。
using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using ClearBar;

partial class Tests
{
    static void CheckFailureReport()
    {
        int old=Locale.Index;
        try
        {
            FailureStage stage;
            int code;
            Assert(FailureReport.Parse(new[]{"--failure-report","Startup","80004005"},out stage,out code) &&
                code==unchecked((int)0x80004005) && stage==FailureStage.Startup,"typed startup report");
            Assert(!FailureReport.Parse(new[]{"--failure-report","Startup","password"},out stage,out code) &&
                !FailureReport.Parse(new[]{"--failure-report","3","00000000"},out stage,out code) &&
                !FailureReport.Parse(new[]{"--failure-report",@"C:\test","00000000"},out stage,out code),
                "refuse arbitrary report text and paths");
            var shortRun=TimeSpan.FromSeconds(2);
            Assert(TaskbarGuard.Reportable(unchecked((int)0xC000041D),false,false,shortRun,false) &&
                !TaskbarGuard.Reportable(0,false,false,shortRun,false) &&
                !TaskbarGuard.Reportable(1,false,false,shortRun,false) &&
                !TaskbarGuard.Reportable(TaskbarGuard.CrashExit,true,false,shortRun,false) &&
                !TaskbarGuard.Reportable(TaskbarGuard.CrashExit,false,true,shortRun,false) &&
                !TaskbarGuard.Reportable(TaskbarGuard.CrashExit,false,false,shortRun,true),
                "no crash prompts for normal exit, session end, unknown kills or immediate recovery loops");
            for(int i=0;i<Locale.Codes.Length;i++)
            {
                Locale.Index=i;
                bool valid=true;
                foreach(FailureStage phase in Enum.GetValues(typeof(FailureStage)))
                {
                    var item=new FailureReport(phase,0,"1.0.20261229.18",26200,new string[0]);
                    string encoded=item.Payload(false);
                    valid&=encoded.StartsWith("kind=0&") && !encoded.Contains("&diag=") &&
                        item.Preview(false).Contains("Stage="+phase) && !string.IsNullOrEmpty(Locale.Text("FaultConsent"));
                }
                Assert(valid,"failure feedback text protocol "+Locale.Codes[i]);
            }
            Locale.Index=0;
            var sample=new FailureReport(FailureStage.Runtime,unchecked((int)0xC0000005),"1.0.20261229.18",26200,
                new[]{"20261228110000 ! crash 0xC0000005"});
            string payload=sample.Payload(true);
            string data=payload.Substring(payload.IndexOf("&diag=",StringComparison.Ordinal)+6).Replace('-','+').Replace('_','/');
            var bytes=Convert.FromBase64String(data.PadRight((data.Length+3)/4*4,'='));
            Assert(payload.StartsWith("kind=files0&") && payload.Contains("&count=0&diag=") &&
                System.Text.Encoding.UTF8.GetString(bytes)==sample.Detail && sample.Detail.StartsWith("Windows ") &&
                sample.Preview(true).EndsWith(sample.Detail) && !sample.Preview(false).Contains("! crash"),
                "optional diagnostic file matches preview and mail service header");
            int calls=0;
            using(var form=sample.Dialog(delegate{calls++;return true;}))
            {
                var include=(CheckBox)form.Controls.Find("Include",true)[0];
                var preview=(TextBox)form.Controls.Find("Preview",true)[0];
                bool safe=!include.Checked && preview.ReadOnly && !preview.Text.Contains("! crash") &&
                    form.AcceptButton==null && form.CancelButton!=null;
                include.Checked=true;
                Assert(safe && preview.Text.Replace("\r\n","\n")==sample.Preview(true) && calls==0,
                    "report is read-only, opt-in and never sent on preview");
            }
            using(var form=sample.Dialog(null))
                Assert(!form.Controls.Find("Submit",true)[0].Enabled && calls==0,"close and missing endpoint cannot send");
        }
        finally{Locale.Index=old;}
    }
}
