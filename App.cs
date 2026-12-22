using System;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using Timer=System.Windows.Forms.Timer;

[assembly: AssemblyTitle("澄栏 ClearBar")]
[assembly: AssemblyProduct("ClearBar")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyCompany("Xy9peng")]

namespace ClearBar {
    internal sealed class App : Form {
        static readonly Color ink=Color.FromArgb(20,43,62), muted=Color.FromArgb(81,103,122), teal=Color.FromArgb(0,104,103);
        readonly NotifyIcon tray=new NotifyIcon();
        readonly Timer timer=new Timer();
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly Button[] styles=new Button[3];
        readonly Label status, detail;
        readonly Button refresh;
        readonly CheckBox login;
        readonly PictureBox banner=new PictureBox();
        readonly EventWaitHandle signal;
        Recovery recovery=new Recovery();
        double started, stable, next;
        string lastKey="";
        int style, launches;
        bool quitting, blocked, recheckExisting;
        float scale;
        int Px(int i){return (int)Math.Round(i*scale);}
        Font Face(int size,bool bold) {return new Font("Microsoft YaHei UI",Px(size),bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
        T Add<T>(T c,int x,int y,int w,int h) where T:Control {
            c.SetBounds(Px(x),Px(y),Px(w),Px(h)); Controls.Add(c); return c;
        }
        Label Caption(string t,int x,int y,int w,int size,bool bold) {
            return Add(new Label{Text=t,Font=Face(size,bold),ForeColor=bold?ink:muted,TextAlign=ContentAlignment.MiddleLeft},x,y,w,size+14);
        }
        Button ActionButton(string t,int x,int y,int w,Action fn) {
            Button b=Add(new Button{Text=t,FlatStyle=FlatStyle.Flat,BackColor=Color.White,Cursor=Cursors.Hand,ForeColor=ink},x,y,w,40);
            b.FlatAppearance.BorderColor=Color.FromArgb(204,218,223);
            b.Click+=delegate{Try(fn);}; return b;
        }
        public App(EventWaitHandle show) {
            signal=show;
            using(var g=Graphics.FromHwnd(IntPtr.Zero))scale=Math.Min(g.DpiX/96f,(Screen.PrimaryScreen.WorkingArea.Height-60)/520f);
            AutoScaleMode=AutoScaleMode.None; Font=Face(14,false);
            BackColor=Color.FromArgb(246,249,250); ForeColor=ink;
            ClientSize=new Size(Px(500),Px(520)); FormBorderStyle=FormBorderStyle.FixedSingle;
            MaximizeBox=false; StartPosition=FormStartPosition.CenterScreen;
            Text="澄栏  ClearBar"; Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            style=Engine.ReadStyle();
            Add(banner,0,0,500,158).Paint+=PaintPreview;
            Caption("任务栏外观",24,174,190,16,true);
            Caption("选择后立即生效",352,174,134,13,false);
            for(int i=0;i<3;i++) {
                int index=i;
                styles[i]=ActionButton(Engine.Labels[i],24+i*154,213,144,delegate{Choose(index);});
            }
            Highlight();
            status=Caption("正在准备任务栏",24,276,310,16,true);
            detail=Caption("正在读取 Windows 桌面状态",24,313,452,13,false);
            refresh=ActionButton("重新应用",355,271,121,RefreshStyle);
            login=Add(new CheckBox{Text="登录 Windows 后自动启动",Checked=Engine.AutoStart,Cursor=Cursors.Hand},26,351,430,32);
            login.Click+=delegate{Try(delegate{Engine.AutoStart=login.Checked;});login.Checked=Engine.AutoStart;};
            Caption("启用前，请先关闭其他任务栏美化工具的自启动。",24,384,456,13,false);
            ActionButton("关于澄栏",24,451,115,About);
            ActionButton("退出",215,451,95,Quit);
            Button hide=ActionButton("收起到托盘",322,451,154,Hide);
            hide.BackColor=ink;hide.ForeColor=Color.White;hide.FlatAppearance.BorderSize=0;
            var menu=new ContextMenuStrip();
            menu.Items.Add("打开澄栏",null,delegate{Reveal();});
            menu.Items.Add(new ToolStripSeparator());
            for(int j=0;j<3;j++) {
                int ix=j;
                menu.Items.Add(Engine.Labels[j],null,delegate{Try(delegate{Choose(ix);});});
            }
            menu.Items.Add("重新应用",null,delegate{Try(RefreshStyle);});
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("退出澄栏",null,delegate{Quit();});
            tray.Icon=Icon;tray.Text="澄栏 ClearBar";tray.ContextMenuStrip=menu;
            tray.MouseClick+=delegate(object o,MouseEventArgs e){if(e.Button==MouseButtons.Left)Reveal();};
            tray.Visible=true;
            timer.Interval=1000;
            timer.Tick+=delegate{
                if(signal.WaitOne(0))Reveal();
                if(!blocked && clock.Elapsed.TotalSeconds>=next)Try(Check);
            };
            timer.Start();
        }
        void Try(Action f) {
            try{f();}catch(Exception ex){blocked=true;Set("操作未完成",ex.Message,false);Reveal();}
        }
        void Set(string text,string more,bool ok) {
            status.Text=text; status.ForeColor=ok?teal:ink; detail.Text=more;
            tray.Text="澄栏 · "+text;
        }
        void RestartChecks(){
            recovery=new Recovery(); started=clock.Elapsed.TotalSeconds; next=0; blocked=false;
        }
        void Check() {
            double now=clock.Elapsed.TotalSeconds; next=now+2;
            Probe p=Probe.Read();
            int pid=p.Engine!=0?p.Engine:Engine.Existing();
            if(pid!=0 && !Engine.Ours(pid)) {
                Set("其他版本正在运行","请退出原版 TranslucentTB，澄栏会自动继续。",false);
                lastKey="";next=now+5;return;
            }
            if(lastKey!=p.Key) {lastKey=p.Key;stable=now;RestartChecks();}
            if(!p.Ready) {
                stable=now;
                Set("等待桌面就绪",p.Problem,false);next=now+4;return;
            }
            if(pid==0) {
                if(launches>=2) {blocked=true;Set("外观组件已停止","请检查运行库，或点击「重新应用」重试。",false);Reveal();return;}
                if(now-stable<(launches==0?2:10)) {Set("正在准备外观","待 Windows 任务栏稳定后应用所选外观。",false);return;}
                recheckExisting=p.Attached;
                launches++; Engine.Launch(style); next=now+4;
                Set("正在应用"+Engine.Labels[style],"等待外观组件就绪。",false);return;
            }
            // Explorer can keep a DLL mapped after a previous session ends.
            // Ask our new process to enumerate taskbars once before reporting a match.
            if(recheckExisting && p.Engine!=0 && p.Supported) {
                recheckExisting=false;
                if(Link.Refresh(p,true)) {
                    Set("正在确认外观","等待新会话完成初始化。",false);next=now+3;return;
                }
                blocked=true;Set("无法确认连接","点击「重新应用」再次尝试。",false);Reveal();return;
            }
            if(recovery.Success && !p.Attached) RestartChecks();
            recovery.Tick(p,now-started,delegate(Probe q){return Engine.Ours(q.Engine) && Link.Refresh(q,false);});
            if(recovery.Success) {
                next=now+20;
                Set("任务栏已连接","当前外观 · "+Engine.Labels[style]+"     /     自动检测已开启",true);
            } else {
                Set(recovery.Status,recovery.Done?"可点击「重新应用」再次检查。":"等待连接 · 已请求刷新 "+recovery.Requests+" / 3 次",false);
                if(recovery.Done){blocked=true;Reveal();}
            }
        }
        void RefreshStyle() {
            launches=0; RestartChecks(); Engine.Save(style);
            Probe p=Probe.Read();
            if(Engine.Ours(p.Engine) && Link.Refresh(p,true)) {
                Set("已请求重新应用","正在检查任务栏连接。",false); next=clock.Elapsed.TotalSeconds+3;
            } else Check();
        }
        void Choose(int i) {
            Engine.Save(i);style=i;Highlight();RestartChecks();Check();
        }
        void Highlight() {
            for(int i=0;i<3;i++){
                bool selected=i==style;
                styles[i].BackColor=selected?teal:Color.White;
                styles[i].ForeColor=selected?Color.White:ink;
                styles[i].FlatAppearance.BorderSize=selected?0:1;
                styles[i].AccessibleName=Engine.Labels[i]+(selected?" 已选":"");
            }
            banner.Invalidate();
        }
        void PaintPreview(object sender,PaintEventArgs e) {
            Graphics g=e.Graphics;g.ScaleTransform(banner.Width/500f,banner.Height/158f);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var bg=new LinearGradientBrush(new Rectangle(0,0,500,158),Color.FromArgb(9,44,69),Color.FromArgb(72,183,179),8f))
                g.FillRectangle(bg,0,0,500,158);
            using(var sun=new SolidBrush(Color.FromArgb(255,234,187)))g.FillEllipse(sun,374,25,54,54);
            for(int k=0;k<3;k++) {
                using(var path=new GraphicsPath())using(var brush=new SolidBrush(new[]{Color.FromArgb(67,152,156),Color.FromArgb(25,111,126),Color.FromArgb(12,72,91)}[k])) {
                    int offset=30*k;
                    path.AddBezier(-5,95+offset,130,160+offset,259,30+offset,325,63+offset);
                    path.AddBezier(325,63+offset,415,98+offset,455,22+offset,505,50+offset);
                    path.AddLine(505,200,-5,200);path.CloseFigure();g.FillPath(brush,path);
                }
            }
            using(var title=new Font("Microsoft YaHei UI",26,FontStyle.Bold,GraphicsUnit.Pixel))
                g.DrawString("澄栏",title,Brushes.White,20,18);
            using(var small=new Font("Segoe UI",14,FontStyle.Regular,GraphicsUnit.Pixel))
                g.DrawString("C L E A R B A R",small,Brushes.White,24,59);
            using(var strip=new SolidBrush(new[]{Color.Transparent,Color.FromArgb(108,213,244,248),Color.FromArgb(24,40,61)}[style]))g.FillRectangle(strip,0,119,500,40);
            for(int n=0;n<4;n++)g.FillRectangle(Brushes.White,192+(n%2)*9,131+(n/2)*9,7,7);
            using(var pen=new Pen(Color.White,2)){g.DrawEllipse(pen,226,131,12,12);g.DrawLine(pen,236,141,242,147);}
            g.FillRectangle(Brushes.Khaki,259,133,17,13);g.FillRectangle(Brushes.Gold,259,130,8,4);
            g.FillEllipse(Brushes.PaleTurquoise,292,130,17,17);
            g.FillEllipse(Brushes.Teal,297,135,7,7);
        }
        void Reveal(){Show();WindowState=FormWindowState.Normal;Activate();}
        void About(){
            MessageBox.Show(this,"澄栏 ClearBar   1.0.0   ·   Windows 11 x64\n\n© 2026 Xy9peng   ·   MITNC-1.0\n外观组件  TranslucentTB 2026.4   ·   GPLv3\n\n关闭窗口后在托盘运行，选择「退出」恢复系统外观。\n项目主页  github.com/Xy9peng/ClearBar","关于澄栏");
        }
        void Quit(){quitting=true;Close();}
        protected override void OnFormClosing(FormClosingEventArgs e) {
            if(!quitting && e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();return;}
            timer.Stop();tray.Visible=false;tray.Dispose();Engine.CloseOwn();base.OnFormClosing(e);
        }
        [STAThread] static void Main(string[] args) {
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            bool first;
            using(var show=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\ClearBar.Show.15C09FD6",out first)) {
                if(!first){show.Set();return;}
                try {
                    using(var app=new App(show)){
                        if(args.Length>0 && args[0]=="--login")
                            app.Shown+=delegate{app.Hide();};
                        Application.Run(app);
                    }
                } catch(Exception e){MessageBox.Show(e.Message,"澄栏");}
            }
        }
    }
}
