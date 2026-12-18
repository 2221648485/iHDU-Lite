using System;
using System.Text;
using System.Runtime.InteropServices;

namespace CampusLink {
    // WlanConnect uses only a profile already saved by Windows.
    internal static class Wifi {
        const string Target="i-HDU";
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct Interface {
            public Guid Id;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)] public string Label;
            public int State;
        }
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct Request {
            public int mode;
            [MarshalAs(UnmanagedType.LPWStr)] public string profile;
            public IntPtr ssid, bssids;
            public int bss, flags;
        }
        [DllImport("wlanapi.dll")] static extern uint WlanOpenHandle(int version, IntPtr unused, out int negotiated, out IntPtr handle);
        [DllImport("wlanapi.dll")] static extern uint WlanCloseHandle(IntPtr h, IntPtr reserved);
        [DllImport("wlanapi.dll")] static extern uint WlanEnumInterfaces(IntPtr h, IntPtr unused, out IntPtr list);
        [DllImport("wlanapi.dll")] static extern uint WlanQueryInterface(IntPtr h, ref Guid id, int code, IntPtr reserved, out int size, out IntPtr data, IntPtr type);
        [DllImport("wlanapi.dll")] static extern uint WlanConnect(IntPtr h, ref Guid id, ref Request parameters, IntPtr unused);
        [DllImport("wlanapi.dll")] static extern void WlanFreeMemory(IntPtr list);
        static string Connected(IntPtr h, Guid id) {
            // WLAN_CONNECTION_ATTRIBUTES contains the association SSID after the 256-WCHAR profile name.
            IntPtr p; int n;
            if (WlanQueryInterface(h,ref id,7,IntPtr.Zero,out n,out p,IntPtr.Zero)!=0) return null;
            try {
                if (n<556) return null;
                int size=Marshal.ReadInt32(p,520);
                if(size<1 || size>32) return null;
                var bytes=new byte[size];
                Marshal.Copy(IntPtr.Add(p,524),bytes,0,size);
                return Encoding.UTF8.GetString(bytes);
            } finally { WlanFreeMemory(p); }
        }
        // Only a verified, exact SSID match permits a portal login.
        internal static string Check(bool connect) {
            IntPtr h,list; int v;
            if(WlanOpenHandle(2,IntPtr.Zero,out v,out h)!=0) return "请开启 Windows 无线局域网服务和 Wi-Fi";
            try {
                if(WlanEnumInterfaces(h,IntPtr.Zero,out list)!=0) return "无法读取无线网卡";
                try {
                    Guid? idle=null;
                    string state=null;
                    int n=Marshal.ReadInt32(list);
                    for(int j=0;j<n;j++) {
                        Interface w=Marshal.PtrToStructure<Interface>(IntPtr.Add(list,8+j*Marshal.SizeOf<Interface>()));
                        if(w.State==1) {
                            string ssid=Connected(h,w.Id);
                            if(ssid==Target) return null;
                            state=ssid==null ? "无法读取 Wi-Fi 名称，请在 Windows 隐私设置中开启位置服务及桌面应用的位置访问" :
                                "当前连接的是其他 Wi-Fi，已暂停登录。请先连接 i-HDU";
                        } else if(w.State==4) idle=w.Id;
                        else state="正在等待无线网卡就绪";
                    }
                    if (state!=null) return state;
                    if (!idle.HasValue) return "未发现可用的无线网卡，请检查 Wi-Fi 开关";
                    if(!connect) return "请先连接 i-HDU，并勾选“自动连接”";
                    Guid id=idle.Value;
                    var req=new Request {mode=0, profile=Target, bss=1};
                    return WlanConnect(h,ref id,ref req,IntPtr.Zero)==0 ?
                        "已请求 Windows 重连 i-HDU，等待连接" :
                        "重连失败，请确保 Wi-Fi 已开启且已保存 i-HDU 网络";
                } finally { WlanFreeMemory(list); }
            } finally { WlanCloseHandle(h,IntPtr.Zero); }
        }
    }
}
