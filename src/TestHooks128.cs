// Hallow Browser 1.28 - developer test commands (only with HALLOW_BROWSER_TESTDIR, like the others): Send to phone and the menus' rows,
// the new tab and settings file (export, import, undo - the same code the buttons run, without the file dialogs and the question) and its
// folder sync. Files only inside the test folder the test names.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Controls;

namespace HallowBrowser
{
    public static partial class TestHooks
    {
        static string V128(BrowserWindow w, string cmd, string arg)
        {
            string rest; var first = Split(arg, out rest);
            switch (cmd)
            {
                case "state":
                    return Program.OnUi(w, () => "ok " + js.Serialize(new Dictionary<string, object> {
                        { "sent", PhoneLink.Sent }, { "opened", PhoneLink.Opened }, { "toast", w.LastToast }, { "active", w.Active == null ? -1 : w.Tabs.IndexOf(w.Active) }, { "tabs", w.Tabs.Count },
                        { "syncOn", w.S.PrefsSyncOn }, { "syncFolder", w.S.PrefsSyncFolder }, { "changed", w.S.PrefsChanged }, { "note", w.S.PrefsNote }, { "syncs", BrowserWindow.PrefsSyncs },
                        { "NtClockFormat", w.S.NtClockFormat }, { "NtRows", w.S.NtRows }, { "NtBg", w.S.NtBg }, { "Search", w.S.Search }, { "SyncFolder", w.S.SyncFolder }, { "pinned", w.S.NewTabPinned.Count },
                        { "VerticalTabs", w.S.VerticalTabs }, { "UiScale", w.S.UiScale } }));
                case "send":      // Send to phone on the active tab (as the menu)
                    return Async(w, async () => "ok " + await w.SendToPhone(w.Active));
                case "rows":      // the labels of the active tab's right-click rows and of More tools
                    return Program.OnUi(w, () =>
                    {
                        var tab = w.TabMenuRows119(w.Active, a => { }).Select(Label).ToList();
                        var more = Menu113.Model(w).Where(x => x.Id == "more").SelectMany(x => x.Kids).Where(x => !x.Separator).Select(x => x.Text).ToList();
                        return "ok " + js.Serialize(new Dictionary<string, object> { { "tab", tab }, { "more", more } });
                    });
                case "set":       // test-p8-set <NtClockFormat|NtRows|Search|VerticalTabs|UiScale> <value>
                    return Program.OnUi(w, () =>
                    {
                        switch (first)
                        {
                            case "NtClockFormat": w.S.NtClockFormat = rest; break;
                            case "NtRows": w.S.NtRows = int.Parse(rest); break;
                            case "Search": w.S.Search = rest; break;
                            case "VerticalTabs": w.S.VerticalTabs = rest == "true"; break;
                            case "UiScale": w.S.UiScale = int.Parse(rest); break;
                            default: return "error unknown setting";
                        }
                        w.S.Fix(); w.S.Save(); return "ok";
                    });
                case "export":    // test-p8-export <file>
                    return Program.OnUi(w, () => { var e = w.ExportPrefs(arg); return e == null ? "ok" : "error " + e; });
                case "import":    // test-p8-import <file>: parsed, then what Import does after "Import" in the question
                    return Program.OnUi(w, () =>
                    {
                        string why; string text; try { text = System.IO.File.ReadAllText(arg); } catch (Exception e) { return "error " + e.Message; }
                        var p = PrefsFile.Parse(text, out why); if (p == null) return "error " + why;
                        var e2 = w.ImportPrefs(p); return e2 == null ? "ok " + PrefsFile.Summary(p) : "error " + e2;
                    });
                case "undo":
                    return Program.OnUi(w, () => { var e = w.UndoImport(); return e == null ? "ok" : "error " + e; });
                case "sync":      // test-p8-sync on <folder> | off
                    return Program.OnUi(w, () => { w.S.PrefsSyncOn = first == "on"; if (first == "on") w.S.PrefsSyncFolder = rest; w.S.Save(); w.StartPrefsSync(); return "ok"; });
                case "syncnow":
                    return Async(w, async () => "ok " + await w.SyncPrefsNow(false));
            }
            return "error unknown test command";
        }
        static string Label(System.Windows.UIElement e)
        {
            var parts = new List<string>(); Find(e, parts); return string.Join(" ", parts);
        }
        static void Find(System.Windows.DependencyObject e, List<string> parts)
        {
            var tb = e as TextBlock; if (tb != null && !string.IsNullOrEmpty(tb.Text)) parts.Add(tb.Text);
            foreach (var c in System.Windows.LogicalTreeHelper.GetChildren(e)) { var d = c as System.Windows.DependencyObject; if (d != null) Find(d, parts); }
        }
    }
}
