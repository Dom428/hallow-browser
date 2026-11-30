// Hallow Browser 1.23 - integration test "v123": 2FA codes, cards and contact info from Hallow Keys, and Instant login, against a Keys
// stand-in that runs Hallow Keys' OWN pipe code (tests\keys-standin\KeysHost123.cs, a made-up vault in the test folder) and local
// HTTPS test sites with made-up names (shop.test, other.test; self-signed, host rules map *.test to 127.0.0.1). Off-screen and muted
// like the others; no remote-debugging port; the real Hallow Keys, its vault and its pipe are never used.
//   BrowserTests.exe --integration <HallowBrowser.exe> <work folder> v123     (HALLOW_BROWSER_TEST_SHOTS=<folder>: the chip pictures)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace HallowBrowser.Tests
{
    public static class Integration123
    {
        static readonly JavaScriptSerializer js = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 };
        static int pass, fail;
        static void Ok(bool c, string what) { if (c) pass++; else fail++; Console.WriteLine((c ? "ok   " : "FAIL ") + what); }
        static void Info(string what) { Console.WriteLine("INFO " + what); }
        static string Cmd(string line, int ms = 45000) { return Family.Send("Browser", line, ms); }
        static string Val(string reply) { return reply != null && reply.StartsWith("ok ") ? reply.Substring(3) : null; }
        static T Wait<T>(Func<T> f, Func<T, bool> good, int ms) { var sw = Stopwatch.StartNew(); T v = f(); while (!good(v) && sw.ElapsedMilliseconds < ms) { Thread.Sleep(250); v = f(); } return v; }
        static List<Dictionary<string, object>> Tabs() { var v = Val(Cmd("test-tabs")); try { return v == null ? new List<Dictionary<string, object>>() : js.Deserialize<List<Dictionary<string, object>>>(v); } catch { return new List<Dictionary<string, object>>(); } }
        static string Eval(int tab, string expr) { var v = Val(Cmd("test-v-weval 0 " + tab + " " + expr)); try { var o = v == null ? null : js.Deserialize<object>(v); return o is string ? (string)o : o == null ? null : js.Serialize(o); } catch { return v; } }
        static string FEval(int tab, string expr) { var v = Val(Cmd("test-pk-feval " + tab + " " + expr)); try { var o = v == null ? null : js.Deserialize<object>(v); return o is string ? (string)o : o == null ? null : js.Serialize(o); } catch { return v; } }
        static int Open(string url) { Cmd("test-activate " + (Tabs().Count - 1)); var r = Val(Cmd("test-new " + url)); int i; if (!int.TryParse(r, out i)) return -1; Wait(Tabs, t => i < t.Count && (bool)t[i]["ready"], 15000); Thread.Sleep(300); return i; }
        static void Go(int tab, string url) { Cmd("test-nav " + tab + " " + url); Wait(Tabs, t => tab < t.Count && (bool)t[tab]["ready"], 15000); Thread.Sleep(300); }
        static Dictionary<string, object> St() { try { return js.Deserialize<Dictionary<string, object>>(Val(Cmd("test-k3-state")) ?? "{}"); } catch { return new Dictionary<string, object>(); } }
        static Dictionary<string, object> WaitSt(Func<Dictionary<string, object>, bool> good, int ms = 8000) { return Wait(St, good, ms); }
        static List<string> L(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o is System.Collections.ArrayList ? ((System.Collections.ArrayList)o).Cast<object>().Select(x => x == null ? "" : x.ToString()).ToList() : new List<string>(); }
        static string S(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o != null ? o.ToString() : ""; }
        static int I(Dictionary<string, object> d, string k) { int n; return int.TryParse(S(d, k), out n) ? n : -99; }
        static string Rows() { return Val(Cmd("test-k3-rows")) ?? ""; }

        // ---- the Keys stand-in
        static Process host;
        static Dictionary<string, object> Host(string cmd)
        {
            lock (typeof(Integration123))
            {
                try
                {
                    host.StandardInput.WriteLine(cmd); host.StandardInput.Flush();
                    string l; do { l = host.StandardOutput.ReadLine(); } while (l != null && !l.TrimStart().StartsWith("{"));   // anything else Keys' code prints isn't an answer
                    return js.Deserialize<Dictionary<string, object>>(l ?? "{}");
                }
                catch { return new Dictionary<string, object>(); }
            }
        }
        static string lastCode = "";
        static string Code() { var d = Host("code"); lastCode = js.Serialize(d); return S(d, "code"); }
        static string BuildStandIn(string exe, string dir, out string why)
        {
            why = null;
            var keysExe = Environment.GetEnvironmentVariable("HALLOW_BROWSER_TEST_KEYSEXE");
            var repo = Path.GetDirectoryName(Path.GetFullPath(exe));
            if (string.IsNullOrEmpty(keysExe)) keysExe = Path.Combine(Path.GetDirectoryName(repo), "HallowKeys", "HallowKeys.exe");
            var src = Path.Combine(repo, "tests", "keys-standin", "KeysHost123.cs");
            if (!File.Exists(keysExe)) { why = "no " + keysExe; return null; }
            if (!File.Exists(src)) { why = "no " + src; return null; }
            if (keysExe.IndexOf(@"\Programs\Hallow Keys\", StringComparison.OrdinalIgnoreCase) >= 0) { why = "refusing the installed Hallow Keys"; return null; }
            var hostDir = Path.Combine(dir, "keys-standin"); Directory.CreateDirectory(hostDir);
            for (int i = 0; ; i++) { try { File.Copy(keysExe, Path.Combine(hostDir, "HallowKeys.exe"), true); break; } catch (IOException) { if (i > 20) throw; Thread.Sleep(500); } }
            var fw = Path.Combine(Environment.GetEnvironmentVariable("WINDIR"), @"Microsoft.NET\Framework64\v4.0.30319");
            var outExe = Path.Combine(hostDir, "keyshost123.exe");
            var psi = new ProcessStartInfo(Path.Combine(fw, "csc.exe"), "/nologo /target:exe \"/out:" + outExe + "\" \"/reference:" + Path.Combine(hostDir, "HallowKeys.exe") + "\" \"/reference:" + Path.Combine(fw, "System.Web.Extensions.dll") + "\" \"/reference:" + Path.Combine(fw, "System.Core.dll") + "\" \"/reference:" + Path.Combine(fw, "System.Runtime.Serialization.dll") + "\" \"" + src + "\"")
                { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
            using (var c = Process.Start(psi)) { var o = c.StandardOutput.ReadToEnd(); c.WaitForExit(); if (c.ExitCode != 0 || !File.Exists(outExe)) { why = "the stand-in didn't build: " + o.Trim(); return null; } }
            return outExe;
        }

        // ---- a small HTTPS server that sees the Host header
        class Tls
        {
            public int Port; TcpListener l; readonly X509Certificate2 cert; volatile bool stop;
            public Func<string, string, byte[]> Route;   // (host, path) -> html
            public Tls(X509Certificate2 c) { cert = c; }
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
        static byte[] Page(string title, string body) { return Encoding.UTF8.GetBytes("<!doctype html><html><head><meta charset=utf-8><title>" + title + "</title><style>body{font:14px Segoe UI;margin:24px;background:#f4f5f7;color:#222}label{display:block;margin:10px 0 4px}input,select{font:14px Segoe UI;padding:6px;width:280px}</style></head><body><h1>" + title + "</h1>" + body + "</body></html>"); }
        const string LoginForm = "<form id=f action='/otp.html' method=get><label for=u>Email</label><input id=u name=username autocomplete=username><label for=p>Password</label><input id=p name=password type=password autocomplete=current-password><button id=go type=submit>Sign in</button></form>";
        const string OtpForm = "<form id=f action='/done.html' method=get><label for=otp>Code from your app</label><input id=otp name=otp autocomplete=one-time-code inputmode=numeric><button type=submit>Verify</button></form>";
        const string CardForm = "<form id=cf><label for=cn>Name on card</label><input id=cn autocomplete=cc-name><label for=cc>Card number</label><input id=cc autocomplete=cc-number><label for=ce>Expiry (MM/YY)</label><input id=ce autocomplete=cc-exp placeholder='MM / YY'><label for=cv>Security code</label><input id=cv autocomplete=cc-csc></form>";
        const string AddressForm = "<form id=af><label for=fn>Full name</label><input id=fn autocomplete=name><label for=em>Email</label><input id=em type=email autocomplete=email><label for=te>Phone</label><input id=te type=tel autocomplete=tel><label for=a1>Address line 1</label><input id=a1 autocomplete=address-line1><label for=a2>Address line 2</label><input id=a2 autocomplete=address-line2><label for=ci>Town or city</label><input id=ci autocomplete=address-level2><label for=pc>Postcode</label><input id=pc autocomplete=postal-code><label for=co>Country</label><select id=co autocomplete=country><option value=''>Choose</option><option value=FR>France</option><option value=GB>United Kingdom</option><option value=US>United States</option></select></form>";

        public static int Main(string exe, string dir)
        {
            exe = Path.GetFullPath(exe);
            var run = Path.Combine(dir, "run"); Directory.CreateDirectory(run);
            Environment.SetEnvironmentVariable("HALLOW_BROWSER_TESTDIR", run);
            try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
            var shots = Environment.GetEnvironmentVariable("HALLOW_BROWSER_TEST_SHOTS");
            string why; var standin = BuildStandIn(exe, dir, out why);
            if (standin == null) { Info("skipped: needs Hallow Keys' exe to build the Keys stand-in (" + why + ")"); Console.WriteLine("INTEGRATION v123: SKIPPED"); return 0; }
            var cert = TlsServer.TestCert();
            var tls = new Tls(cert); int P = 0;
            tls.Route = (h, path) =>
            {
                if (h == "shop.test" && path == "/login.html") return Page("Sign in to Test Shop", LoginForm);
                if (h == "shop.test" && path == "/signup.html") return Page("Create an account", "<form id=f action='/otp.html' method=get><input id=u name=username autocomplete=username><input id=p type=password autocomplete=new-password><input id=p2 type=password autocomplete=new-password><button type=submit>Create</button></form>");
                if (path == "/otp.html") return Page("Two-step verification", OtpForm);
                if (path == "/done.html") return Page("Done", "<p>Signed in.</p>");
                if (h == "shop.test" && path == "/checkout.html") return Page("Checkout", CardForm + "<iframe id=fr src='https://other.test:" + P + "/card-frame.html' width=420 height=160></iframe>");
                if (h == "other.test" && path == "/card-frame.html") return Page("Other site's card form", CardForm);
                if (h == "shop.test" && path == "/address.html") return Page("Delivery address", AddressForm);
                return null;
            };
            tls.Start(); P = tls.Port;
            var http = new Integration110.Server();
            http.Route = rq => rq.Path.StartsWith("/checkout.html") ? Tuple.Create(200, "text/html; charset=utf-8", Page("Checkout (http)", CardForm)) : null;
            http.Start();
            Func<string, string> U = h => "https://" + h + ":" + P;
            var t0 = DateTime.Now; Process br = null;
            var pipe = "HallowKeys.Native." + Environment.UserName + ".test";
            try
            {
                var hp = new ProcessStartInfo(standin) { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, CreateNoWindow = true };
                foreach (var k in hp.EnvironmentVariables.Keys.Cast<string>().Where(k => k.StartsWith("HALLOW_KEYS_", StringComparison.OrdinalIgnoreCase)).ToList()) hp.EnvironmentVariables.Remove(k);
                hp.EnvironmentVariables["HALLOW_KEYS_TESTDIR"] = run;
                hp.EnvironmentVariables["HK123_SITE"] = U("shop.test");
                host = Process.Start(hp); try { host.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
                var ready = host.StandardOutput.ReadLine() ?? "";
                Ok(ready.StartsWith("ready " + pipe), "the Keys stand-in (Hallow Keys' own pipe code, a made-up vault in the test folder) is up: " + ready);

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
                Cmd("test-k6-set inline off");   // 1.26: this suite checks 1.23's chip, which shows when the suggestion list is off

                // ================= 2FA codes: right after a login fill, into the next page of the same site
                int lt = Open(U("shop.test") + "/login.html");
                var s1 = WaitSt(s => I(s, "logins") == 2 && L(s, "totp").Count == 1);
                Ok(I(s1, "logins") == 2 && L(s1, "totp").SequenceEqual(new[] { "Test Shop" }), "login page: two logins, one of them with a 2FA code (\"totp\" from Keys' match): " + js.Serialize(s1));
                var rows = Rows();
                Ok(rows.Contains("key|shopper@example.test") && rows.Contains("2FA CODES") && rows.Contains("shield-halved|Fill 2FA code  ·  shopper@example.test"), "the key menu: the logins, then \"Fill 2FA code\" for the login that has one: " + rows);
                Cmd("test-keys-click");
                var pick = Val(Cmd("test-keys-pick 0")) ?? "";
                Ok(pick.StartsWith("Filled shopper@example.test") && !pick.Contains("signed in"), "picking the login fills it (Instant login is off): " + pick);
                Ok(Eval(lt, "document.getElementById('u').value+'|'+document.getElementById('p').value") == "shopper@example.test|made-up-shop-PW-123", "username and password are in the form");
                Ok(S(St(), "totpNext") == "shopper@example.test", "no 2FA box on the login page: its code waits for the next page (2 minutes)");
                var auto0 = I(St(), "totpAuto");
                Eval(lt, "document.getElementById('f').submit();'ok'");
                Wait(Tabs, t => lt < t.Count && S(t[lt], "url").Contains("/otp.html") && (bool)t[lt]["ready"], 15000);
                var s2 = WaitSt(s => I(s, "totpAuto") > auto0, 10000);
                var c1 = Code(); var otp1 = Eval(lt, "document.getElementById('otp').value");
                Ok(I(s2, "totpAuto") == auto0 + 1 && otp1.Length == 6 && (otp1 == c1 || Math.Abs(DateTime.UtcNow.Second % 30) < 3), "the next page on the same site gets the 2FA code by itself (\"" + otp1 + "\", Keys says " + c1 + " " + lastCode + "): " + S(s2, "toast"));
                Ok(S(St(), "totpNext") == "", "the code is used once (nothing waits any more)");
                // the key menu's "Fill 2FA code"
                Eval(lt, "document.getElementById('otp').value='';'ok'");
                Cmd("test-keys-click");
                var tr = Val(Cmd("test-k3-totp 0")) ?? ""; var otp2 = Eval(lt, "document.getElementById('otp').value"); var c2 = Code();
                Ok(tr.StartsWith("Filled the 2FA code") && otp2 == c2, "key menu > Fill 2FA code fills the current code: " + tr + " (" + otp2 + ")");
                // no 2FA box: the code is copied (the test never touches the real clipboard)
                Go(lt, U("shop.test") + "/login.html"); WaitSt(s => L(s, "totp").Count == 1);
                Cmd("test-keys-click");
                var cp = Val(Cmd("test-k3-totp 0")) ?? "";
                Ok(cp.Contains("copied") && S(St(), "copied").StartsWith("2FA code"), "no 2FA box on the page: the code is copied instead (cleared after 30 s): " + cp);
                // another site's 2FA page never gets it
                Cmd("test-keys-click"); Val(Cmd("test-keys-pick 0"));
                Ok(S(St(), "totpNext") == "shopper@example.test", "a fresh login fill: its code waits again");
                var auto1 = I(St(), "totpAuto");
                Go(lt, U("other.test") + "/otp.html"); Thread.Sleep(2500);
                Ok(I(St(), "totpAuto") == auto1 && Eval(lt, "document.getElementById('otp').value") == "", "another site's 2FA page doesn't get it (same site only)");
                // Keys' 2FA switch off: no code offered, none after a fill
                Host("set totp off");
                Go(lt, U("shop.test") + "/login.html"); var s3 = WaitSt(s => I(s, "logins") == 2);
                Ok(L(s3, "totp").Count == 0, "Keys' \"2FA codes\" switch off: no \"Fill 2FA code\" in the menu: " + js.Serialize(s3));
                Cmd("test-keys-click"); var p3 = Val(Cmd("test-keys-pick 0")) ?? "";
                Ok(p3.StartsWith("Filled") && S(St(), "totpNext") == "", "...and a login fill brings no code along (Keys didn't send one): " + p3);
                Host("set totp on");

                // ================= Instant login (Keys 2.16): only when Keys allows it, top frame, exactly one password box
                Host("set instant on");
                Go(lt, U("shop.test") + "/login.html"); WaitSt(s => I(s, "logins") == 2);
                Cmd("test-keys-click"); var ip = Val(Cmd("test-keys-pick 0")) ?? "";
                Wait(Tabs, t => lt < t.Count && S(t[lt], "url").Contains("/otp.html"), 8000);
                Ok(ip.Contains("signed in (Instant login)") && S(Tabs()[lt], "url").Contains("/otp.html"), "Instant login on and allowed for this login: filled and the form is sent: " + ip);
                Go(lt, U("shop.test") + "/login.html"); WaitSt(s => I(s, "logins") == 2);
                Cmd("test-keys-click"); var ip2 = Val(Cmd("test-keys-pick 1")) ?? ""; Thread.Sleep(1200);
                Ok(!ip2.Contains("signed in") && S(Tabs()[lt], "url").Contains("/login.html"), "a login Instant login isn't allowed for: filled only: " + ip2);
                Go(lt, U("shop.test") + "/signup.html"); WaitSt(s => I(s, "logins") == 2);
                Cmd("test-keys-click"); var ip3 = Val(Cmd("test-keys-pick 0")) ?? ""; Thread.Sleep(1200);
                Ok(!ip3.Contains("signed in") && S(Tabs()[lt], "url").Contains("/signup.html"), "a page with two password boxes: never sent: " + ip3);
                Host("set instant off");

                // ================= cards: https only, top frame only, the security code on a second click
                int ct = Open(U("shop.test") + "/checkout.html"); Thread.Sleep(800);
                var s4 = WaitSt(s => L(s, "cards").Count == 2);
                Ok(L(s4, "cards").SequenceEqual(new[] { "Everyday Visa|Visa •••• 1111|True", "Spare Mastercard|Mastercard •••• 4444|False" }) && (bool)s4["key"], "checkout page: the key shows the cards (titles and the last 4 digits only): " + js.Serialize(L(s4, "cards")));
                rows = Rows();
                Ok(rows.Contains("CARDS") && rows.Contains("credit-card|Everyday Visa  ·  Visa •••• 1111") && !rows.Contains("security code"), "the key menu lists the cards (no security-code row before a first fill): " + rows);
                Cmd("test-keys-click");
                Ok((Val(Cmd("test-k3-cvc-forced")) ?? "") == "no row", "no way to ask for a security code before the card itself was filled");
                var cf = Val(Cmd("test-k3-card 0")) ?? "";
                var vals = Eval(ct, "['cn','cc','ce','cv'].map(function(i){return document.getElementById(i).value}).join('|')");
                Ok(cf.StartsWith("Filled Everyday Visa.") && cf.Contains("security code") && vals == "Alex Example|4111111111111111|08 / 29|", "first click: name, number and expiry - not the security code: " + cf + " -> " + vals);
                Ok(FEval(ct, "['cn','cc','ce','cv'].map(function(i){return document.getElementById(i).value}).join('|')") == "|||", "the other site's card form in a frame stays empty");
                Ok(S(St(), "cvcPending") == "Everyday Visa" && Rows().Contains("lock|Fill the security code  ·  Everyday Visa"), "the security code waits for a second click (its own row at the top of the menu)");
                var cv = Val(Cmd("test-k3-cvc")) ?? "";
                Ok(cv == "Filled the security code." && Eval(ct, "document.getElementById('cv').value") == "123" && S(St(), "cvcPending") == "", "second click: only the security code: " + cv);
                Eval(ct, "['cn','cc','ce','cv'].forEach(function(i){document.getElementById(i).value=''});'ok'");
                Cmd("test-keys-click"); var cf2 = Val(Cmd("test-k3-card 1")) ?? "";
                Ok(cf2 == "Filled Spare Mastercard." && S(St(), "cvcPending") == "" && Eval(ct, "document.getElementById('cc').value") == "5555555555554444", "a card without a security code: one click, nothing waits: " + cf2);
                // the chip under a focused card box opens the key menu (a real click inside the page); the page itself can't fill anything
                var opens0 = I(St(), "chipOpens");
                Func<int, string, string> boxAt = (tab, id) => Eval(tab, "(function(){var r=document.getElementById('" + id + "').getBoundingClientRect();return (r.left+20)+' '+(r.top+r.height/2);})()") ?? "";
                Func<int, string> chipAt = tab => Eval(tab, "(function(){var h=document.querySelector('[data-hallow-keys]');if(!h)return '';var r=h.getBoundingClientRect();return (r.left+20)+' '+(r.top+r.height/2);})()") ?? "";
                Action<int, string, string> shot = (tab, id, file) => { foreach (var look in new[] { "dark", "light" }) { Cmd("test-k3-look " + look); Cmd("test-k3-recheck"); Cmd("test-k3-click " + boxAt(tab, id)); Thread.Sleep(300); Cmd("test-capture " + tab + " " + Path.Combine(shots, file + (look == "light" ? "-light" : "") + ".png")); } Cmd("test-k3-look dark"); Cmd("test-k3-recheck"); };
                if (!string.IsNullOrEmpty(shots)) shot(ct, "cc", "card-chip");
                Cmd("test-k3-click " + boxAt(ct, "cc"));   // a real click into the card number box
                var rect = chipAt(ct);
                Ok(rect.Length > 0, "a focused card box shows the small \"Fill a card from Hallow Keys\" chip: " + rect);
                if (rect.Length > 0) Cmd("test-k3-click " + rect);
                Ok(I(WaitSt(s => I(s, "chipOpens") > opens0, 4000), "chipOpens") == opens0 + 1, "clicking the chip opens the key menu");
                var before = Eval(ct, "document.getElementById('cc').value");
                Eval(ct, "chrome.webview.postMessage('hallow:keychip\\tcard');chrome.webview.postMessage('hallow:keychip\\tpassword');'ok'"); Thread.Sleep(1500);
                Ok(Eval(ct, "document.getElementById('cc').value") == before, "a page sending the chip's message itself can at most open the menu - nothing is filled");
                // Keys' cards switch off: not offered, with Keys' reason
                Host("set cards off"); Cmd("test-k3-recheck");
                var s5 = WaitSt(s => L(s, "cards").Count == 0);
                Ok(L(s5, "cards").Count == 0 && string.Join(" ", L(s5, "off")).Contains("Card autofill is off"), "Keys' \"Cards\" switch off: no cards, and the menu says why: " + js.Serialize(L(s5, "off")));
                Host("set cards on");
                // http: never
                int ht = Open("http://127.0.0.1:" + http.Port + "/checkout.html"); Thread.Sleep(1500);
                var s6 = St();
                Ok(L(s6, "cards").Count == 0, "an http checkout page: no cards offered (https only)");

                // ================= contact info: only when picked
                int at = Open(U("shop.test") + "/address.html");
                var s7 = WaitSt(s => L(s, "contacts").Count == 1);
                Ok(L(s7, "contacts").SequenceEqual(new[] { "Home|Alex Example - alex@example.test" }), "address page: the Identity items are offered (title and name/email only): " + js.Serialize(L(s7, "contacts")));
                Ok(Eval(at, "document.getElementById('fn').value") == "", "nothing is filled before you pick it");
                rows = Rows();
                Ok(rows.Contains("CONTACT INFO") && rows.Contains("address-card|Home  ·  Alex Example - alex@example.test"), "the key menu lists contact info: " + rows);
                Cmd("test-keys-click");
                var cr = Val(Cmd("test-k3-contact 0")) ?? "";
                var av = Eval(at, "['fn','em','te','a1','a2','ci','pc','co'].map(function(i){return document.getElementById(i).value}).join('|')");
                Ok(cr == "Filled contact info from Home." && av == "Alex Example|alex@example.test|+44 20 7946 0000|1 Test Street|Flat 2|Testville|TE1 1ST|GB", "picking it fills name, email, phone, address and the country list: " + cr + " -> " + av);
                if (!string.IsNullOrEmpty(shots)) shot(at, "em", "contact-chip");
                Cmd("test-k3-click " + boxAt(at, "te"));
                Ok(chipAt(at).Length > 0, "a click into a contact box shows the \"Fill contact info from Hallow Keys\" chip");
                Host("set contacts off"); Cmd("test-k3-recheck");
                var s8 = WaitSt(s => L(s, "contacts").Count == 0);
                Ok(L(s8, "contacts").Count == 0 && string.Join(" ", L(s8, "off")).Contains("Contact info autofill is off"), "Keys' \"Contact info\" switch off (Keys' own default): not offered, the menu says why: " + js.Serialize(L(s8, "off")));
                Ok(!File.ReadAllText(Path.Combine(run, "status.json")).Contains("4111") && !Directory.GetFiles(run, "*.json").Any(f => File.ReadAllText(f).Contains("made-up-shop-PW")), "no card number or password in the browser's own files");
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
