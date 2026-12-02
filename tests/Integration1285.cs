// Hallow Browser 1.28.5 - integration test "v1285": the REAL pair, as v1281 / v1284 - the real browser (off-screen, test mode) against the REAL
// Hallow Keys app (a copy of its built exe: HALLOW_BROWSER_TEST_KEYSEXE, else ..\HallowKeys\package\HallowKeys.exe) in Keys' own test mode,
// with a MADE-UP vault its own code writes (tests\keys-standin\PairVault1285.cs): four google.com logins - two for the same email with
// different titles (and passwords), one work, one family. A local HTTPS page answers for accounts.google.com (host rules map it to this PC;
// nothing goes to Google) and mimics Google's "Hi <name> - To continue, first verify it's you" page: the account as a chip (data-email),
// a hidden "identifier" box with the email and a hidden password box (off the page, aria-hidden), and a visible password box that keeps its
// own copy of the value like Google's - its value setter is replaced (a script setting .value does nothing) and only an InputEvent counts;
// on change / blur it puts its own copy back; "Next" only goes on when its copy is the password. Variants: only REAL input events count
// (the retry), nothing but real typing counts (the Copy password fallback). Also a Microsoft-style page (the email as text above the box),
// a username-first sign-in, a plain sign-in page and fill on load.
// The real Hallow Keys, its vault, %APPDATA%\HallowKeys, its pipes and the real clipboard are never used; only the processes this test
// started are stopped. Passwords are made up, compared in memory and never printed.
//   BrowserTests.exe --integration <HallowBrowser.exe> <work folder> v1285
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace HallowBrowser.Tests
{
    public static class Integration1285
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
        static int Open(string url) { Cmd("test-activate " + (Tabs().Count - 1)); var r = Val(Cmd("test-new " + url)); int i; if (!int.TryParse(r, out i)) return -1; Wait(Tabs, t => i < t.Count && (bool)t[i]["ready"], 15000); Thread.Sleep(600); return i; }
        static void Go(int tab, string url) { Cmd("test-activate " + tab); Cmd("test-nav " + tab + " " + url); Thread.Sleep(300); Wait(Tabs, t => tab < t.Count && (bool)t[tab]["ready"], 15000); Thread.Sleep(700); }
        static Dictionary<string, object> J(string reply) { try { return js.Deserialize<Dictionary<string, object>>(Val(reply) ?? "{}"); } catch { return new Dictionary<string, object>(); } }
        static Dictionary<string, object> K85() { return J(Cmd("test-k85-state")); }
        static Dictionary<string, object> K6() { return J(Cmd("test-k6-state")); }
        static List<string> L(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o is System.Collections.ArrayList ? ((System.Collections.ArrayList)o).Cast<object>().Select(x => x == null ? "" : x.ToString()).ToList() : new List<string>(); }
        static string S(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o != null ? o.ToString() : ""; }
        static int I(Dictionary<string, object> d, string k) { int n; return int.TryParse(S(d, k), out n) ? n : -99; }
        static bool B(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o is bool && (bool)o; }

        const string Pw = "Made-up Test Master 1285!";
        const string U1 = "sam.player@example.test", U2 = "sam.work@example.test", U3 = "family.player@example.test";
        const string P1 = "made-up-Google-One-1285", P2 = "made-up-Google-OldPhone-1285", P3 = "made-up-Google-Work-1285", P4 = "made-up-Google-Family-1285";
        static string keysCopy, run, maker;
        static List<Process> KeysProcs()
        {
            var l = new List<Process>();
            foreach (var p in Process.GetProcessesByName("HallowKeys")) { try { if (string.Equals(p.MainModule.FileName, keysCopy, StringComparison.OrdinalIgnoreCase)) l.Add(p); } catch { } }
            return l;
        }
        static void StopKeys() { foreach (var p in KeysProcs()) { try { p.Kill(); p.WaitForExit(5000); } catch { } } }
        static void KeysEnv(ProcessStartInfo p, bool unlock)
        {
            foreach (var k in p.EnvironmentVariables.Keys.Cast<string>().Where(k => k.StartsWith("HALLOW_", StringComparison.OrdinalIgnoreCase) || k.StartsWith("HK1285_", StringComparison.OrdinalIgnoreCase)).ToList()) p.EnvironmentVariables.Remove(k);
            p.EnvironmentVariables["HALLOW_KEYS_TESTDIR"] = run;
            p.EnvironmentVariables["HALLOW_KEYS_TEST_NOSHOW"] = "1";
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
        static string KeysAnswer() { var d = KeysAsk(new Dictionary<string, object> { { "type", "status" } }); return d == null ? "off" : B(d, "locked") ? "locked" : B(d, "ok") ? "ready" : "no"; }

        // ---- the pages (made-up)
        // the password box keeps its own copy of the value, like Google's: a script setting .value does nothing (the page's own setter),
        // only an InputEvent updates its copy (mode "trusted": only a REAL input event; "never": only real typing), and on change / blur
        // the box gets its copy back. "Next" goes on only when its copy is what's in the box.
        static string BoxScript(string mode)
        {
            return "<script>(function(){var p=document.getElementById('p'),kept='',mode='" + mode + "',lastKey=0;" +
                "var nat=Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value');" +
                "Object.setPrototypeOf(p,Object.create(HTMLInputElement.prototype,{value:{get:function(){return nat.get.call(this);},set:function(v){},configurable:true}}));" +
                "p.addEventListener('keydown',function(e){if(e.isTrusted)lastKey=Date.now();},true);" +
                "p.addEventListener('input',function(e){var ok=e instanceof InputEvent;if(mode==='trusted')ok=e.isTrusted;if(mode==='never')ok=e.isTrusted&&Date.now()-lastKey<200;if(ok)kept=nat.get.call(p);else nat.set.call(p,kept);});" +
                "['change','blur'].forEach(function(n){p.addEventListener(n,function(){if(nat.get.call(p)!==kept)nat.set.call(p,kept);});});" +
                "document.getElementById('go').addEventListener('click',function(){if(kept&&kept===nat.get.call(p))document.getElementById('done').hidden=false;});" +
                "})();</script>";
        }
        static byte[] Verify(string acct, string mode)
        {
            var body = "<h2>Hi Sam</h2><div id=chip data-email='" + acct + "' role=link tabindex=0 style='display:inline-block;border:1px solid #999;border-radius:12px;padding:2px 10px'>" + acct + "</div>" +
                "<p>To continue, first verify it's you</p><form id=f method=post action='/done.html' novalidate>" +
                "<input type=email name=identifier id=ident value='" + acct + "' autocomplete=username spellcheck=false aria-hidden=true tabindex=-1 style='position:absolute;left:-10000px;top:0;width:280px;height:30px'>" +
                "<input type=password name=hiddenPassword id=hp tabindex=-1 aria-hidden=true style='position:absolute;left:-10000px;top:40px;width:280px;height:30px'>" +
                "<div jsname=pw><label for=p>Enter your password</label><input type=password name=Passwd id=p autocomplete=current-password aria-label='Enter your password'></div>" +
                "<div><button type=button id=go>Next</button></div></form><p id=done hidden>Signed in</p>";
            return Integration126.Page("Sign in", body + BoxScript(mode));
        }
        // Microsoft-style: the email as text above the password box (no chip attributes, no hidden box)
        static byte[] Ms(string acct) { return Integration126.Page("Enter password", "<div id=who><span>&larr;</span> <span>" + acct + "</span></div><form id=f method=post action='/done.html'><label for=p>Password</label><input type=password name=passwd id=p autocomplete=current-password><button id=go type=button>Sign in</button></form><p id=done hidden>Signed in</p>"); }
        const string UserStep = "<form id=f action='/pass.html' method=get><label for=u>Email</label><input id=u name=email type=email autocomplete=username><button id=go type=submit>Next</button></form>";
        const string PassStep = "<form id=f action='/done.html' method=get><label for=p>Password</label><input id=p name=pw type=password autocomplete=current-password><button id=go type=submit>Sign in</button></form>";

        public static int Main(string exe, string dir)
        {
            exe = Path.GetFullPath(exe);
            run = Path.Combine(dir, "run"); Directory.CreateDirectory(run);
            Environment.SetEnvironmentVariable("HALLOW_BROWSER_TESTDIR", run);
            try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
            var repo = Path.GetDirectoryName(exe);
            var src = Environment.GetEnvironmentVariable("HALLOW_BROWSER_TEST_KEYSEXE");
            if (string.IsNullOrEmpty(src)) src = Path.Combine(Path.GetDirectoryName(repo), "HallowKeys", "package", "HallowKeys.exe");
            if (!File.Exists(src) || src.IndexOf(@"\Programs\Hallow Keys\", StringComparison.OrdinalIgnoreCase) >= 0) { Info("skipped: needs Hallow Keys' built exe (not the installed one): " + src); Console.WriteLine("INTEGRATION v1285: SKIPPED"); return 0; }
            var kdir = Path.Combine(dir, "keys"); Directory.CreateDirectory(kdir);
            keysCopy = Path.Combine(kdir, "HallowKeys.exe");
            for (int i = 0; ; i++) { try { File.Copy(src, keysCopy, true); break; } catch (IOException) { if (i > 20) throw; Thread.Sleep(500); } }
            var kv = FileVersionInfo.GetVersionInfo(keysCopy).FileVersion; Info("Hallow Keys under test: " + kv);
            var fw = Path.Combine(Environment.GetEnvironmentVariable("WINDIR"), @"Microsoft.NET\Framework64\v4.0.30319");
            maker = Path.Combine(kdir, "pairvault1285.exe");
            var csc = new ProcessStartInfo(Path.Combine(fw, "csc.exe"), "/nologo /target:exe \"/out:" + maker + "\" \"/reference:" + keysCopy + "\" \"/reference:" + Path.Combine(fw, "System.Core.dll") + "\" \"/reference:" + Path.Combine(fw, "System.Runtime.Serialization.dll") + "\" \"" + Path.Combine(repo, "tests", "keys-standin", "PairVault1285.cs") + "\"")
                { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
            using (var c = Process.Start(csc)) { var o = c.StandardOutput.ReadToEnd(); c.WaitForExit(); if (c.ExitCode != 0) { Ok(false, "the vault maker didn't build: " + o.Trim()); Console.WriteLine("1 FAILED"); return 1; } }
            var cert = TlsServer.TestCert();
            var tls = new Integration126.Tls(cert);
            tls.Route = (h, path) =>
            {
                if (h == "accounts.google.com")
                {
                    if (path == "/verify.html") return Verify(U1, "input");
                    if (path == "/verify-work.html") return Verify(U2, "input");
                    if (path == "/verify-trusted.html") return Verify(U1, "trusted");
                    if (path == "/verify-never.html") return Verify(U1, "never");
                    if (path == "/ms.html") return Ms(U2);
                    if (path == "/login.html") return Integration126.Page("Sign in", Integration126.LoginForm);
                    if (path == "/user.html") return Integration126.Page("Sign in", UserStep);
                    if (path == "/pass.html") return Integration126.Page("Welcome back", PassStep);
                    if (path == "/done.html" || path == "/otp.html") return Integration126.Page("Signed in", "<p>Done</p>");
                }
                return null;
            };
            tls.Start(); var P = tls.Port;
            var site = "https://accounts.google.com:" + P;
            var t0 = DateTime.Now; Process br = null;
            try
            {
                var mk = new ProcessStartInfo(maker, "four") { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
                KeysEnv(mk, false);
                mk.EnvironmentVariables["HK1285_PW"] = Pw; mk.EnvironmentVariables["HK1285_SITE"] = site;   // with the test server's port (Keys matches the port too)
                mk.EnvironmentVariables["HK1285_U1"] = U1; mk.EnvironmentVariables["HK1285_U2"] = U2; mk.EnvironmentVariables["HK1285_U3"] = U3;
                mk.EnvironmentVariables["HK1285_P1"] = P1; mk.EnvironmentVariables["HK1285_P2"] = P2; mk.EnvironmentVariables["HK1285_P3"] = P3; mk.EnvironmentVariables["HK1285_P4"] = P4;
                string made; using (var m = Process.Start(mk)) { made = m.StandardOutput.ReadToEnd().Trim(); m.WaitForExit(); }
                Ok(made.StartsWith("vault " + run, StringComparison.OrdinalIgnoreCase), "Hallow Keys' own code wrote the made-up vault (four google.com logins) in the test folder: " + made.Replace(run, "<test folder>"));
                var kp = new ProcessStartInfo(keysCopy, "--tray") { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(keysCopy) };
                KeysEnv(kp, true);
                using (var k = Process.Start(kp)) { try { k.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { } }
                Ok(Wait(() => KeysAnswer(), s => s == "ready", 30000) == "ready", "the real Hallow Keys (" + kv + ") is running in its test mode (no window), unlocked");
                var psi = new ProcessStartInfo(exe, "") { UseShellExecute = false };
                foreach (var k in psi.EnvironmentVariables.Keys.Cast<string>().Where(k => k.StartsWith("HALLOW_", StringComparison.OrdinalIgnoreCase)).ToList()) psi.EnvironmentVariables.Remove(k);
                psi.EnvironmentVariables["HALLOW_BROWSER_TESTDIR"] = run; psi.EnvironmentVariables["HALLOW_BROWSER_OFFSCREEN"] = "1";
                psi.EnvironmentVariables["HALLOW_BROWSER_HOSTRULES"] = "MAP accounts.google.com 127.0.0.1"; psi.EnvironmentVariables["HALLOW_BROWSER_IGNORE_CERTS"] = "1";
                psi.EnvironmentVariables["HALLOW_BROWSER_KEYS_PIPE"] = "HallowKeys.Native." + Environment.UserName + ".test"; psi.EnvironmentVariables["HALLOW_BROWSER_KEYS_INSTALLED"] = "1";
                br = Process.Start(psi); try { br.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
                var ping = Wait(() => Cmd("ping", 2000), r => r != null && r.StartsWith("ok"), 25000);
                Ok(ping != null && ping.Contains("\"version\":\"" + Program.Version + "\""), "browser answers ping: " + ping);
                Wait(Tabs, t => t.Count >= 1 && (bool)t[0]["ready"], 30000); Thread.Sleep(800);
                Func<int, string, string> at = (tab, id) => Eval(tab, "(function(){var r=document.getElementById('" + id + "').getBoundingClientRect();return (r.left+12)+' '+(r.top+r.height/2);})()") ?? "";
                Func<int, string, List<string>> listFor = (tab, id) => { var shown = I(K6(), "shown"); Cmd("test-k3-click " + at(tab, id)); var s = Wait(K6, x => I(x, "shown") > shown && B(x, "open"), 8000); return L(s, "rows"); };
                Func<int, string> box = tab => Eval(tab, "document.getElementById('p').value") ?? "";
                Func<int, bool> next = tab => { Eval(tab, "document.getElementById('go').click()"); return Eval(tab, "document.getElementById('done').hidden?'no':'yes'") == "yes"; };

                // ---- A: the verify page - the account, the grouped list, two logins for the same email
                int t1 = Open(site + "/verify.html");
                Ok(Tabs()[t1]["url"].ToString().StartsWith(site + "/verify.html"), "A: the made-up verify page answers for accounts.google.com (mapped to this PC)");
                Ok((Val(Cmd("test-k85-account")) ?? "") == U1 && S(K85(), "from") == "field", "A: the page's account is read from its hidden identifier box: " + S(K85(), "account") + " (" + S(K85(), "from") + ")");
                // the 1.28.4 fill script's ways on this page (run here as a check, with a made-up value): its "visible" took the page's hidden
                // helper boxes for visible ones, and its value set (the box's own prototype setter + a plain Event) didn't stay in the box
                var oldVis = Eval(t1, "(function(){function v(el){if(!el||el.disabled||el.readOnly)return false;var r=el.getBoundingClientRect();if(r.width<4||r.height<4)return false;for(var e=el;e&&e.nodeType===1;e=e.parentElement){var s=getComputedStyle(e);if(s.display==='none'||s.visibility==='hidden'||parseFloat(s.opacity)<0.1)return false;}return true;}return [v(document.getElementById('ident')),v(document.getElementById('hp'))].join(',');})()");
                var oldSet = Eval(t1, "(function(){var el=document.getElementById('p');var d=Object.getOwnPropertyDescriptor(Object.getPrototypeOf(el),'value')||Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value');d.set.call(el,'made-up-1284-way');el.dispatchEvent(new Event('input',{bubbles:true}));el.dispatchEvent(new Event('change',{bubbles:true}));return el.value===''?'empty':'kept';})()");
                Ok(oldVis == "true,true" && oldSet == "empty", "A (the bug, reproduced): 1.28.4's script saw the hidden identifier / password boxes as visible (" + oldVis + ") and its value set didn't stay (" + oldSet + ")");
                var rows = listFor(t1, "p");
                Func<List<string>, string, int> row = (rs, start) => rs.FindIndex(x => x.StartsWith(start));
                Func<List<string>, int, int, string> part = (rs, from, n) => string.Join(",", rs.Skip(from).Take(n).Select(x => x.Split('|')[1]).OrderBy(x => x));
                Ok(rows.Count == 6 && rows[0] == "section|For " + U1 + "|" && part(rows, 1, 2) == U1 + "," + U1 && rows[3] == "section|Other accounts|" && part(rows, 4, 2) == string.Join(",", new[] { U2, U3 }.OrderBy(x => x)),
                    "A: the list - \"For " + U1 + "\" with its two logins first, then \"Other accounts\": " + js.Serialize(rows));
                Ok(row(rows, "login|" + U1 + "|Google (old phone)") > 0 && row(rows, "login|" + U1 + "|Google") > 0, "A: the two logins for the same email are told apart by their titles");
                var a = K85(); Ok(I(a, "hi") == -1 && !B(a, "hiFocus") && S(a, "listAccount") == U1, "A: two logins for the account - none highlighted (you pick)");
                Ok((Val(Cmd("test-k6-pick 0")) ?? "") == "nothing to pick" && B(K6(), "open"), "A: a heading can't be picked");
                int fills = I(K6(), "fills"), cant = I(K85(), "cantFills");
                var r1 = Val(Cmd("test-k6-pick " + row(rows, "login|" + U1 + "|Google (old phone)"))) ?? "";
                Ok(r1 == "Filled " + U1 + ".", "A: picked \"Google (old phone)\": " + r1);
                Ok(box(t1) == P2 && I(K6(), "fills") == fills + 1 && I(K85(), "cantFills") == cant, "A: the visible password box has THAT login's password (the page's own setter and its kept copy didn't swallow it)");
                Ok(next(t1), "A: the page's own copy is the password too (Next goes on)");
                Ok(Eval(t1, "document.getElementById('ident').value") == U1 && Eval(t1, "document.getElementById('hp').value") == "", "A: the hidden identifier and the hidden password box were left alone");
                Go(t1, site + "/verify.html"); rows = listFor(t1, "p");
                var gi = rows.IndexOf("login|" + U1 + "|Google");
                Ok(gi > 0 && (Val(Cmd("test-k6-pick " + gi)) ?? "") == "Filled " + U1 + "." && box(t1) == P1 && next(t1), "A: picked \"Google\" - its own password, and Next goes on");

                // ---- B: exactly one login for the page's account - highlighted, first
                Go(t1, site + "/verify-work.html");
                rows = listFor(t1, "p"); var b = K85();
                Ok(rows.Count == 6 && rows[0] == "section|For " + U2 + "|" && rows[1].StartsWith("login|" + U2 + "|Google (work)") && rows[2] == "section|Other accounts|" && part(rows, 3, 3) == string.Join(",", new[] { U1, U1, U3 }.OrderBy(x => x)), "B: the work account's one login first, the rest under Other accounts: " + js.Serialize(rows));
                Ok(I(b, "hi") == 1 && B(b, "hiFocus"), "B: that one login is highlighted (arrow down goes to it first, Enter picks it)");
                Ok((Val(Cmd("test-k6-pick 1")) ?? "") == "Filled " + U2 + "." && box(t1) == P3, "B: picked - the work password went in");

                // ---- C: only REAL input events count - the first try doesn't stay, the retry (the editing command) does
                Go(t1, site + "/verify-trusted.html"); rows = listFor(t1, "p");
                fills = I(K6(), "fills"); cant = I(K85(), "cantFills");
                var r3 = Val(Cmd("test-k6-pick " + rows.IndexOf("login|" + U1 + "|Google"))) ?? "";
                Ok(r3 == "Filled " + U1 + "." && box(t1) == P1 && next(t1) && I(K85(), "cantFills") == cant, "C: a page that only takes real input events - filled on the retry: " + r3);

                // ---- D: nothing but real typing counts - "Couldn't fill this page" with Copy password (asks Keys again, the clipboard isn't touched in a test)
                Go(t1, site + "/verify-never.html"); rows = listFor(t1, "p");
                cant = I(K85(), "cantFills"); var copies = I(K85(), "copies"); Cmd("test-k85-clearcopy");
                var r4 = Val(Cmd("test-k6-pick " + rows.IndexOf("login|" + U1 + "|Google"))) ?? "";
                var d = K85();
                Ok(r4 == BrowserWindow.CantFillMsg + " - Copy password" && I(d, "cantFills") == cant + 1 && S(d, "why") == "the password didn't stay in its box", "D: the password didn't stay: " + r4 + " (" + S(d, "why") + ")");
                Ok(S(d, "toast").StartsWith(BrowserWindow.CantFillMsg) && L(d, "actions").Contains("Copy password"), "D: the toast says so and offers Copy password: " + S(d, "toast") + " " + js.Serialize(L(d, "actions")));
                Ok(box(t1) != P1, "D: the page's box doesn't hold the password");
                Ok((Val(Cmd("test-k85-copy")) ?? "") == "True", "D: Copy password clicked");
                d = Wait(K85, x => I(x, "copies") > copies, 8000);
                Ok(I(d, "copies") == copies + 1 && S(d, "copied") == "password (" + P1.Length + " characters)" && S(d, "toast").StartsWith("Password copied"), "D: Hallow Keys was asked again and the password copied (auto-clearing; test mode: described, not on the clipboard): " + S(d, "copied") + " / " + S(d, "toast"));

                // ---- E: the key menu fills the same way
                Go(t1, site + "/verify.html");
                Cmd("test-k3-click " + at(t1, "p")); Thread.Sleep(300); Cmd("test-k6-close");
                var km = J(Cmd("test-keys-click")); var items = L(km, "items");
                var oi = items.IndexOf(U1 + "|Google (old phone)");
                var r5 = oi < 0 ? "" : Val(Cmd("test-keys-pick " + oi)) ?? "";
                Ok(r5 == "Filled " + U1 + "." && box(t1) == P2 && next(t1) && Eval(t1, "document.getElementById('ident').value") == U1, "E: the key menu's pick fills the visible box only: " + r5);
                Go(t1, site + "/verify-never.html"); Cmd("test-keys-click"); cant = I(K85(), "cantFills");
                var r6 = Val(Cmd("test-keys-pick " + items.IndexOf(U2 + "|Google (work)"))) ?? "";
                Ok(r6.StartsWith(BrowserWindow.CantFillMsg) && I(K85(), "cantFills") == cant + 1 && L(K85(), "actions").Contains("Copy password"), "E: ... and offers Copy password when it can't: " + r6);

                // ---- F: other sites - an email shown by the password box (Microsoft-style), the username-first step, a plain sign-in page
                Go(t1, site + "/ms.html");
                Ok((Val(Cmd("test-k85-account")) ?? "") == U2 && S(K85(), "from") == "text", "F: Microsoft-style: the email shown above the box is the account (" + S(K85(), "from") + ")");
                rows = listFor(t1, "p");
                Ok(rows.Count == 6 && rows[0] == "section|For " + U2 + "|" && I(K85(), "hi") == 1, "F: ... and its login comes first, highlighted: " + js.Serialize(rows));
                Ok((Val(Cmd("test-k6-pick 1")) ?? "") == "Filled " + U2 + "." && box(t1) == P3, "F: ... and fills");
                Go(t1, site + "/user.html"); Cmd("test-k6-close");
                Eval(t1, "document.getElementById('u').value=" + js.Serialize(U3) + ";1"); Cmd("test-k3-click " + at(t1, "go"));
                Wait(Tabs, t => t.Count > t1 && S(t[t1], "url").Contains("/pass.html") && (bool)t[t1]["ready"], 10000); Thread.Sleep(700);
                rows = listFor(t1, "p"); var f = K85();
                Ok(S(f, "account") == U3 && S(f, "from") == "step" && rows.Count == 6 && rows[1] == "login|" + U3 + "|Google (family)" && I(f, "hi") == 1, "F: username first: the username from the step before picks the account: " + js.Serialize(rows));
                Ok((Val(Cmd("test-k6-pick 1")) ?? "") == "Filled " + U3 + "." && box(t1) == P4, "F: ... and fills");
                Go(t1, site + "/login.html");
                rows = listFor(t1, "p");
                Ok(rows.Count == 4 && rows.All(x => x.StartsWith("login|")) && S(K85(), "listAccount") == "", "F: a plain sign-in page names no account - the plain list as before: " + js.Serialize(rows));
                Ok((Val(Cmd("test-k6-pick " + row(rows, "login|" + U2 + "|"))) ?? "") == "Filled " + U2 + "." && Eval(t1, "document.getElementById('u').value") == U2 && box(t1) == P3, "F: ... and still fills username and password");

                // ---- G: fill on load ("Fill logins automatically when there's exactly one match", off by default)
                Ok(!B(K6(), "fillOnLoad"), "G: fill on load is off by default");
                Cmd("test-k6-set fillload on");
                int auto = I(K6(), "auto");
                Go(t1, site + "/verify-work.html");
                var g = Wait(K6, x => I(x, "auto") > auto, 8000);
                Ok(I(g, "auto") == auto + 1 && box(t1) == P3 && S(g, "toast").Contains("the account this page is for"), "G: four logins, one for the page's account - filled by itself: " + S(g, "toast"));
                auto = I(K6(), "auto");
                Go(t1, site + "/verify.html"); Thread.Sleep(2500);
                Ok(I(K6(), "auto") == auto && box(t1) == "", "G: two logins for the page's account - nothing filled by itself");
                Go(t1, site + "/login.html"); Thread.Sleep(2500);
                Ok(I(K6(), "auto") == auto && box(t1) == "", "G: several logins and no account named - nothing filled by itself (as before)");
                Cmd("test-k6-set fillload off");
            }
            catch (Exception e) { Ok(false, "exception: " + e); }
            finally
            {
                try { if (br != null && !br.HasExited) { Cmd("quit", 3000); if (!br.WaitForExit(8000)) br.Kill(); } } catch { }
                StopKeys();
                Thread.Sleep(1500);
                foreach (var p in Process.GetProcessesByName("HallowBrowser")) { try { if (string.Equals(p.MainModule.FileName, exe, StringComparison.OrdinalIgnoreCase) && p.StartTime >= t0) p.Kill(); } catch { } }
                tls.Stop();
            }
            Console.WriteLine(fail == 0 ? "ALL " + pass + " PASSED" : fail + " FAILED (" + pass + " passed)");
            return fail == 0 ? 0 : 1;
        }
    }
}
