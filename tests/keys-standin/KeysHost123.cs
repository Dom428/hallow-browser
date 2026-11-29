// A stand-in Hallow Keys for Hallow Browser 1.23's tests (2FA codes, cards, contact info, Instant login): Hallow Keys' OWN NativeServer
// (the pipe the extension's host and Hallow Browser talk to) with a MADE-UP vault in the test folder (HALLOW_KEYS_TESTDIR - never the
// real %APPDATA%\HallowKeys; Keys' own guard refuses anything else). No window. Its Autofill and autosave switches are a made-up
// settings object the test turns on and off.
// stdin: set <logins|totp|cards|contacts|instant|instantAll> <on|off> | code | lock | unlock | log | quit. stdout: "ready <pipe>", then one JSON line per command.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using HallowKeys;

static class KeysHost123
{
    static int Main()
    {
        var dir = Environment.GetEnvironmentVariable("HALLOW_KEYS_TESTDIR");
        if (string.IsNullOrEmpty(dir) || KeysSettings.TestDir == null || !KeysSettings.Dir.StartsWith(dir, StringComparison.OrdinalIgnoreCase)) { Console.WriteLine("no test folder"); return 2; }
        if (KeysSettings.Dir.IndexOf(@"\AppData\Roaming\", StringComparison.OrdinalIgnoreCase) >= 0) { Console.WriteLine("refusing a real data folder"); return 2; }
        var vp = Path.Combine(dir, "k123vault", "vault.hkvault"); Directory.CreateDirectory(Path.GetDirectoryName(vp));
        foreach (var x in new[] { vp, vp + ".bak" }) if (File.Exists(x)) File.Delete(x);
        string code; var v = Vault.Create(vp, Encoding.UTF8.GetBytes("made-up test master password 123"), out code);
        var site = Environment.GetEnvironmentVariable("HK123_SITE") ?? "https://shop.test";
        var login = new Item { Type = "login", Title = "Test Shop", Username = "shopper@example.test", Password = "made-up-shop-PW-123", Totp = "JBSWY3DPEHPK3PXP", InstantLogin = true };
        login.Urls.Add(site);
        var plain = new Item { Type = "login", Title = "Test Shop (second account)", Username = "second@example.test", Password = "made-up-second-PW" }; plain.Urls.Add(site);
        var visa = new Item { Type = "card", Title = "Everyday Visa", CardHolder = "Alex Example", CardNumber = "4111 1111 1111 1111", Expiry = "08/2029", Cvc = "123" };
        var mc = new Item { Type = "card", Title = "Spare Mastercard", CardHolder = "Alex Example", CardNumber = "5555555555554444", Expiry = "11/2030" };
        var home = new Item { Type = "identity", Title = "Home", FullName = "Alex Example", Email = "alex@example.test", Phone = "+44 20 7946 0000", Address = "1 Test Street\nFlat 2", City = "Testville", PostCode = "TE1 1ST", Country = "United Kingdom" };
        v.Data.Items.AddRange(new[] { login, plain, visa, mc, home });
        var prefs = new KeysSettings { FillContacts = true };   // Keys' own default is contacts off; the test turns it off again to check "not allowed"
        Vault cur = v; var log = new List<string>(); var gate = new object();
        var ns = new NativeServer(fn => { lock (gate) return fn(); }, () => cur, () => { lock (log) log.Add("open asked"); }, s => { lock (log) log.Add("saved: " + s); });
        ns.Log = s => { lock (log) log.Add(s); }; ns.Prefs = () => prefs;
        ns.Start();
        Console.WriteLine("ready " + NativeHost.PipeName); Console.Out.Flush();
        var js = new JavaScriptSerializer();
        string line;
        while ((line = Console.ReadLine()) != null)
        {
            line = line.Trim().TrimStart('\uFEFF').Trim();   // the first line may start with a UTF-8 BOM from the test's writer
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
                        case "contacts": prefs.FillContacts = on; break; case "instant": prefs.InstantLogin = on; break; case "instantAll": prefs.InstantLoginAll = on; break;
                    }
                }
                if (line == "code") res["code"] = Totp.Code(Totp.Parse(login.Totp), Totp.Now());
                res["locked"] = cur == null;
                lock (log) { if (line == "log") res["log"] = log.ToList(); }
            }
            Console.WriteLine(js.Serialize(res)); Console.Out.Flush();
        }
        ns.Stop();
        return 0;
    }
}
