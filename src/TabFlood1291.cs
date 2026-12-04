// Hallow Browser 1.29.1 - the tab flood guard. A cat lying on the keyboard (Ctrl held, T repeating) opened 40+ tabs in seconds; each
// one starts its own page process, and the PC slowed to a crawl. Now:
//  - Ctrl+T / Ctrl+Shift+T: at most 6 new tabs in 4 seconds. The 7th pauses opening; every press while paused keeps it paused
//    (until 5 quiet seconds). A message says what happened, with "Close the new tabs" (the burst's tabs still on a new tab page)
//    and "Keep opening" (lets you go on for 30 seconds).
//  - Ctrl+N / Ctrl+Shift+N: at most 2 new windows in 6 seconds, across all windows (a new window takes the keys, so the count is shared).
//  - Held-down keys: an auto-repeated Ctrl+T / Ctrl+N / Ctrl+W does nothing (one press = one tab, window or close).
//  - Pages: at most 10 pop-ups / new tabs from one window's pages in 5 seconds (pop-ups that weren't clicked are already blocked).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;

namespace HallowBrowser
{
    // a sliding-window limit: Try says whether this one may go ahead
    public class FloodGuard
    {
        readonly int max; readonly TimeSpan window, hold;
        readonly List<DateTime> hits = new List<DateTime>();
        public DateTime PausedUntil = DateTime.MinValue, AllowUntil = DateTime.MinValue;
        public int Blocked;   // tries refused since the pause began
        public FloodGuard(int max, double windowSec, double holdSec) { this.max = max; window = TimeSpan.FromSeconds(windowSec); hold = TimeSpan.FromSeconds(holdSec); }
        // tripped = this try is the one that started the pause
        public bool Try(DateTime now, out bool tripped)
        {
            tripped = false;
            if (now < AllowUntil) return true;
            if (now < PausedUntil) { PausedUntil = now + hold; Blocked++; return false; }
            hits.RemoveAll(h => now - h > window);
            if (hits.Count >= max) { PausedUntil = now + hold; hits.Clear(); Blocked = 1; tripped = true; return false; }
            hits.Add(now); return true;
        }
        public bool Paused(DateTime now) { return now < PausedUntil && now >= AllowUntil; }
        public void Allow(DateTime now, double seconds) { AllowUntil = now.AddSeconds(seconds); PausedUntil = DateTime.MinValue; hits.Clear(); Blocked = 0; }
        public void Reset() { hits.Clear(); PausedUntil = AllowUntil = DateTime.MinValue; Blocked = 0; }
    }

    public static class FloodRules
    {
        public const int Tabs = 6; public const double TabsWindow = 4;
        public const int Windows = 2; public const double WindowsWindow = 6;
        public const int Popups = 10; public const double PopupsWindow = 5;
        public const double Hold = 5, KeepOpening = 30, BurstKeep = 60;
        // a held-down shortcut that would open or close something again and again
        public static bool IgnoreRepeat(Key k, bool ctrl, bool alt) { return ctrl && !alt && (k == Key.T || k == Key.N || k == Key.W); }
        public const string TabsMsg = "That's a lot of new tabs at once, so Hallow Browser stopped opening more (cat on the keyboard?).";
        public const string WindowsMsg = "That's a lot of new windows at once, so Hallow Browser stopped opening more (cat on the keyboard?).";
        public static string PopupsMsg(string host) { return "This page tried to open lots of tabs at once" + (string.IsNullOrEmpty(host) ? "" : " (" + host + ")") + ", so Hallow Browser stopped them."; }
        public static string CloseLabel(int n) { return n == 1 ? "Close the new tab" : "Close the " + n + " new tabs"; }
        // a burst tab is closed by "Close the new tabs" only while it's still a blank new tab page (never one you've typed an address into)
        public static bool Closable(string url, bool pinned) { return !pinned && (url == null || Omni.IsNewTab(url) || url == Omni.PrivateTabUrl); }
    }

    public partial class BrowserWindow
    {
        public static readonly FloodGuard TabFlood = new FloodGuard(FloodRules.Tabs, FloodRules.TabsWindow, FloodRules.Hold);
        public static readonly FloodGuard WindowFlood = new FloodGuard(FloodRules.Windows, FloodRules.WindowsWindow, FloodRules.Hold);
        public readonly FloodGuard PopupFlood = new FloodGuard(FloodRules.Popups, FloodRules.PopupsWindow, FloodRules.Hold);
        readonly List<Tuple<Tab, DateTime>> burst = new List<Tuple<Tab, DateTime>>();   // tabs the keyboard opened lately
        public static Func<DateTime> FloodNow = () => DateTime.UtcNow;   // tests set the clock

        // Ctrl+T / Ctrl+Shift+T
        public void KeyNewTab(bool reopen)
        {
            var now = FloodNow(); bool tripped;
            if (!TabFlood.Try(now, out tripped)) { if (tripped) FloodToast(FloodRules.TabsMsg, true); return; }
            int before = Tabs.Count;
            if (reopen) ReopenClosed(); else NewTab(Omni.NewTabUrl, true);
            if (Tabs.Count > before && Active != null) { burst.Add(Tuple.Create(Active, now)); burst.RemoveAll(b => (now - b.Item2).TotalSeconds > FloodRules.BurstKeep || !Tabs.Contains(b.Item1)); }
        }
        // Ctrl+N / Ctrl+Shift+N
        public void KeyNewWindow(bool priv)
        {
            bool tripped;
            if (!WindowFlood.Try(FloodNow(), out tripped)) { if (tripped) FloodToast(FloodRules.WindowsMsg, false); return; }
            Program.OpenWindow(priv, null, null);
        }
        // pop-ups / target=_blank tabs a page asks for (after the site's pop-up rules said yes)
        bool PopupFloodOk(Tab x)
        {
            bool tripped;
            if (PopupFlood.Try(FloodNow(), out tripped)) return true;
            PopupsBlocked++;
            if (tripped) ToastWith(FloodRules.PopupsMsg(x == null ? null : Omni.HostOf(x.Url)), 10,
                Tuple.Create("Allow them", (string)null, (Action)(() => PopupFlood.Allow(FloodNow(), FloodRules.KeepOpening))));
            return false;
        }

        public List<Tab> BurstTabs() { return burst.Select(b => b.Item1).Where(t => Tabs.Contains(t) && FloodRules.Closable(t.Url, t.Pinned)).Distinct().ToList(); }
        public int CloseBurst()
        {
            var list = BurstTabs(); int n = 0;
            foreach (var t in list) { if (Tabs.Count <= 1) break; CloseTab(t); n++; }
            burst.Clear();
            return n;
        }
        void FloodToast(string msg, bool tabs)
        {
            var acts = new List<Tuple<string, string, Action>>();
            int n = tabs ? BurstTabs().Count : 0;
            if (n > 0) acts.Add(Tuple.Create(FloodRules.CloseLabel(n), (string)null, (Action)(() => { var c = CloseBurst(); Toast("Closed " + c + (c == 1 ? " tab." : " tabs."), 4); })));
            acts.Add(Tuple.Create("Keep opening", (string)null, (Action)(() => { (tabs ? TabFlood : WindowFlood).Allow(FloodNow(), FloodRules.KeepOpening); })));
            ToastWith(msg, 15, acts.ToArray());
        }
    }
}
