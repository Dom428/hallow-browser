// Hallow Browser 1.29.2 - integration test "v1292": the REAL pair, as v129 - the real browser (off-screen, test mode) against the REAL Hallow Keys
// 2.30 (a copy of its built exe: HALLOW_BROWSER_TEST_KEYSEXE, else ..\HallowKeys\package\HallowKeys.exe) in Keys' own test mode, with v129's
// MADE-UP vault (tests\keys-standin\PairVault129.cs: two logins for play.example.com, one for forum.example.org with a 2FA key, one for
// shop.example.net). Local HTTPS pages answer for those names and for new.example.io (no logins). Checks: real typing (DevTools input -
// the page's own trusted events) in the username box filters the list and stays in the page, emptying it puts the list back, the
// password box never sends anything; type-to-search in the list itself; the list on new.example.io's sign-in page with no logins for
// it (the line, the search box, Generate password / Add a login for this site / Open Hallow Keys; another site's login found by typing
// still asks first), no list on a page without a sign-in form; Copy password / Copy 2FA code of another site's login ask first (Cancel,
// then yes), Copy username doesn't, this site's copy at once.
// The real Hallow Keys, its vault, %APPDATA%\HallowKeys, its pipes and the real clipboard are never used; only the processes this test
// started are stopped. Passwords are made up, compared in memory and never printed.
//   BrowserTests.exe --integration <HallowBrowser.exe> <work folder> v1292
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
    public static class Integration1292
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
        static Dictionary<string, object> K9() { return J(Cmd("test-k129-state")); }
        static Dictionary<string, object> K12() { return J(Cmd("test-k1292-state")); }
        static Dictionary<string, object> K6() { return J(Cmd("test-k6-state")); }
        static Dictionary<string, object> K85() { return J(Cmd("test-k85-state")); }
        static List<string> L(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o is System.Collections.ArrayList ? ((System.Collections.ArrayList)o).Cast<object>().Select(x => x == null ? "" : x.ToString()).ToList() : new List<string>(); }
        static string S(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o != null ? o.ToString() : ""; }
        static int I(Dictionary<string, object> d, string k) { int n; return int.TryParse(S(d, k), out n) ? n : -99; }
        static bool B(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o is bool && (bool)o; }

        const string Pw = "Made-up Test Master 129!";
        const string U1 = "player@example.test", U2 = "alt.player@example.test", U3 = "forum.player@example.test", U4 = "shop.player@example.test";
        const string P1 = "made-up-Play-One-129", P2 = "made-up-Play-Alt-129", P3 = "made-up-Forum-129", P4 = "made-up-Shop-129";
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
            foreach (var k in p.EnvironmentVariables.Keys.Cast<string>().Where(k => k.StartsWith("HALLOW_", StringComparison.OrdinalIgnoreCase) || k.StartsWith("HK129_", StringComparison.OrdinalIgnoreCase)).ToList()) p.EnvironmentVariables.Remove(k);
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
        static Dictionary<string, object> Q(params object[] kv) { var d = new Dictionary<string, object>(); for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1]; return d; }
        static string KeysAnswer() { var d = KeysAsk(Q("type", "status")); return d == null ? "off" : B(d, "locked") ? "locked" : B(d, "ok") ? "ready" : "no"; }
        static string TestLog() { try { var f = Path.Combine(run, "HallowKeys", "test-events.log"); return File.Exists(f) ? File.ReadAllText(f) : ""; } catch { return ""; } }
        static void StartKeys(string exe)
        {
            keysCopy = exe;
            var kp = new ProcessStartInfo(keysCopy, "--tray") { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(keysCopy) };
            KeysEnv(kp, true);
            using (var k = Process.Start(kp)) { try { k.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { } }
        }

        public static int Main(string exe, string dir)
        {
            exe = Path.GetFullPath(exe);
            run = Path.Combine(dir, "run"); Directory.CreateDirectory(run);
            Environment.SetEnvironmentVariable("HALLOW_BROWSER_TESTDIR", run);
            try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
            var repo = Path.GetDirectoryName(exe);
            var src = Environment.GetEnvironmentVariable("HALLOW_BROWSER_TEST_KEYSEXE");
            if (string.IsNullOrEmpty(src)) src = Path.Combine(Path.GetDirectoryName(repo), "HallowKeys", "package", "HallowKeys.exe");
            if (!File.Exists(src) || src.IndexOf(@"\Programs\Hallow Keys\", StringComparison.OrdinalIgnoreCase) >= 0) { Info("skipped: needs Hallow Keys' built exe (not the installed one): " + src); Console.WriteLine("INTEGRATION v1292: SKIPPED"); return 0; }
            var kdir = Path.Combine(dir, "keys"); Directory.CreateDirectory(kdir);
            var newKeys = Path.Combine(kdir, "HallowKeys.exe");
            for (int i = 0; ; i++) { try { File.Copy(src, newKeys, true); break; } catch (IOException) { if (i > 20) throw; Thread.Sleep(500); } }
            var kv = FileVersionInfo.GetVersionInfo(newKeys).FileVersion; Info("Hallow Keys under test: " + kv);
            string oldKeys = null; var oldSrc = Environment.GetEnvironmentVariable("HALLOW_BROWSER_TEST_KEYSEXE_OLD");
            if (!string.IsNullOrEmpty(oldSrc) && File.Exists(oldSrc) && oldSrc.IndexOf(@"\Programs\Hallow Keys\", StringComparison.OrdinalIgnoreCase) < 0)
            { var od = Path.Combine(dir, "keys-old"); Directory.CreateDirectory(od); oldKeys = Path.Combine(od, "HallowKeys.exe"); File.Copy(oldSrc, oldKeys, true); Info("older Hallow Keys too: " + FileVersionInfo.GetVersionInfo(oldKeys).FileVersion); }
            var fw = Path.Combine(Environment.GetEnvironmentVariable("WINDIR"), @"Microsoft.NET\Framework64\v4.0.30319");
            maker = Path.Combine(kdir, "pairvault129.exe");
            var csc = new ProcessStartInfo(Path.Combine(fw, "csc.exe"), "/nologo /target:exe \"/out:" + maker + "\" \"/reference:" + newKeys + "\" \"/reference:" + Path.Combine(fw, "System.Core.dll") + "\" \"/reference:" + Path.Combine(fw, "System.Runtime.Serialization.dll") + "\" \"" + Path.Combine(repo, "tests", "keys-standin", "PairVault129.cs") + "\"")
                { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
            using (var c = Process.Start(csc)) { var o = c.StandardOutput.ReadToEnd(); c.WaitForExit(); if (c.ExitCode != 0) { Ok(false, "the vault maker didn't build: " + o.Trim()); Console.WriteLine("1 FAILED"); return 1; } }
            var cert = TlsServer.TestCert();
            var tls = new Integration126.Tls(cert);
            tls.Route = (h, path) =>
            {
                if ((h == "play.example.com" || h == "forum.example.org") && path == "/login.html") return Integration126.Page("Sign in", Integration126.LoginForm);
                if (h == "new.example.io" && path == "/login.html") return Integration126.Page("Sign in to New", Integration126.LoginForm);   // 1.29.2: a site with no logins
                if (h == "new.example.io" && path == "/plain.html") return Integration126.Page("Find a game", "<label for=q>Find a game</label><input id=q name=q type=text>");
                if (path == "/otp.html") return Integration126.Page("Signed in", "<p>Done</p>");
                return null;
            };
            tls.Start(); var P = tls.Port;
            var site = "https://play.example.com:" + P; var other = "https://forum.example.org:" + P; var other2 = "https://shop.example.net:" + P;
            var page = site + "/login.html"; var empty = "https://new.example.io:" + P + "/login.html"; var plain = "https://new.example.io:" + P + "/plain.html";
            var t0 = DateTime.Now; Process br = null;
            try
            {
                keysCopy = newKeys;
                var mk = new ProcessStartInfo(maker, "four") { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
                KeysEnv(mk, false);
                mk.EnvironmentVariables["HK129_PW"] = Pw; mk.EnvironmentVariables["HK129_SITE"] = site; mk.EnvironmentVariables["HK129_OTHER"] = other; mk.EnvironmentVariables["HK129_OTHER2"] = other2;
                mk.EnvironmentVariables["HK129_U1"] = U1; mk.EnvironmentVariables["HK129_U2"] = U2; mk.EnvironmentVariables["HK129_U3"] = U3; mk.EnvironmentVariables["HK129_U4"] = U4;
                mk.EnvironmentVariables["HK129_P1"] = P1; mk.EnvironmentVariables["HK129_P2"] = P2; mk.EnvironmentVariables["HK129_P3"] = P3; mk.EnvironmentVariables["HK129_P4"] = P4;
                string made; using (var m = Process.Start(mk)) { made = m.StandardOutput.ReadToEnd().Trim(); m.WaitForExit(); }
                Ok(made.StartsWith("vault " + run, StringComparison.OrdinalIgnoreCase), "Hallow Keys' own code wrote the made-up vault (four logins, a coloured folder) in the test folder: " + made.Replace(run, "<test folder>"));
                StartKeys(newKeys);
                Ok(Wait(() => KeysAnswer(), s => s == "ready", 30000) == "ready", "the real Hallow Keys (" + kv + ") is running in its test mode (no window), unlocked");
                var stt = KeysAsk(Q("type", "status"));
                Ok(I(stt, "proto") >= 230 && L(stt, "caps").Contains("search") && L(stt, "caps").Contains("crossSite"), "Keys 2.30+ says proto 230 or later (2.32: 232) and its capabilities: " + S(stt, "proto") + " " + js.Serialize(L(stt, "caps")));
                var psi = new ProcessStartInfo(exe, "") { UseShellExecute = false };
                foreach (var k in psi.EnvironmentVariables.Keys.Cast<string>().Where(k => k.StartsWith("HALLOW_", StringComparison.OrdinalIgnoreCase)).ToList()) psi.EnvironmentVariables.Remove(k);
                psi.EnvironmentVariables["HALLOW_BROWSER_TESTDIR"] = run; psi.EnvironmentVariables["HALLOW_BROWSER_OFFSCREEN"] = "1";
                psi.EnvironmentVariables["HALLOW_BROWSER_HOSTRULES"] = "MAP play.example.com 127.0.0.1, MAP forum.example.org 127.0.0.1, MAP new.example.io 127.0.0.1"; psi.EnvironmentVariables["HALLOW_BROWSER_IGNORE_CERTS"] = "1";
                psi.EnvironmentVariables["HALLOW_BROWSER_KEYS_PIPE"] = "HallowKeys.Native." + Environment.UserName + ".test"; psi.EnvironmentVariables["HALLOW_BROWSER_KEYS_INSTALLED"] = "1";
                br = Process.Start(psi); try { br.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
                var ping = Wait(() => Cmd("ping", 2000), r => r != null && r.StartsWith("ok"), 25000);
                Ok(ping != null && ping.Contains("\"version\":\"" + Program.Version + "\""), "browser answers ping: " + ping);
                Wait(Tabs, t => t.Count >= 1 && (bool)t[0]["ready"], 30000); Thread.Sleep(800);
                Func<int, string, string> at = (tab, id) => Eval(tab, "(function(){var r=document.getElementById('" + id + "').getBoundingClientRect();return (r.left+12)+' '+(r.top+r.height/2);})()") ?? "";
                Func<int, string, List<string>> listAt = (tab, id) => { Cmd("test-k6-close"); var shown = I(K6(), "shown"); Cmd("test-k3-click " + at(tab, id)); var s = Wait(K6, x => I(x, "shown") > shown && B(x, "open"), 8000); return L(s, "rows"); };
                Func<int, string, string> val = (tab, id) => Eval(tab, "document.getElementById('" + id + "').value") ?? "";
                Func<string, string> pick = n => Val(Cmd("test-k6-pick " + n)) ?? "";
                Func<List<string>, string, int> row = (rs, start) => rs.FindIndex(x => x.StartsWith(start));

                // ---- A: typing in the page's username box filters the list - the letters stay in the page
                int t1 = Open(page);
                Ok(S(Tabs()[t1], "url").StartsWith(page), "A: the made-up sign-in page answers for play.example.com (mapped to this PC)");
                var rows = listAt(t1, "u");
                Ok(rows.Count == 2 && row(rows, "login|" + U1 + "|") >= 0 && row(rows, "login|" + U2 + "|") >= 0, "A: clicking the username box opens the list with this site's two logins: " + js.Serialize(rows));
                var pt0 = I(K12(), "pageTypes");
                Cmd("test-k1292-insert alt");
                var a1 = Wait(K12, x => S(x, "query") == "alt" && S(x, "last129") == "search: keys 1+0", 8000);
                Ok(val(t1, "u") == "alt", "A: the letters went into the page's username box (not taken by the list): " + val(t1, "u"));
                Ok(B(a1, "searching") && S(a1, "query") == "alt" && S(a1, "box") == "alt" && I(a1, "pageTypes") > pt0, "A: the list's search opened with the box's text \"alt\": query " + S(a1, "query") + ", box " + S(a1, "box") + ", " + S(a1, "last"));
                rows = L(a1, "rows");
                Ok(S(a1, "last129") == "search: keys 1+0" && rows.Count == 2 && rows[0] == "section|" + KeysPick129.ForThis + "|" && rows[1].StartsWith("login|" + U2), "A: ... searched Hallow Keys 2.30 - this site's matching login: " + js.Serialize(rows));
                Ok(B(K6(), "open") && !TestLog().Contains("\"alt\""), "A: the list stays open while you type; Keys' test log never has the query");
                Cmd("test-k1292-backspace 3");
                var a2 = Wait(K12, x => !B(x, "searching") && L(x, "rows").Count == 2, 8000);
                Ok(val(t1, "u") == "" && !B(a2, "searching") && S(a2, "query") == "" && L(a2, "rows").Count == 2 && row(L(a2, "rows"), "login|" + U1 + "|") >= 0, "A: emptying the box puts the list back: " + js.Serialize(L(a2, "rows")));
                Cmd("test-k1292-insert forum");
                var a3 = Wait(K12, x => S(x, "query") == "forum" && S(x, "last129") == "search: keys 0+1", 8000); rows = L(a3, "rows");
                Ok(rows.Count == 2 && rows[0] == "section|" + KeysPick129.Others + "|" && rows[1].StartsWith("other|" + U3 + "|Forum"), "A: \"forum\" typed in the page finds another site's login: " + js.Serialize(rows));
                var r0 = pick("1"); var a4 = K12();
                Ok(r0 == "stay" && S(a4, "view") == "confirm" && L(a4, "rows")[0].StartsWith("text|This login is saved for forum.example.org. Fill it on play.example.com?"), "A: ... which still asks first: " + js.Serialize(L(a4, "rows").Take(1)));
                pick("1");
                Ok(val(t1, "p") == "" && S(K12(), "view") == "list", "A: Cancel - nothing filled");
                // the password box never sends what you type
                Cmd("test-k1292-backspace 5"); rows = listAt(t1, "p"); var pt1 = I(K12(), "pageTypes");
                Cmd("test-k1292-insert Zq7"); Thread.Sleep(900); var a5 = K12();
                Ok(val(t1, "p").Length == 3, "A: typing in the password box goes into the page's password box");
                Ok(I(a5, "pageTypes") == pt1 && !B(a5, "searching") && S(a5, "query") == "" && L(a5, "rows").Count == 2, "A: ... and nothing of it reaches the list (no search, query empty): " + S(a5, "last"));

                // ---- B: typing while the list itself has the keyboard (after the down arrow): the same rule the list's text input runs
                var lt0 = I(K12(), "listTypes");
                Ok((Val(Cmd("test-k1292-listtype space")) ?? "") == "False", "B: a space first doesn't search (it presses the row you're on)");
                Ok((Val(Cmd("test-k1292-listtype p box")) ?? "") == "False", "B: in the list's own search box the box types for itself");
                Ok((Val(Cmd("test-k1292-listtype p")) ?? "") == "True", "B: a letter in the list opens the search with it");
                var b1 = K12();
                Ok(B(b1, "searching") && S(b1, "query") == "p" && S(b1, "box") == "p" && I(b1, "listTypes") == lt0 + 1 && S(b1, "last129").StartsWith("search: keys "), "B: query \"p\", searched: " + S(b1, "last129"));
                Cmd("test-k129-menu 1");
                Ok((Val(Cmd("test-k1292-listtype x")) ?? "") == "False" && S(K12(), "view") == "menu", "B: no typing into the search while a login's menu is open");
                Cmd("test-k6-close");

                // ---- C: a login page on a site with NO logins - the list still opens: search all logins, and the options
                Go(t1, empty);
                var el0 = I(K12(), "emptyLists");
                rows = listAt(t1, "u"); var c1 = K12();
                Ok(B(c1, "open") && B(c1, "noLogins") && I(c1, "emptyLists") == el0 + 1 && S(c1, "last") == "empty: search", "C: the list opens on new.example.io's sign-in page with no logins for it: " + S(c1, "last"));
                Ok(rows.Count == 4 && rows[0] == "section|No logins saved for new.example.io|" && rows[1].StartsWith("opt-gen|Generate password") && rows[2].StartsWith("opt-add|Add a login for this site") && rows[3].StartsWith("opt-open|Open Hallow Keys"), "C: \"No logins saved for new.example.io\", Generate password, Add a login for this site, Open Hallow Keys: " + js.Serialize(rows));
                Ok(B(c1, "searching") && S(c1, "placeholder") == KeysPick1292.SearchAll && S(c1, "box") == "" && S(c1, "boxTag") == "", "C: the search box is open, empty, one placeholder (1.30: no Tag hint drawn over it) \"" + S(c1, "placeholder") + "\" (searching " + B(c1, "searching") + ", box " + (c1.ContainsKey("box") && c1["box"] != null ? "[" + S(c1, "box") + "]" : "none") + ", " + S(c1, "boxParent") + ")");
                Cmd("test-k1292-insert forum");
                var c2 = Wait(K12, x => S(x, "query") == "forum" && S(x, "last129") == "search: keys 0+1", 8000); rows = L(c2, "rows");
                Ok(rows.Count == 2 && rows[1].StartsWith("other|" + U3 + "|Forum"), "C: typing in the page's box finds the login saved for forum.example.org: " + js.Serialize(rows));
                var c3r = pick("1"); var c3 = K12();
                Ok(c3r == "stay" && S(c3, "view") == "confirm" && L(c3, "rows")[0].StartsWith("text|This login is saved for forum.example.org. Fill it on new.example.io?"), "C: ... picking it asks first: " + js.Serialize(L(c3, "rows").Take(1)));
                pick("1"); Cmd("test-k1292-backspace 5");
                var c4 = Wait(K12, x => L(x, "rows").Count == 4, 8000);
                Ok(L(c4, "rows").Count == 4 && B(c4, "searching") && S(c4, "query") == "", "C: emptying the box - back to the line and the options, the search box still open");
                Cmd("test-k85-clearcopy");
                var c5 = pick("1");
                Ok(c5.StartsWith("A strong password is copied (from Hallow Keys") && S(K12(), "copied").StartsWith("password (") && !B(K6(), "open"), "C: Generate password - copied: " + c5);
                // a page that isn't a sign-in page gets no list
                Go(t1, plain); var sh0 = I(K6(), "shown"); var el1 = I(K12(), "emptyLists");
                Cmd("test-k3-click " + at(t1, "q")); Thread.Sleep(1500);
                Ok(I(K6(), "shown") == sh0 && !B(K6(), "open") && I(K12(), "emptyLists") == el1, "C: a page without a sign-in form (a search box) gets no list");

                // ---- D: Copy password / Copy 2FA code of ANOTHER site's login ask first; this site's copy at once
                Go(t1, page);
                Func<string, Dictionary<string, object>> otherMenu = act =>
                {
                    listAt(t1, "p"); Cmd("test-k129-search forum"); var m = Val(Cmd("test-k129-menu 1")) ?? "";
                    Ok(m == "menu: fill,copy-user,copy-pw,copy-2fa,show", "D: the menu of another site's login: " + m);
                    var i = L(K9(), "rows").FindIndex(x => x.StartsWith(act + "|")); var r = pick(i.ToString()); var d = K12();
                    Ok(r == "stay", "D: " + act + " - the list stays open for the question: " + r);
                    return d;
                };
                Cmd("test-k85-clearcopy"); var cp0 = I(K12(), "copies"); var as0 = I(K12(), "asks");
                var d1 = otherMenu("act-copy-pw"); rows = L(d1, "rows");
                Ok(S(d1, "view") == "confirm" && S(d1, "head") == "Copy a password from another site?" && rows.Count == 3 && rows[0].StartsWith("text|This login is saved for forum.example.org. Copy its password on play.example.com?|Only do this if you trust play.example.com."), "D: Copy password asks: " + js.Serialize(rows));
                Ok(rows[1].StartsWith("cancel|Cancel") && rows[2].StartsWith("confirm|Copy the password") && I(d1, "asks") == as0 + 1, "D: Cancel first (focused), then \"Copy the password\"");
                Ok(I(d1, "copies") == cp0 && S(d1, "copied") == "", "D: nothing copied while asking");
                var d2r = pick("1"); var d2 = K12();
                Ok(d2r == "stay" && S(d2, "view") == "list" && I(d2, "copies") == cp0 && S(d2, "copied") == "", "D: Cancel - back to the list, nothing copied");
                Cmd("test-k129-menu 1"); pick(L(K9(), "rows").FindIndex(x => x.StartsWith("act-copy-pw|")).ToString());
                pick("2"); var d3 = Wait(K12, x => I(x, "copies") > cp0, 8000);
                Ok(I(d3, "copies") == cp0 + 1 && S(d3, "copied") == "password (" + P3.Length + " characters)" && !B(K6(), "open"), "D: yes - the other site's password copied (the auto-clearing copy, Keys asked with crossSite): " + S(d3, "copied") + " / " + S(d3, "toast"));
                Cmd("test-k85-clearcopy");
                var d4 = otherMenu("act-copy-2fa"); rows = L(d4, "rows");
                Ok(S(d4, "view") == "confirm" && rows[0].StartsWith("text|This login is saved for forum.example.org. Copy its 2FA code on play.example.com?") && rows[2].StartsWith("confirm|Copy the 2FA code") && S(d4, "copied") == "", "D: Copy 2FA code asks too: " + js.Serialize(rows.Take(1)));
                var d5 = pick("2");
                Ok(d5.StartsWith("2FA code copied") && S(K12(), "copied") == "2FA code (6 digits)", "D: yes - the 2FA code copied: " + d5);
                Cmd("test-k85-clearcopy");
                listAt(t1, "p"); Cmd("test-k129-search forum"); Cmd("test-k129-menu 1"); var as1 = I(K12(), "asks");
                var d6 = pick(L(K9(), "rows").FindIndex(x => x.StartsWith("act-copy-user|")).ToString());
                Ok(d6 == "Username copied." && I(K12(), "asks") == as1, "D: Copy username of another site's login - no question (no secret): " + d6);
                // this site's login: copies at once, as before
                rows = listAt(t1, "p"); Cmd("test-k129-menu " + row(rows, "login|" + U1 + "|")); var cp1 = I(K12(), "copies"); var as2 = I(K12(), "asks");
                pick(L(K9(), "rows").FindIndex(x => x.StartsWith("act-copy-pw|")).ToString()); var d7 = Wait(K12, x => I(x, "copies") > cp1, 8000);
                Ok(I(d7, "copies") == cp1 + 1 && I(d7, "asks") == as2 && S(d7, "copied") == "password (" + P1.Length + " characters)", "D: this site's login - Copy password at once, no question: " + S(d7, "copied"));
                rows = listAt(t1, "p"); Cmd("test-k129-menu " + row(rows, "login|" + U1 + "|"));
                var d8 = pick(L(K9(), "rows").FindIndex(x => x.StartsWith("act-copy-2fa|")).ToString());
                Ok(d8.StartsWith("2FA code copied") && I(K12(), "asks") == as2, "D: this site's 2FA code - at once: " + d8);

                // ---- E: an older Hallow Keys (2.29, no search): the no-logins list says how to search all logins
                if (oldKeys != null)
                {
                    Cmd("test-k6-close"); StopKeys(); Thread.Sleep(800);
                    StartKeys(oldKeys);
                    Ok(Wait(() => KeysAnswer(), s => s == "ready", 30000) == "ready", "E: Hallow Keys " + FileVersionInfo.GetVersionInfo(oldKeys).FileVersion + " runs with the same made-up vault");
                    Cmd("test-k129-forget");
                    Go(t1, empty); rows = listAt(t1, "u"); var e1 = K12();
                    Ok(S(e1, "last") == "empty: old keys" && !B(e1, "searching") && rows.Count == 5 && rows[4] == "note|" + KeysPick129.Hint + ".|", "E: the line, the options and the update note: " + js.Serialize(rows));
                }
                else Info("E skipped: set HALLOW_BROWSER_TEST_KEYSEXE_OLD to a Hallow Keys 2.29 exe");
            }
            catch (Exception e) { Ok(false, "exception: " + e); }
            finally
            {
                try { if (br != null && !br.HasExited) { Cmd("quit", 3000); if (!br.WaitForExit(8000)) br.Kill(); } } catch { }
                foreach (var k in new[] { newKeys, oldKeys }) { if (k == null) continue; keysCopy = k; StopKeys(); }
                Thread.Sleep(1500);
                foreach (var p in Process.GetProcessesByName("HallowBrowser")) { try { if (string.Equals(p.MainModule.FileName, exe, StringComparison.OrdinalIgnoreCase) && p.StartTime >= t0) p.Kill(); } catch { } }
                tls.Stop();
            }
            Console.WriteLine(fail == 0 ? "ALL " + pass + " PASSED" : fail + " FAILED (" + pass + " passed)");
            return fail == 0 ? 0 : 1;
        }
    }
}
