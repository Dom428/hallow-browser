// Hallow Browser 1.30's real-pair test "v130": makes the MADE-UP vault that the REAL Hallow Keys 2.32 app (a copy of its exe, started by the
// test in Keys' own test mode) opens - in the test folder only (HALLOW_KEYS_TESTDIR; Keys' own guard refuses the real %APPDATA%\HallowKeys).
// Uses Keys' own Vault and KeysSettings code. No window, no pipe.
//   pairvault130.exe items   the logins in HK130_ITEMS: "title|username|password|website|2FA key" separated by ";" (all made up)
//   stdout: "vault <path>", or why not.
using System;
using System.IO;
using System.Text;
using HallowKeys;

static class PairVault130
{
    static int Main(string[] args)
    {
        var dir = Environment.GetEnvironmentVariable("HALLOW_KEYS_TESTDIR");
        if (string.IsNullOrEmpty(dir) || KeysSettings.TestDir == null || !KeysSettings.Dir.StartsWith(dir, StringComparison.OrdinalIgnoreCase)) { Console.WriteLine("no test folder"); return 2; }
        if (KeysSettings.Dir.IndexOf(@"\AppData\Roaming\", StringComparison.OrdinalIgnoreCase) >= 0) { Console.WriteLine("refusing a real data folder"); return 2; }
        var pw = Environment.GetEnvironmentVariable("HK130_PW"); var items = Environment.GetEnvironmentVariable("HK130_ITEMS");
        if (string.IsNullOrEmpty(pw) || string.IsNullOrEmpty(items)) { Console.WriteLine("no HK130_PW / HK130_ITEMS"); return 2; }
        if ((args.Length > 0 ? args[0] : "") != "items") { Console.WriteLine("items"); return 2; }
        var vp = KeysSettings.VaultPath;
        Directory.CreateDirectory(Path.GetDirectoryName(vp));
        foreach (var x in new[] { vp, vp + ".bak" }) if (File.Exists(x)) File.Delete(x);
        string code; var v = Vault.Create(vp, Encoding.UTF8.GetBytes(pw), out code);
        int n = 0;
        foreach (var one in items.Split(';'))
        {
            var f = one.Split('|'); if (f.Length != 5) { Console.WriteLine("bad item"); return 2; }
            var i = new Item { Type = "login", Title = f[0], Username = f[1], Password = f[2], Totp = f[4] }; i.Urls.Add(f[3]); v.Data.Items.Add(i); n++;
        }
        v.Save();
        var s = new KeysSettings { ExpiryReminders = false, AutoBackupOn = false, SafetyDoneAt = DateTime.Now.ToString("o"), SafetySnoozeUntil = DateTime.Now.AddDays(30).ToString("o"), WeakMasterSnoozeUntil = DateTime.Now.AddDays(30).ToString("o"), LastUpdateCheck = DateTime.Now.ToString("o") };
        s.Save();
        Console.WriteLine("vault " + vp + " (" + n + " logins)");
        return 0;
    }
}
