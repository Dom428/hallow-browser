// Hallow Browser 1.30 - with Hallow Keys 2.32: every login in the Hallow Keys list shows its site's icon; 2FA codes go into a 2FA step
// that appears without a new page (a NAS's web UI, many single-page sign-ins); logins for devices on your own network.
//  - Why the list showed letters (1.29): Hallow Keys 2.31 and older never sent an icon, and the browser only looked in its own favicon
//    cache under "https://<main website>/" - a login saved for "example.com" missed an icon kept for "accounts.example.com" (the cache
//    only looks UP to parent domains), a device on your network lost its port ("192.168.1.20" is not "192.168.1.20:5443" in the cache),
//    and the browser has only a handful of built-in logos while Hallow Keys' own ~80 never reached it.
//  - 1.30: match / search ask with "icons": true (Hallow Keys 2.32 adds "icon" - a small PNG as a data: address - and "iconKind":
//    "site" = the site's own icon Keys keeps, "logo" = its built-in logo; older Keys ignore the flag). "origin" (scheme://host:port,
//    every Keys 2.32 row) keeps a local device's port. A row's picture, best first: the browser's own favicon cache (the login's
//    origin, its main website, the website Keys matched, and for a login of this page the page itself) -> Keys' stored site icon ->
//    the browser's built-in logo -> Keys' built-in logo -> a letter in the folder's colour. Keys' picture is only used when it is a
//    real PNG of at most 8 KB and 64 x 64 px. A tab's favicon is also kept for the site's main domain when that has none yet.
//  - 2FA: keys-fill.js "otpwatch" says when a 2FA box appears in the page later (no values, at most once a second); the browser then
//    looks again, and the code waiting after a login fill (2 minutes) goes in. Never on a public http page; on a device on your own
//    network only on the exact address and port the login was filled on (Keys allows plain http there after you said "Allow on this
//    local device" once in Keys' own window - the browser asks Keys to ask, "allow-local"). A code with under 5 seconds left: it waits
//    for the next one. "Fill 2FA codes automatically" off in Keys: a toast with "Fill 2FA code" instead (your click).
//  - "Open and fill" in Hallow Keys: the first sign-in page of that login's site within 2 minutes fills it ("open-fill", once).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Web.WebView2.Core;

namespace HallowBrowser
{
    public static class KeysIcon130
    {
        public const int MaxBytes = 8192, MaxPx = 64;
        const string Prefix = "data:image/png;base64,";
        // Keys' icon for a row: only a PNG data address of at most 8 KB (decoded) and 64 x 64 px; else null
        public static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s) || !s.StartsWith(Prefix, StringComparison.Ordinal) || s.Length > Prefix.Length + (MaxBytes + 2) / 3 * 4 + 4) return null;
            byte[] b; try { b = Convert.FromBase64String(s.Substring(Prefix.Length)); } catch { return null; }
            if (b.Length < 24 || b.Length > MaxBytes || b[0] != 0x89 || b[1] != 0x50 || b[2] != 0x4E || b[3] != 0x47) return null;
            int w = (b[16] << 24) | (b[17] << 16) | (b[18] << 8) | b[19], h = (b[20] << 24) | (b[21] << 16) | (b[22] << 8) | b[23];
            if (w < 1 || h < 1 || w > MaxPx || h > MaxPx) return null;
            return s;
        }
        public static string Kind(string k) { return k == "site" || k == "logo" ? k : null; }
        // the addresses whose cached favicon a row may show, best first (a local device keeps its port)
        public static List<string> Urls(KeysItem it, string pageUrl)
        {
            var l = new List<string>(); if (it == null) return l;
            Action<string> add = u => { if (u != null && SiteIcons.Key(u) != null && !l.Contains(u)) l.Add(u); };
            var o = (it.Origin ?? "").Trim();
            if ((o.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || o.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) && Omni.IsWeb(o)) add(o.TrimEnd('/') + "/");
            add(KeysPick129.IconUrl(it));
            if (!string.IsNullOrWhiteSpace(it.Matched) && it.Matched.IndexOf(' ') < 0 && it.Matched.IndexOf('/') < 0) add("https://" + it.Matched.Trim().ToLowerInvariant() + "/");
            if (it.ForPage && Omni.IsWeb(pageUrl)) add(pageUrl);
            return l;
        }
        // what a row shows: "favicon" (url = the address it's kept for), "keys-site", "brand:<icon>" (url), "keys-logo" or "letter"
        public static string Pick(KeysItem it, string pageUrl, out string url)
        {
            url = null; var urls = Urls(it, pageUrl);
            foreach (var u in urls) if (SiteIcons.Image(u) != null) { url = u; return "favicon"; }
            if (it != null && it.Icon != null && it.IconKind != "logo" && Image(it.Icon) != null) return "keys-site";
            foreach (var u in urls) { var b = SiteIcons.Brand(u); if (b != null) { url = u; return "brand:" + b; } }
            if (it != null && it.Icon != null && Image(it.Icon) != null) return "keys-logo";
            return "letter";
        }
        static readonly Dictionary<string, ImageSource> decoded = new Dictionary<string, ImageSource>(StringComparer.Ordinal);
        public static ImageSource Image(string dataUri)
        {
            if (Clean(dataUri) == null) return null;
            lock (decoded)
            {
                ImageSource img; if (decoded.TryGetValue(dataUri, out img)) return img;
                try
                {
                    var bi = new BitmapImage(); bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                    bi.StreamSource = new MemoryStream(Convert.FromBase64String(dataUri.Substring(Prefix.Length))); bi.EndInit(); bi.Freeze(); img = bi;
                }
                catch { img = null; }
                if (decoded.Count > 300) decoded.Clear();
                decoded[dataUri] = img; return img;
            }
        }
        // the tab's favicon is also kept for the site's main domain when that has none ("accounts.example.com" -> "example.com")
        public static string ParentKey(string pageUrl)
        {
            var key = SiteIcons.Key(pageUrl); if (key == null || key.Contains(":")) return null;
            System.Net.IPAddress ip; if (System.Net.IPAddress.TryParse(key.Trim('[', ']'), out ip)) return null;
            var reg = KeysFill.Registrable(key);
            return reg == null || reg == key || !reg.Contains(".") ? null : reg;
        }
    }

    // the 2FA rules for a local device (the same lists as Hallow Keys 2.32's Lan232) and Keys' answers (unit-tested)
    public static class Totp130
    {
        public const int MinLeft = 5;
        static readonly string[] PrivateSuffixes = { ".local", ".lan", ".home.arpa", ".internal", ".localdomain", ".fritz.box" };
        public static bool IsPrivateHost(string host)
        {
            if (string.IsNullOrEmpty(host)) return false;
            var h = host.Trim().TrimEnd('.').Trim('[', ']').ToLowerInvariant();
            System.Net.IPAddress ip;
            if (System.Net.IPAddress.TryParse(h, out ip))
            {
                var b = ip.GetAddressBytes();
                if (b.Length == 4) return b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168) || (b[0] == 169 && b[1] == 254);
                if (b.Length == 16) return (b[0] & 0xFE) == 0xFC || (b[0] == 0xFE && (b[1] & 0xC0) == 0x80);
                return false;
            }
            if (h == "localhost" || h.Length == 0) return false;
            if (!h.Contains(".")) return true;   // a single-label name on your network ("nas")
            foreach (var s in PrivateSuffixes) if (h.EndsWith(s, StringComparison.Ordinal)) return true;
            return false;
        }
        // matched only by its exact host and port: a private address, a UGREEN "ugnas" name or a UGREEN link name (*.ug.link)
        public static bool IsLanHost(string host)
        {
            if (string.IsNullOrEmpty(host)) return false;
            var h = host.Trim().TrimEnd('.').ToLowerInvariant();
            return IsPrivateHost(h) || h == "ug.link" || h.EndsWith(".ug.link", StringComparison.Ordinal) || h.StartsWith("ugnas", StringComparison.Ordinal);
        }
        // scheme://host:port, always with the port
        public static string OriginOf(string url)
        {
            Uri u; if (url == null || !Uri.TryCreate(url, UriKind.Absolute, out u) || (u.Scheme != "https" && u.Scheme != "http")) return null;
            return u.Scheme + "://" + u.Host.ToLowerInvariant() + ":" + u.Port;
        }
        // the 2FA code after a login fill: within 2 minutes, never https -> http, never on a public http page; a local device: the exact
        // address and port the login was filled on; else the same site (registrable domain)
        public static bool NextOk(TotpNext p, string url, DateTime now)
        {
            if (p == null || now > p.Until || !Omni.IsWeb(url) || !Omni.IsWeb(p.Url)) return false;
            var https = KeysFill.IsHttps(url);
            if (KeysFill.IsHttps(p.Url) && !https) return false;
            var ph = Omni.HostOf(p.Url); var h = Omni.HostOf(url);
            if (!https && !IsPrivateHost(h)) return false;
            if (IsLanHost(h) || IsLanHost(ph)) return OriginOf(p.Url) != null && OriginOf(p.Url) == OriginOf(url);
            var a = KeysFill.Registrable(ph); var b = KeysFill.Registrable(h);
            return a != null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }
        // Keys' answer to the automatic "totp": "fill", "wait" (ms: under 5 seconds left - the next code), "allow" (a local device's http
        // address - Keys asks you first), "suggest" (Fill 2FA codes automatically is off in Keys) or "no"
        public static string Step(Dictionary<string, object> r, out int waitMs)
        {
            waitMs = 0; if (r == null) return "no";
            object o;
            if (r.TryGetValue("needAllow", out o) && o is bool && (bool)o) return "allow";
            if (r.TryGetValue("suggest", out o) && o is bool && (bool)o) return "suggest";
            if (!KeysLink.IsOk(r) || KeysLink.Get(r, "totp").Length == 0) return "no";
            int left; if (r.TryGetValue("left", out o) && o != null && int.TryParse(Convert.ToString(o, System.Globalization.CultureInfo.InvariantCulture), out left) && left >= 0 && left < MinLeft) { waitMs = left * 1000 + 600; return "wait"; }
            return "fill";
        }
    }

    public static partial class KeysLink
    {
        // 1.30: Keys asks you in its own window (it waits for your answer: up to 2 minutes)
        public static bool AllowLocal(string pageUrl, string id)
        {
            var r = Ask(new Dictionary<string, object> { { "type", "allow-local" }, { "url", pageUrl }, { "id", id } }, 130000);
            return r != null && B(r, "ok") && B(r, "allowed");
        }
        // 1.30: "Open and fill" from Keys: the login's id for this page once, else null (Keys 2.32+ only)
        public static string OpenFillId(string pageUrl)
        {
            if (!Omni.IsWeb(pageUrl) || Proto() < 232) return null;
            var r = Ask(new Dictionary<string, object> { { "type", "open-fill" }, { "url", pageUrl } }, 2000);
            var id = r == null || !B(r, "ok") ? "" : S(r, "id");
            return id.Length > 0 ? id : null;
        }
    }

    public partial class BrowserWindow
    {
        public static int OtpEvents, TotpWaits, TotpAllowAsks, TotpSuggests, OpenFills; public static string Totp130Last;   // tests (never a value)

        async Task OtpWatch130(CoreWebView2 c, string url)
        {
            if (!S.KeysOn || !Omni.IsWeb(url)) return;
            try { await c.ExecuteScriptAsync(KeysFill.Script(Omni.Origin(url), "otpwatch", null)); } catch { }
        }
        // the page says a 2FA box appeared: look again (the tab's own page only, at most once a second)
        void OnOtp130(Tab t, CoreWebView2 c, string source)
        {
            if (!S.KeysOn || t == null || c == null) return;
            string tabUrl; try { tabUrl = c.Source; } catch { tabUrl = t.Url; }
            if (!Omni.IsWeb(source) || Omni.Origin(source) == null || Omni.Origin(source) != Omni.Origin(tabUrl)) return;
            var now = DateTime.Now; if ((now - t.OtpSeenAt).TotalMilliseconds < 1000) return;
            t.OtpSeenAt = now; OtpEvents++;
            var _ = CheckKeys(t, c, 1);
        }
        bool SamePage130(Tab t, CoreWebView2 c, string url, string origin)
        {
            if (t.Core != c) return false;
            string now; try { now = c.Source; } catch { return false; }
            return Omni.Origin(now) == origin && Omni.Origin(t.Url) == origin;
        }
        // the code waiting after a login fill -> this page's 2FA box
        async Task TotpNextFill130(Tab t, CoreWebView2 c, string url)
        {
            var origin = Omni.Origin(url);
            if (!Totp130.NextOk(t.TotpNext, url, DateTime.Now)) return;
            var p = t.TotpNext; t.TotpNext = null;
            for (int round = 0; round < 4; round++)
            {
                var r = await Task.Run(() => KeysLink.AskTotp(url, p.Id, p.Url, p.Cross));   // 1.29: another site's login: crossSite again
                if (!SamePage130(t, c, url, origin)) { if (r != null) r.Clear(); return; }
                int wait; var step = Totp130.Step(r, out wait); Totp130Last = step;
                if (step == "fill")
                {
                    var code = KeysLink.Get(r, "totp"); r.Clear();
                    var res = await KeysFill.Run(s => c.ExecuteScriptAsync(s), origin, "totp", new Dictionary<string, object> { { "totp", code } }); code = null;
                    if (KeysFill.Int(res, "filled") > 0) { TotpAutoFills++; Toast("Filled the 2FA code for " + p.Title + " from Hallow Keys.", 4); }
                    return;
                }
                if (r != null) r.Clear();
                if (step == "wait" && round < 3) { TotpWaits++; await Task.Delay(wait); if (!SamePage130(t, c, url, origin)) return; continue; }
                if (step == "allow" && round == 0)
                {
                    TotpAllowAsks++;
                    if (t == Active) Toast("Hallow Keys asks in its own window: fill 2FA codes on this device on your network?", 8);
                    var host = Omni.HostOf(url);
                    var yes = await Task.Run(() => KeysLink.AllowLocal(url, p.Id));
                    if (!SamePage130(t, c, url, origin)) return;
                    if (yes) continue;
                    if (t == Active) Toast("2FA code not filled on " + host + " - pick it from the key in the address bar.", 6);
                    return;
                }
                if (step == "suggest")
                {
                    TotpSuggests++;
                    var item = new KeysItem { Id = p.Id, Title = p.Title ?? "", Username = "" };
                    if (t == Active) ToastWith("The 2FA code for " + p.Title + " is ready.", 15, Tuple.Create("Fill 2FA code", "shield-halved", (Action)(async () =>
                    {
                        var msg = await FillTotpPicked(new Panels.KeysFlyoutState { Tab = t, Origin = origin, Items = new List<KeysItem> { item } }, item);
                        if (t == Active) Toast(msg, 5);
                    })));
                    return;
                }
                return;
            }
        }
        // ---- --snap: the list with each kind of picture (made-up names and sites; Keys' pictures drawn here)
        public static string SnapPng(string color, string glyph)
        {
            var dv = new DrawingVisual(); const int px = 32;
            using (var dc = dv.RenderOpen())
            {
                var bg = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color)); bg.Freeze();
                dc.DrawRoundedRectangle(bg, null, new Rect(0, 0, px, px), 7, 7);
                var g = Icons.Get(glyph);
                if (g != null)
                {
                    var bnd = g.Bounds; double s = 18.0 / Math.Max(bnd.Width, bnd.Height);
                    var tg = new TransformGroup(); tg.Children.Add(new TranslateTransform(-bnd.X - bnd.Width / 2, -bnd.Y - bnd.Height / 2)); tg.Children.Add(new ScaleTransform(s, s)); tg.Children.Add(new TranslateTransform(px / 2.0, px / 2.0));
                    dc.PushTransform(tg); dc.DrawGeometry(Brushes.White, null, g); dc.Pop();
                }
            }
            var rtb = new RenderTargetBitmap(px, px, 96, 96, PixelFormats.Pbgra32); rtb.Render(dv);
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var ms = new MemoryStream()) { enc.Save(ms); return "data:image/png;base64," + Convert.ToBase64String(ms.ToArray()); }
        }
        void SnapKf130(KfState st, Func<KeysItem, bool, KfRow> row)
        {
            st.Searching = true; st.Query = "";
            var a = new KeysItem { Id = "a", Title = "Play", Username = "player@example.com", Site = "play.example", Matched = "play.example", Totp = true, Origin = "https://play.example" };   // the browser's own icon
            var nas = new KeysItem { Id = "n", Title = "ZQ NAS", Username = "admin", Site = "192.168.1.20", Origin = "http://192.168.1.20:5999", ForPage = false, Totp = true, Icon = SnapPng("#16A34A", "hard-drive"), IconKind = "site" };   // the icon Keys keeps
            var steam = new KeysItem { Id = "s", Title = "Steam", Username = "gamer.zq", Site = "store.steampowered.com", Origin = "https://store.steampowered.com", ForPage = false, Icon = SnapPng("#1B2838", "gamepad"), IconKind = "logo" };   // Keys' logo
            var disc = new KeysItem { Id = "d", Title = "Discord", Username = "chat.zq", Site = "discord.com", Origin = "https://discord.com", ForPage = false, Icon = SnapPng("#5865F2", "discord"), IconKind = "logo" };   // the browser's logo first
            var old = new KeysItem { Id = "o", Title = "Old play account", Username = "player2018@example.com", Site = "", ForPage = false, FolderColor = "#DB2777" };   // the letter
            st.Rows.Add(new KfRow { Kind = "section", Title = KeysPick129.ForThis }); st.Rows.Add(row(a, false));
            st.Rows.Add(new KfRow { Kind = "section", Title = KeysPick129.Others }); st.Rows.Add(row(nas, true)); st.Rows.Add(row(steam, true)); st.Rows.Add(row(disc, true)); st.Rows.Add(row(old, true));
        }
        // "Open and fill" in Hallow Keys: this sign-in page fills that login once (then its 2FA code on the next step)
        async Task OpenFill130(Tab t, CoreWebView2 c, string url, List<KeysItem> items)
        {
            if (items == null || items.Count == 0 || t.Core != c || !S.KeysOn) return;
            var id = await Task.Run(() => KeysLink.OpenFillId(url));
            var item = id == null ? null : items.FirstOrDefault(i => i.Id == id);
            if (item == null || t.Url != url || t.Core != c) return;
            t.AutoFilledUrl = url;
            var msg = await KfFillLogin(new Panels.KeysFlyoutState { Tab = t, Origin = Omni.Origin(url), Items = items }, item, true);
            if (msg.StartsWith("Filled")) { OpenFills++; if (t == Active) Toast(msg.TrimEnd('.') + " from Hallow Keys (Open and fill).", 4); }
        }
    }
}
