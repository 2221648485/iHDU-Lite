using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CampusLink {
    public static class Network {
        static readonly HttpClient Client = new HttpClient(new HttpClientHandler {
            AllowAutoRedirect=false, UseCookies=false, UseProxy=false
        }) { Timeout=TimeSpan.FromSeconds(6) };
        public const string LoginUrl="http://192.168.112.30/";
        static readonly Uri LoginSite=new Uri(LoginUrl);
        public static bool IsPortal(string address) {
            Uri uri;
            return Uri.TryCreate(address,UriKind.Absolute,out uri) && uri.Host==LoginSite.Host &&
                   (uri.Scheme=="http" || uri.Scheme=="https") && uri.UserInfo=="";
        }
        public static string Origin(Uri uri) {
            return uri.Scheme + "://" + uri.IdnHost + (uri.IsDefaultPort ? "" : ":" + uri.Port);
        }
        static async Task<bool> Probe(string address, CancellationToken ct) {
            try {
                using(var req=new HttpRequestMessage(HttpMethod.Get,address)) {
                    req.Headers.CacheControl=new System.Net.Http.Headers.CacheControlHeaderValue{NoCache=true};
                    using(var reply=await Client.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,ct).ConfigureAwait(false)) {
                        if (reply.StatusCode!=HttpStatusCode.OK && reply.StatusCode!=HttpStatusCode.PartialContent) return false;
                        var mime=reply.Content.Headers.ContentType;
                        return mime!=null && mime.MediaType.StartsWith("image/",StringComparison.OrdinalIgnoreCase);
                    }
                }
            } catch(Exception) { return false; }
        }
        public static async Task<bool> Online(CancellationToken ct) {
            // The second host is used only if the primary one fails. Never accept a redirected portal as online.
            if(await Probe("https://www.baidu.com/favicon.ico",ct).ConfigureAwait(false)) return true;
            ct.ThrowIfCancellationRequested();
            return await Probe("https://www.microsoft.com/favicon.ico",ct).ConfigureAwait(false);
        }
    }

    // Failed network probes remain independent of the delay between login attempts.
    public class Watch {
        public DateTime Next {get; private set;}
        public bool Locked {get; private set;}
        int unsuccessful;
        public bool Ready(bool online,DateTime now) {
            if(online) {
                unsuccessful=0;
                Locked=false;
                Next=DateTime.MinValue;
                return false;
            }
            return !Locked && now>=Next;
        }
        public void Attempt(DateTime now,bool sent,bool blocked) {
            if(sent) unsuccessful++;
            Locked=blocked;
            Next=now.AddSeconds(!sent ? 20 : unsuccessful<3 ? 60 : 300);
        }
    }
}
