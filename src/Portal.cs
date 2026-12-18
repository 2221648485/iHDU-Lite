using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace CampusLink {
    public class Config {
        public string Address {get;set;}
        public string Account {get;set;}
        public string Password {get;set;}
        public bool Awake {get;set;}
    }
    internal class Portal : IDisposable {
        readonly Form window;
        readonly WebView2 view;
        readonly string script=Program.TextOf("portal.js");
        readonly JavaScriptSerializer json=new JavaScriptSerializer();
        readonly CancellationToken ct;
        CoreWebView2 core;
        string origin;
        string dialog="";
        bool fresh;
        bool certError,wrongHost;
        internal string Problem="未能从 192.168.112.30 加载登录表单，将自动重试。";
        internal bool Submitted;
        internal bool Blocked;
        public Portal(CancellationToken token) {
            ct=token;
            window=new Form {
                ClientSize=new Size(880,580), ShowInTaskbar=false, ControlBox=false};
            view=new WebView2{Dock=DockStyle.Fill};
            window.Controls.Add(view);
            IntPtr unused=window.Handle;
            unused=view.Handle;
        }
        public void Dispose() {window.Dispose();}
        async Task<T> Bounded<T>(Task<T> task, int seconds) {
            if(await Task.WhenAny(task, Task.Delay(seconds*1000,ct))!=task) {
                ct.ThrowIfCancellationRequested();
                throw new TimeoutException();
            }
            return await task;
        }
        async Task<bool> Initialize() {
            var env=await CoreWebView2Environment.CreateAsync(null,Program.Data("WebView"),null);
            ct.ThrowIfCancellationRequested();
            var options=env.CreateCoreWebView2ControllerOptions();
            options.IsInPrivateModeEnabled=true;
            await view.EnsureCoreWebView2Async(env,options);
            core=view.CoreWebView2;
            var s=core.Settings;
            s.IsPasswordAutosaveEnabled=false;
            s.IsGeneralAutofillEnabled=false;
            s.AreDefaultScriptDialogsEnabled=false;
            s.AreDevToolsEnabled=false;
            s.AreDefaultContextMenusEnabled=false;
            core.ScriptDialogOpening+=(sender,e)=>{
                string t=e.Message ?? "";
                if((t.Contains("密码")||t.Contains("用户")||t.Contains("账号")) &&
                    (t.Contains("错误")||t.Contains("不正确")||t.Contains("被锁")||t.Contains("不存在"))) dialog="rejected";
                if(t.Contains("验证码")) dialog="challenge";
            };
            core.PermissionRequested+=(sender,e)=> e.State=CoreWebView2PermissionState.Deny;
            core.DownloadStarting+=(sender,e)=> e.Cancel=true;
            core.NewWindowRequested+=(sender,e)=> e.Handled=true;
            core.LaunchingExternalUriScheme+=(sender,e)=>e.Cancel=true;
            core.BasicAuthenticationRequested+=(sender,e)=>e.Cancel=true;
            core.ServerCertificateErrorDetected+=(sender,e)=>{certError=true; e.Action=CoreWebView2ServerCertificateErrorAction.Cancel;};
            core.NavigationStarting+=(sender,e)=>{
                fresh=false;
                wrongHost=!Network.IsPortal(e.Uri);
                if(wrongHost) e.Cancel=true;
            };
            core.ContentLoading+=(sender,e)=>fresh=!e.IsErrorPage;
            return true;
        }
        async Task<string> Eval(string mode, Config config=null) {
            ct.ThrowIfCancellationRequested();
            if(!Network.IsPortal(core.Source) || Network.Origin(new Uri(core.Source))!=origin) return "site";
            string[] data = {mode,origin,config==null ? "" : config.Account,
                             config==null ? "" : config.Password};
            var code="("+script+").apply(null,"+json.Serialize(data)+")";
            var response=await Bounded(core.ExecuteScriptAsync(code),5);
            return json.Deserialize<string>(response) ?? "waiting";
        }
        static string Explain(string code) {
            switch(code) {
                case "rejected": return "认证页提示账号或密码有误。已暂停提交，请核对后重新启动守护";
                case "challenge": return "认证要求验证码或人工验证，已暂停提交";
                case "site": return "登录页或表单指向了其他地址，未继续提交";
                case "button": return "找到了密码框，但未识别登录按钮";
                case "disabled": return "登录按钮不可用，请检查是否需手动同意协议或验证";
                case "changed": return "表单内容发生变化，已取消提交";
                default: return "网页尚未准备好，未确认登录结果";
            }
        }
        public async Task Login(Config config) {
            await Bounded(Initialize(),20);
            core.Navigate(Network.LoginUrl);
            string result="waiting";
            for(int i=0;i<24;i++) {
                await Task.Delay(500,ct);
                if(certError) {Problem="认证页证书错误";return;}
                if(wrongHost) {Problem=Explain("site");return;}
                if(!fresh || !Network.IsPortal(core.Source)) continue;
                origin=Network.Origin(new Uri(core.Source));
                result=await Eval("inspect");
                if(result=="challenge") {Blocked=true; Problem=Explain(result);return;}
                if(result=="form") break;
                if(result=="button") Problem=Explain(result);
            }
            if(result!="form") return;
            string wifi=Wifi.Check(false);
            if(wifi!=null) {Problem=wifi;return;}
            result=await Eval("fill",config);
            if(result!="filled") {Problem=Explain(result);return;}
            await Task.Delay(650,ct);
            // Count an ambiguous submission as an attempt even if navigation interrupted the JS reply.
            Submitted=true;
            result=await Eval("submit",config);
            if(result!="submitted" && result!="waiting") {
                Submitted=false; Problem=Explain(result); return;
            }
            Problem="已点击登录，等待外网验证";
            for(int i=0;i<8;i++) {
                await Task.Delay(700,ct);
                result=dialog.Length!=0 ? dialog : await Eval("status");
                if(result=="rejected" || result=="challenge") {
                    Blocked=true; Problem=Explain(result); return;
                }
            }
        }
    }
}
