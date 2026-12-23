// Hallow Browser 1.32 - developer test commands (only with HALLOW_BROWSER_TESTDIR, like the others): each window's taskbar ID (an app
// window's own, read back from Windows), the tabs' media frames, the preference files left alone or written, the reading list's sync.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Interop;

namespace HallowBrowser
{
    public static partial class TestHooks
    {
        static string V132(BrowserWindow w, string cmd, string arg)
        {
            switch (cmd)
            {
                case "appids":
                    return Program.OnUi(w, () => "ok " + js.Serialize(Program.Windows.Select(x =>
                    {
                        var h = new WindowInteropHelper(x).Handle;
                        return new Dictionary<string, object> { { "app", x.AppMode ? x.App.Id : null }, { "set", x.AppWindowIdSet }, { "read", AppWindowId.ReadForWindow(h) }, { "relaunch", AppWindowId.ReadForWindow(h, 2) }, { "name", AppWindowId.ReadForWindow(h, 4) },
                            { "shortcut", x.AppMode && x.App.Shortcut != null ? AppWindowId.ReadFromShortcut(x.App.Shortcut) : null } };
                    }).ToList()));
                case "tagged": return "ok " + BrowserWindow.AppShortcutsTagged;
                case "frames":
                    return Program.OnUi(w, () => "ok " + js.Serialize(new Dictionary<string, object> { { "hooked", BrowserWindow.MediaFramesHooked }, { "states", BrowserWindow.MediaFrameStates },
                        { "tabs", w.Tabs.Select(t => new Dictionary<string, object> { { "frames", t.MediaFrames.Count }, { "withMedia", t.MediaFrames.Count(f => f.State != null && f.State.N > 0) }, { "playing", t.MediaFrames.Count(f => f.State != null && f.State.Playing) }, { "seen", t.MediaSeen } }).ToList() } }));
                case "prefs": return "ok " + js.Serialize(new Dictionary<string, object> { { "skipped", Engine.PrefsSkipped }, { "written", Engine.PrefsWritten } });
                case "readsync":   // [0|1]: the reading list's sync switch; answers the switch and the Undo offers
                    return Program.OnUi(w, () => { if (arg == "0" || arg == "1") { w.S.SyncReadingList = arg == "1"; w.S.Save(); } return "ok " + js.Serialize(new Dictionary<string, object> { { "on", w.S.SyncReadingList }, { "undoOffers", BrowserWindow.ReadingUndoOffers }, { "items", ReadingList.Items.Select(i => i.Url).ToList() } }); });
            }
            return "error unknown test command";
        }
    }
}
