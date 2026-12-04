// Hallow Browser 1.29.1 - integration: the tab flood guard on the real browser (off-screen, test folder). 40 fast Ctrl+T open 6 tabs and
// one message with "Close the 6 new tabs" / "Keep opening"; the button closes them; after a quiet moment tabs open again; "Keep opening"
// lifts the limit; 10 fast Ctrl+N open 2 windows.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Web.Script.Serialization;

namespace HallowBrowser.Tests
{
    public static class Integration1291
    {
        static readonly JavaScriptSerializer js = new JavaScriptSerializer();
        static int pass, fail;
        static void Ok(bool c, string what) { if (c) pass++; else fail++; Console.WriteLine((c ? "ok   " : "FAIL ") + what); }
        static string Cmd(string line, int ms = 45000) { return Family.Send("Browser", line, ms); }
        static Dictionary<string, object> J(string r) { try { return js.Deserialize<Dictionary<string, object>>(r != null && r.StartsWith("ok ") ? r.Substring(3) : "{}"); } catch { return new Dictionary<string, object>(); } }
        static T Wait<T>(Func<T> f, Func<T, bool> good, int ms) { var sw = Stopwatch.StartNew(); T v = f(); while (!good(v) && sw.ElapsedMilliseconds < ms) { Thread.Sleep(200); v = f(); } return v; }
        static int I(Dictionary<string, object> d, string k) { object o; return d.TryGetValue(k, out o) && o is int ? (int)o : -99; }
        static bool B(Dictionary<string, object> d, string k) { object o; return d.TryGetValue(k, out o) && o is bool && (bool)o; }
        static string S(Dictionary<string, object> d, string k) { object o; return d.TryGetValue(k, out o) && o != null ? o.ToString() : ""; }
        static List<string> L(Dictionary<string, object> d, string k) { object o; return d.TryGetValue(k, out o) && o is System.Collections.ArrayList ? ((System.Collections.ArrayList)o).Cast<object>().Select(x => "" + x).ToList() : new List<string>(); }

        public static int Main(string exe, string dir)
        {
            exe = Path.GetFullPath(exe);
            var run = Path.Combine(dir, "run"); Directory.CreateDirectory(run);
            Environment.SetEnvironmentVariable("HALLOW_BROWSER_TESTDIR", run);
            var t0 = DateTime.Now; Process br = null;
            try
            {
                var psi = new ProcessStartInfo(exe, "") { UseShellExecute = false };
                psi.EnvironmentVariables["HALLOW_BROWSER_TESTDIR"] = run;
                psi.EnvironmentVariables["HALLOW_BROWSER_OFFSCREEN"] = "1";
                br = Process.Start(psi); try { br.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
                var ping = Wait(() => Cmd("ping", 2000), r => r != null && r.StartsWith("ok"), 25000);
                Ok(ping != null && ping.Contains("\"version\":\"" + Program.Version + "\""), "browser answers ping: " + ping);
                Wait(() => I(J(Cmd("test-fl-state")), "tabs"), n => n >= 1, 30000); Thread.Sleep(1500);
                var s0 = J(Cmd("test-fl-reset")); int start = I(s0, "tabs");

                // the cat: 40 Ctrl+T as fast as the key handler runs
                var a = J(Cmd("test-fl-keys 40"));
                Ok(I(a, "tabs") == start + 6, "40 fast Ctrl+T open 6 tabs: " + start + " -> " + I(a, "tabs"));
                Ok(B(a, "paused") && I(a, "blocked") == 34, "paused, 34 presses refused: " + S(a, "blocked"));
                Ok(S(a, "toast") == FloodRules.TabsMsg, "the message: " + S(a, "toast"));
                Ok(string.Join(",", L(a, "actions")) == "Close the 6 new tabs,Keep opening", "its buttons: " + string.Join(",", L(a, "actions")));
                var more = J(Cmd("test-fl-keys 10"));
                Ok(I(more, "tabs") == start + 6 && I(more, "blocked") == 44, "more presses while paused open nothing (and keep it paused)");
                var c = J(Cmd("test-fl-press Close the 6 new tabs"));
                Ok(I(c, "tabs") == start && I(c, "burst") == 0, "Close the 6 new tabs: back to " + I(c, "tabs"));
                Ok(S(c, "toast") == "Closed 6 tabs.", "says so: " + S(c, "toast"));

                // a quiet moment later, Ctrl+T works again
                Thread.Sleep(5600);
                var q = J(Cmd("test-fl-keys 2"));
                Ok(I(q, "tabs") == start + 2 && !B(q, "paused"), "after 5 quiet seconds Ctrl+T opens tabs again");

                // Keep opening
                var k = J(Cmd("test-fl-keys 10"));
                Ok(I(k, "tabs") == start + 6 && B(k, "paused"), "the limit counts the tabs just opened (4 more, then paused)");
                Ok(L(k, "actions").Contains("Keep opening"), "Keep opening is offered");
                Cmd("test-fl-press Keep opening");
                var k2 = J(Cmd("test-fl-keys 8"));
                Ok(I(k2, "tabs") == start + 14 && !B(k2, "paused"), "Keep opening: 8 more open at once: " + I(k2, "tabs"));

                // windows
                Cmd("test-fl-reset");
                var w = J(Cmd("test-fl-windows 10"));
                Ok(I(w, "windows") == 3 && B(w, "winPaused"), "10 fast Ctrl+N open 2 windows: " + I(w, "windows"));
                Ok(S(w, "toast") == FloodRules.WindowsMsg, "the window message: " + S(w, "toast"));
            }
            catch (Exception e) { Ok(false, "exception: " + e); }
            finally
            {
                try { if (br != null && !br.HasExited) { Cmd("quit", 3000); if (!br.WaitForExit(8000)) br.Kill(); } } catch { }
                Thread.Sleep(1500);
                foreach (var p in Process.GetProcessesByName("HallowBrowser")) { try { if (string.Equals(p.MainModule.FileName, exe, StringComparison.OrdinalIgnoreCase) && p.StartTime >= t0) p.Kill(); } catch { } }
            }
            Console.WriteLine(fail == 0 ? "ALL " + pass + " PASSED" : fail + " FAILED (" + pass + " passed)");
            return fail == 0 ? 0 : 1;
        }
    }
}
