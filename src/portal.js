// Runs in the top document. Only accept forms served by the same portal IP.
function portal(mode, allowedOrigin, account, password) {
    "use strict";
    if (mode !== "inspect" && location.origin !== allowedOrigin) return "site";
    const normalize = s => (s || "").replace(/[\s\u200b]/g, "").toLowerCase();
    const active = el => {
        if (!el || !el.getClientRects().length) return false;
        const css = el.ownerDocument.defaultView.getComputedStyle(el);
        return css.visibility !== "hidden" && css.display !== "none" && css.opacity !== "0";
    };
    const text = el => normalize([el.id, el.name, el.placeholder, el.getAttribute("autocomplete"),
                                  el.getAttribute("aria-label")].join(" "));
    const pages = [document];
    for (const frame of document.querySelectorAll("iframe")) {
        try {
            if (active(frame) && frame.contentDocument && frame.contentWindow.location.origin === location.origin)
                pages.push(frame.contentDocument);
        } catch (_) {}
    }
    for (const doc of pages) {
        if (!doc.body) continue;
        const words = normalize(doc.body.innerText);
        if (mode === "status") {
            if (/请输入验证码|验证码错误|请完成滑块验证|请拖动滑块|需要短信验证/.test(words)) return "challenge";
            if (/密码.{0,5}(错误|不正确|有误|已过期)|账号.{0,6}(不存在|被锁|冻结|错误)|认证失败次数|用户.{0,3}不存在|invalidpassword|incorrectpassword|invalidcredentials/.test(words))
                return "rejected";
            continue;
        }
        const inputs = Array.from(doc.querySelectorAll("input")).filter(active);
        const secrets = inputs.filter(el => el.type === "password" && !el.disabled);
        if (!secrets.length) continue;
        const secret = secrets[0];
        const scope = secret.form || doc;
        const fields = inputs.filter(el => (!secret.form || el.form === secret.form) &&
            ["text", "email", "number", "tel", "search"].includes(el.type) && !el.disabled);
        const captcha = el => /captcha|vcode|randcode|verifycode|checkcode|短信|验证码|动态码|one-time-code|^otp$/.test(text(el));
        if (fields.some(captcha) || /请完成滑块验证|请拖动滑块|滑动完成验证/.test(words)) return "challenge";
        if (secrets.length !== 1) continue;
        const user = fields.find(el => /user|account|schoolid|学号|用户名|工号|账号|帐号|phone|uid|loginname/.test(text(el))) ||
                     (fields.length === 1 ? fields[0] : null);
        if (!user) continue;
        const candidates = Array.from(doc.querySelectorAll(
            'button,input[type=submit],input[type=button],input[type=image],a,[role=button],[onclick],.login-btn,.btn-login,#login,#login-account,div,span'
        )).filter(active);
        const caption = e => normalize(e.tagName === "INPUT" ? e.value || e.alt : e.innerText || e.getAttribute("aria-label") || e.title);
        const login = e => /^(?:立即|确认|一键|点击|用户|账号|帐号|校园网|上网|网络)?(?:登录|登陆|登入|上网|认证|连接|连接网络|登录上网|认证上网|login|signin|connect|logon)$/.test(caption(e));
        const interactive = e => e.matches('button,input,a,[role=button],[onclick],.login-btn,.btn-login,#login,#login-account') ||
                                  e.ownerDocument.defaultView.getComputedStyle(e).cursor === "pointer";
        const options = candidates.filter(e => interactive(e) && login(e));
        const button = options.find(e => e.matches('button,input,[role=button],[onclick]') && scope.contains(e)) ||
                       options.find(e => e.matches('a') && scope.contains(e)) || options.find(e => scope.contains(e)) || options[0] ||
                       candidates.find(e => e.matches('#login,#login-account,#loginButton,#loginBtn,#login_btn,.login-btn,.btn-login,input[type=submit]') &&
                           !caption(e) && !/out|注销|退出/.test(text(e)));
        if (!button) return "button";
        if (mode === "inspect") return "form";
        const onPortal = action => {
            const target = new URL(action || location.href, doc.baseURI);
            return target.hostname === location.hostname && !target.username && !target.password &&
                (target.protocol === location.protocol || target.protocol === "https:");
        };
        for (const f of [secret.form,user.form,button.form]) {
            if (f && !onPortal(f.action)) return "site";
        }
        if (button.hasAttribute("formaction") && !onPortal(button.formAction)) return "site";
        if (mode === "fill") {
            function set(el,value) {
                const w = el.ownerDocument.defaultView;
                el.focus();
                Object.getOwnPropertyDescriptor(w.HTMLInputElement.prototype,"value").set.call(el,value);
                for (const name of ["input","change"]) el.dispatchEvent(new w.Event(name,{bubbles:true}));
                el.blur();
            }
            set(user,account);
            set(secret,password);
            return "filled";
        }
        if (mode === "submit") {
            if (user.value !== account || secret.value !== password) return "changed";
            if (button.disabled || button.getAttribute("aria-disabled") === "true") return "disabled";
            if (doc.querySelector('input[type=checkbox][required]:not(:checked)')) return "disabled";
            button.click();
            return "submitted";
        }
    }
    return "waiting";
}
