// Hallow Browser 1.28.4 - password CHANGE pages and never losing a strong password (real use: on Gmail's change-password page - "New password"
// and "Confirm new password", no username box, a "Change password" button that sends it by script and the page stays where it is - the browser
// filled a strong password, but after the change no "Update password?" came: the page's script sent an EMPTY username, and Hallow Keys'
// save-check only knows a login by its username, so it said "new" (a second, nameless login - or nothing at all with "Offer to save new
// logins" off) and never "update". The new password was saved nowhere).
//  - The page's part (KeysLink.CaptureScript) now tells a change form apart: new-password (+ confirm) boxes and no visible username box ->
//    {k:"change", c: the "current password" box if there is one, h: a hidden username hint (autocomplete="username") if the page has one}.
//    Sent on a real click on the form's button (one that looks like a submit: "Change password", "Save", ...), Enter, a submit - or, for a
//    click on something that isn't a button, when the page then clears or hides the boxes within 6 s (and you didn't type again).
//  - The browser asks Hallow Keys 2.26.1+ ("save-check" with kind "change") for this site's logins - titles and usernames only - by Keys' own
//    match rules (accounts.google.com and myaccount.google.com are both google.com). One login: "Update the password for <username> on
//    google.com?". Several: pick one in the prompt (the one whose saved password is the "current password" you typed is picked for you; a
//    hidden username hint picks too), or "Save as a new login". None: "Save to Hallow Keys?" with a username box. Update = "save" with that
//    login's id (Keys checks it belongs to this site and keeps the old password in its history). An older Keys: the same prompt from "match",
//    saved by username.
//  - "Use a strong password" is never lost: the browser keeps the password it filled in memory for that tab (never written, logged or in a
//    crash report) until it's saved, you answer Not now / Never, the tab closes, or 30 minutes pass. While nothing was answered, the key in
//    the address bar turns into "Unsaved password - save it" (amber) and the suggestion list shows "You made a password here - save it" at
//    the top - both open the same update / new prompt.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace HallowBrowser
{
    public partial class Tab
    {
        public string GenPw, GenSite;   // 1.28.4: the strong password filled on this tab and its site (registrable domain) - memory only, until saved / answered
        public DateTime GenAt;
    }

    // what a "hallow:login" message says (1.28.4: kind "change", the current password, a hidden username hint)
    public class LoginMsg { public string User = "", Pass, Kind = "", Current = "", Hint = ""; }
    // Keys' answer to a change page: state change / new / same / off / locked / no; Native = Keys 2.26.1+ answered it itself (else from "match")
    public class ChangeAnswer { public string State = "off", Pick = ""; public bool Native; public List<KeysItem> Items = new List<KeysItem>(); }

    public partial class LoginOffer
    {
        public string Kind = "login";        // 1.28.4: "change" = a password change page without a username box
        public List<KeysItem> Items = new List<KeysItem>();
        public string Pick = "";             // the login's id, "new" (save as a new login) or "" (nothing picked yet)
        public string Current, Hint, Site;   // the page's current password (memory only), a hidden username hint, the site (google.com)
        public bool Native, FromGen;         // Keys 2.26.1+ / opened from the "Unsaved password" reminder
    }

    // ---- the rules (unit-tested)
    public static class ChangeRules
    {
        public const int GenKeepMinutes = 30, MaxItems = 30;
        public const string GenButton = "Unsaved password - save it", GenRow = "You made a password here - save it", GenRowSub = "It isn't in Hallow Keys yet";

        public static LoginMsg Parse(string json)
        {
            try
            {
                var d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json ?? ""); if (d == null) return null;
                Func<string, string> g = k => { object o; return d.TryGetValue(k, out o) ? o as string : null; };
                var m = new LoginMsg { User = g("u") ?? "", Pass = g("p"), Kind = g("k") == "change" ? "change" : "", Current = g("c") ?? "", Hint = g("h") ?? "" };
                if (string.IsNullOrEmpty(m.Pass) || m.Pass.Length > 1000 || m.User.Length > 500 || m.Current.Length > 1000 || m.Hint.Length > 500) return null;
                if (m.Current == m.Pass) m.Current = "";
                return m;
            }
            catch { return null; }
        }
        // Keys' answer -> the prompt's logins; an older Keys (no "change" in its answer): its state, and the logins from "match"
        public static ChangeAnswer FromKeys(Dictionary<string, object> r, Func<List<KeysItem>> match)
        {
            var a = new ChangeAnswer();
            if (r == null) return a;
            if (!KeysFill.Flag(r, "ok")) { a.State = KeysFill.Flag(r, "locked") ? "locked" : "no"; return a; }
            var st = KeysLink.Get(r, "state");
            if (KeysFill.Flag(r, "change"))
            {
                a.Native = true;
                a.State = st == "change" || st == "new" || st == "same" || st == "off" ? st : "no";
                object items; if (r.TryGetValue("items", out items))
                    foreach (var o in (items as System.Collections.IEnumerable) ?? new object[0])
                    {
                        var d = o as Dictionary<string, object>; if (d == null || a.Items.Count >= MaxItems) continue;
                        var it = new KeysItem { Id = Clean(KeysLink.Get(d, "id"), 64), Title = Clean(KeysLink.Get(d, "title"), 120), Username = Clean(KeysLink.Get(d, "username"), 200) };
                        if (it.Id.Length > 0 && a.Items.All(x => x.Id != it.Id)) a.Items.Add(it);
                    }
                var pick = KeysLink.Get(r, "pick");
                if (a.Items.Any(x => x.Id == pick)) a.Pick = pick;
                if (a.State == "change" && a.Items.Count == 0) a.State = "new";
                return a;
            }
            if (st == "same") { a.State = "same"; return a; }
            a.Items = (match() ?? new List<KeysItem>()).Take(MaxItems).ToList();
            a.State = a.Items.Count > 0 ? "change" : st == "new" ? "new" : st == "off" ? "off" : "no";
            return a;
        }
        static string Clean(string s, int max) { s = new string((s ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim(); return s.Length > max ? s.Substring(0, max) : s; }
        // the login picked before you choose: Keys' pick (the current password), one login, else a hidden username hint that names exactly one
        public static string FirstPick(ChangeAnswer a, string hint)
        {
            if (a.Items.Count == 0) return "new";
            if (a.Pick.Length > 0) return a.Pick;
            if (a.Items.Count == 1) return a.Items[0].Id;
            if (!string.IsNullOrEmpty(hint)) { var h = a.Items.Where(i => string.Equals(i.Username, hint.Trim(), StringComparison.OrdinalIgnoreCase)).ToList(); if (h.Count == 1) return h[0].Id; }
            return "";
        }
        public static string Name(KeysItem i) { return i.Username.Length > 0 ? i.Username : i.Title.Length > 0 ? i.Title : "(no name)"; }
        public static string Site(string url) { var h = Omni.HostOf(url); return KeysFill.Registrable(h) ?? h ?? ""; }
        // the prompt's question
        public static string Head(LoginOffer o)
        {
            if (o.State == "locked") return "Save the new password in Hallow Keys?";
            if (o.Items.Count == 0 || o.Pick == "new") return "Save to Hallow Keys?";
            if (o.Items.Count == 1) return "Update the password for " + Name(o.Items[0]) + " on " + o.Site + "?";
            return "Update the password on " + o.Site + "?";
        }
        public static string Sub(LoginOffer o)
        {
            if (o.State == "locked") return o.Site + "  ·  Hallow Keys is locked - unlock it, then click Continue.";
            if (o.Items.Count == 0) return o.Site + "  ·  This page has no username box - type the one you sign in with.";
            if (o.Pick == "new") return o.Site + "  ·  A new login. Type the username you sign in with.";
            if (o.Items.Count == 1) { var i = o.Items[0]; return (i.Username.Length > 0 && i.Title.Length > 0 ? i.Title + "  ·  " : "") + (o.FromGen ? "The strong password you made here isn't saved yet." : "You changed the password on this page."); }
            return o.FromGen ? "The strong password you made here isn't saved yet. Which login is it for?" : "Which login did you change it for?";
        }
        public static string Action(LoginOffer o) { return o.State == "locked" ? "Continue" : o.Items.Count == 0 || o.Pick == "new" ? "Save" : "Update"; }
        public static bool CanAnswer(LoginOffer o) { return o.State == "locked" || o.Items.Count == 0 || o.Pick == "new" || o.Items.Any(i => i.Id == o.Pick); }
        // the reminder: the password is still waiting, not too old, on the same site, and no prompt is open for it
        public static bool GenShows(bool keysOn, bool privateWindow, string genPw, string genSite, DateTime genAt, DateTime now, string tabUrl, bool promptOpenForIt)
        {
            if (!keysOn || privateWindow || string.IsNullOrEmpty(genPw) || promptOpenForIt) return false;
            if (now - genAt > TimeSpan.FromMinutes(GenKeepMinutes) || now < genAt.AddMinutes(-1)) return false;
            return KeysFill.IsHttps(tabUrl) && string.Equals(Site(tabUrl), genSite, StringComparison.OrdinalIgnoreCase);
        }
        public static bool GenExpired(DateTime genAt, DateTime now) { return now - genAt > TimeSpan.FromMinutes(GenKeepMinutes); }
    }

    public static partial class KeysLink
    {
        // 1.28.4: a change page sent: this site's logins (titles and usernames), Keys' pick for the current password
        public static ChangeAnswer ChangeCheck(string pageUrl, string pass, string current)
        {
            if (!Omni.IsWeb(pageUrl)) return new ChangeAnswer { State = "no" };
            var q = new Dictionary<string, object> { { "type", "save-check" }, { "kind", "change" }, { "url", pageUrl }, { "username", "" }, { "password", pass ?? "" } };
            if (!string.IsNullOrEmpty(current)) q["current"] = current;
            var r = Ask(q); q.Clear();
            var a = ChangeRules.FromKeys(r, () => Match(pageUrl));
            if (r != null) r.Clear();
            return a;
        }
        // the answer: update the login with this id (Keys 2.26.1+), or the usual save with a username (a new login, or an older Keys)
        public static string SaveChange(string pageUrl, string pass, string id, string user, bool native)
        {
            if (!Omni.IsWeb(pageUrl)) return "no";
            var q = native && !string.IsNullOrEmpty(id)
                ? new Dictionary<string, object> { { "type", "save" }, { "kind", "change" }, { "url", pageUrl }, { "id", id }, { "password", pass ?? "" } }
                : new Dictionary<string, object> { { "type", "save" }, { "url", pageUrl }, { "username", user ?? "" }, { "password", pass ?? "" } };
            var r = Ask(q); q.Clear();
            if (r == null) return "off";
            var st = B(r, "ok") ? S(r, "state") : B(r, "locked") ? "locked" : "no"; r.Clear(); return st;
        }
    }

    public partial class BrowserWindow
    {
        public static int ChangeOffers, GenRemembered, GenReminderOpens; public static string GenLastWhy;   // tests (never a password)
        Button genBtn; DispatcherTimer genTimer;

        // every password the browser holds right now (open prompts, strong passwords waiting) - never in a crash report
        public static void RefreshSecrets()
        {
            var ws = Program.Windows.ToList();
            Crash.Secrets = SecretsFrom(ws.Select(w => w.PendingLogin), ws.SelectMany(w => w.Tabs.ToList()).Select(t => t.GenPw));
        }
        public static string[] SecretsFrom(IEnumerable<LoginOffer> offers, IEnumerable<string> gens)
        {
            var l = new List<string>();
            foreach (var o in offers) if (o != null) { l.Add(o.Pass); l.Add(o.Current); }
            l.AddRange(gens);
            return l.Where(s => !string.IsNullOrEmpty(s)).Distinct().ToArray();
        }

        // ---- a change page was sent (or you clicked the reminder): ask Keys, then the prompt
        public async Task<string> OfferChange(Tab t, string url, string origin, string host, string pass, string current, string hint, bool fromGen)
        {
            if (!await Task.Run(() => KeysLink.RunningSoon())) { LastLoginNote = "Keys isn't running"; return "off"; }
            var a = await Task.Run(() => KeysLink.ChangeCheck(url, pass, current));
            if (!Tabs.Contains(t)) return "closed";
            LastLoginNote = "change: " + a.State + (a.Native ? "" : " (older Keys)");
            if (a.State == "same") { GenDone(t, pass); return "same"; }
            if (a.State != "change" && a.State != "new" && a.State != "locked") return a.State;
            ClearLogin();
            var o = new LoginOffer { Tab = t, Url = url, Origin = origin, Host = host, User = "", Pass = pass, Current = string.IsNullOrEmpty(current) ? null : current, Hint = hint, Kind = "change", FromGen = fromGen, Site = ChangeRules.Site(url) };
            ApplyChange(o, a);
            PendingLogin = o; RefreshSecrets();
            LoginOffers++; ChangeOffers++; LastLoginNote = "offered (change: " + o.Items.Count + ")";
            ShowLoginOffer(); StartLoginTimer(); if (t == Active) UpdateBar();
            return "offered";
        }
        static void ApplyChange(LoginOffer o, ChangeAnswer a)
        {
            o.Native = a.Native; o.Items = a.Items; o.State = a.State == "locked" ? "locked" : a.State == "new" ? "new" : "update";
            o.Pick = a.State == "locked" ? "" : ChangeRules.FirstPick(a, o.Hint);
            if (o.Pick == "new" && o.Items.Count == 0 && string.IsNullOrEmpty(o.User) && !string.IsNullOrEmpty(o.Hint)) o.User = o.Hint;
        }
        void StartLoginTimer()
        {
            if (loginTimer == null) { loginTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) }; loginTimer.Tick += (a, b) => { if (PendingLogin == null || DateTime.Now - PendingLogin.At > TimeSpan.FromMinutes(3) || !Tabs.Contains(PendingLogin.Tab)) ClearLogin(); }; }
            loginTimer.Start();
        }
        // the change prompt's answers (AnswerLogin passes them here): save / later / never
        async Task<string> AnswerChange(LoginOffer o, string choice)
        {
            if (choice == "save" && o.State == "locked")
            {
                var u0 = o.Url; var p0 = o.Pass; var c0 = o.Current;
                var a = await Task.Run(() => KeysLink.ChangeCheck(u0, p0, c0)); p0 = null; c0 = null;
                if (PendingLogin != o) return "closed";
                if (a.State == "locked") { ShowLoginOffer(); Toast("Hallow Keys is still locked - unlock it, then click Continue.", 5); return "locked"; }
                if (a.State == "same") { GenDone(o.Tab, o.Pass); ClearLogin(); Toast("Hallow Keys already has this password.", 5); return "same"; }
                if (a.State != "change" && a.State != "new") { ClearLogin(); Toast(a.State == "off" ? "Saving is switched off in Hallow Keys (Autofill and autosave)." : "Hallow Keys didn't answer - nothing was saved.", 5); return a.State; }
                ApplyChange(o, a); ShowLoginOffer(); return "asked";
            }
            if (choice == "save")
            {
                if (!ChangeRules.CanAnswer(o)) return "pick a login first";
                var it = o.Items.FirstOrDefault(i => i.Id == o.Pick);
                var user = it != null ? it.Username : (o.User ?? "").Trim();
                if (user.Length > 500) user = user.Substring(0, 500);
                var url = o.Url; var p = o.Pass; var id = it != null ? it.Id : null; var native = o.Native;
                if (loginPop != null) loginPop.IsOpen = false;
                var r = await Task.Run(() => KeysLink.SaveChange(url, p, id, user, native)); p = null;
                if (r == "locked") { o.State = "locked"; ShowLoginOffer(); Toast("Hallow Keys is locked - unlock it, then click Continue.", 5); return "locked"; }
                var who = it != null ? ChangeRules.Name(it) : user.Length > 0 ? user : null;
                var msg = r == "update" ? "Updated the password in Hallow Keys for " + (who != null ? who + " on " : "") + o.Site + ". The old one is in its password history."
                    : r == "new" ? "Saved to Hallow Keys: " + (who != null ? who + " on " : "") + o.Host + "."
                    : r == "same" ? "Hallow Keys already has this password." : r == "off" ? "Hallow Keys didn't save it (saving is switched off in Hallow Keys, or it didn't answer)." : "Hallow Keys didn't save it.";
                if (r == "update" || r == "new" || r == "same") GenDone(o.Tab, o.Pass);
                Toast(msg, 6); ClearLogin(); return r;
            }
            if (choice == "never") { if (!S.NeverSave.Contains(o.Host)) { S.NeverSave.Add(o.Host); S.Save(); } Toast("Hallow Browser won't offer to save logins for " + o.Host + " (Settings > Hallow Keys).", 5); }
            GenDone(o.Tab, o.Pass);   // Not now / Never: you answered - the reminder goes too
            ClearLogin();
            return choice;
        }
        public void ChangePick(string pick)
        {
            var o = PendingLogin; if (o == null || o.Kind != "change") return;
            if (pick != "new" && o.Items.All(i => i.Id != pick)) return;
            o.Pick = pick; ShowLoginOffer();
        }

        // ---- the strong password you filled: kept (memory only) until saved / answered, the tab closes or 30 minutes pass
        void GenRemember(Tab t, string pw)
        {
            if (Private || t == null || string.IsNullOrEmpty(pw)) return;
            string url; try { url = t.Core != null ? t.Core.Source : t.Url; } catch { url = t.Url; }
            if (!KeysFill.IsHttps(url)) return;
            t.GenPw = pw; t.GenSite = ChangeRules.Site(url); t.GenAt = DateTime.Now; GenRemembered++;
            RefreshSecrets();
            if (genTimer == null) { genTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) }; genTimer.Tick += (a, b) => GenTick(); }
            genTimer.Start();
            if (t == Active) UpdateBar();
        }
        public void GenTick()
        {
            var any = false;
            foreach (var t in Tabs.ToList()) { if (t.GenPw != null && ChangeRules.GenExpired(t.GenAt, DateTime.Now)) { t.GenPw = null; t.GenSite = null; GenLastWhy = "30 minutes passed"; } any |= t.GenPw != null; }
            RefreshSecrets(); if (!any && genTimer != null) genTimer.Stop();
            UpdateBar();
        }
        // saved, or you answered the prompt it was in
        void GenDone(Tab t, string pass)
        {
            if (t == null || t.GenPw == null || pass == null || t.GenPw != pass) return;
            t.GenPw = null; t.GenSite = null; GenLastWhy = "answered"; RefreshSecrets(); if (t == Active) UpdateBar();
        }
        void Gen1284TabClosed(Tab t) { if (t.GenPw != null) { t.GenPw = null; t.GenSite = null; RefreshSecrets(); } }
        public bool GenShowsFor(Tab t)
        {
            if (t == null) return false;
            string url; try { url = t.Core != null ? t.Core.Source : t.Url; } catch { url = t.Url; }
            var open = PendingLogin != null && PendingLogin.Tab == t && PendingLogin.Pass == t.GenPw;
            return ChangeRules.GenShows(S.KeysOn, Private, t.GenPw, t.GenSite, t.GenAt, DateTime.Now, url, open);
        }
        // the reminder (the amber button, the list's top row): the same update / new prompt for the password you made
        public async Task<string> SaveGenPassword(Tab t)
        {
            if (!GenShowsFor(t)) return "nothing to save";
            GenReminderOpens++;
            string url; try { url = t.Core != null ? t.Core.Source : t.Url; } catch { url = t.Url; }
            var r = await OfferChange(t, url, Omni.Origin(url), SiteRules.Key(Omni.HostOf(url)), t.GenPw, null, null, true);
            if (r == "same") { Toast("Hallow Keys already has this password.", 5); return r; }
            if (r == "off") { Toast(LastLoginNote == "Keys isn't running" ? "Hallow Keys isn't running - open it, then click \"" + ChangeRules.GenButton + "\" again." : "Saving is switched off in Hallow Keys (Autofill and autosave) - nothing was saved.", 6); return r; }
            if (r != "offered") { Toast("Hallow Keys didn't answer - the password is still kept here for now.", 5); return r; }
            return null;
        }

        // ---- the address bar: the key turns into the amber reminder
        void BuildGenButton(StackPanel inBar)
        {
            var ic = Ui.Icon("key", 12, "Amber"); ic.Margin = new Thickness(0, 0, 6, 0);
            var tx = new TextBlock { Text = ChangeRules.GenButton, FontSize = 11.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center }; tx.SetResourceReference(TextBlock.ForegroundProperty, "AmberText");
            genBtn = new Button { Content = Ui.Row(ic, tx), Style = Ui.S("Tool"), Width = double.NaN, Height = 24, Padding = new Thickness(8, 0, 8, 0), Visibility = Visibility.Collapsed, Tag = "gen-save",
                ToolTip = "You filled a strong password on this site and it isn't in Hallow Keys yet. Click to save it (or update a login)." };
            System.Windows.Automation.AutomationProperties.SetName(genBtn, ChangeRules.GenButton);
            genBtn.Click += (a, b) => { var _ = SaveGenPassword(Active); };
            inBar.Children.Insert(Math.Max(0, inBar.Children.IndexOf(keyBtn) + 1), genBtn);
        }
        void UpdateGenButton(Tab t)
        {
            if (genBtn == null) return;
            var on = GenShowsFor(t);
            genBtn.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            if (on) keyBtn.Visibility = Visibility.Collapsed;
        }
        // the suggestion list's top row while the password waits
        void KfGenReminderRow(KfState st)
        {
            var t = st.Tab; if (!GenShowsFor(t)) return;
            st.Rows.Add(new KfRow { Icon = "triangle-exclamation", Title = ChangeRules.GenRow, Sub = ChangeRules.GenRowSub, Kind = "gensave", Go = () => SaveGenPassword(t) });
        }
        public bool GenButtonShown { get { return genBtn != null && genBtn.Visibility == Visibility.Visible; } }   // tests

        // ---- the change prompt's panel: the question, the logins to pick from (several), a username box (new), one accent button
        Border ChangePanel(LoginOffer o)
        {
            var sp = new StackPanel { Margin = new Thickness(6) };
            var ic = Ui.Icon("key", 18, "AccentBrush"); ic.Margin = new Thickness(0, 2, 12, 0); ic.VerticalAlignment = VerticalAlignment.Top;
            var tx = new StackPanel();
            var ht = Ui.T(ChangeRules.Head(o), 13.5, true, "Text", 2); ht.TextWrapping = TextWrapping.Wrap; ht.Tag = "head"; tx.Children.Add(ht);
            var st = Ui.Muted(ChangeRules.Sub(o), 12, 0); st.TextWrapping = TextWrapping.Wrap; st.Tag = "sub"; tx.Children.Add(st);
            var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition());
            g.Children.Add(ic); Grid.SetColumn(tx, 1); g.Children.Add(tx); sp.Children.Add(g);
            if (o.State != "locked" && o.Items.Count > 1)
            {
                var list = new StackPanel { Margin = new Thickness(24, 10, 0, 0), Tag = "picker" };
                foreach (var it0 in o.Items) { var it = it0; list.Children.Add(PickRow(o.Pick == it.Id, "key", ChangeRules.Name(it), it.Username.Length > 0 ? it.Title : null, it.Id, () => ChangePick(it.Id))); }
                list.Children.Add(PickRow(o.Pick == "new", "user-plus", "Save as a new login", null, "new", () => ChangePick("new")));
                sp.Children.Add(list);
            }
            if (o.State != "locked" && (o.Items.Count == 0 || o.Pick == "new"))
            {
                var lb = Ui.Muted("Username or email", 11.5); lb.Margin = new Thickness(30, 10, 0, 4); sp.Children.Add(lb);
                var box = new TextBox { Style = Ui.S("Field"), Height = 32, Padding = new Thickness(10, 0, 10, 0), VerticalContentAlignment = VerticalAlignment.Center, Text = o.User ?? "", MaxLength = 500, Margin = new Thickness(30, 0, 8, 0), Tag = "e.g. you@example.com" };   // Tag: the Field style's placeholder
                System.Windows.Automation.AutomationProperties.SetName(box, "Username or email for this login");
                box.TextChanged += (a, b) => { o.User = box.Text; };
                box.KeyDown += (a, b) => { if (b.Key == Key.Enter) { b.Handled = true; var _ = AnswerLogin("save"); } };
                sp.Children.Add(box);
            }
            var go = Ui.Btn(ChangeRules.Action(o), () => { var _ = AnswerLogin("save"); }, true, o.State == "locked" ? "lock-open" : "key"); go.IsEnabled = ChangeRules.CanAnswer(o); go.Tag = "save";
            var row = o.Items.Count == 0 && o.State != "locked" ? Ui.Row(go, Ui.Btn("Never for this site", () => { var _ = AnswerLogin("never"); }), Ui.Btn("Not now", () => { var _ = AnswerLogin("later"); })) : Ui.Row(go, Ui.Btn("Not now", () => { var _ = AnswerLogin("later"); }));
            row.Margin = new Thickness(30, 12, 0, 2); foreach (FrameworkElement b in row.Children) b.Margin = new Thickness(0, 0, 8, 0);
            sp.Children.Add(row);
            if (o.State != "locked" && o.Items.Count == 1)
            {
                var other = new Button { Content = o.Pick == "new" ? "Update " + ChangeRules.Name(o.Items[0]) + " instead" : "Save as a new login instead", Style = Ui.S("Ghost"), Margin = new Thickness(24, 4, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, FontSize = 11.5, Tag = "other" };
                var one = o.Items[0].Id; other.Click += (a, b) => ChangePick(o.Pick == "new" ? one : "new"); sp.Children.Add(other);
            }
            var note = new TextBlock { Text = o.State != "locked" && o.Items.Count > 0 && o.Pick != "new" ? "Hallow Keys keeps the old password in the login's history. The browser doesn't store either." : "Hallow Keys keeps it, encrypted. The browser doesn't store it.", FontSize = 10.5, Margin = new Thickness(30, 4, 0, 0), TextWrapping = TextWrapping.Wrap };
            note.SetResourceReference(TextBlock.ForegroundProperty, "Muted"); sp.Children.Add(note);
            var fl = Ui.Flyout(sp, 420); fl.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
            return fl;
        }
        // one login to pick: a ring (the accent check when picked), the username and the login's title
        static Button PickRow(bool picked, string icon, string title, string sub, string tag, Action click)
        {
            var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) }); g.ColumnDefinitions.Add(new ColumnDefinition());
            var mark = Ui.Icon(picked ? "circle-check" : "circle", 13, picked ? "AccentBrush" : "Muted"); mark.VerticalAlignment = VerticalAlignment.Top; mark.Margin = new Thickness(0, 2, 0, 0);
            if (!picked) mark.Opacity = 0.55;
            g.Children.Add(mark);
            var tx = new StackPanel();
            var tt = Ui.T(title, 12.5, picked, "Text"); tt.TextTrimming = TextTrimming.CharacterEllipsis; tx.Children.Add(tt);
            if (!string.IsNullOrEmpty(sub)) { var sb = Ui.Muted(sub, 11.5); sb.TextTrimming = TextTrimming.CharacterEllipsis; tx.Children.Add(sb); }
            Grid.SetColumn(tx, 1); g.Children.Add(tx);
            var b = new Button { Content = g, Style = Ui.S("MenuRow"), Tag = "pick:" + tag, Padding = new Thickness(8, 5, 8, 5) };
            System.Windows.Automation.AutomationProperties.SetName(b, title + (string.IsNullOrEmpty(sub) ? "" : ", " + sub) + (picked ? ", picked" : ""));
            b.Click += (a, e) => click();
            return b;
        }

        // ---- --snap: the change prompts, the reminder in the address bar and in the list (made-up names; nothing contacted)
        public void SnapChange1284(string what)
        {
            var t = Active; t.Url = "https://myaccount.example.com/security/password"; UpdateBar();
            var a = new KeysItem { Id = "a", Title = "Example Mail", Username = "player@example.com" }; var b = new KeysItem { Id = "b", Title = "Example Mail (work)", Username = "work.player@example.com" };
            var o = new LoginOffer { Tab = t, Url = t.Url, Origin = "https://myaccount.example.com", Host = "myaccount.example.com", Site = "example.com", User = "", Kind = "change", State = "update", Native = true };
            switch (what)
            {
                case "one": o.Items = new List<KeysItem> { a }; o.Pick = "a"; break;
                case "gen": o.Items = new List<KeysItem> { a }; o.Pick = "a"; o.FromGen = true; break;
                case "pick": o.Items = new List<KeysItem> { a, b }; o.Pick = ""; break;
                case "picked": o.Items = new List<KeysItem> { a, b }; o.Pick = "b"; break;
                case "picknew": o.Items = new List<KeysItem> { a, b }; o.Pick = "new"; o.User = "new.player@example.com"; break;
                case "new": o.State = "new"; o.Pick = "new"; break;
                case "locked": o.State = "locked"; break;
            }
            SnapAddRight(ChangePanel(o), 8);
        }
        public void SnapGen1284(string what)
        {
            var t = Active; t.Url = "https://myaccount.example.com/security/password"; t.KeysItems = new List<KeysItem>(); t.GenPw = "made-up-snap"; t.GenSite = "example.com"; t.GenAt = DateTime.Now; UpdateBar();
            if (what != "list") return;
            var light = Look.IsLight;
            var page = new Grid { Tag = "mock" }; Grid.SetColumnSpan(page, 3);
            page.Background = new SolidColorBrush(light ? Color.FromRgb(0xF4, 0xF5, 0xF7) : Color.FromRgb(0x18, 0x1A, 0x20));
            var fg = new SolidColorBrush(light ? Color.FromRgb(0x22, 0x22, 0x22) : Color.FromRgb(0xE8, 0xEA, 0xF0));
            var col = new StackPanel { Width = 320, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 60, 0, 0) };
            col.Children.Add(new TextBlock { Text = "Change password", Foreground = fg, FontSize = 22, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) });
            foreach (var l in new[] { "New password", "Confirm new password" })
            {
                col.Children.Add(new TextBlock { Text = l, Foreground = fg, FontSize = 13, Margin = new Thickness(0, 12, 0, 4) });
                col.Children.Add(new Border { Height = 34, CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(light ? Color.FromRgb(0x9A, 0xA0, 0xAA) : Color.FromRgb(0x4A, 0x50, 0x5C)), Background = new SolidColorBrush(light ? Colors.White : Color.FromRgb(0x22, 0x25, 0x2C)) });
            }
            page.Children.Add(col); content.Children.Add(page);
            var st = new KfState { Tab = t, Origin = "https://myaccount.example.com", Url = t.Url, Kind = "newpw", Msg = new KfMsg { E = "focus", W = 320, H = 34 }, Head = "Hallow Keys - new password" };
            Func<Task<string>> none = () => Task.FromResult("");
            st.Rows.Add(new KfRow { Icon = "triangle-exclamation", Title = ChangeRules.GenRow, Sub = ChangeRules.GenRowSub, Kind = "gensave", Go = none });
            st.Rows.Add(new KfRow { Icon = "lock", Title = "Use a strong password", Sub = "q7#Vm2!xPa9-Rk4@Ws8e", Mono = true, Kind = "gen", Go = none });
            st.Note = "From Hallow Keys, with your generator settings. It offers to save it when you send the form.";
            var fl = Ui.Flyout(KfPanel(st, i => { }), 320);
            fl.HorizontalAlignment = HorizontalAlignment.Center; fl.VerticalAlignment = VerticalAlignment.Top; fl.Tag = "mock"; Grid.SetColumnSpan(fl, 3);
            fl.Margin = new Thickness(0, 60 + 38 + 31 + 34 + 4, 0, 0);
            content.Children.Add(fl);
        }
    }
}
