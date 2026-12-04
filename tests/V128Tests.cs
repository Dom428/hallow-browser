// Hallow Browser 1.28 - unit tests: the address check for pages between the PC and the phone (both directions), the line to Hallow
// Remote and its answers in words; the new tab and settings file (what's in it, what never is, reading a file - ours, not ours, newer,
// too big - putting it in through the usual checks, the summary) and "newest wins". Made-up values only; no files.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;

namespace HallowBrowser.Tests
{
    public static class V128
    {
        static void Ok(bool c, string what) { Run.Ok(c, what); }
        static void Eq(object a, object b, string what) { Run.Eq(a, b, what); }
        static readonly JavaScriptSerializer js = new JavaScriptSerializer();
        public static void All() { Addresses(); PipeLine(); Answers(); Keys(); RoundTrip(); Reading(); Checks(); Decide(); Folder(); Version(); }

        static void Version()
        {
            Ok(new System.Version(Program.Version) >= new System.Version("1.28"), "1.28: version (1.28 or later - V129Tests checks the exact one)");
            var a = typeof(Program).Assembly;
            var fv = (System.Reflection.AssemblyFileVersionAttribute)Attribute.GetCustomAttribute(a, typeof(System.Reflection.AssemblyFileVersionAttribute));
            Eq(a.GetName().Version.ToString(), V129.Four(Program.Version), "1.28: assembly version = the version");
            Ok(fv != null && fv.Version == a.GetName().Version.ToString(), "1.28: file version = assembly version (1.26 once shipped with the old one)");
        }
        static void Addresses()
        {
            foreach (var good in new[] { "https://example.com", "http://example.com/a?b=c#d", "https://sub.example.co.uk:8443/x.html", "http://127.0.0.1:8080/page.html", "https://[::1]/" })
                Eq(PhoneLink.Check(good), good, "1.28 links: accepted " + good);
            Eq(PhoneLink.Check("  https://example.com/x  "), "https://example.com/x", "1.28 links: spaces around are trimmed");
            foreach (var bad in new[] { null, "", "javascript:alert(1)", "JAVASCRIPT:alert(1)", "file:///C:/Windows/win.ini", "file://server/share/x", "data:text/html,hi", "ftp://example.com/", "about:blank",
                "chrome://settings", "hallow://settings", "edge://flags", "http:example.com", "https://user:pw@example.com/", "https://user@example.com/", "https://example.com/a b", "https://example.com/\u0007",
                "https://example.com/\"x", "https://", "example.com", "magnet:?xt=urn:btih:abc", "https://" + new string('a', 2050) + ".com" })
                Ok(PhoneLink.Check(bad) == null, "1.28 links: refused " + (bad == null ? "(null)" : bad.Length > 50 ? bad.Substring(0, 50) + "..." : bad.Replace("\u0007", "\\a")));
            Ok(PhoneLink.Why("https://example.com/") == null && PhoneLink.Why("file:///C:/x") != null && PhoneLink.Why(Omni.NewTabUrl) != null, "1.28 links: Send to phone says why for a page that isn't on the web (new tab, files)");
        }
        static void PipeLine()
        {
            var l = PhoneLink.Line("https://example.com/a", "A page\r\nwith a line break");
            Ok(l.StartsWith("phone-link {") && !l.Contains("\n") && !l.Contains("\r"), "1.28 links: the pipe line is one line (the title's line break escaped)");
            var d = js.Deserialize<Dictionary<string, object>>(l.Substring(11));
            Eq(d["url"], "https://example.com/a", "1.28 links: the address in the line");
            Eq(d["title"], "A page\r\nwith a line break", "1.28 links: the title in the line (Hallow Remote cleans it)");
            var big = js.Deserialize<Dictionary<string, object>>(PhoneLink.Line("https://example.com/", new string('t', 500)).Substring(11));
            Eq(((string)big["title"]).Length, 200, "1.28 links: a long title is cut to 200 before it goes");
            Ok(js.Deserialize<Dictionary<string, object>>(PhoneLink.Line("https://example.com/", "  ").Substring(11))["title"] == null, "1.28 links: no title = null");
        }
        static void Answers()
        {
            Eq(PhoneLink.Words("ok {\"phones\":1}"), null, "1.28 links: Remote's ok = sent");
            Ok(PhoneLink.Words(null).Contains("Hallow Remote isn't running"), "1.28 links: Remote not running is said in words");
            Ok(PhoneLink.Words("error unknown command").Contains("1.28"), "1.28 links: an older Remote: update to 1.28");
            Eq(PhoneLink.Words("error Notices on the phone are off in Hallow Remote (Phone app)"), "Notices on the phone are off in Hallow Remote (Phone app)", "1.28 links: Remote's own reason is shown as it says it");
        }
        static void Keys()
        {
            var all = PrefsFile.NewTabKeys.Concat(PrefsFile.PrefKeys).ToList();
            Ok(all.All(k => PrefsFile.Field(k) != null), "1.28 settings file: every key is a real setting: " + string.Join(", ", all.Where(k => PrefsFile.Field(k) == null)));
            Eq(all.Distinct().Count(), all.Count, "1.28 settings file: no key twice");
            var never = new[] { "SyncFolder", "PrefsSyncFolder", "SyncDevice", "Typed", "NtTodos", "NtBgImage", "NtWeatherPlace", "UiScale", "RamLimitMb", "Width", "Height", "Left", "Top", "Extensions", "Sites", "NeverSave", "TranslateLibreUrl", "SidebarSites" };
            var bad = all.Where(k => never.Contains(k) || System.Text.RegularExpressions.Regex.IsMatch(k, "Password|Secret|Token|ApiKey|AiKey|Cookie(?!s$)")).ToList();
            Ok(bad.Count == 0, "1.28 settings file: nothing secret or per-PC (passwords, keys, cookies, history, folders, sizes, your picture, notes): " + string.Join(", ", bad));
            Ok(SyncData.SettingKeys.Where(k => !k.StartsWith("NewTab")).All(k => PrefsFile.PrefKeys.Contains(k)), "1.28 settings file: carries every preference 1.3's sync shares");
        }
        static BrowserSettings Made()
        {
            var s = new BrowserSettings(); s.Fix();
            s.NtClockFormat = "24"; s.NtRows = 2; s.NtGradient = "ocean"; s.NtBg = "plain"; s.NtWidgets = new List<string> { "clips", "-weather", "games" }; s.NtWeatherCity = "Springfield";
            s.NewTabPinned = new List<PinnedSite> { new PinnedSite { Url = "https://example.com/", Title = "Example", Icon = "E" }, new PinnedSite { Url = "https://store.example.net/", Title = "Store" } };
            s.NewTabHidden = new List<string> { "https://hidden.example.org/" };
            s.Search = "brave"; s.VerticalTabs = true; s.ForceDark = true; s.LiveChannels = new List<string> { "twitch:madeup" };
            s.SyncFolder = @"C:\Made\Up"; s.UiScale = 150; s.NtTodos = new List<NtTodo> { new NtTodo { Text = "a private note" } };
            s.TranslateLibreUrl = "http://192.168.1.20:5000"; s.Fix(); return s;
        }
        static void RoundTrip()
        {
            var a = Made();
            var text = PrefsFile.Build(a, 1764355200000, "MADE-UP-PC");
            Ok(!text.Contains("a private note") && !text.Contains(@"C:\\Made\\Up") && !text.Contains("192.168.1.20") && !text.Contains("UiScale") && !text.Contains("SyncDevice"), "1.28 settings file: notes, folders, translation server, UI scale and the sync id stay out");
            string why; var p = PrefsFile.Parse(text, out why);
            Ok(p != null && why == null && p.Changed == 1764355200000 && p.Pc == "MADE-UP-PC" && p.Version == Program.Version, "1.28 settings file: read back (when, which PC, version)");
            Eq(p.Shortcuts, 2, "1.28 settings file: the shortcuts are in it");
            var b = new BrowserSettings(); b.Fix(); b.SyncFolder = @"D:\Other"; b.UiScale = 125; b.NtTodos = new List<NtTodo> { new NtTodo { Text = "kept here" } };
            var n = PrefsFile.Apply(b, p);
            Ok(n >= PrefsFile.NewTabKeys.Length + PrefsFile.PrefKeys.Length - 2, "1.28 settings file: the values went in (" + n + ")");
            Ok(b.NtClockFormat == "24" && b.NtRows == 2 && b.NtGradient == "ocean" && b.NtBg == "plain" && b.NtWeatherCity == "Springfield" && b.Search == "brave" && b.VerticalTabs && b.ForceDark, "1.28 settings file: layout and preferences match");
            Ok(b.NewTabPinned.Count == 2 && b.NewTabPinned[0].Icon == "E" && b.NewTabHidden.SequenceEqual(new[] { "https://hidden.example.org/" }) && b.LiveChannels.SequenceEqual(new[] { "twitch:madeup" }), "1.28 settings file: shortcuts (with their icon), hidden tiles and channels match");
            Ok(b.NtWidgets.Take(3).SequenceEqual(new[] { "clips", "-weather", "games" }), "1.28 settings file: widget order and on / off match: " + string.Join(",", b.NtWidgets));
            Ok(b.SyncFolder == @"D:\Other" && b.UiScale == 125 && b.NtTodos.Count == 1 && b.NtTodos[0].Text == "kept here", "1.28 settings file: this PC's folder, UI scale and notes are untouched");
            Eq(PrefsFile.Hash(a), PrefsFile.Hash(b), "1.28 settings file: the same content hashes the same");
            b.NtRows = 3; Ok(PrefsFile.Hash(a) != PrefsFile.Hash(b), "1.28 settings file: a change changes the hash");
            var c = Made(); c.UiScale = 200; c.SyncFolder = @"E:\x"; Eq(PrefsFile.Hash(c), PrefsFile.Hash(a), "1.28 settings file: per-PC settings don't count as a change");
        }
        static void Reading()
        {
            string why;
            Ok(PrefsFile.Parse(null, out why) == null && why != null, "1.28 settings file: nothing -> refused");
            Ok(PrefsFile.Parse("not json", out why) == null && why.Contains("isn't a Hallow Browser settings file"), "1.28 settings file: junk -> not ours");
            Ok(PrefsFile.Parse("{\"app\":\"Hallow Keys\",\"kind\":\"settings\",\"format\":1,\"prefs\":{\"Search\":\"brave\"}}", out why) == null, "1.28 settings file: another app's file -> refused");
            Ok(PrefsFile.Parse("{\"app\":\"Hallow Browser\",\"kind\":\"settings\",\"format\":2,\"prefs\":{\"Search\":\"brave\"}}", out why) == null && why.Contains("newer"), "1.28 settings file: a newer format -> update first");
            Ok(PrefsFile.Parse("{\"app\":\"Hallow Browser\",\"kind\":\"settings\",\"format\":1}", out why) == null && why.Contains("empty"), "1.28 settings file: no values -> empty");
            Ok(PrefsFile.Parse(new string(' ', PrefsFile.MaxBytes + 1), out why) == null, "1.28 settings file: over 1 MB -> refused");
            var p = PrefsFile.Parse("{\"app\":\"Hallow Browser\",\"kind\":\"settings\",\"format\":1,\"changed\":5,\"pc\":\"A\\u0007B\",\"newtab\":{\"NtRows\":2,\"NtTodos\":[{\"Text\":\"x\"}],\"NtBgImage\":\"bg/user-1.jpg\"},\"prefs\":{\"Search\":\"bing\",\"SyncFolder\":\"C:\\\\evil\",\"AiKey\":\"sk-made-up\",\"Typed\":[\"https://x.example/\"]}}", out why);
            Ok(p != null && p.NewTab.Keys.SequenceEqual(new[] { "NtRows" }) && p.Prefs.Keys.SequenceEqual(new[] { "Search" }) && p.Pc == "AB", "1.28 settings file: only known keys are read (notes, picture, folders, keys and typed addresses in a file are ignored)");
        }
        static void Checks()
        {
            string why;
            var p = PrefsFile.Parse("{\"app\":\"Hallow Browser\",\"kind\":\"settings\",\"format\":1,\"newtab\":{\"NtRows\":99,\"NtClockFormat\":\"13\",\"NtBg\":\"image\",\"NtBgDim\":500,\"NewTabPinned\":[{\"Url\":\"javascript:alert(1)\",\"Title\":\"x\"},{\"Url\":\"https://ok.example/\",\"Title\":\"ok\"}],\"NtDate\":\"yes\"},\"prefs\":{\"Search\":\"evil\",\"SleepMinutes\":7,\"VerticalTabs\":\"true\"}}", out why);
            var s = new BrowserSettings(); s.Fix(); var before = s.NtDate;
            PrefsFile.Apply(s, p);
            Ok(s.NtRows == 3 && s.NtClockFormat == "windows" && s.NtBgDim == 80 && s.SleepMinutes == 15 && s.Search == "google", "1.28 settings file: out-of-range values get the usual checks (rows 3, clock follows Windows, dim 80, sleep 15, search google)");
            Ok(s.NtBg == "hallow", "1.28 settings file: \"your picture\" without one on this PC falls back to the gradient");
            Ok(s.NewTabPinned.Count == 1 && s.NewTabPinned[0].Url == "https://ok.example/", "1.28 settings file: a shortcut that isn't a web page is dropped");
            Ok(s.NtDate == before && !s.VerticalTabs, "1.28 settings file: a value of the wrong type is skipped");
            var sum = PrefsFile.Summary(PrefsFile.Parse(PrefsFile.Build(Made(), 1, "X"), out why));
            Ok(sum.StartsWith("2 shortcuts, a plain background, 24-hour clock, ") && sum.EndsWith(" preferences"), "1.28 settings file: the Import question's summary: " + sum);
            Eq(PrefsFile.When(0), "an unknown time", "1.28 settings file: no time");
        }
        static void Decide()
        {
            string why; var f = PrefsFile.Parse(PrefsFile.Build(Made(), 2000, "B"), out why);
            Eq(PrefsSync.Decide(1000, "h1", null, null), "write", "1.28 sync: no file in the folder -> this PC writes it");
            Eq(PrefsSync.Decide(1000, "h1", f, "h2"), "take", "1.28 sync: the folder's is newer and different -> taken");
            Eq(PrefsSync.Decide(3000, "h1", f, "h2"), "write", "1.28 sync: ours is newer -> written (newest wins)");
            Eq(PrefsSync.Decide(3000, "h1", f, "h1"), "same", "1.28 sync: the same content -> nothing to do");
            Eq(PrefsSync.Decide(1, "h1", f, "h2"), "take", "1.28 sync: a PC that just joined (never changed) takes what's there");
            var mine = Made(); mine.NtRows = 1; var h = PrefsSync.HashOf(mine, f); var copy = BrowserSettings.CopyOf(mine); PrefsFile.Apply(copy, f);
            Ok(h == PrefsFile.Hash(copy) && mine.NtRows == 1, "1.28 sync: the folder's hash is worked out on a copy (this PC's settings untouched)");
        }
        static void Folder()
        {
            var tmp = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "hb128-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            var od = System.IO.Path.Combine(tmp, "OneDrive"); var hallow = System.IO.Path.Combine(od, "Hallow"); var sync = System.IO.Path.Combine(tmp, "Sync");
            try
            {
                System.IO.Directory.CreateDirectory(od);
                Eq(BrowserWindow.SuggestedPrefsFolder(null, od), od, "1.28 sync folder: OneDrive is offered");
                System.IO.Directory.CreateDirectory(hallow);
                Eq(BrowserWindow.SuggestedPrefsFolder(null, od), hallow, "1.28 sync folder: OneDrive\\Hallow when it's there (the family's folder)");
                System.IO.Directory.CreateDirectory(sync);
                Eq(BrowserWindow.SuggestedPrefsFolder(sync, od), sync, "1.28 sync folder: the browser's own sync folder first");
                Eq(BrowserWindow.SuggestedPrefsFolder(null, null), null, "1.28 sync folder: nothing to offer -> the picker starts empty");
                var f = System.IO.Path.Combine(sync, PrefsFile.FileName);
                PrefsFile.Write(f, "{\"a\":1}"); PrefsFile.Write(f, "{\"a\":2}");
                Ok(PrefsFile.Read(f) == "{\"a\":2}" && !System.IO.File.Exists(f + ".tmp"), "1.28 sync folder: the file is replaced whole (no temp file left)");
                Eq(PrefsFile.Read(System.IO.Path.Combine(sync, "none.hbprefs")), null, "1.28 sync folder: no file -> nothing");
            }
            finally { try { System.IO.Directory.Delete(tmp, true); } catch { } }
        }
    }
}
