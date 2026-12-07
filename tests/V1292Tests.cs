// Hallow Browser 1.29.2 - unit tests: the Hallow Keys list's three gaps. The page's "type" message (what's in the username box, cleaned,
// at most 100 characters), what it does to an open list (search / back to the list / nothing - never in a menu, the question or a
// list that isn't for a login box), type-to-search in the list itself (a leading space still presses the row, never from a text box),
// the list for a login page with no logins for it (the line, the options, the update note for an older Hallow Keys), and which picks
// of another site's login ask first (Fill, Copy password, Copy 2FA code - not Copy username, never this site's) with their words.
// The page script itself: it only ever sends a username / email box's text, only for trusted typing. Made-up names only.
using System;
using System.Collections.Generic;
using System.Linq;

namespace HallowBrowser.Tests
{
    public static class V1292
    {
        static void Ok(bool c, string what) { Run.Ok(c, what); }
        static void Eq(object a, object b, string what) { Run.Eq(a, b, what); }
        public static void All() { Version(); Message(); PageTyping(); ListTyping(); Empty(); Asks(); Script(); }

        static void Version()
        {
            Ok(new System.Version(Program.Version) >= new System.Version("1.29.2"), "1.29.2: version (1.29.2 or later - V130Tests checks the exact one)");
            var a = typeof(Program).Assembly;
            var fv = (System.Reflection.AssemblyFileVersionAttribute)Attribute.GetCustomAttribute(a, typeof(System.Reflection.AssemblyFileVersionAttribute));
            Eq(a.GetName().Version.ToString(), V129.Four(Program.Version), "1.29.2: assembly version");
            Eq(fv == null ? null : fv.Version, V129.Four(Program.Version), "1.29.2: file version");
        }
        static void Message()
        {
            var m = KeysInline.Parse("{\"e\":\"type\",\"q\":\"  player\\t \",\"s\":3}");
            Ok(m != null && m.E == "type" && m.Q == "player" && m.Seq == 3, "1.29.2 message: \"type\" is read - the text cleaned, the box's number kept");
            var m2 = KeysInline.Parse("{\"e\":\"type\",\"s\":3}");
            Ok(m2 != null && m2.Q == "", "1.29.2 message: no text = an empty box");
            var m3 = KeysInline.Parse("{\"e\":\"type\",\"q\":\"" + new string('x', 300) + "\",\"s\":1}");
            Ok(m3 != null && m3.Q.Length == KeysPick129.MaxQuery, "1.29.2 message: at most 100 characters");
            var m4 = KeysInline.Parse("{\"e\":\"type\",\"q\":42,\"s\":1}");
            Ok(m4 != null && m4.Q == "", "1.29.2 message: a number instead of text is no text");
            Ok(KeysInline.Parse("{\"e\":\"typing\",\"q\":\"x\"}") == null, "1.29.2 message: unknown events are still dropped");
            Ok(KeysInline.WhyNot(true, true, true, m, "https://play.example/", "https://play.example/") != null, "1.29.2 message: \"type\" never opens a list by itself");
        }
        static void PageTyping()
        {
            Eq(KeysPick1292.PageTyped(true, "list", "login", false, "", "pla"), "search", "1.29.2 page typing: a letter in the username box searches");
            Eq(KeysPick1292.PageTyped(true, "list", "login", true, "pla", "play"), "search", "1.29.2 page typing: more letters search again");
            Eq(KeysPick1292.PageTyped(true, "list", "login", true, "play", "play"), "", "1.29.2 page typing: the same text does nothing");
            Eq(KeysPick1292.PageTyped(true, "list", "login", true, "p", ""), "clear", "1.29.2 page typing: an emptied box puts the list back");
            Eq(KeysPick1292.PageTyped(true, "list", "login", false, "", ""), "", "1.29.2 page typing: an empty box with no search does nothing");
            Eq(KeysPick1292.PageTyped(true, "list", "login", true, "", ""), "", "1.29.2 page typing: an empty box on the no-logins list (search box open, nothing in it) does nothing");
            Eq(KeysPick1292.PageTyped(true, "list", "login", false, "", "   "), "", "1.29.2 page typing: only spaces don't search");
            Eq(KeysPick1292.PageTyped(true, "menu", "login", false, "", "pla"), "", "1.29.2 page typing: not while a login's menu is open");
            Eq(KeysPick1292.PageTyped(true, "confirm", "login", false, "", "pla"), "", "1.29.2 page typing: not while the question is open");
            Eq(KeysPick1292.PageTyped(false, "list", "login", false, "", "pla"), "", "1.29.2 page typing: not for a list that can't search (locked, not open)");
            Eq(KeysPick1292.PageTyped(true, "list", "otp", false, "", "123"), "", "1.29.2 page typing: never from a 2FA code box");
        }
        static void ListTyping()
        {
            Ok(KeysPick1292.ListTypeStarts(true, "list", false, "", "g"), "1.29.2 list typing: a letter in the list opens the search with it");
            Ok(KeysPick1292.ListTypeStarts(true, "list", false, "gi", "t"), "1.29.2 list typing: more letters add to it");
            Ok(KeysPick1292.ListTypeStarts(true, "list", false, "git", " "), "1.29.2 list typing: a space inside the query is kept");
            Ok(!KeysPick1292.ListTypeStarts(true, "list", false, "", " "), "1.29.2 list typing: a space first still presses the row you're on");
            Ok(!KeysPick1292.ListTypeStarts(true, "list", true, "", "g"), "1.29.2 list typing: the list's own search box types for itself");
            Ok(!KeysPick1292.ListTypeStarts(true, "menu", false, "", "g") && !KeysPick1292.ListTypeStarts(true, "options", false, "", "g") && !KeysPick1292.ListTypeStarts(true, "confirm", false, "", "g"), "1.29.2 list typing: not in a menu, the options or the question");
            Ok(!KeysPick1292.ListTypeStarts(false, "list", false, "", "g"), "1.29.2 list typing: not in a list that can't search");
            Ok(!KeysPick1292.ListTypeStarts(true, "list", false, "", "\r") && !KeysPick1292.ListTypeStarts(true, "list", false, "", "\u001b") && !KeysPick1292.ListTypeStarts(true, "list", false, "", ""), "1.29.2 list typing: Enter / Esc / nothing never type");
        }
        static void Empty()
        {
            var n = KeysPick1292.EmptyRows("play.example", true);
            Eq(string.Join(",", n.Select(r => r.Kind)), "section,opt-gen,opt-add,opt-open", "1.29.2 no logins: the line, then Generate password, Add a login for this site, Open Hallow Keys");
            Eq(n[0].Title, "No logins saved for play.example", "1.29.2 no logins: the line names the site");
            Eq(string.Join("|", n.Skip(1).Select(r => r.Title)), "Generate password|Add a login for this site|Open Hallow Keys", "1.29.2 no logins: the options' words");
            Ok(n.All(r => r.Go == null && r.Item == null), "1.29.2 no logins: no login rows (the actions are wired by the window)");
            var o = KeysPick1292.EmptyRows("play.example", false);
            Eq(string.Join(",", o.Select(r => r.Kind)), "section,opt-gen,opt-add,opt-open,note", "1.29.2 no logins, older Keys: the update note last");
            Eq(o.Last().Title, KeysPick129.Hint + ".", "1.29.2 no logins, older Keys: \"" + KeysPick129.Hint + ".\"");
            Eq(KeysPick1292.NoneFor(null), "No logins saved for this site", "1.29.2 no logins: no host");
            Eq(KeysPick1292.SearchAll, "Search your logins", "1.29.2 no logins: the search box's words");
        }
        static void Asks()
        {
            foreach (var a in new[] { "fill", "copy-pw", "copy-2fa" }) Ok(KeysPick1292.Asks(a, true) && !KeysPick1292.Asks(a, false), "1.29.2 asks: " + a + " of another site's login asks first, this site's doesn't");
            foreach (var a in new[] { "copy-user", "show", "not-here" }) Ok(!KeysPick1292.Asks(a, true), "1.29.2 asks: " + a + " reveals no secret - no question");
            Eq(KeysPick1292.AskTitle("copy-pw", "forum.example.org", "play.example.com"), "This login is saved for forum.example.org. Copy its password on play.example.com?", "1.29.2 asks: the password question");
            Eq(KeysPick1292.AskTitle("copy-2fa", "forum.example.org", "play.example.com"), "This login is saved for forum.example.org. Copy its 2FA code on play.example.com?", "1.29.2 asks: the 2FA question");
            Eq(KeysPick1292.AskTitle("fill", "forum.example.org", "play.example.com"), KeysPick129.ConfirmTitle("forum.example.org", "play.example.com"), "1.29.2 asks: Fill's question is 1.29's");
            Eq(KeysPick1292.AskTitle("copy-pw", "", "play.example.com"), "This login is saved for another site. Copy its password on play.example.com?", "1.29.2 asks: no saved site");
            Eq(KeysPick1292.YesLabel("copy-pw", "play.example.com") + "|" + KeysPick1292.YesLabel("copy-2fa", "play.example.com") + "|" + KeysPick1292.YesLabel("fill", "play.example.com"), "Copy the password|Copy the 2FA code|Fill it on play.example.com", "1.29.2 asks: the yes buttons");
            Eq(KeysPick1292.AskHead("copy-pw") + "|" + KeysPick1292.AskHead("copy-2fa") + "|" + KeysPick1292.AskHead("fill"), "Copy a password from another site?|Copy a 2FA code from another site?|Fill a login from another site?", "1.29.2 asks: the heads");
            Ok(KeysPick1292.HttpsOnly("copy-pw").Contains("copied") && KeysPick1292.HttpsOnly("fill") == KeysPick129.HttpsOnly, "1.29.2 asks: https only, in the right words");
        }
        static void Script()
        {
            string js; using (var s = typeof(Program).Assembly.GetManifestResourceStream("HallowBrowser.keys-fill.js")) using (var r = new System.IO.StreamReader(s)) js = r.ReadToEnd();
            var i = js.IndexOf("document.addEventListener('input'", StringComparison.Ordinal);
            Ok(i > 0, "1.29.2 script: the watcher listens to typing");
            var body = i > 0 ? js.Substring(i, Math.Min(500, js.Length - i)) : "";
            Ok(body.Contains("!e.isTrusted") && body.Contains("typeOf(cur) === 'password'") && body.Contains("inlineKind(cur) !== 'login'") && body.Contains(".slice(0, 100)"), "1.29.2 script: only trusted typing, never a password box, only a login box, at most 100 characters");
        }
    }
}
