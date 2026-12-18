using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;

namespace CampusLink {
    internal class Dashboard : Form {
        readonly Label state=new Label(), info=new Label();
        readonly TextBox user=new TextBox(), pass=new TextBox();
        readonly Button toggle=new Button();
        readonly CheckBox runAtLogin=new CheckBox(), keepAwake=new CheckBox();
        readonly NotifyIcon icon=new NotifyIcon();
        readonly JavaScriptSerializer json=new JavaScriptSerializer();
        readonly System.Windows.Forms.Timer pulse=new System.Windows.Forms.Timer();
        readonly Color ink=Color.FromArgb(23,43,70), teal=Color.FromArgb(0,112,103);
        readonly string logFile=Program.Data("history.log");
        const string Idle="开始守护";
        bool quitting;
        CancellationTokenSource stop;
        [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint flags);
        void SetAwake(bool on) {
            bool ac=SystemInformation.PowerStatus.PowerLineStatus==PowerLineStatus.Online;
            SetThreadExecutionState(on && ac ? 0x80000001u : 0x80000000u);
        }
        void Put(Control c,int x,int y,int w,int h,string text) {
            c.SetBounds(x,y,w,h); c.Text=text;
            Controls.Add(c);
        }
        internal Dashboard(EventWaitHandle signal,bool tray) {
            SuspendLayout();
            AutoScaleDimensions=new SizeF(96,96);
            AutoScaleMode=AutoScaleMode.Dpi;
            Font=new Font("Microsoft YaHei UI",10);
            BackColor=Color.FromArgb(245,248,250);
            ForeColor=ink; Text="i-HDU 自动重连";
            ClientSize=new Size(440,338);
            StartPosition=FormStartPosition.CenterScreen;
            MaximizeBox=false; FormBorderStyle=FormBorderStyle.FixedSingle;
            using(var mem=new MemoryStream(Program.Resource("Campus.ico")))
            using(var ico=new Icon(mem,32,32)) Icon=(Icon)ico.Clone();
            state.Font=new Font(Font.FontFamily,16,FontStyle.Bold);
            state.ForeColor=teal;
            Put(state,22,16,396,38,"i-HDU  ·  自动重连");
            Put(info,24,59,392,48,"输入校园网账号和密码即可。已联网时也能启动。");
            Put(new Label(),24,113,64,26,"账号");
            Put(user,88,108,328,30,"");
            Put(new Label(),24,155,64,26,"密码");
            Put(pass,88,150,328,30,""); pass.UseSystemPasswordChar=true;
            Put(runAtLogin,24,193,203,26,"登录 Windows 后自启");
            Put(keepAwake,235,193,184,26,"接电时防止自动睡眠");
            Put(toggle,24,234,392,45,Idle);
            toggle.BackColor=teal; toggle.ForeColor=Color.White;
            toggle.FlatStyle=FlatStyle.Flat; toggle.FlatAppearance.BorderSize=0;
            toggle.Cursor=Cursors.Hand;
            Put(new Label {ForeColor=Color.FromArgb(69,93,115)},24,295,392,26,"http://192.168.112.30/     ·     账号密码在本机加密保存");
            AcceptButton=toggle;
            ResumeLayout();
            icon.Icon=Icon; icon.Text="i-HDU 自动重连";
            var menu=new ContextMenuStrip();
            menu.Items.Add("打开窗口",null,(s,e)=>Restore());
            menu.Items.Add("查看记录",null,(s,e)=>{
                if(File.Exists(logFile)) Process.Start("notepad.exe","\""+logFile+"\"");
                else Restore();
            });
            menu.Items.Add("清除账号与自启",null,(s,e)=>Erase());
            menu.Items.Add("退出",null,(s,e)=>{quitting=true;Close();});
            icon.ContextMenuStrip=menu;
            icon.DoubleClick+=(s,e)=>Restore();
            icon.Visible=true;
            pulse.Interval=600;
            pulse.Tick+=(s,e)=>{ if(signal.WaitOne(0)) Restore(); };
            pulse.Start();
            toggle.Click+=(s,e)=>{
                if(stop!=null) {toggle.Enabled=false;stop.Cancel();}
                else Start(true);
            };
            FormClosing+=(s,e)=>{
                if(!quitting && stop!=null && e.CloseReason==CloseReason.UserClosing) {
                    e.Cancel=true; Hide(); return;
                }
                quitting=true; if(stop!=null) stop.Cancel();
                icon.Visible=false; icon.Dispose(); pulse.Dispose(); SetAwake(false);
            };
            Shown+=(s,e)=>LoadSettings(tray);
        }
        void Restore() {Show(); WindowState=FormWindowState.Normal; Activate();}
        void Status(string title,string details) {
            if(quitting) return;
            string line="i-HDU  ·  "+title;
            if(state.Text==line && details==info.Text) return;
            icon.Text=state.Text=line;
            info.Text=details;
            try {
                if(File.Exists(logFile) && new FileInfo(logFile).Length>256*1024) File.WriteAllText(logFile,"");
                File.AppendAllText(logFile,DateTime.Now.ToString("MM-dd HH:mm:ss")+"  "+details+Environment.NewLine,Encoding.UTF8);
            } catch(Exception) {}
        }
        void LoadSettings(bool tray) {
            try {
                runAtLogin.Checked=Settings.AutoStart;
                string saved=Settings.Load();
                if(saved==null) return;
                var cfg=json.Deserialize<Config>(saved);
                if(cfg==null || !Network.IsPortal(cfg.Address)) return;
                user.Text=cfg.Account; pass.Text=cfg.Password; keepAwake.Checked=cfg.Awake;
                if(tray && runAtLogin.Checked) Hide();
                Start(false);
            } catch(Exception) {Restore(); Status("请重新输入","未能读取已保存的账号，请重新填写。");}
        }
        async void Erase() {
            Restore();
            if(MessageBox.Show(this,"删除本机保存的账号密码并取消自启？","清除账号",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes) return;
            if(stop!=null) {
                toggle.Enabled=false;
                stop.Cancel();
                while(stop!=null && !quitting) await Task.Delay(50);
            }
            if(quitting) return;
            try {
                Settings.Clear(); user.Clear(); pass.Clear();
                keepAwake.Checked=runAtLogin.Checked=false;
                Status("已清除","已清除保存的账号密码并取消自启。");
            } catch(Exception) {Status("清除未完成","请检查当前用户的本地目录和启动项权限。");}
        }
        void Busy(bool active) {
            user.Enabled=pass.Enabled=runAtLogin.Enabled=keepAwake.Enabled=!active;
            toggle.Enabled=true;
            toggle.Text=active?"暂停守护":Idle;
            if(active) stop=new CancellationTokenSource();
            else { stop.Dispose(); stop=null; SetAwake(false); }
        }
        static string Failure(Exception ex) {
            if(ex is WebView2RuntimeNotFoundException || ex is DllNotFoundException) return "请安装微软 Edge WebView2 运行时后重试。";
            if(ex is TimeoutException) return "认证网页响应超时，将自动重试。";
            return "暂时无法连接（"+ex.GetType().Name+"），将自动重试。";
        }
        async void Start(bool save) {
            if(stop!=null) return;
            if(user.Text.Trim()=="" || pass.Text=="") {
                Restore(); Status("待填写","请填写校园网账号和密码。");return;
            }
            var cfg=new Config{Address=Network.LoginUrl,Account=user.Text.Trim(),Password=pass.Text,Awake=keepAwake.Checked};
            Busy(true);
            Status("正在检测","正在检查网络。关闭窗口后会在托盘继续运行。");
            try {
                if(save) Settings.Save(json.Serialize(cfg));
                if(runAtLogin.Checked || (save && Settings.AutoStart)) Settings.AutoStart=runAtLogin.Checked;
            } catch(Exception) {
                Restore(); Busy(false); Status("保存失败","无法保存设置，请检查当前用户的目录和启动项权限。");return;
            }
            try {await MonitorLoop(cfg,stop.Token);}
            catch(OperationCanceledException) {}
            catch(Exception ex) {if(!quitting) {Restore();Status("已停止",ex.GetType().Name+"，请重新启动。");}}
            finally {if(!quitting) {
                bool paused=stop.IsCancellationRequested;
                Busy(false);
                if(paused) Status("已暂停","可修改账号和设置，再点“开始守护”。");
            }}
        }
        async Task MonitorLoop(Config cfg,CancellationToken ct) {
            var watch=new Watch();
            bool verified=false;
            string reason="";
            while(true) {
                ct.ThrowIfCancellationRequested();
                int wait=20;
                try {
                    SetAwake(cfg.Awake);
                    bool online=await Network.Online(ct);
                    ct.ThrowIfCancellationRequested();
                    bool ready=watch.Ready(online,DateTime.UtcNow);
                    if(online) {
                        Status("网络正常",verified ? "自动登录已验证。关闭窗口后继续守护。" :
                            "每 20 秒检查一次，掉线后自动重连。关闭窗口后继续守护。");
                    } else {
                        string wifi=Wifi.Check(true);
                        if(wifi!=null) {Status("等待无线网络",wifi); wait=8;}
                        else if(watch.Locked) Status("需要处理",reason);
                        else if(ready) {
                            Status("正在登录","正在通过 192.168.112.30 登录校园网。");
                            bool sent,blocked;
                            using(var p=new Portal(ct)) {
                                try {await p.Login(cfg);reason=p.Problem;}
                                catch(OperationCanceledException) {throw;}
                                catch(Exception ex) {reason=Failure(ex);}
                                sent=p.Submitted; blocked=p.Blocked;
                            }
                            ct.ThrowIfCancellationRequested();
                            watch.Attempt(DateTime.UtcNow,sent,blocked);
                            if(await Network.Online(ct)) {
                                verified=sent || verified;
                                watch.Ready(true,DateTime.UtcNow);
                                Status("网络正常",sent?"自动登录成功，已恢复外网。":"外网已恢复，继续守护。");
                            } else if(blocked) Status("需要处理",reason);
                            else Status("等待重试",sent?"已点击登录，仍未联网。稍后自动重试。":reason);
                        }
                    }
                } catch(OperationCanceledException) {ct.ThrowIfCancellationRequested();}
                catch(Exception ex) { Status("稍后重试",Failure(ex)); }
                await Task.Delay(wait*1000,ct);
            }
        }
    }
}
