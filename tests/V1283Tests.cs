// Hallow Browser 1.28.3 - unit tests: which saved website matched (Hallow Keys 2.25's "matched"): "<title> - saved for <host>" only when the
// login's title names another site; titles that aren't site names, the same site (any host of it), and an older Keys without "matched" stay
// as they were; the answer's "matched" is read into the login. Made-up names only.
using System;
using System.Collections.Generic;
using System.Linq;

namespace HallowBrowser.Tests
{
    public static class V1283
    {
        static void Ok(bool c, string what) { Run.Ok(c, what); }
        static void Eq(object a, object b, string what) { Run.Eq(a, b, what); }
        public static void All() { Version(); Titles(); SavedFor(); Rows(); }

        static void Version()
        {
            Ok(new System.Version(Program.Version) >= new System.Version("1.28.3"), "1.28.3: version (1.28.3 or later - V129Tests checks the exact one)");
            var a = typeof(Program).Assembly;
            var fv = (System.Reflection.AssemblyFileVersionAttribute)Attribute.GetCustomAttribute(a, typeof(System.Reflection.AssemblyFileVersionAttribute));
            Eq(a.GetName().Version.ToString(), V129.Four(Program.Version), "1.28.3: assembly version = the version");
            Eq(fv == null ? null : fv.Version, V129.Four(Program.Version), "1.28.3: file version = the version");
        }
        static void Titles()
        {
            Eq(KeysLink.TitleSite("microsoft.com"), "microsoft.com", "1.28.3 title: a site name");
            Eq(KeysLink.TitleSite("https://Account.Microsoft.com/login?x=1"), "microsoft.com", "1.28.3 title: an address (its registrable domain)");
            Eq(KeysLink.TitleSite("Microsoft.com account"), "microsoft.com", "1.28.3 title: a site in the words");
            Eq(KeysLink.TitleSite("www.bbc.co.uk"), "bbc.co.uk", "1.28.3 title: co.uk");
            Eq(KeysLink.TitleSite("Hallow Shop"), null, "1.28.3 title: not a site");
            Eq(KeysLink.TitleSite("notes.v2"), null, "1.28.3 title: a dotted word with a digit ending isn't a site");
            Eq(KeysLink.TitleSite(""), null, "1.28.3 title: empty");
            Eq(KeysLink.TitleSite(null), null, "1.28.3 title: null");
        }
        static void SavedFor()
        {
            Eq(KeysLink.SavedFor("microsoft.com", "chatgpt.com"), "microsoft.com - saved for chatgpt.com", "1.28.3: another site - said");
            Eq(KeysLink.SavedFor("microsoft.com", "auth.chatgpt.com"), "microsoft.com - saved for auth.chatgpt.com", "1.28.3: the matched host as Keys saved it");
            Eq(KeysLink.SavedFor("microsoft.com", "login.microsoft.com"), "microsoft.com", "1.28.3: the same site (another host) - nothing added");
            Eq(KeysLink.SavedFor("Microsoft account", "chatgpt.com"), "Microsoft account", "1.28.3: a title that isn't a site - as before");
            Eq(KeysLink.SavedFor("microsoft.com", ""), "microsoft.com", "1.28.3: an older Keys (no matched) - as before");
            Eq(KeysLink.SavedFor("microsoft.com", null), "microsoft.com", "1.28.3: null matched - as before");
            Eq(KeysLink.SavedFor("www.example.com", "example.com"), "www.example.com", "1.28.3: www. is the same site");
            Eq(KeysLink.SavedFor(new KeysItem { Title = "github.com", Matched = "gitlab.com" }), "github.com - saved for gitlab.com", "1.28.3: from a login");
            Eq(KeysLink.SavedFor((KeysItem)null), "", "1.28.3: no login");
        }
        static void Rows()
        {
            // a "match" answer from Keys 2.25 as the pipe hands it over, read the way the list reads it
            var js = new System.Web.Script.Serialization.JavaScriptSerializer();
            var d = js.Deserialize<Dictionary<string, object>>("{\"id\":\"a\",\"title\":\"microsoft.com\",\"username\":\"pat\",\"totp\":false,\"matched\":\"chatgpt.com\"}");
            var it = new KeysItem { Id = (string)d["id"], Title = (string)d["title"], Username = (string)d["username"], Matched = d.ContainsKey("matched") ? (string)d["matched"] : "" };
            Eq(KeysLink.SavedFor(it), "microsoft.com - saved for chatgpt.com", "1.28.3 rows: the list's second line for that login");
            Eq(new KeysItem().Matched, "", "1.28.3 rows: a login from an older Keys has no matched host");
        }
    }
}
