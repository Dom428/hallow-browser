// Hallow Browser 1.28.1 - unit tests: autofill when Hallow Keys isn't open - what the list shows for each answer, the wait for Keys
// (2 minutes, the same site, the box focused), the key in the address bar, the one-time tip and its setting (an older settings file),
// and starting Keys only on a click: never the installed Keys in tests, nothing when it isn't installed, "open" to a running Keys (the
// test stand-in with fake logins). Made-up values only; temp files in the unit test folder.
using System;
using System.IO;
using System.Linq;
using System.Threading;

namespace HallowBrowser.Tests
{
    public static class V1281
    {
        static void Ok(bool c, string what) { Run.Ok(c, what); }
        static void Eq(object a, object b, string what) { Run.Eq(a, b, what); }
        public static void All() { ListStates(); Waiting(); Key(); Tip(); Starting(); Version(); }

        static void Version()
        {
            Ok(new System.Version(Program.Version) >= new System.Version("1.28.1"), "1.28.1: version (1.28.1 or later - V129Tests checks the exact one)");
            var a = typeof(Program).Assembly;
            var fv = (System.Reflection.AssemblyFileVersionAttribute)Attribute.GetCustomAttribute(a, typeof(System.Reflection.AssemblyFileVersionAttribute));
            Eq(a.GetName().Version.ToString(), V129.Four(Program.Version), "1.28.1: assembly version = the version");
            Eq(fv == null ? null : fv.Version, V129.Four(Program.Version), "1.28.1: file version = the version");
        }
        static void ListStates()
        {
            Eq(KeysOpen.ListState("ok", true, true), "list", "1.28.1 list: Keys answered - the logins as before");
            Eq(KeysOpen.ListState("locked", true, true), "locked", "1.28.1 list: locked - Unlock Hallow Keys as before");
            Eq(KeysOpen.ListState("none", false, true), "notopen", "1.28.1 list: no answer, not running, installed - \"Hallow Keys isn't open\"");
            Eq(KeysOpen.ListState("none", false, false), null, "1.28.1 list: not installed - no list (as before)");
            Eq(KeysOpen.ListState("none", true, true), null, "1.28.1 list: running but no answer - no list (it isn't \"not open\")");
            Eq(KeysOpen.ListState("off", false, true), null, "1.28.1 list: Keys' own switch off - no list (as before)");
            Eq(KeysOpen.Head, "Hallow Keys isn't open", "1.28.1 list: the header");
            Ok(KeysOpen.Row == "Open Hallow Keys" && KeysOpen.Sub == "Your logins show here after you unlock it", "1.28.1 list: the one row and its line");
        }
        static void Waiting()
        {
            Ok(KeysOpen.KeepWaiting(TimeSpan.FromSeconds(3), true, true, false), "1.28.1 wait: keeps asking while the box is focused on the same site");
            Ok(KeysOpen.KeepWaiting(TimeSpan.FromSeconds(119), true, true, false), "1.28.1 wait: ...for up to 2 minutes");
            Ok(!KeysOpen.KeepWaiting(TimeSpan.FromSeconds(120), true, true, false), "1.28.1 wait: then it stops");
            Ok(!KeysOpen.KeepWaiting(TimeSpan.FromSeconds(3), false, true, false), "1.28.1 wait: stops when the tab is on another site");
            Ok(!KeysOpen.KeepWaiting(TimeSpan.FromSeconds(3), true, false, false), "1.28.1 wait: stops when the list closed and the box isn't focused");
            Ok(!KeysOpen.KeepWaiting(TimeSpan.FromSeconds(3), true, true, true), "1.28.1 wait: a newer wait (or a navigation) ends this one");
            Ok(KeysOpen.PollMs >= 1000 && KeysOpen.PollForSeconds == 120, "1.28.1 wait: gently - at most every second (1.5 s), 2 minutes");
        }
        static void Key()
        {
            Ok(KeysOpen.KeyShows(true, false, false, true), "1.28.1 key: shown for a page with login boxes when Keys isn't open");
            Ok(!KeysOpen.KeyShows(false, false, false, true), "1.28.1 key: never with Hallow Keys autofill off in Settings");
            Ok(!KeysOpen.KeyShows(true, false, false, false), "1.28.1 key: not for a page without anything (as before)");
            Ok(KeysOpen.KeyShows(true, true, false, false) && KeysOpen.KeyShows(true, false, true, false), "1.28.1 key: logins / locked as before");
        }
        static void Tip()
        {
            Eq(KeysOpen.Tip, "Tip: turn on Start with Windows in Hallow Keys' settings", "1.28.1 tip: the text (only text - the browser never changes Keys' settings)");
            Ok(KeysOpen.TipShows(false) && !KeysOpen.TipShows(true), "1.28.1 tip: shown until \"Got it\"");
            Ok(!new BrowserSettings().KeysStartTipDone, "1.28.1 tip: a new settings file shows it once");
            var d = Path.Combine(BrowserSettings.TestDir ?? Path.GetTempPath(), "v1281"); Directory.CreateDirectory(d);
            var f = Path.Combine(d, "settings-128.json");
            File.WriteAllText(f, "{\"KeysOn\":true,\"KeysInline\":true,\"Search\":\"google\"}");
            var s = BrowserSettings.LoadFrom(f);
            Ok(!s.KeysStartTipDone && s.KeysOn && s.KeysInline, "1.28.1 tip: a 1.28 settings file loads (tip not done; autofill and the list as they were)");
            File.WriteAllText(f, "{\"KeysOn\":true,\"KeysInline\":false,\"KeysStartTipDone\":true}");
            var s2 = BrowserSettings.LoadFrom(f);
            Ok(s2.KeysStartTipDone && !s2.KeysInline, "1.28.1 tip: \"Got it\" is kept; the list's own switch is kept too");
        }
        static void Starting()
        {
            var inst = Environment.GetEnvironmentVariable("HALLOW_BROWSER_KEYS_INSTALLED"); var exe = Environment.GetEnvironmentVariable("HALLOW_BROWSER_KEYS_EXE");
            try
            {
                Environment.SetEnvironmentVariable("HALLOW_BROWSER_KEYS_EXE", null);
                Ok(KeysLink.KeysExe == null, "1.28.1 start: in tests nothing is started unless the test names a Keys to start");
                Environment.SetEnvironmentVariable("HALLOW_BROWSER_KEYS_EXE", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Hallow Keys", "HallowKeys.exe"));
                Ok(KeysLink.KeysExe == null, "1.28.1 start: tests can never start the installed Hallow Keys");
                Environment.SetEnvironmentVariable("HALLOW_BROWSER_KEYS_EXE", null);
                Ok(!KeysLink.Running(), "1.28.1 start: (no Keys stand-in running)");
                Environment.SetEnvironmentVariable("HALLOW_BROWSER_KEYS_INSTALLED", null);
                var n0 = KeysLink.Starts;
                Eq(KeysLink.StartKeys(), "Hallow Keys isn't installed", "1.28.1 start: not installed - nothing is started");
                Eq(KeysLink.Starts, n0, "1.28.1 start: ...and nothing counted");
                Environment.SetEnvironmentVariable("HALLOW_BROWSER_KEYS_INSTALLED", "1");
                Eq(KeysLink.StartKeys(), null, "1.28.1 start: installed - started (here: counted only, no program named)");
                Eq(KeysLink.Starts, n0 + 1, "1.28.1 start: one start per click");
                Environment.SetEnvironmentVariable("HALLOW_BROWSER_KEYS_EXE", Path.Combine(BrowserSettings.TestDir ?? Path.GetTempPath(), "no-such-folder", "HallowKeys.exe"));
                Eq(KeysLink.StartKeys(), "Hallow Keys wasn't found", "1.28.1 start: a missing program is said in words");
                Environment.SetEnvironmentVariable("HALLOW_BROWSER_KEYS_EXE", null);
                // running: Keys' own "open" (nothing is started)
                var fake = new FakeKeys(); fake.Start();
                try
                {
                    var n1 = KeysLink.Starts;
                    Eq(KeysLink.StartKeys(), null, "1.28.1 start: a running Keys is asked to open");
                    Ok(KeysLink.Starts == n1 && fake.Log.Any(l => l.StartsWith("open")), "1.28.1 start: ...with Keys' own \"open\" request (no second Keys started)");
                    var a = KeysLink.MatchFor("http://127.0.0.1:5555/login", "login");
                    Eq(KeysOpen.ListState(a.State, KeysLink.Running(), KeysLink.Installed), "list", "1.28.1 list: the stand-in answers - the list as before");
                    fake.Stop(); Thread.Sleep(300);
                    var b = KeysLink.MatchFor("http://127.0.0.1:5555/login", "login");
                    Eq(KeysOpen.ListState(b.State, KeysLink.RunningSoon(), KeysLink.Installed), "notopen", "1.28.1 list: Keys stopped - \"Hallow Keys isn't open\"");
                }
                finally { fake.Stop(); }
            }
            finally { Environment.SetEnvironmentVariable("HALLOW_BROWSER_KEYS_INSTALLED", inst); Environment.SetEnvironmentVariable("HALLOW_BROWSER_KEYS_EXE", exe); }
        }
    }
}
