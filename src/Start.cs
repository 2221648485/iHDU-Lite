using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Reflection;
using System.Collections.Generic;
using System.Runtime.Versioning;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: TargetFramework(".NETFramework,Version=v4.7.2")]
[assembly: AssemblyTitle("i-HDU 校园网守护")]
[assembly: AssemblyVersion("2.0.0.0")]
namespace CampusLink {
    internal static class Program {
        internal static readonly string BaseDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CampusLink");
        internal static string Data(string name) { return Path.Combine(BaseDir, name); }
        internal static byte[] Resource(string name) {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using (var buffer = new MemoryStream()) { stream.CopyTo(buffer); return buffer.ToArray(); }
        }
        internal static string TextOf(string name) { return Encoding.UTF8.GetString(Resource(name)); }
        static readonly Dictionary<string, Assembly> libraries = new Dictionary<string, Assembly>();
        static Assembly Resolve(object sender, ResolveEventArgs e) {
            string id = new AssemblyName(e.Name).Name;
            if (id != "Microsoft.Web.WebView2.Core" && id != "Microsoft.Web.WebView2.WinForms") return null;
            lock (libraries) {
                Assembly lib;
                if (!libraries.TryGetValue(id,out lib)) libraries[id]=lib=Assembly.Load(Resource(id + ".dll"));
                return lib;
            }
        }
        [STAThread]
        static void Main(string[] args) {
            AppDomain.CurrentDomain.AssemblyResolve += Resolve;
            bool first;
            using (var wake = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\CampusLink.Wake.v1", out first)) {
                if (!first) { wake.Set(); return; }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                try {
                    Directory.CreateDirectory(BaseDir);
                    var loaderDir = Data(Environment.Is64BitProcess ? "loader64" : "loader32");
                    Directory.CreateDirectory(loaderDir);
                    var file = Path.Combine(loaderDir,"WebView2Loader.dll");
                    var bytes = Resource(Environment.Is64BitProcess ? "loader64" : "loader32");
                    if (!File.Exists(file) || !File.ReadAllBytes(file).SequenceEqual(bytes)) File.WriteAllBytes(file, bytes);
                    Run(wake, args.Contains("--tray"), loaderDir);
                } catch (Exception ex) {
                    MessageBox.Show("程序未能启动。请检查当前用户的本地应用数据目录和 .NET Framework 4.7.2 或更高版本。\n" + ex.GetType().Name, "校园网守护");
                }
            }
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Run(EventWaitHandle wake, bool tray, string loaderDir) {
            Microsoft.Web.WebView2.Core.CoreWebView2Environment.SetLoaderDllFolderPath(loaderDir);
            Application.Run(new Dashboard(wake, tray));
        }
    }
    internal static class Settings {
        static readonly string file = Program.Data("settings.bin");
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunName = "CampusLink";
        internal static bool AutoStart {
            get {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
                    return key != null && key.GetValue(RunName) != null;
            }
            set {
                using (var key = Registry.CurrentUser.CreateSubKey(RunKey)) {
                    if (value) key.SetValue(RunName, "\"" + Application.ExecutablePath + "\" --tray");
                    else key.DeleteValue(RunName, false);
                }
            }
        }
        internal static void Save(string data) {
            byte[] enc = ProtectedData.Protect(Encoding.UTF8.GetBytes(data), null, DataProtectionScope.CurrentUser);
            string tmp = file + ".tmp";
            File.WriteAllBytes(tmp,enc);
            if (File.Exists(file)) File.Replace(tmp,file,null);
            else File.Move(tmp,file);
        }
        internal static string Load() {
            if (!File.Exists(file)) return null;
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(file), null, DataProtectionScope.CurrentUser));
        }
        internal static void Clear() {
            AutoStart = false;
            File.Delete(file);
            File.Delete(file + ".tmp");
        }
    }
}
