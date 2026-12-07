// Hallow Browser 1.30 - integration test "v130": the REAL pair - the real browser (off-screen, test mode) against the REAL Hallow Keys 2.32
// (a copy of its built exe: HALLOW_BROWSER_TEST_KEYSEXE, else ..\HallowKeys\package\HallowKeys.exe) in Keys' own test mode, with a MADE-UP
// vault (tests\keys-standin\PairVault130.cs). Local stand-in pages, nothing on the internet:
//  - https://play.example.com - a sign-in page whose 2FA step appears in place (no new page, one-time-code box), with its own favicon;
//  - http://nas.lan:<port> - a UGREEN-NAS-like web UI (UGOS Pro style): user name and password, then "Two-step verification" shown by
//    script in the same page with six small digit boxes WITHOUT maxlength - a device on your own network, plain http;
//  - the same UI on another port of nas.lan (no login there) and on http://shop.example.net (a PUBLIC http address).
// Checks: the list's icons (Keys' logo for a site the browser has no logo for, the browser's own logo first, the page's favicon); the
// NAS: the 2FA code goes into the six boxes on the step that appears later, after Keys asked once "Allow on this local device" (the
// test answers yes through Keys' test switch), not asked again; never on another port, never on the public http page; the https
// in-place step; "Fill 2FA codes automatically" off in Keys -> a toast with "Fill 2FA code" (pressed: filled); "Open and fill" from
// Keys fills the next sign-in page once. With HALLOW_BROWSER_TEST_KEYSEXE_OLD (Hallow Keys 2.31): the list and the https 2FA step
// still work, rows show letters / the browser's logos (no icons from an older Keys).
// The real Hallow Keys, its vault, %APPDATA%\HallowKeys, its pipes, the real clipboard and the real NAS are never used; only the
// processes this test started are stopped. Passwords and 2FA keys are made up; codes are compared in memory and never printed.
//   BrowserTests.exe --integration <HallowBrowser.exe> <work folder> v130
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Media;

namespace HallowBrowser.Tests
{
    public static class Integration130
    {
        static readonly JavaScriptSerializer js = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 };
        static int pass, fail;
        static void Ok(bool c, string what) { if (c) pass++; else fail++; Console.WriteLine((c ? "ok   " : "FAIL ") + what); }
        static void Info(string what) { Console.WriteLine("INFO " + what); }
        static string Cmd(string line, int ms = 45000) { return Family.Send("Browser", line, ms); }
        static string Val(string reply) { return reply != null && reply.StartsWith("ok ") ? reply.Substring(3) : null; }
        static T Wait<T>(Func<T> f, Func<T, bool> good, int ms) { var sw = Stopwatch.StartNew(); T v = f(); while (!good(v) && sw.ElapsedMilliseconds < ms) { Thread.Sleep(200); v = f(); } return v; }
        static List<Dictionary<string, object>> Tabs() { var v = Val(Cmd("test-tabs")); try { return v == null ? new List<Dictionary<string, object>>() : js.Deserialize<List<Dictionary<string, object>>>(v); } catch { return new List<Dictionary<string, object>>(); } }
        static string Eval(int tab, string expr) { var v = Val(Cmd("test-v-weval 0 " + tab + " " + expr)); try { var o = v == null ? null : js.Deserialize<object>(v); return o is string ? (string)o : o == null ? null : js.Serialize(o); } catch { return v; } }
        static int Open(string url) { Cmd("test-activate " + (Tabs().Count - 1)); var r = Val(Cmd("test-new " + url)); int i; if (!int.TryParse(r, out i)) return -1; Wait(Tabs, t => i < t.Count && (bool)t[i]["ready"], 15000); Thread.Sleep(900); return i; }
        static void Go(int tab, string url) { Cmd("test-activate " + tab); Cmd("test-nav " + tab + " " + url); Thread.Sleep(300); Wait(Tabs, t => tab < t.Count && (bool)t[tab]["ready"], 15000); Thread.Sleep(900); }
        static Dictionary<string, object> J(string reply) { try { return js.Deserialize<Dictionary<string, object>>(Val(reply) ?? "{}"); } catch { return new Dictionary<string, object>(); } }
        static Dictionary<string, object> K30() { return J(Cmd("test-k130-state")); }
        static Dictionary<string, object> K12() { return J(Cmd("test-k1292-state")); }
        static Dictionary<string, object> K6() { return J(Cmd("test-k6-state")); }
        static List<string> L(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o is System.Collections.ArrayList ? ((System.Collections.ArrayList)o).Cast<object>().Select(x => x == null ? "" : x.ToString()).ToList() : new List<string>(); }
        static string S(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o != null ? o.ToString() : ""; }
        static int I(Dictionary<string, object> d, string k) { int n; return int.TryParse(S(d, k), out n) ? n : -99; }
        static bool B(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o is bool && (bool)o; }

        const string Pw = "Made-up Test Master 130!", Key = "JBSWY3DPEHPK3PXP";
        const string U1 = "player@example.test", P1 = "made-up-Play-130", UN = "admin", PN = "made-up-Nas-130", US = "shop.player@example.test", PS = "made-up-Shop-130";
        static string keysCopy, run;
        static List<Process> KeysProcs()
        {
            var l = new List<Process>();
            foreach (var p in Process.GetProcessesByName("HallowKeys")) { try { if (string.Equals(p.MainModule.FileName, keysCopy, StringComparison.OrdinalIgnoreCase)) l.Add(p); } catch { } }
            return l;
        }
        static void StopKeys() { foreach (var p in KeysProcs()) { try { p.Kill(); p.WaitForExit(5000); } catch { } } }
        static void KeysEnv(ProcessStartInfo p, bool unlock)
        {
            foreach (var k in p.EnvironmentVariables.Keys.Cast<string>().Where(k => k.StartsWith("HALLOW_", StringComparison.OrdinalIgnoreCase) || k.StartsWith("HK130_", StringComparison.OrdinalIgnoreCase)).ToList()) p.EnvironmentVariables.Remove(k);
            p.EnvironmentVariables["HALLOW_KEYS_TESTDIR"] = run;
            p.EnvironmentVariables["HALLOW_KEYS_TEST_NOSHOW"] = "1";
            p.EnvironmentVariables["HALLOW_KEYS_TEST_ALLOWLOCAL"] = "yes";   // Keys 2.32's "Allow on this local device" question, answered by the test (nothing shown)
            if (unlock) p.EnvironmentVariables["HALLOW_KEYS_TEST_UNLOCK"] = Pw;
        }
        static Dictionary<string, object> KeysAsk(Dictionary<string, object> q)
        {
            try
            {
                var secret = File.ReadAllText(Path.Combine(run, "HallowKeys", "session.key")).Trim();
                using (var c = new System.IO.Pipes.NamedPipeClientStream(".", "HallowKeys.Native." + Environment.UserName + ".test", System.IO.Pipes.PipeDirection.InOut))
                {
                    c.Connect(1000);
                    var b = Encoding.UTF8.GetBytes(secret + " " + js.Serialize(q) + "\n"); c.Write(b, 0, b.Length); c.Flush();
                    var t = new StreamReader(c).ReadLineAsync(); if (!t.Wait(5000) || t.Result == null) return null;
                    return js.Deserialize<Dictionary<string, object>>(t.Result);
                }
            }
            catch { return null; }
        }
        // Keys' own developer test commands (its family pipe in test mode)
        static string KeysCmd(string line)
        {
            try
            {
                using (var c = new System.IO.Pipes.NamedPipeClientStream(".", "HallowFamily.Keys." + Environment.UserName + ".test", System.IO.Pipes.PipeDirection.InOut))
                {
                    c.Connect(1500);
                    var b = new UTF8Encoding(false).GetBytes(line + "\n"); c.Write(b, 0, b.Length); c.Flush();
                    var t = new StreamReader(c).ReadLineAsync(); if (!t.Wait(8000)) return null; return t.Result;
                }
            }
            catch { return null; }
        }
        static Dictionary<string, object> Q(params object[] kv) { var d = new Dictionary<string, object>(); for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1]; return d; }
        static string KeysAnswer() { var d = KeysAsk(Q("type", "status")); return d == null ? "off" : B(d, "locked") ? "locked" : B(d, "ok") ? "ready" : "no"; }
        static string TestLog() { try { var f = Path.Combine(run, "HallowKeys", "test-events.log"); return File.Exists(f) ? File.ReadAllText(f) : ""; } catch { return ""; } }
        static int Count(string s, string part) { int n = 0, i = 0; while ((i = s.IndexOf(part, i, StringComparison.Ordinal)) >= 0) { n++; i += part.Length; } return n; }
        static void StartKeys(string exe)
        {
            keysCopy = exe;
            var kp = new ProcessStartInfo(keysCopy, "--tray") { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(keysCopy) };
            KeysEnv(kp, true);
            using (var k = Process.Start(kp)) { try { k.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { } }
        }
        // RFC 6238 (30 s, 6 digits, SHA-1) for the made-up key - the codes around now
        static List<string> Codes(string b32)
        {
            var bits = new List<byte>(); int buf = 0, n = 0;
            foreach (var ch in b32.TrimEnd('=').ToUpperInvariant()) { buf = (buf << 5) | "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567".IndexOf(ch); n += 5; if (n >= 8) { bits.Add((byte)(buf >> (n - 8))); n -= 8; buf &= (1 << n) - 1; } }
            var l = new List<string>(); long now = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds / 30;
            for (long c = now - 2; c <= now + 1; c++)
            {
                var msg = BitConverter.GetBytes(c); if (BitConverter.IsLittleEndian) Array.Reverse(msg);
                using (var h = new System.Security.Cryptography.HMACSHA1(bits.ToArray()))
                {
                    var d = h.ComputeHash(msg); int o = d[d.Length - 1] & 15;
                    int v = ((d[o] & 0x7f) << 24) | (d[o + 1] << 16) | (d[o + 2] << 8) | d[o + 3];
                    l.Add((v % 1000000).ToString("D6"));
                }
            }
            return l;
        }

        // plain http stand-in (the NAS and the public http page)
        internal class Plain
        {
            public int Port; TcpListener l; volatile bool stop;
            public Func<string, string, byte[]> Route;
            public void Start() { l = new TcpListener(IPAddress.Loopback, 0); l.Start(); Port = ((IPEndPoint)l.LocalEndpoint).Port; new Thread(() => { while (!stop) { try { var c = l.AcceptTcpClient(); new Thread(() => Serve(c)) { IsBackground = true }.Start(); } catch { } } }) { IsBackground = true }.Start(); }
            public void Stop() { stop = true; try { l.Stop(); } catch { } }
            void Serve(TcpClient c)
            {
                try
                {
                    using (c) using (var ss = c.GetStream())
                    {
                        while (true)
                        {
                            var head = new List<byte>();
                            while (true) { int b = ss.ReadByte(); if (b < 0) return; head.Add((byte)b); int n = head.Count; if (n >= 4 && head[n - 4] == 13 && head[n - 3] == 10 && head[n - 2] == 13 && head[n - 1] == 10) break; if (n > 65536) return; }
                            var lines = Encoding.ASCII.GetString(head.ToArray()).Split(new[] { "\r\n" }, StringSplitOptions.None);
                            var parts = lines[0].Split(' '); string hostName = ""; int len = 0;
                            foreach (var ln in lines) { if (ln.StartsWith("Host:", StringComparison.OrdinalIgnoreCase)) hostName = ln.Substring(5).Trim().Split(':')[0].ToLowerInvariant(); if (ln.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) int.TryParse(ln.Substring(15).Trim(), out len); }
                            var body = new byte[len]; int got = 0; while (got < len) { int r = ss.Read(body, got, len - got); if (r <= 0) return; got += r; }
                            var res = Route(hostName, parts[1].Split('?')[0]);
                            var hb = Encoding.ASCII.GetBytes("HTTP/1.1 " + (res == null ? "404 Not Found" : "200 OK") + "\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: " + (res == null ? 0 : res.Length) + "\r\nCache-Control: no-store\r\n\r\n");
                            ss.Write(hb, 0, hb.Length); if (res != null) ss.Write(res, 0, res.Length); ss.Flush();
                        }
                    }
                }
                catch { }
            }
        }
        static byte[] Html(string title, string head, string body) { return Encoding.UTF8.GetBytes("<!doctype html><html><head><meta charset=utf-8><title>" + title + "</title>" + head + "<style>body{font-family:sans-serif;background:#202124;color:#eee}.hide{display:none}input{margin:4px}</style></head><body>" + body + "</body></html>"); }
        // a UGOS-Pro-like sign-in: the 2FA step is shown by script in the same page (style change), six small boxes without maxlength
        const string NasBody = "<h1>UGREEN NAS</h1><div id=login><input id=u name=username placeholder='Username' autocomplete=username><br><input id=p name=password type=password placeholder='Password'><br><button id=go type=button>Log In</button></div>" +
            "<div id=tfa style='display:none'><h2>Two-step verification</h2><p>Enter the 6-digit security code from your authenticator app</p><div class=otp>" + "<input class=d type=text inputmode=numeric style='width:40px'><input class=d type=text inputmode=numeric style='width:40px'><input class=d type=text inputmode=numeric style='width:40px'><input class=d type=text inputmode=numeric style='width:40px'><input class=d type=text inputmode=numeric style='width:40px'><input class=d type=text inputmode=numeric style='width:40px'>" + "</div><button type=button>Verify</button></div>" +
            "<script>document.getElementById('go').addEventListener('click',function(){setTimeout(function(){document.getElementById('login').style.display='none';document.getElementById('tfa').style.display='block';history.pushState({},'','/#/2fa');},400);});</script>";
        // an https sign-in whose 2FA step appears in place by a class change (one box, one-time-code)
        const string PlayBody = "<h1>Play</h1><div id=login><label for=u>Email</label><input id=u name=username autocomplete=username><label for=p>Password</label><input id=p name=password type=password autocomplete=current-password><button id=go type=button>Sign in</button></div>" +
            "<div id=tfa class=hide><label for=otp>Verification code</label><input id=otp name=code autocomplete=one-time-code inputmode=numeric></div>" +
            "<script>document.getElementById('go').addEventListener('click',function(){setTimeout(function(){document.getElementById('login').classList.add('hide');document.getElementById('tfa').classList.remove('hide');history.pushState({},'','/login.html#2fa');},400);});</script>";

        public static int Main(string exe, string dir)
        {
            exe = Path.GetFullPath(exe);
            run = Path.Combine(dir, "run"); Directory.CreateDirectory(run);
            Environment.SetEnvironmentVariable("HALLOW_BROWSER_TESTDIR", run);
            try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
            var repo = Path.GetDirectoryName(exe);
            var src = Environment.GetEnvironmentVariable("HALLOW_BROWSER_TEST_KEYSEXE");
            if (string.IsNullOrEmpty(src)) src = Path.Combine(Path.GetDirectoryName(repo), "HallowKeys", "package", "HallowKeys.exe");
            if (!File.Exists(src) || src.IndexOf(@"\Programs\Hallow Keys\", StringComparison.OrdinalIgnoreCase) >= 0) { Info("skipped: needs Hallow Keys' built exe (not the installed one): " + src); Console.WriteLine("INTEGRATION v130: SKIPPED"); return 0; }
            var kdir = Path.Combine(dir, "keys"); Directory.CreateDirectory(kdir);
            var newKeys = Path.Combine(kdir, "HallowKeys.exe");
            for (int i = 0; ; i++) { try { File.Copy(src, newKeys, true); break; } catch (IOException) { if (i > 20) throw; Thread.Sleep(500); } }
            var kv = FileVersionInfo.GetVersionInfo(newKeys).FileVersion; Info("Hallow Keys under test: " + kv);
            if (new System.Version(kv) < new System.Version("2.32.0.0")) { Info("skipped: needs Hallow Keys 2.32 or later"); Console.WriteLine("INTEGRATION v130: SKIPPED"); return 0; }
            string oldKeys = null; var oldSrc = Environment.GetEnvironmentVariable("HALLOW_BROWSER_TEST_KEYSEXE_OLD");
            if (!string.IsNullOrEmpty(oldSrc) && File.Exists(oldSrc) && oldSrc.IndexOf(@"\Programs\Hallow Keys\", StringComparison.OrdinalIgnoreCase) < 0)
            { var od = Path.Combine(dir, "keys-old"); Directory.CreateDirectory(od); oldKeys = Path.Combine(od, "HallowKeys.exe"); File.Copy(oldSrc, oldKeys, true); Info("older Hallow Keys too: " + FileVersionInfo.GetVersionInfo(oldKeys).FileVersion); }
            var fw = Path.Combine(Environment.GetEnvironmentVariable("WINDIR"), @"Microsoft.NET\Framework64\v4.0.30319");
            var maker = Path.Combine(kdir, "pairvault130.exe");
            var csc = new ProcessStartInfo(Path.Combine(fw, "csc.exe"), "/nologo /target:exe \"/out:" + maker + "\" \"/reference:" + newKeys + "\" \"/reference:" + Path.Combine(fw, "System.Core.dll") + "\" \"/reference:" + Path.Combine(fw, "System.Runtime.Serialization.dll") + "\" \"" + Path.Combine(repo, "tests", "keys-standin", "PairVault130.cs") + "\"")
                { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
            using (var c = Process.Start(csc)) { var o = c.StandardOutput.ReadToEnd(); c.WaitForExit(); if (c.ExitCode != 0) { Ok(false, "the vault maker didn't build: " + o.Trim()); Console.WriteLine("1 FAILED"); return 1; } }
            var fav = "data:image/png;base64," + Convert.ToBase64String(V130.Png(16, 16, Colors.DarkOrange));
            var tls = new Integration126.Tls(TlsServer.TestCert());
            tls.Route = (h, path) => h == "play.example.com" && path == "/login.html" ? Html("Play - sign in", "<link rel=icon type=image/png href='" + fav + "'>", PlayBody) : null;
            var http = new Plain(); http.Route = (h, path) => (h == "nas.lan" || h == "shop.example.net") && path == "/" ? Html(h == "nas.lan" ? "UGREEN NAS" : "Shop", "", NasBody) : null;
            var http2 = new Plain(); http2.Route = (h, path) => h == "nas.lan" && path == "/" ? Html("UGREEN NAS (another port)", "", NasBody) : null;
            tls.Start(); http.Start(); http2.Start();
            var P = tls.Port; var HP = http.Port; var HP2 = http2.Port;
            var play = "https://play.example.com:" + P + "/login.html"; var nas = "http://nas.lan:" + HP + "/"; var nas2 = "http://nas.lan:" + HP2 + "/"; var shop = "http://shop.example.net:" + HP + "/";
            var t0 = DateTime.Now; Process br = null;
            try
            {
                keysCopy = newKeys;
                var mk = new ProcessStartInfo(maker, "items") { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
                KeysEnv(mk, false);
                mk.EnvironmentVariables["HK130_PW"] = Pw;
                mk.EnvironmentVariables["HK130_ITEMS"] = string.Join(";", new[] {
                    "Play|" + U1 + "|" + P1 + "|https://play.example.com:" + P + "|" + Key,
                    "ZQ NAS|" + UN + "|" + PN + "|" + nas.TrimEnd('/') + "|" + Key,
                    "Shop|" + US + "|" + PS + "|" + shop.TrimEnd('/') + "|" + Key,
                    "Steam|gamer.zq|made-up-Steam-130|https://store.steampowered.com|",
                    "Discord|chat.zq|made-up-Discord-130|https://discord.com|" });
                string made; using (var m = Process.Start(mk)) { made = m.StandardOutput.ReadToEnd().Trim(); m.WaitForExit(); }
                Ok(made.StartsWith("vault " + run, StringComparison.OrdinalIgnoreCase), "Hallow Keys' own code wrote the made-up vault in the test folder: " + made.Replace(run, "<test folder>"));
                StartKeys(newKeys);
                Ok(Wait(() => KeysAnswer(), s => s == "ready", 30000) == "ready", "the real Hallow Keys (" + kv + ") is running in its test mode (no window), unlocked");
                var stt = KeysAsk(Q("type", "status"));
                Ok(I(stt, "proto") >= 232 && L(stt, "caps").Contains("icons") && L(stt, "caps").Contains("autoTotp") && L(stt, "caps").Contains("lan") && L(stt, "caps").Contains("openFill"), "Keys 2.32 says proto 232 and icons / autoTotp / lan / openFill: " + S(stt, "proto") + " " + js.Serialize(L(stt, "caps")));
                var psi = new ProcessStartInfo(exe, "") { UseShellExecute = false };
                foreach (var k in psi.EnvironmentVariables.Keys.Cast<string>().Where(k => k.StartsWith("HALLOW_", StringComparison.OrdinalIgnoreCase)).ToList()) psi.EnvironmentVariables.Remove(k);
                psi.EnvironmentVariables["HALLOW_BROWSER_TESTDIR"] = run; psi.EnvironmentVariables["HALLOW_BROWSER_OFFSCREEN"] = "1";
                psi.EnvironmentVariables["HALLOW_BROWSER_HOSTRULES"] = "MAP play.example.com 127.0.0.1, MAP nas.lan 127.0.0.1, MAP shop.example.net 127.0.0.1"; psi.EnvironmentVariables["HALLOW_BROWSER_IGNORE_CERTS"] = "1";
                psi.EnvironmentVariables["HALLOW_BROWSER_KEYS_PIPE"] = "HallowKeys.Native." + Environment.UserName + ".test"; psi.EnvironmentVariables["HALLOW_BROWSER_KEYS_INSTALLED"] = "1";
                br = Process.Start(psi); try { br.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
                var ping = Wait(() => Cmd("ping", 2000), r => r != null && r.StartsWith("ok"), 25000);
                Ok(ping != null && ping.Contains("\"version\":\"" + Program.Version + "\""), "browser answers ping: " + ping);
                Wait(Tabs, t => t.Count >= 1 && (bool)t[0]["ready"], 30000); Thread.Sleep(800);
                Func<int, string, string> at = (tab, id) => Eval(tab, "(function(){var r=document.getElementById('" + id + "').getBoundingClientRect();return (r.left+12)+' '+(r.top+r.height/2);})()") ?? "";
                Func<int, string, List<string>> listAt = (tab, id) => { Cmd("test-k6-close"); var shown = I(K6(), "shown"); Cmd("test-k3-click " + at(tab, id)); var s = Wait(K6, x => I(x, "shown") > shown && B(x, "open"), 8000); return L(s, "rows"); };
                Func<int, string, string> val = (tab, id) => Eval(tab, "document.getElementById('" + id + "').value") ?? "";
                Func<int, string> boxes = tab => Eval(tab, "Array.prototype.map.call(document.querySelectorAll('.d'),function(x){return x.value;}).join('')") ?? "";
                Func<string, string> pick = n => Val(Cmd("test-k6-pick " + n)) ?? "";
                Func<List<string>, string, int> row = (rs, start) => rs.FindIndex(x => x.StartsWith(start));
                Func<string, string> icon = title => L(K30(), "icons").FirstOrDefault(x => x.StartsWith(title + "|")) ?? "";

                // ---- A: the list's icons
                int t1 = Open(play);
                Ok(S(Tabs()[t1], "url").StartsWith(play), "A: the made-up https sign-in page answers for play.example.com (mapped to this PC)");
                Wait(() => Val(Cmd("test-k130-favicon " + play)) ?? "", v => v.StartsWith("yes"), 8000);
                var rows = listAt(t1, "u");
                Ok(row(rows, "login|" + U1 + "|") >= 0, "A: the list opens with this site's login: " + js.Serialize(rows));
                var aPlay = icon("Play"); var favOk = (Val(Cmd("test-k130-favicon " + play)) ?? "").StartsWith("yes");
                Ok(favOk && aPlay.StartsWith("Play|favicon|favicon|"), "A: Play shows the page's own favicon (the browser's cache first): " + aPlay);
                Ok(aPlay.Contains("|https://play.example.com:" + P), "A: ... Keys 2.32 sent where it's saved, with the port (origin)");
                Cmd("test-k129-search steam"); Wait(() => icon("Steam"), x => x.Length > 0, 8000);
                var aSteam = icon("Steam");
                Ok(aSteam.StartsWith("Steam|keys-logo|keys-logo|logo|"), "A: Steam (another site, no icon in the browser, no browser logo) shows Hallow Keys' built-in logo - Keys sent it because the browser asked with icons: " + aSteam);
                Cmd("test-k129-search discord"); Wait(() => icon("Discord"), x => x.Length > 0, 8000);
                var aDisc = icon("Discord");
                Ok(aDisc.StartsWith("Discord|brand:discord|brand|logo|"), "A: Discord - the browser's own logo comes before Keys' logo: " + aDisc);
                Ok(!TestLog().Contains(P1) && !TestLog().Contains(PN), "A: Keys' test log never has a password");
                Cmd("test-k6-close");

                // ---- B: the NAS (UGOS-like, http on your own network): the 2FA step appears in the same page; Keys asks once
                int t2 = Open(nas);
                Ok(S(Tabs()[t2], "url").StartsWith(nas), "B: the made-up NAS page answers on http://nas.lan:" + HP);
                rows = listAt(t2, "u");
                Ok(rows.Count >= 1 && row(rows, "login|" + UN + "|") >= 0, "B: the list has the NAS login (saved for exactly this address and port): " + js.Serialize(rows));
                var b0 = K30(); var asks0 = Count(TestLog(), "allow-local: asked for");
                var fr = pick(row(rows, "login|" + UN + "|").ToString());
                Ok(fr.StartsWith("Filled") && val(t2, "u") == UN && val(t2, "p") == PN, "B: picking it fills the user name and password: " + fr);
                Ok(S(K30(), "totpNext") == UN, "B: its 2FA code waits for the next step (2 minutes)");
                Eval(t2, "document.getElementById('go').click()");
                var code = Wait(() => boxes(t2), v => v.Length == 6, 15000); var b1 = K30();
                Ok(code.Length == 6 && Codes(Key).Contains(code), "B: the 2FA code went into the six boxes that appeared later without a new page (the right code for the made-up key)");
                Ok(I(b1, "otpEvents") > I(b0, "otpEvents") && I(b1, "allowAsks") == I(b0, "allowAsks") + 1 && I(b1, "totpAuto") == I(b0, "totpAuto") + 1, "B: the page said a 2FA box appeared; Keys asked first (needAllow -> allow-local), then the code: events " + S(b1, "otpEvents") + ", asks " + S(b1, "allowAsks") + ", last " + S(b1, "last"));
                Ok(Count(TestLog(), "allow-local: asked for http://nas.lan:" + HP + " - yes") == 1 && Count(TestLog(), "allow-local: asked for") == asks0 + 1, "B: Keys asked \"Fill 2FA codes on this local device?\" in its own window once, for http://nas.lan:" + HP);
                // again: no question
                Go(t2, nas); rows = listAt(t2, "u"); pick(row(rows, "login|" + UN + "|").ToString());
                Eval(t2, "document.getElementById('go').click()");
                var code2 = Wait(() => boxes(t2), v => v.Length == 6, 15000); var b2 = K30();
                Ok(code2.Length == 6 && I(b2, "allowAsks") == I(b1, "allowAsks") && Count(TestLog(), "allow-local: asked for") == asks0 + 1, "B: the next time - filled without asking again (allowed for this login on this device)");

                // ---- C: another port of the same NAS - no login, no code
                int t3 = Open(nas2);
                rows = listAt(t3, "u"); var c1 = K12();
                Ok(row(rows, "login|" + UN + "|") < 0, "C: http://nas.lan:" + HP2 + " (another port) doesn't get the NAS login: " + js.Serialize(rows));

                // ---- D: a PUBLIC http page - never a 2FA code by itself
                int t4 = Open(shop);
                rows = listAt(t4, "u"); var d0 = K30();
                var di = row(rows, "login|" + US + "|");
                if (di >= 0)
                {
                    var dr = pick(di.ToString()); Info("D: the login on the public http page: " + dr);
                    Eval(t4, "document.getElementById('go').click()"); Thread.Sleep(4000); var d1 = K30();
                    Ok(boxes(t4) == "" && I(d1, "totpAuto") == I(d0, "totpAuto") && I(d1, "allowAsks") == I(d0, "allowAsks"), "D: http://shop.example.net (public, plain http) - the 2FA step stays empty, nothing asked: " + S(d1, "last"));
                }
                else
                {
                    Eval(t4, "document.getElementById('go').click()"); Thread.Sleep(3000);
                    Ok(boxes(t4) == "", "D: http://shop.example.net (public, plain http) - no login offered, the 2FA step stays empty: " + js.Serialize(rows));
                }
                Cmd("test-k6-close");

                // ---- E: https, the 2FA step in place - filled, nothing to allow
                Go(t1, play); rows = listAt(t1, "u"); var e0 = K30();
                pick(row(rows, "login|" + U1 + "|").ToString());
                Eval(t1, "document.getElementById('go').click()");
                var ecode = Wait(() => val(t1, "otp"), v => v.Length == 6, 15000); var e1 = K30();
                Ok(Codes(Key).Contains(ecode) && I(e1, "allowAsks") == I(e0, "allowAsks") && I(e1, "totpAuto") == I(e0, "totpAuto") + 1, "E: https - the code went into the one-time-code box that appeared in place, nothing asked: " + S(e1, "toast"));

                // ---- F: "Fill 2FA codes automatically" off in Keys - a one-click suggestion
                Ok(KeysCmd("afttest-set autoTotp off") == "ok", "F: Fill 2FA codes automatically - off in Keys");
                Go(t1, play); rows = listAt(t1, "u"); var f0 = K30();
                pick(row(rows, "login|" + U1 + "|").ToString());
                Eval(t1, "document.getElementById('go').click()");
                var f1 = Wait(K30, x => I(x, "suggests") > I(f0, "suggests"), 15000);
                Ok(I(f1, "suggests") == I(f0, "suggests") + 1 && val(t1, "otp") == "" && L(f1, "toastActions").Contains("Fill 2FA code"), "F: not filled by itself - a toast \"" + S(f1, "toast") + "\" with " + js.Serialize(L(f1, "toastActions")));
                Cmd("test-k130-toast Fill 2FA code");
                var fcode = Wait(() => val(t1, "otp"), v => v.Length == 6, 10000);
                Ok(Codes(Key).Contains(fcode), "F: pressing \"Fill 2FA code\" fills it: " + S(K30(), "toast"));
                KeysCmd("afttest-set autoTotp on");

                // ---- G: "Open and fill" in Hallow Keys: the next sign-in page of that site, once
                var g0 = K30();
                Ok(KeysCmd("afttest-openfill Play") == "ok" && TestLog().Contains("open and fill: play.example.com"), "G: Open and fill pressed in Keys (the test doesn't open a browser)");
                Go(t1, play);
                var g1 = Wait(K30, x => I(x, "openFills") > I(g0, "openFills"), 10000);
                Ok(I(g1, "openFills") == I(g0, "openFills") + 1 && val(t1, "u") == U1 && val(t1, "p") == P1, "G: the sign-in page filled the login by itself: " + S(g1, "toast"));
                Go(t1, play); Thread.Sleep(1500);
                Ok(I(K30(), "openFills") == I(g1, "openFills") && val(t1, "p") == "", "G: only once");

                // ---- H: an older Hallow Keys (2.31): the list and the https 2FA step still work; no icons from it
                if (oldKeys != null)
                {
                    Cmd("test-k6-close"); StopKeys(); Thread.Sleep(800);
                    StartKeys(oldKeys);
                    Ok(Wait(() => KeysAnswer(), s => s == "ready", 30000) == "ready", "H: Hallow Keys " + FileVersionInfo.GetVersionInfo(oldKeys).FileVersion + " runs with the same made-up vault (it keeps what it doesn't know)");
                    Cmd("test-k129-forget");
                    Go(t1, play); rows = listAt(t1, "u");
                    Ok(row(rows, "login|" + U1 + "|") >= 0 && icon("Play").StartsWith("Play|favicon|"), "H: the list works; Play still shows the page's favicon: " + icon("Play"));
                    Cmd("test-k129-search steam"); Wait(() => icon("Steam"), x => x.Length > 0, 8000);
                    Ok(icon("Steam").StartsWith("Steam|letter|letter"), "H: an older Keys sends no icon - Steam gets its letter (as in 1.29): " + icon("Steam"));
                    Cmd("test-k6-close");
                    rows = listAt(t1, "u"); var h0 = K30(); pick(row(rows, "login|" + U1 + "|").ToString());
                    Eval(t1, "document.getElementById('go').click()");
                    var hcode = Wait(() => val(t1, "otp"), v => v.Length == 6, 15000);
                    Ok(Codes(Key).Contains(hcode) && I(K30(), "totpAuto") == I(h0, "totpAuto") + 1, "H: the https 2FA step that appears in place is filled with Keys 2.31 too");
                }
                else Info("H skipped: set HALLOW_BROWSER_TEST_KEYSEXE_OLD to a Hallow Keys 2.31 exe");
            }
            catch (Exception e) { Ok(false, "exception: " + e); }
            finally
            {
                try { if (br != null && !br.HasExited) { Cmd("quit", 3000); if (!br.WaitForExit(8000)) br.Kill(); } } catch { }
                foreach (var k in new[] { newKeys, oldKeys }) { if (k == null) continue; keysCopy = k; StopKeys(); }
                Thread.Sleep(1500);
                foreach (var p in Process.GetProcessesByName("HallowBrowser")) { try { if (string.Equals(p.MainModule.FileName, exe, StringComparison.OrdinalIgnoreCase) && p.StartTime >= t0) p.Kill(); } catch { } }
                tls.Stop(); http.Stop(); http2.Stop();
            }
            Console.WriteLine(fail == 0 ? "ALL " + pass + " PASSED" : fail + " FAILED (" + pass + " passed)");
            return fail == 0 ? 0 : 1;
        }
    }
}
