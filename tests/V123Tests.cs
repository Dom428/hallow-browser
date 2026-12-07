// Hallow Browser 1.23 - unit tests: the rules for 2FA codes, cards, contact info and Instant login from Hallow Keys (what may be filled,
// where and when), the page script's shape (top frame and origin first; values only in the call), Keys' "not allowed" answers, the chip
// message, and the look sweep: every icon name used in the source exists in the icon map, and every TextBox / PasswordBox / ComboBox gets
// a themed style. No network, no browsers started.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace HallowBrowser.Tests
{
    public static class V123
    {
        static void Ok(bool c, string what) { Run.Ok(c, what); }
        static void Eq(object a, object b, string what) { Run.Eq(a, b, what); }
        public static void All() { Rules(); ScriptShape(); KeysAnswers(); Chips(); IconNames(); FieldStyles(); Version(); }

        static void Rules()
        {
            const string o = "https://shop.example";
            Eq(KeysFill.WhyNotCard(true, o, "https://shop.example/checkout", true), null, "1.23 card rule: a click, the pinned https origin - go ahead");
            Ok(KeysFill.WhyNotCard(true, "http://shop.example", "http://shop.example/checkout", true).Contains("https"), "1.23 card rule: never on http");
            Ok(KeysFill.WhyNotCard(false, o, "https://shop.example/checkout", true) != null, "1.23 card rule: never without the click");
            Ok(KeysFill.WhyNotCard(true, o, "https://evil.example/checkout", true).Contains("another site"), "1.23 card rule: the page moved to another site - nothing");
            Ok(KeysFill.WhyNotCard(true, o, "https://shop.example/checkout", false) != null, "1.23 card rule: Hallow Keys autofill off in Settings - nothing");
            Ok(KeysFill.WhyNotCard(true, o, "https://shop.example:8443/checkout", true) != null, "1.23 card rule: another port is another origin");
            Ok(KeysFill.InstantOk(true, o, "https://shop.example/login"), "1.23 Instant login: Keys said submit, the pinned https origin");
            Ok(!KeysFill.InstantOk(false, o, "https://shop.example/login"), "1.23 Instant login: never without Keys saying so");
            Ok(!KeysFill.InstantOk(true, "http://shop.example", "http://shop.example/login"), "1.23 Instant login: never on http");
            Ok(!KeysFill.InstantOk(true, o, "https://other.example/login"), "1.23 Instant login: never after the page moved to another origin");
            var now = new DateTime(2026, 11, 29, 12, 0, 0);
            var p = new TotpNext { Id = "x", Url = "https://login.shop.example/signin", Title = "me", Until = now.AddSeconds(KeysFill.TotpSeconds) };
            Ok(KeysFill.TotpNextOk(p, "https://verify.shop.example/2fa", now.AddSeconds(30)), "1.23 2FA after a login: the next page on the same site (another subdomain of shop.example)");
            Ok(!KeysFill.TotpNextOk(p, "https://verify.shop.example/2fa", now.AddSeconds(121)), "1.23 2FA after a login: not after 2 minutes");
            Ok(!KeysFill.TotpNextOk(p, "https://shop-example.evil/2fa", now.AddSeconds(5)), "1.23 2FA after a login: never another site");
            Ok(!KeysFill.TotpNextOk(p, "http://login.shop.example/2fa", now.AddSeconds(5)), "1.23 2FA after a login: never https -> http");
            Ok(!KeysFill.TotpNextOk(null, "https://login.shop.example/2fa", now), "1.23 2FA after a login: nothing waiting, nothing filled");   // 1.30: public http never (V130Tests)
            Eq(KeysFill.TotpSeconds, 120, "1.23 2FA after a login: the window is 2 minutes (like the Keys extension)");
            Eq(KeysFill.Registrable("accounts.shop.example"), "shop.example", "1.23 registrable domain: accounts.shop.example -> shop.example");
            Eq(KeysFill.Registrable("www.bbc.co.uk"), "bbc.co.uk", "1.23 registrable domain: co.uk is a public suffix");
            Eq(KeysFill.Registrable("127.0.0.1"), "127.0.0.1", "1.23 registrable domain: an IP address is itself");
            Ok(KeysFill.IsHttps("https://a.example/") && !KeysFill.IsHttps("http://a.example/") && !KeysFill.IsHttps("hallow://settings") && !KeysFill.IsHttps(null), "1.23 https check");
        }
        static void ScriptShape()
        {
            var s = KeysFill.Script("https://shop.example", "probe", null);
            Ok(s.StartsWith("// Hallow Browser 1.23") || s.Contains("(function (HK_ORIGIN, HK_ACTION, HK_DATA)"), "1.23 page script: one function of (origin, action, data)");
            Ok(s.EndsWith("(\"https://shop.example\",\"probe\",{})"), "1.23 page script: applied to the pinned origin and the action, nothing else (probe has no values)");
            var lib = KeysFill.Library;
            var first = lib.IndexOf("window.top !== window || location.origin !== HK_ORIGIN", StringComparison.Ordinal);
            Ok(first > 0 && first < lib.IndexOf("function visible", StringComparison.Ordinal), "1.23 page script: the top frame and the origin are checked before anything else");
            Ok(lib.Contains("case 'card': out = secure ?") && lib.Contains("case 'identity': out = secure ?"), "1.23 page script: cards and contact info only on https pages");
            Ok(lib.Contains("pw.length !== 1") && lib.Contains("if (!secure) return false;"), "1.23 page script: Instant login only with exactly one visible password box, on https");
            Ok(lib.Contains("HK_DATA = null;"), "1.23 page script: the values are dropped after the call");
            Ok(!lib.Contains("localStorage") && !lib.Contains("sessionStorage") && !lib.Contains("fetch(") && !lib.Contains("XMLHttpRequest"), "1.23 page script: nothing is stored or sent from the page");
            Ok(lib.Contains("if (!e.isTrusted) return;") && lib.Contains("attachShadow({ mode: 'closed' })"), "1.23 chip: in a closed shadow root, only a real click counts");
            var evil = KeysFill.Script("https://a.example\");alert(1);(\"", "card", new Dictionary<string, object> { { "number", "4111\"</script>" } });
            Ok(!evil.Contains("\");alert(1);(\"") && evil.Contains("\\\"") , "1.23 page script: origin and values are JSON-encoded (no way out of the string)");
            var parsed = KeysFill.Parse("\"{\\\"r\\\":\\\"ok\\\",\\\"filled\\\":3,\\\"needCvc\\\":true}\"");
            Ok(KeysFill.Int(parsed, "filled") == 3 && KeysFill.Flag(parsed, "needCvc") && KeysFill.Str(parsed, "r") == "ok", "1.23 page script: the answer is read back (ExecuteScriptAsync's JSON string)");
            Ok(KeysFill.Parse(null).Count == 0 && KeysFill.Parse("not json").Count == 0, "1.23 page script: no answer -> nothing");
        }
        static void KeysAnswers()
        {
            Eq(KeysLink.WhyNot(null, "Card"), "Hallow Keys didn't answer.", "1.23 Keys' answer: none");
            Eq(KeysLink.WhyNot(new Dictionary<string, object> { { "ok", false }, { "locked", true } }, "Card"), "Hallow Keys is locked - unlock it and try again.", "1.23 Keys' answer: locked");
            Eq(KeysLink.WhyNot(new Dictionary<string, object> { { "ok", false }, { "off", true }, { "msg", "Card autofill is off in Hallow Keys (Autofill and autosave)" } }, "Card"), "Card autofill is off in Hallow Keys (Autofill and autosave).", "1.23 Keys' answer: its own switch is off - its reason, said plainly");
            Eq(KeysLink.WhyNot(new Dictionary<string, object> { { "ok", false }, { "off", true } }, "Contact info"), "Contact info autofill is off in Hallow Keys.", "1.23 Keys' answer: off without a reason");
            Eq(KeysLink.WhyNot(new Dictionary<string, object> { { "ok", false }, { "msg", "Not the same site" } }, "2FA code"), "Not the same site.", "1.23 Keys' answer: its message");
        }
        static void Chips()
        {
            var now = DateTime.Now;
            Ok(KeysFill.ChipOk("card", "https://shop.example/checkout", "https://shop.example/checkout#x", DateTime.MinValue, now), "1.23 chip: a card chip from the tab's own https origin");
            Ok(KeysFill.ChipOk("identity", "https://shop.example/a", "https://shop.example/b", DateTime.MinValue, now), "1.23 chip: a contact chip");
            Ok(!KeysFill.ChipOk("password", "https://shop.example/a", "https://shop.example/a", DateTime.MinValue, now), "1.23 chip: other kinds are ignored");
            Ok(!KeysFill.ChipOk("card", "https://evil.example/a", "https://shop.example/a", DateTime.MinValue, now), "1.23 chip: another origin is ignored");
            Ok(!KeysFill.ChipOk("card", "http://shop.example/a", "http://shop.example/a", DateTime.MinValue, now), "1.23 chip: never on http");
            Ok(!KeysFill.ChipOk("card", "https://shop.example/a", "https://shop.example/a", now.AddMilliseconds(-300), now), "1.23 chip: at most once a second");
        }
        static string Src() { foreach (var d in new[] { Path.Combine("..", "src"), "src", Path.Combine("..", "..", "src") }) if (File.Exists(Path.Combine(d, "Keys123.cs"))) return d; return null; }
        static void IconNames()
        {
            var dir = Src(); if (dir == null) { Ok(false, "1.23 icon sweep: the source folder wasn't found"); return; }
            var used = new Dictionary<string, string>();
            var patterns = new[] {
                new Regex(@"\b(?:Icon|MenuRow|Tool|Icons\.Get|IconText|PageHead|PageAction|NativeButton|row)\(\s*""([a-z0-9]+(?:-[a-z0-9]+)*)"""),
                new Regex(@"\bIcon\s*=\s*""([a-z0-9]+(?:-[a-z0-9]+)*)"""),
                new Regex(@",\s*(?:true|false)\s*,\s*""([a-z][a-z0-9]*(?:-[a-z0-9]+)*)""(?:\s*[,)])"),
                new Regex(@"\b(?:Icon|Icons\.Get)\([^;()]*\?\s*""([a-z0-9-]+)""\s*:\s*""([a-z0-9-]+)""") };
            foreach (var f in Directory.GetFiles(dir, "*.cs"))
            {
                if (Path.GetFileName(f).StartsWith("Icons") || Path.GetFileName(f).StartsWith("TestHooks")) continue;
                var text = File.ReadAllText(f);
                foreach (var re in patterns) foreach (Match m in re.Matches(text))
                    for (int g = 1; g < m.Groups.Count; g++) if (m.Groups[g].Success && !used.ContainsKey(m.Groups[g].Value)) used[m.Groups[g].Value] = Path.GetFileName(f);
            }
            var missing = used.Where(kv => !Icons.Has(kv.Key)).Select(kv => kv.Key + " (" + kv.Value + ")").ToList();
            Ok(used.Count > 60 && missing.Count == 0, "1.23 icon sweep: every icon name used in the source is in the icon map (" + used.Count + " names" + (missing.Count > 0 ? "; missing: " + string.Join(", ", missing) : "") + ")");
            Ok(Icons.Has("credit-card") && Icons.Has("address-card") && Icons.Get("credit-card") != null && Icons.Has("arrows-rotate") && !Icons.Has("rotate"), "1.23 icons: credit-card and address-card are there; \"Check for updates now\" uses arrows-rotate");
        }
        static void FieldStyles()
        {
            var dir = Src(); if (dir == null) { Ok(false, "1.23 field sweep: the source folder wasn't found"); return; }
            var bad = new List<string>(); int n = 0;
            var re = new Regex(@"new (TextBox|PasswordBox|ComboBox)\s*(\{[^}]*\}|\(\))?");
            foreach (var f in Directory.GetFiles(dir, "*.cs"))
            {
                var text = File.ReadAllText(f);
                foreach (Match m in re.Matches(text))
                {
                    n++;
                    var init = m.Groups[2].Value;
                    var after = text.Substring(m.Index, Math.Min(400, text.Length - m.Index));
                    bool styled = init.Contains("Style = Ui.S(\"Field\")") || init.Contains("Style = Ui.S(\"Address\")") || init.Contains("Style = Ui.S(\"PasswordField\")") || Regex.IsMatch(after, @"\.Style\s*=\s*Ui\.S\(""(Field|PasswordField|Address)""\)");
                    bool selectableText = init.Contains("IsReadOnly = true") && init.Contains("Transparent") && init.Contains("BorderThickness = new Thickness(0)");   // read-only text you can select (a chat answer), drawn as text
                    if (!styled && !selectableText) bad.Add(Path.GetFileName(f) + ":" + (text.Substring(0, m.Index).Count(c => c == '\n') + 1));
                }
            }
            Ok(n >= 20 && bad.Count == 0, "1.23 field sweep: every TextBox / PasswordBox / ComboBox gets the themed style (" + n + " found" + (bad.Count > 0 ? "; unstyled: " + string.Join(", ", bad) : "") + ")");
            var theme = File.ReadAllText(Path.Combine(dir, "Theme.xaml"));
            Ok(theme.Contains("x:Key=\"PasswordField\" TargetType=\"PasswordBox\"") && theme.Contains("Text=\"{TemplateBinding Tag}\""), "1.23 theme: a PasswordField style, and Field shows its Tag as a placeholder");
            var store = File.ReadAllText(Path.Combine(dir, "Store116.cs"));
            Ok(store.Contains("Tag = \"Paste a store link or extension ID\"") && store.Contains("Quiet.More(\"What works and what doesn't\""), "1.23 Extensions page: the store box has the field style and placeholder; the details are behind \"What works and what doesn't\"");
        }
        static void Version() { Ok(new System.Version(Program.Version) >= new System.Version(1, 23), "1.23 version (or later)"); }
    }
}
