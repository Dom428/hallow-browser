// Hallow Browser 1.28.5 - filling Google's "Hi <name> - To continue, first verify it's you" page, and the page's own account first.
// Real use: on that page (accounts.google.com: the account shown as a chip, only a visible password box, the account kept in a hidden
// "identifier" box) picking a login in the Hallow Keys list did NOT put the password in - it had to be copied from Hallow Keys.
// What was wrong in the fill script (keys-fill.js), 1.23 - 1.28.4:
//  - "visible" only looked at size, display, visibility and opacity, so a box hidden the way sign-in pages hide helper boxes (aria-hidden,
//    off the page's edge, clipped to nothing - Google keeps a hidden "identifier" box and a hidden password box for other password
//    managers) counted as visible: the username went into the hidden identifier box, and when the list's box wasn't the focused one any
//    more, "the first visible password box" could be the hidden one - the visible box stayed empty and the browser still said "Filled".
//  - the value was set with the box's own prototype setter and a plain Event("input"): a page that keeps its own copy of the value (and
//    puts it back on change / blur) or replaces the setter never saw it, and nothing checked that the value stayed.
// Now: only visible, editable boxes (a hidden or read-only username box is never filled - it's read as the page's account instead); the
// browser's own value setter, then InputEvent "input" (insertText), change, keyup; each box checked, once more with the editing command
// (real input events) if the value didn't stay, and checked again a moment later from here (LoginStuck). Still didn't stay: the toast
// "Couldn't fill this page" with "Copy password" (asks Hallow Keys again on that click, then the 30-second auto-clearing clipboard - the
// same as a 2FA code's; tests never touch the real clipboard). Also for the key menu's logins (KeysLink.Fill uses keys-fill.js now).
// Smarter account: the page's account (keys-fill.js "account": a hidden / read-only username box, an account chip's data-email /
// data-identifier, an email shown by the password box; else the 1.26 username-first step) sorts the list - "For <account>" with the
// logins whose username is that account, then "Other accounts"; exactly one = highlighted (arrow down / Enter picks it). "Fill logins
// automatically when there's exactly one match" (off by default) counts that one login as the one match - and no longer fills a single
// login that belongs to another account than the one the page names. Works on any site (Google, Microsoft, Steam, ...).
// Nothing from the page goes to Hallow Keys: the account only sorts the browser's own list.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;

namespace HallowBrowser
{
    // ---- the rules (unit-tested)
    public static class AccountRules
    {
        public const string Others = "Other accounts";
        public static string ForHead(string account) { return "For " + account; }
        // what the page said, cleaned: no control characters, 3 - 200 characters; else null
        public static string Clean(string s)
        {
            if (s == null) return null;
            s = new string(s.Where(ch => !char.IsControl(ch)).ToArray()).Trim();
            return s.Length < 3 || s.Length > 200 || s.IndexOf('<') >= 0 || s.IndexOf('>') >= 0 ? null : s;
        }
        // one account however it's written: case, spaces; Gmail ignores dots in the name and googlemail.com is gmail.com
        public static string Key(string u)
        {
            u = (u ?? "").Trim().ToLowerInvariant(); var at = u.LastIndexOf('@'); if (at <= 0) return u;
            string local = u.Substring(0, at), dom = u.Substring(at + 1);
            if (dom == "googlemail.com") dom = "gmail.com";
            if (dom == "gmail.com") local = local.Replace(".", "");
            return local + "@" + dom;
        }
        public static bool Same(string a, string b) { return !string.IsNullOrWhiteSpace(a) && !string.IsNullOrWhiteSpace(b) && Key(a) == Key(b); }
        // the logins for the page's account (in Keys' order), and the rest
        public static Tuple<List<KeysItem>, List<KeysItem>> Group(IEnumerable<KeysItem> items, string account)
        {
            var all = (items ?? new KeysItem[0]).ToList();
            var mine = account == null ? new List<KeysItem>() : all.Where(i => Same(i.Username, account)).ToList();
            return Tuple.Create(mine, all.Where(i => !mine.Contains(i)).ToList());
        }
        // fill on load: the one login - the only one (when the page names no other account), or the only one for the page's account
        public static KeysItem OnlyMatch(List<KeysItem> items, string account)
        {
            if (items == null || items.Count == 0) return null;
            if (account == null) return items.Count == 1 ? items[0] : null;
            var m = items.Where(i => Same(i.Username, account)).ToList();
            if (m.Count == 1) return m[0];
            if (m.Count == 0 && items.Count == 1 && string.IsNullOrWhiteSpace(items[0].Username)) return items[0];   // a login without a username can't be another account
            return null;
        }
        // the page's answers after a fill: did the password stay? (the "login" answer, then "check" a moment later)
        public static bool Stuck(Dictionary<string, object> fill, Dictionary<string, object> check)
        {
            if (KeysFill.Flag(fill, "pwBad")) return false;
            if (check == null || KeysFill.Str(check, "r") != "ok") return true;   // the page moved on (sent, another page) - nothing to say
            return KeysFill.Flag(check, "ok");
        }
    }

    public static partial class KeysLink
    {
        // 1.28.5: the in-page check after a login fill (also the key menu's): the fill's own answer, then a moment later "check"
        public static async Task<bool> LoginStuck(Func<string, Task<string>> run, string origin, Dictionary<string, object> res, string pass)
        {
            if (KeysFill.Flag(res, "pwBad")) return false;
            if (KeysFill.Int(res, "pw") == 0 || string.IsNullOrEmpty(pass)) return true;
            await Task.Delay(250);
            var data = new Dictionary<string, object> { { "password", pass } }; pass = null;
            var ck = await KeysFill.Run(run, origin, "check", data); data.Clear();
            return AccountRules.Stuck(res, ck);
        }
    }

    public partial class BrowserWindow
    {
        public const string CantFillMsg = "Couldn't fill this page";
        public static int KfCantFills, PwCopies; public static string LastAccount, LastAccountFrom, LastCantFillWhy;   // tests (never a password)

        // which account the page is for: the page's own text (keys-fill.js "account"), else the username-first step (1.26)
        public async Task<string> AccountFor(Tab t, CoreWebView2 c, string url)
        {
            string a = null, from = null; var typed = false;
            try
            {
                var r = KeysFill.Parse(await c.ExecuteScriptAsync(KeysFill.Script(Omni.Origin(url), "account", null)));
                a = AccountRules.Clean(KeysFill.Str(r, "a")); if (a != null) from = KeysFill.Str(r, "src");
                typed = KeysFill.Int(r, "user") > 0;
            }
            catch { }
            if (a == null && !typed && KeysInline.UserStepOk(t.UserStepOrigin, t.UserStepUntil, Omni.Origin(url), DateTime.Now)) { a = AccountRules.Clean(t.UserStep); if (a != null) from = "step"; }
            LastAccount = a; LastAccountFrom = from;
            return a;
        }
        // the list's login rows: "For <account>" first (the one login highlighted), then "Other accounts"; no account (or none of yours) = as before
        void KfLoginRows(KfState st, Panels.KeysFlyoutState fst, List<KeysItem> logins, string account)
        {
            st.Account = account;
            Func<KeysItem, KfRow> row = it => { var item = it; return new KfRow { Icon = "key", Title = it.Username.Length > 0 ? it.Username : "(no username)", Sub = KeysLink.SavedFor(it), Kind = "login", Item = item, Menu = true, Go = () => KfFillLogin(fst, item, false) }; };   // 1.29: + the site icon and "⋯"
            var g = AccountRules.Group(logins, account);
            if (g.Item1.Count == 0) { foreach (var it in logins) st.Rows.Add(row(it)); return; }
            st.Rows.Add(new KfRow { Kind = "section", Title = AccountRules.ForHead(account) });
            foreach (var it in g.Item1) { var r = row(it); r.Hi = g.Item1.Count == 1; st.Rows.Add(r); }
            if (g.Item2.Count == 0) return;
            st.Rows.Add(new KfRow { Kind = "section", Title = AccountRules.Others });
            foreach (var it in g.Item2) st.Rows.Add(row(it));
        }

        // the password didn't go in: "Couldn't fill this page" with "Copy password" (never for the fill on load - that one stays quiet)
        string CantFill(Tab t, string origin, KeysItem item, bool auto, bool bad, bool cross = false)
        {
            KfCantFills++; LastCantFillWhy = bad ? "the password didn't stay in its box" : "no box to fill";
            if (!auto) CantFillToast(t, origin, item, cross);
            return CantFillMsg + " - Copy password";
        }
        public void CantFillToast(Tab t, string origin, KeysItem item, bool cross = false)
        {
            if (t != Active) return;
            ToastWith(CantFillMsg + ". Copy the password, then paste it into the box.", 15,
                Tuple.Create("Copy password", "copy", (Action)(() => { var _ = CopyLoginPassword(t, origin, item, cross); })));
        }
        // "Copy password": Hallow Keys is asked again on this click (the same checks as a fill: your click, the same site), then the
        // auto-clearing clipboard (cleared after 30 seconds if it's still there)
        public async Task<string> CopyLoginPassword(Tab t, string origin, KeysItem item, bool cross = false)   // 1.29: cross = another site's login (Keys 2.30 checks https and the page itself)
        {
            Func<string> cur = () => t.Core != null ? t.Core.Source : t.Url;
            var why = KeysLink.WhyNotFill(true, origin, cur(), S.KeysOn); if (why != null) { Toast("Not copied: " + why + ".", 5); return "refused"; }
            var url = cur();
            var r = await Task.Run(() => KeysLink.AskFill(url, item.Id, cross, "copy"));
            if (r == null) { Toast("Hallow Keys didn't answer.", 5); return "no answer"; }
            if (!KeysLink.IsOk(r)) { var m = KeysLink.WhyNot(r, "Login"); r.Clear(); Toast(m, 5); return "no"; }
            var pw = KeysLink.Get(r, "password"); r.Clear();
            if (pw.Length == 0) { Toast("This login has no password in Hallow Keys.", 5); return "empty"; }
            CopySecret(pw, "password (" + pw.Length + " characters)"); pw = null; PwCopies++;
            Toast("Password copied - it's cleared from the clipboard in 30 seconds.", 5);
            return "copied";
        }

        // ---- --snap: a made-up Google-style "verify it's you" page with the grouped list (made-up names; nothing contacted)
        public void SnapKf1285(string what)
        {
            var t = Active; t.Url = "https://accounts.example.com/signin/challenge/pwd"; UpdateBar();
            var light = Look.IsLight;
            var page = new Grid { Tag = "mock" }; Grid.SetColumnSpan(page, 3);
            page.Background = new SolidColorBrush(light ? Color.FromRgb(0xF4, 0xF5, 0xF7) : Color.FromRgb(0x18, 0x1A, 0x20));
            var fg = new SolidColorBrush(light ? Color.FromRgb(0x22, 0x22, 0x22) : Color.FromRgb(0xE8, 0xEA, 0xF0));
            var line = new SolidColorBrush(light ? Color.FromRgb(0x9A, 0xA0, 0xAA) : Color.FromRgb(0x4A, 0x50, 0x5C));
            var col = new StackPanel { Width = 320, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 60, 0, 0) };
            col.Children.Add(new TextBlock { Text = "Hi Sam", Foreground = fg, FontSize = 22, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) });
            var chip = new Border { BorderBrush = line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(10, 2, 10, 3), HorizontalAlignment = HorizontalAlignment.Left, Child = new TextBlock { Text = "sam.player@example.com", Foreground = fg, FontSize = 12 } };
            col.Children.Add(chip);
            col.Children.Add(new TextBlock { Text = "To continue, first verify it's you", Foreground = fg, FontSize = 13, Margin = new Thickness(0, 12, 0, 4) });
            col.Children.Add(new Border { Height = 34, CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1), BorderBrush = line, Background = new SolidColorBrush(light ? Colors.White : Color.FromRgb(0x22, 0x25, 0x2C)),
                Child = new TextBlock { Text = what == "cantfill" ? "" : "Enter your password", Foreground = line, Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center } });
            page.Children.Add(col); content.Children.Add(page);
            var y = 60 + 36 + 24 + 33 + 34 + 4;   // under the password box
            if (what == "cantfill")
            {
                // the toast as it shows bottom left (the same parts as the real one: text, then the accent "Copy password" button)
                var box = new StackPanel(); box.Children.Add(new TextBlock { Text = CantFillMsg + ". Copy the password, then paste it into the box.", TextWrapping = TextWrapping.Wrap, MaxWidth = 420 });
                var acts = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) }; acts.Children.Add(Ui.Btn("Copy password", () => { }, true, "copy")); box.Children.Add(acts);
                var tb = Ui.Flyout(box, double.NaN); tb.Padding = new Thickness(14, 9, 14, 9); tb.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
                tb.HorizontalAlignment = HorizontalAlignment.Left; tb.VerticalAlignment = VerticalAlignment.Bottom; tb.Margin = new Thickness(16, 0, 0, 16); tb.Tag = "mock"; Grid.SetColumnSpan(tb, 3);
                content.Children.Add(tb); return;
            }
            var st = new KfState { Tab = t, Origin = "https://accounts.example.com", Url = t.Url, Kind = "login", Msg = new KfMsg { E = "focus", W = 320, H = 34 }, Head = "Hallow Keys" };
            var fst = new Panels.KeysFlyoutState { Tab = t, Origin = st.Origin, Items = new List<KeysItem>() };
            var mine = new KeysItem { Id = "a", Title = "Example Mail", Username = "sam.player@example.com" };
            var mine2 = new KeysItem { Id = "b", Title = "Example Mail (old phone)", Username = "sam.player@example.com" };
            var other = new KeysItem { Id = "c", Title = "Example Mail (work)", Username = "sam.work@example.com" };
            var other2 = new KeysItem { Id = "d", Title = "Example Mail (family)", Username = "family.player@example.com" };
            var logins = what == "one" ? new List<KeysItem> { other, mine, other2 } : new List<KeysItem> { other, mine, other2, mine2 };
            KfLoginRows(st, fst, logins, "sam.player@example.com");
            foreach (var r in st.Rows) if (r.Go != null) r.Go = () => Task.FromResult("");
            st.Note = "Fills only on accounts.example.com, only when you pick one.";
            var fl = Ui.Flyout(KfPanel(st, i => { }), 320);
            fl.HorizontalAlignment = HorizontalAlignment.Center; fl.VerticalAlignment = VerticalAlignment.Top; fl.Tag = "mock"; Grid.SetColumnSpan(fl, 3);
            fl.Margin = new Thickness(0, y, 0, 0);
            content.Children.Add(fl);
        }
    }
}
