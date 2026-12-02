// Hallow Browser 1.28.5's real-pair test "v1285": makes the MADE-UP vault that the REAL Hallow Keys app (a copy of its exe, started by the
// test in Keys' own test mode) opens - in the test folder only (HALLOW_KEYS_TESTDIR; Keys' own guard refuses the real %APPDATA%\HallowKeys).
// Uses Keys' own Vault and KeysSettings code. No window, no pipe.
//   pairvault1285.exe four    four made-up logins for HK1285_SITE: two for HK1285_U1 ("Google", "Google (old phone)" - different
//                             passwords), one for HK1285_U2 ("Google (work)"), one for HK1285_U3 ("Google (family)"); passwords HK1285_P1..P4
//   stdout: "vault <path>", or why not.
using System;
using System.IO;
using System.Text;
using HallowKeys;

static class PairVault1285
{
    static int Main(string[] args)
    {
        var dir = Environment.GetEnvironmentVariable("HALLOW_KEYS_TESTDIR");
        if (string.IsNullOrEmpty(dir) || KeysSettings.TestDir == null || !KeysSettings.Dir.StartsWith(dir, StringComparison.OrdinalIgnoreCase)) { Console.WriteLine("no test folder"); return 2; }
        if (KeysSettings.Dir.IndexOf(@"\AppData\Roaming\", StringComparison.OrdinalIgnoreCase) >= 0) { Console.WriteLine("refusing a real data folder"); return 2; }
        Func<string, string> E = Environment.GetEnvironmentVariable;
        var pw = E("HK1285_PW"); var site = E("HK1285_SITE");
        if (string.IsNullOrEmpty(pw) || string.IsNullOrEmpty(site)) { Console.WriteLine("no HK1285_PW / HK1285_SITE"); return 2; }
        if ((args.Length > 0 ? args[0] : "") != "four") { Console.WriteLine("four"); return 2; }
        var vp = KeysSettings.VaultPath;
        Directory.CreateDirectory(Path.GetDirectoryName(vp));
        foreach (var x in new[] { vp, vp + ".bak" }) if (File.Exists(x)) File.Delete(x);
        string code; var v = Vault.Create(vp, Encoding.UTF8.GetBytes(pw), out code);
        Action<string, string, string> add = (title, user, pass) => { var i = new Item { Type = "login", Title = title, Username = user, Password = pass }; i.Urls.Add(site); v.Data.Items.Add(i); };
        add("Google (work)", E("HK1285_U2"), E("HK1285_P3"));
        add("Google", E("HK1285_U1"), E("HK1285_P1"));
        add("Google (family)", E("HK1285_U3"), E("HK1285_P4"));
        add("Google (old phone)", E("HK1285_U1"), E("HK1285_P2"));
        v.Save();
        // quiet test settings: no reminders, notices or backups from the test copy
        var s = new KeysSettings { ExpiryReminders = false, AutoBackupOn = false, SafetyDoneAt = DateTime.Now.ToString("o"), SafetySnoozeUntil = DateTime.Now.AddDays(30).ToString("o"), WeakMasterSnoozeUntil = DateTime.Now.AddDays(30).ToString("o"), LastUpdateCheck = DateTime.Now.ToString("o") };
        s.Save();
        Console.WriteLine("vault " + vp);
        return 0;
    }
}
