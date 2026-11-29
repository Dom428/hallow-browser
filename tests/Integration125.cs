// Hallow Browser 1.25 - integration test "v125", off-screen like the others (never shown, never focused, every page muted), its own
// test folder, MADE-UP data only (made-up games with made-up art, made-up shortcuts and history, made-up apps' status files, a FAKE Steam
// folder) and a local test server standing in for Open-Meteo and the suggestion service (no real network):
//  - the page's settings round trip through the real page (the customise panel's messages) and only from the new tab page;
//  - the clock in the page = the browser's own formatting (12 / 24-hour, padding, seconds), search addresses built the same way;
//  - shortcuts added / edited / reordered / removed from the page; widgets on / off / in order; notes saved;
//  - weather OFF by default: no request at all; on with a city: the stand-in is asked (place once, then the forecast), cached;
//  - suggestions OFF: nothing sent while typing; on: the stand-in is asked;
//  - your picture from a (made-up) file; the game art from the fake Steam library cache;
//  - pictures of the page (dark / light, 12-hour, game art, widgets, the customise panel, compact, 900 px) for a look.
//   BrowserTests.exe --integration <HallowBrowser.exe> <work folder> v125 [shots folder]
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Web.Script.Serialization;

namespace HallowBrowser.Tests
{
    public static class Integration125
    {
        static readonly JavaScriptSerializer js = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 };
        static int pass, fail; static StreamWriter report;
        static void Ok(bool c, string what) { var l = (c ? "ok   " : "FAIL ") + what; if (c) pass++; else fail++; Console.WriteLine(l); if (report != null) report.WriteLine(l); }
        static void Note(string what) { Console.WriteLine("note " + what); if (report != null) report.WriteLine("note " + what); }
        static string Cmd(string line, int ms = 60000) { return Family.Send("Browser", line, ms); }
        static string Val(string reply) { return reply != null && reply.StartsWith("ok ") ? reply.Substring(3) : null; }
        static T Wait<T>(Func<T> f, Func<T, bool> good, int ms) { var sw = Stopwatch.StartNew(); T v = f(); while (!good(v) && sw.ElapsedMilliseconds < ms) { Thread.Sleep(300); v = f(); } return v; }
        static Dictionary<string, object> J(string reply) { var v = Val(reply); try { return v == null ? null : js.Deserialize<Dictionary<string, object>>(v); } catch { return null; } }
        static object G(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) ? o : null; }
        static string S(Dictionary<string, object> d, string k) { var o = G(d, k); return o == null ? null : o as string ?? Convert.ToString(o, CultureInfo.InvariantCulture); }
        static long N(Dictionary<string, object> d, string k) { var o = G(d, k); try { return o == null ? -1 : Convert.ToInt64(o); } catch { return -1; } }
        static List<string> L(Dictionary<string, object> d, string k) { var a = G(d, k) as System.Collections.ArrayList; return a == null ? new List<string>() : a.Cast<object>().Select(x => x == null ? null : x.ToString()).ToList(); }
        static string Eval(int tab, string expr) { return Val(Cmd("test-eval " + tab + " " + expr)); }
        static string Str(string jsonString) { try { return jsonString == null ? null : js.Deserialize<string>(jsonString); } catch { return jsonString; } }

        // made-up game art: a sky, a sun, hills and a grid (no text, no real game's pictures)
        public static void Art(string file, int w, int h, Color top, Color bottom, Color sun, int seed)
        {
            var rnd = new Random(seed);
            using (var b = new Bitmap(w, h)) using (var g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var br = new LinearGradientBrush(new Rectangle(0, 0, w, h), top, bottom, 90f)) g.FillRectangle(br, 0, 0, w, h);
                for (int i = 0; i < 120; i++) using (var st = new SolidBrush(Color.FromArgb(rnd.Next(60, 200), 255, 255, 255))) { var r = (float)rnd.NextDouble() * 2 + 0.5f; g.FillEllipse(st, rnd.Next(w), rnd.Next(h / 2), r, r); }
                int sr = h / 3; var sc = new Point(w * (35 + seed % 30) / 100, h * 52 / 100);
                using (var sb = new LinearGradientBrush(new Rectangle(sc.X - sr, sc.Y - sr, sr * 2, sr * 2), sun, Color.FromArgb(255, bottom), 90f)) g.FillEllipse(sb, sc.X - sr, sc.Y - sr, sr * 2, sr * 2);
                for (int layer = 0; layer < 3; layer++)
                {
                    var pts = new List<PointF> { new PointF(0, h) }; float y0 = h * (0.62f + layer * 0.09f);
                    for (int x = 0; x <= w; x += w / 12) pts.Add(new PointF(x, y0 - (float)rnd.NextDouble() * h * (0.16f - layer * 0.04f)));
                    pts.Add(new PointF(w, h));
                    using (var hb = new SolidBrush(Color.FromArgb(255, (int)(bottom.R * (0.5 - layer * 0.15)), (int)(bottom.G * (0.5 - layer * 0.15)), (int)(bottom.B * (0.55 - layer * 0.15))))) g.FillPolygon(hb, pts.ToArray());
                }
                using (var pen = new Pen(Color.FromArgb(90, sun), 1.5f)) { for (int i = 1; i < 8; i++) { float y = h * 0.86f + i * i * h * 0.003f; g.DrawLine(pen, 0, y, w, y); } for (int i = -10; i <= 10; i++) g.DrawLine(pen, w / 2 + i * w / 40, h * 0.86f, w / 2 + i * w / 8, h); }
                b.Save(file, ImageFormat.Jpeg);
            }
        }

        public static int Main(string exe, string dir, string shotsArg)
        {
            Directory.CreateDirectory(dir);
            var run = Path.Combine(dir, "run"); Directory.CreateDirectory(run);
            Environment.SetEnvironmentVariable("HALLOW_BROWSER_TESTDIR", run);
            try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
            report = new StreamWriter(Path.Combine(dir, "..", "integration-v125.txt"), false) { AutoFlush = true };
            var shots = shotsArg ?? Path.Combine(dir, "..", "ntp125-shots"); Directory.CreateDirectory(shots);
            var srv = new TinyServer(); int P = 0;
            srv.Route = (path, h) =>
            {
                if (path.StartsWith("/v1/search")) return Tuple.Create("application/json", "{\"results\":[{\"name\":\"Testville\",\"latitude\":52.1234,\"longitude\":4.5678,\"country_code\":\"zz\"}]}", "Access-Control-Allow-Origin: *\r\n");
                if (path.StartsWith("/v1/forecast")) return Tuple.Create("application/json", "{\"current\":{\"temperature_2m\":11.6,\"weather_code\":2,\"is_day\":1},\"daily\":{\"temperature_2m_max\":[14.2],\"temperature_2m_min\":[6.8]}}", "");
                if (path.StartsWith("/suggest")) return Tuple.Create("application/json", "[\"q\",[\"starfall arena patch\",\"starfall arena maps\"]]", "");
                if (path.StartsWith("/page.html")) return Tuple.Create("text/html", "<!DOCTYPE html><title>Test page</title>ok", "");
                return Tuple.Create<string, string, string>(null, "not found", "");
            };
            srv.Start(); P = srv.Port;

            // ---- made-up games: a FAKE Steam (library cache art) and a stand-in Hallow Hub
            var games = new[] {
                Tuple.Create("9100001", "Starfall Arena", Color.FromArgb(20, 12, 48), Color.FromArgb(236, 72, 153), Color.FromArgb(253, 186, 116)),
                Tuple.Create("9100002", "Neon Drift Rally", Color.FromArgb(8, 22, 48), Color.FromArgb(14, 165, 233), Color.FromArgb(244, 114, 182)),
                Tuple.Create("9100003", "Iron Vanguard", Color.FromArgb(28, 18, 12), Color.FromArgb(234, 88, 12), Color.FromArgb(254, 240, 138)),
                Tuple.Create("9100004", "Hollow Depths", Color.FromArgb(6, 20, 22), Color.FromArgb(16, 185, 129), Color.FromArgb(167, 243, 208)),
                Tuple.Create("9100005", "Skyforge Tactics", Color.FromArgb(24, 16, 52), Color.FromArgb(124, 58, 237), Color.FromArgb(253, 224, 71)),
                Tuple.Create("9100006", "Pixel Odyssey", Color.FromArgb(40, 10, 20), Color.FromArgb(220, 38, 38), Color.FromArgb(251, 191, 36)) };
            var steam = Path.Combine(dir, "FakeSteam"); var cache = Path.Combine(steam, "appcache", "librarycache"); Directory.CreateDirectory(cache); Directory.CreateDirectory(Path.Combine(steam, "steamapps"));
            var hub = Path.Combine(run, "HallowHub"); var hubGames = new List<string>(); int k = 0;
            foreach (var g in games)
            {
                Directory.CreateDirectory(Path.Combine(hub, "meta", g.Item1));
                Art(Path.Combine(hub, "meta", g.Item1, "shot0.jpg"), 616, 353, g.Item3, g.Item4, g.Item5, k);
                Art(Path.Combine(cache, g.Item1 + "_library_hero.jpg"), 1920, 620, g.Item3, g.Item4, g.Item5, k);
                hubGames.Add("\"steam:" + g.Item1 + "\":{\"Name\":\"" + g.Item2 + "\",\"LastPlayed\":\"" + DateTime.Now.AddDays(-k).AddHours(-1).ToString("s") + "\",\"Minutes\":" + (900 - k * 100) + "}"); k++;
            }
            File.WriteAllText(Path.Combine(hub, "hub.json"), "{\"Games\":{" + string.Join(",", hubGames) + "}}");
            File.WriteAllText(Path.Combine(hub, "status.json"), "{\"app\":\"Hub\",\"version\":\"2.29\",\"running\":false,\"playing\":[],\"recent\":[]}");
            var clips = Path.Combine(run, "HallowClips"); Directory.CreateDirectory(clips);
            Art(Path.Combine(clips, "t1.jpg"), 480, 270, games[1].Item3, games[1].Item4, games[1].Item5, 7); Art(Path.Combine(clips, "t2.jpg"), 480, 270, games[0].Item3, games[0].Item4, games[0].Item5, 8);
            Func<string, string> q = p => p.Replace("\\", "\\\\");
            File.WriteAllText(Path.Combine(clips, "status.json"), "{\"app\":\"Clips\",\"lastSave\":{\"seq\":4,\"file\":\"" + q(Path.Combine(clips, "a.mp4")) + "\",\"time\":\"" + DateTime.Now.AddMinutes(-12).ToString("s") + "\",\"seconds\":30,\"game\":\"Neon Drift Rally\"},\"clips\":[" +
                "{\"file\":\"" + q(Path.Combine(clips, "Neon Drift Rally 2026-11-29.mp4")) + "\",\"game\":\"Neon Drift Rally\",\"time\":\"" + DateTime.Now.AddMinutes(-12).ToString("s") + "\",\"durationSec\":30,\"thumb\":\"" + q(Path.Combine(clips, "t1.jpg")) + "\"}," +
                "{\"file\":\"" + q(Path.Combine(clips, "Starfall Arena 2026-11-28.mp4")) + "\",\"game\":\"Starfall Arena\",\"time\":\"" + DateTime.Now.AddDays(-1).ToString("s") + "\",\"durationSec\":60,\"thumb\":\"" + q(Path.Combine(clips, "t2.jpg")) + "\"}]}");
            Directory.CreateDirectory(Path.Combine(run, "HallowOverlay")); File.WriteAllText(Path.Combine(run, "HallowOverlay", "status.json"), "{\"app\":\"Overlay\",\"visible\":true}");
            Directory.CreateDirectory(Path.Combine(run, "HallowGuard")); File.WriteAllText(Path.Combine(run, "HallowGuard", "status.json"), "{\"app\":\"Guard\",\"score\":94,\"scoreLabel\":\"Looking good\"}");
            Directory.CreateDirectory(Path.Combine(run, "HallowVPN")); File.WriteAllText(Path.Combine(run, "HallowVPN", "status.json"), "{\"connected\":true,\"connecting\":false,\"server\":\"nl812.vpn.example\",\"country\":\"Netherlands\"}");
            Directory.CreateDirectory(Path.Combine(run, "HallowTorrents")); File.WriteAllText(Path.Combine(run, "HallowTorrents", "status.json"), "{\"app\":\"Torrents\",\"running\":true,\"active\":2,\"seeding\":1,\"downKBps\":5320.5}");
            var today = DateTime.Now.ToString("yyyy-MM-dd"); var nowZ = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'");
            Directory.CreateDirectory(Path.Combine(run, "HallowShield"));
            File.WriteAllText(Path.Combine(run, "HallowShield", "status.json"), "{\"version\":\"1.8\",\"updated\":\"" + nowZ + "\",\"browsers\":[{\"name\":\"Hallow Browser\",\"profile\":\"Default\",\"version\":\"1.8\",\"level\":\"optimal\",\"blockedToday\":1284,\"blockedWeek\":9000,\"bannersToday\":3,\"updated\":\"" + nowZ + "\",\"day\":\"" + today + "\",\"id\":\"0123456789abcdef\"}],\"blockedToday\":1284,\"blockedWeek\":9000,\"bannersToday\":3}");
            File.WriteAllText(Path.Combine(run, "settings.json"), "{\"Search\":\"google\",\"NewTabHallow\":true,\"NewTabFamily\":true,\"NewTabTopSites\":true,\"NewTabClock\":true,\"GameCorner\":false,\"DefaultHintDismissed\":true,\"ShareShieldCounts\":false}");
            var pic = Path.Combine(dir, "made-up-picture.jpg"); Art(pic, 1600, 900, Color.FromArgb(14, 10, 30), Color.FromArgb(99, 102, 241), Color.FromArgb(251, 207, 232), 21);

            var t0 = DateTime.Now; Process br = null;
            try
            {
                var psi = new ProcessStartInfo(exe, "http://127.0.0.1:" + P + "/page.html") { UseShellExecute = false };
                psi.EnvironmentVariables["HALLOW_BROWSER_TESTDIR"] = run;
                psi.EnvironmentVariables["HALLOW_BROWSER_OFFSCREEN"] = "1";
                psi.EnvironmentVariables["HALLOW_BROWSER_STEAM_ROOT"] = steam;
                psi.EnvironmentVariables["HALLOW_BROWSER_WEATHER_URL"] = "http://127.0.0.1:" + P;
                psi.EnvironmentVariables["HALLOW_BROWSER_SUGGEST_URL"] = "http://127.0.0.1:" + P + "/suggest";
                psi.EnvironmentVariables["HALLOW_BROWSER_LAUNCH_LOG"] = Path.Combine(dir, "launch.log");
                psi.EnvironmentVariables["HALLOW_BROWSER_FAKEGAME"] = Path.Combine(dir, "game.txt"); File.WriteAllText(Path.Combine(dir, "game.txt"), "");
                br = Process.Start(psi); try { br.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
                var ping = Wait(() => Cmd("ping", 2000), r => r != null && r.StartsWith("ok"), 25000);
                Ok(ping != null && ping.Contains("\"version\":\"" + Program.Version + "\""), "browser answers ping: " + ping);
                Ok(Wait(() => Cmd("test-mute 0"), r => r == "ok", 20000) == "ok", "the test page is muted");

                // ---- made-up history (example.com sites only)
                var now = DateTime.Now.ToString("s"); var hist = new List<Dictionary<string, object>>();
                Action<string, string, int> hadd = (u, t, n) => hist.Add(new Dictionary<string, object> { { "Url", u }, { "Title", t }, { "Visits", n }, { "Last", now } });
                hadd("https://patch.example.com/", "Patch notes", 60); hadd("https://squad.example.net/planner", "Squad planner", 44); hadd("https://loadout.example.org/", "Loadout builder", 40);
                hadd("https://news.example.com/", "Hallow News", 33); hadd("https://maps.example.com/", "Map guide", 30); hadd("https://status.example.com/", "Server status", 26);
                hadd("https://esports.example.tv/schedule", "Esports schedule", 22); hadd("https://clips.example.com/editor", "Clip editor", 18); hadd("https://wiki.example.org/", "Game wiki", 15); hadd("https://shop.example.com/", "Gear shop", 9);
                Note("history: " + Cmd("test-nt-hist " + js.Serialize(hist)));
                Thread.Sleep(1500);

                // ---- the defaults: what the page is told, and weather off = nothing asked
                var st0 = J(Cmd("test-n5-settings"));
                Ok(S(st0, "fmt") == "windows" && S(st0, "theme") == "follow" && S(st0, "bg") == "hallow" && S(st0, "search") == "" && (bool)G(st0, "suggest") == false && N(st0, "rows") == 1, "defaults: clock like Windows, theme follows the browser, Hallow background, the address bar's engine, suggestions off, 1 row");
                Ok(string.Join(",", L(st0, "widgets")) == "games,status,clips,-recent,-downloads,-reading,-bookmarks,-notes,-weather,-news", "defaults: widgets games, status, clips on; the rest (weather, game news included) off: " + string.Join(",", L(st0, "widgets")));
                srv.Clear();
                var nt = int.Parse(Val(Cmd("test-new https://newtab.hallow/index.html")) ?? "-1"); Cmd("test-mute " + nt);
                Wait(() => Eval(nt, "document.querySelectorAll('.tl').length"), v => v != null && v != "0", 10000);
                Thread.Sleep(3000);
                var c0 = J(Cmd("test-n5-counts"));
                Ok(N(c0, "weatherRequests") == 0 && srv.Hits("/v1/").Count == 0, "weather OFF by default: a new tab page asks nothing (" + N(c0, "weatherRequests") + " requests, " + srv.Hits("/v1/").Count + " at the stand-in)");
                Ok(Str(Eval(nt, "C.widgets.filter(function(w){return w.on}).map(function(w){return w.id}).join()")) == "games,status,clips", "the page shows the default widgets");

                // ---- the clock: the page's own formatting = the browser's (12 / 24-hour, padding, seconds), for made-up times
                var times = new[] { new DateTime(2026, 11, 29, 16, 4, 9), new DateTime(2026, 11, 29, 0, 5, 0), new DateTime(2026, 11, 29, 9, 30, 59), new DateTime(2026, 11, 29, 12, 0, 1) };
                int same = 0, total = 0;
                foreach (var t in times) foreach (var h24 in new[] { true, false }) foreach (var pad in new[] { true, false }) foreach (var secs in new[] { true, false })
                {
                    total++;
                    var jsv = Str(Eval(nt, "fmtTime(new Date(" + t.Year + "," + (t.Month - 1) + "," + t.Day + "," + t.Hour + "," + t.Minute + "," + t.Second + "),{h24:" + (h24 ? "true" : "false") + ",pad:" + (pad ? "true" : "false") + ",secs:" + (secs ? "true" : "false") + "})"));
                    if (jsv == NtClock.Format(t, h24, pad, secs)) same++; else Note("clock differs: " + t + " h24=" + h24 + " pad=" + pad + " secs=" + secs + ": page " + jsv + ", browser " + NtClock.Format(t, h24, pad, secs));
                }
                Ok(same == total, "clock: the page formats " + total + " made-up times exactly as the browser does (12 / 24-hour, padding, seconds)");
                Ok(Str(Eval(nt, "greeting(16)")) == NtClock.Greeting(16) && Str(Eval(nt, "greeting(7)")) == NtClock.Greeting(7) && Str(Eval(nt, "greeting(23)")) == NtClock.Greeting(23), "clock: the greeting matches (afternoon, morning, evening)");
                var winH24 = NtClock.Use24("windows", CultureInfo.CurrentCulture);
                Ok(Eval(nt, "C.h24") == (winH24 ? "true" : "false"), "clock: like Windows by default = this PC's " + (winH24 ? "24" : "12") + "-hour time");
                // 12-hour from the page's own panel message
                Eval(nt, "set({fmt:'12'}),1"); Thread.Sleep(900);
                Ok(S(J(Cmd("test-n5-settings")), "fmt") == "12", "clock: 12-hour chosen in the page is saved");
                Ok(Eval(nt, "C.h24") == "false" && Str(Eval(nt, "document.getElementById('clk').textContent")).EndsWith(NtClock.Pm(CultureInfo.CurrentCulture)) == (DateTime.Now.Hour >= 12), "clock: the page shows 12-hour time with AM / PM (" + Str(Eval(nt, "document.getElementById('clk').textContent")) + ")");
                Eval(nt, "set({fmt:'24',secs:true}),1"); Thread.Sleep(900);
                var s24 = J(Cmd("test-n5-settings"));
                Ok(S(s24, "fmt") == "24" && (bool)G(s24, "secs"), "clock: 24-hour with seconds saved");
                Ok(System.Text.RegularExpressions.Regex.IsMatch(Str(Eval(nt, "document.getElementById('clk').textContent")) ?? "", @"^\d\d:\d\d:\d\d$"), "clock: shows HH:mm:ss (" + Str(Eval(nt, "document.getElementById('clk').textContent")) + ")");
                Eval(nt, "set({fmt:'windows',secs:false}),1"); Thread.Sleep(900);

                // ---- search: engines and your own address with %s; the page builds addresses like the browser
                Eval(nt, "set({eng:'startpage'}),1"); Thread.Sleep(900);
                Ok(S(J(Cmd("test-n5-settings")), "search") == "startpage" && Str(Eval(nt, "document.getElementById('q').placeholder")) == "Search Startpage or type an address", "search: Startpage chosen in the page; the box says so");
                var words = "rock & roll #1 100% caf\u00e9+";
                Ok(Str(Eval(nt, "searchUrl(" + js.Serialize(words) + ")")) == NtSearchSet.Url(NtSearchSet.Template("startpage", null), words).Replace("%21", "!").Replace("%27", "'").Replace("%28", "(").Replace("%29", ")").Replace("%2A", "*"), "search: words with & # % + and accents are encoded in the address (" + Str(Eval(nt, "searchUrl(" + js.Serialize(words) + ")")) + ")");
                Eval(nt, "set({custom:'https://search.example.com/find?x=1&q=%s&lang=en',eng:'custom'}),1"); Thread.Sleep(900);
                var sc = J(Cmd("test-n5-settings"));
                Ok(S(sc, "search") == "custom" && S(sc, "custom") == "https://search.example.com/find?x=1&q=%s&lang=en", "search: your own address with %s is saved");
                Ok(Str(Eval(nt, "searchUrl('a b')")) == "https://search.example.com/find?x=1&q=a%20b&lang=en" && Str(Eval(nt, "C.engName")) == "search.example.com", "search: %s replaced by the words; the box names its site");
                Eval(nt, "set({custom:'javascript:alert(1)//%s',eng:'custom'}),1"); Thread.Sleep(900);
                Ok(S(J(Cmd("test-n5-settings")), "custom") == "https://search.example.com/find?x=1&q=%s&lang=en", "search: a javascript: address is refused");
                Ok(Str(Eval(nt, "asAddr('example.com/path')")) == "https://example.com/path" && Eval(nt, "asAddr('two words')") == "null" && Eval(nt, "asAddr('javascript:alert(1)')") == "null", "search: an address goes there, words are searched, javascript: is never run");
                // suggestions: off = nothing sent while typing
                Eval(nt, "set({eng:'google'}),1"); Thread.Sleep(900);
                srv.Clear(); Eval(nt, "(function(){var q=document.getElementById('q');q.value='starfall';q.oninput();return 1})()"); Thread.Sleep(1200);
                Ok(srv.Hits("/suggest").Count == 0 && N(J(Cmd("test-n5-counts")), "suggestSends") == 0, "suggestions OFF: typing in the page's box sends nothing");
                Eval(nt, "set({suggestOn:true,suggest:true}),1"); Thread.Sleep(900);
                Eval(nt, "(function(){var q=document.getElementById('q');q.value='starfall';q.oninput();return 1})()");
                var sg = Wait(() => Eval(nt, "document.querySelectorAll('#sg li').length"), v => v == "2", 8000);
                Ok(srv.Hits("/suggest").Count >= 1 && sg == "2", "suggestions on: the (stand-in) engine is asked and the page lists its 2 suggestions");
                Eval(nt, "set({suggestOn:false,suggest:false,eng:''}),1"); Eval(nt, "(function(){var q=document.getElementById('q');q.value='';hideSg();return 1})()"); Thread.Sleep(900);

                // ---- shortcuts: add / edit / reorder / remove from the page
                Eval(nt, "chrome.webview.postMessage('hallow:nt-add\\tteam.example.com/raid\\tRaid night\\t\\ud83c\\udfae'),1"); Thread.Sleep(800);
                var p1 = L(J(Cmd("test-n5-settings")), "pinned");
                Ok(p1.Contains("https://team.example.com/raid|Raid night|\ud83c\udfae"), "shortcuts: added from the page with a name and an emoji icon (https added): " + string.Join("; ", p1));
                Eval(nt, "chrome.webview.postMessage('hallow:nt-add\\tnot a url\\tx\\t'),1"); Thread.Sleep(600);
                Ok(L(J(Cmd("test-n5-settings")), "pinned").Count == p1.Count, "shortcuts: an address with spaces is refused");
                Eval(nt, "chrome.webview.postMessage('hallow:nt-edit\\thttps://team.example.com/raid\\thttps://team.example.com/raids\\tRaids\\tR'),1"); Thread.Sleep(800);
                var p2 = L(J(Cmd("test-n5-settings")), "pinned");
                Ok(p2.Contains("https://team.example.com/raids|Raids|R") && !p2.Any(x => x.StartsWith("https://team.example.com/raid|")), "shortcuts: edited in place (address, name, icon)");
                Eval(nt, "chrome.webview.postMessage('hallow:nt-edit\\thttps://maps.example.com/\\thttps://maps.example.com/\\tMaps\\t'),1"); Thread.Sleep(800);
                var p3 = L(J(Cmd("test-n5-settings")), "pinned");
                Ok(p3.Contains("https://maps.example.com/|Maps|"), "shortcuts: editing a most-visited tile makes it yours (pinned)");
                Eval(nt, "hallowRefresh()"); Thread.Sleep(600);
                var order = Str(Eval(nt, "JSON.stringify([].slice.call(document.querySelectorAll('.tl')).map(function(t){return [t.dataset.u,t.querySelector('span').textContent]}))"));
                var ord = js.Deserialize<List<List<string>>>(order);
                // drag the 5th tile to the front (what the page sends on drop)
                var moved = ord[4]; ord.RemoveAt(4); ord.Insert(0, moved);
                Eval(nt, "chrome.webview.postMessage('hallow:nt-order\\t'+" + js.Serialize(js.Serialize(ord)) + "+'\\t'+" + js.Serialize(moved[0]) + "),1"); Thread.Sleep(900);
                var p4 = L(J(Cmd("test-n5-settings")), "pinned");
                Ok(p4.Count > 0 && p4[0].StartsWith(moved[0] + "|"), "shortcuts: dragged to the front, it is first (pinned): " + string.Join("; ", p4.Select(x => x.Split('|')[0])));
                Eval(nt, "hallowRefresh()"); Thread.Sleep(500);
                Ok(Str(Eval(nt, "document.querySelector('.tl').dataset.u")) == moved[0], "shortcuts: the page shows the new order");
                Eval(nt, "chrome.webview.postMessage('hallow:nt-unpin\\thttps://team.example.com/raids'),1"); Thread.Sleep(700);
                Ok(!L(J(Cmd("test-n5-settings")), "pinned").Any(x => x.StartsWith("https://team.example.com/raids|")), "shortcuts: removed");
                Eval(nt, "set({rows:2}),1"); Thread.Sleep(1000); Eval(nt, "hallowRefresh()"); Thread.Sleep(500);
                Ok(N(J(Cmd("test-n5-settings")), "rows") == 2 && int.Parse(Eval(nt, "document.querySelectorAll('.tl').length")) > 8, "shortcuts: 2 rows shows more than 8 tiles (" + Eval(nt, "document.querySelectorAll('.tl').length") + ")");
                Eval(nt, "set({fill:false}),1"); Thread.Sleep(1000); Eval(nt, "hallowRefresh()"); Thread.Sleep(500);
                var pinnedCount = L(J(Cmd("test-n5-settings")), "pinned").Count;
                Ok(Eval(nt, "document.querySelectorAll('.tl').length") == pinnedCount.ToString(), "shortcuts: without most-visited sites only yours show (" + pinnedCount + ")");
                Eval(nt, "set({fill:true,rows:1}),1"); Thread.Sleep(900);
                // only the new tab page may change any of this
                Eval(0, "(function(){try{chrome.webview.postMessage('hallow:nt-cfg\\t{\"theme\":\"light\",\"rows\":3}');chrome.webview.postMessage('hallow:nt-add\\tevil.example\\tEvil\\t');}catch(e){}return 1})()"); Thread.Sleep(800);
                var sEvil = J(Cmd("test-n5-settings"));
                Ok(S(sEvil, "theme") == "follow" && N(sEvil, "rows") == 1 && !L(sEvil, "pinned").Any(x => x.Contains("evil.example")), "an ordinary page can't change the new tab page (settings, shortcuts)");

                // ---- widgets: on / off and order, their data, notes
                Cmd("test-n5-fill");
                Eval(nt, "set({widgets:[{id:'notes',on:true},{id:'status',on:true},{id:'games',on:true},{id:'recent',on:true},{id:'downloads',on:true},{id:'reading',on:true},{id:'bookmarks',on:true},{id:'clips',on:false},{id:'weather',on:false},{id:'news',on:false}]}),1");
                Thread.Sleep(1200);
                var sw = J(Cmd("test-n5-settings"));
                Ok(string.Join(",", L(sw, "widgets")) == "notes,status,games,recent,downloads,reading,bookmarks,-clips,-weather,-news", "widgets: order and on / off saved: " + string.Join(",", L(sw, "widgets")));
                Eval(nt, "hallowRefresh()"); Eval(nt, "hallowFamily()"); Thread.Sleep(900);
                var shown = Str(Eval(nt, "[].slice.call(document.querySelectorAll('#hf>section')).map(function(s){return s.dataset.w}).join()"));
                Ok(shown == "notes,status,games,recent,downloads,reading,bookmarks", "widgets: the page shows them in that order (" + shown + ")");
                Ok(Str(Eval(nt, "document.getElementById('w-recent').textContent")).Contains("Squad planner") && Str(Eval(nt, "document.getElementById('w-downloads').textContent")).Contains("starfall-mod-pack-2.4.zip") && Str(Eval(nt, "document.getElementById('w-reading').textContent")).Contains("Season 7"), "widgets: recently closed, downloads and reading list show their (made-up) items");
                var stTxt = Str(Eval(nt, "[].slice.call(document.querySelectorAll('#w-status .st')).map(function(d){return d.textContent}).join(' | ')"));
                Ok(stTxt.Contains("VPN") && stTxt.Contains("Netherlands") && stTxt.Contains("Torrents2 downloading") && stTxt.Contains("Last clip") && stTxt.Contains("Guard") && stTxt.Contains("Overlay"), "Hallow status: VPN, Torrents, the last clip, Guard and the Overlay switch (" + stTxt + ")");
                Eval(nt, "(function(){var i=document.querySelector('#w-notes input.add');i.value='Raid night Friday 9 pm';i.onkeydown({key:'Enter'});return 1})()"); Thread.Sleep(700);
                Eval(nt, "(function(){var i=document.querySelector('#w-notes input.add');i.value='Charge the controller';i.onkeydown({key:'Enter'});return 1})()"); Thread.Sleep(700);
                Eval(nt, "(function(){var c=document.querySelector('#w-notes .td input');c.checked=true;c.onchange();return 1})()"); Thread.Sleep(700);
                Ok(string.Join(",", L(J(Cmd("test-n5-settings")), "todos")) == "x Raid night Friday 9 pm,o Charge the controller", "notes: added and ticked in the page, kept in settings (" + string.Join(",", L(J(Cmd("test-n5-settings")), "todos")) + ")");

                // ---- weather: on with a city -> the stand-in is asked (place once, forecast), cached for 30 minutes
                srv.Clear();
                Eval(nt, "set({widgets:C.widgets.map(function(w){return {id:w.id,on:w.id==='weather'?true:w.on}}),city:'Testville',units:'c'}),1");
                var wx = Wait(() => Str(Eval(nt, "(document.getElementById('w-weather')||{}).textContent||''")), v => v != null && v.Contains("12\u00b0"), 15000);
                Ok(wx != null && wx.Contains("12\u00b0") && wx.Contains("Partly cloudy") && wx.Contains("Testville, ZZ"), "weather on: the page shows the stand-in's forecast (" + wx + ")");
                Ok(srv.Hits("/v1/search").Count == 1 && srv.Hits("/v1/forecast").Count == 1 && srv.Hits("/v1/forecast")[0]["path"].Contains("latitude=52.1234&longitude=4.5678"), "weather: the place once, then the forecast for it (local stand-in only)");
                Ok(S(J(Cmd("test-n5-settings")), "place") == "Testville, ZZ|52.1234|4.5678|Testville", "weather: the place is remembered (not asked again)");
                var nt2 = int.Parse(Val(Cmd("test-new https://newtab.hallow/index.html")) ?? "-1"); Cmd("test-mute " + nt2); Thread.Sleep(2500);
                Ok(srv.Hits("/v1/").Count == 2, "weather: another new tab within 30 minutes asks nothing new (" + srv.Hits("/v1/").Count + " requests in all)");
                Cmd("test-close " + nt2);

                // ---- your picture (a made-up file) and the game art (the fake Steam library cache)
                Cmd("test-n5-pickfile " + pic);
                Eval(nt, "chrome.webview.postMessage('hallow:nt-pickbg'),1"); Thread.Sleep(1200);
                var sp = J(Cmd("test-n5-settings"));
                Ok(S(sp, "bg") == "image" && S(sp, "bgImage") != null && S(sp, "bgImage").StartsWith("bg/user-") && File.Exists(Path.Combine(run, "Local", "newtab", S(sp, "bgImage").Replace('/', '\\'))), "picture: the chosen file is copied beside the page and used (" + S(sp, "bgImage") + ")");
                Eval(nt, "set({bg:'game',game:'9100003'}),1"); Thread.Sleep(2500);
                var gw = J(Cmd("test-n5-write")); var famj = J("ok " + S(gw, "family"));
                Ok(S(famj, "bg") != null && S(famj, "bg").StartsWith("bg/game-9100003.jpg") && File.Exists(Path.Combine(run, "Local", "newtab", "bg", "game-9100003.jpg")), "game art: Iron Vanguard's library hero from the (fake) Steam cache, copied beside the page (" + S(famj, "bg") + ")");
                Ok(File.ReadAllText(Path.Combine(run, "Local", "newtab", "index.html")).Contains("bg/game-9100003.jpg"), "game art: written into index.html too (the next new tab paints it at once)");

                // ---- reset: the look and choices go back; shortcuts and notes stay
                Eval(nt, "chrome.webview.postMessage('hallow:nt-reset'),1"); Thread.Sleep(1000);
                var sr = J(Cmd("test-n5-settings"));
                Ok(S(sr, "bg") == "hallow" && S(sr, "fmt") == "windows" && string.Join(",", L(sr, "widgets")) == "games,status,clips,-recent,-downloads,-reading,-bookmarks,-notes,-weather,-news" && L(sr, "todos").Count == 2 && L(sr, "pinned").Count == L(sw, "pinned").Count && S(sr, "city") == "Testville",
                    "reset to default: the look, clock and widgets are back; shortcuts, notes and the city stay");
                Ok(Eval(nt, "chrome.webview.postMessage('x'),1") != null, "page still answers after reset");

                // ================= pictures (made-up data), checked for overlaps, sideways scrolling and clipped text
                Cmd("test-n5-cfg " + js.Serialize(new Dictionary<string, object> { { "rows", 1 } }));
                Func<string, int, int, bool, string, string, bool> shot = (name, W, H, light, cfg, script) =>
                {
                    if (cfg != null) Cmd("test-n5-cfg " + cfg);
                    Cmd("test-n5-write");
                    var png = Path.Combine(shots, name + ".png");
                    var r = J(Cmd("test-n5-render " + W + " " + H + " " + (light ? "1" : "0") + " " + png + (script != null ? " " + script : ""), 90000));
                    if (r == null) { Ok(false, "picture " + name + ": rendered"); return false; }
                    var ov = L(r, "overlaps"); var cl = L(r, "clipped"); var pnl = G(r, "panel") as Dictionary<string, object>;
                    Note("picture " + name + ": " + N(r, "vw") + "x" + N(r, "vh") + ", page height " + N(r, "scrollH") + ", widgets " + string.Join(",", L(r, "widgets")) + ", clock \"" + S(r, "clock") + "\" \"" + S(r, "sub") + "\"" + (ov.Count > 0 ? ", overlaps: " + string.Join("; ", ov.Take(4)) : "") + (cl.Count > 0 ? ", clipped: " + string.Join("; ", cl.Take(6)) : ""));
                    Ok(ov.Count == 0 && !(bool)G(r, "hscroll") && cl.Count == 0 && (pnl == null || (N(pnl, "r") == N(r, "vw") && !(bool)G(pnl, "hs"))), "picture " + name + ": nothing overlaps, no sideways scrolling, no clipped text" + (pnl != null ? ", the panel fits" : ""));
                    Ok(File.Exists(png) && new FileInfo(png).Length > 5000, "picture " + name + ": saved");
                    return true;
                };
                var defaults = js.Serialize(new Dictionary<string, object> { { "theme", "follow" }, { "bg", "hallow" }, { "grad", "ember" }, { "fmt", "windows" }, { "secs", false }, { "dens", "comfortable" }, { "align", "center" }, { "rows", 1 },
                    { "widgets", new[] { "games", "status", "clips" }.Select(x => new Dictionary<string, object> { { "id", x }, { "on", true } }).Concat(new[] { "recent", "downloads", "reading", "bookmarks", "notes", "weather", "news" }.Select(x => new Dictionary<string, object> { { "id", x }, { "on", false } })).ToList() } });
                const string weatherJs = "hallowWeather({t:12,hi:14,lo:7,kind:'partly',text:'Partly cloudy',place:'Testville, ZZ',u:'C'})";
                shot("default-dark", 1280, 800, false, defaults, null);
                shot("default-light", 1280, 800, true, null, null);
                shot("clock-12h-dark", 1280, 800, false, js.Serialize(new Dictionary<string, object> { { "fmt", "12" } }), null);
                shot("game-art-dark", 1280, 800, false, js.Serialize(new Dictionary<string, object> { { "fmt", "windows" }, { "bg", "game" }, { "game", "9100001" }, { "blur", false }, { "dim", 45 } }), null);
                shot("game-art-blur-light", 1280, 800, true, js.Serialize(new Dictionary<string, object> { { "game", "9100002" }, { "blur", true }, { "dim", 40 } }), null);
                var all = js.Serialize(new Dictionary<string, object> { { "bg", "hallow" }, { "grad", "dusk" }, { "widgets", new[] { "games", "status", "weather", "notes", "downloads", "recent", "reading", "bookmarks", "clips", "news" }.Select(x => new Dictionary<string, object> { { "id", x }, { "on", x != "news" } }).ToList() } });
                shot("widgets-dark", 1440, 1080, false, all, weatherJs);
                shot("widgets-light", 1440, 1080, true, null, weatherJs);
                shot("customise-dark", 1280, 800, false, js.Serialize(new Dictionary<string, object> { { "grad", "ember" } }), "hallowPanel()");
                shot("customise-light", 1280, 800, true, null, "hallowPanel()");
                shot("customise-widgets-dark", 1280, 800, false, null, "hallowPanel('weather')");
                shot("compact-dark", 1280, 800, false, js.Serialize(new Dictionary<string, object> { { "dens", "compact" } }), weatherJs);
                shot("left-picture-dark", 1280, 800, false, js.Serialize(new Dictionary<string, object> { { "dens", "comfortable" }, { "align", "left" }, { "bg", "image" }, { "dim", 35 } }), weatherJs);
                shot("narrow-900-dark", 900, 800, false, js.Serialize(new Dictionary<string, object> { { "align", "center" }, { "bg", "hallow" }, { "grad", "aurora" } }), weatherJs);
                shot("narrow-900-light", 900, 800, true, null, weatherJs);
                shot("narrow-900-customise-dark", 900, 800, false, null, "hallowPanel()");
                shot("plain-dark", 1280, 800, false, js.Serialize(new Dictionary<string, object> { { "bg", "plain" }, { "widgets", new[] { "games", "status", "clips" }.Select(x => new Dictionary<string, object> { { "id", x }, { "on", true } }).ToList() } }), null);
                Cmd("test-n5-cfg " + defaults);
            }
            catch (Exception e) { Ok(false, "exception: " + e); }
            finally
            {
                try { if (br != null && !br.HasExited) { Cmd("quit", 3000); if (!br.WaitForExit(8000)) br.Kill(); } } catch { }
                Thread.Sleep(1500);
                foreach (var p in Process.GetProcessesByName("HallowBrowser")) { try { if (string.Equals(p.MainModule.FileName, exe, StringComparison.OrdinalIgnoreCase) && p.StartTime >= t0) p.Kill(); } catch { } }
                srv.Stop();
                var msg = fail == 0 ? "INTEGRATION v125: ALL " + pass + " PASSED" : "INTEGRATION v125: " + fail + " FAILED, " + pass + " passed";
                Console.WriteLine(msg); if (report != null) { report.WriteLine(msg); report.Dispose(); }
            }
            return fail == 0 ? 0 : 1;
        }
    }
}
