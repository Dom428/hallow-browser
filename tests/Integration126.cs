// Hallow Browser 1.26 - integration test "v126": the inline suggestion list, fill on page load, strong passwords and offers to save,
// against a Keys stand-in that runs Hallow Keys' OWN pipe code (tests\keys-standin\KeysHost126.cs, a made-up vault in the test folder)
// and local HTTPS test sites with made-up names (shop.test, solo.test, other.test; self-signed, host rules map *.test to 127.0.0.1).
// Off-screen and muted like the others; no remote-debugging port; the real Hallow Keys, its vault and its pipe are never used. Clicks
// into pages are trusted DevTools input (never the real mouse); the list's rows are picked through the code a click on them runs.
//   BrowserTests.exe --integration <HallowBrowser.exe> <work folder> v126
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
    public static class Integration126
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
        static string FEval(int tab, string expr) { var v = Val(Cmd("test-pk-feval " + tab + " " + expr)); try { var o = v == null ? null : js.Deserialize<object>(v); return o is string ? (string)o : o == null ? null : js.Serialize(o); } catch { return v; } }
        static int Open(string url) { Cmd("test-activate " + (Tabs().Count - 1)); var r = Val(Cmd("test-new " + url)); int i; if (!int.TryParse(r, out i)) return -1; Wait(Tabs, t => i < t.Count && (bool)t[i]["ready"], 15000); Thread.Sleep(300); return i; }
        static void Go(int tab, string url) { Cmd("test-activate " + tab); Cmd("test-nav " + tab + " " + url); Wait(Tabs, t => tab < t.Count && (bool)t[tab]["ready"], 15000); Thread.Sleep(300); }
        static Dictionary<string, object> J(string reply) { try { return js.Deserialize<Dictionary<string, object>>(Val(reply) ?? "{}"); } catch { return new Dictionary<string, object>(); } }
        static Dictionary<string, object> K3() { return J(Cmd("test-k3-state")); }
        static Dictionary<string, object> K6() { return J(Cmd("test-k6-state")); }
        static Dictionary<string, object> Login() { return J(Cmd("test-x-login")); }
        static List<string> L(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o is System.Collections.ArrayList ? ((System.Collections.ArrayList)o).Cast<object>().Select(x => x == null ? "" : x.ToString()).ToList() : new List<string>(); }
        static string S(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o != null ? o.ToString() : ""; }
        static int I(Dictionary<string, object> d, string k) { int n; return int.TryParse(S(d, k), out n) ? n : -99; }
        static bool B(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o is bool && (bool)o; }
        static string Pick(int n) { return Val(Cmd("test-k6-pick " + n)) ?? ""; }

        // ---- the Keys stand-in
        static Process host;
        static Dictionary<string, object> Host(string cmd)
        {
            lock (typeof(Integration126))
            {
                try
                {
                    host.StandardInput.WriteLine(cmd); host.StandardInput.Flush();
                    string l; do { l = host.StandardOutput.ReadLine(); } while (l != null && !l.TrimStart().StartsWith("{"));
                    return js.Deserialize<Dictionary<string, object>>(l ?? "{}");
                }
                catch { return new Dictionary<string, object>(); }
            }
        }
        static List<string> HostLog() { return L(Host("log"), "log"); }
        static string BuildStandIn(string exe, string dir, out string why)
        {
            why = null;
            var keysExe = Environment.GetEnvironmentVariable("HALLOW_BROWSER_TEST_KEYSEXE");
            var repo = Path.GetDirectoryName(Path.GetFullPath(exe));
            if (string.IsNullOrEmpty(keysExe)) keysExe = Path.Combine(Path.GetDirectoryName(repo), "HallowKeys", "HallowKeys.exe");
            var src = Path.Combine(repo, "tests", "keys-standin", "KeysHost126.cs");
            if (!File.Exists(keysExe)) { why = "no " + keysExe; return null; }
            if (!File.Exists(src)) { why = "no " + src; return null; }
            if (keysExe.IndexOf(@"\Programs\Hallow Keys\", StringComparison.OrdinalIgnoreCase) >= 0) { why = "refusing the installed Hallow Keys"; return null; }
            var hostDir = Path.Combine(dir, "keys-standin"); Directory.CreateDirectory(hostDir);
            for (int i = 0; ; i++) { try { File.Copy(keysExe, Path.Combine(hostDir, "HallowKeys.exe"), true); break; } catch (IOException) { if (i > 20) throw; Thread.Sleep(500); } }
            var fw = Path.Combine(Environment.GetEnvironmentVariable("WINDIR"), @"Microsoft.NET\Framework64\v4.0.30319");
            var outExe = Path.Combine(hostDir, "keyshost126.exe");
            var psi = new ProcessStartInfo(Path.Combine(fw, "csc.exe"), "/nologo /target:exe \"/out:" + outExe + "\" \"/reference:" + Path.Combine(hostDir, "HallowKeys.exe") + "\" \"/reference:" + Path.Combine(fw, "System.Web.Extensions.dll") + "\" \"/reference:" + Path.Combine(fw, "System.Core.dll") + "\" \"/reference:" + Path.Combine(fw, "System.Runtime.Serialization.dll") + "\" \"" + src + "\"")
                { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
            using (var c = Process.Start(psi)) { var o = c.StandardOutput.ReadToEnd(); c.WaitForExit(); if (c.ExitCode != 0 || !File.Exists(outExe)) { why = "the stand-in didn't build: " + o.Trim(); return null; } }
            return outExe;
        }

        // ---- a small HTTPS server that sees the Host header
        internal class Tls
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
        internal static byte[] Page(string title, string body) { return Encoding.UTF8.GetBytes("<!doctype html><html><head><meta charset=utf-8><title>" + title + "</title><style>body{font:14px Segoe UI;margin:24px;background:#f4f5f7;color:#222}label{display:block;margin:10px 0 4px}input,select{font:14px Segoe UI;padding:6px;width:280px}button{font:14px Segoe UI;padding:6px 14px;margin-top:12px}</style></head><body><h1>" + title + "</h1>" + body + "</body></html>"); }
        internal const string LoginForm = "<form id=f action='/otp.html' method=get><label for=u>Email</label><input id=u name=username autocomplete=username><label for=p>Password</label><input id=p name=password type=password autocomplete=current-password><button id=go type=submit>Sign in</button></form>";
        const string HiddenForm = "<form id=f action='/done.html' method=get><label>Password</label><input id=hu name=username style='opacity:0;position:absolute;left:30px;top:200px'><div style='height:60px'></div><input id=p name=password type=password autocomplete=current-password><button id=go type=submit>Sign in</button></form>";
        internal const string SignupForm = "<form id=f action='/done.html' method=get><label for=u>Email</label><input id=u name=email type=email autocomplete=username><label for=p>New password</label><input id=p type=password autocomplete=new-password><label for=p2>Confirm password</label><input id=p2 type=password autocomplete=new-password><button id=go type=submit>Create account</button></form>";
        const string OtpForm = "<form id=f action='/done.html' method=get><label for=otp>Code from your app</label><input id=otp name=otp autocomplete=one-time-code inputmode=numeric><button type=submit>Verify</button></form>";
        const string CardForm = "<form id=cf><label for=cn>Name on card</label><input id=cn autocomplete=cc-name><label for=cc>Card number</label><input id=cc autocomplete=cc-number><label for=ce>Expiry (MM/YY)</label><input id=ce autocomplete=cc-exp placeholder='MM / YY'><label for=cv>Security code</label><input id=cv autocomplete=cc-csc></form>";
        const string AddressForm = "<form id=af><label for=fn>Full name</label><input id=fn autocomplete=name><label for=em>Email</label><input id=em type=email autocomplete=email><label for=te>Phone</label><input id=te type=tel autocomplete=tel><label for=a1>Address line 1</label><input id=a1 autocomplete=address-line1><label for=pc>Postcode</label><input id=pc autocomplete=postal-code></form>";
        const string UserStep = "<form id=f action='/pass.html' method=get><label for=u>Email</label><input id=u name=email type=email autocomplete=username><button id=go type=submit>Next</button></form>";
        const string PassStep = "<form id=f action='/done.html' method=get><label for=p>Password</label><input id=p name=pw type=password autocomplete=current-password><button id=go type=submit>Sign in</button></form>";

        public static int Main(string exe, string dir)
        {
            exe = Path.GetFullPath(exe);
            var run = Path.Combine(dir, "run"); Directory.CreateDirectory(run);
            Environment.SetEnvironmentVariable("HALLOW_BROWSER_TESTDIR", run);
            try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
            string why; var standin = BuildStandIn(exe, dir, out why);
            if (standin == null) { Info("skipped: needs Hallow Keys' exe to build the Keys stand-in (" + why + ")"); Console.WriteLine("INTEGRATION v126: SKIPPED"); return 0; }
            var cert = TlsServer.TestCert();
            var tls = new Tls(cert); int P = 0;
            tls.Route = (h, path) =>
            {
                if ((h == "shop.test" || h == "solo.test" || h == "other.test") && path == "/login.html") return Page("Sign in", LoginForm);
                if (h == "shop.test" && path == "/hidden.html") return Page("Sign in (hidden box)", HiddenForm);
                if (h == "shop.test" && path == "/signup.html") return Page("Create an account", SignupForm);
                if (h == "shop.test" && path == "/frame.html") return Page("A page with another site's sign-in in a frame", "<p>Top page</p><iframe id=fr src='https://other.test:" + P + "/login.html' width=520 height=330></iframe>");
                if (h == "shop.test" && path == "/user.html") return Page("Sign in - step 1", UserStep);
                if (h == "shop.test" && path == "/pass.html") return Page("Sign in - step 2", PassStep);
                if (path == "/otp.html") return Page("Two-step verification", OtpForm);
                if (path == "/done.html") return Page("Done", "<p>Signed in.</p>");
                if (h == "shop.test" && path == "/checkout.html") return Page("Checkout", CardForm);
                if (h == "shop.test" && path == "/address.html") return Page("Delivery address", AddressForm);
                return null;
            };
            tls.Start(); P = tls.Port;
            var http = new Integration110.Server();
            http.Route = rq => rq.Path.StartsWith("/login.html") ? Tuple.Create(200, "text/html; charset=utf-8", Page("Sign in (http)", LoginForm)) : null;
            http.Start();
            Func<string, string> U = h => "https://" + h + ":" + P;
            var t0 = DateTime.Now; Process br = null;
            var pipe = "HallowKeys.Native." + Environment.UserName + ".test";
            try
            {
                var hp = new ProcessStartInfo(standin) { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, CreateNoWindow = true };
                foreach (var k in hp.EnvironmentVariables.Keys.Cast<string>().Where(k => k.StartsWith("HALLOW_KEYS_", StringComparison.OrdinalIgnoreCase)).ToList()) hp.EnvironmentVariables.Remove(k);
                hp.EnvironmentVariables["HALLOW_KEYS_TESTDIR"] = run;
                hp.EnvironmentVariables["HK126_SITE"] = U("shop.test"); hp.EnvironmentVariables["HK126_SOLO"] = U("solo.test"); hp.EnvironmentVariables["HK126_OTHER"] = U("other.test");
                host = Process.Start(hp); try { host.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
                var ready = host.StandardOutput.ReadLine() ?? "";
                Ok(ready.StartsWith("ready " + pipe), "the Keys stand-in (Hallow Keys' own pipe code, a made-up vault in the test folder) is up: " + ready);
                Host("hello");   // the writer's first line can carry a byte-order mark the stand-in doesn't read as one - nothing hangs on this line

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

                Func<int, string, string> boxAt = (tab, id) => Eval(tab, "(function(){var r=document.getElementById('" + id + "').getBoundingClientRect();return (r.left+12)+' '+(r.top+r.height/2);})()") ?? "";
                Action<int, string> click = (tab, id) => { Cmd("test-k3-click " + boxAt(tab, id)); Thread.Sleep(250); };
                Func<int, Dictionary<string, object>> listAfter = shown0 => Wait(K6, s => I(s, "shown") > shown0 && B(s, "open"), 5000);
                Func<int, string, string> vals = (tab, ids) => Eval(tab, "['" + ids.Replace(",", "','") + "'].map(function(i){return document.getElementById(i).value}).join('|')");
                var st0 = K6();
                Ok(B(st0, "inline") && !B(st0, "fillOnLoad") && B(st0, "suggestGen"), "defaults: the list on, fill on page load OFF, strong passwords on: " + js.Serialize(st0));

                // ================= fill on page load: off by default
                int t1 = Open(U("solo.test") + "/login.html");
                Wait(K3, s => I(s, "logins") == 1, 8000); Thread.Sleep(1200);
                Ok(vals(t1, "u,p") == "|" && I(K6(), "auto") == 0, "a page with exactly one login: nothing is filled by itself (fill on page load is off by default)");

                // ================= the list: on focus, pick fills
                var html0 = Eval(t1, "document.documentElement.outerHTML.length+'|'+document.querySelectorAll('*').length");
                var shown = I(K6(), "shown");
                click(t1, "u");
                var s1 = listAfter(shown);
                Ok(B(s1, "open") && S(s1, "kind") == "login" && L(s1, "rows").SequenceEqual(new[] { "login|solo@example.test|Solo Site" }) && S(s1, "origin") == U("solo.test"), "clicking into the email box opens the list (the login's username and title, the origin pinned): " + js.Serialize(L(s1, "rows")));
                var html1 = Eval(t1, "document.documentElement.outerHTML.length+'|'+document.querySelectorAll('*').length");
                Ok(html1 == html0 && Eval(t1, "document.documentElement.outerHTML.indexOf('solo@example.test')+'|'+document.documentElement.outerHTML.indexOf('Solo Site')") == "-1|-1" && vals(t1, "u,p") == "|", "the list isn't in the page: the page's DOM is unchanged and has neither the username nor the title, and nothing is filled yet");
                Cmd("test-k6-touch");   // as if the list had just appeared (or moved)
                var nowPick = Val(Cmd("test-k6-picknow 0")) ?? "";
                Ok(nowPick.StartsWith("ignored") && vals(t1, "u,p") == "|", "a click right as the list appears is ignored: " + nowPick);
                var p1 = Pick(0);
                Ok(p1.StartsWith("Filled solo@example.test") && vals(t1, "u,p") == "solo@example.test|made-up-solo-PW-126", "picking the login fills the username and password: " + p1);
                Ok(!B(K6(), "open"), "the list closes after a pick");
                Eval(t1, "document.getElementById('u').value='';document.getElementById('p').value='';'ok'");
                shown = I(K6(), "shown"); click(t1, "p");
                var s1b = listAfter(shown);
                Ok(S(s1b, "kind") == "login" && L(s1b, "rows").Count == 1, "the password box opens the list too");
                Pick(0);
                Ok(vals(t1, "u,p") == "solo@example.test|made-up-solo-PW-126", "...and picking from it fills both boxes");

                // ================= fill on page load, when turned on
                Cmd("test-k6-set fillload on");
                Eval(t1, "document.getElementById('u').value='';document.getElementById('p').value='';'ok'");
                Go(t1, U("solo.test") + "/login.html");
                var auto = Wait(K6, s => I(s, "auto") >= 1, 8000);
                Ok(I(auto, "auto") == 1 && vals(t1, "u,p") == "solo@example.test|made-up-solo-PW-126" && Tabs()[t1]["url"].ToString().Contains("/login.html"), "\"Fill logins automatically\" on: the only login is filled on page load (and not sent): " + S(auto, "toast"));
                int t2 = Open(U("shop.test") + "/login.html");
                Wait(K3, s => I(s, "logins") == 2, 8000); Thread.Sleep(1200);
                Ok(vals(t2, "u,p") == "|" && I(K6(), "auto") == 1, "...but never with two logins for the site");
                Cmd("test-k6-set fillload off");

                // ================= two logins, the 2FA code after a login
                shown = I(K6(), "shown"); click(t2, "u");
                var s2 = listAfter(shown);
                Ok(L(s2, "rows").SequenceEqual(new[] { "login|second@example.test|Test Shop (second account)", "login|shopper@example.test|Test Shop" }) || L(s2, "rows").SequenceEqual(new[] { "login|shopper@example.test|Test Shop", "login|second@example.test|Test Shop (second account)" }), "two logins in the list: " + js.Serialize(L(s2, "rows")));
                var idx = L(s2, "rows").FindIndex(r => r.Contains("shopper@"));
                var p2 = Pick(idx);
                Ok(p2.StartsWith("Filled shopper@example.test") && vals(t2, "u,p") == "shopper@example.test|made-up-shop-PW-126" && S(K3(), "totpNext") == "shopper@example.test", "picking a login with a 2FA key fills it; its code waits for the next page (as from the key menu): " + p2);

                // ================= locked: "Unlock Hallow Keys"
                Host("lock");
                Go(t2, U("shop.test") + "/login.html"); Thread.Sleep(800);
                shown = I(K6(), "shown"); click(t2, "u");
                var s3 = listAfter(shown);
                Ok(L(s3, "rows").Count == 1 && L(s3, "rows")[0].StartsWith("unlock|Unlock Hallow Keys") && S(s3, "head") == "Hallow Keys is locked", "Hallow Keys locked: the list offers \"Unlock Hallow Keys\": " + js.Serialize(L(s3, "rows")));
                var log0 = HostLog().Count(x => x == "open asked");
                var p3 = Pick(0);
                Ok(p3.StartsWith("Opening Hallow Keys") && HostLog().Count(x => x == "open asked") == log0 + 1 && vals(t2, "u,p") == "|", "picking it asks Hallow Keys to open (nothing is filled): " + p3);
                Host("unlock");
                var un = Wait(() => K6(), s => !B(s, "locked"), 8000);
                Ok(!B(un, "locked"), "once Keys is unlocked the page is looked at again");

                // ================= Keys' switches and the browser's own
                Host("set logins off");
                Go(t2, U("shop.test") + "/login.html"); Thread.Sleep(800);
                shown = I(K6(), "shown"); click(t2, "u"); Thread.Sleep(1200);
                var s4 = K6();
                Ok(I(s4, "shown") == shown && !B(s4, "open") && S(s4, "why").Contains("Login autofill is off"), "Keys' \"Logins\" switch off: no list (" + S(s4, "why") + ")");
                Host("set logins on");
                Cmd("test-k6-set inline off");
                Go(t2, U("shop.test") + "/login.html"); Thread.Sleep(800);
                shown = I(K6(), "shown"); click(t2, "u"); Thread.Sleep(1000);
                Ok(I(K6(), "shown") == shown && !B(K6(), "open"), "the browser's own \"Suggest logins\" off: no list");
                Cmd("test-k6-set inline on");

                // ================= hidden boxes
                int t3 = Open(U("shop.test") + "/hidden.html"); Wait(K3, s => I(s, "logins") == 2, 8000); Thread.Sleep(300);
                shown = I(K6(), "shown"); click(t3, "hu"); Thread.Sleep(1000);
                Ok(I(K6(), "shown") == shown, "an invisible box (opacity 0) never opens the list");
                click(t3, "p"); listAfter(shown);
                var p5 = Pick(0);
                Ok(p5.StartsWith("Filled") && vals(t3, "hu,p").StartsWith("|made-up-") , "picking for the visible password box fills it - the invisible username box stays empty: " + p5);

                // ================= another site's sign-in in a frame
                int t4 = Open(U("shop.test") + "/frame.html"); Thread.Sleep(1500);
                var fr = Eval(t4, "(function(){var r=document.getElementById('fr').getBoundingClientRect();return r.left+' '+r.top;})()") ?? "0 0";
                var inner = FEval(t4, "(function(){var r=document.getElementById('u').getBoundingClientRect();return (r.left+12)+' '+(r.top+r.height/2);})()") ?? "";
                shown = I(K6(), "shown");
                if (inner.Contains(" ")) { var a = fr.Split(' '); var b = inner.Split(' '); Cmd("test-k3-click " + (double.Parse(a[0], System.Globalization.CultureInfo.InvariantCulture) + double.Parse(b[0], System.Globalization.CultureInfo.InvariantCulture)).ToString(System.Globalization.CultureInfo.InvariantCulture) + " " + (double.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture) + double.Parse(b[1], System.Globalization.CultureInfo.InvariantCulture)).ToString(System.Globalization.CultureInfo.InvariantCulture)); }
                Thread.Sleep(1200);
                Ok(inner.Contains(" ") && I(K6(), "shown") == shown, "clicking into another site's sign-in form in a frame: no list (frames never get one): frame box at " + inner);
                FEval(t4, "try{chrome.webview.postMessage('hallow:kf\\t'+JSON.stringify({e:'focus',k:'login',r:[10,10,200,30],s:1}))}catch(e){}'ok'"); Thread.Sleep(1000);
                Ok(I(K6(), "shown") == shown && FEval(t4, "document.getElementById('u').value+'|'+document.getElementById('p').value") == "|", "the frame faking the message: no list, nothing filled");
                int t5 = Open(U("other.test") + "/login.html"); Wait(K3, s => I(s, "logins") == 1, 8000);
                shown = I(K6(), "shown"); click(t5, "u");
                var s5 = listAfter(shown);
                Ok(L(s5, "rows").SequenceEqual(new[] { "login|other@example.test|Other Site" }), "the same sign-in form as the site's own page does get its list (control): " + js.Serialize(L(s5, "rows")));
                Cmd("test-k6-close");
                // a page faking the message for itself: at most its own site's list, nothing filled
                shown = I(K6(), "shown");
                Eval(t5, "chrome.webview.postMessage('hallow:kf\\t'+JSON.stringify({e:'focus',k:'login',r:[10,10,200,30],s:9}));'ok'");
                var s5b = listAfter(shown);
                Ok(L(s5b, "rows").SequenceEqual(new[] { "login|other@example.test|Other Site" }) && vals(t5, "u,p") == "|", "a page faking the message can at most open its own site's list - nothing is filled without a pick");
                for (int i = 0; i < 30; i++) Eval(t5, "chrome.webview.postMessage('hallow:kf\\t'+JSON.stringify({e:'focus',k:'login',r:[10,10,200,30],s:" + (20 + i) + "}));'ok'");
                Thread.Sleep(800);
                Ok(S(K6(), "why").Contains("too many"), "...and can't flood the browser with lists (" + S(K6(), "why") + ")");
                Cmd("test-k6-close");

                // ================= 2FA codes
                Go(t2, U("shop.test") + "/otp.html"); Thread.Sleep(1500);
                Eval(t2, "document.getElementById('otp').value='';'ok'");
                shown = I(K6(), "shown"); click(t2, "otp");
                var s6 = listAfter(shown);
                Ok(L(s6, "rows").SequenceEqual(new[] { "otp|shopper@example.test|2FA code  ·  Test Shop" }), "a 2FA box: the list offers the login's 2FA code: " + js.Serialize(L(s6, "rows")));
                var p6 = Pick(0); var code = S(Host("code"), "code"); var got = Eval(t2, "document.getElementById('otp').value");
                Ok(p6.StartsWith("Filled the 2FA code") && got.Length == 6 && (got == code || DateTime.UtcNow.Second % 30 < 3), "picking it fills the current code: " + p6 + " (" + got + " / " + code + ")");

                // ================= cards: number / name / expiry, then the security code on a second pick
                int t6 = Open(U("shop.test") + "/checkout.html"); Wait(K3, s => L(s, "cards").Count == 2, 8000);
                shown = I(K6(), "shown"); click(t6, "cc");
                var s7 = listAfter(shown);
                Ok(L(s7, "rows").SequenceEqual(new[] { "card|Everyday Visa|Visa •••• 1111", "card|Spare Mastercard|Mastercard •••• 4444" }), "a card box: the list shows the cards (titles and the last 4 digits only): " + js.Serialize(L(s7, "rows")));
                Ok(Eval(t6, "document.documentElement.outerHTML.indexOf('4111')") == "-1" && Eval(t6, "document.querySelector('[data-hallow-keys]')?'chip':'none'") == "none", "nothing of the cards is in the page (and no chip: the list replaces it)");
                var p7 = Pick(0);
                Ok(p7.StartsWith("Filled Everyday Visa") && vals(t6, "cn,cc,ce,cv") == "Alex Example|4111111111111111|08 / 29|", "first pick: name, number and expiry - not the security code: " + p7 + " -> " + vals(t6, "cn,cc,ce,cv"));
                var s7b = K6();
                Ok(B(s7b, "open") && L(s7b, "rows").SequenceEqual(new[] { "cvc|Fill the security code|Everyday Visa" }), "the list opens again with only \"Fill the security code\": " + js.Serialize(L(s7b, "rows")));
                var p7b = Pick(0);
                Ok(p7b == "Filled the security code." && Eval(t6, "document.getElementById('cv').value") == "123", "second pick: the security code: " + p7b);

                // ================= contact info
                int t7 = Open(U("shop.test") + "/address.html"); Wait(K3, s => L(s, "contacts").Count == 1, 8000);
                shown = I(K6(), "shown"); click(t7, "fn");
                var s8 = listAfter(shown);
                Ok(L(s8, "rows").SequenceEqual(new[] { "identity|Home|Alex Example - alex@example.test" }), "a contact box: the list offers the Identity item: " + js.Serialize(L(s8, "rows")));
                var p8 = Pick(0);
                Ok(p8.StartsWith("Filled contact info") && vals(t7, "fn,em,te,a1,pc") == "Alex Example|alex@example.test|+44 20 7946 0000|1 Test Street, Flat 2|TE1 1ST", "picking it fills name, email, phone and address: " + vals(t7, "fn,em,te,a1,pc"));
                Host("set contacts off");
                Go(t7, U("shop.test") + "/address.html"); Thread.Sleep(800);
                shown = I(K6(), "shown"); click(t7, "em"); Thread.Sleep(1200);
                Ok(I(K6(), "shown") == shown, "Keys' \"Contact info\" switch off: no list");
                Host("set contacts on");

                // ================= a strong password, then "Save to Hallow Keys?" after the form is sent
                int t8 = Open(U("shop.test") + "/signup.html"); Wait(K3, s => I(s, "logins") == 2, 8000); Thread.Sleep(300);
                shown = I(K6(), "shown"); click(t8, "p");
                var s9 = listAfter(shown);
                Ok(L(s9, "rows").SequenceEqual(new[] { "gen|Use a strong password|(20 characters)" }) && vals(t8, "p,p2") == "|", "a new-password box: \"Use a strong password\" (nothing in the page before the pick): " + js.Serialize(L(s9, "rows")));
                var p9 = Pick(0);
                var gp = Eval(t8, "document.getElementById('p').value"); var gp2 = Eval(t8, "document.getElementById('p2').value");
                Ok(p9.StartsWith("Filled a strong password") && gp == gp2 && KeysInline.Strong(gp) && gp.Length == 20, "picking it fills the new password and its confirm box (20 characters, every kind): " + p9);
                Eval(t8, "document.getElementById('u').value='new.player@example.test';'ok'");
                var offers0 = I(Login(), "offers");
                click(t8, "go");
                var lg = Wait(Login, d => B(d, "pending"), 8000);
                Ok(B(lg, "pending") && S(lg, "state") == "new" && S(lg, "user") == "new.player@example.test" && I(lg, "offers") == offers0 + 1, "after the sign-up form is sent: \"Save to Hallow Keys?\" for the new login: " + js.Serialize(lg));
                var count0 = I(Host("count"), "logins");
                var sv = Val(Cmd("test-x-loginanswer save")) ?? "";
                Ok(sv == "new" && I(Host("count"), "logins") == count0 + 1 && HostLog().Any(x => x.StartsWith("saved: ")), "Save keeps it in Hallow Keys (one more login there): " + sv);

                // update a changed password
                Go(t2, U("shop.test") + "/login.html"); Thread.Sleep(800);
                Eval(t2, "document.getElementById('u').value='second@example.test';document.getElementById('p').value='made-up-changed-PW';'ok'");
                offers0 = I(Login(), "offers"); click(t2, "go");
                var lg2 = Wait(Login, d => B(d, "pending"), 8000);
                Ok(S(lg2, "state") == "update" && S(lg2, "user") == "second@example.test", "a changed password: \"Update the password in Hallow Keys?\": " + js.Serialize(lg2));
                Ok((Val(Cmd("test-x-loginanswer later")) ?? "") == "later", "Not now saves nothing");
                // Keys' "Offer to update" off
                Host("set saveUpdate off");
                Go(t2, U("shop.test") + "/login.html"); Thread.Sleep(800);
                Eval(t2, "document.getElementById('u').value='second@example.test';document.getElementById('p').value='made-up-changed-PW-2';'ok'");
                offers0 = I(Login(), "offers"); click(t2, "go"); Thread.Sleep(2500);
                Ok(I(Login(), "offers") == offers0 && !B(Login(), "pending") && S(Login(), "note").Contains("off"), "Keys' \"Offer to update a changed password\" off: not offered (" + S(Login(), "note") + ")");
                Host("set saveUpdate on");
                // Keys' "Offer to save new logins" off
                Host("set saveNew off");
                Go(t2, U("shop.test") + "/login.html"); Thread.Sleep(800);
                Eval(t2, "document.getElementById('u').value='someone.new@example.test';document.getElementById('p').value='made-up-new-PW-1';'ok'");
                offers0 = I(Login(), "offers"); click(t2, "go"); Thread.Sleep(2500);
                Ok(I(Login(), "offers") == offers0 && !B(Login(), "pending"), "Keys' \"Offer to save new logins\" off: not offered");
                Host("set saveNew on");
                // Never for this site
                Go(t2, U("shop.test") + "/login.html"); Thread.Sleep(800);
                Eval(t2, "document.getElementById('u').value='someone.else@example.test';document.getElementById('p').value='made-up-new-PW-2';'ok'");
                click(t2, "go"); Wait(Login, d => B(d, "pending"), 8000);
                Ok((Val(Cmd("test-x-loginanswer never")) ?? "") == "never" && L(Login(), "never").Count == 1, "Never for this site is remembered: " + js.Serialize(L(Login(), "never")));
                Go(t2, U("shop.test") + "/login.html"); Thread.Sleep(800);
                Eval(t2, "document.getElementById('u').value='someone.third@example.test';document.getElementById('p').value='made-up-new-PW-3';'ok'");
                offers0 = I(Login(), "offers"); click(t2, "go"); Thread.Sleep(2500);
                Ok(I(Login(), "offers") == offers0 && S(Login(), "note") == "never for this site", "...and that site is never offered again");
                Cmd("test-x-set never x");
                // a "username first" sign-in: the username from step 1 goes with the password from step 2
                Go(t2, U("shop.test") + "/user.html"); Thread.Sleep(800);
                Eval(t2, "document.getElementById('u').value='two.step@example.test';'ok'");
                click(t2, "go");
                Wait(Tabs, t => S(t[t2], "url").Contains("/pass.html") && (bool)t[t2]["ready"], 10000); Thread.Sleep(800);
                Eval(t2, "document.getElementById('p').value='made-up-two-step-PW';'ok'");
                click(t2, "go");
                var lg3 = Wait(Login, d => B(d, "pending"), 8000);
                Ok(S(lg3, "state") == "new" && S(lg3, "user") == "two.step@example.test", "a username-first sign-in: the offer has the username from the page before: " + js.Serialize(lg3));
                Cmd("test-x-loginanswer later");

                // ================= http
                int t9 = Open("http://127.0.0.1:" + http.Port + "/login.html"); Thread.Sleep(1500);
                shown = I(K6(), "shown"); click(t9, "u"); Thread.Sleep(1200);
                // 1.30: since 1.29.2 a sign-in page with no logins for it gets the list's "No logins saved" view (search, the options) - the rule
                // here is that no https login is offered or filled on an http page
                var k9 = K6(); var r9 = L(k9, "rows");
                Ok((I(k9, "shown") == shown || !r9.Any(x => x.StartsWith("login|"))) && vals(t9, "u,p") == "|", "an http page: no login offered or filled (Hallow Keys never sends an https login to an http page): " + js.Serialize(r9));

                // ================= Settings > Passwords
                var al = J(Cmd("test-k6-allowed"));
                Ok(S(al, "state") == "ready" && B(al, "logins") && B(al, "cards") && B(al, "contacts"), "Settings > Passwords shows what Keys allows: " + js.Serialize(al));
                Host("set cards off"); var al2 = J(Cmd("test-k6-allowed")); Host("set cards on");
                Ok(S(al2, "state") == "ready" && !B(al2, "cards") && B(al2, "logins"), "...and a switched-off kind: " + js.Serialize(al2));
                Host("lock"); var al3 = J(Cmd("test-k6-allowed")); Host("unlock");
                Ok(S(al3, "state") == "locked", "...and a locked Keys");
                var set = string.Join("; ", js.Deserialize<List<string>>(Val(Cmd("test-k6-settings")) ?? "[]"));
                Ok(set.Contains("Suggest logins under the box I click=on") && set.Contains("Fill logins automatically when there's exactly one match=off") && set.Contains("Suggest a strong password in sign-up boxes=on"), "the Passwords card's switches: " + set);

                // ================= nothing secret kept
                var secrets = new[] { "made-up-shop-PW-126", "made-up-solo-PW-126", "made-up-second-PW-126", "4111111111111111", gp };
                Ok(!Directory.GetFiles(run, "*", SearchOption.AllDirectories).Where(f => !f.Contains("k126vault") && !f.Contains("keys-standin") && new FileInfo(f).Length < 4000000 && !f.EndsWith(".exe") && !f.EndsWith(".dll")).Any(f => { try { var t = File.ReadAllText(f); return secrets.Any(x => !string.IsNullOrEmpty(x) && t.Contains(x)); } catch { return false; } }), "no password, generated password or card number in the browser's own files");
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
