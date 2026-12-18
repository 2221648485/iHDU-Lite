# Optional rebuild for Windows PowerShell 5.1 and .NET Framework 4.7.2+.
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
    $version = '1.0.2903.40'
    $package = "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$version/microsoft.web.webview2.$version.nupkg"
    $checksum = 'ef128016dd1e51c59178c827ed5b8aa3322c57afa8675d930f8109505542ad74'
    if (!(Test-Path -LiteralPath 'webview2.zip')) {
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        Invoke-WebRequest -UseBasicParsing -Uri $package -OutFile 'webview2.zip'
    }
    if ((Get-FileHash 'webview2.zip' -Algorithm SHA256).Hash -ne $checksum) { throw 'WebView2 package checksum mismatch' }
    Expand-Archive -Path 'webview2.zip' -DestinationPath 'sdk' -Force
    $arguments = @('/nologo','/target:winexe','/platform:anycpu','/codepage:65001','/optimize+','/out:iHDU-Lite.exe','/win32icon:Campus.ico',
        '/r:System.dll','/r:System.Core.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Net.Http.dll',
        '/r:System.Web.Extensions.dll','/r:System.Security.dll','/r:System.Xml.dll','/r:System.Runtime.Serialization.dll','/r:System.Data.dll',
        '/resource:portal.js,portal.js','/resource:Campus.ico,Campus.ico',
        '/resource:WebView2-LICENSE.txt,WebView2-LICENSE.txt','/resource:WebView2-NOTICE.txt,WebView2-NOTICE.txt',
        '/resource:sdk\build\native\x64\WebView2Loader.dll,loader64','/resource:sdk\build\native\x86\WebView2Loader.dll,loader32')
    foreach ($dll in @('Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll')) {
        $arguments += "/r:sdk\lib\net462\$dll"
        $arguments += "/resource:sdk\lib\net462\$dll,$dll"
    }
    $arguments += @('Start.cs','Dashboard.cs','Portal.cs','Wifi.cs','Network.cs')
    & $csc @arguments
    if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
} finally { Pop-Location }
