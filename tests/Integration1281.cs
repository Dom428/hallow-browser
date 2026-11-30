// Hallow Browser 1.28.1 - integration test "v1281": the REAL pair. The real browser (off-screen, test mode) against the REAL Hallow Keys
// app - a copy of its built exe (HALLOW_BROWSER_TEST_KEYSEXE, else ..\HallowKeys\package\HallowKeys.exe), started in Keys' own test
// mode (HALLOW_KEYS_TESTDIR = this test's folder, HALLOW_KEYS_TEST_NOSHOW, "--tray": no window) with a MADE-UP vault that Keys' own code
// writes there (tests\keys-standin\PairVault1281.cs). Keys' test pipe is HallowKeys.Native.<user>.test and its session.key sits in
// <test folder>\HallowKeys - the browser's test mode reads the same file (HALLOW_BROWSER_KEYS_PIPE names the pipe). A local HTTPS sign-in
// page with a made-up name (pairshop.test). The real Hallow Keys, its vault, %APPDATA%\HallowKeys and its pipes are never used; only
// the processes this test started are stopped.
//  1. Keys unlocked: the list shows the made-up login and a pick fills it.
//  2. Keys locked: the list's "Unlock Hallow Keys".
//  3. Keys not running: the key and "Hallow Keys isn't open" - "Open Hallow Keys"; nothing starts by itself; the click starts Keys (the
//     test's copy) and the list refreshes itself with the login once Keys is unlocked; a pick fills it.
//  4. Settings' switches: the list off - no list; autofill off - no key.
//   BrowserTests.exe --integration <HallowBrowser.exe> <work folder> v1281
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Web.Script.Serialization;

namespace HallowBrowser.Tests
{
    public static class Integration1281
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
        static int Open(string url) { Cmd("test-activate " + (Tabs().Count - 1)); var r = Val(Cmd("test-new " + url)); int i; if (!int.TryParse(r, out i)) return -1; Wait(Tabs, t => i < t.Count && (bool)t[i]["ready"], 15000); Thread.Sleep(300); return i; }
        static void Go(int tab, string url) { Cmd("test-activate " + tab); Cmd("test-nav " + tab + " " + url); Wait(Tabs, t => tab < t.Count && (bool)t[tab]["ready"], 15000); Thread.Sleep(300); }
        static Dictionary<string, object> J(string reply) { try { return js.Deserialize<Dictionary<string, object>>(Val(reply) ?? "{}"); } catch { return new Dictionary<string, object>(); } }
        static Dictionary<string, object> K3() { return J(Cmd("test-k3-state")); }
        static Dictionary<string, object> K6() { return J(Cmd("test-k6-state")); }
        static List<string> L(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o is System.Collections.ArrayList ? ((System.Collections.ArrayList)o).Cast<object>().Select(x => x == null ? "" : x.ToString()).ToList() : new List<string>(); }
        static string S(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o != null ? o.ToString() : ""; }
        static int I(Dictionary<string, object> d, string k) { int n; return int.TryParse(S(d, k), out n) ? n : -99; }
        static bool B(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o is bool && (bool)o; }
        static string Pick(int n) { return Val(Cmd("test-k6-pick " + n)) ?? ""; }

        const string Pw = "Made-up Test Master 1281!", User = "pair.player@example.test", Pass = "made-up-pair-PW-1281";
        static string keysCopy, run;
        // the test's own copy of Hallow Keys (only processes started from that exact file are ever stopped)
        static List<Process> KeysProcs()
        {
            var l = new List<Process>();
            foreach (var p in Process.GetProcessesByName("HallowKeys")) { try { if (string.Equals(p.MainModule.FileName, keysCopy, StringComparison.OrdinalIgnoreCase)) l.Add(p); } catch { } }
            return l;
        }
        static void StopKeys()
        {
            foreach (var p in KeysProcs()) { try { p.Kill(); p.WaitForExit(5000); } catch { } }
            Wait(() => KeysAnswer(), x => x == "off", 8000);   // its test pipe is gone
        }
        static void KeysEnv(ProcessStartInfo p, bool unlock)
        {
            foreach (var k in p.EnvironmentVariables.Keys.Cast<string>().Where(k => k.StartsWith("HALLOW_", StringComparison.OrdinalIgnoreCase) || k.StartsWith("HK1281_", StringComparison.OrdinalIgnoreCase)).ToList()) p.EnvironmentVariables.Remove(k);
            p.EnvironmentVariables["HALLOW_KEYS_TESTDIR"] = run;
            p.EnvironmentVariables["HALLOW_KEYS_TEST_NOSHOW"] = "1";
            if (unlock) p.EnvironmentVariables["HALLOW_KEYS_TEST_UNLOCK"] = Pw;
        }
        static bool StartKeys(bool unlock)
        {
            var p = new ProcessStartInfo(keysCopy, "--tray") { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(keysCopy) };
            KeysEnv(p, unlock);
            using (var k = Process.Start(p)) { try { k.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { } }
            var want = unlock ? "ready" : "locked";
            return Wait(() => KeysAnswer(), s => s == want, 30000) == want;
        }
        // Keys' status on its test pipe, asked the way the browser asks (test pipe, the test folder's session.key)
        static string KeysAnswer()
        {
            try
            {
                var secret = File.ReadAllText(Path.Combine(run, "HallowKeys", "session.key")).Trim();
                using (var c = new System.IO.Pipes.NamedPipeClientStream(".", "HallowKeys.Native." + Environment.UserName + ".test", System.IO.Pipes.PipeDirection.InOut))
                {
                    c.Connect(1000);
                    var b = System.Text.Encoding.UTF8.GetBytes(secret + " {\"type\":\"status\"}\n"); c.Write(b, 0, b.Length); c.Flush();
                    var t = new StreamReader(c).ReadLineAsync(); if (!t.Wait(3000) || t.Result == null) return "none";
                    var d = js.Deserialize<Dictionary<string, object>>(t.Result); return B(d, "locked") ? "locked" : B(d, "ok") ? "ready" : "no";
                }
            }
            catch { return "off"; }
        }

        public static int Main(string exe, string dir)
        {
            exe = Path.GetFullPath(exe);
            run = Path.Combine(dir, "run"); Directory.CreateDirectory(run);
            Environment.SetEnvironmentVariable("HALLOW_BROWSER_TESTDIR", run);
            try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
            // ---- the real Hallow Keys: a copy of its build, and the made-up vault written by its own code
            var repo = Path.GetDirectoryName(exe);
            var src = Environment.GetEnvironmentVariable("HALLOW_BROWSER_TEST_KEYSEXE");
            if (string.IsNullOrEmpty(src)) src = Path.Combine(Path.GetDirectoryName(repo), "HallowKeys", "package", "HallowKeys.exe");
            if (!File.Exists(src) || src.IndexOf(@"\Programs\Hallow Keys\", StringComparison.OrdinalIgnoreCase) >= 0) { Info("skipped: needs Hallow Keys' built exe (not the installed one): " + src); Console.WriteLine("INTEGRATION v1281: SKIPPED"); return 0; }
            var kdir = Path.Combine(dir, "keys"); Directory.CreateDirectory(kdir);
            keysCopy = Path.Combine(kdir, "HallowKeys.exe");
            for (int i = 0; ; i++) { try { File.Copy(src, keysCopy, true); break; } catch (IOException) { if (i > 20) throw; Thread.Sleep(500); } }
            Info("Hallow Keys under test: " + FileVersionInfo.GetVersionInfo(keysCopy).FileVersion + " (a copy of " + Path.GetFileName(Path.GetDirectoryName(src)) + "\\HallowKeys.exe)");
            var fw = Path.Combine(Environment.GetEnvironmentVariable("WINDIR"), @"Microsoft.NET\Framework64\v4.0.30319");
            var maker = Path.Combine(kdir, "pairvault1281.exe");
            var csc = new ProcessStartInfo(Path.Combine(fw, "csc.exe"), "/nologo /target:exe \"/out:" + maker + "\" \"/reference:" + keysCopy + "\" \"/reference:" + Path.Combine(fw, "System.Core.dll") + "\" \"/reference:" + Path.Combine(fw, "System.Runtime.Serialization.dll") + "\" \"" + Path.Combine(repo, "tests", "keys-standin", "PairVault1281.cs") + "\"")
                { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
            using (var c = Process.Start(csc)) { var o = c.StandardOutput.ReadToEnd(); c.WaitForExit(); if (c.ExitCode != 0) { Ok(false, "the vault maker didn't build: " + o.Trim()); Console.WriteLine("1 FAILED"); return 1; } }

            var cert = TlsServer.TestCert();
            var tls = new Integration126.Tls(cert); int P = 0;
            tls.Route = (h, path) => h == "pairshop.test" && path == "/login.html" ? Integration126.Page("Sign in", Integration126.LoginForm) : h == "pairshop.test" && path == "/plain.html" ? Integration126.Page("Nothing to fill", "<p>No boxes here.</p>") : null;
            tls.Start(); P = tls.Port;
            Func<string, string> U = h => "https://" + h + ":" + P;
            var t0 = DateTime.Now; Process br = null;
            var pipe = "HallowKeys.Native." + Environment.UserName + ".test";
            try
            {
                var mk = new ProcessStartInfo(maker) { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
                KeysEnv(mk, false); mk.EnvironmentVariables["HK1281_PW"] = Pw; mk.EnvironmentVariables["HK1281_SITE"] = U("pairshop.test");
                string made; using (var m = Process.Start(mk)) { made = m.StandardOutput.ReadToEnd().Trim(); m.WaitForExit(); }
                Ok(made.StartsWith("vault ") && made.StartsWith("vault " + run, StringComparison.OrdinalIgnoreCase), "Hallow Keys' own code wrote the made-up vault in the test folder: " + made.Replace(run, "<test folder>"));

                // ================= 1. Keys unlocked
                Ok(StartKeys(true), "the real Hallow Keys is running in its test mode (no window), unlocked, on " + pipe);
                var psi = new ProcessStartInfo(exe, "") { UseShellExecute = false };
                foreach (var k in psi.EnvironmentVariables.Keys.Cast<string>().Where(k => k.StartsWith("HALLOW_", StringComparison.OrdinalIgnoreCase)).ToList()) psi.EnvironmentVariables.Remove(k);
                psi.EnvironmentVariables["HALLOW_BROWSER_TESTDIR"] = run;
                psi.EnvironmentVariables["HALLOW_BROWSER_OFFSCREEN"] = "1";
                psi.EnvironmentVariables["HALLOW_BROWSER_HOSTRULES"] = "MAP *.test 127.0.0.1";
                psi.EnvironmentVariables["HALLOW_BROWSER_IGNORE_CERTS"] = "1";
                psi.EnvironmentVariables["HALLOW_BROWSER_KEYS_PIPE"] = pipe;
                psi.EnvironmentVariables["HALLOW_BROWSER_KEYS_INSTALLED"] = "1";
                psi.EnvironmentVariables["HALLOW_BROWSER_KEYS_EXE"] = keysCopy;   // the Keys the browser starts on "Open Hallow Keys" (the test's copy)
                psi.EnvironmentVariables["HALLOW_BROWSER_KEYS_ARGS"] = "--tray";
                // ...which inherits the browser's environment: Keys' test folder, no window, and the made-up master password (it unlocks itself)
                psi.EnvironmentVariables["HALLOW_KEYS_TESTDIR"] = run; psi.EnvironmentVariables["HALLOW_KEYS_TEST_NOSHOW"] = "1"; psi.EnvironmentVariables["HALLOW_KEYS_TEST_UNLOCK"] = Pw;
                br = Process.Start(psi); try { br.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
                var ping = Wait(() => Cmd("ping", 2000), r => r != null && r.StartsWith("ok"), 25000);
                Ok(ping != null && ping.Contains("\"version\":\"" + Program.Version + "\""), "browser answers ping: " + ping);
                Wait(Tabs, t => t.Count >= 1 && (bool)t[0]["ready"], 30000); Thread.Sleep(800);

                Func<int, string, string> boxAt = (tab, id) => Eval(tab, "(function(){var r=document.getElementById('" + id + "').getBoundingClientRect();return (r.left+12)+' '+(r.top+r.height/2);})()") ?? "";
                Action<int, string> click = (tab, id) => { Cmd("test-k3-click " + boxAt(tab, id)); Thread.Sleep(250); };
                Func<int, Dictionary<string, object>> listAfter = shown0 => Wait(K6, s => I(s, "shown") > shown0 && B(s, "open"), 8000);
                Func<int, string> vals = tab => Eval(tab, "document.getElementById('u').value+'|'+document.getElementById('p').value");
                Action<int> clear = tab => Eval(tab, "document.getElementById('u').value='';document.getElementById('p').value='';'ok'");

                int t1 = Open(U("pairshop.test") + "/login.html");
                var k3 = Wait(K3, s => I(s, "logins") == 1, 10000);
                Ok(I(k3, "logins") == 1 && B(k3, "key"), "Keys unlocked: the browser found the made-up login for the page (the key shows): " + js.Serialize(k3));
                var shown = I(K6(), "shown"); click(t1, "u");
                var s1 = listAfter(shown);
                Ok(B(s1, "open") && L(s1, "rows").SequenceEqual(new[] { "login|" + User + "|Pair Shop" }) && S(s1, "head") == "Hallow Keys", "Keys unlocked: the list shows the made-up login (from the real Keys 2.24): " + js.Serialize(L(s1, "rows")));
                var p1 = Pick(0);
                Ok(p1.StartsWith("Filled " + User) && vals(t1) == User + "|" + Pass, "...and a pick fills it (username and password from the real Keys): " + p1);
                var km1 = J(Cmd("test-k6-keymenu"));
                Ok(L(km1, "texts").Any(x => x.Contains(User)) && !L(km1, "rows").Contains("start"), "...the key menu lists it too (no \"Open Hallow Keys\")");

                // ================= 2. Keys locked
                StopKeys();
                Ok(StartKeys(false), "the real Hallow Keys restarted, locked");
                clear(t1); Go(t1, U("pairshop.test") + "/login.html"); Thread.Sleep(1500);
                shown = I(K6(), "shown"); click(t1, "u");
                var s2 = listAfter(shown);
                Ok(S(s2, "head") == "Hallow Keys is locked" && L(s2, "rows").Count == 1 && L(s2, "rows")[0].StartsWith("unlock|Unlock Hallow Keys|"), "Keys locked: the list's Unlock row: " + S(s2, "head") + " " + js.Serialize(L(s2, "rows")));
                Ok(B(K6(), "locked") && !B(K6(), "notOpen") && vals(t1) == "|", "...the tab knows Keys is locked (not \"not open\"); nothing filled");
                Cmd("test-k6-close");

                // ================= 3. Keys not running
                StopKeys();
                Ok(KeysAnswer() == "off" && KeysProcs().Count == 0, "Hallow Keys stopped (its test pipe is gone)");
                Go(t1, U("pairshop.test") + "/login.html");
                var s3k = Wait(K6, s => B(s, "notOpen") && B(s, "keyShown"), 8000);
                Ok(B(s3k, "notOpen") && B(s3k, "keyShown") && S(s3k, "keyTip") == "Hallow Keys isn't open - click to open it", "Keys not running: the key in the address bar shows the state: " + S(s3k, "keyTip"));
                var km = J(Cmd("test-k6-keymenu"));
                Ok(L(km, "texts").Any(x => x.StartsWith("Hallow Keys isn't open")) && L(km, "rows").Contains("start") && L(km, "texts").Contains(KeysOpen.Tip), "...its menu: \"Hallow Keys isn't open\", Open Hallow Keys and the tip: " + js.Serialize(L(km, "texts")));
                shown = I(K6(), "shown"); click(t1, "u");
                var s3 = listAfter(shown);
                Ok(S(s3, "head") == "Hallow Keys isn't open" && L(s3, "rows").SequenceEqual(new[] { "start|Open Hallow Keys|Your logins show here after you unlock it" }) && S(s3, "tip") == KeysOpen.Tip, "Keys not running: the new list - \"Hallow Keys isn't open\", one row \"Open Hallow Keys\", the tip: " + js.Serialize(L(s3, "rows")));
                Thread.Sleep(3000);
                Ok(I(K6(), "starts") == 0 && KeysProcs().Count == 0 && KeysAnswer() == "off", "...nothing starts by itself (no click, no Keys)");
                var p3 = Pick(0);
                Ok(p3.StartsWith("Opening Hallow Keys") && I(K6(), "starts") == 1, "the click on \"Open Hallow Keys\" starts it: " + p3);
                var s3w = K6();
                Ok(B(s3w, "open") && S(s3w, "head") == "Opening Hallow Keys..." && I(s3w, "wait") > 0, "...the list waits for it: " + S(s3w, "head"));
                Ok(Wait(() => KeysProcs().Count, n => n == 1, 15000) == 1, "...the test's Hallow Keys copy is running (started by the browser, in its test mode)");
                var s3r = Wait(K6, s => I(s, "waitRefreshes") >= 1 && B(s, "open") && L(s, "rows").Any(r => r.StartsWith("login|")), 30000);
                Ok(L(s3r, "rows").SequenceEqual(new[] { "login|" + User + "|Pair Shop" }) && S(s3r, "waitEnd") == "unlocked", "once Keys answers unlocked the list refreshes itself with the login: " + js.Serialize(L(s3r, "rows")) + " (" + S(s3r, "waitEnd") + ")");
                Ok(!B(s3r, "notOpen") && B(s3r, "keyShown"), "...and the key is back to normal");
                var p3b = Pick(0);
                Ok(p3b.StartsWith("Filled " + User) && vals(t1) == User + "|" + Pass, "...a pick fills it: " + p3b);

                // the wait ends when you leave the page (it never keeps asking Keys in the background)
                StopKeys(); clear(t1); Go(t1, U("pairshop.test") + "/login.html"); Wait(K6, s => B(s, "notOpen"), 8000);
                shown = I(K6(), "shown"); click(t1, "u"); listAfter(shown);
                var refreshed = I(K6(), "waitRefreshes"); Pick(0);
                Go(t1, U("pairshop.test") + "/plain.html");
                var s3e = Wait(K6, s => S(s, "waitEnd") != "unlocked", 6000);
                Ok(S(s3e, "waitEnd") == "a newer wait or another page" && I(s3e, "starts") == 2, "a second click, then another page: the wait ends at once (" + S(s3e, "waitEnd") + ")");
                Thread.Sleep(4000);
                Ok(I(K6(), "waitRefreshes") == refreshed && !B(K6(), "open"), "...and no list comes back on the other page once Keys is unlocked");

                // the tip: "Got it" hides it for good
                StopKeys(); clear(t1); Go(t1, U("pairshop.test") + "/login.html"); Wait(K6, s => B(s, "notOpen"), 8000);
                shown = I(K6(), "shown"); click(t1, "u"); listAfter(shown);
                Ok(Cmd("test-k6-tipdone") == "ok" && B(K6(), "tipDone"), "\"Got it\" on the tip is kept in settings");
                Cmd("test-k6-close"); shown = I(K6(), "shown"); click(t1, "p");
                var s4 = listAfter(shown);
                Ok(S(s4, "head") == "Hallow Keys isn't open" && S(s4, "tip") == "", "...and the list doesn't show it again");
                Cmd("test-k6-close");

                // ================= 4. Settings' switches, exactly as before
                Cmd("test-k6-set inline off");
                Go(t1, U("pairshop.test") + "/login.html"); Wait(K6, s => B(s, "notOpen"), 8000);
                shown = I(K6(), "shown"); click(t1, "u"); Thread.Sleep(1200);
                var s4b = K6(); Ok(I(s4b, "shown") == shown && !B(s4b, "open") && B(s4b, "notOpen"), "Settings: suggestions off - no list, even when Keys isn't open (the page isn't even watched; the key still shows the state)");
                Cmd("test-k6-set inline on");
                Cmd("test-k6-set keyson off");
                Go(t1, U("pairshop.test") + "/login.html"); Thread.Sleep(2500);
                shown = I(K6(), "shown"); click(t1, "u"); Thread.Sleep(1200);
                var s5 = K6();
                Ok(!B(s5, "keyShown") && !B(s5, "notOpen") && I(s5, "shown") == shown, "Settings: Hallow Keys autofill off - no key and no list");
                Cmd("test-k6-set keyson on");
                Ok(I(K6(), "starts") == 2 && KeysProcs().Count == 0, "Keys was started only by the two clicks");

                // ================= nothing secret kept
                Ok(!Directory.GetFiles(run, "*", SearchOption.AllDirectories).Where(f => f.IndexOf(Path.Combine(run, "HallowKeys"), StringComparison.OrdinalIgnoreCase) < 0 && new FileInfo(f).Length < 4000000 && !f.EndsWith(".exe") && !f.EndsWith(".dll")).Any(f => { try { return File.ReadAllText(f).Contains(Pass) || File.ReadAllText(f).Contains(Pw); } catch { return false; } }), "no password (the login's or the made-up master) in the browser's own files");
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
