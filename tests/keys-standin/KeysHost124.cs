// A stand-in Hallow Keys for Hallow Browser 1.24's test "v124" (Scan QR code on this page): Hallow Keys' OWN NativeServer - including
// its own QR reader - with a MADE-UP vault in the test folder (HALLOW_KEYS_TESTDIR - never the real %APPDATA%\HallowKeys; Keys' own guard
// refuses anything else). No window. Its Autofill and autosave switches are a made-up settings object the test turns on and off.
// stdin: set <logins|totp> <on|off> | lock | unlock | item <title> | count | log | quit. stdout: "ready <pipe>", then one JSON line per command.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using HallowKeys;

static class KeysHost124
{
    static int Main()
    {
        var dir = Environment.GetEnvironmentVariable("HALLOW_KEYS_TESTDIR");
        if (string.IsNullOrEmpty(dir) || KeysSettings.TestDir == null || !KeysSettings.Dir.StartsWith(dir, StringComparison.OrdinalIgnoreCase)) { Console.WriteLine("no test folder"); return 2; }
        if (KeysSettings.Dir.IndexOf(@"\AppData\Roaming\", StringComparison.OrdinalIgnoreCase) >= 0) { Console.WriteLine("refusing a real data folder"); return 2; }
        var vp = Path.Combine(dir, "k124vault", "vault.hkvault"); Directory.CreateDirectory(Path.GetDirectoryName(vp));
        foreach (var x in new[] { vp, vp + ".bak" }) if (File.Exists(x)) File.Delete(x);
        string code; var v = Vault.Create(vp, Encoding.UTF8.GetBytes("made-up test master password 124"), out code);
        var site = Environment.GetEnvironmentVariable("HK124_SITE") ?? "https://zqsite.test";
        var a = new Item { Type = "login", Title = "ZQ Site", Username = "player.one@example.test", Password = "made-up-zq-PW-124" }; a.Urls.Add(site);
        var b = new Item { Type = "login", Title = "ZQ Site (work)", Username = "p.one@work.example.test", Password = "made-up-zq-work-124" }; b.Urls.Add(site);
        var o = new Item { Type = "login", Title = "Other", Username = "x@example.test", Password = "made-up-other" }; o.Urls.Add("https://other.test");
        v.Data.Items.AddRange(new[] { a, b, o });
        var prefs = new KeysSettings();
        Vault cur = v; var log = new List<string>(); var gate = new object(); int saves = 0;
        var ns = new NativeServer(fn => { lock (gate) return fn(); }, () => cur, () => { lock (log) log.Add("open asked"); }, s => { lock (log) { log.Add("saved: " + s); saves++; } });
        ns.Log = s => { lock (log) log.Add(s); }; ns.Prefs = () => prefs;
        ns.Start();
        Console.WriteLine("ready " + NativeHost.PipeName); Console.Out.Flush();
        var js = new JavaScriptSerializer();
        string line;
        while ((line = Console.ReadLine()) != null)
        {
            line = line.Trim(); while (line.Length > 0 && !char.IsLetter(line[0])) line = line.Substring(1);   // the first line may start with a byte order mark from the test's writer
            if (line == "quit") break;
            var res = new Dictionary<string, object>();
            lock (gate)
            {
                if (line == "lock") cur = null;
                if (line == "unlock") cur = v;
                if (line.StartsWith("set "))
                {
                    var p = line.Split(' '); var on = p.Length > 2 && p[2] == "on";
                    if (p.Length > 1 && p[1] == "logins") prefs.FillLogins = on; if (p.Length > 1 && p[1] == "totp") prefs.FillTotp = on;
                }
                if (line.StartsWith("item "))
                {
                    var it = v.Data.Items.FirstOrDefault(i => i.Title == line.Substring(5));
                    var spec = it == null ? null : Totp.Parse(it.Totp);
                    res["found"] = it != null; res["hasTotp"] = spec != null; res["code"] = spec == null ? "" : Totp.Code(spec, Totp.Now());
                    res["issuer"] = spec == null ? "" : spec.Issuer ?? ""; res["oldKeys"] = it == null ? 0 : it.Fields.Count(f => f.Kind == "totp" && f.Label.StartsWith("Old 2FA key"));
                    res["username"] = it == null ? "" : it.Username; res["urls"] = it == null ? "" : string.Join(" ", it.Urls);
                }
                if (line == "count") res["logins"] = v.Data.Items.Count(i => i.Type == "login");
                res["locked"] = cur == null; res["saves"] = saves;
                lock (log) { if (line == "log") res["log"] = log.ToList(); }
            }
            Console.WriteLine(js.Serialize(res)); Console.Out.Flush();
        }
        ns.Stop();
        return 0;
    }
}
