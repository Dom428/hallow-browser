// Hallow Browser 1.30 - unit tests: the Hallow Keys list's icons (Keys' picture checked - a real PNG of at most 8 KB and 64 x 64 px; the
// order favicon cache -> Keys' site icon -> the browser's logo -> Keys' logo -> letter; a local device keeps its port; a login saved for
// the main domain finds this page's icon; a tab's icon also kept for its main domain), the 2FA rules for devices on your own network
// (exact address and port, plain http only there, never a public http page), Keys' answers to the automatic 2FA code (fill / wait for
// a fresh code / allow first / one-click suggestion), the page's "otp" message and the script's 2FA watcher. Made-up names only; the
// favicon cache is a temp folder.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace HallowBrowser.Tests
{
    public static class V130
    {
        static void Ok(bool c, string what) { Run.Ok(c, what); }
        static void Eq(object a, object b, string what) { Run.Eq(a, b, what); }
        public static void All() { Version(); IconCheck(); Rows(); Order(); Parent(); Lan(); Next(); Steps(); Message(); Script(); }

        static void Version()
        {
            Ok(Program.Version.StartsWith("1."), "1.30: version");
            var a = typeof(Program).Assembly;
            var fv = (System.Reflection.AssemblyFileVersionAttribute)Attribute.GetCustomAttribute(a, typeof(System.Reflection.AssemblyFileVersionAttribute));
            Eq(a.GetName().Version.ToString(), V129.Four(Program.Version), "1.30: assembly version");
            Eq(fv == null ? null : fv.Version, V129.Four(Program.Version), "1.30: file version");
        }
        public static byte[] Png(int w, int h, Color c, bool noise = false)
        {
            var px = new byte[w * h * 4]; var rnd = new Random(7);
            for (int i = 0; i < px.Length; i += 4) { px[i] = noise ? (byte)rnd.Next(256) : c.B; px[i + 1] = noise ? (byte)rnd.Next(256) : c.G; px[i + 2] = noise ? (byte)rnd.Next(256) : c.R; px[i + 3] = 255; }
            var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, w * 4);
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(bmp));
            using (var ms = new MemoryStream()) { enc.Save(ms); return ms.ToArray(); }
        }
        public static string Data(byte[] png) { return "data:image/png;base64," + Convert.ToBase64String(png); }

        static void IconCheck()
        {
            var good = Data(Png(32, 32, Colors.SeaGreen));
            Eq(KeysIcon130.Clean(good), good, "1.30 icon: a 32 x 32 PNG from Keys is used");
            Ok(KeysIcon130.Clean(Data(Png(64, 64, Colors.Red))) != null, "1.30 icon: 64 x 64 is fine");
            Ok(KeysIcon130.Clean(Data(Png(65, 16, Colors.Red))) == null, "1.30 icon: wider than 64 px - not used");
            var big = Png(64, 64, Colors.Red, true);
            Ok(big.Length > 8192 && KeysIcon130.Clean(Data(big)) == null, "1.30 icon: over 8 KB - not used (" + big.Length + " bytes)");
            Ok(KeysIcon130.Clean("data:image/svg+xml;base64,PHN2Zz48L3N2Zz4=") == null, "1.30 icon: only PNG (no SVG - no script in a picture)");
            Ok(KeysIcon130.Clean("https://example.com/favicon.png") == null && KeysIcon130.Clean("data:image/png;base64,!!!") == null && KeysIcon130.Clean("data:image/png;base64," + Convert.ToBase64String(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25 })) == null, "1.30 icon: never an address to fetch, broken base64 or bytes that aren't a PNG");
            Ok(KeysIcon130.Clean(null) == null && KeysIcon130.Clean("") == null, "1.30 icon: none is none");
            Ok(KeysIcon130.Image(good) != null && KeysIcon130.Image("data:image/png;base64,AAAA") == null, "1.30 icon: decoded once, frozen");
            Eq(KeysIcon130.Kind("site"), "site", "1.30 icon kind: site"); Eq(KeysIcon130.Kind("logo"), "logo", "1.30 icon kind: logo"); Eq(KeysIcon130.Kind("evil"), null, "1.30 icon kind: anything else - none");
        }
        static void Rows()
        {
            var png = Data(Png(16, 16, Colors.Orange));
            var d = new Dictionary<string, object> { { "id", "a1" }, { "title", "ZQ NAS" }, { "username", "admin" }, { "site", "192.168.1.20" }, { "origin", "http://192.168.1.20:5999" }, { "icon", png }, { "iconKind", "site" } };
            var it = KeysLink.ItemOf(d);
            Ok(it.Icon == png && it.IconKind == "site" && it.Origin == "http://192.168.1.20:5999", "1.30 row: Keys 2.32's icon, its kind and the origin are read");
            d["icon"] = "data:image/png;base64,AAAA"; d["iconKind"] = "other";
            it = KeysLink.ItemOf(d);
            Ok(it.Icon == null && it.IconKind == null, "1.30 row: a bad icon / kind from Keys is dropped");
            var old = KeysLink.ItemOf(new Dictionary<string, object> { { "id", "b" }, { "title", "Old" }, { "username", "u" }, { "site", "example.com" } });
            Ok(old.Icon == null && old.IconKind == null && old.Origin == "", "1.30 row: an older Keys (2.31 and before) - no icon, no origin");
        }
        static void Order()
        {
            var dir = Path.Combine(Path.GetTempPath(), "hb130-icons-" + Guid.NewGuid().ToString("N"));
            SiteIcons.Fake = null; SiteIcons.UseDir(dir);
            try
            {
                var site = Data(Png(16, 16, Colors.Orange)); var logo = Data(Png(16, 16, Colors.Purple));
                Func<string, string, string, string, string, bool, KeysItem> item = (s, m, o, ic, k, fp) => new KeysItem { Id = "x", Title = "ZQ", Username = "u", Site = s ?? "", Matched = m ?? "", Origin = o ?? "", Icon = ic, IconKind = k, ForPage = fp };
                string at;
                // nothing anywhere: the letter
                Eq(KeysIcon130.Pick(item("zq-nothing.example", null, null, null, null, false), null, out at), "letter", "1.30 order: nothing - the letter");
                // Keys' site icon
                Eq(KeysIcon130.Pick(item("zq-site.example", null, "https://zq-site.example:443", site, "site", false), null, out at), "keys-site", "1.30 order: Keys' stored site icon when the browser has none");
                // Keys' logo comes after the browser's own logo
                Eq(KeysIcon130.Pick(item("zq-logo.example", null, null, logo, "logo", false), null, out at), "keys-logo", "1.30 order: Keys' logo when the browser has no logo either");
                var brand = KeysIcon130.Pick(item("github.com", null, null, logo, "logo", false), null, out at);
                Ok(brand.StartsWith("brand:"), "1.30 order: the browser's own logo before Keys' logo: " + brand);
                Eq(KeysIcon130.Pick(item("github.com", null, null, site, "site", false), null, out at), "keys-site", "1.30 order: Keys' site icon before the browser's logo");
                // the browser's favicon cache first
                var fav = Png(32, 32, Colors.SteelBlue);
                Ok(SiteIcons.Save("https://zq-site.example/login", fav, false), "1.30 order: (a favicon kept for zq-site.example)");
                Eq(KeysIcon130.Pick(item("zq-site.example", null, null, site, "site", false), null, out at), "favicon", "1.30 order: the browser's favicon cache before Keys' icon");
                // a local device: its port
                SiteIcons.Save("https://192.168.1.20:5443/desktop/", fav, false);
                Eq(KeysIcon130.Pick(item("192.168.1.20", null, null, null, null, false), null, out at), "letter", "1.30 why 1.29 showed a letter: 192.168.1.20 without its port isn't 192.168.1.20:5443 in the cache");
                Eq(KeysIcon130.Pick(item("192.168.1.20", null, "https://192.168.1.20:5443", null, null, false), null, out at), "favicon", "1.30 order: Keys 2.32's origin keeps the port - the device's own icon");
                Eq(at, "https://192.168.1.20:5443/", "1.30 order: ... kept for 192.168.1.20:5443");
                Eq(KeysIcon130.Pick(item("192.168.1.20", null, null, null, null, true), "https://192.168.1.20:5443/login", out at), "favicon", "1.30 order: with an older Keys a login for this page shows the page's icon");
                // a login saved for the main domain, the icon kept for a subdomain
                SiteIcons.Save("https://accounts.zqmail.example/", fav, false);
                Ok(SiteIcons.Image("https://zqmail-other.example/") == null, "1.30 order: (no icon for another site)");
                Eq(KeysIcon130.Pick(item("zqmail.example", null, null, null, null, true), "https://accounts.zqmail.example/signin", out at), "favicon", "1.30 order: a login saved for zqmail.example on accounts.zqmail.example - the page's icon");
                Eq(KeysIcon130.Pick(item("zq-search.example", null, null, null, null, false), "https://accounts.zqmail.example/signin", out at), "letter", "1.30 order: another site's login (search) never takes this page's icon");
                var urls = KeysIcon130.Urls(item("zqmail.example", "mail.zqmail.example", "https://zqmail.example:443", null, null, true), "https://accounts.zqmail.example/x");
                Ok(urls.Count == 4 && urls[0] == "https://zqmail.example:443/" && urls[1] == "https://zqmail.example/" && urls[2] == "https://mail.zqmail.example/" && urls[3] == "https://accounts.zqmail.example/x", "1.30 order: where it looks - origin, main website, matched website, this page: " + string.Join(", ", urls));
                Ok(KeysIcon130.Urls(item(null, null, "javascript:alert(1)", null, null, false), null).Count == 0, "1.30 order: an origin that isn't a web address is ignored");
            }
            finally { SiteIcons.UseDir(null); try { Directory.Delete(dir, true); } catch { } }
        }
        static void Parent()
        {
            Eq(KeysIcon130.ParentKey("https://accounts.zqmail.example/x"), "zqmail.example", "1.30 favicon: a subdomain's icon is also kept for the main domain");
            Eq(KeysIcon130.ParentKey("https://zqmail.example/"), null, "1.30 favicon: the main domain itself - nothing more");
            Eq(KeysIcon130.ParentKey("https://shop.zq.co.uk/"), "zq.co.uk", "1.30 favicon: co.uk-style names");
            Eq(KeysIcon130.ParentKey("http://192.168.1.20:5999/"), null, "1.30 favicon: never for an address with a port / an IP");
            Eq(KeysIcon130.ParentKey("https://alice.ug.link/"), null, "1.30 favicon: never one UGREEN link name for all");
            var dir = Path.Combine(Path.GetTempPath(), "hb130-parent-" + Guid.NewGuid().ToString("N"));
            SiteIcons.Fake = null; SiteIcons.UseDir(dir);
            try
            {
                var a = Png(16, 16, Colors.Red); var b = Png(16, 16, Colors.Blue);
                SiteIcons.Save("https://zqmain.example/", a, false);
                SiteIcons.Save("https://login.zqmain.example/", b, false);
                Ok(SiteIcons.HasExact("login.zqmain.example") && SiteIcons.Png("https://zqmain.example/").SequenceEqual(SiteIcons.Png("https://zqmain.example/")) && !SiteIcons.Png("https://zqmain.example/").SequenceEqual(SiteIcons.Png("https://login.zqmain.example/")), "1.30 favicon: the main domain's own icon is never replaced by a subdomain's");
                SiteIcons.Save("https://app.zqnew.example/", b, false);
                Ok(SiteIcons.HasExact("zqnew.example"), "1.30 favicon: a main domain with no icon gets its subdomain's");
                Ok(!SiteIcons.Save("https://app.zqprivate.example/", b, true) && !SiteIcons.HasExact("zqprivate.example"), "1.30 favicon: never from a private window");
            }
            finally { SiteIcons.UseDir(null); try { Directory.Delete(dir, true); } catch { } }
        }
        static void Lan()
        {
            foreach (var h in new[] { "192.168.1.20", "10.0.0.5", "172.16.4.4", "172.31.255.1", "169.254.3.3", "[fd00::5]", "fe80::1", "nas", "ugnas-zq", "nas.local", "router.lan", "box.home.arpa", "srv.internal", "fritz.box.fritz.box" })
                Ok(Totp130.IsPrivateHost(h) || h == "ugnas-zq", "1.30 local device: " + h + " is on your own network");
            foreach (var h in new[] { "172.32.0.1", "8.8.8.8", "192.169.1.1", "example.com", "localhost", "nas.example.com", "alice.ug.link", "" })
                Ok(!Totp130.IsPrivateHost(h), "1.30 local device: " + (h == "" ? "(empty)" : h) + " is not private");
            Ok(Totp130.IsLanHost("alice.ug.link") && Totp130.IsLanHost("ugnas-zq") && Totp130.IsLanHost("nas.local") && !Totp130.IsLanHost("nas.example.com"), "1.30 local device: UGREEN link / ugnas names match exactly too");
            Eq(Totp130.OriginOf("http://NAS.local:5999/a"), "http://nas.local:5999", "1.30 origin: with its port");
            Eq(Totp130.OriginOf("https://nas.local/a"), "https://nas.local:443", "1.30 origin: the scheme's own port");
        }
        static void Next()
        {
            var now = DateTime.Now;
            Func<string, TotpNext> p = u => new TotpNext { Id = "a", Url = u, Title = "admin", Until = now.AddMinutes(2) };
            Ok(Totp130.NextOk(p("http://192.168.1.20:5999/"), "http://192.168.1.20:5999/#/2fa", now), "1.30 2FA next: a device on your network, plain http, the exact address and port");
            Ok(!Totp130.NextOk(p("http://192.168.1.20:5999/"), "http://192.168.1.20:8080/", now), "1.30 2FA next: never another port of the same device");
            Ok(!Totp130.NextOk(p("http://192.168.1.20:5999/"), "http://192.168.1.21:5999/", now), "1.30 2FA next: never another device");
            Ok(!Totp130.NextOk(p("https://192.168.1.20:5443/"), "http://192.168.1.20:5443/", now), "1.30 2FA next: never https -> http");
            Ok(Totp130.NextOk(p("https://alice.ug.link/"), "https://alice.ug.link/2fa", now) && !Totp130.NextOk(p("https://alice.ug.link/"), "https://bob.ug.link/2fa", now), "1.30 2FA next: a UGREEN link name - only the same one (alice is not bob)");
            Ok(!Totp130.NextOk(p("http://shop.zq.example/"), "http://shop.zq.example/2fa", now), "1.30 2FA next: never on a public http page");
            Ok(!KeysFill.TotpNextOk(p("http://shop.zq.example/"), "http://login.shop.zq.example/2fa", now), "1.30 2FA next: the old rule now says the same (public http never)");
            Ok(Totp130.NextOk(p("https://shop.zq.example/"), "https://verify.zq.example/2fa", now), "1.30 2FA next: public https - the same site as before");
            Ok(!Totp130.NextOk(p("http://192.168.1.20:5999/"), "http://192.168.1.20:5999/", now.AddMinutes(3)), "1.30 2FA next: not after 2 minutes");
            Ok(!Totp130.NextOk(null, "http://192.168.1.20:5999/", now), "1.30 2FA next: nothing waiting");
        }
        static void Steps()
        {
            int w;
            Eq(Totp130.Step(new Dictionary<string, object> { { "ok", true }, { "totp", "123456" }, { "left", 21 } }, out w), "fill", "1.30 Keys' answer: a code with time left - fill");
            Eq(Totp130.Step(new Dictionary<string, object> { { "ok", true }, { "totp", "123456" }, { "left", 3 } }, out w), "wait", "1.30 Keys' answer: under 5 seconds left - wait for the next code");
            Eq(w, 3600, "1.30 Keys' answer: ... until the next one (3.6 s)");
            Eq(Totp130.Step(new Dictionary<string, object> { { "ok", true }, { "totp", "123456" } }, out w), "fill", "1.30 Keys' answer: an older Keys (no \"left\") - fill");
            Eq(Totp130.Step(new Dictionary<string, object> { { "ok", false }, { "needAllow", true }, { "origin", "http://nas.local:5999" } }, out w), "allow", "1.30 Keys' answer: needAllow - Keys asks you first");
            Eq(Totp130.Step(new Dictionary<string, object> { { "ok", false }, { "suggest", true } }, out w), "suggest", "1.30 Keys' answer: Fill 2FA codes automatically off - one-click suggestion");
            Eq(Totp130.Step(new Dictionary<string, object> { { "ok", false }, { "msg", "Not the same site" } }, out w), "no", "1.30 Keys' answer: no");
            Eq(Totp130.Step(new Dictionary<string, object> { { "ok", true }, { "totp", "" } }, out w), "no", "1.30 Keys' answer: no code - nothing");
            Eq(Totp130.Step(null, out w), "no", "1.30 Keys' answer: no answer - nothing");
        }
        static void Message()
        {
            var m = KeysInline.Parse("{\"e\":\"otp\",\"n\":6}");
            Ok(m != null && m.E == "otp", "1.30 message: \"otp\" (a 2FA box appeared) is read");
            Ok(KeysInline.WhyNot(true, true, true, m, "https://play.example/", "https://play.example/") != null, "1.30 message: \"otp\" never opens a list");
            Ok(KeysInline.Parse("{\"e\":\"otpx\"}") == null, "1.30 message: other events are still dropped");
        }
        static void Script()
        {
            string js; using (var s = typeof(Program).Assembly.GetManifestResourceStream("HallowBrowser.keys-fill.js")) using (var r = new StreamReader(s)) js = r.ReadToEnd();
            var i = js.IndexOf("function otpWatch()", StringComparison.Ordinal);
            Ok(i > 0 && js.Contains("case 'otpwatch'"), "1.30 script: the 2FA watcher is there");
            var body = i > 0 ? js.Substring(i, Math.Min(1400, js.Length - i)) : "";
            Ok(body.Contains("MutationObserver") && body.Contains("attributes: true") && body.Contains("'style', 'class', 'hidden'"), "1.30 script: it sees boxes shown by script and by CSS (style / class / hidden)");
            Ok(body.Contains("{ e: 'otp', n: Math.min(n, 8) }") && !body.Contains(".value") && body.Contains(">= 1000"), "1.30 script: it sends only \"a 2FA box appeared\" and how many (never a value), at most once a second");
            Ok(js.Contains("function looksOtp(i)") && js.Contains("security.?code|digit.?code") && js.Contains("smallBox(x)"), "1.30 script: 2FA boxes as Hallow Keys 2.32's extension finds them (security code, split boxes without maxlength)");
        }
    }
}
