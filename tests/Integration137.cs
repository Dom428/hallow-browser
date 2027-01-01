// Hallow Browser 1.37 - integration test "v137" (and "v137old" for the version before): real uploads from background tabs to a slow
// local server while a (fake) game starts, which puts every quiet background tab to sleep at once. Off-screen, its own test folder,
// only 127.0.0.1. Uploads: in pieces from the page, in pieces from a worker, and one big request; next to an idle tab, a tab that only
// sends small messages, and a site on the "never sleep" list.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace HallowBrowser.Tests
{
    // reads request bodies slowly (about 1 MB a second each) and counts what arrived
    public class UploadServer
    {
        public int Port; TcpListener l; volatile bool stop; readonly Dictionary<string, long> got = new Dictionary<string, long>(), done = new Dictionary<string, long>();
        public Func<string, string> Page;
        public long Got(string p) { lock (got) { long n; return got.TryGetValue(p, out n) ? n : 0; } }
        public long Done(string p) { lock (got) { long n; return done.TryGetValue(p, out n) ? n : 0; } }
        public void Start()
        {
            l = new TcpListener(IPAddress.Loopback, 0); l.Start(); Port = ((IPEndPoint)l.LocalEndpoint).Port;
            new Thread(() => { while (!stop) try { var c = l.AcceptTcpClient(); c.ReceiveBufferSize = 65536; new Thread(() => Serve(c)) { IsBackground = true }.Start(); } catch { } }) { IsBackground = true }.Start();
        }
        public void Stop() { stop = true; try { l.Stop(); } catch { } }
        void Serve(TcpClient c)
        {
            try
            {
                using (c) using (var s = c.GetStream())
                {
                    var head = new StringBuilder(); int b; while ((b = s.ReadByte()) >= 0) { head.Append((char)b); if (b == 10 && head.Length > 3 && head.ToString(head.Length - 4, 4) == "\r\n\r\n") break; }
                    var lines = head.ToString().Split(new[] { "\r\n" }, StringSplitOptions.None); if (lines[0].Length == 0) return; var path = lines[0].Split(' ')[1];
                    var cl = lines.FirstOrDefault(x => x.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)); long left = cl == null ? 0 : long.Parse(cl.Substring(15).Trim());
                    var buf = new byte[65536];
                    while (left > 0) { int n = s.Read(buf, 0, (int)Math.Min(buf.Length, left)); if (n <= 0) return; left -= n; lock (got) got[path] = Got(path) + n; if (cl.Length > 21) Thread.Sleep(n * 1000 / (1024 * 1024)); }
                    lock (got) done[path] = Done(path) + 1;
                    var type = path.EndsWith(".js") ? "text/javascript" : "text/html"; var body = Encoding.UTF8.GetBytes(Page(path) ?? "ok");
                    var h = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: " + type + "\r\nContent-Length: " + body.Length + "\r\nCache-Control: no-store\r\nAccess-Control-Allow-Origin: *\r\nConnection: close\r\n\r\n");
                    s.Write(h, 0, h.Length); s.Write(body, 0, body.Length); s.Flush();
                }
            }
            catch { }
        }
    }

    public static class Integration137
    {
        static readonly JavaScriptSerializer js = new JavaScriptSerializer(); static int pass, fail;
        static void Ok(bool c, string what) { if (c) pass++; else fail++; Console.WriteLine((c ? "ok   " : "FAIL ") + what); }
        static string Cmd(string line, int ms = 20000) { return Family.Send("Browser", line, ms); }
        static List<Dictionary<string, object>> Tabs() { var v = Cmd("test-tabs"); return v == null || !v.StartsWith("ok ") ? new List<Dictionary<string, object>>() : js.Deserialize<List<Dictionary<string, object>>>(v.Substring(3)); }
        static bool Wait(Func<bool> f, int ms) { var sw = Stopwatch.StartNew(); while (sw.ElapsedMilliseconds < ms) { if (f()) return true; Thread.Sleep(200); } return f(); }

        const string Chunks = "async function go(p,n,mb){const b=new Blob([new Uint8Array(mb*1048576)]);for(let i=0;i<n;i++){await fetch(p,{method:'POST',body:b});await new Promise(r=>setTimeout(r,500));}}";
        public static int Main(string exe, string dir, bool old)
        {
            exe = Path.GetFullPath(exe); var run = Path.Combine(dir, "run137" + Path.GetFileName(dir)); if (Directory.Exists(run)) Directory.Delete(run, true); Directory.CreateDirectory(run);
            Environment.SetEnvironmentVariable("HALLOW_BROWSER_TESTDIR", run); var game = Path.Combine(run, "game.txt"); File.WriteAllText(game, "");
            var srv = new UploadServer(); var t0 = DateTime.Now; Process br = null;
            srv.Page = p =>
            {
                if (p == "/w.js") return Chunks + "setTimeout(()=>go('/up-worker',8,2),300);";
                if (p == "/page") return "<title>page</title><script>" + Chunks + "go('/up-page',8,2)</script>";
                if (p == "/worker") return "<title>worker</title><script>new Worker('/w.js')</script>";
                if (p == "/k.js") return "setTimeout(()=>fetch('/up-killed',{method:'POST',body:new Blob([new Uint8Array(90*1048576)])}),300)";
                if (p == "/killed") return "<title>killed</title><script>var w=new Worker('/k.js');setTimeout(()=>w.terminate(),9000)</script>";   // stopped halfway
                if (p == "/framed") return "<title>framed</title><iframe src='http://localhost:" + srv.Port + "/inner'></iframe>";   // another site's frame: its own process
                if (p == "/inner") return "<script>" + Chunks + "setTimeout(()=>go('/up-frame',8,2),300)</script>";
                if (p == "/one") return "<title>one</title><script>var x=new XMLHttpRequest();x.open('PUT','/up-one');x.send(new Blob([new Uint8Array(22*1048576)]))</script>";
                if (p == "/small") return "<title>small</title><script>setInterval(()=>fetch('/ping',{method:'POST',body:'hello'}),500)</script>";
                return p == "/idle" || p == "/first" || p == "/listed" ? "<title>x</title>hi" : null;
            };
            srv.Start(); var U = "http://127.0.0.1:" + srv.Port;
            try
            {
                var psi = new ProcessStartInfo(exe, U + "/first") { UseShellExecute = false };
                psi.EnvironmentVariables["HALLOW_BROWSER_TESTDIR"] = run; psi.EnvironmentVariables["HALLOW_BROWSER_OFFSCREEN"] = "1"; psi.EnvironmentVariables["HALLOW_BROWSER_FAKEGAME"] = game;
                br = Process.Start(psi);
                Ok(Wait(() => (Cmd("ping", 2000) ?? "").StartsWith("ok"), 30000), "the browser starts"); Wait(() => Tabs().Count > 0 && (bool)Tabs()[0]["ready"], 20000);
                if (!old) Ok(Cmd("test-awake http://localhost:" + srv.Port + " 1") == "ok localhost", "localhost goes on the never-sleep list");
                foreach (var p in new[] { "/idle", "/small", "/page", "/worker", "/one", "/framed", "/killed" }) Cmd("test-new " + U + p);
                Cmd("test-new http://localhost:" + srv.Port + "/listed"); Cmd("test-new " + U + "/first");
                Ok(Wait(() => srv.Got("/up-page") > 0 && srv.Got("/up-worker") > 0 && srv.Got("/up-one") > 0 && srv.Got("/up-frame") > 0 && srv.Done("/ping") > 1, 20000), "four uploads are under way in background tabs");
                Func<string, Dictionary<string, object>> T = p => Tabs().First(x => ((string)x["url"]).EndsWith(p)); Func<string, bool> asleep = p => (bool)T(p)["asleep"];
                if (!old) Console.WriteLine("note uploading: " + Cmd("test-uploads 4"));
                File.WriteAllText(game, "Delta Force"); Cmd("test-tick"); Thread.Sleep(2500); Cmd("test-tick");
                foreach (var p in new[] { "/idle", "/small", "/page", "/worker", "/one", "/framed", "/listed" }) Console.WriteLine("note " + p + " asleep: " + asleep(p));
                Ok(asleep("/idle") && asleep("/small"), "a game starts: the idle tab and the one sending small messages sleep");
                if (old)
                {
                    Ok(asleep("/page") && asleep("/worker"), "before 1.37: tabs that upload in pieces are put to sleep too"); Thread.Sleep(4000);
                    long a = srv.Done("/up-page"), b = srv.Done("/up-worker"); Thread.Sleep(9000);
                    Ok(srv.Done("/up-page") == a && a < 8 && srv.Done("/up-worker") == b && b < 8, "before 1.37: those uploads stop (" + a + " and " + b + " of 8 pieces, then nothing for 9 s)");
                }
                else
                {
                    Ok(!asleep("/page") && !asleep("/worker") && !asleep("/one") && !asleep("/framed"), "the tabs that are uploading stay awake (page, worker, one big file, a frame of another site)");
                    Ok(!asleep("/listed"), "a site on the never-sleep list stays awake");
                    int i = Tabs().FindIndex(x => ((string)x["url"]).EndsWith("/one")); Cmd("test-discard " + i); Ok(!(bool)T("/one")["discarded"], "an uploading tab can't be unloaded either");
                    Ok(Wait(() => { Cmd("test-tick"); return srv.Done("/up-page") == 8 && srv.Done("/up-worker") == 8 && srv.Done("/up-frame") == 8 && srv.Done("/up-one") == 1; }, 45000), "every upload finishes in full (" + srv.Done("/up-page") + ", " + srv.Done("/up-worker") + " pieces, " + srv.Done("/up-one") + " file)");
                    Ok(srv.Got("/up-one") == 22L * 1048576 && srv.Got("/up-page") == 16L * 1048576, "no byte is missing");
                    Ok(Wait(() => { Cmd("test-tick"); return asleep("/page") && asleep("/worker") && asleep("/one") && asleep("/framed"); }, 15000), "a moment after they're done, those tabs sleep");
                    Ok(Wait(() => { Cmd("test-tick"); return asleep("/killed"); }, 15000), "an upload whose worker was stopped halfway doesn't keep its tab awake");
                    foreach (var p in new[] { "/page", "/worker", "/one", "/framed", "/killed" }) if (!asleep(p)) Console.WriteLine("note still awake: " + p + ", uploading " + Cmd("test-uploads 4") + ", on its way " + Cmd("test-uploads-open"));
                    Ok(!asleep("/listed"), "the never-sleep site is still awake");
                    Cmd("test-awake localhost 0"); Ok(Wait(() => { Cmd("test-tick"); return asleep("/listed"); }, 8000), "taken off the list, it sleeps");
                }
            }
            catch (Exception e) { Ok(false, "exception: " + e); }
            finally
            {
                try { if (br != null && !br.HasExited) { Cmd("quit", 3000); if (!br.WaitForExit(8000)) br.Kill(); } } catch { }
                srv.Stop(); foreach (var p in Process.GetProcessesByName("HallowBrowser")) try { if (string.Equals(p.MainModule.FileName, exe, StringComparison.OrdinalIgnoreCase) && p.StartTime >= t0) p.Kill(); } catch { }
            }
            Console.WriteLine(fail == 0 ? "ALL " + pass + " PASSED" : fail + " FAILED (" + pass + " passed)"); return fail == 0 ? 0 : 1;
        }
    }
}
