// Hallow Browser 1.25 - unit tests: the new tab page's settings (defaults, a 1.24 file, a round trip, bad values), the clock (12 / 24-hour /
// like Windows for several cultures, padding, seconds, AM / PM, the greeting), search addresses (engines, your own with %s, encoding,
// what's refused), shortcuts (add / edit / reorder / icons), widgets (order, on / off, the old switches), weather OFF by default (no
// request at all; a stand-in function only), Hallow status lines, the customise panel's messages and the page itself (no network).
// Made-up data only; no network, no browsers started.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Web.Script.Serialization;

namespace HallowBrowser.Tests
{
    public static class V125
    {
        static void Ok(bool c, string what) { Run.Ok(c, what); }
        static void Eq(object a, object b, string what) { Run.Eq(a, b, what); }
        static readonly JavaScriptSerializer js = new JavaScriptSerializer();
        public static void All() { Settings(); Clock(); Search(); Shortcuts(); Widgets(); Weather(); Status(); Panel(); Data(); Page(); Version(); }

        static string Temp(string name) { var d = Path.Combine(BrowserSettings.TestDir ?? Path.GetTempPath(), "v125"); Directory.CreateDirectory(d); return Path.Combine(d, name); }
        static BrowserSettings Fresh() { var s = new BrowserSettings(); s.Fix(); return s; }

        static void Settings()
        {
            var f = Temp("settings-124.json");
            File.WriteAllText(f, "{\"Search\":\"duckduckgo\",\"NewTabClock\":true,\"NewTabTopSites\":true,\"NewTabPinned\":[{\"Url\":\"https://raids.example.com/\",\"Title\":\"Raids\"}],\"GameCorner\":false}");
            var s = BrowserSettings.LoadFrom(f);
            Ok(s.NtTheme == "follow" && s.NtDensity == "comfortable" && s.NtAlign == "center" && s.NtBrand && s.NtBg == "hallow" && s.NtGradient == "ember" && s.NtBgBlur && s.NtBgDim == 45, "1.25 settings: a 1.24 file gets the look's defaults (follow, comfortable, centred, Hallow gradient, blur, 45% dim)");
            Ok(s.NtClockFormat == "windows" && !s.NtSeconds && s.NtDate && s.NtGreeting && s.NewTabClock, "1.25 settings: the clock like Windows, no seconds, date and greeting on");
            Ok(s.NtSearch == "" && !s.NtSuggest && s.NtSearchCustom == null, "1.25 settings: search like the address bar, suggestions OFF");
            Ok(s.NtTopFill && s.NtRows == 1 && s.NewTabPinned.Count == 1 && s.NewTabPinned[0].Icon == null, "1.25 settings: most visited fill the shortcuts, 1 row; the pinned tile kept (no icon of its own)");
            Eq(string.Join(",", s.NtWidgets), "games,status,clips,-recent,-downloads,-reading,-bookmarks,-notes,-weather,-news", "1.25 settings: widgets - games, status and clips on; weather and game news off");
            Ok(s.NtWeatherCity == null && s.NtWeatherUnits == "c" && s.NtTodos.Count == 0, "1.25 settings: no city, °C, no notes");
            // a round trip
            s.NtTheme = "light"; s.NtDensity = "compact"; s.NtAlign = "left"; s.NtBg = "game"; s.NtBgGame = "9100001"; s.NtBgBlur = false; s.NtBgDim = 30; s.NtClockFormat = "12"; s.NtSeconds = true;
            s.NtSearch = "custom"; s.NtSearchCustom = "https://search.example.com/?q=%s"; s.NtSuggest = true; s.NtRows = 3; s.NtTopFill = false; s.NtWeatherCity = "Testville"; s.NtWeatherUnits = "f";
            s.NtWidgets = new List<string> { "notes", "-games", "weather" }; s.Fix(); s.NtTodos.Add(new NtTodo { Text = "Raid night", Done = true }); s.NewTabPinned[0].Icon = "R";
            var g = Temp("settings-125.json");
            using (var o = File.Create(g)) new DataContractJsonSerializer(typeof(BrowserSettings)).WriteObject(o, s);
            var r = BrowserSettings.LoadFrom(g);
            Ok(r.NtTheme == "light" && r.NtDensity == "compact" && r.NtAlign == "left" && r.NtBg == "game" && r.NtBgGame == "9100001" && !r.NtBgBlur && r.NtBgDim == 30 && r.NtClockFormat == "12" && r.NtSeconds, "1.25 settings: the look and clock round-trip");
            Ok(r.NtSearch == "custom" && r.NtSearchCustom == "https://search.example.com/?q=%s" && r.NtSuggest && r.NtRows == 3 && !r.NtTopFill && r.NtWeatherCity == "Testville" && r.NtWeatherUnits == "f", "1.25 settings: search, shortcuts and weather round-trip");
            Ok(r.NtWidgets.Take(3).SequenceEqual(new[] { "notes", "-games", "weather" }) && r.NtWidgets.Count == NtWidgetSet.All.Length && r.NtTodos.Count == 1 && r.NtTodos[0].Done && r.NewTabPinned[0].Icon == "R", "1.25 settings: widget order (the rest appended), notes and icons round-trip");
            // bad values
            File.WriteAllText(f, "{\"NtTheme\":\"purple\",\"NtDensity\":\"huge\",\"NtRows\":9,\"NtBgDim\":200,\"NtClockFormat\":\"13\",\"NtSearch\":\"yahoo\",\"NtSearchCustom\":\"javascript:alert(1)%s\",\"NtWidgets\":[\"weather\",\"bogus\",\"-games\",\"weather\",null],\"NtBg\":\"image\",\"NtBgImage\":\"..\\\\..\\\\evil.jpg\",\"NtBgGame\":\"12ab\",\"NtWeatherUnits\":\"k\",\"NtTodos\":[null,{\"Text\":\"   \"},{\"Text\":\"ok\"}],\"NewTabPinned\":[{\"Url\":\"https://a.example/\",\"Title\":\"A\",\"Icon\":\"<b>xyz\"}]}");
            var b = BrowserSettings.LoadFrom(f);
            Ok(b.NtTheme == "follow" && b.NtDensity == "comfortable" && b.NtRows == 3 && b.NtBgDim == 80 && b.NtClockFormat == "windows" && b.NtSearch == "" && b.NtSearchCustom == null, "1.25 settings: bad values from a file go back to safe ones");
            Ok(b.NtBg == "hallow" && b.NtBgImage == null && b.NtBgGame == null && b.NtWeatherUnits == "c", "1.25 settings: a picture outside the page's own folder is refused (back to Hallow); a bad game id dropped");
            Ok(string.Join(",", b.NtWidgets.Take(2)) == "weather,-games" && b.NtWidgets.Count == NtWidgetSet.All.Length && !b.NtWidgets.Contains("bogus"), "1.25 settings: unknown and repeated widgets dropped");
            Ok(b.NtTodos.Count == 1 && b.NtTodos[0].Text == "ok" && b.NewTabPinned[0].Icon == "bx", "1.25 settings: empty notes dropped; an icon is at most two characters, no markup");
            // reset keeps yours
            var z = r; z.ResetNewTab();
            Ok(z.NtTheme == "follow" && z.NtBg == "hallow" && z.NtClockFormat == "windows" && z.NtSearch == "" && !z.NtSuggest && z.NtRows == 1 && z.NtTopFill && z.NtWidgets[0] == "games", "1.25 reset: the look, clock, search, shortcut and widget choices go back");
            Ok(z.NewTabPinned.Count == 1 && z.NtTodos.Count == 1 && z.NtWeatherCity == "Testville" && z.NtSearchCustom == "https://search.example.com/?q=%s", "1.25 reset: your shortcuts, notes, city and own search address stay");
            Ok(BrowserSettings.Read<BrowserSettings>(g) != null, "1.25 settings: the file is valid JSON for DataContract");
        }

        static void Clock()
        {
            CultureInfo us = CultureInfo.GetCultureInfo("en-US"), gb = CultureInfo.GetCultureInfo("en-GB"), de = CultureInfo.GetCultureInfo("de-DE"), jp = CultureInfo.GetCultureInfo("ja-JP");
            Ok(!NtClock.Use24("windows", us) && NtClock.Use24("windows", gb) && NtClock.Use24("windows", de), "1.25 clock: like Windows - en-US is 12-hour, en-GB and de-DE 24-hour");
            Ok(NtClock.Use24("24", us) && !NtClock.Use24("12", gb), "1.25 clock: 24-hour / 12-hour override Windows");
            Ok(!NtClock.Pad("windows", us) && NtClock.Pad("windows", gb) && NtClock.Pad("24", us) && !NtClock.Pad("12", gb), "1.25 clock: a leading zero as Windows' pattern says (h:mm vs HH:mm); always for 24-hour, never for 12-hour");
            var t = new DateTime(2026, 11, 29, 16, 4, 9);
            Eq(NtClock.Format(t, true, true, false), "16:04", "1.25 clock: 24-hour 16:04 (what the user saw)");
            Eq(NtClock.Format(t, false, false, false) + " " + NtClock.Suffix(t, false, us), "4:04 PM", "1.25 clock: 12-hour 4:04 PM");
            Eq(NtClock.Format(t, true, true, true), "16:04:09", "1.25 clock: seconds");
            Eq(NtClock.Format(new DateTime(2026, 1, 1, 0, 5, 0), false, false, false) + " " + NtClock.Suffix(new DateTime(2026, 1, 1, 0, 5, 0), false, us), "12:05 AM", "1.25 clock: midnight is 12:05 AM");
            Eq(NtClock.Format(new DateTime(2026, 1, 1, 12, 0, 0), false, false, false) + " " + NtClock.Suffix(new DateTime(2026, 1, 1, 12, 0, 0), false, us), "12:00 PM", "1.25 clock: noon is 12:00 PM");
            Eq(NtClock.Format(new DateTime(2026, 1, 1, 7, 5, 0), true, false, false), "7:05", "1.25 clock: 24-hour without padding (H:mm) 7:05");
            Eq(NtClock.Format(new DateTime(2026, 1, 1, 7, 5, 0), true, true, false), "07:05", "1.25 clock: 24-hour padded 07:05");
            Eq(NtClock.Suffix(t, true, us), "", "1.25 clock: no AM / PM in 24-hour time");
            Ok(NtClock.Pm(jp).Length > 0 && NtClock.Am(CultureInfo.InvariantCulture) == "AM", "1.25 clock: the culture's own AM / PM words (" + NtClock.Pm(jp) + "), AM / PM when it has none");
            Ok(NtClock.Greeting(4) == "Good evening" && NtClock.Greeting(5) == "Good morning" && NtClock.Greeting(11) == "Good morning" && NtClock.Greeting(12) == "Good afternoon" && NtClock.Greeting(17) == "Good afternoon" && NtClock.Greeting(18) == "Good evening", "1.25 clock: greetings by the hour");
            Eq(NtClock.Label("windows", gb), "Like Windows (24-hour)", "1.25 clock: the label says what Windows uses");
            var s = Fresh(); s.NtClockFormat = "12";
            var p = NtConfig.Page(s, false, gb);
            Ok((bool)p["h24"] == false && (bool)p["wh24"] == true && (string)p["loc"] == "en-GB" && (string)p["am"] == NtClock.Am(gb), "1.25 clock: the page is told the choice, Windows' own and the culture");
        }

        static void Search()
        {
            Eq(NtSearchSet.Template("startpage", null), "https://www.startpage.com/do/search?q=%s", "1.25 search: Startpage");
            Eq(NtSearchSet.Template("ecosia", null), "https://www.ecosia.org/search?q=%s", "1.25 search: Ecosia");
            Ok(NtSearchSet.Template("google", null).StartsWith("https://www.google.com/search?q=") && NtSearchSet.Template("brave", null).StartsWith("https://search.brave.com/search?q=") && NtSearchSet.Template("bing", null).StartsWith("https://www.bing.com/") && NtSearchSet.Template("duckduckgo", null).StartsWith("https://duckduckgo.com/"), "1.25 search: Google, Brave, Bing, DuckDuckGo as the address bar has them");
            Eq(NtSearchSet.Url("https://www.google.com/search?q=%s", "rock & roll #1 100% +x"), "https://www.google.com/search?q=rock%20%26%20roll%20%231%20100%25%20%2Bx", "1.25 search: words encoded (& # % + and spaces)");
            Eq(NtSearchSet.Url("https://s.example.com/%s/x?q=%s", "a/b"), "https://s.example.com/a%2Fb/x?q=a%2Fb", "1.25 search: every %s is replaced; / encoded");
            Eq(NtSearchSet.Url("https://s.example.com/?q=%s", "caf\u00e9 \u30b2\u30fc\u30e0"), "https://s.example.com/?q=caf%C3%A9%20%E3%82%B2%E3%83%BC%E3%83%A0", "1.25 search: accents and other scripts as UTF-8");
            Ok(NtSearchSet.ValidCustom("https://search.example.com/?q=%s") && NtSearchSet.ValidCustom("http://intranet.example/find?w=%s"), "1.25 search: your own https (or http) address with %s");
            Ok(!NtSearchSet.ValidCustom("javascript:alert(1)//%s") && !NtSearchSet.ValidCustom("https://search.example.com/?q=") && !NtSearchSet.ValidCustom("https://a b.example/%s") && !NtSearchSet.ValidCustom("https://newtab.hallow/%s") && !NtSearchSet.ValidCustom("file:///c:/%s") && !NtSearchSet.ValidCustom("") && !NtSearchSet.ValidCustom(null), "1.25 search: javascript:, file:, no %s, spaces, the new tab page itself - refused");
            Eq(NtSearchSet.Name("custom", "https://www.search.example.com/?q=%s"), "search.example.com", "1.25 search: your own engine is named by its site");
            var s = Fresh(); s.Search = "bing";
            Eq(NtSearchSet.Effective(s), "bing", "1.25 search: like the address bar by default");
            s.NtSearch = "ecosia"; Eq(NtSearchSet.Effective(s), "ecosia", "1.25 search: its own engine when chosen");
            s.NtSearch = "custom"; s.NtSearchCustom = null; Eq(NtSearchSet.Effective(s), "bing", "1.25 search: 'your own' without an address = the address bar's");
            Ok(NtSearchSet.CanSuggest("google") && !NtSearchSet.CanSuggest("startpage") && !NtSearchSet.CanSuggest("custom"), "1.25 search: suggestions only where the browser has the engine's suggestion service");
            s.NtSearch = "startpage"; s.NtSuggest = true;
            Ok((bool)NtConfig.Page(s, false)["suggest"] == false, "1.25 search: suggestions on + Startpage = still nothing sent");
        }

        static void Shortcuts()
        {
            var s = Fresh();
            Eq(NtShortcuts.NormalizeUrl("team.example.com/raid"), "https://team.example.com/raid", "1.25 shortcuts: https added");
            Ok(NtShortcuts.NormalizeUrl("not a url") == null && NtShortcuts.NormalizeUrl("javascript:alert(1)") == null && NtShortcuts.NormalizeUrl("https://newtab.hallow/") == null && NtShortcuts.NormalizeUrl("word") == null, "1.25 shortcuts: spaces, javascript:, the new tab page and single words refused");
            Eq(NtShortcuts.NormalizeUrl("http://localhost:8080/x"), "http://localhost:8080/x", "1.25 shortcuts: localhost kept");
            Eq(NtShortcuts.CleanIcon("\ud83c\udfae"), "\ud83c\udfae", "1.25 shortcuts: an emoji icon");
            Eq(NtShortcuts.CleanIcon("ABC"), "AB", "1.25 shortcuts: icons are at most two characters");
            Ok(NtShortcuts.CleanIcon("  ") == null && NtShortcuts.CleanIcon(null) == null, "1.25 shortcuts: empty icon = the site's logo");
            Ok(NtShortcuts.Add(s, "raids.example.com", "Raids", "R") == null && s.NewTabPinned.Count == 1 && s.NewTabPinned[0].Url == "https://raids.example.com/" && s.NewTabPinned[0].Icon == "R", "1.25 shortcuts: add");
            Ok(NtShortcuts.Add(s, "https://raids.example.com/", "Raid night", null) == null && s.NewTabPinned.Count == 1 && s.NewTabPinned[0].Title == "Raid night" && s.NewTabPinned[0].Icon == null, "1.25 shortcuts: adding it again updates it (no duplicate)");
            Ok(NtShortcuts.Add(s, "bad url", "x", null) != null, "1.25 shortcuts: a bad address is refused with a message");
            for (int i = 0; i < 30; i++) NtShortcuts.Add(s, "https://s" + i + ".example.com/", "S" + i, null);
            Ok(s.NewTabPinned.Count == NtShortcuts.MaxPinned && NtShortcuts.Add(s, "https://more.example.com/", "More", null).Contains("24"), "1.25 shortcuts: at most 24 of your own");
            s.NewTabPinned.RemoveRange(3, s.NewTabPinned.Count - 3);
            Ok(NtShortcuts.Edit(s, "https://s0.example.com/", "maps.example.com", "Maps", "M") == null && s.NewTabPinned[1].Url == "https://maps.example.com/" && s.NewTabPinned[1].Title == "Maps", "1.25 shortcuts: edit in place (same position)");
            Ok(NtShortcuts.Edit(s, "https://maps.example.com/", "https://raids.example.com/", "x", null) != null, "1.25 shortcuts: editing into another shortcut's address is refused");
            Ok(NtShortcuts.Edit(s, "https://top.example.com/old", "https://top.example.com/new", "Top", null) == null && s.NewTabPinned.Last().Url == "https://top.example.com/new" && s.NewTabHidden.Contains("https://top.example.com/old"), "1.25 shortcuts: editing a most-visited tile pins the new one and keeps the old address away");
            // reorder: pinned A B; shown: A B c d e (c, d, e most visited). Drag e to the front: e A B pinned, c d not
            var pinned = new List<PinnedSite> { new PinnedSite { Url = "https://a.example/", Title = "A", Icon = "a" }, new PinnedSite { Url = "https://b.example/", Title = "B" } };
            Func<string, KeyValuePair<string, string>> kv = u => new KeyValuePair<string, string>("https://" + u + ".example/", u.ToUpperInvariant());
            var r1 = NtShortcuts.Reorder(pinned, new[] { kv("e"), kv("a"), kv("b"), kv("c"), kv("d") }, "https://e.example/");
            Eq(string.Join(",", r1.Select(p => p.Title)), "E,A,B", "1.25 shortcuts: dragged to the front - it's pinned there, the others keep their order");
            Ok(r1[1].Icon == "a", "1.25 shortcuts: a pinned tile keeps its icon when moved");
            var r2 = NtShortcuts.Reorder(pinned, new[] { kv("c"), kv("a"), kv("d"), kv("b"), kv("e") }, "https://b.example/");
            Eq(string.Join(",", r2.Select(p => p.Title)), "C,A,D,B", "1.25 shortcuts: most-visited tiles in front of a moved one are pinned too (the order holds)");
            var r3 = NtShortcuts.Reorder(pinned, new[] { kv("b"), kv("a") }, "https://b.example/");
            Eq(string.Join(",", r3.Select(p => p.Title)), "B,A", "1.25 shortcuts: swap two of yours");
            var r4 = NtShortcuts.Reorder(pinned, new[] { new KeyValuePair<string, string>("javascript:alert(1)", "x"), kv("a") }, "javascript:alert(1)");
            Ok(r4.All(p => Omni.IsWeb(p.Url)) && r4.Count == 2, "1.25 shortcuts: only web addresses can be pinned by a drag");
            var r5 = NtShortcuts.Reorder(pinned, new[] { kv("a") }, "https://a.example/");
            Ok(r5.Count == 2 && r5[1].Title == "B", "1.25 shortcuts: a pinned tile the page didn't show stays");
            // rows and only yours
            var d = Fresh(); d.NewTabFamily = false; d.GameCorner = false; d.DefaultHintDismissed = true;
            var hist = Enumerable.Range(0, 30).Select(i => new HistoryEntry { Url = "https://site" + i + ".example.com/", Title = "Site " + i, Visits = 50 - i, Last = DateTime.Now.ToString("s") }).ToList();
            Func<BrowserSettings, int> tiles = x => (js.DeserializeObject(NewTabData.Build(x, hist, null, DateTime.Now)) as Dictionary<string, object>)["tiles"] is object[] ? ((object[])(js.DeserializeObject(NewTabData.Build(x, hist, null, DateTime.Now)) as Dictionary<string, object>)["tiles"]).Length : -1;
            Eq(tiles(d), 8, "1.25 shortcuts: 1 row = 8 tiles");
            d.NtRows = 2; Eq(tiles(d), 16, "1.25 shortcuts: 2 rows = 16");
            d.NtRows = 3; Eq(tiles(d), 24, "1.25 shortcuts: 3 rows = 24");
            d.NewTabPinned = new List<PinnedSite> { new PinnedSite { Url = "https://mine.example.com/", Title = "Mine", Icon = "\u2605" } }; d.NtTopFill = false;
            var j = NewTabData.Build(d, hist, null, DateTime.Now);
            Eq(tiles(d), 1, "1.25 shortcuts: only yours (no most visited)");
            Ok(j.Contains("\"ic\":\"\u2605\"") || j.Contains("\"ic\":\"\\u2605\""), "1.25 shortcuts: your icon goes to the page");
        }

        static void Widgets()
        {
            Eq(string.Join(",", NtWidgetSet.Normalize(null, true)), "games,status,clips,-recent,-downloads,-reading,-bookmarks,-notes,-weather,news", "1.25 widgets: game news on when the game corner is on");
            Eq(string.Join(",", NtWidgetSet.Normalize(new List<string> { "-status", "weather", "news" }, false).Take(3)), "-status,weather,-news", "1.25 widgets: your order first; game news follows its Settings switch");
            var s = Fresh();
            bool rw;
            var d = js.DeserializeObject("{\"widgets\":[{\"id\":\"notes\",\"on\":true},{\"id\":\"news\",\"on\":true},{\"id\":\"games\",\"on\":false},{\"id\":\"evil\",\"on\":true}]}") as Dictionary<string, object>;
            Ok(NtConfig.Apply(s, d, out rw), "1.25 widgets: a change from the panel is taken");
            Ok(s.NtWidgets.Take(3).SequenceEqual(new[] { "notes", "news", "-games" }) && !s.NtWidgets.Any(x => x.Contains("evil")) && s.GameCorner, "1.25 widgets: order, on / off; turning game news on turns on the game corner; unknown ones dropped");
            Ok(NtWidgetSet.On(s, "notes") && !NtWidgetSet.On(s, "games") && NtWidgetSet.On(s, "news"), "1.25 widgets: On()");
            s.NewTabHallow = false; s.NewTabFamily = false;
            NtConfig.Apply(s, js.DeserializeObject("{\"widgets\":[{\"id\":\"status\",\"on\":true}]}") as Dictionary<string, object>, out rw);
            Ok(s.NewTabHallow && s.NewTabFamily, "1.25 widgets: Hallow status on turns the old switches it lives under back on");
            var p = NtConfig.Page(s, false);
            var ws = ((System.Collections.IEnumerable)p["widgets"]).Cast<Dictionary<string, object>>().ToList();
            Ok(ws.Count == NtWidgetSet.All.Length && (string)ws[0]["id"] == "status" && (bool)ws[0]["on"], "1.25 widgets: the page gets every widget in order with on / off");
            Ok(NtConfig.Todos("[{\"t\":\"Raid night\",\"d\":true},{\"t\":\"  \"},{\"x\":1},{\"t\":\"" + new string('a', 300) + "\"}]").Select(t => t.Text.Length + (t.Done ? "x" : "o")).SequenceEqual(new[] { "10x", "200o" }), "1.25 notes: from the page - empty ones dropped, at most 200 characters");
            Ok(NtConfig.Todos("not json") == null && NtConfig.Todos("[" + string.Join(",", Enumerable.Range(0, 50).Select(i => "{\"t\":\"n" + i + "\"}")) + "]").Count == 30, "1.25 notes: bad data ignored; at most 30");
        }

        static void Weather()
        {
            int calls = 0; var keep = NtWeather.Http;
            NtWeather.Http = u => { calls++; return u.Contains("/v1/search") ? "{\"results\":[{\"name\":\"Testville\",\"latitude\":52.1,\"longitude\":-4.25,\"country_code\":\"zz\"}]}" : "{\"current\":{\"temperature_2m\":-3.4,\"weather_code\":71,\"is_day\":0},\"daily\":{\"temperature_2m_max\":[1.2],\"temperature_2m_min\":[-6.6]}}"; };
            try
            {
                NtWeather.Forget(); var r0 = NtWeather.Requests;
                var s = Fresh();
                Ok(!NtWidgetSet.On(s, "weather") && NtWeather.Get(s, DateTime.Now, null) == null && calls == 0 && NtWeather.Requests == r0, "1.25 weather: OFF by default - nothing is asked");
                s.NtWidgets = NtWidgetSet.Normalize(new List<string> { "weather" }, false);
                Ok(NtWeather.Get(s, DateTime.Now, null) == null && calls == 0, "1.25 weather: on but no city - nothing is asked");
                s.NtWeatherCity = "Testville"; string found = null;
                var now = new DateTime(2026, 11, 29, 16, 0, 0);
                var w = NtWeather.Get(s, now, x => found = x);
                Ok(w != null && (int)w["t"] == -3 && (int)w["hi"] == 1 && (int)w["lo"] == -7 && (string)w["kind"] == "snow" && (string)w["text"] == "Snow" && (string)w["place"] == "Testville, ZZ" && calls == 2, "1.25 weather: the place, then the forecast (made-up answers): -3°, snow");
                Eq(found, "Testville, ZZ|52.1|-4.25|Testville", "1.25 weather: the place found is handed back to keep");
                s.NtWeatherPlace = found;
                NtWeather.Get(s, now.AddMinutes(10), null);
                Eq(calls, 2, "1.25 weather: asked at most every 30 minutes");
                NtWeather.Get(s, now.AddMinutes(31), null);
                Eq(calls, 3, "1.25 weather: after 30 minutes only the forecast (the place is known)");
                NtWeather.Http = u => { calls++; throw new System.Net.WebException("offline"); };
                s.NtWeatherUnits = "f"; var e = NtWeather.Get(s, now.AddMinutes(40), null);
                Ok(e != null && e.ContainsKey("error") && calls == 4, "1.25 weather: offline - a note, no crash");
                NtWeather.Get(s, now.AddMinutes(45), null);
                Eq(calls, 4, "1.25 weather: after a failure it waits 10 minutes");
                var u1 = NtWeather.ForecastUrl(52.1234567, -4.5, "f");
                var keepC = System.Threading.Thread.CurrentThread.CurrentCulture; System.Threading.Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
                var u2 = NtWeather.ForecastUrl(52.1234567, -4.5, "f"); System.Threading.Thread.CurrentThread.CurrentCulture = keepC;
                Ok(u1 == u2 && u1.Contains("latitude=52.1235&longitude=-4.5") && u1.Contains("temperature_unit=fahrenheit") && u1.StartsWith(NtWeather.TestBase ?? "https://api.open-meteo.com/v1/forecast"), "1.25 weather: the forecast address (dots in numbers on any PC, °F)");
                Ok(NtWeather.GeoUrl("S\u00e3o Paulo & co").Contains("name=S%C3%A3o%20Paulo%20%26%20co"), "1.25 weather: the city encoded");
                Ok(NtWeather.ParsePlace("{\"results\":[]}", "Nowhere") == null && NtWeather.ParsePlace("junk", "x") == null && NtWeather.ParseForecast("{}", "x", "c") == null, "1.25 weather: no place / broken answers -> nothing");
                Ok(NtWeather.PlaceFor("Testville, ZZ|52.1|-4.25|Testville", "testville") != null && NtWeather.PlaceFor("Testville, ZZ|52.1|-4.25|Testville", "Othertown") == null, "1.25 weather: a kept place is only used for its own city");
                Ok(NtWeather.Kind(0, true) == "sun" && NtWeather.Kind(0, false) == "moon" && NtWeather.Kind(63, true) == "rain" && NtWeather.Kind(95, true) == "storm" && NtWeather.Kind(45, true) == "fog" && NtWeather.Describe(2) == "Partly cloudy", "1.25 weather: WMO codes to words and pictures");
                var src = File.ReadAllText(Path.Combine(FindRepo(), "src", "NewTabPage125.cs"));
                Ok(!src.Contains("open-meteo.com/v1") && System.Text.RegularExpressions.Regex.Matches(src, @"fetch\(").Count == 2, "1.25 weather: the page itself never goes online (only its own data.json and family.json)");
            }
            finally { NtWeather.Http = keep; NtWeather.Forget(); }
        }
        static string FindRepo() { var d = AppDomain.CurrentDomain.BaseDirectory; for (int i = 0; i < 4 && d != null; i++) { if (Directory.Exists(Path.Combine(d, "src"))) return d; d = Path.GetDirectoryName(d.TrimEnd('\\')); } return "."; }

        static void Status()
        {
            var v = NewTabStatus.Vpn("{\"connected\":true,\"server\":\"nl812.vpn.example\",\"country\":\"Netherlands\"}");
            Ok((string)v["v"] == "Connected - Netherlands" && (string)v["tone"] == "ok", "1.25 status: VPN connected (country)");
            Ok((string)NewTabStatus.Vpn("{\"connected\":false,\"connecting\":true}")["v"] == "Connecting..." && (string)NewTabStatus.Vpn("{\"connected\":false}")["v"] == "Off" && NewTabStatus.Vpn("junk") == null, "1.25 status: VPN connecting / off / broken file");
            Ok((string)NewTabStatus.Torrents("{\"running\":true,\"active\":2,\"downKBps\":5320.5}")["v"] == "2 downloading - 5.2 MB/s" && (string)NewTabStatus.Torrents("{\"running\":true,\"active\":0,\"seeding\":3}")["v"] == "Seeding 3" && (string)NewTabStatus.Torrents("{\"running\":false}")["v"] == "Not running" && (string)NewTabStatus.Torrents("{\"active\":1,\"downKBps\":300}")["v"] == "1 downloading - 300 KB/s", "1.25 status: Torrents (counts and speed only)");
            var now = new DateTime(2026, 11, 29, 16, 0, 0);
            Ok((string)NewTabStatus.LastClip("{\"lastSave\":{\"time\":\"2026-11-29T15:48:00\",\"game\":\"Neon Drift Rally\"}}", now)["v"] == "Neon Drift Rally - 12 min ago" && NewTabStatus.LastClip("{}", now) == null, "1.25 status: the last clip");
        }

        static void Panel()
        {
            var s = Fresh(); bool rw;
            Ok(!NtConfig.Apply(s, js.DeserializeObject("{\"theme\":\"follow\"}") as Dictionary<string, object>, out rw), "1.25 panel: nothing new = nothing saved");
            NtConfig.Apply(s, js.DeserializeObject("{\"theme\":\"pink\",\"rows\":\"x\",\"dim\":500,\"fmt\":\"25\",\"eng\":\"yahoo\",\"bg\":\"image\",\"custom\":\"ftp://x/%s\",\"game\":\"../../x\",\"city\":\"\\u0000Test\\u0007ville\"}") as Dictionary<string, object>, out rw);
            Ok(s.NtTheme == "follow" && s.NtRows == 1 && s.NtBgDim == 80 && s.NtClockFormat == "windows" && s.NtSearch == "" && s.NtBg == "hallow" && s.NtSearchCustom == null && s.NtBgGame == null && s.NtWeatherCity == "Testville", "1.25 panel: bad values ignored (Picture needs a picture first); control characters dropped");
            NtConfig.Apply(s, js.DeserializeObject("{\"theme\":\"dark\",\"dens\":\"compact\",\"align\":\"left\",\"bg\":\"game\",\"grad\":\"aurora\",\"game\":\"9100001\",\"blur\":false,\"dim\":20,\"clock\":false,\"fmt\":\"24\",\"secs\":true,\"date\":false,\"greet\":false,\"eng\":\"brave\",\"suggest\":true,\"tiles\":false,\"fill\":false,\"rows\":2,\"units\":\"f\",\"brand\":false}") as Dictionary<string, object>, out rw);
            Ok(s.NtTheme == "dark" && s.NtDensity == "compact" && s.NtAlign == "left" && s.NtBg == "game" && s.NtGradient == "aurora" && s.NtBgGame == "9100001" && !s.NtBgBlur && s.NtBgDim == 20 && !s.NewTabClock && s.NtClockFormat == "24" && s.NtSeconds && !s.NtDate && !s.NtGreeting && s.NtSearch == "brave" && s.NtSuggest && !s.NewTabTopSites && !s.NtTopFill && s.NtRows == 2 && s.NtWeatherUnits == "f" && !s.NtBrand, "1.25 panel: every setting can be changed from the page");
            Ok(s.NewTabHallow, "1.25 panel: game art turns on the family read it comes with");
            NtConfig.Apply(s, js.DeserializeObject("{\"custom\":\"https://search.example.com/?q=%s\",\"eng\":\"custom\"}") as Dictionary<string, object>, out rw);
            Ok(s.NtSearch == "custom" && (string)NtConfig.Page(s, false)["su"] == "https://search.example.com/?q=%s", "1.25 panel: your own search address (saved, then chosen)");
            var p = NtConfig.Page(s, true);
            Ok((string)p["look"] == "dark" && (bool)p["bl"], "1.25 panel: dark chosen = dark even when the browser is light");
            s.NtTheme = "follow"; Ok((string)NtConfig.Page(s, true)["look"] == "light" && (string)NtConfig.Page(s, false)["look"] == "dark", "1.25 panel: follow = the browser's look");
        }

        static void Data()
        {
            var s = Fresh(); s.NewTabFamily = false; s.GameCorner = false; s.DefaultHintDismissed = true;
            var j = js.DeserializeObject(NewTabData.Build(s, new List<HistoryEntry>(), null, DateTime.Now)) as Dictionary<string, object>;
            Ok(j.ContainsKey("cfg") && j["todos"] == null && !j.ContainsKey("recent"), "1.25 data.json: the page's settings; no notes when that widget is off; no widget data without the window's");
            s.NtWidgets = NtWidgetSet.Normalize(new List<string> { "notes" }, false); s.NtTodos.Add(new NtTodo { Text = "Raid night" });
            var x = new NtExtras { Recent = new List<Dictionary<string, object>> { new Dictionary<string, object> { { "t", "Squad planner" }, { "u", "https://squad.example.net/" } } } };
            var j2 = NewTabData.Build(s, new List<HistoryEntry>(), null, DateTime.Now, false, x, false);
            Ok(j2.Contains("\"todos\":[{\"t\":\"Raid night\",\"d\":false}]") && j2.Contains("Squad planner"), "1.25 data.json: notes and the widgets' data");
        }

        static void Page()
        {
            foreach (var light in new[] { false, true })
            {
                var h = Engine.NewTabHtml("google", "#F07820", light);
                Ok(!System.Text.RegularExpressions.Regex.IsMatch(h, "src=|href=\"http|fetch\\('http|<link") && !h.Contains("http://"), "1.25 page (" + (light ? "light" : "dark") + "): nothing from the network");
                var script = h.Substring(h.IndexOf("<script>"));
                Ok(script.IndexOf('\n') < 0 && script.IndexOf('\r') < 0 && script.IndexOf('\t') < 0 && h.IndexOf('\n') < 0, "1.25 page: one line (no raw line breaks)");
                Ok(h.Contains("var C={") && h.Contains("\"fmt\":\"windows\"") && h.Contains("id=cz") && h.Contains("id=pn") && h.Contains("hallow:nt-cfg") && h.Contains("hallow:nt-reset"), "1.25 page: its settings inline (paints at once), the Customise button and panel");
                Ok(light ? h.Contains("<html lang=en class=light>") && h.Contains("content=light") : h.Contains("<html lang=en><head>") && h.Contains("content=dark"), "1.25 page: starts in the right look");
            }
            var s = Fresh(); s.NtTheme = "light";
            Ok(Engine.NewTabHtml(s, "#F07820", false).Contains("class=light"), "1.25 page: light chosen for the page in a dark browser");
            s.NtDensity = "compact"; s.NtAlign = "left";
            Ok(Engine.NewTabHtml(s, "#F07820", false).Contains("<body class=\"bg-hallow d-compact a-left\">"), "1.25 page: density and layout from the first paint");
            Ok(Engine.NewTabHtml("google", "#F07820").Contains("#F0782033"), "1.25 page: the Hallow accent on the focused search box");
        }
        static void Version() { Ok(new System.Version(Program.Version) >= new System.Version(1, 25), "1.25 version (or newer): " + Program.Version); }
    }
}
