// Hallow Browser 1.26 - unit tests: the inline suggestion list's rules (what the page may say, when the list may open, the click guard,
// the rate limit, where it goes), fill on page load (OFF by default, exactly one match, https, once per load), the strong password (Hallow
// Keys' default recipe), the settings (defaults, a 1.25 file), the page scripts (no values before a pick, real events only), the
// "username first" memory, and Keys' answers for the list against the test stand-in (made-up login; never the real Keys).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace HallowBrowser.Tests
{
    public static class V126
    {
        static void Ok(bool c, string what) { Run.Ok(c, what); }
        static void Eq(object a, object b, string what) { Run.Eq(a, b, what); }
        public static void All() { Messages(); Rules(); Guards(); FillOnLoad(); Placing(); Generator(); Settings(); Scripts(); UserStep(); Answers(); }

        static KfMsg Focus(string kind) { return KeysInline.Parse("{\"e\":\"focus\",\"k\":\"" + kind + "\",\"r\":[100,200,280,34],\"s\":3}"); }

        static void Messages()
        {
            var m = Focus("login");
            Ok(m != null && m.E == "focus" && m.Kind == "login" && m.L == 100 && m.T == 200 && m.W == 280 && m.H == 34 && m.Seq == 3, "1.26 list: a focus message is read (kind, box, number)");
            Ok(KeysInline.Parse("{\"e\":\"blur\"}") != null && KeysInline.Parse("{\"e\":\"esc\"}") != null && KeysInline.Parse("{\"e\":\"down\"}") != null, "1.26 list: blur / Escape / arrow down are read");
            Ok(KeysInline.Parse("{\"e\":\"focus\",\"k\":\"password\",\"r\":[1,2,3,4]}") == null && KeysInline.Parse("{\"e\":\"fill\",\"k\":\"login\",\"r\":[1,2,3,4]}") == null, "1.26 list: an unknown kind or event is refused");
            Ok(KeysInline.Parse("{\"e\":\"focus\",\"k\":\"login\"}") == null && KeysInline.Parse("{\"e\":\"focus\",\"k\":\"login\",\"r\":[1,2,3]}") == null && KeysInline.Parse("{\"e\":\"focus\",\"k\":\"login\",\"r\":[1,2,\"x\",4]}") == null && KeysInline.Parse("{\"e\":\"focus\",\"k\":\"login\",\"r\":[1,2,-3,4]}") == null && KeysInline.Parse("{\"e\":\"move\",\"r\":[1e9,2,3,4]}") == null, "1.26 list: a missing / short / junk / negative / huge box is refused");
            Ok(KeysInline.Parse("nope") == null && KeysInline.Parse(null) == null && KeysInline.Parse("{\"e\":\"focus\",\"k\":\"login\",\"r\":[1,2,3,4],\"x\":\"" + new string('a', 3000) + "\"}") == null, "1.26 list: junk and over-long messages are refused");
        }
        static void Rules()
        {
            const string su = "https://shop.example/login", tu = "https://shop.example/login?x=1";
            Eq(KeysInline.WhyNot(true, true, true, Focus("login"), su, tu), null, "1.26 list: a login box on the tab's own page opens the list");
            Ok(KeysInline.WhyNot(false, true, true, Focus("login"), su, tu) != null, "1.26 list: not with Hallow Keys autofill off");
            Ok(KeysInline.WhyNot(true, false, true, Focus("login"), su, tu) != null, "1.26 list: not with suggestions off");
            Ok(KeysInline.WhyNot(true, true, true, Focus("login"), "https://evil.example/", tu) != null, "1.26 list: a message from another origin than the tab's is refused");
            Ok(KeysInline.WhyNot(true, true, true, Focus("login"), "javascript:alert(1)", "javascript:alert(1)") != null && KeysInline.WhyNot(true, true, true, Focus("login"), "file:///C:/x.html", "file:///C:/x.html") != null, "1.26 list: never for a page that isn't http(s)");
            Eq(KeysInline.WhyNot(true, true, true, Focus("login"), "http://shop.example/", "http://shop.example/"), null, "1.26 list: logins on http pages as Hallow Keys' rules say (Keys never sends an https login to an http page)");
            Ok(KeysInline.WhyNot(true, true, true, Focus("card"), "http://shop.example/", "http://shop.example/") != null && KeysInline.WhyNot(true, true, true, Focus("identity"), "http://shop.example/", "http://shop.example/") != null, "1.26 list: cards and contact info only on https pages");
            Ok(KeysInline.WhyNot(true, true, true, Focus("newpw"), "http://shop.example/", "http://shop.example/") != null && KeysInline.WhyNot(true, true, false, Focus("newpw"), su, tu) != null, "1.26 list: strong passwords only on https and only with that switch on");
            Eq(KeysInline.WhyNot(true, true, true, Focus("otp"), su, tu), null, "1.26 list: a 2FA box opens the list");
            Ok(KeysInline.WhyNot(true, true, true, KeysInline.Parse("{\"e\":\"blur\"}"), su, tu) != null, "1.26 list: only a focus opens it");
        }
        static void Guards()
        {
            var t0 = new DateTime(2026, 11, 29, 12, 0, 0);
            Ok(!KeysInline.ClickOk(t0, t0.AddMilliseconds(120)) && !KeysInline.ClickOk(t0, t0.AddMilliseconds(399)) && KeysInline.ClickOk(t0, t0.AddMilliseconds(400)) && KeysInline.ClickOk(t0, t0.AddSeconds(3)), "1.26 list: a click within 0.4 s of the list appearing / moving is ignored");
            var q = new Queue<DateTime>(); int ok = 0;
            for (int i = 0; i < 20; i++) if (KeysInline.RateOk(q, t0.AddMilliseconds(i * 10))) ok++;
            Ok(ok == KeysInline.MaxPerSecond, "1.26 list: at most " + KeysInline.MaxPerSecond + " lists a second (" + ok + ")");
            Ok(KeysInline.RateOk(q, t0.AddSeconds(2)), "1.26 list: and again a moment later");
        }
        static void FillOnLoad()
        {
            Ok(!new BrowserSettings().KeysFillOnLoad, "1.26 fill on load: OFF by default");
            Ok(!KeysInline.FillOnLoadOk(true, false, 1, "https://shop.example/", null), "1.26 fill on load: nothing while the setting is off");
            Ok(KeysInline.FillOnLoadOk(true, true, 1, "https://shop.example/", null), "1.26 fill on load: on, exactly one login, https = filled");
            Ok(!KeysInline.FillOnLoadOk(true, true, 2, "https://shop.example/", null) && !KeysInline.FillOnLoadOk(true, true, 0, "https://shop.example/", null), "1.26 fill on load: never with two logins (or none)");
            Ok(!KeysInline.FillOnLoadOk(true, true, 1, "http://shop.example/", null), "1.26 fill on load: never on http pages");
            Ok(!KeysInline.FillOnLoadOk(true, true, 1, "https://shop.example/", "https://shop.example/"), "1.26 fill on load: once per page load");
            Ok(!KeysInline.FillOnLoadOk(false, true, 1, "https://shop.example/", null), "1.26 fill on load: not with Hallow Keys autofill off");
        }
        static void Placing()
        {
            var m = Focus("login");
            var p = KeysInline.Place(m, 1, 1200, 700, 300, 150);
            Ok(p.X == 100 && p.Y == 238, "1.26 list: under the box (" + p + ")");
            var z = KeysInline.Place(m, 1.5, 1200, 700, 300, 150);
            Ok(z.X == 150 && z.Y == 355, "1.26 list: page zoom counted (" + z + ")");
            var low = KeysInline.Parse("{\"e\":\"focus\",\"k\":\"login\",\"r\":[1100,600,280,34]}");
            var q = KeysInline.Place(low, 1, 1200, 700, 300, 150);
            Ok(q.X == 900 && q.Y == 600 - 150 - 4, "1.26 list: kept inside the view, above the box when there's no room below (" + q + ")");
        }
        static void Generator()
        {
            var seen = new HashSet<string>(); bool strong = true;
            for (int i = 0; i < 200; i++) { var p = KeysInline.Generate(); strong &= KeysInline.Strong(p) && p.Length == 20; seen.Add(p); }
            Ok(strong, "1.26 strong password: 20 characters with lower, upper, digits and symbols from Hallow Keys' sets (no look-alikes)");
            Ok(seen.Count == 200, "1.26 strong password: different every time");
            var all = string.Concat(Enumerable.Range(0, 300).Select(i => KeysInline.Generate()));
            Ok(!all.Any(c => "lIO01".IndexOf(c) >= 0), "1.26 strong password: no l, I, O, 0 or 1");
            var counts = all.GroupBy(c => c).Select(g => g.Count()).ToList();
            Ok(counts.Count == (KeysInline.Lower + KeysInline.Upper + KeysInline.Digits + KeysInline.Symbols).Length && counts.Min() > 20, "1.26 strong password: every character shows up (" + counts.Count + " kinds, rarest " + counts.Min() + " of 6000)");
        }
        static void Settings()
        {
            var s = new BrowserSettings(); s.Fix();
            Ok(s.KeysInline && !s.KeysFillOnLoad && s.KeysSuggestGen, "1.26 settings: list on, fill on load OFF, strong passwords on");
            var f = Path.Combine(BrowserSettings.TestDir ?? Path.GetTempPath(), "settings-125.json");
            File.WriteAllText(f, "{\"Search\":\"duckduckgo\",\"KeysOn\":true,\"SaveLogins\":true}");
            var o = BrowserSettings.LoadFrom(f);
            Ok(o.KeysInline && !o.KeysFillOnLoad && o.KeysSuggestGen && o.KeysOn, "1.26 settings: a 1.25 file gets the same defaults");
            Eq(SettingsLayout.SectionOf("Passwords"), "Privacy & security", "1.26 settings: Passwords sits in Privacy & security");
        }
        static void Scripts()
        {
            var lib = KeysFill.Library;
            Ok(lib.Contains("case 'watch'") && lib.Contains("case 'login'") && lib.Contains("case 'gen'") && lib.Contains("hallow:kf"), "1.26 page script: watch / login / gen are there");
            Ok(!lib.Contains("localStorage") && !lib.Contains("fetch(") && !lib.Contains("XMLHttpRequest") && !lib.Contains("sendBeacon"), "1.26 page script: talks only to the browser");
            var w = lib.Substring(lib.IndexOf("function watch("), lib.IndexOf("function target(") - lib.IndexOf("function watch("));
            Ok(w.Contains("isTrusted") && !w.Contains(".value") && w.Contains("inlineKind"), "1.26 page script: the watcher sends only the kind and the box (real events only, never a value)");
            Ok(lib.Contains("writable: false, configurable: false"), "1.26 page script: the page can't swap the box the fill goes into once the watcher is there");
            var sc = KeysFill.Script("https://a.example", "login", new Dictionary<string, object> { { "username", "u\"</script>" }, { "password", "p'\\x" } });
            Ok(sc.Contains("\"https://a.example\",\"login\",{\"username\":\"u\\\"\\u003c/script\\u003e\",\"password\":\"p\\u0027\\\\x\"}"), "1.26 page script: the values are JSON-encoded into the one call");
            var cs = KeysLink.CaptureScript;
            Ok(cs.Contains("window.top!==window") && cs.Contains("isTrusted") && cs.Contains("hallow:login-user") && cs.Contains("isNew") && cs.Contains("vis(e)"), "1.26 save offer: sign-up forms offer the new password, only visible boxes, a username-first page's username");
        }
        static void UserStep()
        {
            var now = DateTime.Now;
            Ok(KeysInline.UserStepOk("https://a.example", now.AddMinutes(1), "https://a.example", now), "1.26 save offer: the username from the page before (same site, 3 minutes)");
            Ok(!KeysInline.UserStepOk("https://a.example", now.AddMinutes(1), "https://b.example", now) && !KeysInline.UserStepOk("https://a.example", now.AddMinutes(-1), "https://a.example", now) && !KeysInline.UserStepOk(null, now.AddMinutes(1), "https://a.example", now), "1.26 save offer: never for another site or after 3 minutes");
        }
        static void Answers()
        {
            var keys = new FakeKeys(); keys.SavedUrl = "https://login.example"; keys.Start();
            try
            {
                var a = KeysLink.MatchFor("https://login.example/signin", "login");
                Ok(a.State == "ok" && a.Logins.Count == 1 && a.Logins[0].Username == FakeKeys.User, "1.26 list: Keys' logins for the page (titles and usernames only)");
                Ok(KeysLink.MatchFor("https://other.example/", "login").Logins.Count == 0, "1.26 list: nothing for another site");
                Eq(KeysLink.MatchFor("javascript:alert(1)", "login").State, "off", "1.26 list: never asks for a page that isn't http(s)");
                keys.Locked = true;
                Eq(KeysLink.MatchFor("https://login.example/signin", "login").State, "locked", "1.26 list: Keys locked = \"Unlock Hallow Keys\"");
                Eq(KeysLink.Allowed().State, "locked", "1.26 settings: Keys locked is shown");
                keys.Locked = false;
                KeysAllow al = null;   // the stand-in serves one connection at a time: a request that lands between two of them is tried again
                for (int i = 0; i < 5 && (al == null || al.State != "ready" || al.Logins == null); i++) { Thread(150); al = KeysLink.Allowed(); }
                Ok(al.State == "ready" && al.Logins == true, "1.26 settings: what Keys allows (logins on): " + al.State + " " + al.Logins + " " + al.Cards);
            }
            finally { keys.Stop(); }
            Thread(300);
            Eq(KeysLink.MatchFor("https://login.example/signin", "login").State, "none", "1.26 list: Keys not running = no list");
        }
        static void Thread(int ms) { System.Threading.Thread.Sleep(ms); }
    }
}
