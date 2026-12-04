// Hallow Browser 1.29's real-pair test "v129": makes the MADE-UP vault that the REAL Hallow Keys 2.30 app (a copy of its exe, started by the
// test in Keys' own test mode) opens - in the test folder only (HALLOW_KEYS_TESTDIR; Keys' own guard refuses the real %APPDATA%\HallowKeys).
// Uses Keys' own Vault, FolderStyles and KeysSettings code. No window, no pipe.
//   pairvault129.exe four    four made-up logins: "Play" (HK129_U1, with a made-up 2FA key) and "Play (alt)" (HK129_U2, in the folder "Games"
//                            coloured #059669) for HK129_SITE; "Forum" (HK129_U3, with a 2FA key) for HK129_OTHER; "Shop" (HK129_U4) for
//                            HK129_OTHER2; passwords HK129_P1..P4
//   stdout: "vault <path>", or why not.
using System;
using System.IO;
using System.Text;
using HallowKeys;

static class PairVault129
{
    static int Main(string[] args)
    {
        var dir = Environment.GetEnvironmentVariable("HALLOW_KEYS_TESTDIR");
        if (string.IsNullOrEmpty(dir) || KeysSettings.TestDir == null || !KeysSettings.Dir.StartsWith(dir, StringComparison.OrdinalIgnoreCase)) { Console.WriteLine("no test folder"); return 2; }
        if (KeysSettings.Dir.IndexOf(@"\AppData\Roaming\", StringComparison.OrdinalIgnoreCase) >= 0) { Console.WriteLine("refusing a real data folder"); return 2; }
        Func<string, string> E = Environment.GetEnvironmentVariable;
        var pw = E("HK129_PW"); var site = E("HK129_SITE"); var other = E("HK129_OTHER"); var other2 = E("HK129_OTHER2");
        if (string.IsNullOrEmpty(pw) || string.IsNullOrEmpty(site) || string.IsNullOrEmpty(other) || string.IsNullOrEmpty(other2)) { Console.WriteLine("no HK129_PW / HK129_SITE / HK129_OTHER / HK129_OTHER2"); return 2; }
        if ((args.Length > 0 ? args[0] : "") != "four") { Console.WriteLine("four"); return 2; }
        var vp = KeysSettings.VaultPath;
        Directory.CreateDirectory(Path.GetDirectoryName(vp));
        foreach (var x in new[] { vp, vp + ".bak" }) if (File.Exists(x)) File.Delete(x);
        string code; var v = Vault.Create(vp, Encoding.UTF8.GetBytes(pw), out code);
        Func<string, string, string, string, string, string, Item> add = (title, user, pass, url, totp, folder) =>
        {
            var i = new Item { Type = "login", Title = title, Username = user, Password = pass, Totp = totp ?? "", Folder = folder ?? "" }; i.Urls.Add(url); v.Data.Items.Add(i); return i;
        };
        add("Play", E("HK129_U1"), E("HK129_P1"), site, "JBSWY3DPEHPK3PXP", null);
        add("Play (alt)", E("HK129_U2"), E("HK129_P2"), site, null, "Games");
        add("Forum", E("HK129_U3"), E("HK129_P3"), other, "JBSWY3DPEHPK3PXP", null);
        add("Shop", E("HK129_U4"), E("HK129_P4"), other2, null, null);
        FolderStyles.Set(v.Data, "Games", "#059669", "gamepad", DateTime.UtcNow.Ticks, "pairvault129");
        v.Save();
        var s = new KeysSettings { ExpiryReminders = false, AutoBackupOn = false, SafetyDoneAt = DateTime.Now.ToString("o"), SafetySnoozeUntil = DateTime.Now.AddDays(30).ToString("o"), WeakMasterSnoozeUntil = DateTime.Now.AddDays(30).ToString("o"), LastUpdateCheck = DateTime.Now.ToString("o") };
        s.Save();
        Console.WriteLine("vault " + vp);
        return 0;
    }
}
