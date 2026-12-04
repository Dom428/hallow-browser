// Hallow Browser 1.28.2 - unit tests: profiles end to end - every change reads profiles.json again (a list kept from the start never
// writes over a profile another window added), a file that can't be read is never taken for "only Default", saving says why it
// couldn't, names (empty, taken, renamed), a new profile never takes a removed one's leftover files, removed profiles waiting for the
// Recycle Bin, Settings' sections by name, a started profile's process gets the test folder, a started profile that closes at once is
// reported, and the test "Recycle Bin" (a folder in the test folder - Windows' own is never touched). Made-up names; temp files only.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;

namespace HallowBrowser.Tests
{
    public static class V1282
    {
        static void Ok(bool c, string what) { Run.Ok(c, what); }
        static void Eq(object a, object b, string what) { Run.Eq(a, b, what); }
        public static void All() { Version(); Update(); Unreadable(); Names(); Leftovers(); Sections(); StartInfo(); Watch(); Bin(); }

        static void Version()
        {
            Ok(new System.Version(Program.Version) >= new System.Version("1.28.2"), "1.28.2: version (1.28.2 or later - V129Tests checks the exact one)");
            var a = typeof(Program).Assembly;
            var fv = (System.Reflection.AssemblyFileVersionAttribute)Attribute.GetCustomAttribute(a, typeof(System.Reflection.AssemblyFileVersionAttribute));
            Eq(a.GetName().Version.ToString(), V129.Four(Program.Version), "1.28.2: assembly version = the version");
            Eq(fv == null ? null : fv.Version, V129.Four(Program.Version), "1.28.2: file version = the version");
        }
        static ProfileStore Fresh()
        {
            BrowserSettings.ProfileId = ProfileStore.DefaultId;
            try { File.Delete(ProfileStore.FilePath); } catch { }
            var s = ProfileStore.DefaultOnly(); s.Save(); Program.Profiles = ProfileStore.Load(); return s;
        }
        static void Update()
        {
            Fresh();
            var old = Program.Profiles;   // what a profile's process read at its start
            Ok(ProfileStore.Update(s => { s.Add("Raid Night", "#22C55E"); return null; }) == null, "1.28.2 update: a profile added (read, changed, saved, checked)");
            Ok(ProfileStore.Load().Find("raidnight") != null && Program.Profiles.Find("raidnight") != null, "1.28.2 update: in profiles.json (under the test folder) and in this process's list");
            Ok(ProfileStore.FilePath.StartsWith(BrowserSettings.TestDir, StringComparison.OrdinalIgnoreCase), "1.28.2 update: profiles.json is under the test folder (RootDir), never your %APPDATA%");
            // another process's older list changes the start profile: the new profile stays (1.6-1.28.1 wrote its old list back)
            Program.Profiles = old;
            Ok(ProfileStore.Update(s => { s.StartWith = "raidnight"; return null; }) == null && ProfileStore.Load().Find("raidnight") != null && ProfileStore.Load().StartWith == "raidnight", "1.28.2 update: a change from a window with an older list keeps a profile added elsewhere");
            Ok(Program.ReloadProfiles().Find("raidnight") != null, "1.28.2 update: ReloadProfiles reads the file again");
            var why = ProfileStore.Update(s => "no thanks");
            Ok(why == "no thanks" && ProfileStore.Load().StartWith == "raidnight", "1.28.2 update: a refused change saves nothing and says why");
            var json = File.ReadAllText(ProfileStore.FilePath);
            Ok(json.Contains("\"PendingRemove\":null") || !json.Contains("PendingRemove\":[\""), "1.28.2 update: nothing waits for the Recycle Bin");
            var older = ProfileStore.Load(); Ok(older.PendingRemove == null, "1.28.2: a profiles.json from 1.6-1.28.1 (no PendingRemove) loads");
        }
        static void Unreadable()
        {
            Fresh(); ProfileStore.Update(s => { s.Add("Locked Test", null); return null; });
            string why; ProfileStore got;
            using (new FileStream(ProfileStore.FilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                got = ProfileStore.LoadChecked(out why);
                Ok(got == null && why != null && why.Contains("couldn't be read"), "1.28.2 unreadable: a profiles.json that can't be read is said so (" + why + ")");
                var u = ProfileStore.Update(s => { s.StartWith = "lockedtest"; return null; });
                Ok(u != null && u.Contains("couldn't be read"), "1.28.2 unreadable: a change then is refused (never \"only Default\" saved over your list)");
            }
            Ok(ProfileStore.Load().Find("lockedtest") != null, "1.28.2 unreadable: the list is still all there afterwards");
            File.WriteAllText(ProfileStore.FilePath, "{ not json");
            got = ProfileStore.LoadChecked(out why);
            Ok(got == null && why != null, "1.28.2 unreadable: a broken file too");
            Ok(ProfileStore.Update(s => { s.Add("Over", null); return null; }) != null && File.ReadAllText(ProfileStore.FilePath) == "{ not json", "1.28.2 unreadable: ...and it's left as it is (nothing written over it)");
            Ok(ProfileStore.Load().Items.Count == 1, "1.28.2 unreadable: at a start the browser still opens (Default)");
            Fresh();
            var frozen = BrowserSettings.Frozen; BrowserSettings.Frozen = true;
            try { Ok(ProfileStore.Update(s => null) != null && ProfileStore.DefaultOnly().SaveChecked() != null, "1.28.2 save: a --snap never saves (and says so)"); }
            finally { BrowserSettings.Frozen = frozen; }
        }
        static void Names()
        {
            var s = Fresh();
            Eq(s.AddProblem("   "), "Type a name for the profile.", "1.28.2 names: an empty name");
            Ok(s.AddProblem("default") != null && s.AddProblem("DEFAULT").Contains("already a profile called"), "1.28.2 names: a name that's taken (any case)");
            Eq(s.AddProblem("Streaming"), null, "1.28.2 names: a new name is fine");
            var p = s.Add("Streaming", "#ec4899");
            Ok(ProfileStore.ValidId(p.Id) && p.Id == "streaming", "1.28.2 names: the id is lower-case letters and digits (" + p.Id + ")");
            var q = s.Add("Work", null);
            Ok(s.Rename(p.Id, "Work", null) != null && s.Rename(p.Id, "", null) != null && s.Rename("gone", "X", null) != null, "1.28.2 rename: a taken name, an empty one and a gone profile are refused");
            Ok(s.Rename(p.Id, "Late Night", "#3b82f6") == null && p.Name == "Late Night" && p.Color == "#3B82F6" && p.Id == "streaming", "1.28.2 rename: new name and colour, the same id (its files stay its own)");
            Ok(s.Rename(p.Id, "late night", null) == null, "1.28.2 rename: its own name in another case is fine");
            var odd = new ProfileStore { PendingRemove = new List<string> { "default", "x y", "work", "gone", "gone" } }; odd.Items.Add(new ProfileInfo { Id = "work", Name = "Work" }); odd.Fix();
            Ok(odd.PendingRemove.SequenceEqual(new[] { "gone" }), "1.28.2 remove: the waiting list keeps only removed, valid ids (never Default, never one in the list)");
        }
        static void Leftovers()
        {
            var s = Fresh();
            var left = Path.Combine(BrowserSettings.RootDir, "Profiles", "oldraids"); Directory.CreateDirectory(left);
            var eng = Path.Combine(BrowserSettings.ProfileDir, "EBWebView", "WV2Profile_hallow_enginegone"); Directory.CreateDirectory(eng);
            try
            {
                Ok(ProfileStore.LeftoverIds().Contains("oldraids") && ProfileStore.LeftoverIds().Contains("enginegone"), "1.28.2 leftovers: a removed profile's files are found (its folder, its engine folder)");
                Eq(s.Add("Old Raids", null).Id, "oldraids2", "1.28.2 leftovers: a new profile never takes a removed one's files (it starts empty)");
                Eq(s.Add("Engine Gone", null).Id, "enginegone2", "1.28.2 leftovers: ...also when only the engine's folder is left");
                s.PendingRemove = new List<string> { "waiting" };
                Eq(s.Add("Waiting", null).Id, "waiting2", "1.28.2 leftovers: ...or when it waits for the Recycle Bin");
            }
            finally { try { Directory.Delete(left, true); Directory.Delete(eng, true); } catch { } }
        }
        static void Sections()
        {
            Eq(BrowserWindow.SectionFor("profiles"), "Profiles", "1.28.2 settings: \"profiles\" is the Profiles section (1.6-1.28.1 opened Settings at the top)");
            Eq(BrowserWindow.SectionFor("Privacy & security"), "Privacy & security", "1.28.2 settings: a section by its name");
            Eq(BrowserWindow.SectionFor("Spell check"), "General", "1.28.2 settings: a card's name opens its section");
            Eq(BrowserWindow.SectionFor(""), null, "1.28.2 settings: nothing - the top");
        }
        static void StartInfo()
        {
            var psi = Program.ProfileStartInfo("--profile gaming");
            Ok(psi.Arguments == "--profile gaming" && !psi.UseShellExecute, "1.28.2 start: --profile <id>, started directly");
            Ok(psi.EnvironmentVariables["HALLOW_BROWSER_TESTDIR"] == BrowserSettings.TestDir, "1.28.2 start: a test run's profile process gets the same test folder (set, not only inherited) - it never starts on your data");
            Ok(string.Equals(psi.FileName, Program.ExePath, StringComparison.OrdinalIgnoreCase), "1.28.2 start: the same exe");
            Fresh(); Program.LaunchError = null;
            Ok(!Program.LaunchProfile("nobody-here", null) && Program.LaunchError != null && Program.LaunchError.Contains("no profile called"), "1.28.2 start: an unknown profile says so (" + Program.LaunchError + ")");
        }
        static void Watch()
        {
            // a stand-in for a profile's process that closes at once (cmd exits 3) - reported, not silent
            var p = new ProfileInfo { Id = "flaky", Name = "Flaky" }; string heard = null; var done = new ManualResetEvent(false);
            var proc = Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe"), "/c exit 3") { UseShellExecute = false, CreateNoWindow = true });
            Program.WatchLaunch(proc, p, why => { heard = why; done.Set(); }, 15000);
            done.WaitOne(20000);
            Ok(heard != null && heard.Contains("Flaky") && heard.Contains("exit code 3"), "1.28.2 start: a profile that closes while starting is reported (" + heard + ")");
            heard = null; done.Reset();
            var ok = Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe"), "/c exit 0") { UseShellExecute = false, CreateNoWindow = true });
            Program.WatchLaunch(ok, p, why => { heard = why; done.Set(); }, 15000);
            Ok(!done.WaitOne(4000) && heard == null, "1.28.2 start: exit code 0 (it handed over to one already starting) is fine");
            heard = null; done.Reset();
            var slow = Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe"), "/c ping -n 6 127.0.0.1 >nul") { UseShellExecute = false, CreateNoWindow = true });
            Program.WatchLaunch(slow, p, why => { heard = why; done.Set(); }, 1500);
            done.WaitOne(8000);
            Ok(heard != null && heard.Contains("didn't open"), "1.28.2 start: one that never answers is reported after the wait (" + heard + ")");
            try { slow.Kill(); } catch { }
        }
        static void Bin()
        {
            var d = Path.Combine(BrowserSettings.TestDir, "Profiles", "binme"); Directory.CreateDirectory(d); File.WriteAllText(Path.Combine(d, "settings.json"), "{}");
            Ok(RecycleBin.Send(d) == null && !Directory.Exists(d), "1.28.2 bin: a removed profile's folder goes to the bin");
            Ok(Directory.GetDirectories(RecycleBin.TestBin).Any(x => Path.GetFileName(x).StartsWith("binme-") && File.Exists(Path.Combine(x, "settings.json"))), "1.28.2 bin: ...in a test the bin is <test folder>\\RecycleBin, with the files in it (Windows' Recycle Bin is never touched)");
            Ok(RecycleBin.Send(Path.Combine(BrowserSettings.TestDir, "nothing-here")) == null, "1.28.2 bin: nothing there - nothing to do");
            Fresh();
        }
    }
}
