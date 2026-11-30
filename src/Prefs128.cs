// Hallow Browser 1.28 - the new tab page and your preferences as ONE small file you can move between PCs:
//  - Export / Import (Settings > Sync > New tab and settings file): the new tab's layout (look, background choice, clock, search,
//    shortcuts with their icons, rows, widgets and their order, hidden tiles, weather city) and the browser's preferences (search engine,
//    privacy switches, look, gaming-light, sidebar, tabs, reader, Twitch...). Import shows what's in the file and asks first; what you
//    had is kept (prefs-before-import.hbprefs) and "Undo last import" puts it back.
//  - Optional "Keep them the same on my PCs" (OFF by default): the same single file in a folder you pick - the family's OneDrive way
//    (Hallow Financials' phone copy, Hallow Keys' sync folder): OneDrive (or Dropbox, Syncthing, a NAS) carries the file, there's no
//    Hallow server. The newest change wins, as a whole: a PC that changed its layout or preferences writes the file; a PC that finds a
//    newer file than its own last change takes it (keeping what it had for Undo). Checked when the browser starts, every 2 minutes and
//    when you click Sync now. A profile other than Default uses its own sub-folder (as 1.6's sync does).
// NEVER in the file: passwords, cookies, Hallow Keys data, history, open tabs, translation / assistant keys, the sync password, your own
// background picture (it stays on its PC - the file says "your picture" and another PC keeps its own or falls back to the gradient),
// the notes widget's notes, window sizes and per-PC choices (RAM / CPU limiters, UI scale). Only the keys listed below are read from a
// file; anything else in it is ignored, and every value goes through the same checks as settings.json (Fix).
// Plain JSON (it holds nothing secret): {"app":"Hallow Browser","kind":"settings","format":1,"version","changed":<ms UTC>,"pc",
// "newtab":{...},"prefs":{...}}.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace HallowBrowser
{
    public partial class BrowserSettings
    {
        [DataMember] public bool PrefsSyncOn;          // 1.28: keep the new tab and settings the same through a folder (OFF by default)
        [DataMember] public string PrefsSyncFolder;    // 1.28: that folder (OneDrive, Dropbox, Syncthing, a NAS share...)
        [DataMember] public long PrefsChanged;         // 1.28: when this PC's layout / preferences last changed (ms UTC) - the "newest wins" clock
        [DataMember] public string PrefsHash;          // 1.28: what they were then (to notice a change)
        [DataMember] public string PrefsNote;          // 1.28: the last sync's words
    }

    public class PrefsData
    {
        public long Changed; public string Pc, Version;
        public Dictionary<string, object> NewTab = new Dictionary<string, object>(), Prefs = new Dictionary<string, object>();
        public int Shortcuts { get { object o; return NewTab.TryGetValue("NewTabPinned", out o) && o is System.Collections.ICollection ? ((System.Collections.ICollection)o).Count : 0; } }
    }

    public static class PrefsFile
    {
        public const string FileName = "Hallow Browser settings.hbprefs", Extension = ".hbprefs";
        public const int Format = 1, MaxBytes = 1024 * 1024;
        static readonly JavaScriptSerializer js = new JavaScriptSerializer { MaxJsonLength = 4 * 1024 * 1024 };
        // the new tab page's layout
        public static readonly string[] NewTabKeys = {
            "NtTheme", "NtDensity", "NtAlign", "NtBrand", "NtBg", "NtGradient", "NtBgGame", "NtBgBlur", "NtBgDim", "NtClockFormat", "NtSeconds", "NtDate", "NtGreeting",
            "NtSearch", "NtSearchCustom", "NtSuggest", "NtTopFill", "NtRows", "NtWidgets", "NtWeatherCity", "NtWeatherUnits",
            "NewTabTopSites", "NewTabClock", "NewTabFamily", "NewTabHallow", "GameCorner", "NewTabPinned", "NewTabHidden" };
        // the browser's preferences (what 1.3's sync already treats as safe to share, and a few more switches)
        public static readonly string[] PrefKeys = {
            "Search", "RestoreSession", "ClearOnExit", "BlockThirdPartyCookies", "DoNotTrack", "StrictTracking", "PageColors", "Look", "UseHallowAccent",
            "GameLight", "SleepMinutes", "Preconnect", "KeysOn", "ShieldAutoUpdate", "SidebarOn", "SidebarSleepMinutes", "LiveOn", "LiveChannels",
            "BandwidthKBps", "BandwidthGameOnly", "VerticalTabs", "VTabsCollapsed", "SidebarSide", "ReaderFontSize", "ReaderWidth", "KeepHistory",
            "BookmarksBar", "TwitchAds", "TwitchAllow", "HttpsOnly", "SearchSuggest", "ForceDark", "TabPreviews", "Sounds" };
        public static FieldInfo Field(string n) { return typeof(BrowserSettings).GetField(n, BindingFlags.Public | BindingFlags.Instance); }

        static Dictionary<string, object> Values(BrowserSettings s, string[] keys)
        {
            var d = new Dictionary<string, object>();
            foreach (var k in keys) { var f = Field(k); if (f != null) d[k] = js.Deserialize<object>(js.Serialize(f.GetValue(s))); }   // a plain copy (lists of shortcuts included)
            return d;
        }
        // what's compared to notice a change (the content only, not when or where)
        public static string Hash(BrowserSettings s)
        {
            var text = js.Serialize(new SortedDictionary<string, object>(Values(s, NewTabKeys.Concat(PrefKeys).ToArray()), StringComparer.Ordinal));
            using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(text)), 0, 16).Replace("-", "").ToLowerInvariant();
        }
        public static string Build(BrowserSettings s, long changed, string pc)
        {
            return js.Serialize(new Dictionary<string, object> { { "app", "Hallow Browser" }, { "kind", "settings" }, { "format", Format }, { "version", Program.Version },
                { "changed", changed }, { "pc", pc }, { "newtab", Values(s, NewTabKeys) }, { "prefs", Values(s, PrefKeys) } });
        }
        // null + why when it isn't one of ours (or is from a newer format)
        public static PrefsData Parse(string text, out string why)
        {
            why = null;
            if (string.IsNullOrEmpty(text) || text.Length > MaxBytes) { why = "That file is empty or too big to be a settings file."; return null; }
            Dictionary<string, object> d; try { d = js.Deserialize<Dictionary<string, object>>(text); } catch { d = null; }
            Func<string, object> V = k => { object o; return d != null && d.TryGetValue(k, out o) ? o : null; };
            if (d == null || V("app") as string != "Hallow Browser" || V("kind") as string != "settings") { why = "That isn't a Hallow Browser settings file."; return null; }
            int fmt; try { fmt = Convert.ToInt32(V("format")); } catch { fmt = 0; }
            if (fmt < 1) { why = "That isn't a Hallow Browser settings file."; return null; }
            if (fmt > Format) { why = "That file is from a newer Hallow Browser - update this one first."; return null; }
            long ch; try { ch = Convert.ToInt64(V("changed")); } catch { ch = 0; }
            var p = new PrefsData { Changed = ch, Pc = Clean(V("pc") as string, 40), Version = Clean(V("version") as string, 12) };
            var nt = V("newtab") as Dictionary<string, object>; var pr = V("prefs") as Dictionary<string, object>;
            if (nt != null) foreach (var k in NewTabKeys) { object o; if (nt.TryGetValue(k, out o)) p.NewTab[k] = o; }   // only the keys we know
            if (pr != null) foreach (var k in PrefKeys) { object o; if (pr.TryGetValue(k, out o)) p.Prefs[k] = o; }
            if (p.NewTab.Count == 0 && p.Prefs.Count == 0) { why = "That settings file is empty."; return null; }
            return p;
        }
        static string Clean(string s, int max) { if (string.IsNullOrWhiteSpace(s)) return null; s = new string(s.Where(c => !char.IsControl(c)).ToArray()).Trim(); return s.Length > max ? s.Substring(0, max) : s; }
        // puts the file's values in (each through its own type; a value of the wrong type is skipped) and runs the usual checks.
        // Your own background picture stays on this PC: "image" without one here falls back to the gradient (Fix125).
        public static int Apply(BrowserSettings s, PrefsData p)
        {
            int n = 0;
            foreach (var kv in p.NewTab.Concat(p.Prefs))
            {
                var f = Field(kv.Key); if (f == null) continue;
                try
                {
                    if (!Fits(kv.Value, f.FieldType)) continue;   // "yes" for a switch, "7" for a number... skipped, not guessed
                    var v = js.Deserialize(js.Serialize(kv.Value), f.FieldType);
                    if (v == null && f.FieldType.IsValueType) continue;
                    f.SetValue(s, v); n++;
                }
                catch { }
            }
            s.Fix();
            return n;
        }
        static bool Fits(object v, Type t)
        {
            if (t == typeof(bool)) return v is bool;
            if (t == typeof(int) || t == typeof(long) || t == typeof(double)) return v is int || v is long || v is decimal || v is double;
            if (t == typeof(string)) return v == null || v is string;
            if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(List<>)) return v == null || v is System.Collections.ArrayList || v is object[];
            return true;
        }
        // the few words the Import question shows
        public static string Summary(PrefsData p)
        {
            var parts = new List<string>();
            parts.Add(p.Shortcuts == 1 ? "1 shortcut" : p.Shortcuts + " shortcuts");
            object bg; if (p.NewTab.TryGetValue("NtBg", out bg) && bg is string) parts.Add((string)bg == "image" ? "your own picture (it stays on its PC - here: the gradient, or this PC's picture)" : (string)bg == "game" ? "a game's art" : (string)bg == "plain" ? "a plain background" : "a Hallow gradient");
            object cf; if (p.NewTab.TryGetValue("NtClockFormat", out cf) && cf is string) parts.Add((string)cf == "24" ? "24-hour clock" : (string)cf == "12" ? "12-hour clock" : "Windows' clock format");
            parts.Add(p.Prefs.Count + " preferences");
            return string.Join(", ", parts);
        }
        public static string When(long ms) { return ms <= 0 ? "an unknown time" : DateTimeOffset.FromUnixTimeMilliseconds(ms).LocalDateTime.ToString("d MMM yyyy, HH:mm"); }

        // ---- the file in a folder: written whole (a temp file, then replace), retried while a cloud client holds it
        public static void Write(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var tmp = path + ".tmp";
            for (int i = 0; ; i++)
            {
                try { File.WriteAllText(tmp, text, new UTF8Encoding(false)); if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path); return; }
                catch { if (i >= 5) throw; Thread.Sleep(200); }
            }
        }
        public static string Read(string path)
        {
            for (int i = 0; ; i++)
            {
                try
                {
                    if (!File.Exists(path)) return null;
                    if (new FileInfo(path).Length > MaxBytes) return "";
                    using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var r = new StreamReader(fs)) return r.ReadToEnd();
                }
                catch { if (i >= 3) return null; Thread.Sleep(200); }
            }
        }
        public static string BackupPath { get { return Path.Combine(BrowserSettings.Dir, "prefs-before-import.hbprefs"); } }
    }

    // ---- "newest wins": what one sync check does
    public static class PrefsSync
    {
        // local = this PC's last change (ms) and content hash; file = the folder's copy (null = none / unreadable)
        // -> "write" (ours is newer or the folder has none), "take" (the folder's is newer and different), "same"
        public static string Decide(long localChanged, string localHash, PrefsData file, string fileHash)
        {
            if (file == null) return "write";
            if (fileHash == localHash) return "same";
            if (file.Changed > localChanged) return "take";
            return "write";
        }
        // the hash of a file's content as it would be here (applied to a copy of these settings)
        public static string HashOf(BrowserSettings s, PrefsData p)
        {
            var copy = BrowserSettings.CopyOf(s); PrefsFile.Apply(copy, p); return PrefsFile.Hash(copy);
        }
    }

    public partial class BrowserSettings
    {
        public static BrowserSettings CopyOf(BrowserSettings s)
        {
            using (var m = new MemoryStream())
            {
                var ser = new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(BrowserSettings));
                ser.WriteObject(m, s); m.Position = 0; return (BrowserSettings)ser.ReadObject(m);
            }
        }
    }

    public partial class BrowserWindow
    {
        public static string PrefsSyncPath(string folder) { var f = SyncFolderFor(folder); return string.IsNullOrEmpty(f) ? null : Path.Combine(f, PrefsFile.FileName); }
        // notices a change of the layout / preferences on this PC (the clock of "newest wins")
        public void NotePrefsChange()
        {
            var h = PrefsFile.Hash(S);
            if (S.PrefsHash == null) { S.PrefsHash = h; S.PrefsChanged = 1; S.Save(); }   // never looked before: "older than anything" - a PC that joins takes the file that's there
            else if (h != S.PrefsHash) { S.PrefsHash = h; S.PrefsChanged = Math.Max(NowMs, S.PrefsChanged + 1); S.Save(); }   // never older than what it replaced (another PC's clock may run ahead)
        }
        // after a file's values went in: the theme, every window and the new tab page
        void PrefsApplied()
        {
            S.PrefsHash = PrefsFile.Hash(S); S.Save();
            try { Program.ReloadTheme(); } catch { }
            NewTabChanged();
        }
        public static long NowMs { get { return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(); } }
        long PrefsStamp() { if (S.PrefsChanged <= 1) { S.PrefsChanged = Math.Max(NowMs, S.PrefsChanged + 1); S.Save(); } return S.PrefsChanged; }   // the first time this PC's copy goes out, it's "now"
        public static int PrefsSyncs;   // tests
        DispatcherTimer prefsTimer; bool prefsBusy;
        public void StartPrefsSync()
        {
            if (snap || Private || (Program.First != this && !IsPrimary)) return;   // the first normal window (or the one that took over) checks for all of them
            if (prefsTimer == null) { prefsTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMinutes(2) }; prefsTimer.Tick += (a, b) => { var _ = SyncPrefsNow(false); }; }
            if (S.PrefsSyncOn && !string.IsNullOrEmpty(S.PrefsSyncFolder)) { prefsTimer.Start(); var _ = SyncPrefsNow(false); } else prefsTimer.Stop();
        }
        // one check: write ours, take the folder's, or nothing. Returns what happened (for Sync now and the tests).
        public async Task<string> SyncPrefsNow(bool manual)
        {
            if (prefsBusy) return "busy";
            if (!S.PrefsSyncOn || string.IsNullOrEmpty(S.PrefsSyncFolder)) return "off";
            var path = PrefsSyncPath(S.PrefsSyncFolder);
            if (!Directory.Exists(S.PrefsSyncFolder)) { PrefsSyncNoted("The folder isn't there right now (" + S.PrefsSyncFolder + ")", manual, false); return "nofolder"; }
            prefsBusy = true;
            try
            {
                NotePrefsChange();
                var localHash = S.PrefsHash; var localChanged = S.PrefsChanged;
                var text = await Task.Run(() => PrefsFile.Read(path));
                string why = null; var file = string.IsNullOrEmpty(text) ? null : PrefsFile.Parse(text, out why);
                if (text != null && file == null && text.Length > 0) { PrefsSyncNoted("The file in the folder can't be read: " + why, manual, false); return "bad"; }
                var fileHash = file == null ? null : PrefsSync.HashOf(S, file);
                var what = PrefsSync.Decide(localChanged, localHash, file, fileHash);
                PrefsSyncs++;
                if (what == "write")
                {
                    var outText = PrefsFile.Build(S, PrefsStamp(), Environment.MachineName);
                    await Task.Run(() => PrefsFile.Write(path, outText));
                    PrefsSyncNoted("Saved this PC's new tab and settings to the folder", manual, true);
                }
                else if (what == "take")
                {
                    try { PrefsFile.Write(PrefsFile.BackupPath, PrefsFile.Build(S, S.PrefsChanged, Environment.MachineName)); } catch { }   // Undo puts it back
                    PrefsFile.Apply(S, file); S.PrefsChanged = file.Changed; PrefsApplied();
                    PrefsSyncNoted("Took the newer new tab and settings" + (file.Pc != null ? " from " + file.Pc : "") + " (" + PrefsFile.When(file.Changed) + ")", true, true);
                }
                else PrefsSyncNoted("Up to date", manual, true);
                return what;
            }
            catch (Exception e) { PrefsSyncNoted("Couldn't sync the settings file: " + e.Message, manual, false); return "error"; }
            finally { prefsBusy = false; }
        }
        TextBlock prefsNoteBlock;
        void PrefsSyncNoted(string words, bool toast, bool good)
        {
            S.PrefsNote = DateTime.Now.ToString("HH:mm") + " - " + words; S.Save();
            if (toast) Toast(words + ".", 5);
            if (prefsNoteBlock != null) { prefsNoteBlock.Text = "Last check: " + S.PrefsNote; prefsNoteBlock.SetResourceReference(TextBlock.ForegroundProperty, good ? "GreenText" : "AmberText"); }
        }

        // ---- Export / Import / Undo
        public string ExportPrefs(string path)
        {
            try { NotePrefsChange(); PrefsFile.Write(path, PrefsFile.Build(S, PrefsStamp(), Environment.MachineName)); return null; }
            catch (Exception e) { return "Couldn't save the file: " + e.Message; }
        }
        // the file's values in place of yours (what you had is kept for Undo)
        public string ImportPrefs(PrefsData p)
        {
            try { PrefsFile.Write(PrefsFile.BackupPath, PrefsFile.Build(S, S.PrefsChanged, Environment.MachineName)); } catch (Exception e) { return "Couldn't keep your current settings for Undo, so nothing was changed: " + e.Message; }
            PrefsFile.Apply(S, p);
            S.PrefsChanged = Math.Max(NowMs, S.PrefsChanged + 1);   // an import is a change made on this PC now (it reaches your other PCs when sync is on)
            PrefsApplied();
            return null;
        }
        public string UndoImport()
        {
            string why; var text = PrefsFile.Read(PrefsFile.BackupPath);
            var p = string.IsNullOrEmpty(text) ? null : PrefsFile.Parse(text, out why);
            if (p == null) return "There's no import to undo.";
            PrefsFile.Apply(S, p); S.PrefsChanged = Math.Max(NowMs, S.PrefsChanged + 1); PrefsApplied();
            try { File.Delete(PrefsFile.BackupPath); } catch { }   // our own copy, used up
            return null;
        }
        void ExportPrefsDialog()
        {
            var d = new Microsoft.Win32.SaveFileDialog { Title = "Export the new tab and settings", FileName = "Hallow Browser settings" + PrefsFile.Extension, DefaultExt = PrefsFile.Extension, Filter = "Hallow Browser settings (*.hbprefs)|*.hbprefs" };
            if (d.ShowDialog(this) != true) return;
            var why = ExportPrefs(d.FileName);
            Toast(why ?? "Saved. Import it in Hallow Browser on your other PC (Settings > Sync).", 6);
        }
        void ImportPrefsDialog()
        {
            var d = new Microsoft.Win32.OpenFileDialog { Title = "Import the new tab and settings", Filter = "Hallow Browser settings (*.hbprefs)|*.hbprefs|All files (*.*)|*.*" };
            if (d.ShowDialog(this) != true) return;
            string why; string text = null; try { text = new FileInfo(d.FileName).Length > PrefsFile.MaxBytes ? "" : File.ReadAllText(d.FileName); } catch (Exception e) { Toast("Couldn't read that file: " + e.Message, 6); return; }
            var p = PrefsFile.Parse(text, out why);
            if (p == null) { Toast(why, 6); return; }
            var dlg = new Window { Owner = this, Title = "Import the new tab and settings", Width = 440, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false };
            dlg.SetResourceReference(Window.BackgroundProperty, "Panel"); dlg.SetResourceReference(Window.ForegroundProperty, "Text"); Ui.DarkTitle(dlg);
            dlg.Content = ImportPanel(p, () => { dlg.Close(); var e = ImportPrefs(p); if (e != null) Toast(e, 7); else ToastWith("Imported the new tab and settings.", 8, Tuple.Create<string, string, Action>("Undo", "rotate-left", () => { var u = UndoImport(); Toast(u ?? "Put back what you had.", 5); })); }, dlg.Close);
            dlg.ShowDialog();
        }
        // the question (also drawn on its own for the snapshots)
        public static StackPanel ImportPanel(PrefsData p, Action import, Action cancel)
        {
            var sp = new StackPanel { Margin = new Thickness(20) };
            sp.Children.Add(Ui.T("Use these settings?", 16, true, null, 6));
            sp.Children.Add(Ui.Muted("From " + (p.Pc ?? "another PC") + ", saved " + PrefsFile.When(p.Changed) + (p.Version != null ? " (Hallow Browser " + p.Version + ")" : "") + ".", 12, 8));
            sp.Children.Add(Ui.T(PrefsFile.Summary(p) + ".", 12.5, false, null, 8));
            sp.Children.Add(Ui.Muted("They replace this PC's new tab layout and preferences. What you have now is kept, so Undo puts it back. Passwords, cookies, history and open tabs are never in this file.", 11.5, 14));
            sp.Children.Add(Ui.Row(Ui.Btn("Import", import, true, "file-import"), Ui.Btn("Cancel", cancel)));
            return sp;
        }

        // ---- Settings > Sync > New tab and settings file
        public UIElement[] PrefsSettings128()
        {
            var items = new List<UIElement>();
            items.Add(Ui.Muted("Your new tab page (shortcuts, background, clock, search, widgets) and your preferences as one small file - to set up another PC the same way. Never passwords, cookies, history or open tabs.", 12, 8));
            items.Add(Ui.Row(Ui.Btn("Export...", ExportPrefsDialog, false, "file-export"), Ui.Btn("Import...", ImportPrefsDialog, false, "file-import"),
                Ui.Btn("Undo last import", () => { var u = UndoImport(); Toast(u ?? "Put back what you had before the last import.", 5); }, false, "rotate-left")));
            items.Add(new Border { Height = 12 });
            var folderText = Ui.Muted(string.IsNullOrEmpty(S.PrefsSyncFolder) ? "No folder picked yet." : "Folder: " + S.PrefsSyncFolder, 12, 6);
            CheckBox on = null;
            on = Ui.Switch("Keep them the same on my PCs", "Off by default. One file in a folder every PC sees - your OneDrive folder, like the other Hallow apps (or Dropbox, Syncthing, a NAS share). The newest change wins.", S.PrefsSyncOn, v =>
            {
                if (v && string.IsNullOrEmpty(S.PrefsSyncFolder) && !PickPrefsFolder(folderText)) { on.IsChecked = false; return; }
                S.PrefsSyncOn = v; S.Save(); StartPrefsSync();
            });
            items.Add(on);
            items.Add(folderText);
            items.Add(Ui.Row(Ui.Btn("Pick the folder...", () => { if (PickPrefsFolder(folderText)) StartPrefsSync(); }, false, "folder-open"), Ui.Btn("Sync now", () => { var _ = SyncPrefsNow(true); }, false, "arrows-rotate")));
            prefsNoteBlock = Ui.Muted("Last check: " + (S.PrefsNote ?? "never"), 12, 0); items.Add(prefsNoteBlock);
            return items.ToArray();
        }
        // the family's OneDrive folder is offered first (OneDrive\Hallow when it's there, else OneDrive itself, else this browser's sync folder)
        public static string SuggestedPrefsFolder(string syncFolder, string oneDrive)
        {
            if (!string.IsNullOrEmpty(syncFolder) && Directory.Exists(syncFolder)) return syncFolder;
            if (!string.IsNullOrEmpty(oneDrive) && Directory.Exists(oneDrive)) { var h = Path.Combine(oneDrive, "Hallow"); return Directory.Exists(h) ? h : oneDrive; }
            return null;
        }
        bool PickPrefsFolder(TextBlock folderText)
        {
            using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = "The folder for the settings file (on every PC: the same OneDrive / Dropbox / Syncthing folder or NAS share)", ShowNewFolderButton = true })
            {
                var start = !string.IsNullOrEmpty(S.PrefsSyncFolder) && Directory.Exists(S.PrefsSyncFolder) ? S.PrefsSyncFolder : SuggestedPrefsFolder(S.SyncFolder, Environment.GetEnvironmentVariable("OneDrive"));
                if (start != null) d.SelectedPath = start;
                if (d.ShowDialog() != System.Windows.Forms.DialogResult.OK) return false;
                S.PrefsSyncFolder = d.SelectedPath; S.Save(); folderText.Text = "Folder: " + S.PrefsSyncFolder; return true;
            }
        }
    }
}
