// Hallow Browser 1.28.2 - profiles that work end to end (real use: "changing profiles I don't think works" - profiles.json held only
// Default). What was wrong: "Add a profile..." and "Manage profiles" opened Settings at the top, never at Profiles (ShowSettingsSection
// ignored its argument), and adding was only a box near the end of a long page; each profile's process kept the list it read at its
// start, so a profile added in another window couldn't be opened from it ("Couldn't open the ... profile") and a change made there
// (Open at start, Colour, spell check language) wrote that old list back over profiles.json, dropping the new profile; saving swallowed
// every error; "Open" in Settings ignored a failure; a started profile that closed at once said nothing; there was no rename; Remove
// left the files with no way to clear them; a --snap read the real profiles.json when a picture had no made-up one.
// Now: the profile button's "Add a profile..." opens a small dialog (name + colour) and offers "Open it now"; "Manage profiles" opens
// Settings at Profiles (an open Settings tab is reused); every change reads the file again, changes it, saves and checks it (one at a
// time across the profiles' processes) and says why when it can't; the other profiles' windows are told ("profiles-changed" on their
// pipe) and redraw their chip, button and settings; Edit renames / recolours; Remove asks first and can move the profile's files to the
// Recycle Bin (the page engine's part at the next start with nothing running - the engine keeps it open until then).
// Tests: everything here honours HALLOW_BROWSER_TESTDIR - a started profile gets the same test folder (set explicitly), and the
// "Recycle Bin" of a test run is <test folder>\RecycleBin (Windows' own is never touched).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Serialization.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace HallowBrowser
{
    public partial class ProfileStore
    {
        // the file as it is now; null (and why) when it's there but can't be read - tried a few times (another profile's process may be
        // replacing it this very moment)
        public static ProfileStore LoadChecked(out string why)
        {
            why = null; var f = FilePath; string err = null;
            for (int i = 0; i < 6; i++)
            {
                try
                {
                    if (!File.Exists(f)) { var n = new ProfileStore(); n.Fix(); return n; }
                    using (var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    {
                        var st = (ProfileStore)new DataContractJsonSerializer(typeof(ProfileStore)).ReadObject(s);
                        if (st != null) { st.Fix(); return st; }
                        err = "it's empty";
                    }
                }
                catch (Exception e) { err = e.Message; }
                Thread.Sleep(60);
            }
            why = "The profile list (profiles.json) couldn't be read - nothing was changed (" + err + ").";
            return null;
        }
        public static ProfileStore DefaultOnly() { var s = new ProfileStore(); s.Fix(); return s; }
        // saved and read back; null = saved, else why not (never silent)
        public string SaveChecked()
        {
            if (BrowserSettings.Frozen || Snap.On) return "Nothing is saved in this mode.";
            var f = FilePath; var tmp = f + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(f));
                using (var o = File.Create(tmp)) new DataContractJsonSerializer(typeof(ProfileStore)).WriteObject(o, this);
                for (int i = 0; ; i++) { try { if (File.Exists(f)) File.Replace(tmp, f, null); else File.Move(tmp, f); break; } catch { if (i >= 8) throw; Thread.Sleep(60); } }
                string why; var back = LoadChecked(out why);
                if (back == null) return why;
                if (!back.Items.Select(x => x.Id + "|" + x.Name + "|" + x.Color).SequenceEqual(Items.Select(x => x.Id + "|" + x.Name + "|" + x.Color)) || back.StartWith != StartWith) return "The profile list was saved but reads back differently - try again.";
                return null;
            }
            catch (Exception e) { try { File.Delete(tmp); } catch { } return "Couldn't save the profile list (profiles.json): " + e.Message; }
        }
        // every change: one at a time across the profiles' processes, on the file as it is now (never this process's older copy), saved
        // and checked; null = done (Program.Profiles is the new list), else why not
        public static string Update(Func<ProfileStore, string> edit)
        {
            if (BrowserSettings.Frozen || Snap.On) return "Nothing is saved in this mode.";
            var leaf = BrowserSettings.TestDir != null ? "Test" + Path.GetFileName(BrowserSettings.TestDir.TrimEnd('\\')) : "";
            using (var m = new Mutex(false, @"Local\HallowBrowserProfilesFile" + leaf))
            {
                bool mine = false;
                try { mine = m.WaitOne(5000); } catch (AbandonedMutexException) { mine = true; }
                try
                {
                    if (!mine) return "The profile list is busy (another Hallow Browser window is saving it) - try again.";
                    string why; var s = LoadChecked(out why); if (s == null) return why;
                    why = edit(s); if (why != null) return why;
                    s.Fix(); why = s.SaveChecked(); if (why != null) return why;
                    Program.Profiles = s; return null;
                }
                finally { if (mine) try { m.ReleaseMutex(); } catch { } }
            }
        }
        // why a name can't be added (null = it can)
        public string AddProblem(string name)
        {
            var n = CleanName(name);
            if (n == null) return "Type a name for the profile.";
            if (Items.Any(x => string.Equals(x.Name, n, StringComparison.OrdinalIgnoreCase))) return "There's already a profile called \"" + n + "\" - pick another name.";
            return null;
        }
        // a new name and / or colour (the id - its folders - stays)
        public string Rename(string id, string name, string color)
        {
            var p = Items.FirstOrDefault(x => x.Id == id); if (p == null) return "That profile isn't there any more.";
            var n = CleanName(name); if (n == null) return "Type a name for the profile.";
            if (Items.Any(x => x != p && string.Equals(x.Name, n, StringComparison.OrdinalIgnoreCase))) return "There's already a profile called \"" + n + "\" - pick another name.";
            p.Name = n; if (ValidColor(color)) p.Color = color.ToUpperInvariant();
            return null;
        }
        // ids that still have files from a removed profile (a new profile never takes one: it starts empty)
        public static IEnumerable<string> LeftoverIds()
        {
            if (Snap.On) return new string[0];
            var res = new List<string>();
            try
            {
                foreach (var d in new[] { Path.Combine(BrowserSettings.RootDir, "Profiles"), Path.Combine(BrowserSettings.RootLocalDir, "Profiles") })
                    if (Directory.Exists(d)) res.AddRange(Directory.GetDirectories(d).Select(Path.GetFileName));
                var eng = Path.Combine(BrowserSettings.ProfileDir, "EBWebView");
                if (Directory.Exists(eng)) res.AddRange(Directory.GetDirectories(eng, "WV2Profile_hallow_*").Select(x => Path.GetFileName(x).Substring("WV2Profile_hallow_".Length)));
            }
            catch { }
            return res.Where(ValidId).Distinct().ToList();
        }
    }

    // ---- the Recycle Bin (Windows' own; a test run's is <test folder>\RecycleBin - Windows' is never touched by a test)
    public static class RecycleBin
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct SHFILEOPSTRUCT { public IntPtr hwnd; public uint wFunc; public string pFrom; public string pTo; public ushort fFlags; public bool fAnyOperationsAborted; public IntPtr hNameMappings; public string lpszProgressTitle; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHFileOperation(ref SHFILEOPSTRUCT op);
        const uint FO_DELETE = 3;
        const ushort FOF_SILENT = 0x4, FOF_NOCONFIRMATION = 0x10, FOF_ALLOWUNDO = 0x40, FOF_NOERRORUI = 0x400, FOF_WANTNUKEWARNING = 0x4000;
        public static string TestBin { get { return BrowserSettings.TestDir == null ? null : Path.Combine(BrowserSettings.TestDir, "RecycleBin"); } }
        // null = in the bin (or nothing there), else why not. Windows warns first when something is too big for the bin (never deleted
        // for good without asking).
        public static string Send(string path)
        {
            if (string.IsNullOrEmpty(path) || (!Directory.Exists(path) && !File.Exists(path))) return null;
            if (BrowserSettings.TestDir != null)
            {
                if (!Path.GetFullPath(path).StartsWith(Path.GetFullPath(BrowserSettings.TestDir), StringComparison.OrdinalIgnoreCase)) return "not in the test folder";
                try { Directory.CreateDirectory(TestBin); var to = Path.Combine(TestBin, Path.GetFileName(path.TrimEnd('\\')) + "-" + DateTime.Now.Ticks); if (Directory.Exists(path)) Directory.Move(path, to); else File.Move(path, to); return null; }
                catch (Exception e) { return e.Message; }
            }
            if (Snap.On || BrowserSettings.Frozen) return "not in this mode";
            try
            {
                var op = new SHFILEOPSTRUCT { wFunc = FO_DELETE, pFrom = Path.GetFullPath(path) + "\0\0", fFlags = (ushort)(FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_SILENT | FOF_NOERRORUI | FOF_WANTNUKEWARNING) };
                var r = SHFileOperation(ref op);
                if (r != 0) return "Windows said " + r;
                if (op.fAnyOperationsAborted || Directory.Exists(path) || File.Exists(path)) return "it was left where it is";
                return null;
            }
            catch (Exception e) { return e.Message; }
        }
    }

    public static partial class Program
    {
        // profiles.json as it is now (this process's copy is replaced); a snapshot keeps its made-up list
        public static ProfileStore ReloadProfiles()
        {
            if (Snap.On || BrowserSettings.Frozen) return Profiles;
            string why; var s = ProfileStore.LoadChecked(out why);
            if (s != null) Profiles = s;
            return Profiles;
        }
        // the list changed (here or in another profile's process): chips, buttons, titles, jump list and open Settings pages redraw;
        // tellOthers: the other running profiles are told on their pipes ("profiles-changed")
        public static int ProfileBroadcasts, ProfileChangesHeard;
        public static void ProfilesChangedHere(bool tellOthers = true)
        {
            ReloadProfiles();
            foreach (var x in Windows.ToList()) { if (x.Gone) continue; try { x.ProfileChrome(); if (x.Tabs.Any(t => t.Url == Omni.SettingsUrl)) x.ReloadSettings(); } catch { } }
            if (!tellOthers || Profiles == null) return;
            var others = Profiles.Items.Select(p => p.Id).Where(id => id != BrowserSettings.ProfileId).ToList();
            ProfileBroadcasts++;
            Task.Run(() => { foreach (var id in others) try { if (Family.Running(PipeApp(id))) Family.Send(PipeApp(id), "profiles-changed", 3000); } catch { } });
        }
        // how a profile's process is started: a test run's child gets the same test folder and off-screen switch, set here explicitly
        public static ProcessStartInfo ProfileStartInfo(string args)
        {
            var psi = new ProcessStartInfo(ExePath, args) { UseShellExecute = false };
            if (BrowserSettings.TestDir != null)
            {
                psi.EnvironmentVariables["HALLOW_BROWSER_TESTDIR"] = BrowserSettings.TestDir;
                if (BrowserSettings.Offscreen) psi.EnvironmentVariables["HALLOW_BROWSER_OFFSCREEN"] = "1";
            }
            return psi;
        }
        // a started profile answers on its pipe (or handed over to one that was already starting: exit code 0); otherwise lateFail
        // hears why - it closed while starting, or never answered
        public static void WatchLaunch(Process proc, ProfileInfo p, Action<string> lateFail, int timeoutMs = 45000)
        {
            var name = p.Name; var pipe = PipeApp(p.Id);
            Task.Run(() =>
            {
                var sw = Stopwatch.StartNew(); string why = null;
                try
                {
                    while (true)
                    {
                        if (Family.Running(pipe)) return;
                        if (proc.HasExited)
                        {
                            if (proc.ExitCode == 0) return;
                            why = "The " + name + " profile closed while it was starting (" + (proc.ExitCode == 2 ? "the page engine, Microsoft Edge WebView2, isn't installed" : "exit code " + proc.ExitCode) + ").";
                            break;
                        }
                        if (sw.ElapsedMilliseconds > timeoutMs) { why = "The " + name + " profile didn't open - it's still starting or stuck. Try again in a moment."; break; }
                        Thread.Sleep(250);
                    }
                }
                catch (Exception e) { why = "The " + name + " profile didn't open: " + e.Message; }
                finally { try { proc.Dispose(); } catch { } }
                LastLateFail = why;
                if (why != null && lateFail != null) lateFail(why);
            });
        }
        public static string LastLateFail;
        // at a start with nothing else running: a removed profile's page-engine folders go to the Recycle Bin (the engine keeps them open
        // while it runs, so this waits for a start when no profile's process is running)
        public static int CleanedProfiles;
        public static void CleanupRemovedProfiles()
        {
            var s = Profiles; if (s == null || s.PendingRemove == null || s.PendingRemove.Count == 0 || Snap.On || BrowserSettings.Frozen) return;
            if (s.Items.Select(x => x.Id).Concat(s.PendingRemove).Where(id => id != BrowserSettings.ProfileId).Any(id => Family.Running(PipeApp(id)))) return;
            var done = new List<string>();
            foreach (var id in s.PendingRemove.ToList())
            {
                bool ok = true;
                foreach (var wv in new[] { "Hallow_" + id, BrowserWindow.PrivateProfile + "_" + id }) ok &= RecycleBin.Send(BrowserSettings.EngineProfileFolder(wv)) == null;
                if (ok) done.Add(id);
            }
            if (done.Count == 0) return;
            if (ProfileStore.Update(x => { if (x.PendingRemove != null) x.PendingRemove.RemoveAll(done.Contains); return null; }) == null) CleanedProfiles += done.Count;
        }
    }

    public partial class BrowserWindow
    {
        // ---- switching: this window's profile comes forward; another one's window opens (or comes forward); a failure is said
        public void SwitchToProfile(string id)
        {
            if (id == BrowserSettings.ProfileId) { Bring(); return; }
            var p = Program.ReloadProfiles() == null ? null : Program.Profiles.Find(id);
            if (!Program.LaunchProfile(id, null, null, LateLaunchFail)) { Toast(Program.LaunchError ?? "Couldn't open that profile.", 7); return; }
            Toast("Opening the " + (p != null ? p.Name : id) + " profile in its own window...", 3);
        }
        public void LateLaunchFail(string why) { Dispatcher.BeginInvoke(new Action(() => { if (!Gone) Toast(why, 9); })); }

        // ---- Settings, opened at a section ("profiles") or a card's section; an open Settings tab is reused, the search is cleared
        public static string SectionFor(string which)
        {
            if (string.IsNullOrWhiteSpace(which)) return null;
            var sec = SettingsLayout.Sections.FirstOrDefault(s => string.Equals(s, which.Trim(), StringComparison.OrdinalIgnoreCase));
            return sec ?? SettingsLayout.SectionOf(which.Trim());
        }
        public string LastSettingsSection;
        public void ShowSettingsSection(string which)
        {
            var sec = SectionFor(which);
            SettingsQuery = null;
            var t = Tabs.FirstOrDefault(x => x.Url == Omni.SettingsUrl);
            if (t == null) NewTab(Omni.SettingsUrl, true); else Activate(t);
            Bring();
            var pg = SettingsPg; if (pg == null || sec == null) return;
            if (!string.IsNullOrEmpty(pg.Box.Text)) pg.Box.Text = "";   // everything shown again
            FrameworkElement head; if (!pg.Heads.TryGetValue(sec, out head)) return;
            LastSettingsSection = sec;
            SettingsLayout.ScrollTo(pg, head);
            var first = pg.Cards.FirstOrDefault(c => c.Section == sec);
            if (first != null) Dispatcher.BeginInvoke(new Action(() => { var b = FindTagged<Button>(first.Card, "add-profile"); if (b != null && sec == "Profiles") b.Focus(); else A11y.FocusFirst(first.Card); }), DispatcherPriority.Loaded);
        }
        public static T FindTagged<T>(DependencyObject root, string tag) where T : FrameworkElement
        {
            if (root == null) return null;
            var f = root as T; if (f != null && ((f.Tag as string) == tag || f.Name == tag)) return f;
            foreach (var c in LogicalTreeHelper.GetChildren(root)) { var d = c as DependencyObject; if (d == null) continue; var r = FindTagged<T>(d, tag); if (r != null) return r; }
            return null;
        }

        // ---- the small profile dialog: Add (then "Open it now") and Edit (rename, colour)
        public Window ProfileDialog;   // the one open now (tests drive it)
        public Window AddProfileDialog() { return ProfileDialogFor(null); }
        public Window EditProfileDialog(string id) { return ProfileDialogFor(id); }
        Window ProfileDialogFor(string id)
        {
            var store = Program.ReloadProfiles(); if (store == null) { Toast("The profile list isn't loaded.", 5); return null; }
            var p = id == null ? null : store.Items.FirstOrDefault(x => x.Id == id);
            if (id != null && p == null) { Toast("That profile isn't there any more.", 5); return null; }
            var dlg = MakeDialog(p == null ? "Add a profile" : "Edit profile");
            dlg.Content = ProfileEditPanel(p, store.Items.Count, (name, color) =>
            {
                if (p == null)
                {
                    ProfileInfo made = null;
                    var why = ProfileStore.Update(s => { var e = s.AddProblem(name); if (e != null) return e; made = s.Add(name, color); return made == null ? "That name can't be used." : null; });
                    if (why != null) return why;
                    Program.ProfilesChangedHere();
                    var m = made;
                    dlg.Content = ProfileReadyPanel(m, () => { dlg.Close(); SwitchToProfile(m.Id); }, dlg.Close);
                    A11y.FocusFirst((DependencyObject)dlg.Content);
                    return null;
                }
                var w2 = ProfileStore.Update(s => s.Rename(p.Id, name, color));
                if (w2 != null) return w2;
                Program.ProfilesChangedHere(); dlg.Close(); Toast("Saved.", 3); return null;
            }, dlg.Close);
            ShowProfileDialog(dlg);
            return dlg;
        }
        Window MakeDialog(string title)
        {
            var dlg = new Window { Owner = this, Title = title, Width = 400, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false };
            dlg.SetResourceReference(Window.BackgroundProperty, "Panel"); dlg.SetResourceReference(Window.ForegroundProperty, "Text"); Ui.DarkTitle(dlg);
            dlg.KeyDown += (a, b) => { if (b.Key == System.Windows.Input.Key.Escape) { dlg.Close(); b.Handled = true; } };
            return dlg;
        }
        void ShowProfileDialog(Window dlg)
        {
            if (ProfileDialog != null) try { ProfileDialog.Close(); } catch { }
            ProfileDialog = dlg; dlg.Closed += (a, b) => { if (ProfileDialog == dlg) ProfileDialog = null; };
            dlg.Loaded += (a, b) => { var box = FindTagged<TextBox>((DependencyObject)dlg.Content, "name"); if (box != null) { box.Focus(); box.SelectAll(); } else A11y.FocusFirst((DependencyObject)dlg.Content); };
            // tests (off-screen): shown off-screen and not modal, so the test can drive it on the pipe
            if (BrowserSettings.Offscreen) { dlg.WindowStartupLocation = WindowStartupLocation.Manual; dlg.Left = -32000; dlg.Top = -32000; dlg.ShowActivated = false; dlg.Show(); }
            else dlg.ShowDialog();
        }
        // name + colour; submit returns why it couldn't (shown under the box) or null
        public static StackPanel ProfileEditPanel(ProfileInfo p, int count, Func<string, string, string> submit, Action cancel)
        {
            var sp = new StackPanel { Margin = new Thickness(22, 20, 22, 20) };
            sp.Children.Add(Ui.T(p == null ? "Add a profile" : "Edit " + p.Name, 16, true, "Text", 4));
            sp.Children.Add(Ui.Muted(p == null ? "Like a separate browser: its own sign-ins, history, bookmarks and settings, in its own window." : "The name and colour show on its windows and in the profile button.", 12, 14));
            sp.Children.Add(Ui.Label("Name"));
            var box = new TextBox { Style = Ui.S("Field"), Height = 34, Padding = new Thickness(10, 0, 10, 0), VerticalContentAlignment = VerticalAlignment.Center, Text = p == null ? "" : p.Name, Name = "name", Tag = "e.g. Gaming, Work, Personal", MaxLength = 32 };   // Tag: the Field style's placeholder
            System.Windows.Automation.AutomationProperties.SetName(box, "Profile name");
            sp.Children.Add(box);
            var err = Ui.T("", 11.5, false, "AmberText", 0); err.Tag = "error"; err.Margin = new Thickness(0, 6, 0, 0); err.Visibility = Visibility.Collapsed; sp.Children.Add(err);
            var colLabel = Ui.Label("Colour"); colLabel.Margin = new Thickness(0, 14, 0, 8); sp.Children.Add(colLabel);
            string pick = p != null && ProfileStore.ValidColor(p.Color) ? p.Color.ToUpperInvariant() : ProfileStore.Colors[count % ProfileStore.Colors.Length];
            // the colours: round swatches, the picked one ringed (a ring in the text colour - no accent)
            var row = new WrapPanel(); var rings = new List<Tuple<string, Border>>();
            Action paint = () => { foreach (var r in rings) { if (string.Equals(r.Item1, pick, StringComparison.OrdinalIgnoreCase)) r.Item2.SetResourceReference(Border.BorderBrushProperty, "Text"); else r.Item2.BorderBrush = Brushes.Transparent; } };
            for (int i = 0; i < ProfileStore.Colors.Length; i++)
            {
                var c = ProfileStore.Colors[i]; var col = (Color)ColorConverter.ConvertFromString(c);
                var ring = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(2), Padding = new Thickness(3), Child = new Border { CornerRadius = new CornerRadius(9), Background = new SolidColorBrush(col) } };
                var sw = new Button { Content = ring, Style = Ui.S("Ghost"), Width = 34, Height = 34, Padding = new Thickness(0), Margin = new Thickness(0, 0, 4, 0), Tag = "color:" + c, ToolTip = ProfileStore.ColorNames[i] };
                System.Windows.Automation.AutomationProperties.SetName(sw, ProfileStore.ColorNames[i]);
                sw.Click += (a, b) => { pick = c; paint(); };
                rings.Add(Tuple.Create(c, ring)); row.Children.Add(sw);
            }
            paint();
            row.Tag = (Func<string>)(() => pick);   // the picked colour (tests, snapshots)
            row.Name = "colors";
            sp.Children.Add(row);
            Action go = () =>
            {
                var why = submit(box.Text, pick);
                if (why != null) { err.Text = why; err.Visibility = Visibility.Visible; box.Focus(); box.SelectAll(); }
            };
            box.KeyDown += (a, b) => { if (b.Key == System.Windows.Input.Key.Enter) { go(); b.Handled = true; } };
            var ok = Ui.Btn(p == null ? "Add profile" : "Save", go, true, p == null ? "user-plus" : null); ok.Tag = "ok";
            var no = Ui.Btn("Cancel", cancel); no.Tag = "cancel";
            var btns = Ui.Row(ok, no); btns.Margin = new Thickness(0, 20, 0, 0); sp.Children.Add(btns);
            return sp;
        }
        public static StackPanel ProfileReadyPanel(ProfileInfo p, Action open, Action later)
        {
            var sp = new StackPanel { Margin = new Thickness(22, 20, 22, 20) };
            var col = ProfileColor(p);
            var dot = new System.Windows.Shapes.Ellipse { Width = 14, Height = 14, Fill = new SolidColorBrush(col), Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            var t = Ui.T(p.Name + " is ready", 16, true, "Text"); t.Tag = "ready"; t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis;
            var head = Ui.Row(dot, t); head.Margin = new Thickness(0, 0, 0, 6); sp.Children.Add(head);
            sp.Children.Add(Ui.Muted("It opens in its own window, with its own sign-ins, history and settings. Switch any time with the profile button in the toolbar.", 12, 0));
            var o = Ui.Btn("Open it now", open, true, "up-right-from-square"); o.Tag = "open";
            var l = Ui.Btn("Not now", later); l.Tag = "later";
            var btns = Ui.Row(o, l); btns.Margin = new Thickness(0, 20, 0, 0); sp.Children.Add(btns);
            return sp;
        }

        // ---- --snap: the dialogs drawn over the page (made-up profiles from SnapProfiles; nothing is saved or started)
        public void SnapProfileDialog1282(string stage)
        {
            var store = Program.Profiles ?? SnapProfiles(); StackPanel panel;
            Func<string, string, string> none = (a, b) => null;
            switch (stage)
            {
                case "add-taken":
                    panel = ProfileEditPanel(null, store.Items.Count, none, () => { });
                    FindTagged<TextBox>(panel, "name").Text = "Gaming";
                    var err = FindTagged<TextBlock>(panel, "error"); err.Text = store.AddProblem("Gaming"); err.Visibility = Visibility.Visible;
                    break;
                case "ready": panel = ProfileReadyPanel(new ProfileInfo { Id = "streaming", Name = "Streaming", Color = "#EC4899" }, () => { }, () => { }); break;
                case "edit": panel = ProfileEditPanel(store.Find("gaming"), store.Items.Count, none, () => { }); break;
                case "remove": panel = RemovePanel(store.Find("work"), r => { }, () => { }); break;
                default:
                    panel = ProfileEditPanel(null, store.Items.Count, none, () => { });
                    FindTagged<TextBox>(panel, "name").Text = "Streaming";
                    var pink = panel.Children.OfType<WrapPanel>().SelectMany(x => x.Children.OfType<Button>()).FirstOrDefault(b => (b.Tag as string) == "color:#EC4899");
                    if (pink != null) pink.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                    break;
            }
            var f = Ui.Flyout(panel, 400); f.Padding = new Thickness(0); f.HorizontalAlignment = HorizontalAlignment.Center; f.VerticalAlignment = VerticalAlignment.Top; f.Margin = new Thickness(0, 110, 0, 0); f.Tag = "mock"; Grid.SetColumnSpan(f, 3);
            content.Children.Add(f);
        }

        // ---- Remove: asks first; the profile's files go to the Recycle Bin (ticked) or stay where they are
        public Window RemoveProfileDialog(string id)
        {
            var store = Program.ReloadProfiles();
            var p = store == null ? null : store.Items.FirstOrDefault(x => x.Id == id);
            var block = RemoveBlocked(p);
            if (block != null) { Toast(block, 7); return null; }
            var dlg = MakeDialog("Remove a profile");
            dlg.Content = RemovePanel(p, recycle => { dlg.Close(); var msg = RemoveProfile(p.Id, recycle); Toast(msg, 10); }, dlg.Close);
            ShowProfileDialog(dlg);
            return dlg;
        }
        public static string RemoveBlocked(ProfileInfo p)
        {
            if (p == null) return "That profile isn't there any more.";
            if (p.Id == ProfileStore.DefaultId) return "The Default profile can't be removed.";
            if (p.Id == BrowserSettings.ProfileId) return "This window is the " + p.Name + " profile - remove it from another profile's window.";
            if (!Snap.On && Family.Running(Program.PipeApp(p.Id))) return "Close the " + p.Name + " profile's windows first, then remove it.";
            return null;
        }
        public static StackPanel RemovePanel(ProfileInfo p, Action<bool> remove, Action cancel)
        {
            var sp = new StackPanel { Margin = new Thickness(22, 20, 22, 20) };
            sp.Children.Add(Ui.T("Remove the " + p.Name + " profile?", 16, true, "Text", 6));
            sp.Children.Add(Ui.Muted("It leaves the profile list, the profile button and the jump list. Your other profiles aren't touched.", 12, 12));
            var bin = Ui.Switch("Move its data to the Recycle Bin", "Its sign-ins and cookies, history, bookmarks, panels and settings (Profiles\\" + p.Id + "). You can restore the files from the Recycle Bin. The page engine's part follows the next time Hallow Browser starts with all its windows closed. Off: the files stay where they are.", true, on => { });
            bin.Tag = "recycle"; sp.Children.Add(bin);
            var ok = Ui.Btn("Remove", () => remove(bin.IsChecked == true), true, "trash-can"); ok.Tag = "remove";
            var no = Ui.Btn("Cancel", cancel); no.Tag = "cancel";
            var btns = Ui.Row(ok, no); btns.Margin = new Thickness(0, 18, 0, 0); sp.Children.Add(btns);
            return sp;
        }
        // what Remove does (the dialog's button; tests call it too); the answer is what's said to you
        public static string RemoveProfile(string id, bool recycle)
        {
            var p0 = Program.ReloadProfiles() == null ? null : Program.Profiles.Items.FirstOrDefault(x => x.Id == id);
            var block = RemoveBlocked(p0); if (block != null) return block;
            var name = p0.Name;
            var why = ProfileStore.Update(s =>
            {
                var x = s.Items.FirstOrDefault(y => y.Id == id); if (x == null) return "That profile isn't there any more.";
                s.Items.Remove(x);
                if (recycle) { if (s.PendingRemove == null) s.PendingRemove = new List<string>(); if (!s.PendingRemove.Contains(id)) s.PendingRemove.Add(id); }
                return null;
            });
            if (why != null) return why;
            Program.ProfilesChangedHere();
            if (!recycle) return "Removed " + name + " from your profiles. Its files stay in Profiles\\" + id + " (in the data folder) and the page engine's folder - nothing was deleted.";
            var errs = new List<string>();
            foreach (var d in new[] { Path.Combine(BrowserSettings.RootDir, "Profiles", id), Path.Combine(BrowserSettings.RootLocalDir, "Profiles", id) })
            { var e = RecycleBin.Send(d); if (e != null) errs.Add(e); }
            if (errs.Count > 0) return "Removed " + name + " from your profiles, but some of its files couldn't go to the Recycle Bin (" + string.Join("; ", errs) + ") - they're still in Profiles\\" + id + ".";
            return "Removed " + name + ". Its files are in the Recycle Bin; its sign-ins and cookies (the page engine's part) follow the next time Hallow Browser starts with all its windows closed.";
        }
    }
}
