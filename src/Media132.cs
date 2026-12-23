// Hallow Browser 1.32 - media controls for media inside frames (an embedded YouTube / Twitch / SoundCloud player on another site).
// 1.5's toolbar button saw only the top page's <video> / <audio>. Now:
//  - the same page script runs in every frame; a frame tells the browser what it plays ("hallow:media-state" through the frame's own
//    message channel, at most every 250 ms, on play / pause / ended / a new track handler) - the browser keeps the last state per frame
//    and never runs anything in a frame just to look (that would hand the frame a user gesture)
//  - the browser hooks the tab's frames and their frames (CoreWebView2.FrameCreated / CoreWebView2Frame.FrameCreated, up to 3 deep,
//    at most 40 per tab); a frame that goes away is forgotten
//  - the flyout shows the tab as one row (the page and its frames together: playing if any plays, the title of what plays); Play / Pause
//    pauses everything that plays (the page and its frames) or plays the first that has media (the page first); Next / Previous use the
//    page's own track handler, else the first frame that has one. Only these clicks run the player's own toggle in the frame.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Microsoft.Web.WebView2.Core;

namespace HallowBrowser
{
    public class MediaFrame { public CoreWebView2Frame Frame; public MediaState State; public int Depth; }

    public partial class Tab
    {
        public readonly List<MediaFrame> MediaFrames = new List<MediaFrame>();   // 1.32: the tab's frames that have media (or might)
    }

    public static partial class Media
    {
        public const int MaxFrames = 40, MaxDepth = 3, MaxTitle = 200;
        public const string StateMessage = "hallow:media-state\t";
        // (inside the page script) in a frame only: post the state soon after anything changes
        public const string FrameState = "if(inFrame){var st=0;send=function(){clearTimeout(st);st=setTimeout(function(){try{window.chrome.webview.postMessage('hallow:media-state\\t'+M.state());}catch(e){}},250);};" +
            "['play','pause','ended','emptied','loadedmetadata'].forEach(function(n){document.addEventListener(n,send,true);});}";

        // the page and its frames as one row: index 0 is the page itself (may be null), then the frames
        public static MediaState Merge(IList<MediaState> all)
        {
            var l = all.Where(x => x != null).ToList(); if (l.Count == 0) return null;
            var playing = l.Where(x => x.Playing).ToList();
            var title = playing.Select(x => x.Title).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)) ?? l.Select(x => x.Title).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x));
            return new MediaState { N = l.Sum(x => Math.Max(0, x.N)), Playing = playing.Count > 0, Video = playing.Any(x => x.Video), Next = l.Any(x => x.Next), Prev = l.Any(x => x.Prev), Title = title };
        }
        // which of them a button acts on (indexes into all): Play / Pause = every one that plays, or the first that has media; Next /
        // Previous = the first with its own track handler
        public static List<int> Plan(IList<MediaState> all, string what)
        {
            var res = new List<int>();
            if (what == "toggle")
            {
                for (int i = 0; i < all.Count; i++) if (all[i] != null && all[i].Playing) res.Add(i);
                if (res.Count == 0) for (int i = 0; i < all.Count; i++) if (all[i] != null && all[i].N > 0) { res.Add(i); break; }
            }
            else if (what == "next" || what == "prev")
                for (int i = 0; i < all.Count; i++) if (all[i] != null && (what == "next" ? all[i].Next : all[i].Prev)) { res.Add(i); break; }
            return res;
        }
        // a frame's message -> its state (null = not one; titles cut to 200 characters)
        public static MediaState FromMessage(string m)
        {
            if (m == null || !m.StartsWith(StateMessage, StringComparison.Ordinal) || m.Length > 4096) return null;
            var s = ParseRaw(m.Substring(StateMessage.Length)); if (s == null) return null;
            if (s.N < 0) s.N = 0; if (s.N > 1000) s.N = 1000;
            if (s.Title != null && s.Title.Length > MaxTitle) s.Title = s.Title.Substring(0, MaxTitle);
            return s;
        }
        static List<MediaFrame> LiveFrames(Tab t)
        {
            var l = new List<MediaFrame>();
            foreach (var f in t.MediaFrames.ToList()) { try { if (f.Frame.IsDestroyed() == 0) l.Add(f); else t.MediaFrames.Remove(f); } catch { t.MediaFrames.Remove(f); } }
            return l;
        }
        public static async Task<MediaState> State(Tab t)
        {
            if (t == null || t.Core == null) return null;
            var top = await TopState(t);
            var frames = LiveFrames(t).Where(f => f.State != null).Select(f => f.State).ToList();
            if (frames.Count == 0) return top;
            var all = new List<MediaState> { top }; all.AddRange(frames);
            return Merge(all);
        }
        public static async Task<string> Do(Tab t, string what)
        {
            if (t == null || t.Core == null) return "none";
            if (what != "toggle" && what != "next" && what != "prev") return "none";
            var frames = LiveFrames(t).Where(f => f.State != null && f.State.N > 0).ToList();
            if (frames.Count == 0) return await TopDo(t, what);   // as in 1.5
            var all = new List<MediaState> { await TopState(t) }; all.AddRange(frames.Select(f => f.State));
            var plan = Plan(all, what); if (plan.Count == 0) return "none";
            var js = new JavaScriptSerializer(); var results = new List<string>();
            foreach (var i in plan)
            {
                if (i == 0) { results.Add(await TopDo(t, what)); continue; }
                var f = frames[i - 1]; string r = "none";
                try { r = js.Deserialize<string>(await f.Frame.ExecuteScriptAsync("window.__hallowMedia?__hallowMedia." + what + "():'none'")) ?? "none"; } catch { }
                if (what == "toggle" && (r == "paused" || r == "playing")) { f.State.Playing = r == "playing"; if (r == "paused") f.State.Video = false; }
                results.Add(r);
            }
            if (what == "toggle") return results.Contains("paused") ? "paused" : results.Contains("playing") ? "playing" : "none";
            return results.FirstOrDefault(x => x != "none") ?? "none";
        }
    }

    public partial class BrowserWindow
    {
        public static int MediaFramesHooked, MediaFrameStates;   // tests
        // the tab of a page engine view, in whichever window it is now (a tab can move between windows)
        static Tab TabOfCore132(CoreWebView2 c) { foreach (var w in Program.Windows.ToList()) { Tab t; if (w.owner.TryGetValue(c, out t)) return t; } return null; }
        // every tab's frames (and their frames): what they play
        void HookMediaFrames132(CoreWebView2 c)
        {
            c.FrameCreated += (a, e) => HookMediaFrame(c, e.Frame, 1);
        }
        void HookMediaFrame(CoreWebView2 c, CoreWebView2Frame f, int depth)
        {
            var t = TabOfCore132(c); if (t == null || t.MediaFrames.Count >= Media.MaxFrames) return;
            var mf = new MediaFrame { Frame = f, Depth = depth };
            t.MediaFrames.Add(mf); MediaFramesHooked++;
            f.Destroyed += (a, e) => { var x = TabOfCore132(c); if (x != null) { x.MediaFrames.Remove(mf); if (mf.State != null && mf.State.N > 0) UpdateMediaButtons(); } };
            f.NavigationStarting += (a, e) => { mf.State = null; };
            f.WebMessageReceived += (a, e) =>
            {
                string m = null; try { m = e.TryGetWebMessageAsString(); } catch { }
                if (m == null) return;
                var x = TabOfCore132(c); if (x == null) return;
                if (m == "hallow:media-play") { if (!x.MediaSeen) { x.MediaSeen = true; UpdateMediaButtons(); } return; }
                var st = Media.FromMessage(m); if (st == null) return;
                mf.State = st; MediaFrameStates++;
                if (st.N > 0 && !x.MediaSeen) { x.MediaSeen = true; UpdateMediaButtons(); }
            };
            if (depth < Media.MaxDepth) { try { f.FrameCreated += (a, e) => HookMediaFrame(c, e.Frame, depth + 1); } catch { } }   // an older runtime: only the page's own frames
        }
    }
}
