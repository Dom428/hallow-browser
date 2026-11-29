// Hallow Browser 1.24 - unit tests: "Scan QR code on this page" - the rules (https, the pinned origin, the switch), what the page's answer
// may hand to Hallow Keys (junk dropped), reading Keys' answers, the prompt's wording for one / several / no logins and a different key,
// the code view, and the page script's shape (top frame, its origin, https; nothing decoded in the page). No network, no browsers started.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Controls;

namespace HallowBrowser.Tests
{
    public static class V124
    {
        static void Ok(bool c, string what) { Run.Ok(c, what); }
        static void Eq(object a, object b, string what) { Run.Eq(a, b, what); }
        public static void All() { Rules(); Parts(); Answers(); Prompt(); ScriptShape(); Version(); }

        static void Rules()
        {
            const string o = "https://accounts.zqsite.example";
            Eq(KeysLink.WhyNotScan(o, "https://accounts.zqsite.example/settings/2fa", true), null, "1.24 scan rule: the pinned https origin, Keys on - go ahead");
            Ok((KeysLink.WhyNotScan("http://zqsite.example", "http://zqsite.example/2fa", true) ?? "").Contains("https"), "1.24 scan rule: never on http");
            Ok((KeysLink.WhyNotScan(o, "https://evil.example/2fa", true) ?? "").Contains("another site"), "1.24 scan rule: the page moved to another site - nothing");
            Ok(KeysLink.WhyNotScan(o, "https://accounts.zqsite.example:8443/2fa", true) != null, "1.24 scan rule: another port is another origin");
            Ok(KeysLink.WhyNotScan(o, "https://accounts.zqsite.example/2fa", false) != null, "1.24 scan rule: Hallow Keys autofill off in Settings - nothing");
            Ok(KeysLink.WhyNotScan(null, "https://accounts.zqsite.example/2fa", true) != null, "1.24 scan rule: nothing pinned (not a web page) - nothing");
        }
        static void Parts()
        {
            var parts = new Dictionary<string, object> {
                { "rects", new System.Collections.ArrayList { new System.Collections.ArrayList { 10, 20.5, 200, 200 }, "junk", new System.Collections.ArrayList { 1, 2, "x", 4 }, new System.Collections.ArrayList { 1, 2, 3 }, new System.Collections.ArrayList { 5m, 6, 70, 80 } } },
                { "images", new System.Collections.ArrayList { "data:image/png;base64,AAAA", "javascript:alert(1)", 42, "https://example.com/qr.png" } } };
            var c = KeysLink.Crops(parts);
            Ok(c.Count == 2 && c[0].SequenceEqual(new[] { 10, 20.5, 200, 200 }) && c[1][2] == 70, "1.24 page answer: only 4-number rectangles go to Keys");
            Ok(KeysLink.Pictures(parts).SequenceEqual(new[] { "data:image/png;base64,AAAA" }), "1.24 page answer: only data:image pictures go to Keys (no addresses, no script)");
            var many = new Dictionary<string, object> { { "rects", new System.Collections.ArrayList(Enumerable.Range(0, 30).Select(i => (object)new System.Collections.ArrayList { i, i, 50, 50 }).ToList()) }, { "images", new System.Collections.ArrayList(Enumerable.Range(0, 20).Select(i => (object)"data:image/png;base64,AA").ToList()) } };
            Ok(KeysLink.Crops(many).Count == 12 && KeysLink.Pictures(many).Count == 6, "1.24 page answer: at most 12 rectangles and 6 pictures");
            Ok(KeysLink.Crops(null).Count == 0 && KeysLink.Pictures(new Dictionary<string, object>()).Count == 0, "1.24 page answer: nothing -> nothing");
        }
        static void Answers()
        {
            var r = new Dictionary<string, object> { { "ok", true }, { "token", "0123456789abcdef0123456789abcdef" }, { "issuer", "ZQ Site" }, { "account", "zq@example.com" }, { "site", "zqsite.example" }, { "host", "accounts.zqsite.example" }, { "newTitle", "ZQ Site" },
                { "items", new System.Collections.ArrayList { new Dictionary<string, object> { { "id", "a" }, { "title", "ZQ Site" }, { "username", "zq@example.com" }, { "hasTotp", true }, { "same", false } } } } };
            var s = KeysLink.ParseScan(r, "https://accounts.zqsite.example/2fa");
            Ok(s.Token.Length == 32 && s.Issuer == "ZQ Site" && s.Items.Count == 1 && s.Items[0].HasTotp && !s.Items[0].Same && s.Origin == "https://accounts.zqsite.example", "1.24 Keys' scan answer is read (titles, usernames, a token - no key)");
            Eq(KeysLink.Spaced("492039"), "492 039", "1.24 the code is shown in two groups (6 digits)");
            Eq(KeysLink.Spaced("12345678"), "1234 5678", "1.24 ... and 8 digits");
            Eq(KeysLink.WhyNot(new Dictionary<string, object> { { "ok", false }, { "locked", true } }, "2FA code").Replace("unlock it and try again", "unlock it, then scan again"), "Hallow Keys is locked - unlock it, then scan again.", "1.24 Keys locked: says to unlock first");
            Eq(KeysLink.WhyNot(new Dictionary<string, object> { { "ok", false }, { "noCode", true }, { "msg", "No QR code found on this page. Scroll so the whole QR code shows, then try again" } }, "2FA code"), "No QR code found on this page. Scroll so the whole QR code shows, then try again.", "1.24 nothing found: Keys' own words");
        }
        static List<string> Lines(StackPanel sp)
        {
            var o = new List<string>();
            foreach (var c in sp.Children)
            {
                var tb = c as TextBlock; var b = c as Button; var inner = c as StackPanel;
                if (tb != null) o.Add(tb.Text);
                else if (b != null && b.Content is Grid) o.Add((b.Tag as string) + "|" + string.Join(" / ", ((Grid)b.Content).Children.OfType<StackPanel>().SelectMany(x => x.Children.OfType<TextBlock>()).Select(t => t.Text)));
                else if (b != null) o.Add("btn:" + b.Content);
                else if (inner != null) foreach (var wp in inner.Children.OfType<WrapPanel>()) foreach (var bb in wp.Children.OfType<Button>()) o.Add("btn:" + bb.Content);
            }
            return o;
        }
        static void Prompt()
        {
            if (System.Windows.Application.Current == null) { Ok(false, "1.24 prompt: no theme loaded"); return; }
            Func<List<KeysScanItem>, KeysScan> scan = items => new KeysScan { Token = "x", Issuer = "ZQ Site", Account = "player.one@example.com", Site = "zqsite.example", Host = "accounts.zqsite.example", NewTitle = "ZQ Site", Items = items };
            var one = Lines(Panels.ScanPrompt(null, scan(new List<KeysScanItem> { new KeysScanItem { Id = "a", Title = "ZQ Site", Username = "player.one@example.com" } }), "a"));
            Ok(one[0] == "Add 2FA to ZQ Site?" && one.Contains("Found a 2FA setup code for ZQ Site · player.one@example.com.") && one.Contains("on|ZQ Site / player.one@example.com") && one.Contains("btn:Add 2FA") && one.Contains("btn:Not now") && one.Contains("btn:Save as a new login instead"), "1.24 prompt, one login: \"Add 2FA to ZQ Site?\", Add 2FA / Not now, or a new login: " + string.Join(" | ", one));
            var many = Lines(Panels.ScanPrompt(null, scan(new List<KeysScanItem> { new KeysScanItem { Id = "a", Title = "ZQ Site", Username = "u1", HasTotp = true }, new KeysScanItem { Id = "b", Title = "ZQ Work", Username = "u2" } }), "a"));
            Ok(many[0] == "Which login is this 2FA code for?" && many.Contains("on|ZQ Site / u1") && many.Contains("off|ZQ Work / u2") && many.Contains("off|New login: ZQ Site / player.one@example.com"), "1.24 prompt, several logins: pick one (the first is picked) or a new login: " + string.Join(" | ", many));
            Ok(many.Any(l => l.Contains("already has a different 2FA key") && l.Contains("Old 2FA key")) && many.Contains("btn:Replace 2FA key"), "1.24 prompt: a different key already there - says the old one is kept, the button says Replace");
            var none = Lines(Panels.ScanPrompt(null, scan(new List<KeysScanItem>()), "new"));
            Ok(none[0] == "No login for zqsite.example yet" && none.Contains("on|New login: ZQ Site / player.one@example.com") && none.Contains("btn:Save login with 2FA"), "1.24 prompt, no login: a new login for the site: " + string.Join(" | ", none));
            var same = Lines(Panels.ScanPrompt(null, scan(new List<KeysScanItem> { new KeysScanItem { Id = "a", Title = "ZQ Site", Username = "u", HasTotp = true, Same = true } }), "a"));
            Ok(same.Contains("This login already has this 2FA key.") && same.Contains("btn:Show the code"), "1.24 prompt: the same key again - Show the code");
            Ok(one.Any(l => l.Contains("the browser never sees the key")), "1.24 prompt: says Keys read it and the browser never sees the key");
            var done = Panels.ScanDone(null, new KeysScanDone { Id = "a", Title = "ZQ Site", State = "added", Code = "492039", Left = 21 });
            var dl = Lines(done);
            Ok(dl[0] == "2FA added to ZQ Site" && dl.Contains("492 039") && dl.Contains("New code in 21 s") && dl.Contains("btn:Fill it") && dl.Contains("btn:Copy") && dl.Contains("btn:Done"), "1.24 after saving: the code to type, Fill it / Copy / Done: " + string.Join(" | ", dl));
            Panels.ScanDoneRefresh(done, new KeysScanDone { Code = "123456", Left = 30 });
            Ok(Lines(done).Contains("123 456") && Lines(done).Contains("New code in 30 s"), "1.24 the code refreshes in place");
        }
        static string Src() { foreach (var d in new[] { Path.Combine("..", "src"), "src", Path.Combine("..", "..", "src") }) if (File.Exists(Path.Combine(d, "Keys124.cs"))) return d; return null; }
        static void ScriptShape()
        {
            var lib = KeysFill.Library;
            Ok(lib.Contains("case 'qr': out = secure ?") && lib.IndexOf("window.top !== window || location.origin !== HK_ORIGIN") < lib.IndexOf("case 'qr'"), "1.24 page script \"qr\": the top frame and the pinned origin are checked first, https only");
            Ok(!lib.Contains("otpauth") && !lib.Contains("jsQR"), "1.24 page script: nothing is decoded in the page (Hallow Keys reads the codes)");
            Ok(lib.Contains("qr: qrHint()"), "1.24 probe: a 2FA setup page with a QR-looking picture is noticed");
            var dir = Src(); if (dir == null) { Ok(false, "1.24 source folder not found"); return; }
            var src = File.ReadAllText(Path.Combine(dir, "Keys124.cs"));
            Ok(src.Contains("CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png") && !src.Contains("CopyFromScreen"), "1.24 the picture is the tab's own (CapturePreview), never the screen");
            Ok(!System.Text.RegularExpressions.Regex.IsMatch(src, @"Log\(|TestLog\(|File\.Write|AppendAllText"), "1.24 nothing about a scan is logged or written");
            Ok(!System.Text.RegularExpressions.Regex.IsMatch(src, "\"#[0-9A-Fa-f]{6}\""), "1.24 the prompt uses theme brushes only (light and dark)");
        }
        static void Version() { Ok(new System.Version(Program.Version) >= new System.Version(1, 24), "1.24 version (or later)"); }
    }
}
