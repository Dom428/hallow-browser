// Hallow Browser 1.27 - three new Hallow Keys 2.23 requests on the same pipe and session secret (spec: Hallow Keys' README, "How it's built"):
//  - "generate": "Use a strong password" asks Hallow Keys for one password made with YOUR generator settings (length, kinds, or a
//    passphrase). Keys keeps it in memory for 10 minutes and, if a "save" later puts that exact password into a login, records it in its
//    generator history ("<site> - saved from Hallow Browser"). An older, locked or silent Keys -> 1.26's recipe made on this PC.
//  - "prefs": Settings > Passwords shows all of Keys' Autofill and autosave switches (logins, 2FA codes, cards, contact info, Instant
//    login, offers to save new logins / update passwords) as Keys reports them - booleans only. An older Keys -> 1.26's probe.
//  - learn as you go: a login in Keys without a website doesn't fill anywhere. When Keys says one belongs to the page ("nosite" in the
//    answer to "match" / "save-check" with "learn": true), the browser shows its OWN prompt (a WPF popup like the save prompt, never part
//    of the page): "Add example.com to <title>?" - Add / Not now / Never for this login -> "add-website" with action add / later / never.
//    Asked only from the browser's own UI: your click on the key in the address bar, and the sign-in the save prompt already watches
//    (a real submit in the top frame). Never for the inline list's messages, never for a frame, only on https, only for the tab's own
//    page, at most once per page load, never in private windows. Before Add the tab must still be on the same site (from a sign-in) or
//    origin (from the key menu); the address sent is the tab's real https address now, top: true. Keys checks it all again (its Learn
//    as you go switch, login autofill, unlocked, Travel Mode, a login whose own clues say another site). After Add: "Fill it".
// Nothing here is logged or written; the generated password lives only in the list row and the fill script's text.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace HallowBrowser
{
    public partial class Tab
    {
        public string LearnShownUrl;   // 1.27: the page load a learn-as-you-go prompt was shown for (once per load)
        public KeysGen GenFor; public string GenForUrl;   // 1.27: the strong password offered on this page load (asked once, not on every click)
    }

    // a strong password for the list: From = "keys" (Hallow Keys' generator settings) or "local" (1.26's recipe on this PC), Why = why local
    public class KeysGen { public string Password, From = "local", Why; }
    // Keys' "nosite": a login without a website that belongs to this page (titles and usernames only)
    public class KeysNoSite { public string Id, Title, Username, Site, Host, Why; }
    // the learn-as-you-go prompt that's open: State = asked / added / failed
    public class LearnOffer
    {
        public Tab Tab; public KeysNoSite Ns; public string Url, Origin; public bool FromSignIn, CanSave;
        public string State = "asked", Msg, AddedId, AddedTitle, AddedSite, AddedOrigin;
    }
    public partial class KeysAllow
    {
        public bool FromPrefs;                                  // 1.27: Keys' own "prefs" answer (false = 1.26's probe of an older Keys)
        public bool? Totp, Instant, SaveNew, SaveUpdate;        // 1.27: only known from "prefs"
    }

    // ---- the rules (unit-tested)
    public static class KeysLearn
    {
        // Keys' "nosite" -> what the prompt shows; null for junk or a site that isn't this page's
        public static KeysNoSite Parse(object o, string pageUrl)
        {
            var d = o as Dictionary<string, object>; if (d == null || !KeysFill.IsHttps(pageUrl)) return null;
            Func<string, int, string> s = (k, max) => { object v; var t = d.TryGetValue(k, out v) ? v as string : null; if (t == null) return null; t = new string(t.Where(c => !char.IsControl(c)).ToArray()).Trim(); return t.Length > max ? t.Substring(0, max) : t; };
            var ns = new KeysNoSite { Id = s("id", 64), Title = s("title", 120), Username = s("username", 120) ?? "", Site = s("site", 253), Host = s("host", 253), Why = s("why", 160) ?? "" };
            if (string.IsNullOrEmpty(ns.Id) || string.IsNullOrEmpty(ns.Site) || ns.Title == null) return null;
            if (ns.Title.Length == 0) ns.Title = "(no name)";
            var page = KeysFill.Registrable(Omni.HostOf(pageUrl));
            if (page == null || !string.Equals(page, ns.Site, StringComparison.OrdinalIgnoreCase)) return null;   // Keys names this page's site, nothing else
            if (string.IsNullOrEmpty(ns.Host)) ns.Host = ns.Site;
            return ns;
        }
        // may the browser ask Keys (and show the prompt) for this page? null = yes
        public static string WhyNot(bool keysOn, bool privateWindow, string source, string tabUrl, string shownFor)
        {
            if (!keysOn) return "Hallow Keys autofill is off";
            if (privateWindow) return "never in a private window";
            if (!KeysFill.IsHttps(source)) return "only on secure (https) pages";
            var o = Omni.Origin(source); if (o == null || o != Omni.Origin(tabUrl)) return "not the tab's own page";
            if (shownFor != null && shownFor == tabUrl) return "already asked on this page";
            return null;
        }
        // the click on Add / Not now / Never: still the same site (after a sign-in the page moves on) or the same origin (the key menu)
        public static string WhyNotAnswer(string askedUrl, bool fromSignIn, string nowUrl)
        {
            if (!KeysFill.IsHttps(nowUrl)) return "the page isn't a secure (https) page any more";
            if (fromSignIn)
            {
                var a = KeysFill.Registrable(Omni.HostOf(askedUrl)); var b = KeysFill.Registrable(Omni.HostOf(nowUrl));
                if (a == null || !string.Equals(a, b, StringComparison.OrdinalIgnoreCase)) return "the page changed to another site";
            }
            else if (Omni.Origin(askedUrl) == null || Omni.Origin(askedUrl) != Omni.Origin(nowUrl)) return "the page changed to another site";
            return null;
        }
        public static string Prompt(KeysNoSite ns) { return "Add " + ns.Site + " to " + ns.Title + "?"; }
        public static string Detail(KeysNoSite ns, bool fromSignIn)
        {
            var who = ns.Username.Length > 0 ? ns.Username + "  ·  " : "";
            if (fromSignIn) return who + "You signed in with this login's password. It has no website yet, so Hallow Keys can't fill it here.";
            return who + "This login has no website yet, so it doesn't fill here." + (ns.Why.Length > 0 ? " " + ns.Why.TrimEnd('.') + "." : "");
        }
        // a password from Keys' "generate" the list may offer: 4-256 characters, nothing invisible
        public static bool GenOk(string p) { return p != null && p.Length >= 4 && p.Length <= 256 && !p.Any(char.IsControl) && p.Trim().Length == p.Length; }
        // what Settings > Passwords lists about Keys: (text, on / off / unknown, second line)
        public static List<Tuple<string, bool?, string>> AllowLines(KeysAllow a)
        {
            var o = new List<Tuple<string, bool?, string>>();
            Action<string, bool?, string> line = (t, on, sub) => o.Add(Tuple.Create(t, on, sub));
            if (a == null) { line("Asking Hallow Keys...", null, null); return o; }
            if (a.State == "off") { line("Hallow Keys isn't running", null, "Start it to fill logins, 2FA codes, cards and contact info."); return o; }
            if (a.State == "locked" && !a.FromPrefs) { line("Hallow Keys is locked", null, "Unlock it to see what it allows."); return o; }
            Func<bool?, string> word = b => b == true ? "on" : b == false ? "off in Hallow Keys" : "couldn't tell";
            if (a.FromPrefs)
            {
                if (a.State == "locked") line("Hallow Keys is locked", null, "Nothing fills until you unlock it. These are its switches:");
                line("Logins: " + word(a.Logins), a.Logins, null);
                line("2FA codes: " + word(a.Totp), a.Totp, "Filled with the login, or picked from the key menu");
                line("Cards: " + word(a.Cards), a.Cards, "Secure (https) checkout pages only");
                line("Contact info: " + word(a.Contacts), a.Contacts, null);
                line("Instant login: " + word(a.Instant), a.Instant, "Signs in right after a fill you picked - never by itself");
                line("Offer to save new logins: " + word(a.SaveNew), a.SaveNew, null);
                line("Offer to update changed passwords: " + word(a.SaveUpdate), a.SaveUpdate, null);
                return o;
            }
            line("Logins: " + word(a.Logins), a.Logins, null);
            line("Cards: " + word(a.Cards), a.Cards, "Secure (https) checkout pages only");
            line("Contact info: " + word(a.Contacts), a.Contacts, null);
            line("2FA codes, Instant login and offers to save", null, "This Hallow Keys checks these on every request - Hallow Keys 2.23 or newer shows them here (Hallow Keys > Autofill and autosave).");
            return o;
        }
    }

    public static partial class KeysLink
    {
        // 1.27: a strong password from Hallow Keys' generator settings; 1.26's recipe when Keys is older, locked or silent
        public static KeysGen Generate()
        {
            var r = Ask(new Dictionary<string, object> { { "type", "generate" } }, 3000);
            if (r == null) return Local("Hallow Keys didn't answer");
            if (B(r, "ok")) { var p = S(r, "password"); r.Clear(); if (KeysLearn.GenOk(p)) return new KeysGen { Password = p, From = "keys" }; p = null; return Local("Hallow Keys' answer wasn't a password"); }
            var why = B(r, "locked") ? "Hallow Keys is locked" : "this Hallow Keys has no generator request (older than 2.23)"; r.Clear();
            return Local(why);
        }
        public static KeysGen Local(string why) { return new KeysGen { Password = KeysInline.Generate(), From = "local", Why = why }; }
        // 1.27: Keys' "prefs" answer -> what Settings > Passwords shows; null when it isn't one (an older Keys)
        public static KeysAllow FromPrefs(Dictionary<string, object> r)
        {
            object o; if (r == null || !B(r, "ok") || !r.TryGetValue("logins", out o) || !(o is bool)) return null;
            Func<string, bool?> g = k => { object v; return r.TryGetValue(k, out v) && v is bool ? (bool?)(bool)v : null; };
            return new KeysAllow { State = B(r, "locked") ? "locked" : "ready", FromPrefs = true, Logins = g("logins"), Totp = g("totp"), Cards = g("cards"), Contacts = g("contacts"), Instant = g("instantLogin"), SaveNew = g("saveNew"), SaveUpdate = g("saveUpdate") };
        }
        public static KeysAllow Prefs() { return FromPrefs(Ask(new Dictionary<string, object> { { "type", "prefs" } }, 3000)); }
        // 1.27: learn as you go from the key menu - "match" with learn (https only); Keys' nosite for this page, or null
        public static KeysNoSite MatchLearn(string pageUrl)
        {
            if (!KeysFill.IsHttps(pageUrl)) return null;
            var r = Ask(new Dictionary<string, object> { { "type", "match" }, { "url", pageUrl }, { "kind", "login" }, { "learn", true } });
            if (r == null || !B(r, "ok")) return null;
            object o; r.TryGetValue("nosite", out o); var ns = KeysLearn.Parse(o, pageUrl); r.Clear(); return ns;
        }
        // 1.27: "save-check", with learn for the top page of an https tab (Keys adds nosite when you signed in with a login that has no website)
        public static string SaveCheck(string pageUrl, string user, string pass, bool learn, out KeysNoSite ns)
        {
            ns = null;
            if (!Omni.IsWeb(pageUrl)) return "no";
            var q = new Dictionary<string, object> { { "type", "save-check" }, { "url", pageUrl }, { "username", user ?? "" }, { "password", pass ?? "" } };
            if (learn && KeysFill.IsHttps(pageUrl)) q["learn"] = true;
            var r = Ask(q); q.Clear();
            if (r == null) return "off";
            var st = B(r, "ok") ? S(r, "state") : B(r, "locked") ? "locked" : "no";
            object o; if (learn && B(r, "ok") && r.TryGetValue("nosite", out o)) ns = KeysLearn.Parse(o, pageUrl);
            r.Clear(); return st;
        }
        // 1.27: the answer to the prompt - the tab's https address now, the top page, the login Keys named, add / later / never
        public static Dictionary<string, object> AddWebsite(string tabUrl, string id, string action)
        {
            if (!KeysFill.IsHttps(tabUrl) || (action != "add" && action != "later" && action != "never")) return null;
            return Ask(new Dictionary<string, object> { { "type", "add-website" }, { "url", tabUrl }, { "top", true }, { "id", id ?? "" }, { "action", action } });
        }
    }

    public partial class BrowserWindow
    {
        public static int LearnShown, LearnAdded, LearnRefused; public static string LearnLastWhy, LearnLastAnswer;   // tests (never a password)
        public LearnOffer Learn; Popup learnPop;

        // ---- "Use a strong password": Keys' generator first (once per page load), then 1.26's recipe
        async Task<KeysGen> GenFor127(Tab t, string url)
        {
            if (t.GenFor != null && t.GenForUrl == url) return t.GenFor;
            var g = await Task.Run(() => KeysLink.Generate());
            if (g.From == "keys") { t.GenFor = g; t.GenForUrl = url; }   // a local one is made fresh each time (nothing to wait for)
            return g;
        }

        // ---- the key in the address bar was clicked: the menu, and (https, once per page load) Keys' learn-as-you-go hint
        void OpenKeyMenu()
        {
            Panels.Keys(this, keyBtn);
            var _ = LearnFromKeyMenu(Active);
        }
        public async Task<string> LearnFromKeyMenu(Tab t)
        {
            if (t == null || t.Core == null || t != Active) return "no tab";
            string url; try { url = t.Core.Source; } catch { url = t.Url; }
            var why = KeysLearn.WhyNot(S.KeysOn, Private, url, url, t.LearnShownUrl);
            if (why == null && Learn != null) why = "a prompt is already open";
            if (why != null) { LearnLastWhy = why; return why; }
            var ns = await Task.Run(() => KeysLink.MatchLearn(url));
            if (ns == null) { LearnLastWhy = "Hallow Keys has no login to add this site to"; return LearnLastWhy; }
            string now; try { now = t.Core == null ? null : t.Core.Source; } catch { now = null; }
            if (t != Active || Omni.Origin(now) != Omni.Origin(url) || Learn != null) { LearnRefused++; LearnLastWhy = "the page changed"; return LearnLastWhy; }
            if (Panels.LastKeys != null && Panels.LastKeys.Popup != null && Panels.LastKeys.Tab == t && Panels.LastKeys.Items.Count == 0) Panels.LastKeys.Popup.IsOpen = false;   // "No logins for this site." makes way
            ShowLearn(new LearnOffer { Tab = t, Ns = ns, Url = url, Origin = Omni.Origin(url), FromSignIn = false });
            return "shown";
        }
        // ---- a sign-in the save prompt watches: Keys said the password belongs to a login without a website -> this prompt instead
        // (what was waiting to be saved stays in memory for "Save as a new login instead", as the save prompt keeps it)
        bool LearnFromSignIn(Tab t, string url, string origin, string host, Tuple<string, string> login, string state, KeysNoSite ns)
        {
            if (ns == null || !Tabs.Contains(t) || Learn != null) return false;
            string tabUrl; try { tabUrl = t.Core != null ? t.Core.Source : t.Url; } catch { tabUrl = t.Url; }
            if (KeysLearn.WhyNotAnswer(url, true, tabUrl) != null) { LearnRefused++; LearnLastWhy = "the page changed to another site"; return false; }
            ClearLogin();
            if (state == "new" || state == "update")
            {
                PendingLogin = new LoginOffer { Tab = t, Url = url, Origin = origin, Host = host, User = login.Item1, Pass = login.Item2, State = state };
                Crash.Secrets = new[] { login.Item2 };   // never in a crash report
                if (loginTimer == null) { loginTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(15) }; loginTimer.Tick += (a, b) => { if (PendingLogin == null || DateTime.Now - PendingLogin.At > TimeSpan.FromMinutes(3) || !Tabs.Contains(PendingLogin.Tab)) ClearLogin(); }; }
                loginTimer.Start();
            }
            ShowLearn(new LearnOffer { Tab = t, Ns = ns, Url = url, Origin = origin, FromSignIn = true, CanSave = PendingLogin != null });
            return true;
        }

        void ShowLearn(LearnOffer o)
        {
            Learn = o; o.Tab.LearnShownUrl = o.Tab.Core != null ? SafeSource(o.Tab) : o.Url; LearnShown++;
            if (loginPop != null) loginPop.IsOpen = false;
            RenderLearn();
        }
        static string SafeSource(Tab t) { try { return t.Core.Source; } catch { return t.Url; } }
        void RenderLearn()
        {
            var o = Learn; if (o == null) return;
            var fl = LearnPanel(o);
            if (learnPop != null) learnPop.IsOpen = false;
            learnPop = new Popup { Child = fl, PlacementTarget = addressBox, Placement = PlacementMode.Bottom, AllowsTransparency = true, StaysOpen = true, VerticalOffset = 6, HorizontalOffset = Math.Max(0, addressBox.ActualWidth - 430) };
            if (!BrowserSettings.Offscreen && !snap && IsVisible) learnPop.IsOpen = true;   // tests answer through the pipe (never on screen)
        }
        void CloseLearn() { Learn = null; if (learnPop != null) { learnPop.IsOpen = false; learnPop = null; } }

        // the prompt's look: the same panel as "Save to Hallow Keys?" - icon, question, a muted line, Add as the one accent button
        Border LearnPanel(LearnOffer o)
        {
            var sp = new StackPanel { Margin = new Thickness(6) };
            string head, sub, icon = o.State == "added" ? "circle-check" : "globe";
            if (o.State == "added") { head = "Added " + o.AddedSite + " to " + o.AddedTitle; sub = "It fills on this site from now on."; }
            else if (o.State == "failed") { head = "Not added"; sub = o.Msg ?? "Hallow Keys didn't add it."; }
            else { head = KeysLearn.Prompt(o.Ns); sub = KeysLearn.Detail(o.Ns, o.FromSignIn); }
            var ic = Ui.Icon(icon, 18, o.State == "added" ? "Green" : "AccentBrush"); ic.Margin = new Thickness(0, 2, 12, 0); ic.VerticalAlignment = VerticalAlignment.Top;
            var tx = new StackPanel();
            var ht = Ui.T(head, 13.5, true, "Text", 2); ht.TextWrapping = TextWrapping.Wrap; tx.Children.Add(ht);
            var st = Ui.Muted(sub, 12, 0); st.TextWrapping = TextWrapping.Wrap; tx.Children.Add(st);
            var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition());
            g.Children.Add(ic); Grid.SetColumn(tx, 1); g.Children.Add(tx); sp.Children.Add(g);
            StackPanel row;
            if (o.State == "added") row = Ui.Row(Ui.Btn("Fill it", () => { var _ = AnswerLearn("fill"); }, true, "key", "Fills this login into the page"), Ui.Btn("Done", () => { var _ = AnswerLearn("done"); }));
            else if (o.State == "failed") row = Ui.Row(Ui.Btn("Close", () => { var _ = AnswerLearn("done"); }));
            else row = Ui.Row(Ui.Btn("Add", () => { var _ = AnswerLearn("add"); }, true, "plus", "Saves " + o.Ns.Site + " as this login's website (in Hallow Keys)"), Ui.Btn("Not now", () => { var _ = AnswerLearn("later"); }), Ui.Btn("Never for this login", () => { var _ = AnswerLearn("never"); }));
            row.Margin = new Thickness(30, 12, 0, 2); foreach (FrameworkElement b in row.Children) b.Margin = new Thickness(0, 0, 8, 0);
            sp.Children.Add(row);
            if (o.State == "asked" && o.CanSave)
            {
                var other = new Button { Content = "Save as a new login instead", Style = Ui.S("Ghost"), Margin = new Thickness(24, 4, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, FontSize = 11.5 };
                other.Click += (a, b) => { var _ = AnswerLearn("save"); }; sp.Children.Add(other);
            }
            var note = new TextBlock { Text = o.State == "added" ? "Saved in Hallow Keys, encrypted. The browser doesn't store it." : "Only this site's address is added - nothing from the page.", FontSize = 10.5, Margin = new Thickness(30, 4, 0, 0), TextWrapping = TextWrapping.Wrap };
            note.SetResourceReference(TextBlock.ForegroundProperty, "Muted"); sp.Children.Add(note);
            var fl = Ui.Flyout(sp, 420); fl.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
            return fl;
        }

        // Add / Not now / Never for this login; then Fill it / Done; or "Save as a new login instead"
        public async Task<string> AnswerLearn(string choice)
        {
            var o = Learn; if (o == null) return "nothing asked";
            var t = o.Tab; LearnLastAnswer = choice;
            if (choice == "done") { CloseLearn(); return "done"; }
            if (choice == "save")
            {
                if (o.State != "asked" || PendingLogin == null) return "nothing to save";
                CloseLearn(); ShowLoginOffer(); return "save offered";
            }
            if (choice == "fill")
            {
                if (o.State != "added") return "nothing added";
                CloseLearn();
                var item = new KeysItem { Id = o.AddedId, Title = o.AddedTitle, Username = o.Ns.Username };
                t.TotpNext = null;
                var msg = await KeysLink.Fill(item, true, o.AddedOrigin, () => t.Core != null ? t.Core.Source : t.Url, S.KeysOn,
                    s => t.Core == null ? Task.FromResult<string>(null) : t.Core.ExecuteScriptAsync(s),
                    () => { var u = t.Core != null ? t.Core.Source : t.Url; t.TotpNext = new TotpNext { Id = item.Id, Url = u, Title = item.Username.Length > 0 ? item.Username : item.Title, Until = DateTime.Now.AddSeconds(KeysFill.TotpSeconds) }; });
                Toast(msg, 4); return msg;
            }
            if (choice != "add" && choice != "later" && choice != "never") return "unknown";
            if (o.State != "asked") return "already answered";
            if (!Tabs.Contains(t)) { CloseLearn(); ClearLogin(); return "the tab was closed"; }
            string now; try { now = t.Core != null ? t.Core.Source : t.Url; } catch { now = t.Url; }
            var why = KeysLearn.WhyNotAnswer(o.Url, o.FromSignIn, now);
            if (why != null)
            {
                LearnRefused++; LearnLastWhy = why;
                if (choice != "add") { CloseLearn(); ClearLogin(); return "Not sent: " + why + "."; }
                o.State = "failed"; o.Msg = "Nothing was added: " + why + "."; ClearLogin(); RenderLearn(); return o.Msg;
            }
            var id = o.Ns.Id;
            var r = await Task.Run(() => KeysLink.AddWebsite(now, id, choice));
            if (Learn != o) return "closed";
            if (choice != "add")
            {
                CloseLearn(); ClearLogin();
                var ok = r != null && KeysLink.IsOk(r); var stt = r == null ? "" : KeysLink.Get(r, "state"); if (r != null) r.Clear();
                if (choice == "never" && ok) Toast("Hallow Keys won't ask about " + o.Ns.Title + " again.", 5);
                return ok ? stt : "not sent";
            }
            if (r != null && KeysLink.IsOk(r) && KeysLink.Get(r, "state") == "added")
            {
                o.State = "added"; o.AddedId = KeysLink.Get(r, "id"); o.AddedTitle = KeysLink.Get(r, "title"); o.AddedSite = KeysLink.Get(r, "site"); o.AddedOrigin = Omni.Origin(now);
                if (string.IsNullOrEmpty(o.AddedId)) o.AddedId = id;
                if (string.IsNullOrEmpty(o.AddedTitle)) o.AddedTitle = o.Ns.Title;
                if (string.IsNullOrEmpty(o.AddedSite)) o.AddedSite = o.Ns.Site;
                r.Clear(); LearnAdded++; ClearLogin(); RenderLearn();
                var _ = RecheckKeys(t);   // the login now matches the page: the key and the list show it
                return "added";
            }
            o.State = "failed";
            o.Msg = r == null ? "Hallow Keys didn't answer - nothing was added." : KeysFill.Flag(r, "locked") ? "Hallow Keys is locked - unlock it, then click the key again." : KeysLink.Get(r, "msg").Length > 0 ? KeysLink.Get(r, "msg").TrimEnd('.') + "." : "Hallow Keys didn't add it.";
            if (r != null) r.Clear();
            ClearLogin(); RenderLearn();
            return o.Msg;
        }
        void Learn127NavStarting(Tab x) { x.LearnShownUrl = null; x.GenFor = null; x.GenForUrl = null; }
        void Learn127TabClosed(Tab x) { if (Learn != null && Learn.Tab == x) CloseLearn(); }

        // ---- --snap: the learn prompt (asked after a sign-in / from the key menu, added) and the strong-password row from Keys (made-up names)
        public void SnapLearn127(string what)
        {
            var t = Active; t.Url = what == "menu" ? "https://shop.example/sign-in" : "https://forum.example/welcome"; UpdateBar();
            var ns = what == "menu" ? new KeysNoSite { Id = "x", Title = "Hallow Shop", Username = "player@example.com", Site = "shop.example", Host = "shop.example", Why = "From the title" }
                : new KeysNoSite { Id = "x", Title = "Old Forum", Username = "player@example.com", Site = "forum.example", Host = "forum.example", Why = "You signed in with its password" };
            var o = new LearnOffer { Tab = t, Ns = ns, Url = t.Url, Origin = Omni.Origin(t.Url), FromSignIn = what != "menu", CanSave = what == "ask" };
            if (what == "added") { o.State = "added"; o.AddedTitle = ns.Title; o.AddedSite = ns.Site; }
            SnapAddRight(LearnPanel(o), 8);
        }
    }
}
