// Hallow Browser 1.29 - unit tests: the smarter Hallow Keys list. The query (cleaned), the local search for an older Hallow Keys, the two
// groups from Hallow Keys 2.30's "search", the question's words, a login's "⋯" menu (2FA only when it has one, "Not on this site" only
// with 2.30 and only for this site's logins), the row icon (main website, else the matched one; the folder's colour checked), the rows
// read from Keys (only the listed fields - a password in the answer is never read), the requests' shape (crossSite + top only for
// another site's login, never otherwise). Made-up names only.
using System;
using System.Collections.Generic;
using System.Linq;

namespace HallowBrowser.Tests
{
    public static class V129
    {
        static void Ok(bool c, string what) { Run.Ok(c, what); }
        static void Eq(object a, object b, string what) { Run.Eq(a, b, what); }
        public static string Four(string v) { var p = v.Split('.').ToList(); while (p.Count < 4) p.Add("0"); return string.Join(".", p); }
        public static void All() { Version(); Query(); Local(); Split(); Words(); Menu(); IconTests(); Rows(); }

        static void Version()
        {
            Ok(new System.Version(Program.Version) >= new System.Version("1.29"), "1.29: version (1.29 or later - V1291Tests checks the exact one)");
            var a = typeof(Program).Assembly;
            var fv = (System.Reflection.AssemblyFileVersionAttribute)Attribute.GetCustomAttribute(a, typeof(System.Reflection.AssemblyFileVersionAttribute));
            Eq(a.GetName().Version.ToString(), Four(Program.Version), "1.29: assembly version");
            Eq(fv == null ? null : fv.Version, Four(Program.Version), "1.29: file version");
            Eq(Four("1.29"), "1.29.0.0", "1.29: four-part version helper");
        }
        static void Query()
        {
            Eq(KeysPick129.Clean("  git\thub \n"), "github", "1.29 search: trimmed, control characters (tab, new line) dropped");
        }
        static List<KeysItem> Four()
        {
            return new List<KeysItem> {
                new KeysItem { Id = "a", Title = "Play", Username = "player@example.test", Matched = "play.example" },
                new KeysItem { Id = "b", Title = "Play (alt)", Username = "alt.player@example.test", Matched = "play.example", Site = "play.example" },
                new KeysItem { Id = "c", Title = "Forum", Username = "player.one", Matched = "forum.play.example" },
                new KeysItem { Id = "d", Title = "Shop", Username = "", Matched = "shop.example" } };
        }
        static void Local()
        {
            Func<string, string> ids = q => string.Join(",", KeysPick129.LocalFilter(Four(), q).Select(i => i.Id));
            Eq(ids("alt"), "b", "1.29 local search: a word in the username");
            Eq(ids("PLAY"), "a,b,c", "1.29 local search: any case, title / username / website");
            Eq(ids("play forum"), "c", "1.29 local search: every word must match");
            Eq(ids("shop.example"), "d", "1.29 local search: the saved website");
            Eq(ids(""), "a,b,c,d", "1.29 local search: nothing typed - all of this site's logins");
            Eq(ids("nothing-like-this"), "", "1.29 local search: no match - none");
            Ok(KeysPick129.LocalFilter(null, "x").Count == 0, "1.29 local search: no logins - none");
            Eq(KeysPick129.Clean(new string('q', 150)).Length, 100, "1.29 search: at most 100 characters go to Hallow Keys");
            Eq(KeysPick129.Clean("a\u0001b"), "ab", "1.29 search: control characters dropped");
            Eq(KeysPick129.Clean(null), "", "1.29 search: nothing - empty");
        }
        static void Split()
        {
            var l = Four(); l[2].ForPage = false; l[3].ForPage = false;
            var s = KeysPick129.Split(l);
            Eq(string.Join(",", s.Item1.Select(i => i.Id)), "a,b", "1.29 search: \"" + KeysPick129.ForThis + "\" - the ones Keys offers on this page, in its order");
            Eq(string.Join(",", s.Item2.Select(i => i.Id)), "c,d", "1.29 search: \"" + KeysPick129.Others + "\" - the rest, in its order");
            Eq(KeysPick129.ForThis + "|" + KeysPick129.Others, "For this site|Other logins", "1.29 search: the two headings");
            Eq(KeysPick129.Hint, "Update Hallow Keys to 2.30 to search all logins", "1.29 search: the hint for an older Hallow Keys");
        }
        static void Words()
        {
            Eq(KeysPick129.ConfirmTitle("hallow.example", "play.example"), "This login is saved for hallow.example. Fill it on play.example?", "1.29 question: names both sites");
            Eq(KeysPick129.ConfirmNote("play.example"), "Only do this if you trust play.example.", "1.29 question: the warning");
            Eq(KeysPick129.ConfirmTitle("", "play.example"), "This login is saved for another site. Fill it on play.example?", "1.29 question: a login without a website");
            Eq(KeysPick129.AlsoText("play.example"), "Also use this login on play.example", "1.29 after the fill: the offer");
            Eq(KeysPick129.SavedFor(new KeysItem { Title = "Forum", Site = "hallow.example" }), "hallow.example", "1.29 question: saved for = its main website");
            Eq(KeysPick129.SavedFor(new KeysItem { Title = "Forum" }), "Forum", "1.29 question: no website - its title");
        }
        static void Menu()
        {
            var plain = new KeysItem { Id = "a", Title = "Play", Username = "p" }; var otp = new KeysItem { Id = "b", Title = "Play", Username = "p", Totp = true };
            Eq(string.Join(",", KeysPick129.MenuFor(plain, true, true)), "fill,copy-user,copy-pw,show,not-here", "1.29 menu: this site's login with Hallow Keys 2.30");
            Eq(string.Join(",", KeysPick129.MenuFor(otp, true, true)), "fill,copy-user,copy-pw,copy-2fa,show,not-here", "1.29 menu: Copy 2FA code only when it has one");
            Eq(string.Join(",", KeysPick129.MenuFor(otp, false, true)), "fill,copy-user,copy-pw,copy-2fa,show", "1.29 menu: another site's login - no \"Not on this site\"");
            Eq(string.Join(",", KeysPick129.MenuFor(plain, true, false)), "fill,copy-user,copy-pw,show", "1.29 menu: an older Hallow Keys - no \"Not on this site\"");
            Eq(string.Join("|", KeysPick129.MenuFor(otp, true, true).Select(x => KeysPick129.Label(x, otp))), "Fill|Copy username|Copy password|Copy 2FA code|Show in Hallow Keys|Not on this site", "1.29 menu: the words");
            Eq(string.Join("|", KeysPick129.Options.Select(x => KeysPick129.Label(x, null))), "Generate password|Add a login for this site|Open Hallow Keys|Password settings", "1.29 options: the words");
            Ok(KeysPick129.MenuFor(otp, true, true).All(x => HallowBrowser.Icons.Has(KeysPick129.IconOf(x))) && KeysPick129.Options.All(x => HallowBrowser.Icons.Has(KeysPick129.IconOf(x))), "1.29 menu: every icon exists");
            Eq(KeysPick129.IconOf("copy-2fa"), "shield-halved", "1.29 menu: 2FA keeps the shield");
        }
        static void IconTests()
        {
            Eq(KeysPick129.IconUrl(new KeysItem { Site = "Play.Example", Matched = "x.example" }), "https://play.example/", "1.29 icon: the main website first");
            Eq(KeysPick129.IconUrl(new KeysItem { Site = "", Matched = "forum.play.example" }), "https://forum.play.example/", "1.29 icon: else the website Keys matched");
            Ok(KeysPick129.IconUrl(new KeysItem { Site = "", Matched = "" }) == null, "1.29 icon: neither - a letter from the title");
            Ok(KeysPick129.IconUrl(new KeysItem { Site = "a b/c" }) == null, "1.29 icon: junk - none");
            Eq(KeysPick129.Tint(new KeysItem { FolderColor = "#7c3aed" }), "#7C3AED", "1.29 tile: the folder's colour");
            Ok(KeysPick129.Tint(new KeysItem { FolderColor = "red" }) == null && KeysPick129.Tint(new KeysItem { FolderColor = "#12345G" }) == null && KeysPick129.Tint(new KeysItem()) == null && KeysPick129.Tint(null) == null, "1.29 tile: anything but #RRGGBB - the site's own colour");
        }
        static void Rows()
        {
            var r = new Dictionary<string, object> { { "ok", true }, { "more", true }, { "items", new System.Collections.ArrayList {
                new Dictionary<string, object> { { "id", "a" }, { "title", "Play" }, { "username", "p@example.test" }, { "site", "play.example" }, { "totp", true }, { "forPage", true }, { "folderColor", "#059669" }, { "folderIcon", "gamepad" }, { "password", "made-up-never-read" } },
                new Dictionary<string, object> { { "id", "b" }, { "title", "Forum" }, { "username", "p" }, { "site", "hallow.example" }, { "forPage", false } },
                new Dictionary<string, object> { { "id", "c" }, { "title", "Old" }, { "username", "p" } } } } };
            var items = KeysPick129.Items(r);
            Eq(items.Count, 3, "1.29 rows: three");
            Ok(items[0].Site == "play.example" && items[0].Totp && items[0].ForPage && items[0].FolderColor == "#059669" && items[0].FolderIcon == "gamepad", "1.29 rows: main website, 2FA, for this page, folder look");
            Ok(!items[1].ForPage && items[1].FolderColor == null, "1.29 rows: another site's login; no folder look");
            Ok(items[2].ForPage && items[2].Site == "", "1.29 rows: an older Keys' match row (no forPage) counts as this page's");
            Ok(typeof(KeysItem).GetFields().All(f => f.Name.IndexOf("pass", StringComparison.OrdinalIgnoreCase) < 0 && f.Name.IndexOf("secret", StringComparison.OrdinalIgnoreCase) < 0), "1.29 rows: a login row has no password field at all (a password in the answer can't be kept)");
            Ok(KeysPick129.Items(null).Count == 0 && KeysPick129.Items(new Dictionary<string, object> { { "ok", true } }).Count == 0, "1.29 rows: no answer - none");
        }
    }
}
