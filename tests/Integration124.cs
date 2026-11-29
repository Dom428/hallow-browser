// Hallow Browser 1.24 - integration test "v124": "Scan QR code on this page" against a Keys stand-in that runs Hallow Keys' OWN pipe code
// and QR reader (tests\keys-standin\KeysHost124.cs, a made-up vault in the test folder) and local HTTPS test sites with made-up names
// (accounts.zqsite.test, other.test; self-signed, host rules map *.test to 127.0.0.1) showing made-up 2FA QR codes drawn by the
// browser's own QR encoder. Off-screen and muted like the others; no remote-debugging port; the real Hallow Keys, its vault and its pipe
// are never used; the real screen and clipboard are never read.
//   BrowserTests.exe --integration <HallowBrowser.exe> <work folder> v124
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace HallowBrowser.Tests
{
    public static class Integration124
    {
        static readonly JavaScriptSerializer js = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 };
        static int pass, fail;
        static void Ok(bool c, string what) { if (c) pass++; else fail++; Console.WriteLine((c ? "ok   " : "FAIL ") + what); }
        static void Info(string what) { Console.WriteLine("INFO " + what); }
        static string Cmd(string line, int ms = 60000) { return Family.Send("Browser", line, ms); }
        static string Val(string reply) { return reply != null && reply.StartsWith("ok ") ? reply.Substring(3) : null; }
        static T Wait<T>(Func<T> f, Func<T, bool> good, int ms) { var sw = Stopwatch.StartNew(); T v = f(); while (!good(v) && sw.ElapsedMilliseconds < ms) { Thread.Sleep(250); v = f(); } return v; }
        static List<Dictionary<string, object>> Tabs() { var v = Val(Cmd("test-tabs")); try { return v == null ? new List<Dictionary<string, object>>() : js.Deserialize<List<Dictionary<string, object>>>(v); } catch { return new List<Dictionary<string, object>>(); } }
        static string Eval(int tab, string expr) { var v = Val(Cmd("test-v-weval 0 " + tab + " " + expr)); try { var o = v == null ? null : js.Deserialize<object>(v); return o is string ? (string)o : o == null ? null : js.Serialize(o); } catch { return v; } }
        static int Open(string url) { Cmd("test-activate " + (Tabs().Count - 1)); var r = Val(Cmd("test-new " + url)); int i; if (!int.TryParse(r, out i)) return -1; Wait(Tabs, t => i < t.Count && (bool)t[i]["ready"], 15000); Thread.Sleep(400); return i; }
        static void Go(int tab, string url) { Cmd("test-nav " + tab + " " + url); Wait(Tabs, t => tab < t.Count && (bool)t[tab]["ready"], 15000); Thread.Sleep(400); }
        static Dictionary<string, object> D(string json) { try { return js.Deserialize<Dictionary<string, object>>(json ?? "{}") ?? new Dictionary<string, object>(); } catch { return new Dictionary<string, object>(); } }
        static Dictionary<string, object> St() { return D(Val(Cmd("test-k4-state"))); }
        static string S(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o != null ? o.ToString() : ""; }
        static List<string> L(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o is System.Collections.ArrayList ? ((System.Collections.ArrayList)o).Cast<object>().Select(x => x == null ? "" : x.ToString()).ToList() : new List<string>(); }
        static Dictionary<string, object> Sub(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) ? o as Dictionary<string, object> : null; }

        static Process host;
        static Dictionary<string, object> Host(string cmd)
        {
            lock (typeof(Integration124))
            {
                try { host.StandardInput.WriteLine(cmd); host.StandardInput.Flush(); string l; do { l = host.StandardOutput.ReadLine(); } while (l != null && !l.TrimStart().StartsWith("{")); return D(l); }
                catch { return new Dictionary<string, object>(); }
            }
        }
        static string BuildStandIn(string exe, string dir, out string why)
        {
            why = null;
            var keysExe = Environment.GetEnvironmentVariable("HALLOW_BROWSER_TEST_KEYSEXE");
            var repo = Path.GetDirectoryName(Path.GetFullPath(exe));
            if (string.IsNullOrEmpty(keysExe)) keysExe = Path.Combine(Path.GetDirectoryName(repo), "HallowKeys", "HallowKeys.exe");
            var src = Path.Combine(repo, "tests", "keys-standin", "KeysHost124.cs");
            if (!File.Exists(keysExe)) { why = "no " + keysExe; return null; }
            if (!File.Exists(src)) { why = "no " + src; return null; }
            if (keysExe.IndexOf(@"\Programs\Hallow Keys\", StringComparison.OrdinalIgnoreCase) >= 0) { why = "refusing the installed Hallow Keys"; return null; }
            var hostDir = Path.Combine(dir, "keys-standin"); Directory.CreateDirectory(hostDir);
            for (int i = 0; ; i++) { try { File.Copy(keysExe, Path.Combine(hostDir, "HallowKeys.exe"), true); break; } catch (IOException) { if (i > 20) throw; Thread.Sleep(500); } }
            var fw = Path.Combine(Environment.GetEnvironmentVariable("WINDIR"), @"Microsoft.NET\Framework64\v4.0.30319");
            var outExe = Path.Combine(hostDir, "keyshost124.exe");
            var psi = new ProcessStartInfo(Path.Combine(fw, "csc.exe"), "/nologo /target:exe \"/out:" + outExe + "\" \"/reference:" + Path.Combine(hostDir, "HallowKeys.exe") + "\" \"/reference:" + Path.Combine(fw, "System.Web.Extensions.dll") + "\" \"/reference:" + Path.Combine(fw, "System.Core.dll") + "\" \"/reference:" + Path.Combine(fw, "System.Runtime.Serialization.dll") + "\" \"" + src + "\"")
                { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
            using (var c = Process.Start(psi)) { var o = c.StandardOutput.ReadToEnd(); c.WaitForExit(); if (c.ExitCode != 0 || !File.Exists(outExe)) { why = "the stand-in didn't build: " + o.Trim(); return null; } }
            // does this Keys have the scan (2.22+)? Its pipe answers "totp-scan" - checked by the test itself
            return outExe;
        }
        // a made-up QR code as a PNG data: address (the browser's own encoder; 5 px modules, a 4-module quiet zone)
        static string QrPng(string text)
        {
            var q = Qr.Encode(text); int sc = 5, n = q.Size, size = (n + 8) * sc;
            using (var bmp = new Bitmap(size, size))
            {
                using (var g = Graphics.FromImage(bmp)) g.Clear(Color.White);
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) if (q.Dark[y, x]) for (int dy = 0; dy < sc; dy++) for (int dx = 0; dx < sc; dx++) bmp.SetPixel((x + 4) * sc + dx, (y + 4) * sc + dy, Color.Black);
                using (var ms = new MemoryStream()) { bmp.Save(ms, ImageFormat.Png); return "data:image/png;base64," + Convert.ToBase64String(ms.ToArray()); }
            }
        }
        class Tls
        {
            public int Port; TcpListener l; readonly System.Security.Cryptography.X509Certificates.X509Certificate2 cert; volatile bool stop;
            public Func<string, string, byte[]> Route;
            public Tls(System.Security.Cryptography.X509Certificates.X509Certificate2 c) { cert = c; }
            public void Start() { l = new TcpListener(IPAddress.Loopback, 0); l.Start(); Port = ((IPEndPoint)l.LocalEndpoint).Port; new Thread(() => { while (!stop) { try { var c = l.AcceptTcpClient(); new Thread(() => Serve(c)) { IsBackground = true }.Start(); } catch { } } }) { IsBackground = true }.Start(); }
            public void Stop() { stop = true; try { l.Stop(); } catch { } }
            void Serve(TcpClient c)
            {
                try
                {
                    using (c) using (var ss = new SslStream(c.GetStream(), false))
                    {
                        try { ss.AuthenticateAsServer(cert, false, System.Security.Authentication.SslProtocols.Tls12, false); } catch { return; }
                        while (true)
                        {
                            var head = new List<byte>();
                            while (true) { int b = ss.ReadByte(); if (b < 0) return; head.Add((byte)b); int n = head.Count; if (n >= 4 && head[n - 4] == 13 && head[n - 3] == 10 && head[n - 2] == 13 && head[n - 1] == 10) break; if (n > 65536) return; }
                            var lines = Encoding.ASCII.GetString(head.ToArray()).Split(new[] { "\r\n" }, StringSplitOptions.None);
                            var parts = lines[0].Split(' '); string hostName = "";
                            foreach (var ln in lines) if (ln.StartsWith("Host:", StringComparison.OrdinalIgnoreCase)) hostName = ln.Substring(5).Trim().Split(':')[0].ToLowerInvariant();
                            var res = Route(hostName, parts[1].Split('?')[0]);
                            var hb = Encoding.ASCII.GetBytes("HTTP/1.1 " + (res == null ? "404 Not Found" : "200 OK") + "\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: " + (res == null ? 0 : res.Length) + "\r\nCache-Control: no-store\r\n\r\n");
                            ss.Write(hb, 0, hb.Length); if (res != null) ss.Write(res, 0, res.Length); ss.Flush();
                        }
                    }
                }
                catch { }
            }
        }
        static byte[] Page(string title, string body) { return Encoding.UTF8.GetBytes("<!doctype html><html><head><meta charset=utf-8><title>" + title + "</title><style>body{font:14px Segoe UI;margin:24px;background:#f4f5f7;color:#222}input{font:14px Segoe UI;padding:6px;width:200px}</style></head><body><h1>" + title + "</h1>" + body + "</body></html>"); }
        // made-up secrets (base32), never real ones
        const string S1 = "JBSWY3DPEHPK3PXPZQBDTESTAAAAAAAA", S2 = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";
        static string Setup(string qr, bool canvas) { return "<p>Turn on two-factor authentication: scan this QR code with your authenticator app, then type the code it shows.</p>" + (canvas ? "<canvas id=cv width=10 height=10 style='width:220px;height:220px'></canvas><script>var i=new Image();i.onload=function(){var c=document.getElementById('cv');c.width=i.width;c.height=i.height;c.getContext('2d').drawImage(i,0,0);};i.src='" + qr + "';</script>" : "<img id=qr src='" + qr + "' width=220 height=220>") + "<form><label for=otp>Code from your app</label><br><input id=otp autocomplete=one-time-code inputmode=numeric></form>"; }

        public static int Main(string exe, string dir)
        {
            exe = Path.GetFullPath(exe);
            var run = Path.Combine(dir, "run"); Directory.CreateDirectory(run);
            Environment.SetEnvironmentVariable("HALLOW_BROWSER_TESTDIR", run);
            try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
            string why; var standin = BuildStandIn(exe, dir, out why);
            if (standin == null) { Info("skipped: needs Hallow Keys' exe to build the Keys stand-in (" + why + ")"); Console.WriteLine("INTEGRATION v124: SKIPPED"); return 0; }
            var cert = TlsServer.TestCert();
            var tls = new Tls(cert); int P = 0;
            var uri1 = "otpauth://totp/ZQ%20Site:player.one%40example.test?secret=" + S1 + "&issuer=ZQ%20Site";
            var uri2 = "otpauth://totp/ZQ%20Site:player.one%40example.test?secret=" + S2 + "&issuer=ZQ%20Site";
            string q1 = QrPng(uri1), q2 = QrPng(uri2), qHotp = QrPng("otpauth://hotp/ZQ:me?secret=" + S2 + "&counter=0");
            tls.Route = (h, path) =>
            {
                if (h == "accounts.zqsite.test" && path == "/2fa.html") return Page("Security - two-factor authentication", Setup(q1, false));
                if (h == "accounts.zqsite.test" && path == "/2fa-new.html") return Page("Security - reset your authenticator", Setup(q2, true));
                if (h == "accounts.zqsite.test" && path == "/2fa-hotp.html") return Page("Security - hardware token", Setup(qHotp, false));
                if (h == "accounts.zqsite.test" && path == "/noqr.html") return Page("Two-step verification", "<form><label for=otp>Code from your app</label><br><input id=otp autocomplete=one-time-code></form>");
                if (h == "other.test" && path == "/2fa.html") return Page("Other site 2FA", Setup(q1, false));
                return null;
            };
            tls.Start(); P = tls.Port;
            var http = new Integration110.Server();
            http.Route = rq => rq.Path.StartsWith("/2fa.html") ? Tuple.Create(200, "text/html; charset=utf-8", Page("2FA (http)", Setup(q1, false))) : null;
            http.Start();
            Func<string, string> U = hh => "https://" + hh + ":" + P;
            var t0 = DateTime.Now; Process br = null;
            var pipe = "HallowKeys.Native." + Environment.UserName + ".test";
            try
            {
                var hp = new ProcessStartInfo(standin) { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, CreateNoWindow = true };
                foreach (var k in hp.EnvironmentVariables.Keys.Cast<string>().Where(k => k.StartsWith("HALLOW_KEYS_", StringComparison.OrdinalIgnoreCase)).ToList()) hp.EnvironmentVariables.Remove(k);
                hp.EnvironmentVariables["HALLOW_KEYS_TESTDIR"] = run;
                hp.EnvironmentVariables["HK124_SITE"] = U("zqsite.test");
                host = Process.Start(hp); try { host.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
                var ready = host.StandardOutput.ReadLine() ?? "";
                Ok(ready.StartsWith("ready " + pipe), "the Keys stand-in (Hallow Keys' own pipe code and QR reader, a made-up vault in the test folder) is up: " + ready);

                var psi = new ProcessStartInfo(exe, "") { UseShellExecute = false };
                psi.EnvironmentVariables["HALLOW_BROWSER_TESTDIR"] = run;
                psi.EnvironmentVariables["HALLOW_BROWSER_OFFSCREEN"] = "1";
                psi.EnvironmentVariables["HALLOW_BROWSER_HOSTRULES"] = "MAP *.test 127.0.0.1";
                psi.EnvironmentVariables["HALLOW_BROWSER_IGNORE_CERTS"] = "1";
                psi.EnvironmentVariables["HALLOW_BROWSER_KEYS_PIPE"] = pipe;
                psi.EnvironmentVariables["HALLOW_BROWSER_KEYS_INSTALLED"] = "1";
                br = Process.Start(psi); try { br.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
                var ping = Wait(() => Cmd("ping", 2000), r => r != null && r.StartsWith("ok"), 25000);
                Ok(ping != null && ping.Contains("\"version\":\"" + Program.Version + "\""), "browser answers ping: " + ping);
                Wait(Tabs, t => t.Count >= 1 && (bool)t[0]["ready"], 30000); Thread.Sleep(800);

                // ================= a 2FA setup page: the key shows, the menu offers the scan
                int tb = Open(U("accounts.zqsite.test") + "/2fa.html");
                var s0 = Wait(St, s => S(s, "rowShown") == "True", 10000);
                Ok(S(s0, "rowShown") == "True", "a 2FA setup page (https, a QR code, a code box): the key menu offers the scan: " + js.Serialize(s0));
                var rows = Val(Cmd("test-k3-rows")) ?? "";
                Ok(rows.Contains("expand|Scan QR code on this page"), "the key menu: \"Scan QR code on this page\": " + rows);
                Cmd("test-keys-click");
                var sc = D(Val(Cmd("test-k4-scan")));
                var lines = L(sc, "lines");
                Ok(S(sc, "msg") == "" && lines.Count > 0 && lines[0] == "Which login is this 2FA code for?" && lines.Contains("on|ZQ Site / player.one@example.test") && lines.Contains("off|ZQ Site (work) / p.one@work.example.test") && !lines.Any(l => l.Contains("Other")),
                    "Keys read the page's QR code: the prompt lists this site's logins, the code's account first and picked, another site's left out: " + js.Serialize(sc));
                var st = St(); var scan = Sub(st, "scan");
                Ok(scan != null && S(scan, "issuer") == "ZQ Site" && S(scan, "account") == "player.one@example.test" && !js.Serialize(st).Contains(S1), "the browser has the issuer and account - never the key: " + js.Serialize(st));
                var add = D(Val(Cmd("test-k4-add")));
                var item = Host("item ZQ Site"); var done = Sub(St(), "done");
                Ok(S(add, "msg") == "Added 2FA to ZQ Site." && S(item, "hasTotp") == "True" && S(item, "issuer") == "ZQ Site", "Add 2FA: Keys saved the key into the picked login: " + js.Serialize(add) + " " + js.Serialize(item));
                var code = done == null ? "" : S(done, "code");
                Ok(code.Length == 6 && (code == S(item, "code") || DateTime.UtcNow.Second % 30 < 3) && L(add, "lines").Contains("btn:Fill it"), "the prompt shows the current code with Fill it: " + code + " (Keys: " + S(item, "code") + ")");
                var fill = Val(Cmd("test-k4-fill")) ?? ""; var typed = Eval(tb, "document.getElementById('otp').value");
                Ok(fill.StartsWith("Filled the 2FA code") && typed == S(Host("item ZQ Site"), "code"), "Fill it: the code goes into the page's code box: " + fill + " -> " + typed);
                // the same code again
                Cmd("test-keys-click"); sc = D(Val(Cmd("test-k4-scan"))); lines = L(sc, "lines");
                Ok(lines.Contains("This login already has this 2FA key.") && lines.Contains("btn:Show the code"), "scanning the same code again: the login already has it: " + js.Serialize(lines));
                Cmd("test-k4-cancel");
                // a new code for the same site (a canvas this time): replacing keeps the old one
                Go(tb, U("accounts.zqsite.test") + "/2fa-new.html"); Thread.Sleep(600); Wait(St, s => S(s, "rowShown") == "True", 8000);
                Cmd("test-keys-click"); sc = D(Val(Cmd("test-k4-scan"))); lines = L(sc, "lines");
                Ok(lines.Any(l => l.Contains("already has a different 2FA key")) && lines.Contains("btn:Replace 2FA key"), "a new code from a canvas: the login already has a different key - Replace, keeping the old one: " + js.Serialize(lines));
                add = D(Val(Cmd("test-k4-add"))); item = Host("item ZQ Site");
                Ok(S(add, "msg") == "Added 2FA to ZQ Site." && S(item, "oldKeys") == "1", "replaced: the old key is kept in the login as \"Old 2FA key\": " + js.Serialize(item));
                Cmd("test-k4-cancel");
                // a new login for the site
                var before = Host("count");
                Cmd("test-keys-click"); D(Val(Cmd("test-k4-scan"))); var pk = Val(Cmd("test-k4-pick new")) ?? "";
                add = D(Val(Cmd("test-k4-add"))); var after = Host("count");
                Ok(pk.Contains("on|New login: ZQ Site") && S(add, "msg") == "Saved ZQ Site with 2FA." && int.Parse(S(after, "logins")) == int.Parse(S(before, "logins")) + 1, "Save as a new login: a new login for the site with the key: " + pk + " " + js.Serialize(add));
                Cmd("test-k4-cancel");
                // Not now: the scan is forgotten
                Cmd("test-keys-click"); D(Val(Cmd("test-k4-scan"))); Cmd("test-k4-cancel"); var saves0 = S(Host("count"), "saves");
                add = D(Val(Cmd("test-k4-add")));
                Ok(S(add, "msg") == "Nothing scanned." && S(Host("count"), "saves") == saves0, "Not now: nothing is saved afterwards");
                // the page moves to another site before Add
                Cmd("test-keys-click"); D(Val(Cmd("test-k4-scan")));
                Go(tb, U("other.test") + "/2fa.html"); add = D(Val(Cmd("test-k4-add")));
                Ok(S(add, "msg").Contains("another site") && S(Host("count"), "saves") == saves0, "the page moved to another site before Add: nothing saved: " + S(add, "msg"));
                // refusals
                Go(tb, U("accounts.zqsite.test") + "/2fa.html"); Wait(St, s => S(s, "rowShown") == "True", 8000);
                Host("lock"); Cmd("test-keys-click"); sc = D(Val(Cmd("test-k4-scan")));
                Ok(S(sc, "msg").Contains("locked") && S(sc, "msg").Contains("unlock it"), "Keys locked: \"unlock it, then scan again\": " + S(sc, "msg"));
                Host("unlock");
                Host("set totp off"); Cmd("test-keys-click"); sc = D(Val(Cmd("test-k4-scan"))); Host("set totp on");
                Ok(S(sc, "msg").Contains("2FA code autofill is off"), "Keys' 2FA codes switch off: refused with Keys' reason: " + S(sc, "msg"));
                Go(tb, U("accounts.zqsite.test") + "/2fa-hotp.html"); Thread.Sleep(600);
                Cmd("test-keys-click"); sc = D(Val(Cmd("test-k4-scan")));
                Ok(S(sc, "msg").Contains("HOTP"), "a counter-based (hotp) code: explained, nothing saved: " + S(sc, "msg"));
                Go(tb, U("accounts.zqsite.test") + "/noqr.html"); Thread.Sleep(600);
                Cmd("test-keys-click"); sc = D(Val(Cmd("test-k4-scan")));
                Ok(S(sc, "msg").Contains("No QR code found"), "a page without a QR code: says so: " + S(sc, "msg"));
                int ht = Open("http://127.0.0.1:" + http.Port + "/2fa.html"); Thread.Sleep(1500);
                Ok(S(St(), "rowShown") != "True", "an http page: no scan offered");
                Cmd("test-keys-click"); sc = D(Val(Cmd("test-k4-scan")));
                Ok(S(sc, "msg").Contains("https"), "an http page: a scan is refused (https only): " + S(sc, "msg"));
                var logs = string.Join(" ", L(Host("log"), "log"));
                Ok(!logs.Contains(S1) && !logs.Contains(S2) && !logs.Contains("otpauth"), "nothing about the scans in Keys' log");
                Ok(!Directory.GetFiles(run, "*", SearchOption.AllDirectories).Where(f => !f.Contains("k124vault") && !f.Contains("keys-standin") && new FileInfo(f).Length < 4000000 && !f.EndsWith(".exe")).Any(f => { try { var t = File.ReadAllText(f); return t.Contains(S1) || t.Contains(S2); } catch { return false; } }), "the key is in none of the browser's own files");
            }
            catch (Exception e) { Ok(false, "exception: " + e); }
            finally
            {
                try { if (br != null && !br.HasExited) { Cmd("quit", 3000); if (!br.WaitForExit(8000)) br.Kill(); } } catch { }
                try { if (host != null && !host.HasExited) { try { host.StandardInput.WriteLine("quit"); } catch { } if (!host.WaitForExit(3000)) host.Kill(); } } catch { }
                Thread.Sleep(1500);
                foreach (var p in Process.GetProcessesByName("HallowBrowser")) { try { if (string.Equals(p.MainModule.FileName, exe, StringComparison.OrdinalIgnoreCase) && p.StartTime >= t0) p.Kill(); } catch { } }
                tls.Stop(); http.Stop();
            }
            Console.WriteLine(fail == 0 ? "ALL " + pass + " PASSED" : fail + " FAILED (" + pass + " passed)");
            return fail == 0 ? 0 : 1;
        }
    }
}
