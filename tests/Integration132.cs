// Hallow Browser 1.32 - integration test "v132" on the real browser (off-screen, its own test folder, only 127.0.0.1 / localhost):
//  - media in a frame from another origin (silent audio made in the frame itself, the test browser muted): the frame is hooked, tells
//    the browser it plays, the tab is listed as playing with the frame's title, Pause from the browser pauses it in the frame, Play
//    plays it again
//  - an installed site's window has its own taskbar ID (read back from Windows) with the relaunch command and name, and its Start menu
//    shortcut (in the test folder) carries the same ID; the browser's own window has none of its own
//  - the engine's preference files: a new profile's are written; at the next start they're left alone
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Web.Script.Serialization;

namespace HallowBrowser.Tests
{
    public static class Integration132
    {
        static readonly JavaScriptSerializer js = new JavaScriptSerializer();
        static int pass, fail;
        static void Ok(bool c, string what) { if (c) pass++; else fail++; Console.WriteLine((c ? "ok   " : "FAIL ") + what); }
        static string Cmd(string line, int ms = 45000) { return Family.Send("Browser", line, ms); }
        static string Val(string r) { return r != null && r.StartsWith("ok ") ? r.Substring(3) : null; }
        static T Wait<T>(Func<T> f, Func<T, bool> good, int ms) { var sw = Stopwatch.StartNew(); T v = f(); while (!good(v) && sw.ElapsedMilliseconds < ms) { Thread.Sleep(250); v = f(); } return v; }
        static Dictionary<string, object> J(string r) { var v = Val(r); try { return v == null ? null : js.Deserialize<Dictionary<string, object>>(v); } catch { return null; } }
        static List<Dictionary<string, object>> L(string r) { var v = Val(r); try { return v == null ? new List<Dictionary<string, object>>() : js.Deserialize<List<Dictionary<string, object>>>(v); } catch { return new List<Dictionary<string, object>>(); } }
        static object G(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) ? o : null; }
        static int I(Dictionary<string, object> d, string k) { var o = G(d, k); return o == null ? -1 : Convert.ToInt32(o); }
        static string S(Dictionary<string, object> d, string k) { return G(d, k) as string; }

        // a second of silence as a WAV, made in the frame (no file is served)
        const string FrameHtml = "<!DOCTYPE html><html><head><title>Embedded player</title></head><body><audio id=a loop></audio><script>" +
            "(function(){var n=8000,b=new ArrayBuffer(44+n),v=new DataView(b),w=function(o,s){for(var i=0;i<s.length;i++)v.setUint8(o+i,s.charCodeAt(i));};" +
            "w(0,'RIFF');v.setUint32(4,36+n,true);w(8,'WAVE');w(12,'fmt ');v.setUint32(16,16,true);v.setUint16(20,1,true);v.setUint16(22,1,true);v.setUint32(24,8000,true);v.setUint32(28,8000,true);v.setUint16(32,1,true);v.setUint16(34,8,true);w(36,'data');v.setUint32(40,n,true);" +
            "for(var i=0;i<n;i++)v.setUint8(44+i,128);var a=document.getElementById('a');a.src=URL.createObjectURL(new Blob([b],{type:'audio/wav'}));" +
            "try{navigator.mediaSession.metadata=new MediaMetadata({title:'Frame track',artist:'Hallow tests'});}catch(e){}" +
            "setTimeout(function(){var p=a.play();if(p&&p.catch)p.catch(function(){});},300);})();</script></body></html>";

        public static int Main(string exe, string dir)
        {
            exe = Path.GetFullPath(exe);
            var run = Path.Combine(dir, "run132"); if (Directory.Exists(run)) Directory.Delete(run, true); Directory.CreateDirectory(run);
            Environment.SetEnvironmentVariable("HALLOW_BROWSER_TESTDIR", run);
            var t0 = DateTime.Now; Process br = null;
            var srv = new TinyServer(); int P = 0;
            srv.Route = (path, h) =>
            {
                if (path.StartsWith("/page.html")) return Tuple.Create("text/html", "<!DOCTYPE html><html><head><title>Page with a player</title></head><body><h1>A page</h1><iframe id=f src=\"http://localhost:" + P + "/frame.html\" width=400 height=120></iframe></body></html>", "");
                if (path.StartsWith("/frame.html")) return Tuple.Create("text/html", FrameHtml, "");
                if (path.StartsWith("/app.html")) return Tuple.Create("text/html", "<!DOCTYPE html><html><head><title>Test Board</title></head><body>an app</body></html>", "");
                return Tuple.Create<string, string, string>(null, "not found", "");
            };
            srv.Start(); P = srv.Port;
            Func<string, Process> launch = arg =>
            {
                var psi = new ProcessStartInfo(exe, arg) { UseShellExecute = false };
                psi.EnvironmentVariables["HALLOW_BROWSER_TESTDIR"] = run;
                psi.EnvironmentVariables["HALLOW_BROWSER_OFFSCREEN"] = "1";
                return Process.Start(psi);
            };
            var U = "http://127.0.0.1:" + P;
            try
            {
                br = launch("");
                var ping = Wait(() => Cmd("ping", 2000), r => r != null && r.StartsWith("ok"), 30000);
                Ok(ping != null && ping.Contains("\"version\":\"" + Program.Version + "\""), "browser answers ping: " + ping);
                Thread.Sleep(2000);
                var p1 = J(Cmd("test-v132-prefs"));
                Ok(I(p1, "written") >= 1, "prefs: a new profile's preference files are written (" + I(p1, "written") + " written, " + I(p1, "skipped") + " left alone)");

                // ---- media in a frame from another origin
                var ti = Val(Cmd("test-new " + U + "/page.html")); int tab; int.TryParse(ti, out tab);
                var fr = Wait(() => J(Cmd("test-v132-frames", 5000)), d => d != null && ((System.Collections.ArrayList)G(d, "tabs")).Cast<Dictionary<string, object>>().Skip(tab).Take(1).Any(x => I(x, "playing") > 0), 20000);
                var ft = fr == null ? null : ((System.Collections.ArrayList)G(fr, "tabs")).Cast<Dictionary<string, object>>().Skip(tab).FirstOrDefault();
                Ok(ft != null && I(ft, "frames") >= 1, "media: the page's frame is hooked (" + I(ft, "frames") + " frame(s), " + I(fr, "hooked") + " hooked in all)");
                Ok(ft != null && I(ft, "playing") == 1 && (bool)G(ft, "seen"), "media: the frame tells the browser it plays; the tab counts as having media");
                var md = Wait(() => J(Cmd("test-x-media")), d => d != null && ((System.Collections.ArrayList)G(d, "tabs")).Cast<Dictionary<string, object>>().Any(x => I(x, "i") == tab && (bool)G(x, "playing")), 10000);
                var mt = md == null ? null : ((System.Collections.ArrayList)G(md, "tabs")).Cast<Dictionary<string, object>>().FirstOrDefault(x => I(x, "i") == tab);
                Ok(mt != null && (bool)G(mt, "playing") && S(mt, "title") == "Frame track - Hallow tests", "media: the flyout lists the tab as playing, with the frame's title (" + (mt == null ? "none" : S(mt, "title")) + ")");
                Ok(md != null && (bool)G(md, "button"), "media: the toolbar's media button shows");
                var r1 = Val(Cmd("test-x-mediaact 0 " + tab + " toggle"));
                var paused = Wait(() => J(Cmd("test-v132-frames", 5000)), d => d != null && ((System.Collections.ArrayList)G(d, "tabs")).Cast<Dictionary<string, object>>().Skip(tab).Take(1).All(x => I(x, "playing") == 0), 6000);
                Ok(r1 == "paused" && ((System.Collections.ArrayList)G(paused, "tabs")).Cast<Dictionary<string, object>>().Skip(tab).First().ContainsKey("playing") && I(((System.Collections.ArrayList)G(paused, "tabs")).Cast<Dictionary<string, object>>().Skip(tab).First(), "playing") == 0, "media: Pause from the browser pauses the frame's player (" + r1 + ")");
                var r2 = Val(Cmd("test-x-mediaact 0 " + tab + " toggle"));
                var again = Wait(() => J(Cmd("test-v132-frames", 5000)), d => d != null && ((System.Collections.ArrayList)G(d, "tabs")).Cast<Dictionary<string, object>>().Skip(tab).Take(1).All(x => I(x, "playing") == 1), 6000);
                Ok(r2 == "playing" && I(((System.Collections.ArrayList)G(again, "tabs")).Cast<Dictionary<string, object>>().Skip(tab).First(), "playing") == 1, "media: Play plays it again (" + r2 + ")");

                // ---- an installed site's own taskbar button
                var ai = Val(Cmd("test-new " + U + "/app.html")); Thread.Sleep(1500);
                var app = J(Cmd("test-y-install " + ai));
                Ok(app != null && S(app, "Shortcut") != null && S(app, "Shortcut").StartsWith(run, StringComparison.OrdinalIgnoreCase), "apps: installed, its shortcut in the test folder");
                var ids = Wait(() => L(Cmd("test-v132-appids", 5000)), l => l.Any(x => S(x, "app") != null && S(x, "read") != null), 15000);
                var aw = ids.FirstOrDefault(x => S(x, "app") != null); var mw = ids.FirstOrDefault(x => S(x, "app") == null);
                Ok(aw != null && S(aw, "read") != null && S(aw, "read").StartsWith(AppWindowId.Prefix) && S(aw, "read") == S(aw, "set"), "apps: the app window has its own taskbar ID, read back from Windows (" + (aw == null ? "none" : S(aw, "read")) + ")");
                Ok(aw != null && S(aw, "relaunch") != null && S(aw, "relaunch").Contains("--app") && S(aw, "relaunch").Contains("--profile") && S(aw, "name") == "Test Board", "apps: ...with the relaunch command and the app's name (pinning pins the app)");
                Ok(aw != null && S(aw, "shortcut") == S(aw, "read"), "apps: its Start menu shortcut has the same ID (one button)");
                Ok(mw != null && S(mw, "read") == null, "apps: the browser's own window keeps Windows' default (no ID of its own)");

                Cmd("quit", 3000); if (!br.WaitForExit(15000)) { br.Kill(); Ok(false, "closes on quit"); }
                Thread.Sleep(2500);

                // ---- the next start: the preference files are left alone
                br = launch("");
                Wait(() => Cmd("ping", 2000), r => r != null && r.StartsWith("ok"), 30000); Thread.Sleep(1500);
                var p2 = J(Cmd("test-v132-prefs"));
                Console.WriteLine("note prefs at the second start: " + I(p2, "written") + " written, " + I(p2, "skipped") + " left alone");
                Ok(I(p2, "skipped") >= 1 && I(p2, "written") == 0, "prefs: the next start leaves the preference files alone (" + I(p2, "skipped") + " left alone, " + I(p2, "written") + " written)");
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
