// Hallow Browser 1.28 - integration test "v128": the real browser off-screen in its test mode (its own test folder, profile and ".test-"
// pipes) with a local test page on 127.0.0.1 and a stand-in Hallow Remote pipe in this process (it records what the browser sends;
// the real Hallow Remote, its phone app and any phone are never used):
//  - "open-url" from Hallow Remote: http / https open in a new tab; file:, javascript:, data:, a user name in the address... are refused
//  - Send to phone: the tab's menu and More tools offer it on web pages only; it sends "phone-link {url,title}" to Remote and says what
//    Remote answered (sent, Remote not running, an older Remote, Remote's own reason)
//  - the new tab and settings file: export, import (only known keys, the usual checks), undo; folder sync off by default, then newest
//    wins against a made-up "other PC" file in a temp folder
//   BrowserTests.exe --integration <HallowBrowser.exe> <work folder> v128
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace HallowBrowser.Tests
{
    public static class Integration128
    {
        static readonly JavaScriptSerializer js = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 };
        static int pass, fail;
        static void Ok(bool c, string what) { if (c) pass++; else fail++; Console.WriteLine((c ? "ok   " : "FAIL ") + what); }
        static void Info(string what) { Console.WriteLine("INFO " + what); }
        static string Cmd(string line, int ms = 45000) { return Family.Send("Browser", line, ms); }
        static string Val(string reply) { return reply != null && reply.StartsWith("ok ") ? reply.Substring(3) : null; }
        static T Wait<T>(Func<T> f, Func<T, bool> good, int ms) { var sw = Stopwatch.StartNew(); T v = f(); while (!good(v) && sw.ElapsedMilliseconds < ms) { Thread.Sleep(200); v = f(); } return v; }
        static List<Dictionary<string, object>> Tabs() { var v = Val(Cmd("test-tabs")); try { return v == null ? new List<Dictionary<string, object>>() : js.Deserialize<List<Dictionary<string, object>>>(v); } catch { return new List<Dictionary<string, object>>(); } }
        static Dictionary<string, object> J(string reply) { try { return js.Deserialize<Dictionary<string, object>>(Val(reply) ?? "{}"); } catch { return new Dictionary<string, object>(); } }
        static Dictionary<string, object> St() { return J(Cmd("test-p8-state")); }
        static string S(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o != null ? o.ToString() : ""; }
        static int I(Dictionary<string, object> d, string k) { int n; return int.TryParse(S(d, k), out n) ? n : -99; }
        static List<string> L(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o is System.Collections.ArrayList ? ((System.Collections.ArrayList)o).Cast<object>().Select(x => x == null ? "" : x.ToString()).ToList() : new List<string>(); }

        // ---- the stand-in Hallow Remote pipe: records each line, answers with what the test says
        static volatile string remoteAnswer = "ok {\"phones\":1}";
        static volatile bool remoteStop;
        static readonly List<string> remoteGot = new List<string>();
        static List<Thread> remoteThreads = new List<Thread>();
        static void StartRemote()
        {
            remoteStop = false;
            var name = Family.PipeName("Remote");
            for (int k = 0; k < 3; k++)
            {
                var th = new Thread(() =>
                {
                    while (!remoteStop)
                    {
                        try
                        {
                            using (var p = new NamedPipeServerStream(name, PipeDirection.InOut, 8, PipeTransmissionMode.Byte, PipeOptions.Asynchronous))
                            {
                                var ar = p.BeginWaitForConnection(null, null);
                                while (!ar.AsyncWaitHandle.WaitOne(100)) if (remoteStop) return;
                                p.EndWaitForConnection(ar);
                                var line = new StreamReader(p, new UTF8Encoding(false)).ReadLine() ?? "";
                                lock (remoteGot) remoteGot.Add(line);
                                var b = new UTF8Encoding(false).GetBytes(remoteAnswer + "\n"); p.Write(b, 0, b.Length); p.Flush();
                                try { p.WaitForPipeDrain(); } catch { }
                            }
                        }
                        catch { Thread.Sleep(50); }
                    }
                }) { IsBackground = true };
                remoteThreads.Add(th); th.Start();
            }
            Thread.Sleep(200);
        }
        static void StopRemote() { remoteStop = true; foreach (var t in remoteThreads) t.Join(3000); remoteThreads.Clear(); Thread.Sleep(300); }

        public static int Main(string exe, string dir)
        {
            exe = Path.GetFullPath(exe);
            var run = Path.Combine(dir, "run"); Directory.CreateDirectory(run);
            Environment.SetEnvironmentVariable("HALLOW_BROWSER_TESTDIR", run);
            try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
            var site = new TinyServer();
            site.Route = (path, h) =>
            {
                if (path.StartsWith("/page")) return Tuple.Create("text/html", "<!doctype html><title>A made-up guide</title><h1>Made-up page</h1>", "");
                return null;
            };
            site.Start();
            var P = site.Port; Func<string, string> U = p => "http://127.0.0.1:" + P + p;
            Process br = null;
            try
            {
                StartRemote();
                var psi = new ProcessStartInfo(exe, "") { UseShellExecute = false };
                psi.EnvironmentVariables["HALLOW_BROWSER_TESTDIR"] = run;
                psi.EnvironmentVariables["HALLOW_BROWSER_OFFSCREEN"] = "1";
                br = Process.Start(psi); try { br.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
                var ping = Wait(() => Cmd("ping", 2000), r => r != null && r.StartsWith("ok"), 25000);
                Ok(ping != null && ping.Contains("\"version\":\"" + Program.Version + "\""), "browser answers ping: " + ping);
                Wait(Tabs, t => t.Count >= 1 && (bool)t[0]["ready"], 30000); Thread.Sleep(800);

                // ================= open-url (from Hallow Remote: a page shared on the phone)
                var n0 = Tabs().Count;
                var r1 = Cmd("open-url " + U("/page.html?from=phone"));
                Ok(r1 == "ok", "open-url with an http address: ok (" + r1 + ")");
                var t1 = Wait(Tabs, t => t.Count == n0 + 1 && (bool)t[t.Count - 1]["ready"], 15000);
                Ok(t1.Count == n0 + 1 && S(t1[t1.Count - 1], "url") == U("/page.html?from=phone"), "...a new tab with that page: " + (t1.Count > 0 ? S(t1[t1.Count - 1], "url") : "-"));
                Ok(I(St(), "active") == t1.Count - 1 && I(St(), "opened") == 1, "...and it's the tab in front (counted once)");
                foreach (var bad in new[] { "javascript:alert(1)", "file:///C:/Windows/win.ini", "data:text/html,hi", "https://user:pw@example.com/", "chrome://settings", "hallow://settings", "about:blank", "ftp://example.com/", "" })
                {
                    var r = Cmd("open-url " + bad);
                    Ok(r != null && r.StartsWith("error only http and https"), "open-url refuses " + (bad.Length == 0 ? "(nothing)" : bad.Split(':')[0] + ":") + " - " + r);
                }
                Thread.Sleep(500);
                Ok(Tabs().Count == n0 + 1, "...and no tab was opened for any of them");
                Ok(Cmd("open " + U("/page.html?old=1")) == "ok", "the old \"open\" command still works");
                Wait(Tabs, t => t.Count == n0 + 2, 10000);

                // ================= Send to phone
                Cmd("test-activate " + (n0)); Thread.Sleep(400);
                var rows = J(Cmd("test-p8-rows"));
                Ok(L(rows, "tab").Contains("Send to phone") && L(rows, "more").Contains("Send to phone"), "a web page: Send to phone in the tab's menu and in More tools: " + string.Join(" | ", L(rows, "tab")));
                lock (remoteGot) remoteGot.Clear();
                var s1 = Val(Cmd("test-p8-send"));
                Ok(s1 == "ok", "Send to phone: sent (" + s1 + ")");
                string line; lock (remoteGot) line = remoteGot.LastOrDefault() ?? "";
                var sent = line.StartsWith("phone-link ") ? js.Deserialize<Dictionary<string, object>>(line.Substring(11)) : new Dictionary<string, object>();
                Ok(S(sent, "url") == U("/page.html?from=phone") && S(sent, "title") == "A made-up guide", "...Hallow Remote got phone-link with the page's address and title: " + line);
                Ok(St()["toast"].ToString().StartsWith("Sent to your phone"), "...and says so: " + S(St(), "toast"));
                remoteAnswer = "error Notices on the phone are off in Hallow Remote (Phone app)";
                var s2 = Val(Cmd("test-p8-send"));
                Ok(s2.StartsWith("error Notices on the phone are off") && S(St(), "toast").StartsWith("Notices on the phone are off"), "Remote's own reason is shown: " + S(St(), "toast"));
                remoteAnswer = "error unknown command";
                var s3 = Val(Cmd("test-p8-send"));
                Ok(s3.Contains("1.28"), "an older Hallow Remote: update to 1.28 - " + S(St(), "toast"));
                remoteAnswer = "ok {\"phones\":1}";
                StopRemote();
                var s4 = Val(Cmd("test-p8-send"));
                Ok(s4.Contains("isn't running"), "Hallow Remote not running: says so - " + S(St(), "toast"));
                StartRemote();
                int ntIdx; int.TryParse(Val(Cmd("test-new " + Omni.NewTabUrl)) ?? "-1", out ntIdx); Thread.Sleep(800);
                Cmd("test-activate " + ntIdx); Thread.Sleep(300);
                Info("active: " + S(St(), "active") + " of " + S(St(), "tabs") + " - the new tab is " + ntIdx);
                var rows2 = J(Cmd("test-p8-rows"));
                Ok(!L(rows2, "tab").Contains("Send to phone") && !L(rows2, "more").Contains("Send to phone"), "the new tab page: no Send to phone row");
                lock (remoteGot) remoteGot.Clear();
                var s5 = Val(Cmd("test-p8-send"));
                lock (remoteGot) Ok(s5 == "not-web" && remoteGot.Count == 0, "Send to phone on a page that isn't on the web sends nothing (" + s5 + ")");
                Ok(I(St(), "sent") == 1, "one page was sent in all");
                // status.json and the test folder: never an address or a title
                Thread.Sleep(1500);
                var status = Val(Cmd("status")) ?? "";
                Ok(status.Length > 0 && !status.Contains("127.0.0.1:" + P) && !status.Contains("made-up guide"), "status: no address or title");

                // ================= the new tab and settings file
                var exp = Path.Combine(dir, "export.hbprefs");
                Cmd("test-p8-set NtClockFormat 24"); Cmd("test-p8-set NtRows 2"); Cmd("test-p8-set Search brave"); Cmd("test-p8-set UiScale 150");
                Ok(Cmd("test-p8-export " + exp) == "ok" && File.Exists(exp), "Export writes the file");
                var text = File.ReadAllText(exp); var doc = js.Deserialize<Dictionary<string, object>>(text);
                var ntd = (Dictionary<string, object>)doc["newtab"]; var prd = (Dictionary<string, object>)doc["prefs"];
                Ok(S(doc, "app") == "Hallow Browser" && S(doc, "kind") == "settings" && S(ntd, "NtClockFormat") == "24" && S(ntd, "NtRows") == "2" && S(prd, "Search") == "brave", "...with the new tab layout and preferences");
                Ok(!text.Contains("UiScale") && !text.Contains("Password") && !text.Contains("SyncFolder") && !text.Contains("127.0.0.1:" + P), "...and nothing per-PC, secret or from history");
                // another PC's file: different values, plus keys that must never be read
                ntd["NtClockFormat"] = "12"; ntd["NtRows"] = 3; prd["Search"] = "bing"; prd["VerticalTabs"] = true; prd["SyncFolder"] = @"C:\evil"; prd["AiKey"] = "sk-made-up"; ntd["NtBgImage"] = "bg/user-1.jpg";
                var imp = Path.Combine(dir, "other-pc.hbprefs"); File.WriteAllText(imp, js.Serialize(doc));
                var ir = Cmd("test-p8-import " + imp);
                var st = St();
                Ok(ir != null && ir.StartsWith("ok ") && S(st, "NtClockFormat") == "12" && I(st, "NtRows") == 3 && S(st, "Search") == "bing" && S(st, "VerticalTabs") == "True", "Import: the file's values are in (" + ir + ")");
                Ok(S(st, "SyncFolder") == "" && I(st, "UiScale") == 150, "...keys it must not carry were ignored (sync folder, UI scale)");
                Ok(File.Exists(Path.Combine(run, "Default", "prefs-before-import.hbprefs")) || Directory.GetFiles(run, "prefs-before-import.hbprefs", SearchOption.AllDirectories).Length == 1, "...what you had is kept for Undo");
                Ok(Cmd("test-p8-undo") == "ok", "Undo last import...");
                st = St();
                Ok(S(st, "NtClockFormat") == "24" && I(st, "NtRows") == 2 && S(st, "Search") == "brave" && S(st, "VerticalTabs") == "False", "...puts back what you had");
                Ok((Cmd("test-p8-undo") ?? "").Contains("no import to undo"), "...once");
                File.WriteAllText(imp, "{\"app\":\"Hallow Keys\"}");
                Ok((Cmd("test-p8-import " + imp) ?? "").Contains("isn't a Hallow Browser settings file") && S(St(), "Search") == "brave", "a file that isn't ours changes nothing");

                // ================= folder sync: off by default, then newest wins
                Ok(S(St(), "syncOn") == "False" && Val(Cmd("test-p8-syncnow")) == "off", "folder sync is off by default (and does nothing)");
                var cloud = Path.Combine(dir, "OneDrive-made-up", "Hallow"); Directory.CreateDirectory(cloud);
                var cf = Path.Combine(cloud, PrefsFile.FileName);
                Cmd("test-p8-sync on " + cloud); Thread.Sleep(1500);
                var w1 = Wait(() => File.Exists(cf), x => x, 8000);
                if (!w1) Info("sync note: " + S(St(), "note") + " / syncs " + S(St(), "syncs") + " / on " + S(St(), "syncOn") + " / " + S(St(), "syncFolder"));
                Ok(w1, "turned on with an empty folder: this PC writes the file");
                var cdoc = js.Deserialize<Dictionary<string, object>>(File.ReadAllText(cf));
                Ok(S((Dictionary<string, object>)cdoc["prefs"], "Search") == "brave" && Convert.ToInt64(cdoc["changed"]) > 1, "...with its values and when they changed");
                Ok(Val(Cmd("test-p8-syncnow")) == "same", "nothing changed: nothing to do");
                // "another PC" writes a newer file
                var other = js.Deserialize<Dictionary<string, object>>(File.ReadAllText(cf));
                ((Dictionary<string, object>)other["newtab"])["NtRows"] = 1; ((Dictionary<string, object>)other["prefs"])["Search"] = "duckduckgo";
                other["changed"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + 60000; other["pc"] = "OTHER-PC";
                File.WriteAllText(cf, js.Serialize(other));
                Ok(Val(Cmd("test-p8-syncnow")) == "take" && I(St(), "NtRows") == 1 && S(St(), "Search") == "duckduckgo", "a newer file from another PC is taken: " + S(St(), "note"));
                Ok(Val(Cmd("test-p8-syncnow")) == "same", "...then up to date");
                // a change here afterwards wins
                Thread.Sleep(50); Cmd("test-p8-set NtRows 2");
                Ok(Val(Cmd("test-p8-syncnow")) == "write", "a change on this PC afterwards: written");
                var after = js.Deserialize<Dictionary<string, object>>(File.ReadAllText(cf));
                Ok(S((Dictionary<string, object>)after["newtab"], "NtRows") == "2" && Convert.ToInt64(after["changed"]) > Convert.ToInt64(other["changed"]), "...the folder now has this PC's newer change");
                // an older file with other values doesn't win
                var old = js.Deserialize<Dictionary<string, object>>(File.ReadAllText(cf));
                ((Dictionary<string, object>)old["newtab"])["NtRows"] = 3; old["changed"] = 1000; File.WriteAllText(cf, js.Serialize(old));
                Ok(Val(Cmd("test-p8-syncnow")) == "write" && I(St(), "NtRows") == 2, "an older file in the folder: this PC's newer one replaces it");
                File.WriteAllText(cf, "{ not ours");
                Ok(Val(Cmd("test-p8-syncnow")) == "bad" && File.ReadAllText(cf) == "{ not ours", "a file that can't be read is left alone (and said so): " + S(St(), "note"));
                Cmd("test-p8-sync off");
                Ok(Val(Cmd("test-p8-syncnow")) == "off", "turned off: nothing more");
                // never an address or a title in status.json, settings.json or any log / crash report (history and the session keep them, as always)
                var leaks = Directory.GetFiles(run, "*", SearchOption.AllDirectories).Where(f => { var n = Path.GetFileName(f).ToLowerInvariant(); return f.IndexOf("EBWebView", StringComparison.OrdinalIgnoreCase) < 0 && (n == "status.json" || n == "settings.json" || n.EndsWith(".log") || n.EndsWith(".txt")); })   // the page engine's own folder is Chromium's
                    .Where(f => { string t; try { using (var fs = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var r = new StreamReader(fs)) t = r.ReadToEnd(); } catch { return false; } return t.Contains("made-up guide") || t.Contains("127.0.0.1:" + P + "/page"); }).ToList();
                Ok(leaks.Count == 0, "no page address or title in status.json, settings.json or any log: " + string.Join(", ", leaks.Select(Path.GetFileName)));
            }
            catch (Exception e) { Ok(false, "crashed: " + e); }
            finally
            {
                try { Cmd("quit", 3000); } catch { }
                if (br != null) { if (!br.WaitForExit(15000)) try { br.Kill(); } catch { } }
                StopRemote(); site.Stop();
            }
            Console.WriteLine("INTEGRATION v128: " + (fail == 0 ? "PASSED" : "FAILED") + " (" + pass + " ok, " + fail + " failed)");
            return fail == 0 ? 0 : 1;
        }
    }
}
