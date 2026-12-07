// Hallow Browser 1.29 - integration test "v129": the REAL pair, as v1285 - the real browser (off-screen, test mode) against the REAL Hallow Keys
// 2.30 (a copy of its built exe: HALLOW_BROWSER_TEST_KEYSEXE, else ..\HallowKeys\package\HallowKeys.exe) in Keys' own test mode, with a MADE-UP
// vault its own code writes (tests\keys-standin\PairVault129.cs): two logins for play.example.com (one with a 2FA key, one in a coloured
// folder), one for forum.example.org (with a 2FA key) and one for shop.example.net. Local HTTPS pages answer for those names (host rules map
// them to this PC; nothing leaves it). Checks: the row icons, search ("For this site" / "Other logins"; Keys' answer carries no secret), the
// question before another site's login (Cancel, then yes), the fill with crossSite, "Also use this login on <host>", Keys still refusing
// another site's login without the flag (or from a frame), the "⋯" menu (Copy username / password / 2FA code, Show in Hallow Keys - Keys'
// test log says it selected the login, Not on this site + Undo), the head's options. With HALLOW_BROWSER_TEST_KEYSEXE_OLD (a 2.29 exe): the
// browser filters this site's logins itself and shows the update hint.
// The real Hallow Keys, its vault, %APPDATA%\HallowKeys, its pipes and the real clipboard are never used; only the processes this test
// started are stopped. Passwords are made up, compared in memory and never printed.
//   BrowserTests.exe --integration <HallowBrowser.exe> <work folder> v129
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
    public static class Integration129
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
            if (!File.Exists(src) || src.IndexOf(@"\Programs\Hallow Keys\", StringComparison.OrdinalIgnoreCase) >= 0) { Info("skipped: needs Hallow Keys' built exe (not the installed one): " + src); Console.WriteLine("INTEGRATION v129: SKIPPED"); return 0; }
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
                if (path == "/otp.html") return Integration126.Page("Signed in", "<p>Done</p>");
                return null;
            };
            tls.Start(); var P = tls.Port;
            var site = "https://play.example.com:" + P; var other = "https://forum.example.org:" + P; var other2 = "https://shop.example.net:" + P;
            var page = site + "/login.html";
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
                psi.EnvironmentVariables["HALLOW_BROWSER_HOSTRULES"] = "MAP play.example.com 127.0.0.1, MAP forum.example.org 127.0.0.1"; psi.EnvironmentVariables["HALLOW_BROWSER_IGNORE_CERTS"] = "1";
                psi.EnvironmentVariables["HALLOW_BROWSER_KEYS_PIPE"] = "HallowKeys.Native." + Environment.UserName + ".test"; psi.EnvironmentVariables["HALLOW_BROWSER_KEYS_INSTALLED"] = "1";
                br = Process.Start(psi); try { br.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
                var ping = Wait(() => Cmd("ping", 2000), r => r != null && r.StartsWith("ok"), 25000);
                Ok(ping != null && ping.Contains("\"version\":\"" + Program.Version + "\""), "browser answers ping: " + ping);
                Wait(Tabs, t => t.Count >= 1 && (bool)t[0]["ready"], 30000); Thread.Sleep(800);
                Func<int, string, string> at = (tab, id) => Eval(tab, "(function(){var r=document.getElementById('" + id + "').getBoundingClientRect();return (r.left+12)+' '+(r.top+r.height/2);})()") ?? "";
                Func<int, List<string>> listFor = tab => { Cmd("test-k6-close"); var shown = I(K6(), "shown"); Cmd("test-k3-click " + at(tab, "p")); var s = Wait(K6, x => I(x, "shown") > shown && B(x, "open"), 8000); return L(s, "rows"); };
                Func<int, string> box = tab => Eval(tab, "document.getElementById('p').value") ?? "";
                Func<int, string> user = tab => Eval(tab, "document.getElementById('u').value") ?? "";
                Func<string, string> pick = n => Val(Cmd("test-k6-pick " + n)) ?? "";
                Func<List<string>, string, int> row = (rs, start) => rs.FindIndex(x => x.StartsWith(start));

                // ---- A: the list - this site's two logins, each with an icon (a letter tile; the folder's colour for the one in "Games") and "⋯"
                int t1 = Open(page);
                Ok(S(Tabs()[t1], "url").StartsWith(page), "A: the made-up sign-in page answers for play.example.com (mapped to this PC)");
                var rows = listFor(t1); var a = K9();
                Ok(rows.Count == 2 && row(rows, "login|" + U1 + "|") >= 0 && row(rows, "login|" + U2 + "|") >= 0, "A: this site's two logins: " + js.Serialize(rows));
                var icons = L(a, "icons");
                Ok(icons.Count == 2 && icons[row(rows, "login|" + U2 + "|")] == "letter-folder" && icons[row(rows, "login|" + U1 + "|")] != "letter-folder" && icons.All(x => x.StartsWith("letter") || x == "favicon" || x == "brand"), "A: each row has the site's picture; the \"Games\" login's letter is in its folder's colour: " + js.Serialize(icons));
                Ok(I(a, "mores") == 2 && B(a, "searchable") && S(a, "view") == "list", "A: a \"⋯\" on each login; the list can search");

                // ---- B: Keys' search answer itself - only the listed fields, never a password, 2FA key or code
                var sr = KeysAsk(Q("type", "search", "url", page, "q", "player"));
                var allowed = new[] { "id", "title", "username", "site", "totp", "forPage", "folderColor", "folderIcon", "origin", "icon", "iconKind" };   // 1.30: Keys 2.32 adds where it is saved (origin) and, when asked, the row's picture
                var srItems = sr != null && sr.ContainsKey("items") ? ((System.Collections.ArrayList)sr["items"]).Cast<Dictionary<string, object>>().ToList() : new List<Dictionary<string, object>>();
                Ok(B(sr, "ok") && srItems.Count == 4 && srItems.All(d => d.Keys.All(k => allowed.Contains(k))), "B: Keys' \"search\" rows carry only " + string.Join(", ", allowed) + " (4 rows)");
                var raw = js.Serialize(sr ?? new Dictionary<string, object>());
                Ok(new[] { P1, P2, P3, P4, "JBSWY3DPEHPK3PXP" }.All(x => raw.IndexOf(x, StringComparison.Ordinal) < 0), "B: no password or 2FA key anywhere in the answer");
                Ok(srItems.Any(d => S(d, "username") == U2 && S(d, "folderColor") == "#059669"), "B: the folder's colour comes with the row");

                // ---- C: search in the list - "For this site" / "Other logins"
                var s1 = Val(Cmd("test-k129-search player")) ?? ""; var c = K9(); rows = L(c, "rows");
                Ok(s1 == "search: keys 2+2" && B(c, "searching"), "C: searched through Hallow Keys 2.30: " + s1);
                Ok(rows.Count == 6 && rows[0] == "section|" + KeysPick129.ForThis + "|" && rows[3] == "section|" + KeysPick129.Others + "|" && (row(rows, "other|" + U3 + "|Forum") == 4 || row(rows, "other|" + U3 + "|Forum") == 5), "C: the two groups: " + js.Serialize(rows));
                var s2 = Val(Cmd("test-k129-search forum")) ?? ""; rows = L(K9(), "rows");
                Ok(s2 == "search: keys 0+1" && rows.Count == 2 && rows[0] == "section|" + KeysPick129.Others + "|" && rows[1].StartsWith("other|" + U3 + "|Forum"), "C: \"forum\" - only another site's login: " + js.Serialize(rows));
                var s3 = Val(Cmd("test-k129-search zzz-nothing")) ?? ""; var c3 = K9();
                Ok(s3 == "search: keys 0+0" && L(c3, "rows").Count == 0 && S(c3, "hint") == KeysPick129.NoResults, "C: nothing found says so: " + S(c3, "hint"));
                Ok(!TestLog().Contains("zzz-nothing"), "C: Keys' test log never has the query");

                // ---- D: another site's login - the question first; Cancel goes back; yes fills it with crossSite
                Cmd("test-k129-search forum");
                var r1 = pick("1"); var d1 = K9(); rows = L(d1, "rows");
                Ok(r1 == "stay" && S(d1, "view") == "confirm" && rows.Count == 3 && rows[0].StartsWith("text|This login is saved for forum.example.org. Fill it on play.example.com?|Only do this if you trust play.example.com."), "D: the question, in the list: " + js.Serialize(rows));
                Ok(rows[1].StartsWith("cancel|Cancel") && rows[2].StartsWith("confirm|Fill it on play.example.com"), "D: Cancel first (focused), then \"Fill it on play.example.com\"");
                Ok(box(t1) == "" && I(d1, "crossFills") == 0, "D: nothing filled while asking");
                var r2 = pick("1"); var d2 = K9();
                Ok(r2 == "stay" && S(d2, "view") == "list" && L(d2, "rows").Count == 2 && S(d2, "query") == "forum", "D: Cancel - back to the search, nothing filled");
                Ok(box(t1) == "", "D: ... the page's box is still empty");
                pick("1"); var fills = I(K9(), "fills");
                var r3 = pick("2"); var d3 = K9();
                Ok(r3 == "Filled " + U3 + "." && box(t1) == P3 && user(t1) == U3 && I(d3, "crossFills") == 1 && I(d3, "fills") == fills + 1, "D: yes - filled the other site's login: " + r3);
                Ok(!B(d3, "open"), "D: the list closed after the fill");
                Ok(S(d3, "toast").Contains(KeysPick129.AlsoText("play.example.com")) && L(d3, "actions").Contains(KeysPick129.AlsoText("play.example.com")), "D: the toast offers \"" + KeysPick129.AlsoText("play.example.com") + "\": " + S(d3, "toast"));
                var mt = KeysAsk(Q("type", "match", "url", page)); var mtItems = mt != null && mt.ContainsKey("items") ? ((System.Collections.ArrayList)mt["items"]).Cast<Dictionary<string, object>>().ToList() : new List<Dictionary<string, object>>();
                Ok(mtItems.Count == 2 && mtItems.All(x => S(x, "username") != U3), "D: Keys added nothing by itself (the forum login still isn't offered here)");

                // ---- E: Keys still refuses another site's login without the flag, from a frame, or on http
                var forumId = srItems.First(x => S(x, "username") == U3)["id"].ToString();
                var e1 = KeysAsk(Q("type", "fill", "url", page, "id", forumId));
                Ok(!B(e1, "ok") && S(e1, "msg") == "That login isn't for this site" && !e1.ContainsKey("password"), "E: a fill of another site's login WITHOUT crossSite is refused: " + S(e1, "msg"));
                var e2 = KeysAsk(Q("type", "fill", "url", page, "id", forumId, "crossSite", true));
                Ok(!B(e2, "ok") && S(e2, "msg").Contains("not a frame") && !e2.ContainsKey("password"), "E: crossSite from a frame (no top) is refused: " + S(e2, "msg"));
                var e3 = KeysAsk(Q("type", "fill", "url", "http://play.example.com:" + P + "/login.html", "id", forumId, "crossSite", true, "top", true));
                Ok(!B(e3, "ok") && S(e3, "msg").Contains("https") && !e3.ContainsKey("password"), "E: crossSite on an http page is refused: " + S(e3, "msg"));
                var e4 = KeysAsk(Q("type", "totp", "url", page, "id", forumId));
                Ok(!B(e4, "ok") && !e4.ContainsKey("totp"), "E: the other site's 2FA code without crossSite is refused too");

                // ---- F: "Also use this login on play.example.com" - only on that click
                var also0 = I(K9(), "alsoAdds");
                Ok((Val(Cmd("test-k129-press " + KeysPick129.AlsoText("play.example.com"))) ?? "") == "True", "F: clicked \"" + KeysPick129.AlsoText("play.example.com") + "\"");
                var f1 = Wait(K9, x => I(x, "alsoAdds") > also0, 8000);
                Ok(I(f1, "alsoAdds") == also0 + 1 && S(f1, "toast").StartsWith("Added example.com to \"Forum\"") , "F: Keys added this site to the login: " + S(f1, "toast"));
                mt = KeysAsk(Q("type", "match", "url", page)); mtItems = mt != null && mt.ContainsKey("items") ? ((System.Collections.ArrayList)mt["items"]).Cast<Dictionary<string, object>>().ToList() : new List<Dictionary<string, object>>();
                Ok(mtItems.Count == 3 && mtItems.Any(x => S(x, "username") == U3), "F: ... and now it's offered here");
                Go(t1, page); listFor(t1); var s4 = Val(Cmd("test-k129-search forum")) ?? ""; rows = L(K9(), "rows");
                Ok(s4 == "search: keys 1+0" && rows[0] == "section|" + KeysPick129.ForThis + "|", "F: ... and searching \"forum\" shows it under For this site: " + js.Serialize(rows));

                // ---- G: a login's "⋯" menu
                Go(t1, page); rows = listFor(t1); var i1 = row(rows, "login|" + U1 + "|");
                var g0 = Val(Cmd("test-k129-menu " + i1)) ?? "";
                Ok(g0 == "menu: fill,copy-user,copy-pw,copy-2fa,show,not-here" && S(K9(), "view") == "menu", "G: the menu of a login with a 2FA code: " + g0);
                Cmd("test-k85-clearcopy");
                var g1 = pick("1"); var gs = K9();
                Ok(g1 == "Username copied." && S(gs, "copied") == "username (" + U1.Length + " characters)", "G: Copy username (test mode: described, the clipboard isn't touched): " + S(gs, "copied"));
                rows = listFor(t1); Cmd("test-k129-menu " + row(rows, "login|" + U1 + "|")); var pc = I(K85(), "copies");
                pick("2"); var g2 = Wait(K85, x => I(x, "copies") > pc, 8000);
                Ok(I(g2, "copies") == pc + 1 && S(g2, "copied") == "password (" + P1.Length + " characters)", "G: Copy password - Keys asked on the click, the auto-clearing copy: " + S(g2, "copied"));
                rows = listFor(t1); Cmd("test-k129-menu " + row(rows, "login|" + U1 + "|"));
                var g3 = pick("3");
                Ok(g3.StartsWith("2FA code copied") && S(K9(), "copied") == "2FA code (6 digits)", "G: Copy 2FA code: " + g3);
                rows = listFor(t1); Cmd("test-k129-menu " + row(rows, "login|" + U2 + "|"));
                var g4 = L(K9(), "rows");
                Ok(g4.Count == 5 && !g4.Any(x => x.StartsWith("act-copy-2fa")), "G: no Copy 2FA code for a login without one: " + js.Serialize(g4.Select(x => x.Split('|')[0])));
                var log0 = TestLog().Length; var oi = I(K9(), "openItems");
                var g5 = pick("3");
                Ok(g5 == "Opening Hallow Keys at " + U2 + "." && I(K9(), "openItems") == oi + 1, "G: Show in Hallow Keys: " + g5);
                var log1 = Wait(() => TestLog(), x => x.Length > log0 && x.Substring(log0).Contains("native: open asked"), 8000);
                Ok(log1.Length > log0 && log1.Substring(log0).Contains("native: open asked - item selected"), "G: ... Keys (test mode, no window) says it selected that login");
                Ok(KeysAsk(Q("type", "open", "id", "no-such-id")) != null && Wait(() => TestLog(), x => x.Contains("native: open asked - unknown item"), 8000).Contains("native: open asked - unknown item"), "G: an unknown id just opens Keys");
                // Not on this site, and Undo
                rows = listFor(t1); Cmd("test-k129-menu " + row(rows, "login|" + U2 + "|"));
                var nh0 = I(K9(), "notHeres"); pick("4"); var g6 = Wait(K9, x => I(x, "notHeres") > nh0, 8000);
                Ok(I(g6, "notHeres") == nh0 + 1 && S(g6, "toast").StartsWith("\"" + U2 + "\" won't be offered on example.com") && L(g6, "actions").Contains("Undo"), "G: Not on this site - with Undo: " + S(g6, "toast"));
                rows = listFor(t1);
                Ok(rows.Count == 2 && row(rows, "login|" + U2 + "|") < 0, "G: ... the login isn't in the list any more: " + js.Serialize(rows));
                Cmd("test-k129-search alt"); var g7 = L(K9(), "rows");
                Ok(g7.Count == 2 && g7[0] == "section|" + KeysPick129.Others + "|" && g7[1].StartsWith("other|" + U2), "G: ... searching finds it under Other logins (a fill would ask first): " + js.Serialize(g7));
                Cmd("test-k6-close");
                Ok((Val(Cmd("test-k129-press Undo")) ?? "") == "True", "G: Undo clicked");
                Wait(K9, x => I(x, "notHeres") == nh0, 8000);
                rows = listFor(t1);
                Ok(rows.Count == 3 && row(rows, "login|" + U2 + "|") >= 0, "G: ... it's offered here again: " + js.Serialize(rows));

                // ---- H: the head's options
                var h0 = Val(Cmd("test-k129-options")) ?? ""; var hs = K9();
                Ok(h0 == "options: gen,add,open,settings" && S(hs, "view") == "options" && L(hs, "rows").Select(x => x.Split('|')[1]).SequenceEqual(new[] { "Generate password", "Add a login for this site", "Open Hallow Keys", "Password settings" }), "H: the options: " + js.Serialize(L(hs, "rows")));
                Ok((Val(Cmd("test-k129-back")) ?? "") == "list" && L(K9(), "rows").Count == 3, "H: back to the list");
                Cmd("test-k129-options"); Cmd("test-k85-clearcopy");
                var h1 = pick("0");
                Ok(h1.StartsWith("A strong password is copied (from Hallow Keys") && S(K9(), "copied").StartsWith("password ("), "H: Generate password - from Keys' generator, copied: " + h1);

                // ---- I: an older Hallow Keys (2.29) - the browser filters this site's logins itself and says how to search all of them
                if (oldKeys != null)
                {
                    Cmd("test-k6-close"); StopKeys(); Thread.Sleep(800);
                    StartKeys(oldKeys);
                    Ok(Wait(() => KeysAnswer(), s => s == "ready", 30000) == "ready", "I: Hallow Keys " + FileVersionInfo.GetVersionInfo(oldKeys).FileVersion + " runs with the same made-up vault");
                    Cmd("test-k129-forget");
                    Go(t1, page); rows = listFor(t1);
                    var i0 = Val(Cmd("test-k129-search alt")) ?? ""; var ii = K9();
                    Ok(i0 == "search: local 1" && L(ii, "rows").Count == 1 && L(ii, "rows")[0].StartsWith("login|" + U2) && S(ii, "hint") == KeysPick129.Hint + ".", "I: filtered here, with \"" + KeysPick129.Hint + "\": " + i0);
                    var i2 = Val(Cmd("test-k129-search forum")) ?? "";
                    Ok(i2 == "search: local 1", "I: (the forum login was added to this site in F, so it's one of this site's now)");
                    Cmd("test-k129-search"); rows = L(K9(), "rows"); var im = Val(Cmd("test-k129-menu " + row(rows, "login|" + U1 + "|"))) ?? "";
                    Ok(im == "menu: fill,copy-user,copy-pw,copy-2fa,show", "I: no \"Not on this site\" with an older Keys: " + im);
                }
                else Info("I skipped: set HALLOW_BROWSER_TEST_KEYSEXE_OLD to a Hallow Keys 2.29 exe");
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
