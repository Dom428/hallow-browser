// Hallow Browser 1.28.2 - integration test "v1282": profiles end to end with the REAL exe in its test mode (HALLOW_BROWSER_TESTDIR =
// this test's folder, off-screen; pipes with the test suffix). Every profile process the browser starts must come up in the same test
// folder - checked from inside each one. Your %APPDATA%\HallowBrowser, its profiles.json and Windows' Recycle Bin are never used (the
// test "Recycle Bin" is <test folder>\RecycleBin). Only the processes started from this exe are stopped.
//  1. One profile: the profile menu (Default, Add a profile..., Manage profiles); Manage opens Settings at Profiles (a second time: the
//     same tab); Add a profile... opens the dialog: empty / taken names refused, then "Gaming" (green) is added, saved in the test
//     folder's profiles.json, and "Open it now" starts its own process with --profile gaming - its chip, name, colour, button letter,
//     title and test folder.
//  2. Switching to a running profile brings it forward (no second process); a profile added in Gaming's window shows in Default's menu
//     and Settings at once (no stale list), and a change from Default keeps it (no old list written back).
//  3. Rename / recolour from Settings > Edit reaches Gaming's running window; Remove while it runs is refused with a reason.
//  4. Close Gaming and reopen it from the menu: its tab comes back. StartWith: a plain start opens the chosen profile.
//  5. Remove (to the test Recycle Bin): Profiles\gaming goes at once, its engine folder at the next start with nothing running;
//     Remove keeping the files leaves them; an unreadable profiles.json is reported, never written over.
//   BrowserTests.exe --integration <HallowBrowser.exe> <work folder> v1282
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
    public static class Integration1282
    {
        static readonly JavaScriptSerializer js = new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024 };
        static int pass, fail;
        static void Ok(bool c, string what) { if (c) pass++; else fail++; Console.WriteLine((c ? "ok   " : "FAIL ") + what); }
        static void Info(string what) { Console.WriteLine("INFO " + what); }
        static string To(string pipe, string line, int ms = 45000) { return Family.Send(pipe, line, ms); }
        static string Val(string reply) { return reply != null && reply.StartsWith("ok ") ? reply.Substring(3) : null; }
        static T Wait<T>(Func<T> f, Func<T, bool> good, int ms) { var sw = Stopwatch.StartNew(); T v = f(); while (!good(v) && sw.ElapsedMilliseconds < ms) { Thread.Sleep(250); v = f(); } return v; }
        static Dictionary<string, object> J(string reply) { var v = Val(reply); try { return v == null ? new Dictionary<string, object>() : js.Deserialize<Dictionary<string, object>>(v) ?? new Dictionary<string, object>(); } catch { return new Dictionary<string, object>(); } }
        static List<string> LS(string reply) { var v = Val(reply); try { return v == null ? new List<string>() : js.Deserialize<List<string>>(v); } catch { return new List<string>(); } }
        static string S(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o != null ? o.ToString() : null; }
        static int I(Dictionary<string, object> d, string k) { int n; return int.TryParse(S(d, k), out n) ? n : -99; }
        static double D(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o != null ? Convert.ToDouble(o) : -99; }
        static bool B(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o is bool && (bool)o; }
        static List<string> A(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o is System.Collections.ArrayList ? ((System.Collections.ArrayList)o).Cast<object>().Select(x => x == null ? "" : x.ToString()).ToList() : new List<string>(); }
        static Dictionary<string, object> Dlg(Dictionary<string, object> st) { object o; return st != null && st.TryGetValue("dialog", out o) ? o as Dictionary<string, object> : null; }
        static Dictionary<string, object> St(string pipe) { return J(To(pipe, "test-pf-state")); }
        static List<int> Mine(string exe) { var r = new List<int>(); foreach (var p in Process.GetProcessesByName("HallowBrowser")) { try { if (string.Equals(p.MainModule.FileName, exe, StringComparison.OrdinalIgnoreCase)) r.Add(p.Id); } catch { } } return r; }
        static bool Up(string pipe, int ms) { return Wait(() => To(pipe, "ping", 2000), r => r != null && r.StartsWith("ok"), ms) != null; }
        static bool Down(string pipe, int ms) { return Wait(() => Family.Running(pipe), r => !r, ms) == false; }
        static string Rel(string path, string run) { return path == null ? null : path.Replace(run, "<test>"); }

        public static int Main(string exe, string dir)
        {
            exe = Path.GetFullPath(exe);
            var run = Path.Combine(dir, "run1282"); Directory.CreateDirectory(run);
            Environment.SetEnvironmentVariable("HALLOW_BROWSER_TESTDIR", run);   // this process's pipes: the same test suffix
            try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
            var srv = new SlowServer(); int P = 0;
            srv.Route = path =>
            {
                Func<string, Tuple<string, byte[]>> H = s => Tuple.Create("text/html; charset=utf-8", Encoding.UTF8.GetBytes(s));
                if (path.StartsWith("/gaming.html")) return H("<!DOCTYPE html><html><head><title>Gaming page</title></head><body>gaming</body></html>");
                if (path.StartsWith("/one.html")) return H("<!DOCTYPE html><html><head><title>Page one</title></head><body>one</body></html>");
                return null;
            };
            srv.Start(); P = srv.Port; var U = "http://127.0.0.1:" + P;
            Func<string, Process> launch = args =>
            {
                var psi = new ProcessStartInfo(exe, args ?? "") { UseShellExecute = false };
                foreach (var k in psi.EnvironmentVariables.Keys.Cast<string>().Where(k => k.StartsWith("HALLOW_", StringComparison.OrdinalIgnoreCase)).ToList()) psi.EnvironmentVariables.Remove(k);
                psi.EnvironmentVariables["HALLOW_BROWSER_TESTDIR"] = run;
                psi.EnvironmentVariables["HALLOW_BROWSER_OFFSCREEN"] = "1";
                var pr = Process.Start(psi); try { pr.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
                return pr;
            };
            var real = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HallowBrowser");
            var t0 = DateTime.Now;
            try
            {
                launch(null);
                Ok(Up("Browser", 30000), "the browser (Default, test mode, off-screen) answers on its test pipe");
                Wait(() => St("Browser"), d => S(d, "profile") == "default", 20000);
                Wait(() => Val(To("Browser", "test-tabs")) ?? "", s => s.Contains("\"ready\":true"), 30000); Thread.Sleep(1500);   // the start-up tab is in place
                var st = St("Browser");
                Ok(S(st, "testDir") == run && S(st, "root") == run && !S(st, "root").StartsWith(real, StringComparison.OrdinalIgnoreCase), "Default runs in the test folder (its data root is <test>, never %APPDATA%\\HallowBrowser)");
                Ok(File.Exists(Path.Combine(run, "profiles.json")) && A(st, "file").SequenceEqual(new[] { "default|Default|#8B5CF6" }), "a first start: profiles.json in the test folder lists only Default (the user's report)");

                // ================= 1. the menu, Manage profiles, Add a profile...
                var menu = LS(To("Browser", "test-pf-menu"));
                Ok(menu.Count == 3 && menu[0].StartsWith("profile:default|") && menu[0].Contains("Default") && menu[1].StartsWith("add|") && menu[2].StartsWith("manage|"), "profile menu: Default (this window), Add a profile..., Manage profiles: " + string.Join(" / ", menu));
                Ok(To("Browser", "test-pf-menu-click manage") == "ok", "profile menu: Manage profiles clicked");
                var sec = Wait(() => J(To("Browser", "test-pf-section profiles")), d => S(d, "section") == "Profiles", 8000);
                st = St("Browser");
                Ok(B(st, "activeSettings") && I(st, "settingsTabs") == 1 && S(st, "section") == "Profiles", "Manage profiles opens Settings at the Profiles section (1.28.1: at the top)");
                Ok(D(sec, "y") >= 0 && D(sec, "y") < D(sec, "viewport") - 80 && D(sec, "offset") > 200, "Settings > Profiles' heading is on screen, scrolled to (y " + D(sec, "y") + " of " + D(sec, "viewport") + ", scrolled " + D(sec, "offset") + ")");
                To("Browser", "test-new about:blank"); Thread.Sleep(500);
                sec = J(To("Browser", "test-pf-section profiles"));
                Ok(I(sec, "tabs") == 1 && B(sec, "active") && D(sec, "y") >= 0 && D(sec, "y") < D(sec, "viewport") - 80, "...a second time the open Settings tab is reused (" + I(sec, "tabs") + " Settings tab), again at Profiles");
                Ok(B(sec, "focusInProfiles"), "...and the keyboard is in the Profiles card");

                Ok(To("Browser", "test-pf-menu-click add") == "ok", "profile menu: Add a profile... clicked");
                var dlg = Dlg(Wait(() => St("Browser"), d => Dlg(d) != null, 5000));
                Ok(dlg != null && S(dlg, "title") == "Add a profile" && S(dlg, "name") == "" && A(dlg, "buttons").Contains("ok") && A(dlg, "buttons").Contains("cancel") && A(dlg, "buttons").Count(b => b.StartsWith("color:")) == 8, "Add a profile... opens the small dialog right there: name, 8 colours, Add profile / Cancel (" + (dlg == null ? "none" : string.Join(",", A(dlg, "buttons"))) + ")");
                To("Browser", "test-pf-dlg-click ok");
                dlg = Dlg(St("Browser"));
                Ok(dlg != null && S(dlg, "error") == "Type a name for the profile.", "add: an empty name is refused with a reason: " + S(dlg, "error"));
                To("Browser", "test-pf-dlg-name default"); To("Browser", "test-pf-dlg-enter");
                dlg = Dlg(St("Browser"));
                Ok(dlg != null && (S(dlg, "error") ?? "").Contains("already a profile called"), "add: a name that's taken (Enter in the box) is refused: " + S(dlg, "error"));
                Ok(A(St("Browser"), "file").Count == 1, "add: nothing saved yet");
                To("Browser", "test-pf-dlg-name Gaming"); To("Browser", "test-pf-dlg-color #22C55E");
                Ok(S(Dlg(St("Browser")), "picked") == "#22C55E", "add: green picked");
                To("Browser", "test-pf-dlg-click ok");
                st = St("Browser"); dlg = Dlg(st);
                Ok(dlg != null && S(dlg, "ready") == "Gaming is ready" && A(dlg, "buttons").Contains("open") && A(dlg, "buttons").Contains("later"), "add: \"Gaming is ready\" with Open it now / Not now");
                var pj = File.ReadAllText(Path.Combine(run, "profiles.json"));
                Ok(A(st, "file").SequenceEqual(new[] { "default|Default|#8B5CF6", "gaming|Gaming|#22C55E" }) && pj.Contains("\"gaming\""), "add: saved in <test>\\profiles.json (id \"gaming\", green): " + string.Join(", ", A(st, "file")));
                Ok(S(st, "chip") == "Default" && (S(st, "title") ?? "").Contains("(Default)"), "add: Default's window now shows its chip and name (two profiles)");
                Ok(LS(To("Browser", "test-pf-menu")).Any(x => x.StartsWith("profile:gaming|")), "add: the menu lists Gaming");
                var before = Mine(exe).Count;
                To("Browser", "test-pf-dlg-click open");
                Ok(Up("Browser-gaming", 40000), "Open it now: Gaming starts as its own process (its pipe answers)");
                st = St("Browser");
                Ok(S(st, "lastArgs") == "--profile gaming" && I(st, "launched") == 1 && Dlg(st) == null, "Open it now: started with --profile gaming; the dialog closed");
                Ok(Wait(() => Mine(exe).Count, n => n == before + 1, 10000) == before + 1, "...one more Hallow Browser process from this exe (" + Mine(exe).Count + ")");
                var g = Wait(() => St("Browser-gaming"), d => S(d, "chip") == "Gaming", 20000);
                Ok(S(g, "profile") == "gaming" && S(g, "testDir") == run && S(g, "root") == run && (S(g, "dir") ?? "").StartsWith(run) && (S(g, "local") ?? "").StartsWith(run), "Gaming's process is in the SAME test folder (test mode inherited and set): dir " + Rel(S(g, "dir"), run));
                Ok(S(g, "chip") == "Gaming" && S(g, "name") == "Gaming" && S(g, "color") == "#22C55E" && S(g, "letter") == "G" && (S(g, "title") ?? "").Contains("(Gaming)"), "Gaming's window: chip \"Gaming\", green, profile button \"G\", title \"" + S(g, "title") + "\"");
                Ok(B(g, "offscreen"), "...and off-screen like its parent");

                // ================= 2. switching to a running profile; lists kept in step
                before = Mine(exe).Count;
                Ok(To("Browser", "test-pf-menu-click profile:gaming") == "ok", "menu: Gaming clicked while it runs");
                Thread.Sleep(2500);
                st = St("Browser");
                Ok(I(st, "launched") == 1 && Mine(exe).Count == before && (S(st, "toast") ?? "").Contains("Opening the Gaming profile"), "...it's brought forward through its pipe - no second process (" + S(st, "toast") + ")");
                Ok(To("Browser-gaming", "test-pf-menu-click add") == "ok" && To("Browser-gaming", "test-pf-dlg-name Work") == "ok" && To("Browser-gaming", "test-pf-dlg-click ok") == "ok", "in Gaming's window: Add a profile... \"Work\"");
                Ok(S(Dlg(St("Browser-gaming")), "ready") == "Work is ready", "...Work is ready");
                To("Browser-gaming", "test-pf-dlg-click later");
                var dm = Wait(() => St("Browser"), d => A(d, "memory").Any(x => x.StartsWith("work|")), 8000);
                Ok(A(dm, "memory").Any(x => x.StartsWith("work|")) && I(dm, "heard") >= 1, "Default heard it at once (profiles-changed on its pipe): its list has Work (" + I(dm, "heard") + " heard)");
                var rows = J(To("Browser", "test-pf-settings-rows"));
                Ok(A(rows, "rows").Any(x => x.StartsWith("work|Open,Edit,Remove|")) && A(rows, "rows").Any(x => x.StartsWith("default|Edit|")), "Default's open Settings > Profiles redrew with Work (Open / Edit / Remove; Default: Edit only)");
                Ok(To("Browser", "test-pf-settings-start Work") == "ok", "Default: \"open at start\" set to Work");
                st = St("Browser");
                Ok(S(st, "startWith") == "work" && A(st, "file").Count == 3, "...saved, and the list still has all three (1.28.1 wrote Default's old list back over Work): " + string.Join(", ", A(st, "file")));

                // ================= 3. rename / recolour reaches the running profile; Remove while it runs
                Ok(To("Browser", "test-pf-settings-click gaming Edit") == "ok", "Settings > Gaming > Edit");
                dlg = Dlg(St("Browser"));
                Ok(dlg != null && S(dlg, "title") == "Edit profile" && S(dlg, "name") == "Gaming" && S(dlg, "picked") == "#22C55E", "Edit: the dialog with its name and colour");
                To("Browser", "test-pf-dlg-name Work"); To("Browser", "test-pf-dlg-click ok");
                Ok((S(Dlg(St("Browser")), "error") ?? "").Contains("already a profile called"), "Edit: another profile's name is refused");
                To("Browser", "test-pf-dlg-name Gaming PC"); To("Browser", "test-pf-dlg-color #3B82F6"); To("Browser", "test-pf-dlg-click ok");
                st = St("Browser");
                Ok(Dlg(st) == null && A(st, "file").Contains("gaming|Gaming PC|#3B82F6"), "Edit: renamed and recoloured, the id stays (its files stay its own)");
                g = Wait(() => St("Browser-gaming"), d => S(d, "chip") == "Gaming PC", 8000);
                Ok(S(g, "chip") == "Gaming PC" && S(g, "color") == "#3B82F6" && (S(g, "title") ?? "").Contains("(Gaming PC)") && S(g, "letter") == "G", "...Gaming's running window shows it at once: chip, colour, title");
                Ok(Val(To("Browser", "test-pf-remove gaming 1")).Contains("Close the Gaming PC profile's windows first"), "Remove while it runs: refused with a reason");
                To("Browser", "test-pf-settings-click gaming Remove"); Thread.Sleep(300);
                st = St("Browser");
                Ok(Dlg(st) == null && (S(st, "toast") ?? "").Contains("Close the Gaming PC profile's windows first") && A(st, "file").Count == 3, "...the Settings button says so too, nothing removed");
                Ok(Val(To("Browser", "test-pf-remove default 1")).Contains("can't be removed"), "Default can't be removed");

                // ================= 4. close and reopen; a plain start opens the chosen profile
                Ok(To("Browser-gaming", "test-nav 0 " + U + "/gaming.html") != null, "Gaming opens a page");
                Thread.Sleep(2000);
                To("Browser-gaming", "test-y-exit");
                Ok(Down("Browser-gaming", 20000), "Gaming closed (its process ended); Default goes on");
                Ok(To("Browser", "test-pf-menu-click profile:gaming") == "ok" && Up("Browser-gaming", 40000), "reopened from Default's menu");
                var tabs = Wait(() => Val(To("Browser-gaming", "test-tabs")) ?? "", s => s.Contains("/gaming.html"), 20000);
                Ok(tabs.Contains("/gaming.html"), "...with its tab from last time (its own session)");
                Ok(S(St("Browser"), "lateFail") == null, "no late failure reported");
                To("Browser-gaming", "test-y-exit"); Ok(Down("Browser-gaming", 20000), "Gaming closed again");
                To("Browser", "test-y-exit"); Ok(Down("Browser", 20000), "Default closed");
                launch(null);
                Ok(Up("Browser-work", 40000) && !Family.Running("Browser"), "a plain start opens the profile picked to open at start (Work), not Default");
                var wk = St("Browser-work");
                Ok(S(wk, "profile") == "work" && S(wk, "root") == run && S(wk, "chip") == "Work", "...Work's window, in the test folder");
                To("Browser-work", "test-pf-section profiles"); To("Browser-work", "test-pf-settings-start Default");
                Ok(S(St("Browser-work"), "startWith") == "default", "Work: open at start back to Default");
                To("Browser-work", "test-y-exit"); Ok(Down("Browser-work", 20000), "Work closed");
                launch(null); Ok(Up("Browser", 30000), "a plain start opens Default again");

                // ================= 5. remove: the test Recycle Bin, the engine folder later, keep files, an unreadable list
                var gdir = Path.Combine(run, "Profiles", "gaming"); var geng = Path.Combine(run, "Local", "Profile", "EBWebView", "WV2Profile_hallow_gaming");
                Ok(Directory.Exists(gdir) && Directory.Exists(geng), "Gaming had its own files (Profiles\\gaming) and engine folder (WV2Profile_hallow_gaming)");
                To("Browser", "test-pf-section profiles");
                Ok(To("Browser", "test-pf-settings-click gaming Remove") == "ok", "Settings > Gaming PC > Remove (it's closed now)");
                dlg = Dlg(St("Browser"));
                Ok(dlg != null && S(dlg, "title") == "Remove a profile" && A(dlg, "buttons").Contains("remove") && A(dlg, "buttons").Contains("cancel"), "Remove asks first (Remove / Cancel, Move its data to the Recycle Bin)");
                To("Browser", "test-pf-dlg-click cancel");
                Ok(Dlg(St("Browser")) == null && A(St("Browser"), "file").Count == 3, "Cancel: nothing removed");
                To("Browser", "test-pf-settings-click gaming Remove"); To("Browser", "test-pf-dlg-click remove");
                st = St("Browser");
                var bin = Path.Combine(run, "RecycleBin");
                Ok(!A(st, "file").Any(x => x.StartsWith("gaming|")) && A(st, "pending").Contains("gaming"), "Remove: Gaming PC left the list; its engine folder waits for the next start with nothing running");
                Ok(!Directory.Exists(gdir) && Directory.Exists(bin) && Directory.GetDirectories(bin).Any(x => Path.GetFileName(x).StartsWith("gaming-")), "Remove: Profiles\\gaming went to the (test) Recycle Bin at once");
                Ok((S(st, "toast") ?? "").Contains("Recycle Bin") && (S(st, "toast") ?? "").Contains("next time"), "Remove: it says what happened to its data: " + S(st, "toast"));
                Ok(Directory.Exists(geng), "...the engine folder is still there while the engine runs");
                Ok(!LS(To("Browser", "test-pf-menu")).Any(x => x.StartsWith("profile:gaming|")), "...and the menu no longer lists it");
                To("Browser", "test-y-exit"); Ok(Down("Browser", 20000), "Default closed");
                Wait(() => Mine(exe).Count, n => n == 0, 20000); Thread.Sleep(5000);   // the page engine's own processes end after the last window
                launch(null); Ok(Up("Browser", 30000), "started again with nothing else running");
                st = Wait(() => St("Browser"), d => A(d, "pending").Count == 0, 10000);
                Ok(!Directory.Exists(geng) && A(st, "pending").Count == 0 && I(st, "cleaned") == 1 && Directory.GetDirectories(bin).Any(x => Path.GetFileName(x).StartsWith("WV2Profile_hallow_gaming-")), "...the engine folder went to the (test) Recycle Bin now, nothing waits");
                // keep files
                Directory.CreateDirectory(Path.Combine(run, "Profiles", "work")); File.WriteAllText(Path.Combine(run, "Profiles", "work", "marker.txt"), "work's file");
                To("Browser", "test-pf-section profiles"); To("Browser", "test-pf-settings-click work Remove"); To("Browser", "test-pf-dlg-check recycle 0"); To("Browser", "test-pf-dlg-click remove");
                st = St("Browser");
                Ok(A(st, "file").Count == 1 && A(st, "pending").Count == 0 && File.Exists(Path.Combine(run, "Profiles", "work", "marker.txt")) && (S(st, "toast") ?? "").Contains("nothing was deleted"), "Remove with the switch off: Work left the list, its files stay: " + S(st, "toast"));
                Ok(S(st, "chip") == null, "one profile again: no chip in the title bar");
                // the next profile with Work's name doesn't take its leftover files
                To("Browser", "test-pf-menu-click add"); To("Browser", "test-pf-dlg-name Work"); To("Browser", "test-pf-dlg-click ok"); To("Browser", "test-pf-dlg-click later");
                Ok(A(St("Browser"), "file").Any(x => x.StartsWith("work2|Work|")), "a new \"Work\" gets a fresh id (work2) - it never takes the removed one's files");
                // an unreadable profiles.json: said, never written over
                using (new FileStream(Path.Combine(run, "profiles.json"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    To("Browser", "test-pf-section profiles"); To("Browser", "test-pf-settings-start Work"); Thread.Sleep(300);
                    Ok((S(St("Browser"), "toast") ?? "").Contains("couldn't be read"), "an unreadable profiles.json is said (not silent): " + S(St("Browser"), "toast"));
                }
                st = St("Browser");
                Ok(S(st, "startWith") == "default" && A(st, "file").Count == 2, "...and nothing was written over it");
                // an unknown profile
                Ok((To("Browser", "test-pf-launch nobody") ?? "").Contains("no profile called"), "opening a profile that isn't there says so");
            }
            catch (Exception e) { Ok(false, "crashed: " + e); }
            finally
            {
                foreach (var pipe in new[] { "Browser", "Browser-gaming", "Browser-work", "Browser-work2" }) try { if (Family.Running(pipe)) To(pipe, "quit", 3000); } catch { }
                Thread.Sleep(3000);
                foreach (var id in Mine(exe)) try { using (var p = Process.GetProcessById(id)) { var env = p.StartTime; if (env >= t0.AddSeconds(-5)) p.Kill(); } } catch { }
                srv.Stop();
            }
            Console.WriteLine(fail == 0 ? "INTEGRATION v1282: ALL " + pass + " PASSED" : "INTEGRATION v1282: " + fail + " FAILED, " + pass + " passed");
            return fail == 0 ? 0 : 1;
        }
    }
}
