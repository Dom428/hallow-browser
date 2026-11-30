// A stand-in Hallow Keys for tests: the same pipe protocol as Keys' native host ("<secret> <json>" in, one JSON line out) on the
// TEST pipe (HallowKeys.Native.<user>.browsertest) with ONE made-up login. It never touches the real Keys, its vault or its pipe.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace HallowBrowser.Tests
{
    public class FakeKeys
    {
        public string Secret = Guid.NewGuid().ToString("N").ToUpperInvariant();
        public bool Locked;
        public readonly List<string> Log = new List<string>();   // request types and urls only
        public string SavedUrl = "http://127.0.0.1:5555";
        public const string User = "tester", Pass = "fake-PW-123";
        // 1.5: what the browser asked Keys to save (made-up test logins only; kept in this test process's memory)
        public readonly List<Tuple<string, string, string>> Saved = new List<Tuple<string, string, string>>();
        // 1.27: answer Hallow Keys 2.23's new requests (generate, prefs, learn as you go) - off = an older Keys ("Not a web page" / unknown)
        public bool New223; public string GenAnswer = "Made-up-Keys-Generated-PW-127"; public Dictionary<string, object> NoSite;
        volatile bool stop; Thread th;
        static readonly JavaScriptSerializer js = new JavaScriptSerializer();

        public void WriteSecret() { Directory.CreateDirectory(Path.GetDirectoryName(KeysLink.SecretFile)); File.WriteAllText(KeysLink.SecretFile, Secret); }
        public void Start()
        {
            if (!KeysLink.PipeName.EndsWith(".browsertest")) throw new Exception("not a test pipe");
            WriteSecret();
            th = new Thread(Loop) { IsBackground = true }; th.Start();
            for (int i = 0; i < 50 && !KeysLink.Running(); i++) Thread.Sleep(20);
        }
        public void Stop() { stop = true; try { using (var c = new NamedPipeClientStream(".", KeysLink.PipeName)) c.Connect(100); } catch { } }
        void Loop()
        {
            while (!stop)
            {
                try
                {
                    using (var p = new NamedPipeServerStream(KeysLink.PipeName, PipeDirection.InOut, 4, PipeTransmissionMode.Byte))
                    {
                        p.WaitForConnection(); if (stop) return;
                        var r = new StreamReader(p, new UTF8Encoding(false)); var line = r.ReadLine() ?? "";
                        var sp = line.IndexOf(' ');
                        string reply;
                        if (sp < 0 || line.Substring(0, sp) != Secret) reply = "{\"ok\":false,\"msg\":\"not allowed\"}";
                        else reply = Answer(js.Deserialize<Dictionary<string, object>>(line.Substring(sp + 1)));
                        var b = Encoding.UTF8.GetBytes(reply + "\n"); p.Write(b, 0, b.Length); p.Flush();
                        try { p.WaitForPipeDrain(); } catch { }
                    }
                }
                catch { Thread.Sleep(50); }
            }
        }
        string Answer(Dictionary<string, object> m)
        {
            var type = m.ContainsKey("type") ? m["type"] as string : ""; var url = m.ContainsKey("url") ? m["url"] as string : "";
            lock (Log) Log.Add(type + " " + url);
            if (type == "status") return js.Serialize(new Dictionary<string, object> { { "ok", true }, { "running", true }, { "locked", Locked } });
            // 1.27: Hallow Keys 2.23's "prefs" (answered locked or not) and "generate" (unlocked only) - only when the test says it's a 2.23
            if (New223 && type == "prefs") return js.Serialize(new Dictionary<string, object> { { "ok", true }, { "running", true }, { "locked", Locked }, { "logins", true }, { "totp", true }, { "cards", false }, { "contacts", false }, { "instantLogin", false }, { "saveNew", true }, { "saveUpdate", false } });
            if (Locked) return "{\"ok\":false,\"running\":true,\"locked\":true,\"msg\":\"Hallow Keys is locked\"}";
            if (New223 && type == "generate") return js.Serialize(new Dictionary<string, object> { { "ok", true }, { "password", GenAnswer } });
            if (New223 && type == "add-website") { lock (Log) Log.Add("add-website " + (m.ContainsKey("action") ? m["action"] : "") + " top=" + (m.ContainsKey("top") ? m["top"] : "")); return js.Serialize(new Dictionary<string, object> { { "ok", true }, { "state", "added" }, { "id", "t9" }, { "title", "Made-up forum" }, { "site", "learn.example" }, { "url", "https://learn.example" } }); }
            bool match = KeysDomain.Matches(SavedUrl, url);
            if (type == "match")
            {
                var mr = new Dictionary<string, object> { { "ok", true }, { "items", match ? new object[] { new Dictionary<string, object> { { "id", "t1" }, { "title", "Test login" }, { "username", User }, { "totp", false } } } : new object[0] } };
                if (New223 && NoSite != null && m.ContainsKey("learn") && m["learn"] is bool && (bool)m["learn"]) mr["nosite"] = NoSite;
                return js.Serialize(mr);
            }
            if (type == "fill")
            {
                if (!match || (m.ContainsKey("id") ? m["id"] as string : "") != "t1") return "{\"ok\":false,\"msg\":\"That login isn't for this site\"}";
                return js.Serialize(new Dictionary<string, object> { { "ok", true }, { "username", User }, { "password", Pass }, { "totp", null } });
            }
            if (type == "save-check" || type == "save")
            {
                var user = m.ContainsKey("username") ? m["username"] as string ?? "" : ""; var pw = m.ContainsKey("password") ? m["password"] as string ?? "" : "";
                if (pw.Length == 0) return "{\"ok\":false}";
                string state; lock (Saved) { var same = Saved.FirstOrDefault(x => KeysDomain.Matches(x.Item1, url) && x.Item2 == user); state = same == null ? (match && user == User ? (pw == Pass ? "same" : "update") : "new") : same.Item3 == pw ? "same" : "update"; }
                if (type == "save" && state != "same") lock (Saved) { Saved.RemoveAll(x => KeysDomain.Matches(x.Item1, url) && x.Item2 == user); var u = new Uri(url); Saved.Add(Tuple.Create(u.Scheme + "://" + u.Authority, user, pw)); }
                return js.Serialize(new Dictionary<string, object> { { "ok", true }, { "state", state } });
            }
            return "{\"ok\":false,\"msg\":\"Unknown request\"}";
        }
        public int Count(string type) { lock (Log) return Log.Count(l => l.StartsWith(type + " ")); }
    }
}
