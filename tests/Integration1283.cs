// Hallow Browser 1.28.3 - integration test "v1283": the REAL pair, as v1281 - the real browser (off-screen, test mode) against the REAL Hallow Keys
// app (a copy of its built exe: HALLOW_BROWSER_TEST_KEYSEXE, else ..\HallowKeys\package\HallowKeys.exe), in Keys' own test mode with a MADE-UP
// vault its own code writes (tests\keys-standin\PairVault1283.cs): "Pair Shop" saved for the page, and a login titled "otherbrand.test" that
// ALSO has the page saved as one of its websites. Keys 2.25's "match" says which saved website matched; the browser's inline list and key
// menu show "otherbrand.test - saved for pairshop.test" for that one and "Pair Shop" as before. A local HTTPS page with made-up names.
// The real Hallow Keys, its vault, %APPDATA%\HallowKeys and its pipes are never used; only the processes this test started are stopped.
//   BrowserTests.exe --integration <HallowBrowser.exe> <work folder> v1283
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Web.Script.Serialization;

namespace HallowBrowser.Tests
{
    public static class Integration1283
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

        const string Pw = "Made-up Test Master 1283!", User = "pair.player@example.test", Pass = "made-up-pair-PW-1283";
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
            foreach (var k in p.EnvironmentVariables.Keys.Cast<string>().Where(k => k.StartsWith("HALLOW_", StringComparison.OrdinalIgnoreCase) || k.StartsWith("HK1283_", StringComparison.OrdinalIgnoreCase)).ToList()) p.EnvironmentVariables.Remove(k);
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
            var repo = Path.GetDirectoryName(exe);
            var src = Environment.GetEnvironmentVariable("HALLOW_BROWSER_TEST_KEYSEXE");
            if (string.IsNullOrEmpty(src)) src = Path.Combine(Path.GetDirectoryName(repo), "HallowKeys", "package", "HallowKeys.exe");
            if (!File.Exists(src) || src.IndexOf(@"\Programs\Hallow Keys\", StringComparison.OrdinalIgnoreCase) >= 0) { Info("skipped: needs Hallow Keys' built exe (not the installed one): " + src); Console.WriteLine("INTEGRATION v1283: SKIPPED"); return 0; }
            var kdir = Path.Combine(dir, "keys"); Directory.CreateDirectory(kdir);
            keysCopy = Path.Combine(kdir, "HallowKeys.exe");
            for (int i = 0; ; i++) { try { File.Copy(src, keysCopy, true); break; } catch (IOException) { if (i > 20) throw; Thread.Sleep(500); } }
            var kv = FileVersionInfo.GetVersionInfo(keysCopy).FileVersion; Info("Hallow Keys under test: " + kv);
            var fw = Path.Combine(Environment.GetEnvironmentVariable("WINDIR"), @"Microsoft.NET\Framework64\v4.0.30319");
            var maker = Path.Combine(kdir, "pairvault1283.exe");
            var csc = new ProcessStartInfo(Path.Combine(fw, "csc.exe"), "/nologo /target:exe \"/out:" + maker + "\" \"/reference:" + keysCopy + "\" \"/reference:" + Path.Combine(fw, "System.Core.dll") + "\" \"/reference:" + Path.Combine(fw, "System.Runtime.Serialization.dll") + "\" \"" + Path.Combine(repo, "tests", "keys-standin", "PairVault1283.cs") + "\"")
                { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
            using (var c = Process.Start(csc)) { var o = c.StandardOutput.ReadToEnd(); c.WaitForExit(); if (c.ExitCode != 0) { Ok(false, "the vault maker didn't build: " + o.Trim()); Console.WriteLine("1 FAILED"); return 1; } }
            var cert = TlsServer.TestCert();
            var tls = new Integration126.Tls(cert);
            tls.Route = (h, path) => h == "pairshop.test" && path == "/login.html" ? Integration126.Page("Sign in", Integration126.LoginForm) : null;
            tls.Start(); var P = tls.Port;
            Func<string, string> U = h => "https://" + h + ":" + P;
            var t0 = DateTime.Now; Process br = null;
            var pipe = "HallowKeys.Native." + Environment.UserName + ".test";
            try
            {
                var mk = new ProcessStartInfo(maker) { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
                KeysEnv(mk, false); mk.EnvironmentVariables["HK1283_PW"] = Pw; mk.EnvironmentVariables["HK1283_SITE"] = U("pairshop.test");
                string made; using (var m = Process.Start(mk)) { made = m.StandardOutput.ReadToEnd().Trim(); m.WaitForExit(); }
                Ok(made.StartsWith("vault " + run, StringComparison.OrdinalIgnoreCase), "Hallow Keys' own code wrote the made-up vault in the test folder: " + made.Replace(run, "<test folder>"));
                Ok(StartKeys(true), "the real Hallow Keys (" + kv + ") is running in its test mode (no window), unlocked, on " + pipe);
                var psi = new ProcessStartInfo(exe, "") { UseShellExecute = false };
                foreach (var k in psi.EnvironmentVariables.Keys.Cast<string>().Where(k => k.StartsWith("HALLOW_", StringComparison.OrdinalIgnoreCase)).ToList()) psi.EnvironmentVariables.Remove(k);
                psi.EnvironmentVariables["HALLOW_BROWSER_TESTDIR"] = run; psi.EnvironmentVariables["HALLOW_BROWSER_OFFSCREEN"] = "1";
                psi.EnvironmentVariables["HALLOW_BROWSER_HOSTRULES"] = "MAP *.test 127.0.0.1"; psi.EnvironmentVariables["HALLOW_BROWSER_IGNORE_CERTS"] = "1";
                psi.EnvironmentVariables["HALLOW_BROWSER_KEYS_PIPE"] = pipe; psi.EnvironmentVariables["HALLOW_BROWSER_KEYS_INSTALLED"] = "1";
                psi.EnvironmentVariables["HALLOW_BROWSER_KEYS_EXE"] = keysCopy; psi.EnvironmentVariables["HALLOW_BROWSER_KEYS_ARGS"] = "--tray";
                br = Process.Start(psi); try { br.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
                var ping = Wait(() => Cmd("ping", 2000), r => r != null && r.StartsWith("ok"), 25000);
                Ok(ping != null && ping.Contains("\"version\":\"" + Program.Version + "\""), "browser answers ping: " + ping);
                Wait(Tabs, t => t.Count >= 1 && (bool)t[0]["ready"], 30000); Thread.Sleep(800);
                Func<int, string, string> boxAt = (tab, id) => Eval(tab, "(function(){var r=document.getElementById('" + id + "').getBoundingClientRect();return (r.left+12)+' '+(r.top+r.height/2);})()") ?? "";
                int t1 = Open(U("pairshop.test") + "/login.html");
                var k3 = Wait(K3, s => I(s, "logins") == 2, 10000);
                Ok(I(k3, "logins") == 2, "both made-up logins match the page (each has it saved): " + js.Serialize(k3));
                var shown = I(K6(), "shown"); Cmd("test-k3-click " + boxAt(t1, "u")); Thread.Sleep(250);
                var s1 = Wait(K6, s => I(s, "shown") > shown && B(s, "open"), 8000);
                var rows = L(s1, "rows");
                Ok(rows.Contains("login|other.player@example.test|otherbrand.test - saved for pairshop.test"), "the inline list: the login titled for another site says which saved website matched: " + js.Serialize(rows));
                Ok(rows.Contains("login|" + User + "|Pair Shop"), "...and a title that isn't a site stays as it was");
                var km = J(Cmd("test-k6-keymenu")); var texts = L(km, "texts");
                Ok(texts.Any(x => x.Contains("other.player@example.test") && x.Contains("otherbrand.test - saved for pairshop.test")), "the key menu says the same: " + js.Serialize(texts));
                Ok(texts.Any(x => x.Contains(User) && x.EndsWith("Pair Shop")), "...and Pair Shop as before");
                Cmd("test-k6-close");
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
