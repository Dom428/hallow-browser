// Hallow Browser 1.28.4 - integration test "v1284": the REAL pair, as v1281 / v1283 - the real browser (off-screen, test mode) against the REAL
// Hallow Keys app (a copy of its built exe: HALLOW_BROWSER_TEST_KEYSEXE, else ..\HallowKeys\package\HallowKeys.exe) in Keys' own test mode,
// with MADE-UP vaults its own code writes (tests\keys-standin\PairVault1284.cs): first one, then two "mygoogle.test" logins. Local HTTPS pages
// mimic a Google-style change-password page: no username box, "New password" + "Confirm new password", a script button that clears the boxes
// and says "Password changed" (also: with a current password box, with a hidden username hint, a plain <div> as the button, a Show password
// button), plus a normal sign-in page and a username-first sign-in. Checked: update the only login (with a strong password from the list),
// pick one of two, the current password / hint picking one, a new login with a typed username, the "Unsaved password" reminder (key + list,
// back after an unanswered prompt, gone after an answer or 30 minutes), and that sign-in save / update and the username-first step still work.
// The real Hallow Keys, its vault, %APPDATA%\HallowKeys and its pipes are never used; only the processes this test started are stopped.
// Passwords are made up, compared in memory and never printed.
//   BrowserTests.exe --integration <HallowBrowser.exe> <work folder> v1284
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
    public static class Integration1284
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
        static int Open(string url) { Cmd("test-activate " + (Tabs().Count - 1)); var r = Val(Cmd("test-new " + url)); int i; if (!int.TryParse(r, out i)) return -1; Wait(Tabs, t => i < t.Count && (bool)t[i]["ready"], 15000); Thread.Sleep(400); return i; }
        static void Go(int tab, string url) { Cmd("test-activate " + tab); Cmd("test-nav " + tab + " " + url); Thread.Sleep(300); Wait(Tabs, t => tab < t.Count && (bool)t[tab]["ready"], 15000); Thread.Sleep(500); }
        static Dictionary<string, object> J(string reply) { try { return js.Deserialize<Dictionary<string, object>>(Val(reply) ?? "{}"); } catch { return new Dictionary<string, object>(); } }
        static Dictionary<string, object> K84() { return J(Cmd("test-k84-state")); }
        static Dictionary<string, object> K6() { return J(Cmd("test-k6-state")); }
        static List<string> L(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o is System.Collections.ArrayList ? ((System.Collections.ArrayList)o).Cast<object>().Select(x => x == null ? "" : x.ToString()).ToList() : new List<string>(); }
        static string S(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o != null ? o.ToString() : ""; }
        static int I(Dictionary<string, object> d, string k) { int n; return int.TryParse(S(d, k), out n) ? n : -99; }
        static bool B(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o is bool && (bool)o; }
        // what the test prints of a state: never a password (the state itself never holds one)
        static string Show(Dictionary<string, object> d) { return js.Serialize(new Dictionary<string, object> { { "pending", B(d, "pending") }, { "kind", S(d, "kind") }, { "state", S(d, "state") }, { "head", S(d, "head") }, { "items", L(d, "items") }, { "pick", S(d, "pick") }, { "user", S(d, "user") }, { "note", S(d, "note") }, { "genShown", B(d, "genShown") }, { "genBtn", B(d, "genBtn") }, { "genHeld", B(d, "genHeld") } }); }

        const string Pw = "Made-up Test Master 1284!";
        const string U1 = "gm.one@example.test", P1 = "made-up-old-one-1284", U2 = "gm.two@example.test", P2 = "made-up-old-two-1284", U3 = "gm.three@example.test";
        static string keysCopy, run, maker, site;
        static List<Process> KeysProcs()
        {
            var l = new List<Process>();
            foreach (var p in Process.GetProcessesByName("HallowKeys")) { try { if (string.Equals(p.MainModule.FileName, keysCopy, StringComparison.OrdinalIgnoreCase)) l.Add(p); } catch { } }
            return l;
        }
        static void StopKeys()
        {
            foreach (var p in KeysProcs()) { try { p.Kill(); p.WaitForExit(5000); } catch { } }
            Wait(() => KeysAnswer(), x => x == "off", 8000);
        }
        static void KeysEnv(ProcessStartInfo p, bool unlock)
        {
            foreach (var k in p.EnvironmentVariables.Keys.Cast<string>().Where(k => k.StartsWith("HALLOW_", StringComparison.OrdinalIgnoreCase) || k.StartsWith("HK1284_", StringComparison.OrdinalIgnoreCase)).ToList()) p.EnvironmentVariables.Remove(k);
            p.EnvironmentVariables["HALLOW_KEYS_TESTDIR"] = run;
            p.EnvironmentVariables["HALLOW_KEYS_TEST_NOSHOW"] = "1";
            if (unlock) p.EnvironmentVariables["HALLOW_KEYS_TEST_UNLOCK"] = Pw;
        }
        static bool StartKeys()
        {
            var p = new ProcessStartInfo(keysCopy, "--tray") { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(keysCopy) };
            KeysEnv(p, true);
            using (var k = Process.Start(p)) { try { k.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { } }
            return Wait(() => KeysAnswer(), s => s == "ready", 30000) == "ready";
        }
        static string Maker(string mode)
        {
            var mk = new ProcessStartInfo(maker, mode) { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
            KeysEnv(mk, false);
            mk.EnvironmentVariables["HK1284_PW"] = Pw; mk.EnvironmentVariables["HK1284_SITE"] = site;
            mk.EnvironmentVariables["HK1284_U1"] = U1; mk.EnvironmentVariables["HK1284_P1"] = P1; mk.EnvironmentVariables["HK1284_U2"] = U2; mk.EnvironmentVariables["HK1284_P2"] = P2;
            using (var m = Process.Start(mk)) { var o = m.StandardOutput.ReadToEnd().Trim(); m.WaitForExit(); return o; }
        }
        // one request on Keys' test pipe, the way the browser asks (the test folder's session.key)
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
        // the made-up logins Keys has for the change page: username -> id
        static Dictionary<string, string> Logins(string url)
        {
            var r = KeysAsk(new Dictionary<string, object> { { "type", "match" }, { "url", url } }); var o = new Dictionary<string, string>();
            object items; if (r != null && r.TryGetValue("items", out items)) foreach (var x in (System.Collections.ArrayList)items) { var d = (Dictionary<string, object>)x; o[S(d, "username")] = S(d, "id"); }
            return o;
        }
        // is this login's saved password the given one? (compared here, never printed)
        static bool Has(string url, string user, string password)
        {
            var ids = Logins(url); string id; if (!ids.TryGetValue(user, out id)) return false;
            var r = KeysAsk(new Dictionary<string, object> { { "type", "fill" }, { "url", url }, { "id", id } });
            var ok = r != null && S(r, "password") == password; if (r != null) r.Clear(); return ok;
        }

        // ---- the pages (made-up)
        const string Script = "<p id=done hidden>Password changed</p><script>document.getElementById('go').addEventListener('click',function(){var a=document.getElementById('np'),b=document.getElementById('cp');if(!a.value||a.value!==b.value)return;setTimeout(function(){a.value='';b.value='';var o=document.getElementById('op');if(o)o.value='';document.getElementById('done').hidden=false;},300);});</script>";
        static string Boxes(bool current, string hint) { return "<div><input aria-label='Search your account' placeholder='Search your account' type=text id=q></div>" + (hint != null ? "<input type=email autocomplete=username value='" + hint + "' style='display:none'>" : "") + (current ? "<label for=op>Current password</label><input id=op type=password name=old autocomplete=current-password aria-label='Current password'>" : "") + "<label for=np>New password</label><input id=np type=password name=password autocomplete=new-password aria-label='New password'><label for=cp>Confirm new password</label><input id=cp type=password name=confirmation_password autocomplete=new-password aria-label='Confirm new password'>"; }
        static byte[] Change(bool current, string hint, bool div) { return Integration126.Page("Change password", Boxes(current, hint) + "<div><button type=button id=show>Show password</button></div>" + (div ? "<div id=go style='display:inline-block;padding:8px 14px;margin-top:12px;background:#1a73e8;color:#fff;cursor:pointer'>Change password</div>" : "<button type=button id=go>Change password</button>") + Script); }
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
            if (!File.Exists(src) || src.IndexOf(@"\Programs\Hallow Keys\", StringComparison.OrdinalIgnoreCase) >= 0) { Info("skipped: needs Hallow Keys' built exe (not the installed one): " + src); Console.WriteLine("INTEGRATION v1284: SKIPPED"); return 0; }
            var kdir = Path.Combine(dir, "keys"); Directory.CreateDirectory(kdir);
            keysCopy = Path.Combine(kdir, "HallowKeys.exe");
            for (int i = 0; ; i++) { try { File.Copy(src, keysCopy, true); break; } catch (IOException) { if (i > 20) throw; Thread.Sleep(500); } }
            var kv = FileVersionInfo.GetVersionInfo(keysCopy).FileVersion; Info("Hallow Keys under test: " + kv);
            var fw = Path.Combine(Environment.GetEnvironmentVariable("WINDIR"), @"Microsoft.NET\Framework64\v4.0.30319");
            maker = Path.Combine(kdir, "pairvault1284.exe");
            var csc = new ProcessStartInfo(Path.Combine(fw, "csc.exe"), "/nologo /target:exe \"/out:" + maker + "\" \"/reference:" + keysCopy + "\" \"/reference:" + Path.Combine(fw, "System.Core.dll") + "\" \"/reference:" + Path.Combine(fw, "System.Runtime.Serialization.dll") + "\" \"" + Path.Combine(repo, "tests", "keys-standin", "PairVault1284.cs") + "\"")
                { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
            using (var c = Process.Start(csc)) { var o = c.StandardOutput.ReadToEnd(); c.WaitForExit(); if (c.ExitCode != 0) { Ok(false, "the vault maker didn't build: " + o.Trim()); Console.WriteLine("1 FAILED"); return 1; } }
            var cert = TlsServer.TestCert();
            var tls = new Integration126.Tls(cert);
            tls.Route = (h, path) =>
            {
                if (h == "myaccount.mygoogle.test")
                {
                    if (path == "/change.html") return Change(false, null, false);
                    if (path == "/change-cur.html") return Change(true, null, false);
                    if (path == "/change-hint.html") return Change(false, U2, false);
                    if (path == "/change-div.html") return Change(false, null, true);
                }
                if (h == "accounts.mygoogle.test")
                {
                    if (path == "/login.html") return Integration126.Page("Sign in", Integration126.LoginForm);
                    if (path == "/user.html") return Integration126.Page("Sign in", UserStep);
                    if (path == "/pass.html") return Integration126.Page("Welcome back", PassStep);
                    if (path == "/otp.html" || path == "/done.html") return Integration126.Page("Signed in", "<p>Done</p>");
                }
                return null;
            };
            tls.Start(); var P = tls.Port;
            Func<string, string> U = h => "https://" + h + ":" + P;
            site = U("accounts.mygoogle.test");
            var change = U("myaccount.mygoogle.test") + "/change.html";
            var t0 = DateTime.Now; Process br = null;
            try
            {
                var made = Maker("one");
                Ok(made.StartsWith("vault " + run, StringComparison.OrdinalIgnoreCase), "Hallow Keys' own code wrote the made-up vault (one login) in the test folder: " + made.Replace(run, "<test folder>"));
                Ok(StartKeys(), "the real Hallow Keys (" + kv + ") is running in its test mode (no window), unlocked");
                var psi = new ProcessStartInfo(exe, "") { UseShellExecute = false };
                foreach (var k in psi.EnvironmentVariables.Keys.Cast<string>().Where(k => k.StartsWith("HALLOW_", StringComparison.OrdinalIgnoreCase)).ToList()) psi.EnvironmentVariables.Remove(k);
                psi.EnvironmentVariables["HALLOW_BROWSER_TESTDIR"] = run; psi.EnvironmentVariables["HALLOW_BROWSER_OFFSCREEN"] = "1";
                psi.EnvironmentVariables["HALLOW_BROWSER_HOSTRULES"] = "MAP *.test 127.0.0.1"; psi.EnvironmentVariables["HALLOW_BROWSER_IGNORE_CERTS"] = "1";
                psi.EnvironmentVariables["HALLOW_BROWSER_KEYS_PIPE"] = "HallowKeys.Native." + Environment.UserName + ".test"; psi.EnvironmentVariables["HALLOW_BROWSER_KEYS_INSTALLED"] = "1";
                br = Process.Start(psi); try { br.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
                var ping = Wait(() => Cmd("ping", 2000), r => r != null && r.StartsWith("ok"), 25000);
                Ok(ping != null && ping.Contains("\"version\":\"" + Program.Version + "\""), "browser answers ping: " + ping);
                Wait(Tabs, t => t.Count >= 1 && (bool)t[0]["ready"], 30000); Thread.Sleep(800);
                Func<int, string, string> at = (tab, id) => Eval(tab, "(function(){var r=document.getElementById('" + id + "').getBoundingClientRect();return (r.left+12)+' '+(r.top+r.height/2);})()") ?? "";
                Action<int, string> click = (tab, id) => { Cmd("test-k3-click " + at(tab, id)); Thread.Sleep(300); };
                Action<int, string, string> type = (tab, ids, v) => Eval(tab, "(function(){'" + ids + "'.split(',').forEach(function(i){document.getElementById(i).value=" + js.Serialize(v) + ";});return 1;})()");
                Func<Dictionary<string, object>> offer = () => Wait(K84, s => B(s, "pending"), 8000);
                int offers = I(K84(), "offers");

                // ---- A: one login - "Use a strong password" from the list, then the page's script button
                int t1 = Open(change);
                var shown = I(K6(), "shown"); click(t1, "np");
                var l1 = Wait(K6, s => I(s, "shown") > shown && B(s, "open"), 8000); var rows = L(l1, "rows");
                Ok(rows.Count > 0 && rows[0].StartsWith("gen|Use a strong password|"), "A: the new-password box offers a strong password (no reminder yet): " + js.Serialize(rows));
                Val(Cmd("test-k6-pick 0")); Thread.Sleep(400);
                var genPw = Eval(t1, "document.getElementById('np').value") ?? "";
                Ok(genPw.Length >= 12 && genPw == (Eval(t1, "document.getElementById('cp').value") ?? ""), "A: the strong password went into both boxes (" + genPw.Length + " characters)");
                var g = K84();
                Ok(B(g, "genHeld") && B(g, "genShown") && B(g, "genBtn") && !B(g, "keyShown") && B(g, "genSecret"), "A: the password is kept (in memory, out of crash reports) and the key is the amber reminder: " + Show(g));
                click(t1, "go");
                var a = offer();
                Ok(S(a, "kind") == "change" && S(a, "state") == "update" && L(a, "items").SequenceEqual(new[] { U1 + "|Mail" }) && S(a, "pick") == "0", "A: the change was seen with no username box - one login to update: " + Show(a));
                Ok(S(a, "head") == "Update the password for " + U1 + " on mygoogle.test?", "A: \"Update the password for <username> on mygoogle.test?\" (myaccount.* and accounts.* are one site): " + S(a, "head"));
                Ok(B(a, "native") && !B(a, "genShown") && !B(a, "genBtn"), "A: Hallow Keys " + kv + " answered the change itself; no reminder while the prompt is open");
                Ok(Wait(() => Eval(t1, "document.getElementById('done').hidden?'no':'yes'"), x => x == "yes", 3000) == "yes" && Eval(t1, "document.getElementById('np').value") == "", "A: the page cleared its boxes and said Password changed (it stays on the page)");
                var sv = Val(Cmd("test-k84-answer save")) ?? "";
                Ok(sv == "update", "A: Update -> Hallow Keys updated the login: " + sv + " / " + S(K84(), "toast"));
                Ok(Has(change, U1, genPw), "A: Hallow Keys now has the strong password for " + U1 + " (asked on the change page's own address)");
                g = K84(); Ok(!B(g, "genHeld") && !B(g, "genShown") && S(g, "genWhy") == "answered" && !B(g, "genSecret"), "A: saved - the reminder and the kept password are gone: " + Show(g));
                Cmd("test-close " + t1); Thread.Sleep(300);

                // ---- B: two logins
                StopKeys();
                Ok(Maker("check").Contains(U1 + "|old=1"), "A: the old password is in the login's password history (read from the made-up vault after Keys stopped)");
                made = Maker("two"); Ok(made.StartsWith("vault "), "B: the made-up vault now has two mygoogle.test logins");
                Ok(StartKeys(), "B: the real Hallow Keys is running again, unlocked");
                // Keys 2.26.1's own checks on the pipe: an id from another site is refused; a password a login already has = same
                object var0; var otherId = (KeysAsk(new Dictionary<string, object> { { "type", "match" }, { "url", "https://othersite.test/" } }) ?? new Dictionary<string, object>()).TryGetValue("items", out var0) && var0 is System.Collections.ArrayList && ((System.Collections.ArrayList)var0).Count == 1 ? S((Dictionary<string, object>)((System.Collections.ArrayList)var0)[0], "id") : "";
                var refused = KeysAsk(new Dictionary<string, object> { { "type", "save" }, { "kind", "change" }, { "url", change }, { "id", otherId }, { "password", "made-up-sneaky-1284" } });
                Ok(otherId.Length > 0 && refused != null && !B(refused, "ok") && S(refused, "msg") == "That login isn't for this site" && Has("https://othersite.test/", "other@example.test", "made-up-other-1284"), "Keys: another site's login id is refused on the change page: " + S(refused, "msg"));
                var same = KeysAsk(new Dictionary<string, object> { { "type", "save-check" }, { "kind", "change" }, { "url", change }, { "username", "" }, { "password", P2 } });
                Ok(same != null && B(same, "change") && S(same, "state") == "same", "Keys: a password one of the site's logins already has - same (nothing offered)");
                var chk0 = KeysAsk(new Dictionary<string, object> { { "type", "save-check" }, { "kind", "change" }, { "url", change }, { "username", "" }, { "password", "made-up-x-1284" } });
                Ok(chk0 != null && !js.Serialize(chk0).Contains(P1) && !js.Serialize(chk0).Contains(P2) && L(chk0, "items").Count == 2, "Keys: the change answer lists the site's 2 logins and never a password");
                int t2 = Open(change);
                // B1: nothing tells which login - you pick
                type(t2, "np,cp", "made-up-New-B1-1284"); click(t2, "go");
                var b1 = offer();
                Ok(S(b1, "kind") == "change" && L(b1, "items").Count == 2 && S(b1, "pick") == "" && !B(b1, "canAnswer") && S(b1, "head") == "Update the password on mygoogle.test?", "B1: two logins - the picker, nothing picked, Update waits: " + Show(b1));
                Ok((Val(Cmd("test-k84-answer save")) ?? "") == "pick a login first", "B1: Update without a pick does nothing");
                var items = L(b1, "items"); var two = items.FindIndex(x => x.StartsWith(U2 + "|"));
                Cmd("test-k84-pick " + two);
                Ok((Val(Cmd("test-k84-answer save")) ?? "") == "update", "B1: picked " + U2 + " -> updated");
                Ok(Has(change, U2, "made-up-New-B1-1284") && Has(change, U1, P1), "B1: only the picked login changed");
                // B2: the current password box picks the login whose password it is
                Go(t2, U("myaccount.mygoogle.test") + "/change-cur.html");
                type(t2, "op", P1); type(t2, "np,cp", "made-up-New-B2-1284"); click(t2, "go");
                var b2 = offer(); var one = L(b2, "items").FindIndex(x => x.StartsWith(U1 + "|"));
                Ok(B(b2, "hasCurrent") && S(b2, "pick") == one.ToString() && B(b2, "canAnswer"), "B2: the current password you typed picked " + U1 + ": " + Show(b2));
                Ok((Val(Cmd("test-k84-answer later")) ?? "") == "later" && Has(change, U1, P1), "B2: Not now saves nothing");
                // B3: a hidden username hint (like Gmail's) picks too
                Go(t2, U("myaccount.mygoogle.test") + "/change-hint.html");
                type(t2, "np,cp", "made-up-New-B3-1284"); click(t2, "go");
                var b3 = offer(); two = L(b3, "items").FindIndex(x => x.StartsWith(U2 + "|"));
                Ok(S(b3, "hint") == U2 && S(b3, "pick") == two.ToString(), "B3: the page's hidden username picked " + U2 + ": " + Show(b3));
                Cmd("test-k84-answer later");
                // B4: a new login with the username you type
                Go(t2, change);
                type(t2, "np,cp", "made-up-New-B4-1284"); click(t2, "go");
                offer(); Cmd("test-k84-pick new"); var b4 = K84();
                Ok(S(b4, "pick") == "new" && S(b4, "head") == "Save to Hallow Keys?" && S(b4, "action") == "Save", "B4: Save as a new login: " + Show(b4));
                Cmd("test-k84-user " + U3);
                var s4 = Val(Cmd("test-k84-answer save")) ?? "";
                Ok(s4 == "new" && Logins(change).Count == 3 && Has(change, U3, "made-up-New-B4-1284"), "B4: saved as a new login for " + U3 + ": " + s4);
                // B5: the reminder - a strong password filled, nothing sent
                Go(t2, change);
                shown = I(K6(), "shown"); click(t2, "np"); Wait(K6, s => I(s, "shown") > shown && B(s, "open"), 8000);
                rows = L(K6(), "rows"); Val(Cmd("test-k6-pick " + rows.FindIndex(x => x.StartsWith("gen|"))));
                Thread.Sleep(400); genPw = Eval(t2, "document.getElementById('np').value") ?? "";
                g = K84(); Ok(B(g, "genShown") && B(g, "genBtn") && S(g, "genSite") == "mygoogle.test", "B5: \"Unsaved password - save it\" in the key's place: " + Show(g));
                Cmd("test-k6-close"); click(t2, "q"); shown = I(K6(), "shown"); click(t2, "np");
                Wait(K6, s => I(s, "shown") > shown && B(s, "open"), 8000); rows = L(K6(), "rows");
                Ok(rows.Count >= 2 && rows[0] == "gensave|" + ChangeRules.GenRow + "|" + ChangeRules.GenRowSub && rows[1].StartsWith("gen|"), "B5: the list shows \"You made a password here - save it\" at the top: " + js.Serialize(rows));
                Val(Cmd("test-k6-pick 0")); var b5 = offer();
                Ok(B(b5, "fromGen") && S(b5, "kind") == "change" && L(b5, "items").Count == 3 && !B(b5, "genShown"), "B5: it opens the same update / new prompt: " + Show(b5));
                Cmd("test-k84-expire"); g = K84();
                Ok(!B(g, "pending") && B(g, "genShown") && B(g, "genBtn") && B(g, "genHeld"), "B5: the prompt closed unanswered - the reminder is back: " + Show(g));
                Ok((Val(Cmd("test-k84-gensave")) ?? "") == "offered" && B(K84(), "pending"), "B5: the amber key opens the prompt");
                Cmd("test-k84-pick " + L(K84(), "items").FindIndex(x => x.StartsWith(U3 + "|")));
                Ok((Val(Cmd("test-k84-answer save")) ?? "") == "update" && Has(change, U3, genPw), "B5: saved from the reminder into " + U3);
                g = K84(); Ok(!B(g, "genHeld") && !B(g, "genShown"), "B5: then the reminder is gone");
                // B6: 30 minutes; a closed tab
                shown = I(K6(), "shown"); click(t2, "q"); click(t2, "np"); Wait(K6, s => I(s, "shown") > shown && B(s, "open"), 8000);
                rows = L(K6(), "rows"); Val(Cmd("test-k6-pick " + rows.FindIndex(x => x.StartsWith("gen|")))); Thread.Sleep(300);
                Ok(B(K84(), "genHeld"), "B6: a strong password kept again");
                Cmd("test-k84-genage 31"); g = K84();
                Ok(!B(g, "genHeld") && !B(g, "genShown") && S(g, "genWhy") == "30 minutes passed", "B6: forgotten after 30 minutes: " + Show(g));
                shown = I(K6(), "shown"); click(t2, "q"); click(t2, "np"); Wait(K6, s => I(s, "shown") > shown && B(s, "open"), 8000);
                rows = L(K6(), "rows"); Val(Cmd("test-k6-pick " + rows.FindIndex(x => x.StartsWith("gen|")))); Thread.Sleep(300);
                var secretsBefore = I(K84(), "secrets");
                Cmd("test-close " + t2); Thread.Sleep(400);
                Ok(I(K84(), "secrets") < secretsBefore, "B6: closing the tab forgets it (" + secretsBefore + " -> " + I(K84(), "secrets") + " secrets held)");
                // B7: the page's "button" is a plain <div> - the boxes cleared by the page count as sent
                int t3 = Open(U("myaccount.mygoogle.test") + "/change-div.html");
                offers = I(K84(), "offers");
                type(t3, "np,cp", "made-up-New-B7-1284"); click(t3, "go");
                var b7 = offer();
                Ok(B(b7, "pending") && S(b7, "kind") == "change" && I(b7, "offers") == offers + 1, "B7: a <div> button: the page cleared the boxes - the change is offered: " + Show(b7));
                Cmd("test-k84-answer later");
                // B8: "Show password" is a button, but not a send
                Go(t3, change); offers = I(K84(), "offers");
                type(t3, "np,cp", "made-up-New-B8-1284"); click(t3, "show"); Thread.Sleep(1500);
                Ok(!B(K84(), "pending") && I(K84(), "offers") == offers, "B8: clicking Show password offers nothing");
                // B9: a normal sign-in still offers update with its username
                Go(t3, site + "/login.html");
                type(t3, "u", U1); type(t3, "p", "made-up-New-B9-1284"); click(t3, "go");
                var b9 = offer();
                Ok(S(b9, "kind") == "login" && S(b9, "state") == "update" && S(b9, "user") == U1, "B9: a sign-in with a changed password: the usual update prompt: " + Show(b9));
                Cmd("test-k84-answer later");
                // B10: username first, then the password page
                Go(t3, site + "/user.html"); type(t3, "u", U2); click(t3, "go");
                Wait(Tabs, t => t.Count > t3 && S(t[t3], "url").Contains("/pass.html") && (bool)t[t3]["ready"], 10000); Thread.Sleep(500);
                type(t3, "p", "made-up-New-B10-1284"); click(t3, "go");
                var b10 = offer();
                Ok(S(b10, "kind") == "login" && S(b10, "state") == "update" && S(b10, "user") == U2, "B10: username first: the username from the page before: " + Show(b10));
                Cmd("test-k84-answer later");
                Ok(Has(change, U1, P1), "B: what wasn't saved stayed as it was");
                StopKeys();
                var chk = Maker("check");
                Ok(chk.Contains(U2 + "|old=1") && chk.Contains(U1 + "|old=0") && chk.Contains(U3 + "|old=1"), "B: password history - the updated logins keep their old password: " + chk.Replace("\r", "").Replace("\n", "; "));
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
