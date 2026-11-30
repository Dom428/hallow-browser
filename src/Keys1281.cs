// Hallow Browser 1.28.1 - autofill when Hallow Keys isn't open (real use: "autofill isn't working in Browser" - Hallow Keys simply
// wasn't running, and the browser showed no list and no hint, so it looked broken).
//  - Keys installed but not running: the page still gets the inline list's watcher (when the list is on in Settings), and a click into
//    a login / 2FA box shows "Hallow Keys isn't open" with ONE row, "Open Hallow Keys" - "Your logins show here after you unlock it".
//    The key in the address bar shows too (dimmed, like locked), and its menu has the same "Open Hallow Keys".
//  - Keys is started ONLY on that click (never by itself): the installed %LOCALAPPDATA%\Programs\Hallow Keys\HallowKeys.exe, or - when
//    it's already running - Keys' own "open" request. The list then waits like the locked case: "Opening Hallow Keys...", then "Hallow
//    Keys is locked" with Unlock, and it refreshes itself with your logins once Keys answers unlocked. The browser asks Keys' status
//    every 1.5 s for at most 2 minutes, only while the list is open or the box is still focused on the same site; then it stops.
//    If the browser isn't the window in front when Keys is unlocked, the list opens when you come back to it (box still focused).
//  - A one-time tip under the row (and in the key menu): "Tip: turn on Start with Windows in Hallow Keys' settings" - only text; the
//    browser never changes Keys' settings or the registry. "Got it" hides it for good (BrowserSettings.KeysStartTipDone).
//  - Keys not installed: as before (no list, no key).
//  - Settings > Passwords' switches (KeysOn / KeysInline) work exactly as before: autofill off = nothing; the list off = no list.
// Nothing here is logged or written except the tip's "Got it"; no title, username or password is ever involved before Keys is unlocked.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;

namespace HallowBrowser
{
    public partial class BrowserSettings
    {
        [DataMember] public bool KeysStartTipDone;   // 1.28.1: "Got it" on the Start with Windows tip (an older file: false = the tip shows once)
    }

    public partial class Tab
    {
        public bool KeysNotOpen;   // 1.28.1: this page has login boxes and Hallow Keys is installed but not running
        public int KfWait;         // 1.28.1: the current wait for Keys on this tab (a navigation or a newer wait ends the older one)
    }

    // ---- the rules (unit-tested)
    public static class KeysOpen
    {
        public const int PollMs = 1500, PollForSeconds = 120;
        public const string Head = "Hallow Keys isn't open", Row = "Open Hallow Keys", Sub = "Your logins show here after you unlock it";
        public const string Tip = "Tip: turn on Start with Windows in Hallow Keys' settings";
        // what the inline list shows for Keys' answer: "list" (ok), "locked", "notopen" (no answer, not running, installed), null = no list
        public static string ListState(string answer, bool running, bool installed)
        {
            if (answer == "ok") return "list";
            if (answer == "locked") return "locked";
            if (answer == "none" && !running && installed) return "notopen";
            return null;
        }
        // keep asking Keys? at most 2 minutes, the same tab on the same site, and the list still open or the box still focused
        public static bool KeepWaiting(TimeSpan waited, bool sameSite, bool listOrBoxFocused, bool newerWait)
        {
            return !newerWait && waited.TotalSeconds < PollForSeconds && sameSite && listOrBoxFocused;
        }
        // the key in the address bar: shown for a page with login boxes when Keys isn't open (autofill on in Settings)
        public static bool KeyShows(bool keysOn, bool anything, bool locked, bool notOpen) { return keysOn && (anything || locked || notOpen); }
        public static bool TipShows(bool done) { return !done; }
    }

    public static partial class KeysLink
    {
        public static int Starts;   // tests: how many times the browser started Hallow Keys (on a click)
        // the program to start: the installed Hallow Keys; in tests only HALLOW_BROWSER_KEYS_EXE (never the installed one - unset = nothing starts)
        public static string KeysExe
        {
            get
            {
                if (BrowserSettings.TestDir != null) { var t = Environment.GetEnvironmentVariable("HALLOW_BROWSER_KEYS_EXE"); return string.IsNullOrEmpty(t) || t.IndexOf(@"\Programs\Hallow Keys\", StringComparison.OrdinalIgnoreCase) >= 0 ? null : t; }
                try { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Hallow Keys", "HallowKeys.exe"); } catch { return null; }
            }
        }
        // starts Hallow Keys (only ever from a click). null = started / asked to open; otherwise why not
        public static string StartKeys()
        {
            if (RunningSoon()) { Ask(new Dictionary<string, object> { { "type", "open" } }, 3000); return null; }
            if (!Installed) return "Hallow Keys isn't installed";
            Starts++;
            var exe = KeysExe;
            if (BrowserSettings.TestDir != null && exe == null) return null;   // tests without a Keys to start: counted, nothing started
            try
            {
                if (exe == null || !File.Exists(exe)) return "Hallow Keys wasn't found";
                var psi = new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe) };
                if (BrowserSettings.TestDir != null) psi.Arguments = Environment.GetEnvironmentVariable("HALLOW_BROWSER_KEYS_ARGS") ?? "";   // tests: "--tray" (no window on the screen)
                using (Process.Start(psi)) { }
                return null;
            }
            catch (Exception e) { return e.Message.TrimEnd('.'); }
        }
    }

    public partial class BrowserWindow
    {
        public static int KfWaits, KfWaitRefreshes; public static string KfWaitEnd;   // tests: waits started, lists refreshed by a wait, why the last one ended

        // ---- CheckKeys when Keys isn't running: the watcher (for the list) and the key, when Keys is installed
        async Task CheckKeysNotOpen(Tab t, CoreWebView2 c, int attempt)
        {
            if (!KeysLink.Installed) return;
            var url = t.Url;
            if (attempt == 0) await KfWatch(c, url);
            Dictionary<string, object> probe; try { probe = KeysFill.Parse(await c.ExecuteScriptAsync(KeysFill.Script(Omni.Origin(url), "probe", null))); } catch { return; }
            if (t.Url != url || t.Core != c) return;
            if (KeysFill.Int(probe, "pw") == 0 && KeysFill.Int(probe, "otp") == 0)
            {
                if (attempt == 0) { await Task.Delay(1500); if (t.Url == url && t.Core == c && !KeysLink.Running()) await CheckKeysNotOpen(t, c, 1); }
                return;
            }
            t.KeysNotOpen = true;
            if (t == Active) UpdateBar();
        }

        // ---- the inline list's "Hallow Keys isn't open"
        void KfNotOpen(KfState st)
        {
            var t = st.Tab; t.KeysNotOpen = true; if (t == Active) UpdateBar();
            st.Head = KeysOpen.Head;
            st.Rows.Add(new KfRow { Icon = "key", Title = KeysOpen.Row, Sub = KeysOpen.Sub, Accent = true, Kind = "start", Go = () => KfStartKeys(st) });
            KfTip(st);
            KfShow(st);
        }
        void KfTip(KfState st)
        {
            if (!KeysOpen.TipShows(S.KeysStartTipDone)) return;
            st.Tip = KeysOpen.Tip; st.OnTip = TipDone;
        }
        public void TipDone() { S.KeysStartTipDone = true; S.Save(); if (Kf != null) Kf.Tip = null; }
        // the click on "Open Hallow Keys" (the list's row): start Keys, then the list waits for it
        async Task<string> KfStartKeys(KfState st)
        {
            var why = await Task.Run(() => KeysLink.StartKeys());
            if (why != null) return "Couldn't open Hallow Keys: " + why + ".";
            KfWaitForKeys(st.Tab, st, true);
            return "Opening Hallow Keys - unlock it and your logins show here.";
        }
        // the key menu's "Open Hallow Keys"
        public async Task<string> KeyMenuStartKeys(Tab t)
        {
            var why = await Task.Run(() => KeysLink.StartKeys());
            if (why != null) return "Couldn't open Hallow Keys: " + why + ".";
            KfWaitForKeys(t, null, false);
            return "Opening Hallow Keys - unlock it, then click the key again.";
        }

        // ---- waiting for Keys after your click: the list (if it's for a box) shows the wait, then locked, then your logins
        KfState KfWaitState(KfState from, int wait, bool locked)
        {
            var w = new KfState { Tab = from.Tab, Origin = from.Origin, Url = from.Url, Kind = from.Kind, Msg = from.Msg, Wait = wait, Locked = true };
            if (locked)
            {
                w.Head = "Hallow Keys is locked";
                w.Rows.Add(new KfRow { Icon = "lock-open", Title = "Unlock Hallow Keys", Sub = KeysOpen.Sub, Accent = true, Kind = "unlock", Go = () => KfUnlock(w) });
            }
            else { w.Head = "Opening Hallow Keys..."; w.Note = KeysOpen.Sub + "."; }
            return w;
        }
        bool KfShowWait(KfState w)
        {
            var t = w.Tab; if (t != Active || t.Core == null) return false;
            if (!(IsActive || BrowserSettings.Offscreen || snap)) return false;   // never over another window (Hallow Keys' own, for one)
            if (Kf != null && Kf.Tab == t && Kf.Wait != w.Wait) return false;   // you're in another box's list now
            Kf = w; KfShow(w); return true;
        }
        // is the box the list was for still focused in the page? (asks the page's watcher - a yes / no, never a value)
        async Task<bool> KfBoxFocused(Tab t)
        {
            if (t.Core == null) return false;
            try { var r = await t.Core.ExecuteScriptAsync("(function(){try{return typeof window.__hallowKeysCur==='function'&&!!window.__hallowKeysCur();}catch(e){return false;}})()"); return r == "true"; }
            catch { return false; }
        }
        // show: put the waiting list up now (lockedNow: Keys is running but locked - the Unlock row, as before)
        void KfWaitForKeys(Tab t, KfState from, bool show, bool lockedNow = false)
        {
            var c = t.Core; if (c == null) return;
            var wait = ++t.KfWait; KfWaits++;
            var origin = from != null ? from.Origin : Omni.Origin(t.Url);
            if (from != null && show) KfShowWait(KfWaitState(from, wait, lockedNow));
            var started = DateTime.Now; string shownState = lockedNow ? "locked" : "starting";
            var _ = Task.Run(async () =>
            {
                while (true)
                {
                    await Task.Delay(KeysOpen.PollMs);
                    var state = KeysLink.State();   // off / locked / ready
                    var go = await (Task<string>)Dispatcher.Invoke(new Func<Task<string>>(async () =>
                    {
                        string now; try { now = c.Source; } catch { now = null; }
                        var sameSite = t.Core == c && Omni.Origin(now) == origin && origin != null;
                        var listOpen = Kf != null && Kf.Tab == t && Kf.Wait == wait;
                        var focused = listOpen || from == null || (sameSite && await KfBoxFocused(t));   // the key menu's wait: the page itself counts
                        if (!KeysOpen.KeepWaiting(DateTime.Now - started, sameSite, focused, t.KfWait != wait))
                        {
                            KfWaitEnd = t.KfWait != wait ? "a newer wait or another page" : !sameSite ? "the page changed" : !focused ? "the box isn't focused any more" : "2 minutes passed";
                            if (listOpen) KfClose();
                            return "stop";
                        }
                        if (state == "locked")
                        {
                            if (t.KeysNotOpen || !t.KeysLocked) { t.KeysNotOpen = false; t.KeysLocked = true; if (t == Active) UpdateBar(); }
                            if (from != null && shownState != "locked" && (listOpen || Kf == null)) { shownState = "locked"; KfShowWait(KfWaitState(from, wait, true)); }
                            return "go";
                        }
                        if (state != "ready") return "go";
                        // unlocked: the key and the page are looked at again, and the list comes back with your logins
                        t.KeysNotOpen = false; t.KeysLocked = false; var __ = RecheckKeys(t);
                        KfWaitEnd = "unlocked";
                        if (from != null && (listOpen || await KfBoxFocused(t))) KfReopen(t, c, from, wait);
                        return "stop";
                    }));
                    if (go == "stop") return;
                }
            });
        }
        // the list for the same box again (now from Keys' answer). Not over another window: if the browser isn't in front, when you come back
        void KfReopen(Tab t, CoreWebView2 c, KfState from, int wait)
        {
            Action open = () =>
            {
                if (t.KfWait != wait || t.Core != c || t != Active) return;
                string now; try { now = c.Source; } catch { return; }
                if (Omni.Origin(now) != from.Origin) return;
                KfWaitRefreshes++;
                var _ = KfOpen(t, c, now, from.Msg);
            };
            if (IsActive || BrowserSettings.Offscreen || snap) { open(); return; }
            EventHandler once = null;
            once = (a, b) => { Activated -= once; var _ = Dispatcher.BeginInvoke(new Action(async () => { if (await KfBoxFocused(t)) open(); })); };
            Activated += once;
        }
        void Kf1281NavStarting(Tab x) { x.KeysNotOpen = false; x.KfWait++; }
        public void UpdateBarNow() { UpdateBar(); }   // tests
        public string KeyButtonTip { get { return keyBtn == null ? null : keyBtn.ToolTip as string; } }   // tests

        // ---- the key menu when Keys isn't open
        public void KeysMenu1281(Panels.KeysFlyoutState st, StackPanel sp)
        {
            var m = Ui.Muted("Hallow Keys isn't open. Your logins show here after you open and unlock it.", 12); m.TextWrapping = TextWrapping.Wrap; m.Margin = new Thickness(12, 0, 12, 8); sp.Children.Add(m);
            var row = Ui.MenuRow("key", KeysOpen.Row, null, null); row.Tag = "start";
            row.Click += async (a, b) => { if (st.Popup != null) st.Popup.IsOpen = false; var msg = await KeyMenuStartKeys(st.Tab); if (!msg.StartsWith("Opening")) Toast(msg, 5); };
            sp.Children.Add(row);
            if (KeysOpen.TipShows(S.KeysStartTipDone)) sp.Children.Add(TipLine(KeysOpen.Tip, () => TipDone(), new Thickness(12, 4, 8, 4)));
        }
        // the tip: a quiet line and "Got it" (hides it for good)
        public static FrameworkElement TipLine(string text, Action done, Thickness margin)
        {
            var g = new Grid { Margin = margin, Tag = "tip" }; g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var tx = Ui.Muted(text, 11); tx.TextWrapping = TextWrapping.Wrap; tx.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(tx);
            var ok = new Button { Content = new TextBlock { Text = "Got it", FontSize = 11 }, Style = Ui.S("Ghost"), Tag = "tip-done", Margin = new Thickness(8, 0, 0, 0), Padding = new Thickness(8, 2, 8, 2), VerticalAlignment = VerticalAlignment.Center };
            System.Windows.Automation.AutomationProperties.SetName(ok, "Got it - hide this tip");
            ok.Click += (a, b) => { done(); g.Visibility = Visibility.Collapsed; };
            Grid.SetColumn(ok, 1); g.Children.Add(ok);
            return g;
        }

        // ---- --snap: the list and the key menu when Keys isn't open (made-up page, nothing started)
        public void SnapKeyMenu1281()
        {
            var t = Active; t.Url = "https://shop.example/sign-in"; t.KeysNotOpen = true; UpdateBar();
            var st = Panels.Keys(this, null);
            var f = Ui.Flyout(st.Panel, 340); SnapAddRight(f, 150);
        }
    }
}
