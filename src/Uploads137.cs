// Hallow Browser 1.37 - a tab (or sidebar panel) that is uploading never goes to sleep, and sites you pick never sleep by themselves.
//  - Only downloads kept a tab awake before: a long upload (a NAS's web page, a cloud drive) in a background tab stopped after the sleep
//    time, or at once when a game started, and the site was left with half a file.
//  - The page engine says when a request is sent and how big it is (its Content-Length), and when it ended. Nothing runs in the page and
//    nothing is read or kept but that number. Pages, frames and their workers are covered (big uploads often run in a worker); uploads over a WebSocket are not,
//    and the first piece a brand-new worker or frame sends in its first milliseconds can be missed (the next ones aren't).
//  - Uploading = at least 1 MB on its way, or 1 MB or more sent in the last 2 minutes: sites send big files in pieces with gaps.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;

namespace HallowBrowser
{
    // what one page is sending (plain numbers, so it can be tested without a page)
    public class UploadTracker
    {
        public const long Big = 1024 * 1024, Smallest = 16 * 1024;
        public static double GraceSeconds = 120;
        struct Sent { public DateTime At; public long Bytes; }
        readonly Dictionary<string, long> going = new Dictionary<string, long>();
        readonly List<Sent> sent = new List<Sent>();
        readonly Dictionary<string, string> owner = new Dictionary<string, string>();   // request -> the worker or frame that sends it

        public override string ToString() { return string.Join(" ", going.Select(x => x.Key + "=" + x.Value)); }
        public bool Waiting { get { return going.Count + owner.Count > 0; } }
        public int Going { get { return going.Count; } }
        // the engine names a worker's request under the worker, its size under the page and its end under the worker again; the ids are the
        // browser's own (process and number), so they alone say which request it is
        public void Owner(string session, string request) { if (!string.IsNullOrEmpty(session) && request != null) owner[request] = session; }
        public void Start(string request, long bytes) { if (bytes >= Smallest && request != null) going[request] = bytes; }
        public void End(string request, DateTime now)
        {
            if (request == null) return; owner.Remove(request);
            long n; if (!going.TryGetValue(request, out n)) return;
            going.Remove(request); Trim(now);
            sent.Add(new Sent { At = now, Bytes = n });   // a failed piece counts too: the site usually tries it again
        }
        // a worker or frame went away with its requests
        public void Drop(string session) { foreach (var k in owner.Where(x => x.Value == session).Select(x => x.Key).ToList()) { owner.Remove(k); going.Remove(k); } }
        // another page: what the old one was sending is over
        public void Reset() { going.Clear(); sent.Clear(); owner.Clear(); }
        void Trim(DateTime now) { sent.RemoveAll(x => (now - x.At).TotalSeconds > GraceSeconds); }
        public bool Busy(DateTime now) { Trim(now); return going.Values.Sum() + sent.Sum(x => x.Bytes) >= Big; }

        static readonly Regex Len = new Regex("\"content-length\"\\s*:\\s*\"(\\d{1,18})\"", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        // the size of a request's body from the engine's "request headers" message, or 0
        public static long Length(string json)
        {
            if (json == null) return 0; var m = Len.Match(json); long n;
            return m.Success && long.TryParse(m.Groups[1].Value, out n) ? n : 0;
        }
        static readonly Regex Id = new Regex("\"requestId\"\\s*:\\s*\"([^\"]{1,200})\"", RegexOptions.CultureInvariant);
        public static string RequestId(string json) { if (json == null) return null; var m = Id.Match(json); return m.Success ? m.Groups[1].Value : null; }
    }

    // listens to one WebView
    public class UploadWatch
    {
        // small buffers: the engine must not keep copies of page data for us
        public const string EnableParams = "{\"maxTotalBufferSize\":1,\"maxResourceBufferSize\":1,\"maxPostDataSize\":0}";
        const string Attach = "{\"autoAttach\":true,\"waitForDebuggerOnStart\":false,\"flatten\":true,\"filter\":[{\"type\":\"iframe\"},{\"type\":\"worker\"}]}";
        static readonly ConditionalWeakTable<CoreWebView2, UploadWatch> all = new ConditionalWeakTable<CoreWebView2, UploadWatch>();   // goes away with its page
        static readonly JavaScriptSerializer js = new JavaScriptSerializer();
        public readonly UploadTracker Now = new UploadTracker();

        public static void Start(CoreWebView2 c)
        {
            UploadWatch w; if (c == null || all.TryGetValue(c, out w)) return;
            w = new UploadWatch(); all.Add(c, w);
            try
            {
                On(c, "Network.requestWillBeSent", (j, s) => { if (!string.IsNullOrEmpty(s) && j.Contains("\"hasPostData\":true")) w.Now.Owner(s, UploadTracker.RequestId(j)); });
                On(c, "Network.requestWillBeSentExtraInfo", (j, s) => { var n = UploadTracker.Length(j); if (n > 0) w.Now.Start( UploadTracker.RequestId(j), n); });
                // done = the server answered (a page that never reads the answer gets no "finished")
                On(c, "Network.responseReceived", (j, s) => { if (w.Now.Waiting) w.Now.End(UploadTracker.RequestId(j), DateTime.Now); });
                On(c, "Network.loadingFinished", (j, s) => { if (w.Now.Waiting) w.Now.End(UploadTracker.RequestId(j), DateTime.Now); });
                On(c, "Network.loadingFailed", (j, s) => { if (w.Now.Waiting) w.Now.End(UploadTracker.RequestId(j), DateTime.Now); });
                On(c, "Target.attachedToTarget", (j, s) => { var _ = Join(c, j); });
                On(c, "Target.detachedFromTarget", (j, s) => { try { w.Now.Drop(js.Deserialize<Dictionary<string, object>>(j)["sessionId"] as string); } catch { } });
                c.ContentLoading += (a, b) => w.Now.Reset();
            }
            catch { }
            var __ = Enable(c);
        }
        static void On(CoreWebView2 c, string name, Action<string, string> f)
        {
            c.GetDevToolsProtocolEventReceiver(name).DevToolsProtocolEventReceived += (a, b) => { try { f(b.ParameterObjectAsJson, b.SessionId); } catch { } };
        }
        public static async Task Enable(CoreWebView2 c)
        {
            try { await c.CallDevToolsProtocolMethodAsync("Network.enable", EnableParams); } catch { }
            try { await c.CallDevToolsProtocolMethodAsync("Target.setAutoAttach", Attach); } catch { }
        }
        // a frame of another site or a worker: its requests are its own
        static async Task Join(CoreWebView2 c, string json)
        {
            var d = js.Deserialize<Dictionary<string, object>>(json); var sid = d["sessionId"] as string; if (sid == null) return;
            try { await c.CallDevToolsProtocolMethodForSessionAsync(sid, "Network.enable", EnableParams); } catch { }
            try { await c.CallDevToolsProtocolMethodForSessionAsync(sid, "Target.setAutoAttach", Attach); } catch { }
        }
        // for the tests: what one page still has on its way (request=bytes)
        public static string Open(CoreWebView2 c) { UploadWatch w; return c != null && all.TryGetValue(c, out w) ? w.Now.ToString() : ""; }
        public static bool Busy(CoreWebView2 c) { UploadWatch w; return c != null && all.TryGetValue(c, out w) && w.Now.Busy(DateTime.Now); }
    }

    public partial class BrowserSettings
    {
        [DataMember] public List<string> AwakeSites = new List<string>();   // 1.37: sites whose tabs never go to sleep by themselves
        void Defaults137() { AwakeSites = new List<string>(); }
        void Fix137() { AwakeSites = (AwakeSites ?? new List<string>()).Select(AwakeRules.Clean).Where(x => x != null).Distinct().Take(200).ToList(); }
    }

    public static class AwakeRules
    {
        // "https://192.168.1.20:9443/desktop" or "nas.local" -> the site's name; null when it isn't one
        public static string Clean(string text)
        {
            var t = (text ?? "").Trim(); if (t.Length == 0 || t.Any(char.IsWhiteSpace)) return null;
            Uri u; if (!Uri.TryCreate(t.Contains("://") ? t : "http://" + t, UriKind.Absolute, out u) || (u.Scheme != "http" && u.Scheme != "https") || string.IsNullOrEmpty(u.Host)) return null;
            var h = u.Host.ToLowerInvariant(); return h.StartsWith("www.") ? h.Substring(4) : h;
        }
        public static bool Has(IEnumerable<string> sites, string url) { var h = Omni.IsWeb(url) ? Clean(url) : null; return h != null && sites != null && sites.Contains(h); }
    }

    public partial class BrowserWindow
    {
        public const string UploadingText = "This tab is uploading, so it stays awake until that's done.";
        public bool Uploading(Tab t) { return t != null && UploadWatch.Busy(t.Core); }
        public bool KeepAwake(Tab t) { return AwakeRules.Has(S.AwakeSites, t.Url) || Uploading(t); }
        // "Put to sleep" from a menu: says why when it can't
        public void SleepByHand(Tab t) { if (t != Active && Uploading(t)) Toast(UploadingText, 5); else Discard(t); }

        public string AwakeSite(string text, bool on)
        {
            var h = AwakeRules.Clean(text); if (h == null) return null;
            S.AwakeSites.Remove(h); if (on) S.AwakeSites.Add(h); S.Save(); return h;
        }
        public UIElement AwakeRow(Tab t, Action<Action> run)
        {
            if (!Omni.IsWeb(t.Url)) return null; var h = AwakeRules.Clean(t.Url); if (h == null) return null;
            bool on = S.AwakeSites.Contains(h);
            return Ui.MenuRow(on ? "leaf" : "moon", on ? "Let this site sleep again" : "Never put this site to sleep", null, () => run(() =>
            {
                AwakeSite(h, !on); Toast(on ? h + " can go to sleep in the background again." : h + " stays awake in the background, also while you play.", 4);
            }));
        }
        void AwakeSettings(List<UIElement> items)
        {
            items.Add(Ui.Muted("Sites that never go to sleep by themselves (also from a tab's menu)", 12, 6));
            var list = new StackPanel { Margin = new Thickness(0, 0, 0, 6) }; Action fill = null;
            fill = () =>
            {
                list.Children.Clear();
                if (S.AwakeSites.Count == 0) list.Children.Add(Ui.Muted("No sites yet.", 11.5, 4));
                foreach (var h in S.AwakeSites.OrderBy(x => x).ToList())
                {
                    var name = h;
                    var rm = Ui.Tool("xmark", "Let " + name + " sleep again", () => { AwakeSite(name, false); fill(); }, 11); rm.Width = 24; rm.Height = 22;
                    var row = Ui.Row(Ui.Icon("globe", 12, "Muted"), new TextBlock { Text = name, Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center }, rm);
                    row.Margin = new Thickness(0, 0, 0, 2); list.Children.Add(row);
                }
            };
            fill(); items.Add(list);
            var box = new TextBox { Style = Ui.S("Field"), Width = 220, Height = 28, ToolTip = "A site's address, or your NAS's (192.168.1.20)", Margin = new Thickness(0, 0, 8, 0) };
            Action add = () => { if (AwakeSite(box.Text, true) != null) { box.Text = ""; fill(); } else Toast("That isn't a site's address.", 3); };
            box.KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Enter) add(); };
            items.Add(Ui.Row(box, Ui.Btn("Keep awake", add, false, "plus"))); items.Add(new Border { Height = 10 });
        }
    }
}
