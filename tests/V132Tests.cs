// Hallow Browser 1.32 - unit tests: the reading list in sync (records, merging between made-up PCs through a temp folder, a PC with it
// switched off passing it through, an older PC removing it and Undo), app windows' own taskbar IDs (the ID, a hidden window's properties
// read back from Windows, a shortcut in a temp folder), media in frames (merge, which one a button acts on, a frame's message), and the
// preference files left alone when they already hold the choices (made-up Preferences text, timed). Temp folders only.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Interop;

namespace HallowBrowser.Tests
{
    public static class V132
    {
        static void Ok(bool c, string what) { Run.Ok(c, what); }
        static void Eq(object a, object b, string what) { Run.Eq(a, b, what); }
        public static void All() { Version(); Records(); SyncRounds(); Undo(); Ids(); WindowProps(); Shortcut(); MediaFrames(); Prefs(); Settings(); }

        static void Version()
        {
            Eq(Program.Version, "1.32", "1.32: version");
            var a = typeof(Program).Assembly;
            var fv = (System.Reflection.AssemblyFileVersionAttribute)Attribute.GetCustomAttribute(a, typeof(System.Reflection.AssemblyFileVersionAttribute));
            Eq(a.GetName().Version.ToString(), "1.32.0.0", "1.32: assembly version");
            Eq(fv == null ? null : fv.Version, "1.32.0.0", "1.32: file version");
        }

        static ReadItem It(string u, string t, string added, bool read = false) { return new ReadItem { Url = u, Title = t, Added = added, Read = read, ReadAt = read ? "2026-12-01T10:00:00" : null }; }

        static void Records()
        {
            var items = new List<ReadItem> { It("https://news.example.com/patch-7", "Patch 7 notes", "2026-12-01T09:00:00"), It("https://guide.example.org/boss", "Boss guide", "2026-11-30T20:00:00", true), It("hallow://settings", "x", "2026-12-01T00:00:00"), It("https://news.example.com/patch-7", "dupe", "2026-11-01T00:00:00") };
            var rs = SyncReading.Records(items);
            Eq(rs.Count, 2, "1.32 reading sync: one record per web page (no hallow:// pages, no duplicates)");
            Ok(rs.All(r => r.Kind == "read" && r.Id == SyncReading.IdOf(new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(r.Data)["u"] as string)), "1.32 reading sync: the id comes from the address (the same on every PC)");
            var back = SyncReading.FromRecords(rs);
            Ok(back.Count == 2 && back[0].Url.EndsWith("patch-7") && back[0].Title == "Patch 7 notes" && !back[0].Read && back[1].Read && back[1].ReadAt == "2026-12-01T10:00:00", "1.32 reading sync: records -> the list (newest saved first, read state and when)");
            var forged = new SyncRecord { Id = SyncReading.IdOf("https://a.example/"), Kind = "read", Data = SyncReading.Data(It("https://b.example/", "B", "2026-12-01T00:00:00")) };
            Ok(SyncReading.From(forged) == null, "1.32 reading sync: a record whose id isn't its address's is ignored");
            Ok(SyncReading.From(new SyncRecord { Id = "read:x", Kind = "read", Data = "{junk" }) == null && SyncReading.From(new SyncRecord { Id = "read:x", Kind = "read", Gone = true }) == null, "1.32 reading sync: broken records and tombstones give nothing");
            var longT = SyncReading.From(SyncReading.Records(new[] { It("https://c.example/", new string('t', 900), "2026-12-01T00:00:00") })[0]);
            Ok(longT != null && longT.Title.Length == SyncReading.MaxTitle, "1.32 reading sync: long titles are cut");
            var many = Enumerable.Range(0, 700).Select(i => It("https://site" + i + ".example/", "P" + i, new DateTime(2026, 1, 1).AddMinutes(i).ToString("s"))).ToList();
            var sw = Stopwatch.StartNew(); var capped = SyncReading.FromRecords(SyncReading.Records(many)); sw.Stop();
            Ok(capped.Count == ReadingList.Max && capped[0].Url == "https://site699.example/", "1.32 reading sync: at most " + ReadingList.Max + " pages, the newest kept (700 made-up pages in " + sw.ElapsedMilliseconds + " ms)");
            Ok(sw.ElapsedMilliseconds < 2000, "1.32 reading sync: 700 pages are quick");
            Ok(SyncData.Kinds.Contains("read") && SyncData.KindHashes(new List<SyncRecord>()).ContainsKey("read"), "1.32 reading sync: a kind of its own (hashed like the others)");
            Eq(SyncReading.Removed(items.Take(2).ToList(), items.Take(1).ToList()).Count, 1, "1.32 reading sync: pages a sync removed are found");
        }

        class Pc { public string Name, Dev; public bool On = true, Old; public List<ReadItem> Items = new List<ReadItem>(); public SyncState St = new SyncState(); }
        static string root;
        static SyncOutcome Round(Pc p, string folder)
        {
            var input = new SyncInput { Reading = p.On && !p.Old ? p.Items.ToList() : null };
            var o = SyncCore.Run(SyncData.Gather(input), p.St, folder, new SyncOptions { Dev = p.Dev, DevName = p.Name, CopyData = SyncData.CopyData, KeepDir = root,
                PassThrough = p.On || p.Old ? null : new HashSet<string> { "read" } });   // "Old" = a 1.31 PC: it knows no reading list and has no pass-through
            if (o.State2 != null) p.St = o.State2;
            if (o.ChangedKinds.Contains("read") && input.Reading != null) { SyncData.Apply(input, o.Result, o.ChangedKinds); p.Items = input.Reading; }
            return o;
        }
        static List<ReadItem> InFolder(string folder) { var d = SyncCore.Deserialize(File.ReadAllBytes(Path.Combine(folder, SyncCore.FileName))); return SyncReading.FromRecords(d.Records.Where(r => !r.Gone)); }
        static string Urls(IEnumerable<ReadItem> l) { return string.Join(",", l.Select(x => x.Url.Replace("https://", "").TrimEnd('/')).OrderBy(x => x)); }

        static void SyncRounds()
        {
            root = Path.Combine(Path.GetTempPath(), "HallowBrowser132-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            var folder = Path.Combine(root, "Sync"); Directory.CreateDirectory(folder);
            try
            {
                var a = new Pc { Name = "PC-A", Dev = "deva" }; var b = new Pc { Name = "PC-B", Dev = "devb", On = false };
                a.Items.Add(It("https://a1.example/", "A1", "2026-12-01T10:00:00")); a.Items.Add(It("https://a2.example/", "A2", "2026-12-01T09:00:00"));
                b.Items.Add(It("https://b1.example/", "B1", "2026-12-01T11:00:00"));
                Round(a, folder);
                Eq(Urls(InFolder(folder)), "a1.example,a2.example", "1.32 reading sync: PC A's list goes to the folder");
                var ob = Round(b, folder);
                Ok(!ob.ChangedKinds.Contains("read") && Urls(b.Items) == "b1.example", "1.32 reading sync: switched off on PC B - B's list stays as it is (nothing taken)");
                Eq(Urls(InFolder(folder)), "a1.example,a2.example", "1.32 reading sync: ...and A's pages pass through B untouched (none removed)");
                Ok(!b.St.Known.Any(k => k.Kind == "read"), "1.32 reading sync: ...nor remembered by B as known");
                Round(b, folder); Round(a, folder);
                Eq(Urls(InFolder(folder)), "a1.example,a2.example", "1.32 reading sync: another round with B off still removes nothing");
                // B switches it on: both lists put together
                b.On = true; Round(b, folder);
                Eq(Urls(b.Items), "a1.example,a2.example,b1.example", "1.32 reading sync: switched on on B - A's pages come in and B's own stay");
                Round(a, folder);
                Eq(Urls(a.Items), "a1.example,a2.example,b1.example", "1.32 reading sync: ...and B's page reaches A");
                // read on A, removed on B
                a.Items.First(x => x.Url.Contains("a1")).Read = true; a.Items.First(x => x.Url.Contains("a1")).ReadAt = "2026-12-02T08:00:00";
                b.Items.RemoveAll(x => x.Url.Contains("a2"));
                Round(a, folder); Round(b, folder); Round(a, folder);
                Ok(b.Items.First(x => x.Url.Contains("a1")).Read, "1.32 reading sync: marked read on A -> read on B");
                Ok(!a.Items.Any(x => x.Url.Contains("a2")) && !b.Items.Any(x => x.Url.Contains("a2")), "1.32 reading sync: removed on B -> removed on A (a tombstone)");
                // B off again, then A adds: B leaves it alone; B on again later: it comes in, nothing is read as deleted
                b.On = false; a.Items.Insert(0, It("https://a3.example/", "A3", "2026-12-03T10:00:00"));
                Round(a, folder); Round(b, folder); Round(b, folder);
                Ok(InFolder(folder).Any(x => x.Url.Contains("a3")), "1.32 reading sync: B off again - A's new page passes through");
                b.On = true; Round(b, folder); Round(a, folder);
                Ok(b.Items.Any(x => x.Url.Contains("a3")) && a.Items.Any(x => x.Url.Contains("a3")) && a.Items.Any(x => x.Url.Contains("b1")), "1.32 reading sync: switched on again - nothing lost on either PC");
                // why it's opt-in: a 1.31 PC (no reading list, no pass-through) removes it from the folder once it has seen it
                var old = new Pc { Name = "PC-OLD", Dev = "devold", Old = true };
                Round(old, folder); Round(old, folder);
                Eq(InFolder(folder).Count, 0, "1.32 reading sync: an older PC removes the reading list from the sync file (so the switch is off by default and says so)");
                var before = a.Items.ToList(); Round(a, folder);
                Ok(a.Items.Count == 0 && SyncReading.Removed(before, a.Items).Count == before.Count, "1.32 reading sync: ...and the next sync on A finds those pages removed (the Undo note's list)");
                // Undo = the pages back on A; they go out again and win over the old tombstones
                a.Items = before; Round(a, folder); Round(b, folder);
                Ok(InFolder(folder).Count == before.Count && Urls(b.Items) == Urls(before), "1.32 reading sync: Undo puts them back - in the folder and on B again");
            }
            finally { try { Directory.Delete(root, true); } catch { } }
        }

        static void Undo()
        {
            ReadingList.Reset();
            int changed = 0; var h = ReadingList.Changed; ReadingList.Changed = () => changed++;
            try
            {
                ReadingList.Add("https://one.example/", "One"); ReadingList.Add("https://two.example/", "Two");
                Eq(changed, 2, "1.32 reading list: a change made here tells sync");
                var gone = ReadingList.Items.Where(x => x.Url.Contains("one")).ToList();
                ReadingList.Replace(ReadingList.Items.Where(x => !x.Url.Contains("one")).ToList());
                Ok(changed == 2 && !ReadingList.Has("https://one.example/"), "1.32 reading list: what sync brings in replaces the list without starting another sync");
                Eq(ReadingList.Restore(gone), 1, "1.32 reading list: Undo puts a removed page back");
                Ok(ReadingList.Has("https://one.example/") && changed == 3 && ReadingList.Restore(gone) == 0, "1.32 reading list: ...once (it tells sync; a second Undo adds nothing)");
                ReadingList.Reset(); Ok(ReadingList.Has("https://one.example/") && ReadingList.Has("https://two.example/"), "1.32 reading list: kept on disk (the test folder)");
                ReadingList.Remove("https://one.example/"); ReadingList.Remove("https://two.example/");
            }
            finally { ReadingList.Changed = h; ReadingList.Reset(); }
        }

        static void Ids()
        {
            var app = new InstalledApp { Id = "music-player", Name = "Music", Url = "https://music.example.com/", Scope = "https://music.example.com/" };
            var id = AppWindowId.For("default", app);
            Eq(id, "HallowBrowser.App.default.music-player", "1.32 app windows: an installed app's own taskbar ID");
            Ok(AppWindowId.For("gaming", app) != id, "1.32 app windows: the same app in another profile is another button");
            var adhoc1 = AppWindowId.For("default", SiteApps.Adhoc("https://chat.example.net/room/1")); var adhoc2 = AppWindowId.For("default", SiteApps.Adhoc("https://chat.example.net/room/1"));
            Ok(adhoc1 == adhoc2 && adhoc1.StartsWith("HallowBrowser.App.default.site-") && adhoc1 != AppWindowId.For("default", SiteApps.Adhoc("https://other.example.net/")), "1.32 app windows: a site that isn't installed gets a steady ID from its address");
            var weird = AppWindowId.For("p r.o\"f", new InstalledApp { Id = new string('x', 300) + " ./\\:" , Url = "https://x.example/" });
            Ok(weird.Length <= AppWindowId.MaxLength && !weird.Contains(" ") && weird.Substring(AppWindowId.Prefix.Length).Count(c => c == '.') == 1 && weird.All(c => char.IsLetterOrDigit(c) || c == '.' || c == '-'), "1.32 app windows: IDs stay within Windows' rules (" + weird.Length + " characters, no spaces)");
            Ok(AppWindowId.For("default", null) == null && AppWindowId.IsOurs(id) && !AppWindowId.IsOurs("Microsoft.Edge"), "1.32 app windows: no app, no ID");
        }

        static void WindowProps()
        {
            // a never-shown window of the test's own (WS_POPUP, off-screen)
            var src = new HwndSource(new HwndSourceParameters("Hallow 1.32 test") { WindowStyle = unchecked((int)0x80000000), PositionX = -32000, PositionY = -32000, Width = 10, Height = 10 });
            try
            {
                var h = src.Handle; var id = "HallowBrowser.App.test.unit-" + Guid.NewGuid().ToString("N").Substring(0, 6);
                Ok(AppWindowId.ReadForWindow(h) == null, "1.32 app windows: a new window has no ID of its own");
                Ok(AppWindowId.SetForWindow(h, id, "\"C:\\Test\\HallowBrowser.exe\" --app \"https://music.example.com/\" --profile default", "Music", "C:\\Test\\music.ico,0"), "1.32 app windows: the ID is set (" + AppWindowId.LastError + ")");
                Eq(AppWindowId.ReadForWindow(h), id, "1.32 app windows: Windows reads the window's ID back");
                Ok(AppWindowId.ReadForWindow(h, 2).Contains("--app") && AppWindowId.ReadForWindow(h, 4) == "Music", "1.32 app windows: ...with its relaunch command and name (pinning pins the app)");
                Ok(AppWindowId.ClearForWindow(h) && AppWindowId.ReadForWindow(h) == null, "1.32 app windows: cleared again (as on closing)");
            }
            finally { src.Dispose(); }
        }

        static void Shortcut()
        {
            var dir = SiteApps.StartMenuDir; Directory.CreateDirectory(dir);
            Ok(dir.StartsWith(BrowserSettings.TestDir, StringComparison.OrdinalIgnoreCase), "1.32 app windows: tests use the test folder's Start menu");
            var lnk = Path.Combine(dir, "Music test.lnk");
            try
            {
                if (!SiteApps.CreateShortcut(lnk, Program.ExePath, SiteApps.ShortcutArgs("https://music.example.com/", "default"), Program.ExePath, "test")) { Ok(false, "1.32 app windows: a test shortcut could be made"); return; }
                Ok(AppWindowId.ReadFromShortcut(lnk) == null, "1.32 app windows: a 1.31 shortcut has no ID");
                var id = "HallowBrowser.App.default.music-test";
                Ok(AppWindowId.SetOnShortcut(lnk, id), "1.32 app windows: the shortcut gets the app's ID (" + AppWindowId.LastError + ")");
                Eq(AppWindowId.ReadFromShortcut(lnk), id, "1.32 app windows: ...read back from the .lnk");
                Ok(SiteApps.ReadShortcut(lnk, "Arguments").Contains("--app"), "1.32 app windows: the shortcut still starts the app");
                Ok(BrowserWindow.IsOwnAppShortcut(lnk) && !BrowserWindow.IsOwnAppShortcut(Path.Combine(Path.GetTempPath(), "x.lnk")) && !BrowserWindow.IsOwnAppShortcut(Path.Combine(dir, "..", "x.lnk")), "1.32 app windows: only the browser's own shortcuts (its own folder) are ever changed");
                Ok(!AppWindowId.SetOnShortcut(Path.Combine(dir, "missing.lnk"), id), "1.32 app windows: no shortcut, nothing made");
            }
            finally { try { File.Delete(lnk); } catch { } }
        }

        static MediaState MS(int n, bool playing, bool video = false, bool next = false, string title = null) { return new MediaState { N = n, Playing = playing, Video = video, Next = next, Title = title }; }
        static void MediaFrames()
        {
            Ok(Media.Script.Contains("window.top!==window") && Media.Script.Contains("hallow:media-state") && Media.Script.Contains("hallow:media-play") && Media.Script.Contains("__hallowMedia"), "1.32 media: the page script also runs in frames and tells the browser what they play");
            Ok(Media.Script.IndexOf("inFrame", StringComparison.Ordinal) < Media.Script.IndexOf("hallow:media-state", StringComparison.Ordinal) && Media.Script.Contains("if(inFrame)"), "1.32 media: only a frame posts its state (the page itself is asked as in 1.5)");
            var m = Media.Merge(new List<MediaState> { MS(0, false), MS(1, true, true, false, "Embedded clip"), MS(2, false, false, true, "Paused track") });
            Ok(m.N == 3 && m.Playing && m.Video && m.Next && m.Title == "Embedded clip", "1.32 media: the page and its frames as one row (playing, video, next, the playing one's title)");
            Ok(Media.Merge(new List<MediaState> { null, MS(1, false, false, false, "Only") }).Title == "Only" && Media.Merge(new List<MediaState> { null }) == null, "1.32 media: a page with no answer still shows its frames");
            Eq(string.Join(",", Media.Plan(new List<MediaState> { MS(1, true), MS(1, false), MS(1, true) }, "toggle")), "0,2", "1.32 media: Pause pauses everything that plays (page and frames)");
            Eq(string.Join(",", Media.Plan(new List<MediaState> { MS(0, false), MS(0, false), MS(2, false) }, "toggle")), "2", "1.32 media: Play plays the first that has media");
            Eq(string.Join(",", Media.Plan(new List<MediaState> { MS(1, false), MS(1, false) }, "toggle")), "0", "1.32 media: ...the page first");
            Eq(string.Join(",", Media.Plan(new List<MediaState> { MS(1, true), MS(1, false, false, true) }, "next")), "1", "1.32 media: Next uses the first that has a next-track handler");
            Eq(Media.Plan(new List<MediaState> { null, MS(0, false) }, "toggle").Count, 0, "1.32 media: nothing to play - nothing is run");
            Eq(Media.Plan(new List<MediaState> { MS(1, true) }, "seek").Count, 0, "1.32 media: only Play / Pause, Next and Previous");
            var st = Media.FromMessage("hallow:media-state\t{\"n\":1,\"playing\":true,\"video\":true,\"next\":false,\"prev\":false,\"title\":\"" + new string('x', 500) + "\"}");
            Ok(st != null && st.Playing && st.Video && st.N == 1 && st.Title.Length == Media.MaxTitle, "1.32 media: a frame's message (title cut to " + Media.MaxTitle + ")");
            Ok(Media.FromMessage("hallow:media-play") == null && Media.FromMessage("hallow:media-state\tjunk") == null && Media.FromMessage("hallow:media-state\t" + new string(' ', 5000)) == null && Media.FromMessage(null) == null, "1.32 media: other or broken messages are ignored");
            Ok(Media.FromMessage("hallow:media-state\t{\"n\":-5}").N == 0 && Media.FromMessage("hallow:media-state\t{\"n\":99999}").N == 1000, "1.32 media: counts kept sane");
        }

        static void Prefs()
        {
            var s = new BrowserSettings(); s.Fix(); s.BlockThirdPartyCookies = true; s.DoNotTrack = true;
            var js = new JavaScriptSerializer { MaxJsonLength = 64 * 1024 * 1024 };
            // a made-up, used-looking Preferences file (~600 KB of other keys) as Chromium writes it: compact JSON
            var big = new Dictionary<string, object>();
            for (int i = 0; i < 4000; i++) big["site_" + i] = new Dictionary<string, object> { { "last_visit", "13370000000000" + i }, { "engagement", i * 0.5 }, { "note", new string('n', 80) } };
            var d = new Dictionary<string, object> { { "extensions", big }, { "profile", new Dictionary<string, object> { { "cookie_controls_mode", 1 }, { "block_third_party_cookies", true }, { "name", "Default" } } }, { "enable_do_not_track", true } };
            var text = js.Serialize(d);
            Ok(text.Length > 400000, "1.32 prefs: a big made-up Preferences file (" + text.Length / 1024 + " KB)");
            Ok(Engine.PrefsMatch(text, s), "1.32 prefs: the choices are already in it - left alone");
            var sw = Stopwatch.StartNew(); for (int i = 0; i < 5; i++) Engine.PrefsMatch(text, s); var quick = sw.Elapsed.TotalMilliseconds / 5;
            sw.Restart(); for (int i = 0; i < 2; i++) js.Serialize(js.Deserialize<Dictionary<string, object>>(text)); var full = sw.Elapsed.TotalMilliseconds / 2;
            Console.WriteLine("note 1.32 prefs: quick look " + quick.ToString("0.0") + " ms vs 1.31's parse + write " + full.ToString("0.0") + " ms per file");
            Ok(quick * 3 < full, "1.32 prefs: the quick look is much cheaper than 1.31's parse and rewrite (" + quick.ToString("0.0") + " vs " + full.ToString("0.0") + " ms)");
            s.DoNotTrack = false; Ok(!Engine.PrefsMatch(text, s), "1.32 prefs: a changed choice (Do Not Track off) is written");
            s.DoNotTrack = true; s.BlockThirdPartyCookies = false; Ok(!Engine.PrefsMatch(text, s), "1.32 prefs: a changed choice (third-party cookies) is written");
            s.BlockThirdPartyCookies = true;
            Ok(!Engine.PrefsMatch(text.Replace("\"enable_do_not_track\":true", "\"enable_do_not_track\":true,\"x\":{\"enable_do_not_track\":true}"), s), "1.32 prefs: a key there twice takes the full path");
            Ok(!Engine.PrefsMatch(text.Replace("\"block_third_party_cookies\":true,", ""), s), "1.32 prefs: a key missing takes the full path");
            Ok(!Engine.PrefsMatch("{\"cookie_controls_mode\":1,\"block_third_party_cookies\":true,\"enable_do_not_track\":true}", s), "1.32 prefs: cookie keys outside \"profile\" take the full path");
            Ok(!Engine.PrefsMatch(text.Replace("\"enable_do_not_track\":true", "\"enable_do_not_track\": true"), s), "1.32 prefs: another layout takes the full path");
            Ok(!Engine.PrefsMatch("", s) && !Engine.PrefsMatch(null, s), "1.32 prefs: an empty file takes the full path");
            // the real writer, in the test folder: the first start writes, the next ones leave the files alone; a change is written
            var w0 = Engine.PrefsWritten; var k0 = Engine.PrefsSkipped;
            Engine.WritePrefs(s); var w1 = Engine.PrefsWritten; var k1 = Engine.PrefsSkipped;
            Engine.WritePrefs(s); var w2 = Engine.PrefsWritten; var k2 = Engine.PrefsSkipped;
            Ok(w1 - w0 >= 1 && k2 - k1 == w1 - w0 && w2 == w1, "1.32 prefs: written once (" + (w1 - w0) + " files), then left alone on the next start (" + (k2 - k1) + " skipped)");
            var f = Path.Combine(BrowserSettings.EngineProfileFolder(BrowserSettings.WebViewProfile), "Preferences");
            var stamp = File.GetLastWriteTimeUtc(f);
            s.DoNotTrack = false; Engine.WritePrefs(s);
            var dd = js.Deserialize<Dictionary<string, object>>(File.ReadAllText(f));
            Ok(Engine.PrefsWritten > w2 && Equals(dd["enable_do_not_track"], false) && Engine.PrefsMatch(File.ReadAllText(f), s), "1.32 prefs: a changed choice is written (and matches after)");
            Ok(File.GetLastWriteTimeUtc(f) >= stamp, "1.32 prefs: the file changed only for the change");
            // Local State: nothing to take out -> not parsed
            Ok(Engine.LocalStateJson("{\"browser\":{\"x\":1}}", null) == null && Engine.LocalStateJson("{broken", null) == null, "1.32 Local State: no secure DNS to take out - left alone (not parsed)");
            Ok(Engine.LocalStateJson("{\"dns_over_https\":{\"mode\":\"secure\"}}", null) == "{}" && Engine.LocalStateJson("{}", "https://doh.example/dns-query") != null, "1.32 Local State: secure DNS still goes in and out");
            // spelling words: only when they change
            s.SpellWords = new List<string> { "hallowgg" }; Engine.WriteSpellWords(s);
            var sf = Path.Combine(BrowserSettings.EngineProfileFolder(BrowserSettings.WebViewProfile), "Custom Dictionary.txt");
            var t1 = File.GetLastWriteTimeUtc(sf); File.SetLastWriteTimeUtc(sf, t1.AddMinutes(-5)); var t2 = File.GetLastWriteTimeUtc(sf);
            Engine.WriteSpellWords(s);
            Ok(File.GetLastWriteTimeUtc(sf) == t2, "1.32 spell words: the same words - the file isn't written again");
            s.SpellWords.Add("speedrun"); Engine.WriteSpellWords(s);
            Ok(File.GetLastWriteTimeUtc(sf) > t2 && File.ReadAllText(sf).Contains("speedrun"), "1.32 spell words: a new word is written");
        }

        static void Settings()
        {
            var s = new BrowserSettings(); s.Fix();
            Ok(!s.SyncReadingList, "1.32 settings: the reading list's sync is off by default");
            var path = Path.Combine(BrowserSettings.TestDir, "settings131.json");
            File.WriteAllText(path, "{\"SyncOn\":true,\"SyncShieldFilters\":true}", new UTF8Encoding(false));
            var old = BrowserSettings.Read<BrowserSettings>(path);
            Ok(old != null && !old.SyncReadingList && old.SyncShieldFilters, "1.32 settings: a 1.31 settings file loads (reading list sync off)");
            Ok(!SyncData.SettingKeys.Contains("SyncReadingList"), "1.32 settings: the switch itself stays per PC (not synced)");
            try { File.Delete(path); } catch { }
        }
    }
}
