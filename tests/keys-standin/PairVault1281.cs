// Hallow Browser 1.28.1's real-pair test "v1281": makes the MADE-UP vault and settings that the REAL Hallow Keys app (a copy of its exe,
// started by the test in Keys' own test mode) opens - in the test folder only (HALLOW_KEYS_TESTDIR; Keys' own guard refuses the real
// %APPDATA%\HallowKeys). Uses Keys' own Vault and KeysSettings code; one made-up login for HK1281_SITE. No window, no pipe.
//   stdout: "vault <path>" or why not.
using System;
using System.IO;
using System.Text;
using HallowKeys;

static class PairVault1281
{
    static int Main()
    {
        var dir = Environment.GetEnvironmentVariable("HALLOW_KEYS_TESTDIR");
        if (string.IsNullOrEmpty(dir) || KeysSettings.TestDir == null || !KeysSettings.Dir.StartsWith(dir, StringComparison.OrdinalIgnoreCase)) { Console.WriteLine("no test folder"); return 2; }
        if (KeysSettings.Dir.IndexOf(@"\AppData\Roaming\", StringComparison.OrdinalIgnoreCase) >= 0) { Console.WriteLine("refusing a real data folder"); return 2; }
        var pw = Environment.GetEnvironmentVariable("HK1281_PW"); var site = Environment.GetEnvironmentVariable("HK1281_SITE");
        if (string.IsNullOrEmpty(pw) || string.IsNullOrEmpty(site)) { Console.WriteLine("no HK1281_PW / HK1281_SITE"); return 2; }
        var vp = KeysSettings.VaultPath; Directory.CreateDirectory(Path.GetDirectoryName(vp));
        foreach (var x in new[] { vp, vp + ".bak" }) if (File.Exists(x)) File.Delete(x);
        string code; var v = Vault.Create(vp, Encoding.UTF8.GetBytes(pw), out code);
        var login = new Item { Type = "login", Title = "Pair Shop", Username = "pair.player@example.test", Password = "made-up-pair-PW-1281" }; login.Urls.Add(site);
        var other = new Item { Type = "login", Title = "Elsewhere", Username = "elsewhere@example.test", Password = "made-up-elsewhere-1281" }; other.Urls.Add("https://elsewhere.test");
        v.Data.Items.AddRange(new[] { login, other });
        v.Save();
        // quiet test settings: no reminders, notices or backups from the test copy (Keys' own defaults otherwise - autofill of logins on)
        var s = new KeysSettings { ExpiryReminders = false, AutoBackupOn = false, SafetyDoneAt = DateTime.Now.ToString("o"), SafetySnoozeUntil = DateTime.Now.AddDays(30).ToString("o"), WeakMasterSnoozeUntil = DateTime.Now.AddDays(30).ToString("o"), LastUpdateCheck = DateTime.Now.ToString("o") };
        s.Save();
        Console.WriteLine("vault " + vp);
        return 0;
    }
}
