// Hallow Browser 1.26 - real inline autofill with Hallow Keys, like the Hallow Keys extension does in Chrome:
//  - click into a username / email / password box, a 2FA code box, a card box or a contact box and a small Hallow Keys list opens
//    under it with what Keys has for that page (logins, the 2FA code, cards, contact info) - pick one and it's filled.
//  - the list is the BROWSER's own window (a WPF popup drawn over the page), not part of the page: the page can't read it, and only
//    titles and usernames are in it. Nothing from Keys goes into the page until you pick a row; then it goes through the same
//    checked channel as the key menu (KeysLink / KeysFill): the origin pinned when the list opened, Hallow Keys' own Domain rules and
//    Autofill switches, the top frame only, visible boxes only. A click that lands within 0.4 s of the list appearing or moving is
//    ignored (a page can't slide it under your pointer). Frames never get a list.
//  - the page's part (keys-fill.js "watch") only says "a box of this kind is focused, here" - no values, real focus / clicks only.
//    A page faking that message can at most open the list for its own site.
//  - locked: "Unlock Hallow Keys" (opens Keys); Keys' Autofill switches off, nothing for the site: no list. Keys not running: no list
//    in 1.26 - 1.28; 1.28.1: "Hallow Keys isn't open" with "Open Hallow Keys" when it's installed (Keys1281.cs).
//  - new-password / sign-up boxes: "Use a strong password" - made on this PC with Hallow Keys' default recipe (20 characters,
//    upper, lower, digits, symbols, no look-alikes; 1.27: Hallow Keys 2.23's "generate" first, see Keys127.cs), filled into the box and its "confirm"
//    box when you pick it; when the form is sent, the usual "Save to Hallow Keys?" offers to keep it.
//  - Settings > Passwords: the list on / off, "Fill logins automatically when there's exactly one match" (OFF by default; https only,
//    once per page load, never signs in by itself), strong password suggestions, what Hallow Keys allows, Open Hallow Keys.
// Nothing here is logged or written; passwords live only in the fill script's text for that one call.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;

namespace HallowBrowser
{
    public partial class BrowserSettings
    {
        [DataMember] public bool KeysInline = true;       // 1.26: the suggestion list under the box you click into
        [DataMember] public bool KeysFillOnLoad;          // 1.26: fill logins on page load when there's exactly one match (off by default)
        [DataMember] public bool KeysSuggestGen = true;   // 1.26: "Use a strong password" in sign-up / new-password boxes
        void Defaults126() { KeysInline = true; KeysFillOnLoad = false; KeysSuggestGen = true; }
    }

    public partial class Tab
    {
        public string AutoFilledUrl;   // 1.26: the page load that was already filled by itself (once per load)
        public string UserStep, UserStepOrigin; public DateTime UserStepUntil;   // 1.26: the username of a "username first" sign-in page, for the save offer
    }

    // what the page said about the box you're in (no values)
    public class KfMsg { public string E, Kind; public double L, T, W, H; public int Seq; public string Q; }   // 1.29.2: Q = what you typed in the username box ("type")
    // one row of the list
    public class KfRow { public string Icon, Title, Sub, Kind; public bool Mono, Accent, Hi; public Func<Task<string>> Go;   // 1.28.5: Kind "section" = a small heading (no Go); Hi = the one login for the page's account
        public KeysItem Item; public bool Other, Stay, Menu; }   // 1.29 (Keys129.cs): the login (its site's icon, its "⋯" menu), Other = saved for another site, Stay = the list stays open (a menu, the question); Kind "text" = a line of text
    // Keys' answer to a match for the list: ok / off / locked / none (not running)
    public class KfAnswer { public string State = "none", Msg; public List<KeysItem> Logins = new List<KeysItem>(); public List<KeysCard> Items = new List<KeysCard>(); }
    // what Hallow Keys allows (Settings > Passwords): State = off / locked / ready; null = couldn't tell
    public partial class KeysAllow { public string State; public bool? Logins, Cards, Contacts; }

    // ---- the rules (unit-tested)
    public static class KeysInline
    {
        public static readonly string[] Kinds = { "login", "newpw", "otp", "card", "identity" };
        public const int ClickGuardMs = 400, MaxPerSecond = 8, GenLength = 20;
        static readonly JavaScriptSerializer js = new JavaScriptSerializer { MaxJsonLength = 64 * 1024 };

        // a "hallow:kf" message -> what it says, or null for anything odd (unknown event or kind, junk numbers)
        public static KfMsg Parse(string json)
        {
            try
            {
                if (json == null || json.Length > 2000) return null;
                var d = js.Deserialize<Dictionary<string, object>>(json); if (d == null) return null;
                object o; var m = new KfMsg { E = d.TryGetValue("e", out o) ? o as string : null, Kind = d.TryGetValue("k", out o) ? o as string : null };
                if (m.E != "focus" && m.E != "blur" && m.E != "esc" && m.E != "down" && m.E != "up" && m.E != "move" && m.E != "type" && m.E != "otp") return null;   // 1.30: "otp" = a 2FA box appeared   // 1.27: "up" (arrow up: the last row)
                if (m.E == "focus" && Array.IndexOf(Kinds, m.Kind) < 0) return null;
                if (d.TryGetValue("s", out o) && o != null) { int s; if (int.TryParse(Convert.ToString(o, System.Globalization.CultureInfo.InvariantCulture), out s)) m.Seq = s; }
                if (m.E == "type") { m.Q = KeysPick129.Clean(d.TryGetValue("q", out o) ? o as string : null); }   // 1.29.2: typing in the username box filters the list
                if (m.E == "focus" || m.E == "move")
                {
                    var r = d.TryGetValue("r", out o) ? o as System.Collections.IList : null; if (r == null || r.Count != 4) return null;
                    var n = new double[4];
                    for (int i = 0; i < 4; i++)
                    {
                        double v; if (r[i] == null || !double.TryParse(Convert.ToString(r[i], System.Globalization.CultureInfo.InvariantCulture), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) || double.IsNaN(v) || double.IsInfinity(v) || Math.Abs(v) > 100000) return null;
                        n[i] = v;
                    }
                    if (n[2] < 0 || n[3] < 0) return null;
                    m.L = n[0]; m.T = n[1]; m.W = n[2]; m.H = n[3];
                }
                return m;
            }
            catch { return null; }
        }
        // may the list open? null = yes; otherwise why not
        public static string WhyNot(bool keysOn, bool inlineOn, bool genOn, KfMsg m, string source, string tabUrl)
        {
            if (!keysOn) return "Hallow Keys autofill is off";
            if (!inlineOn) return "suggestions are off";
            if (m == null || m.E != "focus" || Array.IndexOf(Kinds, m.Kind) < 0) return "not a box Hallow Keys fills";
            if (!Omni.IsWeb(source)) return "not a web page";
            var o = Omni.Origin(source); if (o == null || o != Omni.Origin(tabUrl)) return "not the tab's own page";
            if ((m.Kind == "card" || m.Kind == "identity" || m.Kind == "newpw") && !KeysFill.IsHttps(source)) return "only on secure (https) pages";
            if (m.Kind == "newpw" && !genOn) return "strong password suggestions are off";
            return null;
        }
        // a click on a row only counts once the list has been still for a moment
        public static bool ClickOk(DateTime shownAt, DateTime now) { return (now - shownAt).TotalMilliseconds >= ClickGuardMs; }
        // at most a few lists a second (a page can't flood the browser with them)
        public static bool RateOk(Queue<DateTime> recent, DateTime now)
        {
            while (recent.Count > 0 && (now - recent.Peek()).TotalMilliseconds > 1000) recent.Dequeue();
            if (recent.Count >= MaxPerSecond) return false;
            recent.Enqueue(now); return true;
        }
        // fill on page load: the setting on (off by default), exactly one login, https, not this load already
        public static bool FillOnLoadOk(bool keysOn, bool setting, int matches, string url, string alreadyFilled)
        {
            return keysOn && setting && matches == 1 && KeysFill.IsHttps(url) && url != alreadyFilled;
        }
        // where the list goes (in the view's own units): under the box, inside the view; above the box when there's no room below
        public static Point Place(KfMsg m, double zoom, double viewW, double viewH, double popW, double popH)
        {
            if (zoom <= 0 || double.IsNaN(zoom)) zoom = 1;
            var x = m.L * zoom; var below = (m.T + m.H) * zoom + 4; var above = m.T * zoom - popH - 4;
            x = Math.Max(0, Math.Min(x, Math.Max(0, viewW - popW)));
            // 1.27: when it fits on neither side, the side with more room (1.26 always went below, over the box near the bottom)
            var y = below + popH <= viewH ? below : above >= 0 ? above : (viewH - below >= m.T * zoom - 4 ? below : 0);
            y = Math.Max(0, Math.Min(y, Math.Max(0, viewH - 24)));
            return new Point(x, y);
        }
        // 1.27: is the box still in the view? (scrolled out of sight = the list hides until it's back)
        public static bool InView(KfMsg m, double zoom, double viewW, double viewH)
        {
            if (zoom <= 0 || double.IsNaN(zoom)) zoom = 1;
            return m != null && (m.T + m.H) * zoom > 0 && m.T * zoom < viewH && (m.L + m.W) * zoom > 0 && m.L * zoom < viewW;
        }
        // 1.27: the list's width: the box's width on screen (page zoom counted), 260-360, never wider than the view
        public static double Width(KfMsg m, double zoom, double viewW)
        {
            if (zoom <= 0 || double.IsNaN(zoom)) zoom = 1;
            var w = Math.Max(260, Math.Min(360, m == null ? 300 : m.W * zoom));
            return viewW > 0 ? Math.Max(200, Math.Min(w, viewW - 8)) : w;
        }
        // ---- a strong password: Hallow Keys' default recipe (Tools.Generator: 20 characters from four sets without look-alikes,
        // each set at least once, every character drawn uniformly from Windows' cryptographic random numbers)
        public const string Lower = "abcdefghijkmnpqrstuvwxyz", Upper = "ABCDEFGHJKLMNPQRSTUVWXYZ", Digits = "23456789", Symbols = "!@#$%^&*-_=+?";
        public static string Generate(int length = GenLength)
        {
            var sets = new[] { Lower, Upper, Digits, Symbols }; var all = string.Concat(sets);
            length = Math.Max(8, Math.Min(64, length));
            using (var rng = new RNGCryptoServiceProvider())
                while (true)
                {
                    var c = new char[length]; for (int i = 0; i < length; i++) c[i] = all[Below(rng, all.Length)];
                    if (sets.All(s => c.Any(ch => s.IndexOf(ch) >= 0))) return new string(c);
                }
        }
        static int Below(RNGCryptoServiceProvider rng, int n)
        {
            var b = new byte[4]; uint limit = uint.MaxValue - uint.MaxValue % (uint)n;
            while (true) { rng.GetBytes(b); var v = BitConverter.ToUInt32(b, 0); if (v < limit) return (int)(v % (uint)n); }
        }
        public static bool Strong(string p)
        {
            return p != null && p.Length >= GenLength && p.Any(ch => Lower.IndexOf(ch) >= 0) && p.Any(ch => Upper.IndexOf(ch) >= 0) && p.Any(ch => Digits.IndexOf(ch) >= 0) && p.Any(ch => Symbols.IndexOf(ch) >= 0)
                && p.All(ch => (Lower + Upper + Digits + Symbols).IndexOf(ch) >= 0);
        }
        // the username a "username first" page sent: for the password page of the same site within 3 minutes
        public static bool UserStepOk(string stepOrigin, DateTime until, string origin, DateTime now) { return stepOrigin != null && stepOrigin == origin && now <= until; }
    }

    public static partial class KeysLink
    {
        // one match for the list: logins (kind login) or cards / Identity items, with Keys' state
        public static KfAnswer MatchFor(string pageUrl, string kind)
        {
            var a = new KfAnswer();
            if (!Omni.IsWeb(pageUrl)) { a.State = "off"; return a; }
            var q = new Dictionary<string, object> { { "type", "match" }, { "url", pageUrl } };
            if (kind == "card" || kind == "identity") q["kind"] = kind; else q["icons"] = true;   // 1.30: + the rows' icons (Keys 2.32)
            var r = Ask(q);
            if (r == null) return a;
            if (B(r, "locked")) { a.State = "locked"; return a; }
            if (!B(r, "ok")) { a.State = "off"; a.Msg = S(r, "msg"); return a; }
            if (B(r, "off")) { a.State = "off"; a.Msg = S(r, "msg"); return a; }
            a.State = "ok";
            object items; if (r.TryGetValue("items", out items))
                foreach (var o in (items as System.Collections.IEnumerable) ?? new object[0])
                {
                    var d = o as Dictionary<string, object>; if (d == null) continue;
                    if (kind == "card" || kind == "identity") a.Items.Add(new KeysCard { Id = S(d, "id"), Title = S(d, "title"), Sub = S(d, "sub"), HasCvc = B(d, "cvc") });
                    else a.Logins.Add(ItemOf(d));   // 1.29: + the main website and folder look (Keys 2.30)
                }
            return a;
        }
        // the login itself, after the pick (Keys checks the page again)
        public static Dictionary<string, object> AskFill(string pageUrl, string id) { return Ask(new Dictionary<string, object> { { "type", "fill" }, { "url", pageUrl }, { "id", id } }); }
        public static void OpenKeys() { StartKeys(); }   // 1.28.1: also starts it when it isn't running (1.26 - 1.28 only asked a running Keys)
        // Settings > Passwords: what Keys allows - its state, and its Logins / Cards / Contact info switches (Keys answers "off" for a
        // switched-off kind; the made-up address is never filled). 2FA codes, Instant login and autosave can only be seen per request.
        public static KeysAllow Allowed()
        {
            var p = Prefs(); if (p != null) return p;   // 1.27: Hallow Keys 2.23+ says it directly ("prefs"); the probe below is for older ones
            var a = new KeysAllow { State = State() };
            if (a.State != "ready") return a;
            Func<string, bool?> on = kind =>
            {
                var q = new Dictionary<string, object> { { "type", "match" }, { "url", "https://example.com/" } };
                if (kind != "login") q["kind"] = kind;
                var r = Ask(q, 3000); if (r == null || !B(r, "ok")) return null;
                var off = B(r, "off"); r.Clear(); return !off;
            };
            a.Logins = on("login"); a.Cards = on("card"); a.Contacts = on("identity");
            return a;
        }
        public static KeysAllow SnapAllowed;   // --snap: made-up
    }

    public partial class BrowserWindow
    {
        public static int KfShown, KfFills, KfAutoFills, KfGenFills, KfRefused; public static string KfLastWhy;   // tests (never a value)
        public static string KfLastGen;   // 1.27 tests: where the last strong password came from ("keys" / "local (why)") - never the password
        public class KfState { public Tab Tab; public string Origin, Url, Kind, Head, Note, GenFrom; public KfMsg Msg; public List<KfRow> Rows = new List<KfRow>(); public DateTime ShownAt; public StackPanel Panel; public bool Locked;
            public string Tip; public Action OnTip; public int Wait;
            public string Account;   // 1.28.5: the account the page is for (its own text - Keys1285.cs)   // 1.28.1: the Start with Windows tip; Wait = the wait for Keys this list belongs to (0 = none)
            // 1.29 (Keys129.cs): a login list can search; View = list / menu / options / confirm; the list's own rows are kept for "back"
            public bool Searchable, Searching; public string View = "list", Query = "", Hint, ListHead; public KeysItem Pending; public List<KeysItem> Logins = new List<KeysItem>();
            public Panels.KeysFlyoutState Fst; public List<KfRow> BaseRows = new List<KfRow>(), ListRows; public TextBox SearchBox; public Action<int> Pick;
            public Action OnSearchOpen, OnOptions, OnBack; public Action<string> OnQuery; public Action<int> OnMenu;
            public bool NoLogins, NoLoginsSearch; }   // 1.29.2 (Keys1292.cs): a login page with no logins for this site - the list offers search and the options
        public KfState Kf;   // the list that's open (or being made)
        Popup kfPop; bool kfHooked; readonly Queue<DateTime> kfRecent = new Queue<DateTime>();

        // a "hallow:kf" message from a tab's top frame (CoreWebView2.WebMessageReceived never carries a frame's message)
        void OnKf(Tab t, CoreWebView2 c, string source, string json)
        {
            if (t == null || c == null) return;
            var m = KeysInline.Parse(json); json = null;
            if (m == null) return;
            var mine = Kf != null && Kf.Tab == t;
            if (m.E == "blur") { if (mine && !KfMouseOver() && !KfKeyboardIn()) KfClose(); return; }   // 1.27: not while you're in the list with the arrow keys
            if (m.E == "esc") { if (mine) KfClose(); return; }
            if (m.E == "down" || m.E == "up") { if (mine) KfFocusRows(m.E == "up"); return; }
            if (m.E == "otp") { OnOtp130(t, c, source); return; }   // 1.30 (Keys130.cs)
            if (m.E == "type") { if (mine && Kf.Msg != null && Kf.Msg.Seq == m.Seq) KfPageTyped1292(Kf, m.Q); return; }   // 1.29.2 (Keys1292.cs)
            if (m.E == "move") { if (mine && Kf.Msg != null && Kf.Msg.Seq == m.Seq) { Kf.Msg.L = m.L; Kf.Msg.T = m.T; Kf.Msg.W = m.W; Kf.Msg.H = m.H; Kf.ShownAt = DateTime.Now; KfPlace(); } return; }
            if (t != Active) return;
            if (!KeysInline.RateOk(kfRecent, DateTime.Now)) { KfRefused++; KfLastWhy = "too many lists at once"; return; }
            string tabUrl; try { tabUrl = c.Source; } catch { tabUrl = t.Url; }
            var why = KeysInline.WhyNot(S.KeysOn, S.KeysInline, S.KeysSuggestGen, m, source, tabUrl);
            if (why != null) { KfRefused++; KfLastWhy = why; if (mine) KfClose(); return; }
            var _ = KfOpen(t, c, source, m);
        }

        // ask Keys (titles and usernames only) and show the list
        async Task KfOpen(Tab t, CoreWebView2 c, string url, KfMsg m)
        {
            var origin = Omni.Origin(url);
            var st = new KfState { Tab = t, Origin = origin, Url = url, Kind = m.Kind, Msg = m };
            KfClose(); Kf = st;   // the newest box wins; an answer for an older one is dropped
            var fst = new Panels.KeysFlyoutState { Tab = t, Origin = origin, Items = new List<KeysItem>() };
            if (m.Kind == "newpw")
            {
                // 1.27: Hallow Keys' own generator settings ("generate"); 1.26's recipe on this PC when Keys is older, locked or not running
                var g = await GenFor127(t, url);
                string now0; try { now0 = c.Source; } catch { now0 = null; }
                if (Kf != st || t.Core != c || Omni.Origin(now0) != origin) return;
                var pw = g.Password; st.GenFrom = g.From; KfLastGen = g.From + (g.Why != null ? " (" + g.Why + ")" : "");
                st.Head = "Hallow Keys - new password";
                KfGenReminderRow(st);   // 1.28.4: "You made a password here - save it" first
                st.Rows.Add(new KfRow { Icon = "lock", Title = "Use a strong password", Sub = pw, Mono = true, Kind = "gen", Go = () => KfFillGen(fst, pw) });
                st.Note = g.From == "keys" ? "From Hallow Keys, with your generator settings. It offers to save it when you send the form." : "Made on this PC. Hallow Keys offers to save it when you send the form.";
                KfShow(st); return;
            }
            var kind = m.Kind == "otp" || m.Kind == "login" ? "login" : m.Kind;
            var acctTask = m.Kind == "login" ? AccountFor(t, c, url) : Task.FromResult<string>(null);   // 1.28.5: which account the page is for
            var a = await Task.Run(() => KeysLink.MatchFor(url, kind));
            var acct = await acctTask;
            var notOpen = a.State == "none" && await Task.Run(() => KeysOpen.ListState(a.State, KeysLink.RunningSoon(), KeysLink.Installed) == "notopen");   // 1.28.1
            string now; try { now = c.Source; } catch { now = null; }
            if (Kf != st || t.Core != c || Omni.Origin(now) != origin) return;
            if (a.State == "locked")
            {
                t.KeysLocked = true; if (t == Active) UpdateBar();
                st.Locked = true; st.Head = "Hallow Keys is locked";
                st.Rows.Add(new KfRow { Icon = "lock-open", Title = "Unlock Hallow Keys", Sub = "Your logins show here after you unlock it", Accent = true, Kind = "unlock", Go = () => KfUnlock(st) });
                KfShow(st); return;
            }
            if (notOpen && (m.Kind == "login" || m.Kind == "otp")) { KfNotOpen(st); return; }   // 1.28.1: "Hallow Keys isn't open" - "Open Hallow Keys"
            if (a.State != "ok") { KfLastWhy = a.State == "off" ? (a.Msg ?? "off in Hallow Keys") : "Hallow Keys isn't running"; Kf = null; return; }
            if (m.Kind == "login")
            {
                st.Head = "Hallow Keys";
                KfGenReminderRow(st);   // 1.28.4
                KfLoginRows(st, fst, a.Logins, acct);   // 1.28.5: "For <account>" first, then "Other accounts"
                st.Searchable = true; st.Logins = a.Logins; st.Fst = fst; st.ListHead = st.Head;   // 1.29: search, "⋯" menus (Keys129.cs)
                st.BaseRows = st.Rows.ToList(); st.ListRows = st.Rows;
                if (st.Rows.Count == 0 && !await KfNoLogins1292(st, c, origin)) return;   // 1.29.2: no logins here - search all of them, and the options
            }
            else if (m.Kind == "otp")
            {
                st.Head = "Hallow Keys - 2FA code";
                foreach (var it in a.Logins.Where(i => i.Totp)) { var item = it; st.Rows.Add(new KfRow { Icon = "shield-halved", Title = it.Username.Length > 0 ? it.Username : it.Title, Sub = "2FA code  ·  " + KeysLink.SavedFor(it), Kind = "otp", Go = () => FillTotpPicked(fst, item) }); }
            }
            else if (m.Kind == "card")
            {
                st.Head = "Hallow Keys - cards";
                var pending = CvcFor(t);
                if (pending != null) { var card = new KeysCard { Id = pending.Id, Title = pending.Title, HasCvc = true }; st.Rows.Add(new KfRow { Icon = "lock", Title = "Fill the security code", Sub = pending.Title, Kind = "cvc", Go = () => FillCardPicked(fst, card, true) }); }
                foreach (var c0 in a.Items) { var card = c0; st.Rows.Add(new KfRow { Icon = "credit-card", Title = c0.Title, Sub = c0.Sub, Kind = "card", Go = () => KfFillCard(st, fst, card) }); }
            }
            else
            {
                st.Head = "Hallow Keys - contact info";
                foreach (var c0 in a.Items) { var who = c0; st.Rows.Add(new KfRow { Icon = "address-card", Title = c0.Title, Sub = c0.Sub, Kind = "identity", Go = () => FillContactPicked(fst, who) }); }
            }
            if (st.Rows.Count == 0) { KfLastWhy = "nothing for this site"; Kf = null; return; }
            st.Note = "Fills only on " + Omni.HostOf(url) + ", only when you pick one.";
            KfShow(st);
        }

        // ---- the picks
        public async Task<string> KfPick(int i)
        {
            var st = Kf; if (st == null || i < 0 || i >= st.Rows.Count) return "nothing to pick";
            if (!KeysInline.ClickOk(st.ShownAt, DateTime.Now)) { KfRefused++; KfLastWhy = "a click right as the list appeared"; return "ignored: the list had only just appeared"; }
            var r = st.Rows[i]; if (r.Go == null) return "nothing to pick";   // 1.28.5: a heading
            if (r.Stay) { string m0; try { m0 = await r.Go(); } catch { m0 = "Something went wrong."; } return m0 ?? "stay"; }   // 1.29: a menu / the question - the list stays open
            var kb = KfKeyboardIn(); KfClose();
            if (kb && st.Tab.View != null) st.Tab.View.Focus();   // 1.27: picked with Enter - back to the page, where you were typing
            string msg; try { msg = await r.Go(); } catch { msg = "Something went wrong - nothing was filled."; }
            if (msg != null && !msg.StartsWith("Filled") && !msg.StartsWith("Opening") && !msg.StartsWith(CantFillMsg)) Toast(msg, 5);   // 1.28.5: "Couldn't fill" has its own toast (Copy password)
            return msg;
        }
        // a login: the same steps as the key menu's (KeysLink.Fill), with the fill going into the box you were in
        public async Task<string> KfFillLogin(Panels.KeysFlyoutState st, KeysItem item, bool auto, bool cross = false)   // 1.29: cross = another site's login, after you said yes
        {
            var t = st.Tab; Func<string> cur = () => t.Core != null ? t.Core.Source : t.Url;
            var why = KeysLink.WhyNotFill(true, st.Origin, cur(), S.KeysOn); if (why != null) return "Not filled: " + why + ".";
            if (cross && (auto || !KeysFill.IsHttps(cur()))) return "Not filled: " + KeysPick129.HttpsOnly;
            var url = cur();
            var r = await Task.Run(() => KeysLink.AskFill(url, item.Id, cross));
            if (r == null) return "Hallow Keys didn't answer.";
            if (!KeysLink.IsOk(r)) { var m0 = KeysLink.WhyNot(r, "Login"); r.Clear(); return m0; }
            why = KeysLink.WhyNotFill(true, st.Origin, cur(), S.KeysOn); if (why != null) { r.Clear(); return "Not filled: " + why + "."; }
            var data = new Dictionary<string, object> { { "username", KeysLink.Get(r, "username") }, { "password", KeysLink.Get(r, "password") } };
            var totp = KeysLink.Get(r, "totp"); var submit = KeysFill.Flag(r, "submit") && !auto && !cross; var pass = KeysLink.Get(r, "password"); r.Clear();   // fill on load (and another site's login) never signs in by itself
            Func<string, Task<string>> run = s => t.Core == null ? Task.FromResult<string>(null) : t.Core.ExecuteScriptAsync(s);
            var res = await KeysFill.Run(run, st.Origin, "login", data); data.Clear();
            if (KeysFill.Str(res, "r") == "origin") { totp = null; pass = null; return "Not filled: the page changed to another site."; }
            // 1.28.5: the password must have stayed in its box (checked in the page, and once more a moment later); otherwise
            // "Couldn't fill this page - Copy password" (1.26 - 1.28.4 said "Filled" or "No login form found" and that was it)
            var bad = !await KeysLink.LoginStuck(run, st.Origin, res, pass); pass = null;
            if (bad || KeysFill.Int(res, "filled") == 0) { totp = null; return CantFill(t, st.Origin, item, auto, bad, cross); }
            KfFills++; t.TotpNext = null; if (cross) KfCrossFills++;
            var done = "Filled " + (item.Username.Length > 0 ? item.Username : item.Title);
            if (totp.Length > 0)
            {
                var tr = await KeysFill.Run(run, st.Origin, "totp", new Dictionary<string, object> { { "totp", totp } }); totp = null;
                if (KeysFill.Int(tr, "filled") > 0) done += " and the 2FA code";
                else t.TotpNext = new TotpNext { Id = item.Id, Url = cur(), Title = item.Username.Length > 0 ? item.Username : item.Title, Until = DateTime.Now.AddSeconds(KeysFill.TotpSeconds), Cross = cross };
            }
            if (cross) { KfAlsoOffer129(t, cur(), item, done + "."); return done + "."; }   // 1.29: then "Also use this login on <host>" - only if you click it
            if (submit && KeysFill.InstantOk(true, st.Origin, cur()))
            {
                var ir = await KeysFill.Run(run, st.Origin, "instant", null);
                if (KeysFill.Flag(ir, "submitted")) return done + " and signed in (Instant login).";
            }
            return done + ".";
        }
        async Task<string> KfFillGen(Panels.KeysFlyoutState st, string pw)
        {
            var t = st.Tab; Func<string> cur = () => t.Core != null ? t.Core.Source : t.Url;
            var why = KeysLink.WhyNotFill(true, st.Origin, cur(), S.KeysOn); if (why != null) return "Not filled: " + why + ".";
            if (!KeysFill.IsHttps(cur())) return "Not filled: strong passwords are only suggested on secure (https) pages.";
            var res = t.Core == null ? null : await KeysFill.Run(s => t.Core.ExecuteScriptAsync(s), st.Origin, "gen", new Dictionary<string, object> { { "password", pw } });
            if (KeysFill.Int(res, "filled") == 0) { pw = null; return "No new-password box found on this page."; }
            KfGenFills++;
            GenRemember(t, pw); pw = null;   // 1.28.4: kept in memory until it's saved or you answer (the "Unsaved password" reminder)
            return "Filled a strong password. Hallow Keys offers to save it when you send the form.";
        }
        // a card: number, name and expiry; then the security code on a second, separate pick (the list opens again with only that)
        async Task<string> KfFillCard(KfState st, Panels.KeysFlyoutState fst, KeysCard card)
        {
            var msg = await FillCardPicked(fst, card, false);
            var t = st.Tab; var p = CvcFor(t);
            if (p != null && p.Id == card.Id && t == Active && Kf == null)
            {
                var again = new KfState { Tab = t, Origin = st.Origin, Url = st.Url, Kind = "card", Msg = st.Msg, Head = "Hallow Keys - card filled", Note = "The security code goes in only on this second pick." };
                var c1 = new KeysCard { Id = p.Id, Title = p.Title, HasCvc = true };
                again.Rows.Add(new KfRow { Icon = "lock", Title = "Fill the security code", Sub = p.Title, Kind = "cvc", Go = () => FillCardPicked(fst, c1, true) });
                Kf = again; KfShow(again);
                return "Filled " + card.Title + ".";
            }
            return msg;
        }
        // locked: open Keys; once it's unlocked the page is looked at again and (1.28.1) the list comes back with your logins while the box
        // is still focused (Keys1281.cs: KfWaitForKeys - at most 2 minutes; 1.26 - 1.28: "click the box again")
        async Task<string> KfUnlock(KfState st)
        {
            await Task.Run(() => KeysLink.OpenKeys());
            KfWaitForKeys(st.Tab, st, true, true);
            return "Opening Hallow Keys - unlock it and your logins show here.";
        }

        // ---- after a page load (CheckKeys): the page's part, and the fill on load
        async Task KfWatch(CoreWebView2 c, string url)
        {
            if (!S.KeysInline || !Omni.IsWeb(url)) return;
            try { await c.ExecuteScriptAsync(KeysFill.Script(Omni.Origin(url), "watch", new Dictionary<string, object> { { "kinds", KeysInline.Kinds } })); } catch { }
        }
        async Task KfAutoFill(Tab t, CoreWebView2 c, string url, List<KeysItem> items)
        {
            // 1.28.5: several logins, but exactly one whose username is the account the page is for (its hidden / read-only username box,
            // its account chip, an email shown by the password box, or the username-first step) - that one counts as the one match; a single
            // login for ANOTHER account than the one the page names is no longer filled by itself
            if (items.Count == 0 || !KeysInline.FillOnLoadOk(S.KeysOn, S.KeysFillOnLoad, 1, url, t.AutoFilledUrl) || t.Core != c) return;
            var one = AccountRules.OnlyMatch(items, await AccountFor(t, c, url));
            if (one == null || !KeysInline.FillOnLoadOk(S.KeysOn, S.KeysFillOnLoad, 1, url, t.AutoFilledUrl) || t.Core != c) return;
            t.AutoFilledUrl = url;
            var msg = await KfFillLogin(new Panels.KeysFlyoutState { Tab = t, Origin = Omni.Origin(url), Items = items }, one, true);
            if (msg.StartsWith("Filled")) { KfAutoFills++; if (t == Active) Toast(msg.TrimEnd('.') + " from Hallow Keys (" + (items.Count == 1 ? "the only login for this site" : "the account this page is for") + ").", 4); }
        }
        void Kf126NavStarting(Tab x) { x.AutoFilledUrl = null; Kf1281NavStarting(x); if (Kf != null && Kf.Tab == x) KfClose(); }

        // ---- the list itself (a popup window over the page: the page can't read it)
        bool KfMouseOver() { return kfPop != null && kfPop.IsOpen && kfPop.Child != null && kfPop.Child.IsMouseOver; }
        public void KfClose()
        {
            Kf = null;
            if (kfPop != null) { var p = kfPop; kfPop = null; p.IsOpen = false; p.Child = null; }
        }
        bool KfKeyboardIn() { return kfPop != null && kfPop.IsOpen && kfPop.Child != null && kfPop.Child.IsKeyboardFocusWithin; }
        // arrow down / up in the box: into the list (first / last row); then up / down move (round), Enter picks, Escape goes back to the box
        void KfFocusRows(bool last = false)
        {
            if (kfPop == null || !kfPop.IsOpen || Kf == null || Kf.Panel == null) return;
            var rows = Kf.Panel.Children.OfType<Button>().ToList();
            var b = last ? rows.LastOrDefault() : rows.FirstOrDefault(x => x.Uid == "hi") ?? rows.FirstOrDefault(); if (b != null) Keyboard.Focus(b);   // 1.28.5: the page's account's login first
        }
        void KfShow(KfState st)
        {
            Kf129Wire(st);   // 1.29: search, "⋯" menus, back
            st.Panel = KfPanel(st, i => { var _ = KfPick(i); });
            st.ShownAt = DateTime.Now; KfShown++;
            if (BrowserSettings.Offscreen || snap || !IsVisible || st.Tab.View == null || st.Tab != Active) return;   // tests read it through the pipe (never on screen)
            if (!kfHooked)
            {
                kfHooked = true;
                Deactivated += (a, b) => { if (!KfMouseOver() && !KfKeyboardIn()) KfClose(); };
                // 1.27: moving or resizing the window keeps the list under its box (1.26 closed it); minimising closes it
                LocationChanged += (a, b) => KfPlace(); SizeChanged += (a, b) => KfPlace();
                StateChanged += (a, b) => { if (WindowState == WindowState.Minimized) KfClose(); else KfPlace(); };
            }
            double z0 = 1; try { z0 = st.Tab.View.ZoomFactor; } catch { }
            var f = Ui.Flyout(st.Panel, KeysInline.Width(st.Msg, z0, st.Tab.View.ActualWidth));
            f.PreviewTextInput += (a, e) => KfTypeToSearch(st, e);   // 1.29: typing while you're in the list searches
            f.PreviewKeyDown += (a, e) =>
            {
                if (KfKey129(st, e)) { e.Handled = true; return; }   // 1.29: Esc goes back / clears the search first; the menu key opens a row's menu
                if (e.Key == Key.Escape || e.Key == Key.Tab) { e.Handled = true; var t = st.Tab; KfClose(); if (t.View != null) t.View.Focus(); }   // 1.27: Tab too - back to the page
                else if (e.Key == Key.Up || e.Key == Key.Down)
                {
                    // 1.27: round the rows (directional navigation alone also wanders onto the head / note text)
                    var rows = st.Panel.Children.OfType<Button>().ToList(); if (rows.Count == 0) return;
                    var i = rows.FindIndex(x => x.IsKeyboardFocusWithin); i = i < 0 ? 0 : (i + (e.Key == Key.Down ? 1 : rows.Count - 1)) % rows.Count;
                    Keyboard.Focus(rows[i]); e.Handled = true;
                }
            };
            KeyboardNavigation.SetDirectionalNavigation(st.Panel, KeyboardNavigationMode.Cycle);
            kfPop = new Popup { Child = f, PlacementTarget = st.Tab.View, Placement = PlacementMode.Relative, AllowsTransparency = true, StaysOpen = true, PopupAnimation = PopupAnimation.None };
            kfPop.IsOpen = true; KfPlace();
        }
        void KfPlace()
        {
            var st = Kf; if (kfPop == null || st == null || st.Msg == null || st.Tab.View == null) return;
            var v = st.Tab.View; double zoom = 1; try { zoom = v.ZoomFactor; } catch { }
            var ch = kfPop.Child as FrameworkElement;
            if (ch != null) { ch.Width = KeysInline.Width(st.Msg, zoom, v.ActualWidth); ch.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); }
            // 1.27: the box scrolled out of the view - the list hides until it's back (1.26 left it pinned to the view's edge)
            var shown = KeysInline.InView(st.Msg, zoom, v.ActualWidth, v.ActualHeight);
            var p = KeysInline.Place(st.Msg, zoom, v.ActualWidth, v.ActualHeight, ch == null ? 300 : ch.DesiredSize.Width, ch == null ? 120 : ch.DesiredSize.Height);
            // the same offset again doesn't move a popup whose window moved: nudge it so WPF places it afresh
            kfPop.HorizontalOffset = p.X + 0.01; kfPop.HorizontalOffset = p.X; kfPop.VerticalOffset = p.Y;
            if (kfPop.IsOpen != shown) kfPop.IsOpen = shown;
        }
        // the list's look: a small label, the rows (title + muted second line), a quiet note; the unlock row is the one accent action
        public static StackPanel KfPanel(KfState st, Action<int> pick)
        {
            var sp = new StackPanel(); st.Pick = pick;
            sp.Children.Add(KfHead129(st));   // 1.29: the head (Keys129.cs) - for a login list with search and "⋯"
            KfRows(sp, st, pick);
            return sp;
        }
        // the rows, the hint, the note and the tip (1.29: on their own, so a search redraws only them)
        public static void KfRows(StackPanel sp, KfState st, Action<int> pick)
        {
            if (pick == null) pick = i => { };
            for (int i = 0; i < st.Rows.Count; i++)
            {
                var r = st.Rows[i]; var n = i;
                if (r.Accent)
                {
                    var go = new Button { Content = Ui.IconText(r.Icon, r.Title, 12.5, "AccentBtnText"), Style = Ui.S("Accent"), Tag = r.Kind, Margin = new Thickness(10, 2, 10, 4), HorizontalAlignment = HorizontalAlignment.Stretch, CommandParameter = n };
                    go.Click += (a, b) => pick(n); sp.Children.Add(go);
                    if (!string.IsNullOrEmpty(r.Sub)) { var m = Ui.Muted(r.Sub, 11.5); m.Margin = new Thickness(10, 2, 10, 4); sp.Children.Add(m); }
                    continue;
                }
                if (r.Kind == "section")   // 1.28.5: "For <account>" / "Other accounts"; 1.29: "For this site" / "Other logins"
                {
                    var sh = Ui.T(r.Title, 11, true, "Muted"); sh.TextTrimming = TextTrimming.CharacterEllipsis; sh.Tag = "section";
                    sh.Margin = new Thickness(10, i == 0 || st.Rows[i - 1].Kind == "gensave" ? 2 : 8, 10, 2); sp.Children.Add(sh);
                    continue;
                }
                if (r.Kind == "note")   // 1.29.2: a quiet line ("Update Hallow Keys to 2.30 to search all logins")
                {
                    var nl = Ui.Muted(r.Title, 11); nl.Tag = "note"; nl.TextWrapping = TextWrapping.Wrap; nl.Margin = new Thickness(10, 4, 10, 4); sp.Children.Add(nl);
                    continue;
                }
                if (r.Kind == "text")   // 1.29: the question for another site's login
                {
                    var q = Ui.T(r.Title, 12.5, true, "Text"); q.Tag = "text"; q.Margin = new Thickness(10, 4, 10, 4); sp.Children.Add(q);
                    if (!string.IsNullOrEmpty(r.Sub)) { var qs = Ui.T(r.Sub, 11.5, false, "AmberText"); qs.Margin = new Thickness(10, 0, 10, 8); sp.Children.Add(qs); }
                    continue;
                }
                var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                FrameworkElement ic;
                if (r.Item != null && (r.Kind == "login" || r.Kind == "other")) ic = KfTile129(r, 16, st.Url);   // 1.29: the site's icon / a letter in the folder's colour
                else { ic = Ui.Icon(r.Icon, 13, r.Kind == "gensave" ? "Amber" : r.Hi ? "AccentBrush" : "Muted"); ic.VerticalAlignment = VerticalAlignment.Top; ic.Margin = new Thickness(0, 2, 0, 0); }
                g.Children.Add(ic);
                var tx = new StackPanel();
                var tt = Ui.T(r.Title, 12.5, true, "Text"); tt.TextWrapping = TextWrapping.NoWrap; tt.TextTrimming = TextTrimming.CharacterEllipsis; tx.Children.Add(tt);
                if (!string.IsNullOrEmpty(r.Sub))
                {
                    var sb = Ui.Muted(r.Sub, 11.5); sb.TextWrapping = TextWrapping.NoWrap; sb.TextTrimming = TextTrimming.CharacterEllipsis;
                    if (r.Mono) { sb.FontFamily = new FontFamily("Consolas"); sb.FontSize = 12; sb.SetResourceReference(TextBlock.ForegroundProperty, "Text"); }
                    tx.Children.Add(sb);
                }
                Grid.SetColumn(tx, 1); g.Children.Add(tx);
                if (r.Menu)   // 1.29: "⋯" - the login's menu (also right-click, the menu key, Shift+F10)
                {
                    var more = Ui.Tool("ellipsis-vertical", "More for this login", () => { if (st.OnMenu != null) st.OnMenu(n); }, 12);
                    more.Focusable = false; more.Padding = new Thickness(6, 3, 6, 3); more.Margin = new Thickness(4, 0, -4, 0); more.VerticalAlignment = VerticalAlignment.Center; more.Tag = "more";
                    System.Windows.Automation.AutomationProperties.SetName(more, "More for " + r.Title);
                    Grid.SetColumn(more, 2); g.Children.Add(more);
                }
                var b0 = new Button { Content = g, Style = Ui.S("MenuRow"), Tag = r.Kind, Padding = new Thickness(10, 6, 10, 6), CommandParameter = n, HorizontalContentAlignment = HorizontalAlignment.Stretch };
                System.Windows.Automation.AutomationProperties.SetName(b0, r.Title + (string.IsNullOrEmpty(r.Sub) || r.Mono ? "" : ", " + r.Sub) + (r.Hi ? ", the account this page is for" : "") + (r.Other ? ", saved for another site" : ""));
                if (r.Hi) { b0.Uid = "hi"; b0.SetResourceReference(Control.BackgroundProperty, "AccentSoft"); }   // 1.28.5: the one login for the page's account
                b0.Click += (a, b) => pick(n);
                if (r.Menu) b0.MouseRightButtonUp += (a, b) => { b.Handled = true; if (st.OnMenu != null) st.OnMenu(n); };
                sp.Children.Add(b0);
            }
            if (!string.IsNullOrEmpty(st.Hint)) { var h = Ui.Muted(st.Hint, 11); h.Tag = "hint"; h.Margin = new Thickness(10, 4, 10, 2); sp.Children.Add(h); }   // 1.29: "Update Hallow Keys to 2.30 to search all logins"
            if (st.View != "list") return;
            if (!string.IsNullOrEmpty(st.Note)) { var note = Ui.Muted(st.Note, 10.5); note.Margin = new Thickness(10, 4, 10, 4); sp.Children.Add(note); }
            if (!string.IsNullOrEmpty(st.Tip)) sp.Children.Add(TipLine(st.Tip, st.OnTip ?? (() => { }), new Thickness(10, 2, 6, 4)));   // 1.28.1
        }
        // tests: the list's rows as text ("kind|title|sub" - the strong password itself is never reported)
        public List<string> KfRowsShown() { var st = Kf; return st == null ? new List<string>() : st.Rows.Select(r => r.Kind + "|" + r.Title + "|" + (r.Mono ? "(" + r.Sub.Length + " characters)" : r.Sub)).ToList(); }
        public bool KfPopupOpen { get { return kfPop != null && kfPop.IsOpen; } }

        // ---- Settings > Passwords
        public UIElement[] PasswordSettings126()
        {
            var items = new List<UIElement>();
            items.Add(Ui.Muted("Your passwords live in Hallow Keys; the browser asks it directly (no extension needed) and never stores them.", 12, 8));
            items.Add(Ui.Switch("Suggest logins under the box I click", "A small Hallow Keys list opens under username, password, 2FA code, card and contact boxes. It's the browser's own list - the page can't see it - and nothing goes into the page until you pick something.", S.KeysInline, on => { S.KeysInline = on; S.Save(); if (!on) KfClose(); }));
            items.Add(Ui.Switch("Fill logins automatically when there's exactly one match", "Off by default. Only on secure (https) pages, once per page load, never in frames or hidden boxes, and it never signs in by itself.", S.KeysFillOnLoad, on => { S.KeysFillOnLoad = on; S.Save(); }));
            items.Add(Ui.Switch("Suggest a strong password in sign-up boxes", "Made by Hallow Keys with your own generator settings (Hallow Keys 2.23 or newer, unlocked); otherwise 20 random characters made on this PC. After you send the form, \"Save to Hallow Keys?\" offers to keep it.", S.KeysSuggestGen, on => { S.KeysSuggestGen = on; S.Save(); }));
            items.Add(new Border { Height = 8 });
            items.Add(Ui.Label("What Hallow Keys allows"));
            var box = new StackPanel { Margin = new Thickness(0, 0, 0, 8) }; box.Tag = "keys-allow";
            Action<KeysAllow> show = a =>
            {
                box.Children.Clear();
                // 1.27: every switch from Hallow Keys 2.23's "prefs" (KeysLearn.AllowLines); older Keys: 1.26's three lines
                foreach (var ln in KeysLearn.AllowLines(a))
                {
                    var what = ln.Item1; var on = ln.Item2; var sub = ln.Item3;
                    var ic = Ui.Icon(on == true ? "circle-check" : on == false ? "ban" : "circle-info", 12, on == true ? "Green" : "Muted"); ic.Margin = new Thickness(0, 2, 10, 0); ic.VerticalAlignment = VerticalAlignment.Top;
                    var tx = new StackPanel(); var tt = Ui.T(what, 12.5, false, "Text"); tt.TextWrapping = TextWrapping.Wrap; tx.Children.Add(tt);
                    if (sub != null) { var sb = Ui.Muted(sub, 11); sb.TextWrapping = TextWrapping.Wrap; tx.Children.Add(sb); }
                    var r = new Grid { Margin = new Thickness(0, 0, 0, 6) }; r.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) }); r.ColumnDefinitions.Add(new ColumnDefinition());
                    r.Children.Add(ic); Grid.SetColumn(tx, 1); r.Children.Add(tx); box.Children.Add(r);
                }
                if (a != null && a.FromPrefs) { var n = Ui.Muted("Change these in Hallow Keys > Autofill and autosave. Hallow Keys checks them itself on every request.", 11); n.TextWrapping = TextWrapping.Wrap; n.Margin = new Thickness(22, 2, 0, 0); box.Children.Add(n); }
            };
            Action refresh = () =>
            {
                if (snap || KeysLink.SnapAllowed != null) { show(KeysLink.SnapAllowed ?? new KeysAllow { State = "off" }); return; }
                show(null);
                Task.Run(() => KeysLink.Running() ? KeysLink.Allowed() : new KeysAllow { State = "off" }).ContinueWith(r => Dispatcher.BeginInvoke(new Action(() => show(r.Result))));
            };
            refresh(); items.Add(box);
            items.Add(Ui.Row(Ui.Btn("Open Hallow Keys", () => { if (snap) return; Task.Run(() => KeysLink.OpenKeys()); }, false, "key", "Opens Hallow Keys on this PC (its Autofill and autosave page has these switches)"),
                Ui.Btn("Check again", refresh, false, "arrows-rotate")));
            return items.ToArray();
        }

        // ---- --snap: the list under a made-up sign-in / checkout page, the save prompt (made-up names, nothing real)
        public void SnapKf126(string what)
        {
            var keysGen = what == "genkeys"; if (keysGen) what = "gen";   // 1.27: the strong password from Hallow Keys' generator settings
            var t = Active; t.Url = what == "card" || what == "cvc" ? "https://shop.example/checkout" : what == "otp" ? "https://shop.example/verify" : what == "gen" ? "https://shop.example/join" : "https://shop.example/sign-in"; UpdateBar();
            var light = Look.IsLight;
            var page = new Grid { Tag = "mock" }; Grid.SetColumnSpan(page, 3);
            page.Background = new SolidColorBrush(light ? Color.FromRgb(0xF4, 0xF5, 0xF7) : Color.FromRgb(0x18, 0x1A, 0x20));
            var fg = new SolidColorBrush(light ? Color.FromRgb(0x22, 0x22, 0x22) : Color.FromRgb(0xE8, 0xEA, 0xF0));
            var col = new StackPanel { Width = 320, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 60, 0, 0) };
            Func<string, TextBlock> lbl = s => new TextBlock { Text = s, Foreground = fg, FontSize = 13, Margin = new Thickness(0, 12, 0, 4) };
            Func<string, Border> field = s => new Border { Height = 34, CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(light ? Color.FromRgb(0x9A, 0xA0, 0xAA) : Color.FromRgb(0x4A, 0x50, 0x5C)), Background = new SolidColorBrush(light ? Colors.White : Color.FromRgb(0x22, 0x25, 0x2C)), Child = new TextBlock { Text = s, Foreground = fg, Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center } };
            string title, l1, l2; switch (what) { case "card": case "cvc": title = "Checkout"; l1 = "Card number"; l2 = "Expiry (MM / YY)"; break; case "otp": title = "Two-step verification"; l1 = "Code from your app"; l2 = null; break; case "gen": title = "Create your account"; l1 = "New password"; l2 = "Confirm password"; break; default: title = "Sign in to Hallow Shop"; l1 = "Email"; l2 = "Password"; break; }
            col.Children.Add(new TextBlock { Text = title, Foreground = fg, FontSize = 22, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) });
            if (what == "gen") { col.Children.Add(lbl("Email")); col.Children.Add(field("player@example.com")); }
            col.Children.Add(lbl(l1)); var f1 = field(what == "cvc" ? "4111 1111 1111 1111" : ""); col.Children.Add(f1);
            if (l2 != null) { col.Children.Add(lbl(l2)); col.Children.Add(field(what == "cvc" ? "08 / 29" : "")); }
            page.Children.Add(col);
            content.Children.Add(page);
            var st = new KfState { Tab = t, Origin = Omni.Origin(t.Url), Url = t.Url, Kind = what, Msg = new KfMsg { E = "focus", W = 320, H = 34 } };
            Func<Task<string>> none = () => Task.FromResult("");
            switch (what)
            {
                case "notopen": st.Head = KeysOpen.Head; st.Rows.Add(new KfRow { Icon = "key", Title = KeysOpen.Row, Sub = KeysOpen.Sub, Accent = true, Kind = "start", Go = none }); st.Tip = KeysOpen.Tip; break;   // 1.28.1
                case "notopen-notip": st.Head = KeysOpen.Head; st.Rows.Add(new KfRow { Icon = "key", Title = KeysOpen.Row, Sub = KeysOpen.Sub, Accent = true, Kind = "start", Go = none }); break;   // after "Got it"
                case "waiting": st.Head = "Opening Hallow Keys..."; st.Note = KeysOpen.Sub + "."; break;
                case "savedfor": st.Head = "Hallow Keys"; st.Rows.Add(new KfRow { Icon = "key", Title = "player@example.com", Sub = KeysLink.SavedFor("microsoft.com", "chatgpt.com"), Kind = "login", Go = none }); st.Rows.Add(new KfRow { Icon = "key", Title = "alt.player@example.com", Sub = KeysLink.SavedFor("Hallow Shop", "shop.example"), Kind = "login", Go = none }); st.Note = "Fills only on shop.example, only when you pick one."; break;   // 1.28.3
                case "locked": st.Head = "Hallow Keys is locked"; st.Rows.Add(new KfRow { Icon = "lock-open", Title = "Unlock Hallow Keys", Sub = "Your logins show here after you unlock it", Accent = true, Kind = "unlock", Go = none }); break;
                case "otp": st.Head = "Hallow Keys - 2FA code"; st.Rows.Add(new KfRow { Icon = "shield-halved", Title = "player@example.com", Sub = "2FA code  ·  Hallow Shop", Kind = "otp", Go = none }); st.Note = "Fills only on shop.example, only when you pick one."; break;
                case "card": st.Head = "Hallow Keys - cards"; st.Rows.Add(new KfRow { Icon = "credit-card", Title = "Everyday Visa", Sub = "Visa •••• 1111", Kind = "card", Go = none }); st.Rows.Add(new KfRow { Icon = "credit-card", Title = "Spare Mastercard", Sub = "Mastercard •••• 4444", Kind = "card", Go = none }); st.Note = "Fills only on shop.example, only when you pick one."; break;
                case "cvc": st.Head = "Hallow Keys - card filled"; st.Rows.Add(new KfRow { Icon = "lock", Title = "Fill the security code", Sub = "Everyday Visa", Kind = "cvc", Go = none }); st.Note = "The security code goes in only on this second pick."; break;
                case "gen": st.Head = "Hallow Keys - new password"; st.Rows.Add(new KfRow { Icon = "lock", Title = "Use a strong password", Sub = "q7#Vm2!xPa9-Rk4@Ws8e", Mono = true, Kind = "gen", Go = none }); st.Note = "Made on this PC. Hallow Keys offers to save it when you send the form."; break;
                default: st.Head = "Hallow Keys"; st.Rows.Add(new KfRow { Icon = "key", Title = "player@example.com", Sub = "Hallow Shop", Kind = "login", Go = none }); st.Rows.Add(new KfRow { Icon = "key", Title = "alt.player@example.com", Sub = "Hallow Shop (second account)", Kind = "login", Go = none }); st.Note = "Fills only on shop.example, only when you pick one."; break;
            }
            if (keysGen) { st.Rows[0].Sub = "Cobalt-Lantern-Orbit-Meadow-Tide7"; st.Note = "From Hallow Keys, with your generator settings. It offers to save it when you send the form."; }
            var fl = Ui.Flyout(KfPanel(st, i => { }), 320);
            fl.HorizontalAlignment = HorizontalAlignment.Center; fl.VerticalAlignment = VerticalAlignment.Top; fl.Tag = "mock"; Grid.SetColumnSpan(fl, 3);
            // under the first box: 60 (top) + title 38 + label 31 (+ the email row on the sign-up page) + the box 34 + 4
            var y = 60 + 38 + 31 + (what == "gen" ? 65 : 0) + 34 + 4;
            fl.Margin = new Thickness(0, y, 0, 0);
            content.Children.Add(fl);
        }
        // the save / update prompt (the same panel ShowLoginOffer puts under the address bar)
        public void SnapSave126(string state)
        {
            var t = Active; t.Url = "https://shop.example/account"; UpdateBar();
            var o = new LoginOffer { Tab = t, Url = t.Url, Origin = "https://shop.example", Host = "shop.example", User = "player@example.com", State = state };
            var fl = LoginOfferPanel(o); SnapAddRight(fl, 8);
        }
    }
}
