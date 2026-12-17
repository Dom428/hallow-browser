// Hallow Browser 1.31 - integration test "v131": the faster start on the real browser (off-screen, its own test folder, only 127.0.0.1).
// A brand-new profile's very first page waits for Hallow Shield, so its test ad request is never made; a normal start doesn't wait
// and still blocks the first page's ad request (Shield is part of the profile); the engine warm-up is made and closed; one link from
// another app is handed over on the fast path and opens its tab; two links take the old path and both open; the clean-up after the
// start runs.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Web.Script.Serialization;

namespace HallowBrowser.Tests
{
    public static class Integration131
    {
        static readonly JavaScriptSerializer js = new JavaScriptSerializer();
        static int pass, fail;
        static void Ok(bool c, string what) { if (c) pass++; else fail++; Console.WriteLine((c ? "ok   " : "FAIL ") + what); }
        static string Cmd(string line, int ms = 45000) { return Family.Send("Browser", line, ms); }
        static string Val(string r) { return r != null && r.StartsWith("ok ") ? r.Substring(3) : null; }
        static T Wait<T>(Func<T> f, Func<T, bool> good, int ms) { var sw = Stopwatch.StartNew(); T v = f(); while (!good(v) && sw.ElapsedMilliseconds < ms) { Thread.Sleep(200); v = f(); } return v; }
        static List<Dictionary<string, object>> Tabs() { var v = Val(Cmd("test-tabs", 5000)); try { return v == null ? new List<Dictionary<string, object>>() : js.Deserialize<List<Dictionary<string, object>>>(v); } catch { return new List<Dictionary<string, object>>(); } }
        static Dictionary<string, object> Marks()
        {
            var v = Val(Cmd("test-perf", 5000)); if (v == null) return new Dictionary<string, object>();
            try { var d = js.Deserialize<Dictionary<string, object>>(v); return d["marks"] as Dictionary<string, object> ?? new Dictionary<string, object>(); } catch { return new Dictionary<string, object>(); }
        }
        static double M(Dictionary<string, object> m, string k) { object o; return m.TryGetValue(k, out o) ? Convert.ToDouble(o) : -1; }

        public static int Main(string exe, string dir)
        {
            exe = Path.GetFullPath(exe);
            var run = Path.Combine(dir, "run131"); if (Directory.Exists(run)) Directory.Delete(run, true); Directory.CreateDirectory(run);
            Environment.SetEnvironmentVariable("HALLOW_BROWSER_TESTDIR", run);
            var t0 = DateTime.Now; Process br = null;
            var srv = new TinyServer(); int P = 0;
            srv.Route = (path, h) =>
            {
                if (path.StartsWith("/page.html")) return Tuple.Create("text/html", "<!DOCTYPE html><html><head><title>Test page</title></head><body><h1>Test page</h1>" +
                    "<script src=\"/ok.js\"></script><script src=\"http://pagead2.googlesyndication.com:" + P + "/pagead/show_ads.js\"></script></body></html>", "");
                if (path == "/ok.js") return Tuple.Create("text/javascript", "window.okLoaded=true;", "");
                if (path.StartsWith("/pagead/")) return Tuple.Create("text/javascript", "window.adLoaded=true;", "");
                if (path.StartsWith("/link")) return Tuple.Create("text/html", "<!DOCTYPE html><title>link</title>link", "");
                return Tuple.Create<string, string, string>(null, "not found", "");
            };
            srv.Start(); P = srv.Port;
            Func<string, Process> launch = arg =>
            {
                var psi = new ProcessStartInfo(exe, arg) { UseShellExecute = false };
                psi.EnvironmentVariables["HALLOW_BROWSER_TESTDIR"] = run;
                psi.EnvironmentVariables["HALLOW_BROWSER_OFFSCREEN"] = "1";
                psi.EnvironmentVariables["HALLOW_BROWSER_HOSTRULES"] = "MAP *.googlesyndication.com 127.0.0.1";
                return Process.Start(psi);
            };
            var page = "http://127.0.0.1:" + P + "/page.html";
            try
            {
                // ---- 1. a brand-new profile: the first page waits for Shield, its ad request is never made
                br = launch(page);
                var ping = Wait(() => Cmd("ping", 2000), r => r != null && r.StartsWith("ok"), 30000);
                Ok(ping != null && ping.Contains("\"version\":\"" + Program.Version + "\""), "browser answers ping: " + ping);
                Wait(() => srv.Hits("/ok.js").Count, n => n > 0, 30000); Thread.Sleep(1500);
                var m1 = Marks();
                Ok(srv.Hits("/ok.js").Count >= 1, "new profile: the first page's normal script loads");
                Ok(srv.Hits("/pagead/").Count == 0, "new profile: the first page's ad request is never made (" + srv.Hits("/pagead/").Count + ")");
                Ok(M(m1, "first-go-waits-for-shield") > 0 && M(m1, "shield-ready") > 0 && M(m1, "shield-ready") <= M(m1, "first-go"), "new profile: the first page waited for Shield (shield-ready " + (int)M(m1, "shield-ready") + " ms, first page asked for at " + (int)M(m1, "first-go") + " ms)");
                Ok(M(m1, "warm-ready") > 0, "the engine warm-up was made (" + (int)M(m1, "warm-ready") + " ms)");
                Cmd("quit", 3000); if (!br.WaitForExit(15000)) { br.Kill(); Ok(false, "closes on quit"); }
                Thread.Sleep(2500); srv.Clear();

                // ---- 2. a normal start: no wait for Shield, and the first page's ad request is still never made
                br = launch(page);
                Wait(() => Cmd("ping", 2000), r => r != null && r.StartsWith("ok"), 30000);
                Wait(() => srv.Hits("/ok.js").Count, n => n > 0, 30000); Thread.Sleep(1500);
                var m2 = Marks(); Console.WriteLine("note normal start: " + string.Join(" ", m2.OrderBy(x => Convert.ToDouble(x.Value)).Select(x => x.Key + "=" + (int)Convert.ToDouble(x.Value))));
                Ok(srv.Hits("/pagead/").Count == 0, "normal start: the first page's ad request is never made (" + srv.Hits("/pagead/").Count + ")");
                Ok(M(m2, "first-go-waits-for-shield") < 0, "normal start: the first page didn't wait for Shield");
                Ok(M(m2, "warm-ready") > 0 && M(m2, "warm-ready") < M(m2, "first-navigation-completed"), "the warm-up was ready before the first page (" + (int)M(m2, "warm-ready") + " < " + (int)M(m2, "first-navigation-completed") + " ms)");
                var closed = Wait(Marks, m => M(m, "warm-closed") > 0, 16000);
                Ok(M(closed, "warm-closed") > 0, "the warm-up was closed (" + (int)M(closed, "warm-closed") + " ms)");
                var tidy = Wait(Marks, m => M(m, "tidied") > 0, 20000);
                Ok(M(tidy, "tidied") > 0, "the clean-up after the start ran (" + (int)M(tidy, "tidied") + " ms)");

                // ---- 3. one link from another app: the fast hand-off
                var before = Tabs().Count;
                var sw = Stopwatch.StartNew(); var h = launch("http://127.0.0.1:" + P + "/link1"); h.WaitForExit(15000); var ms = sw.ElapsedMilliseconds;
                Ok(h.HasExited && h.ExitCode == 0, "the hand-off process ends with 0 (" + ms + " ms)");
                var t3 = Wait(Tabs, t => t.Any(x => ((string)x["url"]).Contains("/link1")), 15000);
                Ok(t3.Count == before + 1 && t3.Any(x => ((string)x["url"]).Contains("/link1") && (bool)x["active"]), "one link opens one tab, in front");
                Ok(Wait(() => srv.Hits("/link1").Count, n => n > 0, 10000) == 1, "its page loads once");

                // ---- 4. two links: the normal path, both open
                h = launch("http://127.0.0.1:" + P + "/link2a http://127.0.0.1:" + P + "/link2b"); h.WaitForExit(15000);
                Ok(h.HasExited && h.ExitCode == 0, "two links: the process ends with 0");
                var t4 = Wait(Tabs, t => t.Count(x => ((string)x["url"]).Contains("/link2")) == 2, 15000);
                Ok(t4.Count(x => ((string)x["url"]).Contains("/link2")) == 2 && t4.Count == before + 3, "two links open two tabs (" + t4.Count + " tabs)");
            }
            catch (Exception e) { Ok(false, "exception: " + e); }
            finally
            {
                try { if (br != null && !br.HasExited) { Cmd("quit", 3000); if (!br.WaitForExit(8000)) br.Kill(); } } catch { }
                srv.Stop(); Thread.Sleep(1500);
                foreach (var p in Process.GetProcessesByName("HallowBrowser")) { try { if (string.Equals(p.MainModule.FileName, exe, StringComparison.OrdinalIgnoreCase) && p.StartTime >= t0) p.Kill(); } catch { } }
            }
            Console.WriteLine(fail == 0 ? "ALL " + pass + " PASSED" : fail + " FAILED (" + pass + " passed)");
            return fail == 0 ? 0 : 1;
        }
    }
}
