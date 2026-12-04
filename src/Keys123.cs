// Hallow Browser 1.23 - 2FA codes, cards and contact info from Hallow Keys, through the same channel as logins (KeysLink: the pipe and
// protocol of Keys' own native host - Keys' requests "totp", "match" with kind card / identity, "card" and "identity"). Keys decides and
// enforces its own Autofill and autosave switches on every request; when it says "off", the browser simply doesn't offer that kind.
//  - 2FA codes: right after filling a login that has a 2FA key, its code goes into the 2FA box of the next page on the same site
//    (within 2 minutes, like the Keys extension; Keys checks "same site" again), or any time from the key menu ("Fill 2FA code").
//    No 2FA box on the page: the code is copied instead (cleared from the clipboard after 30 seconds if it's still there).
//  - Cards: only on https pages, only in the tab's top frame, only on the origin pinned when you opened the key menu; number, name and
//    expiry on the first click, the security code only on a second, separate click ("Fill the security code").
//  - Contact info: from the Identity item you pick, only on https pages, only when picked.
//  - The small chip under a focused card / contact box only opens the browser's own key menu; the page can't fill anything by itself.
//  - Instant login: only when Keys marked the fill "submit" (Instant login on for that login), and the page is https on the pinned
//    origin, in the top frame, with exactly one visible password box (checked in keys-fill.js).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;

namespace HallowBrowser
{
    public class KeysCard { public string Id, Title, Sub; public bool HasCvc; }   // a card or an Identity item: what the menu shows
    public class TotpNext { public string Id, Url, Title; public DateTime Until; public bool Cross; }   // 1.29: Cross = the login was saved for another site (you said yes)
    public class CvcPending { public string Id, Title, Origin; public DateTime Until; }

    public static partial class KeysLink
    {
        // cards / Identity items for an https page (titles and hints only). off = Keys' reason when it has that kind switched off
        public static List<KeysCard> MatchKind(string pageUrl, string kind, out string off)
        {
            off = null; var list = new List<KeysCard>();
            if (!KeysFill.IsHttps(pageUrl) || (kind != "card" && kind != "identity")) return list;
            var r = Ask(new Dictionary<string, object> { { "type", "match" }, { "url", pageUrl }, { "kind", kind } });
            if (r == null || !B(r, "ok")) return list;
            if (B(r, "off")) { off = S(r, "msg"); return list; }
            object items; if (!r.TryGetValue("items", out items)) return list;
            foreach (var o in (items as System.Collections.IEnumerable) ?? new object[0])
            {
                var d = o as Dictionary<string, object>; if (d == null) continue;
                list.Add(new KeysCard { Id = S(d, "id"), Title = S(d, "title"), Sub = S(d, "sub"), HasCvc = B(d, "cvc") });
            }
            return list;
        }
        public static Dictionary<string, object> AskTotp(string pageUrl, string id, string sameSiteAs)
        {
            var q = new Dictionary<string, object> { { "type", "totp" }, { "url", pageUrl }, { "id", id } };
            if (!string.IsNullOrEmpty(sameSiteAs)) q["sameSiteAs"] = sameSiteAs;
            return Ask(q);
        }
        public static Dictionary<string, object> AskCard(string pageUrl, string id, bool cvc) { return Ask(new Dictionary<string, object> { { "type", "card" }, { "url", pageUrl }, { "id", id }, { "cvc", cvc } }); }
        public static Dictionary<string, object> AskIdentity(string pageUrl, string id) { return Ask(new Dictionary<string, object> { { "type", "identity" }, { "url", pageUrl }, { "id", id } }); }
        // what Keys said when it didn't give it (unit-tested): off / locked / its message
        public static string WhyNot(Dictionary<string, object> r, string what)
        {
            if (r == null) return "Hallow Keys didn't answer.";
            if (B(r, "locked")) return "Hallow Keys is locked - unlock it and try again.";
            var m = S(r, "msg");
            if (B(r, "off")) return (m.Length > 0 ? m : what + " autofill is off in Hallow Keys") + ".";
            return m.Length > 0 ? m + "." : "Hallow Keys said no.";
        }
        public static bool IsOk(Dictionary<string, object> r) { return B(r, "ok"); }
        public static string Get(Dictionary<string, object> r, string k) { return S(r, k); }
    }

    public static class KeysFill
    {
        public const int TotpSeconds = 120, CvcMinutes = 5;
        static readonly JavaScriptSerializer js = new JavaScriptSerializer { MaxJsonLength = 1024 * 1024 };
        static string lib;
        public static string Library
        {
            get
            {
                if (lib == null)
                    using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("HallowBrowser.keys-fill.js")) using (var r = new StreamReader(s)) lib = r.ReadToEnd().Trim();
                return lib;
            }
        }
        // the page script for one call: the library applied to (origin, action, data) - values only for that call
        public static string Script(string origin, string action, object data)
        {
            return Library + "(" + js.Serialize(origin ?? "") + "," + js.Serialize(action) + "," + js.Serialize(data ?? new Dictionary<string, object>()) + ")";
        }
        // ExecuteScriptAsync's answer (a JSON string holding our JSON) -> the object
        public static Dictionary<string, object> Parse(string raw)
        {
            try { var inner = js.Deserialize<string>(raw ?? "null"); return inner == null ? new Dictionary<string, object>() : js.Deserialize<Dictionary<string, object>>(inner) ?? new Dictionary<string, object>(); }
            catch { return new Dictionary<string, object>(); }
        }
        public static async Task<Dictionary<string, object>> Run(Func<string, Task<string>> run, string origin, string action, object data)
        {
            var script = Script(origin, action, data);
            string raw; try { raw = await run(script); } catch { raw = null; } finally { script = null; }
            return Parse(raw);
        }
        public static int Int(Dictionary<string, object> d, string k) { object o; int n; return d != null && d.TryGetValue(k, out o) && o != null && int.TryParse(o.ToString(), out n) ? n : 0; }
        public static bool Flag(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o is bool && (bool)o; }
        public static string Str(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o != null ? o.ToString() : ""; }

        // ---- the rules (unit-tested). null = go ahead
        public static bool IsHttps(string url) { Uri u; return url != null && Uri.TryCreate(url, UriKind.Absolute, out u) && u.Scheme == "https"; }
        // cards and contact info: the login rules (a click, the pinned origin) and https only
        public static string WhyNotCard(bool clicked, string pinnedOrigin, string currentUrl, bool keysOn)
        {
            var why = KeysLink.WhyNotFill(clicked, pinnedOrigin, currentUrl, keysOn); if (why != null) return why;
            if (!IsHttps(currentUrl) || pinnedOrigin == null || !pinnedOrigin.StartsWith("https://")) return "cards and contact info are only filled on secure (https) pages";
            return null;
        }
        // Instant login: Keys said so, and the page is still the pinned origin over https
        public static bool InstantOk(bool keysSaidSubmit, string pinnedOrigin, string currentUrl)
        {
            return keysSaidSubmit && pinnedOrigin != null && IsHttps(currentUrl) && Omni.Origin(currentUrl) == pinnedOrigin;
        }
        // the 2FA code after a login fill: the same site (registrable domain), within 2 minutes, never https -> http
        public static bool TotpNextOk(TotpNext p, string url, DateTime now)
        {
            if (p == null || now > p.Until || !Omni.IsWeb(url) || !Omni.IsWeb(p.Url)) return false;
            if (IsHttps(p.Url) && !IsHttps(url)) return false;
            var a = Registrable(Omni.HostOf(p.Url)); var b = Registrable(Omni.HostOf(url));
            return a != null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }
        static readonly HashSet<string> Multi = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "co.uk", "org.uk", "ac.uk", "gov.uk", "me.uk", "com.au", "net.au", "org.au", "co.nz", "co.jp", "co.kr", "com.br", "com.mx", "co.in", "co.za", "com.cn", "com.tr", "com.pl", "co.il", "com.sg", "github.io", "netlify.app", "vercel.app", "pages.dev" };
        public static string Registrable(string host)
        {
            if (string.IsNullOrEmpty(host)) return null;
            host = host.Trim().TrimEnd('.').ToLowerInvariant();
            System.Net.IPAddress ip; if (System.Net.IPAddress.TryParse(host.Trim('[', ']'), out ip)) return host;
            var p = host.Split('.'); if (p.Length <= 2) return host;
            var last2 = p[p.Length - 2] + "." + p[p.Length - 1];
            return Multi.Contains(last2) ? p[p.Length - 3] + "." + last2 : last2;
        }
        // a "hallow:keychip" message: only "card" / "identity", from the tab's own top-level origin, not more than once a second
        public static bool ChipOk(string kind, string source, string tabUrl, DateTime last, DateTime now)
        {
            if (kind != "card" && kind != "identity") return false;
            if (!IsHttps(source) || Omni.Origin(source) != Omni.Origin(tabUrl)) return false;
            return (now - last).TotalMilliseconds >= 1000;
        }
    }

    public partial class BrowserWindow
    {
        public static int KeyChipOpens, TotpAutoFills;   // tests
        public string LastCopiedNote;                    // tests: what was copied (never the code itself)
        DateTime lastChip = DateTime.MinValue;
        DispatcherTimer clipClear; string clipOurs;

        // after a page loads: what it has (no values), then only the matching kinds are asked for
        async Task CheckKeys123(Tab t, CoreWebView2 c, string url, Dictionary<string, object> probe)
        {
            var origin = Omni.Origin(url);
            bool card = KeysFill.Flag(probe, "card"), id = KeysFill.Flag(probe, "identity"); int otp = KeysFill.Int(probe, "otp"), pw = KeysFill.Int(probe, "pw");
            // the 2FA code right after a login fill: its next page on the same site
            if (otp > 0 && KeysFill.TotpNextOk(t.TotpNext, url, DateTime.Now))
            {
                var p = t.TotpNext; t.TotpNext = null;
                var r = await Task.Run(() => KeysLink.AskTotp(url, p.Id, p.Url, p.Cross));   // 1.29: another site's login: crossSite again (https, the page itself)
                if (t.Url == url && t.Core == c && KeysLink.IsOk(r) && Omni.Origin(t.Core.Source) == origin)
                {
                    var code = KeysLink.Get(r, "totp"); r.Clear();
                    var res = await KeysFill.Run(s => c.ExecuteScriptAsync(s), origin, "totp", new Dictionary<string, object> { { "totp", code } }); code = null;
                    if (KeysFill.Int(res, "filled") > 0) { TotpAutoFills++; Toast("Filled the 2FA code for " + p.Title + " from Hallow Keys.", 4); }
                }
                else if (r != null) r.Clear();
            }
            var off = new List<string>(); string o1 = null, o2 = null;
            var cards = card ? await Task.Run(() => KeysLink.MatchKind(url, "card", out o1)) : null;
            var ids = id ? await Task.Run(() => KeysLink.MatchKind(url, "identity", out o2)) : null;
            if (o1 != null) off.Add(o1); if (o2 != null) off.Add(o2);
            if (t.Url != url || t.Core != c) return;
            t.KeysCards = cards != null && cards.Count > 0 ? cards : null;
            t.KeysContacts = ids != null && ids.Count > 0 ? ids : null;
            t.KeysOff = off;
            var kinds = new List<string>(); if (t.KeysCards != null) kinds.Add("card"); if (t.KeysContacts != null) kinds.Add("identity");
            // 1.26: with the suggestion list on (Settings > Passwords), the list replaces the chip
            if (kinds.Count > 0 && !S.KeysInline) { try { await c.ExecuteScriptAsync(KeysFill.Script(origin, "chips", new Dictionary<string, object> { { "kinds", kinds }, { "dark", !Look.IsLight }, { "accent", AccentHex() } })); } catch { } }
            if (t == Active) UpdateBar();
        }
        static string AccentHex() { try { var b = Application.Current.TryFindResource("AccentBrush") as System.Windows.Media.SolidColorBrush; return b == null ? null : "#" + b.Color.R.ToString("X2") + b.Color.G.ToString("X2") + b.Color.B.ToString("X2"); } catch { return null; } }
        // the chip under a card / contact box was clicked: open the key menu (the page can't fill anything by itself)
        void OnKeyChip(Tab t, string source, string kind)
        {
            if (t == null || t != Active || !S.KeysOn) return;
            if (!KeysFill.ChipOk(kind, source, t.Url, lastChip, DateTime.Now)) return;
            lastChip = DateTime.Now; KeyChipOpens++;
            Panels.Keys(this, keyBtn.IsVisible ? keyBtn : null);
        }
        // --snap: the key menu with a login that has a 2FA code, two cards (the first waiting for its security code) and contact info (made-up)
        public void SnapKeys123(bool locked)
        {
            var t = Active; t.Url = "https://shop.example/checkout"; t.KeysLocked = locked;
            if (!locked)
            {
                t.KeysItems = new List<KeysItem> { new KeysItem { Id = "a", Title = "Hallow Shop", Username = "player@example.com", Totp = true } };
                t.KeysTotp = t.KeysItems.ToList();
                t.KeysCards = new List<KeysCard> { new KeysCard { Id = "c1", Title = "Everyday Visa", Sub = "Visa •••• 1111", HasCvc = true }, new KeysCard { Id = "c2", Title = "Spare Mastercard", Sub = "Mastercard •••• 4444" } };
                t.KeysContacts = new List<KeysCard> { new KeysCard { Id = "i1", Title = "Home", Sub = "Alex Example - alex@example.com" } };
                t.CvcPending = new CvcPending { Id = "c1", Title = "Everyday Visa", Origin = "https://shop.example", Until = DateTime.Now.AddMinutes(5) };
            }
            UpdateBar();
            var st = Panels.Keys(this, null);
            var f = Ui.Flyout(st.Panel, 360); SnapAddRight(f, 150);
        }
        public void SnapOpenMore() { UpdateLayout(); Quiet.OpenAll(content); }
        public bool KeyButtonShown { get { return keyBtn != null && keyBtn.Visibility == Visibility.Visible; } }
        public Task RecheckKeys(Tab t) { return t.Core == null ? Task.FromResult(0) : CheckKeys(t, t.Core, 1); }
        public bool KeysAnything(Tab t)
        {
            return (t.KeysItems != null && t.KeysItems.Count > 0) || (t.KeysTotp != null && t.KeysTotp.Count > 0) || t.KeysCards != null || t.KeysContacts != null || CvcFor(t) != null || t.KeysScan;   // 1.24: KeysScan
        }
        public CvcPending CvcFor(Tab t)
        {
            var c = t.CvcPending; if (c == null) return null;
            if (DateTime.Now > c.Until || Omni.Origin(t.Url) != c.Origin) { t.CvcPending = null; return null; }
            return c;
        }

        // ---- the clicks in the key menu
        public async Task<string> FillTotpPicked(Panels.KeysFlyoutState st, KeysItem item)
        {
            var t = st.Tab; Func<string> cur = () => t.Core != null ? t.Core.Source : t.Url;
            var why = KeysLink.WhyNotFill(true, st.Origin, cur(), S.KeysOn); if (why != null) return "Not filled: " + why + ".";
            var url = cur();
            var r = await Task.Run(() => KeysLink.AskTotp(url, item.Id, null));
            if (!KeysLink.IsOk(r)) return KeysLink.WhyNot(r, "2FA code");
            why = KeysLink.WhyNotFill(true, st.Origin, cur(), S.KeysOn); if (why != null) { r.Clear(); return "Not filled: " + why + "."; }
            var code = KeysLink.Get(r, "totp"); r.Clear();
            var res = t.Core == null ? null : await KeysFill.Run(s => t.Core.ExecuteScriptAsync(s), st.Origin, "totp", new Dictionary<string, object> { { "totp", code } });
            if (KeysFill.Int(res, "filled") > 0) { code = null; return "Filled the 2FA code for " + (item.Username.Length > 0 ? item.Username : item.Title) + "."; }
            CopyCode(code); code = null;   // the copy-code fallback
            return "No 2FA box on this page - the code is copied (it's cleared from the clipboard in 30 seconds).";
        }
        // the code on the clipboard, cleared after 30 s if it's still ours (tests never touch the real clipboard)
        void CopyCode(string code)
        {
            if (string.IsNullOrEmpty(code)) return;
            CopySecret(code, "2FA code (" + code.Length + " digits)");
        }
        // 1.28.5: the same auto-clearing clipboard for a password ("Couldn't fill this page - Copy password"); note = what tests see
        void CopySecret(string code, string note)
        {
            if (string.IsNullOrEmpty(code)) return;
            if (BrowserSettings.TestDir != null) { LastCopiedNote = note; return; }
            try { Clipboard.SetText(code); clipOurs = code; } catch { return; }
            if (clipClear == null) { clipClear = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) }; clipClear.Tick += (a, b) => { clipClear.Stop(); try { if (clipOurs != null && Clipboard.ContainsText() && Clipboard.GetText() == clipOurs) Clipboard.Clear(); } catch { } clipOurs = null; }; }
            clipClear.Stop(); clipClear.Start();
        }
        public async Task<string> FillCardPicked(Panels.KeysFlyoutState st, KeysCard card, bool cvcOnly)
        {
            var t = st.Tab; Func<string> cur = () => t.Core != null ? t.Core.Source : t.Url;
            var why = KeysFill.WhyNotCard(true, st.Origin, cur(), S.KeysOn); if (why != null) return "Not filled: " + why + ".";
            var url = cur();
            var r = await Task.Run(() => KeysLink.AskCard(url, card.Id, cvcOnly));
            if (!KeysLink.IsOk(r)) return KeysLink.WhyNot(r, "Card");
            why = KeysFill.WhyNotCard(true, st.Origin, cur(), S.KeysOn); if (why != null) { r.Clear(); return "Not filled: " + why + "."; }
            var data = new Dictionary<string, object> { { "number", KeysLink.Get(r, "number") }, { "holder", KeysLink.Get(r, "holder") }, { "expMonth", KeysLink.Get(r, "expMonth") }, { "expYear", KeysLink.Get(r, "expYear") }, { "onlyCvc", cvcOnly } };
            if (cvcOnly) data["cvc"] = KeysLink.Get(r, "cvc");
            var hasCvc = KeysFill.Flag(r, "hasCvc"); r.Clear();
            var res = t.Core == null ? null : await KeysFill.Run(s => t.Core.ExecuteScriptAsync(s), st.Origin, "card", data);
            data.Clear();
            if (KeysFill.Str(res, "r") == "http") return "Not filled: cards are only filled on secure (https) pages.";
            if (KeysFill.Int(res, "filled") == 0) return cvcOnly ? "No security code box on this page." : "No card form found on this page.";
            if (cvcOnly) { t.CvcPending = null; return "Filled the security code."; }
            if (KeysFill.Flag(res, "needCvc") && hasCvc)
            {
                t.CvcPending = new CvcPending { Id = card.Id, Title = card.Title, Origin = st.Origin, Until = DateTime.Now.AddMinutes(KeysFill.CvcMinutes) };
                if (t == Active) UpdateBar();
                return "Filled " + card.Title + ". For the security code, click the key again and pick \"Fill the security code\".";
            }
            return "Filled " + card.Title + ".";
        }
        public async Task<string> FillContactPicked(Panels.KeysFlyoutState st, KeysCard who)
        {
            var t = st.Tab; Func<string> cur = () => t.Core != null ? t.Core.Source : t.Url;
            var why = KeysFill.WhyNotCard(true, st.Origin, cur(), S.KeysOn); if (why != null) return "Not filled: " + why.Replace("cards and contact info are", "contact info is") + ".";
            var url = cur();
            var r = await Task.Run(() => KeysLink.AskIdentity(url, who.Id));
            if (!KeysLink.IsOk(r)) return KeysLink.WhyNot(r, "Contact info");
            why = KeysFill.WhyNotCard(true, st.Origin, cur(), S.KeysOn); if (why != null) { r.Clear(); return "Not filled: " + why + "."; }
            var data = new Dictionary<string, object>();
            foreach (var k in new[] { "name", "given", "family", "email", "tel", "address", "address1", "address2", "city", "postcode", "country" }) data[k] = KeysLink.Get(r, k);
            r.Clear();
            var res = t.Core == null ? null : await KeysFill.Run(s => t.Core.ExecuteScriptAsync(s), st.Origin, "identity", data);
            data.Clear();
            if (KeysFill.Int(res, "filled") == 0) return "No contact form found on this page.";
            return "Filled contact info from " + who.Title + ".";
        }
    }

    public static partial class Panels
    {
        // tests: the menu's lines as text (rows "icon|text", labels and notes as they are)
        public static List<string> KeysRowsShown(KeysFlyoutState st)
        {
            var o = new List<string>(); if (st == null || st.Panel == null) return o;
            foreach (var c in st.Panel.Children)
            {
                var b = c as Button; var tb = c as TextBlock;
                if (b != null) { var g = b.Content as Grid; var txt = g == null ? null : g.Children.OfType<TextBlock>().FirstOrDefault(); var ic = g == null ? null : g.Children.OfType<System.Windows.Shapes.Path>().FirstOrDefault(); o.Add((ic != null && ic.Data != null ? Icons.NameOf(ic.Data) : "") + "|" + (txt == null ? "" : txt.Text)); }
                else if (tb != null) o.Add(tb.Text);
            }
            return o;
        }
        // 1.23: the rest of the key menu - the security code waiting for its second click, 2FA codes, cards, contact info
        static void KeysMenu123(BrowserWindow w, KeysFlyoutState st, StackPanel sp)
        {
            var t = st.Tab;
            Action<string, string, string, Func<Task<string>>> row = (icon, text, tip, go) =>
            {
                var r = Ui.MenuRow(icon, text, null, null); r.ToolTip = tip;
                r.Click += async (a, b) => { if (st.Popup != null) st.Popup.IsOpen = false; var msg = await go(); w.Toast(msg, 5); };
                sp.Children.Add(r);
            };
            var cvc = w.CvcFor(t);
            if (cvc != null)
            {
                var card = new KeysCard { Id = cvc.Id, Title = cvc.Title, HasCvc = true };
                row("lock", "Fill the security code  ·  " + cvc.Title, "Your second click: only the card's security code", () => w.FillCardPicked(st, card, true));
            }
            if (t.KeysTotp != null && t.KeysTotp.Count > 0)
            {
                sp.Children.Add(Sep()); sp.Children.Add(Head("2FA codes"));
                foreach (var it in t.KeysTotp) { var item = it; row("shield-halved", "Fill 2FA code  ·  " + (it.Username.Length > 0 ? it.Username : it.Title), "Fills the current code into this page's 2FA box (or copies it if there's none)", () => w.FillTotpPicked(st, item)); }
            }
            if (t.KeysCards != null)
            {
                sp.Children.Add(Sep()); sp.Children.Add(Head("Cards"));
                foreach (var c in t.KeysCards) { var card = c; row("credit-card", c.Title + (c.Sub.Length > 0 ? "  ·  " + c.Sub : ""), "Fills the number, name and expiry - the security code only on a second click", () => w.FillCardPicked(st, card, false)); }
            }
            if (t.KeysContacts != null)
            {
                sp.Children.Add(Sep()); sp.Children.Add(Head("Contact info"));
                foreach (var c in t.KeysContacts) { var who = c; row("address-card", c.Title + (c.Sub.Length > 0 ? "  ·  " + c.Sub : ""), "Fills name, email, phone and address boxes", () => w.FillContactPicked(st, who)); }
            }
            foreach (var o in t.KeysOff ?? new List<string>()) { var m = Ui.Muted(o.TrimEnd('.') + ".", 11); m.Margin = new Thickness(12, 4, 12, 2); sp.Children.Add(m); }
        }
    }
}
