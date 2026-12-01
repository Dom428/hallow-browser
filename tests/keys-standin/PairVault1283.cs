// Hallow Browser 1.28.1's real-pair test "v1283": makes the MADE-UP vault and settings that the REAL Hallow Keys app (a copy of its exe,
// started by the test in Keys' own test mode) opens - in the test folder only (HALLOW_KEYS_TESTDIR; Keys' own guard refuses the real
// %APPDATA%\HallowKeys). Uses Keys' own Vault and KeysSettings code; "Pair Shop" for HK1283_SITE, and "otherbrand.test" which has HK1283_SITE saved too. No window, no pipe.
//   stdout: "vault <path>" or why not.
using System;
using System.IO;
using System.Text;
using HallowKeys;

static class PairVault1283
{
    static int Main()
    {
        var dir = Environment.GetEnvironmentVariable("HALLOW_KEYS_TESTDIR");
        if (string.IsNullOrEmpty(dir) || KeysSettings.TestDir == null || !KeysSettings.Dir.StartsWith(dir, StringComparison.OrdinalIgnoreCase)) { Console.WriteLine("no test folder"); return 2; }
        if (KeysSettings.Dir.IndexOf(@"\AppData\Roaming\", StringComparison.OrdinalIgnoreCase) >= 0) { Console.WriteLine("refusing a real data folder"); return 2; }
        var pw = Environment.GetEnvironmentVariable("HK1283_PW"); var site = Environment.GetEnvironmentVariable("HK1283_SITE");
        if (string.IsNullOrEmpty(pw) || string.IsNullOrEmpty(site)) { Console.WriteLine("no HK1283_PW / HK1283_SITE"); return 2; }
        var vp = KeysSettings.VaultPath; Directory.CreateDirectory(Path.GetDirectoryName(vp));
        foreach (var x in new[] { vp, vp + ".bak" }) if (File.Exists(x)) File.Delete(x);
        string code; var v = Vault.Create(vp, Encoding.UTF8.GetBytes(pw), out code);
        var login = new Item { Type = "login", Title = "Pair Shop", Username = "pair.player@example.test", Password = "made-up-pair-PW-1283" }; login.Urls.Add(site);
        var other = new Item { Type = "login", Title = "otherbrand.test", Username = "other.player@example.test", Password = "made-up-other-1283" }; other.Urls.Add("https://otherbrand.test"); other.Urls.Add(site);   // titled for another site, with the page saved too
        v.Data.Items.AddRange(new[] { login, other });
        v.Save();
        // quiet test settings: no reminders, notices or backups from the test copy (Keys' own defaults otherwise - autofill of logins on)
        var s = new KeysSettings { ExpiryReminders = false, AutoBackupOn = false, SafetyDoneAt = DateTime.Now.ToString("o"), SafetySnoozeUntil = DateTime.Now.AddDays(30).ToString("o"), WeakMasterSnoozeUntil = DateTime.Now.AddDays(30).ToString("o"), LastUpdateCheck = DateTime.Now.ToString("o") };
        s.Save();
        Console.WriteLine("vault " + vp);
        return 0;
    }
}
