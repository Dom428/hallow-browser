// Hallow Browser 1.29.2 - the Hallow Keys list, three gaps closed:
//  - type to search: with the list open under a username / email box, what you type in that box filters the list (like Chrome and
//    NordPass): the list's search opens with the box's text and searches Hallow Keys (2.30: this site's logins, then other logins;
//    older: this site's logins). The letters stay in the page's box - the list never takes typing away from the page. Emptying the box
//    puts the list back. A password box never sends anything (keys-fill.js only posts a username / email box's text, and only for your
//    own typing - a fill's own events aren't trusted). In the list itself (after the down arrow) a letter opens the search with it as
//    in 1.29; a space there still presses the row you're on. Arrows / Enter / Esc / Tab are as before.
//  - a login page with NO logins for this site: the list still opens (only on what the page detection already calls a login box, and
//    only when Hallow Keys is running, unlocked and allows logins) with "No logins saved for <host>", the search box open ("Search your
//    logins" - a login saved under another site is found and asks first), and Generate password, Add a login for this site, Open
//    Hallow Keys. With an older Hallow Keys (no "search"): "Update Hallow Keys to 2.30 to search all logins" instead of the box.
//  - "Copy password" and "Copy 2FA code" in the "⋯" menu of a login saved for ANOTHER site ask first, like Fill: "This login is saved
//    for X. Copy its password on Y?" (Cancel focused); this site's logins copy at once, as before. The copy is the same auto-clearing one.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Web.WebView2.Core;

namespace HallowBrowser
{
    // ---- the rules (unit-tested)
    public static class KeysPick1292
    {
        public const string SearchAll = "Search your logins";
        public static string NoneFor(string host) { return "No logins saved for " + (string.IsNullOrEmpty(host) ? "this site" : host); }
        public static readonly string[] EmptyOptions = { "gen", "add", "open" };
        // a letter typed while the list itself has the keyboard: does it start / extend the search? (not in a text box, only the list
        // view, printable; a space before anything was typed is left to the row - Space presses it)
        public static bool ListTypeStarts(bool searchable, string view, bool inTextBox, string query, string text)
        {
            if (!searchable || view != "list" || inTextBox || string.IsNullOrEmpty(text)) return false;
            if (text.Any(ch => char.IsControl(ch))) return false;
            if (KeysPick129.Clean(query).Length == 0 && text.Trim().Length == 0) return false;
            return true;
        }
        // what the username box's text does to an open list: "" = nothing, "search" = search with it, "clear" = back to the list
        public static string PageTyped(bool searchable, string view, string kind, bool searching, string query, string typed)
        {
            if (!searchable || view != "list" || kind != "login") return "";
            var q = KeysPick129.Clean(typed);
            if (q == KeysPick129.Clean(query) && (q.Length > 0) == searching) return "";
            if (q.Length == 0) return searching && KeysPick129.Clean(query).Length > 0 ? "clear" : "";
            return "search";
        }
        // which picks of another site's login ask first (Fill, and the two copies that reveal a secret)
        public static bool Asks(string action, bool other) { return other && (action == "fill" || action == "copy-pw" || action == "copy-2fa"); }
        public static string AskHead(string what)
        {
            return what == "copy-pw" ? "Copy a password from another site?" : what == "copy-2fa" ? "Copy a 2FA code from another site?" : "Fill a login from another site?";
        }
        public static string AskTitle(string what, string savedFor, string pageHost)
        {
            if (what != "copy-pw" && what != "copy-2fa") return KeysPick129.ConfirmTitle(savedFor, pageHost);
            return "This login is saved for " + (string.IsNullOrEmpty(savedFor) ? "another site" : savedFor) + ". Copy its " + (what == "copy-pw" ? "password" : "2FA code") + " on " + pageHost + "?";
        }
        public static string YesLabel(string what, string pageHost) { return what == "copy-pw" ? "Copy the password" : what == "copy-2fa" ? "Copy the 2FA code" : KeysPick129.FillOn(pageHost); }
        public static string HttpsOnly(string what) { return what == "copy-pw" || what == "copy-2fa" ? "Logins saved for another site are only copied on secure (https) pages." : KeysPick129.HttpsOnly; }
        // the list for a login page without logins for it: the line, the options; older Keys: the update note
        public static List<KfRow> EmptyRows(string host, bool newKeys)
        {
            var l = new List<KfRow> { new KfRow { Kind = "section", Title = NoneFor(host) } };
            foreach (var a in EmptyOptions)
                l.Add(new KfRow { Kind = "opt-" + a, Icon = KeysPick129.IconOf(a), Title = KeysPick129.Label(a, null), Sub = a == "gen" ? "Copied, cleared from the clipboard in 30 seconds" : a == "add" ? "Opens Hallow Keys" : null });
            if (!newKeys) l.Add(new KfRow { Kind = "note", Title = KeysPick129.Hint + "." });
            return l;
        }
    }

    public partial class BrowserWindow
    {
        public static int KfPageTypes, KfListTypes, KfEmptyLists, KfAsks; public static string Kf1292Last;   // tests (never a value)

        // ---- typing in the page's username box with the list open (the page's "type"): the list's search follows the box
        void KfPageTyped1292(KfState st, string typed)
        {
            if (Kf != st) return;
            var act = KeysPick1292.PageTyped(st.Searchable, st.View, st.Kind, st.Searching, st.Query, typed);
            if (act == "") return;
            KfPageTypes++;
            if (act == "clear")
            {
                st.Query = ""; st.Searching = st.NoLogins && st.NoLoginsSearch;   // no logins here: the box stays
                st.Rows = st.BaseRows.ToList(); st.ListRows = st.Rows; st.Hint = null; KfRedraw(st, false);
                Kf1292Last = "page: cleared"; return;
            }
            var q = KeysPick129.Clean(typed);
            if (st.Searching && st.SearchBox != null) { st.Query = q; if (st.SearchBox.Text != q) st.SearchBox.Text = q; }   // the box's TextChanged searches (a moment later)
            else { st.Searching = true; st.Query = q; KfRedraw(st, false); }   // never focused: you keep typing in the page
            KfQueryLater(st);
            Kf1292Last = "page: search (" + q.Length + " characters)";
        }

        // ---- a letter typed while the list has the keyboard (1.29's type-to-search, through the rule)
        public bool KfListTyped1292(KfState st, string text, bool inTextBox)
        {
            if (st == null || !KeysPick1292.ListTypeStarts(st.Searchable, st.View, inTextBox, st.Query, text)) return false;
            KfListTypes++;
            st.Query = (st.Query ?? "") + text; st.Searching = true; KfRedraw(st, false); KfFocusSearch(st); KfQueryLater(st);
            Kf1292Last = "list: search";
            return true;
        }

        // ---- a login page with no logins for this site: the line, the search (Keys 2.30) or the update note, the options
        async Task<bool> KfNoLogins1292(KfState st, CoreWebView2 c, string origin)
        {
            var t = st.Tab;
            var proto = await Task.Run(() => KeysLink.Proto());
            string now; try { now = c.Source; } catch { now = null; }
            if (Kf != st || t.Core != c || Omni.Origin(now) != origin) return false;
            var newKeys = proto >= KeysPick129.NewKeysProto;
            st.NoLogins = true; st.NoLoginsSearch = newKeys; st.Searching = newKeys;
            st.Rows = KeysPick1292.EmptyRows(Omni.HostOf(st.Url), newKeys);
            foreach (var r in st.Rows) if (r.Kind.StartsWith("opt-")) KfOptGo129(st, r, r.Kind.Substring(4));
            st.BaseRows = st.Rows.ToList(); st.ListRows = st.Rows;
            KfEmptyLists++; Kf1292Last = "empty: " + (newKeys ? "search" : "old keys");
            return true;
        }

        // ---- --snap: the 1.29.2 lists (made-up names and sites; nothing contacted)
        static void SnapKf1292(KfState st, string what)
        {
            var c = new KeysItem { Id = "c", Title = "Hallow Forum", Username = "player@example.com", Site = "hallow.example", ForPage = false, Totp = true };
            switch (what)
            {
                case "empty":
                    st.NoLogins = true; st.NoLoginsSearch = true; st.Searching = true; st.Rows.AddRange(KeysPick1292.EmptyRows("play.example", true)); break;
                case "empty-old":
                    st.NoLogins = true; st.Rows.AddRange(KeysPick1292.EmptyRows("play.example", false)); break;
                case "typed":
                    st.Searching = true; st.Query = "player";
                    st.Rows.Add(new KfRow { Kind = "section", Title = KeysPick129.Others });
                    st.Rows.Add(new KfRow { Icon = "key", Title = c.Username, Sub = c.Title + " - " + c.Site, Kind = "other", Item = c, Other = true, Menu = true });
                    break;
                case "askcopy":
                    st.View = "confirm"; st.Head = KeysPick1292.AskHead("copy-pw");
                    st.Rows.Add(new KfRow { Kind = "text", Title = KeysPick1292.AskTitle("copy-pw", "hallow.example", "play.example"), Sub = KeysPick129.ConfirmNote("play.example"), Item = c });
                    st.Rows.Add(new KfRow { Kind = "cancel", Icon = "xmark", Title = "Cancel" });
                    st.Rows.Add(new KfRow { Kind = "confirm", Icon = "copy", Title = KeysPick1292.YesLabel("copy-pw", "play.example"), Accent = true });
                    break;
            }
        }
    }
}
