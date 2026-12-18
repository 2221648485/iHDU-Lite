# iHDU-Lite

**[下载 Windows 版 iHDU-Lite.exe](https://github.com/2221648485/iHDU-Lite/releases/latest/download/iHDU-Lite.exe)**　·　[版本说明与校验文件](https://github.com/2221648485/iHDU-Lite/releases/latest)

为使用 i-HDU 校园网的 Windows 10 / 11 电脑提供自动重连。电脑留在学校、需要从外地远程访问时，程序可以在 Wi-Fi 断开或网页认证过期后尝试恢复网络。

这是非官方工具，适用于连接 `i-HDU` 后通过 `http://192.168.112.30/` 输入账号和密码的场景。当前版本已通过模拟网页测试，真实校园网和 Windows 桌面兼容性仍需实机验证。

## 使用方法

下载单个 EXE 即可，无需解压源码。程序未签名，运行需要 .NET Framework 4.7.2 或更高版本，以及 [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)。

1. 在 Windows 中连接一次 `i-HDU`，勾选「自动连接」。
2. 将 `iHDU-Lite.exe` 放在固定目录，双击打开，输入自己的校园网账号和密码。
3. 按需勾选「登录 Windows 后自启」和「接电时防止自动睡眠」，点击「开始守护」。

运行时关闭窗口会收至系统托盘。双击托盘图标返回主窗口，右击可查看记录、清除账号与自启或退出。修改账号前先暂停守护。

**离校前建议在电脑旁测试。** 保持 Wi-Fi 开启，退出校园网认证，等待提示「自动登录成功」，再用手机移动网络试一次远程连接。锁屏后可以继续运行。电脑重启后需要先登录该 Windows 用户。

## 重连逻辑

- 正常联网时，每轮检查后等待 20 秒。先通过 HTTPS 请求百度的网站图标，失败时再请求微软的网站图标。任何一个返回有效的图片响应就视为在线。
- 两个检查都失败时，程序尝试恢复 Windows 已保存的 i-HDU 连接。确认无线网络名后，使用 WebView2 打开认证页并填写登录表单。
- 提交后再次检查外网。若仍未恢复，前两次提交后至少等待 60 秒，连续三次后至少等待 5 分钟。识别到密码错误或验证码提示时暂停提交，需要人工处理。

## 账号和隐私

账号和密码使用 Windows DPAPI 按当前用户加密，保存在本机 `%LOCALAPPDATA%\CampusLink`。能以相同 Windows 用户身份运行的程序仍可能解密这些数据。认证入口使用 HTTP，无法保证传输机密性，请在可信的校园网内使用并遵守学校网络规定。

请勿在 Issue 中上传密码、Cookie、完整登录跳转链接或未遮盖个人信息的截图。

## 从源码构建

需要 Windows PowerShell 5.1、.NET Framework 4.7.2 或更高版本。运行程序还需要 [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)。

在项目根目录打开 Windows PowerShell，执行以下命令。

```powershell
.\src\Build.ps1
```

脚本从 NuGet 下载指定版本的 WebView2 SDK，校验 SHA-256，随后编译生成 `src\iHDU-Lite.exe`。WebView2 组件的许可和声明见 [LICENSE](src/WebView2-LICENSE.txt) 和 [NOTICE](src/WebView2-NOTICE.txt)。
