// Hallow Browser 1.28.4 - unit tests: password change pages without a username box and the "Unsaved password" reminder. The page's message
// (kind "change", the current password, a username hint; junk refused), Keys 2.26.1's answer (logins, its pick, same / off / locked) and an
// older Keys' (the logins from "match"), which login is picked first, the prompt's words, when the reminder shows (30 minutes, the same site,
// not while a prompt is open for it) and that waiting passwords stay out of crash reports. Made-up names only.
using System;
using System.Collections.Generic;
using System.Linq;

namespace HallowBrowser.Tests
{
    public static class V1284
    {
        static void Ok(bool c, string what) { Run.Ok(c, what); }
        static void Eq(object a, object b, string what) { Run.Eq(a, b, what); }
        public static void All() { Version(); Message(); Script(); FromKeys(); Picks(); Words(); Reminder(); Secrets(); }

        static void Version()
        {
            Ok(new System.Version(Program.Version) >= new System.Version("1.28.4"), "1.28.4: version (1.28.4 or later - V129Tests checks the exact one)");
            var a = typeof(Program).Assembly;
            var fv = (System.Reflection.AssemblyFileVersionAttribute)Attribute.GetCustomAttribute(a, typeof(System.Reflection.AssemblyFileVersionAttribute));
            Eq(a.GetName().Version.ToString(), V129.Four(Program.Version), "1.28.4: assembly version = the version");
            Eq(fv == null ? null : fv.Version, V129.Four(Program.Version), "1.28.4: file version = the version");
        }
        static void Message()
        {
            var m = ChangeRules.Parse("{\"u\":\"\",\"p\":\"made-up-New-1\",\"k\":\"change\",\"c\":\"made-up-old\",\"h\":\"player@example.test\"}");
            Ok(m != null && m.Kind == "change" && m.User == "" && m.Pass == "made-up-New-1" && m.Current == "made-up-old" && m.Hint == "player@example.test", "1.28.4 message: a change page - new password, current password, hint");
            m = ChangeRules.Parse("{\"u\":\"player@example.test\",\"p\":\"made-up\"}");
            Ok(m != null && m.Kind == "" && m.User == "player@example.test" && m.Current == "" && m.Hint == "", "1.28.4 message: a sign-in as before");
            Eq(ChangeRules.Parse("{\"u\":\"\",\"p\":\"x\",\"k\":\"delete-everything\"}").Kind, "", "1.28.4 message: an unknown kind is just a login");
            Eq(ChangeRules.Parse("{\"u\":\"\",\"p\":\"same-one\",\"k\":\"change\",\"c\":\"same-one\"}").Current, "", "1.28.4 message: a current password equal to the new one is dropped");
            Ok(ChangeRules.Parse("{\"u\":\"\",\"p\":\"\",\"k\":\"change\"}") == null, "1.28.4 message: no password - refused");
            Ok(ChangeRules.Parse("{\"u\":\"\",\"p\":\"x\",\"c\":\"" + new string('a', 1001) + "\"}") == null, "1.28.4 message: a huge current password - refused");
            Ok(ChangeRules.Parse("{\"u\":\"\",\"p\":\"x\",\"h\":\"" + new string('a', 501) + "\"}") == null, "1.28.4 message: a huge hint - refused");
            Ok(ChangeRules.Parse("not json") == null && ChangeRules.Parse(null) == null, "1.28.4 message: junk - refused");
            var old = KeysLink.ParseLogin("{\"u\":\"\",\"p\":\"made-up\",\"k\":\"change\"}");
            Ok(old != null && old.Item2 == "made-up", "1.28.4 message: the 1.5 parser still reads it");
        }
        static void Script()
        {
            var s = KeysLink.CaptureScript;
            Ok(s.Contains("res.k='change'") && s.Contains("if(chg&&!u)"), "1.28.4 page script: a new-password form without a username box is a change");
            Ok(s.Contains("res.c=cu.value") && s.Contains("res.h=h.value"), "1.28.4 page script: the current password box and a hidden username hint go with it");
            Ok(s.Contains("var subm=") && s.Contains("show|hide|cancel|back|generate"), "1.28.4 page script: only a submit-looking button sends a change at once (not Show password)");
            Ok(s.Contains("var cleared=") && s.Contains("typed!==t0||n>24"), "1.28.4 page script: the boxes cleared after a click count (6 s, not after typing)");
            Ok(s.Contains("e.isTrusted") && s.Contains("window.top!==window"), "1.28.4 page script: real events only, top frame only");
            Ok(s.Contains("post('hallow:login-user"), "1.28.4 page script: the username-first step is still sent");
        }
        static Dictionary<string, object> D(params object[] kv) { var d = new Dictionary<string, object>(); for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1]; return d; }
        static System.Collections.ArrayList Items(params string[] idUserTitle)
        {
            var l = new System.Collections.ArrayList();
            for (int i = 0; i + 2 < idUserTitle.Length; i += 3) l.Add(D("id", idUserTitle[i], "username", idUserTitle[i + 1], "title", idUserTitle[i + 2]));
            return l;
        }
        static void FromKeys()
        {
            Func<List<KeysItem>> none = () => { throw new Exception("match asked"); };
            var a = ChangeRules.FromKeys(D("ok", true, "change", true, "state", "change", "items", Items("a", "player@example.test", "Mail", "b", "work@example.test", "Mail (work)"), "pick", "b"), none);
            Ok(a.Native && a.State == "change" && a.Items.Count == 2 && a.Pick == "b" && a.Items[1].Username == "work@example.test", "1.28.4 Keys 2.26.1: two logins, Keys' pick");
            a = ChangeRules.FromKeys(D("ok", true, "change", true, "state", "change", "items", Items("a", "p", "T"), "pick", "zzz"), none);
            Eq(a.Pick, "", "1.28.4 Keys: a pick that isn't one of the logins is ignored");
            Eq(ChangeRules.FromKeys(D("ok", true, "change", true, "state", "change", "items", new System.Collections.ArrayList()), none).State, "new", "1.28.4 Keys: change without logins = new");
            Eq(ChangeRules.FromKeys(D("ok", true, "change", true, "state", "same", "items", Items("a", "p", "T"), "pick", "a"), none).State, "same", "1.28.4 Keys: already saved");
            Eq(ChangeRules.FromKeys(D("ok", true, "change", true, "state", "off"), none).State, "off", "1.28.4 Keys: saving switched off");
            Eq(ChangeRules.FromKeys(D("ok", true, "change", true, "state", "weird"), none).State, "no", "1.28.4 Keys: an odd state = nothing");
            Eq(ChangeRules.FromKeys(D("ok", false, "locked", true), none).State, "locked", "1.28.4 Keys: locked");
            Eq(ChangeRules.FromKeys(null, none).State, "off", "1.28.4 Keys: no answer");
            var dup = ChangeRules.FromKeys(D("ok", true, "change", true, "state", "change", "items", Items("a", "p", "T", "a", "p", "T", "", "q", "U")), none);
            Eq(dup.Items.Count, 1, "1.28.4 Keys: duplicate and empty ids dropped");
            var many = new List<string>(); for (int i = 0; i < 40; i++) { many.Add("id" + i); many.Add("u" + i); many.Add("t" + i); }
            Eq(ChangeRules.FromKeys(D("ok", true, "change", true, "state", "change", "items", Items(many.ToArray())), none).Items.Count, ChangeRules.MaxItems, "1.28.4 Keys: at most 30 logins");
            // an older Keys (2.26): answers as a plain save-check - the logins come from "match"
            var fromMatch = new List<KeysItem> { new KeysItem { Id = "m1", Username = "player@example.test", Title = "Mail" } };
            a = ChangeRules.FromKeys(D("ok", true, "state", "new"), () => fromMatch);
            Ok(!a.Native && a.State == "change" && a.Items.Count == 1 && a.Items[0].Id == "m1", "1.28.4 older Keys: the site's logins from match");
            Eq(ChangeRules.FromKeys(D("ok", true, "state", "new"), () => new List<KeysItem>()).State, "new", "1.28.4 older Keys: none - a new login");
            Eq(ChangeRules.FromKeys(D("ok", true, "state", "same"), none).State, "same", "1.28.4 older Keys: same (match not asked)");
            Eq(ChangeRules.FromKeys(D("ok", true, "state", "off"), () => new List<KeysItem>()).State, "off", "1.28.4 older Keys: off and no logins");
        }
        static void Picks()
        {
            var a = new ChangeAnswer { State = "change", Items = new List<KeysItem> { new KeysItem { Id = "a", Username = "player@example.test", Title = "Mail" }, new KeysItem { Id = "b", Username = "Work@Example.test", Title = "Mail (work)" } } };
            Eq(ChangeRules.FirstPick(a, null), "", "1.28.4 pick: two logins, no clue - you pick");
            Eq(ChangeRules.FirstPick(a, " work@example.TEST "), "b", "1.28.4 pick: a hidden username hint (any case)");
            Eq(ChangeRules.FirstPick(a, "someone@else.test"), "", "1.28.4 pick: a hint that names none");
            a.Pick = "a"; Eq(ChangeRules.FirstPick(a, "work@example.test"), "a", "1.28.4 pick: Keys' pick (the current password) wins over the hint");
            Eq(ChangeRules.FirstPick(new ChangeAnswer { Items = new List<KeysItem> { new KeysItem { Id = "x", Username = "", Title = "T" } } }, null), "x", "1.28.4 pick: one login - that one");
            Eq(ChangeRules.FirstPick(new ChangeAnswer(), "p@example.test"), "new", "1.28.4 pick: no logins - a new one");
        }
        static void Words()
        {
            var one = new KeysItem { Id = "a", Username = "player@example.test", Title = "Mail" };
            var o = new LoginOffer { Kind = "change", State = "update", Site = "example.test", Items = new List<KeysItem> { one }, Pick = "a" };
            Eq(ChangeRules.Head(o), "Update the password for player@example.test on example.test?", "1.28.4 words: one login");
            Eq(ChangeRules.Action(o), "Update", "1.28.4 words: Update"); Ok(ChangeRules.CanAnswer(o), "1.28.4: one login - can answer");
            o.Items.Add(new KeysItem { Id = "b", Username = "", Title = "Old mail" }); o.Pick = "";
            Eq(ChangeRules.Head(o), "Update the password on example.test?", "1.28.4 words: several logins");
            Ok(!ChangeRules.CanAnswer(o), "1.28.4: several, nothing picked - Update waits for a pick");
            o.Pick = "b"; Ok(ChangeRules.CanAnswer(o), "1.28.4: picked - can answer"); Eq(ChangeRules.Name(o.Items[1]), "Old mail", "1.28.4 words: a login without a username by its title");
            o.Pick = "zzz"; Ok(!ChangeRules.CanAnswer(o), "1.28.4: a pick that isn't a login can't be answered");
            o.Pick = "new"; Eq(ChangeRules.Head(o), "Save to Hallow Keys?", "1.28.4 words: save as a new login"); Eq(ChangeRules.Action(o), "Save", "1.28.4 words: Save");
            var n = new LoginOffer { Kind = "change", State = "new", Site = "example.test", Pick = "new" };
            Ok(ChangeRules.Sub(n).Contains("no username box"), "1.28.4 words: no login - says why the username box is there");
            n.State = "locked"; Eq(ChangeRules.Action(n), "Continue", "1.28.4 words: locked - Continue"); Ok(ChangeRules.CanAnswer(n), "1.28.4: locked - Continue can be clicked");
            Eq(ChangeRules.Site("https://myaccount.google.com/signinoptions/password"), "google.com", "1.28.4: myaccount.google.com is google.com");
            Eq(ChangeRules.Site("https://accounts.google.com/"), "google.com", "1.28.4: accounts.google.com is google.com");
        }
        static void Reminder()
        {
            var now = new DateTime(2026, 12, 1, 12, 0, 0); var url = "https://myaccount.example.test/password";
            Ok(ChangeRules.GenShows(true, false, "pw", "example.test", now.AddMinutes(-5), now, url, false), "1.28.4 reminder: shows on the same site");
            Ok(ChangeRules.GenShows(true, false, "pw", "example.test", now, now, "https://accounts.example.test/", false), "1.28.4 reminder: another page of the same site");
            Ok(!ChangeRules.GenShows(true, false, "pw", "example.test", now, now, "https://other.test/", false), "1.28.4 reminder: not on another site");
            Ok(!ChangeRules.GenShows(true, false, "pw", "example.test", now, now, "http://myaccount.example.test/", false), "1.28.4 reminder: https only");
            Ok(!ChangeRules.GenShows(true, false, "pw", "example.test", now.AddMinutes(-31), now, url, false), "1.28.4 reminder: gone after 30 minutes");
            Ok(ChangeRules.GenExpired(now.AddMinutes(-31), now) && !ChangeRules.GenExpired(now.AddMinutes(-29), now), "1.28.4 reminder: 30 minutes");
            Ok(!ChangeRules.GenShows(true, false, "pw", "example.test", now, now, url, true), "1.28.4 reminder: not while the save / update prompt is open for it");
            Ok(!ChangeRules.GenShows(false, false, "pw", "example.test", now, now, url, false), "1.28.4 reminder: not with Hallow Keys autofill off");
            Ok(!ChangeRules.GenShows(true, true, "pw", "example.test", now, now, url, false), "1.28.4 reminder: never in a private window");
            Ok(!ChangeRules.GenShows(true, false, null, "example.test", now, now, url, false), "1.28.4 reminder: nothing kept - nothing shown");
            Ok(!ChangeRules.GenShows(true, false, "pw", "example.test", now.AddMinutes(5), now, url, false), "1.28.4 reminder: a clock that jumped back - not shown");
        }
        static void Secrets()
        {
            // what the crash report cleaner (Crash.Secrets) leaves out: open prompts' new and current passwords, every strong password waiting
            var s = BrowserWindow.SecretsFrom(new[] { new LoginOffer { Pass = "made-up-new-1284", Current = "made-up-old-1284" }, null }, new[] { "made-up-gen-1284", null, "made-up-gen-1284" });
            Ok(s.Contains("made-up-new-1284") && s.Contains("made-up-old-1284") && s.Contains("made-up-gen-1284"), "1.28.4 secrets: the prompt's passwords and a waiting strong password");
            Eq(s.Length, 3, "1.28.4 secrets: no empties, no repeats");
            Eq(BrowserWindow.SecretsFrom(new LoginOffer[0], new string[0]).Length, 0, "1.28.4 secrets: nothing held - nothing listed");
            var before = Crash.Secrets;
            try
            {
                Crash.Secrets = s;
                var cleaned = Crash.Scrub("boom made-up-gen-1284 and made-up-old-1284");
                Ok(!cleaned.Contains("made-up-gen-1284") && !cleaned.Contains("made-up-old-1284"), "1.28.4 secrets: a crash report never holds them");
            }
            finally { Crash.Secrets = before; }
        }
    }
}
