// Hallow Browser - the engine: Microsoft Edge WebView2 (the Evergreen runtime that comes with Windows 11 - Microsoft's, not ours).
// One environment for the whole browser (created once, at start), one profile (%LOCALAPPDATA%\HallowBrowser\Profile).
// The runtime is never downloaded by Hallow Browser: if it's missing, the browser says where to get it from Microsoft.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;

namespace HallowBrowser
{
    public static partial class Engine
    {
        public static CoreWebView2Environment Env;
        public static Task<CoreWebView2Environment> Starting;
        public static Task PrefsTask;   // 1.9: the first start writes the preference files in the background
        public static string RuntimeVersion;
        public static readonly Stopwatch Clock = Stopwatch.StartNew();   // since the process started (about)
        public static readonly Dictionary<string, double> Perf = new Dictionary<string, double>();
        public static void Mark(string what) { lock (Perf) if (!Perf.ContainsKey(what)) Perf[what] = SinceStart(); }
        public static double SinceStart() { try { return (DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds; } catch { return Clock.Elapsed.TotalMilliseconds; } }

        // the runtime's version, or null when it isn't installed (registry first - EdgeUpdate's client key - then the loader)
        public const string ClientKey = @"Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}";
        public static string FindRuntime()
        {
            foreach (var root in new[] { @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\", @"HKEY_LOCAL_MACHINE\SOFTWARE\", @"HKEY_CURRENT_USER\Software\" })
            {
                try { var v = Registry.GetValue(root + ClientKey, "pv", null) as string; if (!string.IsNullOrEmpty(v) && v != "0.0.0.0") return v; } catch { }
            }
            try { return CoreWebView2Environment.GetAvailableBrowserVersionString(); } catch { return null; }
        }
        public const string RuntimePage = "https://developer.microsoft.com/microsoft-edge/webview2/";

        public static string ExtraArgs(BrowserSettings s)
        {
            var a = new List<string>();
            // speed: a cap on renderer processes (Chromium keeps sites apart anyway - the cap is soft where isolation needs it)
            a.Add("--renderer-process-limit=8");
            // 1.3: the new tab page's made-up host never goes to DNS - answered "not found" at once. Without this every fresh view waited
            // for the network's DNS to give up on "newtab.hallow" (~2 s here) before showing the page, and the name went out to DNS
            var rules = "MAP " + Omni.NewTabHost + " ~NOTFOUND";
            if (BrowserSettings.HostRules != null) rules += ", " + BrowserSettings.HostRules.Replace("\"", "");
            a.Add("--host-resolver-rules=\"" + rules + "\"");
            if (BrowserSettings.Offscreen) { a.Add("--disable-features=CalculateNativeWinOcclusion"); a.Add("--disable-backgrounding-occluded-windows"); a.Add("--autoplay-policy=no-user-gesture-required"); }
            // 1.14.2: test runs are silent (off-screen test copies were heard while the user played): every test browser starts muted at
            // the audio output; HALLOW_BROWSER_MUTE=0 only for a deliberate audio check
            if (BrowserSettings.TestDir != null && Environment.GetEnvironmentVariable("HALLOW_BROWSER_MUTE") != "0") a.Add("--mute-audio");
            if (BrowserSettings.IgnoreCerts) a.Add("--ignore-certificate-errors");   // 1.4 tests only: the local stand-ins' self-signed certificates
            return string.Join(" ", a);
        }

        // Chromium keeps some choices only as profile preferences: third-party cookies (cookie_controls_mode) and Do Not Track.
        // They're written before the engine starts (the runtime reads them at start). A broken file is left alone.
        public static void WritePrefs(BrowserSettings s)
        {
            // 1.6: this window's browser profile (Default or a profile of its own) and its private profile
            WritePrefs(s, Path.Combine(BrowserSettings.EngineProfileFolder(BrowserSettings.WebViewProfile), "Preferences"));
            WritePrefs(s, Path.Combine(BrowserSettings.EngineProfileFolder(BrowserSettings.PrivateWebViewProfile), "Preferences"));   // 1.4: private windows' profile
            WriteSpellWords(s);   // 1.6: words you added to the dictionary
            WriteLocalState(BrowserSettings.IsDefaultProfile ? s : DefaultProfileSettings());   // secure DNS is engine-wide: the Default profile's choice
        }
        static void WritePrefs(BrowserSettings s, string f)
        {
            try
            {
                var js = new JavaScriptSerializer { MaxJsonLength = 64 * 1024 * 1024 };
                Dictionary<string, object> d;
                if (File.Exists(f))
                {
                    var text = File.ReadAllText(f);
                    if (PrefsMatch(text, s)) { PrefsSkipped++; return; }   // 1.32: already as wanted - not parsed, not written again (Prefs132.cs)
                    d = js.Deserialize<Dictionary<string, object>>(text); if (d == null) return;
                }
                else { Directory.CreateDirectory(Path.GetDirectoryName(f)); d = new Dictionary<string, object>(); }
                object p; var profile = d.TryGetValue("profile", out p) ? p as Dictionary<string, object> : null;
                if (profile == null) d["profile"] = profile = new Dictionary<string, object>();
                profile["cookie_controls_mode"] = s.BlockThirdPartyCookies ? 1 : 0;
                profile["block_third_party_cookies"] = s.BlockThirdPartyCookies;
                d["enable_do_not_track"] = s.DoNotTrack;
                var tmp = f + ".hallow.tmp";
                File.WriteAllText(tmp, js.Serialize(d), new UTF8Encoding(false));
                if (File.Exists(f)) File.Replace(tmp, f, null); else File.Move(tmp, f);
                PrefsWritten++;
            }
            catch { }
        }

        public static async Task<CoreWebView2Environment> Create(BrowserSettings s)
        {
            if (Env != null) return Env;
            Directory.CreateDirectory(BrowserSettings.ProfileDir);
            var pt = PrefsTask; PrefsTask = null;
            if (pt != null) { try { pt.Wait(); } catch { WritePrefs(s); } } else { WritePrefs(s); Mark("prefs-written"); }   // 1.9: usually done already, on another core
            SecureDnsApplied = s.SecureDns;
            var o = new CoreWebView2EnvironmentOptions(ExtraArgs(s));
            o.AreBrowserExtensionsEnabled = true;          // Hallow Shield
            o.EnableTrackingPrevention = true;
            try { o.ScrollBarStyle = CoreWebView2ScrollbarStyle.FluentOverlay; } catch { }
            var lang = SpellLanguage(); if (lang != null) o.Language = lang;   // 1.6: the spell check language (engine-wide, the same for every profile)
            Env = await CoreWebView2Environment.CreateAsync(null, BrowserSettings.ProfileDir, o);
            RuntimeVersion = Env.BrowserVersionString;
            var made = Env; made.BrowserProcessExited += (a, b) => { if (Env == made && (Program.Boosted || Program.Windows.Count == 0)) { Env = null; Starting = null; } };   // 1.6: startup boost starts it again
            Mark("environment");
            return Env;
        }

        // 1.4: secure DNS (DNS over HTTPS). Chromium keeps it in "Local State" (dns_over_https.mode / .templates), which the runtime
        // reads when it starts - tested with a local DoH stand-in: every lookup then goes to the provider (and nowhere else). A feature
        // flag in AdditionalBrowserArguments alone did nothing. "off" leaves the runtime's own default (the key is removed).
        public static string SecureDnsApplied;
        public static string DohTemplate(string provider)
        {
            if (provider == null || provider == "off") return null;
            if (BrowserSettings.DohTemplateTest != null) return BrowserSettings.DohTemplateTest;
            switch (provider)
            {
                case "cloudflare": return "https://chrome.cloudflare-dns.com/dns-query";
                case "quad9": return "https://dns.quad9.net/dns-query";
                case "google": return "https://dns.google/dns-query{?dns}";
            }
            return null;
        }
        public static string DnsName(string p) { return p == "cloudflare" ? "Cloudflare" : p == "quad9" ? "Quad9" : p == "google" ? "Google" : "Off"; }
        public static void WriteLocalState(BrowserSettings s)
        {
            var f = Path.Combine(BrowserSettings.ProfileDir, "EBWebView", "Local State");
            try
            {
                var json = LocalStateJson(File.Exists(f) ? File.ReadAllText(f) : null, DohTemplate(s.SecureDns));
                if (json == null) return;
                Directory.CreateDirectory(Path.GetDirectoryName(f));
                var tmp = f + ".hallow.tmp";
                File.WriteAllText(tmp, json, new UTF8Encoding(false));
                if (File.Exists(f)) File.Replace(tmp, f, null); else File.Move(tmp, f);
            }
            catch { }
        }
        // the new Local State text, or null when nothing changes (a broken file is left alone)
        public static string LocalStateJson(string existing, string template)
        {
            if (template == null && existing != null && existing.IndexOf("\"dns_over_https\"", StringComparison.Ordinal) < 0) return null;   // 1.32: nothing to take out - no parse
            var js = new JavaScriptSerializer { MaxJsonLength = 64 * 1024 * 1024 };
            Dictionary<string, object> d;
            if (existing != null) { try { d = js.Deserialize<Dictionary<string, object>>(existing); } catch { return null; } if (d == null) return null; }
            else d = new Dictionary<string, object>();
            if (template == null) { if (!d.ContainsKey("dns_over_https")) return null; d.Remove("dns_over_https"); }
            else
            {
                object cur; var c = d.TryGetValue("dns_over_https", out cur) ? cur as Dictionary<string, object> : null; object m, t;
                if (c != null && c.TryGetValue("mode", out m) && (m as string) == "secure" && c.TryGetValue("templates", out t) && (t as string) == template) return null;
                d["dns_over_https"] = new Dictionary<string, object> { { "mode", "secure" }, { "templates", template } };
            }
            return js.Serialize(d);
        }

        // the profile-wide choices (dark pages, tracking prevention, no built-in password saving: Hallow Keys does that)
        public static void ApplyProfile(CoreWebView2Profile p, BrowserSettings s)
        {
            try { p.PreferredColorScheme = PageScheme(s.PageColors, Look.IsLight); } catch { }
            try { p.PreferredTrackingPreventionLevel = s.StrictTracking ? CoreWebView2TrackingPreventionLevel.Strict : CoreWebView2TrackingPreventionLevel.Balanced; } catch { }
            try { p.IsPasswordAutosaveEnabled = false; p.IsGeneralAutofillEnabled = false; } catch { }
            try { p.DefaultDownloadFolderPath = Downloads(); } catch { }
        }
        // pages: "follow" = the browser's own look (1.1, the default), dark, light or "auto" (Windows' app mode, the engine decides)
        public static CoreWebView2PreferredColorScheme PageScheme(string pageColors, bool browserLight)
        {
            if (pageColors == "light") return CoreWebView2PreferredColorScheme.Light;
            if (pageColors == "auto") return CoreWebView2PreferredColorScheme.Auto;
            if (pageColors == "dark") return CoreWebView2PreferredColorScheme.Dark;
            return browserLight ? CoreWebView2PreferredColorScheme.Light : CoreWebView2PreferredColorScheme.Dark;
        }
        public static string Downloads()
        {
            if (BrowserSettings.TestDir != null) return Path.Combine(BrowserSettings.TestDir, "Downloads");   // tests never write to your Downloads
            try { var k = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders", "{374DE290-123F-4565-9164-39C4925E467B}", null) as string; if (!string.IsNullOrEmpty(k)) return Environment.ExpandEnvironmentVariables(k); } catch { }
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        }

        // ---- the new tab page: a local file (no network at all), shown through a virtual host
        public static string NewTabDir { get { return Path.Combine(BrowserSettings.LocalDir, "newtab"); } }
        public static void WriteNewTab(BrowserSettings s, string accent)
        {
            try
            {
                Directory.CreateDirectory(NewTabDir);
                var html = NewTabHtml(s, accent, Look.IsLight);   // 1.25: the page with your new tab settings (NewTabPage125.cs)
                var f = Path.Combine(NewTabDir, "index.html");
                if (!File.Exists(f) || File.ReadAllText(f) != html) File.WriteAllText(f, html, new UTF8Encoding(false));
                var ph = PrivateTabHtml(s.Search);   // 1.4: a private window's new tab page
                var pf = Path.Combine(NewTabDir, "private.html");
                if (!File.Exists(pf) || File.ReadAllText(pf) != ph) File.WriteAllText(pf, ph, new UTF8Encoding(false));
            }
            catch { }
        }
    }
}
