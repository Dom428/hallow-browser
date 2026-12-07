// Hallow Browser 1.29 - a smarter Hallow Keys list (with Hallow Keys 2.30):
//  - each login row shows its site's icon (the cached favicon, a built-in logo, else a letter tile tinted with the login's folder colour
//    from Hallow Keys); special rows keep their own icons (2FA = the shield, the strong password, unlock, cards, contact info).
//  - a search icon in the list's head turns into a box; typing while you're in the list searches too. With Hallow Keys 2.30 ("search":
//    titles, usernames and websites - never a password) the results come in two groups, "For this site" and "Other logins"; with an
//    older Hallow Keys the browser filters this site's logins itself and says "Update Hallow Keys to 2.30 to search all logins".
//  - picking one of the "Other logins" asks first, in the list itself: "This login is saved for X. Fill it on Y?" - "Only do this if you
//    trust Y." (Cancel is focused). Only then is it filled, with crossSite:true (Hallow Keys 2.30 checks https and the page itself, never
//    signs in by itself and notes both sites in its Activity); the toast then offers "Also use this login on Y" (add-website "also").
//    Nothing is added to the login by itself.
//  - "⋯" (or right-click, the menu key, Shift+F10) on a login: Fill, Copy username, Copy password (the auto-clearing copy), Copy 2FA code
//    (when it has one), Show in Hallow Keys (Keys opens at that login), Not on this site (Hallow Keys 2.30 stops offering it here; Undo,
//    or Offer again in the login's details in Hallow Keys).
//  - "⋯" in the head: Generate password, Add a login for this site (opens Hallow Keys), Open Hallow Keys, Password settings.
// Still: the list is the browser's own window (the page can't read it), nothing goes into the page until you pick, the "Fills only on
// <host>" note, arrows / Enter / Esc. Nothing from Keys is logged or written; the query is sent only to Hallow Keys.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace HallowBrowser
{

    // ---- the rules (unit-tested)
    public static class KeysPick129
    {
        public const int NewKeysProto = 230, MaxQuery = 100;
        public const string ForThis = "For this site", Others = "Other logins", Hint = "Update Hallow Keys to 2.30 to search all logins";
        public const string NoResults = "No logins found", Busy = "Searching too fast - wait a moment";
        public static string ConfirmTitle(string savedFor, string pageHost) { return "This login is saved for " + (string.IsNullOrEmpty(savedFor) ? "another site" : savedFor) + ". Fill it on " + pageHost + "?"; }
        public static string ConfirmNote(string pageHost) { return "Only do this if you trust " + pageHost + "."; }
        public static string AlsoText(string pageHost) { return "Also use this login on " + pageHost; }
        public static string FillOn(string pageHost) { return "Fill it on " + pageHost; }
        public const string HttpsOnly = "Logins saved for another site are only filled on secure (https) pages.";
        // the query as typed: trimmed, at most 100 characters, no control characters
        public static string Clean(string q)
        {
            q = new string((q ?? "").Where(ch => !char.IsControl(ch)).ToArray()).Trim();
            return q.Length > MaxQuery ? q.Substring(0, MaxQuery) : q;
        }
        // older Keys: this site's logins filtered here - every word in the title, username or saved website
        public static List<KeysItem> LocalFilter(IEnumerable<KeysItem> items, string q)
        {
            var words = Clean(q).ToLowerInvariant().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            var all = (items ?? new KeysItem[0]).ToList(); if (words.Length == 0) return all;
            return all.Where(i => words.All(w => (i.Title ?? "").ToLowerInvariant().Contains(w) || (i.Username ?? "").ToLowerInvariant().Contains(w) || (i.Matched ?? "").ToLowerInvariant().Contains(w) || (i.Site ?? "").ToLowerInvariant().Contains(w))).ToList();
        }
        // Keys 2.30's answer: the ones it offers on this page, then the rest (each in Keys' order)
        public static Tuple<List<KeysItem>, List<KeysItem>> Split(IEnumerable<KeysItem> items)
        {
            var all = (items ?? new KeysItem[0]).ToList();
            return Tuple.Create(all.Where(i => i.ForPage).ToList(), all.Where(i => !i.ForPage).ToList());
        }
        // a login's "⋯" menu: what it offers (newKeys = Hallow Keys 2.30 or newer)
        public static List<string> MenuFor(KeysItem it, bool forPage, bool newKeys)
        {
            var m = new List<string> { "fill", "copy-user", "copy-pw" };
            if (it != null && it.Totp) m.Add("copy-2fa");
            m.Add("show");
            if (forPage && newKeys) m.Add("not-here");
            return m;
        }
        public static string Label(string action, KeysItem it)
        {
            switch (action)
            {
                case "fill": return "Fill";
                case "copy-user": return "Copy username";
                case "copy-pw": return "Copy password";
                case "copy-2fa": return "Copy 2FA code";
                case "show": return "Show in Hallow Keys";
                case "not-here": return "Not on this site";
                case "gen": return "Generate password";
                case "add": return "Add a login for this site";
                case "open": return "Open Hallow Keys";
                case "settings": return "Password settings";
            }
            return action;
        }
        public static string IconOf(string action)
        {
            switch (action)
            {
                case "fill": return "key"; case "copy-user": return "user"; case "copy-pw": return "copy"; case "copy-2fa": return "shield-halved";
                case "show": return "up-right-from-square"; case "not-here": return "eye-slash"; case "gen": return "lock"; case "add": return "plus";
                case "open": return "key"; case "settings": return "gear";
            }
            return "key";
        }
        public static readonly string[] Options = { "gen", "add", "open", "settings" };
        // the folder's colour for the letter tile: "#RRGGBB" from Keys, else null (the site's own colour)
        public static string Tint(KeysItem it)
        {
            var c = it == null ? null : (it.FolderColor ?? "").Trim();
            if (string.IsNullOrEmpty(c) || c.Length != 7 || c[0] != '#') return null;
            for (int i = 1; i < 7; i++) if (!Uri.IsHexDigit(c[i])) return null;
            return c.ToUpperInvariant();
        }
        // the address whose icon a row shows: its main website (Keys 2.30), else the website Keys matched, else none (a letter from the title)
        public static string IconUrl(KeysItem it)
        {
            if (it == null) return null;
            var h = !string.IsNullOrWhiteSpace(it.Site) ? it.Site.Trim() : !string.IsNullOrWhiteSpace(it.Matched) ? it.Matched.Trim() : null;
            if (h == null || h.IndexOf(' ') >= 0 || h.IndexOf('/') >= 0) return null;
            return "https://" + h.ToLowerInvariant() + "/";
        }
        // where a login is saved (for the question): its main website, else its title
        public static string SavedFor(KeysItem it) { return it == null ? "" : !string.IsNullOrWhiteSpace(it.Site) ? it.Site.Trim() : (it.Title ?? ""); }
        // Keys' "search" answer -> the logins (never a secret: only these fields are read)
        public static List<KeysItem> Items(Dictionary<string, object> r)
        {
            var l = new List<KeysItem>(); object items;
            if (r == null || !r.TryGetValue("items", out items)) return l;
            foreach (var o in (items as System.Collections.IEnumerable) ?? new object[0]) { var d = o as Dictionary<string, object>; if (d != null) l.Add(KeysLink.ItemOf(d)); }
            return l;
        }
    }

    public class KfSearch { public string State = "none", Msg; public bool More; public List<KeysItem> Items = new List<KeysItem>(); }   // State: ok / off / locked / busy / none / refused

    public static partial class KeysLink
    {
        // one login row from Keys: id, title, username, has-2FA, the matched website (2.25+), the main website, whether it's for the page
        // and the folder's look (2.30) - only these fields are ever read
        public static KeysItem ItemOf(Dictionary<string, object> d)
        {
            object o; var fp = !(d.TryGetValue("forPage", out o) && o is bool && !(bool)o);
            return new KeysItem { Id = S(d, "id"), Title = S(d, "title"), Username = S(d, "username"), Totp = B(d, "totp"), Matched = S(d, "matched"), Site = S(d, "site"),
                FolderColor = S(d, "folderColor").Length > 0 ? S(d, "folderColor") : null, FolderIcon = S(d, "folderIcon").Length > 0 ? S(d, "folderIcon") : null, ForPage = fp,
                Icon = KeysIcon130.Clean(S(d, "icon")), IconKind = KeysIcon130.Kind(S(d, "iconKind")), Origin = S(d, "origin") };   // 1.30 (Keys130.cs)
        }
        // Hallow Keys' protocol ("status" proto: 230 = 2.30); 0 = older or not running. Kept 30 seconds.
        static int protoSeen; static DateTime protoAt = DateTime.MinValue;
        public static int Proto()
        {
            if ((DateTime.Now - protoAt).TotalSeconds < 30) return protoSeen;
            var r = Ask(new Dictionary<string, object> { { "type", "status" } }, 2000);
            if (r == null) return 0;
            int p; object o; protoSeen = r.TryGetValue("proto", out o) && o != null && int.TryParse(Convert.ToString(o, CultureInfo.InvariantCulture), out p) ? p : 0;
            protoAt = DateTime.Now; return protoSeen;
        }
        public static void ForgetProto() { protoAt = DateTime.MinValue; }
        public static KfSearch Search(string pageUrl, string q)
        {
            var a = new KfSearch();
            if (!Omni.IsWeb(pageUrl)) { a.State = "refused"; return a; }
            var r = Ask(new Dictionary<string, object> { { "type", "search" }, { "url", pageUrl }, { "q", KeysPick129.Clean(q) }, { "icons", true } });   // 1.30: + icons
            if (r == null) return a;
            if (B(r, "locked")) { a.State = "locked"; return a; }
            if (B(r, "busy")) { a.State = "busy"; a.Msg = S(r, "msg"); return a; }
            if (!B(r, "ok")) { a.State = "refused"; a.Msg = S(r, "msg"); return a; }
            if (B(r, "off")) { a.State = "off"; a.Msg = S(r, "msg"); return a; }
            a.State = "ok"; a.More = B(r, "more"); a.Items = KeysPick129.Items(r); r.Clear();
            return a;
        }
        // a fill / copy of a login saved for ANOTHER site (after you said yes): crossSite, and this is the page itself
        public static Dictionary<string, object> AskFill(string pageUrl, string id, bool cross, string purpose = null)
        {
            var q = new Dictionary<string, object> { { "type", "fill" }, { "url", pageUrl }, { "id", id } };
            if (cross) { q["crossSite"] = true; q["top"] = true; }
            if (purpose != null) q["purpose"] = purpose;
            return Ask(q);
        }
        public static Dictionary<string, object> AskTotp(string pageUrl, string id, string sameSiteAs, bool cross, string purpose = null)
        {
            var q = new Dictionary<string, object> { { "type", "totp" }, { "url", pageUrl }, { "id", id } };
            if (!string.IsNullOrEmpty(sameSiteAs)) q["sameSiteAs"] = sameSiteAs;
            if (cross) { q["crossSite"] = true; q["top"] = true; }
            if (purpose != null) q["purpose"] = purpose;
            return Ask(q);
        }
        public static Dictionary<string, object> NotHere(string pageUrl, string id, bool on) { return Ask(new Dictionary<string, object> { { "type", "not-here" }, { "url", pageUrl }, { "id", id }, { "on", on } }); }
        public static Dictionary<string, object> AlsoSite(string pageUrl, string id) { return Ask(new Dictionary<string, object> { { "type", "add-website" }, { "url", pageUrl }, { "id", id }, { "top", true }, { "action", "also" } }); }
        // "Show in Hallow Keys": a running Keys opens at that login (2.30; older ones just open); not running: started (only on a click)
        public static string OpenItem(string id)
        {
            if (RunningSoon()) { var r = Ask(new Dictionary<string, object> { { "type", "open" }, { "id", id } }, 3000); return r == null ? "Hallow Keys didn't answer" : null; }
            return StartKeys();
        }
    }

    public partial class BrowserWindow
    {
        public static int KfSearches, KfCrossFills, KfAlsoAdds, KfNotHeres, KfMenus, KfOpenItems; public static string Kf129Last;   // tests (never a value)
        DispatcherTimer kfQueryTimer;

        // ---- the list's head: the label, then (logins) the search icon and "⋯"; in a menu / the question: back and its title
        public static FrameworkElement KfHead129(KfState st)
        {
            if (!st.Searchable)
            {
                var head = Ui.Row(Ui.Icon("key", 11, "AccentBrush"), Ui.Label(st.Head ?? "Hallow Keys")); head.Margin = new Thickness(10, 6, 10, 4);
                ((FrameworkElement)head.Children[0]).Margin = new Thickness(0, 0, 7, 8);
                return head;
            }
            var g = new Grid { Margin = new Thickness(6, 2, 4, 4), Tag = "head" };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Func<string, string, Action, Button> tool = (icon, tip, go) =>
            {
                var b = Ui.Tool(icon, tip, go, 12); b.Padding = new Thickness(6, 4, 6, 4); b.VerticalAlignment = VerticalAlignment.Center; b.Focusable = st.View != "list" || st.Searching;
                System.Windows.Automation.AutomationProperties.SetName(b, tip); return b;
            };
            if (st.View != "list")
            {
                var back = tool("chevron-left", "Back to the list (Esc)", () => { if (st.OnBack != null) st.OnBack(); }); back.Tag = "back"; g.Children.Add(back);
                var t = Ui.T(st.Head ?? "", 12, true, "Text"); t.TextTrimming = TextTrimming.CharacterEllipsis; t.TextWrapping = TextWrapping.NoWrap; t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(4, 0, 6, 0);
                Grid.SetColumn(t, 1); Grid.SetColumnSpan(t, 3); g.Children.Add(t);
                return g;
            }
            var key = Ui.Icon("key", 11, "AccentBrush"); key.Margin = new Thickness(4, 0, 7, 0); g.Children.Add(key);
            if (st.Searching)
            {
                var box = new TextBox { Style = Ui.S("Field"), Height = 26, Text = st.Query ?? "", MaxLength = KeysPick129.MaxQuery, VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(6, 2, 6, 2), Margin = new Thickness(0, 0, 4, 0) };
                // 1.30: no Tag - the Field style shows a Tag as its own placeholder, so 1.29's Tag "search" drew "search" over "Search logins"
                System.Windows.Automation.AutomationProperties.SetName(box, "Search Hallow Keys");
                var ph = Ui.Muted(st.NoLogins ? KeysPick1292.SearchAll : "Search logins", 11.5); ph.IsHitTestVisible = false; ph.Margin = new Thickness(9, 0, 0, 0); ph.VerticalAlignment = VerticalAlignment.Center; ph.Tag = "placeholder";   // 1.29.2: "Search your logins" on a page with no logins for it
                ph.Visibility = string.IsNullOrEmpty(box.Text) ? Visibility.Visible : Visibility.Collapsed;
                box.TextChanged += (a, b) => { ph.Visibility = box.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; if (st.OnQuery != null) st.OnQuery(box.Text); };
                box.PreviewKeyDown += (a, e) =>
                {
                    if (e.Key == Key.Enter) { e.Handled = true; var i = st.Rows.FindIndex(r => r.Go != null && r.Kind != "section" && r.Kind != "text"); if (i >= 0 && st.Pick != null) st.Pick(i); }
                };
                st.SearchBox = box;
                var bx = new Grid(); bx.Children.Add(box); bx.Children.Add(ph); Grid.SetColumn(bx, 1); g.Children.Add(bx);
            }
            else
            {
                var l = Ui.Label(st.Head ?? "Hallow Keys"); l.Margin = new Thickness(0); l.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(l, 1); g.Children.Add(l);
            }
            var s = tool("magnifying-glass", st.Searching ? "Search (type to search)" : "Search all your logins (or just start typing)", () => { if (st.OnSearchOpen != null) st.OnSearchOpen(); }); s.Tag = "search-tool"; Grid.SetColumn(s, 2); g.Children.Add(s);
            var m = tool("ellipsis-vertical", "Options", () => { if (st.OnOptions != null) st.OnOptions(); }); m.Tag = "options"; Grid.SetColumn(m, 3); g.Children.Add(m);
            return g;
        }
        // a login row's picture: the site's icon or logo; else a letter tile in the folder's colour (else the site's own colour)
        // 1.30 (Keys130.cs): the browser's favicon cache (origin with its port, main website, matched website, this page) -> Keys' site
        // icon -> the browser's logo -> Keys' logo -> the letter
        public static FrameworkElement KfTile129(KfRow r, double size = 16, string pageUrl = null)
        {
            var url = KeysPick129.IconUrl(r.Item); var tint = KeysPick129.Tint(r.Item);
            FrameworkElement e; string at; var pick = KeysIcon130.Pick(r.Item, pageUrl, out at);
            if (pick == "favicon" || pick.StartsWith("brand:")) e = SiteIcons.Element(at, size);
            else if (pick == "keys-site" || pick == "keys-logo")
            {
                var im = new Image { Source = KeysIcon130.Image(r.Item.Icon), Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center, Tag = pick, SnapsToDevicePixels = true };
                RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); e = im;
            }
            else
            {
                e = SiteIcons.LetterTile(url ?? "https://x.invalid/", size);
                var bd = e as Border; var tb = bd == null ? null : bd.Child as TextBlock;
                if (tb != null && url == null) tb.Text = NewTabData.Letter("", r.Item == null ? "?" : (r.Item.Title ?? "?").Trim().Length > 0 ? r.Item.Title.Trim() : "?");
                if (bd != null && tint != null) { try { var br = new SolidColorBrush((Color)ColorConverter.ConvertFromString(tint)); br.Freeze(); bd.Background = br; bd.Tag = "letter-folder"; } catch { } }
            }
            e.VerticalAlignment = VerticalAlignment.Top; e.HorizontalAlignment = HorizontalAlignment.Left; e.Margin = new Thickness(0, 2, 0, 0);
            return e;
        }

        // ---- wiring (KfShow): the head's buttons, the row menus, back
        void Kf129Wire(KfState st)
        {
            if (!st.Searchable) return;
            st.OnSearchOpen = () => { if (Kf != st) return; if (!st.Searching) { st.Searching = true; KfRedraw(st, false); } KfFocusSearch(st); };
            st.OnQuery = q => { if (Kf != st) return; st.Query = q; KfQueryLater(st); };
            st.OnOptions = () => KfOptions129(st);
            st.OnMenu = i => { var _ = KfMenu129(st, i); };
            st.OnBack = () => KfBack129(st);
        }
        void KfFocusSearch(KfState st)
        {
            var b = st.SearchBox; if (b == null) return;
            Dispatcher.BeginInvoke(new Action(() => { if (Kf == st && b.IsVisible) { Keyboard.Focus(b); b.CaretIndex = b.Text.Length; } }), DispatcherPriority.Input);
        }
        // redraw the open list: everything (another view) or only the rows (search results), and the click guard starts again
        public void KfRedraw(KfState st, bool rowsOnly)
        {
            var sp = st.Panel; if (sp == null) return;
            if (rowsOnly && sp.Children.Count > 0) { while (sp.Children.Count > 1) sp.Children.RemoveAt(1); KfRows(sp, st, st.Pick); }
            else { sp.Children.Clear(); sp.Children.Add(KfHead129(st)); KfRows(sp, st, st.Pick); }
            st.ShownAt = DateTime.Now;
            if (Kf == st) KfPlace();
        }
        void KfFocusFirst(KfState st)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (Kf != st || st.Panel == null || kfPop == null || !kfPop.IsOpen) return;
                var b = st.Panel.Children.OfType<Button>().FirstOrDefault(); if (b != null) Keyboard.Focus(b);
            }), DispatcherPriority.Input);
        }
        // type-to-search: a letter typed while you're in the list (not in the page) opens the box with it
        void KfTypeToSearch(KfState st, TextCompositionEventArgs e)
        {
            if (KfListTyped1292(st, e.Text, Keyboard.FocusedElement is TextBox)) e.Handled = true;   // 1.29.2: the rule (Keys1292.cs) - a leading space still presses the row
        }
        // the keys only the 1.29 list knows: Esc (back / clear / close), the menu key and Shift+F10 (the row's menu)
        bool KfKey129(KfState st, KeyEventArgs e)
        {
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key == Key.Escape)
            {
                if (st.View != "list") { KfBack129(st); return true; }
                if (st.Searching && st.NoLogins && KeysPick129.Clean(st.Query).Length == 0) return false;   // 1.29.2: nothing typed on a page with no logins - Esc closes
                if (st.Searching) { st.Searching = st.NoLogins && st.NoLoginsSearch; st.Query = ""; st.Rows = st.BaseRows.ToList(); st.ListRows = st.Rows; st.Hint = null; KfRedraw(st, false); if (st.Searching) KfFocusSearch(st); else KfFocusFirst(st); return true; }
                return false;
            }
            if (key == Key.Apps || (key == Key.F10 && (Keyboard.Modifiers & ModifierKeys.Shift) != 0))
            {
                var b = st.Panel == null ? null : st.Panel.Children.OfType<Button>().FirstOrDefault(x => x.IsKeyboardFocusWithin);
                if (b != null && b.CommandParameter is int && st.OnMenu != null) { st.OnMenu((int)b.CommandParameter); return true; }
            }
            return false;
        }

        // ---- search
        void KfQueryLater(KfState st)
        {
            if (kfQueryTimer == null) { kfQueryTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) }; kfQueryTimer.Tick += (a, b) => { kfQueryTimer.Stop(); var k = Kf; if (k != null && k.Searchable) { var _ = KfSearchNow(k, k.Query); } }; }
            kfQueryTimer.Stop(); kfQueryTimer.Start();
        }
        public async Task<string> KfSearchNow(KfState st, string q)
        {
            q = KeysPick129.Clean(q); st.Query = q;
            if (st.View != "list") { st.View = "list"; st.Head = st.ListHead; }
            if (q.Length == 0) { st.Rows = st.BaseRows.ToList(); st.ListRows = st.Rows; st.Hint = null; KfRedraw(st, false); Kf129Last = "search: cleared"; return Kf129Last; }
            var url = st.Url;
            var proto = await Task.Run(() => KeysLink.Proto());
            if (Kf != st || st.Query != q) return "superseded";
            var rows = new List<KfRow>(); string hint = null;
            if (proto >= KeysPick129.NewKeysProto)
            {
                KfSearches++;
                var r = await Task.Run(() => KeysLink.Search(url, q));
                if (Kf != st || st.Query != q) return "superseded";
                if (r.State == "ok")
                {
                    var sp = KeysPick129.Split(r.Items);
                    if (sp.Item1.Count > 0) { rows.Add(new KfRow { Kind = "section", Title = KeysPick129.ForThis }); foreach (var it in sp.Item1) rows.Add(KfLoginRow129(st, it, false)); }
                    if (sp.Item2.Count > 0) { rows.Add(new KfRow { Kind = "section", Title = KeysPick129.Others }); foreach (var it in sp.Item2) rows.Add(KfLoginRow129(st, it, true)); }
                    if (rows.Count == 0) hint = KeysPick129.NoResults; else if (r.More) hint = "More logins match - type more to narrow it down.";
                    Kf129Last = "search: keys " + sp.Item1.Count + "+" + sp.Item2.Count;
                }
                else { hint = r.State == "busy" ? KeysPick129.Busy : r.State == "locked" ? "Hallow Keys is locked - unlock it to search." : (r.Msg ?? "Hallow Keys didn't answer.").TrimEnd('.') + "."; Kf129Last = "search: " + r.State; }
            }
            else
            {
                foreach (var it in KeysPick129.LocalFilter(st.Logins, q)) rows.Add(KfLoginRow129(st, it, false));
                hint = (rows.Count == 0 ? KeysPick129.NoResults + ". " : "") + KeysPick129.Hint + ".";
                Kf129Last = "search: local " + rows.Count;
            }
            st.Rows = rows; st.ListRows = rows; st.Hint = hint;
            KfRedraw(st, st.Searching);
            return Kf129Last;
        }
        // a login row: for this site = fill; another site's = the question first
        KfRow KfLoginRow129(KfState st, KeysItem it, bool other)
        {
            var item = it;
            var row = new KfRow { Icon = "key", Title = it.Username.Length > 0 ? it.Username : "(no username)", Sub = other ? it.Title + (it.Site.Length > 0 && !string.Equals(it.Site, it.Title, StringComparison.OrdinalIgnoreCase) ? " - " + it.Site : "") : KeysLink.SavedFor(it), Kind = other ? "other" : "login", Item = item, Other = other, Menu = true };
            if (other) { row.Stay = true; row.Go = () => KfAsk129(st, item); }
            else row.Go = () => KfFillLogin(st.Fst, item, false);
            return row;
        }

        // ---- another site's login: the question in the list, Cancel focused
        // 1.29.2: what = fill / copy-pw / copy-2fa - the two copies of another site's login ask the same way (Keys1292.cs)
        Task<string> KfAsk129(KfState st, KeysItem item, string what = "fill")
        {
            var host = Omni.HostOf(st.Url) ?? "this site";
            if (!KeysFill.IsHttps(st.Url)) { KfBack129(st); Toast(KeysPick1292.HttpsOnly(what), 6); return Task.FromResult(KeysPick1292.HttpsOnly(what)); }
            Func<Task<string>> yes;
            if (what == "copy-pw") yes = async () => { await CopyLoginPassword(st.Tab, st.Origin, item, true); return null; };
            else if (what == "copy-2fa") yes = () => KfCopyTotp129(st, item, true);
            else yes = () => KfFillLogin(st.Fst, item, false, true);
            st.View = "confirm"; st.Pending = item; st.Head = KeysPick1292.AskHead(what); KfAsks++;
            st.Rows = new List<KfRow> {
                new KfRow { Kind = "text", Title = KeysPick1292.AskTitle(what, KeysPick129.SavedFor(item), host), Sub = KeysPick129.ConfirmNote(host), Item = item },
                new KfRow { Kind = "cancel", Icon = "xmark", Title = "Cancel", Stay = true, Go = () => { KfBack129(st); return Task.FromResult<string>(null); } },
                new KfRow { Kind = "confirm", Icon = what == "fill" ? "key" : KeysPick129.IconOf(what), Title = KeysPick1292.YesLabel(what, host), Sub = null, Accent = true, Item = item, Go = yes } };
            KfRedraw(st, false); KfFocusFirst(st);
            Kf129Last = what == "fill" ? "confirm: " + host : "confirm " + what + ": " + host;
            return Task.FromResult<string>(null);
        }
        void KfBack129(KfState st)
        {
            if (Kf != st) return;
            st.View = "list"; st.Pending = null; st.Head = st.ListHead; st.Rows = (st.ListRows ?? st.BaseRows).ToList();
            KfRedraw(st, false);
            if (st.Searching) KfFocusSearch(st); else KfFocusFirst(st);
        }

        // ---- a login's "⋯" menu
        public async Task<string> KfMenu129(KfState st, int i)
        {
            if (Kf != st || st.View != "list" || i < 0 || i >= st.Rows.Count) return "no row";
            var row = st.Rows[i]; if (row.Item == null || !row.Menu) return "no menu";
            var item = row.Item; var other = row.Other;
            var newKeys = await Task.Run(() => KeysLink.Proto()) >= KeysPick129.NewKeysProto;
            if (Kf != st || st.View != "list") return "closed";
            KfMenus++;
            var rows = new List<KfRow>();
            foreach (var a in KeysPick129.MenuFor(item, !other, newKeys))
            {
                var act = a; var r = new KfRow { Kind = "act-" + a, Icon = KeysPick129.IconOf(a), Title = KeysPick129.Label(a, item), Item = item };
                switch (act)
                {
                    case "fill": if (other) { r.Stay = true; r.Go = () => KfAsk129(st, item); } else r.Go = () => KfFillLogin(st.Fst, item, false); break;
                    case "copy-user": r.Go = () => Task.FromResult(KfCopyUser129(item)); break;
                    case "copy-pw": if (other) { r.Stay = true; r.Go = () => KfAsk129(st, item, "copy-pw"); } else r.Go = async () => { await CopyLoginPassword(st.Tab, st.Origin, item, false); return null; }; break;   // 1.29.2: another site's asks first
                    case "copy-2fa": if (other) { r.Stay = true; r.Go = () => KfAsk129(st, item, "copy-2fa"); } else r.Go = () => KfCopyTotp129(st, item, false); break;
                    case "show": r.Go = () => KfShowInKeys129(item); break;
                    case "not-here": r.Sub = "Hallow Keys stops offering it on " + (KfSite(st.Url) ?? "this site"); r.Go = () => KfNotHere129(st, item); break;
                }
                rows.Add(r);
            }
            st.View = "menu"; st.Head = item.Username.Length > 0 ? item.Username : item.Title; st.Rows = rows;
            KfRedraw(st, false); KfFocusFirst(st);
            Kf129Last = "menu: " + string.Join(",", rows.Select(x => x.Kind.Substring(4)));
            return Kf129Last;
        }
        static string KfSite(string url) { var h = Omni.HostOf(url); return h == null ? null : KeysFill.Registrable(h) ?? h; }
        public string KfCopyUser129(KeysItem item)
        {
            var u = item.Username ?? ""; if (u.Length == 0) return "This login has no username.";
            if (BrowserSettings.TestDir != null) LastCopiedNote = "username (" + u.Length + " characters)";
            else { try { Clipboard.SetText(u); } catch { return "Couldn't copy the username."; } }
            return "Username copied.";
        }
        async Task<string> KfCopyTotp129(KfState st, KeysItem item, bool cross)
        {
            var t = st.Tab; Func<string> cur = () => t.Core != null ? t.Core.Source : t.Url;
            var why = KeysLink.WhyNotFill(true, st.Origin, cur(), S.KeysOn); if (why != null) return "Not copied: " + why + ".";
            var url = cur();
            var r = await Task.Run(() => KeysLink.AskTotp(url, item.Id, null, cross, "copy"));
            if (!KeysLink.IsOk(r)) { var m = KeysLink.WhyNot(r, "2FA code"); if (r != null) r.Clear(); return m; }
            var code = KeysLink.Get(r, "totp"); r.Clear();
            if (code.Length == 0) return "This login has no 2FA code.";
            CopySecret(code, "2FA code (" + code.Length + " digits)"); code = null;
            return "2FA code copied - it's cleared from the clipboard in 30 seconds.";
        }
        async Task<string> KfShowInKeys129(KeysItem item)
        {
            KfOpenItems++;
            var why = await Task.Run(() => KeysLink.OpenItem(item.Id));
            return why == null ? "Opening Hallow Keys at " + (item.Username.Length > 0 ? item.Username : item.Title) + "." : why.TrimEnd('.') + ".";
        }
        async Task<string> KfNotHere129(KfState st, KeysItem item)
        {
            var url = st.Url; var t = st.Tab;
            var r = await Task.Run(() => KeysLink.NotHere(url, item.Id, true));
            if (!KeysLink.IsOk(r)) { var m = KeysLink.WhyNot(r, "Login"); if (r != null) r.Clear(); return m; }
            var site = KeysLink.Get(r, "site"); r.Clear(); KfNotHeres++;
            var who = item.Username.Length > 0 ? item.Username : item.Title;
            if (t == Active)
                ToastWith("\"" + who + "\" won't be offered on " + site + " any more.", 10, Tuple.Create("Undo", "rotate-left", (Action)(() =>
                {
                    Task.Run(() => KeysLink.NotHere(url, item.Id, false)).ContinueWith(x => Dispatcher.BeginInvoke(new Action(() => { var ok = KeysLink.IsOk(x.Result); Toast(ok ? "\"" + who + "\" is offered on " + site + " again." : KeysLink.WhyNot(x.Result, "Login"), 5); if (ok) KfNotHeres--; })));
                })));
            return null;
        }

        // ---- the head's "⋯"
        void KfOptions129(KfState st)
        {
            if (Kf != st) return;
            var rows = new List<KfRow>();
            foreach (var a in KeysPick129.Options)
            {
                var r = new KfRow { Kind = "opt-" + a, Icon = KeysPick129.IconOf(a), Title = KeysPick129.Label(a, null) };
                KfOptGo129(st, r, a);
                rows.Add(r);
            }
            st.View = "options"; st.Head = "Hallow Keys"; st.Rows = rows;
            KfRedraw(st, false); KfFocusFirst(st);
            Kf129Last = "options: " + string.Join(",", KeysPick129.Options);
        }
        // an option row's action (1.29.2: also the rows of a login page with no logins for it)
        void KfOptGo129(KfState st, KfRow r, string a)
        {
            switch (a)
            {
                case "gen": r.Sub = "Copied, cleared from the clipboard in 30 seconds"; r.Go = () => KfGenCopy129(st); break;
                case "add": r.Sub = "Opens Hallow Keys"; r.Go = async () => { var w = await Task.Run(() => KeysLink.StartKeys()); return w == null ? "Opening Hallow Keys - add the login for " + (Omni.HostOf(st.Url) ?? "this site") + " there." : w.TrimEnd('.') + "."; }; break;
                case "open": r.Go = async () => { var w = await Task.Run(() => KeysLink.StartKeys()); return w == null ? "Opening Hallow Keys." : w.TrimEnd('.') + "."; }; break;
                case "settings": r.Go = () => { OpenSettingsAt("Passwords"); return Task.FromResult<string>(null); }; break;
            }
        }
        async Task<string> KfGenCopy129(KfState st)
        {
            var t = st.Tab; var url = st.Url;
            var g = await GenFor127(t, url);
            var pw = g.Password; if (string.IsNullOrEmpty(pw)) return "Couldn't make a password.";
            CopySecret(pw, "password (" + pw.Length + " characters)"); GenRemember(t, pw); pw = null;
            return "A strong password is copied (" + (g.From == "keys" ? "from Hallow Keys, with your generator settings" : "made on this PC") + ") - it's cleared from the clipboard in 30 seconds.";
        }

        // ---- after a fill of another site's login: "Also use this login on <host>" (only when you click it)
        void KfAlsoOffer129(Tab t, string url, KeysItem item, string done)
        {
            if (t != Active) return;
            var host = Omni.HostOf(url) ?? "this site";
            ToastWith(done + " " + KeysPick129.AlsoText(host) + "?", 15, Tuple.Create(KeysPick129.AlsoText(host), "plus", (Action)(() => { var _ = KfAlso129(t, url, item); })));
        }
        public async Task<string> KfAlso129(Tab t, string url, KeysItem item)
        {
            var r = await Task.Run(() => KeysLink.AlsoSite(url, item.Id));
            string msg;
            if (!KeysLink.IsOk(r)) msg = KeysLink.WhyNot(r, "Login");
            else { var st = KeysLink.Get(r, "state"); var site = KeysLink.Get(r, "site"); if (st == "added") KfAlsoAdds++; msg = st == "added" ? "Added " + site + " to \"" + item.Title + "\" in Hallow Keys." : "\"" + item.Title + "\" already has " + site + "."; }
            if (r != null) r.Clear();
            Kf129Last = "also: " + msg;
            if (t == Active) Toast(msg, 6);
            return msg;
        }

        // ---- --snap: the 1.29 list on a made-up sign-in page (made-up names and sites; nothing contacted)
        public void SnapKf129(string what)
        {
            var t = Active; t.Url = "https://play.example/sign-in"; UpdateBar();
            var light = Look.IsLight;
            var page = new Grid { Tag = "mock" }; Grid.SetColumnSpan(page, 3);
            page.Background = new SolidColorBrush(light ? Color.FromRgb(0xF4, 0xF5, 0xF7) : Color.FromRgb(0x18, 0x1A, 0x20));
            var fg = new SolidColorBrush(light ? Color.FromRgb(0x22, 0x22, 0x22) : Color.FromRgb(0xE8, 0xEA, 0xF0));
            var line = new SolidColorBrush(light ? Color.FromRgb(0x9A, 0xA0, 0xAA) : Color.FromRgb(0x4A, 0x50, 0x5C));
            var col = new StackPanel { Width = 340, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 60, 0, 0) };
            col.Children.Add(new TextBlock { Text = "Sign in to Play", Foreground = fg, FontSize = 22, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) });
            col.Children.Add(new TextBlock { Text = "Email", Foreground = fg, FontSize = 13, Margin = new Thickness(0, 12, 0, 4) });
            col.Children.Add(new Border { Height = 34, CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1), BorderBrush = line, Background = new SolidColorBrush(light ? Colors.White : Color.FromRgb(0x22, 0x25, 0x2C)) });
            page.Children.Add(col); content.Children.Add(page);
            var st = new KfState { Tab = t, Origin = "https://play.example", Url = t.Url, Kind = "login", Msg = new KfMsg { E = "focus", W = 340, H = 34 }, Head = "Hallow Keys", ListHead = "Hallow Keys", Searchable = true };
            Func<Task<string>> none = () => Task.FromResult("");
            var a = new KeysItem { Id = "a", Title = "Play", Username = "player@example.com", Site = "play.example", Matched = "play.example", Totp = true };
            var b = new KeysItem { Id = "b", Title = "Play (alt)", Username = "alt.player@example.com", Site = "play.example", Matched = "play.example", FolderColor = "#7C3AED" };
            var c = new KeysItem { Id = "c", Title = "Hallow Forum", Username = "player@example.com", Site = "hallow.example", ForPage = false };
            var d = new KeysItem { Id = "d", Title = "Loadouts", Username = "player.one", Site = "loadouts.example", ForPage = false, FolderColor = "#059669" };
            var e = new KeysItem { Id = "e", Title = "Old play account", Username = "player2018@example.com", Site = "", ForPage = false, FolderColor = "#DB2777" };
            Func<KeysItem, bool, KfRow> row = (it, other) => new KfRow { Icon = "key", Title = it.Username, Sub = other ? it.Title + (it.Site.Length > 0 ? " - " + it.Site : "") : it.Title, Kind = other ? "other" : "login", Item = it, Other = other, Menu = true, Go = none };
            st.Note = "Fills only on play.example, only when you pick one.";
            switch (what)
            {
                case "search":
                    st.Searching = true; st.Query = "pla";
                    st.Rows.Add(new KfRow { Kind = "section", Title = KeysPick129.ForThis }); st.Rows.Add(row(a, false)); st.Rows.Add(row(b, false));
                    st.Rows.Add(new KfRow { Kind = "section", Title = KeysPick129.Others }); st.Rows.Add(row(c, true)); st.Rows.Add(row(d, true)); st.Rows.Add(row(e, true));
                    break;
                case "old":
                    st.Searching = true; st.Query = "alt"; st.Rows.Add(row(b, false)); st.Hint = KeysPick129.Hint + ".";
                    break;
                case "confirm":
                    st.View = "confirm"; st.Head = "Fill a login from another site?";
                    st.Rows.Add(new KfRow { Kind = "text", Title = KeysPick129.ConfirmTitle("hallow.example", "play.example"), Sub = KeysPick129.ConfirmNote("play.example"), Item = c });
                    st.Rows.Add(new KfRow { Kind = "cancel", Icon = "xmark", Title = "Cancel", Go = none });
                    st.Rows.Add(new KfRow { Kind = "confirm", Icon = "key", Title = KeysPick129.FillOn("play.example"), Accent = true, Go = none });
                    break;
                case "menu":
                    st.View = "menu"; st.Head = a.Username;
                    foreach (var x in KeysPick129.MenuFor(a, true, true)) st.Rows.Add(new KfRow { Kind = "act-" + x, Icon = KeysPick129.IconOf(x), Title = KeysPick129.Label(x, a), Sub = x == "not-here" ? "Hallow Keys stops offering it on play.example" : null, Go = none });
                    break;
                case "options":
                    st.View = "options";
                    foreach (var x in KeysPick129.Options) st.Rows.Add(new KfRow { Kind = "opt-" + x, Icon = KeysPick129.IconOf(x), Title = KeysPick129.Label(x, null), Sub = x == "gen" ? "Copied, cleared from the clipboard in 30 seconds" : x == "add" ? "Opens Hallow Keys" : null, Go = none });
                    break;
                case "empty": case "empty-old": case "typed": case "askcopy": SnapKf1292(st, what); break;   // 1.29.2
                case "icons130": SnapKf130(st, row); break;   // 1.30: each kind of picture
                default:   // the list: site icons, a folder-tinted letter, the 2FA row keeps its shield
                    st.Rows.Add(row(a, false)); st.Rows.Add(row(b, false));
                    var nofav = new KeysItem { Id = "f", Title = "Guild Hall", Username = "family@example.com", Site = "guildhall.example", Matched = "play.example", FolderColor = "#D97706" };
                    st.Rows.Add(row(nofav, false));
                    break;
            }
            var fl = Ui.Flyout(KfPanel(st, i => { }), 340);
            fl.HorizontalAlignment = HorizontalAlignment.Center; fl.VerticalAlignment = VerticalAlignment.Top; fl.Tag = "mock"; Grid.SetColumnSpan(fl, 3);
            fl.Margin = new Thickness(0, 60 + 38 + 31 + 34 + 4, 0, 0);
            content.Children.Add(fl);
        }
    }
}
