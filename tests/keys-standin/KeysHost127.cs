// A stand-in Hallow Keys for Hallow Browser 1.27's tests (Keys' generator, Keys' switches, learn as you go): Hallow Keys 2.23's OWN
// NativeServer (the pipe the extension's host and Hallow Browser talk to, with "generate", "prefs" and "add-website") with a MADE-UP vault in
// the test folder (HALLOW_KEYS_TESTDIR - never the real %APPDATA%\HallowKeys; Keys' own guard refuses anything else). No window. Its
// Autofill and autosave switches and generator settings are a made-up settings object the test turns on and off.
// Logins: HK127_SHOP (one login with a website), and logins WITHOUT a website: titled "learn.test" / "learn2.test" / "learn3.test" /
// "learn5.test" (Keys guesses the site from the title), "Old Forum", "Old Club", "Moved Login", "Framed Login" (only their passwords say
// where they're used) and "realbank.example" (its title says another site: a look-alike page never gets it).
// stdin: set <logins|totp|cards|contacts|instant|saveNew|saveUpdate|learn|words> <on|off> | lock | unlock | urls <title> | hints | genhist |
// gens | count | log | quit.  stdout: "ready <pipe>", then one JSON line per command.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using HallowKeys;

static class KeysHost127
{
    static int Main()
    {
        var dir = Environment.GetEnvironmentVariable("HALLOW_KEYS_TESTDIR");
        if (string.IsNullOrEmpty(dir) || KeysSettings.TestDir == null || !KeysSettings.Dir.StartsWith(dir, StringComparison.OrdinalIgnoreCase)) { Console.WriteLine("no test folder"); return 2; }
        if (KeysSettings.Dir.IndexOf(@"\AppData\Roaming\", StringComparison.OrdinalIgnoreCase) >= 0) { Console.WriteLine("refusing a real data folder"); return 2; }
        var vp = Path.Combine(dir, "k127vault", "vault.hkvault"); Directory.CreateDirectory(Path.GetDirectoryName(vp));
        foreach (var x in new[] { vp, vp + ".bak" }) if (File.Exists(x)) File.Delete(x);
        string code; var v = Vault.Create(vp, Encoding.UTF8.GetBytes("made-up test master password 127"), out code);
        var shop = Environment.GetEnvironmentVariable("HK127_SHOP") ?? "https://shop.test";
        var login = new Item { Type = "login", Title = "Test Shop", Username = "shopper", Password = "made-up-shop-PW-127" }; login.Urls.Add(shop);
        Func<string, string, string, Item> bare = (title, user, pw) => new Item { Type = "login", Title = title, Username = user, Password = pw };   // no website
        v.Data.Items.AddRange(new[] { login,
            bare("learn.test", "learner1", "made-up-learn1-PW-127"), bare("learn2.test", "learner2", "made-up-learn2-PW-127"), bare("learn3.test", "learner3", "made-up-learn3-PW-127"),
            bare("learn5.test", "learner5", "made-up-learn5-PW-127"), bare("Old Forum", "forum.player", "made-up-forum-PW-127"), bare("Old Club", "club.player", "made-up-club-PW-127"),
            bare("Moved Login", "moved.player", "made-up-moved-PW-127"), bare("Framed Login", "framed.player", "made-up-framed-PW-127"), bare("realbank.example", "bank.player", "made-up-bank-PW-127") });
        var prefs = new KeysSettings();
        Vault cur = v; var log = new List<string>(); var gate = new object();
        var ns = new NativeServer(fn => { lock (gate) return fn(); }, () => cur, () => { lock (log) log.Add("open asked"); }, s => { lock (log) log.Add("saved: " + s); });
        ns.Log = s => { lock (log) log.Add(s); }; ns.Prefs = () => prefs;
        ns.Start();
        Console.WriteLine("ready " + NativeHost.PipeName); Console.Out.Flush();
        var js = new JavaScriptSerializer();
        string line;
        while ((line = Console.ReadLine()) != null)
        {
            line = line.Trim().TrimStart('﻿').Trim();   // the first line may start with a UTF-8 BOM from the test's writer
            if (line == "quit") break;
            var res = new Dictionary<string, object>();
            lock (gate)
            {
                if (line == "lock") cur = null;
                if (line == "unlock") cur = v;
                if (line.StartsWith("set "))
                {
                    var a = line.Split(' '); var on = a.Length > 2 && a[2] == "on";
                    switch (a.Length > 1 ? a[1] : "")
                    {
                        case "logins": prefs.FillLogins = on; break; case "totp": prefs.FillTotp = on; break; case "cards": prefs.FillCards = on; break;
                        case "contacts": prefs.FillContacts = on; break; case "instant": prefs.InstantLogin = on; break;
                        case "saveNew": prefs.SaveNew = on; break; case "saveUpdate": prefs.SaveUpdate = on; break;
                        case "learn": prefs.LearnSites = on; break; case "words": prefs.GenWords = on; break;
                    }
                }
                if (line.StartsWith("urls "))   // a login's websites (made-up test addresses only)
                {
                    var it = v.Data.Items.FirstOrDefault(i => i.Title == line.Substring(5));
                    res["urls"] = it == null ? null : it.Urls.Where(u => u.Trim().Length > 0).ToList();
                }
                if (line == "hints") res["hints"] = prefs.HintsOff.Count(h => h.StartsWith("site:"));   // "Never for this login" (counts only)
                if (line == "genhist") res["saved"] = (v.Data.GenHistory ?? new List<GenEntry>()).Count(e => e.Used.Contains("saved from"));   // generated passwords that went into a login (counts only)
                if (line == "gens") res["waiting"] = NativeServer.GeneratedWaiting;
                if (line == "count") res["logins"] = v.Data.Items.Count(i => i.Type == "login" && i.Deleted == null);
                res["locked"] = cur == null;
                lock (log) { if (line == "log") res["log"] = log.ToList(); }
            }
            Console.WriteLine(js.Serialize(res)); Console.Out.Flush();
        }
        ns.Stop();
        return 0;
    }
}
