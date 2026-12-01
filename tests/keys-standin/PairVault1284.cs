// Hallow Browser 1.28.4's real-pair test "v1284": makes (and afterwards reads) the MADE-UP vault that the REAL Hallow Keys app (a copy of its
// exe, started by the test in Keys' own test mode) opens - in the test folder only (HALLOW_KEYS_TESTDIR; Keys' own guard refuses the real
// %APPDATA%\HallowKeys). Uses Keys' own Vault and KeysSettings code. No window, no pipe.
//   pairvault1284.exe one     one made-up login for HK1284_SITE ("Mail", HK1284_U1 / HK1284_P1)
//   pairvault1284.exe two     two made-up logins for HK1284_SITE (+ "Mail (work)", HK1284_U2 / HK1284_P2)
//   pairvault1284.exe check   each login as "<username>|old=<password history count>" (never a password)
//   stdout: "vault <path>" / the check lines, or why not.
using System;
using System.IO;
using System.Linq;
using System.Text;
using HallowKeys;

static class PairVault1284
{
    static int Main(string[] args)
    {
        var dir = Environment.GetEnvironmentVariable("HALLOW_KEYS_TESTDIR");
        if (string.IsNullOrEmpty(dir) || KeysSettings.TestDir == null || !KeysSettings.Dir.StartsWith(dir, StringComparison.OrdinalIgnoreCase)) { Console.WriteLine("no test folder"); return 2; }
        if (KeysSettings.Dir.IndexOf(@"\AppData\Roaming\", StringComparison.OrdinalIgnoreCase) >= 0) { Console.WriteLine("refusing a real data folder"); return 2; }
        var pw = Environment.GetEnvironmentVariable("HK1284_PW"); var site = Environment.GetEnvironmentVariable("HK1284_SITE");
        if (string.IsNullOrEmpty(pw) || string.IsNullOrEmpty(site)) { Console.WriteLine("no HK1284_PW / HK1284_SITE"); return 2; }
        var mode = args.Length > 0 ? args[0] : "";
        var vp = KeysSettings.VaultPath;
        if (mode == "check")
        {
            var r = Vault.Open(vp, Encoding.UTF8.GetBytes(pw));
            foreach (var i in r.Data.Items.Where(x => x.Type == "login").OrderBy(x => x.Username)) Console.WriteLine(i.Username + "|old=" + i.OldPasswords.Count);
            return 0;
        }
        if (mode != "one" && mode != "two") { Console.WriteLine("one | two | check"); return 2; }
        Directory.CreateDirectory(Path.GetDirectoryName(vp));
        foreach (var x in new[] { vp, vp + ".bak" }) if (File.Exists(x)) File.Delete(x);
        string code; var v = Vault.Create(vp, Encoding.UTF8.GetBytes(pw), out code);
        var a = new Item { Type = "login", Title = "Mail", Username = Environment.GetEnvironmentVariable("HK1284_U1"), Password = Environment.GetEnvironmentVariable("HK1284_P1") }; a.Urls.Add(site);
        v.Data.Items.Add(a);
        if (mode == "two")
        {
            var b = new Item { Type = "login", Title = "Mail (work)", Username = Environment.GetEnvironmentVariable("HK1284_U2"), Password = Environment.GetEnvironmentVariable("HK1284_P2") }; b.Urls.Add(site); v.Data.Items.Add(b);
            var o = new Item { Type = "login", Title = "Other site", Username = "other@example.test", Password = "made-up-other-1284" }; o.Urls.Add("https://othersite.test"); v.Data.Items.Add(o);   // another site's login: its id must be refused on the change page
        }
        v.Save();
        // quiet test settings: no reminders, notices or backups from the test copy (Keys' own defaults otherwise - offers to save / update on)
        var s = new KeysSettings { ExpiryReminders = false, AutoBackupOn = false, SafetyDoneAt = DateTime.Now.ToString("o"), SafetySnoozeUntil = DateTime.Now.AddDays(30).ToString("o"), WeakMasterSnoozeUntil = DateTime.Now.AddDays(30).ToString("o"), LastUpdateCheck = DateTime.Now.ToString("o") };
        s.Save();
        Console.WriteLine("vault " + vp);
        return 0;
    }
}
