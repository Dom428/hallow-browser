// Hallow Browser 1.27 - unit tests: Hallow Keys 2.23's three requests from the browser's side - "generate" (Keys' password, and 1.26's
// recipe when Keys is older / locked / not running), "prefs" (all of Keys' switches, and 1.26's probe for an older Keys), learn as you go
// (what Keys' "nosite" may say, when the browser may ask and answer, the prompt's words, the add-website request) - against the test
// stand-in (made-up logins; never the real Keys); and the inline list's placing (scrolled out of view, more room above, width with zoom).
using System;
using System.Collections.Generic;
using System.Linq;

namespace HallowBrowser.Tests
{
    public static class V127
    {
        static void Ok(bool c, string what) { Run.Ok(c, what); }
        static void Eq(object a, object b, string what) { Run.Eq(a, b, what); }
        public static void All() { NoSite(); LearnRules(); Words(); GenRules(); PrefsAnswer(); Lines(); Placing(); Messages(); Version(); Answers(); }

        static Dictionary<string, object> Ns(string site, string id = "abc") { return new Dictionary<string, object> { { "id", id }, { "title", "Old Forum" }, { "username", "player@example.com" }, { "site", site }, { "host", "www." + site }, { "why", "You signed in with its password" } }; }

        static void NoSite()
        {
            var n = KeysLearn.Parse(Ns("forum.example"), "https://www.forum.example/login");
            Ok(n != null && n.Id == "abc" && n.Title == "Old Forum" && n.Username == "player@example.com" && n.Site == "forum.example" && n.Host == "www.forum.example", "1.27 learn: Keys' nosite is read (id, title, username, site, host)");
            Ok(KeysLearn.Parse(Ns("other.example"), "https://www.forum.example/login") == null, "1.27 learn: a nosite naming another site than the page's is refused");
            Ok(KeysLearn.Parse(Ns("forum.example"), "http://www.forum.example/login") == null, "1.27 learn: never for an http page");
            Ok(KeysLearn.Parse(Ns("forum.example", ""), "https://forum.example/") == null && KeysLearn.Parse("junk", "https://forum.example/") == null && KeysLearn.Parse(null, "https://forum.example/") == null, "1.27 learn: no id / junk / nothing = no prompt");
            var co = KeysLearn.Parse(Ns("shop.co.uk"), "https://login.shop.co.uk/");
            Ok(co != null && co.Site == "shop.co.uk", "1.27 learn: sites by registrable domain (co.uk)");
            var odd = Ns("forum.example"); odd["title"] = "A\u0007" + new string('x', 400); odd["username"] = null;
            var o2 = KeysLearn.Parse(odd, "https://forum.example/");
            Ok(o2 != null && o2.Title.Length == 120 && !o2.Title.Any(char.IsControl) && o2.Username == "", "1.27 learn: long titles are cut, control characters dropped, a missing username is empty");
        }
        static void LearnRules()
        {
            const string u = "https://forum.example/login";
            Eq(KeysLearn.WhyNot(true, false, u, u, null), null, "1.27 learn: the tab's own https page may ask");
            Ok(KeysLearn.WhyNot(false, false, u, u, null) != null, "1.27 learn: not with Hallow Keys autofill off");
            Ok(KeysLearn.WhyNot(true, true, u, u, null) != null, "1.27 learn: never in a private window");
            Ok(KeysLearn.WhyNot(true, false, "http://forum.example/login", "http://forum.example/login", null) != null, "1.27 learn: only on https pages");
            Ok(KeysLearn.WhyNot(true, false, "https://ads.example/frame", u, null) != null, "1.27 learn: not for a page that isn't the tab's own (another origin)");
            Ok(KeysLearn.WhyNot(true, false, u, u, u) != null && KeysLearn.WhyNot(true, false, u, u, "https://forum.example/other") == null, "1.27 learn: at most once per page load");
            Eq(KeysLearn.WhyNotAnswer(u, true, "https://www.forum.example/welcome"), null, "1.27 learn: after a sign-in the page may move on within the same site");
            Ok(KeysLearn.WhyNotAnswer(u, true, "https://evil.example/") != null, "1.27 learn: ...but not to another site (nothing is added)");
            Ok(KeysLearn.WhyNotAnswer(u, false, "https://www.forum.example/login") != null && KeysLearn.WhyNotAnswer(u, false, "https://forum.example/x") == null, "1.27 learn: from the key menu: the same origin only");
            Ok(KeysLearn.WhyNotAnswer(u, true, "http://forum.example/welcome") != null && KeysLearn.WhyNotAnswer(u, true, null) != null, "1.27 learn: never answered for an http page (or none)");
        }
        static void Words()
        {
            var n = KeysLearn.Parse(Ns("forum.example"), "https://forum.example/");
            Eq(KeysLearn.Prompt(n), "Add forum.example to Old Forum?", "1.27 learn: the question");
            Ok(KeysLearn.Detail(n, true).Contains("You signed in with this login's password") && KeysLearn.Detail(n, false).EndsWith("You signed in with its password."), "1.27 learn: the line under it (after a sign-in / from the key menu)");
        }
        static void GenRules()
        {
            Ok(KeysLearn.GenOk("Cobalt-Lantern-Orbit-Meadow-Tide7") && KeysLearn.GenOk("q7#Vm2!xPa9-Rk4@Ws8e"), "1.27 generate: a password or a passphrase from Keys is offered");
            Ok(!KeysLearn.GenOk(null) && !KeysLearn.GenOk("") && !KeysLearn.GenOk("abc") && !KeysLearn.GenOk(new string('a', 300)) && !KeysLearn.GenOk("ab\ncd") && !KeysLearn.GenOk(" padded "), "1.27 generate: nothing, too short, too long, invisible characters or spaces at the ends are refused");
            var l = KeysLink.Local("test");
            Ok(l.From == "local" && KeysInline.Strong(l.Password) && l.Why == "test", "1.27 generate: the fallback is 1.26's recipe");
        }
        static void PrefsAnswer()
        {
            var full = new Dictionary<string, object> { { "ok", true }, { "running", true }, { "locked", false }, { "logins", true }, { "totp", false }, { "cards", true }, { "contacts", false }, { "instantLogin", true }, { "saveNew", false }, { "saveUpdate", true } };
            var a = KeysLink.FromPrefs(full);
            Ok(a != null && a.FromPrefs && a.State == "ready" && a.Logins == true && a.Totp == false && a.Cards == true && a.Contacts == false && a.Instant == true && a.SaveNew == false && a.SaveUpdate == true, "1.27 prefs: all seven switches are read");
            full["locked"] = true; Eq(KeysLink.FromPrefs(full).State, "locked", "1.27 prefs: answered while locked too");
            Ok(KeysLink.FromPrefs(new Dictionary<string, object> { { "ok", false }, { "msg", "Not a web page" } }) == null && KeysLink.FromPrefs(new Dictionary<string, object> { { "ok", false }, { "locked", true } }) == null && KeysLink.FromPrefs(null) == null, "1.27 prefs: an older Keys' answer -> 1.26's probe");
            Ok(KeysLink.FromPrefs(new Dictionary<string, object> { { "ok", true }, { "logins", "yes" } }) == null, "1.27 prefs: booleans only");
        }
        static void Lines()
        {
            var p = KeysLearn.AllowLines(new KeysAllow { State = "ready", FromPrefs = true, Logins = true, Totp = true, Cards = false, Contacts = false, Instant = false, SaveNew = true, SaveUpdate = true }).Select(x => x.Item1).ToList();
            Ok(p.Count == 7 && p[0] == "Logins: on" && p[1] == "2FA codes: on" && p[2] == "Cards: off in Hallow Keys" && p[4] == "Instant login: off in Hallow Keys" && p[5] == "Offer to save new logins: on" && p[6] == "Offer to update changed passwords: on", "1.27 settings: Keys 2.23 - all seven switches: " + string.Join("; ", p));
            var lk = KeysLearn.AllowLines(new KeysAllow { State = "locked", FromPrefs = true, Logins = true }).Select(x => x.Item1).ToList();
            Ok(lk.Count == 8 && lk[0] == "Hallow Keys is locked", "1.27 settings: a locked Keys 2.23 still shows its switches");
            var old = KeysLearn.AllowLines(new KeysAllow { State = "ready", Logins = true, Cards = true, Contacts = false }).Select(x => x.Item1).ToList();
            Ok(old.Count == 4 && old[3].StartsWith("2FA codes, Instant login"), "1.27 settings: an older Keys - 1.26's lines");
            Ok(KeysLearn.AllowLines(new KeysAllow { State = "locked" }).Single().Item1 == "Hallow Keys is locked" && KeysLearn.AllowLines(new KeysAllow { State = "off" }).Single().Item1 == "Hallow Keys isn't running" && KeysLearn.AllowLines(null).Single().Item1.StartsWith("Asking"), "1.27 settings: locked (older Keys) / not running / asking");
        }
        static void Placing()
        {
            var m = KeysInline.Parse("{\"e\":\"focus\",\"k\":\"login\",\"r\":[100,200,280,34]}");
            Ok(KeysInline.InView(m, 1, 1200, 700), "1.27 list: a box in the view");
            Ok(!KeysInline.InView(KeysInline.Parse("{\"e\":\"move\",\"r\":[100,-40,280,34]}"), 1, 1200, 700) && !KeysInline.InView(KeysInline.Parse("{\"e\":\"move\",\"r\":[100,705,280,34]}"), 1, 1200, 700), "1.27 list: scrolled out of the view above / below = hidden");
            Ok(KeysInline.InView(KeysInline.Parse("{\"e\":\"move\",\"r\":[100,-20,280,34]}"), 1, 1200, 700), "1.27 list: partly in view = still shown");
            Ok(!KeysInline.InView(KeysInline.Parse("{\"e\":\"move\",\"r\":[100,500,280,34]}"), 2, 1200, 700) && KeysInline.InView(KeysInline.Parse("{\"e\":\"move\",\"r\":[100,500,280,34]}"), 1, 1200, 700), "1.27 list: page zoom counted for being in view");
            // fits on neither side: the side with more room (1.26 always went below, over the box near the bottom)
            var low = KeysInline.Parse("{\"e\":\"focus\",\"k\":\"login\",\"r\":[100,280,280,34]}");
            var p = KeysInline.Place(low, 1, 1200, 400, 300, 320);
            Ok(p.Y == 0, "1.27 list: no room on either side and more above -> at the top (" + p + ")");
            var hi = KeysInline.Parse("{\"e\":\"focus\",\"k\":\"login\",\"r\":[100,60,280,34]}");
            var q = KeysInline.Place(hi, 1, 1200, 400, 300, 320);
            Ok(q.Y == 98, "1.27 list: ...and more below -> under the box (" + q + ")");
            var r = KeysInline.Place(m, 1, 1200, 700, 300, 150);
            Ok(r.X == 100 && r.Y == 238, "1.27 list: 1.26's place under the box is unchanged (" + r + ")");
            var narrow = KeysInline.Place(m, 1, 250, 700, 300, 150);
            Ok(narrow.X == 0, "1.27 list: a view narrower than the list -> from its left edge (" + narrow + ")");
            Eq(KeysInline.Width(m, 1, 1200), 280.0, "1.27 list: as wide as the box");
            Eq(KeysInline.Width(m, 1.25, 1200), 350.0, "1.27 list: page zoom counted for the width");
            Eq(KeysInline.Width(KeysInline.Parse("{\"e\":\"move\",\"r\":[0,0,40,34]}"), 1, 1200), 260.0, "1.27 list: at least 260 wide");
            Eq(KeysInline.Width(m, 1, 240), 232.0, "1.27 list: never wider than a narrow view");
        }
        static void Messages()
        {
            Ok(KeysInline.Parse("{\"e\":\"up\"}") != null, "1.27 list: arrow up is read (the last row)");
            Ok(KeysFill.Library.Contains("ArrowUp") && KeysFill.Library.Contains("e: 'up'"), "1.27 page script: arrow up in the box goes to the list");
        }
        static void Version()
        {
            Eq(Program.Version, "1.27", "1.27: version");
            var a = typeof(Program).Assembly;
            var fv = (System.Reflection.AssemblyFileVersionAttribute)Attribute.GetCustomAttribute(a, typeof(System.Reflection.AssemblyFileVersionAttribute));
            Eq(a.GetName().Version.ToString(), "1.27.0.0", "1.27: assembly version");
            Eq(fv == null ? null : fv.Version, "1.27.0.0", "1.27: file version (1.26 once shipped with the old one)");
        }
        static void Answers()
        {
            var keys = new FakeKeys(); keys.SavedUrl = "https://login.example"; keys.Start();
            try
            {
                var g0 = KeysLink.Generate();
                Ok(g0.From == "local" && KeysInline.Strong(g0.Password) && g0.Why.Contains("older"), "1.27 generate: an older Keys -> 1.26's recipe (" + g0.Why + ")");
                var a0 = KeysLink.Allowed();
                Ok(a0 != null && !a0.FromPrefs && a0.State == "ready", "1.27 prefs: an older Keys -> 1.26's probe");
                Ok(KeysLink.MatchLearn("https://learn.example/login") == null, "1.27 learn: an older Keys never says nosite");
                keys.New223 = true;
                var g1 = KeysLink.Generate();
                Ok(g1.From == "keys" && g1.Password == keys.GenAnswer && g1.Why == null, "1.27 generate: Hallow Keys 2.23's password");
                keys.GenAnswer = "x"; Eq(KeysLink.Generate().From, "local", "1.27 generate: a non-password answer -> made on this PC"); keys.GenAnswer = "Made-up-Keys-Generated-PW-127";
                var a1 = KeysLink.Allowed();
                Ok(a1.FromPrefs && a1.State == "ready" && a1.Logins == true && a1.Totp == true && a1.Cards == false && a1.SaveUpdate == false, "1.27 prefs: Hallow Keys 2.23's switches");
                keys.Locked = true;
                var g2 = KeysLink.Generate(); var a2 = KeysLink.Allowed();
                Ok(g2.From == "local" && g2.Why.Contains("locked"), "1.27 generate: Keys locked -> made on this PC");
                Ok(a2.FromPrefs && a2.State == "locked" && a2.Logins == true, "1.27 prefs: Keys locked - its switches still shown");
                keys.Locked = false;
                keys.NoSite = Ns("learn.example", "t9");
                var ns = KeysLink.MatchLearn("https://learn.example/login");
                Ok(ns != null && ns.Id == "t9" && ns.Site == "learn.example", "1.27 learn: the key menu's match with learn -> the prompt's login");
                Ok(KeysLink.MatchLearn("http://learn.example/login") == null && KeysLink.MatchLearn("https://other.example/") == null, "1.27 learn: never asked for http; a nosite for another site is dropped");
                var n0 = keys.Count("add-website");
                Ok(KeysLink.AddWebsite("http://learn.example/", "t9", "add") == null && KeysLink.AddWebsite("https://learn.example/", "t9", "delete") == null && keys.Count("add-website") == n0, "1.27 learn: add-website is never sent for http or an unknown action");
                var r = KeysLink.AddWebsite("https://learn.example/welcome", "t9", "add");
                Ok(r != null && KeysLink.IsOk(r) && KeysLink.Get(r, "state") == "added" && keys.Log.Any(x => x == "add-website add top=True"), "1.27 learn: add-website sends the tab's https address, top: true and the action");
            }
            finally { keys.Stop(); }
            System.Threading.Thread.Sleep(300);
            var g3 = KeysLink.Generate();
            Ok(g3.From == "local" && KeysInline.Strong(g3.Password), "1.27 generate: Keys not running -> made on this PC");
        }
    }
}
