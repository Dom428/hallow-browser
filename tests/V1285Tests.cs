// Hallow Browser 1.28.5 - unit tests: the page's account and the fill that must stay. Which account the page names (cleaned), one account
// however it's written (case, Gmail's dots, googlemail.com), the list's groups ("For <account>" / "Other accounts"), the one match for the
// fill on load (also: no longer a single login of another account), whether a fill stuck (the page's answers), and that the page script
// ignores hidden helper boxes, sets values with the browser's own setter + InputEvent / change / keyup, retries once and reads the account.
// Made-up names only.
using System;
using System.Collections.Generic;
using System.Linq;

namespace HallowBrowser.Tests
{
    public static class V1285
    {
        static void Ok(bool c, string what) { Run.Ok(c, what); }
        static void Eq(object a, object b, string what) { Run.Eq(a, b, what); }
        public static void All() { Version(); Clean(); Same(); Groups(); OnlyMatch(); Stuck(); Script(); }

        static void Version()
        {
            Ok(new System.Version(Program.Version) >= new System.Version("1.28.5"), "1.28.5: version (1.28.5 or later - V129Tests checks the exact one)");
            var a = typeof(Program).Assembly;
            var fv = (System.Reflection.AssemblyFileVersionAttribute)Attribute.GetCustomAttribute(a, typeof(System.Reflection.AssemblyFileVersionAttribute));
            Eq(a.GetName().Version.ToString(), V129.Four(Program.Version), "1.28.5: assembly version = the version");
            Eq(fv == null ? null : fv.Version, V129.Four(Program.Version), "1.28.5: file version = the version");
        }
        static void Clean()
        {
            Eq(AccountRules.Clean("  sam.player@example.test \n"), "sam.player@example.test", "1.28.5 account: trimmed, control characters dropped");
            Ok(AccountRules.Clean(null) == null && AccountRules.Clean("") == null && AccountRules.Clean("ab") == null, "1.28.5 account: nothing / too short - none");
            Ok(AccountRules.Clean(new string('a', 201)) == null, "1.28.5 account: over 200 characters - none");
            Ok(AccountRules.Clean("<b>x</b>@example.test") == null, "1.28.5 account: markup - none");
            Eq(AccountRules.ForHead("sam.player@example.test"), "For sam.player@example.test", "1.28.5 list: the heading names the account");
            Eq(AccountRules.Others, "Other accounts", "1.28.5 list: the other heading");
        }
        static void Same()
        {
            Ok(AccountRules.Same("Sam.Player@Example.test", "sam.player@example.test "), "1.28.5 account: case and spaces don't matter");
            Ok(AccountRules.Same("sam.player@gmail.com", "samplayer@gmail.com") && AccountRules.Same("samplayer@googlemail.com", "Sam.Player@gmail.com"), "1.28.5 account: Gmail ignores dots; googlemail.com is gmail.com");
            Ok(!AccountRules.Same("sam.player@example.test", "samplayer@example.test"), "1.28.5 account: dots count everywhere else");
            Ok(!AccountRules.Same("sam@example.test", "sam@example.org") && !AccountRules.Same("", "") && !AccountRules.Same(null, "x@example.test"), "1.28.5 account: another domain / nothing - not the same");
            Ok(AccountRules.Same("player_one", "Player_One"), "1.28.5 account: a plain username (Steam) matches too");
        }
        static List<KeysItem> Four()
        {
            return new List<KeysItem> {
                new KeysItem { Id = "w", Title = "Google (work)", Username = "sam.work@example.test" },
                new KeysItem { Id = "a", Title = "Google", Username = "sam.player@example.test" },
                new KeysItem { Id = "f", Title = "Google (family)", Username = "family@example.test" },
                new KeysItem { Id = "b", Title = "Google (old phone)", Username = "Sam.Player@example.test" } };
        }
        static void Groups()
        {
            var g = AccountRules.Group(Four(), "sam.player@example.test");
            Eq(string.Join(",", g.Item1.Select(i => i.Id)), "a,b", "1.28.5 list: the account's two logins first, in Hallow Keys' order");
            Eq(string.Join(",", g.Item2.Select(i => i.Id)), "w,f", "1.28.5 list: then the other accounts, in Hallow Keys' order");
            g = AccountRules.Group(Four(), null);
            Ok(g.Item1.Count == 0 && g.Item2.Count == 4, "1.28.5 list: no account named - one plain list");
            g = AccountRules.Group(Four(), "nobody@example.test");
            Ok(g.Item1.Count == 0 && g.Item2.Count == 4, "1.28.5 list: an account none of the logins has - one plain list");
            Ok(AccountRules.Group(null, "x@example.test").Item2.Count == 0, "1.28.5 list: no logins - nothing");
        }
        static void OnlyMatch()
        {
            var four = Four();
            Ok(AccountRules.OnlyMatch(four, "sam.player@example.test") == null, "1.28.5 fill on load: two logins for the account - none (you pick)");
            Eq(AccountRules.OnlyMatch(four, "sam.work@example.test").Id, "w", "1.28.5 fill on load: exactly one login for the page's account - that one");
            Ok(AccountRules.OnlyMatch(four, null) == null, "1.28.5 fill on load: several logins, no account - none (as before)");
            var one = new List<KeysItem> { four[1] };
            Eq(AccountRules.OnlyMatch(one, null).Id, "a", "1.28.5 fill on load: the only login (no account named) - as before");
            Eq(AccountRules.OnlyMatch(one, "SAM.PLAYER@example.test").Id, "a", "1.28.5 fill on load: the only login, the page's account - that one");
            Ok(AccountRules.OnlyMatch(one, "sam.work@example.test") == null, "1.28.5 fill on load: the only login is ANOTHER account than the page names - not filled by itself");
            Eq(AccountRules.OnlyMatch(new List<KeysItem> { new KeysItem { Id = "n", Title = "Google", Username = "" } }, "sam@example.test").Id, "n", "1.28.5 fill on load: a single login without a username still fills");
            Ok(AccountRules.OnlyMatch(new List<KeysItem>(), "x@example.test") == null && AccountRules.OnlyMatch(null, null) == null, "1.28.5 fill on load: no logins - none");
        }
        static Dictionary<string, object> D(params object[] kv) { var d = new Dictionary<string, object>(); for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1]; return d; }
        static void Stuck()
        {
            Ok(!AccountRules.Stuck(D("r", "ok", "filled", 1, "pw", 1, "pwBad", true), D("r", "ok", "ok", true)), "1.28.5 check: the page said the password didn't stay - not filled");
            Ok(!AccountRules.Stuck(D("r", "ok", "filled", 2, "pw", 1, "pwBad", false), D("r", "ok", "ok", false, "boxes", 1)), "1.28.5 check: gone a moment later - not filled");
            Ok(AccountRules.Stuck(D("r", "ok", "filled", 2, "pw", 1, "pwBad", false), D("r", "ok", "ok", true, "boxes", 1)), "1.28.5 check: still there - filled");
            Ok(AccountRules.Stuck(D("r", "ok", "filled", 2, "pw", 1, "pwBad", false), D("r", "origin")), "1.28.5 check: the page moved on (sent) - nothing to say");
            Ok(AccountRules.Stuck(D("r", "ok", "filled", 2, "pw", 1, "pwBad", false), null), "1.28.5 check: no answer - nothing to say");
            var bad = KeysLink.LoginStuck(s => { throw new Exception("must not ask the page again"); }, "https://a.example", D("r", "ok", "pw", 1, "pwBad", true), "x").Result;
            Ok(!bad, "1.28.5 check: a fill the page already refused isn't checked again");
            var nopw = KeysLink.LoginStuck(s => { throw new Exception("must not ask the page again"); }, "https://a.example", D("r", "ok", "pw", 0, "filled", 1), "x").Result;
            Ok(nopw, "1.28.5 check: a username-only page (no password box) - nothing to check");
        }
        static void Script()
        {
            var s = KeysFill.Library;
            Ok(s.Contains("getAttribute('aria-hidden') === 'true'") && s.Contains("r.right + window.scrollX <= 0") && s.Contains("clippedAway"), "1.28.5 page script: hidden helper boxes (aria-hidden, off the page, clipped away) aren't visible");
            Ok(s.Contains("HTMLInputElement.prototype, 'value'") && !s.Contains("Object.getPrototypeOf(el)"), "1.28.5 page script: the browser's own value setter (never the box's own prototype)");
            int i1 = s.IndexOf("el.dispatchEvent(ie);"), i2 = s.IndexOf("new Event('change'", i1 < 0 ? 0 : i1), i3 = s.IndexOf("new KeyboardEvent('keyup'", i2 < 0 ? 0 : i2);
            Ok(s.Contains("new InputEvent('input', { bubbles: true, composed: true, inputType: 'insertText', data: v })") && i1 > 0 && i2 > i1 && i3 > i2, "1.28.5 page script: input (InputEvent insertText), change, keyup - in that order");
            Ok(s.Contains("function fillBox(") && s.Contains("document.execCommand('insertText', false, v)") && s.Contains("valueOf(el) === v"), "1.28.5 page script: each login box checked, retried once with the editing command");
            Ok(s.Contains("pwBad: pwBad") && s.Contains("case 'check':"), "1.28.5 page script: says when the password didn't stay; the check a moment later");
            Ok(s.Contains("case 'account':") && s.Contains("data-email") && s.Contains("data-identifier") && s.Contains("identifier|identity|username"), "1.28.5 page script: the page's account - a kept username box, an account chip, an email by the password box");
            Ok(s.Contains("if (ty !== 'hidden' && visible(el)) continue;"), "1.28.5 page script: a box you type into is never taken as the page's account");
            Ok(s.Contains("composedPath") && s.Contains("shadowAll('input[type=password]')") && s.Contains("deepActive()"), "1.28.5 page script: boxes in open shadow roots");
            Ok(s.Contains("st.quietUntil && Date.now() < st.quietUntil"), "1.28.5 page script: the fill's own focus moves don't reopen the list");
            var sc = KeysFill.Script("https://accounts.example.test", "account", null);
            Ok(sc.StartsWith(s) && sc.EndsWith("(\"https://accounts.example.test\",\"account\",{})"), "1.28.5 page script: the account question carries no values");
        }
    }
}
