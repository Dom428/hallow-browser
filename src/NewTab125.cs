// Hallow Browser 1.25 - the new tab page, redesigned and made yours. Real use: "this could look overall nicer, should be configurable
// as in changing from military time, add whatever to home screen". What Edge, Chrome, Opera GX, Vivaldi, Arc and Firefox offer on a new
// tab, the private way: no ads, no news feed, nothing that goes online unless you switch it on.
//  - Look: backgrounds (Hallow gradients, art of one of your games from this PC's Steam library cache or Hallow Hub, your own picture,
//    plain) with blur and dim, light / dark / follow the browser, comfortable / compact, centred / left.
//  - Clock: follow Windows (default) / 12-hour / 24-hour, seconds, the date, a greeting - or no clock.
//  - Search: the address bar's engine or another one (Google, Bing, DuckDuckGo, Brave Search, Startpage, Ecosia, your own address
//    with %s); suggestions OFF by default (off = nothing is sent while you type).
//  - Shortcuts: add, edit (name, address, an icon of your own), remove, drag to reorder; your most visited sites fill the rest
//    (or not); 1-3 rows.
//  - Widgets, each on / off and in your order: your games, Hallow status (Shield, Guard, VPN, Overlay, Torrents, the last clip, what's
//    playing), recent clips, recently closed tabs, downloads, reading list, bookmarks, notes / to-do, weather (OFF by default; the only
//    widget that goes online: Open-Meteo, asked by the browser - never the page - at most every 30 minutes while a new tab shows),
//    game news (the 1.4 game corner, which also goes online and is off by default).
//  - Customise: the gear on the page opens a side panel with all of it and "Reset to default" (shortcuts and notes stay).
// Settings are in settings.json as before; a 1.24 file loads with the defaults below.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.Serialization;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;

namespace HallowBrowser
{
    [DataContract] public class NtTodo { [DataMember] public string Text; [DataMember] public bool Done; }

    public partial class BrowserSettings
    {
        [DataMember] public string NtTheme = "follow";          // follow (the browser's look) | light | dark
        [DataMember] public string NtDensity = "comfortable";   // comfortable | compact
        [DataMember] public string NtAlign = "center";          // center | left
        [DataMember] public bool NtBrand = true;                // "Hallow Browser - Shield on" at the top
        [DataMember] public string NtBg = "hallow";             // hallow (a built-in gradient) | game | image | plain
        [DataMember] public string NtGradient = "ember";        // see NtLook.Gradients
        [DataMember] public string NtBgGame;                    // a Steam app id; empty = the game you played last
        [DataMember] public string NtBgImage;                   // your picture: its copy beside the page ("bg/user-<stamp>.jpg")
        [DataMember] public bool NtBgBlur = true;
        [DataMember] public int NtBgDim = 45;                   // 0-80 (%)
        [DataMember] public string NtClockFormat = "windows";   // windows | 12 | 24
        [DataMember] public bool NtSeconds;
        [DataMember] public bool NtDate = true;
        [DataMember] public bool NtGreeting = true;
        [DataMember] public string NtSearch = "";               // "" = the address bar's engine; else NtSearchSet.Engines
        [DataMember] public string NtSearchCustom;              // https://example.com/search?q=%s
        [DataMember] public bool NtSuggest;                     // OFF: nothing typed in the page's search box is sent anywhere
        [DataMember] public bool NtTopFill = true;              // fill the shortcuts with your most visited sites
        [DataMember] public int NtRows = 1;                     // 1-3 rows of 8
        [DataMember] public List<string> NtWidgets;             // the order; "-id" = hidden
        [DataMember] public List<NtTodo> NtTodos;               // the notes widget (this PC only)
        [DataMember] public string NtWeatherCity;
        [DataMember] public string NtWeatherUnits = "c";        // c | f
        [DataMember] public string NtWeatherPlace;              // "name|lat|lon|city" Open-Meteo found for the city (asked once)

        void Defaults125()
        {
            NtTheme = "follow"; NtDensity = "comfortable"; NtAlign = "center"; NtBrand = true; NtBg = "hallow"; NtGradient = "ember"; NtBgBlur = true; NtBgDim = 45;
            NtClockFormat = "windows"; NtDate = true; NtGreeting = true; NtSearch = ""; NtTopFill = true; NtRows = 1; NtWeatherUnits = "c";
        }
        public void Fix125()
        {
            if (NtTheme != "light" && NtTheme != "dark") NtTheme = "follow";
            if (NtDensity != "compact") NtDensity = "comfortable";
            if (NtAlign != "left") NtAlign = "center";
            if (Array.IndexOf(NtLook.Backgrounds, NtBg) < 0) NtBg = "hallow";
            if (!NtLook.Gradients.Any(g => g[0] == NtGradient)) NtGradient = "ember";
            if (NtBgGame != null && (NtBgGame.Length == 0 || NtBgGame.Length > 12 || !NtBgGame.All(char.IsDigit))) NtBgGame = null;
            if (NtBgImage != null && !NtLook.ValidUserPic(NtBgImage)) NtBgImage = null;
            if (NtBg == "image" && NtBgImage == null) NtBg = "hallow";
            NtBgDim = Math.Max(0, Math.Min(80, NtBgDim));
            if (NtClockFormat != "12" && NtClockFormat != "24") NtClockFormat = "windows";
            if (NtSearch == null || Array.IndexOf(NtSearchSet.Engines, NtSearch) < 0) NtSearch = "";
            if (NtSearchCustom != null && !NtSearchSet.ValidCustom(NtSearchCustom)) NtSearchCustom = null;
            if (NtSearch == "custom" && NtSearchCustom == null) NtSearch = "";
            NtRows = Math.Max(1, Math.Min(3, NtRows));
            NtWidgets = NtWidgetSet.Normalize(NtWidgets, GameCorner);
            if (NtTodos == null) NtTodos = new List<NtTodo>();
            NtTodos = NtTodos.Where(t => t != null && !string.IsNullOrWhiteSpace(t.Text)).Select(t => new NtTodo { Text = NtWidgetSet.CleanText(t.Text, NtWidgetSet.TodoLength), Done = t.Done }).Take(NtWidgetSet.MaxTodos).ToList();
            NtWeatherCity = string.IsNullOrWhiteSpace(NtWeatherCity) ? null : NtWidgetSet.CleanText(NtWeatherCity, 80);
            if (NtWeatherUnits != "f") NtWeatherUnits = "c";
            if (NtWeatherPlace != null && (NtWeatherCity == null || NtWeather.PlaceFor(NtWeatherPlace, NtWeatherCity) == null)) NtWeatherPlace = null;
            foreach (var p in NewTabPinned ?? new List<PinnedSite>()) if (p != null) p.Icon = NtShortcuts.CleanIcon(p.Icon);
        }
        // "Reset to default" on the page: the look, clock, search, shortcut and widget choices - never your shortcuts, notes or city
        public void ResetNewTab()
        {
            var keepGame = GameCorner;
            Defaults125(); NtBgGame = null; NtSeconds = false;   // your picture stays on file (Picture switches back to it)
            NtSuggest = false; NtWidgets = null;   // your own search address stays too (only the choice goes back)
            NewTabTopSites = true; NewTabClock = true; NewTabFamily = true; NewTabHallow = true; GameCorner = keepGame;
            Fix125();
        }
    }

    // ---- the look: backgrounds and gradients
    public static class NtLook
    {
        public static readonly string[] Backgrounds = { "hallow", "game", "image", "plain" };
        // id, name, two glow colours and the base (dark), the same for light
        public static readonly string[][] Gradients = {
            new[] { "ember", "Ember", "#F07820", "#7C3AED", "#120D18", "#FFE6D2", "#E9DDFB", "#F7F4FA" },
            new[] { "dusk", "Dusk", "#DB2777", "#4F46E5", "#110D1A", "#FBDCEB", "#DEDCFB", "#F7F4FA" },
            new[] { "aurora", "Aurora", "#10B981", "#6366F1", "#0B1216", "#D5F5E9", "#DFE0FC", "#F4F8F7" },
            new[] { "ocean", "Ocean", "#0EA5E9", "#1D4ED8", "#0B1019", "#D6EEFB", "#DAE3FB", "#F4F7FB" },
            new[] { "graphite", "Graphite", "#6B7280", "#9790A8", "#111014", "#E6E6EA", "#ECE9F2", "#F6F5F8" } };
        public static readonly string[] PicTypes = { ".jpg", ".jpeg", ".png", ".webp", ".gif", ".bmp" };
        public const long MaxPicBytes = 15 * 1024 * 1024;
        public static string BgDir { get { return Path.Combine(Engine.NewTabDir, "bg"); } }
        // only our own copies beside the page: "bg/user-<digits>.<picture type>"
        public static bool ValidUserPic(string rel)
        {
            if (string.IsNullOrEmpty(rel) || !rel.StartsWith("bg/user-") || rel.Length > 60) return false;
            var name = rel.Substring(3); var ext = Path.GetExtension(name).ToLowerInvariant();
            return Array.IndexOf(PicTypes, ext) >= 0 && name.Substring(5, name.Length - 5 - ext.Length).All(char.IsDigit);
        }
        // your picture: a copy beside the page (the page shows only its own folder); the previous copy goes
        public static string UsePicture(string file, DateTime now)
        {
            var fi = new FileInfo(file); var ext = fi.Extension.ToLowerInvariant();
            if (!fi.Exists || Array.IndexOf(PicTypes, ext) < 0 || fi.Length == 0 || fi.Length > MaxPicBytes) return null;
            Directory.CreateDirectory(BgDir);
            var rel = "bg/user-" + now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) + (ext == ".jpeg" ? ".jpg" : ext);
            File.Copy(file, Path.Combine(Engine.NewTabDir, rel.Replace('/', '\\')), true);
            foreach (var old in Directory.GetFiles(BgDir, "user-*")) { var r = "bg/" + Path.GetFileName(old); if (r != rel && ValidUserPic(r)) try { File.Delete(old); } catch { } }
            return rel;
        }
        // a game's art: Steam's own library cache on this PC (the wide hero picture), else Hallow Hub's screenshot - copied beside the page
        public static string GamePicSource(string appId, string hubDir)
        {
            if (string.IsNullOrEmpty(appId) || !appId.All(char.IsDigit)) return null;
            var root = SteamNames.Root;
            if (root != null)
                foreach (var f in new[] { Path.Combine(root, "appcache", "librarycache", appId + "_library_hero.jpg"), Path.Combine(root, "appcache", "librarycache", appId, "library_hero.jpg"),
                    Path.Combine(root, "appcache", "librarycache", appId + "_header.jpg"), Path.Combine(root, "appcache", "librarycache", appId, "header.jpg") })
                    try { if (File.Exists(f)) return f; } catch { }
            if (hubDir != null) { var s = Path.Combine(hubDir, "meta", appId, "shot0.jpg"); try { if (File.Exists(s)) return s; } catch { } }
            return null;
        }
        public static string CopyGamePic(string src, string appId)
        {
            if (src == null) return null;
            try
            {
                var fi = new FileInfo(src); if (!fi.Exists || fi.Length > MaxPicBytes) return null;
                Directory.CreateDirectory(BgDir);
                var to = Path.Combine(BgDir, "game-" + appId + ".jpg"); var ti = new FileInfo(to);
                if (!ti.Exists || ti.Length != fi.Length || ti.LastWriteTimeUtc < fi.LastWriteTimeUtc) File.Copy(src, to, true);
                return "bg/game-" + appId + ".jpg?v=" + fi.Length;
            }
            catch { return null; }
        }
        public static volatile string LastGamePic, LastGameId;   // what the last family read found (the page's next copy starts with it)
    }

    // ---- the clock
    public static class NtClock
    {
        public static bool Use24(string format, CultureInfo c) { return format == "24" || format != "12" && (c.DateTimeFormat.ShortTimePattern ?? "").Contains("H"); }
        public static bool Pad(string format, CultureInfo c)
        {
            if (format == "24") return true; if (format == "12") return false;
            var p = c.DateTimeFormat.ShortTimePattern ?? ""; return p.Contains("HH") || p.Contains("hh");
        }
        public static string Format(DateTime t, bool h24, bool pad, bool secs)
        {
            int h = t.Hour; if (!h24) { h = h % 12; if (h == 0) h = 12; }
            return (pad ? h.ToString("00", CultureInfo.InvariantCulture) : h.ToString(CultureInfo.InvariantCulture)) + ":" + t.Minute.ToString("00", CultureInfo.InvariantCulture) + (secs ? ":" + t.Second.ToString("00", CultureInfo.InvariantCulture) : "");
        }
        public static string Am(CultureInfo c) { var a = c.DateTimeFormat.AMDesignator; return string.IsNullOrWhiteSpace(a) ? "AM" : a; }
        public static string Pm(CultureInfo c) { var a = c.DateTimeFormat.PMDesignator; return string.IsNullOrWhiteSpace(a) ? "PM" : a; }
        public static string Suffix(DateTime t, bool h24, CultureInfo c) { return h24 ? "" : t.Hour < 12 ? Am(c) : Pm(c); }
        public static string Greeting(int hour) { return hour >= 5 && hour < 12 ? "Good morning" : hour >= 12 && hour < 18 ? "Good afternoon" : "Good evening"; }
        public static string Label(string format, CultureInfo c) { return format == "12" ? "12-hour" : format == "24" ? "24-hour" : "Like Windows (" + (Use24("windows", c) ? "24-hour" : "12-hour") + ")"; }
    }

    // ---- the page's search box
    public static class NtSearchSet
    {
        public static readonly string[] Engines = { "", "google", "bing", "duckduckgo", "brave", "startpage", "ecosia", "custom" };
        public static string Effective(BrowserSettings s) { return string.IsNullOrEmpty(s.NtSearch) ? s.Search : s.NtSearch == "custom" && s.NtSearchCustom == null ? s.Search : s.NtSearch; }
        public static string Template(string engine, string custom)
        {
            switch (engine)
            {
                case "google": return "https://www.google.com/search?q=%s";
                case "bing": return "https://www.bing.com/search?q=%s";
                case "brave": return "https://search.brave.com/search?q=%s";
                case "startpage": return "https://www.startpage.com/do/search?q=%s";
                case "ecosia": return "https://www.ecosia.org/search?q=%s";
                case "custom": return ValidCustom(custom) ? custom.Trim() : "https://duckduckgo.com/?q=%s";
                default: return "https://duckduckgo.com/?q=%s";
            }
        }
        public static string Name(string engine, string custom)
        {
            switch (engine)
            {
                case "startpage": return "Startpage";
                case "ecosia": return "Ecosia";
                case "custom": { var h = ValidCustom(custom) ? Omni.HostOf(custom.Trim().Replace("%s", "x")) : null; if (h != null && h.StartsWith("www.")) h = h.Substring(4); return h ?? "your search"; }
                default: return Omni.EngineName(engine);
            }
        }
        // the words in the address: every %s, the words encoded (spaces, &, #, + and the rest never break the address)
        public static string Url(string template, string q) { return template.Replace("%s", Uri.EscapeDataString(q ?? "")); }
        public static bool ValidCustom(string t)
        {
            if (string.IsNullOrWhiteSpace(t)) return false; t = t.Trim();
            if (t.Length > 500 || !t.Contains("%s") || t.Any(char.IsWhiteSpace)) return false;
            Uri u; return Uri.TryCreate(t.Replace("%s", "x"), UriKind.Absolute, out u) && (u.Scheme == "https" || u.Scheme == "http") && u.Host.Length > 0 && u.Host != Omni.NewTabHost;
        }
        public static bool CanSuggest(string engine) { return engine == "google" || engine == "bing" || engine == "duckduckgo" || engine == "brave"; }
    }

    // ---- shortcuts (pinned tiles; the most visited fill the rest)
    public static class NtShortcuts
    {
        public static int Max(BrowserSettings s) { return NewTabData.MaxTiles * Math.Max(1, Math.Min(3, s.NtRows)); }
        public const int MaxPinned = 24;
        public static string NormalizeUrl(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null; s = s.Trim();
            if (s.Any(char.IsWhiteSpace) || s.Length > 2000) return null;
            if (s.IndexOf("://", StringComparison.Ordinal) < 0) s = "https://" + s;
            Uri u; if (!Uri.TryCreate(s, UriKind.Absolute, out u) || !Omni.IsWeb(u.AbsoluteUri) || u.Host.Length == 0) return null;
            if (u.Host.IndexOf('.') < 0 && u.Host != "localhost" && !u.IsLoopback) return null;
            return u.AbsoluteUri;
        }
        // an icon of your own: one or two characters (a letter, an emoji); empty = the site's logo
        public static string CleanIcon(string icon)
        {
            if (string.IsNullOrWhiteSpace(icon)) return null;
            var t = new string(icon.Trim().Where(ch => !char.IsControl(ch) && ch != '<' && ch != '>').ToArray()); if (t.Length == 0) return null;
            var e = StringInfo.GetTextElementEnumerator(t); var sb = new StringBuilder(); int n = 0;
            while (e.MoveNext() && n < 2) { sb.Append(e.GetTextElement()); n++; }
            return sb.ToString();
        }
        static string CleanTitle(string title, string url) { var t = NtWidgetSet.CleanText(title, 60); return string.IsNullOrEmpty(t) ? (Omni.HostOf(url) ?? url) : t; }
        // add one (or update it, when it's pinned already)
        public static string Add(BrowserSettings s, string url, string title, string icon)
        {
            var u = NormalizeUrl(url); if (u == null) return "That isn't a web address.";
            var have = s.NewTabPinned.FirstOrDefault(x => x.Url == u || TileKeys.Key(x.Url) == TileKeys.Key(u));
            if (have != null) { have.Title = CleanTitle(title, u); have.Icon = CleanIcon(icon); }
            else { if (s.NewTabPinned.Count >= MaxPinned) return "You have " + MaxPinned + " shortcuts - remove one first."; s.NewTabPinned.Add(new PinnedSite { Url = u, Title = CleanTitle(title, u), Icon = CleanIcon(icon) }); }
            s.NewTabHidden.Remove(u);
            return null;
        }
        // edit a tile: a pinned one in place; a most-visited one becomes yours (pinned), and its old address stays away when it changed
        public static string Edit(BrowserSettings s, string oldUrl, string url, string title, string icon)
        {
            var u = NormalizeUrl(url); if (u == null) return "That isn't a web address.";
            var i = s.NewTabPinned.FindIndex(x => x.Url == oldUrl);
            if (i >= 0)
            {
                if (s.NewTabPinned.Where((x, k) => k != i).Any(x => x.Url == u || TileKeys.Key(x.Url) == TileKeys.Key(u))) return "That site is a shortcut already.";
                s.NewTabPinned[i] = new PinnedSite { Url = u, Title = CleanTitle(title, u), Icon = CleanIcon(icon) };
            }
            else
            {
                var r = Add(s, u, title, icon); if (r != null) return r;
                if (Omni.IsWeb(oldUrl) && TileKeys.Key(oldUrl) != TileKeys.Key(u) && !s.NewTabHidden.Contains(oldUrl)) s.NewTabHidden.Add(oldUrl);
            }
            s.NewTabHidden.Remove(u);
            return null;
        }
        // a tile dragged to a new place. order = the tiles as the page shows them now (url, title); moved = the one dragged. Your pinned
        // tiles and the dragged one keep this order; most-visited tiles in front of the last of them are pinned too (so the order holds)
        public static List<PinnedSite> Reorder(List<PinnedSite> pinned, IList<KeyValuePair<string, string>> order, string moved)
        {
            pinned = pinned ?? new List<PinnedSite>();
            var byUrl = new Dictionary<string, PinnedSite>(StringComparer.Ordinal); foreach (var p in pinned) if (p != null && !byUrl.ContainsKey(p.Url)) byUrl[p.Url] = p;
            var clean = new List<KeyValuePair<string, string>>(); var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var o in order ?? new List<KeyValuePair<string, string>>()) if (o.Key != null && Omni.IsWeb(o.Key) && seen.Add(o.Key)) clean.Add(o);
            int last = -1;
            for (int i = 0; i < clean.Count; i++) if (byUrl.ContainsKey(clean[i].Key) || clean[i].Key == moved) last = i;
            var res = new List<PinnedSite>();
            for (int i = 0; i <= last; i++) { PinnedSite p; res.Add(byUrl.TryGetValue(clean[i].Key, out p) ? p : new PinnedSite { Url = clean[i].Key, Title = CleanTitle(clean[i].Value, clean[i].Key) }); }
            foreach (var p in pinned) if (p != null && !res.Contains(p) && !seen.Contains(p.Url)) res.Add(p);   // pinned ones the page didn't show stay, after
            return res.Take(MaxPinned).ToList();
        }
    }

    // ---- widgets
    public static class NtWidgetSet
    {
        // id, name, what it shows; on by default?
        public static readonly string[][] All = {
            new[] { "games", "Your games", "Continue playing - from Hallow Hub's library on this PC", "1" },
            new[] { "status", "Hallow status", "Shield, Guard, VPN, Overlay, Torrents and your last clip - read from the apps on this PC", "1" },
            new[] { "clips", "Recent clips", "Your newest Hallow Clips", "1" },
            new[] { "recent", "Recently closed", "Tabs you closed in this window", "0" },
            new[] { "downloads", "Downloads", "Your last few downloads", "0" },
            new[] { "reading", "Reading list", "Pages you saved for later", "0" },
            new[] { "bookmarks", "Bookmarks", "Your bookmarks bar", "0" },
            new[] { "notes", "Notes", "A quick to-do list, kept on this PC", "0" },
            new[] { "weather", "Weather", "Goes online: asks Open-Meteo for your city's weather", "0" },
            new[] { "news", "Game news", "Goes online: Steam news for your games, Epic's free games", "0" } };
        public const int MaxTodos = 30, TodoLength = 200;
        public static bool Known(string id) { return All.Any(w => w[0] == id); }
        public static List<string> Defaults(bool gameCorner) { return All.Select(w => (w[0] == "news" ? gameCorner : w[3] == "1") ? w[0] : "-" + w[0]).ToList(); }
        public static List<string> Normalize(List<string> list, bool gameCorner)
        {
            var res = new List<string>(); var seen = new HashSet<string>();
            foreach (var x in list ?? new List<string>())
            {
                if (string.IsNullOrEmpty(x)) continue; var id = x.TrimStart('-'); if (!Known(id) || !seen.Add(id)) continue;
                res.Add(x.StartsWith("-") ? "-" + id : id);
            }
            foreach (var d in Defaults(gameCorner)) if (!seen.Contains(d.TrimStart('-'))) res.Add(d);
            // game news is the 1.4 game corner: its switch in Settings is the same one
            for (int i = 0; i < res.Count; i++) if (res[i].TrimStart('-') == "news") res[i] = gameCorner ? "news" : "-news";
            return res;
        }
        public static bool On(BrowserSettings s, string id) { return id == "news" ? s.GameCorner : s.NtWidgets != null && s.NtWidgets.Contains(id); }
        public static string CleanText(string t, int max)
        {
            if (t == null) return null;
            var s = new string(t.Where(ch => !char.IsControl(ch)).ToArray()).Trim();
            return s.Length > max ? s.Substring(0, max) : s;
        }
    }

    // ---- weather: OFF by default. When on (and a city is typed), the browser asks Open-Meteo (free, no key, no account) - the city's
    // place once, then the forecast at most every 30 minutes, and only while a new tab page is showing. Tests: a local stand-in only.
    public static class NtWeather
    {
        public static readonly string TestBase = BrowserSettings.TestDir != null ? Environment.GetEnvironmentVariable("HALLOW_BROWSER_WEATHER_URL") : null;
        public static int Requests;   // tests: every request made
        public static Func<string, string> Http = Get;
        static readonly object gate = new object();
        static string cacheKey; static DateTime cacheAt; static Dictionary<string, object> cache; static DateTime failedAt;
        public static readonly TimeSpan Every = TimeSpan.FromMinutes(30), RetryAfter = TimeSpan.FromMinutes(10);

        public static string GeoUrl(string city) { return (TestBase ?? "https://geocoding-api.open-meteo.com") + "/v1/search?name=" + Uri.EscapeDataString(city ?? "") + "&count=1&language=en&format=json"; }
        public static string ForecastUrl(double lat, double lon, string units)
        {
            return (TestBase ?? "https://api.open-meteo.com") + "/v1/forecast?latitude=" + lat.ToString("0.####", CultureInfo.InvariantCulture) + "&longitude=" + lon.ToString("0.####", CultureInfo.InvariantCulture) +
                "&current=temperature_2m,weather_code,is_day&daily=temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=1" + (units == "f" ? "&temperature_unit=fahrenheit" : "");
        }
        static string Get(string url)
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Timeout = 6000; req.ReadWriteTimeout = 6000; req.UserAgent = "HallowBrowser"; req.Accept = "application/json"; req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            using (var r = (HttpWebResponse)req.GetResponse()) using (var st = new StreamReader(r.GetResponseStream(), Encoding.UTF8)) { var buf = new char[262144]; int n = st.ReadBlock(buf, 0, buf.Length); return new string(buf, 0, n); }
        }
        // "name|lat|lon|city" from the geocoding answer (the first match)
        public static string ParsePlace(string json, string city)
        {
            try
            {
                var d = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>; object r;
                if (d == null || !d.TryGetValue("results", out r) || !(r is object[]) || ((object[])r).Length == 0) return null;
                var p = ((object[])r)[0] as Dictionary<string, object>; if (p == null) return null;
                object n, la, lo, cc; p.TryGetValue("name", out n); p.TryGetValue("latitude", out la); p.TryGetValue("longitude", out lo); p.TryGetValue("country_code", out cc);
                if (la == null || lo == null) return null;
                var name = NtWidgetSet.CleanText((n as string ?? city).Replace("|", " "), 60) + (cc is string && ((string)cc).Length == 2 ? ", " + ((string)cc).ToUpperInvariant() : "");
                return name + "|" + Convert.ToDouble(la, CultureInfo.InvariantCulture).ToString("0.####", CultureInfo.InvariantCulture) + "|" + Convert.ToDouble(lo, CultureInfo.InvariantCulture).ToString("0.####", CultureInfo.InvariantCulture) + "|" + city.Replace("|", " ");
            }
            catch { return null; }
        }
        // the place we found for this city (null when it was for another city)
        public static string[] PlaceFor(string place, string city)
        {
            var p = (place ?? "").Split('|'); double a;
            if (p.Length != 4 || !string.Equals(p[3], (city ?? "").Replace("|", " "), StringComparison.OrdinalIgnoreCase) || !double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out a) || !double.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out a)) return null;
            return p;
        }
        public static Dictionary<string, object> ParseForecast(string json, string placeName, string units)
        {
            try
            {
                var d = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>; if (d == null) return null;
                var cur = d.ContainsKey("current") ? d["current"] as Dictionary<string, object> : null; if (cur == null || !cur.ContainsKey("temperature_2m")) return null;
                var daily = d.ContainsKey("daily") ? d["daily"] as Dictionary<string, object> : null;
                Func<string, double?> first = k => { object v; if (daily == null || !daily.TryGetValue(k, out v) || !(v is object[]) || ((object[])v).Length == 0 || ((object[])v)[0] == null) return null; return Convert.ToDouble(((object[])v)[0], CultureInfo.InvariantCulture); };
                int code = cur.ContainsKey("weather_code") && cur["weather_code"] != null ? Convert.ToInt32(cur["weather_code"], CultureInfo.InvariantCulture) : -1;
                bool day = !cur.ContainsKey("is_day") || cur["is_day"] == null || Convert.ToInt32(cur["is_day"], CultureInfo.InvariantCulture) == 1;
                var hi = first("temperature_2m_max"); var lo = first("temperature_2m_min");
                return new Dictionary<string, object> {
                    { "t", (int)Math.Round(Convert.ToDouble(cur["temperature_2m"], CultureInfo.InvariantCulture)) }, { "hi", hi == null ? null : (object)(int)Math.Round(hi.Value) }, { "lo", lo == null ? null : (object)(int)Math.Round(lo.Value) },
                    { "kind", Kind(code, day) }, { "text", Describe(code) }, { "place", placeName }, { "u", units == "f" ? "F" : "C" } };
            }
            catch { return null; }
        }
        // WMO weather codes (what Open-Meteo answers)
        public static string Describe(int c)
        {
            if (c == 0) return "Clear"; if (c == 1) return "Mostly clear"; if (c == 2) return "Partly cloudy"; if (c == 3) return "Cloudy";
            if (c == 45 || c == 48) return "Fog"; if (c >= 51 && c <= 57) return "Drizzle"; if (c >= 61 && c <= 67) return "Rain"; if (c >= 71 && c <= 77) return "Snow";
            if (c >= 80 && c <= 82) return "Showers"; if (c == 85 || c == 86) return "Snow showers"; if (c >= 95) return "Thunderstorm";
            return "Weather";
        }
        public static string Kind(int c, bool day)
        {
            if (c == 0 || c == 1) return day ? "sun" : "moon"; if (c == 2) return day ? "partly" : "cloud"; if (c == 3) return "cloud"; if (c == 45 || c == 48) return "fog";
            if (c >= 71 && c <= 77 || c == 85 || c == 86) return "snow"; if (c >= 95) return "storm"; if (c >= 51 && c <= 82) return "rain"; return "cloud";
        }
        public static bool Wanted(BrowserSettings s) { return s != null && NtWidgetSet.On(s, "weather") && !string.IsNullOrWhiteSpace(s.NtWeatherCity); }
        // the weather for the page, or null. Asks only when switched on with a city, and at most every 30 minutes (10 after a failure).
        // Runs on a background thread; place = the settings' found place, given back when a new one was found.
        public static Dictionary<string, object> Get(BrowserSettings s, DateTime now, Action<string> foundPlace)
        {
            if (!Wanted(s)) return null;
            var city = s.NtWeatherCity; var units = s.NtWeatherUnits == "f" ? "f" : "c"; var key = city.ToLowerInvariant() + "|" + units;
            lock (gate)
            {
                if (cacheKey == key && cache != null && now - cacheAt < Every) return cache;
                if (cacheKey == key && now - failedAt < RetryAfter) return cache;
                try
                {
                    var p = PlaceFor(s.NtWeatherPlace, city);
                    if (p == null)
                    {
                        Requests++; var place = ParsePlace(Http(GeoUrl(city)), city);
                        if (place == null) { cacheKey = key; failedAt = now; cache = new Dictionary<string, object> { { "error", "Couldn't find \"" + city + "\". Check the spelling in Customise." } }; return cache; }
                        if (foundPlace != null) foundPlace(place); p = place.Split('|');
                    }
                    Requests++;
                    var f = ParseForecast(Http(ForecastUrl(double.Parse(p[1], CultureInfo.InvariantCulture), double.Parse(p[2], CultureInfo.InvariantCulture), units)), p[0], units);
                    if (f == null) { cacheKey = key; failedAt = now; return cache; }
                    cacheKey = key; cacheAt = now; cache = f; return f;
                }
                catch { var had = cacheKey == key && cache != null && !cache.ContainsKey("error"); cacheKey = key; failedAt = now; if (!had) cache = new Dictionary<string, object> { { "error", "No weather right now (offline?)." } }; return cache; }   // the last forecast for this city stays; another city / units = a note
            }
        }
        public static void Forget() { lock (gate) { cacheKey = null; cache = null; failedAt = DateTime.MinValue; } }
    }

    // ---- what the page is told (inline in index.html and again in data.json) and what it may change
    public static class NtConfig
    {
        static readonly JavaScriptSerializer js = new JavaScriptSerializer();
        public static Dictionary<string, object> Page(BrowserSettings s, bool lightLook, CultureInfo c = null)
        {
            c = c ?? CultureInfo.CurrentCulture;
            var eng = NtSearchSet.Effective(s);
            var gamePic = s.NtBg == "game" ? NtLook.LastGamePic : null;
            return new Dictionary<string, object> {
                { "theme", s.NtTheme }, { "look", s.NtTheme == "follow" ? (lightLook ? "light" : "dark") : s.NtTheme }, { "dens", s.NtDensity }, { "align", s.NtAlign }, { "brand", s.NtBrand },
                { "bg", s.NtBg }, { "grad", s.NtGradient }, { "game", s.NtBgGame ?? "" }, { "pic", s.NtBg == "image" ? s.NtBgImage : gamePic }, { "blur", s.NtBgBlur }, { "dim", s.NtBgDim },
                { "clock", s.NewTabClock }, { "fmt", s.NtClockFormat }, { "fmtLabel", NtClock.Label("windows", c) }, { "h24", NtClock.Use24(s.NtClockFormat, c) }, { "pad", NtClock.Pad(s.NtClockFormat, c) },
                { "am", NtClock.Am(c) }, { "pm", NtClock.Pm(c) }, { "secs", s.NtSeconds }, { "date", s.NtDate }, { "greet", s.NtGreeting }, { "loc", string.IsNullOrEmpty(c.Name) ? "en-US" : c.Name },
                { "eng", s.NtSearch ?? "" }, { "engName", NtSearchSet.Name(eng, s.NtSearchCustom) }, { "su", NtSearchSet.Template(eng, s.NtSearchCustom) },
                { "custom", s.NtSearchCustom ?? "" }, { "suggest", s.NtSuggest && NtSearchSet.CanSuggest(eng) }, { "suggestOn", s.NtSuggest }, { "canSuggest", NtSearchSet.CanSuggest(eng) },
                { "wh24", NtClock.Use24("windows", c) }, { "wpad", NtClock.Pad("windows", c) }, { "bl", lightLook }, { "bar", s.Search }, { "barName", Omni.EngineName(s.Search) }, { "hasPic", s.NtBgImage != null },
                { "engs", NtSearchSet.Engines.Where(e => e.Length > 0 && e != "custom").Select(e => new object[] { e, NtSearchSet.Name(e, null), NtSearchSet.Template(e, null), NtSearchSet.CanSuggest(e) }).ToList() },
                { "tiles", s.NewTabTopSites }, { "fill", s.NtTopFill }, { "rows", s.NtRows },
                { "widgets", NtWidgetSet.Normalize(s.NtWidgets, s.GameCorner).Select(w => new Dictionary<string, object> { { "id", w.TrimStart('-') }, { "on", !w.StartsWith("-") } }).ToList() },
                { "city", s.NtWeatherCity ?? "" }, { "units", s.NtWeatherUnits } };
        }
        public static string PageJson(BrowserSettings s, bool lightLook) { return js.Serialize(Page(s, lightLook)); }

        // a change from the customise panel: only known keys with valid values; true when anything changed. Engine and weather changes
        // say so (the page is rewritten / the weather asked again).
        public static bool Apply(BrowserSettings s, Dictionary<string, object> d, out bool rewrite)
        {
            rewrite = false; if (d == null) return false;
            var before = js.Serialize(Page(s, Look.IsLight, CultureInfo.InvariantCulture)) + s.NtWeatherCity + s.NtWeatherUnits;
            Func<string, string> str = k => { object v; return d.TryGetValue(k, out v) && v is string ? (string)v : null; };
            Func<string, bool?> bl = k => { object v; return d.TryGetValue(k, out v) && v is bool ? (bool?)(bool)v : null; };
            Func<string, int?> num = k => { object v; if (!d.TryGetValue(k, out v) || v == null) return null; try { return Convert.ToInt32(v, CultureInfo.InvariantCulture); } catch { return null; } };
            string x; bool? b; int? n;
            if ((x = str("theme")) != null && (x == "follow" || x == "light" || x == "dark")) s.NtTheme = x;
            if ((x = str("dens")) != null && (x == "comfortable" || x == "compact")) s.NtDensity = x;
            if ((x = str("align")) != null && (x == "center" || x == "left")) s.NtAlign = x;
            if ((b = bl("brand")) != null) s.NtBrand = b.Value;
            if ((x = str("bg")) != null && Array.IndexOf(NtLook.Backgrounds, x) >= 0 && (x != "image" || s.NtBgImage != null)) s.NtBg = x;
            if ((x = str("grad")) != null && NtLook.Gradients.Any(g => g[0] == x)) s.NtGradient = x;
            if ((x = str("game")) != null) s.NtBgGame = x.Length > 0 && x.Length <= 12 && x.All(char.IsDigit) ? x : null;
            if ((b = bl("blur")) != null) s.NtBgBlur = b.Value;
            if ((n = num("dim")) != null) s.NtBgDim = Math.Max(0, Math.Min(80, n.Value));
            if ((b = bl("clock")) != null) s.NewTabClock = b.Value;
            if ((x = str("fmt")) != null && (x == "windows" || x == "12" || x == "24")) s.NtClockFormat = x;
            if ((b = bl("secs")) != null) s.NtSeconds = b.Value;
            if ((b = bl("date")) != null) s.NtDate = b.Value;
            if ((b = bl("greet")) != null) s.NtGreeting = b.Value;
            if ((x = str("custom")) != null) { if (x.Trim().Length == 0) s.NtSearchCustom = null; else if (NtSearchSet.ValidCustom(x)) s.NtSearchCustom = x.Trim(); }
            if ((x = str("eng")) != null && Array.IndexOf(NtSearchSet.Engines, x) >= 0 && (x != "custom" || s.NtSearchCustom != null)) s.NtSearch = x;
            if ((b = bl("suggest")) != null) s.NtSuggest = b.Value;
            if ((b = bl("tiles")) != null) s.NewTabTopSites = b.Value;
            if ((b = bl("fill")) != null) s.NtTopFill = b.Value;
            if ((n = num("rows")) != null) s.NtRows = Math.Max(1, Math.Min(3, n.Value));
            object wl;
            if (d.TryGetValue("widgets", out wl) && wl is object[])
            {
                var list = new List<string>();
                foreach (var o in (object[])wl) { var w = o as Dictionary<string, object>; object id, on; if (w != null && w.TryGetValue("id", out id) && id is string && NtWidgetSet.Known((string)id)) list.Add((w.TryGetValue("on", out on) && on is bool && (bool)on ? "" : "-") + id); }
                var news = list.FirstOrDefault(w => w.TrimStart('-') == "news"); if (news != null) s.GameCorner = !news.StartsWith("-");
                s.NtWidgets = NtWidgetSet.Normalize(list, s.GameCorner);
                // the old switches these widgets live under (Settings > Bookmarks and new tab): on when one of them is shown
                if (new[] { "games", "clips", "status" }.Any(w => NtWidgetSet.On(s, w))) s.NewTabHallow = true;
                if (NtWidgetSet.On(s, "status")) s.NewTabFamily = true;
            }
            if ((x = str("city")) != null) { var c = NtWidgetSet.CleanText(x, 80); s.NtWeatherCity = string.IsNullOrEmpty(c) ? null : c; }
            if ((x = str("units")) != null && (x == "c" || x == "f")) s.NtWeatherUnits = x;
            s.Fix125();
            if (s.NtBg == "game") s.NewTabHallow = true;   // the game art comes with the family read
            var after = js.Serialize(Page(s, Look.IsLight, CultureInfo.InvariantCulture)) + s.NtWeatherCity + s.NtWeatherUnits;
            rewrite = true;
            return before != after;
        }
        public static List<NtTodo> Todos(string json)
        {
            var res = new List<NtTodo>();
            try
            {
                var arr = js.DeserializeObject(json) as object[]; if (arr == null) return null;
                foreach (var o in arr) { var d = o as Dictionary<string, object>; object t, done; if (d == null || !d.TryGetValue("t", out t) || !(t is string)) continue; var tx = NtWidgetSet.CleanText((string)t, NtWidgetSet.TodoLength); if (string.IsNullOrEmpty(tx)) continue; res.Add(new NtTodo { Text = tx, Done = d.TryGetValue("d", out done) && done is bool && (bool)done }); if (res.Count >= NtWidgetSet.MaxTodos) break; }
            }
            catch { return null; }
            return res;
        }
    }

    // ---- the widgets' local data for data.json (gathered on the window's thread, only for widgets that are on)
    public class NtExtras { public List<Dictionary<string, object>> Recent, Downloads, Reading, Bookmarks; }

    public partial class BrowserWindow
    {
        public static int NtPicks, NtWeatherSends, NtSuggestSends;   // tests
        DateTime ntShownAt;
        public static Func<string> PickPictureOverride;            // tests: the "chosen" file (never a real dialog)
        static string Size(long b) { return b <= 0 ? "" : b < 1024 * 1024 ? Math.Max(1, b / 1024) + " KB" : (b / 1048576.0).ToString(b < 100 * 1048576L ? "0.0" : "0", CultureInfo.InvariantCulture) + " MB"; }
        public NtExtras NewTabExtras()
        {
            var s = S; var x = new NtExtras();
            if (Private) return x;
            if (NtWidgetSet.On(s, "recent"))
                x.Recent = closed.AsEnumerable().Reverse().Where(c => c != null && Omni.IsWeb(c.Url)).GroupBy(c => c.Url).Select(g => g.First()).Take(6)
                    .Select(c => new Dictionary<string, object> { { "t", string.IsNullOrWhiteSpace(c.Title) ? Omni.HostOf(c.Url) : NtWidgetSet.CleanText(c.Title, 90) }, { "u", c.Url }, { "h", (Omni.HostOf(c.Url) ?? "").Replace("www.", "") }, { "l", NewTabData.Letter(c.Url, c.Title) }, { "c", NewTabData.Color(c.Url) } }).ToList();
            if (NtWidgetSet.On(s, "downloads"))
            {
                var res = new List<Dictionary<string, object>>();
                foreach (var d in Downloads.Where(d => !d.Private && (d.State == "running" || d.State == "paused")).Take(3))
                    res.Add(new Dictionary<string, object> { { "n", d.Name ?? Path.GetFileName(d.File ?? "") }, { "m", (d.State == "paused" ? "Paused" : "Downloading") + (d.Total > 0 ? " - " + (int)(100.0 * d.Got / d.Total) + "%" : "") }, { "p", d.Total > 0 ? (object)Math.Round(100.0 * d.Got / d.Total) : null } });
                try { foreach (var r in DownloadHistory.Items.Where(r => r.State != "running").Take(5 - res.Count)) res.Add(new Dictionary<string, object> { { "n", r.Name ?? Path.GetFileName(r.File) }, { "m", r.State == "done" ? Size(r.Size) + (r.Scan == "threat" ? " - Defender found a threat" : "") : r.State == "failed" ? "Failed" : "Cancelled" }, { "p", null } }); } catch { }
                x.Downloads = res;
            }
            if (NtWidgetSet.On(s, "reading"))
                try { x.Reading = ReadingList.Items.Where(r => !r.Read && Omni.IsWeb(r.Url)).OrderByDescending(r => r.Added, StringComparer.Ordinal).Take(5).Select(r => new Dictionary<string, object> { { "t", NtWidgetSet.CleanText(r.Title, 90) ?? r.Url }, { "u", r.Url }, { "h", (Omni.HostOf(r.Url) ?? "").Replace("www.", "") } }).ToList(); } catch { }
            if (NtWidgetSet.On(s, "bookmarks") && Bookmarks != null)
                try { x.Bookmarks = Bookmarks.Children(BookmarkStore.BarId).Where(b => !b.Folder && Omni.IsWeb(b.Url)).Take(12).Select(b => new Dictionary<string, object> { { "t", NtWidgetSet.CleanText(b.Title, 40) ?? Omni.HostOf(b.Url) }, { "u", b.Url }, { "l", NewTabData.Letter(b.Url, b.Title) }, { "c", NewTabData.Color(b.Url) } }).ToList(); } catch { }
            return x;
        }

        // the page's 1.25 messages (only from the new tab page itself, never a private window - checked by the caller)
        bool NewTab125Message(string m, string source)
        {
            var tab = m.IndexOf('\t'); var kind = tab < 0 ? m : m.Substring(0, tab); var arg = tab < 0 ? "" : m.Substring(tab + 1);
            var p = arg.Split('\t');
            switch (kind)
            {
                case "hallow:nt-cfg":
                {
                    Dictionary<string, object> d = null; try { d = new JavaScriptSerializer().DeserializeObject(arg) as Dictionary<string, object>; } catch { }
                    var oldCity = S.NtWeatherCity; var oldUnits = S.NtWeatherUnits; bool rw;
                    if (NtConfig.Apply(S, d, out rw))
                    {
                        if (oldCity != S.NtWeatherCity || oldUnits != S.NtWeatherUnits) { NtWeather.Forget(); if (!string.Equals(oldCity, S.NtWeatherCity, StringComparison.OrdinalIgnoreCase)) S.NtWeatherPlace = null; }
                        S.Save(); Engine.WriteNewTab(S, Program.AccentHex); NewTabChanged();
                        if (d != null && (d.ContainsKey("city") || d.ContainsKey("units") || d.ContainsKey("widgets"))) SendWeather();
                    }
                    return true;
                }
                case "hallow:nt-reset": S.ResetNewTab(); NtWeather.Forget(); S.Save(); Engine.WriteNewTab(S, Program.AccentHex); NewTabChanged(); Toast("The new tab page is back to its defaults. Your shortcuts and notes are still there.", 4); return true;
                case "hallow:nt-add":
                {
                    var r = NtShortcuts.Add(S, p[0], p.Length > 1 ? p[1] : null, p.Length > 2 ? p[2] : null);
                    if (r != null) { Toast(r, 4); return true; }
                    S.Fix(); S.Save(); NewTabChanged(); return true;
                }
                case "hallow:nt-edit":
                {
                    if (p.Length < 2) return true;
                    var r = NtShortcuts.Edit(S, p[0], p[1], p.Length > 2 ? p[2] : null, p.Length > 3 ? p[3] : null);
                    if (r != null) { Toast(r, 4); return true; }
                    S.Fix(); S.Save(); NewTabChanged(); return true;
                }
                case "hallow:nt-order":
                {
                    try
                    {
                        var arr = new JavaScriptSerializer().DeserializeObject(p[0]) as object[]; if (arr == null) return true;
                        var order = arr.OfType<object[]>().Where(a => a.Length >= 2).Select(a => new KeyValuePair<string, string>(a[0] as string, a[1] as string)).ToList();
                        S.NewTabPinned = NtShortcuts.Reorder(S.NewTabPinned, order, p.Length > 1 ? p[1] : null);
                        S.Fix(); S.Save(); NewTabChanged();
                    }
                    catch { }
                    return true;
                }
                case "hallow:nt-todo":
                {
                    var t = NtConfig.Todos(arg); if (t == null) return true;
                    S.NtTodos = t; S.Fix125(); S.Save(); NewTabChanged(); return true;
                }
                case "hallow:nt-weather": SendWeather(); return true;
                case "hallow:nt-shown":   // a new tab page is showing: its widgets' data now (closed tabs, downloads...), at most every 2 seconds
                    // only when a widget shows this window's own data, and after the tab is on screen (never in the way of opening it)
                    if ((DateTime.UtcNow - ntShownAt).TotalSeconds >= 2 && new[] { "recent", "downloads", "reading", "bookmarks" }.Any(id => NtWidgetSet.On(S, id)))
                    {
                        ntShownAt = DateTime.UtcNow;
                        var _ = Dispatcher.BeginInvoke(new Action(async () => { await Task.Delay(400); RefreshNewTabData(); NewTabChangedRefreshOnly(); }), System.Windows.Threading.DispatcherPriority.Background);
                    }
                    return true;
                case "hallow:nt-suggest": SuggestForNewTab(arg); return true;
                case "hallow:nt-pickbg": PickNewTabPicture(); return true;
                case "hallow:nt-unhide": S.NewTabHidden.Clear(); S.Save(); NewTabChanged(); Toast("Hidden shortcuts are back.", 3); return true;
                case "hallow:nt-open":
                    if (arg == "downloads") NewTab(Omni.DownloadsUrl, true);
                    else if (arg == "history") NewTab(Omni.HistoryUrl, true);
                    else if (arg == "bookmarks") NewTab(Omni.BookmarksUrl, true);
                    else if (arg == "reopen") ReopenClosed();
                    return true;
            }
            return false;
        }
        void ToNewTabs(string script)
        {
            foreach (var w in Program.Windows.Where(x => !x.Private && !x.Gone))
                foreach (var t in w.Tabs) if (Omni.IsNewTab(t.Url) && t.Core != null) try { var __ = t.Core.ExecuteScriptAsync(script); } catch { }
        }
        // weather: only when the widget is on and a city is typed (otherwise nothing is asked - and the page is told "off")
        public void SendWeather()
        {
            var s = S;
            if (!NtWeather.Wanted(s)) { ToNewTabs("window.hallowWeather&&hallowWeather(null)"); return; }
            Task.Run(() => NtWeather.Get(s, DateTime.Now, place => Dispatcher.BeginInvoke(new Action(() => { if (string.Equals(s.NtWeatherCity, place.Split('|')[3], StringComparison.OrdinalIgnoreCase)) { s.NtWeatherPlace = place; s.Save(); } }))))
                .ContinueWith(r => Dispatcher.BeginInvoke(new Action(() => { NtWeatherSends++; ToNewTabs("window.hallowWeather&&hallowWeather(" + new JavaScriptSerializer().Serialize(r.Result) + ")"); })));
        }
        // the page's own search box: suggestions only when switched on, for an engine that has them, never in private windows
        void SuggestForNewTab(string q)
        {
            var s = S; var eng = NtSearchSet.Effective(s); q = (q ?? "").Trim();
            if (!s.NtSuggest || !NtSearchSet.CanSuggest(eng) || Private || q.Length < 2 || q.Length > 120) return;
            Task.Run(() => Suggestions.Fetch(eng, q, 6)).ContinueWith(r => Dispatcher.BeginInvoke(new Action(() =>
            {
                NtSuggestSends++; SuggestFetches++; LastSuggestQuery = q;
                ToNewTabs("window.hallowSuggest&&hallowSuggest(" + new JavaScriptSerializer().Serialize(new Dictionary<string, object> { { "q", q }, { "s", r.Result ?? new List<string>() } }) + ")");
            })));
        }
        void PickNewTabPicture()
        {
            string file = null;
            if (BrowserSettings.TestDir != null) file = PickPictureOverride != null ? PickPictureOverride() : null;   // tests: never a real dialog
            else
            {
                var d = new Microsoft.Win32.OpenFileDialog { Title = "Choose a picture for the new tab page", Filter = "Pictures (*.jpg;*.jpeg;*.png;*.webp;*.gif;*.bmp)|*.jpg;*.jpeg;*.png;*.webp;*.gif;*.bmp" };
                if (d.ShowDialog(this) == true) file = d.FileName;
            }
            NtPicks++;
            if (file == null) return;
            string rel = null; try { rel = NtLook.UsePicture(file, DateTime.Now); } catch { }
            if (rel == null) { Toast("That picture can't be used (a JPG, PNG, WebP, GIF or BMP up to 15 MB).", 5); return; }
            S.NtBgImage = rel; S.NtBg = "image"; S.Fix125(); S.Save(); Engine.WriteNewTab(S, Program.AccentHex); NewTabChanged();
        }
        async void NewTabChangedRefreshOnly() { var w0 = ntWrite; if (w0 != null) await Task.WhenAny(w0, Task.Delay(3000)); ToNewTabs("window.hallowRefresh&&hallowRefresh()"); }
        // Settings and Ctrl+K: open a new tab page with the customise panel open
        public void CustomiseNewTab() { NewTab(Omni.NewTabUrl + "#customise", true); }
    }
}

namespace HallowBrowser
{
    // 1.25: Hallow status on the new tab page - from the other apps' status.json (documented fields only; counts, never names of files,
    // servers' addresses or anything private). Each line is only there when that app is installed.
    public static class NewTabStatus
    {
        static readonly JavaScriptSerializer js = new JavaScriptSerializer();
        static Dictionary<string, object> J(string text) { try { return text == null ? null : js.DeserializeObject(text) as Dictionary<string, object>; } catch { return null; } }
        static object G(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) ? o : null; }
        static Dictionary<string, object> Row(string k, string v, string tone) { return new Dictionary<string, object> { { "k", k }, { "v", v }, { "tone", tone } }; }
        // Hallow VPN: connected / connecting / server / country
        public static Dictionary<string, object> Vpn(string status)
        {
            var d = J(status); if (d == null) return null;
            if (G(d, "connected") is bool && (bool)G(d, "connected"))
            {
                var where = G(d, "country") as string; var server = G(d, "server") as string;
                return Row("VPN", "Connected" + (!string.IsNullOrWhiteSpace(where) ? " - " + NtWidgetSet.CleanText(where, 40) : !string.IsNullOrWhiteSpace(server) ? " - " + NtWidgetSet.CleanText(server, 40) : ""), "ok");
            }
            if (G(d, "connecting") is bool && (bool)G(d, "connecting")) return Row("VPN", "Connecting...", "warn");
            return Row("VPN", "Off", "off");
        }
        // Hallow Torrents: running, active, seeding, downKBps
        public static Dictionary<string, object> Torrents(string status)
        {
            var d = J(status); if (d == null) return null;
            Func<string, double> n = k => { try { var v = G(d, k); return v == null ? 0 : Convert.ToDouble(v, CultureInfo.InvariantCulture); } catch { return 0; } };
            if (G(d, "running") is bool && !(bool)G(d, "running")) return Row("Torrents", "Not running", "off");
            int active = (int)n("active"), seeding = (int)n("seeding"); var kb = n("downKBps");
            if (active > 0) return Row("Torrents", active + " downloading" + (kb > 0 ? " - " + (kb >= 1024 ? (kb / 1024).ToString("0.0", CultureInfo.InvariantCulture) + " MB/s" : Math.Round(kb) + " KB/s") : ""), "ok");
            if (seeding > 0) return Row("Torrents", "Seeding " + seeding, "ok");
            return Row("Torrents", "Idle", "off");
        }
        // Hallow Clips: lastSave (time, game)
        public static Dictionary<string, object> LastClip(string status, DateTime now)
        {
            var d = J(status); var ls = G(d, "lastSave") as Dictionary<string, object>; if (ls == null) return null;
            var game = G(ls, "game") as string; var when = NewTabFamily.Ago(G(ls, "time") as string, now);
            if (string.IsNullOrEmpty(when)) return null;
            return Row("Last clip", (string.IsNullOrWhiteSpace(game) ? "" : NtWidgetSet.CleanText(game, 40) + " - ") + when, "ok");
        }
        public static List<Dictionary<string, object>> Read(Func<string, string> read, DateTime now)
        {
            var res = new List<Dictionary<string, object>>();
            try { if (NewTabFamily.Installed("VPN")) { var r = Vpn(read(Path.Combine(Family.DataDir("VPN"), "status.json"))); if (r != null) res.Add(r); } } catch { }
            try { if (NewTabFamily.Installed("Torrents")) { var r = Torrents(read(Path.Combine(Family.DataDir("Torrents"), "status.json"))); if (r != null) res.Add(r); } } catch { }
            try { if (NewTabFamily.Installed("Clips")) { var r = LastClip(read(Path.Combine(Family.DataDir("Clips"), "status.json")), now); if (r != null) res.Add(r); } } catch { }
            return res;
        }
    }
}
