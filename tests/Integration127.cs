// Hallow Browser 1.27 - integration test "v127": Hallow Keys 2.23's "generate", "prefs" and learn as you go ("add-website"), against a
// Keys stand-in that runs Hallow Keys 2.23's OWN pipe code (tests\keys-standin\KeysHost127.cs, a made-up vault in the test folder) - and
// then the fallbacks against an OLDER Keys' own pipe code (1.26's stand-in built on a Hallow Keys 2.22 exe named by
// HALLOW_BROWSER_TEST_KEYSEXE_OLD; skipped without it). Local HTTPS test sites with made-up names (*.test, self-signed, host rules map them to
// 127.0.0.1). Off-screen and muted like the others; the real Hallow Keys, its vault and its pipe are never used. Clicks into pages are
// trusted DevTools input; the key's click and the prompt's buttons run through the same code (test-k7-keymenu / test-k7-answer).
//   BrowserTests.exe --integration <HallowBrowser.exe> <work folder> v127
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Web.Script.Serialization;

namespace HallowBrowser.Tests
{
    public static class Integration127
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
        static Dictionary<string, object> K6() { return J(Cmd("test-k6-state")); }
        static Dictionary<string, object> K7() { return J(Cmd("test-k7-state")); }
        static Dictionary<string, object> Login() { return J(Cmd("test-x-login")); }
        static string Menu() { return Val(Cmd("test-k7-keymenu")) ?? ""; }
        static string Answer(string a) { return Val(Cmd("test-k7-answer " + a)) ?? ""; }
        static List<string> L(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o is System.Collections.ArrayList ? ((System.Collections.ArrayList)o).Cast<object>().Select(x => x == null ? "" : x.ToString()).ToList() : new List<string>(); }
        static string S(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o != null ? o.ToString() : ""; }
        static int I(Dictionary<string, object> d, string k) { int n; return int.TryParse(S(d, k), out n) ? n : -99; }
        static bool B(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o is bool && (bool)o; }
        static bool? NB(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o is bool ? (bool?)(bool)o : null; }

        // ---- the Keys stand-in (one at a time)
        static Process host;
        static Dictionary<string, object> Host(string cmd)
        {
            lock (typeof(Integration127))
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
        static string BuildStandIn(string keysExe, string src, string hostDir, string name, out string why)
        {
            why = null;
            if (string.IsNullOrEmpty(keysExe) || !File.Exists(keysExe)) { why = "no " + keysExe; return null; }
            if (!File.Exists(src)) { why = "no " + src; return null; }
            if (keysExe.IndexOf(@"\Programs\Hallow Keys\", StringComparison.OrdinalIgnoreCase) >= 0) { why = "refusing the installed Hallow Keys"; return null; }
            Directory.CreateDirectory(hostDir);
            for (int i = 0; ; i++) { try { File.Copy(keysExe, Path.Combine(hostDir, "HallowKeys.exe"), true); break; } catch (IOException) { if (i > 20) throw; Thread.Sleep(500); } }
            var fw = Path.Combine(Environment.GetEnvironmentVariable("WINDIR"), @"Microsoft.NET\Framework64\v4.0.30319");
            var outExe = Path.Combine(hostDir, name);
            var psi = new ProcessStartInfo(Path.Combine(fw, "csc.exe"), "/nologo /target:exe \"/out:" + outExe + "\" \"/reference:" + Path.Combine(hostDir, "HallowKeys.exe") + "\" \"/reference:" + Path.Combine(fw, "System.Web.Extensions.dll") + "\" \"/reference:" + Path.Combine(fw, "System.Core.dll") + "\" \"/reference:" + Path.Combine(fw, "System.Runtime.Serialization.dll") + "\" \"" + src + "\"")
                { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
            using (var c = Process.Start(psi)) { var o = c.StandardOutput.ReadToEnd(); c.WaitForExit(); if (c.ExitCode != 0 || !File.Exists(outExe)) { why = "the stand-in didn't build: " + o.Trim(); return null; } }
            return outExe;
        }
        static Process StartHost(string exe, string run, Dictionary<string, string> env)
        {
            var hp = new ProcessStartInfo(exe) { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, CreateNoWindow = true };
            foreach (var k in hp.EnvironmentVariables.Keys.Cast<string>().Where(k => k.StartsWith("HALLOW_KEYS_", StringComparison.OrdinalIgnoreCase)).ToList()) hp.EnvironmentVariables.Remove(k);
            hp.EnvironmentVariables["HALLOW_KEYS_TESTDIR"] = run;
            foreach (var kv in env) hp.EnvironmentVariables[kv.Key] = kv.Value;
            var p = Process.Start(hp); try { p.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
            return p;
        }
        static void StopHost() { try { if (host != null && !host.HasExited) { try { host.StandardInput.WriteLine("quit"); } catch { } if (!host.WaitForExit(3000)) host.Kill(); } } catch { } host = null; }

        public static int Main(string exe, string dir)
        {
            exe = Path.GetFullPath(exe);
            var run = Path.Combine(dir, "run"); Directory.CreateDirectory(run);
            Environment.SetEnvironmentVariable("HALLOW_BROWSER_TESTDIR", run);
            try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
            var repo = Path.GetDirectoryName(exe);
            var keysExe = Environment.GetEnvironmentVariable("HALLOW_BROWSER_TEST_KEYSEXE");
            if (string.IsNullOrEmpty(keysExe)) keysExe = Path.Combine(Path.GetDirectoryName(repo), "HallowKeys", "HallowKeys.exe");
            string why; var standin = BuildStandIn(keysExe, Path.Combine(repo, "tests", "keys-standin", "KeysHost127.cs"), Path.Combine(dir, "keys-standin"), "keyshost127.exe", out why);
            if (standin == null) { Info("skipped: needs Hallow Keys 2.23's exe to build the Keys stand-in (" + why + ")"); Console.WriteLine("INTEGRATION v127: SKIPPED"); return 0; }
            var oldExe = Environment.GetEnvironmentVariable("HALLOW_BROWSER_TEST_KEYSEXE_OLD");
            string whyOld = null; var oldStandin = string.IsNullOrEmpty(oldExe) ? null : BuildStandIn(oldExe, Path.Combine(repo, "tests", "keys-standin", "KeysHost126.cs"), Path.Combine(dir, "keys-standin-old"), "keyshost126.exe", out whyOld);
            if (oldStandin == null) Info("the older-Keys part is skipped: " + (string.IsNullOrEmpty(oldExe) ? "HALLOW_BROWSER_TEST_KEYSEXE_OLD isn't set (a Hallow Keys 2.22 exe)" : whyOld));

            var cert = TlsServer.TestCert();
            var tls = new Integration126.Tls(cert); int P = 0;
            var sites = new[] { "shop.test", "learn.test", "learn2.test", "learn3.test", "learn4.test", "learn5.test", "forum.test", "club.test", "moved.test", "fakebank.test", "framed.test" };
            tls.Route = (h, path) =>
            {
                if (sites.Contains(h) && path == "/login.html") return Integration126.Page("Sign in", Integration126.LoginForm.Replace("method=get", "method=post"));   // posted: the made-up passwords never land in an address
                if (h == "shop.test" && path == "/signup.html") return Integration126.Page("Create an account", Integration126.SignupForm);
                if (h == "shop.test" && path == "/frame.html") return Integration126.Page("A page with another site's sign-in in a frame", "<p>Top page</p><iframe id=fr src='https://framed.test:" + P + "/login.html' width=520 height=330></iframe>");
                if (path == "/otp.html" || path == "/done.html") return Integration126.Page("Welcome", "<p>Signed in.</p>");
                return null;
            };
            tls.Start(); P = tls.Port;
            Func<string, string> U = h => "https://" + h + ":" + P;
            var t0 = DateTime.Now; Process br = null;
            var pipe = "HallowKeys.Native." + Environment.UserName + ".test";
            try
            {
                host = StartHost(standin, run, new Dictionary<string, string> { { "HK127_SHOP", U("shop.test") } });
                var ready = host.StandardOutput.ReadLine() ?? "";
                Ok(ready.StartsWith("ready " + pipe), "the Keys stand-in (Hallow Keys 2.23's own pipe code, a made-up vault in the test folder) is up: " + ready);
                Host("hello");

                var psi = new ProcessStartInfo(exe, "") { UseShellExecute = false };
                psi.EnvironmentVariables["HALLOW_BROWSER_TESTDIR"] = run;
                psi.EnvironmentVariables["HALLOW_BROWSER_OFFSCREEN"] = "1";
                psi.EnvironmentVariables["HALLOW_BROWSER_HOSTRULES"] = "MAP *.test 127.0.0.1";
                psi.EnvironmentVariables["HALLOW_BROWSER_IGNORE_CERTS"] = "1";
                psi.EnvironmentVariables["HALLOW_BROWSER_KEYS_PIPE"] = pipe;
                psi.EnvironmentVariables["HALLOW_BROWSER_KEYS_INSTALLED"] = "1";
                br = Process.Start(psi); try { br.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
                var ping = Wait(() => Cmd("ping", 2000), r => r != null && r.StartsWith("ok"), 25000);
                Ok(ping != null && ping.Contains("\"version\":\"" + Program.Version + "\""), "browser answers ping: " + ping);   // 1.28: the running version (as the older suites)
                Wait(Tabs, t => t.Count >= 1 && (bool)t[0]["ready"], 30000); Thread.Sleep(800);

                Func<int, string, string> boxAt = (tab, id) => Eval(tab, "(function(){var r=document.getElementById('" + id + "').getBoundingClientRect();return (r.left+12)+' '+(r.top+r.height/2);})()") ?? "";
                Action<int, string> click = (tab, id) => { Cmd("test-k3-click " + boxAt(tab, id)); Thread.Sleep(250); };
                Func<int, Dictionary<string, object>> listAfter = shown0 => Wait(K6, s => I(s, "shown") > shown0 && B(s, "open"), 6000);
                Func<int, string, string> vals = (tab, ids) => Eval(tab, "['" + ids.Replace(",", "','") + "'].map(function(i){return document.getElementById(i).value}).join('|')");
                Func<int, string, string, Dictionary<string, object>> signIn = (tab, user, pw) =>
                {
                    Eval(tab, "document.getElementById('u').value=" + js.Serialize(user) + ";document.getElementById('p').value=" + js.Serialize(pw) + ";'ok'");
                    var shown0 = I(K7(), "shown"); var offs0 = I(Login(), "offers");
                    click(tab, "go");
                    return Wait(K7, s => I(s, "shown") > shown0 || I(Login(), "offers") > offs0, 8000);
                };
                Func<string, List<string>> urls = title => L(Host("urls " + title), "urls");

                // ================= "generate": Hallow Keys' own generator settings
                int t1 = Open(U("shop.test") + "/signup.html"); Thread.Sleep(600);
                var gens0 = I(Host("gens"), "waiting");
                var shown = I(K6(), "shown"); click(t1, "p");
                var s1 = listAfter(shown);
                Ok(L(s1, "rows").SequenceEqual(new[] { "gen|Use a strong password|(20 characters)" }) && S(K7(), "gen") == "keys" && S(K7(), "kfNote").StartsWith("From Hallow Keys"), "a new-password box: \"Use a strong password\" comes from Hallow Keys' generator (20 characters, its default): " + js.Serialize(L(s1, "rows")) + " / " + S(K7(), "gen"));
                Ok(I(Host("gens"), "waiting") == gens0 + 1, "Hallow Keys holds the one it handed out (not in its history yet)");
                Cmd("test-k6-close"); shown = I(K6(), "shown"); click(t1, "p2"); listAfter(shown);
                Ok(I(Host("gens"), "waiting") == gens0 + 1, "...and the same page load asks only once");
                Cmd("test-k6-close"); shown = I(K6(), "shown"); click(t1, "p"); listAfter(shown);
                var p1 = Val(Cmd("test-k6-pick 0")) ?? "";
                var gp = Eval(t1, "document.getElementById('p').value"); var gp2 = Eval(t1, "document.getElementById('p2').value");
                Ok(p1.StartsWith("Filled a strong password") && gp == gp2 && gp.Length == 20 && KeysInline.Strong(gp), "picking it fills the box and its confirm box with Keys' password: " + p1);
                // a passphrase when that's what Keys' generator is set to
                Host("set words on");
                Go(t1, U("shop.test") + "/signup.html"); Thread.Sleep(500);
                shown = I(K6(), "shown"); click(t1, "p"); var s1b = listAfter(shown);
                // 1.28.4: the password filled above isn't saved yet, so "You made a password here - save it" comes first; the new one is the "gen" row
                var genRow = L(s1b, "rows").FindIndex(x => x.StartsWith("gen|"));
                Ok(genRow == 1 && L(s1b, "rows")[0].StartsWith("gensave|"), "1.28.4: the unsaved strong password from before is the list's first row: " + js.Serialize(L(s1b, "rows")));
                var p1b = Val(Cmd("test-k6-pick " + genRow)) ?? "";
                var pp = Eval(t1, "document.getElementById('p').value");
                Ok(p1b.StartsWith("Filled") && pp.Count(ch => ch == '-') >= 4 && pp == Eval(t1, "document.getElementById('p2').value"), "Keys set to passphrases: the list offers a passphrase (" + pp.Split('-').Length + " words): " + js.Serialize(L(s1b, "rows")));
                Host("set words off");
                var hist0 = I(Host("genhist"), "saved");
                Eval(t1, "document.getElementById('u').value='new.player@example.test';'ok'");
                var offers0 = I(Login(), "offers"); click(t1, "go");
                var lg = Wait(Login, d => B(d, "pending"), 8000);
                var sv = Val(Cmd("test-x-loginanswer save")) ?? "";
                Ok(B(lg, "pending") && sv == "new" && I(Host("genhist"), "saved") == hist0 + 1, "saved through \"Save to Hallow Keys?\": Keys records the generated password in its generator history (" + sv + ", " + I(Host("genhist"), "saved") + ")");
                // locked: 1.26's recipe on this PC
                Host("lock");
                Go(t1, U("shop.test") + "/signup.html"); Thread.Sleep(500);
                shown = I(K6(), "shown"); click(t1, "p"); var s1c = listAfter(shown);
                Ok(L(s1c, "rows").SequenceEqual(new[] { "gen|Use a strong password|(20 characters)" }) && S(K7(), "gen").StartsWith("local (Hallow Keys is locked") && S(K7(), "kfNote").StartsWith("Made on this PC"), "Keys locked: the strong password is made on this PC (1.26's recipe): " + S(K7(), "gen"));
                var p1c = Val(Cmd("test-k6-pick 0")) ?? "";
                Ok(p1c.StartsWith("Filled") && KeysInline.Strong(Eval(t1, "document.getElementById('p').value")), "...and fills the same way");
                Host("unlock");

                // ================= "prefs": all of Keys' switches in Settings > Passwords
                var a1 = J(Cmd("test-k7-allowed"));
                Ok(B(a1, "fromPrefs") && S(a1, "state") == "ready" && NB(a1, "logins") == true && NB(a1, "totp") == true && NB(a1, "cards") == true && NB(a1, "contacts") == false && NB(a1, "instant") == false && NB(a1, "saveNew") == true && NB(a1, "saveUpdate") == true, "Settings > Passwords shows Keys' own switches (Keys' defaults): " + js.Serialize(L(a1, "lines")));
                Host("set instant on"); Host("set saveNew off"); Host("set totp off");
                var a2 = J(Cmd("test-k7-allowed"));
                Ok(NB(a2, "instant") == true && NB(a2, "saveNew") == false && NB(a2, "totp") == false && L(a2, "lines").Contains("Instant login: on") && L(a2, "lines").Contains("Offer to save new logins: off in Hallow Keys") && L(a2, "lines").Contains("2FA codes: off in Hallow Keys"), "...and follows them (Instant login on, offers to save new logins off, 2FA codes off): " + js.Serialize(L(a2, "lines")));
                Host("set instant off"); Host("set saveNew on"); Host("set totp on");
                Host("lock"); var a3 = J(Cmd("test-k7-allowed")); Host("unlock");
                Ok(S(a3, "state") == "locked" && B(a3, "fromPrefs") && NB(a3, "logins") == true && L(a3, "lines").FirstOrDefault() == "Hallow Keys is locked", "Keys locked: its switches still show, under \"Hallow Keys is locked\"");

                // ================= learn as you go, from the key menu
                int t2 = Open(U("learn.test") + "/login.html"); Thread.Sleep(800);
                var html0 = Eval(t2, "document.documentElement.outerHTML");
                var m1 = Menu();
                var k1 = K7();
                Ok(m1 == "shown" && B(k1, "open") && S(k1, "prompt") == "Add learn.test to learn.test?" && S(k1, "from") == "menu" && S(k1, "user") == "learner1", "the key menu on a page a login without a website belongs to: \"Add learn.test to learn.test?\": " + m1 + " " + S(k1, "prompt"));
                Ok(Eval(t2, "document.documentElement.outerHTML") == html0, "the prompt is the browser's own - nothing in the page");
                Ok(Answer("later") == "later" && !B(K7(), "open"), "Not now: Keys hears \"later\"");
                Ok(Menu().Contains("already asked"), "at most once per page load: " + S(K7(), "why"));
                Go(t2, U("learn.test") + "/login.html");
                Ok(Menu().Contains("no login") && !B(K7(), "open"), "...and after Not now Keys doesn't offer it there again (" + S(K7(), "why") + ")");
                Ok(urls("learn.test").Count == 0, "Not now added nothing");
                // Add, then Fill it
                int t3 = Open(U("learn2.test") + "/login.html"); Thread.Sleep(800);
                Ok(Menu() == "shown" && S(K7(), "prompt") == "Add learn2.test to learn2.test?", "another login's site: asked");
                var ad = Answer("add"); var k3 = K7();
                var u3 = urls("learn2.test");
                Ok(ad == "added" && S(k3, "state") == "added" && u3.Count == 1 && u3[0] == U("learn2.test"), "Add: Keys saves the page's https://host:port into that login: " + js.Serialize(u3));
                var fi = Answer("fill");
                Ok(fi.StartsWith("Filled learner2") && vals(t3, "u,p") == "learner2|made-up-learn2-PW-127" && !B(K7(), "open"), "Fill it: the login fills now that it has the website: " + fi);
                Ok(Wait(() => J(Cmd("test-k3-state")), d => I(d, "logins") == 1, 6000) != null && I(J(Cmd("test-k3-state")), "logins") == 1, "...and the key now shows it for the page");
                // Never for this login
                int t4 = Open(U("learn3.test") + "/login.html"); Thread.Sleep(800);
                Ok(Menu() == "shown" && Answer("never") == "never" && I(Host("hints"), "hints") == 1 && urls("learn3.test").Count == 0, "Never for this login: Keys marks it \"Not a website\" (and adds nothing)");
                Go(t4, U("learn3.test") + "/login.html");
                Ok(Menu().Contains("no login"), "...and never asks about it again");
                // Keys' own "Learn as you go" switch off
                Host("set learn off");
                int t5 = Open(U("learn5.test") + "/login.html"); Thread.Sleep(800);
                Ok(Menu().Contains("no login") && !B(K7(), "open"), "Keys' \"Learn as you go\" off: nothing is asked");
                Host("set learn on");
                Go(t5, U("learn5.test") + "/login.html");
                Ok(Menu() == "shown", "...and on again: asked");
                Answer("later");

                // ================= learn as you go, after a sign-in
                int t6 = Open(U("forum.test") + "/login.html"); Thread.Sleep(800);
                var k6 = signIn(t6, "forum.player", "made-up-forum-PW-127");
                Ok(B(k6, "open") && S(k6, "prompt") == "Add forum.test to Old Forum?" && S(k6, "from") == "signin" && B(k6, "canSave") && B(K7(), "pendingSave"), "signing in with the password of a login without a website: \"Add forum.test to Old Forum?\" instead of \"Save to Hallow Keys?\": " + S(k6, "prompt"));
                Wait(Tabs, t => S(t[t6], "url").Contains("/otp.html"), 6000);
                var ad6 = Answer("add"); var u6 = urls("Old Forum");
                Ok(ad6 == "added" && u6.Count == 1 && u6[0] == U("forum.test") && !B(K7(), "pendingSave"), "Add (the page moved on within the site): added, and nothing waits to be saved: " + js.Serialize(u6));
                Answer("done");
                // "Save as a new login instead"
                int t7 = Open(U("club.test") + "/login.html"); Thread.Sleep(800);
                var count0 = I(Host("count"), "logins");
                var k7 = signIn(t7, "club.player", "made-up-club-PW-127");
                Ok(B(k7, "open") && S(k7, "prompt") == "Add club.test to Old Club?", "another sign-in: asked");
                var sv7 = Answer("save"); var lg7 = Login();
                Ok(sv7 == "save offered" && !B(K7(), "open") && B(lg7, "pending") && S(lg7, "state") == "new" && S(lg7, "user") == "club.player", "Save as a new login instead: the usual save prompt: " + js.Serialize(lg7));
                Ok((Val(Cmd("test-x-loginanswer save")) ?? "") == "new" && I(Host("count"), "logins") == count0 + 1 && urls("Old Club").Count == 0, "...saved as a new login; the old one is left alone");
                // the tab moved to another site before Add
                int t8 = Open(U("moved.test") + "/login.html"); Thread.Sleep(800);
                var k8 = signIn(t8, "moved.player", "made-up-moved-PW-127");
                Ok(B(k8, "open") && S(k8, "prompt") == "Add moved.test to Moved Login?", "a sign-in on moved.test: asked");
                Go(t8, U("shop.test") + "/signup.html");
                var ad8 = Answer("add"); var k8b = K7();
                Ok(ad8.Contains("another site") && S(k8b, "state") == "failed" && urls("Moved Login").Count == 0, "the tab went to another site before Add: nothing is added (" + ad8 + ")");
                Answer("done");
                // a look-alike page: the login's own title says another site - Keys never offers it
                int t9 = Open(U("fakebank.test") + "/login.html"); Thread.Sleep(800);
                var sh9 = I(K7(), "shown");
                signIn(t9, "bank.player", "made-up-bank-PW-127"); var lg9 = Wait(Login, d => B(d, "pending"), 6000);
                Ok(I(K7(), "shown") == sh9 && !B(K7(), "open") && urls("realbank.example").Count == 0, "a look-alike page (the login's title says realbank.example): no prompt - the usual save offer instead (" + S(lg9, "state") + ")");
                Cmd("test-x-loginanswer later");

                // ================= refusals: frames, the page's own messages, the inline list, http
                int t10 = Open(U("shop.test") + "/frame.html"); Thread.Sleep(1500);
                var sh10 = I(K7(), "shown"); var of10 = I(Login(), "offers");
                FEval(t10, "document.getElementById('u').value='framed.player';document.getElementById('p').value='made-up-framed-PW-127';document.getElementById('go').click();'ok'"); Thread.Sleep(1500);
                FEval(t10, "try{chrome.webview.postMessage('hallow:login\\t'+JSON.stringify({u:'framed.player',p:'made-up-framed-PW-127'}))}catch(e){}'ok'"); Thread.Sleep(1500);
                Ok(I(K7(), "shown") == sh10 && I(Login(), "offers") == of10 && urls("Framed Login").Count == 0, "a sign-in inside a frame (and the frame faking the message): no prompt, nothing asked");
                int t11 = Open(U("learn4.test") + "/login.html"); Thread.Sleep(800);
                var sh11 = I(K7(), "shown");
                click(t11, "u"); Thread.Sleep(1200);
                Eval(t11, "chrome.webview.postMessage('hallow:kf\\t'+JSON.stringify({e:'focus',k:'login',r:[10,10,200,30],s:5}));'ok'"); Thread.Sleep(1200);
                Ok(I(K7(), "shown") == sh11 && !B(K7(), "open"), "the inline list's messages (a real click, and the page faking one) never ask Keys to learn");
                var plain = new Integration110.Server();
                plain.Route = rq => rq.Path.StartsWith("/login.html") ? Tuple.Create(200, "text/html; charset=utf-8", Integration126.Page("Sign in (http)", Integration126.LoginForm)) : null;
                plain.Start();
                try
                {
                    int t12 = Open("http://127.0.0.1:" + plain.Port + "/login.html"); Thread.Sleep(800);
                    var sh12 = I(K7(), "shown");
                    Ok(Menu().Contains("https") && I(K7(), "shown") == sh12, "an http page: the key menu never asks (" + S(K7(), "why") + ")");
                    signIn(t12, "framed.player", "made-up-framed-PW-127"); Thread.Sleep(800);
                    Ok(I(K7(), "shown") == sh12 && !B(K7(), "open"), "...and a sign-in there never shows the prompt");
                    Cmd("test-x-loginanswer later");
                }
                finally { plain.Stop(); }

                // ================= an older Hallow Keys: the 1.26 fallbacks
                if (oldStandin != null)
                {
                    StopHost(); Thread.Sleep(800);
                    host = StartHost(oldStandin, run, new Dictionary<string, string> { { "HK126_SITE", U("shop.test") }, { "HK126_SOLO", U("learn4.test") }, { "HK126_OTHER", U("forum.test") } });
                    var ready2 = host.StandardOutput.ReadLine() ?? "";
                    Ok(ready2.StartsWith("ready " + pipe), "an older Hallow Keys (2.22's own pipe code) is up: " + ready2);
                    Host("hello"); Thread.Sleep(500);
                    Go(t1, U("shop.test") + "/signup.html"); Thread.Sleep(500);
                    shown = I(K6(), "shown"); click(t1, "p"); var o1 = listAfter(shown);
                    Ok(L(o1, "rows").SequenceEqual(new[] { "gen|Use a strong password|(20 characters)" }) && S(K7(), "gen").StartsWith("local (this Hallow Keys has no generator request") && S(K7(), "kfNote").StartsWith("Made on this PC"), "older Keys: the strong password is made on this PC: " + S(K7(), "gen"));
                    var op = Val(Cmd("test-k6-pick 0")) ?? "";
                    Ok(op.StartsWith("Filled") && KeysInline.Strong(Eval(t1, "document.getElementById('p').value")), "...and fills");
                    var oa = J(Cmd("test-k7-allowed"));
                    Ok(!B(oa, "fromPrefs") && S(oa, "state") == "ready" && NB(oa, "logins") == true && NB(oa, "cards") == true && NB(oa, "instant") == null && L(oa, "lines").Count == 4, "older Keys: Settings > Passwords falls back to 1.26's probe: " + js.Serialize(L(oa, "lines")));
                    Host("set cards off"); var ob = J(Cmd("test-k7-allowed")); Host("set cards on");
                    Ok(!B(ob, "fromPrefs") && NB(ob, "cards") == false, "...which still sees a switched-off kind");
                    Host("lock"); var oc = J(Cmd("test-k7-allowed")); Host("unlock");
                    Ok(S(oc, "state") == "locked" && !B(oc, "fromPrefs"), "...and a locked Keys");
                    Go(t2, U("learn.test") + "/login.html");
                    Ok(Menu().Contains("no login") && !B(K7(), "open"), "older Keys: the key menu's learn request is ignored - no prompt");
                    Go(t6, U("forum.test") + "/login.html");
                    var sh13 = I(K7(), "shown");
                    signIn(t6, "someone.new", "made-up-new-PW-127"); var lg13 = Wait(Login, d => B(d, "pending"), 6000);
                    Ok(I(K7(), "shown") == sh13 && B(lg13, "pending") && S(lg13, "state") == "new", "older Keys: a sign-in gets the usual save offer");
                    Cmd("test-x-loginanswer later");
                }

                // ================= nothing secret kept
                var secrets = new[] { "made-up-shop-PW-127", "made-up-learn2-PW-127", "made-up-forum-PW-127", "made-up-club-PW-127", gp, pp };
                Ok(!Directory.GetFiles(run, "*", SearchOption.AllDirectories).Where(f => !f.Contains("k127vault") && !f.Contains("k126vault") && !f.Contains("keys-standin") && new FileInfo(f).Length < 4000000 && !f.EndsWith(".exe") && !f.EndsWith(".dll")).Any(f => { try { var t = File.ReadAllText(f); return secrets.Any(x => !string.IsNullOrEmpty(x) && t.Contains(x)); } catch { return false; } }), "no password or generated password in the browser's own files");
            }
            catch (Exception e) { Ok(false, "exception: " + e); }
            finally
            {
                try { if (br != null && !br.HasExited) { Cmd("quit", 3000); if (!br.WaitForExit(8000)) br.Kill(); } } catch { }
                StopHost();
                Thread.Sleep(1500);
                foreach (var p in Process.GetProcessesByName("HallowBrowser")) { try { if (string.Equals(p.MainModule.FileName, exe, StringComparison.OrdinalIgnoreCase) && p.StartTime >= t0) p.Kill(); } catch { } }
                tls.Stop();
            }
            Console.WriteLine(fail == 0 ? "ALL " + pass + " PASSED" : fail + " FAILED (" + pass + " passed)");
            return fail == 0 ? 0 : 1;
        }
    }
}
